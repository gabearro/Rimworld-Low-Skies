using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace LowSkies;

public enum FireGroup { Mounts, Doors, Rockets }

public sealed class Station : IExposable
{
    internal Thing fitted;
    internal AircraftMagazine belt;
    internal ThingDef cartridge;
    internal string stockRound;
    internal int stockCount;
    internal int due, burst, shots, scanAt;
    internal int lastShot=-100,obstructed;
    internal Vector3 lastBearing;
    internal int ShotAge=>Find.TickManager.TicksGame-lastShot;
    internal bool aimed, reloading, manual;
    internal bool requestedReload;
    internal string reloadType;
    internal int reloadDuration, reloadItems;
    internal void StartReload(Feed feed,int now,bool requested=false,FiringContext shot=default)
    {
        reloading=true;burst=0;aimed=false;
        requestedReload=requested;
        reloadType=feed.Cartridge?.defName;
        reloadDuration=Math.Max(1,feed.ReloadTicks);
        // A later delivery cannot buy extra shells with time already paid.
        reloadItems=feed.Cartridge!=null && Ballistics.Current is IItemizedReload loader
            ?loader.CountItems(shot,feed):0;
        due=now+reloadDuration;
    }
    internal void StopReload()
    {
        if(reloading)due=0;
        reloading=requestedReload=false;
        reloadType=null;reloadDuration=reloadItems=0;
    }
    internal LocalTargetInfo target=LocalTargetInfo.Invalid;
    internal Pawn operatorPawn;
    internal GunSpec gun;
    internal Thing lastWeapon;
    internal ThingDef lastHardpoint;
    internal bool checkedWeapon;

    public int Shots => shots;
    public Thing Weapon => fitted;
    public ThingDef Cartridge => cartridge;
    public LocalTargetInfo Target => target;
    public bool Manual => manual;
    public bool Reloading => reloading;
    public int Remaining => Math.Max(0,due-Find.TickManager.TicksGame);
    public string Phase => obstructed>0?"Obstructed":reloading?"Reloading":burst>0?"Firing":aimed?(gun?.Rocket==true?"Lining up":"Aiming"):Remaining>0?"Cycling":target.IsValid?"Tracking":"Ready";
    internal void Forget()
    {
        target=LocalTargetInfo.Invalid;
        manual=aimed=false;
        burst=obstructed=0;
        if(gun!=null)gun.Emitter=null;
    }
    internal void WaitForOpening(int now)
    {
        // Keep a trained gun on the same target during a brief interruption
        // in an orbit. Never release a round while the sight line is blocked.
        if(obstructed==0)obstructed=now;
        if(now-obstructed>=48 || (!aimed && burst==0)){
            if(!manual)Forget();
            aimed=false;burst=0;
        }
        due=now+(obstructed==0?10:4);
    }
    internal void Order(LocalTargetInfo aim,bool directed)
    {
        if(target!=aim){Forget();target=aim;}
        manual=directed;
    }
    internal void ChangeGear(Thing item,Pawn who,ThingDef hardpoint,bool door)
    {
        if(checkedWeapon && lastWeapon==item && lastHardpoint==hardpoint && who==operatorPawn)return;
        if(checkedWeapon){
            Forget();
            StopReload();
            if(lastWeapon!=item || lastHardpoint!=hardpoint){cartridge=null;stockRound=null;stockCount=0;}
        }
        lastWeapon=item;
        operatorPawn=who;
        lastHardpoint=hardpoint;
        gun=hardpoint!=null?GunSpec.IntegratedWeapon(hardpoint):GunSpec.For(item,!door);
        if(!door && gun?.BuiltIn!=null)gun.Magazine=belt??=new AircraftMagazine();
        // A mod list or CE generic-ammo change can retire a saved choice.
        // Never reinterpret a pending attack as permission to use a different load.
        if(gun!=null && cartridge!=null && !Ballistics.Current.Choices(gun).Contains(cartridge)){
            cartridge=null;Forget();StopReload();
        }
        checkedWeapon=true;
    }
    public void ExposeData()
    {
        Scribe_References.Look(ref fitted,"gun");
        Scribe_Deep.Look(ref belt,"lsMagazine");
        Scribe_Defs.Look(ref cartridge,"cartridge");
        Scribe_Values.Look(ref stockRound,"lsStockRound");
        Scribe_Values.Look(ref stockCount,"lsStockCount");
        Scribe_TargetInfo.Look(ref target,"target",LocalTargetInfo.Invalid);
        Scribe_Values.Look(ref manual,"manual");
        Scribe_Values.Look(ref due,"due");
        Scribe_Values.Look(ref burst,"burst");
        Scribe_Values.Look(ref shots,"shots");
        Scribe_Values.Look(ref obstructed,"lsObstructed");
        Scribe_Values.Look(ref aimed,"aimed");
        Scribe_Values.Look(ref reloading,"reloading");
        Scribe_Values.Look(ref requestedReload,"lsReloadRequested");
        Scribe_Values.Look(ref reloadType,"lsReloadType");
        Scribe_Values.Look(ref reloadDuration,"lsReloadDuration");
        Scribe_Values.Look(ref reloadItems,"lsReloadItems");
    }
}

