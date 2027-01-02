using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;
using Verse.Sound;

namespace LowSkies;

public enum ImpactSurface { None, Ground, Rough, Water, Trees, Structure, Vehicle, Mountain }

// Heading is a gunner's aim. Only the actual translation of the aircraft
// belongs in this trajectory. Save it before any lift or fire orders stop.
internal sealed class Descent : IExposable
{
    internal int age,duration;
    internal float altitude,dx,dz;
    internal bool terminal,braced,overland,pilotLost;
    internal int criticalAt=-1;
    internal ImpactSurface skid;
    internal IntVec3 lastClear=IntVec3.Invalid;
    internal Vector3 touchdown;
    internal bool Touched=>skid!=ImpactSurface.None;
    internal const int MaxSlide=390;
    internal bool separatedCrane;
    internal FreightPod detached;
    internal IntVec3 drop=IntVec3.Invalid;
    internal Rot4 dropFace=Rot4.North;
    internal Vector3 attachment;
    internal float releaseHeight,releaseYaw;
    internal int separationTicks;
    internal float Drag=>skid==ImpactSurface.Rough?.00155f:separatedCrane?.00020f:.00070f;
    // Retain the initial velocity and bearing. A faster entry loses more
    // speed during the glide so the ground slide cannot span half a map.
    internal float AirBrake=>Mathf.Max(separatedCrane?.10f:.30f,
        1f-(separatedCrane?3.8f:6.2f)/Mathf.Max(.01f,Speed));
    internal float Progress=>Mathf.Clamp01(age/(float)Math.Max(1,duration));
    internal float Height=>altitude*(1f-Progress*(.23f+.77f*Progress));
    internal float Speed=>Mathf.Sqrt(dx*dx+dz*dz)*60f;
    internal static Descent Start(FlightFault fault,float lift,Vector2 velocity,bool fromWorld)
    {
        int ticks=fault switch {
            FlightFault.Airframe=>68,FlightFault.Rotor=>79,FlightFault.Integrity=>87,
            FlightFault.Controls=>98,FlightFault.Fuel=>136,_=>119
        };
        return new Descent {
            dx=velocity.x,dz=velocity.y,altitude=lift,overland=fromWorld,
            duration=Mathf.Max(1,Mathf.RoundToInt(ticks*Mathf.Sqrt(lift)))
        };
    }
    internal Vector2 Motion(Vector2 previous)
    {
        if(age<=duration)return new Vector2(dx,dz)*(1f-AirBrake*Progress);
        return Vector2.MoveTowards(previous,Vector2.zero,Drag);
    }
    public void ExposeData()
    {
        Scribe_Values.Look(ref age,"age");
        Scribe_Values.Look(ref duration,"duration");
        Scribe_Values.Look(ref altitude,"altitude");
        Scribe_Values.Look(ref dx,"east");
        Scribe_Values.Look(ref dz,"north");
        Scribe_Values.Look(ref terminal,"terminal");
        Scribe_Values.Look(ref braced,"braced");
        Scribe_Values.Look(ref pilotLost,"pilotLost");
        Scribe_Values.Look(ref criticalAt,"criticalAt",-1);
        Scribe_Values.Look(ref overland,"overland");
        Scribe_Values.Look(ref skid,"skid");
        Scribe_Values.Look(ref lastClear,"lastClear",IntVec3.Invalid);
        Scribe_Values.Look(ref touchdown,"touchdown");
        Scribe_Values.Look(ref separatedCrane,"separatedCrane");
        if(separatedCrane){
            Scribe_References.Look(ref detached,"lsDetachedPod");
            Scribe_Values.Look(ref drop,"podDrop",IntVec3.Invalid);
            Scribe_Values.Look(ref dropFace,"podOrientation",Rot4.North);
            Scribe_Values.Look(ref attachment,"lastLock");
            Scribe_Values.Look(ref releaseHeight,"releaseHeight");
            Scribe_Values.Look(ref releaseYaw,"releaseYaw");
            Scribe_Values.Look(ref separationTicks,"releaseTime");
        }
    }
}

