using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Vehicles;
using Vehicles.World;
using Verse;

namespace LowSkies;

// VF spends fuel, requests a crash if empty, then advances the route in
// that same tick. Intercept only a genuine Low Skies flight emergency.
// Hold the original vehicle in its world owner until a map is ready.
[HarmonyPatch(typeof(AerialVehicleInFlight),nameof(AerialVehicleInFlight.InitiateCrashEvent))]
internal static class WorldFuelFailure
{
    static bool Prefix(AerialVehicleInFlight __instance,WorldObject culprit)
    {
        if(__instance.Vehicle is not Helicopter h || h.Faction!=Faction.OfPlayer)return true;
        if(h.WorldDescentPending)return false;
        if(culprit!=null || !h.CompFueledTravel.EmptyTank)return true;
        h.QueueDescent(__instance,FlightFault.Fuel);
        return false;
    }
}

[HarmonyPatch(typeof(AerialVehicleInFlight),nameof(AerialVehicleInFlight.MoveForward))]
internal static class WorldLossOfLift
{
    static bool Prefix(AerialVehicleInFlight __instance)
    {
        if(__instance.Vehicle is not Helicopter h || h.Faction!=Faction.OfPlayer)return true;
        if(h.WorldDescentPending)return false;
        var fault=h.BrokenLift();
        if(fault==FlightFault.None)return true;
        h.QueueDescent(__instance,fault);
        return false;
    }
}

[HarmonyPatch(typeof(AerialVehicleInFlight),"Tick")]
internal static class ResumeDescent
{
    static bool Prefix(AerialVehicleInFlight __instance)
    {
        if(__instance.Vehicle is not Helicopter {WorldDescentPending:true} h)return true;
        h.QueueDescent(__instance,FlightFault.None);
        return false;
    }
}

// VF reports "Ready for launch" for every parked aircraft with no
// outstanding loading jobs, even one whose engine has been destroyed.
[HarmonyPatch(typeof(CompVehicleLauncher),nameof(CompVehicleLauncher.CompInspectStringExtra))]
internal static class GroundedFlightStatus
{
    static void Postfix(CompVehicleLauncher __instance,ref string __result)
    {
        if(__instance.Vehicle is not Helicopter {Airborne:false,Spawned:true} h ||
           h.LastEmergency==FlightFault.None)return;
        if(h.RepairBeforeFlight() is {} reason)__result=reason;
        else if(h.CompFueledTravel.EmptyTank)__result="Refuel with chemfuel before takeoff.";
    }
}

public sealed partial class Helicopter
{
    private FlightFault worldFault;
    private float worldBearing;
    private bool transferQueued;
    internal bool WorldDescentPending=>worldFault!=FlightFault.None;
    partial void SaveWorldEmergency()
    {
        Scribe_Values.Look(ref worldFault,"lsDistress");
        Scribe_Values.Look(ref worldBearing,"lsBearing");
    }

    internal void QueueDescent(AerialVehicleInFlight flight,FlightFault cause)
    {
        if(transferQueued || flight.Destroyed || flight.Vehicle!=this)return;
        if(!WorldDescentPending){
            worldFault=cause;
            // A flight node can have a different position from the tile
            // center. Use the actual great-circle course of the active leg.
            var from=flight.DrawPos;
            var to=flight.flightPath.Empty?from:flight.flightPath.First.GetCenter(flight);
            worldBearing=from==to?Rotation.AsAngle:Find.WorldGrid.GetHeadingFromTo(flight.Tile.Layer,from,to);
        }
        transferQueued=true;
        LongEventHandler.QueueLongEvent(()=>{
            try{
                if(!flight.Destroyed && flight.Vehicle==this && !Spawned)TransferDescent(flight);
            }
            finally{transferQueued=false;}
        },"GeneratingMap",false,null);
    }

    // The flight's Tile is the start of its current leg. Walk down the
    // distance gradient on that layer rather than choosing an endpoint.
    internal static PlanetTile UnderFlight(AerialVehicleInFlight flight)
    {
        var grid=Find.WorldGrid;
        var best=flight.Tile;
        var here=flight.DrawPos.normalized;
        float Distance(PlanetTile t)=>(grid.GetTileCenter(t).normalized-here).sqrMagnitude;
        float nearest=Distance(best);
        var neighbors=new List<PlanetTile>(8);
        while(true){
            var before=best;
            neighbors.Clear();
            grid.GetTileNeighbors(before,neighbors);
            foreach(var tile in neighbors){
                float d=Distance(tile);
                if(d<nearest){nearest=d;best=tile;}
            }
            if(best==before)return best;
        }
    }

    private static PlanetTile FindSite(PlanetTile under)
    {
        // Never start a raid or open an unrelated quest map. For an ocean,
        // impassable ridge or occupied tile, use the closest viable land.
        var seen=new HashSet<PlanetTile>{under};
        var search=new Queue<PlanetTile>();
        var ring=new List<PlanetTile>(8);
        search.Enqueue(under);
        while(search.Count!=0){
            var next=search.Dequeue();
            var parent=Find.WorldObjects.MapParentAt(next);
            if(parent?.HasMap==true && parent is not SpaceMapParent)return next;
            var tile=next.Tile;
            if(parent==null && !tile.WaterCovered && tile.hilliness!=Hilliness.Impassable &&
               tile.PrimaryBiome is {implemented:true,canBuildBase:true})return next;
            ring.Clear();
            Find.WorldGrid.GetTileNeighbors(next,ring);
            foreach(var n in ring)if(seen.Add(n))search.Enqueue(n);
        }
        return PlanetTile.Invalid;
    }

