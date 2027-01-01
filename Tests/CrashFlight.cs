using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using LowSkies;
using RimWorld;
using Verse;
using Vehicles;
using UnityEngine;
namespace SkyTest;

public sealed partial class Bench
{
    Pawn[] testPilots;
    IntVec3 Lane(int index,int offset=0)=>map.Center+new IntVec3(offset-22,0,(index-4)*12);
    int fallTicks;
    const int Lanes=9;
    void SetupCrash()
    {
        if(run.StartsWith("crashcohort")){CohortSetup();return;}
        if(run.StartsWith("crashlift")){AirLiftSetup();return;}
        if(run.StartsWith("crashbands")){SetupPaired();return;}
        if(run.StartsWith("crashrecover")){SetupSaveFrame();return;}
        if(run.StartsWith("crashworld")){SetupRecovery();return;}
        if(run.StartsWith("crashtrack")){SetupTrack();return;}
        if(run.StartsWith("crashdebris")){SetupDebris();return;}
        if(run.StartsWith("crashfilm")){SetupCrashFilm();return;}
        if(reloaded){
            line=map.listerThings.AllThings.OfType<Helicopter>().OrderBy(c=>c.Position.z).ToList();
            Check(line.Count==Lanes && line.All(c=>c.Mode==FlightMode.Crashing && !c.CanSteer),"all descents restored with inputs locked");
            testPilots=line.Select(c=>c.AllPawnsAboard.Single()).ToArray();
            Check(File.ReadAllLines(Record).SequenceEqual(line.Select((c,i)=>c.ThingID+" "+testPilots[i].ThingID+" "+c.GroundCenter+" "+c.Height)),
                "airframes, pilots, altitude and exact track survived the save");
            h=line[0];phase=3;fallTicks=16;
            return;
        }
        Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+((12-GenLocalDate.HourOfDay(map)+24)%24)*2500);
        start=last=Find.TickManager.TicksGame;
        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        Flat(map.Center,76,116);
        HoldBystanders();
        line=new List<Helicopter>();
        testPilots=new Pawn[Lanes];
        for(int i=0;i<Lanes;i++){
            string model=i switch {3=>"Gannet",4=>"Trestle",5=>"Kestrel",7=>"Shrike",_=>"Lantern"};
            var craft=Make(model,Lane(i),Rot4.East);
            testPilots[i]=Crew(craft,"pilot");
            line.Add(craft);
            Check(craft.Lift(),"liftoff "+i);
        }
        h=line[0];
        GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall,ThingDefOf.Steel),Lane(1,24),map);
        GenSpawn.Spawn(ThingMaker.MakeThing(ThingDef.Named("Granite")),Lane(2,20),map);
        map.roofGrid.SetRoof(Lane(2,20),RoofDefOf.RoofRockThick);
        foreach(var c in CellRect.CenteredOn(Lane(3,22),22,9))map.terrainGrid.SetTerrain(c,TerrainDefOf.WaterShallow);
        foreach(var c in CellRect.CenteredOn(Lane(6,23),18,9))map.terrainGrid.SetTerrain(c,TerrainDefOf.Marsh);
        map.roofGrid.SetRoof(Lane(8,24),RoofDefOf.RoofConstructed);
        Check(line[3].Spec.amphibious,"Gannet has floats");
        phase=1;
    }
    void RunCrash()
    {
        if(run.StartsWith("crashcohort")){CohortRun();return;}
        if(run.StartsWith("crashlift")){AirLiftRun();return;}
        if(run.StartsWith("crashbands")){PairedRun();return;}
        if(run.StartsWith("crashrecover")){RunSaveFrame();return;}
        if(run.StartsWith("crashworld")){RunRecovery();return;}
        if(run.StartsWith("crashtrack")){RunTrack();return;}
        if(run.StartsWith("crashdebris")){RunDebris();return;}
        if(run.StartsWith("crashfilm")){RunCrashFilm();return;}
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        if(phase==4){
            if(++frames==22)Capture("ground");
            if(frames>=25)End("COMPLETE");
            return;
        }
        for(int i=0;i<5;i++){
            clock.DoSingleTick();
            if(phase==1 && line.All(c=>c.HoverReady)){
                for(int j=0;j<Lanes;j++)Check(line[j].FlyTo(Lane(j,51)),"cruise "+j);
                phase=2;
            }else if(phase==2 && h.Position.x>=Lane(0,10).x && LossTick(line[4])){
                for(int j=0;j<Lanes;j++){
                    var c=line[j];
                    if(j==4){
                        c.Kill(new DamageInfo(DamageDefOf.Blunt,200f),DestroyMode.KillFinalize,true);
                    }else if(j==7)c.CompFueledTravel.ConsumeFuel(c.CompFueledTravel.Fuel);
                    else c.statHandler.SetComponentHealthPercent(j==5?"Mast":"Power",0f);
                }
                phase=3;
            }else if(phase==3){
                fallTicks++;
                if(fallTicks==1){
                    Check(line.All(c=>c.Mode==FlightMode.Crashing && !c.CanSteer && !c.Hold() &&
                        !c.LandAt(Lane(0),Rot4.North) && !c.Orbit(map.Center)),"real failures block new orders and never park in the air");
                    Check(line[5].LastEmergency==FlightFault.Rotor && line[7].LastEmergency==FlightFault.Fuel,"specific causes recorded");
                }
                if(fallTicks==16 && run.Contains("save") && !reloaded){
                    File.WriteAllLines(Record,line.Select((c,j)=>c.ThingID+" "+testPilots[j].ThingID+" "+c.GroundCenter+" "+c.Height));
                    Reload();return;
                }
                if(fallTicks==35 && run.Contains("preview"))CameraAt(Lane(1,18)+IntVec3.North*6,14f);
                if(fallTicks==65 && run.Contains("preview"))Capture("fall");
                if(fallTicks==85)Check(line[5].Height==0f && h.Height>.25f && line[5].Mode==FlightMode.Crashing,
                    "rotor failure reaches ground before engine failure");
                if(line.All(c=>c.Destroyed || !c.Airborne)){
                    for(int j=0;j<Lanes;j++){
                        var c=line[j];var pilot=testPilots[j];
                        Write($"CONTACT  {j} {c.LastImpact} {c.Position} destroyed={c.Destroyed} pilot={pilot.ThingID} hp={pilot.health.summaryHealth.SummaryHealthPercent} spawned={pilot.Spawned} aboard={c.AllPawnsAboard.Contains(pilot)}");
                    }
                    Check(!h.Destroyed && h.LastImpact==ImpactSurface.Ground && h.Position.x>Lane(0,20).x &&
                        h.Position.z==Lane(0).z && h.Rotation==Rot4.East,"forward skid stopped in original lane");
                    Check(!testPilots[0].Dead && h.AllPawnsAboard.Contains(testPilots[0]) &&
                        h.statHandler.GetComponent("Tail").HealthPercent<1 && h.LiftProblem()!=null,"repairable forced landing and surviving pilot");
                    Check(line[1].LastImpact==ImpactSurface.Structure && Lane(1,24).GetEdifice(map) is {} wall &&
                        wall.HitPoints<wall.MaxHitPoints,"building takes a real hit without a placement wipe");
                    Check(line[2].LastImpact==ImpactSurface.Mountain && line[2].Destroyed &&
                        Lane(2,20).GetEdifice(map)?.def.defName=="Granite" && Lane(2,20).GetRoof(map)?.isThickRoof==true,
                        "mountain stops a fast aircraft and keeps its rock and roof");
                    Check(!line[3].Destroyed && line[3].LastImpact==ImpactSurface.Water && line[3].Position.GetTerrain(map).IsWater,"Gannet ditches on its floats");
                    Check(map.listerThings.AllThings.Count(t=>t.def.defName=="LS_Lantern_Wreck" && t.Position.DistanceTo(Lane(2,20))<7f)==1 &&
                        map.listerThings.AllThings.Count(t=>t.def.defName=="LS_Trestle_Wreck")==1,"one wreck per lost airframe and intact rock");
                    Check(line[4].Destroyed && testPilots[4].Spawned,"fatal airframe loss delayed until impact, pilot on ground");
                    Check(!line[5].Destroyed && line[5].LastImpact==ImpactSurface.Ground && line[5].Position.x>Lane(5,24).x,"the faster Kestrel skids after losing its rotor");
                    Check(line[6].LastImpact is ImpactSurface.Rough or ImpactSurface.Water,"soft terrain affects impact");
                    Check(!line[7].Destroyed && line[7].LastEmergency==FlightFault.Fuel,"local exhaustion with forward momentum");
                    Check(line[8].LastImpact==ImpactSurface.Structure && !Lane(8,24).Roofed(map),"thin roof breaks");
                    for(int j=0;j<Lanes;j++){
                        var c=line[j];var p=testPilots[j];
                        Check(p.Dead || (p.Spawned ^ c.AllPawnsAboard.Contains(p)),"accounted for pilot "+j);
                        if(!c.Destroyed)Check(Claims.ClaimedBy(c.Position)==c &&
                            c.Position.GetThingList(map).Count(t=>t==c)==1,"one vehicle claim "+j);
                    }
                    if(run.Contains("preview")){CameraAt(Lane(1,18)+IntVec3.North*6,14f);phase=4;frames=0;return;}
                    End("COMPLETE");return;
                }
            }
        }
    }
}
