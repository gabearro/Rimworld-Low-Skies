using System;
using System.IO;
using System.Linq;
using LowSkies;
using RimWorld;
using UnityEngine;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    bool PairOfPods=>run.Contains("twin");
    bool SweepRails=>run.Contains("sweep");
    int volleyNumber,orderTick,railEnd=-1;
    float previousYaw;
    int PodCount=>PairOfPods?2:1;
    IntVec3 RailTarget(int n)=>n switch{
        0=>Relative(17,2),1=>Relative(-18,3),2=>Relative(14,18),3=>Relative(-13,-12),
        4=>Relative(0,15),5=>Relative(15,-9),6=>Relative(0,-15),_=>Relative(-16,18)
    };
    void SetupRails()
    {
        Flat(origin,53,51);
        int delta=(12-GenLocalDate.HourOfDay(map)+24)%24;
        Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+delta*2500);
        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        map.weatherManager.curWeatherAge=4100;
        start=last=Find.TickManager.TicksGame;
        Rand.PushState(7441);
        try{
            if(!SweepRails){
                foreach(var c in CellRect.CenteredOn(origin,37,25)){
                    foreach(var t in c.GetThingList(map).ToList())if(t is Filth)t.Destroy(DestroyMode.Vanish);
                    int x=c.x-origin.x,z=c.z-origin.z;
                    if(x*x+z*z<18 || (x>0 && x<22 && Mathf.Abs(z-2)<4) || Rand.Value>.45f)continue;
                    string type=x*x+z*z>93 && Rand.Value<.16f?"TreePine":Rand.Value<.23f?"Bush":Rand.Value<.58f?"TallGrass":"Grass";
                    var plant=(Plant)ThingMaker.MakeThing(ThingDef.Named("Plant_"+type));
                    GenSpawn.Spawn(plant,c,map);plant.Growth=Rand.Range(.56f,1f);
                }
                for(int z=0;z<5;z++){
                    var cover=ThingMaker.MakeThing(ThingDefOf.Barricade,ThingDefOf.Steel);
                    GenSpawn.Spawn(cover,Relative(18,z),map);
                }
            }
            h=Make(run.Contains("shrike")?"Shrike":"Kestrel",origin,Rot4.West);
            if(run.Contains("integrated")){FinishTech("Coaxial");FinishTech("Ordnance");}
            Paint(h,run.Contains("paint")?"Tiger":"Default",new Color(.47f,.61f,.63f),new Color(.18f,.25f,.31f),new Color(.77f,.78f,.69f));
            for(int i=0;i<h.MountCount;i++){
                bool pod=PairOfPods || h.MountCount==1 || i==1;
                if(run.Contains("integrated"))InstallGun(h,i,pod?"Salvo":"Lance");
                else Check(h.Fit(i,Add(h,ThingDef.Named(pod?"LS_Salvo":"LS_Lance"))),"fit station "+i);
            }
            // Stage each pod separately. A short common reserve could all fit
            // in the first pod, leaving the other unable to join a volley.
            for(int i=0;i<h.MountCount;i++){
                if(h.GroupAt(i)!=FireGroup.Rockets)continue;
                int rounds=SweepRails?8:1;
                Supply(h,i,rounds);
                PrimeTestGun(h,i);
                var feed=Magazine(h,i);
                Check(feed.CanFire && feed.Left==(!CE || Ammo?rounds:feed.Capacity) && feed.Reserve<=0,
                    "independent pod load "+i);
            }
            Crew(h,"pilot");Crew(h,"gunner",true);
        }finally{Rand.PopState();}
        InstallProbes();
        CameraAt(Relative(SweepRails?0:6,3),10f);
        if(RecordRaid)Directory.CreateDirectory(Path.Combine(folder,run));
        phase=1;
    }
    void RunRails(int elapsed)
    {
        if(phase==1 && elapsed>=65){
            Check(h.Lift(),"armed liftoff");phase=2;
        }
        if(phase==2 && h.HoverReady){
            previousYaw=h.Heading;
            phase=3;
        }
        if(phase<3)return;
        var clock=Find.TickManager;
        clock.CurTimeSpeed=TimeSpeed.Paused;
        Find.ScreenshotModeHandler.Active=true;
        if(++frames<12)return;
        if(probeError!=null)throw new Exception(probeError);
        if(RecordRaid && frameCount>=7 && !File.Exists(Still(frameCount-7)))return;
        if(phase==5){
            if(RecordRaid && !File.Exists(Still(frameCount-1)))return;
            Check(samples.Count==volleyNumber*PodCount && samples.All(s=>s.tube && s.seen && s.flight && s.error<.001f),
                "all launches visible under the wing and aligned with the actual flight path");
            if(PairOfPods)Check(samples.Select(s=>s.tick).Distinct().Count()==samples.Count,"paired pods line up in sequence");
            Check(!h.Automatic(FireGroup.Rockets) && h.HoverReady && h.Position==origin,"pilot stayed on station throughout");
            for(int i=0;i<h.MountCount;i++){
                if(h.GroupAt(i)!=FireGroup.Rockets)continue;
                var feed=Magazine(h,i);
                Check(h.GunAt(i).Shots==volleyNumber && (!CE || Ammo?
                    feed.Left==0 && feed.Reserve==0:feed.Left+volleyNumber==feed.Capacity && feed.Reserve<0),
                    "one round per volley from pod "+i);
            }
            Write("END RAIL  frames="+frameCount);
            projection=null;End("COMPLETE");return;
        }
        if(phase==3 && (flightTick>=16 || volleyNumber>0)){
            var cell=RailTarget(volleyNumber);
            GizmoTarget(h,"Fire rocket",cell);Find.Selector.ClearSelection();
            orderTick=flightTick;
            Write($"ORDER  v={volleyNumber} f={frameCount} aircraft={h.Heading:F1} target={cell}");
            phase=4;
        }
        int n=samples.Count;
        clock.DoSingleTick();
        CheckDeparture();
        if(Mathf.Abs(Mathf.DeltaAngle(previousYaw,h.Heading))>2.86f)throw new Exception("aircraft snapped to the shot");
        previousYaw=h.Heading;
        if(samples.Count>n){
            Write($"RELEASE  f={frameCount} yaw={h.Heading:F3} pod={samples.Last().slot}");
            railEnd=flightTick;
        }
        if(railEnd>=0 && (!SweepRails || volleyNumber==0)){
            int age=flightTick-railEnd;
            if(age is 0 or 1 or 2 or 3 or 5 or 8 or 13 or 22 or 30)Capture("v"+volleyNumber+"-"+samples.Count+"-"+age);
        }
        if(RecordRaid)ScreenCapture.CaptureScreenshot(Still(frameCount));
        frameCount++;flightTick++;
        if(phase!=4)return;
        if(flightTick-orderTick>620)throw new Exception("failed to line up pod "+volleyNumber+" at "+h.Heading);
        if(samples.Count<(volleyNumber+1)*PodCount || flightTick-railEnd<63)return;
        volleyNumber++;
        phase=volleyNumber>=(SweepRails?8:1)?5:3;
    }
}
