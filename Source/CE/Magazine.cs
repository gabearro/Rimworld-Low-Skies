using System;
using System.Collections.Generic;
using CombatExtended;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace LowSkies.Compatibility;

public sealed partial class CeAmmunition : IItemizedReload
{
    int IItemizedReload.CountItems(FiringContext shot,Feed feed)
    {
        if(feed.Cartridge is not AmmoDef ammo || shot.Gun?.Weapon?.TryGetComp<CompAmmoUser>() is not {HasMagazine:true} user ||
            !user.Props.reloadOneAtATime)return 0;
        Supply(shot,ammo,feed.Room,out int count);
        return count;
    }
    bool IItemizedReload.ReloadUpTo(FiringContext shot,Feed feed,int count)
    {
        if(count<1 || feed.Cartridge is not AmmoDef ||
            shot.Gun?.Weapon?.TryGetComp<CompAmmoUser>() is not {HasMagazine:true} user ||
            !user.Props.reloadOneAtATime)return false;
        var live=Inspect(shot);
        if(feed.Cartridge!=live.Cartridge || feed.Loaded!=live.Loaded || feed.Left!=live.Left)return false;
        return Load(shot,user,live,count);
    }

    // CE's JobDriver_Reload uses the actual weapon and operator stats.
    // Its one-at-a-time loop costs a delay per item, not per charge in a pack.
    // Our transaction remains atomic at completion, including across saves.
    private static int MagazineDelay(FiringContext shot,CompAmmoUser user,ThingDef round,int items)
    {
        float seconds=shot.Gun.Verb is VerbPropertiesCE {useEquipmentStatValues:true}
            ?user.parent.GetStatValue(CE_StatDefOf.ReloadTime):user.Props.reloadTime;
        float factor=user.parent.GetStatValue(CE_StatDefOf.CE_RangedWeapon_ReloadFactor);
        float speed=shot.Shooter?.GetStatValue(CE_StatDefOf.ReloadSpeed)??1f;
        float multiplier=(round.projectile as ProjectilePropertiesCE)?.reloadTimeMultiplier??1f;
        int ticks=Math.Max(1,Mathf.CeilToInt(seconds.SecondsToTicks()*factor*multiplier/Mathf.Max(.01f,speed)));
        return user.Props.reloadOneAtATime?(int)Math.Min(int.MaxValue/2,(long)ticks*Math.Max(1,items)):ticks;
    }

    // Reject a stale dialog or order after a refit, unmount or preference
    // change. Personal guns remain under their rider's own equipment tracker.
    private static CompAmmoUser Mounted(FiringContext shot)
    {
        if(shot.Door || shot.Gun is not {Colony:true,Weapon:{Destroyed:false} weapon} ||
           shot.Ship is not {Spawned:true,Destroyed:false,Refitting:false} ship ||
           ship.Faction!=Faction.OfPlayer || !ship.inventory.innerContainer.Contains(weapon))return null;
        var user=weapon.TryGetComp<CompAmmoUser>();
        if(user is not {HasMagazine:true,UseAmmo:true})return null;
        for(int i=0;i<ship.MountCount;i++){
            if(ship.GunAt(i).Weapon!=weapon)continue;
            var current=ship.Context(i);
            if(current.Gun==shot.Gun && current.Preferred==shot.Preferred)return user;
        }
        return null;
    }
    private bool ManualPlan(FiringContext shot,out CompAmmoUser user,out Feed feed)
    {
        feed=default;
        user=Mounted(shot);
        if(user==null)return false;
        feed=Inspect(shot);
        if(feed.Cartridge is not AmmoDef ammo || !feed.CanExchange)return false;
        // A partial magazine can be topped up even while it can still fire.
        return feed.CanLoad || (feed.CanFire && feed.Room>0 && Supply(shot,ammo,feed.Room,out _)>0);
    }
    public bool CanReload(FiringContext shot)=>ManualPlan(shot,out _,out _);
    public int ReloadTicks(FiringContext shot)=>ManualPlan(shot,out _,out var feed)?feed.ReloadTicks:0;
    public bool Reload(FiringContext shot)=>ManualPlan(shot,out var user,out var feed) && Load(shot,user,feed);
    public bool CanUnload(FiringContext shot)=>Mounted(shot) is {CurMagCount:>0} user &&
        CanReturn(user.CurrentAmmo,user.CurMagCount);
    public bool Unload(FiringContext shot)
    {
        var user=Mounted(shot);
        if(user==null || user.CurMagCount<=0 || !Exchange(shot,user,null,0))return false;
        user.CurMagCount=0;
        shot.Ship.EventRegistry[Vehicles.VehicleEventDefOf.CargoAdded].ExecuteEvents();
        return true;
    }