public sealed partial class Helicopter
{
    private List<Station> stations;
    private int automaticMounts;
    private bool doorAuto;
    private bool mountAuto=>automaticMounts!=0;
    internal bool AutomaticAt(int slot)=>IsDoor(slot)?doorAuto:
        (automaticMounts&(1<<slot))!=0 && GroupAt(slot)==FireGroup.Mounts;
    internal void SetMountAutomatic(int slot,bool enabled)
    {
        if(slot<0 || slot>=MountCount)return;
        if(enabled && Context(slot).Gun is {Rocket:false} && !Ballistics.Current.Inspect(Context(slot)).ManualOnly)
            automaticMounts|=1<<slot;
        else{
            automaticMounts&=~(1<<slot);
            if(!GunAt(slot).Manual)GunAt(slot).Forget();
        }
    }
    public bool Automatic(FireGroup group) => group==FireGroup.Mounts?mountAuto:group==FireGroup.Doors && doorAuto;
    public int MountCount => Spec.mounts;
    public int StationCount => MountCount+DoorSeats;
    public bool IsDoor(int slot)=>slot>=MountCount;
    public Station GunAt(int slot)
    {
        stations??=new List<Station>();
        while(stations.Count<StationCount)stations.Add(new Station());
        return stations[slot];
    }
    private void Synchronize(int i)
    {
        var s=GunAt(i);
        bool door=IsDoor(i);
        var who=door?DoorGunner(i-MountCount):GetHandler("gunner")?.thingOwner.InnerListForReading.FirstOrDefault();
        var rail=door?null:InstalledGun(i);
        if(!door && s.fitted!=null && (rail!=null || s.fitted.Destroyed || inventory==null || !inventory.innerContainer.Contains(s.fitted))){
            ReleaseMagazine(i);
            SetMountAutomatic(i,false);
            s.fitted=null;s.cartridge=null;s.Forget();s.StopReload();
        }
        s.ChangeGear(door?who?.equipment?.Primary:s.fitted,who,rail,door);
    }
    public FiringContext Context(int i)
    {
        Synchronize(i);
        var s=GunAt(i);
        return new FiringContext(this,s.gun,s.operatorPawn,IsDoor(i),s.cartridge);
    }
    private static FireGroup GroupFor(FiringContext shot)=>shot.Door?FireGroup.Doors:shot.Gun?.Rocket==true?FireGroup.Rockets:FireGroup.Mounts;
    public FireGroup GroupAt(int i)=>IsDoor(i)?FireGroup.Doors:GroupFor(Context(i));
    public bool HasGun(FireGroup group)
    {
        for(int i=0;i<StationCount;i++)if(GroupAt(i)==group && Context(i).Gun!=null)return true;
        return false;
    }
    partial void SaveEquipment()
    {
        Scribe_Collections.Look(ref stations,"lsStations",LookMode.Deep);
        bool allMounts=mountAuto;
        Scribe_Values.Look(ref allMounts,"lsAutomaticMounts");
        Scribe_Values.Look(ref automaticMounts,"lsAutomaticMountMask",-1);
        if(Scribe.mode==LoadSaveMode.LoadingVars && automaticMounts<0)
            automaticMounts=allMounts?(1<<MountCount)-1:0;
        Scribe_Values.Look(ref doorAuto,"lsAutomaticDoors");
    }
    partial void ParkedTick()
    {
        int now=Find.TickManager.TicksGame;
        if(stations!=null)for(int i=0;i<Math.Min(stations.Count,MountCount);i++)
            if(stations[i].reloading && stations[i].due<=now)CompleteReload(i,Context(i));
        ParkedSupply(now);
        if(!this.IsHashIntervalTick(60))return;
        if(stations!=null)for(int i=0;i<MountCount;i++)Synchronize(i);
    }
    public string FitProblem(int slot,Thing item)
    {
        if(slot<0 || slot>=MountCount)return "No such mount.";
        if(Airborne || !Spawned || CompVehicleLauncher.inFlight)return "Land before changing the loadout.";
        if(Refitting)return RefitLock;
        if(InstalledGun(slot)!=null)return "Remove or replace the installed weapon in Customize.";
        if(item==null)return null;
        if(!inventory.innerContainer.Contains(item))return "Load the weapon into cargo first.";
        if(Ballistics.Unavailable)return "CE adapter missing. Check the load order.";
        var gun=GunSpec.For(item);
        if(gun==null)return item.def.IsRangedWeapon?"Single-use weapons cannot be fitted.":"Choose a reusable ranged weapon.";
        // The real colony gun is already charged to inventory. The aircraft
        // hardware rating only governs legacy loose Low Skies installations.
        if(!gun.Colony && item.GetStatValue(StatDefOf.Mass)>Spec.maxGunMass+.001f)
            return "This aircraft weapon requires a larger hardpoint.";
        for(int i=0;i<MountCount;i++)if(slot!=i && GunAt(i).fitted==item)return $"Already fitted on mount {i+1}.";
        return null;
    }
    public bool Fit(int slot,Thing item)
    {
        if(FitProblem(slot,item)!=null)return false;
        var s=GunAt(slot);
        if(s.fitted==item)return true;
        ReleaseMagazine(slot);
        SetMountAutomatic(slot,false);
        s.fitted=item;
        Synchronize(slot);
        InitialQuota(slot);
        return true;
    }
    public bool ChooseAmmo(int slot,ThingDef def)
    {
        if(IsDoor(slot) || slot<0)return false;
        var gun=Context(slot).Gun;
        if(gun==null || (def!=null && !Ballistics.Current.Choices(gun).Contains(def)))return false;
        var s=GunAt(slot);
        if(s.cartridge==def)return true;
        s.cartridge=def;
        if(s.stockRound!=null)InitialQuota(slot);
        // A shot authorized for one kind of payload must not silently launch another.
        s.Forget();
        s.StopReload();
        return true;
    }
    public bool CanShoot(int i)=>StationReady(Context(i));
    // Passengers use VF's turret qualifications only when operating a gun.
    private bool StationReady(FiringContext shot)=>
        shot.Gun!=null && shot.Shooter!=null && GetHandler("gunner") is {} seat &&
        (seat.role.HandlingTypes&HandlingType.Turret)!=0 && seat.CanOperateRole(shot.Shooter);
    public bool CombatReady => InFlightControl && !CableBusy && !forced && !CheckingFlight && Spawned && Faction==Faction.OfPlayer;
    public bool TargetAllowed(LocalTargetInfo aim,bool manual)
    {
        if(!aim.IsValid || !Spawned || !aim.Cell.InBounds(Map) || aim.Cell.Fogged(Map))return false;
        if(!aim.HasThing){
            if(!manual)return false;
            foreach(var occupant in aim.Cell.GetThingList(Map)){
                if(occupant is Pawn p && (p.Faction!=null || p.RaceProps.Humanlike) && !p.HostileTo(this))return false;
                if(occupant is Building b && b.Faction==Faction)return false;
            }
            return true;
        }
        var t=aim.Thing;
        if(t==this || t.Destroyed || !t.Spawned || t.Map!=Map || t.Faction==Faction)return false;
        // VF lets manhunters ignore the hull while they remain hostile to
        // the crew's faction. Recheck hostility before each shot, including
        // directed fire, so a recovered animal loses its target lock.
        if(t is Pawn pawn)return !pawn.Dead && !pawn.Downed && !pawn.IsPsychologicallyInvisible() &&
            (pawn.HostileTo(this) || (pawn.RaceProps.Animal && pawn.HostileTo(Faction)));
        return t is Building && (t.HostileTo(this) || (manual && t.Faction==null && t.def.useHitPoints));
    }
    private bool InSight(GunSpec gun,LocalTargetInfo aim,int slot)
    {
        int d2=Position.DistanceToSquared(aim.Cell);
        if(d2<gun.Minimum*gun.Minimum || d2>gun.Range*gun.Range)return false;
        // Test the possible shot without changing the station's current aim.
        return AirSight.Clear(Map,LaunchPoint(ProjectedGun(slot,true,aim)),aim);
    }
    private bool BlastClear(LocalTargetInfo aim,Feed feed)
    {
        if(!feed.Explosive)return true;
        float safety=feed.BlastRadius+2f;
        if(Position.InHorDistOf(aim.Cell,safety+Border))return false;
        foreach(var c in GenRadial.RadialCellsAround(aim.Cell,safety,true)){
            if(!c.InBounds(Map))continue;
            var list=c.GetThingList(Map);
            for(int i=0;i<list.Count;i++){
                var t=list[i];
                if(t==aim.Thing)continue;
                if(t is Pawn p && (p.RaceProps.Humanlike || p.Faction!=null) && !p.HostileTo(this))return false;
                if(t is Building b && b.Faction==Faction)return false;
            }
        }
        return true;
    }
    public bool OrderFire(FireGroup group,LocalTargetInfo aim)=>OrderFire(group,aim,-1);
    private bool OrderFire(FireGroup group,LocalTargetInfo aim,int slot)
    {
        if(!CombatReady || !TargetAllowed(aim,true))return false;
        bool assigned=false;
        for(int i=0;i<StationCount;i++){
            var shot=Context(i);
            if((slot>=0 && slot!=i) || GroupFor(shot)!=group || !StationReady(shot))continue;
            if(!InSight(shot.Gun,aim,i))continue;
            if(IsDoor(i) && !LoneRider && !aim.HasThing && !InDoorArc(i-MountCount,aim.Cell))continue;
            var ammo=Ballistics.Current.Inspect(shot);
            if(!(ammo.CanFire || ammo.CanLoad) || !BlastClear(aim,ammo))continue;
            GunAt(i).Order(aim,true);assigned=true;
        }
        if(assigned && group==FireGroup.Doors){
            if(!aim.HasThing && !LoneRider)
                for(int i=MountCount;i<StationCount;i++)
                    if(!InDoorArc(i-MountCount,aim.Cell))GunAt(i).Forget();
            OpenDoors(aim);
        }
        return assigned;
    }
    public void SetAutomatic(FireGroup group,bool enabled)
    {
        if(group==FireGroup.Rockets)return;
        if(group==FireGroup.Doors && enabled && !OpenDoors())return;
        if(group==FireGroup.Mounts){
            for(int i=0;i<MountCount;i++)SetMountAutomatic(i,enabled);
            return;
        }
        doorAuto=enabled;
        for(int i=0;i<StationCount;i++)
            if(GroupAt(i)==group && !GunAt(i).Manual)GunAt(i).Forget();
    }
    public void HoldFire()
    {
        CloseDoors();
        automaticMounts=0;doorAuto=false;
        if(stations==null)return;
        foreach(var s in stations){s.Forget();s.StopReload();}
    }
    partial void CeaseFire()=>HoldFire();

