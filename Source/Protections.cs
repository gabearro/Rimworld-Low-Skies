using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Vehicles;
using Verse;

namespace LowSkies;

[StaticConstructorOnStartup]
internal static class Startup
{
    static Startup()
    {
        var harmony=new Harmony("gabriel.lowskies");
        harmony.PatchAll(typeof(Startup).Assembly);
        StandUnderAircraft.PatchWarmUp(harmony);
        Log.Message("[Low Skies] Local rotor flight enabled.");
    }
}

[HarmonyPatch(typeof(VehiclePawn),nameof(VehiclePawn.ReclaimPosition))]
internal static class GroundClaims
{
    static bool Prefix(VehiclePawn __instance) => __instance is not Helicopter { Airborne:true };
}

[HarmonyPatch]
internal static class BoardingSafety
{
    static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(VehiclePawn),nameof(VehiclePawn.BoardPawn));
        yield return AccessTools.Method(typeof(VehiclePawn),nameof(VehiclePawn.DisembarkPawn));
        yield return AccessTools.Method(typeof(VehiclePawn),nameof(VehiclePawn.DisembarkAll));
        yield return AccessTools.Method(typeof(VehiclePawn),nameof(VehiclePawn.DisembarkAllFromInventory));
    }
    static bool Prefix(VehiclePawn __instance) => __instance is not Helicopter {Airborne:true,Spawned:true} h || h.Releasing;
}

// Drop orders in this tab act immediately at the pawn's map cell. A fitted
// gun or a crate of ammunition must stay aboard until the skids are down.
[HarmonyPatch(typeof(ITab_Vehicle_Cargo),"AllowDropping",MethodType.Getter)]
internal static class GroundUnloading
{
    static void Postfix(ref bool __result)
    {
        if(__result && Find.Selector?.SingleSelectedThing is Helicopter {Airborne:true})__result=false;
    }
}

// VF 1.7 can still hold a work cell when an injured worker loses their
// current job. Its next reservation check reads CurJob.def. Release just
// the abandoned helicopter cells before VF validates the remaining jobs.
[HarmonyPatch(typeof(VehicleTargetReservation),nameof(VehicleTargetReservation.VerifyAndValidateClaimants))]
internal static class InterruptedAircraftWork
{
    private static readonly FieldInfo Claimants=typeof(VehicleTargetReservation)
        .GetField("claimants",BindingFlags.Instance|BindingFlags.NonPublic);
    static void Prefix(VehicleTargetReservation __instance)
    {
        if(__instance.Vehicle is not Helicopter ||
           Claimants?.GetValue(__instance) is not Dictionary<Pawn,LocalTargetInfo> workers)return;
        List<Pawn> interrupted=null;
        foreach(var worker in workers.Keys)
            if(worker.CurJob==null)(interrupted??=new List<Pawn>()).Add(worker);
        if(interrupted!=null)
            foreach(var worker in interrupted)__instance.ReleaseReservationBy(worker);
    }
}

[HarmonyPatch(typeof(WorkGiver_RefuelVehicle),nameof(WorkGiver_RefuelVehicle.CanRefuel))]
internal static class GroundRefueling
{
    static bool Prefix(VehiclePawn vehicle) => vehicle is not Helicopter {Airborne:true};
}

public sealed partial class Helicopter
{
    internal bool Releasing {get; private set;}
    public override void Destroy(DestroyMode mode=DestroyMode.Vanish)
    {
        Releasing=true;
        ReleaseCargoOnLoss();
        base.Destroy(mode);
    }
    public override void Kill(DamageInfo? dinfo,DestroyMode destroyMode=DestroyMode.KillFinalize,bool spawnWreckage=false)
    {
        if(!Releasing && Airborne && Spawned && destroyMode==DestroyMode.KillFinalize){
            BeginDescent(FlightFault.Airframe);
            return;
        }
        Releasing=true;
        ReleaseCargoOnLoss();
        // The framework creates wreckage as an impassable ground building.
        // Never allow a mid-flight loss to replace an occupied building below.
        if(Airborne && Spawned && spawnWreckage && !CanSetDown(Position,Rotation))spawnWreckage=false;
        CancelCable();
        CeaseFire();
        mode=FlightMode.Parked;
        dutyPilot=null;
        base.Kill(dinfo,destroyMode,spawnWreckage);
    }
    partial void ReleaseCargoOnLoss();
}
// RimWorld moves a drafted pawn away from a non-standable tile, including the
// footprint of a vehicle on the thing grid. In a hover the aircraft is overhead.
// Preserve the original decision for terrain, buildings and grounded pawns.
[HarmonyPatch(typeof(Verse.AI.JobGiver_MoveToStandable),"TryGiveJob")]
internal static class StandUnderAircraft
{
    static bool Prefix(Pawn pawn)
    {
        if(!pawn.Spawned || !pawn.Drafted || pawn.pather.Moving || pawn is VehiclePawn)return true;
        return !ClearBelowHover(pawn.Position,pawn.Map,pawn);
    }
    private static bool ClearBelowHover(IntVec3 cell,Map map,Pawn pawn)
    {
        var things=cell.GetThingList(map);
        bool aircraft=false;
        for(int i=0;i<things.Count;i++){
            Thing thing=things[i];
            if(thing==pawn)continue;
            if(thing is Helicopter {Airborne:true}){aircraft=true;continue;}
            if(thing.def.passability!=Traversability.Standable ||
               pawn!=null && thing is Pawn p && p.Faction==pawn.Faction && p.Drafted && !p.pather.MovingNow)return false;
        }
        return aircraft && cell.Walkable(map);
    }

    // Missile Girl validates saved pawn positions after map warm-up. Its
    // normal Standable check sees VF's overhead footprint and calls StopAll
    // on a waiting volunteer. Replace only this call in that optional mod.
    // Preserve its distance check, real obstacles and the user's own orders.
    internal static void PatchWarmUp(Harmony harmony)
    {
        if(!ModsConfig.IsActive("vr.missilegirl"))return;
        var component=AccessTools.TypeByName("MissileGirl.WarmUpMapComponent");
        var restore=component?.GetMethod("PopPawnsPosition",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,
            null,Type.EmptyTypes,null);
        if(restore==null || restore.ReturnType!=typeof(void))return;
        harmony.Patch(restore,transpiler:new HarmonyMethod(typeof(StandUnderAircraft),nameof(WarmUpCells)));
    }
    private static IEnumerable<CodeInstruction> WarmUpCells(IEnumerable<CodeInstruction> instructions)
    {
        return instructions.MethodReplacer(
            AccessTools.Method(typeof(GenGrid),nameof(GenGrid.Standable),new[]{typeof(IntVec3),typeof(Map)}),
            AccessTools.Method(typeof(StandUnderAircraft),nameof(ClearAtWarmUp)));
    }
    private static bool ClearAtWarmUp(IntVec3 cell,Map map)=>
        cell.Standable(map) || ClearBelowHover(cell,map,null);
}
