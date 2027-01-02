using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace LowSkies;

public enum LiftJob { Idle, Rescue, Lower, Hook, Release }

public sealed partial class Helicopter
{
    private LiftJob line;
    private int lineTicks;
    private Pawn rider;
    private FreightPod pickup;
    private IntVec3 lineCell=IntVec3.Invalid;
    private Rot4 podFacing=Rot4.North;
    public LiftJob Operation => line;
    public bool CableBusy => line!=LiftJob.Idle;
    public bool HoverReady => mode==FlightMode.Hover && !Braking && !forced && !CheckingFlight && !CableBusy;
    public float Progress => !CableBusy || trip==null ? 0f :
        trip.fastRope ? Mathf.Clamp01((lineTicks-trip.FirstLine)/(float)trip.down) :
        Mathf.Clamp01((float)lineTicks/(trip.free?trip.Return+17:trip.Duration));
    partial void SaveCable()
    {
        SaveSling();
        Scribe_Values.Look(ref line,"lsHoist",LiftJob.Idle);
        Scribe_Values.Look(ref lineTicks,"lsHoistTicks");
        Scribe_References.Look(ref rider,"lsPerson");
        Scribe_References.Look(ref pickup,"lsCrate");
        Scribe_Values.Look(ref lineCell,"lsHoistCell",IntVec3.Invalid);
        Scribe_Values.Look(ref podFacing,"lsPodFacing",Rot4.North);
        Scribe_Deep.Look(ref trip,"lsWinchTrip");
        Scribe_Deep.Look(ref squad,"lsSquad");
    }
    private bool CableClear(IntVec3 c,int reach,FreightPod target=null)=>CableClearFrom(Position,c,reach,target);
    private bool CableClearFrom(IntVec3 from,IntVec3 c,int reach,FreightPod target=null)
    {
        if(!Spawned || reach<=0 || !c.IsValid || !c.InBounds(Map) || c.Fogged(Map) || c.Roofed(Map) ||
           from.Roofed(Map) || !from.InHorDistOf(c,reach))return false;
        if(from==c)return true;
        if(target!=null)return GenSight.LineOfSight(from,c,Map,CellRect.SingleCell(from),target.OccupiedRect(),x=>!x.Roofed(Map));
        return GenSight.LineOfSight(from,c,Map,true,x=>!x.Roofed(Map));
    }
    public bool CanHoist(Pawn p) =>
        p!=null && p.Spawned && p.Map==Map && p.Faction==Faction && p.RaceProps.Humanlike &&
        !p.Dead && !p.IsPrisoner && !p.InMentalState && !p.IsBurning() &&
        p.carryTracker?.CarriedThing==null && SeatFor(p)!=null && CableClear(p.Position,RescueRadius);

    // GenGrid.Standable rejects the VF pawn's entire occupied rectangle,
    // including the airframe that just moved over the delivery. Keep its
    // normal ground and obstacle tests, excluding only our own airframe.
    private string FloorProblem(IntVec3 c,bool freight,bool allowTroops=false)
    {
        if(c.GetTerrain(Map).IsWater)return "Choose dry ground for the load.";
        var things=c.GetThingList(Map);
        for(int i=0;i<things.Count;i++){
            var t=things[i];
            // The targeter checks the site before a trip exists. A load
            // may also be lowered directly under a stationary hover.
            if(t==this && (HoverReady || CableBusy))continue;
            if(allowTroops && t is Pawn {RaceProps.Humanlike:true} soldier && soldier.Faction==Faction)continue;
            if(t is Pawn)return "Wait for the pawn or vehicle to leave the pad.";
            if(SurfaceFire.OnPad(t,this))return "There is a fire on the pad.";
            if(freight && t.def.category==ThingCategory.Item)return "Move loose items off the pad.";
            if(freight && t is Plant plant && plant.def.plant.IsTree)return "A tree is in the way.";
            if(t is Building || t is Frame || t is Blueprint)return "Choose a pad clear of buildings and construction.";
            if(t.def.passability!=Traversability.Standable)return "Something is blocking the pad.";
        }
        return c.Walkable(Map)?null:"The ground is impassable.";
    }

    public bool CanLower(Pawn p,IntVec3 c)
    {
        if(p==null || p.Dead || !AllPawnsAboard.Contains(p) || GetHandler("pilot").thingOwner.Contains(p) ||
            !CableClear(c,RescueRadius) || FloorProblem(c,false)!=null)return false;
        return true;
    }
    public bool Hoist(Pawn who)
    {
        if(!HoverReady || !CanHoist(who) || BookedElsewhere(who))return false;
        rider=who;lineCell=who.Position;return StartTrip(LiftJob.Rescue);
    }
    public bool Lower(Pawn who,IntVec3 c)=>BeginLower(who,c,false);
    private bool BeginLower(Pawn who,IntVec3 c,bool fastRope)
    {
        if(!HoverReady || !CanLower(who,c))return false;
        rider=who;lineCell=c;return StartTrip(LiftJob.Lower,fastRope);
    }
    public bool LiftPod(FreightPod pod)
    {
        if(!HoverReady || !CanHook(pod))return false;
        pickup=pod;podFacing=pod.Rotation;lineCell=pod.Position;return StartTrip(LiftJob.Hook);
    }
    public bool LowerPod(IntVec3 c,Rot4 rot)
    {
        if(!HoverReady || !CanRelease(c,rot))return false;
        podFacing=rot;lineCell=c;return StartTrip(LiftJob.Release);
    }
    private bool LiftRider()
    {
        if(!CanHoist(rider) || rider.Position!=lineCell)return false;
        var seat=SeatFor(rider,null,squad?.waiting?.Any(NeedsCabin)==true);
        var previous=rider.Position;
        try{
            return TryAddPawn(rider,seat) && seat.thingOwner.Contains(rider);
        }
        finally{
            if(!rider.Spawned && !rider.Destroyed && rider.holdingOwner==null && !rider.Dead)
                GenSpawn.Spawn(rider,previous,Map);
        }
    }
    private bool DeliverRider()
    {
        if(!CanLower(rider,lineCell))return false;
        bool draft=squad!=null || rider.Drafted || rider.equipment?.Primary!=null || !Map.IsPlayerHome;
        var original=handlers.FirstOrDefault(x=>x.thingOwner.Contains(rider));
        if(original==null || !TryRemovePawn(rider,original))return false;
        try{
            GenSpawn.Spawn(rider,lineCell,Map);
            if(!rider.Spawned)return false;
            EventRegistry[VehicleEventDefOf.PawnExited].ExecuteEvents();
            DraftAfterInsertion(rider,draft);
            return true;
        }
        finally{
            if(!rider.Spawned && !rider.Destroyed && rider.holdingOwner==null && !rider.Dead)
                TryAddPawn(rider,original);
        }
    }
}
