using System;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;
using Verse.AI;

namespace LowSkies;

// A trip has one transfer of ownership, at ground contact. Store physical
// state in ticks. Drawing can stop, the game can change speed or a save can
// be reloaded without advancing the winch or repeating the transfer.
public sealed class WinchTrip : IExposable
{
    internal Vector3 origin,station,foot;
    internal float startYaw,finalYaw,groundRoll;
    internal Vector3 direction=Vector3.down,velocity,previousSpeed;
    internal float length,departureLift,circle,spoolFraction,spoolRate=1f;
    internal int holdTick;
    internal bool hold,free,clockwise,clearanceStop;
    internal FlightMode order=FlightMode.Hover;
    internal IntVec3 goal=IntVec3.Invalid;
    internal int approach,down,dwell,up,waitId=-1;
    internal bool pod,litter,picking,attached,reverse,fastRope;
    internal Vector3 ropeFoot;
    internal const int StepOut=12;
    internal int FirstLine=>approach+(pod?12:fastRope?24:38);
    internal int Contact=>FirstLine+down;
    internal int Haul=>Contact+dwell;
    internal int Top=>Haul+up;
    internal int Return=>Top+(pod?12:fastRope?16:38);
    internal int Duration=>Return+approach;
    internal int Transfer=>picking?Contact:Haul;
    public void ExposeData()
    {
        Scribe_Values.Look(ref origin,"origin");
        Scribe_Values.Look(ref station,"station");
        Scribe_Values.Look(ref foot,"foot");
        Scribe_Values.Look(ref startYaw,"startYaw");
        Scribe_Values.Look(ref finalYaw,"finalYaw");
        Scribe_Values.Look(ref direction,"direction",Vector3.down);
        Scribe_Values.Look(ref velocity,"velocity");
        Scribe_Values.Look(ref previousSpeed,"previousSpeed");
        Scribe_Values.Look(ref length,"length");
        Scribe_Values.Look(ref spoolFraction,"spoolFraction");
        Scribe_Values.Look(ref spoolRate,"spoolRate",1f);
        Scribe_Values.Look(ref holdTick,"holdTick");
        Scribe_Values.Look(ref departureLift,"departureLift");
        Scribe_Values.Look(ref hold,"hold");
        Scribe_Values.Look(ref free,"free");
        Scribe_Values.Look(ref clearanceStop,"clearanceStop");
        Scribe_Values.Look(ref order,"order",FlightMode.Hover);
        Scribe_Values.Look(ref goal,"goal",IntVec3.Invalid);
        Scribe_Values.Look(ref circle,"circle");
        Scribe_Values.Look(ref clockwise,"clockwise");
        Scribe_Values.Look(ref groundRoll,"groundRoll");
        Scribe_Values.Look(ref approach,"approach");
        Scribe_Values.Look(ref down,"down");
        Scribe_Values.Look(ref dwell,"dwell");
        Scribe_Values.Look(ref up,"up");
        Scribe_Values.Look(ref waitId,"waitId",-1);
        Scribe_Values.Look(ref pod,"pod");
        Scribe_Values.Look(ref litter,"litter");
        Scribe_Values.Look(ref picking,"picking");
        Scribe_Values.Look(ref attached,"handedOff");
        Scribe_Values.Look(ref reverse,"reverse");
        Scribe_Values.Look(ref fastRope,"fastRope");
        if(fastRope)Scribe_Values.Look(ref ropeFoot,"ropeFoot");
    }
}

