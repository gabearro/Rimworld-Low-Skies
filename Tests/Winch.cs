using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    bool Crate=>run.Contains("crate");
    bool Litter=>run.Contains("litter");
    bool RigSave=>run.Contains("save");
    bool RigStop=>run.Contains("stop");
    bool RigBlocked=>run.Contains("block");
    Rot4 RigFacing=>run.Contains("west")?Rot4.West:run.Contains("north")?Rot4.North:
        run.Contains("south")?Rot4.South:Rot4.East;
    IntVec3 RigPickup=>Crate?Relative(4,-3):Relative(3,-2);
    IntVec3 RigDrop=>Crate?Relative(-4,run.Contains("wide")?-3:3):Relative(-4,-2);
    Rot4 RigLanding=>run.Contains("wide")?Rot4.West:Rot4.North;
    string RigRecord=>Path.Combine(folder,run+"-load.txt");
    string RigKey=>Crate?box.ThingID:patient.ThingID;
    int rigClock,rigTick;
    int resumedTick;
    float resumedLength,resumedAngle;
    bool resumedWithLoad;
    bool stopped,wasLoaded;
    Vector3 lastLoad;
    float peakSway,peakStep;
    readonly HashSet<string> rigCaptures=new();
    T RigGet<T>(string field)=>Traverse.Create(h).Field(field).GetValue<T>();
    float LineExtension=>Traverse.Create(h).Property("WireLength").GetValue<float>();
    bool OnWire=>Traverse.Create(h).Property("LoadOnWire").GetValue<bool>();
    object RigTravel=>RigGet<object>("trip");
    int Mark(string prop)=>Traverse.Create(RigTravel).Property(prop).GetValue<int>();
    Vector3 WirePoint(float f)=>Traverse.Create(h).Method(Crate?"CratePose":"HoistPose",h.DrawPos,f).GetValue<Vector3>();
    void RigCamera()
    {
        Find.Selector.ClearSelection();
        CameraAt(Relative(SlingForward?5:0,1),Crate?10.3f:Litter?9.3f:8.6f);
    }
    void SetupRig()
    {
        origin=new IntVec3(64,0,62);
        if(RecordRaid)Directory.CreateDirectory(Path.Combine(folder,run));
        if(reloaded){
            h=map.listerThings.AllThings.OfType<Helicopter>().Single();
            Check(h.CableBusy && h.Mode==FlightMode.Hover,"active lift retained");
            if(Crate)box=h.Pod;else patient=RigGet<Pawn>("rider");
            var expected=File.ReadAllText(RigRecord).Split(' ');
            Check(RigKey==expected[0],"same load after reload");
            Write($"RESUME  saved={expected[3]} loaded={resumedTick} first update={RigGet<int>("lineTicks")} length={resumedLength:F6} angle={resumedAngle:F6}");
            Check(resumedTick==int.Parse(expected[3]),"same point in the lift at load");
            Check(resumedWithLoad && Math.Abs(resumedLength-float.Parse(expected[1]))<.00001f,"same cable length after reload");
            Check(Math.Abs(resumedAngle-float.Parse(expected[2]))<.00001f,"same swing after reload");
            phase=h.Operation==LiftJob.Rescue || h.Operation==LiftJob.Hook?2:4;
            rigCaptures.Add(phase+"-half");RigCamera();return;
        }
        Flat(origin,57,51);
        int delta=(12-GenLocalDate.HourOfDay(map)+24)%24;
        Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+delta*2500);
        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        map.weatherManager.curWeatherAge=4100;
        start=last=Find.TickManager.TicksGame;
        Rand.PushState(Crate?3749:Litter?9665:3297);
        try{
            foreach(var c in CellRect.CenteredOn(origin,36,26)){
                foreach(var t in c.GetThingList(map).ToList())if(t is Filth)t.Destroy(DestroyMode.Vanish);
                int x=c.x-origin.x,z=c.z-origin.z;
                if(Crate && (Mathf.Abs(x-4)<3 && Mathf.Abs(z+3)<3 || Mathf.Abs(x+4)<3 && Mathf.Abs(c.z-RigDrop.z)<3)){
                    map.terrainGrid.SetTerrain(c,TerrainDefOf.Concrete);
                    continue;
                }
                if(Mathf.Abs(x)<8 && Mathf.Abs(z)<6 || Rand.Value>.52f)continue;
                bool tall=Mathf.Abs(x)>10 || Mathf.Abs(z)>8;
                string type=tall && Rand.Value<.21f?"TreePine":Rand.Value<.2f?"Bush":Rand.Value<.51f?"TallGrass":"Grass";
                var plant=(Plant)ThingMaker.MakeThing(ThingDef.Named("Plant_"+type));
                GenSpawn.Spawn(plant,c,map);plant.Growth=Rand.Range(.49f,1f);
            }
            h=Make(Crate?"Trestle":Litter?"Gannet":"Lantern",origin,Crate?Rot4.East:RigFacing);
            Crew(h,"pilot");
            Paint(h,"Default",Crate?new Color(.72f,.80f,.81f):Litter?new Color(.94f,.57f,.14f):new Color(.85f,.28f,.18f),Color.white,Color.gray);
            if(!Crate){
                patient=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
                GenSpawn.Spawn(patient,RigPickup,map,Rot4.South);
                if(Litter)HealthUtility.TryAnesthetize(patient);
                else{
                    var wait=JobMaker.MakeJob(JobDefOf.Wait,420);
                    wait.overrideFacing=Rot4.South;
                    patient.jobs.StartJob(wait,JobCondition.InterruptForced);
                }
                Check(patient.Downed==Litter,"correct rescue pose");
            }else{
                box=(FreightPod)ThingMaker.MakeThing(ThingDef.Named("LS_TrestleContainer"));
                box.SetFactionDirect(Faction.OfPlayer);
                GenSpawn.Spawn(box,RigPickup,map,RigFacing);
                TransporterUtility.InitiateLoading(new[]{box.Hold});
                for(int i=0;i<20;i++){
                    var ingots=ThingMaker.MakeThing(ThingDefOf.Steel);ingots.stackCount=66;
                    if(!box.Hold.innerContainer.TryAdd(ingots,false))throw new Exception("steel loading failed");
                }
                Write("LADEN  "+box.LoadedMass);
            }
        }finally{Rand.PopState();}
        RigCamera();phase=1;
        Check(h.Lift(),"crew lifts off");
    }
    void RigSnapshot(string key)
    {
        if(!rigCaptures.Add(key))return;
        Write($"RIG  {key} at {frameCount} tick {RigGet<int>("lineTicks")} position={h.GroundCenter:F3} cable={LineExtension:F3} load={OnWire} yaw={h.Heading:F1}");
        if(!RecordRaid)Capture(key);
    }
    void TestWire()
    {
        float f=LineExtension;
        bool load=OnWire;
        int step=RigGet<int>("lineTicks");
        string key=phase+"-";
        if(Crate && phase==4 && !stopped && SlingValue<bool>("reverse") && rigCaptures.Add("obstruction")){
            Write($"INTERRUPTED  {step}");
            DescribePad(RigDrop,RigLanding);
        }
        if(phase==4 && step==Mark("Haul") && !load && rigCaptures.Add("touchdown")){
            Thing subject=Crate?box:patient;
            Check(subject.Spawned && subject.Position==RigDrop && RigDrop.GetThingList(map).Count(t=>t==subject)==1,
                "one map registration at the selected delivery cell");
        }
        if(step==Mark("FirstLine")-3)RigSnapshot(key+"rigged");
        if(step==Mark("Contact")-2)RigSnapshot(key+"contact");
        if(step==Mark("Contact")+4)RigSnapshot(key+"lock");
        if(step==Mark("Haul")+10)RigSnapshot(key+"lift");
        if(step==Mark("Top")-3)RigSnapshot(key+"top");
        if(step==Mark("Top")+15)RigSnapshot(key+"in");
        if(!load && f>.49f && f<.55f)RigSnapshot(key+"empty");
        if(!load || f<=0f){wasLoaded=false;return;}
        var p=WirePoint(f);
        if(wasLoaded){
            float d=(p-lastLoad).MagnitudeHorizontal();
            peakStep=Math.Max(peakStep,d);
            if(d>.15f)throw new Exception($"discontinuous travel {p} after {lastLoad}");
        }
        wasLoaded=true;lastLoad=p;
        float swing=Traverse.Create(h).Property("Swing").GetValue<float>();
        peakSway=Math.Max(peakSway,Math.Abs(swing));
        if(Crate){
            if(box==null || box.Spawned || h.Pod!=box || box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)!=1320)
                throw new Exception("pod not sealed on wire");
        }else if(patient.Spawned || !h.AllPawnsAboard.Contains(patient))throw new Exception("orphaned passenger");
        if(f>.18f && f<.22f)RigSnapshot(key+"high");
        if(f>.78f && f<.82f)RigSnapshot(key+"low");
        if(f<.49f || f>.51f || rigCaptures.Contains(key+"half"))return;
        RigSnapshot(key+"half");
        if(RigSave){
            File.WriteAllText(RigRecord,RigKey+" "+f+" "+swing+" "+step);
            Reload();return;
        }
        if(phase==4 && !stopped && (RigStop || RigBlocked)){
            stopped=true;
            if(RigStop)Button(h,"Stop lift");
            else map.roofGrid.SetRoof(RigDrop,RoofDefOf.RoofConstructed);
        }
    }
    void RunRig(int elapsed)
    {
        Find.ScreenshotModeHandler.Active=true;
        var clock=Find.TickManager;
        clock.CurTimeSpeed=TimeSpeed.Paused;
        if(++frames<8)return;
        if(RecordRaid && frameCount>=6 && !File.Exists(Still(frameCount-6)))return;
        if(phase==6){
            if(!RecordRaid || File.Exists(Still(frameCount-1)))End("COMPLETE");
            return;
        }
        bool show=phase>1;
        int stride=phase==1?3:RecordRaid && run.Contains("smooth")?1:2;
        for(int s=0;s<stride;s++){
            clock.DoSingleTick();
            rigTick++;
            if(phase==1 && h.HoverReady){
                RigCamera();phase=7;rigClock=rigTick;
            }
            if(phase==7 && rigTick-rigClock>=31){
                if(Crate)GizmoTarget(h,"Hook pod",box);
                else GizmoTarget(h,"Hoist pawn",patient);
                RigCamera();
                Check(h.CableBusy && !h.FlyTo(Relative(1,1)),"wait for the approach before assigning a route");
                phase=2;Write("START UP  "+frameCount);
            }
            if(phase is 2 or 4){
                if(h.CableBusy){
                    TestWire();
                    if(!active)return;
                }else{
                    Write($"END TRIP  {phase} frame {frameCount} maxStep={peakStep:F4} maxSway={peakSway:F4}");
                    Check(h.HoverReady && h.Position==origin && Mathf.Abs(Mathf.DeltaAngle(h.Heading,Crate?90:RigFacing.AsAngle))<.1f,"returned to original hover and heading");
                    Check(peakSway>0f && peakStep>.001f,"lift changed position with pendulum motion");
                    peakSway=peakStep=0f;
                    if(phase==2 || stopped && phase==4 && !rigCaptures.Contains("retried")){
                        Check(Crate?h.Pod==box && !box.Spawned:h.AllPawnsAboard.Contains(patient) && !patient.Spawned,"load aboard and absent from the ground");
                        if(phase==4){
                            rigCaptures.Add("retried");
                            if(RigBlocked)map.roofGrid.SetRoof(RigDrop,null);
                        }
                        phase=3;
                    }else{
                        Check(Crate?h.Pod==null && box.Spawned && box.Position==RigDrop && box.Rotation==RigLanding &&
                            box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==1320:
                            patient.Spawned && !h.AllPawnsAboard.Contains(patient) && patient.Downed==Litter,
                            "single delivery and preserved contents or health");
                        phase=5;
                    }
                    rigClock=rigTick;
                }
            }
            if(phase==3 && rigTick-rigClock>=43){
                if(Crate && !stopped && !RecordRaid)CheckPodOptions(false);
                Check(Crate?h.LowerPod(RigDrop,RigLanding):h.Lower(patient,RigDrop),"lower with a clear cell");
                Write("START DOWN  "+frameCount);phase=4;wasLoaded=false;
            }
            if(phase==5 && rigTick-rigClock>=32){
                Write("END RIG  "+frameCount);phase=6;break;
            }
        }
        if(RecordRaid && show)ScreenCapture.CaptureScreenshot(Still(frameCount++));
    }
}