public sealed partial class Helicopter
{
    private Descent fall;
    private ImpactSurface lastSurface;
    public ImpactSurface LastImpact=>lastSurface;
    private string CrashStatus=>fall?.skid!=ImpactSurface.None?"skidding":"crash landing";
    private string ImpactSummary=>lastSurface==ImpactSurface.None?"":" · "+SurfaceName(lastSurface);
    private void SaveDescent()
    {
        Scribe_Deep.Look(ref fall,"lsDescent");
        Scribe_Values.Look(ref lastSurface,"lsContact");
        SaveWorldEmergency();
    }
    partial void SaveWorldEmergency();
    private void BeginDescent(FlightFault fault,bool fromWorld=false)
    {
        if(fall!=null){
            // Further damage never starts a fresh glide or buys another roll.
            if(fault==FlightFault.Airframe)StructuralFailure();
            return;
        }
        float lift=Height;
        fall=Descent.Start(fault,lift,new Vector2(vx,vz),fromWorld);
        if(fault==FlightFault.Airframe)StructuralFailure();
        emergency=fault;emergencyPart=null;dutyPilot=null;
        pendingFault=FlightFault.None;faultTicks=0;finishingOnBackup=false;
        RecordEmergency();
        forced=true;
        CancelCable();
        CeaseFire();
        ShutCabin();
        ClearRoute();
        mode=FlightMode.Crashing;
        vx=fall.dx;vz=fall.dz;
        padFacing=FlightView;
        if(Pod!=null && fall.terminal)PlanPodSeparation();
        destination=IntVec3.Invalid;
        if(!fromWorld)Warn($"Going down ({EmergencyText}).");
    }
    private void DrawDescentPath()
    {
        if(fall==null || !InMotion)return;
        float air=Mathf.Max(0,fall.duration-fall.age);
        float glide=air*(1f-fall.AirBrake*.5f*(1f+fall.Progress));
        var skid=air>0f?new Vector2(fall.dx,fall.dz)*(1f-fall.AirBrake):new Vector2(vx,vz);
        float stop=skid.magnitude/(2f*fall.Drag);
        Vector3 end=GroundCenter+new Vector3(fall.dx,0f,fall.dz)*glide+
            new Vector3(skid.x,0f,skid.y)*stop;
        end.x=Mathf.Clamp(end.x,Border+.5f,Map.Size.x-Border-.5f);
        end.z=Mathf.Clamp(end.z,Border+.5f,Map.Size.z-Border-.5f);
        GenDraw.DrawLineBetween(GroundCenter,end);
    }
    private void TickDescent()
    {
        // A slide is part of the same emergency. Ground claims stay released
        // until the skids stop. Recheck each footprint for newly arrived traffic.
        fall.age++;
        bool sliding=fall.age>fall.duration;
        var motion=fall.Motion(new Vector2(vx,vz));
        float oldE=east,oldN=north;
        Translate(motion);
        if(east==oldE && north==oldN && sliding)vx=vz=0f;
        if(InMotion){
            yaw=Mathf.MoveTowardsAngle(yaw,Mathf.Atan2(vx,vz)*Mathf.Rad2Deg,1.9f);
            padFacing=FlightView;
            if(Rotation!=padFacing)Rotation=padFacing;
        }
        float spin=17f*(1f-fall.Progress*(emergency==FlightFault.Rotor || fall.terminal?.94f:.61f));
        if(sliding)spin=Mathf.Max(0f,spin-(fall.age-fall.duration)*.18f);
        DrawTracker.overlayRenderer.SetAcceleration(spin);
        if(this.IsHashIntervalTick(6))UpdateFogOverlap();
        RotorWash(spin/17f);
        if(Map==Find.CurrentMap && Position.ShouldSpawnMotesAt(Map) && fall.age%5==0){
            Rand.PushState();
            try{
                if(sliding)FleckMaker.ThrowDustPuff(GroundCenter,Map,1.6f);
                else if(emergency!=FlightFault.Fuel)
                    FleckMaker.ThrowSmoke(DrawPos,Map,fall.terminal?1.45f:.86f);
            }
            finally{Rand.PopState();}
        }
        if(fall.age==1 || oldE!=east || oldN!=north){
            if(CanSetDown(Position,padFacing))fall.lastClear=Position;
        }
        if(SheddingPod && fall.age>=fall.separationTicks)SeparatePod();
        if(Height>.84f)return;
        var surface=Contact(Map,Position,padFacing,Height,out var cell,out var struck);
        if(surface==ImpactSurface.None)return;
        // The pilot has to control the descent until first contact. The
        // skid can last several more seconds. An injury after touchdown
        // cannot retroactively undo a successful approach.
        if(!fall.Touched && fall.braced && !PilotAtControls()){
            fall.pilotLost=true;
            fall.terminal=true;
            fall.braced=false;
            Log.Message($"[Low Skies] {ThingID} lost its pilot before touchdown.");
        }
        if(surface is ImpactSurface.Ground or ImpactSurface.Rough){
            if(!fall.Touched){
                fall.touchdown=GroundCenter;
                if(fall.altitude>.10f)ImpactEffect(cell,surface,.26f);
            }
            if(fall.skid==ImpactSurface.None || surface==ImpactSurface.Rough)fall.skid=surface;
            if(vx*vx+vz*vz>.000004f && fall.age<fall.duration+Descent.MaxSlide)return;
            surface=fall.skid;
        }
        ResolveImpact(surface,cell,struck);
    }
    private ImpactSurface Contact(Map map,IntVec3 center,Rot4 facing,float height,out IntVec3 cell,out Thing struck)
    {
        ImpactSurface result=height>0f?ImpactSurface.None:ImpactSurface.Ground;
        cell=center;struck=null;
        foreach(var c in this.VehicleRect(center,facing)){
            var roof=c.GetRoof(map);
            if(roof?.isThickRoof==true){cell=c;struck=null;return ImpactSurface.Mountain;}
            var things=map.thingGrid.ThingsListAtFast(c);
            for(int i=0;i<things.Count;i++){
                var t=things[i];
                if(t==this)continue;
                if(t is Building && t.def.building?.isNaturalRock==true){
                    cell=c;struck=null;return ImpactSurface.Mountain;
                }
                ImpactSurface kind;
                if(height<=.34f && t is VehiclePawn && t is not Helicopter{Airborne:true})kind=ImpactSurface.Vehicle;
                else if(height<=.32f && t is Building && (t.def.fillPercent>.15f ||
                        t.def.ImpassableForVehicles()))kind=ImpactSurface.Structure;
                else if(height<=.49f && t is Plant plant && plant.def.plant.IsTree)kind=ImpactSurface.Trees;
                else continue;
                if(kind>result || (kind==result && struck==null)){result=kind;cell=c;struck=t;}
            }
            if(height<=.32f && roof!=null && result<ImpactSurface.Structure){
                result=ImpactSurface.Structure;cell=c;struck=null;
            }
            if(height>0f || result>=ImpactSurface.Trees)continue;
            var terrain=c.GetTerrain(map);
            if(terrain.IsWater){result=ImpactSurface.Water;cell=c;}
            else if(result<ImpactSurface.Rough && (terrain.passability!=Traversability.Standable ||
                    terrain.pathCost>=8 || terrain.IsRock)){
                result=ImpactSurface.Rough;cell=c;
            }
        }
        return result;
    }

