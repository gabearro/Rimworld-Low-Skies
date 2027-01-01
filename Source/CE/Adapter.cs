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

public sealed class CeAmmunition : IAmmunition
{
    public string Description => Controller.settings.EnableAmmoSystem ?
        "Combat Extended · magazines and cargo ammunition" : "Combat Extended · ammunition system off";
    public bool Supports(Thing equipment,VerbProperties props) =>
        props.verbClass==typeof(Verb_ShootCE) && equipment.TryGetComp<CompAmmoUser>()!=null;
    private static AmmoSetDef Set(AircraftWeapon rail)
    {
        var set=DefDatabase<AmmoSetDef>.GetNamedSilentFail(rail.ammoSet);
        return (Controller.settings.GenericAmmo ? set?.similarTo : null) ?? set;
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
    public IEnumerable<ThingDef> Choices(GunSpec gun)
    {
        var set=gun.BuiltIn!=null?Set(gun.BuiltIn):gun.Weapon?.TryGetComp<CompAmmoUser>()?.CurAmmoSet;
        var ammo=new List<ThingDef>();
        if(set?.ammoTypes!=null && AmmoUtility.IsAmmoSystemActive(set))
            foreach(var pair in set.ammoTypes)ammo.Add(pair.ammo);
        return ammo;
    }
    private static AmmoLink FindType(List<AmmoLink> types,ThingDef def)
    {
        foreach(var link in types)if(link.ammo==def)return link;
        return null;
    }
    private static AmmoLink Select(FiringContext shot,AmmoSetDef set,CompAmmoUser user,bool useAmmo)
    {
        var types=set.ammoTypes;
        if(!useAmmo)return types[0];
        // Never relabel loaded cartridges. A preference applies on the next reload.
        if(user is {HasMagazine:true,CurMagCount:>0} && user.CurrentAmmo!=null)
            return FindType(types,user.CurrentAmmo);
        if(shot.Preferred!=null){
            var chosen=FindType(types,shot.Preferred);
            if(chosen!=null)return chosen;
        }
        if(user?.SelectedAmmo!=null && shot.Available(user.SelectedAmmo)>0){
            var chosen=FindType(types,user.SelectedAmmo);
            if(chosen!=null)return chosen;
        }
        foreach(var pair in types)if(shot.Available(pair.ammo)>0)return pair;
        return types[0];
    }
    public Feed Inspect(FiringContext shot)
    {
        var gun=shot.Gun;
        var user=gun.Weapon?.TryGetComp<CompAmmoUser>();
        var set=gun.BuiltIn!=null?Set(gun.BuiltIn):user?.CurAmmoSet;
        if(set?.ammoTypes is not {Count:>0})return default;
        bool useAmmo=AmmoUtility.IsAmmoSystemActive(set);
        var link=Select(shot,set,user,useAmmo);
        var round=link?.projectile;
        if(round?.projectile is not ProjectilePropertiesCE {flyOverhead:false} ||
           !typeof(ProjectileCE).IsAssignableFrom(round.thingClass))return default;
        int perShot=Math.Max(1,set.ammoConsumedPerShot*((gun.Verb as VerbPropertiesCE)?.ammoConsumedPerShotCount ?? 1));
        var cartridge=useAmmo?link.ammo:null;
        int count=useAmmo?shot.Available(cartridge):-1;
        // HEAT and some high-explosive bullets use a CE component on top of
        // direct impact. Include its blast in both manual and auto checks.
        float secondary=round.GetCompProperties<CompProperties_ExplosiveCE>()?.explosiveRadius ?? 0f;
        if(user is {HasMagazine:true})
            return new Feed(round,cartridge,count,perShot,user.CurMagCount,user.MagSize,Math.Max(12,Mathf.CeilToInt(user.ReloadTime*60)),secondary);
        return new Feed(round,cartridge,count,perShot,secondaryBlast:secondary);
    }
    public bool Reload(FiringContext shot,Feed feed)
    {
        var user=shot.Gun.Weapon?.TryGetComp<CompAmmoUser>();
        if(!feed.CanLoad || user==null || !user.HasMagazine)return false;
        int room=user.MagSize-user.CurMagCount;
        int units=room;
        if(user.UseAmmo)
        {
            if(feed.Cartridge is not AmmoDef ammo || (user.CurMagCount>0 && user.CurrentAmmo!=ammo))return false;
            int unitSize=Math.Max(1,ammo.ammoCount);
            int items=Math.Min(room/unitSize,shot.Available(ammo));
            if(items<=0 || !shot.Spend(ammo,items))return false;
            user.SelectedAmmo=ammo;
            user.CurrentAmmo=ammo;
            units=items*unitSize;
        }
        // CE's normal job driver needs a spawned pawn. Its magazine lives on
        // the actual gun and remains attached to it when the pawn disembarks.
        user.CurMagCount+=units;
        if(shot.Door)shot.Shooter?.TryGetComp<CompInventory>()?.UpdateInventory();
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
        if(!feed.CanFire || feed.Projectile.projectile is not ProjectilePropertiesCE props ||
            (props.isInstant && !Instant.Available))return false;
        var h=shot.Ship;
        // Both supported CE trajectory workers project one unit of
        // physical height 0.84 cells up-screen. Retain the barrel XZ even
        // when the aircraft is climbing away from the point of release.
        Vector3 src=muzzle;
        src.y=muzzle.y/AirProjection.RisePerUnit;
        Vector3 dst=target.Cell.ToVector3Shifted();
        dst.y=.1f;
        if(target.HasThing){
            var bounds=CE_Utility.GetBoundsFor(target.Thing);
            dst=bounds.center;
            dst.y=Mathf.Max(.12f,dst.y);
        }
        float speed=props.speed;
        var trajectory=props.TrajectoryWorker;
        float angle=trajectory.ShotAngle(props,src,dst,speed);
        float turn=trajectory.ShotRotation(props,src,dst);
        if(!float.IsFinite(angle) || !float.IsFinite(turn))return false;
        if(feed.Capacity!=0)
        {
            var user=shot.Gun.Weapon?.TryGetComp<CompAmmoUser>();
            if(user==null || user.CurMagCount<feed.PerShot)return false;
            user.CurMagCount-=feed.PerShot;
        }
        else if(feed.Cartridge!=null && !shot.Spend(feed.Cartridge,feed.PerShot))return false;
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
                if(shot.Gun.Integrated)projectile.equipmentDef=shot.Gun.WeaponDef;
                // CE normally eases a foot soldier's round up from the
                // ground. An elevated barrel already shows its true height.
                projectile.ticksToTruePosition=0;
            }
        }
        return true;
    }
}
