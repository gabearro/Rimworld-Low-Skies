using CombatExtended;
using CombatExtended.Lasers;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace LowSkies.Compatibility;

// The renderer uses map Z for apparent height. CE uses real Y and projects
// through BaseTrajectoryWorker. Let CE keep its native collisions, drop,
// suppression, ricochets and target sampling in map space.
[HarmonyPatch(typeof(CE_Utility),nameof(CE_Utility.GetBoundsFor),new[]{typeof(Thing)})]
internal static class AirProjection
{
    internal const float RisePerUnit=AirSight.RisePerUnit;
    // CE saves the launcher, weapon and shot height, but not its optional
    // mount reference. Recover the render path for an already released
    // round without changing its live collision or damage data.
    internal static bool FromAircraft(ProjectileCE p)=>p.launcher is Helicopter &&
        (p.mount==p.launcher || (p.mount==null && p.equipmentDef!=null && p.shotHeight>0f));
    private static void Postfix(Thing __0,ref Bounds __result)
    {
        if(__0 is not Helicopter {Airborne:true} craft)return;
        // GetBoundsFor normally samples a pawn's DrawPos. Its offset is
        // vertical for a rotorcraft. Do not shift the hit box several
        // cells north, beyond the ray and the registered vehicle.
        Vector3 p=craft.GroundCenter;
        p.y=__result.center.y;
        __result.center=p;
    }
}

// CE normally omits a calculated destination from the save. Some builds
// restore it before gravity is available, so the first tick would send
// the round off the map. Let CE finish loading, then repair only an
// invalid trajectory on a shot from one of our helicopters.
[HarmonyPatch(typeof(ProjectileCE),nameof(ProjectileCE.ExposeData))]
internal static class RestoreAircraftTrajectory
{
    private static void Postfix(ProjectileCE __instance)
    {
        if(Scribe.mode!=LoadSaveMode.PostLoadInit)return;
        var p=__instance;
        if(float.IsFinite(p.Destination.x) && float.IsFinite(p.Destination.y))return;
        if(!AirProjection.FromAircraft(p) || p.GravityPerWidth<=0f ||
           p.TrajectoryWorker is not LerpedTrajectoryWorker trajectory)return;
        var end=trajectory.Destination(p.origin,p.shotRotation,p.shotHeight,p.shotSpeed,p.shotAngle,p.GravityPerWidth);
        if(float.IsFinite(end.x) && float.IsFinite(end.y))p.Destination=end;
    }
}

[HarmonyPatch(typeof(ProjectileCE),nameof(ProjectileCE.DrawPos),MethodType.Getter)]
internal static class ProjectShots
{
    private static void Postfix(ProjectileCE __instance,ref Vector3 __result)
    {
        bool outgoing=AirProjection.FromAircraft(__instance);
        var target=__instance.intendedTarget.Thing as Helicopter;
        if(!outgoing && target is not {Airborne:true})return;
        Vector3 p=__instance.ExactPosition;
        if(target is {Airborne:true}){
            // Bring the visible end of return fire up to the moving airframe.
            // Keep the actual ray and the VF hit location on the map.
            var start=new Vector3(__instance.origin.x,0f,__instance.origin.y);
            var path=target.GroundCenter-start;
            float t=Vector3.Dot(p-start,path)/Mathf.Max(.01f,path.sqrMagnitude);
            float focus=Mathf.Clamp01(1f-Mathf.Abs(1f-t));
            __result.z=Mathf.Lerp(__result.z,p.z+target.VisualLift,focus);
        }
        if(outgoing && __instance.FlightTicks==0 && __instance.equipmentDef?.GetModExtension<AircraftWeapon>()?.rocket==true)
            __result.y=Helicopter.InsideTubeLayer;
        else if(__result.z-p.z>.45f)__result.y=Mathf.Max(__result.y,AltitudeLayer.Skyfaller.AltitudeFor()+.018f);
    }
}
[HarmonyPatch(typeof(ProjectileCE),nameof(ProjectileCE.DrawRotation),MethodType.Getter)]
internal static class ProjectTracer
{
    private static void Postfix(ProjectileCE __instance,ref Quaternion __result)
    {
        if(!AirProjection.FromAircraft(__instance))return;
        var delta=__instance.ExactPosition-__instance.LastPos;
        delta.z+=AirProjection.RisePerUnit*delta.y;
        delta.y=0f;
        if(delta.sqrMagnitude>.0001f)__result=Quaternion.LookRotation(delta);
    }
}

// CE hides a pawn's projectile on tick zero. The end of our launcher
// is already outside the airframe. Show that first half-emerged frame,
// then let CE draw the rocket while the motor follows its projected path.
[HarmonyPatch(typeof(ProjectileCE),nameof(ProjectileCE.DrawAt))]
internal static class ProjectRocket
{
    private static void Postfix(ProjectileCE __instance,Vector3 __0)
    {
        if(!AirProjection.FromAircraft(__instance) ||
           __instance.equipmentDef?.GetModExtension<AircraftWeapon>()?.rocket!=true)return;
        var size=__instance.def.graphicData.drawSize;
        if(__instance.FlightTicks==0){
            Graphics.DrawMesh(MeshPool.GridPlane(size),__0,Quaternion.AngleAxis(((Helicopter)__instance.launcher).Heading,Vector3.up),
                              __instance.def.DrawMatSingle,0);
            return;
        }
        var start=new Vector3(__instance.origin.x,0f,__instance.origin.y+__instance.shotHeight*AirProjection.RisePerUnit);
        Helicopter.DrawRocketMotor(__0,__instance.DrawRotation,(__0-start).MagnitudeHorizontal(),size.y);
    }
}

// The instant weapon path makes its own beam instead of drawing a moving
// round. CE starts that beam one extra barrel length ahead of the ray. Our
// ray already starts at the tip. Leave reflections and the impact alone.
[HarmonyPatch(typeof(LaserBeamCE),nameof(LaserBeamCE.SpawnBeam))]
internal static class ProjectBeam
{
    private static void Prefix(LaserBeamCE __instance,ref Vector3 __0,Vector3 __1)
    {
        if(!AirProjection.FromAircraft(__instance) ||
           (__0-__instance.Origin).MagnitudeHorizontalSquared()>4f)return;
        __0=new Vector3(__instance.origin.x,__1.y,__instance.origin.y+__instance.shotHeight*AirProjection.RisePerUnit);
    }
}

// CE also passes the unprojected impact into its spark/fleck renderer.
// Project only the visual location. Keep the impact cell, explosion center
// and damage on the real map, including a helicopter over a roof.
[HarmonyPatch(typeof(ProjectileImpactFX.ImpactFleckThrower),nameof(ProjectileImpactFX.ImpactFleckThrower.ThrowFleck))]
internal static class ProjectImpact
{
    private static void Prefix(ref Vector3 __0,Map __2,Thing __5)
    {
        if(__5 is not Helicopter {Airborne:true} craft || __2==null)return;
        var point=__0+Vector3.forward*craft.VisualLift;
        if(point.InBounds(__2))__0=point;
    }
}
