using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using SmashTools;
using Vehicles;
using Verse;

namespace LowSkies;

// Each hardpoint owns a magazine. VF's cargo inventory holds only spares.
// A low-altitude gun uses our raised muzzle and aiming cycle, so placing
// a second autonomous ground turret on the vehicle would fire twice.
public sealed class AircraftMagazine : IExposable, IMagazineControl
{
    private string roundName;
    private int left, credit, simulated;
    private int units=1,cost=1;
    public ThingDef Loaded=>(left>0 || credit>0) && roundName!=null?DefDatabase<ThingDef>.GetNamedSilentFail(roundName):null;
    // A partially used steel item has weight but cannot be refunded as a
    // fresh item. Unused shots carry across successive belt reloads.
    internal int LoadedItems=>((left+credit+units-1)/units)*cost;
    private int Returnable=>(left+credit)/units*cost;
    internal bool MissingType=>(left>0 || credit>0) && Loaded==null;
    internal void DiscardMissing()
    {
        if(!MissingType)return;
        left=credit=0;roundName=null;
    }
    internal bool SpentItem=>(left+credit)%units!=0;
    internal float Mass=>LoadedItems*(Loaded?.BaseMass??0f);
    public void ExposeData()
    {
        Scribe_Values.Look(ref roundName,"ammo");
        Scribe_Values.Look(ref left,"rounds");
        Scribe_Values.Look(ref credit,"beltRemainder");
        Scribe_Values.Look(ref units,"shotsPerItem",1);
        Scribe_Values.Look(ref cost,"itemsPerShot",1);
        Scribe_Values.Look(ref simulated,"ammoDisabledRounds");
    }
    public Feed Inspect(FiringContext shot,ThingDef projectile,ThingDef ammo,bool ce,float secondary=0f)
    {
        var spec=shot.Gun.BuiltIn;
        int capacity=ce?spec.ceMagazine:spec.magazine;
        int delay=ce?spec.ceReloadTicks:spec.reloadTicks;
        // Switching CE's ammo setting must not turn simulated shots into
        // physical ammunition, or erase the real magazine already loaded.
        if(ammo==null)return new Feed(projectile,left:simulated,capacity:capacity,
            reloadTicks:delay,secondaryBlast:secondary);
        int charges=ce?1:spec.shotsPerItem;
        int price=!ce && spec.rocket && ammo==ThingDefOf.Chemfuel?spec.itemsPerShot:1;
        bool same=Loaded==ammo;
        int room=capacity-(same?left:0);
        int cargo=shot.Available(ammo);
        int gain=Math.Min(room,(same?credit:0)+cargo/price*charges);
        return new Feed(projectile,ammo,cargo,left:left,capacity:capacity,reloadTicks:delay,
            secondaryBlast:secondary,loaded:Loaded,unitsPerItem:charges,itemsPerShot:price,
            loadable:Math.Max(0,gain),canExchange:!MissingType,
            blockReason:MissingType?"Loaded ammunition is unavailable. Click the ammo icon to clear the magazine.":null);
    }
    private bool Mounted(FiringContext shot)
    {
        if(shot.Door || shot.Gun?.Magazine!=this || shot.Ship is not {Spawned:true,Destroyed:false} h)return false;
        for(int i=0;i<h.MountCount;i++)
            if(h.GunAt(i).belt==this){
                var current=h.Context(i);
                return current.Gun==shot.Gun && current.Preferred==shot.Preferred;
            }
        return false;
    }
    private bool Plan(FiringContext shot,out Feed live,out int take,out int total)
    {
        live=default;take=total=0;
        if(!Mounted(shot))return false;
        live=Ballistics.Current.Inspect(shot);
        if(live.Capacity<=0 || live.Room<=0 || !live.CanExchange || live.BlockReason!=null)return false;
        if(live.Cartridge==null){total=live.Capacity;return true;}
        int retained=Loaded==live.Cartridge?left+credit:0;
        int items=(live.Capacity-retained+live.UnitsPerItem-1)/live.UnitsPerItem;
        items=Math.Min(items,live.Reserve/live.ItemsPerShot);
        take=items*live.ItemsPerShot;
        total=retained+items*live.UnitsPerItem;
        return total>(Loaded==live.Cartridge?left:0) && total>=live.PerShot;
    }
    public bool CanReload(FiringContext shot)=>Plan(shot,out _,out _,out _);
    public int ReloadTicks(FiringContext shot)=>Plan(shot,out var feed,out _,out _)?feed.ReloadTicks:0;
    public bool CanUnload(FiringContext shot)=>Mounted(shot) && (MissingType || Loaded!=null && Returnable>0);
    public bool Unload(FiringContext shot)=>CanUnload(shot) && ReturnToCargo(shot.Ship);
    public bool ReloadMatching(FiringContext shot,Feed feed)
    {
        if(!Plan(shot,out var live,out int take,out int total) ||
            feed.Cartridge!=live.Cartridge || feed.Loaded!=live.Loaded || feed.Left!=live.Left)return false;
        if(live.Cartridge==null){simulated=total;return true;}
        // Stage the old rounds before consuming the new type. Do not feed
        // this through AddOrTransfer, which completes outstanding VF jobs.
        var ship=shot.Ship;
        var returns=live.Switching?Stage(ship):null;
        if(live.Switching && returns==null)return false;
        var removed=ship.EventRegistry[VehicleEventDefOf.CargoRemoved];
        using(new EventDisabler<VehicleEventDef>(removed)){
            if(take>0 && !shot.Spend(live.Cartridge,take)){
                RollBack(returns);return false;
            }
        }
        units=live.UnitsPerItem;cost=live.ItemsPerShot;
        left=Math.Min(live.Capacity,total);credit=total-left;
        roundName=live.Cartridge.defName;
        if(take>0)removed.ExecuteEvents();
        if(live.Switching)ship.EventRegistry[VehicleEventDefOf.CargoAdded].ExecuteEvents();
        return true;
    }
    public bool Reload(FiringContext shot)=>ReloadMatching(shot,Ballistics.Current.Inspect(shot));
    public bool Consume(FiringContext shot,Feed feed)
    {
        if(!feed.CanFire || !Mounted(shot))return false;
        if(feed.Cartridge==null){
            if(simulated!=feed.Left || simulated<=0)return false;
            simulated--;return true;
        }
        if(Loaded!=feed.Cartridge || left!=feed.Left || left<=0)return false;
        left--;
        if(left==0 && credit==0)roundName=null;
        shot.Ship.statHandler.MarkAllDirty();
        return true;
    }
    private static void RollBack(List<Thing> items)
    {
        if(items!=null)foreach(var item in items)if(!item.Destroyed)item.Destroy();
    }
    private List<Thing> Stage(Helicopter ship)
    {
        var type=Loaded;
        if(type==null || ship.inventory==null)return null;
        var result=new List<Thing>();
        for(int count=Returnable;count>0;){
            var stack=ThingMaker.MakeThing(type);
            result.Add(stack);
            stack.stackCount=Math.Min(type.stackLimit,count);
            count-=stack.stackCount;
            if(!ship.inventory.innerContainer.TryAdd(stack,false)){
                RollBack(result);return null;
            }
        }
        return result;
    }
    internal bool ReturnToCargo(Helicopter ship)
    {
        if(left==0 && credit==0)return true;
        var returns=Stage(ship);
        if(returns==null)return false;
        left=credit=0;roundName=null;
        if(returns.Count>0)ship.EventRegistry[VehicleEventDefOf.CargoAdded].ExecuteEvents();
        return true;
    }
}

