using System;
using System.Collections.Generic;
using System.Linq;
using CombatExtended;
using Harmony=HarmonyLib.Harmony;
using CombatExtended.Compatibility;
using RimWorld;
using UnityEngine;
using Verse;

namespace LowSkies.Compatibility;

// The folder containing this assembly is inactive without CE. Register before
// CE's AmmoInjector builds its recipe list, including in an otherwise bare game.
public sealed class Integration : Mod
{
    public Integration(ModContentPack content) : base(content)
    {
        new Harmony("gabriel.lowskies.ce").PatchAll(typeof(Integration).Assembly);
        Ballistics.Current=new CeAmmunition();
        Patches.UsedAmmoCallbacks.Add(CeAmmunition.AircraftAmmo);
        Log.Message("[Low Skies] Combat Extended flight adapter loaded.");
    }
}

public sealed partial class CeAmmunition : IAmmunition,IFlightAim,IMagazineControl
{
    public FloatRange RoofHeight(IntVec3 cell,RoofDef roof)
    {
        var bounds=CE_Utility.GetBoundsFor(cell,roof);
        return new FloatRange(bounds.min.y,bounds.max.y);
    }

    public Vector3 AimPoint(LocalTargetInfo target)
    {
        if(target.HasThing){
            var point=CE_Utility.GetBoundsFor(target.Thing).center;
            point.y=Mathf.Max(.12f,point.y);
            return point;
        }
        var ground=target.Cell.ToVector3Shifted();
        ground.y=.1f;
        return ground;
    }

    private static readonly HarmonyLib.AccessTools.FieldRef<ProjectileCE,bool> IgnoreRoof=
        HarmonyLib.AccessTools.FieldRefAccess<ProjectileCE,bool>("ignoreRoof");

