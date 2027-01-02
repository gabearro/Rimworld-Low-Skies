using RimWorld;
using UnityEngine;
using Verse;

namespace LowSkies;

public sealed partial class Helicopter
{
    // Fly/Orbit can be queued while the hook is descending. The pilot
    // stays over the site until the sling is tight and the load has risen.
    private bool CanMoveOnLine=>trip!=null && (trip.free || trip.order!=FlightMode.Hover || (!trip.reverse &&
        (trip.picking ? (trip.hold || lineTicks>=trip.FirstLine) && lineTicks<trip.Top :
                        !trip.attached && lineTicks>=(trip.fastRope?trip.approach:trip.FirstLine))));
    private bool CanLeaveSite=>trip.fastRope?trip.reverse && lineTicks<=trip.approach-4:
        LoadOnWire && (trip.picking?lineTicks>=trip.Haul:trip.reverse)
        && WireLength<=(trip.pod?.62f:.73f);
    public bool CanHoldWinch=>trip is {picking:true,reverse:false,clearanceStop:false} &&
        (trip.hold || lineTicks<trip.Haul || WireLength>.14f);
    public bool WinchHeld=>trip?.hold==true;
    // Helicopters can translate sideways or backward. The nose and
    // intended destination are both poor proxies for current travel.
    private static readonly string[] TravelBearings={"N","NE","E","SE","S","SW","W","NW"};
    private bool MovingLoad=>trip is {free:true} && LoadOnWire && WireLength>.015f && vx*vx+vz*vz>.000004f;
    private float TravelAngle=>Mathf.Atan2(vx,vz)*Mathf.Rad2Deg;
    private string TravelStatus=>!MovingLoad?"Hover":
        (mode==FlightMode.Hover?"Braking ":mode==FlightMode.Orbit?"Orbit ":"Flying ")+TravelBearings[Mathf.RoundToInt(TravelAngle/45f)&7];
    public bool SetWinchHeld(bool hold)
    {
        if(!CanHoldWinch)return false;
        // At .425 of the hoisting interval, 60% of the cable is still
        // out. A late hold needs four ticks of travel to slow the drum.
        if(hold && !trip.hold)
            trip.holdTick=Mathf.Max(trip.Haul+Mathf.CeilToInt(.425f*trip.up),lineTicks+4);
        trip.hold=hold;
        return true;
    }
    private bool LinePaused=>trip is {hold:true,picking:true,attached:true,reverse:false} &&
        lineTicks>=trip.holdTick;

    private void AdvanceWinch()
    {
        if(!trip.picking || lineTicks<trip.Haul || lineTicks>=trip.Top){lineTicks++;return;}
        if(LinePaused)return;
        float gap=trip.holdTick-lineTicks-trip.spoolFraction;
        float desired=trip.hold?Mathf.Sqrt(Mathf.Max(0f,gap*.25f)):1f;
        trip.spoolRate=Mathf.Min(1f,Mathf.Min(trip.spoolRate+.125f,desired));
        if(trip.hold && gap<=trip.spoolRate){
            lineTicks=trip.holdTick;
            trip.spoolRate=trip.spoolFraction=0f;
            return;
        }
        trip.spoolFraction+=trip.spoolRate;
        if(trip.spoolFraction>=1f){trip.spoolFraction-=1f;lineTicks++;}
        if(lineTicks==trip.Top)trip.spoolFraction=0f;
    }

    private bool SteerWithLoad(FlightMode next,IntVec3 goal,float distance=14f,bool turnRight=true)
    {
        if(!CanMoveOnLine)return false;
        // A divert supersedes the rest of the roster, never the rider's
        // physical handoff. A pickup still reels in, a delivery reverses.
        squad=null;
        // A delivery is only committed at the ground handoff. If the
        // pilot diverts earlier, haul the passenger or pod back up.
        if(!trip.picking && !trip.reverse)AbortHoist();
        trip.order=next;
        trip.goal=goal;
        trip.circle=distance;
        trip.clockwise=turnRight;
        if(trip.free || CanLeaveSite)LeaveLiftSite();
        return true;
    }

    private void LeaveLiftSite()
    {
        if(!trip.free){
            trip.departureLift=VisualLift;
            trip.free=true;
        }
        if(trip.order==FlightMode.Orbit)SetOrbit(trip.goal,trip.circle,trip.clockwise);
        else{destination=trip.goal;mode=FlightMode.Transit;}
        trip.order=FlightMode.Hover;
    }

    // Accelerations in cells/tick². Keep the nose steady while translating
    // so the right-hand rail and the four freight locks stay over the load.
    private float LoadAcceleration=>!trip.pod?.00145f:Mathf.Lerp(.00102f,.00072f,
        Pod?.LoadFraction??0f);

    private void BrakeWithLoad()
    {
        if(vx==0f && vz==0f)return;
        Translate(Vector2.MoveTowards(new Vector2(vx,vz),Vector2.zero,LoadAcceleration));
        if(mode==FlightMode.Hover)destination=Position;
    }

    private bool BlocksLine(IntVec3 cell)
    {
        if(!cell.InBounds(Map) || cell.Fogged(Map) || cell.Roofed(Map))return true;
        var list=cell.GetThingList(Map);
        for(int i=0;i<list.Count;i++){
            var thing=list[i];
            if(thing==this)continue;
            if(thing is Plant tree && tree.def.plant.IsTree || thing is Building && thing.def.fillPercent>=.7f)
                return true;
        }
        return false;
    }

