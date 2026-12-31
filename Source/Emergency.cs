using Vehicles;
using Verse;

namespace LowSkies;

public enum FlightFault
{
    None, Fuel, PilotDown, PilotDead, PilotMentalBreak, PilotMissing,
    PilotUnable, Engine, Rotor, Controls
}

public sealed partial class Helicopter
{
    // A seat transfer and a stat recalculation can straddle game ticks. Keep
    // the load exactly where it is while checking an ambiguous reading.
    const int ConfirmationTicks=20;
    private FlightFault pendingFault, emergency;
    private int faultTicks;
    private Pawn dutyPilot;
    private bool CheckingFlight=>pendingFault!=FlightFault.None;
    public FlightFault LastEmergency=>emergency;
    private string EmergencyText=>emergency switch {
        FlightFault.Fuel=>"out of chemfuel",
        FlightFault.PilotDown=>"pilot incapacitated",
        FlightFault.PilotDead=>"pilot killed",
        FlightFault.PilotMentalBreak=>"pilot in a mental break",
        FlightFault.PilotMissing=>"no pilot at the controls",
        FlightFault.PilotUnable=>"pilot unable to operate controls",
        FlightFault.Engine=>"turboshaft failure",
        FlightFault.Rotor=>"rotor head failure",
        FlightFault.Controls=>"flight controls lost",
        _=>"cause unknown"
    };
    private void SaveFlightCheck()
    {
        Scribe_Values.Look(ref emergency,"lsEmergency");
        // A pawn killed since the last flight tick cannot be scribed as
        // a live pawn reference. Record the observed failure directly.
        var savedFault=pendingFault;
        if(Scribe.mode==LoadSaveMode.Saving && Airborne && !forced && dutyPilot?.Dead==true &&
           SeatedPilot(GetHandler("pilot"))==null)savedFault=FlightFault.PilotDead;
        Scribe_Values.Look(ref savedFault,"lsPendingFault");
        if(Scribe.mode==LoadSaveMode.LoadingVars)pendingFault=savedFault;
        Scribe_Values.Look(ref faultTicks,"lsFaultTicks");
    }
    private static Pawn SeatedPilot(VehicleRoleHandler seat)=>seat?.thingOwner.Count>0?seat.thingOwner[0]:null;
    private void ClearFlightCheck()
    {
        pendingFault=emergency=FlightFault.None;
        faultTicks=0;
        dutyPilot=SeatedPilot(GetHandler("pilot"));
    }
    private FlightFault ReadFault(out bool confirmed)
    {
        confirmed=true;
        if(CompFueledTravel.EmptyTank)return FlightFault.Fuel;
        var seat=GetHandler("pilot");
        var pilot=SeatedPilot(seat);
        // Vehicle Framework moves a dying occupant out of the seat before
        // the next flight tick. A replacement at the controls takes over.
        if(pilot==null && (dutyPilot?.Dead==true || pendingFault==FlightFault.PilotDead))
            return FlightFault.PilotDead;
        dutyPilot=pilot;
        if(pilot!=null){
            if(pilot.Dead)return FlightFault.PilotDead;
            if(pilot.Downed)return FlightFault.PilotDown;
            if(pilot.InMentalState)return FlightFault.PilotMentalBreak;
        }

        // VF FlightSpeed describes world travel. Local hover needs actual
        // lift/control, even while a world route would be unavailable.
        var control=VehicleStatDefOf.FlightControl;
        if(GetStatValue(control)<=0f){
            statHandler.statCache.MarkDirty(control);
            if(GetStatValue(control)<=0f){
                if(statHandler.GetComponent("Power")?.Efficiency<=0f)return FlightFault.Engine;
                if(statHandler.GetComponent("Mast")?.Efficiency<=0f)return FlightFault.Rotor;
                confirmed=statHandler.StatEfficiency(control)<=0f;
                return FlightFault.Controls;
            }
        }
        // Only the pilot operates these aircraft. A patient changing seats,
        // an empty gun station or a passenger falling unconscious is harmless.
        confirmed=false;
        if(pilot==null)return FlightFault.PilotMissing;
        return seat.CanOperateRole(pilot)?FlightFault.None:FlightFault.PilotUnable;
    }
    private void CheckFlight()
    {
        if(CableBusy && mode is FlightMode.Approach or FlightMode.Landing){
            // A stale landing order must never win over a live hoist.
            mode=FlightMode.Hover;
            stageTicks=0;
            destination=Position;
            vx=vz=0f;
        }
        if(mode==FlightMode.Landing)return;
        var fault=ReadFault(out bool confirmed);
        if(fault!=pendingFault){pendingFault=fault;faultTicks=0;}
        if(fault==FlightFault.None || (!confirmed && ++faultTicks<ConfirmationTicks))return;
        emergency=fault;
        dutyPilot=null;
        pendingFault=FlightFault.None;faultTicks=0;
        Log.Message($"[Low Skies] {ThingID} emergency descent at {Position} on tick {Find.TickManager.TicksGame}. "+
            $"Reason {EmergencyText}. Flight {mode}, winch {line} tick {lineTicks}, "+
            $"fuel {CompFueledTravel.Fuel:0.##}, control {GetStatValue(VehicleStatDefOf.FlightControl):0.##}.");
        Warn($"Emergency descent ({EmergencyText}). Seeking a clear landing site.");
        Autorotate();
    }
}
