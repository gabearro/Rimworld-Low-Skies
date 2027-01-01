using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Vehicles;
using UnityEngine;

namespace LowSkies;

public sealed class FreightPod : Building
{
    private Graphic damagedGraphic;
    public bool Dented=>HitPoints*3<=MaxHitPoints*2;
    public override Graphic Graphic=>!Dented?base.Graphic:
        (damagedGraphic??=GraphicDatabase.Get<Graphic_Multi>("LowSkies/Cargo/DamagedPod",
            ShaderDatabase.Cutout,def.graphicData.drawSize,Color.white,Color.white,def.graphicData));
    public override int HitPoints {
        set{
            bool old=Spawned && Dented;
            base.HitPoints=value;
            if(Spawned && old!=Dented)Map.mapDrawer.MapMeshDirty(Position,MapMeshFlagDefOf.Things);
        }
    }
    internal void Crumple(float speed)
    {
        float fraction=Mathf.Lerp(.54f,.30f,Mathf.Clamp01(speed/6f));
        HitPoints=Mathf.Max(1,Mathf.Min(HitPoints,Mathf.RoundToInt(MaxHitPoints*fraction)));
        // Setting structural HP bypasses PostApplyDamage. A pod that has
        // just touched down must appear in the repair list before a reload.
        if(Spawned)Map.listerBuildingsRepairable.Notify_BuildingTookDamage(this);
    }
    public FreightHold Hold => GetComp<FreightHold>();
    public float LoadedMass => def.BaseMass + Hold.MassUsage;
    public string CargoSummary => $"Freight pod   {Hold.MassUsage:#,##0.##} / {Hold.MassCapacity:#,##0.##} kg";
    public string CargoManifest()
    {
        if(!Hold.innerContainer.Any)return CargoSummary+"\n\nThe freight pod is empty.";
        // A full pod of steel can be dozens of stacks. Keep details like
        // material and quality while combining identical stacks for display.
        var lines=Hold.innerContainer.GroupBy(item=>item.LabelNoCount)
            .Select(group=>$"{group.Key.CapitalizeFirst()}   × {group.Sum(item=>item.stackCount):N0}");
        return CargoSummary+"\n\n"+string.Join("\n",lines);
    }
    // The full suspended weight affects the cable and rotor wash. The
    // storage limit applies to goods alone and is independent of the cabin.
    internal float LoadFraction => Mathf.Clamp01(LoadedMass / Mathf.Max(1f,def.BaseMass + Hold.MassCapacity));
    public override string GetInspectString()
    {
        string main=base.GetInspectString();
        if(Dented)main=(main??"").TrimEnd()+"\nDamaged pod · You can repair, unload or recover it.";
        return (main.NullOrEmpty() ? "" : main.TrimEnd()+"\n")+
            $"Lift weight {LoadedMass:0.#} kg (includes the {def.BaseMass:0} kg frame)";
    }
}

public sealed class FreightProperties : CompProperties_Transporter
{
    public FreightProperties(){compClass=typeof(FreightHold);}
}

// Reuse the game's hauling system. Despawning a transport normally drops its
// load, so only bypass that behavior during a completed, validated lift.
public sealed class FreightHold : CompTransporter
{
    internal bool onHook;
    public override bool RequiresFuelingPort => false;
    public override void PostDeSpawn(Map map,DestroyMode mode=DestroyMode.Vanish)
    {
        if(!onHook){base.PostDeSpawn(map,mode);return;}
        groupID=-1;
        leftToLoad?.Clear();
    }
    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);
        if(!respawningAfterLoad && innerContainer.Count>0 && groupID<0)
            TransporterUtility.InitiateLoading(new List<CompTransporter>{this});
    }
    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        if(parent.Faction!=Faction.OfPlayer)yield break;
        yield return new Command_Action {
            defaultLabel="Pack freight",defaultDesc="Choose items for colonists to haul into this container. Finish loading before hooking it to a Trestle.",
            icon=SkyUI.Icon("Freight"), action=()=>Find.WindowStack.Add(new Dialog_LoadTransporters(parent.Map,new List<CompTransporter>{this}))
        };
        if(LoadingInProgressOrReadyToLaunch || innerContainer.Any)
            yield return new Command_Action {
                defaultLabel=AnythingLeftToLoad?"Cancel packing":"Unload freight",
                defaultDesc="End the loading order and place all stored items beside the container.",
                icon=SkyUI.Icon(AnythingLeftToLoad?"CancelPack":"Unpack"), action=()=>{
                    if(!CancelLoad() && innerContainer.Any) innerContainer.TryDropAll(parent.Position,parent.Map,ThingPlaceMode.Near);
                }};
    }
}

