using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace LowSkies;

public sealed partial class Helicopter
{
    // A heading belongs to a particular destination. A plain click lets the
    // pilot face the direction of travel. Never turn a waypoint into a land order.
    private sealed class Waypoint : IExposable
    {
        public IntVec3 cell;
        public int heading;
        public void ExposeData()
        {
            Scribe_Values.Look(ref cell,"cell",IntVec3.Invalid);
            Scribe_Values.Look(ref heading,"heading",-1);
        }
    }

    private int arrivalHeading=-1;
    private List<Waypoint> waypoints;
    private bool moveAfterClimb;
    private void SaveRoute()
    {
        Scribe_Values.Look(ref moveAfterClimb,"lsMoveAfterClimb");
        Scribe_Values.Look(ref arrivalHeading,"lsArrivalHeading",-1);
        Scribe_Collections.Look(ref waypoints,"lsWaypoints",LookMode.Deep);
    }
    private void ClearRoute()
    {
        arrivalHeading=-1;
        waypoints?.Clear();
        moveAfterClimb=false;
    }

    internal string SteeringProblem => CanSteer?null:
        forced || mode==FlightMode.Crashing?$"Emergency descent ({EmergencyText}).":
        CheckingFlight?"Checking flight controls.":
        CableBusy?"Wait for the winch to line up or finish.":"Wait for takeoff or landing to finish.";

    internal bool FlyOrder(IntVec3 target,int heading,bool append)
    {
        if(!CanAcceptMove || !Inside(target))return false;
        // A pickup can be waiting for line clearance before it enters Transit.
        if(append && (moveAfterClimb || mode==FlightMode.Transit || trip is {order:FlightMode.Transit})){
            (waypoints??=new()).Add(new Waypoint{cell=target,heading=heading});
            return true;
        }
        // Like VF, let a facing order on the current cell turn in place.
        // This also makes the requested landing direction available while
        // paused, without a one-tick route or any drift toward the center.
        if(HoverReady && target==Position){
            if(heading>=0)arrivalHeading=heading;
            return true;
        }
        if(CableBusy){
            if(!SteerWithLoad(FlightMode.Transit,target))return false;
        }else{
            destination=target;
            if(mode!=FlightMode.Lifting)mode=FlightMode.Transit;
        }
        ClearRoute();
        moveAfterClimb=mode==FlightMode.Lifting;
        arrivalHeading=heading;
        return true;
    }

    internal bool CanAcceptMove=>CanSteer || (mode==FlightMode.Lifting && !forced && !CheckingFlight);

    private void ResumeAfterClimb()
    {
        mode=moveAfterClimb && Inside(destination)?FlightMode.Transit:FlightMode.Hover;
        moveAfterClimb=false;
    }

    private void NextWaypoint()
    {
        if(waypoints is {Count:>0}){
            Waypoint next=waypoints[0];
            waypoints.RemoveAt(0);
            if(next!=null && Inside(next.cell)){
                destination=next.cell;
                arrivalHeading=next.heading;
                return;
            }
            ClearRoute();
        }
        mode=FlightMode.Hover;
    }

    private void DrawRoute()
    {
        if(!moveAfterClimb && mode!=FlightMode.Transit && trip is not {order:FlightMode.Transit})return;
        IntVec3 from=trip is {order:FlightMode.Transit}?trip.goal:destination;
        if(!Inside(from))return;
        if(arrivalHeading>=0)GenDraw.DrawArrowRotated(from.ToVector3Shifted(),arrivalHeading,true);
        if(waypoints==null)return;
        foreach(var next in waypoints){
            if(next==null || !Inside(next.cell))break;
            GenDraw.DrawLineBetween(from.ToVector3Shifted(),next.cell.ToVector3Shifted());
            if(next.heading>=0)GenDraw.DrawArrowRotated(next.cell.ToVector3Shifted(),next.heading,true);
            from=next.cell;
        }
    }
}
