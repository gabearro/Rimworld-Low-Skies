using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using LowSkies;
using RimWorld;
using RimWorld.Planet;
using SmashTools.Targeting;
using Verse;
using Vehicles;
using Vehicles.World;
using UnityEngine;
namespace SkyTest;

public sealed partial class Bench
{
    bool reloaded;
    Helicopter rescue;
    Pawn patient,deliveryWorker;
    FreightPod box;
    IntVec3 delivery=>origin+new IntVec3(12,0,9);
    IntVec3 podium=>delivery+new IntVec3(6,0,0);
    void FreightFlight(Helicopter craft)
    {
        var target=new GlobalTargetInfo(map.Parent);
        var route=new TargetData<GlobalTargetInfo>();
        var tiles=new List<PlanetTile>();
        Find.WorldGrid.GetTileNeighbors(map.Tile,tiles);
        route.targets.Add(new GlobalTargetInfo(tiles[0]));
        route.targets.Add(target);
        var picker=(ITargeterSource<GlobalTargetInfo,ArrivalOption>)craft.CompVehicleLauncher;
        var arrival=picker.Select(target).options.Cast<ArrivalOption>().Single(o=>o.arrivalAction is FlightArrival);
        Check(!LaunchButton(craft).Disabled,"can carry a load across the world");
        picker.OnTargetingFinished(route,arrival);
        Check(!craft.Spawned && craft.GetAerialVehicle()!=null,"loaded flight over a neighboring tile");
    }
    public override void LoadedGame()
    {
        if(!Safe)return;
        active=true;reloaded=true;Write("LOADED  "+run);
        if(run.StartsWith("crash") || run.StartsWith("squad") || run.StartsWith("guard") || run.StartsWith("mountstock") || run.StartsWith("mountreserve") || run.StartsWith("scientist"))Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
        if(run.StartsWith("raid") && MeasureStores){
            try{ObserveRaidReload();}
            catch(Exception e){End("FAIL  "+e);return;}
        }
        if(run.StartsWith("rig") || run.StartsWith("pendulum")){
            Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
            // Read the exact state at load, before any fast-forward ticks
            // between LoadedGame and the first GameComponentUpdate.
            h=Find.Maps.SelectMany(m=>m.listerThings.AllThings).OfType<Helicopter>().Single();
            resumedTick=RigGet<int>("lineTicks");
            resumedLength=LineExtension;
            resumedAngle=Traverse.Create(h).Property("Swing").GetValue<float>();
            resumedWithLoad=OnWire;
            if(run.StartsWith("pendulum"))resumedSling=SlingState();
        }
    }
    void Reload()
    {
        active=false;Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
        var selected=run.Contains("keepselection") && h is {Spawned:true} ? h : null;
        var oldMap=selected?.Map;
        if(selected!=null){
            if(Find.CurrentMap!=oldMap)Current.Game.CurrentMap=oldMap;
            Find.Selector.ClearSelection();
            Find.Selector.Select(selected,false,false);
            Check(Find.Selector.IsSelected(selected) && !oldMap.Disposed && selected.GetGizmos().Any(),
                "selected helicopter has live commands before save");
        }
        var name="LS-test-"+run;
        GameDataSaveLoader.SaveGame(name);
        Write("SAVED  "+name);
        LongEventHandler.ExecuteWhenFinished(()=>{
            GameDataSaveLoader.LoadGame(name);
            if(selected==null)return;
            // LoadGame queues the replacement and immediately disposes the
            // old path grid. Force the last repaint even on a fast machine.
            Check(oldMap.Disposed && selected.Map==oldMap && selected.Spawned && Find.Selector.IsSelected(selected),
                "selection outlives the old map");
            Check(!selected.GetGizmos().Any() && selected.GetInspectString()==string.Empty && selected.RequestAmmo()==0,
                "no commands, inspection or orders on the disposed map");
        });
    }
    partial void SetupScenario(ref bool handled)
    {
        // An explicitly copied older test save can be replayed under this
        // run name. The driver accepts only its own isolated -quicktest root.
        if(!reloaded && run.Contains("replay") && (run.StartsWith("guardline") || run.StartsWith("refits") || run.StartsWith("crashrecover") || run.StartsWith("sling") ||
            run.StartsWith("raid") || run.StartsWith("mountswitch"))){
            var name="LS-test-"+run;
            if(!File.Exists(Path.Combine(folder,"Saves",name+".rws")))throw new InvalidOperationException("Missing test fixture "+name);
            active=false;handled=true;
            LongEventHandler.ExecuteWhenFinished(()=>GameDataSaveLoader.LoadGame(name));
            return;
        }
        if(run.StartsWith("mountswitch")){SetupMountSwitch();handled=true;return;}
        if(run.StartsWith("payload")){SetupPayload();handled=true;return;}
        if(run.StartsWith("gunlegacy")){SetupLegacyWeapons();handled=true;return;}
        if(run.StartsWith("scientist")){SetupScientist();handled=true;return;}
        if(run.StartsWith("refitfire")){SetupSights();handled=true;return;}
        if(run.StartsWith("commission")){SetupCommission();handled=true;return;}
        if(run.StartsWith("squad")){SetupSquad();handled=true;return;}
        if(run.StartsWith("hardware")){SetupHardware();handled=true;return;}
        if(run.StartsWith("mechanic")){SetupMechanic();handled=true;return;}
        if(run.StartsWith("refits")){SetupRefits();handled=true;return;}
        if(run.StartsWith("catalog")){SetupCatalog();handled=true;return;}
        if(run.StartsWith("tech")){SetupLegacyResearch();handled=true;return;}
        if(run.StartsWith("crash")){SetupCrash();handled=true;return;}
        if(run.StartsWith("guard")){SetupGuard();handled=true;return;}
        if(run.StartsWith("podlegacy")){SetupOldFreight();handled=true;return;}
        if(run.StartsWith("pendulum")){SetupSlingFlight();handled=true;return;}
        if(run.StartsWith("rigfleet")){SetupRigFleet();handled=true;return;}
        if(run.StartsWith("rig")){SetupRig();handled=true;return;}
        if(run.StartsWith("coastentry")){SetupCoastEntry();handled=true;return;}
        if(run.StartsWith("projection")){SetupProjection();handled=true;return;}
        if(run.StartsWith("railsave")){SetupRailSave();handled=true;return;}
        if(run.StartsWith("rail")){SetupRails();handled=true;return;}
        if(run.StartsWith("old")){SetupUpgrade();handled=true;return;}
        if(run.StartsWith("seat")){SetupSeatChange();handled=true;return;}
        if(run.StartsWith("doorpass")){SetupDoorPass();handled=true;return;}
        if(run.StartsWith("incoming")){SetupExposure();handled=true;return;}
        if(run.StartsWith("cabin")){SetupCabin();handled=true;return;}
        if(run.StartsWith("raid")){SetupRaid();handled=true;return;}
        if(!run.StartsWith("sling")){SetupCombat(ref handled);return;}
        handled=true;
        if(reloaded){
            var all=map.listerThings.AllThings.OfType<Helicopter>().ToList();
            h=all.Single(x=>x.Spec.freightHook);
            rescue=all.Single(x=>x.Spec.rescueRadius>0);
            patient=rescue.GetHandler("rescue").thingOwner.InnerListForReading.Single();
            box=h.Pod;
            WatchPads();
            Check(box!=null && box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==PackedSteel,"saved pod contents");
            Check(File.ReadAllText(Path.Combine(folder,run+"-ids.txt"))==box.ThingID+" "+patient.ThingID,"saved pod and patient identity");
            if(FullFreight && !run.Contains("former"))CheckHeavyLift();
            Check(h.Airborne && rescue.Airborne && patient.Downed && !patient.Spawned,"saved passenger and flight state");
            Check(Claims.ClaimedBy(h.Position)==null && Claims.ClaimedBy(rescue.Position)==null,"no saved ground claims in flight");
            if(FullFreight && run.Contains("former")){CheckFormerFlight();return;}
            if(run.Contains("world")){
                FreightFlight(h);FreightFlight(rescue);
                phase=6;return;
            }
            Check(h.FlyTo(delivery),"move loaded aircraft");
            Check(rescue.Lower(patient,origin+new IntVec3(-10,0,4)),"lower occupant");
            phase=4;return;
        }
        Flat(origin,54,46);
        HoldBystanders();
        h=Make("Trestle",origin);
        rescue=Make(run.Contains("gannet")?"Gannet":"Lantern",origin+new IntVec3(-10,0,0));
        Crew(h,"pilot");Crew(rescue,"pilot");
        patient=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
        GenSpawn.Spawn(patient,origin+new IntVec3(-14,0,0),map);
        HealthUtility.TryAnesthetize(patient);
        Check(patient.Downed,"casualty prepared");
        box=(FreightPod)ThingMaker.MakeThing(ThingDef.Named("LS_TrestleContainer"));
        box.SetFactionDirect(Faction.OfPlayer);
        GenSpawn.Spawn(box,origin+new IntVec3(5,0,0),map,Rot4.North);
        TransporterUtility.InitiateLoading(new[]{box.Hold});
        foreach(var load in Supplies(new ThingDefCountClass(ThingDefOf.Steel,PackedSteel)))
            if(!box.Hold.innerContainer.TryAdd(load,false))throw new InvalidOperationException("ground packing failed");
        Check(box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==PackedSteel,"load ground container");
        if(FullFreight)PrepareHeavyLift();
        File.WriteAllText(Path.Combine(folder,run+"-ids.txt"),box.ThingID+" "+patient.ThingID);
        foreach(var craft in new[]{h,rescue}){
            string reason=craft.LiftProblem();
            Check(reason==null && craft.Lift(),"take off in "+craft.def.defName+(reason==null?"":" failed. "+reason));
        }
        phase=1;
    }
    partial void RunScenario(int elapsed,ref bool handled)
    {
        if(run.StartsWith("gunlegacy")){RunLegacyWeapons();handled=true;return;}
        if(run.StartsWith("scientist")){RunScientist();handled=true;return;}
        if(run.StartsWith("refitfire")){RunSights();handled=true;return;}
        if(run.StartsWith("commission")){RunCommission();handled=true;return;}
        if(run.StartsWith("squad")){RunSquad();handled=true;return;}
        if(run.StartsWith("hardware")){RunHardware();handled=true;return;}
        if(run.StartsWith("mechanic")){RunMechanic();handled=true;return;}
        if(run.StartsWith("refits")){RunRefits();handled=true;return;}
        if(run.StartsWith("catalog")){RunCatalog();handled=true;return;}
        if(run.StartsWith("tech")){RunLegacyResearch();handled=true;return;}
        if(run.StartsWith("crash")){RunCrash();handled=true;return;}
        if(run.StartsWith("guard")){RunGuard();handled=true;return;}
        if(run.StartsWith("podlegacy")){RunOldFreight();handled=true;return;}
        if(run.StartsWith("pendulum")){RunSlingFlight();handled=true;return;}
        if(run.StartsWith("rigfleet")){RunRigFleet();handled=true;return;}
        if(run.StartsWith("rig")){RunRig(elapsed);handled=true;return;}
        if(run.StartsWith("coastentry")){RunCoastEntry(elapsed);handled=true;return;}
        if(run.StartsWith("projection")){RunProjection(elapsed);handled=true;return;}
        if(run.StartsWith("railsave")){RunRailSave(elapsed);handled=true;return;}
        if(run.StartsWith("rail")){RunRails(elapsed);handled=true;return;}
        if(run.StartsWith("old")){RunUpgrade(elapsed);handled=true;return;}
        if(run.StartsWith("seat")){RunSeatChange(elapsed);handled=true;return;}
        if(run.StartsWith("doorpass")){RunDoorPass(elapsed);handled=true;return;}
        if(run.StartsWith("incoming")){RunExposure(elapsed);handled=true;return;}
        if(run.StartsWith("cabin")){RunCabin(elapsed);handled=true;return;}
        if(run.StartsWith("raid")){RunRaid(elapsed);handled=true;return;}
        if(!run.StartsWith("sling")){RunCombat(elapsed,ref handled);return;}
        handled=true;
        if(phase==1 && h.HoverReady && rescue.HoverReady){
            Check(!rescue.LiftPod(box) && !h.Hoist(patient),"role limits");
            if(FullFreight)CheckHookLimits();
            Check(h.LiftPod(box) && rescue.Hoist(patient),"begin hoist and hook");
            Check(!h.FlyTo(delivery) && !rescue.FlyTo(delivery),"interlock during the initial approach");
            phase=2;
        }
        if(phase==2 && !h.CableBusy && !rescue.CableBusy){
            Check(h.Pod==box && !box.Spawned && box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==PackedSteel,"actual pod with unchanged inventory");
            Check(h.SuspendedMass==box.LoadedMass && h.SuspendedMass>100 &&
                Math.Abs(MassUtility.InventoryMass(h)-(FullFreight?CabinKg:0))<.001f,"separate pod weight and onboard cargo");
            if(FullFreight)CheckHeavyLift();
            Check(rescue.GetHandler("rescue").thingOwner.Contains(patient) && !patient.Spawned,"downed colonist occupies litter");
            Check(!rescue.CanLower(patient,origin+new IntVec3(20,0,0)),"cannot lower outside winch range");
            Reload();return;
        }
        if(phase is 101 or 102){FinishFormerFlight();return;}
        if(phase==6 && h.Spawned && rescue.Spawned){
            if(FullFreight)CheckHeavyLift();
            Check(h.HoverReady && rescue.HoverReady && h.Map==map && rescue.Map==map,"both loaded aircraft arrive hovering");
            Check(!h.OccupiedRect().Overlaps(rescue.OccupiedRect()),"two inbound helicopters have clear entry positions");
            Check(h.Pod==box && !box.Spawned && box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==PackedSteel,
                "flight retained the pod and cargo stack");
            Check(!patient.Spawned && rescue.GetHandler("rescue").thingOwner.Contains(patient),"flight retained the litter passenger");
            Check(h.FlyTo(delivery) && rescue.FlyTo(origin+new IntVec3(-10,0,0)),"return to separate delivery points");
            phase=7;
        }
        if(phase==7 && rescue.HoverReady){
            Check(rescue.Lower(patient,origin+new IntVec3(-10,0,4)),"lower occupant after world flight");
            phase=4;
        }
        if(phase==4 && h.HoverReady && rescue.HoverReady){
            if(WaitForOpenPad(delivery))return;
            if(AwaitCasualty())return;
            if(!run.Contains("watchpad"))Check(patient.Spawned && patient.Position==origin+new IntVec3(-10,0,4) && patient.Downed,"casualty delivered");
            // Since animated winches, a hovering airframe is allowed above
            // its own delivery site. Test a real obstruction, then drop the
            // pod and pick it up again without moving off the shared cells.
            if(!h.CanRelease(delivery,Rot4.East))DescribePad(delivery,Rot4.East);
            Check(h.Position==delivery && h.CanRelease(delivery,Rot4.East),"empty ground below our own hover");
            var corner=GenAdj.OccupiedRect(delivery,Rot4.East,box.def.size).First();
            map.roofGrid.SetRoof(corner,RoofDefOf.RoofConstructed);
            Check(!h.LowerPod(delivery,Rot4.East) && h.Pod==box && !h.CableBusy,"refuse unsafe space below our own hover");
            map.roofGrid.SetRoof(corner,null);
            Check(h.LowerPod(delivery,Rot4.East),"lower directly under hover once clear");
            phase=run.Contains("traffic")?81:8;
        }
        if(phase==81 && h.CableBusy && h.Progress>.32f && h.Progress<.5f){
            var cell=GenAdj.OccupiedRect(delivery,Rot4.East,box.def.size).First();
            deliveryWorker=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            GenSpawn.Spawn(deliveryWorker,cell,map);
            deliveryWorker.drafter.Drafted=true;
            Check(!h.CanRelease(delivery,Rot4.East),"worker on the pad stops a live delivery");
            phase=82;
        }
        if(phase==82 && h.HoverReady){
            Check(h.Pod==box && !box.Spawned && h.Position==delivery && deliveryWorker.Spawned &&
                box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==PackedSteel,"blocked delivery returns with its original container and steel");
            var move=JobMaker.MakeJob(JobDefOf.Goto,origin);
            move.playerForced=true;
            deliveryWorker.jobs.StartJob(move,Verse.AI.JobCondition.InterruptForced);
            Check(!h.LowerPod(delivery,Rot4.East),"still blocked until the worker walks off");
            phase=83;
        }
        if(phase==83 && deliveryWorker.Position==origin){
            Check(h.LowerPod(delivery,Rot4.East),"restart interrupted delivery after worker clears the pad");
            phase=8;
        }
        if(phase==8 && h.HoverReady){
            if(RetryAfterCrossing(delivery))return;
            if(h.Pod!=null || h.Position!=delivery || !box.Spawned || box.Position!=delivery){
                Write($"OVERHEAD  retained={h.Pod==box} spawned={box.Spawned} hover={h.Position} delivery={delivery} pod={box.Position}");
                DescribePad(delivery,Rot4.East);
            }
            Check(h.Pod==null && box.Spawned && box.Position==delivery && h.Position==delivery &&
                box.OccupiedRect().All(c=>c.GetEdifice(map)==box && c.GetThingList(map).Count(t=>t==box)==1) &&
                h.OccupiedRect().All(c=>c.GetThingList(map).Count(t=>t==h)==1),"separate airframe and pod registrations over the same site");
            Check(h.LiftPod(box),"hook the same pod from overhead");
            phase=9;
        }
        if(phase==9 && h.HoverReady){
            Check(h.Position==delivery && h.Pod==box && !box.Spawned &&
                box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==PackedSteel,"rehook retained original pod, steel and hover");
            foreach(var c in GenAdj.OccupiedRect(podium,Rot4.East,box.def.size))
                foreach(var t in c.GetThingList(map).ToList())if(t.def.category==ThingCategory.Item)t.Destroy();
            if(run.Contains("traffic")){
                var move=JobMaker.MakeJob(JobDefOf.Goto,podium);
                move.playerForced=true;
                deliveryWorker.jobs.StartJob(move,Verse.AI.JobCondition.InterruptForced);
                phase=91;return;
            }
            phase=93;
        }
        if(phase==91 && deliveryWorker.Position==podium){
            if(!h.CanRelease(podium,Rot4.East))DescribePad(podium,Rot4.East);
            Check(!h.LowerPod(podium,Rot4.East) && h.Pod==box && !box.Spawned && !h.CableBusy,
                "worker standing on second destination safely blocks a new order");
            var move=JobMaker.MakeJob(JobDefOf.Goto,origin);
            move.playerForced=true;
            deliveryWorker.jobs.StartJob(move,Verse.AI.JobCondition.InterruptForced);
            phase=92;
        }
        if(phase==92 && deliveryWorker.Position==origin)phase=93;
        if(phase==93){
            if(WaitForOpenPad(podium))return;
            if(!h.CanRelease(podium,Rot4.East))DescribePad(podium,Rot4.East);
            Check(h.LowerPod(podium,Rot4.East),"lower loaded container");
            phase=5;
        }
        if(phase==5 && !h.CableBusy){
            if(RetryAfterCrossing(podium))return;
            Write($"release check attached={h.Pod!=null} pod={box.Position} spawned={box.Spawned} rotation={box.Rotation} dest={podium} air={h.Position} status={h.Mode}");
            if(h.Pod!=null)foreach(var c in GenAdj.OccupiedRect(podium,Rot4.East,box.def.size))Write("Cell "+c+" "+string.Join(",",c.GetThingList(map).Select(t=>t.ToString())));
            Check(h.Pod==null && box.Spawned && box.Position==podium && box.Rotation==Rot4.East,"ground container in correct location");
            Check(box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==PackedSteel,"cargo still sealed on ground");
            Check(h.SuspendedMass==0 && Math.Abs(MassUtility.InventoryMass(h)-(FullFreight?ExpectedCabin:0))<.001f,"unhooking leaves all onboard cargo in place");
            int GroundCount()=>map.listerThings.ThingsOfDef(ThingDefOf.Steel).Sum(t=>t.stackCount);
            int before=GroundCount();
            Check(box.Hold.CancelLoad() && box.Hold.innerContainer.Count==0 &&
                GroundCount()==before+PackedSteel,"ground unload returns the exact cargo count");
            End("COMPLETE");
        }
    }
    partial void SetupCombat(ref bool handled);
    partial void RunCombat(int elapsed,ref bool handled);
}
