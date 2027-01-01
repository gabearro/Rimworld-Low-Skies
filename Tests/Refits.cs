using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using LowSkies;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;
using Verse.AI;

namespace SkyTest;

public sealed partial class Bench
{
    static IEnumerable<Thing> Supplies(ThingDefCountClass bill)
    {
        for(int i=bill.count;i>0;i-=bill.thingDef.stackLimit){
            Thing stack=ThingMaker.MakeThing(bill.thingDef);
            stack.stackCount=Math.Min(i,bill.thingDef.stackLimit);
            yield return stack;
        }
    }
    void BeginInstallation(Helicopter craft,UpgradeNode node)
    {
        var tree=craft.CompUpgradeTree;
        Check(tree.PrerequisitesMet(node) && !tree.NodeUnlocked(node),"eligible "+node.key);
        tree.StartUnlock(node);
        Check(craft.Refitting && tree.NodeUnlocking==node && tree.upgrade.WorkLeft==node.work &&
            !tree.StoredCostSatisfied && (run.StartsWith("catalog") || run.StartsWith("mountguide") || !craft.Lift()) && craft.LiftProblem().Contains("upgrade") &&
            !craft.CompVehicleLauncher.CanLaunchWithCargoCapacity(out var reason) && reason.Contains("upgrade"),"locked on pad "+node.key);
        foreach(var cost in node.ingredients){
            Check(!tree.StoredCostSatisfied,"still needs "+cost.thingDef+" for "+node.key);
            foreach(var stack in Supplies(cost))tree.AddToContainer(stack,stack.stackCount);
        }
        Check(tree.StoredCostSatisfied && new WorkGiver_WorkOnUpgrade().CanBeWorkedOn(craft),"all materials in "+node.key);
    }
    void Install(Helicopter craft,UpgradeNode node)
    {
        var tree=craft.CompUpgradeTree;
        BeginInstallation(craft,node);
        tree.upgrade.WorkLeft=0;
        tree.FinishUnlock(node);
        tree.ClearUpgrade();
        Check(tree.NodeUnlocked(node) && tree.upgradeContainer.Count==0 && !craft.Refitting,"installed "+node.key);
    }
    void RefitStats(Helicopter craft,bool installed)
    {
        int i=Array.IndexOf(kits,craft.def.defName.Substring(3));
        float cargo=(installed?new[]{270,720,250,540,240}:new[]{225,600,150,450,200})[i],
              tank=(installed?new[]{170,255,360,290,240}:new[]{140,210,300,240,200})[i],
              speed=new[]{12.5f,10.2f,8.4f,11.2f,14.1f}[i]+(installed && i==4?1.4f:0f);
        var actual=craft.GetStatValue(VehicleStatDefOf.CargoCapacity)+HardwareWeight(craft);
        Write($"STATS {craft.def.defName} cargo={actual} tank={craft.CompFueledTravel.FuelCapacity} speed={craft.CompVehicleLauncher.FlightSpeed} local={craft.LocalSpeed} reach={craft.RescueRadius}/{craft.SlingReach} aim={craft.MountAimFactor}");
        Check(Math.Abs(actual-cargo)<.01f && Math.Abs(craft.CompFueledTravel.FuelCapacity-tank)<.01f &&
            Math.Abs(craft.CompVehicleLauncher.FlightSpeed-speed)<.01f && Math.Abs(craft.LocalSpeed-craft.Spec.mapSpeed*(i==4 && installed?15.5f/14.1f:1f))<.01f &&
            craft.RescueRadius==(craft.Spec.rescueRadius+(i<2 && installed?2:0)) &&
            craft.SlingReach==(i!=2?0:installed?9:7) && Math.Abs(craft.MountAimFactor-(i==3 && installed?.8f:1f))<.0001f,
            (installed?"upgraded ":"stock ")+craft.def.defName);
    }
    // A worker can finish a removal just after a fresh load was delivered.
    // Exercise both the order and completion checks with real item stacks.
    void CheckLoadedSupports(Helicopter craft,UpgradeNode supports)
    {
        var tree=craft.CompUpgradeTree;
        var loads=new List<Thing>();
        var steel=ThingDefOf.Steel;
        float capacity=craft.GetStatValue(VehicleStatDefOf.CargoCapacity);
        float old=capacity-supports.upgrades.OfType<StatUpgrade>().Single().vehicleStats.Single().value;
        tree.RemoveUnlock(supports);
        Check(craft.Refitting && tree.upgrade.Removal,"empty rack removal begins");
        int pieces=Mathf.FloorToInt((old-MassUtility.InventoryMass(craft))/steel.BaseMass)+1;
        for(int left=pieces;left>0;left-=steel.stackLimit)
            loads.Add(Add(craft,steel,Math.Min(left,steel.stackLimit)));
        float used=MassUtility.InventoryMass(craft);
        Check(used>old && used<=capacity,"loaded into the extra cargo space "+craft.def.defName);
        tree.upgrade.WorkLeft=0;
        tree.FinishUnlock(supports);tree.ClearUpgrade();
        Check(tree.NodeUnlocked(supports) && craft.GetStatValue(VehicleStatDefOf.CargoCapacity)==capacity,"late cargo prevents removal");
        tree.RemoveUnlock(supports);
        Check(!craft.Refitting && tree.NodeUnlocked(supports) && loads.All(craft.inventory.innerContainer.Contains)
            && loads.Sum(t=>t.stackCount)==pieces,"cargo prevents a new removal order without loss");
        foreach(var stack in loads)stack.Destroy();
    }
    void SetupRefits()
    {
        if(reloaded){
            var fleet=map.listerThings.AllThings.OfType<Helicopter>().ToList();
            line=fleet.Where(s=>s.Airborne).OrderBy(s=>Array.IndexOf(kits,s.def.defName.Substring(3))).ToList();
            Check(line.Count==5 && fleet.Count==6,"five airborne, one being refitted");
            h=line[0];rescue=fleet.Single(s=>!s.Airborne);
            Check(rescue.Refitting && rescue.CompUpgradeTree.StoredCostSatisfied && rescue.CompUpgradeTree.upgrade.WorkLeft==1234,"mid-job save restores materials and work");
            RefitStats(rescue,false);
            var pending=rescue.CompUpgradeTree.NodeUnlocking;
            // A generated map can have a steel deposit or debris just beyond
            // the cleared strip. Count only the change on this same tick.
            int Nearby(ThingDef def)=>map.listerThings.ThingsOfDef(def)
                .Where(t=>t.Position.InHorDistOf(rescue.Position,14f)).Sum(t=>t.stackCount);
            int Total(ThingDef def)=>map.listerThings.ThingsOfDef(def).Sum(t=>t.stackCount);
            var before=pending.ingredients.ToDictionary(m=>m.thingDef,m=>(near:Nearby(m.thingDef),total:Total(m.thingDef)));
            rescue.CompUpgradeTree.ClearUpgrade();
            foreach(var m in pending.ingredients){
                var def=m.thingDef;
                var old=before[def];
                int near=Nearby(def)-old.near,total=Total(def)-old.total;
                Write($"REFUND {def} previous={old.near} near={near} map={total} paid={m.count}");
                Check(near==m.count && total==m.count,"cancel refunds exact material counts "+def);
            }
            Check(!rescue.Refitting && rescue.CompUpgradeTree.upgradeContainer.Count==0,"canceled job holds no materials");
            foreach(var craft in line){
                var tree=craft.CompUpgradeTree;
                Check(tree.Props.def.nodes.Take(3).All(tree.NodeUnlocked) && craft.AllPawnsAboard.Count==1,"upgrades and crew restored "+craft.def.defName);
                RefitStats(craft,true);
            }
            phase=3;return;
        }
        Flat(origin,86,60);
        foreach(var p in map.mapPawns.FreeColonistsSpawned.ToList())
            p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait,9000),JobCondition.InterruptForced);
        line=new List<Helicopter>();
        for(int i=0;i<kits.Length;i++)line.Add(Make(kits[i],Relative(15*i-30,0)));
        h=line[0];
        var first=h.CompUpgradeTree;
        var root=first.Props.def.nodes[0];
        first.StartUnlock(root);
        Check(!h.Refitting && !first.PrerequisitesMet(root),"unresearched aircraft cannot start an upgrade");
        foreach(var project in projects.Take(5))FinishTech(project);
        Install(h,root);
        first.StartUnlock(first.Props.def.nodes[1]);
        Check(!h.Refitting && !first.PrerequisitesMet(first.Props.def.nodes[1]),"specialized work needs refits research");
        FinishTech("FieldRefits");
        foreach(var craft in line){
            var tree=craft.CompUpgradeTree;
            var nodes=tree.Props.def.nodes;
            if(craft!=h){
                RefitStats(craft,false);
                tree.StartUnlock(nodes[2]);
                Check(!craft.Refitting && !tree.PrerequisitesMet(nodes[2]),"supports needed before specialist "+craft.def.defName);
                Install(craft,nodes[0]);
            }
            Install(craft,nodes[1]);
            Install(craft,nodes[2]);
            RefitStats(craft,true);
            tree.StartUnlock(nodes[0]);tree.RemoveUnlock(nodes[0]);
            Check(!tree.Upgrading && tree.NodeUnlocked(nodes[0]),"no duplicate or orphaned upgrades");
            float existing=craft.CompFueledTravel.Fuel;
            craft.CompFueledTravel.Refuel(10f);tree.RemoveUnlock(nodes[1]);
            Check(!tree.Upgrading && craft.CompFueledTravel.Fuel>=existing+9f,"protect reserve fuel "+craft.def.defName);
            craft.CompFueledTravel.ConsumeFuel(12f);
            Crew(craft,"pilot");
            Check(craft.Lift(),"upgraded launch "+craft.def.defName);
            tree.StartUnlock(nodes[1]);tree.RemoveUnlock(nodes[2]);tree.ResetUnlock(nodes[2]);
            Check(!craft.Refitting && tree.NodeUnlocked(nodes[2]) && craft.HasEnoughOperators &&
                !craft.GetInspectTabs().OfType<ITab_Vehicle_Upgrades>().Any(),"no midair refits or pilot ejection "+craft.def.defName);
        }
        rescue=Make("Lantern",Relative(-27,21));
        RefitStats(rescue,false);
        BeginInstallation(rescue,root);rescue.CompUpgradeTree.upgrade.WorkLeft=1234;
        phase=1;
    }
    void CheckRefitDelivery(LiftSite site)
    {
        var craft=site.ship;
        CheckFleetFlight(site);
        if(site.reversed || !craft.CableBusy)return;
        var trip=Traverse.Create(craft).Field("trip").GetValue<object>();
        if(trip==null || !Traverse.Create(trip).Field("reverse").GetValue<bool>())return;
        site.reversed=true;
        Write($"INTERRUPTED  {site.Key} phase={phase} pos={site.Load.Position} aboard={site.Aboard}");
        if(site.pod!=null && phase==5)DescribePad(site.origin+IntVec3.North*9,Rot4.North,craft,site.pod);
        foreach(var msg in Traverse.Create(typeof(Messages)).Field("liveMessages").GetValue<List<Message>>())Write("MESSAGE  "+msg.text);
    }
    void RunRefits()
    {
        if(phase==1 && line.All(c=>c.HoverReady)){phase=2;Reload();return;}
        if(phase<3)return;
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        for(int i=0;i<9;i++){
            clock.DoSingleTick();
            if(phase==4 || phase==5)foreach(var site in sites)CheckRefitDelivery(site);
            if(phase==3 && line.All(c=>c.HoverReady)){
                sites.Clear();
                for(int j=0;j<3;j++){
                    var craft=line[j];var cell=craft.Position+IntVec3.South*(j==2?9:craft.RescueRadius);
                    var site=new LiftSite{ship=craft,origin=craft.Position,heading=Rot4.North};
                    if(j==2){
                        site.pod=(FreightPod)ThingMaker.MakeThing(ThingDef.Named("LS_TrestleContainer"));
                        site.pod.SetFactionDirect(Faction.OfPlayer);GenSpawn.Spawn(site.pod,cell,map,Rot4.North);
                        Check(craft.LiftPod(site.pod),"collect container at nine cells");
                    }else{
                        site.person=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
                        GenSpawn.Spawn(site.person,cell,map);HealthUtility.TryAnesthetize(site.person);
                        Check(craft.Hoist(site.person),"pick up patient at "+craft.RescueRadius+" cells");
                    }
                    sites.Add(site);
                }
                phase=4;
            }else if(phase==4 && sites.All(s=>s.ship.HoverReady)){
                foreach(var s in sites){
                    var craft=s.ship;var cell=craft.Position+IntVec3.North*(s.pod!=null?9:craft.RescueRadius);
                    Check(s.Aboard && (s.pod!=null?craft.LowerPod(cell,Rot4.North):craft.Lower(s.person,cell)),"lower at extended range "+s.Key);
                }
                phase=5;
            }else if(phase==5 && sites.All(s=>s.ship.HoverReady)){
                foreach(var s in sites)
                    Check(!s.Aboard && s.Load.Spawned && s.Load.Position==s.origin+IntVec3.North*(s.pod!=null?9:s.ship.RescueRadius),"delivered "+s.Key);
                foreach(var craft in line){
                    var pad=GenRadial.RadialCellsAround(craft.Position,5f,true).First(p=>craft.CanSetDown(p,Rot4.North));
                    Check(craft.LandAt(pad,Rot4.North),"land upgraded "+craft.def.defName);
                }
                phase=6;
            }else if(phase==6 && line.All(c=>!c.Airborne)){
                foreach(var craft in line){
                    var tree=craft.CompUpgradeTree;
                    foreach(var node in tree.Props.def.nodes.Take(3).Reverse()){
                        if(node==tree.Props.def.nodes[0])CheckLoadedSupports(craft,node);
                        tree.RemoveUnlock(node);
                        Check(craft.Refitting && tree.upgrade.Removal,"remove "+node.key);
                        tree.FinishUnlock(node);tree.ClearUpgrade();
                        Check(!tree.NodeUnlocked(node),"removed "+node.key);
                    }
                    RefitStats(craft,false);
                }
                End("COMPLETE");return;
            }
        }
    }
}