    private float ImpactSeverity(ImpactSurface surface)
    {
        // Rotor loss leaves less time to flare. A wall intercepts horizontal
        // energy that open terrain dissipates through the slide.
        // World arrivals use approach speeds. A local crash can start at
        // full cruise, so continue to distinguish fast and slow impacts.
        float cruise=Mathf.Clamp(fall.Speed/(fall.overland?8f:21f),0f,1.25f);
        float sink=emergency switch {
            FlightFault.Rotor=>.31f,FlightFault.Airframe=>.42f,FlightFault.Integrity=>.24f,FlightFault.Controls=>.21f,
            FlightFault.Fuel=>.11f,_=>.145f
        };
        float load=Mathf.Clamp01((SuspendedMass+MassUtility.InventoryMass(this))/Spec.dryMass);
        float momentum=cruise*cruise;
        float severity=.075f+sink*fall.altitude+.128f*momentum+.055f*load;
        severity+=surface switch {
            ImpactSurface.Rough=>.095f,
            ImpactSurface.Water=>Spec.amphibious?.015f:.24f,
            ImpactSurface.Trees=>.19f+.08f*cruise,
            ImpactSurface.Structure=>.39f+.18f*cruise,
            ImpactSurface.Vehicle=>.42f+.18f*cruise,
            ImpactSurface.Mountain=>.56f+.19f*cruise,
            _=>0f
        };
        if(fall.terminal)severity=Mathf.Max(severity,.76f);
        else if(fall.braced)severity=Mathf.Max(severity,.29f+.19f*fall.altitude+.10f*cruise);
        else if(fall.altitude<.01f && cruise<.01f)return 0f;
        return Mathf.Clamp01(severity);
    }
    private static string SurfaceName(ImpactSurface surface)=>surface switch {
        ImpactSurface.Rough=>"rough terrain",
        ImpactSurface.Trees=>"trees",
        ImpactSurface.Mountain=>"mountainside",
        ImpactSurface.Structure=>"building",
        ImpactSurface.Vehicle=>"another vehicle",
        ImpactSurface.Water=>"water",
        _=>"open ground"
    };

