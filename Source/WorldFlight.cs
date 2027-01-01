using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using SmashTools;
using SmashTools.Targeting;
using UnityEngine;
using Vehicles;
using Vehicles.World;
using Verse;

namespace LowSkies;

[DefOf]
internal static class FlightModes
{
    public static AerialVehicleArrivalModeDef LS_EnterAirborne=null;
    static FlightModes()=>DefOfHelper.EnsureInitializedInCtor(typeof(FlightModes));
}

// Use the options that the current launch protocol actually offered. In
// particular, never turn a visit, a trading offer or an empty tile into a raid.
// This also works for helicopters whose launch protocol is already in a save.
[HarmonyPatch(typeof(LaunchProtocol),nameof(LaunchProtocol.GetArrivalOptions))]
internal static class AirborneChoices
{
    static void Postfix(LaunchProtocol __instance, GlobalTargetInfo target, ref IEnumerable<ArrivalOption> __result)
    {
        if(__instance.Vehicle is not Helicopter h || h.Faction!=Faction.OfPlayer ||
           target.WorldObject is not MapParent {Spawned:true} parent || parent is SpaceMapParent ||
           parent.EnterCooldownBlocksEntering())return;
        __result=WithFlight(__result,h,parent);
    }

    private static IEnumerable<ArrivalOption> WithFlight(IEnumerable<ArrivalOption> available,Helicopter h,MapParent parent)
    {
        bool offered=false;
        foreach(var option in available){
            bool raid=option.arrivalAction is ArrivalAction_AttackSettlement;
            bool map=option.arrivalAction is ArrivalAction_LoadMap || (parent.HasMap && option.continueWith!=null);
            if(!offered && map && option.AcceptanceReport.Accepted){
                // Settlements use Core's "Attack {0}: ..." pattern. Existing
                // maps and VF site orders use an action followed by a place.
                string key=raid?"LS_AttackAirborne":parent.HasMap?"LS_StayAirborneInMap":"LS_StayAirborneAtSite";
                yield return new ArrivalOption(key.Translate(parent.Label),new FlightArrival(h,parent,raid));
                offered=true;
            }
            yield return option;
        }
    }
}

// Reuse VF's world travel, map generation, site handling, load events and
// ownership transfer. Replace the final landing with a controlled hover.
public sealed class FlightArrival : ArrivalAction_LoadMap
{
    private MapParent destination;
    private Rot4 facing=Rot4.East;
    private bool attack,existing;
    public FlightArrival(){}
    internal FlightArrival(Helicopter h,MapParent parent,bool raid) : base(h,FlightModes.LS_EnterAirborne)
    {
        destination=parent;
        attack=raid; existing=parent.HasMap;
        var origin=h.CompVehicleLauncher.Tile;
        if(origin.Valid && origin!=parent.Tile && origin.Layer==parent.Tile.Layer)
            facing=Rot4.FromAngleFlat(Find.WorldGrid.GetHeadingFromTo(parent.Tile,origin)).Opposite;
    }
    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref destination,"lsFlightMap");
        Scribe_Values.Look(ref facing,"lsFlightEntry",Rot4.East);
        Scribe_Values.Look(ref attack,"lsFlightRaid");
        Scribe_Values.Look(ref existing,"lsWasOpen");
    }

    public override void Arrived(GlobalTargetInfo target)
    {
        // Never generate a replacement map, attack a different settlement or
        // discard the crew when a quest expires en route.
        if(destination==null || !destination.Spawned || (existing && !destination.HasMap) ||
            destination.EnterCooldownBlocksEntering() || Find.WorldObjects.MapParentAt(target.Tile)!=destination ||
            (attack && destination.Faction==Faction.OfPlayer)){
            Messages.Message("LS_DestinationGone".Translate(vehicle.LabelShortCap),MessageTypeDefOf.CautionInput);
            AerialVehicle.SwitchToCaravan();
            return;
        }
        base.Arrived(target);
    }

    protected override void MapLoaded(Map map,bool generatedMap)
    {
        base.MapLoaded(map,generatedMap);
        ((Helicopter)vehicle).IncomingFacing=facing;
        if(!attack)return;
        // Apply the same settlement and kinship rules as an ordinary attack.
        TaggedString subject="LetterLabelCaravanEnteredEnemyBase".Translate();
        TaggedString text=$"{vehicle.LabelShortCap} has reached {map.Parent.Label}. The crew is still aboard. Give flight and fire orders, land, or leave the map.";
        SettlementUtility.AffectRelationsOnAttacked(map.Parent,ref text);
        if(generatedMap){
            Find.TickManager.Notify_GeneratedPotentiallyHostileMap();
            PawnRelationUtility.Notify_PawnsSeenByPlayer_Letter(map.mapPawns.AllPawns,ref subject,ref text,
                "LetterRelatedPawnsInMapWherePlayerLanded".Translate(Faction.OfPlayer.def.pawnsPlural),true);
        }
        Find.LetterStack.ReceiveLetter(subject,text,LetterDefOf.NeutralEvent,vehicle,map.Parent.Faction);
    }

    // VF's AerialVehicleLanding event is for vehicles which actually land.
    // Any automatic disembarkation would leave a hovering aircraft pilotless.
    protected override void ExecuteEvents(){}
}

