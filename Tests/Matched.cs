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

// Lanes 0 and 1 compare Kestrels at hover and cruise. Lanes 2 and 3
// compare Lanterns at full and partial height. Wait for closely matched
// natural rolls to isolate these effects without editing any flight state.
// Other lanes cover water, a pilot going down, trees, a second damage
// callback from the same tick, an ordinary engine failure and a fast save.
public sealed partial class Bench
{
    readonly int[] eventAt = new int[10];
    readonly bool[] hitDone = new bool[10];
    readonly float[] targetLow = {.393f,.393f,.701f,.701f,.06f,.06f,.06f,.06f,.93f,.10f};
    readonly float[] targetHigh = {.406f,.406f,.714f,.714f,.13f,.13f,.13f,.13f,.99f,.14f};
    readonly bool[] keep = {true,false,false,true,true,false,false,true,true,true};
    readonly string[] craftName={"Kestrel","Kestrel","Lantern","Lantern","Gannet","Lantern","Shrike","Trestle","Trestle","Kestrel"};
    IntVec3 PairedPosition(int i,int dx=0)=>map.Center+new IntVec3(dx-17,0,14*i-63);
    void SetupPaired()
    {
        Flat(map.Center,94,152);
        HoldBystanders();
        line=new List<Helicopter>();testPilots=new Pawn[10];
        for(int i=0;i<10;i++){
            var craft=Make(craftName[i],PairedPosition(i),Rot4.East);
            line.Add(craft);
            testPilots[i]=Crew(craft,"pilot");
            Check(craft.Lift(),"liftoff "+i);
        }
        h=line[0];phase=1;
    }
    void PairedRun()
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        for(int k=0;k<8;k++){
            clock.DoSingleTick();
            int now=clock.TicksGame;
            if(phase==1 && line.All(c=>c.HoverReady)){
                foreach(var c in CellRect.CenteredOn(PairedPosition(4),14,11))
                    map.terrainGrid.SetTerrain(c,TerrainDefOf.WaterShallow);
                for(int i=0;i<10;i++){
                    int t=now+95;
                    for(;t<now+3000;t++){
                        float v=Rand.ValueSeeded(Gen.HashCombineInt(line[i].thingIDNumber,t));
                        if(v>=targetLow[i] && v<=targetHigh[i])break;
                    }
                    Check(t<now+3000,"real clock tick within comparison band "+i);
                    eventAt[i]=t;
                }
                phase=2;
            }else if(phase==2){
                for(int i=0;i<10;i++){
                    var c=line[i];int delta=eventAt[i]-now;
                    if(delta==90 && (i==1 || i==6 || i==9))
                        Check(c.FlyTo(PairedPosition(i,49)),"straight departure "+i);
                    if(delta==49 && i==3)
                        Check(c.LandAt(c.Position,Rot4.East),"descend to quarter height");
                    if(delta==0){
                        var t=Traverse.Create(c);
                        float speed=new Vector2(t.Field("vx").GetValue<float>(),t.Field("vz").GetValue<float>()).magnitude*60f;
                        float random=FrameRoll(c);
                        Write($"MATCH  {i} {c.def.defName} altitude={c.Height:0.000} speed={speed:0.00} roll={random:0.0000} pos={c.Position}");
                        Check(random>=targetLow[i] && random<=targetHigh[i],"matched random input "+i);
                        Check(i==3?c.Height is >.22f and <.30f:c.Height==1f,"test height "+i);
                        Check(Mathf.Abs(speed-((i==1 || i==6 || i==9)?c.Spec.mapSpeed:0f))<.01f,"test velocity "+i);
                        if(i==6){
                            var tree=ThingMaker.MakeThing(ThingDef.Named("Plant_TreeOak"));
                            // Place the oak where the faster glide reaches canopy height.
                            GenSpawn.Spawn(tree,c.Position+IntVec3.East*13,map);
                        }
                        if(i==8)BreakComponent(c,"Power");
                        else{
                            foreach(var part in c.statHandler.components)if(part.props.key!="Tail")part.SetHealth(0);
                            c.statHandler.MarkAllDirty();
                            BreakComponent(c,"Tail");
                            if(i==7)BreakComponent(c,"Tail");
                        }
                        hitDone[i]=true;
                    }
                    if(i==5 && delta==-20){
                        Check(c.Airborne && c.Mode==FlightMode.Crashing && !testPilots[i].Downed,"pilot still flying the damaged Lantern");
                        HealthUtility.TryAnesthetize(testPilots[i]);
                        Check(testPilots[i].Downed,"pilot down during descent");
                    }
                }
                if(hitDone.All(b=>b) && line.All(c=>c.Destroyed || !c.Airborne)){
                    for(int i=0;i<10;i++){
                        var c=line[i];
                        Write($"RESULT  {i} {c.def.defName} surface={c.LastImpact} wreck={c.Destroyed} pos={c.Position} pilot={testPilots[i].Spawned}/{testPilots[i].Dead}");
                        Check(!c.Destroyed==keep[i],"airframe outcome "+i);
                        Check(c.LastImpact==(i==6?ImpactSurface.Trees:i==4?ImpactSurface.Water:ImpactSurface.Ground),"touchdown contact "+i);
                        Check(testPilots[i].Spawned || testPilots[i].Dead || c.AllPawnsAboard.Contains(testPilots[i]),"pilot located "+i);
                        if(keep[i])Check(c.Spawned && Claims.ClaimedBy(c.Position)==c && c.statHandler.NeedsRepairs && c.LiftProblem()!=null,"actual repairable aircraft "+i);
                    }
                    Check(map.listerThings.AllThings.Count(t=>t.def.defName.EndsWith("_Wreck"))==4,"six surviving aircraft, four wrecks");
                    End("COMPLETE");return;
                }
            }
        }
    }
}
