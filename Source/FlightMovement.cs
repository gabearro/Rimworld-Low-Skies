using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using SmashTools;
using UnityEngine;
using Vehicles;
using Verse;

namespace LowSkies;

// Airborne vehicles have no ground speed or standable path. Offer the normal
// order for the actual cell under the mouse, including roofs and open water.
public sealed class FlightMoveProvider : FloatMenuOptionProvider_Vehicle
{
    internal static bool Pilotable(Pawn pawn,Map map)=>
        pawn is Helicopter {Airborne:true,Spawned:true} h && h.Map==map &&
        !map.Disposed && h.Faction==Faction.OfPlayer && !h.Destroyed;

    protected override bool SelectedVehicleValid(VehiclePawn vehicle,FloatMenuContext context)
        => Pilotable(vehicle,context.map);

    protected override bool AppliesInt(FloatMenuContext context)
        => context.allSelectedPawns.All(p=>p is Helicopter && p.Faction==Faction.OfPlayer);

    protected override FloatMenuOption GetSingleOption(FloatMenuContext context)
    {
        // The selector reuses the list. Hold this selection for the deferred
        // menu action, just as a direct right-click would.
        var ships=context.ValidSelectedPawns.Cast<VehiclePawn>().ToList();
        if(ships.Count==0)return null;
        // Preserve vetoes from VF components and other mods. Perform these
        // before opening the controller, as the normal vehicle provider does.
        if(ships.Count==1 && ships[0] is Helicopter ship){
            foreach(var comp in ship.AllComps){
                if(comp is not VehicleComp module)continue;
                var result=module.CanMove(context);
                if(result.Accepted)continue;
                Messages.Message(result.Reason,MessageTypeDefOf.RejectInput,false);
                return null;
            }
            if(!ship.CanAcceptMove){
                Messages.Message(ship.SteeringProblem,ship,MessageTypeDefOf.RejectInput,false);
                return null;
            }
        }
        var cell=context.ClickedCell;
        return new FloatMenuOption("GoHere".Translate(),()=>{
            ships.RemoveAll(p=>!Pilotable(p,Find.CurrentMap) || !Find.Selector.IsSelected(p));
            if(ships.Count==1)VehicleOrientationController.StartOrienting(ships[0],cell,cell);
            else if(ships.Count>1)VehicleOrientationController.StartOrienting(ships,cell,cell);
        },MenuOptionPriority.GoHere){
            // VF intercepts a multiselect isGoto to look for a standable
            // ground cell before this action. Start its controller here.
            isGoto=!context.IsMultiselect,autoTakeable=true,autoTakeablePriority=10f
        };
    }
}

// For a mixed ground selection let VF and RimWorld issue the ordinary order
// to the ground units. Their formation code otherwise includes every selected
// vehicle, even one whose own provider rejected a ground move.
[HarmonyPatch(typeof(FloatMenuMakerMap),nameof(FloatMenuMakerMap.GetOptions))]
internal static class SeparateGroundOrders
{
    static void Prefix(ref List<Pawn> selectedPawns)
    {
        if(selectedPawns.Count<2 || !selectedPawns.Exists(p=>p is Helicopter {Airborne:true}) ||
           !selectedPawns.Exists(p=>p is not Helicopter))return;
        selectedPawns=selectedPawns.FindAll(p=>p is not Helicopter {Airborne:true});
    }
}

// VF handles the mouse, thresholds, rotation, sounds, ghost, cancellation
// and order confirmation. Only distinguish air clearance from road clearance.
[HarmonyPatch(typeof(VehicleOrientationController),"CanFitAt")]
internal static class FlightClearance
{
    static bool Prefix(VehiclePawn vehicle,IntVec3 cell,Rot8 rot,ref bool __result)
    {
        if(vehicle is not Helicopter h)return true;
        __result=FlightMoveProvider.Pilotable(h,Find.CurrentMap) && h.Inside(cell) && h.CanAcceptMove;
        if(__result && rot.IsValid && !h.CableBusy && !cell.Fogged(h.Map)){
            // The VF ghost indicates a valid hover. Its outline indicates
            // whether a subsequent Turn off would be safe at this bearing.
            var facing=Helicopter.LandingFacing(rot.AsAngle);
            SkyUI.Edge(h.VehicleRect(cell,facing),h.CanSetDown(cell,facing));
        }
        return false;
    }
}

// Keep VF's own group line, rotation keys and preview. Assign only air cells,
// without snapping to a road or routing over the map edge into a caravan.
[HarmonyPatch(typeof(VehicleOrientationController),"RecomputeDestinations")]
internal static class FlightFormation
{
    static bool Prefix(List<VehiclePawn> ___vehicles,List<IntVec3> ___dests,IntVec3 ___start,IntVec3 ___end)
    {
        if(___vehicles.Count<2 || ___vehicles.Exists(p=>p is not Helicopter {Airborne:true}))return true;
        var ships=___vehicles;
        if(___start==___end){
            var center=new IntVec3(Mathf.RoundToInt((float)ships.Average(h=>h.Position.x)),0,
                                  Mathf.RoundToInt((float)ships.Average(h=>h.Position.z)));
            for(int i=0;i<ships.Count;i++)___dests[i]=___start+(ships[i].Position-center);
        }else{
            // Rank along the drawn line to avoid crossing paths. Don't
            // reorder the controller's original selection.
            var delta=___end-___start;
            var order=Enumerable.Range(0,ships.Count).OrderBy(i=>ships[i].Position.x*delta.x+ships[i].Position.z*delta.z);
            int k=0;
            foreach(int i in order)
                ___dests[i]=Vector3.Lerp(___start.ToVector3(),___end.ToVector3(),(float)k++/(ships.Count-1)).ToIntVec3();
        }
        return false;
    }
}

// This is the final handoff from the installed orientation controller. Read
// the queue key on release, exactly when VF would add a path to its queue.
[HarmonyPatch(typeof(FloatMenuOptionProvider_OrderVehicle),"PawnGotoAction")]
internal static class FlightDestination
{
    static bool Prefix(VehiclePawn vehicle,IntVec3 gotoLoc,Rot8 rot)
    {
        if(vehicle is not Helicopter h)return true;
        if(FlightMoveProvider.Pilotable(h,Find.CurrentMap) && Find.Selector.IsSelected(h) &&
           h.FlyOrder(gotoLoc,rot.IsValid?Mathf.RoundToInt(rot.AsAngle):-1,KeyBindingDefOf.QueueOrder.IsDownEvent))
            FleckMaker.Static(gotoLoc,h.Map,FleckDefOf.FeedbackGoto);
        return false;
    }
}
