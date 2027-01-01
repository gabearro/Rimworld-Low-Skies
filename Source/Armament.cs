using System;
using HarmonyLib;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace LowSkies;

// VF-installed weapons reference this profile without making a physical item.
// Pre-1.5 stock and ordinary guns keep their original cargo ownership.
public sealed class AircraftWeapon : DefModExtension
{
    public string ammoSet, vanillaProjectile, sprite;
    public SoundDef sound;
    public float range, minRange;
    public int burst, interval, warmup, cooldown;
    public bool rocket;
}

public sealed class GunSpec
{
    public readonly Thing Weapon;
    public readonly ThingDef WeaponDef;
    public bool Integrated=>Weapon==null;
    public readonly AircraftWeapon BuiltIn;
    public readonly VerbProperties Verb;
    public readonly SoundDef Sound;
    public readonly float Range, Minimum;
    public readonly int Burst, Spacing, Warmup, Cooldown;
    public bool Rocket => BuiltIn?.rocket==true;
    public string Sprite => BuiltIn?.sprite ?? "Swivel";
    private GunSpec(Thing item, AircraftWeapon type, VerbProperties verb,ThingDef hardware=null)
    {
        Weapon=item; WeaponDef=hardware??item.def; BuiltIn=type; Verb=verb;
        Sound=type?.sound ?? verb?.soundCast;
        Range=type?.range ?? verb.range;
        Minimum=Mathf.Max(3,type?.minRange ?? verb.minRange);
        Burst=Mathf.Clamp(type?.burst ?? verb.burstShotCount,1,100);
        Spacing=Math.Max(1,type?.interval ?? verb.ticksBetweenBurstShots);
        Warmup=Math.Max(10,type?.warmup ?? Mathf.RoundToInt(verb.warmupTime*60));
        Cooldown=Math.Max(10,type?.cooldown ?? Mathf.RoundToInt(item.GetStatValue(StatDefOf.RangedWeapon_Cooldown)*60));
    }
    internal static GunSpec IntegratedWeapon(ThingDef weapon)
    {
        var type=weapon?.GetModExtension<AircraftWeapon>();
        return type==null || Ballistics.Unavailable?null:new GunSpec(null,type,null,weapon);
    }
    public static GunSpec For(Thing gun)
    {
        if(gun==null || gun.Destroyed || gun.stackCount!=1 || Ballistics.Unavailable)return null;
        var type=gun.def.GetModExtension<AircraftWeapon>();
        if(type!=null)return new GunSpec(gun,type,null);
        // Only ordinary repeating direct-fire weapons. One-use, charge-limited,
        // thrown, artillery, beam and special ability verbs need their own jobs.
        if(!gun.def.IsRangedWeapon || gun.def.destroyOnDrop || gun.def.Verbs==null)return null;
        var verb=gun.def.Verbs.FirstOrDefault(v=>v.isPrimary && v.violent && v.Ranged);
        if(verb==null || verb.range<4 || verb.defaultProjectile?.projectile is not {flyOverhead:false} ||
           verb.defaultProjectile.projectile.explosionRadius>0 || !Ballistics.Current.Supports(gun,verb))return null;
        if(gun is ThingWithComps gear && gear.AllComps.Any(c=>c is RimWorld.Utility.IReloadableComp || c is CompChangeableProjectile))return null;
        return new GunSpec(gun,null,verb);
    }
}

// One interface isolates all Combat Extended types in a conditionally loaded DLL.
public interface IAmmunition
{
    string Description {get;}
    bool Supports(Thing equipment,VerbProperties props);
    IEnumerable<ThingDef> Choices(GunSpec gun);
    Feed Inspect(FiringContext shot);
    bool Reload(FiringContext shot,Feed feed);
    bool Fire(FiringContext shot,Feed feed,LocalTargetInfo target,Vector3 muzzle);
}
public static class Ballistics
{
    public static IAmmunition Current {get;set;}=new StandardAmmunition();
    public static bool Unavailable => Current is StandardAmmunition && ModsConfig.IsActive("CETeam.CombatExtended");
}

// A snapshot of the next round. No rounds are materialized or taken while
// drawing the panel, tracking a target, or starting a reload.
public readonly struct Feed
{
    public readonly ThingDef Projectile, Cartridge;
    public readonly int Left, Capacity, Reserve, PerShot, ReloadTicks;
    public readonly float BlastRadius;
    public Feed(ThingDef projectile,ThingDef cartridge=null,int reserve=-1,int perShot=1,
                int left=0,int capacity=0,int reloadTicks=0,float secondaryBlast=0f)
    {
        Projectile=projectile;Cartridge=cartridge;Reserve=reserve;PerShot=Math.Max(1,perShot);
        Left=left;Capacity=capacity;ReloadTicks=reloadTicks;
        BlastRadius=Math.Max(secondaryBlast,projectile?.projectile?.explosionRadius ?? 0f);
    }
    public bool NeedsReload => Capacity>0 && Left<PerShot;
    public bool CanFire => Projectile!=null && !NeedsReload && (Capacity>0 || Reserve<0 || Reserve>=PerShot);
    public bool CanLoad => NeedsReload && (Reserve<0 || Reserve+Left>=PerShot) && Projectile!=null;
    public bool Explosive => BlastRadius>0;
    public string Summary
    {
        get {
            string mag=Capacity>0?$"{Left}/{Capacity} · ":"";
            string rounds=Reserve<0?"no loose ammo required":$"{Reserve} × {Cartridge?.label ?? "rounds"}";
            return Projectile==null ? "Unsupported round" : mag+rounds;
        }
    }
}

