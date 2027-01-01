using Vehicles;
using Verse;

namespace LowSkies;

public enum FlightFault
{
    None, Fuel, PilotDown, PilotDead, PilotMentalBreak, PilotMissing,
    PilotUnable, Engine, Rotor, Controls, ControlSignal
}

public sealed partial class Helicopter
{
    // A seat transfer and a stat recalculation can straddle game ticks. Keep
    // the load exactly where it is while checking an ambiguous reading.
    const int ConfirmationTicks=20;
    private FlightFault pendingFault, emergency;
    private int faultTicks;
    private Pawn dutyPilot;
    private bool finishingOnBackup;
    private int impactTick=-1;
    private DamageDef impactType;
    private ThingDef impactSource,impactWeapon;
    private string emergencyPart;
    private bool CheckingFlight=>pendingFault!=FlightFault.None;
    public FlightFault LastEmergency=>emergency;
    private string EmergencyText=>emergency switch {
        FlightFault.Fuel=>"out of chemfuel",
        FlightFault.PilotDown=>"pilot incapacitated",
        FlightFault.PilotDead=>"pilot killed",
        FlightFault.PilotMentalBreak=>"pilot in a mental break",
        FlightFault.PilotMissing=>"no pilot at the controls",
        FlightFault.PilotUnable=>"pilot unable to operate controls",
        FlightFault.Engine=>"turboshaft failure"+emergencyPart,
        FlightFault.Rotor=>"rotor head failure"+emergencyPart,
        FlightFault.Controls=>"flight controls lost"+emergencyPart,
        FlightFault.ControlSignal=>"flight control unavailable",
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
        Scribe_Values.Look(ref finishingOnBackup,"lsWinchControlCheck");
        Scribe_Values.Look(ref emergencyPart,"lsFailedPartHealth");
    }
    private static Pawn SeatedPilot(VehicleRoleHandler seat)=>seat?.thingOwner.Count>0?seat.thingOwner[0]:null;
    private void ClearFlightCheck()
    {
        pendingFault=emergency=FlightFault.None;
        faultTicks=0;
        finishingOnBackup=false;
        emergencyPart=null;
        impactTick=-1;
        dutyPilot=SeatedPilot(GetHandler("pilot"));
    }
    // VF passes the first impact after applying armor. Keep definitions only.
    // An impact near a failure is supporting evidence, not proof of its cause.
    private void ObserveImpact(DamageInfo hit)
    {
        if(!Airborne || forced || !Spawned)return;
        impactTick=Find.TickManager.TicksGame;
        impactType=hit.Def;
        impactSource=hit.Instigator?.def;
        impactWeapon=hit.Weapon;
    }
    private static bool Failed(VehicleComponent part)=>
        part!=null && part.Health<part.MaxHealth && part.Efficiency<=0f;
    private string ComponentReport()
    {
        string Part(string key){
            var part=statHandler.GetComponent(key);
            return part==null?key+" unavailable":$"{key} {part.Health:0.##}/{part.MaxHealth:0.##} HP ({part.Efficiency:P0})";
        }
        return $"{Part("Power")}, {Part("Mast")}, {Part("Controls")}";
    }
    private void RecordEmergency()
    {
        string key=emergency switch { FlightFault.Engine=>"Power",FlightFault.Rotor=>"Mast",FlightFault.Controls=>"Controls",_=>null };
        if(key!=null && statHandler.GetComponent(key) is {} part)
            emergencyPart=$" · {part.Health:0.#}/{part.MaxHealth:0.#} HP";
        int now=Find.TickManager.TicksGame;
        var control=VehicleStatDefOf.FlightControl;
        string hit=impactTick>=0 && now-impactTick is >=0 and <=60?
            $" Last impact on tick {impactTick} was {impactType?.defName??"unknown"} from {impactSource?.defName??"unknown"} with {impactWeapon?.defName??"unknown"}.":
            " No impact recorded in the last 60 ticks.";
        Log.Message($"[Low Skies] {ThingID} emergency descent at {Position} on tick {now}. "+
            $"Reason {EmergencyText}. Flight {mode}, winch {line} tick {lineTicks}, "+
            $"fuel {CompFueledTravel.Fuel:0.##}, control {GetStatValue(control):0.##}, "+
            $"control offset {statHandler.GetStatOffset(control):0.##}, {ComponentReport()}."+hit);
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
        bool signalLost=false;
        if(GetStatValue(control)<=0f){
            statHandler.statCache.MarkDirty(control);
            if(GetStatValue(control)<=0f){
                if(Failed(statHandler.GetComponent("Power")))return FlightFault.Engine;
                if(Failed(statHandler.GetComponent("Mast")))return FlightFault.Rotor;
                if(Failed(statHandler.GetComponent("Controls")))return FlightFault.Controls;
                signalLost=true;
            }
        }
        // Only the pilot operates these aircraft. A patient changing seats,
        // an empty gun station or a passenger falling unconscious is harmless.
        confirmed=false;
        if(pilot==null)return FlightFault.PilotMissing;
        if(!seat.CanOperateRole(pilot))return FlightFault.PilotUnable;
        return signalLost?FlightFault.ControlSignal:FlightFault.None;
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
        // A combined stat can be suppressed by a modifier even though all
        // three critical components and the pilot are still operational.
        // Hold briefly, then finish the operation on the individual readings.
        // ReadFault still checks real failures and fuel every single tick.
        bool onLine=CableBusy && fault==FlightFault.ControlSignal;
        if(!onLine)finishingOnBackup=false;
        if(fault!=pendingFault){pendingFault=fault;faultTicks=0;}
        if(fault==FlightFault.None)return;
        if(!confirmed && !finishingOnBackup && ++faultTicks<ConfirmationTicks)return;
        if(onLine){
            if(!finishingOnBackup)
                Log.Message($"[Low Skies] {ThingID} continuing winch on tick {Find.TickManager.TicksGame}. "+
                    $"Combined control reads zero, {ComponentReport()}.");
            finishingOnBackup=true;
            pendingFault=FlightFault.None;
            faultTicks=0;
            return;
        }
        emergency=fault;
        dutyPilot=null;
        pendingFault=FlightFault.None;faultTicks=0;
        RecordEmergency();
        Warn($"Emergency descent ({EmergencyText}). Seeking a clear landing site.");
        Autorotate();
    }
}
