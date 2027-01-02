using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using SmashTools;
using UnityEngine;
using Vehicles;
using Verse;

namespace LowSkies;

public sealed class Airframe : DefModExtension
{
    public int mounts, rescueRadius, doorPositions;
    public SoundDef rotorSound;
    public string shadow;
    public float discRadius, mastAhead, dryMass, swirl;
    // Cardinal anchors exported from the same model as the hull and paint masks.
    public List<Vector2> mount, mount2, podRail, hook, podCenter, doorRight, doorLeft;
    public float doorSpan,craneUnit;
    public Vector2 eyeSpacing,podSpan;
    public static Vector3 Offset(List<Vector2> table,Rot4 facing)
    {
        if(table is not {Count:4})return Vector3.zero;
        var a=table[facing.AsInt];
        return new Vector3(a.x,0f,a.y);
    }
    public bool amphibious, freightHook;
    public float maxGunMass, mapSpeed, maneuverSpeed, hoistOffset=.52f;
}

// VF creates this via ThingMaker, preserving VehiclePawn handling, components,
// armor, seats, cargo ownership and the standard world launcher.
[StaticConstructorOnStartup]
public sealed partial class Helicopter : VehiclePawn
{
    public Airframe Spec => def.GetModExtension<Airframe>();
    internal bool OnLiveMap=>Spawned && Map is {Disposed:false};

    // VF loads the key before resolving its VehicleRole. The former door
    // group is now a passenger group, even on a Kestrel with no old cabin.
    private void ReadOldDoorSeats()
    {
        if(Scribe.mode!=LoadSaveMode.LoadingVars || handlers==null)return;
        foreach(var seat in handlers){
            var key=Traverse.Create(seat).Field("roleKey");
            if(key.GetValue<string>()=="doors")key.SetValue("passenger");
        }
    }

    protected override void PostLoad()
    {
        // Keep the first handler (usually the old door group) so its
        // ordering and saved targeting stay intact. Never disembark people
        // to perform this conversion. The aircraft may be in world flight.
        var cabin=GetHandler("passenger");
        for(int i=handlers.Count-1;i>=0;i--){
            var other=handlers[i];
            if(other==cabin || other.role?.key!="passenger")continue;
            while(other.thingOwner.Count>0)
                if(!cabin.thingOwner.TryAddOrTransfer(other.thingOwner[0],false))break;
            if(other.thingOwner.Count>0)continue;
            var jobs=Traverse.Create(this).Field("boardingAssignments").GetValue<List<AssignedSeat>>();
            if(jobs!=null)foreach(var job in jobs)if(job?.handler==other)job.handler=cabin;
            handlers.RemoveAt(i);
        }
        base.PostLoad();
        // A full old Lantern or Trestle can still be carrying more people
        // than the new cabin holds. Retire only places people have vacated.
        // VF creates a private role per handler. Never change its shared def.
        foreach(var seat in handlers){
            var role=seat.role;
            if(role.key!="passenger" || role.Slots>=seat.thingOwner.Count)continue;
            int standard=role.slots;
            role.slots=seat.thingOwner.Count;
            void RetireVacancy()
            {
                if(role.slots>standard)role.slots=Math.Max(standard,seat.thingOwner.Count);
            }
            this.AddEvent(VehicleEventDefOf.PawnRemoved,RetireVacancy);
            this.AddEvent(VehicleEventDefOf.PawnExited,RetireVacancy);
            this.AddEvent(VehicleEventDefOf.PawnChangedSeats,RetireVacancy);
            this.AddEvent(VehicleEventDefOf.PawnKilled,RetireVacancy);
        }
    }

    public override void SetFaction(Faction newFaction,Pawn recruiter=null)
    {
        // VF creates the aircraft with its owner's faction and assigns it
        // again before spawning. Preserve VF's event without asking RimWorld
        // to perform the same faction change twice.
        if(!Spawned && recruiter==null && newFaction!=null && Faction==newFaction){
            EventRegistry[VehicleEventDefOf.FactionChanged].ExecuteEvents();
            return;
        }
        base.SetFaction(newFaction,recruiter);
    }
}