    private LocalTargetInfo Acquire(GunSpec gun,int slot,Thing covered)
    {
        Thing best=null,shared=null;
        int distance=int.MaxValue;
        void Consider(IAttackTarget target)
        {
            var t=target.Thing;
            if(t==null || !t.Spawned || t.Map!=Map)return;
            int d2=Position.DistanceToSquared(t.Position);
            if(IsDoor(slot) && !InDoorArc(slot-MountCount,t.Position)){
                if(!LoneRider)return;
                d2+=100000; // Prefer visible targets on this side before crossing.
            }
            if(d2>=distance || !TargetAllowed(t,false) || target.ThreatDisabled(this) || !InSight(gun,t,slot))return;
            // Only a clear shot from this barrel qualifies as a fallback.
            // Keep looking for the closest threat the other mount isn't covering.
            if(t==covered){shared=t;return;}
            distance=d2;best=t;
        }
        // As with VF turrets, include faction threats omitted from the
        // vehicle's target list. Use both caches without modifying either.
        var cache=Map.attackTargetsCache;
        var candidates=cache.GetPotentialTargetsFor(this);
        for(int i=0;i<candidates.Count;i++)Consider(candidates[i]);
        foreach(var target in cache.TargetsHostileToFaction(Faction))
            if(target is Pawn {RaceProps.Animal:true} animal && !animal.HostileTo(this))Consider(target);
        return (best??shared) is {} choice?new LocalTargetInfo(choice):LocalTargetInfo.Invalid;
    }

