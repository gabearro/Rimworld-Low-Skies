using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace SkyTest;

// Drive the actual gizmos, roster, targeting validator, pawn owners and saved
// cable. The same driver runs with standard shooting, CE and the full profile.
public sealed partial class Bench
{
    readonly List<Pawn> troops=new();
    readonly Dictionary<Pawn,IntVec3> deployed=new();
    string SquadRecord=>Path.Combine(folder,run+"-team.txt");
    IntVec3 DropPoint=>RecordRaid?Relative(2,-3):Relative(3,-2);
    int windowDelay;
    int squadFrames;
    Pawn squadPilot,squadGunner;
    bool sawTeamCable;
    Window RosterWindow=>Find.WindowStack.Windows.Single(x=>x.GetType().FullName=="LowSkies.SquadWindow");
    string TroopIDs()=>string.Join(" ",troops.Select(p=>p.ThingID+"."+p.equipment.Primary?.ThingID));
    void SaveTeam(int step)
    {
        File.WriteAllLines(SquadRecord,new[]{step.ToString(),TroopIDs(),h.ThingID,squadPilot.ThingID,squadGunner.ThingID,
            h.CurrentRider.ThingID,h.SquadWaiting.ToString(),h.SquadCompleted.ToString(),h.Progress.ToString("R",System.Globalization.CultureInfo.InvariantCulture)});
        Reload();
    }
    // Optional test-only witness for a ground job being replaced by other AI.
    static Bench recoveryTrace;
    static void TraceGroundJob(Verse.AI.Pawn_JobTracker __instance,Verse.AI.JobCondition condition)
    {
        if(recoveryTrace==null || __instance.curJob?.def!=JobDefOf.Wait)return;
        var pawn=recoveryTrace.troops.FirstOrDefault(x=>x.jobs==__instance);
        if(pawn==null || !pawn.Spawned || pawn!=recoveryTrace.h.CurrentRider)return;
        var job=pawn.CurJob;
        recoveryTrace.Write($"WAIT END  {Find.TickManager.TicksGame} {pawn.ThingID} {condition} wait={job.loadID} start={job.startTick} expiry={job.expiryInterval}\n"+Environment.StackTrace);
    }
    void ObserveGroundJobs()
    {
        if(!run.Contains("jobtrace"))return;
        if(recoveryTrace==null)new Harmony("gabriel.skytest.cabletrace").Patch(
            AccessTools.Method(typeof(Verse.AI.Pawn_JobTracker),"CleanupCurrentJob"),
            prefix:new HarmonyMethod(typeof(Bench),nameof(TraceGroundJob)));
        recoveryTrace=this;
    }
    string previousSquadSnapshot;
    void TraceRecovery(bool force=false)
    {
        if(!force && !run.Contains("trace"))return;
        var state=$"hover={h.HoverReady} combat={h.CombatReady} cell={h.Position} start={origin} current={h.CurrentRider?.ThingID} count={h.AllPawnsAboard.Count} left={h.SquadWaiting} done={h.SquadCompleted}";
        foreach(var p in troops){
            var seat=h.handlers.FirstOrDefault(b=>b.thingOwner.Contains(p));
            state+=seat!=null?$" [{p.ThingID} {seat.role.key}]":
                $" [{p.ThingID} {p.Position} drafted={p.Drafted} down={p.Downed} job={p.CurJobDef}-{p.CurJob?.loadID} hoist={h.CanHoist(p)} mental={p.InMentalState} carry={p.carryTracker?.CarriedThing}]";
        }
        if(!force && state==previousSquadSnapshot)return;
        previousSquadSnapshot=state;
        Write($"RECOVERY  {Find.TickManager.TicksGame} {state}");
    }
    void SetupSquad()
    {
        // Replay an already recorded team handoff in this test profile only.
        if(!reloaded && run.Contains("replay")){
            if(!File.Exists(SquadRecord))throw new InvalidOperationException("Missing team record");
            active=false;
            LongEventHandler.ExecuteWhenFinished(()=>GameDataSaveLoader.LoadGame("LS-test-"+run));
            return;
        }
        if(reloaded){
            var record=File.ReadAllLines(SquadRecord);
            h=map.listerThings.AllThings.OfType<Helicopter>().Single(x=>x.ThingID==record[2]);
            squadPilot=h.GetHandler("pilot").thingOwner.InnerListForReading.Single();
            squadGunner=h.GetHandler("gunner").thingOwner.InnerListForReading.Single();
            phase=int.Parse(record[0]);
            if(run.Contains("control")){
                Check(Traverse.Create(h).Field("finishingOnBackup").GetValue<bool>() && h.CableBusy,
                    "saved squad is still suspended under individual flight checks");
                if(h.GetStatValue(VehicleStatDefOf.FlightControl)>0)OffsetControl(true);
            }
            var all=h.AllPawnsAboard.Concat(map.mapPawns.FreeColonistsSpawned).ToList();
            foreach(string pair in record[1].Split(' '))troops.Add(all.Single(x=>x.ThingID==pair.Split('.')[0]));
            Check(TroopIDs()==record[1] && squadPilot.ThingID==record[3] && squadGunner.ThingID==record[4],"same crew, troops and personal equipment on reload");
            Check(h.Airborne && h.SquadActive && h.CableBusy && h.CurrentRider?.ThingID==record[5] &&
                h.SquadWaiting==int.Parse(record[6]) && h.SquadCompleted==int.Parse(record[7]),"same active and pending transfers after reload");
            Check(Math.Abs(h.Progress-float.Parse(record[8],System.Globalization.CultureInfo.InvariantCulture))<.002f,"same cable position after reload");
            Check(h.InstalledGun(0)==ThingDef.Named("LS_Belt") && h.Context(0).Gun.Integrated,"built-in Rill persists during a lift");
            ObserveGroundJobs();
            CameraAt(origin,9.5f);
            return;
        }
        Flat(origin,57,51);
        DaylightTeam();
        HoldBystanders();
        string model=run.Contains("Lantern")?"Lantern":run.Contains("Gannet")?"Gannet":"Shrike";
        FinishTech(model=="Gannet"?"Amphibious":model=="Shrike"?"Assault":"RotaryFlight");
        h=Make(model,origin,Rot4.East);
        InstallGun(h,0,"Belt");
        squadPilot=Crew(h,"pilot");squadGunner=Crew(h,"gunner",true);
        int wanted=run.Contains("seven")?7:run.Contains("full")?model switch {"Lantern"=>3,"Gannet"=>11,_=>8}:3;
        foreach(string role in new[]{"passenger","rescue"}){
            if(troops.Count>=wanted)break;
            int count=h.GetHandler(role).role.Slots;
            for(int i=0;i<count && troops.Count<wanted;i++){
                var pawn=Crew(h,role,true);
                pawn.equipment.DestroyAllEquipment();
                pawn.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("Gun_AssaultRifle")));
                troops.Add(pawn);
            }
        }
        Check(troops.Count==wanted,"troops occupy the requested seats");
        Paint(h,"Default",new Color(.44f,.56f,.31f),Color.white,Color.gray);
        Check(!h.InsertSquad(troops,DropPoint) && !h.ExtractSquad(troops),"no ground winch orders");
        if(run.Contains("interrupt"))SetupTeamSafety();
        Check(h.Lift(),"take off for squad orders");
        CameraAt(origin,9.5f);
        if(RecordRaid)PrepareTeamFilm();
        phase=1;
    }
    void DaylightTeam()
    {
        int delta=(12-GenLocalDate.HourOfDay(map)+24)%24;
        Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+delta*2500);
        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        map.weatherManager.curWeatherAge=4100;
        start=last=Find.TickManager.TicksGame;
    }
    void TeamWindow(bool pickup)
    {
        string action=pickup?"Extract squad":"Insert squad";
        Check(!CargoButton(h,action,pickup?"Extract":"Insert").Disabled,action+" available on hover");
        Button(h,action);
        var selected=Traverse.Create(RosterWindow).Field("selected").GetValue<HashSet<Pawn>>();
        if(!selected.SetEquals(troops)){
            foreach(var p in Traverse.Create(RosterWindow).Field("roster").GetValue<List<Pawn>>())
                Write($"ROSTER  {p.ThingID} position={p.Position} downed={p.Downed} drafted={p.Drafted} door={h.GetHandler("gunner").CanOperateRole(p)} selected={selected.Contains(p)}");
            foreach(var p in troops.Where(x=>!selected.Contains(x)))
                Write($"MISSING  {p.ThingID} pos={p.Position} drafted={p.Drafted} down={p.Downed} hoist={h.CanHoist(p)} mental={p.InMentalState} carry={p.carryTracker?.CarriedThing}");
        }
        Check(selected.SetEquals(troops) && !selected.Contains(squadPilot) && !selected.Contains(squadGunner),action+" defaults to the expected troops");
        windowDelay=0;
    }
    void SubmitTeam(bool pickup)
    {
        if(pickup && run.Contains("last")){
            RosterWindow.Close();
            Check(h.ExtractSquad(troops),"accept a casualty at the end of a full squad");
        }else Traverse.Create(RosterWindow).Method("Submit").GetValue();
        if(!pickup){
            var targeter=Traverse.Create(Find.Targeter);
            var validator=targeter.Field("targetValidator").GetValue<Func<LocalTargetInfo,bool>>();
            Check(Find.Targeter.IsTargeting && validator(DropPoint),"real drop-zone targeter accepts team");
            targeter.Field("action").GetValue<Action<LocalTargetInfo>>()(DropPoint);
            Find.Targeter.StopTargeting();
        }
        Check(h.SquadActive && h.CableBusy && h.SquadWaiting==troops.Count-1 && h.CurrentRider!=null &&
            !h.CombatReady && !h.HoverReady,"one rider, others waiting, winch interlocks active");
        Check(!h.LandAt(origin,Rot4.North) && !h.Hoist(troops[0]) &&
            !h.InsertSquad(troops,DropPoint) && !h.ExtractSquad(troops),"second order and landing blocked");
        Check(!CargoButton(h,"Stop squad","Abort").Disabled,"can cancel while deploying");
    }
    void TeamInvariant()
    {
        if(!h.Airborne || !h.AllPawnsAboard.Contains(squadPilot) || !h.AllPawnsAboard.Contains(squadGunner))
            throw new InvalidOperationException("flight crew or hover lost");
        foreach(var p in troops){
            if(p.Spawned && (phase==3 || phase==4)){
                if(deployed.TryGetValue(p,out var cell) && p.Position!=cell)
                    throw new InvalidOperationException($"Drafted pawn {p} drifted from {cell} to {p.Position} on {p.CurJobDef}, helicopter at {h.Position}");
                deployed[p]=p.Position;
            }
            var handlers=h.handlers.Count(x=>x.thingOwner.Contains(p));
            if(handlers+(p.Spawned?1:0)!=1 || p.Dead || p.Destroyed || (p.equipment.Primary==null && !p.Downed))
                throw new InvalidOperationException("squad member duplicated, dropped or lost equipment: "+p.ThingID);
        }
    }
    void RunSquad()
    {
        var clock=Find.TickManager;
        clock.CurTimeSpeed=TimeSpeed.Paused;
        if(++squadFrames<5)return;
        if(run.Contains("interrupt")){RunTeamSafety();return;}
        if(run.Contains("pace")){TimeInsertion();return;}
        if(RecordRaid){RecordTeamFilm();return;}
        if(phase==2 || phase==5){
            if(++windowDelay==5)Capture(phase==2?"insert-menu":"extract-menu");
            if(windowDelay<9)return;
            SubmitTeam(phase==5);
            phase=phase==2?3:6;
            return;
        }
        for(int i=0;i<12;i++){
            clock.DoSingleTick();
            if(phase!=1 && phase!=8)TeamInvariant();
            if(phase==1 && h.HoverReady){
                Check(h.RescueRadius==(h.def.defName=="LS_Gannet"?9:6),"correct winch range");
                Check(!h.InsertSquad(new[]{squadPilot},DropPoint) && !h.InsertSquad(new[]{troops[0],troops[0]},DropPoint),"pilot and duplicate rejected");
                Check(!h.InsertSquad(troops,Relative(18,0)) && !h.InsertSquad(troops,IntVec3.Invalid),"reject distant or invalid zone");
                map.roofGrid.SetRoof(DropPoint,RoofDefOf.RoofConstructed);
                Check(!h.InsertSquad(troops,DropPoint) && !h.CableBusy,"no insertion through a roof");
                map.roofGrid.SetRoof(DropPoint,null);
                Check(h.InsertSquad(troops,DropPoint),"begin cancellable insertion");
                phase=9;
            }
            if(phase==9 && h.Progress>.32f){
                Button(h,"Stop squad");
                Check(!h.SquadActive && h.CableBusy,"cancel clears future legs and rewinds the cable");
                phase=10;
            }
            if(phase==10 && h.HoverReady){
                Check(h.Position==origin && troops.All(p=>h.AllPawnsAboard.Contains(p)),"aborted insertion returns every pawn to the original hover");
                TeamWindow(false);
                phase=2;return;
            }
            if((phase==3 || phase==6) && h.SquadActive && h.SquadCompleted==0 && !sawTeamCable && h.Progress>.44f){
                Capture(phase==3?"deploying":"retrieving");sawTeamCable=true;
                if(run.Contains("control")){
                    OffsetControl(true);
                    Check(h.GetStatValue(VehicleStatDefOf.FlightControl)<=0f && h.SquadWaiting==troops.Count-1,
                        "suppress the combined stat on the first lift of the squad");
                }
            }
            if((phase==3 || phase==6) && h.SquadCompleted==1 && h.Progress>(phase==3?.4f:.61f) && run.Contains("save")){
                SaveTeam(phase+1);return;
            }
            if((phase==3 || phase==4) && h.HoverReady){
                if(run.Contains("control"))CheckWinchEnd();
                Write($"CREW  {h.Position} hover={h.HoverReady} aboard={h.AllPawnsAboard.Count} pending={h.SquadWaiting}");
                foreach(var p in troops)Write($"TROOP  {p.ThingID} cell={p.Position} onGround={p.Spawned} drafted={p.Drafted} active={p.CurJobDef}");
                Check(!h.SquadActive && h.Position==origin && h.AllPawnsAboard.Count==2,"crew still airborne after full insertion");
                Check(troops[0].Position==DropPoint,"first soldier holds the exact drop cell under the aircraft");
                Check(troops.All(p=>p.Spawned && p.Map==map && p.Drafted && p.Position.InHorDistOf(DropPoint,2.51f)),
                    "troops arrive drafted on their own cells");
                Check(troops.Select(p=>p.Position).Distinct().Count()==troops.Count,"no two troops share a drop cell");
                Check(!h.ExtractSquad(new[]{troops[0],troops[0]}),"duplicate pickup rejected");
                if(run.Contains("wounded"))HealthUtility.TryAnesthetize(run.Contains("last")?troops.Last():troops[0]);
                sawTeamCable=false;
                CameraAt(origin,9.5f);
                TeamWindow(true);
                phase=5;return;
            }
            if(phase==6 || phase==7)TraceRecovery(h.HoverReady);
            if((phase==6 || phase==7) && h.HoverReady){
                if(run.Contains("control"))CheckWinchEnd();
                Check(!h.SquadActive && h.Position==origin && h.CombatReady && h.AllPawnsAboard.Count==troops.Count+2,"entire team back in a combat-ready hover");
                Check(troops.All(p=>!p.Spawned && h.AllPawnsAboard.Contains(p)),"one owner per extracted pawn");
                if(run.Contains("wounded")){
                    Pawn patient=run.Contains("last")?troops.Last():troops[0];
                    Check(patient.Downed && (h.GetHandler("rescue")??h.GetHandler("passenger")).thingOwner.Contains(patient),
                        "casualty extraction uses a stretcher or ordinary seat");
                }
                Check(h.LandAt(origin,Rot4.East),"normal landing allowed after last winch stows");
                phase=8;
                return;
            }
            if(phase==8 && !h.Airborne){
                Check(h.AllPawnsAboard.Count==troops.Count+2 && h.Position==origin,"landed with same people");
                End("COMPLETE");return;
            }
        }
    }
}