// Removing individual stacks does not always invalidate the transporter's
// cached mass. Read the actual items for this one kind of reusable container,
// including the mass shown in the base transport UI.
[HarmonyPatch(typeof(CompTransporter),nameof(CompTransporter.MassUsage),MethodType.Getter)]
internal static class CurrentPodMass
{
    static bool Prefix(CompTransporter __instance,ref float __result)
    {
        if(__instance is not FreightHold hold || hold.innerContainer==null)return true;
        __result=CollectionsMassCalculator.MassUsage(hold.innerContainer,IgnorePawnsInventoryMode.IgnoreIfAssignedToUnload,includePawnsMass:true);
        return false;
    }
}

[HarmonyPatch(typeof(Dialog_LoadTransporters),"AddPawnsToTransferables")]
internal static class NoRidersInFreight
{
    static bool Prefix(Dialog_LoadTransporters __instance,List<CompTransporter> ___transporters)
    {
        if(___transporters.Count!=1 || ___transporters[0] is not FreightHold)return true;
        var field=AccessTools.Field(typeof(Dialog_LoadTransporters),"tab");
        if(field?.FieldType.IsEnum==true)field.SetValue(__instance,Enum.Parse(field.FieldType,"Items"));
        return false;
    }
}

// A pod lives in the existing lsSling holder, outside the vehicle inventory.
// Keep VF's own mass, launch checks, cargo requests and ammunition limits
// scoped to the onboard hold, even when the carrier is fully loaded.
public sealed partial class Helicopter : IThingHolder
{
    private ThingOwner<FreightPod> sling;
    public FreightPod Pod => sling is {Count:>0} ? sling[0] : null;
    public float SuspendedMass => Pod?.LoadedMass ?? 0f;
    internal string CabinOverload()
    {
        if(!Spec.freightHook)return null;
        float over=MassUtility.InventoryMass(this)-GetStatValue(VehicleStatDefOf.CargoCapacity);
        return over>.001f?$"Unload at least {Mathf.Ceil(over*100f)/100f:0.##} kg from onboard storage. The pod has separate storage.":null;
    }
    ThingOwner IThingHolder.GetDirectlyHeldThings() => sling;
    void IThingHolder.GetChildHolders(List<IThingHolder> children)
    {
        // Pawn handles inventory, equipment, carrying and apparel. VF adds its seats.
        base.GetChildHolders(children);
        children.AddRange(handlers);
        if(Pod!=null)children.Add(Pod.Hold);
    }
    private void SaveSling()
    {
        Scribe_Deep.Look(ref sling,"lsSling",this);
    }
    public bool CanHook(FreightPod pod)=>HookProblem(pod)==null;
    internal string HookProblem(FreightPod pod)
    {
        if(!Spec.freightHook || Pod!=null)return "Choose a Trestle with a free hook.";
        if(pod==null || !pod.Spawned || pod.Map!=Map || pod.Faction!=Faction)
            return "Choose one of your freight pods on the ground.";
        if(!CableClear(pod.Position,SlingReach,pod))return $"Hover within {SlingReach} cells with a clear cable path.";
        if(pod.IsBurning())return "Put out the fire on the pod first.";
        foreach(var c in pod.OccupiedRect())if(c.Roofed(Map) || c.Fogged(Map))return "The whole pod needs open sky.";
        if(pod.Hold.AnythingLeftToLoad)return "Wait for the haulers to finish packing the pod.";
        if(pod.Hold.innerContainer.Any(t=>t is Pawn))return "Remove the passengers from the freight pod.";
        float goods=pod.Hold.MassUsage;
        if(goods>pod.Hold.MassCapacity)return $"The pod holds {pod.Hold.MassCapacity:0.#} kg of goods. Remove at least {Mathf.Ceil((goods-pod.Hold.MassCapacity)*10f)/10f:0.#} kg.";
        return CabinOverload();
    }
    private bool Hook(FreightPod pod)
    {
        if(!CanHook(pod))return false;
        sling??=new ThingOwner<FreightPod>(this);
        IntVec3 previous=pod.Position;
        Rot4 facing=pod.Rotation;
        pod.Hold.TryRemoveLord(Map);
        pod.Hold.onHook=true;
        try{pod.DeSpawn();}
        finally{pod.Hold.onHook=false;}
        if(!sling.TryAdd(pod,false))
        {
            GenSpawn.Spawn(pod,previous,Map,facing);
            return false;
        }
        statHandler.MarkAllDirty();
        return true;
    }
    public bool CanRelease(IntVec3 where,Rot4 facing,bool emergency=false)=>
        DeliveryProblem(where,facing,emergency)==null;

