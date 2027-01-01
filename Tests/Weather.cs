using System;
using System.Collections.Generic;
using System.Linq;
using LowSkies;
using RimWorld;
using Verse;
using Vehicles;
using UnityEngine;
namespace SkyTest;

public sealed partial class Bench
{
    // Use real flecks on a running map. Take several independent snapshots once
    // old flecks have expired and the mass cache has had time to refresh.
    readonly List<float> sampledOpacity=new();
    float emptyOpacity,loadedOpacity;
    int sampleAt, initialFilth;
    int FilthCount()=>CellRect.CenteredOn(origin,23,23).Sum(c=>c.GetThingList(map).Count(t=>t is Filth));
    void ForceWeather(string id)
    {
        map.weatherManager.TransitionTo(DefDatabase<WeatherDef>.GetNamed(id));
        map.weatherManager.curWeatherAge=4100;
    }
    void SetupWeather(ref bool handled)
    {
        if(!run.StartsWith("weather")){SetupFilm(ref handled);return;}
        handled=true;
        Flat(origin,58,50);
        int delta=(12-GenLocalDate.HourOfDay(map)+24)%24;
        Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+delta*2500);
        ForceWeather("Clear");
        start=last=Find.TickManager.TicksGame;
        h=Make("Trestle",origin,Rot4.East);
        Crew(h,"pilot");
        box=(FreightPod)ThingMaker.MakeThing(ThingDef.Named("LS_TrestleContainer"));
        box.SetFactionDirect(Faction.OfPlayer);
        GenSpawn.Spawn(box,HookSite,map,Rot4.North);
        TransporterUtility.InitiateLoading(new[]{box.Hold});
        int units=(int)Math.Floor(1400f/ThingDefOf.Steel.BaseMass);
        while(units>0){
            var stack=ThingMaker.MakeThing(ThingDefOf.Steel);
            stack.stackCount=Math.Min(units,stack.def.stackLimit);
            units-=stack.stackCount;
            if(!box.Hold.innerContainer.TryAdd(stack,false))throw new Exception("Test pod packing failed");
        }
        Check(box.LoadedMass>1400 && box.LoadedMass<1510,"actual heavy payload, within lifting capacity");
        initialFilth=FilthCount();
        CameraAt(origin,10.8f);phase=1;
    }
    bool SampleOpacity(int elapsed,out float mean)
    {
        mean=0;
        if(elapsed<sampleAt)return false;
        sampleAt=elapsed+85;
        var samples=Cloud().Where(f=>f.baseData.def.defName=="LS_WashPuff").ToArray();
        if(samples.Length<8)throw new Exception("Insufficient dust samples");
        sampledOpacity.Add(samples.Average(f=>f.baseData.instanceColor.a));
        if(sampledOpacity.Count<4)return false;
        mean=sampledOpacity.Average();sampledOpacity.Clear();
        Write($"ROTOR  mass={MassUtility.InventoryMass(h)+h.SuspendedMass:0.0} kg rain={map.weatherManager.RainRate:0.00} opacity={mean:0.000} wind={map.windManager.WindSpeed:0.00}");
        return true;
    }
    void RunWeather(int elapsed,ref bool handled)
    {
        if(!run.StartsWith("weather")){RunFilm(elapsed,ref handled);return;}
        handled=true; Find.TickManager.CurTimeSpeed=TimeSpeed.Fast;
        Find.ScreenshotModeHandler.Active=true;
        if(phase==1 && elapsed>=90){
            Check(h.Lift(),"empty Trestle takes off");
            phase=2;sampleAt=elapsed+240;
        }
        if(phase==2 && h.HoverReady && SampleOpacity(elapsed,out float tare)){
            emptyOpacity=tare;
            Check(tare is >.10f and <.23f && map.weatherManager.RainRate<.01f,"faint dry soil plume at full height");
            Capture("empty");
            Check(h.LiftPod(box),"engage the load hook");
            phase=3;
        }
        if(phase==3 && h.HoverReady){
            Check(h.Pod==box && h.SuspendedMass>1400 && MassUtility.InventoryMass(h)<.001f,"attached pod increases rotor load without using cabin space");
            phase=4;sampleAt=elapsed+154;
        }
        if(phase==4 && SampleOpacity(elapsed,out float heavy)){
            loadedOpacity=heavy;
            Check(heavy>emptyOpacity*1.12f,"a loaded Trestle produces stronger dust at the same hover point");
            Capture("loaded");
            phase=5;moment=elapsed;
        }
        if(phase==5 && elapsed-moment>25){
            ForceWeather("Rain");
            sampleAt=elapsed+147;phase=6;
        }
        if(phase==6 && SampleOpacity(elapsed,out float wet)){
            Check(map.weatherManager.RainRate>.95f && wet<loadedOpacity*.4f,"rain suppresses dust from the same load");
            Capture("wet");
            Check(FilthCount()<=initialFilth,"rotor wash never leaves extra filth");
            phase=7;moment=elapsed;
        }
        if(phase==7 && elapsed-moment>26){
            ForceWeather("Clear");
            Check(h.LowerPod(Relative(-6,0),Rot4.North),"unhook cargo while weather changes");
            phase=8;
        }
        if(phase==8 && h.HoverReady){
            Check(h.Pod==null && box.Spawned && box.LoadedMass>1400,"pod remains sealed and intact");
            phase=9;sampleAt=elapsed+149;
        }
        if(phase==9 && SampleOpacity(elapsed,out float restored)){
            Check(Math.Abs(restored-emptyOpacity)<.05f,"dry wash returns to the original strength after unloading");
            Check(h.LandAt(origin,Rot4.East),"land after testing weather");
            phase=10;moment=elapsed;
        }
        if(phase==10 && elapsed-moment>215){
            Check(!h.Airborne && Cloud().Count==0,"no wash left at the pad");
            End("COMPLETE");
        }
    }
}