    // Project the unsteered descent once in relative cells. For each
    // footprint, keep its lowest altitude. This lets a pilot clear trees
    // early in the glide without mistaking a ridge for a usable approach.
    private List<(IntVec3 offset,float height)> ProjectedApproach(Vector3 course)
    {
        var trace=new List<(IntVec3,float)>();
        var velocity=new Vector2(course.x,course.z)*(Spec.maneuverSpeed/60f);
        var path=Descent.Start(worldFault,1f,velocity,true);
        Vector2 pos=Vector2.zero;
        for(path.age=1;path.age<=path.duration+Descent.MaxSlide;path.age++){
            velocity=path.Motion(velocity);
            pos+=velocity;
            if(path.Height>.84f)continue;
            var offset=new IntVec3(Mathf.FloorToInt(pos.x+.5f),0,Mathf.FloorToInt(pos.y+.5f));
            if(trace.Count>0 && trace[trace.Count-1].Item1==offset)trace.RemoveAt(trace.Count-1);
            trace.Add((offset,path.Height));
            if(path.age>=path.duration && velocity.sqrMagnitude<=.000004f)break;
        }
        return trace;
    }

    private IntVec3 EmergencyEntry(Map map,Rot4 face,Vector3 course,bool fresh)
    {
        var trace=ProjectedApproach(course);
        float edge=Mathf.Min(map.Size.x,map.Size.z)*.5f-Border-9f;
        var focus=fresh?map.Center-trace[trace.Count-1].offset:
            (map.Center.ToVector3Shifted()-course*edge).ToIntVec3();
        var best=IntVec3.Invalid;
        int lowest=int.MaxValue;
        // A clearing will usually be close. Keep a least hazardous alternative
        // on dense or mountainous maps where no clear approach exists.
        float search=fresh?Mathf.Min(49f,Mathf.Min(map.Size.x,map.Size.z)*.44f):20f;
        foreach(var c in GenRadial.RadialCellsAround(focus,search,true)){
            if(!OpenEntry(map,c,face))continue;
            int risk=0;
            foreach(var sample in trace){
                var pos=c+sample.offset;
                if(!pos.InBounds(map) || pos.DistanceToEdge(map)<Border){risk=10;break;}
                var surface=Contact(map,pos,face,sample.height,out _,out _);
                if(surface==ImpactSurface.None)continue;
                if(surface==ImpactSurface.Mountain){risk=9;break;}
                if(surface is ImpactSurface.Structure or ImpactSurface.Vehicle){risk=8;break;}
                if(surface==ImpactSurface.Trees){risk=5;break;}
                if(surface==ImpactSurface.Water && !Spec.amphibious){risk=7;break;}
                if(!ClearFootprint(map,pos,face))risk=4;
                else if(surface==ImpactSurface.Rough)risk=Math.Max(risk,1);
                if(risk>=lowest)break;
            }
            if(risk==0)return c;
            if(risk<lowest){lowest=risk;best=c;}
        }
        if(best.IsValid)return best;
        IncomingFacing=face;
        return EntryPoint(map).cell;
    }

    private void TransferDescent(AerialVehicleInFlight flight)
    {
        var under=UnderFlight(flight);
        var site=FindSite(under);
        Map map=null;
        bool fresh=false;
        if(site.Valid){
            map=Find.WorldObjects.MapParentAt(site)?.Map;
            if(map==null){
                int side=Math.Max(110,CaravanIncidentUtility.CalculateIncidentMapSize(AllPawnsAboard,AllPawnsAboard));
                map=GetOrGenerateMapUtility.GetOrGenerateMap(site,new IntVec3(side,1,side),
                    DefDatabase<WorldObjectDef>.GetNamed("LS_RecoverySite"));
                fresh=map?.Parent is RecoverySite;
                if(fresh)MapHelper.UnfogMapFromEdge(map,VehicleDef);
            }
        }
        var course=Quaternion.AngleAxis(worldBearing,Vector3.up)*Vector3.forward;
        var face=Rot4.FromAngleFlat(worldBearing);
        var cell=map==null?IntVec3.Invalid:EmergencyEntry(map,face,course,fresh);
        var fault=worldFault;
        worldFault=FlightFault.None;
        flight.ArriveAtTile(site.Valid?site:under);
        flight.flightPath.ResetPath();
        if(!cell.IsValid){
            flight.SwitchToCaravan();
            if(fresh && map.Parent is RecoverySite emptySite)emptySite.Destroy();
            Find.LetterStack.ReceiveLetter("Emergency stop",
                $"{LabelShortCap} could not find open airspace. The helicopter and crew formed a caravan.",
                LetterDefOf.NegativeEvent,new GlobalTargetInfo(site.Valid?site:under));
            return;
        }
        Log.Message($"[Low Skies] {ThingID} world emergency {fault}, under {under}, site {site}, heading {worldBearing:0.0}, new map {fresh}.");
        flight.ClearAndDestroy();
        SpawnInAir(map,cell,face);
        yaw=worldBearing;
        worldBearing=0f;
        vx=course.x*Spec.maneuverSpeed/60f;vz=course.z*Spec.maneuverSpeed/60f;
        BeginDescent(fault,true);
        if(fresh)((RecoverySite)map.Parent).BeginRecovery(this,site!=under);
        else Warn($"Going down ({EmergencyText}).");
    }
}
