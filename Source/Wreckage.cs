using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace LowSkies;

// This object lives only for the synchronous destruction of one aircraft.
// No map scan or item lookup after the fact. The two sources are the
// aircraft's original ThingOwner and VF's own container of wreck salvage.
internal sealed class DebrisField
{
    private readonly Helicopter craft;
    private readonly Map map;
    private readonly Vector3 end,along,right;
    private readonly bool moving;
    private readonly float length,width;
    private readonly List<IntVec3> used=new();
    internal bool Refunding,Refunded;
    internal int Cargo,Salvage;
    internal DebrisField(Helicopter craft,Descent path)
    {
        this.craft=craft;
        map=craft.Map;
        end=craft.Position.ToVector3Shifted();
        moving=path.Speed>.7f;
        along=moving?new Vector3(path.dx,0f,path.dz).normalized:Quaternion.AngleAxis(craft.Heading,Vector3.up)*Vector3.forward;
        right=new Vector3(along.z,0,-along.x);
        float mass=Mathf.Clamp01(craft.Spec.dryMass/2100f);
        width=moving?Mathf.Min(4.85f,2.7f+path.Speed*.17f+mass*.7f):4.75f;
        float slide=path.Touched?(end-path.touchdown).magnitude:0f;
        // A part torn off a long tail or on first contact comes to rest
        // earlier than the fuselage. Even a short, violent stop throws
        // light fragments out to either side of the final approach.
        float span=2.8f+1.48f*path.Speed+Mathf.Max(0,craft.def.size.z-5)*1.1f+mass*1.3f;
        length=moving?Mathf.Clamp(Mathf.Max(slide+craft.Border+3f,span),5f,20f):width;
    }

    internal IntVec3 PodSite(int side)=>(end-along*(moving?Mathf.Max(13f,length+.75f):9.5f)+right*(side*3.1f)).ToIntVec3();

    private bool Open(IntVec3 c,Thing t)
    {
        if(!c.InBounds(map) || c.Fogged(map) || c.Roofed(map) || !c.Standable(map) ||
           c.GetTerrain(map).IsWater || c.GetEdifice(map)!=null)return false;
        foreach(var other in c.GetThingList(map)){
            if(other is Pawn or Building or Frame or Blueprint || other.def.category==ThingCategory.Item ||
               SurfaceFire.OnPad(other,craft) || GenSpawn.SpawningWipes(t.def,other.def))return false;
        }
        // Never scatter through a wall, into a sealed room or across a ridge.
        return GenSight.LineOfSight(craft.Position,c,map,true);
    }
    private float Separation(IntVec3 c)
    {
        float nearest=16f;
        for(int i=0;i<used.Count;i++)nearest=Mathf.Min(nearest,c.DistanceToSquared(used[i]));
        return nearest;
    }
    private IntVec3 Spot(Thing t,Vector3 desired)
    {
        var best=IntVec3.Invalid;
        float lowest=float.MaxValue;
        foreach(var c in GenRadial.RadialCellsAround(desired.ToIntVec3(),4.4f,true)){
            var delta=c.ToVector3Shifted()-end;
            float lateral=Mathf.Abs(Vector3.Dot(delta,right));
            float back=-Vector3.Dot(delta,along);
            if(moving){
                if(back<-.65f || back>length+1f || lateral>width+.6f)continue;
                if(back<craft.Border+1.25f && lateral<2.1f)continue;
            }else if(delta.magnitude>width+1f || delta.sqrMagnitude<5f)continue;
            float score=(c.ToVector3Shifted()-desired).sqrMagnitude+Mathf.Max(0,5f-Separation(c))*1.65f;
            if(score>=lowest || !Open(c,t))continue;
            lowest=score;
            best=c;
            if(score<.35f)break;
        }
        return best;
    }
    internal void Scatter(ThingOwner owner,bool cargo)
    {
        var parts=owner.Where(t=>t.def.category==ThingCategory.Item && t is not Corpse && t.stackCount>0)
            .OrderByDescending(t=>t.GetStatValue(StatDefOf.Mass)*Mathf.Sqrt(t.stackCount)).ToArray();
        if(parts.Length==0)return;
        // Isolate pattern randomness from VF's rolls for recovered material.
        Rand.PushState(craft.thingIDNumber+(cargo?315:772));
        try{
            float turn=Rand.Range(0f,Mathf.PI*2f);
            for(int i=0;i<parts.Length;i++){
                var item=parts[i];
                float rank=(i+Rand.Range(.14f,.86f))/parts.Length;
                Vector3 desired;
                if(moving){
                    float back=Mathf.Lerp(1.2f,length,rank);
                    float side=Rand.Range(-width,width)*Mathf.Lerp(1f,.57f,rank);
                    if(back<craft.Border+1f && Mathf.Abs(side)<2.35f)side=side<0?-2.65f:2.65f;
                    desired=end-along*back+right*side;
                }else{
                    turn+=2.4f;
                    desired=end+new Vector3(Mathf.Cos(turn),0f,Mathf.Sin(turn))*Mathf.Lerp(2.3f,width,rank);
                }
                var spot=Spot(item,desired);
                if(!spot.IsValid)continue;
                if(!owner.TryDrop(item,spot,map,ThingPlaceMode.Direct,out var dropped))continue;
                used.Add(spot);
                if(cargo){
                    Cargo++;
                    dropped.SetForbidden(true,false);
                }else Salvage++;
            }
        }
        finally{Rand.PopState();}
        // Anything without a safe cell remains in its source container for
        // the framework's ordinary near-placement pass.
    }
}

