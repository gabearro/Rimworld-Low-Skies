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

// Interrupt both directions at their two ownership boundaries. Adjacent
// Lanterns see opposite outcomes on the same terrain. Every patient must
// have one owner before the hit and one physical location afterward.
public sealed partial class Bench
{
    readonly Pawn[] passengersInDanger=new Pawn[8];
    readonly bool[] interrupted=new bool[8], aidReturning=new bool[8];
    readonly IntVec3[] lastGround=new IntVec3[8];
    IntVec3 AirLiftPad(int i)=>map.Center+new IntVec3(0,0,i*17-59);
    void AirLiftSetup()
    {
        Flat(map.Center,86,147);
        HoldBystanders();line=new List<Helicopter>();testPilots=new Pawn[8];
        for(int i=0;i<8;i++){
            var c=Make("Lantern",AirLiftPad(i),Rot4.North);
            line.Add(c);
            testPilots[i]=Crew(c,"pilot");
            var p=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            passengersInDanger[i]=p;
            GenSpawn.Spawn(p,AirLiftPad(i)+new IntVec3(4,0,-3),map);
            HealthUtility.TryAnesthetize(p);
            Check(p.Spawned && p.Downed && c.Lift(),"crew launched, patient down "+i);
        }
        h=line[0];phase=1;
    }
    void AirLiftRun()
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        for(int step=0;step<7;step++){
            clock.DoSingleTick();
            if(phase==1 && line.All(c=>c.HoverReady)){
                for(int i=0;i<8;i++)Check(line[i].Hoist(passengersInDanger[i]),"winch requested "+i);
                phase=2;
            }else if(phase==2){
                for(int i=0;i<8;i++){
                    if(interrupted[i])continue;
                    var c=line[i];var p=passengersInDanger[i];
                    int target=i/2;
                    if(c.HoverReady && target>=2 && !aidReturning[i]){
                        Check(!p.Spawned && c.AllPawnsAboard.Contains(p),"rescued for delivery "+i);
                        Check(c.Lower(p,AirLiftPad(i)+new IntVec3(-3,0,3)),"lowering original patient "+i);
                        aidReturning[i]=true;
                    }
                    if(!c.CableBusy)throw new Exception("unexpected end before hit "+i+" "+c.Mode);
                    if((target<2)!=(c.Operation==LiftJob.Rescue))continue;
                    var state=Traverse.Create(c);
                    float wire=state.Property("WireLength").GetValue<float>();
                    bool load=state.Property("LoadOnWire").GetValue<bool>();
                    bool expected=target is 1 or 2;
                    if(wire<.17f || wire>.86f || load!=expected)continue;
                    bool saved=i%2==0;
                    float roll=FrameRoll(c);
                    if(saved?roll>=.43f:roll<=.73f)continue;
                    Check(p.Spawned==!expected && c.AllPawnsAboard.Contains(p)==expected,"one owner at interruption "+i);
                    lastGround[i]=p.Spawned?p.Position:IntVec3.Invalid;
                    Write($"CABLE {i} {c.Operation} length={wire:0.00} onLine={load} pilotRoll={roll:0.000} patient={p.ThingID} position={lastGround[i]}");
                    foreach(var part in c.statHandler.components)if(part.props.key!="Tail")part.SetHealth(0);
                    c.statHandler.MarkAllDirty();
                    BreakComponent(c,"Tail");
                    Check(c.Mode==FlightMode.Crashing && !c.CableBusy && c.LastEmergency==FlightFault.Airframe,"real critical damage stopped the lift "+i);
                    interrupted[i]=true;
                }
                if(interrupted.All(b=>b) && line.All(c=>c.Destroyed || !c.Airborne)){
                    for(int i=0;i<8;i++){
                        var c=line[i];var p=passengersInDanger[i];bool saved=i%2==0;
                        Write($"LIFT RESULTS {i} kept={!c.Destroyed} alive={!p.Dead} spawned={p.Spawned} patient={p.ThingID} location={p.Position} impact={c.LastImpact} pos={c.Position}");
                        Check(c.Destroyed!=saved && c.LastImpact==ImpactSurface.Ground,"emergency result "+i);
                        Check(p.Spawned || p.Dead && p.Corpse is {Spawned:true},"injured passenger on map "+i);
                        Check(testPilots[i].Spawned || testPilots[i].Dead && testPilots[i].Corpse is {Spawned:true},"pilot on map "+i);
                        if(lastGround[i].IsValid)Check(!p.Dead && p.Position==lastGround[i],"unattached patient still at original cell "+i);
                        Check(!c.CableBusy && !line.Any(t=>!t.Destroyed && t.AllPawnsAboard.Contains(p)),"nobody left in a harness or seat "+i);
                        if(saved)Check(c.Spawned && !c.Airborne && c.statHandler.NeedsRepairs && Claims.ClaimedBy(c.Position)==c,"repairable after winch cancellation "+i);
                    }
                    Check(passengersInDanger.Select(p=>p.ThingID).Distinct().Count()==8 &&
                        map.listerThings.AllThings.Count(t=>t.def.defName.EndsWith("_Wreck"))==4 &&
                        map.listerThings.AllThings.OfType<Helicopter>().Count()==4,"all patients accounted for and four original aircraft remain");
                    End("COMPLETE");return;
                }
            }
        }
    }
}
