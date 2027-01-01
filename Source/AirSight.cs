using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace LowSkies;

// The CE adapter supplies its actual target bounds. Vanilla has a 2D grid,
// so use the same height convention as the muzzle and the projected tracer.
public interface IFlightAim
{
    Vector3 AimPoint(LocalTargetInfo target);
    FloatRange RoofHeight(IntVec3 cell,RoofDef roof);
}

public static class AirSight
{
    public const float RisePerUnit=.84f;
    private const float WallHeight=2f;

    private static float BodyHeight(Thing thing)
    {
        if(thing is Pawn pawn){
            float standing=Mathf.Clamp(1.7f*Mathf.Sqrt(pawn.BodySize),.35f,3.8f);
            return pawn.GetPosture()==PawnPosture.Standing?standing:standing*.4f;
        }
        if(thing is Plant plant && plant.def.plant.IsTree)return 2.8f;
        return thing.def.Fillage==FillCategory.Full?WallHeight:thing.def.fillPercent;
    }

    internal static float AimHeight(Thing thing)
        => thing==null?.1f:Mathf.Max(.1f,BodyHeight(thing)*.5f);

    private static Vector3 AimPoint(LocalTargetInfo aim)
    {
        if(Ballistics.Current is IFlightAim adapter)return adapter.AimPoint(aim);
        var p=aim.Cell.ToVector3Shifted();
        p.y=AimHeight(aim.Thing);
        return p;
    }

    // Y on a launch point is the vertical screen offset saved with a round.
    // The grid traversal below works in physical height above the map.
    internal static bool Clear(Map map,Vector3 muzzle,LocalTargetInfo aim)
    {
        if(!aim.Cell.InBounds(map) || aim.Cell.Roofed(map))return false;
        muzzle.y/=RisePerUnit;
        return Trace(map,muzzle,AimPoint(aim),aim.Thing,true,out _);
    }

    // Visit every tile the ray crosses, including the part of a cell next
    // to the far edge of a roof. Sampling just its center misses grazing shots.
    // Normal roofs occupy a thin slab at wall height, thin rock is deeper,
    // and overhead mountain stops the whole approach.
    internal static bool Trace(Map map,Vector3 start,Vector3 end,Thing target,bool checkWalls,out float entry)
    {
        entry=0f;
        // A custom verb may supply invalid target bounds.
        if(float.IsNaN(start.sqrMagnitude) || float.IsNaN(end.sqrMagnitude) ||
           float.IsInfinity(start.sqrMagnitude) || float.IsInfinity(end.sqrMagnitude))return false;
        var cell=start.ToIntVec3();
        var last=end.ToIntVec3();
        if(!cell.InBounds(map) || !last.InBounds(map))return false;
        var d=end-start;
        int sx=d.x<0?-1:1,sz=d.z<0?-1:1;
        float dx=d.x==0?float.PositiveInfinity:1f/Mathf.Abs(d.x);
        float dz=d.z==0?float.PositiveInfinity:1f/Mathf.Abs(d.z);
        float tx=d.x==0?float.PositiveInfinity:Mathf.Abs(cell.x+(sx>0?1:0)-start.x)*dx;
        float tz=d.z==0?float.PositiveInfinity:Mathf.Abs(cell.z+(sz>0?1:0)-start.z)*dz;
        float enter=start.y;
        while(true){
            if(cell.x==last.x)tx=float.PositiveInfinity;
            if(cell.z==last.z)tz=float.PositiveInfinity;
            float exit=start.y+d.y*Mathf.Min(1f,Mathf.Min(tx,tz));
            float low=Mathf.Min(enter,exit);
            if(cell.GetRoof(map) is {} roof){
                if(roof.isThickRoof)return false;
                var slab=Ballistics.Current is IFlightAim adapter
                    ?adapter.RoofHeight(cell,roof):new FloatRange(WallHeight,roof.isNatural?4f:2.1f);
                if(low<=slab.max && Mathf.Max(enter,exit)>=slab.min)return false;
            }
            if(checkWalls && cell!=last && low<=WallHeight && !cell.CanBeSeenOverFast(map) &&
               (target==null || cell.GetEdifice(map)!=target))return false;
            if(cell==last)return true;
            entry=Mathf.Min(tx,tz);
            bool x=tx<=tz,z=tz<=tx;
            if(x){cell.x+=sx;tx+=dx;}
            if(z){cell.z+=sz;tz+=dz;}
            enter=exit;
        }
    }