public sealed partial class Helicopter
{
    internal DebrisField Spill {get; private set;}
    private void BreakUp(Descent path,Map map)
    {
        var field=Spill=new DebrisField(this,path);
        try{
            if(Pod!=null){
                // A short impact may leave no time for an early release.
                // Keep the entire sealed pod clear of the debris field.
                Pod.Crumple(path.Speed);
                foreach(int side in new[]{1,-1}){
                    if(SafePodSite(field.PodSite(side),padFacing,5.5f,out var at,out var turn) &&
                       SetPod(at,turn,true))break;
                }
            }
            ReleaseMagazines();
            field.Scatter(inventory.innerContainer,true);
            Kill(null,DestroyMode.KillFinalize,false);
        }
        finally{Spill=null;}
        Log.Message($"[Low Skies] {ThingID} debris trail placed {field.Cargo} cargo and {field.Salvage} salvage stacks on map {map.uniqueID}.");
    }
}

// VF can reach the same refund helper through VehiclePawn.Destroy and the
// subsequent base Thing.Destroy. Authorize a single refund for this wreck.
[HarmonyPatch(typeof(Ext_Vehicles),nameof(Ext_Vehicles.RefundMaterials),
    new[]{typeof(VehiclePawn),typeof(Map),typeof(DestroyMode),typeof(float)})]
internal static class CrashRefund
{
    static bool Prefix(VehiclePawn vehicle,DestroyMode mode,out DebrisField __state)
    {
        __state=null;
        if(mode!=DestroyMode.KillFinalize || vehicle is not Helicopter {Spill:{} field})return true;
        if(field.Refunded)return false;
        field.Refunded=field.Refunding=true;
        __state=field;
        return true;
    }
    static void Finalizer(DebrisField __state)
    {
        if(__state!=null)__state.Refunding=false;
    }
}

[HarmonyPatch(typeof(Ext_Vehicles),nameof(Ext_Vehicles.TryDropAllOutsideVehicle))]
internal static class CrashSalvage
{
    static bool Prefix(ThingOwner container,Map map,CellRect cellRect,ref bool __result)
    {
        var center=cellRect.CenterCell;
        if(map==null || !center.InBounds(map))return true;
        foreach(var t in map.thingGrid.ThingsListAtFast(center)){
            if(t is not Helicopter {Spill:{Refunding:true} field} h || h.Position!=center)continue;
            field.Scatter(container,false);
            if(container.Count>0)return true;
            __result=true;
            return false;
        }
        return true;
    }
}
