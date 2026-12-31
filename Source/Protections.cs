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
        new Harmony("gabriel.lowskies").PatchAll(typeof(Startup).Assembly);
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