    private bool SettleAtImpact(bool avoidFire)
    {
        // No search back to the original landing pad. A skid may settle on
        // the last clear footprint or slip a few cells around an obstacle.
        bool Clear(IntVec3 c)=>ClearFootprint(Map,c,padFacing,avoidFire);
        if(Clear(Position)){destination=Position;return true;}
        if(fall.lastClear.IsValid && Position.DistanceToSquared(fall.lastClear)<=9 &&
           Clear(fall.lastClear)){destination=fall.lastClear;return true;}
        foreach(var candidate in GenRadial.RadialCellsAround(Position,3f,true))
            if(Clear(candidate)){destination=candidate;return true;}
        return false;
    }

    private void HitVehicle(VehiclePawn other,IntVec3 cell,float force)
    {
        // A hull collision loads the external structure directly. Projectile
        // penetration rules in CE can otherwise make this contact harmless.
        VehicleComponent best=null;
        float nearest=float.MaxValue;
        foreach(var part in other.statHandler.components){
            if(part.Depth!=VehicleComponent.VehiclePartDepth.External || part.Health<=0f)continue;
            best??=part;
            if(part.props.hitbox?.Hitbox is not {} cells)continue;
            foreach(var local in cells){
                var pos=local.MirrorRotatedBy(other.Rotation,other.VehicleDef.Size);
                float distance=cell.DistanceToSquared(other.Position+new IntVec3(pos.x,0,pos.z));
                if(distance<nearest){nearest=distance;best=part;}
            }
        }
        var hit=new DamageInfo(DamageDefOf.Blunt,force*92f,1f,-1f,this);
        if(best!=null)best.TakeDamage(other,hit,true);
        else other.TakeDamage(hit);
        if(!other.Destroyed){other.statHandler.MarkAllDirty();other.Notify_TookDamage();}
    }

    private void HitAirframe(float force)
    {
        // Direct structural strain bypasses projectile armor. Keep each
        // component in VF's repair system, including the original failed part.
        void Dent(string key,float fraction){
            var part=statHandler.GetComponent(key);
            if(part!=null)part.SetHealth(part.Health-part.MaxHealth*fraction*force);
        }
        Dent("Cabin",.80f);
        Dent("Cockpit",.68f);
        Dent("Mast",.76f);
        Dent("Tail",.94f);
        Dent("Power",.56f);
        Dent("Controls",.35f);
        statHandler.MarkAllDirty();
        Notify_TookDamage();
    }

    private static void HitOccupant(Pawn pawn,float force)
    {
        if(pawn==null || pawn.Dead || pawn.Destroyed || force<.15f)return;
        // A gentle touchdown should not finish off a patient on a stretcher.
        if(force<.56f && (pawn.Downed || !Rand.Chance(Mathf.Clamp01(force*1.6f))))return;
        var parts=pawn.health.hediffSet.GetNotMissingParts()
            .Where(p=>p.def==BodyPartDefOf.Arm || p.def==BodyPartDefOf.Leg).ToList();
        if(parts.Count==0)return;
        float damage=Rand.Range(.78f,1.18f)*(2.2f+force*force*19f);
        var limb=parts.RandomElement();
        pawn.TakeDamage(new DamageInfo(DamageDefOf.Blunt,damage,0f,-1f,null,limb));
        if(force>.70f && !pawn.Dead && !pawn.Destroyed){
            var torso=pawn.RaceProps.body.corePart;
            pawn.TakeDamage(new DamageInfo(DamageDefOf.Blunt,force*Rand.Range(5f,11f),0f,-1f,null,torso));
        }
    }

