using System.Linq;
using HarmonyLib;
using LowSkies;
using Verse;
using RimWorld;

namespace SkyTest;

public sealed partial class Bench
{
    // On an old flight other colonists may walk through either delivery
    // site. A snapshot after the cable retracts misses a passing pawn.
    // Only the optional replay test reissues a player's Lower pod order.
    static Bench freightTrace;
    bool sawCrossing,sawPatientCrossing,observedHandoff;
    int patientRetries;
    int crossedPadCount;
    void WatchPads()
    {
        if(!run.Contains("watchpad"))return;
        if(freightTrace==null){
            var witness=new Harmony("gabriel.skytest.padtrace");
            witness.Patch(AccessTools.Method(typeof(Helicopter),"Reject"),
                prefix:new HarmonyMethod(typeof(Bench),nameof(CapturePad)));
            witness.Patch(AccessTools.Method(typeof(Helicopter),"DeliverRider"),
                postfix:new HarmonyMethod(typeof(Bench),nameof(CaptureCasualty)));
        }
        freightTrace=this;
    }
    // Record the actual handoff. The freight carrier can be hundreds of
    // ticks behind the rescue helicopter on a diagonal trip from the edge.
    static void CaptureCasualty(Helicopter __instance,bool __result)
    {
        var test=freightTrace;
        if(!__result || test?.rescue!=__instance || test.phase!=4)return;
        var p=test.patient;
        test.Write($"HANDOFF  {Find.TickManager.TicksGame} patient={p.ThingID} cell={p.Position} downed={p.Downed}");
        test.observedHandoff=p.Spawned && p.Position==test.origin+new IntVec3(-10,0,4) && p.Downed;
    }
    bool AwaitCasualty()
    {
        if(!run.Contains("watchpad"))return false;
        var cell=origin+new IntVec3(-10,0,4);
        if(sawPatientCrossing){
            if(!rescue.CanLower(patient,cell))return true;
            Check(++patientRetries<=4 && !patient.Spawned && patient.Downed &&
                rescue.GetHandler("rescue").thingOwner.Contains(patient),"obstructed litter returns the same patient to the aircraft");
            sawPatientCrossing=false;
            Check(rescue.Lower(patient,cell),"reissue the same Lower pawn order after the crossing");
            return true;
        }
        Write($"CASUALTY  {Find.TickManager.TicksGame} spawned={patient.Spawned} cell={patient.Position} downed={patient.Downed} owner={patient.ParentHolder} delivered={observedHandoff}");
        Check(observedHandoff && !patient.Dead && !rescue.AllPawnsAboard.Contains(patient),"original patient delivered alive at the marked cell");
        return false;
    }
    static void CapturePad(Helicopter __instance,string reason)
    {
        var test=freightTrace;
        if(test?.rescue==__instance && test.phase==4){
            var target=test.origin+new IntVec3(-10,0,4);
            var occupant=target.GetThingList(test.map).OfType<Pawn>().FirstOrDefault(p=>p!=__instance);
            test.Write($"LITTER REWIND  {Find.TickManager.TicksGame} {reason} cell={target} crossing={occupant?.ThingID} aircraft={__instance.Position}");
            test.sawPatientCrossing=occupant!=null && !test.observedHandoff && reason.Contains("Lift stopped");
            return;
        }
        if(test?.h!=__instance || test.phase is not (5 or 8))return;
        var site=test.phase==5?test.podium:test.delivery;
        test.Write($"TURNBACK  {Find.TickManager.TicksGame} {reason}");
        test.DescribePad(site,Rot4.East);
        var people=GenAdj.OccupiedRect(site,Rot4.East,test.box.def.size)
            .SelectMany(c=>c.GetThingList(test.map)).OfType<Pawn>()
            .Where(p=>p!=__instance).Distinct().ToList();
        foreach(var p in people)
            test.Write($"CROSSING  {p.ThingID} cell={p.Position} job={p.CurJobDef} moving={p.pather?.Moving}");
        test.sawCrossing=people.Count>0 && reason.Contains("Wait for the pawn or vehicle to leave the pad");
    }
    bool waitingForOpenPad;
    bool WaitForOpenPad(IntVec3 site)
    {
        if(!run.Contains("watchpad"))return false;
        if(h.CanRelease(site,Rot4.East)){
            if(waitingForOpenPad)Write($"CLEAR  {Find.TickManager.TicksGame} site={site}");
            waitingForOpenPad=false;
            return false;
        }
        // Never skip an unexplained refusal. Verify the actual pawn under
        // the intended load and the rejection before waiting for a retry.
        var passing=GenAdj.OccupiedRect(site,Rot4.East,box.def.size)
            .SelectMany(c=>c.GetThingList(map)).OfType<Pawn>().FirstOrDefault(p=>p!=h);
        if(passing==null)return false;
        if(!waitingForOpenPad){
            DescribePad(site,Rot4.East);
            Write($"CROSSING  {passing.ThingID} cell={passing.Position} job={passing.CurJobDef}");
            Check(!h.LowerPod(site,Rot4.East) && h.Pod==box && !box.Spawned && !h.CableBusy &&
                box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==PackedSteel,
                "wildlife or a passing pawn already on the pad keeps the load aboard");
            waitingForOpenPad=true;
        }
        return true;
    }
    bool RetryAfterCrossing(IntVec3 site)
    {
        if(!sawCrossing || h.Pod==null || !h.HoverReady || !run.Contains("watchpad"))return false;
        if(!h.CanRelease(site,Rot4.East))return true;
        Check(++crossedPadCount<=4 && h.Pod==box && !box.Spawned && h.Position==delivery &&
            box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==PackedSteel,
            "confirmed passing pawn stopped delivery with the original sealed load on board");
        sawCrossing=false;
        Check(h.LowerPod(site,Rot4.East),"reissue the same Lower pod order after the pawn leaves");
        return true;
    }
}
