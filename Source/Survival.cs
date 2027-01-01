using UnityEngine;
using Vehicles;
using Verse;

namespace LowSkies;

public sealed partial class Helicopter
{
    private bool PilotAtControls()
    {
        var seat=GetHandler("pilot");
        var pilot=SeatedPilot(seat);
        return pilot!=null && !pilot.Dead && !pilot.Downed && !pilot.InMentalState && seat.CanOperateRole(pilot);
    }

    // Ordinary engine, rotor and fuel emergencies use the actual impact.
    // This last chance applies only when VF would have destroyed the vehicle
    // outright. Decide once, before a Trestle sheds its cargo, and scribe it.
    private void StructuralFailure()
    {
        if(fall.terminal)return;
        if(fall.braced){
            // One hit can propagate through several VF components in a tick.
            if(fall.criticalAt==fall.age)return;
            fall.terminal=true;
            fall.braced=false;
            return;
        }
        fall.criticalAt=fall.age;
        float actual=60f*Mathf.Sqrt(vx*vx+vz*vz);
        float speed=Mathf.Clamp01(actual/(fall.overland?9f:23.5f));
        float chance=.95f-.33f*fall.Height-.45f*speed*speed;
        float roll=Rand.ValueSeeded(Gen.HashCombineInt(thingIDNumber,Find.TickManager.TicksGame));
        fall.pilotLost=!PilotAtControls();
        fall.braced=!fall.pilotLost && roll<chance;
        fall.terminal=!fall.braced;
        Log.Message($"[Low Skies] {ThingID} critical hit, {fall.Height:P0} height, {actual:0.0} cells/s, "+
            $"open-ground recovery {chance:P0}, pilot braced {fall.braced}.");
    }

    // A surviving shell remains the original vehicle, with all VF and mod
    // references intact. Retain just enough cabin structure to register for
    // normal repairs. Never restore the engine, controls or rotor for free.
    private void KeepFrame()
    {
        float total=0f;
        foreach(var part in statHandler.components){
            total+=part.MaxHealth;
            if(fall.braced && part.Health>0f){
                float limit=part.props.key is "Mast" or "Power" or "Controls"?0f:part.MaxHealth*.05f;
                if(part.Health>limit)part.SetHealth(limit);
            }
        }
        var hull=statHandler.GetComponent("Cabin");
        if(hull!=null && hull.Health<total*.025f)hull.SetHealth(Mathf.Ceil(total*.025f));
        statHandler.MarkAllDirty();
        Notify_TookDamage();
    }
}