    private void ImpactEffect(IntVec3 cell,ImpactSurface surface,float force)
    {
        if(Find.CurrentMap!=Map || !cell.ShouldSpawnMotesAt(Map))return;
        Rand.PushState();
        try{
            var at=cell.ToVector3Shifted();
            if(surface==ImpactSurface.Water)FleckMaker.WaterSplash(at,Map,4.5f,1.6f);
            else{
                for(int i=0;i<3+(int)(force*7);i++){
                    Vector3 p=at+Gen.RandomHorizontalVector(.5f+force*1.4f);
                    if(p.ToIntVec3().InBounds(Map))
                        FleckMaker.ThrowDustPuffThick(p,Map,1f+force,new Color(.56f,.50f,.44f));
                }
                if(force>.54f)FleckMaker.ThrowMicroSparks(at,Map);
            }
            if(force>.42f)Find.CameraDriver.shaker.DoShake(force*.43f);
            (force>.56f?SoundDefOf.Roof_Collapse:SoundDefOf.MetalHitImportant).PlayOneShot(new TargetInfo(cell,Map));
        }
        finally{Rand.PopState();}
    }

    private void ResolveImpact(ImpactSurface surface,IntVec3 cell,Thing struck)
    {
        Map map=Map;
        float force=ImpactSeverity(surface);
        var riders=AllPawnsAboard.ToArray();
        var container=Pod??fall.detached;
        bool overland=fall.overland;
        string name=LabelShortCap;
        bool player=Faction==Faction.OfPlayer;
        lastSurface=surface;
        if(surface is not (ImpactSurface.Ground or ImpactSurface.Rough) || force>.42f)
            ImpactEffect(cell,surface,force);
        if(surface==ImpactSurface.Structure && cell.GetRoof(map) is {isThickRoof:false})
            map.roofGrid.SetRoof(cell,null);
        if(struck is VehiclePawn other && other.Spawned)HitVehicle(other,cell,force);
        else if(struck is {Spawned:true} && surface!=ImpactSurface.Mountain)
            struck.TakeDamage(new DamageInfo(DamageDefOf.Blunt,force*145f,1f,-1f,this));
        bool runway=surface is ImpactSurface.Ground or ImpactSurface.Rough ||
            (surface==ImpactSurface.Water && Spec.amphibious);
        bool pilotLost=fall.pilotLost;
        bool wreck=fall.terminal || force>=.97f || (fall.braced && !runway);
        // A ruptured VF tank can lay a strip of burning fuel in CE. Prefer
        // clear ground, but fire alone cannot make the airframe disappear.
        // Leave the actual flames and their damage in place. Never relax
        // clearance for people, roofs, vehicles, buildings or terrain.
        bool fire=false;
        if(!wreck){
            if(!SettleAtImpact(avoidFire:true)){
                wreck=!SettleAtImpact(avoidFire:false);
                fire=!wreck;
            }
            if(!wreck && this.HasAttachment(ThingDefOf.Fire))fire=true;
        }
        if(!wreck){
            HitAirframe(force);
            if(fall.braced)KeepFrame();
            else if(runway && GetStatValue(VehicleStatDefOf.BodyIntegrity)<.01f)KeepFrame();
            wreck=GetStatValue(VehicleStatDefOf.BodyIntegrity)<.01f;
        }
        if(wreck)force=Mathf.Max(force,.72f);
        bool savedFrame=!wreck && fall.braced;
        bool evacuate=wreck || savedFrame || fire || force>=.56f || overland;
        var target=new TargetInfo(Position,map);
        MarkImpact(wreck,surface);
        Log.Message($"[Low Skies] {ThingID} hit {surface} at {cell}, speed {fall.Speed:0.00}, altitude "+
            $"{fall.altitude:0.00}, severity {force:P0}, wreck {wreck}, {riders.Length} aboard.");
        if(wreck){
            Releasing=true;
            var at=FindDebrisCell(map);
            if(at.IsValid)Position=at;
            target=new TargetInfo(Position,map);
            EventRegistry[VehicleEventDefOf.AerialVehicleCrashLanding].ExecuteEvents();
            BreakUp(fall,map);
            if(at.IsValid)LeaveWreck(map,at,padFacing);
        }
        else{
            Position=destination;east=Position.x+.5f;north=Position.z+.5f;yaw=padFacing.AsAngle;
            ParkAtDestination();
            target=this;
            if(evacuate)DisembarkAll();
            EventRegistry[VehicleEventDefOf.AerialVehicleCrashLanding].ExecuteEvents();
        }
        fall=null;
        foreach(var rider in riders)HitOccupant(rider,force);
        if(!player)return;
        string contact=surface switch {
            ImpactSurface.Structure when struck==null=>"broke through a roof",
            ImpactSurface.Structure=>"hit a building",
            ImpactSurface.Mountain=>"hit the mountainside",
            ImpactSurface.Vehicle=>"collided with another vehicle",
            ImpactSurface.Trees=>"struck trees",
            ImpactSurface.Water=>"came down in water",
            _=>"came down on "+SurfaceName(surface)
        };
        string outcome=wreck?"The airframe is beyond repair. Check for survivors and recover what you can.":
            evacuate?"The crew is out. Tend any injuries and inspect the damage before taking off.":
                     "The crew is still aboard. Check them for injuries and inspect the helicopter.";
        if(wreck && pilotLost)outcome="The pilot could no longer control the helicopter before touchdown. "+outcome;
        if(savedFrame)outcome="The pilot brought the helicopter down in one piece. The crew is outside. Tend their injuries and repair the helicopter before flying again.";
        LookTargets locations=target;
        if(wreck && container is {Spawned:true} && container.Map==map){
            var distance=Mathf.RoundToInt(target.Cell.DistanceTo(container.Position));
            outcome+=$"\n\nThe freight pod came down {distance} cells from the wreck. You can unload it there or pick it up with another Trestle.";
            locations=new LookTargets(target,new TargetInfo(container));
        }
        if(!wreck && fire)outcome+="\n\nThere’s a fire at the helicopter. Get the crew clear and put it out before starting repairs.";
        if(!wreck && CompFueledTravel.EmptyTank)outcome+=" Refuel with chemfuel to fly out.";
        string advice=overland && map.Parent is RecoverySite site?site.RecoveryOrders:"";
        Find.LetterStack.ReceiveLetter(wreck?"Helicopter wrecked":savedFrame?"Helicopter saved":"Emergency landing",
            $"{name} {contact}. {EmergencyText.CapitalizeFirst()}.\n\n{outcome}{advice}",
            wreck || savedFrame || fire || overland || force>=.56f?LetterDefOf.NegativeEvent:LetterDefOf.NeutralEvent,locations);
    }
    private IntVec3 FindDebrisCell(Map map)
    {
        foreach(var c in GenRadial.RadialCellsAround(Position,14f,true))
            if(Inside(c) && c.Walkable(map) && !c.Fogged(map) && c.GetEdifice(map)==null &&
               !c.GetThingList(map).Any(t=>t is Pawn && t!=this))return c;
        return IntVec3.Invalid;
    }
    private void LeaveWreck(Map map,IntVec3 cell,Rot4 facing)
    {
        var debris=DefDatabase<ThingDef>.GetNamedSilentFail(def.defName+"_Wreck");
        if(debris==null)return;
        // A dropped pod, the survivors or their gear can occupy the center.
        // Leave the debris next to them only if placement will wipe nothing.
        foreach(var c in GenRadial.RadialCellsAround(cell,4.5f,true)){
            if(!c.InBounds(map) || !c.Standable(map) || c.Roofed(map) || c.GetEdifice(map)!=null ||
               c.GetThingList(map).Any(t=>t is Pawn or Building or Frame or Blueprint || GenSpawn.SpawningWipes(debris,t.def)))continue;
            GenSpawn.Spawn(debris,c,map,facing);
            return;
        }
    }
}
