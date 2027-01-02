using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using Verse;
using UnityEngine;
namespace SkyTest;

// Controlled, in-engine footage. Only the test colony has this component.
public sealed partial class Bench
{
    // macOS stops rendering a covered window. Keep this isolated test
    // camera drawing without bringing it in front of the player's game.
    private static bool FilmInBackground(ref bool __result){__result=true;return false;}
    void PrepareBackgroundCapture()
    {
        if(!Safe || !OperatingSystem.IsMacOS() ||
            Environment.GetEnvironmentVariable("LOW_SKIES_BACKGROUND_CAPTURE")!="1")return;
        var type=AccessTools.TypeByName("Waylith.Windowing.Backends.MacOS.MacOSWindow");
        var getter=type==null?null:AccessTools.PropertyGetter(type,"PresentsWhileOccludedCore");
        if(getter==null)return;
        new Harmony("lowskies.tests.camera").Patch(getter,prefix:new HarmonyMethod(typeof(Bench),nameof(FilmInBackground)));
        Write("CAMERA  keep recording in the covered quicktest window");
    }

    string Still(int frame)=>Path.Combine(folder,run,frame.ToString("D4")+".png");
    int frameCount,flightTick;
    void SetupFilm(ref bool handled)
    {
        if(!run.StartsWith("reel"))return;
        handled=true;
        Directory.CreateDirectory(Path.Combine(folder,run));
        Flat(origin,66,55);
        int delta=(12-GenLocalDate.HourOfDay(map)+24)%24;
        Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+delta*2500);
        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        start=last=Find.TickManager.TicksGame;
        Rand.PushState(17421);
        try{
            foreach(var c in CellRect.CenteredOn(origin,56,46)){
                foreach(var t in c.GetThingList(map).ToList())if(t is Filth)t.Destroy(DestroyMode.Vanish);
                int x=c.x-origin.x,z=c.z-origin.z;
                float shore=2.2f*Mathf.Sin(z*.51f)+.76f*Mathf.Sin(z*1.14f+2)+.18f*z;
                if(x>shore+8+1.6f*Mathf.Sin(z*.43f) && (Mathf.Abs(z)>4 || x>14))
                    map.terrainGrid.SetTerrain(c,TerrainDefOf.WaterDeep);
                else if(x>shore)map.terrainGrid.SetTerrain(c,TerrainDefOf.WaterShallow);
                else if(x>=shore-2.7f-.9f*Mathf.Sin(z*.85f))
                    map.terrainGrid.SetTerrain(c,TerrainDefOf.Sand);
                else if((Mathf.Abs(z)>4 || x< -13) && Rand.Value<.59f){
                    float kind=Rand.Value;
                    string name=kind<.18f && (Mathf.Abs(z)>6 || x< -14)?
                        (kind<.1f?"TreePine":"TreeOak"):kind<.32f?"Bush":kind<.54f?"TallGrass":"Grass";
                    var plant=(Plant)ThingMaker.MakeThing(ThingDef.Named("Plant_"+name));
                    GenSpawn.Spawn(plant,c,map);plant.Growth=Rand.Range(.58f,1f);
                }
            }
        }finally{Rand.PopState();}
        h=Make("Gannet",Relative(-9,0),Rot4.East);
        Crew(h,"pilot");Crew(h,"gunner",true);
        Paint(h,"Default",new Color(.97f,.61f,.15f),Color.white,Color.gray);
        CameraAt(Relative(0,2),10.2f);
        phase=1;
    }
    void RunFilm(int elapsed,ref bool handled)
    {
        if(!run.StartsWith("reel"))return;
        handled=true;
        Find.ScreenshotModeHandler.Active=true;
        if(elapsed<120)return;
        var clock=Find.TickManager;
        clock.CurTimeSpeed=TimeSpeed.Paused;
        if(++frames<14)return;
        if(phase==2){
            if(File.Exists(Still(frameCount-1)) && frames>50)End("COMPLETE");
            return;
        }
        // Throttle the asynchronous background PNG encoder on slow systems.
        if(frameCount>=7 && !File.Exists(Still(frameCount-7)))return;
        int stride=run.Contains("full")?1:run.Contains("half")?2:10;
        if(frameCount>0){
            for(int i=0;i<stride;i++){
                flightTick++;
                if(flightTick==31)Check(h.Lift(),"liftoff on soil");
                if(flightTick==212)Check(h.FlyTo(Relative(9,0)),"cross the coast");
                if(flightTick==542)Check(h.HoverReady && h.LandAt(h.Position,Rot4.East),"descend to shallow water");
                clock.DoSingleTick();
            }
        }
        if(frameCount%50==0)Write("FRAME "+frameCount+" t="+flightTick+" "+h.Mode+" "+h.Position);
        ScreenCapture.CaptureScreenshot(Still(frameCount++));
        if(flightTick>=734){
            Check(!h.Airborne && h.Position.GetTerrain(map).IsWater,"water landing confirmed");
            Check(!Cloud().Any(),"spray dissipates");
            phase=2;frames=0;
        }
    }
}