public sealed partial class Helicopter
{
    private WinchTrip trip;
    private static float Ease(float a)=>Mathf.SmoothStep(0f,1f,Mathf.Clamp01(a));
    // Trapezoidal velocity, with a quarter of the trip spent accelerating
    // and a quarter braking. Approach both stops with zero line speed.
    private static float PayOut(float a)
    {
        a=Mathf.Clamp01(a);
        if(a<.25f)return a*a/.375f;
        if(a>.75f)return 1f-(1f-a)*(1f-a)/.375f;
        return (a-.125f)/.75f;
    }
    private float WireLength=>trip==null ? 0f : lineTicks<trip.Contact ?
        PayOut((lineTicks-trip.FirstLine)/(float)trip.down) :
        1f-PayOut((lineTicks+trip.spoolFraction-trip.Haul)/trip.up);
    private float HandOff=>trip==null || trip.pod ? 0f : trip.picking ?
        Ease(1f-(lineTicks-trip.Top)/29f) : Ease(1f+(lineTicks-trip.FirstLine)/(trip.fastRope?WinchTrip.StepOut:29f));
    private float Boom=>trip==null || trip.pod ? 0f :
        Ease(Math.Min(lineTicks-trip.approach+17,trip.Return-lineTicks+17)/24f);
    private bool LoadOnWire=>trip!=null && (trip.picking?trip.attached:!trip.attached);
    private bool PodOnWire=>trip is {pod:true} && LoadOnWire && WireLength>0f && Pod!=null;
    private bool CanRewind=>trip is {attached:false,reverse:false};
    private string LiftStatus=>trip==null?"Winch ready":
        trip.clearanceStop?"Reeling in for clearance":
        trip.order!=FlightMode.Hover?"Waiting for lift clearance":
        LinePaused?"Winch held · "+TravelStatus:trip.reverse?"Reeling back":
        trip.fastRope ? (lineTicks<trip.approach?"Lining up":trip.attached?"Stowing rope":
            lineTicks<trip.FirstLine?"At the door":"Fast-roping") :
        lineTicks<trip.approach?"Lining up":lineTicks<trip.FirstLine?"Preparing lift":
        lineTicks<trip.Contact?(trip.picking?"Lowering cable":"Lowering load"):
        lineTicks<trip.Haul?(trip.picking?"Securing load":"Unhooking"):
        lineTicks<trip.Top?(trip.picking?"Hoisting":"Reeling in"):
        lineTicks<trip.Return || trip.free?"Stowing gear":"Returning to hover";
    private float ReachPastDoor(Rot4 view)=>Spec.hoistOffset+(view.IsHorizontal?0f:.34f);
    private float Outboard=>ReachPastDoor(FlightView);
    private Vector3 Starboard(Rot4 view,float heading)=>
        Quaternion.AngleAxis(Mathf.DeltaAngle(view.AsAngle,heading),Vector3.up)*Airframe.Offset(Spec.doorRight,view);

    private bool ChooseStation(bool pod,Vector3 foot,out Vector3 station,out float heading)
    {
        station=default;heading=yaw;
        float best=float.MaxValue;
        // A west-facing rescue hatch is hidden behind the cabin from the
        // map camera. Turn to the nearer end-on view when space permits.
        // A freight pod must always line up with its four real sockets.
        for(int i=0;i<(pod?1:4);i++){
            Rot4 view=pod?podFacing:new Rot4(i);
            float angle=view.AsAngle;
            var turn=Quaternion.AngleAxis(angle,Vector3.up);
            var shift=pod?turn*Vector3.forward*Airframe.Offset(Spec.podCenter,Rot4.East).x:
                Starboard(view,angle)+turn*Vector3.right*ReachPastDoor(view);
            var anchor=foot-shift;
            anchor.x=Mathf.Clamp(anchor.x,Border+.5f,Map.Size.x-Border-.5f);
            anchor.z=Mathf.Clamp(anchor.z,Border+.5f,Map.Size.z-Border-.5f);
            float slant=(anchor+shift-foot).MagnitudeHorizontal();
            if(slant>1.55f || anchor.ToIntVec3().Roofed(Map))continue;
            float cost=Mathf.Abs(Mathf.DeltaAngle(yaw,angle))+(anchor-GroundCenter).MagnitudeHorizontal()*3f+
                slant*145f+(!pod && FarSide(view,1)?650f:0f);
            if(cost>=best)continue;
            best=cost;station=anchor;heading=angle;
        }
        return best<float.MaxValue;
    }

