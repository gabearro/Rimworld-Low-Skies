using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using LowSkies;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;
using Vehicles;
using Vehicles.World;
using UnityEngine;
using HarmonyLib;
using SmashTools.Targeting;
namespace SkyTest;

public sealed partial class Bench
{
    Pawn worker,haulerPilot,haulerGunner;
    Dialog_LoadTransporters dialog;
    Thing stock;
    bool sawFlight,jobSeen,repeated;
    int podStockBefore,groundStockBefore,loadedBefore;
    IntVec3 FreightSite=>Relative(17,10);
    Rot4 FreightHeading=>run.Contains("cross")?Rot4.East:Rot4.North;
    Thing padItem;
    void DescribePad(IntVec3 site,Rot4 facing,Helicopter craft=null,FreightPod freight=null)
    {
        craft??=h;freight??=box;
        string problem=Traverse.Create(craft).Method("DeliveryProblem",site,facing,false).GetValue<string>();
        Write($"PAD  {problem??"clear"} aircraft={craft.Position} pod={site} facing={facing}");
        foreach(var c in GenAdj.OccupiedRect(site,facing,freight.def.size))
            Write($"FLOOR  {c} {c.GetTerrain(map)} walk={c.Walkable(map)} roof={c.Roofed(map)} fog={c.Fogged(map)} items="+
                string.Join(",",c.GetThingList(map).Select(t=>t.ThingID)));
    }
    // Click through the real orientation menu. Reject an obstruction on the
    // added strip of cells and retry the same order without leaving targeting.
    void TestFreightPicker()
    {
        Button(h,"Lower pod");
        var menu=Find.WindowStack.Windows.OfType<FloatMenu>().Last();
        var choices=Traverse.Create(menu).Field("options").GetValue<List<FloatMenuOption>>();
        var choice=choices.Single(o=>o.Label.StartsWith(FreightHeading.IsHorizontal?"4 wide":"3 wide"));
        menu.Close(false);
        choice.action();
        var old=GenAdj.OccupiedRect(FreightSite,FreightHeading,ThingDef.Named("LS_FreightPod").size);
        var edge=GenAdj.OccupiedRect(FreightSite,FreightHeading,box.def.size).First(c=>!old.Contains(c));
        padItem=GenSpawn.Spawn(ThingDefOf.Steel,edge,map);
        var validate=Traverse.Create(Find.Targeter).Field("targetValidator").GetValue<Func<LocalTargetInfo,bool>>();
        Check(Find.Targeter.IsTargeting && !validate(FreightSite) && h.HoverReady && h.Pod==box && padItem.Spawned,
            "placement command rejects a loose item on the outer edge");
        var messages=Traverse.Create(typeof(Messages)).Field("liveMessages").GetValue<List<Message>>();
        Check(messages.Any(m=>m.text.Contains("loose items off the pad")),"actual rejection message identifies the loose cargo");
        CameraAt(Relative(14,12),9.5f);
        phase=10;frames=0;
    }
    Command_Action CargoButton(Thing target,string label,string key)
    {
        var cmd=target.GetGizmos().OfType<Command_Action>().First(x=>x.defaultLabel==label);
        var image=ContentFinder<Texture2D>.Get("LowSkies/UI/"+key);
        Check(cmd.icon==image && image.width==128 && image.height==128,label+" command image");
        return cmd;
    }
    int moment;
    void WorldRoundTrip()
    {
        var path=new TargetData<GlobalTargetInfo>();
        var ring=new List<PlanetTile>();
        Find.WorldGrid.GetTileNeighbors(map.Tile,ring);
        path.targets.Add(new GlobalTargetInfo(ring[0]));
        path.targets.Add(new GlobalTargetInfo(map.Parent));
        Check(h.CompVehicleLauncher.CanLaunchWithCargoCapacity(out var reason),"VF world launch clearance "+reason);
        LaunchProtocol.StartTargetingLocalMap(h,path,map.Parent,Relative(11,10),Rot4.North);
        Write("LAUNCH  out via "+ring[0]+" to "+map.Tile);
    }
    void Packed()
    {
        dialog=(Dialog_LoadTransporters)Find.WindowStack.Windows.Single(x=>x is Dialog_LoadTransporters);
        var closure=Traverse.Create(dialog);
        var list=closure.Field("transferables").GetValue<List<TransferableOneWay>>();
        Check(!list.Any(t=>t.ThingDef.category==ThingCategory.Pawn),"freight cannot load passengers");
        Check(closure.Field("tab").GetValue().ToString()=="Items","open on freight items");
        var transfer=list.Single(t=>t.things.Contains(stock));
        transfer.AdjustTo(31);
        closure.Method("CountToTransferChanged").GetValue();
        Check(closure.Method("TryAccept").GetValue<bool>(),"accept real packing order");
        dialog.Close(false);
        Check(box.Hold.AnythingLeftToLoad && !h.CanHook(box),"interlock until hauling completes");
        Check(map.listerThings.ThingsInGroup(ThingRequestGroup.Transporter).Contains(box),"workgiver can find pod");
        if(!repeated && run.Contains("icons")){
            CargoButton(box,"Cancel packing","CancelPack").action();
            Check(!box.Hold.AnythingLeftToLoad && box.Hold.innerContainer.Count==0 && stock.stackCount==62,"cancel before the first haul leaves freight intact");
            return;
        }
        var provider=new WorkGiver_LoadTransporters();
        Check(provider.HasJobOnThing(worker,box,true),"colonist can haul to container");
        var job=provider.JobOnThing(worker,box,true);
        Check(worker.jobs.TryTakeOrderedJob(job),"start real haul job");
    }
    partial void SetupOps(ref bool handled)
    {
        if(!run.StartsWith("haul")){SetupCases(ref handled);return;}
        handled=true;
        Flat(origin,55,50);
        h=Make("Trestle",origin);
        haulerPilot=Crew(h,"pilot");haulerGunner=Crew(h,"gunner",true);
        Check(h.Fit(0,Add(h,ThingDef.Named("LS_Hammer"))),"fit the carrier's heavy gun");
        ZeroSupplyPolicy(h);
        box=(FreightPod)ThingMaker.MakeThing(ThingDef.Named("LS_TrestleContainer"));box.SetFactionDirect(Faction.OfPlayer);
        GenSpawn.Spawn(box,Relative(0,6),map,Rot4.North);
        worker=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
        while(worker.WorkTagIsDisabled(WorkTags.ManualDumb) || worker.Downed ||
            worker.WorkTypeIsDisabled(DefDatabase<WorkGiverDef>.GetNamed("PackVehicle").workType) ||
            !worker.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation)){
            worker.Destroy();worker=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
        }
        GenSpawn.Spawn(worker,Relative(-8,7),map);
        stock=ThingMaker.MakeThing(ThingDefOf.Steel);stock.stackCount=62;
        GenSpawn.Spawn(stock,Relative(-6,7),map);
        map.areaManager.Home[stock.Position]=true;map.areaManager.Home[box.Position]=true;
        CameraAt(origin);
        phase=1;
    }
    partial void RunOps(int elapsed, ref bool handled)
    {
        if(!run.StartsWith("haul")){RunCases(elapsed,ref handled);return;}
        handled=true;
        if(phase==1 && elapsed>15){
            CargoButton(box,"Pack freight","Freight").action();
            phase=2;return;
        }
        if(phase==2){
            if(++frames<8)return;
            Packed();
            if(!repeated && run.Contains("icons")){
                repeated=true;frames=0;phase=1;return;
            }
            phase=3;
        }
        if(phase==3){
            if(worker.CurJobDef==JobDefOf.HaulToTransporter)jobSeen=true;
            if(box.Hold.AnythingLeftToLoad && elapsed<1000)return;
            Check(jobSeen && box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==31 && stock.stackCount==31,"pawn loaded precisely 31 steel from stack");
            if(run.Contains("restock")){
                foreach(var piece in Supplies(new ThingDefCountClass(ThingDefOf.Steel,SteelFor(2000)-31)))
                    if(!box.Hold.innerContainer.TryAdd(piece,false))throw new InvalidOperationException("Cannot fill pod");
                Check(box.Hold.MassUsage==2000,"pod is at its own packing limit");
                armorer=worker;
                armorer.drafter.Drafted=true;
                firstType=Ballistics.Current.Choices(h.Context(0).Gun).First();
                Check(h.ChooseAmmo(0,firstType),"Rasp accepts its ammunition");
                var gun=Magazine(h,0);
                loadedBefore=gun.Capacity;
                Supply(h,0,loadedBefore);
                Check(loadedBefore>0 && Ballistics.Current.Reload(h.Context(0),Magazine(h,0)) &&
                    InMagazine(0,firstType)==loadedBefore && Loose(firstType)==0,
                    "a loaded Rasp starts with no loose reserve");
                podStockBefore=box.Hold.innerContainer.TotalStackCountOfDef(firstType);
                PutRounds(firstType,80,-3);
                groundStockBefore=InHangar(firstType);
                map.areaManager.Home[origin]=true;
                ApplyGoals(h,firstType,75);
            }
            Check(h.Lift(),"lift before pod pickup");phase=4;
        }
        if(phase==4 && h.HoverReady){
            CargoButton(h,"Hook pod","Hook");
            Check(h.LiftPod(box),"hook from the long side");phase=5;
        }
        if(phase==5 && h.CableBusy && frames>0){
            CargoButton(h,"Stop lift","Abort");frames=0;
        }
        if(phase==5 && !h.CableBusy){
            Check(h.Pod==box && !box.Spawned && h.Pod.Hold.MassUsage>0,"loaded pod attached");
            Check(h.LandAt(origin,Rot4.North),"land with pod");phase=6;
        }
        if(phase==6 && !h.Airborne){
            Check(h.Pod==box && h.SuspendedMass==box.LoadedMass && h.SuspendedMass>112 &&
                MassUtility.InventoryMass(h)<h.SuspendedMass,"freight remains separate on landing");
            Check(h.GetInspectString().Contains(box.CargoSummary),"parked carrier lists the attached container separately");
            if(run.Contains("restock")){
                Check(h.Pod.Hold.MassUsage==2000 && ToLoad(firstType)==75 && h.RequestAmmo()==0,
                    "normal landing with full pod requests exactly one onboard ammunition refill");
                phase=11;return;
            }
            WorldRoundTrip();phase=7;moment=elapsed;return;
        }
        if(phase==11){
            if(h.cargoToLoad.Count>0){AssignArmorer();ObserveHauls();return;}
            Check(haulJobIDs.Count>0 && Loose(firstType)==75 && InMagazine(0,firstType)==loadedBefore &&
                InHangar(firstType)==groundStockBefore-75 && (!Ammo || InHangar(firstType)==5) &&
                h.RequestAmmo()==0 && MassUtility.InventoryMass(h)<=h.GetStatValue(VehicleStatDefOf.CargoCapacity),
                "hauler delivers exactly 75 loose items without counting the heavy gun's magazine");
            Check(box.Hold.innerContainer.TotalStackCountOfDef(firstType)==podStockBefore &&
                h.Pod==box && box.Hold.MassUsage==2000 && h.SuspendedMass==2100 && h.Lift(),
                "sealed pod remains full and the topped-up carrier can take off");
            phase=12;
        }
        if(phase==12 && h.HoverReady){
            Check(h.LastEmergency==FlightFault.None && h.Pod==box,"stable hover with ammunition and full pod");
            if(!run.Contains("tabs")){End("COMPLETE");return;}
            InspectAircrew(h);
            frames=0;phase=13;return;
        }
        if(phase==13){
            if(++frames==6)Capture("pawns");
            if(frames==10)Check(InspectPaneUtility.OpenTab(typeof(ITab_Vehicle_Cargo)) is ITab_Vehicle_Cargo,
                "VF Cargo opens in flight with a loaded pod");
            if(frames==18)Capture("onboard-and-pod");
            if(frames==24){
                Check(h.Pod==box && box.Hold.MassUsage==2000 && Loose(firstType)==75 &&
                    InMagazine(0,firstType)==loadedBefore,"opening the manifest keeps onboard and suspended stock separate");
                End("COMPLETE");return;
            }
            return;
        }
        if(phase==7){
            if(!h.Spawned && h.CompVehicleLauncher.inFlight)sawFlight=true;
            if(h.Spawned && elapsed>moment+240){
                Check(sawFlight && h.Position==Relative(11,10),"VF world return to target pad");
                Check(h.Pod==box && !box.Spawned && h.Pod.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==31,"world travel preserves sealed freight");
                Check(h.GunAt(0).Weapon?.def.defName=="LS_Hammer","world travel preserves fitted weapon");
                if(haulerPilot.Spawned)Check(h.TryAddPawn(haulerPilot,h.GetHandler("pilot")),"re-board original pilot after VF deployment");
                if(haulerGunner.Spawned)Check(h.TryAddPawn(haulerGunner,h.GetHandler("gunner")),"re-board original gunner after VF deployment");
                Check(h.GetHandler("pilot").thingOwner.Contains(haulerPilot) && h.GetHandler("gunner").thingOwner.Contains(haulerGunner),"same crew before and after the round trip");
                Write($"LIFT CHECK  {h.LiftProblem()??"ready"} crew={h.AllPawnsAboard.Count} fuel={h.CompFueledTravel.Fuel} inFlight={h.CompVehicleLauncher.inFlight} launched={h.Spawned}");
                Check(h.Lift(),"local flight after world flight");phase=8;
            }
        }
        if(phase==8 && h.HoverReady){
            CargoButton(h,"Lower pod","Release");
            if(!h.CanRelease(FreightSite,FreightHeading))DescribePad(FreightSite,FreightHeading);
            Check(h.CanRelease(FreightSite,FreightHeading),"clear destination after world travel");
            if(run.Contains("pad")){TestFreightPicker();return;}
            Check(h.LowerPod(FreightSite,FreightHeading),"release on destination pad");phase=9;
        }
        if(phase==10){
            Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
            var targeter=Traverse.Create(Find.Targeter);
            var highlight=targeter.Field("highlightAction").GetValue<Action<LocalTargetInfo>>();
            if(++frames<14){
                highlight(FreightSite);
                if(frames==5)Capture("blocked");
                if(frames==7)padItem.Destroy(DestroyMode.Vanish);
                if(frames==12)Capture("clear");
                return;
            }
            Check(Find.Targeter.IsTargeting && targeter.Field("targetValidator").GetValue<Func<LocalTargetInfo,bool>>()(FreightSite),
                "release through the same placement command once cleared");
            targeter.Field("action").GetValue<Action<LocalTargetInfo>>()(FreightSite);
            Find.Targeter.StopTargeting();phase=9;
        }
        if(phase==9 && !h.CableBusy){
            if(h.Pod!=null)DescribePad(FreightSite,FreightHeading);
            Check(box.Spawned && h.Pod==null && box.Position==FreightSite && box.Rotation==FreightHeading &&
                box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==31,"real freight delivered intact");
            var load=box.Hold.innerContainer[0];
            CargoButton(box,"Unload freight","Unpack").action();
            Check(load.Spawned && load.stackCount==31,"unload via the ground command");
            Check(box.CargoManifest().Contains("empty"),"empty pod contents are clear after unloading");
            End("COMPLETE");
        }
    }
    partial void SetupCases(ref bool handled);
    partial void RunCases(int elapsed,ref bool handled);
}