    private static int PackSize(AmmoDef type)=>Math.Max(1,type?.GetCompProperties<CompProperties_ApparelReloadable>()?.maxCharges ?? type?.ammoCount ?? 1);
    // Inspect the same stacks, in the same order, as FiringContext.Spend.
    // A half-used gas cylinder must never turn into a full one on reload.
    private static int Supply(FiringContext shot,AmmoDef type,int room,out int items,int maxItems=int.MaxValue)
    {
        items=0;
        int size=PackSize(type);
        if(type==null || room<=0)return 0;
        if(!type.HasComp(typeof(CompApparelReloadable))){
            items=Math.Min(maxItems,Math.Min(room/size,shot.Available(type)));
            return items*size;
        }
        int amount=0;
        for(int pass=shot.Door?0:1;pass<2;pass++){
            var store=pass==0?shot.Shooter?.inventory?.innerContainer:shot.Ship.inventory.innerContainer;
            if(store==null)continue;
            for(int i=store.Count-1;i>=0;i--){
                var stack=store[i];
                if(stack.def!=type)continue;
                int value=stack.TryGetComp<CompApparelReloadable>()?.RemainingCharges??0;
                if(value<=0 || value>size)return amount;
                int take=Math.Min(maxItems-items,Math.Min(stack.stackCount,(room-amount)/value));
                items+=take;
                amount+=take*value;
                if(items==maxItems || take<stack.stackCount || amount==room)return amount;
            }
        }
        return amount;
    }
    private static bool CanReturn(AmmoDef ammo,int units)
    {
        if(units==0)return true;
        if(ammo==null)return false;
        return units%PackSize(ammo)==0 || ammo.partialUnloadAmmoDef!=null ||
            ammo.HasComp(typeof(CompApparelReloadable));
    }

    // CE's normal unload job may put loose ammunition on the ground. A
    // flying hardpoint owns a weapon in the VF inventory. Stage exact stacks
    // there, without merging, so a failed exchange can always be rolled back.
    private static bool Exchange(FiringContext shot,CompAmmoUser gun,AmmoDef replacement,int count)
    {
        var old=gun.CurrentAmmo;
        if(shot.Door || old==null || !CanReturn(old,gun.CurMagCount) || count<0 ||
           (count==0)!=(replacement==null) || shot.Available(replacement)<count)return false;
        var cargo=shot.Ship.inventory.innerContainer;
        var staged=new List<Thing>();
        bool committed=false;
        bool Return(ThingDef type,int amount,int charges=0){
            while(amount>0){
                var item=ThingMaker.MakeThing(type);
                staged.Add(item);
                item.stackCount=Math.Min(Math.Max(1,type.stackLimit),amount);
                if(charges>0){
                    var pack=item.TryGetComp<CompApparelReloadable>();
                    if(pack==null)return false;
                    Traverse.Create(pack).Field("remainingCharges").SetValue(charges);
                    if(pack.RemainingCharges!=charges)return false;
                }
                amount-=item.stackCount;
                if(!cargo.TryAdd(item,false))return false;
            }
            return true;
        }
        try{
            int size=PackSize(old);
            int fraction=gun.CurMagCount%size;
            if(!Return(old,gun.CurMagCount/size))return false;
            if(fraction>0 && (old.HasComp(typeof(CompApparelReloadable))?
                !Return(old,1,fraction):!Return(old.partialUnloadAmmoDef,fraction)))return false;
            committed=count==0 || shot.Spend(replacement,count);
            return committed;
        }
        finally{
            if(!committed)foreach(var stack in staged){
                if(cargo.Contains(stack))cargo.Remove(stack);
                if(!stack.Destroyed)stack.Destroy();
            }
        }
    }
}
