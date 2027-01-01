using System;
using System.Collections.Generic;
using System.Linq;
using LowSkies;
using RimWorld;
using Verse;
using Vehicles;

namespace SkyTest;

public sealed partial class Bench
{
    float[] tankSamples;
    int sampleStart;
    void BeginSample()
    {
        sampleStart=Find.TickManager.TicksGame;
        tankSamples=line.Select(c=>c.CompFueledTravel.Fuel).ToArray();
    }

    void CheckBurn(string stage,float factor)
    {
        int ticks=Find.TickManager.TicksGame-sampleStart;
        for(int i=0;i<line.Count;i++){
            var c=line[i];var tank=c.CompFueledTravel;
            float used=tankSamples[i]-tank.Fuel;
            float expected=tank.ConsumptionRatePerTickRaw*factor*ticks;
            Write($"BURN  {stage} {c.def.defName} {ticks} ticks | spent {used:F5} | expected {expected:F5} | per 3600 ticks {3600*used/ticks:F3}");
            Check(Math.Abs(used-expected)<=Math.Max(.0001f,expected*.05f),"one VF fuel charge at the "+stage+" rate for "+c.def.defName);
        }
    }

    void SetupConsumption()
    {
        Flat(origin,82,72);
        HoldBystanders();
        line=new List<Helicopter>();
        string[] names={"Lantern","Shrike","Gannet","Kestrel","Trestle"};
        for(int i=0;i<names.Length;i++){
            h=Make(names[i],Relative(12*i-24,0));
            Crew(h,"pilot");
            SelectCraft(h);
            line.Add(h);
            var launcher=h.CompVehicleLauncher;
            var tank=h.CompFueledTravel;
            Check(!h.Drafted && !tank.EmptyTank && !EngineSwitch(h).Disabled,"parked "+names[i]);
            Check((tank.FuelCondition & FuelConsumptionCondition.Flying)!=0 &&
                Math.Abs(launcher.FuelNeededToLaunchAtDist(100f)-100f*tank.ConsumptionRatePerTickRaw*
                    launcher.FuelConsumptionWorldMultiplier/(.001f*launcher.FlightSpeed))<.001f,"estimate matches VF world rate for "+names[i]);
        }
        BeginSample();phase=1;
    }

    void RunConsumption()
    {
        int elapsed=Find.TickManager.TicksGame-sampleStart;
        if(phase==1 && elapsed>=250){
            CheckBurn("parked",0);
            foreach(var c in line)SwitchEngine(c);
            phase=2;return;
        }
        if(phase==2 && line.All(c=>c.HoverReady)){
            BeginSample();phase=3;return;
        }
        if(phase==3 && elapsed>=1000){
            CheckBurn("hover",.5f);
            foreach(var c in line)Check(c.Orbit(c.Position,10),"begin powered flight "+c.def);
            BeginSample();phase=4;return;
        }
        if(phase==4 && elapsed>=1000){
            CheckBurn("orbit",1);
            // A ship on a ten-cell orbit can be directly over its
            // neighbour's pad. Return to distinct hovers before landing.
            for(int i=0;i<line.Count;i++)
                Check(line[i].FlyTo(Relative(12*i-24,-19)),"return to a separate pad "+line[i].def);
            phase=41;return;
        }
        if(phase==41 && line.All(c=>c.HoverReady)){
            foreach(var c in line)SwitchEngine(c);
            phase=5;return;
        }
        if(phase==5 && line.All(c=>!c.Airborne)){
            Check(line.All(c=>!c.Drafted),"all five engines off after landing");
            BeginSample();phase=6;return;
        }
        if(phase==6 && elapsed>=300){
            CheckBurn("landed",0);
            End("COMPLETE");
        }
    }

