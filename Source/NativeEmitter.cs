using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace LowSkies;

// Beams, sprays and mod verbs with no projectile need the firearm's own
// effects. Give each physical mount a separate verb. The gun stays in cargo,
// its equipment tracker retains its owner, and nobody enters a combat job.
internal sealed class NativeEmitter
{
    private static readonly AccessTools.FieldRef<Verb,LocalTargetInfo> Aim=
        AccessTools.FieldRefAccess<Verb,LocalTargetInfo>("currentTarget");
    private static readonly AccessTools.FieldRef<Verb,bool> NonInterrupting=
        AccessTools.FieldRefAccess<Verb,bool>("nonInterruptingSelfCast");
    private static readonly AccessTools.FieldRef<Verb,int> Remaining=
        AccessTools.FieldRefAccess<Verb,int>("burstShotsLeft");
    private static readonly AccessTools.FieldRef<Verb_ShootBeam,MoteDualAttached> BeamMote=
        AccessTools.FieldRefAccess<Verb_ShootBeam,MoteDualAttached>("mote");
    private static readonly Action<Verb> Pulse=AccessTools.MethodDelegate<Action<Verb>>(
        AccessTools.Method(typeof(Verb),"TryCastNextBurstShot"),virtualCall:false);
    // A native verb is unique to this physical mount. Only that verb gets
    // elevated sight, never a ground pawn carrying another copy of the gun.
    private static readonly ConditionalWeakTable<Verb,NativeEmitter> Mounts=new();
    private Verb action;
    private Vector3 origin;

    internal static bool Mounted(Verb verb,out Vector3 muzzle)
    {
        if(verb.caster is Helicopter {Airborne:true,Spawned:true} && Mounts.TryGetValue(verb,out var mount)){
            muzzle=mount.origin;
            return true;
        }
        muzzle=default;
        return false;
    }

    public static bool Fire(FiringContext shot,LocalTargetInfo target,Vector3 muzzle)
    {
        if(shot.Gun?.Weapon==null || shot.Door || GunSpec.ConsumedByShot(shot.Gun.Verb))return false;
        var emitter=shot.Gun.Emitter??=new NativeEmitter();
        return emitter.Emit(shot,target,muzzle);
    }
    private bool Emit(FiringContext shot,LocalTargetInfo target,Vector3 muzzle)
    {
        var gun=shot.Gun;
        origin=muzzle;
        if(action==null){
            var original=gun.Weapon.TryGetComp<CompEquippable>();
            if(original==null)return false;
            action=(Verb)Activator.CreateInstance(gun.Verb.verbClass);
            action.verbTracker=original.VerbTracker;
            action.verbProps=gun.Verb;
            action.caster=shot.Ship;
            Mounts.Add(action,this);
            action.preventFriendlyFire=true;
            NonInterrupting(action)=true;
            Aim(action)=target;
            if(!action.Available())return false;
            action.WarmupComplete();
        }
        else {
            if(!action.Bursting || action.CurrentTarget!=target || !action.Available())return false;
            Pulse(action);
        }
        // Keep the fire controller in charge of cadence, target validation and
        // cancellations. No autonomous VerbTick, extra projectile or free burst.
        if(action is Verb_ShootBeam b){
            if(b.LastShotTick!=Find.TickManager.TicksGame)return false;
            Align(b,shot.Ship,muzzle);
        }
        return true;
    }
    private static void Align(Verb_ShootBeam beam,Helicopter craft,Vector3 muzzle)
    {
        var mote=BeamMote(beam);
        if(mote==null || mote.Destroyed)return;
        var tip=muzzle.Yto0()+Vector3.forward*muzzle.y;
        var end=beam.InterpolatedPosition.Yto0();
        var cell=end.ToIntVec3();
        if(!cell.InBounds(craft.Map))return;
        mote.UpdateTargets(new TargetInfo(craft.Position,craft.Map),new TargetInfo(cell,craft.Map),
            tip-craft.Position.ToVector3Shifted().Yto0(),end-cell.ToVector3Shifted().Yto0());
        mote.Maintain();
    }
    internal void Maintain(Helicopter craft,Vector3 muzzle,LocalTargetInfo target)
    {
        if(action==null || action.caster!=craft || Remaining(action)<=0 || action.CurrentTarget!=target ||
            (target.HasThing && !target.Thing.Spawned) || !target.Cell.InBounds(craft.Map))return;
        origin=muzzle;
        action.BurstingTick();
        if(action is Verb_ShootBeam b)Align(b,craft,muzzle);
    }
}

// Beam verbs perform another 2D sight test inside the burst, after the mount
// has checked range, safety, ammunition and the chosen target. Use that same
// firing position for the beam and every cell it sweeps across.
[HarmonyPatch(typeof(Verb),nameof(Verb.TryFindShootLineFromTo))]
internal static class MountedShootLine
{
    static bool Prefix(Verb __instance,LocalTargetInfo targ,ref ShootLine resultingLine,ref bool __result)
    {
        if(!NativeEmitter.Mounted(__instance,out var muzzle))return true;
        var map=__instance.caster.Map;
        resultingLine=new ShootLine(muzzle.ToIntVec3(),targ.Cell);
        __result=(!targ.HasThing || targ.Thing.Map==map) && targ.Cell.InBounds(map) &&
            !targ.Cell.Fogged(map) && AirSight.Clear(map,muzzle,targ);
        return false;
    }
}

[HarmonyPatch(typeof(Verb_ShootBeam),"TryGetHitCell")]
internal static class MountedBeamSweep
{
    static bool Prefix(Verb_ShootBeam __instance,IntVec3 source,IntVec3 targetCell,ref IntVec3 hitCell,ref bool __result)
    {
        if(!NativeEmitter.Mounted(__instance,out var muzzle))return true;
        var props=__instance.verbProps;
        __result=(!props.beamCantHitWithinMinRange || source.DistanceTo(targetCell)>=props.minRange) &&
            AirSight.Clear(__instance.caster.Map,muzzle,targetCell);
        hitCell=__result?targetCell:IntVec3.Invalid;
        return false;
    }
}

[HarmonyPatch(typeof(Verb_ShootBeam),"HitCell")]
internal static class MountedBeamImpact
{
    static bool Prefix(Verb_ShootBeam __instance,IntVec3 cell)=>
        !NativeEmitter.Mounted(__instance,out var muzzle) || AirSight.Clear(__instance.caster.Map,muzzle,cell);
}