    public string Description => Controller.settings.EnableAmmoSystem ?
        "Combat Extended · magazines and cargo ammunition" : "Combat Extended · ammunition system off";
    public bool Supports(Thing equipment,VerbProperties props) =>
        typeof(Verb_ShootCE).IsAssignableFrom(props.verbClass) &&
        !typeof(Verb_ShootMortarCE).IsAssignableFrom(props.verbClass) &&
        equipment.TryGetComp<CompAmmoUser>()!=null;
    private static AmmoSetDef Set(AircraftWeapon rail)
    {
        var set=DefDatabase<AmmoSetDef>.GetNamedSilentFail(rail.ammoSet);
        return (Controller.settings.GenericAmmo ? set?.similarTo : null) ?? set;
    }
    public string SupplyFor(AircraftWeapon weapon)
    {
        // Match Inspect, including generic calibers and per-set exemptions.
        var set=Set(weapon);
        if(set?.ammoTypes is not {Count:>0})return "No compatible ammunition";
        return AmmoUtility.IsAmmoSystemActive(set)?set.LabelCap.ToString():null;
    }
    public static IEnumerable<ThingDef> AircraftAmmo()
    {
        var ammo=new List<ThingDef>();
        foreach(var item in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            if(item.GetModExtension<AircraftWeapon>() is not { } spec)continue;
            var set=Set(spec);
            if(set?.ammoTypes==null){Log.Error("[Low Skies] Missing CE ammo set "+spec.ammoSet);continue;}
            foreach(var entry in set.ammoTypes)ammo.Add(entry.ammo);
        }
        return ammo;
    }
    private static AmmoSetDef Current(GunSpec gun,CompAmmoUser user)=>
        gun.BuiltIn!=null?Set(gun.BuiltIn):user?.CurAmmoSet;
    private static bool Valid(GunSpec gun,AmmoLink round)=>round?.ammo!=null && round.projectile?.projectile!=null &&
        (gun.Verb as VerbPropertiesCE)?.disallowedProjectileDefs?.Contains(round.projectile)!=true;
    private static AmmoLink FindType(GunSpec gun,AmmoSetDef set,ThingDef def)
    {
        if(def==null || set?.ammoTypes==null)return null;
        foreach(var link in set.ammoTypes)if(Valid(gun,link) && link.ammo==def)return link;
        return null;
    }
    // RimWorld scans all types in this assembly before it loads CE. Do not
    // emit iterator state machines with CE types in their interfaces or fields.
    private static List<AmmoSetDef> Calibers(GunSpec gun,CompAmmoUser user)
    {
        var sets=new List<AmmoSetDef>();
        var current=Current(gun,user);
        if(current!=null && AmmoUtility.IsAmmoSystemActive(current))sets.Add(current);
        if(user is CompVariableAmmoUser variable && variable.UsableAmmoSets!=null)
            foreach(var set in variable.UsableAmmoSets)
                if(set!=null && set!=current && AmmoUtility.IsAmmoSystemActive(set))sets.Add(set);
        return sets;
    }
    public IEnumerable<ThingDef> Choices(GunSpec gun)
    {
        var offered=new List<ThingDef>();
        if(gun==null)return offered;
        var user=gun.Weapon?.TryGetComp<CompAmmoUser>();
        if(user==null && gun.Colony)return StandardAmmunition.Instance.Choices(gun);
        foreach(var set in Calibers(gun,user)){
            if(set.ammoTypes==null)continue;
            foreach(var pair in set.ammoTypes)
                if(Valid(gun,pair) && !offered.Contains(pair.ammo))offered.Add(pair.ammo);
        }
        return offered;
    }
    private static AmmoLink FirstValid(GunSpec gun,AmmoSetDef set)
    {
        foreach(var entry in set.ammoTypes)if(Valid(gun,entry))return entry;
        return null;
    }
    private static AmmoSetDef ForPreference(GunSpec gun,CompAmmoUser user,ThingDef type)
    {
        var set=Current(gun,user);
        if(type!=null && FindType(gun,set,type)==null && user is CompVariableAmmoUser)
            foreach(var candidate in Calibers(gun,user))
                if(FindType(gun,candidate,type)!=null)return candidate;
        return set;
    }
    // CE takes one inventory item for an unmagazined weapon. The verb
    // multiplier applies only when deducting charges from a real magazine.
    private static int ShotCost(GunSpec gun,AmmoSetDef set,CompAmmoUser user)=>
        user is {HasMagazine:false}?1:
        Math.Max(1,(set?.ammoConsumedPerShot??1)*((gun.Verb as VerbPropertiesCE)?.ammoConsumedPerShotCount ?? 1));
    private static bool Enough(FiringContext shot,CompAmmoUser user,AmmoLink link,int cost)
    {
        if(!Valid(shot.Gun,link))return false;
        if(user?.HasMagazine!=true)return shot.Available(link.ammo)>=cost;
        int inGun=user.CurrentAmmo==link.ammo?user.CurMagCount:0;
        if(inGun>=cost)return true;
        if(inGun==0 && user.CurMagCount>0 && (shot.Door || !CanReturn(user.CurrentAmmo,user.CurMagCount)))return false;
        return Supply(shot,link.ammo,user.MagSize-inGun,out _)+inGun>=cost;
    }
    private static AmmoLink Select(FiringContext shot,ref AmmoSetDef set,CompAmmoUser user,bool useAmmo)
    {
        var gun=shot.Gun;
        if(!useAmmo)return FirstValid(gun,set);
        // A pinned round never silently falls back, even if the old magazine
        // is loaded. The old cartridges stay put until the replacement is ready.
        if(shot.Preferred!=null)return FindType(gun,set,shot.Preferred);
        int cost=ShotCost(gun,set,user);
        if(gun.Magazine?.Loaded is {} chamber && FindType(gun,set,chamber) is {} fixedRound)return fixedRound;
        if(user is {HasMagazine:true} && user.CurMagCount>=cost &&
            FindType(gun,set,user.CurrentAmmo) is {} loaded)return loaded;
        var requested=FindType(gun,set,user?.SelectedAmmo);
        if(Enough(shot,user,requested,cost))return requested;
        foreach(var pair in set.ammoTypes)if(Enough(shot,user,pair,cost))return pair;
        // Variable-caliber mounts prefer the current set. Only switch the
        // real weapon after ammunition is actually debited in Reload/Fire.
        if(!shot.Door && user is CompVariableAmmoUser){
            foreach(var next in Calibers(gun,user)){
                if(next==set || next.ammoTypes==null)continue;
                int needed=ShotCost(gun,next,user);
                foreach(var other in next.ammoTypes){
                    if(!Enough(shot,user,other,needed))continue;
                    set=next;
                    return other;
                }
            }
        }
        return requested ?? FirstValid(gun,set);
    }
    public Feed Inspect(FiringContext shot)
    {
        var gun=shot.Gun;
        if(gun==null)return default;
        // CE lists its binocular radio as a ranged weapon with a dummy
        // projectile. It places an artillery marker, never a bullet.
        if(gun.Verb!=null && typeof(Verb_MarkForArtillery).IsAssignableFrom(gun.Verb.verbClass)){
            bool ready=shot.Ship.Spawned && new Verb_MarkForArtillery {caster=shot.Ship}.MarkingConditionsMet();
            return new Feed(null,native:true,manual:true,
                blockReason:ready?null:"Artillery spotting requires a friendly mortar on this map.");
        }
        var user=gun.Weapon?.TryGetComp<CompAmmoUser>();
        var set=ForPreference(gun,user,shot.Preferred);
        bool hasSet=set?.ammoTypes is {Count:>0};
        bool useAmmo=hasSet && AmmoUtility.IsAmmoSystemActive(set);
        var link=hasSet?Select(shot,ref set,user,useAmmo):null;
        int perShot=ShotCost(gun,set,user);
        if(hasSet && link==null)return default;
        var round=link?.projectile??gun.Verb?.defaultProjectile;
        if(!hasSet && (round?.projectile is not ProjectilePropertiesCE || !typeof(ProjectileCE).IsAssignableFrom(round.thingClass))){
            if(gun.BuiltIn!=null)return default;
            return StandardAmmunition.Instance.Inspect(shot);
        }
        if(round?.projectile==null)return default;
        var cartridge=useAmmo?link.ammo:null;
        int count=useAmmo?shot.Available(cartridge):-1;
        float secondary=round.GetCompProperties<CompProperties_ExplosiveCE>()?.explosiveRadius ?? 0f;
        bool manual=gun.Verb!=null && (!gun.Verb.violent || typeof(Verb_ShootMortarCE).IsAssignableFrom(gun.Verb.verbClass));
        if(gun.Magazine is {} mag)return mag.Inspect(shot,round,cartridge,true,secondary);
        if(user is {HasMagazine:true}){
            bool change=cartridge!=null && user.CurMagCount>0 && user.CurrentAmmo!=cartridge;
            int room=user.MagSize-(change?0:user.CurMagCount);
            int items=room;
            int available=cartridge!=null?Supply(shot,cartridge,room,out items):-1;
            int ticks=MagazineDelay(shot,user,round,items);
            return new Feed(round,cartridge,count,perShot,user.CurMagCount,user.MagSize,ticks,secondary,
                user.CurrentAmmo,PackSize(cartridge),!change || (!shot.Door && CanReturn(user.CurrentAmmo,user.CurMagCount)),
                manual:manual,loadable:available);
        }
        return new Feed(round,cartridge,count,perShot,secondaryBlast:secondary,manual:manual);
    }
    public bool Reload(FiringContext shot,Feed feed)
    {
        if(shot.Gun.Magazine is {} mag)return mag.ReloadMatching(shot,feed);
        var user=shot.Gun.Weapon?.TryGetComp<CompAmmoUser>();
        if(user==null)return StandardAmmunition.Instance.Reload(shot,feed);
        if(!user.HasMagazine)return false;
        // Two wings may request the same last stack. Recheck at completion.
        var live=Inspect(shot);
        if(!live.CanLoad || feed.Cartridge!=live.Cartridge || live.Loaded!=feed.Loaded || live.Left!=feed.Left)return false;
        return Load(shot,user,live);
    }
    private static bool Load(FiringContext shot,CompAmmoUser user,Feed live,int maxItems=int.MaxValue)
    {
        if(live.Cartridge==null){
            if(user.UseAmmo)return false;
            user.CurMagCount=user.MagSize;
            return true;
        }
        if(live.Cartridge is not AmmoDef ammo)return false;
        var set=ForPreference(shot.Gun,user,ammo);
        if(FindType(shot.Gun,set,ammo)==null || !AmmoUtility.IsAmmoSystemActive(set))return false;
        int units=Supply(shot,ammo,live.Room,out int items,maxItems);
        if(items<=0)return false;
        int retained=live.Switching?0:live.Left;
        if(retained+units<live.PerShot)return false;
        // Publish the cargo change only after the actual gun has its new
        // rounds. VF listeners may immediately request missing spare ammo.
        var removed=shot.Ship.EventRegistry[Vehicles.VehicleEventDefOf.CargoRemoved];
        if(shot.Door){
            if(live.Switching || !shot.Spend(ammo,items))return false;
        }
        else using(new SmashTools.EventDisabler<Vehicles.VehicleEventDef>(removed)){
            if(live.Switching ? !Exchange(shot,user,ammo,items) : !shot.Spend(ammo,items))return false;
        }
        if(user is CompVariableAmmoUser variable && variable.CurAmmoSet!=set)
            variable.SelectedAmmoSet=set;
        user.SelectedAmmo=ammo;
        user.CurrentAmmo=ammo;
        user.CurMagCount=retained+units;
        if(shot.Door)shot.Shooter?.TryGetComp<CompInventory>()?.UpdateInventory();
        else removed.ExecuteEvents();
        if(live.Switching)shot.Ship.EventRegistry[Vehicles.VehicleEventDefOf.CargoAdded].ExecuteEvents();
        return true;
    }

