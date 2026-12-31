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
    Pawn patient;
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
        Check(!CargoButton(craft,"Leave map","Depart").Disabled,"can carry a load across the world");
        picker.OnTargetingFinished(route,arrival);
        Check(!craft.Spawned && craft.GetAerialVehicle()!=null,"loaded flight over a neighboring tile");
    }
    public override void LoadedGame()
    {
        if(!Safe)return;
        active=true;reloaded=true;Write("LOADED  "+run);
        if(run.StartsWith("guard") || run.StartsWith("scientist"))Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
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
        var name="LS-test-"+run;
        GameDataSaveLoader.SaveGame(name);
        Write("SAVED  "+name);
        LongEventHandler.ExecuteWhenFinished(()=>GameDataSaveLoader.LoadGame(name));
    }
    partial void SetupScenario(ref bool handled)
    {
        if(run.StartsWith("scientist")){SetupScientist();handled=true;return;}
        if(run.StartsWith("refitfire")){SetupSights();handled=true;return;}
        if(run.StartsWith("commission")){SetupCommission();handled=true;return;}
        if(run.StartsWith("machine")){SetupMachining();handled=true;return;}
        if(run.StartsWith("mechanic")){SetupMechanic();handled=true;return;}
        if(run.StartsWith("refits")){SetupRefits();handled=true;return;}
        if(run.StartsWith("catalog")){SetupCatalog();handled=true;return;}
        if(run.StartsWith("tech")){SetupLegacyResearch();handled=true;return;}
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
            Check(box!=null && box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==63,"saved pod contents");
            Check(File.ReadAllText(Path.Combine(folder,run+"-ids.txt"))==box.ThingID+" "+patient.ThingID,"saved pod and patient identity");
            Check(h.Airborne && rescue.Airborne && patient.Downed && !patient.Spawned,"saved passenger and flight state");
            Check(Claims.ClaimedBy(h.Position)==null && Claims.ClaimedBy(rescue.Position)==null,"no saved ground claims in flight");
            if(run.Contains("world")){
                FreightFlight(h);FreightFlight(rescue);
                phase=6;return;
            }
            Check(h.FlyTo(delivery),"move loaded aircraft");
            Check(rescue.Lower(patient,origin+new IntVec3(-10,0,4)),"lower occupant");
            phase=4;return;
        }
        Flat(origin,54,46);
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
        var t=ThingMaker.MakeThing(ThingDefOf.Steel);t.stackCount=63;
        TransporterUtility.InitiateLoading(new[]{box.Hold});
        Check(box.Hold.innerContainer.TryAdd(t),"load ground container");
        File.WriteAllText(Path.Combine(folder,run+"-ids.txt"),box.ThingID+" "+patient.ThingID);
        Check(h.Lift() && rescue.Lift(),"lift both");
        phase=1;
    }
    partial void RunScenario(int elapsed,ref bool handled)
    {
        if(run.StartsWith("scientist")){RunScientist();handled=true;return;}
        if(run.StartsWith("refitfire")){RunSights();handled=true;return;}
        if(run.StartsWith("commission")){RunCommission();handled=true;return;}
        if(run.StartsWith("machine")){RunMachining();handled=true;return;}
        if(run.StartsWith("mechanic")){RunMechanic();handled=true;return;}
        if(run.StartsWith("refits")){RunRefits();handled=true;return;}
        if(run.StartsWith("catalog")){RunCatalog();handled=true;return;}
        if(run.StartsWith("tech")){RunLegacyResearch();handled=true;return;}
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
            Check(h.LiftPod(box) && rescue.Hoist(patient),"begin hoist and hook");
            Check(!h.FlyTo(delivery) && !rescue.FlyTo(delivery),"interlock during the initial approach");
            phase=2;
        }
        if(phase==2 && !h.CableBusy && !rescue.CableBusy){
            Check(h.Pod==box && !box.Spawned && box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==63,"actual pod with unchanged inventory");
            Check(MassUtility.InventoryMass(h)>100,"payload counts toward aircraft mass");
            Check(rescue.GetHandler("rescue").thingOwner.Contains(patient) && !patient.Spawned,"downed colonist occupies litter");
            Check(!rescue.CanLower(patient,origin+new IntVec3(20,0,0)),"cannot lower outside winch range");
            Reload();return;
        }
        if(phase==6 && h.Spawned && rescue.Spawned){
            Check(h.HoverReady && rescue.HoverReady && h.Map==map && rescue.Map==map,"both loaded aircraft arrive hovering");
            Check(!h.OccupiedRect().Overlaps(rescue.OccupiedRect()),"two inbound helicopters have clear entry positions");
            Check(h.Pod==box && !box.Spawned && box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==63,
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
            Check(patient.Spawned && patient.Position==origin+new IntVec3(-10,0,4) && patient.Downed,"casualty delivered");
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
            phase=8;
        }
        if(phase==8 && h.HoverReady){
            Check(h.Pod==null && box.Spawned && box.Position==delivery && h.Position==delivery &&
                box.OccupiedRect().All(c=>c.GetEdifice(map)==box && c.GetThingList(map).Count(t=>t==box)==1) &&
                h.OccupiedRect().All(c=>c.GetThingList(map).Count(t=>t==h)==1),"separate airframe and pod registrations over the same site");
            Check(h.LiftPod(box),"hook the same pod from overhead");
            phase=9;
        }
        if(phase==9 && h.HoverReady){
            Check(h.Position==delivery && h.Pod==box && !box.Spawned &&
                box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==63,"rehook retained original pod, steel and hover");
            foreach(var c in GenAdj.OccupiedRect(podium,Rot4.East,box.def.size))
                foreach(var t in c.GetThingList(map).ToList())if(t.def.category==ThingCategory.Item)t.Destroy();
            if(!h.CanRelease(podium,Rot4.East))DescribePad(podium,Rot4.East);
            Check(h.LowerPod(podium,Rot4.East),"lower loaded container");
            phase=5;
        }
        if(phase==5 && !h.CableBusy){
            Write($"release check attached={h.Pod!=null} pod={box.Position} spawned={box.Spawned} rotation={box.Rotation} dest={podium} air={h.Position} status={h.Mode}");
            if(h.Pod!=null)foreach(var c in GenAdj.OccupiedRect(podium,Rot4.East,box.def.size))Write("Cell "+c+" "+string.Join(",",c.GetThingList(map).Select(t=>t.ToString())));
            Check(h.Pod==null && box.Spawned && box.Position==podium && box.Rotation==Rot4.East,"ground container in correct location");
            Check(box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==63,"cargo still sealed on ground");
            Check(MassUtility.InventoryMass(h)<1,"hook weight released");
            var item=box.Hold.innerContainer[0];
            Check(box.Hold.CancelLoad() && box.Hold.innerContainer.Count==0 && item.Spawned,"ground unload");
            End("COMPLETE");
        }
    }
    partial void SetupCombat(ref bool handled);
    partial void RunCombat(int elapsed,ref bool handled);
}
