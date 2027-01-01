using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using SmashTools;
using UnityEngine;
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
    private bool supplyPaused;
    // VF lets a player append more cargo to an active order. Track only
    // lines we created, and hand any manually expanded line back to VF.
    private Dictionary<TransferableOneWay,HashSet<Thing>> supplyLines;
    private List<int> supplyIndices;
    private bool OwnSupply=>supplyLines is { Count:>0 };
    private int nextSupplyCheck;
    public bool TopUpAtHome=>topUpAtHome;
    internal bool SupplyPaused=>supplyPaused;
    public int AmmoTarget(ThingDef type)
    {
        if(type==null)return 0;
        if(ammoTargets!=null && ammoTargets.TryGetValue(type.defName,out var amount))
            return Math.Clamp(amount,0,AmmoSupply.MaxTarget);
        // As with VF's turret quota, two mounts using the same round draw
        // from the same reserve. One stockpile can satisfy both quotas.
        int wanted=0;
        if(stations!=null)for(int i=0;i<Math.Min(stations.Count,MountCount);i++)
            if(stations[i].stockRound==type.defName)wanted=Math.Max(wanted,stations[i].stockCount);
        return Math.Clamp(wanted,0,AmmoSupply.MaxTarget);
    }
    private void SaveAmmoTargets()
    {
        Scribe_Collections.Look(ref ammoTargets,"lsAmmoTargets",LookMode.Value,LookMode.Value);
        Scribe_Values.Look(ref topUpAtHome,"lsTopUpAtHome",true);
        Scribe_Values.Look(ref supplyPaused,"lsSupplyPaused");
        // The base vehicle scribes the actual transfers. Record indices
        // into that same list, never a second copy of the Thing references.
        if(Scribe.mode==LoadSaveMode.Saving && OwnSupply && !cargoToLoad.NullOrEmpty()){
            supplyIndices=new List<int>();
            for(int i=0;i<cargoToLoad.Count;i++)
                if(OwnLine(cargoToLoad[i]))supplyIndices.Add(i);
        }
        Scribe_Collections.Look(ref supplyIndices,"lsAmmoTransferIndices",LookMode.Value);
        // TransferableOneWay resolves its Thing references after LoadingVars.
        if(Scribe.mode==LoadSaveMode.PostLoadInit && !supplyIndices.NullOrEmpty() && cargoToLoad!=null){
            supplyLines=new();
            foreach(int i in supplyIndices)if(i>=0 && i<cargoToLoad.Count && cargoToLoad[i] is {} line)
                supplyLines[line]=line.things!=null?new HashSet<Thing>(line.things):new HashSet<Thing>();
        }
        if(Scribe.mode is LoadSaveMode.PostLoadInit or LoadSaveMode.Saving)supplyIndices=null;
        // Preserve old slider numbers and any existing VF manifest. An old
        // parked save never starts new jobs just because the mod was updated.
        bool cargoQuotas=true;
        Scribe_Values.Look(ref cargoQuotas,"lsCargoQuotas",false);
        if(Scribe.mode==LoadSaveMode.LoadingVars && !cargoQuotas && !Airborne && !ammoTargets.NullOrEmpty())
            supplyPaused=true;
    }
    private void SetSupplyGoal(ThingDef type,int count)
    {
        // Zero is a deliberate override of a mount's initial quota.
        (ammoTargets??=new Dictionary<string,int>())[type.defName]=Math.Clamp(count,0,AmmoSupply.MaxTarget);
    }
    internal void RememberSupply(AmmoSupply plan,bool automatic)
    {
        if(plan.Ship!=this || Faction!=Faction.OfPlayer)return;
        topUpAtHome=automatic;
        foreach(var row in plan.Rows)SetSupplyGoal(row.Type,row.Target);
        ResumeSupply();
    }
    internal void SetReserve(int slot,ThingDef type,int count)
    {
        if(!OnLiveMap || Faction!=Faction.OfPlayer || type==null || slot<0 || slot>=MountCount ||
           Context(slot).Gun is not {} gun || !Ballistics.Current.Choices(gun).Contains(type))return;
        SetSupplyGoal(type,count);
        ResumeSupply();
        if(AutomaticSupply)RequestSupply(manual:false);
    }
    private void ResumeSupply()
    {
        supplyPaused=false;
        nextSupplyCheck=0;
        CheckManifest();
    }
    private void InitialQuota(int slot)
    {
        var shot=Context(slot);
        var state=GunAt(slot);
        state.stockRound=null;state.stockCount=0;
        nextSupplyCheck=0;
        if(shot.Gun==null || Ballistics.Unavailable){CheckManifest();return;}
        var feed=Ballistics.Current.Inspect(shot);
        if(feed.Capacity<=0 || feed.Cartridge==null){CheckManifest();return;}
        var pack=shot.Gun.Weapon?.TryGetComp<CompApparelReloadable>();
        int units=pack?.AmmoDef==feed.Cartridge?
            (pack.Props.ammoCountToRefill>0?pack.Props.ammoCountToRefill:
                pack.MaxCharges*Math.Max(1,pack.Props.ammoCountPerCharge)):
            Mathf.CeilToInt((float)feed.Capacity*feed.ItemsPerShot/feed.UnitsPerItem);
        state.stockRound=feed.Cartridge.defName;
        state.stockCount=Math.Min(AmmoSupply.MaxTarget/2,units)*2;
        CheckManifest();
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
    private bool AutomaticSupply=>topUpAtHome && !supplyPaused && OnLiveMap && Map.IsPlayerHome &&
        !Airborne && LastEmergency==FlightFault.None && Faction==Faction.OfPlayer;
    internal void SupplyOnLanding()
    {
        ResumeSupply();
        if(AutomaticSupply)RequestSupply(manual:false);
    }
    // VF creates a fresh cancellation command for the active Load cargo
    // order. Keep its behavior, but respect a player's explicit cancellation.
    private Gizmo CargoCommand(Gizmo gizmo)
    {
        if(OwnSupply && gizmo is Command_Action cancel && cancel.icon==VehicleDef.CancelCargoIcon &&
            cancel.hotKey==KeyBindingDefOf.Designator_Cancel){
            var original=cancel.action;
            cancel.action=()=>{
                original();
                if(!cargoToLoad.NullOrEmpty())return;
                supplyPaused=true;
                supplyLines=null;
            };
        }
        return gizmo;
    }
    private bool OwnLine(TransferableOneWay line)
    {
        if(line==null || !OwnSupply || !supplyLines.TryGetValue(line,out var sources))return false;
        // VF adds the hauler's split stack during pick-up. Only a new
        // source in the world indicates that a player expanded this line.
        if(line.things!=null)foreach(var item in line.things)
            if(item!=null && !item.Destroyed && !sources.Contains(item) &&
               item.SpawnedParentOrMe is {} parent && parent is not Pawn)return false;
        return true;
    }
    private bool NeedsType(ThingDef type)
    {
        for(int i=0;i<MountCount;i++)
            if(Context(i).Gun is {} gun && Ballistics.Current.Choices(gun).Contains(type))return true;
        return false;
    }
    private bool AvailableForLoading(Thing item)=>item!=null && !item.Destroyed &&
        item.MapHeld==Map && item.SpawnedParentOrMe is {} source && source is not Pawn &&
        !item.IsForbidden(Faction.OfPlayer) && !item.IsBurning() &&
        (source==item || (!source.IsForbidden(Faction.OfPlayer) && !source.IsBurning()));
    private void CheckManifest()
    {
        if(!OwnSupply)return;
        if(cargoToLoad.NullOrEmpty() || !cargoToLoad.Any(OwnLine)){supplyLines=null;return;}
        if(!OnLiveMap || Airborne || Ballistics.Unavailable || Faction!=Faction.OfPlayer)return;
        // A worker can be carrying the very stack we need. Let VF finish
        // the trip before pruning stale sources or shrinking a changed order.
        if(Map.mapPawns.AllPawnsSpawned.Any(p=>p.CurJobDef==JobDefOf_Vehicles.LoadVehicle &&
            p.CurJob.targetB.Thing==this))return;
        for(int i=cargoToLoad.Count-1;i>=0;i--){
            var line=cargoToLoad[i];
            if(!OwnLine(line))continue;
            var type=line.things?.FirstOrDefault(AvailableForLoading)?.def;
            int keep=0;
            if(type!=null && NeedsType(type)){
                keep=AmmoTarget(type)-inventory.innerContainer.TotalStackCountOfDef(type);
                for(int j=0;j<cargoToLoad.Count && keep>0;j++){
                    var other=cargoToLoad[j];
                    if((j<i || !OwnLine(other)) && other?.AnyThing?.def==type)
                        keep-=other.CountToTransfer;
                }
                keep=Math.Min(keep,line.things.Where(AvailableForLoading).Sum(t=>t.stackCount));
            }
            if(keep>=line.CountToTransfer && keep>0)continue;
            if(keep>0)line.AdjustTo(keep);
            else {supplyLines.Remove(line);cargoToLoad.RemoveAt(i);}
        }
        if(cargoToLoad.Count==0)
            Map.GetComponent<VehicleReservationManager>()?.RemoveLister(this,ReservationType.LoadVehicle);
        if(!cargoToLoad.Any(OwnLine))supplyLines=null;
    }
    private bool NeedResupply(bool deep)
    {
        if(Ballistics.Unavailable || stations==null && ammoTargets.NullOrEmpty())return false;
        for(int i=0;i<MountCount;i++){
            if(Context(i).Gun is not {} gun)continue;
            foreach(var type in Ballistics.Current.Choices(gun)){
                int goal=AmmoTarget(type);
                if(goal>0 && inventory.innerContainer.TotalStackCountOfDef(type)<goal &&
                   (deep || Map.listerThings.ThingsOfDef(type).Count>0))return true;
            }
        }
        return false;
    }
    private void ParkedSupply(int now)
    {
        if(!OwnSupply && (!topUpAtHome || supplyPaused || (stations==null && ammoTargets.NullOrEmpty())))return;
        if(now<nextSupplyCheck || !OnLiveMap)return;
        // An empty VF vehicle ticks at 250-tick intervals. Do not rely on
        // hitting a particular hash tick. Stagger active ships' stock checks.
        nextSupplyCheck=now+240+thingIDNumber%37;
        CheckManifest();
        if(!AutomaticSupply || !cargoToLoad.NullOrEmpty())return;
        // Indexed checks on most passes. Include unspawned storage contents
        // periodically, even if there are no loose stacks on the ground.
        if(NeedResupply(((now+thingIDNumber)/500)%3==0))RequestSupply(manual:false);
    }
    public int RequestAmmo()
    {
        int count=RequestSupply(manual:true);
        if(count>0)ResumeSupply();
        return count;
    }
    private int RequestSupply(bool manual)
    {
        if(SupplyProblem()!=null || !NeedResupply(true))return 0;
        var plan=new AmmoSupply(this,manual);
        var order=plan.Order();
        if(order.Count==0)return 0;
        // Let VF own the transfer, worker reservations, cancellation, save
        // state and completion. Existing cargo orders are never replaced.
        var jobs=Map.GetComponent<VehicleReservationManager>();
        if(jobs==null || !cargoToLoad.NullOrEmpty())return 0;
        cargoToLoad=order;
        supplyLines=order.ToDictionary(line=>line,line=>new HashSet<Thing>(line.things));
        jobs.RegisterLister(this,ReservationType.LoadVehicle);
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
        internal int Missing=>Math.Max(0,Target-Loose-Pending);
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
                    if(item?.AnyThing?.def==type)Pending+=Math.Max(0,item.CountToTransfer);
        }
        internal void AddStack(Thing item)
        {
            // VF groups compatible stacks. Keep each group's free count until Order.
            Groups.AddThing(item);
            Available+=item.stackCount;
            Mass=Math.Max(Mass,item.GetStatValue(StatDefOf.Mass));
        }
        internal void ReserveFor(VehiclePawn other,TransferableOneWay transfer)
        {
            // Cargo orders are still outstanding while workers carry items.
            // Those items already left the colony stock counted by FindStock.
            int needed=transfer.CountToTransfer;
            foreach(var item in transfer.things)
                if(item?.SpawnedParentOrMe is Pawn worker && worker.CurJobDef==JobDefOf_Vehicles.LoadVehicle &&
                    worker.CurJob.targetB.Thing==other)needed-=item.stackCount;
            if(needed<=0)return;
            var claimed=new HashSet<Thing>(transfer.things);
            for(int i=Groups.Count-1;i>=0 && needed>0;i--){
                var group=Groups[i];
                int shared=group.things.Where(claimed.Contains).Sum(t=>t.stackCount);
                if(shared==0)continue;
                int held=Math.Min(needed,shared);
                int free=group.CountToTransfer-held;
                // VF picks the nearest stack from the list. A stack already
                // promised in full must not be a candidate for another job.
                if(held==shared)group.things.RemoveAll(claimed.Contains);
                if(free<=0 || !group.HasAnyThing)Groups.RemoveAt(i);
                else group.AdjustTo(free);
                needed-=held;
            }
            Available=Groups.Sum(g=>g.CountToTransfer);
        }
    }
    internal readonly Helicopter Ship;
    internal readonly List<Row> Rows=new();
    internal readonly float Capacity,Used,PendingMass;
    private readonly int existingStacks;
    internal float LoadMass;
    internal int Requested,Short;
    internal AmmoSupply(Helicopter ship,bool manual=true)
    {
        Ship=ship;
        Capacity=ship.GetStatValue(VehicleStatDefOf.CargoCapacity);
        // Include the full inbound manifest, even non-ammunition cargo, using
        // the same mass policy as VF's Dialog_LoadCargo.
        if(!ship.cargoToLoad.NullOrEmpty()){
            var pending=ship.cargoToLoad.Where(t=>t?.HasAnyThing==true && t.CountToTransfer>0).ToList();
            PendingMass=CollectionsMassCalculator.MassUsageTransferables(pending,
                IgnorePawnsInventoryMode.IgnoreIfAssignedToUnloadOrPlayerPawn,includePawnsMass:true);
        }
        Used=Math.Max(MassUtility.InventoryMass(ship),MassUtility.GearAndInventoryMass(ship))+PendingMass;
        existingStacks=ship.inventory.innerContainer.Count;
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
                if(feed.Loaded==type && (feed.Left>0 || shot.Gun.Magazine?.LoadedItems>0)){
                    var pack=shot.Gun.Weapon?.TryGetComp<CompApparelReloadable>();
                    if(shot.Gun.Magazine is {} belt)row.Magazine+=belt.LoadedItems;
                    else if(pack!=null && pack.AmmoDef==type){
                        row.Magazine+=pack.Props.ammoCountToRefill>0?
                            feed.Left*pack.Props.ammoCountToRefill/Math.Max(1,pack.MaxCharges):
                            feed.Left*Math.Max(1,pack.Props.ammoCountPerCharge);
                    }else{
                        var loaded=feed.Cartridge==type?feed:Ballistics.Current.Inspect(new FiringContext(ship,shot.Gun,shot.Shooter,false,type));
                        row.Magazine+=feed.Left/Math.Max(1,loaded.UnitsPerItem);
                    }
                }else if(shot.Gun.Weapon?.TryGetComp<CompChangeableProjectile>()?.LoadedShell==type)
                    row.Magazine++;
            }
        }
        if(Rows.Count==0)return;
        // Prefer the gunner's chosen cartridges if the hold cannot fit every target.
        Rows=Rows.OrderBy(r=>r.Selected!=0?0:1).ToList();
        // A full parked aircraft should not scan the map every few seconds.
        if(ship.OnLiveMap && !ship.Airborne && (manual || Rows.Any(r=>r.Missing>0 &&
            Capacity>Used && Capacity-Used>=r.Mass)))FindStock(index,manual);
        foreach(var row in Rows){
            row.Aboard=row.Loose+row.Magazine;
            row.Scale=Math.Max(row.Target,TargetLimit(ship,row.Type));
        }
        Recalculate();
    }
    internal static int TargetLimit(Helicopter ship,ThingDef type)
    {
        float capacity=ship.GetStatValue(VehicleStatDefOf.CargoCapacity);
        float mass=type.GetStatValueAbstract(StatDefOf.Mass);
        if(mass<=0 || !float.IsFinite(mass))return MaxTarget;
        return Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(MaxTarget,capacity/mass)),1,MaxTarget);
    }
    private void FindStock(Dictionary<ThingDef,Row> index,bool manual)
    {
        var map=Ship.Map;
        // Respect VF's Show all items on explicit requests only. Automatic
        // top-ups stay inside the home area or colony storage.
        bool showAll=manual && VehicleMod.settings?.showAllCargoItems==true;
        foreach(var item in CaravanFormingUtility.AllReachableColonyItems(map,showAll)){
            if(!index.TryGetValue(item.def,out var row) || item.stackCount<=0 ||
                item.IsForbidden(Faction.OfPlayer) || item.IsBurning())continue;
            // AllReachableColonyItems also returns stock in haulable storage.
            var source=item.SpawnedParentOrMe;
            if(source==null || source is Pawn || source!=item &&
                (source.IsForbidden(Faction.OfPlayer) || source.IsBurning()))continue;
            if(!map.reachability.CanReach(Ship.Position,source,PathEndMode.Touch,TraverseMode.PassDoors,Danger.Deadly))continue;
            row.AddStack(item);
        }
        var jobs=map.GetComponent<VehicleReservationManager>();
        if(jobs==null)return;
        foreach(var other in jobs.VehicleListers(ReservationType.LoadVehicle)){
            if(other==Ship || other?.Map!=map || other.Faction!=Faction.OfPlayer || other.cargoToLoad.NullOrEmpty())continue;
            foreach(var transfer in other.cargoToLoad)
                if(transfer?.AnyThing?.def is {} def && index.TryGetValue(def,out var row) && row.Available>0)
                    row.ReserveFor(other,transfer);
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
                int count=Math.Min(left,group.CountToTransfer);
                if(count<=0)continue;
                group.AdjustTo(count);
                order.Add(group);
                left-=count;
            }
        }
        return order;
    }
}