    // A real 100-cell order includes both acceleration and final braking.
    // Time the simulation directly, independently of display frame rate.
    int measureStart;
    UnityEngine.Vector3[] brakePoints;
    IntVec3[] paceCenters;
    float paceBenchmark;
    readonly int[] sprintArrivals=new int[5];
    readonly float[] sprintMaximum=new float[5];
    void SetupPace()
    {
        Flat(origin,70,20);
        Flat(Relative(0,100),70,20);
        HoldBystanders();
        line=new List<Helicopter>();
        string[] names={"Lantern","Shrike","Gannet","Kestrel","Trestle"};
        var human=ThingDefOf.Human.GetStatValueAbstract(StatDefOf.MoveSpeed);
        Write($"HUMAN {human}");
        var models=new[]{"VVE_Mule","VVE_Roadrunner","VVE_Lightning","VVE_Mosquito","VVE_Louie","VVE_Cherokee"};
        foreach(var model in models){
            var d=DefDatabase<VehicleDef>.GetNamedSilentFail(model);
            if(d==null)continue;
            var ground=d.GetStatValueAbstract(VehicleStatDefOf.MoveSpeed);
            float world=d.type==VehicleType.Air?d.GetStatValueAbstract(VehicleStatDefOf.FlightSpeed):0f;
            Write($"REFERENCE {d.defName} ground {ground} world {world}");
            if(d.type!=VehicleType.Air)paceBenchmark=Math.Max(ground,paceBenchmark);
        }
        for(int i=0;i<names.Length;i++){
            h=Make(names[i],Relative(12*i-24,0));
            Crew(h,"pilot");
            SelectCraft(h);
            line.Add(h);
        }
        foreach(var c in line)SwitchEngine(c);
        phase=1;
    }
    void RunPace()
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        for(int step=0;step<40;step++){
            if(phase==1 && line.All(c=>c.HoverReady)){
                measureStart=clock.TicksGame;
                for(int i=0;i<line.Count;i++)Check(line[i].FlyTo(Relative(12*i-24,100)),"start "+line[i].def);
                phase=2;
            }
            var prev=line.Select(c=>c.GroundCenter).ToArray();
            clock.DoSingleTick();
            if(phase==1)continue;
            int ticks=clock.TicksGame-measureStart;
            if(phase==2)for(int i=0;i<line.Count;i++){
                var c=line[i];if(sprintArrivals[i]>0)continue;
                sprintMaximum[i]=Math.Max(sprintMaximum[i],60f*(c.GroundCenter-prev[i]).magnitude);
                if(c.HoverReady && c.Position==Relative(12*i-24,100)){
                    Check(!c.Dead && c.Airborne,"hover on arrival "+c.def);
                    sprintArrivals[i]=ticks;
                    Write($"TIMED {c.def.defName} cells 100 ticks {ticks} seconds {ticks/60f:F3} max {sprintMaximum[i]:F3} cruise {c.LocalSpeed:F3} average {6000f/ticks:F3} world {c.CompVehicleLauncher.FlightSpeed:F2}");
                    Check(Math.Abs(sprintMaximum[i]-c.LocalSpeed)<.035f,"cruise matches measured speed "+c.def);
                }
            }
            if(phase==2 && sprintArrivals.All(t=>t>0)){
                Check(sprintArrivals.All(t=>6000f/t>paceBenchmark),"all five beat the reference road speed over 100 cells");
                for(int i=0;i<line.Count;i++)Check(line[i].FlyTo(Relative(12*i-24,0)),"return run "+i);
                measureStart=clock.TicksGame;phase=3;
            }else if(phase==3 && ticks>=60){
                brakePoints=line.Select(c=>c.GroundCenter).ToArray();
                foreach(var c in line)Check(c.Hold(),"stop from cruise "+c.def);
                measureStart=clock.TicksGame;phase=4;
            }else if(phase==4 && line.All(c=>c.HoverReady)){
                Check(ticks>1 && ticks<=20,"controlled braking within 20 ticks");
                for(int i=0;i<line.Count;i++){
                    var c=line[i];
                    float distance=(c.GroundCenter-brakePoints[i]).magnitude;
                    Write($"STOP {c.def.defName} ticks {ticks} drift {distance:F3}");
                    Check(distance>.1f && distance<4f,"less than four cells to stop "+i);
                    Check(c.FlyTo(Relative(12*i-24,0)),"resume flight "+i);
                }
                measureStart=clock.TicksGame;phase=5;
            }else if(phase==5 && ticks>=60){
                paceCenters=line.Select(c=>c.Position+IntVec3.East*9).ToArray();
                for(int i=0;i<line.Count;i++)Check(line[i].Orbit(paceCenters[i],9),"orbit from cruise "+i);
                measureStart=clock.TicksGame;phase=6;
            }else if(phase==6 && ticks>=360){
                for(int i=0;i<line.Count;i++){
                    var c=line[i];
                    float radius=(c.GroundCenter-paceCenters[i].ToVector3Shifted().Yto0()).magnitude;
                    float speed=60f*(c.GroundCenter-prev[i]).magnitude;
                    Write($"ORBIT {c.def.defName} speed {speed:F2} radius {radius:F2}");
                    Check(c.Mode==FlightMode.Orbit && Math.Abs(radius-9f)<1f &&
                        Math.Abs(speed-c.ManeuverSpeed)<.15f,"controlled firing orbit after cruise "+i);
                    Check(c.Hold(),"brake from orbit "+i);
                }
                phase=7;
            }else if(phase==7 && line.All(c=>c.HoverReady)){
                paceCenters=line.Select(c=>c.Position+IntVec3.East).ToArray();
                for(int i=0;i<line.Count;i++)Check(line[i].FlyTo(paceCenters[i]),"one cell correction "+i);
                phase=8;
            }else if(phase==8 && line.All(c=>c.HoverReady)){
                for(int i=0;i<line.Count;i++)Check(line[i].Position==paceCenters[i],"precise final hover "+i);
                End("COMPLETE");return;
            }
        }
    }
}