public sealed class AirborneEntryWorker : AerialVehicleArrivalModeWorker
{
    public override bool CanUseWith(IncidentParms parms)=>false;
    public override bool TryResolveRaidSpawnCenter(IncidentParms parms)=>false;
    public override void VehicleArrived(VehiclePawn vehicle,LaunchProtocol protocol,Map map)
    {
        if(vehicle is Helicopter h)h.EnterAirspace(map);
        else AerialVehicleArrivalModeDefOf.EdgeDrop.Worker.VehicleArrived(vehicle,protocol,map);
    }
}

// VF persists the route but the 1.7 leaving animation omits the arrival
// action. Save the overflight order during the ground takeoff animation too.
[HarmonyPatch(typeof(VehicleSkyfaller_Leaving),nameof(VehicleSkyfaller_Leaving.ExposeData))]
internal static class PendingFlight
{
    static void Postfix(VehicleSkyfaller_Leaving __instance)
    {
        if(__instance.vehicle is not Helicopter)return;
        if(Scribe.mode==LoadSaveMode.Saving && __instance.arrivalAction is not FlightArrival)return;
        if(Scribe.mode==LoadSaveMode.LoadingVars && (Scribe.loader.curXmlParent["lsOverflightOrder"]==null ||
                                                  __instance.arrivalAction!=null))return;
        Scribe_Deep.Look(ref __instance.arrivalAction,"lsOverflightOrder");
    }
}

// VF's usual map retention check includes parked vehicles via their ground
// claims. A helicopter releases those claims at liftoff.
[HarmonyPatch(typeof(MapPawns),nameof(MapPawns.AnyPawnBlockingMapRemoval),MethodType.Getter)]
internal static class CrewOnMap
{
    static void Postfix(MapPawns __instance,ref bool __result)
    {
        if(__result || Faction.OfPlayerSilentFail==null)return;
        foreach(var pawn in __instance.SpawnedPawnsInFaction(Faction.OfPlayer)){
            if(pawn is Helicopter {Airborne:true,Spawned:true} h && h.AllPawnsAboard.Count>0){
                __result=true;return;
            }
        }
    }
}

// VF's check for a surviving colonist also uses its list of ground claims.
// A colony can send its last free pawn on a flight without ending the game.
[HarmonyPatch(typeof(GameEnder),nameof(GameEnder.CheckOrUpdateGameOver))]
internal static class CrewStillAlive
{
    static void Postfix(GameEnder __instance,ref int ___ticksToGameOver)
    {
        if(!__instance.gameEnding || Faction.OfPlayerSilentFail==null)return;
        foreach(var map in Find.Maps)
        foreach(var pawn in map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer)){
            if(pawn is not Helicopter {Airborne:true,Spawned:true} h)continue;
            foreach(var rider in h.AllPawnsAboard){
                if(rider.Dead || !rider.IsFreeColonist)continue;
                __instance.gameEnding=false;
                ___ticksToGameOver=-1;
                return;
            }
        }
    }
}

// Keep the ordinary VF destination picker, fuel estimate and order validation.
// Only the already-airborne aircraft skips the ground takeoff animation.
[HarmonyPatch(typeof(CompVehicleLauncher),nameof(CompVehicleLauncher.Launch))]
internal static class DepartInFlight
{
    static bool Prefix(CompVehicleLauncher __instance,TargetData<GlobalTargetInfo> targetData,IArrivalAction arrivalAction)
    {
        if(__instance.Vehicle is Helicopter {Refitting:true})return false;
        if(__instance.Vehicle is not Helicopter {Spawned:true,Airborne:true} h)return true;
        h.DepartAirspace(targetData,arrivalAction);
        return false;
    }
}

