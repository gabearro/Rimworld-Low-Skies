using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace LowSkies;

public sealed class Airframe : DefModExtension
{
    public int mounts, rescueRadius;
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
