using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Vehicles;
using Vehicles.Rendering;
using Verse;

namespace LowSkies;

// VF knows when a vehicle is on the world map, but a local flight remains
// spawned. The pilot can change the refill target and the auto-refuel switch
// while flying. Leave actual fuel transfer to the ground crew.
[HarmonyPatch(typeof(Gizmo_RefuelableFuelTravel),"UpdateDisableStatus")]
internal static class FlightFuelGizmo
{
    static bool Prefix(CompFueledTravel ___refuelable,ref bool ___refuelFromInventoryDisabled,
                       ref string ___refuelFromInventoryDisabledReason)
    {
        if(___refuelable.Vehicle is not Helicopter {Airborne:true} ship)return true;
        ___refuelFromInventoryDisabled=true;
        ___refuelFromInventoryDisabledReason="VF_CantRefuelWhileFlying".Translate(ship.LabelCap);
        return false;
    }
}

[HarmonyPatch]
internal static class GroundRefueling
{
    static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(WorkGiver_RefuelVehicle),nameof(WorkGiver_RefuelVehicle.CanRefuel));
        yield return AccessTools.Method(typeof(WorkGiver_RemoveFuelFromVehicle),nameof(WorkGiver_RemoveFuelFromVehicle.CanRemoveFuel));
    }
    static bool Prefix(VehiclePawn vehicle)=>vehicle is not Helicopter {Airborne:true};
}

// The pilot can lift off while a worker is on the way or a cargo dialog
// is open. Check the same condition at handoff, before moving any items.
[HarmonyPatch]
internal static class GroundFuelTransfer
{
    static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(CompFueledTravel),nameof(CompFueledTravel.Refuel),new[]{typeof(List<Thing>)});
        yield return AccessTools.Method(typeof(CompFueledTravel),nameof(CompFueledTravel.ConsumeFuelFromInventory));
        yield return AccessTools.Method(typeof(CompFueledTravel),nameof(CompFueledTravel.EjectFuel));
    }
    static bool Prefix(CompFueledTravel __instance)=>__instance.Vehicle is not Helicopter {Airborne:true};
}

// VF halves the normal rate when a drafted vehicle's ground path is idle.
// Flight uses a separate path. Retain the idle rate when hovering and count
// moving, climbing and winching as running under power.
[HarmonyPatch(typeof(CompFueledTravel),nameof(CompFueledTravel.ConsumptionRatePerTick),MethodType.Getter)]
internal static class FlightConsumption
{
    static void Postfix(CompFueledTravel __instance,ref float __result)
    {
        const FuelConsumptionCondition idle=FuelConsumptionCondition.Drafted|FuelConsumptionCondition.Moving;
        if(__instance.Vehicle is Helicopter {Spawned:true,Airborne:true} h &&
           (h.Mode!=FlightMode.Hover || h.InMotion || h.CableBusy) &&
           (__instance.FuelCondition & idle)==idle && !h.vehiclePather.Moving)
            __result*=2f;
    }
}