public sealed partial class Helicopter
{
    internal Rot4 IncomingFacing=Rot4.East;

    private bool OpenEntry(Map map,IntVec3 c,Rot4 face)
    {
        if(!c.InBounds(map) || c.DistanceToEdge(map)<Border || c.Roofed(map) || c.Fogged(map) || c.Filled(map))return false;
        var rect=this.VehicleRect(c,face);
        if(!rect.InBounds(map))return false;
        foreach(var p in rect){
            foreach(var t in map.thingGrid.ThingsListAtFast(p)){
                if(t is Pawn || t is Building || GenSpawn.SpawningWipes(def,t.def))return false;
            }
        }
        return true;
    }

    private (IntVec3 cell,Rot4 facing) EntryPoint(Map map)
    {
        // Start near the inbound edge facing into the map. A flight can
        // arrive over a river or the sea. No ground pad is required.
        int inset=Border+5;
        // The hull is several cells above the ground coordinate on screen.
        // Leave enough space for its tail and the whole rotor at the north
        // map mask. Keep the first safe position as a fallback on a confined
        // map, so this visual margin cannot disallow an otherwise valid raid.
        float reach=Mathf.Max(def.graphicData.drawSize.y*.5f,Spec.discRadius+Mathf.Abs(Spec.mastAhead));
        int northPad=Mathf.CeilToInt(reach+CruiseRise+1.5f);
        (IntVec3 cell,Rot4 facing) fallback=(IntVec3.Invalid,IncomingFacing);
        int n=Math.Min(map.Size.x,map.Size.z);
        foreach(int change in new[]{0,1,3,2}){
            var face=new Rot4((IncomingFacing.AsInt+change)%4);
            var toward=face.FacingCell;
            var sideways=new IntVec3(toward.z,0,-toward.x);
            int length=face.IsHorizontal?map.Size.x:map.Size.z;
            int width=face.IsHorizontal?map.Size.z:map.Size.x;
            for(int offset=0;offset<Math.Min(15,n/5);offset++)
            {
                var center=map.Center-toward*(length/2-inset-offset);
                for(int i=0;i<width-2*inset;i++){
                    int shift=(i%2==0?1:-1)*((i+1)/2);
                    var cell=center+sideways*shift;
                    if(!OpenEntry(map,cell,face))continue;
                    if(map.Size.z-1-cell.z>=northPad)return (cell,face);
                    if(!fallback.cell.IsValid)fallback=(cell,face);
                    if(face==Rot4.South)break; // all cells on this line share Z
                }
            }
        }
        if(fallback.cell.IsValid)return fallback;
        foreach(var c in CellRect.WholeMap(map).ContractedBy(Border+1))
            if(OpenEntry(map,c,IncomingFacing))return (c,IncomingFacing);
        return (IntVec3.Invalid,IncomingFacing);
    }

    internal void EnterAirspace(Map map)
    {
        var (entry,face)=EntryPoint(map);
        if(!entry.IsValid){
            // A completely enclosed map has no open airspace. Preserve control
            // of the craft on the world map instead of wiping a structure.
            var flight=AerialVehicleInFlight.Create(this,map.Tile);
            flight.ArriveAtTile(map.Tile);
            flight.SwitchToCaravan();
            Messages.Message("LS_NoAirspace".Translate(LabelShortCap),MessageTypeDefOf.CautionInput);
            return;
        }
        SpawnInAir(map,entry,face);
        Messages.Message("LS_AirborneAtEdge".Translate(LabelShortCap),this,MessageTypeDefOf.NeutralEvent,false);
    }