    private void Cycle(int i,int now)
    {
        if(IsDoor(i) && (!DoorsOpen || !wantDoors || crossing>0))return;
        var state=GunAt(i);
        if(!state.target.IsValid && !mountAuto && !doorAuto && !state.reloading)return;
        if(state.burst>0 && state.gun?.Emitter is {} beam && state.target.IsValid)
            beam.Maintain(this,LaunchPoint(FlightGun(i,true)),state.target);
        if(state.due>now)return;
        var shot=Context(i);
        var gun=shot.Gun;
        if(!StationReady(shot)){state.Forget();state.StopReload();return;}
        bool auto=AutomaticAt(i);
        if(state.reloading)CompleteReload(i,shot);
        if(state.target.IsValid){
            if(!TargetAllowed(state.target,state.manual))state.Forget();
        }else if(state.manual || state.aimed || state.burst>0)state.Forget();
        if(auto && !state.manual && !state.aimed && state.burst==0 && now>=state.scanAt){
            // The Kestrel's guns can share a lone target. Recheck between
            // bursts so either gun can peel off as another shot opens up.
            // Observe the other gun's order without changing it.
            var other=MountCount==2 && !shot.Door?GunAt(1-i):null;
            Thing covered=other?.gun is {Rocket:false}?other.target.Thing:null;
            if(!state.target.IsValid || (covered!=null && state.target.Thing==covered)){
                state.scanAt=now+28+i;
                var target=Acquire(gun,i,covered);
                if(target.IsValid)state.Order(target,false);
            }
        }
        if(!state.target.IsValid)return;
        if(IsDoor(i) && !InDoorArc(i-MountCount,state.target.Cell)){
            if(LoneRider)CrossCabin();
            else if(!state.manual || !state.target.HasThing)state.Forget();
            state.aimed=false;state.burst=0;state.due=now+8;
            return;
        }
        if(!InSight(gun,state.target,i)){state.WaitForOpening(now);return;}
        var ammo=Ballistics.Current.Inspect(shot);
        if(!state.manual && ammo.ManualOnly){state.Forget();state.scanAt=now+90;return;}
        if(ammo.CanLoad){
            state.StartReload(ammo,now,shot:shot);
            return;
        }
        if(!ammo.CanFire){
            state.Forget();state.scanAt=now+90;return;
        }
        if(!state.aimed && state.burst==0){
            state.obstructed=0;
            state.aimed=true;
            float aim=gun.Warmup*(InMotion?1.18f:1f)*Mathf.Lerp(1.14f,.8f,shot.Skill/20f);
            state.due=now+Math.Max(5,Mathf.CeilToInt(aim*(shot.Door?1f:MountAimFactor)));
            return;
        }
        // Check the blast area again at the actual release tick. No delayed
        // launches when a friendly pawn wanders into an ordered strike.
        if(!BlastClear(state.target,ammo)){state.Forget();Reject("Friendlies near the intended impact. Order cancelled.");return;}
        var pose=FlightGun(i,true);
        if(gun.Rocket && !RailAligned(pose,state.target)){
            // Keep the prepared shot. A second pod needs its own bearing
            // even when both were ordered onto the same map cell.
            state.due=now+1;return;
        }
        var muzzle=LaunchPoint(pose);
        if(!AirSight.Clear(Map,muzzle,state.target)){
            // A fixed rail can turn between acquiring the target and firing.
            state.WaitForOpening(now);return;
        }
        state.obstructed=0;
        if(state.aimed){state.aimed=false;state.burst=gun.Burst;gun.Emitter=null;}
        if(!Ballistics.Current.Fire(shot,ammo,state.target,muzzle)){
            state.Forget();state.due=now+20;return;
        }
        state.shots++;state.lastShot=now;
        state.lastBearing=pose.Bearing;
        if(shot.Shooter.skills!=null && state.target.Thing is Pawn)
            shot.Shooter.skills.Learn(SkillDefOf.Shooting,Mathf.Min(12f,100f/gun.Burst));
        if(!ammo.Native)gun.Sound?.PlayOneShot(new TargetInfo(Position,Map));
        if(--state.burst>0)state.due=now+gun.Spacing;
        else{
            state.due=now+gun.Cooldown;
            if(gun.Rocket || !state.target.HasThing || ammo.ManualOnly)state.Forget();
        }
    }
    partial void TickEquipment()
    {
        if(!CombatReady || Ballistics.Unavailable || stations==null)return;
        int now=Find.TickManager.TicksGame;
        if(!mountAuto && !doorAuto){
            bool active=false;
            foreach(var s in stations){
                if(s.target.IsValid || s.reloading){active=true;break;}
            }
            if(!active)return;
        }
        try{
            for(int i=0;i<StationCount;i++)Cycle(i,now);
        }catch(Exception ex){
            // A foreign verb or a changed projectile API must not cause a
            // tick-by-tick exception storm or disable the flight controls.
            HoldFire();
            Log.ErrorOnce("[Low Skies] Fire suspended for "+ThingID+". "+ex,Gen.HashCombineInt(thingIDNumber,287151));
            Warn("Fire suspended. Check the weapon and the game log.");
        }
    }
}
