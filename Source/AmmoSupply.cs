using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Vehicles;
using Verse;
using Verse.AI;

namespace LowSkies;

public sealed partial class Helicopter
{
    // One inventory belongs to the aircraft. Two identical guns share one
    // target. Use def names so inactive CE ammunition is inert on load.
    private Dictionary<string,int> ammoTargets;
    private bool topUpAtHome=true;
    public bool TopUpAtHome=>topUpAtHome;
    public int AmmoTarget(ThingDef type)=>
        type!=null && ammoTargets!=null && ammoTargets.TryGetValue(type.defName,out var amount)?Math.Clamp(amount,0,AmmoSupply.MaxTarget):0;
    private void SaveAmmoTargets()
    {
        Scribe_Collections.Look(ref ammoTargets,"lsAmmoTargets",LookMode.Value,LookMode.Value);
        Scribe_Values.Look(ref topUpAtHome,"lsTopUpAtHome",true);
    }
    internal void RememberSupply(AmmoSupply plan,bool automatic)
    {
        if(plan.Ship!=this || Faction!=Faction.OfPlayer)return;
        topUpAtHome=automatic;
        foreach(var row in plan.Rows){
            if(row.Target<=0)ammoTargets?.Remove(row.Type.defName);
            else (ammoTargets??=new Dictionary<string,int>())[row.Type.defName]=Math.Min(row.Target,AmmoSupply.MaxTarget);
        }
    }
    internal bool UsesLooseAmmo()
    {
        if(Ballistics.Unavailable)return false;
        for(int i=0;i<MountCount;i++)
            if(Context(i).Gun is {} gun && Ballistics.Current.Choices(gun).Any())return true;
        return false;
    }
    internal string SupplyProblem()
    {
        if(!OnLiveMap || Airborne || CompVehicleLauncher.inFlight || Faction!=Faction.OfPlayer)
            return "Land before requesting ammunition.";
        if(!cargoToLoad.NullOrEmpty())return "Finish or cancel the current cargo order first.";
        if(Refitting)return RefitLock;
        if(this.IsForbidden(Faction.OfPlayer))return "Allow access to this helicopter first.";
        if(Map.designationManager.DesignationOn(this,DesignationDefOf.Deconstruct)!=null)
            return "Cancel deconstruction first.";
        return AirframeHazard();
    }
    // A single request at touchdown. No polling, recreation of cancelled
    // orders, inventory mutations or automatic requests on save/load.
    internal void SupplyOnLanding()
    {
        if(!topUpAtHome || ammoTargets.NullOrEmpty() || !OnLiveMap || !Map.IsPlayerHome ||
            SupplyProblem()!=null || Ballistics.Unavailable)return;
        RequestAmmo();
    }
    public int RequestAmmo()
    {
        if(ammoTargets.NullOrEmpty() || SupplyProblem()!=null || Ballistics.Unavailable)return 0;
        var plan=new AmmoSupply(this);
        var order=plan.Order();
        if(order.Count==0)return 0;
        // Let VF own the transfer, worker reservations, cancellation, save
        // state and completion. Existing cargo orders are never replaced.
        var jobs=Map.GetComponent<VehicleReservationManager>();
        if(jobs==null || !cargoToLoad.NullOrEmpty())return 0;
        cargoToLoad=order;
        jobs.RegisterLister(this,"LoadVehicle");
        return order.Sum(t=>t.CountToTransfer);
    }
}

// World travel via VF drops a skyfaller. Only a successful normal landing
// spawns the helicopter here. Stay airborne uses its own arrival path.
[HarmonyPatch(typeof(VehicleSkyfaller_Arriving),nameof(VehicleSkyfaller_Arriving.FinalizeLanding))]
internal static class HomeTouchdown
{
    static void Prefix(VehicleSkyfaller_Arriving __instance,out Helicopter __state)
    {
        __state=__instance is VehicleSkyfaller_Crashing?null:__instance.vehicle as Helicopter;
    }
    static void Postfix(Helicopter __state)
    {
        if(__state is {Spawned:true,Destroyed:false,Airborne:false})__state.SupplyOnLanding();
    }
}

