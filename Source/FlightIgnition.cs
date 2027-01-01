using HarmonyLib;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace LowSkies;

public sealed partial class Helicopter
{
    // A winch approach has its own motion. Braking may cancel the flight
    // order that follows it, never the hook-up, handoff or return itself.
    private bool FlightOrderActive=>moveAfterClimb || mode is FlightMode.Transit or FlightMode.Orbit ||
        mode==FlightMode.Approach && destination!=Position ||
        trip is {order:FlightMode.Transit or FlightMode.Orbit};
    private bool Braking=>mode==FlightMode.Hover && (!CableBusy || trip is {free:true}) && (vx!=0f || vz!=0f);

    // Keep VF's own toggle, binding, labels and moving/idle artwork. Capture
    // the displayed action. A stale Stop click must never become a landing.
    private Command_Toggle FlightSwitch(Command_Toggle engine)
    {
        engine.isActive=()=>Airborne;
        engine.Disabled=false;
        engine.disabledReason=null;
        engine.icon=VehicleTex.DraftVehicle;
        if(!Airborne){
            engine.toggleAction=()=>{if(!Airborne)Lift();};
            engine.defaultLabel=VehicleDef.draftLabel;
            engine.defaultDesc="Lift off here. Right-click to fly and drag with the right button to set your facing. Use Launch for world travel.";
            if(LiftProblem() is {} why)engine.Disable(why);
        }else if(!forced && (FlightOrderActive || Braking)){
            engine.toggleAction=BrakeFlight;
            engine.icon=VehicleTex.HaltVehicle;
            engine.defaultLabel="VF_StopVehicle".Translate();
            engine.defaultDesc="Clear the route and brake to a hover. The engine stays on. Once you stop, choose Turn off to land."+
                (CableBusy?" The winch continues working.":"");
            if(Braking)engine.Disable("Braking to a hover.");
            else if(!CanAcceptMove)engine.Disable(SteeringProblem);
        }else{
            engine.toggleAction=LandHere;
            engine.defaultLabel="VF_UndraftVehicle".Translate();
            engine.defaultDesc="Land here and switch off the engine. A diagonal heading turns to the nearest cardinal direction. Right-drag to face a different way."+
                (Spec.amphibious?" The floats permit shallow-water landings.":"");
            if(ShutdownProblem() is {} why)engine.Disable(why);
        }
        return engine;
    }

    private void BrakeFlight()
    {
        if(!Spawned || Destroyed || Faction!=Faction.OfPlayer || !FlightOrderActive || !CanAcceptMove)return;
        if(moveAfterClimb){
            ClearRoute();
            destination=Position;
        }else Hold();
    }

    // An explicit arrival heading wins over a temporary turn to aim a rail.
    internal static Rot4 LandingFacing(float degrees)
        =>new Rot4(Mathf.FloorToInt(Mathf.Repeat(degrees+45f,360f)/90f)%4);
    private Rot4 LandingHeading=>LandingFacing(arrivalHeading>=0?arrivalHeading:yaw);

    private string ShutdownProblem()
    {
        if(CableBusy)return "Stow the winch before landing.";
        if(SteeringProblem is {} why)return why;
        if(!HoverReady)return "Wait for a stationary hover.";
        return CanSetDown(Position,LandingHeading)?null:"Landing site blocked. Right-click a clear spot or right-drag to change the facing.";
    }

    private void LandHere()
    {
        if(!Spawned || Destroyed || !Airborne || Faction!=Faction.OfPlayer)return;
        if(ShutdownProblem() is {} why){Reject(why);return;}
        if(!LandAt(Position,LandingHeading))Reject("Cannot land here.");
    }

    // Old saves and airborne world arrivals can have their engines switched
    // off. Never use an engine flag to infer a new landing or a forced descent.
    private void RestoreIgnition()
    {
        if(Airborne && Spawned && !forced && Faction==Faction.OfPlayer && !Drafted && CanDraft().Accepted)
            ignition.Drafted=true;
    }
}

// VF normally switches off a damaged vehicle if its ground speed is zero.
// Our airframes never have ground speed. Keep ignition until actual touchdown,
// including during a lift. CheckFlight still handles loss of pilot, fuel or lift.
[HarmonyPatch(typeof(VehicleIgnitionController),nameof(VehicleIgnitionController.Drafted),MethodType.Setter)]
internal static class FlightIgnition
{
    static bool Prefix(VehiclePawn ___vehicle,bool value) =>
        value || ___vehicle is not Helicopter {Spawned:true,Airborne:true} h ||
        h.Releasing || h.Faction!=Faction.OfPlayer;
}
