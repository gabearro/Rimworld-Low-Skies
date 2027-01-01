using System;
using HarmonyLib;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Vehicles;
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
    public int magazine, reloadTicks, shotsPerItem=1, itemsPerShot=1, ceMagazine, ceReloadTicks;
    public bool rocket;
}

public sealed class GunSpec
{
    public readonly Thing Weapon;
    public readonly ThingDef WeaponDef;
    public bool Integrated=>Weapon==null;
    public readonly AircraftWeapon BuiltIn;
    public AircraftMagazine Magazine {get;internal set;}
    public readonly VerbProperties Verb;
    // A native verb is created only for a gun that does not launch a conventional
    // projectile (e.g. the Biotech beam graser). Never tick the pawn's own tracker.
    internal NativeEmitter Emitter;
    public bool Colony=>BuiltIn==null;
    public readonly SoundDef Sound;
    public readonly float Range, Minimum;
    public readonly int Burst, Spacing, Warmup, Cooldown;
    public bool Rocket => BuiltIn?.rocket==true;
    public string Sprite => BuiltIn?.sprite ?? "Swivel";
    private GunSpec(Thing item, AircraftWeapon type, VerbProperties verb,ThingDef hardware=null)
    {
        Weapon=item; WeaponDef=hardware??item.def; BuiltIn=type; Verb=verb;
        Sound=type?.sound ?? verb?.soundCast;
        Range=type?.range ?? Mathf.Max(1f,verb.range);
        if(verb!=null && verb.LaunchesProjectile)
            Range*=Mathf.Max(.01f,item.GetStatValue(StatDefOf.RangedWeapon_RangeMultiplier));
        Minimum=Mathf.Max(Mathf.Min(3,Mathf.Floor(Range)),type?.minRange ?? verb.minRange);
        Burst=Math.Max(1,type?.burst ?? verb.burstShotCount);
        Spacing=Math.Max(1,type?.interval ?? verb.ticksBetweenBurstShots);
        float delay=verb==null?0f:verb.warmupTime*(verb.LaunchesProjectile?item.GetStatValue(StatDefOf.RangedWeapon_WarmupMultiplier):1f);
        Warmup=Math.Max(10,type?.warmup ?? Mathf.RoundToInt(delay*60));
        Cooldown=Math.Max(10,type?.cooldown ?? Mathf.RoundToInt(item.GetStatValue(StatDefOf.RangedWeapon_Cooldown)*60));
    }
    internal static GunSpec IntegratedWeapon(ThingDef weapon)
    {
        var type=weapon?.GetModExtension<AircraftWeapon>();
        return type==null || Ballistics.Unavailable?null:new GunSpec(null,type,null,weapon);
    }
    public static bool ConsumedByShot(VerbProperties verb)
    {
        if(verb?.verbClass==null)return true;
        if(typeof(Verb_ShootOneUse).IsAssignableFrom(verb.verbClass) ||
           typeof(Verb_LaunchProjectileStaticOneUse).IsAssignableFrom(verb.verbClass))return true;
        // A one-round magazine can be reloaded. These verb families destroy
        // the launcher itself. Walk the ancestry for CE grenades and mod subclasses.
        for(Type t=verb.verbClass;t!=null && t!=typeof(Verb);t=t.BaseType){
            string name=t.Name;
            if(name.Contains("OneUse",StringComparison.OrdinalIgnoreCase) ||
               name.Contains("SingleUse",StringComparison.OrdinalIgnoreCase))return true;
        }
        return false;
    }
    public static GunSpec For(Thing gun)=>For(gun,true);
    internal static GunSpec For(Thing gun,bool mount)
    {
        if(gun==null || gun.Destroyed || gun.stackCount<=0 || Ballistics.Unavailable)return null;
        var type=gun.def.GetModExtension<AircraftWeapon>();
        if(type!=null)return new GunSpec(gun,type,null);
        if(!gun.def.IsRangedWeapon || gun.def.Verbs==null)return null;
        if(gun.TryGetComp<CompApparelReloadable>() is {MaxCharges:<=1,Props.destroyOnEmpty:true})return null;
        VerbProperties chosen=null;
        foreach(var v in gun.def.Verbs){
            if(v==null || v.IsMeleeAttack || ConsumedByShot(v))continue;
            // Keep the separate restrictions on firing a personal gun out of a door.
            if(!mount && (!v.isPrimary || !v.violent || !v.Ranged || v.range<4 ||
                v.defaultProjectile?.projectile is not {flyOverhead:false} ||
                v.defaultProjectile.projectile.explosionRadius>0 || !Ballistics.Current.Supports(gun,v)))continue;
            if(chosen==null || v.isPrimary)chosen=v;
            if(v.isPrimary)break;
        }
        if(chosen==null)return null;
        // CompEquippableAbilityReloadable is common on unique weapons. Its
        // secondary ability's charges have no bearing on the regular shot.
        if(!mount && gun.TryGetComp<CompChangeableProjectile>()!=null)return null;
        return new GunSpec(gun,null,chosen);
    }
}

