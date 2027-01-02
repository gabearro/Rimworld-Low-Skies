using System;
using System.Linq;
using LowSkies;
using RimWorld;
using UnityEngine;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    int ropeStart,ropeLast,landed,ropeInterval;
    Vector3 ropeStation;
    float ropeDrift;
    void TimeInsertion()
    {
        var clock=Find.TickManager;
        for(int i=0;i<25;i++){
            clock.DoSingleTick();
            TeamInvariant();
            if(phase==1 && h.HoverReady){
                Check(h.InsertSquad(troops,DropPoint),"begin timed squad insertion");
                ropeStart=clock.TicksGame;phase=3;continue;
            }
            if(phase!=3)continue;
            int ticks=clock.TicksGame-ropeStart;
            int count=troops.Count(p=>p.Spawned);
            if(landed>0 && landed<troops.Count)ropeDrift=Math.Max(ropeDrift,(h.GroundCenter-ropeStation).magnitude);
            if(count>landed){
                Check(count==landed+1 && troops[landed].Spawned && troops[landed].Drafted,"one drafted arrival in roster order "+count);
                if(landed==0){
                    ropeStation=h.GroundCenter;
                    if(run.Contains("blocked"))map.roofGrid.SetRoof(DropPoint,RoofDefOf.RoofConstructed);
                    if(run.Contains("divert"))
                        Check(h.FlyTo(Relative(-12,0)) && !h.SquadActive,"divert in the gap between two descents");
                }
                else ropeInterval=Math.Max(ropeInterval,ticks-ropeLast);
                landed=count;ropeLast=ticks;
                Write($"DROP {h.def.defName} rider {count} ticks {ticks} cell {troops[landed-1].Position}");
            }
            if(!h.HoverReady)continue;
            Write($"ROPE {h.def.defName} team {landed} last {ropeLast} ready {ticks} maxgap {ropeInterval} drift {ropeDrift:F3}");
            if(run.Contains("blocked") || run.Contains("divert")){
                Check(landed==1 && troops.Skip(1).All(p=>h.AllPawnsAboard.Contains(p)),"only the completed transfer stands");
                Check(!h.SquadActive && h.CombatReady && h.Position==(run.Contains("divert")?Relative(-12,0):origin),
                    "clear the line and honor the pilot's order");
                End("COMPLETE");return;
            }
            Check(landed==troops.Count && troops[0].Position==DropPoint && deployed.Values.Distinct().Count()==landed,
                "everyone on separate cells at the chosen drop");
            Check(h.Position==origin && h.CombatReady && !h.SquadActive && !h.CableBusy,"back on station after the last rider");
            Check(ropeDrift<.001f && ropeInterval<=60,"single steady hover with at most one second between arrivals");
            End("COMPLETE");return;
        }
    }
}
