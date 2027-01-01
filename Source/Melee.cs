using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace LowSkies;

// The thing grid deliberately keeps an aircraft at its shadow so ground fire
// can still hit it. Touching the shadow does not put the hull in melee range.
internal static class MeleeReach
{
    internal static bool OutOfReach(Thing target)=>target is Helicopter {Spawned:true,Airborne:true,Height:>0f};

    internal static Predicate<Thing> WithoutAircraft(Predicate<Thing> other)
        => other==null ? t=>!OutOfReach(t) : t=>!OutOfReach(t) && other(t);
}

// Reject before scoring, so a raider can choose a reachable target instead
// of repeatedly trying to follow the aircraft. Keep ranged targeting intact.
[HarmonyPatch(typeof(AttackTargetFinder),nameof(AttackTargetFinder.BestAttackTarget))]
internal static class MeleeTargets
{
    static void Prefix(IAttackTargetSearcher searcher,bool onlyRanged,ref Predicate<Thing> validator)
    {
        if(!onlyRanged && searcher is Pawn pawn && (pawn.InAggroMentalState || pawn.CurrentEffectiveVerb?.IsMeleeAttack==true))
            validator=MeleeReach.WithoutAircraft(validator);
    }
}

[HarmonyPatch(typeof(FloatMenuUtility),nameof(FloatMenuUtility.GetMeleeAttackAction))]
internal static class MeleeMenu
{
    static bool Prefix(LocalTargetInfo target,ref string failStr)
    {
        if(!MeleeReach.OutOfReach(target.Thing))return true;
        failStr="The helicopter is out of melee reach.";
        return false;
    }
}

[HarmonyPatch(typeof(JobDriver_AttackMelee),"MakeNewToils")]
internal static class StopMeleePursuit
{
    static void Prefix(JobDriver_AttackMelee __instance)
    {
        if(__instance.job?.targetA.Thing is Helicopter ship)
            __instance.AddEndCondition(()=>MeleeReach.OutOfReach(ship)?JobCondition.Incompletable:JobCondition.Ongoing);
    }
}

[HarmonyPatch]
internal static class MeleeOrders
{
    static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(Pawn_MeleeVerbs),nameof(Pawn_MeleeVerbs.TryGetMeleeVerb));
        yield return AccessTools.Method(typeof(Pawn_MeleeVerbs),nameof(Pawn_MeleeVerbs.TryMeleeAttack));
    }
    static bool Prefix(Thing target)=>!MeleeReach.OutOfReach(target);
}

// Both vanilla and CE recheck the verb at the instant of the swing. This
// also covers a windup that started when the aircraft was on the pad.
[HarmonyPatch(typeof(Verb),nameof(Verb.CanHitTargetFrom))]
internal static class MeleeSwing
{
    static bool Prefix(Verb __instance,LocalTargetInfo targ)
        =>!MeleeReach.OutOfReach(targ.Thing) || !__instance.IsMeleeAttack;
}