    // Vanilla normally tests every wall, pawn and barricade as though the
    // round were level with it. Skip only a cell entirely below this round.
    // Vanilla still resolves intercept chances, friendly fire and shields.
    internal static bool CanIntercept(Projectile round,IntVec3 cell,Vector3 from,Vector3 end)
    {
        Vector3 diff=end-from;
        float t=1f;
        if(diff.x!=0)t=Mathf.Min(t,(cell.x+(diff.x>0?1:0)-from.x)/diff.x);
        if(diff.z!=0)t=Mathf.Min(t,(cell.z+(diff.z>0?1:0)-from.z)/diff.z);
        float low=Mathf.Lerp(from.y/RisePerUnit,AimHeight(round.usedTarget.Thing),t);
        var things=cell.GetThingList(round.Map);
        for(int i=0;i<things.Count;i++){
            Thing thing=things[i];
            if(thing==round || thing==round.Launcher)continue;
            if(thing is Helicopter {Airborne:true} || BodyHeight(thing)>=low)return true;
        }
        return false;
    }
}

[HarmonyPatch(typeof(Projectile),"CheckForFreeIntercept")]
internal static class ElevatedRound
{
    static bool Prefix(Projectile __instance,IntVec3 c,Vector3 ___origin,Vector3 ___destination)
        =>__instance.Launcher is not Helicopter || ___origin.y<=0f ||
          AirSight.CanIntercept(__instance,c,___origin,___destination);
}

// Dispersion and target movement can put a fired round on a different line
// than the one the crew checked. Keep the saved launch height, even after a
// reload, and stop a miss at a roof instead of damaging people underneath it.
[HarmonyPatch(typeof(Projectile),"CheckForFreeInterceptBetween")]
internal static class RoofImpact
{
    static void Prefix(Projectile __instance,Vector3 lastExactPos,ref Vector3 newExactPos,
                        Vector3 ___origin,Vector3 ___destination,out bool __state)
    {
        __state=false;
        if(__instance.Launcher is not Helicopter || ___origin.y<=0f ||
           !__instance.Spawned || __instance.def.projectile.flyOverhead)return;
        var a=lastExactPos;
        var b=newExactPos;
        var path=(___destination-___origin).Yto0();
        float length=path.sqrMagnitude;
        float high=___origin.y/AirSight.RisePerUnit,low=AirSight.AimHeight(__instance.usedTarget.Thing);
        a.y=length<.0001f?high:Mathf.Lerp(high,low,Vector3.Dot(a-___origin,path)/length);
        b.y=length<.0001f?low:Mathf.Lerp(high,low,Vector3.Dot(b-___origin,path)/length);
        if(AirSight.Trace(__instance.Map,a,b,null,false,out float entry))return;
        // A fast bullet can cross a roof and a pawn in a single tick. Let
        // vanilla check shields and other intercepts up to the blocked cell.
        // Never offer the rest of the segment to pawns under or past the roof.
        float distance=(newExactPos-lastExactPos).magnitude;
        newExactPos=Vector3.Lerp(lastExactPos,newExactPos,entry-.001f/Mathf.Max(distance,.001f));
        __state=true;
    }
    static void Postfix(Projectile __instance,bool __state,ref bool __result)
    {
        if(!__state || __result || !__instance.Spawned)return;
        __instance.Destroy();
        __result=true;
    }
}
