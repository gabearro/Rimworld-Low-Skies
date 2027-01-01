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
    int disabledPilotIndex=-1;
    static Bench observing;
    readonly int[] pilotCalls=new int[Total];
    readonly bool[] lostControl=new bool[Total],contradiction=new bool[Total];

    // A favorable roll still requires an able pilot through first contact.
    // Read the original pawn at each decision, before an impact injury or
    // disembarkation can change the evidence. Never alter the game result.
    static void ObserveControl(Helicopter __instance,bool __result)
    {
        var test=observing;
        if(test==null)return;
        int i=test.line.IndexOf(__instance);
        if(i<0)return;
        var pilot=test.testPilots[i];
        var seat=__instance.GetHandler("pilot");
        bool seated=seat.thingOwner.Contains(pilot);
        bool able=seated && !pilot.Dead && !pilot.Downed && !pilot.InMentalState && seat.CanOperateRole(pilot);
        test.pilotCalls[i]++;
        test.contradiction[i]|=able!=__result;
        if(able)return;
        test.lostControl[i]=true;
        test.Write($"PILOT  {i} {__instance.ThingID} check={test.pilotCalls[i]} seated={seated} "+
            $"dead={pilot.Dead} down={pilot.Downed} mental={pilot.InMentalState} able={able}");
    }
    int WaitAtHover=>run.Contains("fresh")?473:run.Contains("waveB")?73:run.Contains("waveC")?239:run.Contains("waveD")?601:0;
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
        observing=this;
        new Harmony("gabriel.skytest.cohort").Patch(AccessTools.Method(typeof(Helicopter),"PilotAtControls"),
            postfix:new HarmonyMethod(typeof(Bench),nameof(ObserveControl)));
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
            }else if(phase==3 && run.Contains("interrupt") && now==impactTime+9){
                // Separate control scenario. Do not select or change any
                // hits or pilots during the ordinary natural-roll trials.
                disabledPilotIndex=Enumerable.Range(0,Total).First(i=>Band(i)>0 && naturalRoll[i]<nominalChance[i] &&
                    !lostControl[i] && !testPilots[i].Downed && line[i].Height>.1f);
                HealthUtility.TryAnesthetize(testPilots[disabledPilotIndex]);
                Check(testPilots[disabledPilotIndex].Downed,"pilot incapacitated during a favorable approach");
            }else if(phase==3 && line.All(c=>c.Destroyed || !c.Airborne)){
                observing=null;
                if(run.Contains("interrupt"))Check(disabledPilotIndex>=0 && pilotCalls[disabledPilotIndex]==2 &&
                    lostControl[disabledPilotIndex] && line[disabledPilotIndex].Destroyed,"lost pilot recorded at first contact");
                int wrecks=0;
                for(int i=0;i<Total;i++){
                    int group=Band(i);
                    var c=line[i];
                    bool saved=!c.Destroyed;
                    if(saved)survivalCount[group]++;else wrecks++;
                    Write($"OBSERVED {i} {bandNames[group]} {c.ThingID} survived={saved} ground={c.LastImpact} pos={c.Position}");
                    Check(c.LastImpact==ImpactSurface.Ground && c.LastEmergency==(group==0?FlightFault.Engine:FlightFault.Airframe),"clear approach "+i);
                    bool rolled=naturalRoll[i]<nominalChance[i];
                    int expectedCalls=group==0?0:rolled?2:1;
                    Check(!contradiction[i] && (pilotCalls[i]==expectedCalls ||
                        (lostControl[i] && pilotCalls[i]==1)),"pilot state checked at decision "+i);
                    Check(saved==(group==0 || (rolled && !lostControl[i])),"observed result agrees with input "+i);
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