    // CE 17.0 and 17.8 have different RayCast signatures. Keep that API behind
    // a lazy resolver so the JIT never binds an incompatible overload, even
    // on a flight carrying only ordinary ballistic guns.
    private static class Instant
    {
        private static readonly System.Reflection.MethodInfo ray=Resolve();
        private static System.Reflection.MethodInfo Resolve()
        {
            Type[] args={typeof(Thing),typeof(VerbProperties),typeof(Vector2),typeof(float),typeof(float),
                typeof(float),typeof(float),typeof(float),typeof(float),typeof(Thing),typeof(bool),typeof(float)};
            return typeof(ProjectileCE).GetMethod("RayCast",args) ??
                   typeof(ProjectileCE).GetMethod("RayCast",args[..^1]);
        }
        public static bool Available=>ray!=null;
        public static void Cast(ProjectileCE projectile,FiringContext shot,Vector2 from,float angle,
                                float turn,float height,float speed,float spread)
        {
            object[] args={shot.Ship,shot.Gun.Verb,from,angle,turn,height,speed,spread,.03f,shot.Gun.Weapon,false,shot.Gun.Range};
            ray.Invoke(projectile,ray.GetParameters().Length==12?args:args[..^1]);
        }
    }

    public bool Fire(FiringContext shot,Feed feed,LocalTargetInfo target,Vector3 muzzle)
    {
        if(!feed.CanFire)return false;
        if(feed.Native || feed.Projectile.projectile is not ProjectilePropertiesCE props ||
           !typeof(ProjectileCE).IsAssignableFrom(feed.Projectile.thingClass))
            return StandardAmmunition.Instance.Fire(shot,feed,target,muzzle);
        if(props.isInstant && !Instant.Available)return false;
        var h=shot.Ship;
        // Both supported CE trajectory workers project one unit of
        // physical height 0.84 cells up-screen. Retain the barrel XZ even
        // when the aircraft is climbing away from the point of release.
        Vector3 src=muzzle;
        src.y=muzzle.y/AirProjection.RisePerUnit;
        Vector3 dst=AimPoint(target);
        float speed=props.speed;
        // Flare guns and reloadable CE launchers get their velocity from
        // the launcher and the chosen shot distance. Their projectile
        // definition often has no fixed speed.
        if(shot.Gun.Weapon?.TryGetComp<CompCharges>() is {} charges){
            if(!charges.GetChargeBracket((dst-src).MagnitudeHorizontal(),src.y,props.GravityPerWidth,out var charge))
                return false;
            speed=charge.x;
        }
        if(!props.isInstant && (!float.IsFinite(speed) || speed<=0f))return false;
        var trajectory=props.TrajectoryWorker;
        float angle=trajectory.ShotAngle(props,src,dst,speed);
        float turn=trajectory.ShotRotation(props,src,dst);
        if(!float.IsFinite(angle) || !float.IsFinite(turn))return false;
        if(shot.Gun.Magazine is {} mag){
            if(!mag.Consume(shot,feed))return false;
        }
        else if(feed.Capacity!=0)
        {
            var user=shot.Gun.Weapon?.TryGetComp<CompAmmoUser>();
            if(user==null || !user.HasMagazine || user.CurMagCount<feed.PerShot ||
               (user.UseAmmo && (feed.Cartridge==null || user.CurrentAmmo!=feed.Cartridge)))return false;
            user.CurMagCount-=feed.PerShot;
        }
        else if(feed.Cartridge!=null){
            if(!shot.Spend(feed.Cartridge,feed.PerShot))return false;
            if(shot.Gun.Weapon?.TryGetComp<CompAmmoUser>() is {} loose && feed.Cartridge is AmmoDef type){
                if(loose is CompVariableAmmoUser variable)variable.SelectedAmmoSet=ForPreference(shot.Gun,loose,type);
                loose.SelectedAmmo=type;
                loose.CurrentAmmo=type;
                if(shot.Door)shot.Shooter?.TryGetComp<CompInventory>()?.UpdateInventory();
            }
        }
        float spread=shot.Gun.BuiltIn==null?shot.Gun.Weapon.GetStatValue(CE_StatDefOf.ShotSpread):.16f;
        spread*=props.spreadMult;
        float drift=shot.Inaccuracy*(shot.Gun.Rocket?.52f:.86f);
        turn+=Rand.Range(-drift,drift);
        angle+=Mathf.Deg2Rad*Rand.Range(-drift,drift)*.45f;
        for(int i=0;i<Math.Max(1,props.pelletCount);i++)
        {
            var projectile=(ProjectileCE)ThingMaker.MakeThing(feed.Projectile);
            GenSpawn.Spawn(projectile,src.Yto0().ToIntVec3(),h.Map);
            projectile.canTargetSelf=false;
            projectile.minCollisionDistance=1f;
            projectile.intendedTarget=target;
            projectile.mount=h;
            projectile.AccuracyFactor=1f;
            var from=new Vector2(src.x,src.z);
            float a=angle+Mathf.Deg2Rad*Rand.Range(-spread,spread);
            float r=turn+Rand.Range(-spread,spread);
            if(props.isInstant)
                Instant.Cast(projectile,shot,from,a,r,src.y,speed,spread);
            else {
                projectile.Launch(h,from,a,r,src.y,speed,shot.Gun.Weapon);
                // CE normally exempts high launchers over roofs from every
                // roof test. An airborne round starts above that first roof
                // but must still collide with a roof on the way down.
                if(!props.flyOverhead)IgnoreRoof(projectile)=false;
                if(shot.Gun.Integrated)projectile.equipmentDef=shot.Gun.WeaponDef;
                // CE normally eases a foot soldier's round up from the
                // ground. An elevated barrel already shows its true height.
                projectile.ticksToTruePosition=0;
            }
        }
        return true;
    }
}
