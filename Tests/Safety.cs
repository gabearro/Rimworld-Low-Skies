using System;
using System.IO;
using System.Linq;
using LowSkies;
using RimWorld;
using Verse;
using Vehicles;
namespace SkyTest;

public sealed partial class Bench
{
    IntVec3 Receive=>Relative(6,5);
    IntVec3 WinchSite=>Relative(-18,1);
    IntVec3 RescueSite=>Relative(-10,6);
    IntVec3 HookSite=>Relative(6,0);
    IntVec3 Cruise=>Relative(15,-9);
    string Record=>Path.Combine(folder,run+"-riders.txt");
    partial void SetupFallback(ref bool handled)
    {
        if(!run.StartsWith("safety")){SetupBoard(ref handled);return;}
        handled=true;
        if(reloaded){
            var aircraft=map.listerThings.AllThings.OfType<Helicopter>().ToList();
            rescue=aircraft.Single(a=>a.Spec.rescueRadius==9);
            h=aircraft.Single(a=>a.Spec.freightHook);
            flanker=aircraft.Single(a=>a.def.defName=="LS_Kestrel");
            box=(FreightPod)HookSite.GetEdifice(map);
            patient=WinchSite.GetFirstPawn(map);
            Check(patient!=null && File.ReadAllText(Record)==patient.ThingID+" "+box.ThingID,"exact cable subjects survive mid-lift save");
            Check(h.Operation==LiftJob.Hook && rescue.Operation==LiftJob.Rescue && rescue.Progress>0 && h.Progress>0,"timed hook and winch resumed after save");
            Check(flanker.Position==Cruise && Cruise.GetThingList(map).Count(t=>t==flanker)==1 && Cruise.GetTerrain(map).IsWater,"saved hover over deep water retains a single grid entry");
            Check(flanker.FlyTo(Relative(12,-18)),"move again after deep-water reload");
            phase=4;return;
        }
        Flat(origin,54,46);
        foreach(var c in CellRect.CenteredOn(Cruise,13,11))map.terrainGrid.SetTerrain(c,TerrainDefOf.WaterDeep);
        h=Make("Trestle",origin);
        rescue=Make("Gannet",Relative(-10,0));
        flanker=Make("Kestrel",Relative(15,-18));
        Crew(h,"pilot");Crew(rescue,"pilot");Crew(flanker,"pilot");
        patient=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
        GenSpawn.Spawn(patient,WinchSite,map);
        HealthUtility.TryAnesthetize(patient);
        box=(FreightPod)ThingMaker.MakeThing(ThingDef.Named("LS_TrestleContainer"));
        box.SetFactionDirect(Faction.OfPlayer);GenSpawn.Spawn(box,HookSite,map);
        TransporterUtility.InitiateLoading(new[]{box.Hold});
        var metal=ThingMaker.MakeThing(ThingDefOf.Steel);metal.stackCount=53;box.Hold.innerContainer.TryAdd(metal);
        File.WriteAllText(Record,patient.ThingID+" "+box.ThingID);
        Check(h.Lift() && rescue.Lift() && flanker.Lift(),"three lift operations");
        phase=1;
    }
    partial void RunFallback(int elapsed,ref bool handled)
    {
        if(!run.StartsWith("safety")){RunBoard(elapsed,ref handled);return;}
        handled=true;
        if(phase==1 && h.HoverReady && rescue.HoverReady && flanker.HoverReady){
            Check(flanker.FlyTo(Cruise),"hover over impassable terrain");
            map.roofGrid.SetRoof(Relative(-15,1),RoofDefOf.RoofConstructed);
            Check(!rescue.Hoist(patient),"hoist cannot cross a roof");
            map.roofGrid.SetRoof(Relative(-15,1),null);
            var heavy=ThingMaker.MakeThing(ThingDefOf.Steel);heavy.stackCount=4000;
            box.Hold.innerContainer.TryAdd(heavy,false);
            Check(!h.LiftPod(box),"reject overweight pod");
            foreach(var t in box.Hold.innerContainer.ToList())if(t.stackCount!=53){box.Hold.innerContainer.Remove(t);t.Destroy();}
            Write($"POD STATE  {box} count={box.Hold.innerContainer.Count} mass={box.LoadedMass} over={box.Hold.OverMassCapacity} ready={h.CanHook(box)} cell={box.Position} loading={box.Hold.AnythingLeftToLoad} stock={box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)}");
            GizmoTarget(rescue,"Hoist pawn",patient);
            GizmoTarget(h,"Hook pod",box);
            Check(CargoButton(h,"Leave map","Depart").Disabled && CargoButton(rescue,"Leave map","Depart").Disabled,
                  "cannot leave during a cargo or rescue lift");
            Button(h,"Stop lift");Button(rescue,"Stop lift");
            Check(box.Spawned && patient.Spawned && !h.CableBusy && !rescue.CableBusy && h.Pod==null,"cancel both without teleporting the load");
            phase=2;
        }
        if(phase==2 && flanker.HoverReady){
            Check(h.LiftPod(box) && rescue.Hoist(patient),"retry both cables");phase=3;
        }
        if(phase==3 && rescue.Progress>.25f){Reload();return;}
        if(phase==4 && !rescue.CableBusy && !h.CableBusy){
            Check(h.Pod==box && rescue.GetHandler("rescue").thingOwner.Contains(patient),"both cables finished on reload");
            Check(!Cruise.GetThingList(map).Contains(flanker),"no stale deep-water entry");
            Check(h.LowerPod(Relative(5,0),Rot4.North) && rescue.Lower(patient,RescueSite),"start delivery");
            dummy=Wall(5,0);
            pier=Wall(-10,6);
            phase=5;
        }
        if(phase==5 && !rescue.CableBusy && !h.CableBusy && LossTick(h)){
            Check(h.Pod==box && !box.Spawned && !patient.Spawned && rescue.AllPawnsAboard.Contains(patient),"blocked destinations retain freight and patient");
            Check(dummy.Spawned && pier.Spawned,"neither obstruction wiped");
            Check(rescue.Lower(patient,Relative(-15,-4)),"second delivery order");
            h.Kill(null,DestroyMode.KillFinalize,false);
            Check(h.Mode==FlightMode.Crashing && h.Pod==box,"fatally hit Trestle carries its pod down to the impact");
            phase=7;
        }
        if(phase==7 && h.Destroyed){
            Check(box.Spawned && box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==53,"lost Trestle returns sealed container intact");
            phase=6;
        }
        if(phase==6 && !rescue.CableBusy){
            Check(patient.Spawned && patient.Downed && !patient.Dead && !rescue.AllPawnsAboard.Contains(patient),"successful rescue after obstruction");
            End("COMPLETE");
        }
    }
}
