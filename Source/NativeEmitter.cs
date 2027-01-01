using System;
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
    private Verb action;

    public static bool Fire(FiringContext shot,LocalTargetInfo target,Vector3 muzzle)
    {
        if(shot.Gun?.Weapon==null || shot.Door || GunSpec.ConsumedByShot(shot.Gun.Verb))return false;
        var emitter=shot.Gun.Emitter??=new NativeEmitter();
        return emitter.Emit(shot,target,muzzle);
    }
    private bool Emit(FiringContext shot,LocalTargetInfo target,Vector3 muzzle)
    {
        var gun=shot.Gun;
        if(action==null){
            var original=gun.Weapon.TryGetComp<CompEquippable>();
            if(original==null)return false;
            action=(Verb)Activator.CreateInstance(gun.Verb.verbClass);
            action.verbTracker=original.VerbTracker;
            action.verbProps=gun.Verb;
            action.caster=shot.Ship;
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
        action.BurstingTick();
        if(action is Verb_ShootBeam b)Align(b,craft,muzzle);
    }
}