public sealed partial class Helicopter
{
    internal float MagazineMass
    {
        get {
            float total=0;
            if(stations!=null)for(int i=0;i<Math.Min(stations.Count,MountCount);i++)
                total+=stations[i].belt?.Mass??0f;
            return total;
        }
    }
    private void ReleaseMagazine(int slot)
    {
        if(stations==null || slot>=stations.Count || stations[slot].belt is not {} belt)return;
        if(!belt.ReturnToCargo(this))
            Log.WarningOnce("[Low Skies] Could not recover the removed ammunition type from "+LabelShort+".",thingIDNumber);
        stations[slot].belt=null;
        if(stations[slot].gun!=null)stations[slot].gun.Magazine=null;
    }
    private void ReleaseMagazines()
    {
        if(stations==null)return;
        for(int i=0;i<MountCount;i++)ReleaseMagazine(i);
    }
}

// Keep a loaded aircraft gun's mass in the same VF cargo budget. Shifting
// rounds into a magazine must never free up extra freight capacity.
[HarmonyPatch(typeof(MassUtility),nameof(MassUtility.InventoryMass))]
internal static class LoadedAircraftMass
{
    static void Postfix(Pawn p,ref float __result)
    {
        if(p is Helicopter h)__result+=h.MagazineMass;
    }
}