// One interface isolates all Combat Extended types in a conditionally loaded DLL.
public interface IAmmunition
{
    string Description {get;}
    // A null value means that the weapon reloads without drawing supplies.
    string SupplyFor(AircraftWeapon weapon);
    bool Supports(Thing equipment,VerbProperties props);
    IEnumerable<ThingDef> Choices(GunSpec gun);
    Feed Inspect(FiringContext shot);
    bool Reload(FiringContext shot,Feed feed);
    bool Fire(FiringContext shot,Feed feed,LocalTargetInfo target,Vector3 muzzle);
}
// Manual service of a fitted colony gun. The caller handles crew, orders
// and timing. Preview calls never spend cargo or change the ammunition choice.
public interface IMagazineControl
{
    bool CanReload(FiringContext shot);
    bool CanUnload(FiringContext shot);
    int ReloadTicks(FiringContext shot);
    bool Reload(FiringContext shot);
    bool Unload(FiringContext shot);
}
public static class Ballistics
{
    public static IAmmunition Current {get;set;}=StandardAmmunition.Instance;
    public static bool Unavailable => Current is StandardAmmunition && ModsConfig.IsActive("CETeam.CombatExtended");
}

// A snapshot of the next round. No rounds are materialized or taken while
// drawing the panel, tracking a target, or starting a reload.
public readonly struct Feed
{
    public readonly ThingDef Projectile, Cartridge, Loaded;
    public readonly int Left, Capacity, Reserve, PerShot, ReloadTicks, UnitsPerItem, ItemsPerShot;
    public readonly float BlastRadius;
    private readonly int incoming;
    public readonly string BlockReason;
    public readonly bool Native,ManualOnly,CanExchange;
    public Feed(ThingDef projectile,ThingDef cartridge=null,int reserve=-1,int perShot=1,
                int left=0,int capacity=0,int reloadTicks=0,float secondaryBlast=0f,
                ThingDef loaded=null,int unitsPerItem=1,bool canExchange=true,bool native=false,bool manual=false,int loadable=-1,string blockReason=null,int itemsPerShot=1)
    {
        Projectile=projectile;Cartridge=cartridge;Reserve=reserve;PerShot=Math.Max(1,perShot);
        Left=left;Capacity=capacity;ReloadTicks=reloadTicks;Loaded=loaded;
        UnitsPerItem=Math.Max(1,unitsPerItem);ItemsPerShot=Math.Max(1,itemsPerShot);CanExchange=canExchange;
        BlastRadius=Math.Max(secondaryBlast,projectile?.projectile?.explosionRadius ?? 0f);
        Native=native;
        incoming=loadable;BlockReason=blockReason;
        ManualOnly=manual || BlastRadius>0f || projectile?.projectile?.flyOverhead==true;
    }
    public bool Switching=>Capacity>0 && Left>0 && Cartridge!=null && Loaded!=Cartridge;
    public bool NeedsReload=>Capacity>0 && (Switching || Left<PerShot);
    public bool CanFire=>BlockReason==null && (Native || Projectile!=null) && !NeedsReload && (Capacity>0 || Reserve<0 || Reserve>=PerShot);
    public int Room=>Capacity-(Switching?0:Left);
    public bool CanLoad=>BlockReason==null && NeedsReload && CanExchange && (Native || Projectile!=null) && Capacity>=PerShot &&
        (incoming>=0 ? incoming+(Switching?0:Left)>=PerShot :
            Reserve<0 || Math.Min(Room/UnitsPerItem,Reserve)*UnitsPerItem+(Switching?0:Left)>=PerShot);
    public bool Explosive=>BlastRadius>0;
    public string Summary
    {
        get {
            if(BlockReason!=null)return BlockReason;
            if(!Native && Projectile==null)return "No usable round";
            if(Switching && !CanExchange)return "Use the remaining "+Loaded?.label+" first";
            string mag=Capacity>0?$"{Left}/{Capacity} · ":"";
            if(Switching)return $"{Left} × {Loaded?.label} loaded · {Reserve} × {Cartridge.label} in cargo";
            if(Reserve<0)return Capacity>0?$"{Left}/{Capacity} loaded":"";
            return mag+$"{Reserve} × {Cartridge?.label ?? "rounds"}";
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
    private static int Consume(Pawn holder,ThingDef ammo,int amount)
    {
        var store=holder?.inventory?.innerContainer;
        if(store==null)return amount;
        for(int i=store.Count-1;i>=0 && amount>0;i--)
        {
            var stack=store[i];
            if(stack.def!=ammo)continue;
            int n=Math.Min(stack.stackCount,amount);
            var taken=holder is VehiclePawn craft?craft.TakeFromInventory(stack,n):store.Take(stack,n);
            if(taken==null)continue;
            amount-=taken.stackCount;
            taken.Destroy();
        }
        return amount;
    }
    public bool Spend(ThingDef type,int n)
    {
        if(n<1 || Available(type)<n)return false;
        int left=Door?Consume(Shooter,type,n):n;
        if(left==0)return true;
        // Match VF turret reloads. A split stack should invalidate cargo stats once.
        var removed=Ship.EventRegistry[VehicleEventDefOf.CargoRemoved];
        int remaining;
        using(new SmashTools.EventDisabler<VehicleEventDef>(removed))
            remaining=Consume(Ship,type,left);
        if(remaining!=left)removed.ExecuteEvents();
        return remaining==0;
    }
}

public sealed class StandardAmmunition : IAmmunition
{
    public static readonly StandardAmmunition Instance=new();
    public string Description => "Aircraft guns use steel · rockets use chemfuel or high-explosive shells";
    public string SupplyFor(AircraftWeapon weapon)=>weapon.rocket?
        $"{weapon.itemsPerShot} chemfuel or 1 HE shell per rocket":
        weapon.shotsPerItem==1?"1 steel per shot":$"1 steel per {weapon.shotsPerItem} shots";
    public bool Supports(Thing equipment,VerbProperties props) =>
        typeof(Verb_LaunchProjectile).IsAssignableFrom(props.verbClass) && typeof(Projectile).IsAssignableFrom(props.defaultProjectile?.thingClass);
    // A real projectile needs the weapon definition for kill credit and rocket
    // exhaust, but the refit has no physical Thing to scribe as equipment.
    private static readonly AccessTools.FieldRef<Projectile,ThingDef> SourceWeapon=
        AccessTools.FieldRefAccess<Projectile,ThingDef>("equipmentDef");
    private static ThingDef Warhead => ThingDef.Named("Shell_HighExplosive");
    public IEnumerable<ThingDef> Choices(GunSpec gun)
    {
        if(gun==null)yield break;
        if(gun.BuiltIn!=null){
            yield return gun.Rocket?ThingDefOf.Chemfuel:ThingDefOf.Steel;
            if(gun.Rocket)yield return Warhead;
            yield break;
        }
        if(gun.Weapon?.TryGetComp<CompApparelReloadable>()?.AmmoDef is {} refill){yield return refill;yield break;}
        if(gun.Weapon?.TryGetComp<CompChangeableProjectile>() is not {} chamber)yield break;
        foreach(var def in DefDatabase<ThingDef>.AllDefsListForReading)
            if(def.projectileWhenLoaded?.projectile!=null && chamber.allowedShellsSettings.AllowedToAccept(def))
                yield return def;
    }
    public Feed Inspect(FiringContext shot)
    {
        var gun=shot.Gun;
        if(gun==null)return default;
        if(gun.BuiltIn!=null){
            var shell=ThingDef.Named(gun.BuiltIn.vanillaProjectile);
            var ammo=shot.Preferred ?? gun.Magazine?.Loaded;
            if(ammo==null)ammo=!gun.Rocket?ThingDefOf.Steel:
                shot.Available(ThingDefOf.Chemfuel)<gun.BuiltIn.itemsPerShot && shot.Available(Warhead)>0?
                    Warhead:ThingDefOf.Chemfuel;
            return gun.Magazine?.Inspect(shot,shell,ammo,false)??default;
        }
        if(gun.Weapon.TryGetComp<CompChangeableProjectile>() is {} chamber){
            var shell=chamber.LoadedShell ?? shot.Preferred ?? Choices(gun).FirstOrDefault(d=>shot.Available(d)>0) ?? Choices(gun).FirstOrDefault();
            return shell==null?default:new Feed(shell.projectileWhenLoaded,shell,chamber.Loaded?-1:shot.Available(shell),manual:true);
        }
        var projectile=gun.Verb.defaultProjectile;
        bool native=projectile?.projectile==null || !typeof(Projectile).IsAssignableFrom(projectile.thingClass);
        var secondary=projectile?.GetCompProperties<CompProperties_Explosive>()?.explosiveRadius??0;
        bool manual=native || gun.Verb.CausesExplosion || !gun.Verb.violent;
        if(gun.Weapon.TryGetComp<CompApparelReloadable>() is {} pack){
            int count=shot.Available(pack.AmmoDef);
            int gain=Refill(pack,count,out _);
            return new Feed(native?null:projectile,pack.AmmoDef,count,left:pack.RemainingCharges,
                capacity:pack.MaxCharges,reloadTicks:Math.Max(12,pack.BaseReloadTicks),secondaryBlast:secondary,
                loaded:pack.AmmoDef,native:native,manual:manual,loadable:gain);
        }
        return new Feed(native?null:projectile,secondaryBlast:secondary,native:native,manual:manual);
    }
    // A modded gun may use RimWorld's replenishable primary charges.
    // Secondary CompEquippableAbilityReloadable charges are separate.
    private static int Refill(CompApparelReloadable pack,int count,out int cost)
    {
        cost=0;
        if(pack.AmmoDef==null || count==0 || !pack.NeedsReload(false))return 0;
        int missing=pack.MaxCharges-pack.RemainingCharges;
        if(pack.Props.ammoCountToRefill>0){
            if(count<pack.Props.ammoCountToRefill)return 0;
            cost=pack.Props.ammoCountToRefill;
            return missing;
        }
        int per=Math.Max(1,pack.Props.ammoCountPerCharge);
        int charges=Math.Min(missing,count/per);
        cost=charges*per;
        return charges;
    }
    private static readonly AccessTools.FieldRef<CompApparelVerbOwner_Charged,int> Charges=
        AccessTools.FieldRefAccess<CompApparelVerbOwner_Charged,int>("remainingCharges");
    public bool Reload(FiringContext shot,Feed feed)
    {
        if(shot.Gun?.Magazine is {} mag)return mag.ReloadMatching(shot,feed);
        var pack=shot.Gun?.Weapon?.TryGetComp<CompApparelReloadable>();
        if(pack==null || !feed.CanLoad || feed.Cartridge!=pack.AmmoDef || feed.Left!=pack.RemainingCharges)return false;
        int gain=Refill(pack,shot.Available(pack.AmmoDef),out int cost);
        if(gain<=0 || !shot.Spend(pack.AmmoDef,cost))return false;
        // The normal apparel job tries to play a sound on a wearer. A cargo
        // weapon has no wearer. Keep charges on the original Thing instead.
        Charges(pack)+=gain;
        return true;
    }
    public bool Fire(FiringContext shot,Feed feed,LocalTargetInfo target,Vector3 muzzle)
    {
        if(!feed.CanFire)return false;
        if(feed.Native)return NativeEmitter.Fire(shot,target,muzzle);
        var chamber=shot.Gun.Weapon?.TryGetComp<CompChangeableProjectile>();
        if(shot.Gun.Magazine is {} mag && !mag.Consume(shot,feed))return false;
        if(feed.Capacity==0 && feed.Cartridge!=null && chamber?.Loaded!=true && !shot.Spend(feed.Cartridge,feed.PerShot))return false;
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
        if(chamber?.Loaded==true)chamber.Notify_ProjectileLaunched();
        shot.Gun.Weapon?.TryGetComp<CompApparelReloadable>()?.UsedOnce();
        return true;
    }
}
