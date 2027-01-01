using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using LowSkies;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    string DebrisRecord=>Path.Combine(folder,run+"-spill.txt");
    string[] cargoManifest;
    string untouched;
    bool DebrisPod=>run.Contains("pod");
    bool HoverLoss=>run.Contains("hover");
    bool Paving=>run.Contains("paved");
    bool Diagonal=>run.Contains("diagonal");
    bool Reverse=>run.Contains("west");
    bool RockStop=>run.Contains("ridge");
    int Along(IntVec3 c)=>Reverse?-c.x:Diagonal?Mathf.RoundToInt((c.x+c.z)*.707107f):c.x;
    int Across(IntVec3 c)=>Diagonal?Mathf.RoundToInt((c.z-c.x)*.707107f):c.z;
    IntVec3 MarkerSpot=>origin+new IntVec3(HoverLoss?-17:4,0,2);
    string[] Manifest()=>h.inventory.innerContainer.Select(t=>t.ThingID+" "+t.stackCount).OrderBy(s=>s).ToArray();
    void SetupDebris()
    {
        origin=map.Center;
        if(reloaded){
            var record=File.ReadAllLines(DebrisRecord);
            untouched=record[0];
            cargoManifest=record.Skip(2).ToArray();
            h=map.listerThings.AllThings.OfType<Helicopter>().SingleOrDefault();
            if(h==null){
                Check(map.GetComponent<SkidMarks>().Count==(HoverLoss?0:1),"skid marks survive a second load with no aircraft");
                phase=6;return;
            }
            Check(h.Mode==FlightMode.Crashing && h.InMotion,"resumed the fall on its original path");
            if(h.Height>0f){
                Check(h.Pod?.ThingID==record[1] && !h.Pod.Dented && !h.Pod.Spawned,"original pod in midair during reload");
                phase=3;return;
            }
            Check(Manifest().SequenceEqual(cargoManifest),"all original stacks aboard in the slide");
            if(DebrisPod){
                box=map.listerThings.AllThings.OfType<FreightPod>().Single();
                Check(h.Pod==null && box.ThingID==record[1] && box.Dented,"pod separated before the hull stopped");
            }
            phase=4;return;
        }
        var clock=Find.TickManager;
        clock.DebugSetTicksGame(clock.TicksGame+((12-GenLocalDate.HourOfDay(map)+24)%24)*2500);
        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        start=last=clock.TicksGame;
        Flat(origin,82,Diagonal?82:52);
        if(RockStop){
            var rock=Relative(2,0);
            GenSpawn.Spawn(ThingMaker.MakeThing(ThingDef.Named("Granite")),rock,map);
            map.roofGrid.SetRoof(rock,RoofDefOf.RoofRockThick);
        }
        HoldBystanders();
        if(Paving)foreach(var c in CellRect.CenteredOn(origin,59,13))
            map.terrainGrid.SetTerrain(c,TerrainDef.Named("Concrete"));
        var marker=ThingMaker.MakeThing(ThingDefOf.Silver);marker.stackCount=31;
        GenSpawn.Spawn(marker,MarkerSpot,map);untouched=marker.ThingID;
        h=Make(DebrisPod?"Trestle":"Kestrel",Relative(Reverse?18:-18,Diagonal?-18:0),Reverse?Rot4.West:Rot4.East);
        Paint(h,"Default",new Color(.43f,.50f,.35f),Color.gray,Color.gray);
        Crew(h,"pilot");Crew(h,"gunner");
        foreach(var pair in new[]{("Gun_BoltActionRifle",1),("Silver",52),("MedicineIndustrial",9),
            ("Cloth",12),("MealSurvivalPack",4),("Beer",3),("Gold",5)}){
            var t=ThingMaker.MakeThing(ThingDef.Named(pair.Item1));t.stackCount=pair.Item2;
            Check(h.inventory.innerContainer.TryAdd(t,false),"aboard "+t.ThingID);
            if(t.def.IsRangedWeapon)Check(h.Fit(0,t),"fit the rifle before the loss");
        }
        if(DebrisPod){
            box=(FreightPod)ThingMaker.MakeThing(ThingDef.Named("LS_TrestleContainer"));
            box.SetFactionDirect(Faction.OfPlayer);GenSpawn.Spawn(box,Relative(Reverse?13:-13,Diagonal?-18:0),map);
            TransporterUtility.InitiateLoading(new[]{box.Hold});
            var metal=ThingMaker.MakeThing(ThingDefOf.Steel);metal.stackCount=53;box.Hold.innerContainer.TryAdd(metal);
        }
        cargoManifest=Manifest();
        File.WriteAllLines(DebrisRecord,new[]{untouched,box?.ThingID??"none"}.Concat(cargoManifest));
        Check(h.Lift(),"loaded lift");
        phase=1;
    }
    void InspectDebris()
    {
        var site=map.listerThings.AllThings.Where(t=>t.Spawned && t.Position.DistanceTo(origin)<32f && Math.Abs(t.Position.z-origin.z)<(Diagonal?31:17)).ToArray();
        var wreck=site.OfType<Building>().Single(t=>t.def.defName.EndsWith("_Wreck"));
        var items=site.Where(t=>t.def.category==ThingCategory.Item && t.ThingID!=untouched).ToArray();
        Write("DEBRIS  "+wreck.Position+" "+string.Join(" | ",items.Select(t=>t.ThingID+" x"+t.stackCount+" "+t.Position)));
        Check(MarkerSpot.GetThingList(map).Any(t=>t.ThingID==untouched && t.stackCount==31),"silver already on the ground was not moved or merged");
        foreach(var id in cargoManifest)
            Check(items.Count(t=>t.ThingID+" "+t.stackCount==id)==1,"one intact cargo stack "+id);
        Check(items.Select(t=>t.Position).Distinct().Count()>=10 && items.All(t=>t.Position.GetEdifice(map)==null),
            "salvage and cargo occupy separate open cells");
        int wave=items.Max(t=>Along(t.Position))-items.Min(t=>Along(t.Position));
        int width=items.Max(t=>Across(t.Position))-items.Min(t=>Across(t.Position));
        Write($"SPREAD  {items.Length} stacks | {wave+1} by {width+1} cells | wreck {wreck.Position}");
        if(HoverLoss)Check(wave<=12 && width<=12,"compact scatter without a forward trail");
        else Check(wave>=(DebrisPod?11:14) && items.Count(t=>Along(t.Position)<Along(wreck.Position))>items.Length*.70f,
                   "an elongated debris trail behind the impact");
        Check(wreck.DeconstructibleBy(Faction.OfPlayer) && wreck.Position.Walkable(map),"scrap available from a passable wreck");
        if(DebrisPod){
            box=site.OfType<FreightPod>().Single();
            Check(box.ThingID==File.ReadAllLines(DebrisRecord)[1] && box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==53,
                "original sealed pod in its own space");
            Check(map.listerBuildingsRepairable.Contains(Faction.OfPlayer,box),"crash damage registered for repairs");
            Check(Find.LetterStack.LettersListForReading.Any(l=>l.lookTargets?.targets is {Count:2} list && list[1].Thing==box),
                "the crash letter also marks the original freight pod");
            float behind=Along(wreck.Position)-Along(box.Position);
            Write($"POD  cell={box.Position} separation={behind} hp={box.HitPoints} graphic={box.Graphic.path}");
            Check(box.Dented && box.HitPoints>0 && box.Graphic.path.Contains("DamagedPod") &&
                box.GetInspectString().Contains("Damaged pod"),"creased cargo shell is visible and inspectable");
            Check((HoverLoss?box.Position.DistanceTo(wreck.Position)>7f:behind>=11f) && !box.OccupiedRect().Contains(wreck.Position),
                "pod is behind the wreck, clear of the rotor and cab");
        }
        Check(map.GetComponent<SkidMarks>().Count==(HoverLoss?0:1),"one ground trace only for forward motion");
        CameraAt(wreck.Position+new IntVec3(HoverLoss?0:Reverse?6:-6,0,Diagonal?-5:1),Diagonal?14f:10.4f);
    }
    void RunDebris()
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        if(phase==7){
            Find.ScreenshotModeHandler.Active=true;
            if(++frames==25)Capture("trail");
            if(frames>=34){
                if(!run.Contains("recover")){
                    if(!HoverLoss){
                        clock.DebugSetTicksGame(clock.TicksGame+120001);
                        for(int i=0;i<251;i++)clock.DoSingleTick();
                        Check(map.GetComponent<SkidMarks>().Count==0,"skid marks expired after two days");
                    }
                    End("COMPLETE");return;
                }
                Find.ScreenshotModeHandler.Active=false;
                rescue=Make("Trestle",Relative(-18,15),Rot4.East);
                Crew(rescue,"pilot");
                Check(rescue.Lift(),"second Trestle sent for the pod");
                phase=8;
            }
            return;
        }
        if(phase==6){InspectDebris();phase=7;frames=0;return;}
        for(int i=0;i<6;i++){
            clock.DoSingleTick();
            if(phase==8 && rescue.HoverReady){
                Check(rescue.FlyTo(box.Position+IntVec3.South*4),"approach the detached pod");phase=9;
            }else if(phase==9 && rescue.HoverReady){
                Check(rescue.LiftPod(box),"recover the damaged crate with normal hooks");phase=10;
            }else if(phase==10 && !rescue.CableBusy && rescue.HoverReady){
                Check(rescue.Pod==box && box.Dented && !box.Spawned &&
                    box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==53,"damaged pod locked to rescue aircraft");
                Check(rescue.FlyTo(Relative(-17,15)),"return to a clearing");phase=11;
            }else if(phase==11 && rescue.HoverReady){
                Check(rescue.LowerPod(Relative(-13,15),Rot4.East),"set down the recovered pod");phase=12;
            }else if(phase==12 && !rescue.CableBusy){
                Check(box.Spawned && rescue.Pod==null && box.Dented && box.Graphic.path.Contains("DamagedPod"),
                    "damage remains visible after a second flight");
                if(run.Contains("repair")){
                    foreach(var c in box.OccupiedRect())map.areaManager.Home[c]=true;
                    for(int n=0;n<40;n++){
                        worker=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
                        if(!worker.WorkTypeIsDisabled(WorkTypeDefOf.Construction) && !worker.Downed && !worker.InMentalState)break;
                        worker.Destroy();worker=null;
                    }
                    Check(worker!=null,"created mechanic");
                    worker.skills.GetSkill(SkillDefOf.Construction).Level=19;
                    GenSpawn.Spawn(worker,box.Position+IntVec3.South*3,map);
                    worker.workSettings.EnableAndInitialize();
                    worker.workSettings.SetPriority(WorkTypeDefOf.Construction,1);
                    var work=new WorkGiver_Repair();
                    Check(work.HasJobOnThing(worker,box,true) && worker.jobs.TryTakeOrderedJob(work.JobOnThing(worker,box,true)),
                        "ordered the regular repair job");
                    phase=13;continue;
                }
                box.HitPoints=box.MaxHitPoints;
                Check(!box.Dented && !box.Graphic.path.Contains("DamagedPod") &&
                    box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==53,"repair restores the undamaged texture and preserves freight");
                End("COMPLETE");return;
            }else if(phase==13 && !box.Dented){
                Check(box.HitPoints*3>box.MaxHitPoints*2 && !box.Graphic.path.Contains("DamagedPod") &&
                    box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==53,
                    "actual pawn repair restored the undamaged texture without unloading");
                End("COMPLETE");return;
            }else if(phase==1 && h.HoverReady){
                if(DebrisPod && h.Pod==null){
                    if(!h.CableBusy)Check(h.LiftPod(box),"lift freight before losing airframe");
                    continue;
                }
                if(!HoverLoss)Check(h.FlyTo(Diagonal?h.Position+new IntVec3(43,0,43):Relative(Reverse?-29:29,0)),
                    "accelerate with cargo");
                phase=2;
            }else if(phase==2 && LossTick(h) && (HoverLoss || (Reverse?h.Position.x<=origin.x+6:h.Position.x>=origin.x-6))){
                // Send actual damage through the last VF structural component.
                var tail=h.statHandler.GetComponent("Tail");
                foreach(var part in h.statHandler.components)if(part!=tail)part.SetHealth(0f);
                h.statHandler.MarkAllDirty();
                BreakComponent(h,"Tail");
                Check(h.Mode==FlightMode.Crashing && h.LastEmergency==FlightFault.Airframe &&
                    !h.Destroyed,"fatal component damage starts an unpowered descent");
                phase=3;
            }else if(phase==3 && !h.Destroyed && DebrisPod && run.Contains("save") && !reloaded && h.Height is >.7f and <.85f){
                Check(!h.Pod.Dented && !h.Pod.Spawned,"container is still secured against loss until separation");
                Reload();return;
            }else if(phase==3 && !h.Destroyed && h.Height==0f && h.InMotion && run.Contains("save")){
                for(int t=0;t<10;t++)clock.DoSingleTick();
                Check(h.Mode==FlightMode.Crashing && h.InMotion && !h.Destroyed,"ground slide started before the cargo was released");
                Reload();return;
            }else if((phase==3 || phase==4) && h.Destroyed){
                if(RockStop)Check(h.LastImpact==ImpactSurface.Mountain &&
                    Relative(2,0).GetEdifice(map)?.def.defName=="Granite","short impact against intact rock");
                else if(Diagonal || Reverse)Check(h.LastImpact==ImpactSurface.Ground,"slide cleared the dropped container");
                phase=5;
                fallTicks=0;
            }else if(phase==5 && ++fallTicks>58){
                InspectDebris();
                if(run.Contains("save")){Reload();return;}
                phase=7;frames=0;return;
            }
        }
    }
}