    private bool WouldClip(Vector3 point)
    {
        if(!trip.pod || Pod==null)return BlocksLine(point.ToIntVec3());
        // The pod centre can straddle cell boundaries on the even axis.
        // Check the whole swept footprint, including both partial cells.
        var size=Spec.podSpan;
        float w=(podFacing.IsHorizontal?size.y:size.x)*.5f;
        float d=(podFacing.IsHorizontal?size.x:size.y)*.5f;
        int right=Mathf.FloorToInt(point.x+w-.0001f),top=Mathf.FloorToInt(point.z+d-.0001f);
        for(int x=Mathf.FloorToInt(point.x-w);x<=right;x++)
        for(int z=Mathf.FloorToInt(point.z-d);z<=top;z++)
            if(BlocksLine(new IntVec3(x,0,z)))return true;
        return false;
    }

    // Look ahead through the projected stopping distance plus swing room.
    // Brake and recover the line before continuing on the same route.
    private bool NeedLineClearance(Vector2 dir)
    {
        if(trip.clearanceStop)return true;
        if(WireLength<.10f || !LoadOnWire)return false;
        var v=new Vector3(vx,0f,vz);
        var path=(v.sqrMagnitude>.00001f?v.normalized:new Vector3(dir.x,0f,dir.y));
        float distance=v.sqrMagnitude/(2f*LoadAcceleration)+(trip.pod?.98f:1.55f);
        var start=MovingFoot;
        var offset=PendulumOffset;
        // Look along both tracks. A passenger trailing the helicopter
        // can overtake the hook when the pilot brakes.
        IntVec3 previous=IntVec3.Invalid;
        for(float t=0f;t<=distance+.45f;t+=.45f){
            var point=start+path*Mathf.Min(t,distance);
            if(WouldClip(point))return RecoverLine();
            var weight=point+offset;
            if(!trip.pod && (weight.ToIntVec3()==point.ToIntVec3() || weight.ToIntVec3()==previous))continue;
            if(WouldClip(weight))return RecoverLine();
            previous=weight.ToIntVec3();
        }
        return false;
    }
    private bool RecoverLine()
    {
        trip.hold=false;
        trip.clearanceStop=true;
        return true;
    }

    // Integrate the unit direction n of the cable in the frame of the
    // aircraft. Only the tangent component of gravity, draught and -a
    // changes its angle. d(n)/dt remains perpendicular to n. Everything
    // runs on game ticks so pausing, drawing and time speed are independent.
    private void SwingTick()
    {
        const float hz=60f,dt=1f/hz;
        var speed=new Vector3(vx*hz,0f,vz*hz);
        var pivot=Vector3.ClampMagnitude((speed-trip.previousSpeed)*hz,8f);
        trip.previousSpeed=speed;
        float f=WireLength;
        if(!LoadOnWire || f<=.001f || f>=.999f){
            trip.direction=Vector3.down;
            trip.velocity=Vector3.zero;
            trip.length=0f;
            return;
        }

        // Include the distance from the hook to the centre of mass. A
        // shorter rope gives a quicker swing. Four lines damp the crate.
        float length=(trip.pod?.54f:1.03f)+4.65f*f;
        float change=trip.length==0f?0f:(length-trip.length)*hz;
        trip.length=length;
        float wind=Mathf.Clamp(Map.windManager.WindSpeed,0f,2f);
        float phase=(Find.TickManager.TicksGame+thingIDNumber%143)*.068f;
        var gust=new Vector3(Mathf.Sin(phase*.51f)*(.38f+.16f*wind)+Mathf.Sin(phase*1.73f)*.16f,
            0f,Mathf.Cos(phase*.83f)*(.24f+.1f*wind));
        var force=Vector3.down*9.81f-pivot+(trip.pod?.46f:1f)*gust-speed*(trip.pod?.13f:.26f);
        var n=trip.direction;
        var v=trip.velocity;
        // Reel-in would amplify angular speed as 1/L². The fairlead
        // progressively damps the last metre before catching the load.
        float damping=(trip.pod?2.16f:1.24f)+Mathf.Max(-.64f,2f*change/length);
        v+=((force-n*Vector3.Dot(force,n))/length-damping*v)*dt;
        n=(n+v*dt).normalized;
        float limit=trip.pod?.26f:.54f;
        var horizontal=new Vector3(n.x,0f,n.z);
        if(horizontal.sqrMagnitude>limit*limit){
            var radial=horizontal.normalized;
            n=radial*limit+Vector3.down*Mathf.Sqrt(1f-limit*limit);
            var outward=(radial-n*Vector3.Dot(radial,n)).normalized;
            v-=outward*Mathf.Max(0f,Vector3.Dot(outward,v));
        }
        trip.direction=n;
        trip.velocity=v-n*Vector3.Dot(v,n);
    }

    // Project the same world-space pendulum onto the map and onto the
    // oblique airborne sprite. The shortened vertical reach raises the
    // load as it swings out. The ground shadow stays at its real X/Z.
    // The widened box is guided straight for the last part of the lift
    // so its near corners cannot swing into the cab or landing gear.
    private float EndDamping=>Ease(Mathf.Min(WireLength/(trip.pod?.275f:.20f),(1f-WireLength)*5f));
    private float Swing=>trip==null?0f:Mathf.Atan2(trip.direction.x,-trip.direction.y)*EndDamping;
    private Vector3 PendulumOffset=>new Vector3(trip.direction.x,0f,trip.direction.z)*(trip.length*EndDamping);
    private Vector3 ProjectedSway=>PendulumOffset+Vector3.forward*((1f+trip.direction.y)*trip.length*.84f*EndDamping);
    private Vector3 MovingFoot=>trip.foot+(trip.free?GroundCenter-trip.station:Vector3.zero);
    private Vector3 WireFoot=>MovingFoot+Vector3.forward*(trip.free?VisualLift-trip.departureLift:0f);
}