    private bool StartTrip(LiftJob job,bool fastRope=false)
    {
        line=job;
        lineTicks=0;
        var load=job==LiftJob.Hook?pickup:Pod;
        bool pod=job is LiftJob.Hook or LiftJob.Release;
        if(!lineCell.InBounds(Map) || (pod?load==null:rider==null)){CancelCable();return false;}
        if(job==LiftJob.Hook)podFacing=load.Rotation;
        Vector3 foot=lineCell.ToVector3Shifted().Yto0();
        if(pod){
            var box=GenAdj.OccupiedRect(lineCell,podFacing,load.def.size);
            foot=new Vector3((box.minX+box.maxX+1)*.5f,0f,(box.minZ+box.maxZ+1)*.5f);
        }
        if(!ChooseStation(pod,foot,out var station,out float heading)){CancelCable();return false;}
        float dist=(station-GroundCenter).MagnitudeHorizontal();
        float speed=Mathf.Max(.5f,ManeuverSpeed);
        int move=Mathf.CeilToInt(Mathf.Max(80f*dist/speed,Mathf.Abs(Mathf.DeltaAngle(yaw,heading))*.56f));
        int loaded=pod?118+Mathf.RoundToInt(load.LoadFraction*42f):rider.Downed?112:98;
        bool picking=job is LiftJob.Hook or LiftJob.Rescue;
        int empty=pod?79:64;
        ClearRoute();
        trip=new WinchTrip{origin=GroundCenter,station=station,foot=foot,startYaw=yaw,finalYaw=heading,
            pod=pod,picking=picking,litter=!pod && rider.Downed,approach=Math.Max(25,move+10),
            down=picking?empty:loaded,up=picking?loaded:empty,dwell=pod?23:21};
        if(fastRope){
            // The rope stays deployed between standing soldiers. Each
            // descends for 41 ticks, steps clear and frees the line.
            trip.fastRope=true;trip.ropeFoot=foot;
            trip.down=41;trip.dwell=1;trip.up=16;
        }
        if(!pod)SetGroundPose();
        if(job==LiftJob.Rescue && !rider.Downed && rider.jobs!=null){
            // A conscious volunteer waits for the harness. A subsequent
            // player order takes precedence and breaks the pickup cleanly.
            var wait=JobMaker.MakeJob(JobDefOf.Wait,trip.Contact+35);
            wait.overrideFacing=Rot4.South;
            wait.playerForced=true;
            rider.jobs.StartJob(wait,JobCondition.InterruptForced,resumeCurJobAfterwards:true);
            trip.waitId=wait.loadID;
        }
        return true;
    }

