using System;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using Verse;
using Verse.AI;

namespace SkyTest;

public sealed partial class Bench
{
    Helicopter otherWinch;
    Pawn spareTrooper;
    IntVec3 closedCell;
    void SetupTeamSafety()
    {
        otherWinch=Make("Gannet",Relative(8,-2),Rot4.North);
        Crew(otherWinch,"pilot");
        Check(otherWinch.Lift(),"second winch launches");
        spareTrooper=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
        GenSpawn.Spawn(spareTrooper,Relative(-3,3),map);
        spareTrooper.drafter.Drafted=true;
    }
    void RunTeamSafety()
    {
        var clock=Find.TickManager;
        for(int i=0;i<17;i++){
            clock.DoSingleTick();
            if(phase<90 || phase==130 || phase==131)TeamInvariant();
            if(phase==1 && h.HoverReady && otherWinch.HoverReady){
                Check(!h.Hoist(spareTrooper) && !h.ExtractSquad(new[]{spareTrooper}),"full Shrike has no pickup space");
                Check(!h.Lower(squadPilot,DropPoint) && h.Lower(troops[0],DropPoint),"individual lowering keeps pilot aboard");
                phase=11;
            }
            if(phase==11 && h.HoverReady){
                var p=troops[0];
                Check(p.Spawned && p.Drafted && p.Position==DropPoint,"single armed pawn deploys drafted");
                Check(!h.ExtractSquad(new[]{p,spareTrooper}) && !h.CableBusy,"overbooking rejected as a unit");
                Check(h.Hoist(p) && !otherWinch.Hoist(p),"one cable per pawn");
                phase=12;
            }
            if(phase==12 && h.Progress>.19f && !OnWire){
                h.AbortHoist();
                Check(troops[0].Spawned && troops[0].CurJobDef!=JobDefOf.Wait,"abort releases the waiting job");
                phase=13;
            }
            if(phase==13 && h.HoverReady){
                Check(h.Hoist(troops[0]),"single pickup can be retried");
                phase=130;
            }
            if(phase==130 && h.Progress>.19f && !OnWire){
                var order=JobMaker.MakeJob(JobDefOf.Goto,Relative(4,-4));
                Check(troops[0].jobs.TryTakeOrderedJob(order),"player move order accepted while harness approaches");
                phase=131;
            }
            if(phase==131 && h.HoverReady && !troops[0].pather.Moving && troops[0].CurJobDef!=JobDefOf.Goto){
                var moved=troops[0];
                Write($"OVERRIDE  {moved.ThingID} cell={moved.Position} expected={Relative(4,-4)} spawned={moved.Spawned} drafted={moved.Drafted} downed={moved.Downed} job={moved.CurJobDef} aboard={h.AllPawnsAboard.Contains(moved)}");
                Check(troops[0].Spawned && troops[0].Position==Relative(4,-4) &&
                    !h.AllPawnsAboard.Contains(troops[0]),"a move order during the approach beats the harness");
                Check(h.Hoist(troops[0]),"fresh pickup at the new position");
                phase=14;
            }
            if(phase==14 && h.HoverReady){
                Check(h.AllPawnsAboard.Contains(troops[0]),"individual extraction finished");
                Check(h.InsertSquad(troops,DropPoint),"begin interrupted team delivery");
                phase=15;
            }
            if(phase==15 && h.SquadCompleted==1 && h.Progress>.36f){
                closedCell=RigGet<IntVec3>("lineCell");
                map.roofGrid.SetRoof(closedCell,RoofDefOf.RoofConstructed);
                phase=16;
            }
            if(phase==16 && Traverse.Create(RigTravel).Field("reverse").GetValue<bool>())
                map.roofGrid.SetRoof(closedCell,null);
            if(phase==16 && h.CurrentRider==troops[2]){
                Check(h.SquadCompleted==1 && !troops[1].Spawned && h.AllPawnsAboard.Contains(troops[1]),
                    "obstructed rider stays aboard, next trip continues");
                map.roofGrid.SetRoof(closedCell,null);
                phase=17;
            }
            if(phase==17 && h.SquadCompleted==2 && h.Progress>.25f){
                h.StopSquad();
                Check(!h.SquadActive && h.CableBusy,"cancel clears future trips");
                phase=18;
            }
            if(phase==18 && h.HoverReady){
                Check(troops.Where(p=>p.Spawned).SequenceEqual(new[]{troops[0],troops[2]}),"completed insertions stand after cancellation");
                var first=troops[0];var next=troops[2];
                Check(otherWinch.CanHoist(next) && h.ExtractSquad(new[]{first,next}) &&
                    !otherWinch.Hoist(next) && !otherWinch.ExtractSquad(new[]{next}),"second ship cannot poach a queued pickup");
                var move=JobMaker.MakeJob(JobDefOf.Goto,Relative(2,-7));
                Check(next.jobs.TryTakeOrderedJob(move),"player moves a queued pickup away");
                phase=19;
            }
            if(phase==19 && h.HoverReady){
                Check(h.AllPawnsAboard.Contains(troops[0]) && troops[2].Spawned && !h.SquadActive &&
                    !h.CanHoist(troops[2]),"no chase after a pickup changes position");
                Check(h.Lower(troops[0],DropPoint),"deploy to set up a hold");
                phase=20;
            }
            if(phase==20 && h.HoverReady){
                var group=new[]{troops[0],spareTrooper};
                foreach(var candidate in group){
                    Write($"HOLD  {candidate.ThingID} cell={candidate.Position} inRange={candidate.Position.InHorDistOf(h.Position,h.RescueRadius)} spawned={candidate.Spawned} drafted={candidate.Drafted} downed={candidate.Downed} mental={candidate.InMentalState} job={candidate.CurJobDef} canHoist={h.CanHoist(candidate)}");
                }
                Check(h.ExtractSquad(group),"begin two-person pickup for the hold");
                Check(h.SquadActive && h.CurrentRider==troops[0] && h.SquadWaiting==1,"first rider with one queued for the hold");
                Check(h.CanHoldWinch && h.SetWinchHeld(true),"hold during extraction");
                phase=21;
            }
            if(phase==21 && h.WinchHeld && Traverse.Create(h).Property("LinePaused").GetValue<bool>()){
                Check(OnWire && !troops[0].Spawned && spareTrooper.Spawned && !h.LandAt(origin,Rot4.East),
                    "attached pickup can stay suspended, landing locked");
                h.StopSquad();
                Check(!h.WinchHeld && !h.SquadActive && h.CableBusy,"stop squad automatically reels in an attached rider");
                phase=22;
            }
            if(phase==22 && h.HoverReady){
                Check(spareTrooper.Spawned && h.AllPawnsAboard.Contains(troops[0]) &&
                    h.InsertSquad(new[]{troops[1],troops[3]},DropPoint),"untouched pending pickup and rider safe");
                phase=23;
            }
            if(phase==23 && h.Progress>.41f){
                Check(h.FlyTo(Relative(-5,0)) && !h.SquadActive,"divert cancels remainder of team delivery");
                phase=24;
            }
            if(phase==24 && h.HoverReady){
                Check(h.Position==Relative(-5,0) && !troops[1].Spawned && !troops[3].Spawned &&
                    h.InsertSquad(new[]{troops[1],troops[3]},Relative(-7,-3)),"new drop available at the new hover");
                phase=25;
            }
            if(phase==25 && h.SquadCompleted==1 && h.Progress>.40f){
                Check(troops[1].Spawned && !troops[3].Spawned,"one complete and one suspended before actual fuel loss");
                h.CompFueledTravel.ConsumeFuel(h.CompFueledTravel.Fuel);
                phase=90;
            }
            if(phase==90 && !h.Airborne){
                Check(h.LastEmergency==FlightFault.Fuel && !h.SquadActive && !h.CableBusy && h.Spawned,
                    "real fuel emergency clears the order and lands");
                Check(troops.All(p=>p.Spawned!=h.AllPawnsAboard.Contains(p)) &&
                    troops.Where(p=>p.Spawned).SequenceEqual(new[]{troops[1],troops[2]}) &&
                    h.AllPawnsAboard.Contains(squadPilot) && h.AllPawnsAboard.Contains(squadGunner),
                    "every handoff respected after the emergency");
                End("COMPLETE");return;
            }
        }
    }
}
