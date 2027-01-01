using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;
namespace SkyTest;

// Choose the moment of failure in advance. Do not select or discard any
// rolls. Interleave four conditions across the map, then verify every
// original pawn, airframe, repair claim and wreck at ground contact.
public sealed partial class Bench
{
    const int GroupSize=12;
    const int Total=GroupSize*4;
    readonly float[] naturalRoll=new float[Total];
    readonly float[] nominalChance=new float[Total];
    readonly int[] survivalCount=new int[4];
    readonly string[] bandNames={"engine","fast","hover","low"};
    int startBurn,impactTime;
    int WaitAtHover=>run.Contains("waveB")?73:run.Contains("waveC")?239:run.Contains("waveD")?601:0;
    IntVec3 GridCell(int i)=>map.Center+new IntVec3(i%4*40-74,0,14*(i/4)-77);
    int Band(int i)=>(i+i/4)%4;
    void CohortSetup()
    {
        Flat(map.Center,182,179);
        HoldBystanders();
        line=new List<Helicopter>();testPilots=new Pawn[Total];
        for(int i=0;i<Total;i++){
            var c=Make("Kestrel",GridCell(i),Rot4.East);
            line.Add(c);
            testPilots[i]=Crew(c,"pilot");
            Check(c.Lift(),"crew launched "+i);
        }
        h=line[0];phase=1;
    }
    void CohortRun()
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        for(int n=0;n<3;n++){
            clock.DoSingleTick();
            int now=clock.TicksGame;
            if(phase==1 && now-start>=105+WaitAtHover && line.All(c=>c.HoverReady)){
                startBurn=now;impactTime=now+49;
                for(int i=0;i<Total;i++){
                    var c=line[i];
                    if(Band(i)<=1)Check(c.FlyTo(GridCell(i)+IntVec3.East*27),"depart "+i);
                    else if(Band(i)==3)Check(c.LandAt(c.Position,Rot4.East),"descend "+i);
                }
                phase=2;
            }else if(phase==2 && now==impactTime){
                Write($"COHORT simultaneous impact at {now}, launch orders at {startBurn}");
                for(int i=0;i<Total;i++){
                    var c=line[i];int group=Band(i);
                    var t=Traverse.Create(c);
                    float speed=new Vector2(t.Field("vx").GetValue<float>(),t.Field("vz").GetValue<float>()).magnitude*60;
                    float height=c.Height;
                    Check(group<=1?Mathf.Abs(speed-8.8f)<.015f:Mathf.Abs(speed)<.001f,"standard speed "+i);
                    Check(group==3?height is >.22f and <.30f:height==1f,"standard height "+i);
                    // The impact tick was fixed at departure. The random roll is read only after the tick is reached.
                    naturalRoll[i]=FrameRoll(c);
                    nominalChance[i]=group==0?1f:.95f-height*.33f-.45f*(speed/9)*(speed/9);
                    Write($"INPUT {i} {bandNames[group]} {c.ThingID} height={height:0.0000} speed={speed:0.000} chance={nominalChance[i]:0.0000} roll={naturalRoll[i]:0.0000}");
                    if(group==0)BreakComponent(c,"Power");
                    else{
                        foreach(var p in c.statHandler.components)if(p.props.key!="Tail")p.SetHealth(0);
                        c.statHandler.MarkAllDirty();
                        BreakComponent(c,"Tail");
                    }
                }
                phase=3;
            }else if(phase==3 && line.All(c=>c.Destroyed || !c.Airborne)){
                int wrecks=0;
                for(int i=0;i<Total;i++){
                    int group=Band(i);
                    var c=line[i];
                    bool saved=!c.Destroyed;
                    if(saved)survivalCount[group]++;else wrecks++;
                    Write($"OBSERVED {i} {bandNames[group]} {c.ThingID} survived={saved} ground={c.LastImpact} pos={c.Position}");
                    Check(c.LastImpact==ImpactSurface.Ground && c.LastEmergency==(group==0?FlightFault.Engine:FlightFault.Airframe),"clear approach "+i);
                    Check(saved==(group==0 || naturalRoll[i]<nominalChance[i]),"observed result agrees with input "+i);
                    Check(testPilots[i].Spawned || testPilots[i].Dead || c.AllPawnsAboard.Contains(testPilots[i]),"crew located "+i);
                    if(saved)Check(c.Spawned && Claims.ClaimedBy(c.Position)==c && c.statHandler.NeedsRepairs && c.LiftProblem()!=null,"actual repairable airframe "+i);
                }
                for(int i=0;i<4;i++)Write($"COHORT {bandNames[i]} recovered={survivalCount[i]} total={GroupSize}");
                Check(wrecks==map.listerThings.AllThings.Count(t=>t.def.defName.EndsWith("_Wreck")),"exactly one wreck per terminal impact");
                Check(Total-wrecks==map.listerThings.AllThings.OfType<Helicopter>().Count(),"all original repairable aircraft accounted for");
                End("COMPLETE");return;
            }
        }
    }
}
