using System;
using System.Collections.Generic;
using System.Linq;
using LowSkies;
using RimWorld;
using UnityEngine;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    // Same 100 cells to the near rim for all five. Both turn directions
    // and both limits of the radius picker are represented.
    static readonly string[] approachModels={"Lantern","Shrike","Gannet","Kestrel","Trestle"};
    static readonly int[] approachRadii={6,14,25,6,25};
    IntVec3 ApproachPad(int i)=>Relative(i*16-32,-35);
    IntVec3 ApproachCenter(int i)=>ApproachPad(i)+IntVec3.North*(100+approachRadii[i]);
    readonly float[] cruiseLow=Enumerable.Repeat(float.MaxValue,5).ToArray();
    readonly float[] cruiseHigh=new float[5],entrySpeed=new float[5],deepest=new float[5];
    readonly int[] arrived=new int[5];
    void SetupOrbitApproach()
    {
        if(reloaded){
            line=approachModels.Select(name=>map.listerThings.AllThings.OfType<Helicopter>()
                .Single(c=>c.def.defName=="LS_"+name)).ToList();
            for(int i=0;i<line.Count;i++){
                h=line[i];
                Check(h.Mode==FlightMode.Orbit && OrderDestination==ApproachCenter(i) && CircleSize==approachRadii[i]
                    && RightCircle==(i%2==0),"orbit order retained on reload "+h.def);
            }
            measureStart=Find.TickManager.TicksGame-90;
            phase=2;return;
        }
        Flat(ApproachPad(2),82,16);
        HoldBystanders();
        if(run.Contains("refit")){
            foreach(var project in projects.Take(5))FinishTech(project);
            FinishTech("FieldRefits");
        }
        line=new List<Helicopter>();
        for(int i=0;i<approachModels.Length;i++){
            h=Make(approachModels[i],ApproachPad(i));
            if(run.Contains("refit") && approachModels[i]=="Kestrel"){
                var nodes=h.CompUpgradeTree.Props.def.nodes;
                Install(h,nodes[0]);Install(h,nodes[2]);
                Check(h.LocalSpeed>25f,"upgraded Kestrel has its higher cruise speed");
            }
            Crew(h,"pilot");
            Check(h.Lift(),"take off "+h.def);
            line.Add(h);
        }
        phase=1;
    }

    void RunOrbitApproach()
    {
        var clock=Find.TickManager;
        clock.CurTimeSpeed=TimeSpeed.Paused;
        for(int step=0;step<40;step++){
            if(phase==1 && line.All(c=>c.HoverReady)){
                for(int i=0;i<line.Count;i++)
                    Check(line[i].Orbit(ApproachCenter(i),approachRadii[i],i%2==0),"order distant orbit "+line[i].def);
                measureStart=clock.TicksGame;phase=2;
            }
            var prev=line.Select(c=>c.GroundCenter).ToArray();
            clock.DoSingleTick();
            int ticks=clock.TicksGame-measureStart;
            if(phase==1)continue;
            if(phase==2 && !reloaded && ticks==90 && run.Contains("save")){Reload();return;}
            if(phase==2){
                for(int i=0;i<line.Count;i++){
                    var c=line[i];
                    var delta=c.GroundCenter-prev[i];
                    float speed=60f*delta.magnitude;
                    float gap=(c.GroundCenter-ApproachCenter(i).ToVector3Shifted().Yto0()).magnitude-approachRadii[i];
                    if(c.Mode!=FlightMode.Orbit || speed>c.LocalSpeed+.02f)throw new Exception("Lost orbit or exceeded cruise "+c.def);
                    if(gap>12f && gap<60f){
                        cruiseLow[i]=Math.Min(cruiseLow[i],speed);
                        cruiseHigh[i]=Math.Max(cruiseHigh[i],speed);
                    }
                    if(arrived[i]==0 && gap<1f){
                        entrySpeed[i]=speed;
                        arrived[i]=ticks;
                        Write($"APPROACH {c.def.defName} cruise {cruiseLow[i]:F3}..{cruiseHigh[i]:F3} entry {speed:F3} ticks {ticks}");
                    }
                    deepest[i]=Math.Min(deepest[i],gap);
                }
                if(arrived.All(t=>t>0) && ticks>=arrived.Max()+240){
                    for(int i=0;i<line.Count;i++){
                        var c=line[i];
                        var pos=c.GroundCenter-ApproachCenter(i).ToVector3Shifted().Yto0();
                        var delta=c.GroundCenter-prev[i];
                        float speed=60f*delta.magnitude;
                        Write($"CIRCLE {c.def.defName} speed {speed:F3} radius {pos.magnitude:F3} overshoot {-deepest[i]:F3}");
                        Check(Math.Abs(cruiseLow[i]-c.LocalSpeed)<.035f && Math.Abs(cruiseHigh[i]-c.LocalSpeed)<.035f,
                            "sustained cruise towards the rim "+c.def);
                        Check(entrySpeed[i]<=c.ManeuverSpeed+.15f && deepest[i]>-.5f,"slow before turning without cutting across the circle "+c.def);
                        Check(Math.Abs(speed-c.ManeuverSpeed)<.15f && Math.Abs(pos.magnitude-approachRadii[i])<.15f
                            && (pos.z*delta.x-pos.x*delta.z)*(i%2==0?1f:-1f)>0f,"stable speed, radius and direction "+c.def);
                        Check(c.Orbit(ApproachPad(i),14),"redirect to a new distant orbit "+c.def);
                    }
                    measureStart=clock.TicksGame;phase=3;
                }
            }else if(phase==3 && ticks>=70){
                for(int i=0;i<line.Count;i++){
                    var c=line[i];
                    Check(Math.Abs((c.GroundCenter-prev[i]).magnitude*60f-c.LocalSpeed)<.035f,
                        "regain cruise on redirect "+c.def);
                    SelectCraft(c);
                    SwitchEngine(c);
                }
                brakePoints=line.Select(c=>c.GroundCenter).ToArray();
                measureStart=clock.TicksGame;phase=4;
            }else if(phase==4 && line.All(c=>c.HoverReady)){
                for(int i=0;i<line.Count;i++)Check(line[i].Drafted && (line[i].GroundCenter-brakePoints[i]).magnitude<4f
                    && ticks<=20,"Stop brakes the approach to a hover "+line[i].def);
                paceCenters=line.Select(c=>c.Position).ToArray();
                for(int i=0;i<line.Count;i++)Check(line[i].Orbit(paceCenters[i],25),"expand from inside a large circle "+i);
                measureStart=clock.TicksGame;phase=5;
            }else if(phase==5 && ticks==35){
                for(int i=0;i<line.Count;i++)Check(Math.Abs((line[i].GroundCenter-prev[i]).magnitude*60f-line[i].LocalSpeed)<.035f,
                    "cruise outward to distant rim "+i);
            }else if(phase==5 && ticks>=360){
                for(int i=0;i<line.Count;i++)Check(Math.Abs((line[i].GroundCenter-paceCenters[i].ToVector3Shifted().Yto0()).magnitude-25f)<.15f
                    && Math.Abs((line[i].GroundCenter-prev[i]).magnitude*60f-line[i].ManeuverSpeed)<.15f,
                    "settle onto the selected radius from inside "+i);
                End("COMPLETE");return;
            }
        }
    }
}
