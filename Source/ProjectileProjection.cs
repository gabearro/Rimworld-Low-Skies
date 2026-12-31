using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace LowSkies;

// Vanilla keeps a real 3-vector for the launch origin in the save, but uses
// the horizontal part alone for grid traversal. Project the saved height onto
// the screen during flight. A projectile already in flight must never follow
// its launcher around a turn or lose its lift if the pilot lands.
[HarmonyPatch(typeof(Projectile),nameof(Projectile.DrawPos),MethodType.Getter)]
internal static class FlightProjectile
{
    private static void Postfix(Projectile __instance,Thing ___launcher,Vector3 ___origin,Vector3 ___destination,
                                ref Vector3 __result)
    {
        bool outgoing=___launcher is Helicopter && ___origin.y>0f;
        var target=__instance.usedTarget.Thing as Helicopter;
        if(!outgoing && target is not {Airborne:true})return;
        Vector3 path=(___destination-___origin).Yto0();
        float length=path.sqrMagnitude;
        if(length<.0001f)return;
        float t=Mathf.Clamp01(Vector3.Dot(__result-___origin,path)/length);
        float rise=Mathf.Lerp(outgoing?___origin.y:0f,target?.VisualLift??0f,t);
        __result.z+=rise;
        if(outgoing && __instance.EquipmentDef?.GetModExtension<AircraftWeapon>()?.rocket==true && t*t*length<2.25f)
            __result.y=Helicopter.InsideTubeLayer;
        else if(rise>.45f)__result.y=Mathf.Max(__result.y,AltitudeLayer.Skyfaller.AltitudeFor()+.018f);
    }
}

// Change the orientation of the graphic only. ExactRotation remains the
// impact direction used by damage, cover, armor and other mods.
[HarmonyPatch(typeof(Projectile),"DrawAt")]
internal static class FlightTracer
{
    private static readonly AccessTools.FieldRef<Projectile,Thing> Shooter=AccessTools.FieldRefAccess<Projectile,Thing>("launcher");
    private static readonly AccessTools.FieldRef<Projectile,Vector3> Origin=AccessTools.FieldRefAccess<Projectile,Vector3>("origin");
    private static readonly AccessTools.FieldRef<Projectile,Vector3> End=AccessTools.FieldRefAccess<Projectile,Vector3>("destination");
    private static Quaternion TracerRotation(Projectile round)
    {
        var target=round.usedTarget.Thing as Helicopter;
        if(Shooter(round) is not Helicopter && target is not {Airborne:true})return round.ExactRotation;
        var start=Origin(round);
        var delta=(End(round)-start).Yto0();
        delta.z+=(target?.VisualLift??0f)-(Shooter(round) is Helicopter?start.y:0f);
        return delta.sqrMagnitude>.0001f?Quaternion.LookRotation(delta):round.ExactRotation;
    }
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        =>code.MethodReplacer(AccessTools.PropertyGetter(typeof(Projectile),nameof(Projectile.ExactRotation)),
            AccessTools.Method(typeof(FlightTracer),nameof(TracerRotation)));

    private static void Postfix(Projectile __instance,Vector3 __0)
    {
        if(Shooter(__instance) is not Helicopter ||
           __instance.EquipmentDef?.GetModExtension<AircraftWeapon>()?.rocket!=true)return;
        var start=Origin(__instance);
        float distance=(__0-new Vector3(start.x,0f,start.z+start.y)).MagnitudeHorizontal();
        Helicopter.DrawRocketMotor(__0,TracerRotation(__instance),distance,__instance.def.graphicData.drawSize.y);
    }
}