    private void SpawnInAir(Map map,IntVec3 entry,Rot4 face)
    {
        if(this.IsWorldPawn())Find.WorldPawns.RemovePawn(this);
        foreach(var rider in AllPawnsAboard)if(rider.IsWorldPawn())Find.WorldPawns.RemovePawn(rider);
        CompVehicleLauncher.launchProtocol.Release();
        CompVehicleLauncher.inFlight=false;
        mode=FlightMode.Hover;
        ShutCabin();
        stageTicks=0;forced=lowFuelWarned=false;
        ClearFlightCheck();
        ClearRoute();
        home=destination=entry;padFacing=face;yaw=face.AsAngle;
        east=entry.x+.5f;north=entry.z+.5f;vx=vz=0;
        discLoading=0;refreshLoadAt=0;
        // This is an incoming aircraft, already checked by OpenEntry.
        // VF's ground placement step in GenSpawn relocates even a flying
        // pawn to drivable terrain. It can put the hitbox several cells
        // away from the hull over water. Register at the true coordinate
        // through the normal Pawn and VF SpawnSetup chain, without ground
        // placement or wiping anything underneath the arriving aircraft.
        Rotation=face;
        Position=entry;
        holdingOwner?.Remove(this);
        SpawnSetup(map,false);
        ResetIdleTicks();
        DrawTracker.overlayRenderer.SetAcceleration(17f);
        DrawTracker.tweener.ResetTweenedPosToRoot();
        StartRotors();
        CameraJumper.TryJumpAndSelect(this,CameraJumper.MovementMode.Cut);
    }

    internal string AirborneLaunchProblem()
    {
        if(CableBusy)return "Stow the winch before leaving the map.";
        if(SteeringProblem is {} busy)return busy;
        if(Faction!=Faction.OfPlayer)return "Wait for flight controls.";
        if(GetHandler("pilot")?.RoleFulfilled!=true || GetStatValue(VehicleStatDefOf.FlightControl)<=0f)
            return "A conscious pilot and working flight controls are required.";
        return AirframeHazard();
    }
    // VF checks the roof below us in both its launcher and its protocol.
    // Only above a roof do we have to check the remaining requirements here.
    internal string AboveRoofLaunchProblem()
    {
        if(!HasEnoughOperators)return "VF_NotEnoughToOperate".Translate();
        if(CompFueledTravel.EmptyTank)return "VF_LaunchOutOfFuel".Translate();
        if(CompVehicleLauncher.FlightSpeed<=0f)return "VF_NoFlightSpeed".Translate();
        if(MassUtility.InventoryMass(this)>GetStatValue(VehicleStatDefOf.CargoCapacity))
            return "VF_CannotLaunchOverEncumbered".Translate(LabelShort);
        var protocol=CompVehicleLauncher.launchProtocol;
        return protocol.LaunchRestricted?protocol.FailLaunchMessage:null;
    }

    private Command_ActionHighlighter airLaunch;
    private void PrepareAirLaunch(Command_ActionHighlighter command)
    {
        // Keep VF's own command and route picker. Wrap the cached action
        // once to cancel a landing approach before the picker opens.
        if(command==airLaunch)return;
        airLaunch=command;
        var choose=command.action;
        command.action=()=>{
            if(!Spawned || Destroyed)return;
            if(Airborne){
                if(!CompVehicleLauncher.CanLaunchWithCargoCapacity(out var why)){Reject(why);return;}
                if(mode==FlightMode.Approach)Hold();
            }
            choose();
        };
    }
    internal void DepartAirspace(TargetData<GlobalTargetInfo> data,IArrivalAction action)
    {
        if(!CompVehicleLauncher.CanLaunchWithCargoCapacity(out var why)){Reject(why);return;}
        if(action==null || data.targets.NullOrEmpty() || data.targets.Any(t=>!t.Tile.Valid)){
            Reject("Choose a valid flight route.");return;
        }
        var origin=Map.Tile;
        CeaseFire();
        ShutCabin();
        if(Spec.rotorSound!=null)sustainers.EndAll(Spec.rotorSound);
        EventRegistry[VehicleEventDefOf.AerialVehicleLaunch].ExecuteEvents();
        ClearRoute();
        DeSpawn();
        mode=FlightMode.Parked;
        ignition.Drafted=false;
        dutyPilot=null;
        stageTicks=0;vx=vz=0;
        CompVehicleLauncher.launchProtocol.Release();
        var flight=AerialVehicleInFlight.Create(this,origin);
        flight.Launch(data,action);
        EventRegistry[VehicleEventDefOf.AerialVehicleLeftMap].ExecuteEvents();
        Find.GameEnder.CheckOrUpdateGameOver();
        CameraJumper.TryJumpAndSelect(flight);
    }
}
