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
        this.VehicleRect(DrawPos.ToIntVec3(),FlightView):base.CustomRectForSelector;
    public override int UpdateRateTicks => Airborne ? 1 : base.UpdateRateTicks;
    public override void ExposeData()
    {
        // VF may have dropped a fitted gun since the last parked tick.
        // Releasing its magazine must precede Pawn's inventory serialization.
        if(Scribe.mode==LoadSaveMode.Saving && stations!=null && inventory!=null)
            for(int i=0;i<MountCount;i++)Synchronize(i);
        base.ExposeData();
        ReadOldDoorSeats();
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
        SaveRoute();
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
        RegisterArmamentEvents();
        RefreshExposure();
        if(!Airborne){padFacing=Rotation;return;}
        if(respawningAfterLoad && !forced)dutyPilot=SeatedPilot(GetHandler("pilot"));
        if(!respawningAfterLoad)RestoreIgnition();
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
        else if(Spawned){RestoreIgnition();StartRotors();}
    }
    private void ReleaseGround()
    {
        Map.GetDetachedMapComponent<VehiclePositionManager>().ReleaseClaimed(this);
        Map.GetCachedMapComponent<ListerVehiclesRepairable>()?.NotifyVehicleDespawned(this);
        var reservations=Map.GetCachedMapComponent<VehicleReservationManager>();
        reservations?.ClearReservedFor(this);
        reservations?.RemoveAllListerFor(this);
    }
    public override void Notify_TookDamage()
    {
        base.Notify_TookDamage();
        if (Airborne && Spawned) Map.GetCachedMapComponent<ListerVehiclesRepairable>()?.NotifyVehicleDespawned(this);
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
        var allowed=CanDraft();
        if(!allowed.Accepted)return allowed.Reason??"The engine cannot start.";
        if(CompFueledTravel.Fuel<Mathf.Max(1f,480f*CompFueledTravel.ConsumptionRatePerTickRaw)) return "Load enough chemfuel for takeoff and landing.";
        if(!cargoToLoad.NullOrEmpty())return "Finish or cancel cargo loading.";
        if(AirframeHazard() is {} hazard)return hazard;
        if(CanPaintNow) return "Finish or cancel painting first.";
        if(!Inside(Position))return "The airframe needs clearance from the map edge.";
        foreach (var c in this.VehicleRect())
            if(c.Roofed(Map)) return "Clear the roof over the entire helicopter.";
        return null;
    }
    public bool Lift()
    {
        string why=LiftProblem();
        if(why!=null){Reject(why);return false;}
        ignition.Drafted=true;
        if(!Drafted)return false;
        ClearRoute();
        home=destination=Position;
        east=Position.x+.5f; north=Position.z+.5f; yaw=Rotation.AsAngle; padFacing=Rotation;
        vx=vz=0; stageTicks=0; lowFuelWarned=forced=false;
        ClearFlightCheck();
        mode=FlightMode.Lifting;
        StartRotors();
        ResetIdleTicks();
        ReleaseGround();
        // VF's fuel jobs reserve through Verse. Their normal movement check
        // only sees ground paths. End just these jobs before workers follow
        // us into the air. Ending a job changes the reservation list.
        var fuelJobs=Map.reservationManager.ReservationsReadOnly.Where(r=>
            r.Target.Thing==this && r.Job?.def is {} job &&
            (job==JobDefOf_Vehicles.RefuelVehicle || job==JobDefOf_Vehicles.RefuelVehicleAtomic ||
             job==JobDefOf_Vehicles.RemoveFuelFromVehicle)).ToArray();
        foreach(var work in fuelJobs)
            work.Claimant.jobs.EndCurrentOrQueuedJob(work.Job,Verse.AI.JobCondition.InterruptForced);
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
        // Use VF's actual hull and solid obstacles. A stationary airframe
        // does not need a drivable path, especially on the Gannet's floats.
        foreach(var c in this.VehicleRect(where,facing))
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
                   t.def.ImpassableForVehicles() ||
                   (t is Building && t.def.fillPercent>.15f) || (t is Plant plant && plant.def.plant.IsTree))return false;
            }
        }
        return true;
    }
    public bool FlyTo(IntVec3 target)=>FlyOrder(target,-1,false);
    public bool Orbit(IntVec3 center,float distance=14,bool turnRight=true)
    {
        int available=OrbitLimit(center);
        if(!CanSteer || available<MinCircle)return false;
        float desired=Mathf.Clamp(distance,MinCircle,available);
        ClearRoute();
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
        ClearRoute();
        if(CableBusy){
            trip.order=FlightMode.Hover;
            if(trip.free){mode=FlightMode.Hover;destination=Position;}
            return true;
        }
        destination=Position;mode=FlightMode.Hover;return true;
    }
    public bool LandAt(IntVec3 target,Rot4 facing)
    {
        if(CableBusy || !CanSteer || !CanSetDown(target,facing))return false;
        ClearRoute();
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
        ClearRoute();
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
        ClearRoute();
        bool normalTouchdown=!forced && emergency==FlightFault.None;
        Rotation=padFacing;mode=FlightMode.Parked;stageTicks=0;forced=false;vx=vz=0f;
        ignition.Drafted=false;
        dutyPilot=null;
        ShutCabin();
        if(Spec.rotorSound!=null)sustainers.EndAll(Spec.rotorSound);
        DrawTracker.overlayRenderer.SetAcceleration(0f);
        Notify_Teleported(endCurrentJob:false);
        ReclaimPosition();
        ResetIdleTicks();
        Map.GetCachedMapComponent<ListerVehiclesRepairable>()?.NotifyVehicleSpawned(this);
        CeaseFire();
        if(normalTouchdown)SupplyOnLanding();
    }
    // Stop from full speed in 18 ticks. Even the upgraded Kestrel
    // travels less than four cells after the pilot presses Stop.
    private static float BrakeRate(float cruise)=>Mathf.Max(.001f,cruise/18f+.000001f);
    private float BrakeStep=>BrakeRate(LocalSpeed/60f);
    private static float TurnBand(float orbitStep)=>Mathf.Max(1f,orbitStep*24f);
    private bool ApproachingOrbit=>Mathf.Abs((GroundCenter-destination.ToVector3Shifted().Yto0()).magnitude-radius)>
        TurnBand(ManeuverSpeed/60f);
    private void MoveFlight()
    {
        if(!Inside(destination)){ClearRoute();mode=FlightMode.Hover;vx=vz=0;return;}
        bool slung=trip is {free:true};
        bool freeFlight=!forced && !CableBusy;
        bool direct=freeFlight && mode==FlightMode.Transit;
        float factor=forced?1f:FlightSpeedFactor;
        float cruise=Spec.mapSpeed*factor/60f;
        float step=direct?cruise:Spec.maneuverSpeed*factor/60f;
        if(slung)step*=trip.pod?.41f:.45f;
        float tx=destination.x+.5f,tz=destination.z+.5f;
        if(mode==FlightMode.Orbit)
        {
            // Steer from the helicopter's actual bearing, so braking into
            // an orbit cannot leave the pilot chasing a point that has
            // already moved around the circle. Outside the capture band
            // take the shortest path to the rim. Blend into the tangent.
            float dx=east-tx,dz=north-tz;
            float distance=Mathf.Sqrt(dx*dx+dz*dz);
            if(distance>.001f)orbitPhase=Mathf.Atan2(dz,dx);
            float nx=Mathf.Cos(orbitPhase),nz=Mathf.Sin(orbitPhase);
            // The chord for one tick aims slightly inside the tangent.
            float band=TurnBand(step);
            float radial=Mathf.Clamp((radius-distance)/band
                -step/(2f*Mathf.Max(radius,1f)),-1f,1f);
            float along=Mathf.Sqrt(1f-radial*radial)*(clockwise?-1f:1f);
            tx=east+nx*radial-nz*along;
            tz=north+nz*radial+nx*along;
            // Cruise to the rim from either side. Reserve a tick of travel,
            // then brake to maneuvering speed before the tangent starts.
            // The circle above always uses the slower speed for its geometry.
            float remaining=Mathf.Abs(distance-radius)-band-cruise;
            if(freeFlight && remaining>0f)
                step=Mathf.Min(cruise,Mathf.Sqrt(step*step+2f*BrakeRate(cruise)*remaining));
        }
        float acceleration=slung?LoadAcceleration:step/22f;
        if(!slung && !direct && vx*vx+vz*vz>step*step*1.01f)
            acceleration=Mathf.Max(acceleration,forced?BrakeStep:BrakeRate(cruise));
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
            else NextWaypoint();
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
        if(!PointRocketRail()){
            if(mode==FlightMode.Approach && Position==destination)
                yaw=Mathf.MoveTowardsAngle(yaw,padFacing.AsAngle,4.2f);
            else if(arrivalHeading>=0 && (mode==FlightMode.Hover ||
               mode==FlightMode.Transit && Position.DistanceToSquared(destination)<=16))
                yaw=Mathf.MoveTowardsAngle(yaw,arrivalHeading,3.8f);
            else if(InMotion)
                yaw=Mathf.MoveTowardsAngle(yaw,Mathf.Atan2(vx,vz)*Mathf.Rad2Deg,3.8f);
        }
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
            // VF's CompFueledTravel ticks with the engine and applies leaks,
            // upgrades and the player's consumption setting exactly once.
            CheckFlight();
            // An older save can load without ignition during a pilot swap.
            // Retry through VF once the pilot is back at the controls.
            if(!Drafted && !CheckingFlight)RestoreIgnition();
            if(!forced && !lowFuelWarned && CompFueledTravel.Fuel<CompFueledTravel.FuelCapacity*.1f)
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
            case FlightMode.Hover:
                // Preserve momentum across a Stop order and save/load. Winches
                // have their own slower braking and pendulum integration.
                if(!CableBusy && Braking){
                    Translate(Vector2.MoveTowards(new Vector2(vx,vz),Vector2.zero,BrakeStep));
                    destination=Position;
                }
                break;
            case FlightMode.Lifting:
                spin*=Mathf.Clamp01(++stageTicks/65f);
                if(stageTicks>=ClimbTicks){stageTicks=0;ResumeAfterClimb();}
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
