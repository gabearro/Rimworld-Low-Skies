using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LowSkies;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace SkyTest;

// Controlled, in-engine demonstrations on a new disposable map. Engine
// failure on the same heading and speed, then losses with loose cargo and a loaded pod.
public sealed partial class Bench
{
    int scene,impactFrame,sceneStart;
    IntVec3 Stage(int n,int x=0,int z=0)=>map.Center+new IntVec3(x,0,-95+n*38+z);
    void SetupCrashFilm()
    {
        Directory.CreateDirectory(Path.Combine(folder,run));
        Flat(map.Center,88,232);
        HoldBystanders();
        int delta=(12-GenLocalDate.HourOfDay(map)+24)%24;
        Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+delta*2500);
        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        start=last=Find.TickManager.TicksGame;
        Rand.PushState(341);
        try{
            for(int n=0;n<6;n++){
                foreach(var c in CellRect.CenteredOn(Stage(n),65,34)){
                    foreach(var t in c.GetThingList(map).ToList())if(t is Filth)t.Destroy(DestroyMode.Vanish);
                    int x=c.x-map.Center.x,z=c.z-Stage(n).z;
                    float shore=9.6f+2.3f*Mathf.Sin(x*.22f+n)+1.4f*Mathf.Sin(x*.45f+n);
                    float ridge=1.1f+Mathf.Sin(z*.61f)+Mathf.Abs(z)*.4f+.5f*Mathf.Cos(z*2f);
                    if(n==1 && x>=5 && x<=16 && z>=-5 && z<=5){
                        map.terrainGrid.SetTerrain(c,TerrainDef.Named("Concrete"));
                        bool edge=x==5 || x==16 || Math.Abs(z)==5;
                        if(edge){
                            bool door=z==5 && x==10;
                            var bld=ThingMaker.MakeThing(door?ThingDefOf.Door:ThingDefOf.Wall,ThingDefOf.Steel);
                            bld.SetFactionDirect(Faction.OfPlayer);
                            GenSpawn.Spawn(bld,c,map);
                        }
                        continue;
                    }
                    if(n==2 && x>=ridge && x<14+3f*Mathf.Sin(z*.59f)){
                        // Exposed ore and rubble on the rock face make the ridge
                        // legible even as the pilot is still in the approach.
                        bool ore=x<ridge+2.5f && (z>=5 && z<=8 || z<-3 && z>=-6);
                        GenSpawn.Spawn(ThingMaker.MakeThing(ThingDef.Named(ore?"MineableSteel":"Granite")),c,map);
                        map.roofGrid.SetRoof(c,RoofDefOf.RoofRockThick);
                        continue;
                    }
                    if(n==2 && (x>=ridge-3f && x<ridge || x>13) && Math.Abs(z)>3){
                        map.terrainGrid.SetTerrain(c,TerrainDef.Named("Gravel"));
                        if((x+z*2)%4==0)GenSpawn.Spawn(ThingMaker.MakeThing(ThingDef.Named("ChunkGranite")),c,map);
                        continue;
                    }
                    if(z>shore && n!=2){
                        map.terrainGrid.SetTerrain(c,z>shore+3.1f?TerrainDefOf.WaterDeep:TerrainDefOf.WaterShallow);
                        continue;
                    }
                    if(n!=2 && z>shore-1.6f)map.terrainGrid.SetTerrain(c,TerrainDefOf.Sand);
                    else if(Math.Abs(z)>3 && Rand.Chance(.34f+.2f*Mathf.Sin((x-z)*.47f))){
                        string kind=(Math.Abs(z)>(n>=4?7:5) && Rand.Chance(.26f))?(Rand.Chance(.45f)?"TreePine":"TreeOak"):
                            Rand.Chance(.21f)?"Bush":Rand.Chance(.4f)?"TallGrass":"Grass";
                        var grass=(Plant)ThingMaker.MakeThing(ThingDef.Named("Plant_"+kind));
                        GenSpawn.Spawn(grass,c,map);grass.Growth=Rand.Range(.54f,1f);
                    }
                    else if(Math.Abs(z)<=3 && Rand.Chance(.056f)){
                        var blades=(Plant)ThingMaker.MakeThing(ThingDef.Named("Plant_Grass"));
                        GenSpawn.Spawn(blades,c,map);blades.Growth=.44f;
                    }
                }
            }
            foreach(var c in CellRect.CenteredOn(Stage(1,10),10,9))map.roofGrid.SetRoof(c,RoofDefOf.RoofConstructed);
        }finally{Rand.PopState();}
        scene=0;phase=1;
    }
    void StartShot()
    {
        CameraAt(Stage(scene,0,2),scene>=4?11.8f:10.9f);
        h=Make(scene>=4?"Trestle":scene==3?"Kestrel":"Lantern",Stage(scene,-24),Rot4.East);
        Paint(h,"Default",scene==5?new Color(.30f,.58f,.59f):scene==4?new Color(.83f,.62f,.32f):scene==3?new Color(.47f,.54f,.39f):new Color(.88f,.49f,.17f),Color.white,Color.gray);
        Crew(h,"pilot");Crew(h,"gunner");
        if(scene>=3){
            foreach(var pair in new[]{("Gun_BoltActionRifle",1),("Silver",52),("MedicineIndustrial",9),
                ("Cloth",12),("MealSurvivalPack",4),("Beer",3),("Gold",5)}){
                var t=ThingMaker.MakeThing(ThingDef.Named(pair.Item1));t.stackCount=pair.Item2;
                Check(h.inventory.innerContainer.TryAdd(t,false) && (!t.def.IsRangedWeapon || h.Fit(0,t)),"stow "+t.ThingID);
            }
        }
        if(scene>=4){
            box=(FreightPod)ThingMaker.MakeThing(ThingDef.Named("LS_TrestleContainer"));
            box.SetFactionDirect(Faction.OfPlayer);GenSpawn.Spawn(box,Stage(scene,-19),map);
            TransporterUtility.InitiateLoading(new[]{box.Hold});
            var supplies=ThingMaker.MakeThing(ThingDefOf.Steel);supplies.stackCount=53;
            Check(box.Hold.innerContainer.TryAdd(supplies),"pack the pod");
        }
        Check(h.Lift(),"liftoff for shot "+scene);
        phase=2;frames=0;
    }
    void RunCrashFilm()
    {
        Find.ScreenshotModeHandler.Active=true;
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        if(phase==1){StartShot();return;}
        if(phase==2){
            for(int i=0;i<7;i++){
                clock.DoSingleTick();
                if(h.HoverReady && scene>=4 && h.Pod==null){
                    if(!h.CableBusy)Check(h.LiftPod(box),"take the pod");
                    continue;
                }
                if(h.HoverReady && !h.CableBusy)Check(h.FlyTo(Stage(scene,28)),"fly across the clearing");
                if(h.Position.x>=map.Center.x-14){phase=3;frames=0;impactFrame=-1;sceneStart=frameCount;break;}
            }
            return;
        }
        if(phase==5){
            if(File.Exists(Still(frameCount-1)) && ++frames>20)End("COMPLETE");
            return;
        }
        if(++frames<12 || frameCount>=6 && !File.Exists(Still(frameCount-6)))return;
        if(frameCount==sceneStart)Write($"TAKE  {scene} begins {frameCount}");
        if(frameCount>sceneStart){
            for(int i=0;i<(run.Contains("proof")?10:2);i++){
                if(phase==3 && h.Position.x>=map.Center.x-(scene==5?5:7) &&
                    (scene<3 || (scene==5?FrameRoll(h)<.46f:LossTick(h)))){
                    if(scene>=3){
                        var tail=h.statHandler.GetComponent("Tail");
                        foreach(var part in h.statHandler.components)if(part!=tail)part.SetHealth(0);
                        h.statHandler.MarkAllDirty();
                        BreakComponent(h,"Tail");
                    }else BreakComponent(h,"Power");
                    Write($"HIT  {scene} frame={frameCount} at {h.Position}");
                    phase=4;
                }
                clock.DoSingleTick();
            }
        }
        if(phase==4 && (!h.Airborne || h.Destroyed) && impactFrame<0){
            impactFrame=frameCount;
            Write($"STOP  {scene} frame={frameCount} surface={h.LastImpact} wreck={h.Destroyed} cell={h.Position}");
        }
        ScreenCapture.CaptureScreenshot(Still(frameCount++));
        if(impactFrame>=0 && frameCount-impactFrame>(run.Contains("proof")?10:52)){
            var surface=scene switch {1=>ImpactSurface.Structure,2=>ImpactSurface.Mountain,_=>ImpactSurface.Ground};
            Check(h.LastImpact==surface && h.Destroyed==(scene is >=2 and <=4),"recorded "+surface+" wreck="+h.Destroyed);
            if(scene==4)Check(box.Dented && box.Spawned && h.Position.x-box.Position.x>=11 &&
                box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==53,"pod visible aft of the wreck with freight inside");
            if(scene==5)Check(h.Pod==box && !box.Dented && !box.Spawned && h.statHandler.NeedsRepairs &&
                h.GetStatValue(VehicleStatDefOf.BodyIntegrity)<.06f && h.AllPawnsAboard.Count==0,
                "same impact saved the other Trestle and retained its pod");
            Write($"CUT  {scene} {frameCount}");
            frames=0;phase=++scene<6?1:5;
        }
    }
}