// One short-lived inventory snapshot per dialog or order. The dialog edits
// a draft. The order always rechecks actual stocks and available payload.
internal sealed class AmmoSupply
{
    internal const int MaxTarget=999999;
    internal sealed class Row
    {
        internal readonly ThingDef Type;
        internal readonly List<TransferableOneWay> Groups=new();
        internal int Target,Aboard,Magazine,Loose,Available,Pending,Request,Scale;
        internal int Mounts,Selected;
        internal float Mass;
        internal string Buffer;
        internal int Missing=>Math.Max(0,Target-Aboard-Pending);
        // A transfer can end in several stacks even for one ammo def.
        // Different transfer groups need not merge with one another.
        internal int Stacks(int count)=>count<=0?0:
            Math.Min(count,Math.Max(1,Groups.Count)+(count-1)/Math.Max(1,Type.stackLimit));
        internal Row(Helicopter ship,ThingDef type)
        {
            Type=type;
            Target=ship.AmmoTarget(type);
            Mass=Math.Max(0,type.BaseMass);
            Loose=ship.inventory.innerContainer.TotalStackCountOfDef(type);
            if(ship.cargoToLoad!=null)
                foreach(var item in ship.cargoToLoad)
                    if(item?.ThingDef==type)Pending+=Math.Max(0,item.CountToTransfer);
        }
        internal void AddStack(Thing item)
        {
            var group=TransferableUtility.TransferableMatching(item,Groups,TransferAsOneMode.PodsOrCaravanPacking);
            if(group==null){group=new TransferableOneWay();Groups.Add(group);}
            group.things.Add(item);
            Available+=item.stackCount;
            Mass=Math.Max(Mass,item.GetStatValue(StatDefOf.Mass));
        }
    }
    internal readonly Helicopter Ship;
    internal readonly List<Row> Rows=new();
    internal readonly float Capacity,Used;
    private readonly int existingStacks;
    internal float LoadMass;
    internal int Requested,Short;
    internal AmmoSupply(Helicopter ship)
    {
        Ship=ship;
        Capacity=ship.GetStatValue(VehicleStatDefOf.CargoCapacity);
        Used=Math.Max(MassUtility.InventoryMass(ship),MassUtility.GearAndInventoryMass(ship));
        existingStacks=ship.inventory.innerContainer.Count+(ship.Pod!=null?1:0);
        var index=new Dictionary<ThingDef,Row>();
        for(int i=0;i<ship.MountCount;i++){
            var shot=ship.Context(i);
            if(shot.Gun==null)continue;
            var feed=Ballistics.Current.Inspect(shot);
            foreach(var type in Ballistics.Current.Choices(shot.Gun)){
                if(type==null)continue;
                if(!index.TryGetValue(type,out var row)){
                    index.Add(type,row=new Row(ship,type));
                    Rows.Add(row);
                }
                if((row.Mounts & (1<<i))!=0)continue;
                row.Mounts|=1<<i;
                if(shot.Preferred==type)row.Selected|=1<<i;
                if(feed.Loaded==type && feed.Left>0){
                    var pack=shot.Gun.Weapon?.TryGetComp<CompApparelReloadable>();
                    if(pack!=null && pack.AmmoDef==type){
                        row.Magazine+=pack.Props.ammoCountToRefill>0?
                            feed.Left*pack.Props.ammoCountToRefill/Math.Max(1,pack.MaxCharges):
                            feed.Left*Math.Max(1,pack.Props.ammoCountPerCharge);
                    }else{
                        var loaded=feed.Cartridge==type?feed:Ballistics.Current.Inspect(new FiringContext(ship,shot.Gun,shot.Shooter,false,type));
                        row.Magazine+=feed.Left/Math.Max(1,loaded.UnitsPerItem);
                    }
                }else if(shot.Gun.Weapon?.TryGetComp<CompChangeableProjectile>()?.LoadedShell==type)
                    row.Magazine++;
                row.Scale=Math.Max(row.Scale,Math.Min(1200,feed.Capacity*10));
            }
        }
        if(Rows.Count==0)return;
        // Prefer the gunner's chosen cartridges if the hold cannot fit every target.
        Rows=Rows.OrderBy(r=>r.Selected!=0?0:1).ToList();
        if(ship.OnLiveMap && !ship.Airborne)FindStock(index);
        foreach(var row in Rows){
            row.Aboard=row.Loose+row.Magazine;
            int baseline=row.Mass>=1f?20:row.Mass>=.1f?100:300;
            int practical=Math.Max(baseline,Math.Max(row.Scale,Math.Min(baseline*2,row.Available+row.Aboard)));
            if(row.Mass>0)practical=Math.Min(practical,Fit(Capacity,row.Mass));
            row.Scale=Math.Max(1,Math.Max(row.Target,practical));
        }
        Recalculate();
    }
    private void FindStock(Dictionary<ThingDef,Row> index)
    {
        var map=Ship.Map;
        // VF uses this same colony inventory. Keep automatic orders inside
        // the home area or storage even if Show all items was enabled.
        var stock=CaravanFormingUtility.AllReachableColonyItems(map);
        foreach(var item in stock){
            if(!index.TryGetValue(item.def,out var row) || !item.Spawned || item.stackCount<=0 ||
                item.IsForbidden(Faction.OfPlayer) || item.IsBurning())continue;
            if(!map.reachability.CanReach(Ship.Position,item,PathEndMode.Touch,TraverseMode.PassDoors,Danger.Deadly))continue;
            row.AddStack(item);
        }
        // VF reserves stacks when the pawn starts hauling. Before then, a
        // second arrival must still respect outstanding requests on the pad.
        foreach(var pawn in map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer)){
            if(pawn==Ship || pawn is not VehiclePawn other || other.cargoToLoad.NullOrEmpty())continue;
            foreach(var transfer in other.cargoToLoad){
                if(transfer?.ThingDef is not {} def || !index.TryGetValue(def,out var row))continue;
                if(row.Groups.Any(g=>g.things.Any(transfer.things.Contains)))
                    row.Available=Math.Max(0,row.Available-transfer.CountToTransfer);
            }
        }
    }
    private static int Fit(double space,float mass)
    {
        if(space<=0)return 0;
        return mass<=0?MaxTarget:(int)Math.Min(MaxTarget,Math.Floor(space/mass));
    }
    internal void Recalculate()
    {
        Requested=Short=0;LoadMass=0;
        bool busy=!Ship.cargoToLoad.NullOrEmpty();
        // VF compares the single-precision inventory sum to the limit
        // strictly. Haulers can split and reorder stacks. Allow one float
        // step per stack for the multiply and add when rounding is possible.
        double added=0;
        double step=Capacity>0 && float.IsFinite(Capacity)?Capacity-MathF.BitDecrement(Capacity):0;
        int stacks=0;
        bool fractional=false,merge=false;
        foreach(var row in Rows){
            double space=Capacity-(Used+added);
            int count=busy?0:Math.Min(row.Missing,Math.Min(row.Available,Fit(space,row.Mass)));
            if(count>0 && row.Mass>0){
                bool round=fractional || step>0 && row.Mass%step!=0;
                bool combines=merge || row.Loose>0;
                int prior=stacks+(combines?2*existingStacks:0);
                bool Fits(int n)=>n*(double)row.Mass+step*(prior+row.Stacks(n))<=space;
                if(round && !Fits(count)){
                    int high=count;
                    count=0;
                    while(high-count>1){
                        int middle=(high+count)/2;
                        if(Fits(middle))count=middle;
                        else high=middle;
                    }
                }
                if(count>0){
                    stacks+=row.Stacks(count);
                    fractional=round;
                    merge=combines;
                }
            }
            row.Request=count;
            Requested+=row.Request;
            Short+=row.Missing-row.Request;
            added+=row.Request*(double)row.Mass;
        }
        LoadMass=(float)added;
    }
    internal List<TransferableOneWay> Order()
    {
        var order=new List<TransferableOneWay>();
        foreach(var row in Rows){
            int left=row.Request;
            foreach(var group in row.Groups){
                if(left<=0)break;
                int count=Math.Min(left,group.GetMaximumToTransfer());
                if(count<=0)continue;
                group.AdjustTo(count);
                order.Add(group);
                left-=count;
            }
        }
        return order;
    }
}
