using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using SmashTools;
using SmashTools.Performance;
using UnityEngine;
using Vehicles;
using Verse;

namespace LowSkies;

public enum FlightMode { Parked, Lifting, Hover, Transit, Orbit, Approach, Landing, Crashing }

public sealed partial class Helicopter
{
    private const int ClimbTicks=105, SettleTicks=90;
    private const float Tau=2f*Mathf.PI;
    private FlightMode mode;
    private int stageTicks;
    private bool forced, lowFuelWarned, clockwise=true;
    private float east, north, vx, vz, yaw, orbitPhase, radius=14;
    private IntVec3 destination=IntVec3.Invalid, home=IntVec3.Invalid;
    private Rot4 padFacing=Rot4.North;

    public FlightMode Mode => mode;
    public bool Airborne => mode!=FlightMode.Parked;
    public bool InFlightControl => mode is FlightMode.Hover or FlightMode.Transit or FlightMode.Orbit or FlightMode.Approach;
    public bool InMotion => vx*vx+vz*vz > .00012f;
    public float Heading => Airborne ? yaw : Rotation.AsAngle;
    public int Border => def.size.z/2;
    public bool CanSteer => InFlightControl && !forced && !CheckingFlight && (!CableBusy || CanMoveOnLine);
    public float Height => mode switch {
        FlightMode.Parked => 0,
        FlightMode.Crashing => fall?.Height??0f,
        FlightMode.Lifting => Mathf.SmoothStep(0f,1f,Mathf.Clamp01((stageTicks-31f)/(ClimbTicks-31f))),
        FlightMode.Landing => Mathf.SmoothStep(1f,0f,Mathf.Clamp01(stageTicks/(SettleTicks*.81f))),
        _ => 1f
    };
    public Vector3 GroundCenter => Airborne ? new Vector3(east,0f,north) : Position.ToVector3Shifted();
    public override Vector3 DrawPos => !Airborne ? base.DrawPos : new Vector3(east,AltitudeLayer.Skyfaller.AltitudeFor(),north + VisualLift);
    // Mouse selection and brackets must follow the raised hull. Vehicle
    // pathing, targeting distance, fuel and touchdown keep their ground cells.
    public override CellRect? CustomRectForSelector=>Airborne && Spawned?
        GenAdj.OccupiedRect(DrawPos.ToIntVec3(),FlightView,def.size):base.CustomRectForSelector;
    public override int UpdateRateTicks => Airborne ? 1 : base.UpdateRateTicks;
    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref mode,"lsFlight",FlightMode.Parked);
        Scribe_Values.Look(ref stageTicks,"lsStage");
        Scribe_Values.Look(ref east,"lsEast");
        Scribe_Values.Look(ref north,"lsNorth");
        Scribe_Values.Look(ref vx,"lsVX");
        Scribe_Values.Look(ref vz,"lsVZ");
        Scribe_Values.Look(ref yaw,"lsYaw");
        Scribe_Values.Look(ref radius,"lsRadius",14f);
        Scribe_Values.Look(ref orbitPhase,"lsPhase");
        Scribe_Values.Look(ref clockwise,"lsClockwise",true);
        Scribe_Values.Look(ref destination,"lsDest",IntVec3.Invalid);
        Scribe_Values.Look(ref home,"lsHome",IntVec3.Invalid);
        Scribe_Values.Look(ref padFacing,"lsPad",Rot4.North);
        Scribe_Values.Look(ref forced,"lsForced");
        Scribe_Values.Look(ref lowFuelWarned,"lsLowFuel");
        SaveFlightCheck();
        SaveDescent();
        SaveAmmoTargets();
        SaveEquipment();
        SaveCabin();
        SaveCable();
    }
    private bool waitingForStructures;
    public override void SpawnSetup(Map map,bool respawningAfterLoad)
    {
        base.SpawnSetup(map,respawningAfterLoad);
        RefreshExposure();
        if(!Airborne){padFacing=Rotation;return;}
        if(respawningAfterLoad && !forced)dutyPilot=SeatedPilot(GetHandler("pilot"));
        ReleaseGround();
        if(respawningAfterLoad){
            // Map.FinalizeLoading places pawns before buildings. An impassable
            // building under any pawn in the thing grid would be refunded.
            // Keep this aircraft in all save and ownership lists, but restore
            // its grid entry only once every structure has been re-created.
            var cell=GroundCenter.ToIntVec3();
            if(Inside(cell) && Position!=cell)Position=cell;
            map.thingGrid.Deregister(this);
            waitingForStructures=true;
        }
    }
    public override void PostMapInit()
    {
        if(waitingForStructures && Spawned){
            waitingForStructures=false;
            Map.thingGrid.Register(this);
        }
        if(!Airborne)base.PostMapInit();
        else if(Spawned)StartRotors();
    }
    private void ReleaseGround()
    {
        Map.GetDetachedMapComponent<VehiclePositionManager>().ReleaseClaimed(this);
        Map.GetComponent<ListerVehiclesRepairable>()?.NotifyVehicleDespawned(this);
        var reservations=Map.GetComponent<VehicleReservationManager>();
        reservations?.ClearReservedFor(this);
        reservations?.RemoveAllListerFor(this);
    }
    public override void Notify_TookDamage()
    {
        base.Notify_TookDamage();
        if (Airborne && Spawned) Map.GetComponent<ListerVehiclesRepairable>()?.NotifyVehicleDespawned(this);
    }
    public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
        => Airborne ? Enumerable.Empty<FloatMenuOption>() : base.GetFloatMenuOptions(selPawn);

    public string LiftProblem()
    {
        if(!Spawned || Airborne || CompVehicleLauncher.inFlight) return "Land first.";
        if(Refitting)return RefitLock;
        if(Faction!=Faction.OfPlayer) return "The helicopter is not under colony control.";
        if(Map.designationManager.DesignationOn(this,DesignationDefOf.Deconstruct)!=null)return "Cancel deconstruction first.";
        if(GetHandler("pilot")?.RoleFulfilled!=true) return "Board a conscious pilot first.";
        if(!CompVehicleLauncher.CanLaunchWithCargoCapacity(out var reason)) return reason;
        if(GetStatValue(VehicleStatDefOf.FlightControl)<=0f) return "Repair the flight controls.";
        if(CompFueledTravel.Fuel<Spec.fuelPerSecond*8f) return "Load enough chemfuel for takeoff and landing.";
        if(!cargoToLoad.NullOrEmpty())return "Finish or cancel cargo loading.";
        if(AirframeHazard() is {} hazard)return hazard;
        if(CanPaintNow) return "Finish or cancel painting first.";
        if(!Inside(Position))return "The airframe needs clearance from the map edge.";
        foreach (var c in this.OccupiedRect())
            if(c.Roofed(Map)) return "Clear the roof over the entire helicopter.";
        return null;
    }
    public bool Lift()
    {
        string why=LiftProblem();
        if(why!=null){Reject(why);return false;}
        home=destination=Position;
        east=Position.x+.5f; north=Position.z+.5f; yaw=Rotation.AsAngle; padFacing=Rotation;
        vx=vz=0; stageTicks=0; lowFuelWarned=forced=false;
        ClearFlightCheck();
        mode=FlightMode.Lifting;
        StartRotors();
        ResetIdleTicks();
        ReleaseGround();
        return true;
    }
    private void StartRotors()
    {
        UpdateFogOverlap();
        if(Spec.rotorSound!=null)sustainers.Spawn(this,Spec.rotorSound);
    }
    // Fog is drawn above normal flyovers. Lift just the aircraft past that
    // layer when crossing a ridge. Never unfog the cell or reveal its contents.
    private bool crossesFog;
    private void UpdateFogOverlap()
    {
        crossesFog=false;
        var area=CellRect.CenteredOn(DrawPos.ToIntVec3(),Border+3).ClipInsideMap(Map);
        foreach(var c in area)
            if(c.Fogged(Map)){crossesFog=true;break;}
    }
    private void Reject(string reason)
    {
        if(Spawned && Faction==Faction.OfPlayer)
            Messages.Message(LabelShortCap+" — "+reason,this,MessageTypeDefOf.RejectInput,false);
    }
    private void Warn(string message)
    {
        if(Spawned && Faction==Faction.OfPlayer)
            Messages.Message(LabelShortCap+" — "+message,this,MessageTypeDefOf.CautionInput);
    }
    public bool Inside(IntVec3 c,int extra=0)
    {
        int pad=Border+extra;
        return Spawned && c.IsValid && c.x>=pad && c.z>=pad && c.x<Map.Size.x-pad && c.z<Map.Size.z-pad;
    }
    public bool CanSetDown(IntVec3 where,Rot4 facing)
        =>Spawned && ClearFootprint(Map,where,facing);

    private bool ClearFootprint(Map map,IntVec3 where,Rot4 facing,bool avoidFire=true)
    {
        if(!where.InBounds(map) || where.DistanceToEdge(map)<Border)return false;
        VehiclePositionManager claims=map.GetDetachedMapComponent<VehiclePositionManager>();
        foreach(var c in GenAdj.OccupiedRect(where,facing,def.size))
        {
            if(c.Fogged(map)||c.Roofed(map))return false;
            var terrain=c.GetTerrain(map);
            if(terrain==null||terrain.passability==Traversability.Impassable||(!Spec.amphibious && terrain.IsWater))return false;
            var claimant=claims.ClaimedBy(c);
            if(claimant!=null && claimant!=this)return false;
            var list=map.thingGrid.ThingsListAtFast(c);
            for(int i=0;i<list.Count;i++)
            {
                var t=list[i];if (t==this)continue;
                if(t is Pawn || t is Blueprint || t is Frame || (avoidFire && SurfaceFire.OnPad(t,this)) ||
                   t.def.passability==Traversability.Impassable ||
                   (t is Building && t.def.fillPercent>.15f) || (t is Plant plant && plant.def.plant.IsTree))return false;
            }
        }
        return true;
    }
    public bool FlyTo(IntVec3 target)
    {
        if(!CanSteer || !Inside(target))return false;
        if(CableBusy)return SteerWithLoad(FlightMode.Transit,target);
        destination=target;mode=FlightMode.Transit;return true;
    }
    public bool Orbit(IntVec3 center,float distance=14,bool turnRight=true)
    {
        if(!CanSteer||!Inside(center))return false;
        int available=Math.Min(Math.Min(center.x,Map.Size.x-1-center.x),Math.Min(center.z,Map.Size.z-1-center.z))-Border;
        if(available<6)return false;
        float desired=Mathf.Clamp(distance,6,Mathf.Min(25,available));
        if(CableBusy)return SteerWithLoad(FlightMode.Orbit,center,desired,turnRight);
        return SetOrbit(center,desired,turnRight);
    }
    private bool SetOrbit(IntVec3 center,float desired,bool turnRight)
    {
        radius=desired;
        clockwise=turnRight;
        orbitPhase=Mathf.Atan2(north-center.z-.5f,east-center.x-.5f);
        destination=center;mode=FlightMode.Orbit;return true;
    }
    public bool Hold()
    {
        if(!CanSteer)return false;
        if(CableBusy){
            trip.order=FlightMode.Hover;
            if(trip.free){mode=FlightMode.Hover;destination=Position;}
            return true;
        }
        destination=Position;mode=FlightMode.Hover;vx=vz=0;return true;
    }
    public bool LandAt(IntVec3 target,Rot4 facing)
    {
        if(CableBusy || !CanSteer || !CanSetDown(target,facing))return false;
        padFacing=facing;destination=target;mode=FlightMode.Approach;return true;
    }

    private bool TryEmergencySite(IntVec3 cell)
    {
        if(!Inside(cell))return false;
        if(!CanSetDown(cell,padFacing)){
            var alternate=padFacing.IsHorizontal ? Rot4.North : Rot4.East;
            if(!CanSetDown(cell,alternate))return false;
            padFacing=alternate;
        }
        destination=cell;
        return true;
    }
    private bool FindClearPad()
    {
        // Try nearby ground first, then the original pad. A flight may have
        // crossed deep water while its pad became blocked. Expand the search
        // only in this case, and never force-spawn over a building or pawn.
        const int nearby=25;
        foreach(var cell in GenRadial.RadialCellsAround(Position,nearby,true))
            if(TryEmergencySite(cell))return true;
        if(TryEmergencySite(home))return true;
        // Sixteen cells is just inside the square inscribed in the search
        // circle. Outside it scan the perimeter of successive squares.
        int limit=Math.Max(Math.Max(Position.x,Map.Size.x-1-Position.x),
                           Math.Max(Position.z,Map.Size.z-1-Position.z));
        for(int r=17;r<=limit;r++)
            foreach(var cell in CellRect.CenteredOn(Position,r).EdgeCells)
                if(cell.DistanceToSquared(Position)>nearby*nearby && TryEmergencySite(cell))return true;
        return false;
    }
    private void Autorotate()
    {
        forced=true;CancelCable();CeaseFire();
        if(FindClearPad()) mode=FlightMode.Approach;
        else {mode=FlightMode.Hover;vx=vz=0;destination=IntVec3.Invalid;}
    }
    private void FinishLanding()
    {
        if(!CanSetDown(destination,padFacing))
        {
            if(forced)Autorotate();else {mode=FlightMode.Hover;Reject("Landing site blocked. Holding position.");}
            return;
        }
        ParkAtDestination();
    }
    // Normal landings recheck the selected pad above. A crash has already
    // resolved contact and cannot circle back for another approach.
    private void ParkAtDestination()
    {
        bool normalTouchdown=!forced && emergency==FlightFault.None;
        Rotation=padFacing;mode=FlightMode.Parked;stageTicks=0;forced=false;vx=vz=0f;
        dutyPilot=null;
        ShutCabin();
        if(Spec.rotorSound!=null)sustainers.EndAll(Spec.rotorSound);
        DrawTracker.overlayRenderer.SetAcceleration(0f);
        DrawTracker.tweener.ResetTweenedPosToRoot();
        vehiclePather.ResetToCurrentPosition();
        ReclaimPosition();
        ResetIdleTicks();
        Map.GetComponent<ListerVehiclesRepairable>()?.NotifyVehicleSpawned(this);
        CeaseFire();
        if(normalTouchdown)SupplyOnLanding();
    }
    private void MoveFlight()
    {
        if(!Inside(destination)){mode=FlightMode.Hover;vx=vz=0;return;}
        float step=(forced?Spec.mapSpeed:LocalSpeed)/60f;
        bool slung=trip is {free:true};
        if(slung)step*=trip.pod?.41f:.45f;
        float acceleration=slung?LoadAcceleration:step/22f;
        float tx=destination.x+.5f,tz=destination.z+.5f;
        if(mode==FlightMode.Orbit)
        {
            float dx=east-tx,dz=north-tz;
            if(Mathf.Abs(Mathf.Sqrt(dx*dx+dz*dz)-radius)<2.1f){
                orbitPhase+=step/radius*(clockwise?-1:1);
                if(orbitPhase>Tau)orbitPhase-=Tau;if(orbitPhase< -Tau)orbitPhase+=Tau;
            }
            float ahead=orbitPhase+(clockwise?-1f:1f)*.10f;
            tx+=Mathf.Cos(ahead)*radius;tz+=Mathf.Sin(ahead)*radius;
        }
        float x=tx-east,z=tz-north;
        float range=Mathf.Sqrt(x*x+z*z);
        if(mode!=FlightMode.Orbit && (slung?range<.0025f && vx*vx+vz*vz<.000010f:
                                      range<Mathf.Max(.035f,step*.5f)))
        {
            east=tx;north=tz;Position=destination;vx=vz=0;
            if(mode==FlightMode.Approach)
            {
                if(!CanSetDown(destination,padFacing))
                {
                    if(forced)Autorotate();else {mode=FlightMode.Hover;Reject("The site is no longer clear. Holding position.");}
                    return;
                }
                mode=FlightMode.Landing;stageTicks=0;CeaseFire();
            }
            else mode=FlightMode.Hover;
            return;
        }
        var dir=new Vector2(x,z).normalized;
        if(slung && NeedLineClearance(dir)){BrakeWithLoad();return;}
        float speed=mode==FlightMode.Orbit?step:Mathf.Min(step,Mathf.Sqrt(2*(slung?acceleration*.9f:step/24f)*range));
        var v=Vector2.MoveTowards(new Vector2(vx,vz),dir*speed,acceleration);
        Translate(v);
    }
    private void Translate(Vector2 v)
    {
        vx=v.x;vz=v.y;
        east=Mathf.Clamp(east+vx,Border+.5f,Map.Size.x-Border-.5f);
        north=Mathf.Clamp(north+vz,Border+.5f,Map.Size.z-Border-.5f);
        // Keep the pawn in the map's real thing grid. Hits, fog and range checks
        // follow its moving cell. VF ground path claims stay released until landing.
        Position=new IntVec3(Mathf.FloorToInt(east),0,Mathf.FloorToInt(north));
    }
    private void FaceFlight()
    {
        // Yaw is independent of the velocity vector. A pilot can point a
        // fixed rocket rail at the target without breaking a circle or
        // replacing the player's fly-to order.
        if(!PointRocketRail() && InMotion)
            yaw=Mathf.MoveTowardsAngle(yaw,Mathf.Atan2(vx,vz)*Mathf.Rad2Deg,3.8f);
        var facing=Rot4.FromAngleFlat(yaw);
        if(facing!=Rotation && Mathf.Abs(Mathf.DeltaAngle(Rotation.AsAngle,yaw))>51f)Rotation=facing;
    }

    protected override void Tick()
    {
        base.Tick();
        Pod?.Hold.innerContainer.DoTick();
        if(!Spawned || Destroyed)return;
        if(!Airborne){ParkedTick();return;}
        ResetIdleTicks();
        if(!forced)
        {
            CompFueledTravel.ConsumeFuel(Spec.fuelPerSecond/60f);
            CheckFlight();
            if(!forced && !lowFuelWarned && CompFueledTravel.Fuel<Spec.fuelPerSecond*22f)
            {lowFuelWarned=true;Warn("Low fuel. Land soon.");}
        }
        // A second hit can turn even an orderly forced approach into a crash.
        if(forced && mode!=FlightMode.Crashing && Height>.01f){
            var broken=BrokenLift();
            if(broken!=FlightFault.None)BeginDescent(broken);
        }
        if(mode==FlightMode.Crashing){TickDescent();return;}
        if(forced && mode==FlightMode.Hover && this.IsHashIntervalTick(120))Autorotate();
        float spin=17f;
        if(!CheckingFlight)switch(mode)
        {
            case FlightMode.Lifting:
                spin*=Mathf.Clamp01(++stageTicks/65f);
                if(stageTicks>=ClimbTicks){mode=FlightMode.Hover;stageTicks=0;}
                break;
            case FlightMode.Landing:
                spin*=Mathf.Clamp01((SettleTicks-++stageTicks)/42f);
                yaw=Mathf.MoveTowardsAngle(yaw,padFacing.AsAngle,4.2f);
                if(stageTicks>=SettleTicks){FinishLanding();return;}
                break;
            case FlightMode.Transit:
            case FlightMode.Orbit:
            case FlightMode.Approach: MoveFlight();break;
        }
        if(!CheckingFlight && InFlightControl){
            if(!forced && CableBusy)TickCable();
            else FaceFlight();
        }
        DrawTracker.overlayRenderer.SetAcceleration(spin);
        TickCabin();
        if(this.IsHashIntervalTick(6))UpdateFogOverlap();
        RotorWash(spin/17f);
        if(!forced && !CheckingFlight && InFlightControl)TickEquipment();
    }
    partial void ParkedTick();
    partial void SaveEquipment();
    partial void SaveCable();
    partial void TickCable();
    partial void CancelCable();
    partial void TickEquipment();
    partial void CeaseFire();

    private Rot4 FlightView=>Rot4.FromAngleFlat(yaw);
    public override void DynamicDrawPhaseAt(DrawPhase phase,Vector3 drawLoc,bool flip=false)
    {
        if(!Airborne){base.DynamicDrawPhaseAt(phase,drawLoc,flip);if(phase==DrawPhase.Draw)DrawAttachments(drawLoc,false);return;}
        Vector3 p=DrawPos;
        if(crossesFog)p.y=AltitudeLayer.Silhouettes.AltitudeFor();
        if(phase==DrawPhase.Draw){
            if(mode==FlightMode.Crashing && fall?.Touched==true)DrawSlide();
            DrawFlightShadow();
        }
        // A straight lift must keep the same oblique silhouette as a parked
        // vehicle. Draw the closest view and add just the residual heading.
        var view=FlightView;
        DrawTracker.DynamicDrawPhaseAt(phase,in p,view,Mathf.DeltaAngle(view.AsAngle,yaw));
        if(phase==DrawPhase.Draw){DrawAttachments(p,true);DrawCable(p);}
    }
    partial void DrawAttachments(Vector3 center,bool flying);
    partial void DrawFlightShadow();
    partial void DrawCable(Vector3 center);
}