    private string DeliveryProblem(IntVec3 where,Rot4 facing,bool emergency)=>
        CheckPad(where,facing,emergency,out _);

    // Use the same clearance test for the preview, order and handoff.
    // The highlighted cell can be anywhere on the larger footprint.
    private string CheckPad(IntVec3 where,Rot4 facing,bool emergency,out IntVec3 blocked)
    {
        blocked=IntVec3.Invalid;
        if(Pod==null || !Spawned)return "The pod is no longer attached.";
        if(!where.InBounds(Map))return "Choose a site inside the map.";
        if(!emergency && !Position.InHorDistOf(where,SlingReach))return $"Hover within {SlingReach} cells of the pad.";
        var box=GenAdj.OccupiedRect(where,facing,Pod.def.size);
        if(!box.InBounds(Map))return "The entire pod must fit inside the map.";
        foreach(var c in box)
        {
            blocked=c;
            if(c.Fogged(Map))return "The entire pad must be visible.";
            if(c.Roofed(Map))return "Choose a pad clear of roofs.";
            var problem=FloorProblem(c,true);
            if(problem!=null)return problem;
            if(!c.GetTerrain(Map).affordances.Contains(Pod.def.terrainAffordanceNeeded))
                return "The ground cannot support the pod.";
        }
        blocked=IntVec3.Invalid;
        if(!emergency && !CableClear(where,SlingReach))return "Keep the cable path clear of roofs and obstacles.";
        return GenSpawn.WouldWipeAnythingWith(box,Pod.def,Map,t=>t!=this && t is not Plant && t is not Filth)?
            "Setting down the pod would destroy something on the pad.":null;
    }
    private bool SetPod(IntVec3 where,Rot4 facing,bool emergency=false)
    {
        if(!CanRelease(where,facing,emergency))return false;
        var pod=Pod;
        if(!sling.Remove(pod))return false;
        try{
            // The hoist puts us directly over the footprint. A new
            // impassable building would push pawns to walkable ground.
            // Exclude just this airborne vehicle for the registration.
            var grid=Map.thingGrid;
            bool above=Airborne && this.OccupiedRect().Overlaps(GenAdj.OccupiedRect(where,facing,pod.def.size));
            if(above)grid.Deregister(this);
            try{GenSpawn.Spawn(pod,where,Map,facing);}
            finally{if(above && Spawned)grid.Register(this);}
            statHandler.MarkAllDirty();
            return pod.Spawned;
        }
        finally{
            if(!pod.Spawned && !pod.Destroyed && pod.holdingOwner==null)sling.TryAdd(pod,false);
        }
    }
    partial void ReleaseCargoOnLoss()
    {
        if(!Spawned||Pod==null)return;
        if(Spill!=null)Pod.Crumple(fall?.Speed??0f);
        foreach(var c in GenRadial.RadialCellsAround(Position,14f,true))
            if(SetPod(c,Rot4.North,true) || SetPod(c,Rot4.East,true))return;
        Pod.Hold.innerContainer.TryDropAll(Position,Map,ThingPlaceMode.Near);
    }
}
