using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using Vehicles;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    void OffsetControl(bool on)
    {
        var control=VehicleStatDefOf.FlightControl;
        if(on)h.statHandler.AddStatOffset(control,-10f);
        else h.statHandler.SubtractStatOffset(control,-10f);
        h.statHandler.MarkAllDirty();
    }
    void VerifyCombinedStat()
    {
        var clock=Find.TickManager;
        var state=Traverse.Create(h);
        var control=VehicleStatDefOf.FlightControl;
        var progress=h.Progress;
        OffsetControl(true);
        Check(h.GetStatValue(control)<=0f && h.statHandler.StatEfficiency(control)>0 &&
            h.HasEnoughOperators && h.CableBusy,"sustained bad reading with working lift and control parts");
        for(int i=0;i<19;i++)clock.DoSingleTick();
        Check(h.LastEmergency==FlightFault.None && h.Progress==progress && h.CableBusy &&
            !patient.Spawned && h.AllPawnsAboard.Contains(patient),"hold suspended load pending verification");
        clock.DoSingleTick();
        Check(h.LastEmergency==FlightFault.None && h.CableBusy && h.Progress>progress &&
            state.Field("finishingOnBackup").GetValue<bool>(),"resume using the three individual parts on tick 20");
        for(int i=0;i<12;i++)clock.DoSingleTick();
        Check(h.CableBusy && h.Mode==FlightMode.Hover && h.LastEmergency==FlightFault.None &&
            !patient.Spawned && h.AllPawnsAboard.Contains(patient),"combined zero alone cannot force a landing mid-hoist");
        Check(!h.LandAt(origin,Rot4.North),"reject manual landing during the fallback");
    }
    void CheckWinchEnd()
    {
        Check(h.GetStatValue(VehicleStatDefOf.FlightControl)<=0f && h.Mode==FlightMode.Hover && h.LastEmergency==FlightFault.None,
            "completed winch travel without trusting a zero combined stat");
        OffsetControl(false);
        Find.TickManager.DoSingleTick();
        Check(h.GetStatValue(VehicleStatDefOf.FlightControl)>0 && h.HoverReady &&
            !Traverse.Create(h).Field("finishingOnBackup").GetValue<bool>(),"clear check on recovery");
    }
    void BreakDuringBackup()
    {
        if(run.Contains("empty")){
            h.CompFueledTravel.ConsumeFuel(h.CompFueledTravel.Fuel);
            guardFailure=FlightFault.Fuel;
        }else if(run.Contains("down")){
            HealthUtility.TryAnesthetize(guardPilot);
            guardFailure=FlightFault.PilotDown;
        }else if(run.Contains("seat")){
            Check(h.TryRemovePawn(guardPilot,h.GetHandler("pilot")) && h.TryAddPawn(guardPilot,h.GetHandler("passenger")),
                "pilot leaves during the independent control check");
            for(int i=0;i<19;i++)Find.TickManager.DoSingleTick();
            Check(h.LastEmergency==FlightFault.None && h.CableBusy,"separate pilot confirmation timer");
            guardFailure=FlightFault.PilotMissing;
        }else{
            // A controlled hit on the actual VF component. No aggregate stat
            // writes can stand in for damage here.
            var part=h.statHandler.GetComponent("Controls");
            part.TakeDamage(h,new DamageInfo(DamageDefOf.Bullet,part.Health-part.MaxHealth*.30f),true);
            Find.TickManager.DoSingleTick();
            Check(part.Efficiency>0 && h.CableBusy && h.Mode==FlightMode.Hover &&
                h.LastEmergency==FlightFault.None,"damaged but functional controls keep lifting");
            part.TakeDamage(h,new DamageInfo(DamageDefOf.Bullet,part.MaxHealth*.10f),true);
            Check(part.Efficiency==0 && part.Health>0,"VF control component below operating threshold");
            guardFailure=FlightFault.Controls;
        }
        phase=7;
    }
}
