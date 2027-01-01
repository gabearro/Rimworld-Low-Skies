using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace LowSkies;

// VF owns the installed-node list and restores it after load. The upgrade
// definition is shared and read-only. Only the aircraft holds the active kit.
public sealed class MissionUpgrade : Upgrade
{
    public int reach, aimReduction;
    public override bool UnlockOnLoad=>true;
    public override void Unlock(VehiclePawn vehicle,bool unlockingPostLoad)
    {
        if(vehicle is Helicopter h)h.Mission=this;
    }
    public override void Refund(VehiclePawn vehicle)
    {
        if(vehicle is Helicopter h && h.Mission==this)h.Mission=null;
    }
    public override IEnumerable<UpgradeTextEntry> UpgradeDescription(VehiclePawn vehicle)
    {
        if(reach>0)yield return new UpgradeTextEntry("Cable reach",$"+{reach} cells",UpgradeEffectType.Positive);
        if(aimReduction>0)yield return new UpgradeTextEntry("Mount aim time",$"-{aimReduction}%",UpgradeEffectType.Positive);
    }
}

public sealed partial class Helicopter
{
    internal MissionUpgrade Mission;
    public int RescueRadius=>Spec.rescueRadius==0?0:Spec.rescueRadius+(Mission?.reach??0);
    public int SlingReach=>Spec.freightHook?7+(Mission?.reach??0):0;
    public float MountAimFactor=>1f-(Mission?.aimReduction??0)*.01f;
    public bool Refitting=>CompUpgradeTree?.Upgrading==true;
    internal const string RefitLock="Finish or cancel the upgrade first.";
    // Normal map travel and precision maneuvers respond to the same VF
    // flight stat, including damage, settings and the Kestrel engine refit.
    public float LocalSpeed=>Spec.mapSpeed*FlightSpeedFactor;
    public float ManeuverSpeed=>Spec.maneuverSpeed*FlightSpeedFactor;
    private float FlightSpeedFactor {
        get {
            float nominal=VehicleDef.GetStatValueAbstract(VehicleStatDefOf.FlightSpeed);
            float ratio=nominal>0f?CompVehicleLauncher.FlightSpeed/nominal:1f;
            return Mathf.Clamp(ratio,.4f,1.10f);
        }
    }

    public override IEnumerable<InspectTabBase> GetInspectTabs()
    {
        var tabs=base.GetInspectTabs();
        return Airborne?tabs?.Where(t=>t is not ITab_Vehicle_Upgrades):tabs;
    }
    // Never discard cargo or fuel when removing capacity. Check again at
    // completion in case somebody loaded or refuelled during construction.
    internal string RemovalProblem(UpgradeNode node)
    {
        foreach(var stat in node.upgrades.OfType<StatUpgrade>()){
            if(stat.statCategories!=null)foreach(var change in stat.statCategories)
                if(change.def==VehicleStatUpgradeCategoryDefOf.FuelCapacity &&
                   CompFueledTravel.Fuel>CompFueledTravel.FuelCapacity-change.value+.001f)
                    return "Use or drain the reserve fuel before removing the tank.";
            if(stat.vehicleStats!=null)foreach(var change in stat.vehicleStats)
                if(change.def==VehicleStatDefOf.CargoCapacity && change.value>0f &&
                   MassUtility.InventoryMass(this)>GetStatValue(change.def)-change.value+.001f)
                    return "Unload the excess cargo before removing the supports.";
        }
        return null;
    }
}

// VF can eject the crew immediately when an upgrade is ordered. Closing
// the tab alone does not protect against a previously opened multi-selection.
[HarmonyPatch]
internal static class GroundRefits
{
    static IEnumerable<MethodBase> TargetMethods()
    {
        foreach(string name in new[]{nameof(CompUpgradeTree.StartUnlock),nameof(CompUpgradeTree.RemoveUnlock),
            nameof(CompUpgradeTree.FinishUnlock),nameof(CompUpgradeTree.ResetUnlock)})
            yield return AccessTools.Method(typeof(CompUpgradeTree),name);
    }
    static bool Prefix(CompUpgradeTree __instance,UpgradeNode node,MethodBase __originalMethod)
    {
        if(__instance.Vehicle is not Helicopter h)return true;
        if(!h.Spawned || h.Airborne || h.CompVehicleLauncher.inFlight || node==null)return false;
        if(!__instance.Props.def.nodes.Contains(node))return false;
        bool removing=__originalMethod.Name is nameof(CompUpgradeTree.RemoveUnlock) or nameof(CompUpgradeTree.ResetUnlock) ||
            (__originalMethod.Name==nameof(CompUpgradeTree.FinishUnlock) && __instance.upgrade?.Removal==true);
        if(removing){
            if(!__instance.NodeUnlocked(node) || !__instance.LastNodeUnlocked(node))return false;
            var problem=h.RemovalProblem(node);
            if(problem==null)return true;
            Messages.Message(problem,h,MessageTypeDefOf.RejectInput,false);
            return false;
        }
        if(__instance.NodeUnlocked(node) || __instance.Disabled(node) || !__instance.PrerequisitesMet(node))return false;
        if(node.upgrades?.FirstOrDefault() is HardpointUpgrade rail){
            if(__originalMethod.Name==nameof(CompUpgradeTree.FinishUnlock) &&
                __instance.Upgrading && __instance.NodeUnlocking!=node)return false;
            string reason=h.RailProblem(rail);
            if(reason!=null){
                Messages.Message(reason,h,MessageTypeDefOf.RejectInput,false);
                return false;
            }
        }
        return true;
    }
    static void Postfix(CompUpgradeTree __instance)
    {
        if(__instance.Vehicle is Helicopter h)h.statHandler.MarkAllDirty();
    }
}

[HarmonyPatch(typeof(CompVehicleLauncher),nameof(CompVehicleLauncher.CanLaunchWithCargoCapacity))]
internal static class RefitLaunchLock
{
    static bool Prefix(CompVehicleLauncher __instance,ref string disableReason,ref bool __result)
    {
        if(__instance.Vehicle is not Helicopter h)return true;
        var problem=h.Refitting?Helicopter.RefitLock:h.CabinOverload()??h.RepairBeforeFlight();
        if(problem==null && h.Spawned && h.Airborne){
            problem=h.AirborneLaunchProblem();
            if(problem==null && h.Position.Roofed(h.Map)){
                disableReason=h.AboveRoofLaunchProblem();
                __result=disableReason==null;
                return false;
            }
        }
        if(problem==null)return true;
        disableReason=problem;
        __result=false;
        return false;
    }
}
