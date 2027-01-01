using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using SmashTools;
using UnityEngine;
using Vehicles;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    VehiclePawn truck;
    IntVec3 ParkingBay=>Relative(7,12);
    IntVec3 HoverTile=>Relative(7,-12);

    void SetupGestureComparison()
    {
        Flat(origin,80,62);
        HoldBystanders();
        GuideLight();
        truck=VehicleSpawner.GenerateVehicle(DefDatabase<VehicleDef>.GetNamed("VVE_Mule"),Faction.OfPlayer);
        truck.CompFueledTravel.Refuel(truck.CompFueledTravel.FuelCapacity);
        GenSpawn.Spawn(truck,Relative(-18,12),map,Rot4.North);
        Crew(truck,"driver");
        truck.ignition.Drafted=true;
        Check(truck.Drafted && truck.CanMoveFinal,"a running VVE Mule with a driver for the control case");
        h=Make("Lantern",Relative(-18,-12));
        Crew(h,"pilot");
        SelectCraft(h);
        SwitchEngine(h);
        CameraAt(origin,22);
        phase=1;
    }

    (bool dragging,int angle) Gesture(VehiclePawn craft,IntVec3 where,IntVec3 offset,bool hold,bool commit)
    {
        Find.Selector.ClearSelection();
        Find.Selector.Select(craft,false,false);
        var menu=FloatMenuMakerMap.GetOptions(new List<Pawn>{craft},where.ToVector3Shifted(),out _);
        var action=FloatMenuMakerMap.GetAutoTakeOption(menu);
        Check(action!=null && action.isGoto && action.Label=="GoHere".Translate() && action.autoTakeablePriority==10f,
            "automatic VF Go here for "+craft.def);
        OrderEvent(EventType.MouseDown,where);
        var drag=ActiveDrag;
        Check(drag?.IsTargeting==true && !Find.Selector.gotoController.Active,"native VehicleOrientationController for "+craft.def);
        var state=Traverse.Create(drag);
        if(hold)state.Field("timeHeldDown").SetValue(.51f);
        OrderEvent(EventType.MouseDrag,where+offset);
        var start=state.Field("start").GetValue<IntVec3>();
        var end=state.Field("end").GetValue<IntVec3>();
        var heading=state.Property("Rotation").GetValue<Rot8>();
        bool turned=state.Property("IsDragging").GetValue<bool>();
        Check(start==where && end==where,"press point stays fixed as the vehicle destination");
        if(commit)OrderEvent(EventType.MouseUp,where+offset);
        else OrderEvent(EventType.KeyDown,where+offset,key:KeyBindingDefOf.Cancel.MainKey);
        Check(!drag.IsTargeting,"end VF input with "+(commit?"release":"cancel"));
        return (turned,heading.IsValid?Mathf.RoundToInt(heading.AsAngle):-1);
    }

    void CompareGestures()
    {
        if(phase==1 && h.HoverReady){
            foreach(var d in new[]{IntVec3.Zero,IntVec3.North,IntVec3.NorthEast,IntVec3.East,IntVec3.SouthEast,
                        IntVec3.South,IntVec3.SouthWest,IntVec3.West,IntVec3.NorthWest,IntVec3.Zero}){
                bool hold=d==IntVec3.Zero && triedClick;
                var ground=Gesture(truck,ParkingBay,d,hold,false);
                var air=Gesture(h,HoverTile,d,hold,false);
                Write($"GESTURE  {d} hold {hold} | Mule {ground} | Lantern {air}");
                Check(ground==air && ground.dragging==(d!=IntVec3.Zero || hold),"same drag threshold, hold and facing");
                Check(h.HoverReady && !truck.vehiclePather.Moving,"cancel moves neither vehicle");
                triedClick=true;
            }
            Find.Selector.ClearSelection();
            Find.Selector.Select(h,false,false);
            Find.Selector.Select(truck,false,false);
            OrderEvent(EventType.MouseDown,ParkingBay);
            Check(ActiveDrag?.IsTargeting==true && Traverse.Create(ActiveDrag).Field("vehicles")
                    .GetValue<List<VehiclePawn>>().SequenceEqual(new[]{truck}),
                "mixed selection offers the ground order only to the truck");
            OrderEvent(EventType.KeyDown,ParkingBay,key:KeyBindingDefOf.Cancel.MainKey);
            var face=Gesture(truck,ParkingBay,IntVec3.West*6,false,true);
            var airborne=Gesture(h,HoverTile,IntVec3.West*6,false,true);
            Check(face==airborne && face.angle==270,"both previews point west");
            Check(h.Mode==FlightMode.Transit && OrderDestination==HoverTile && !h.vehiclePather.Moving,
                "only flight movement takes the helicopter to the pressed cell");
            phase=2;
        }
        if(phase==2 && h.HoverReady && !truck.vehiclePather.Moving && truck.Position==ParkingBay &&
           Mathf.Abs(Mathf.DeltaAngle(h.Heading,270f))<.1f){
            Write($"ARRIVALS  Mule {truck.Position} heading {truck.FullRotation} | Lantern {h.Position} heading {h.Heading}");
            Check(h.Position==HoverTile && truck.FullRotation==Rot8.West,"ground and air arrive on their clicked cells facing west");
            SwitchEngine(h);
            phase=3;
        }
        if(phase==3 && !h.Airborne){
            Check(h.Rotation==Rot4.West && h.Position==HoverTile,"helicopter keeps the native facing through touchdown");
            End("COMPLETE");
        }
    }
    bool triedClick;
}