public readonly struct FiringContext
{
    public readonly Helicopter Ship;
    public readonly GunSpec Gun;
    public readonly Pawn Shooter;
    public readonly ThingDef Preferred;
    public readonly bool Door;
    public FiringContext(Helicopter craft,GunSpec gun,Pawn who,bool door,ThingDef chosen)
    {Ship=craft;Gun=gun;Shooter=who;Door=door;Preferred=chosen;}
    public int Skill => Shooter?.skills?.GetSkill(SkillDefOf.Shooting)?.Level ?? 4;
    public float Inaccuracy => (Door?1.32f:1f)*(Ship.InMotion?1.48f:1f)*Mathf.Lerp(1.7f,.45f,Skill/20f);
    public int Available(ThingDef type)
    {
        if(type==null)return 0;
        int n=Ship.inventory.innerContainer.TotalStackCountOfDef(type);
        if(Door)n+=Shooter?.inventory?.innerContainer?.TotalStackCountOfDef(type) ?? 0;
        return n;
    }
    private static int Consume(ThingOwner store,ThingDef ammo,int amount)
    {
        if(store==null)return amount;
        for(int i=store.Count-1;i>=0 && amount>0;i--)
        {
            var stack=store[i];
            if(stack.def!=ammo)continue;
            int n=Math.Min(stack.stackCount,amount);
            var taken=store.Take(stack,n);
            if(taken==null)continue;
            amount-=taken.stackCount;
            taken.Destroy();
        }
        return amount;
    }
    public bool Spend(ThingDef type,int n)
    {
        if(n<1 || Available(type)<n)return false;
        int left=Door?Consume(Shooter?.inventory?.innerContainer,type,n):n;
        return Consume(Ship.inventory.innerContainer,type,left)==0;
    }
}

internal sealed class StandardAmmunition : IAmmunition
{
    public string Description => "Standard gunfire · rockets consume high-explosive shells";
    public bool Supports(Thing equipment,VerbProperties props) =>
        props.verbClass==typeof(Verb_Shoot) && typeof(Projectile).IsAssignableFrom(props.defaultProjectile.thingClass);
    // A real projectile needs the weapon definition for kill credit and rocket
    // exhaust, but the refit has no physical Thing to scribe as equipment.
    private static readonly AccessTools.FieldRef<Projectile,ThingDef> SourceWeapon=
        AccessTools.FieldRefAccess<Projectile,ThingDef>("equipmentDef");
    private static ThingDef Warhead => ThingDef.Named("Shell_HighExplosive");
    public IEnumerable<ThingDef> Choices(GunSpec gun){if(gun.Rocket)yield return Warhead;}
    public Feed Inspect(FiringContext shot)
    {
        var gun=shot.Gun;
        var projectile=gun.BuiltIn!=null?ThingDef.Named(gun.BuiltIn.vanillaProjectile):gun.Verb.defaultProjectile;
        return gun.Rocket ? new Feed(projectile,Warhead,shot.Available(Warhead)) : new Feed(projectile);
    }
    public bool Reload(FiringContext shot,Feed feed)=>false;
    public bool Fire(FiringContext shot,Feed feed,LocalTargetInfo target,Vector3 muzzle)
    {
        if(!feed.CanFire || (feed.Cartridge!=null && !shot.Spend(feed.Cartridge,feed.PerShot)))return false;
        var h=shot.Ship;
        float range=h.Position.DistanceTo(target.Cell);
        float precision=shot.Gun.Verb?.GetHitChanceFactor(shot.Gun.Weapon,range) ?? (shot.Gun.Rocket?.95f:.89f);
        float chance=Mathf.Clamp(precision*(1-.33f*shot.Inaccuracy*range/shot.Gun.Range),.08f,.98f);
        var used=target;
        if(!Rand.Chance(chance)){
            var error=GenRadial.RadialPattern[Rand.Range(1,GenRadial.NumCellsInRadius(Mathf.Max(1.5f,range*.085f*shot.Inaccuracy)))];
            var cell=target.Cell+error;
            if(cell.InBounds(h.Map))used=new LocalTargetInfo(cell);
        }
        var round=(Projectile)GenSpawn.Spawn(feed.Projectile,muzzle.Yto0().ToIntVec3(),h.Map);
        var flags=ProjectileHitFlags.IntendedTarget|ProjectileHitFlags.NonTargetPawns|ProjectileHitFlags.NonTargetWorld;
        round.Launch(h,muzzle,used,target,flags,preventFriendlyFire:true,equipment:shot.Gun.Weapon);
        if(shot.Gun.Integrated)SourceWeapon(round)=shot.Gun.WeaponDef;
        return true;
    }
}