    private void SetGroundPose()
    {
        trip.litter=rider.Downed;
        // A stretcher seat does not have a VF seat renderer. BodyAngle would
        // ask that renderer for a seated pose when the pawn is inside. Use
        // the pawn's own persistent prone angle for the transition instead.
        trip.groundRoll=trip.litter?rider.Drawer.renderer.wiggler.downedAngle:0f;
        if(trip.litter && Mathf.Abs(Mathf.Sin(trip.groundRoll*Mathf.Deg2Rad))<.1f)trip.groundRoll=90f;
    }
    private void ReleaseWait()
    {
        if(trip is {waitId:>=0} && rider is {Spawned:true} && rider.CurJob?.loadID==trip.waitId &&
           rider.CurJob.def==JobDefOf.Wait)rider.jobs.EndCurrentJob(JobCondition.InterruptForced);
    }
    partial void CancelCable()
    {
        ReleaseWait();
        if(CableBusy && (trip is not {free:true} || mode==FlightMode.Hover))vx=vz=0f;
        squad=null;trip=null;line=LiftJob.Idle;lineTicks=0;pickup=null;rider=null;lineCell=IntVec3.Invalid;
    }
    public void AbortHoist()
    {
        squad=null;
        RewindLift();
    }
    private void RewindLift()
    {
        if(!CanRewind)return;
        if(lineTicks==0){CancelCable();return;}
        ReleaseWait();
        trip.hold=false;
        if(!trip.free)ClearRoute();
        trip.order=FlightMode.Hover;
        trip.reverse=true;
    }
    private bool HookupValid()
    {
        if(line==LiftJob.Rescue)return CanHoist(rider) && rider.Position==lineCell &&
            (trip.waitId<0 || rider.Downed || rider.CurJob?.loadID==trip.waitId);
        if(line==LiftJob.Hook)return CanHook(pickup) && pickup.Position==lineCell && pickup.Rotation==podFacing;
        if(line==LiftJob.Lower)return trip.fastRope?CanFastRope(rider,lineCell):CanLower(rider,lineCell);
        return line==LiftJob.Release && CanRelease(lineCell,podFacing);
    }
    private bool HandOver()
    {
        switch(line){
            case LiftJob.Rescue:
                SetGroundPose();
                return LiftRider();
            case LiftJob.Lower:return DeliverRider();
            case LiftJob.Hook:return Hook(pickup);
            case LiftJob.Release:return SetPod(lineCell,podFacing);
            default:return false;
        }
    }

    private void MoveToWinch()
    {
        float t=PayOut(Math.Min(lineTicks,trip.Duration-lineTicks)/(float)trip.approach);
        // Use the physical coordinates for targeting, selection, dust and
        // the shadow throughout. Do not accumulate rounding on the return.
        var position=t<=0f?trip.origin:t>=1f?trip.station:Vector3.Lerp(trip.origin,trip.station,t);
        vx=position.x-east;vz=position.z-north;
        east=position.x;north=position.z;
        yaw=trip.startYaw+Mathf.DeltaAngle(trip.startYaw,trip.finalYaw)*t;
        if(t>=1f)yaw=trip.finalYaw;
        var face=FlightView;
        if(Rotation!=face)Rotation=face;
        var cell=position.ToIntVec3();
        if(cell!=Position)Position=cell;
    }

    partial void TickCable()
    {
        if(!CableBusy)return;
        // Pre-animation saves did not transfer anything before the last
        // tick. Restart just the pending move, without cloning any load.
        if(trip==null){StartTrip(line);return;}
        if(trip.reverse){
            if(lineTicks>0)lineTicks--;
        }else AdvanceWinch();
        if(!trip.free)MoveToWinch();
        else if(mode==FlightMode.Hover)BrakeWithLoad();
        if(CanRewind && (lineTicks==trip.FirstLine || lineTicks==trip.Transfer ||
             (lineTicks>trip.FirstLine && lineTicks%12==0))){
            if(!HookupValid() || (lineTicks==trip.Transfer && !HandOver())){
                string problem=line==LiftJob.Release?DeliveryProblem(lineCell,podFacing,false):null;
                RewindLift();
                Reject(problem!=null?"Reeling in. "+problem:"Lift stopped. The load, landing site or cable path changed.");
            }else if(lineTicks==trip.Transfer){
                trip.attached=true;
                if(trip.fastRope)NextOnRope();
            }
        }
        if(trip.fastRope && trip.reverse && lineTicks==trip.FirstLine-WinchTrip.StepOut)NextOnRope();
        if(trip.order!=FlightMode.Hover && CanLeaveSite)LeaveLiftSite();
        if(!trip.fastRope)SwingTick();
        if(trip.free){
            // A new flight order replaces the automatic return leg. Keep
            // enough time for the rail and door to retract at either end.
            if(trip.reverse?lineTicks<=trip.approach-17:lineTicks>=trip.Return+17)FinishLift();
        }else if(lineTicks>=trip.Duration || (trip.reverse && lineTicks<=0))FinishLift();
    }
}
