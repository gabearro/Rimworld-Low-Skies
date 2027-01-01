using System;
using System.Collections.Generic;
using CombatExtended;
using HarmonyLib;
using RimWorld;
using Verse;

namespace LowSkies.Compatibility;

public sealed partial class CeAmmunition
{
    private static int PackSize(AmmoDef type)=>Math.Max(1,type?.GetCompProperties<CompProperties_ApparelReloadable>()?.maxCharges ?? type?.ammoCount ?? 1);
    // Inspect the same stacks, in the same order, as FiringContext.Spend.
    // A half-used gas cylinder must never turn into a full one on reload.
    private static int Supply(FiringContext shot,AmmoDef type,int room,out int items)
    {
        items=0;
        int size=PackSize(type);
        if(type==null || room<=0)return 0;
        if(!type.HasComp(typeof(CompApparelReloadable))){
            items=Math.Min(room/size,shot.Available(type));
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
                int take=Math.Min(stack.stackCount,(room-amount)/value);
                items+=take;
                amount+=take*value;
                if(take<stack.stackCount || amount==room)return amount;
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
        if(!CanReturn(old,gun.CurMagCount) || old==null || shot.Available(replacement)<count)return false;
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
            committed=shot.Spend(replacement,count);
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
