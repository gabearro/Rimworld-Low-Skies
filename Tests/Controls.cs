using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using SmashTools;
using UnityEngine;
using Vehicles;
using Vehicles.Rendering;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    // Supply a map cursor only during these simulated events in the isolated
    // test game. Use the actual Selector, menu providers and VF targeter stack.
    static Vector3? orderCursor;

    Command_Toggle EngineSwitch(Helicopter craft)
    {
        var commands=craft.GetGizmos().OfType<Command>().ToArray();
        if(craft.Airborne)Check(!commands.Any(c=>c.defaultLabel is "Fly to" or "Hover" or "Land"),
            "no duplicate flight buttons in "+craft.Mode);
        var cmd=commands.OfType<Command_Toggle>().Single(c=>c.hotKey==KeyBindingDefOf.Command_ColonistDraft);
        Check(cmd.isActive()==craft.Airborne && cmd==craft.ignition.GetGizmos().Single(),"single VF engine switch and draft binding in "+craft.Mode);
        // Asking VF for the unmodified command above re-applied the
        // ground-speed lock. Fetch the command exactly as the player sees it.
        return craft.GetGizmos().OfType<Command_Toggle>().Single(c=>c.hotKey==KeyBindingDefOf.Command_ColonistDraft);
    }

    void SwitchEngine(Helicopter craft)
    {
        var cmd=EngineSwitch(craft);
        if(cmd.Disabled)throw new InvalidOperationException("ignition disabled - "+cmd.disabledReason);
        cmd.toggleAction();
    }
    static bool CursorForOrders(ref Vector3 __result)
    {
        if(orderCursor is not {} cursor)return true;
        __result=cursor;
        return false;
    }
    static bool CellForOrders(ref IntVec3 __result)
    {
        if(orderCursor is not {} cursor)return true;
        __result=cursor.ToIntVec3();
        return false;
    }
    // A synthetic Unity Event does not drive the operating system mouse.
    // In the test game alone, supply the matching held-button state while
    // running VF's real input loop. The live mod contains no input shim.
    static bool MouseForOrders(int button)=>orderCursor!=null && button==1?
        Event.current.rawType!=EventType.MouseUp:Input.GetMouseButton(button);

    static IEnumerable<CodeInstruction> SimulateHeldMouse(IEnumerable<CodeInstruction> instructions)
    {
        var read=AccessTools.Method(typeof(Input),nameof(Input.GetMouseButton),new[]{typeof(int)});
        foreach(var instruction in instructions){
            if(instruction.Calls(read))instruction.operand=AccessTools.Method(typeof(Bench),nameof(MouseForOrders));
            yield return instruction;
        }
    }

    void OrderEvent(EventType type,IntVec3 cell,bool queue=false,KeyCode key=KeyCode.None,int button=1)
    {
        var before=Event.current;
        try{
            orderCursor=cell.ToVector3Shifted();
            Event.current=new Event{type=type,rawType=type,button=button,clickCount=1,shift=queue,keyCode=key,
                modifiers=queue?EventModifiers.Shift:EventModifiers.None};
            Find.Targeter.ProcessInputEvents();
            if(type==EventType.MouseDrag && ActiveDrag?.IsTargeting==true)ActiveDrag.TargeterUpdate();
            Traverse.Create(Find.Selector).Method("HandleMapClicks").GetValue();
        }finally{Event.current=before;orderCursor=null;}
    }
    static VehicleOrientationController ActiveDrag=>Traverse.Create(typeof(Targeters)).Property("CurrentTargeter").GetValue<BaseTargeter>() as VehicleOrientationController;
    void RightOrder(IntVec3 cell,IntVec3? drag=null,bool queue=false)
    {
        OrderEvent(EventType.MouseDown,cell,queue);
        Check(ActiveDrag?.IsTargeting==true && !Find.Selector.gotoController.Active,
            "right button starts the native VF orientation controller at "+cell+" without a ground move");
        OrderEvent(EventType.MouseDrag,drag??cell,queue);
        OrderEvent(EventType.MouseUp,drag??cell,queue);
        Check(ActiveDrag?.IsTargeting!=true,"right button release finishes the order");
    }
    Command_ActionHighlighter LaunchButton(Helicopter craft)
    {
        var parked=craft.CompVehicleLauncher.CompGetGizmosExtra().OfType<Command_ActionHighlighter>().Single();
        var commands=craft.GetGizmos().OfType<Command>().ToList();
        var launch=(Command_ActionHighlighter)commands.Single(c=>c.defaultLabel==parked.defaultLabel);
        Check(launch==parked && launch.icon==Vehicles.TexData.LaunchCommandTex && launch.defaultLabel=="CommandLaunchGroup".Translate() &&
            !launch.alsoClickIfOtherInGroupClicked && commands.All(c=>c.defaultLabel!="Leave map"),
            "VF Launch gizmo, label, artwork and click behavior in "+craft.Mode);
        return launch;
    }
    Gizmo_RefuelableFuelTravel FuelBar(Helicopter craft)
    {
        var bar=craft.GetGizmos().OfType<Gizmo_RefuelableFuelTravel>().Single();
        Check(bar==craft.CompFueledTravel.CompGetGizmosExtra().OfType<Gizmo_RefuelableFuelTravel>().Single(),
            craft.def.defName+" uses VF's own fuel gizmo in "+craft.Mode);
        return bar;
    }
    static bool CargoFuelBlocked(Gizmo_RefuelableFuelTravel bar)
    {
        var probe=Traverse.Create(bar);
        probe.Method("UpdateDisableStatus").GetValue();
        return probe.Field("refuelFromInventoryDisabled").GetValue<bool>();
    }
    void SelectCraft(params Helicopter[] ships)
    {
        Find.Selector.ClearSelection();
        foreach(var ship in ships)Find.Selector.Select(ship,false,false);
    }
    IntVec3 FirstStop=>Relative(14,7);
    IntVec3 FinalStop=>Relative(13,-11);
    IntVec3 OrderDestination=>Traverse.Create(h).Field("destination").GetValue<IntVec3>();
    int NumberWaiting=>Traverse.Create(h).Field("waypoints").GetValue<System.Collections.IList>()?.Count??0;
    Gizmo_RefuelableFuelTravel firstFuelBar;
    void SetupControlCheck()
    {
        if(!Safe)throw new InvalidOperationException();
        var mod=new Harmony("lowskies.tests.flightinput");
        if(!reloaded){
            mod.Patch(AccessTools.Method(typeof(UI),nameof(UI.MouseMapPosition)),prefix:new HarmonyMethod(typeof(Bench),nameof(CursorForOrders)));
            mod.Patch(AccessTools.Method(typeof(UI),nameof(UI.MouseCell)),prefix:new HarmonyMethod(typeof(Bench),nameof(CellForOrders)));
            mod.Patch(AccessTools.Method(typeof(VehicleOrientationController),nameof(VehicleOrientationController.ProcessInputEvents)),
                transpiler:new HarmonyMethod(typeof(Bench),nameof(SimulateHeldMouse)));
        }
        if(run.StartsWith("controlsmatch")){SetupGestureComparison();return;}
        if(run.StartsWith("controlsbrake")){SetupBrakes();return;}
        if(run.StartsWith("controlsfuel")){SetupConsumption();return;}
        if(run.StartsWith("controlspace")){SetupPace();return;}
        if(run.StartsWith("controlsapproach")){SetupOrbitApproach();return;}
        if(run.StartsWith("controlsorbit")){SetupCircle();return;}
        if(run.StartsWith("controlsfleet")){SetupFormation();return;}
        if(reloaded){
            h=map.listerThings.AllThings.OfType<Helicopter>().Single();
            SelectCraft(h);
            Check(h.Mode==FlightMode.Transit && OrderDestination==FirstStop && NumberWaiting==1,"save keeps current leg and ordered waypoint");
            VerifyTank();
            Check(h.Drafted && EngineSwitch(h).isActive(),"engine stays on after loading a flight");
            phase=2;return;
        }
        Flat(origin,60,54);
        HoldBystanders();
        h=Make("Lantern",origin);
        Crew(h,"pilot");
        SelectCraft(h);
        var menu=FloatMenuMakerMap.GetOptions(new List<Pawn>{h},FirstStop.ToVector3Shifted(),out _);
        Check(menu.All(o=>o.Label!="GoHere".Translate()),"parked aircraft have no local movement order");
        var fuel=h.CompFueledTravel;
        fuel.ConsumeFuel(12f);
        var can=ThingMaker.MakeThing(ThingDefOf.Chemfuel);
        can.stackCount=5;
        Check(h.inventory.innerContainer.TryAdd(can),"carry five spare chemfuel");
        Check(!LaunchButton(h).Disabled,"one usable Launch button on the ground");
        firstFuelBar=FuelBar(h);
        Check(!CargoFuelBlocked(firstFuelBar),"stock refuel from cargo enabled on the pad");
        var worker=map.mapPawns.FreeColonistsSpawned.First(p=>p is not VehiclePawn && !p.Downed && !p.InMentalState);
        fuel.TargetFuelPercent=.5f;
        var drain=JobMaker.MakeJob(JobDefOf_Vehicles.RemoveFuelFromVehicle,h);
        worker.jobs.StartJob(drain,Verse.AI.JobCondition.InterruptForced);
        Check(worker.CurJob==drain && map.reservationManager.ReservationsReadOnly.Any(r=>r.Target.Thing==h && r.Job==drain),
            "worker reserves aircraft for a fuel removal on the pad");
        // EndCurrentOrQueuedJob can immediately reuse the Job object for
        // a different task. JobDriver also tracks the load ID for this reason.
        int drainId=drain.loadID;
        float beforeFuel=fuel.Fuel;
        map.roofGrid.SetRoof(FirstStop,RoofDefOf.RoofConstructed);
        SwitchEngine(h);
        Write($"FUEL JOB  interrupted {drainId} next {worker.CurJob?.def} {worker.CurJob?.loadID} reused={worker.CurJob==drain} tank {beforeFuel:R} to {fuel.Fuel:R}");
        Check(worker.CurJob?.loadID!=drainId &&
            (worker.CurJobDef!=JobDefOf_Vehicles.RemoveFuelFromVehicle || worker.CurJob.targetA.Thing!=h),
            "takeoff cancels the fuel job and the worker can take a different assignment");
        Check(!map.reservationManager.ReservationsReadOnly.Any(r=>r.Target.Thing==h && r.Claimant==worker),
            "takeoff frees the worker's reservation on this aircraft");
        Check(beforeFuel==fuel.Fuel,"lifting off leaves the tank untouched before the first tick");
        fuel.TargetFuelPercent=1f;
        worker.jobs.StartJob(JobMaker.MakeJob(RimWorld.JobDefOf.Wait,14000),Verse.AI.JobCondition.InterruptForced);
        Check(h.Airborne && h.Drafted && h.ignition.Drafted,"starting the engine lifts off");
        Check(FuelBar(h)==firstFuelBar && CargoFuelBlocked(firstFuelBar),"same bar blocks fuel transfers at liftoff");
        RightOrder(origin);
        Check(h.Mode==FlightMode.Lifting && h.Position==origin && !EngineSwitch(h).Disabled,"allow first order without interrupting takeoff");
        SwitchEngine(h);
        Check(h.Mode==FlightMode.Lifting && h.Drafted && EngineSwitch(h).Disabled,"cancel a spin-up order without shutting off");
        phase=1;
    }
    void VerifyTank()
    {
        var bar=FuelBar(h);
        Write($"FUEL BAR  {h.Mode} target={h.CompFueledTravel.TargetFuelPercent} auto={h.CompFueledTravel.allowAutoRefuel}");
        Check(Mathf.Abs(h.CompFueledTravel.TargetFuelPercent-.45f)<.001f && !h.CompFueledTravel.allowAutoRefuel,
            "fuel slider and auto-refuel state persist in "+h.Mode);
        Check(CargoFuelBlocked(bar)==h.Airborne,"refueling from cargo follows flight status");
    }
    void RunControlCheck()
    {
        if(run.StartsWith("controlsmatch")){CompareGestures();return;}
        if(run.StartsWith("controlsbrake")){RunBrakes();return;}
        if(run.StartsWith("controlsfuel")){RunConsumption();return;}
        if(run.StartsWith("controlspace")){RunPace();return;}
        if(run.StartsWith("controlsapproach")){RunOrbitApproach();return;}
        if(run.StartsWith("controlsorbit")){RunCircle();return;}
        if(run.StartsWith("controlsfleet")){RunFormation();return;}
        if(phase==1 && h.HoverReady){
            var menu=FloatMenuMakerMap.GetOptions(new List<Pawn>{h},FirstStop.ToVector3Shifted(),out _);
            Write("ORDER MENU  "+string.Join(" | ",menu.Select(m=>m.Label)));
            Check(FloatMenuMakerMap.GetAutoTakeOption(menu)?.Label=="GoHere".Translate(),"VF movement action is automatic over a roof");
            var bar=FuelBar(h);
            Check(bar==firstFuelBar,"uninterrupted VF slider instance from pad to hover");
            var fuel=h.CompFueledTravel;
            // The real drag control keeps its own copy between repaints.
            // Simulate 9/20 increments in both the slider and its VF property.
            AccessTools.Field(typeof(Gizmo_Slider),"targetValuePct").SetValue(bar,.45f);
            Traverse.Create(bar).Property("Target").SetValue(.45f);
            if(fuel.allowAutoRefuel)Traverse.Create(bar).Method("ToggleAutoRefuel").GetValue();
            VerifyTank();
            float left=fuel.Fuel;
            var ground=map.mapPawns.FreeColonistsSpawned.First(p=>p is not VehiclePawn);
            Check(fuel.CanEjectFuel && !WorkGiver_RemoveFuelFromVehicle.CanRemoveFuel(ground,h,true) &&
                  !WorkGiver_RefuelVehicle.CanRefuel(ground,h,true),"no ground crew tasks on a flying ship");
            var spare=ThingMaker.MakeThing(ThingDefOf.Chemfuel);
            spare.stackCount=3;
            fuel.Refuel(new List<Thing>{spare});
            fuel.ConsumeFuelFromInventory(2);
            fuel.EjectFuel();
            Check(left==fuel.Fuel && h.inventory.innerContainer.TotalStackCountOfDef(ThingDefOf.Chemfuel)==5 &&
                  !spare.Destroyed && spare.stackCount==3,"no stale refueling, draining or consumption of cargo while airborne");
            spare.Destroy();
            Button(h,"Hoist pawn");
            OrderEvent(EventType.MouseDown,FirstStop);
            Check(!Find.Targeter.IsTargeting && ActiveDrag?.IsTargeting!=true && h.HoverReady,"right click cancels an active targeter without flying");
            RightOrder(new IntVec3(0,0,1));
            Check(h.HoverReady && NumberWaiting==0,"reject unsafe edge");
            RightOrder(FirstStop);
            Check(h.Mode==FlightMode.Transit && OrderDestination==FirstStop,"plain click flies to the exact roof cell");
            OrderEvent(EventType.MouseDown,FinalStop);
            OrderEvent(EventType.MouseDrag,FinalStop+IntVec3.West*5,true);
            OrderEvent(EventType.MouseUp,FinalStop+IntVec3.West*5,true);
            Check(OrderDestination==FirstStop && NumberWaiting==1,"Shift pressed after starting a drag adds a west-facing waypoint on release");
            Check(!h.vehiclePather.Moving && h.CurJobDef!=JobDefOf.Goto && Claims.ClaimedBy(h.Position)==null,
                "no ground path, job or claim");
            if(run.Contains("save")){Reload();return;}
            phase=2;
        }
        if(phase==2 && h.HoverReady && Mathf.Abs(Mathf.DeltaAngle(h.Heading,270f))<.1f){
            Check(h.Position==FinalStop && NumberWaiting==0,"end in a hover facing west");
            Check(h.ignition.Drafted,"engine remains on during transit");
            h.ignition.Drafted=false;
            Check(h.Drafted && h.HoverReady,"a ground immobilization signal cannot shut off the helicopter");
            SwitchEngine(h);
            Check(h.Mode==FlightMode.Approach && h.Drafted,"shutdown begins a controlled approach");
            phase=20;
        }
        if(phase==20 && !h.Airborne){
            Check(h.Position==FinalStop && h.Rotation==Rot4.West && !h.Drafted,"engine stops after landing facing west");
            SwitchEngine(h);
            RightOrder(FirstStop,FirstStop+IntVec3.North*6);
            Check(h.Mode==FlightMode.Lifting && h.Position==FinalStop && OrderDestination==FirstStop,"move order during startup waits for rotor clearance");
            phase=21;
        }
        if(phase==21 && h.HoverReady && Mathf.Abs(Mathf.DeltaAngle(h.Heading,0))<.1f){
            Check(h.Position==FirstStop && h.Drafted,"startup order flies to the roof facing north");
            Check(EngineSwitch(h).Disabled,"cannot shut down above a building");
            Check(!LaunchButton(h).Disabled,"airborne Launch ignores a roof below the hull");
            Check(h.Orbit(origin,10),"orbit before redirect");
            RightOrder(FirstStop);
            Check(h.Mode==FlightMode.Transit && OrderDestination==FirstStop,"ordinary click redirects orbit");
            RightOrder(FinalStop,null,true);
            OrderEvent(EventType.MouseDown,origin,true);
            OrderEvent(EventType.MouseDrag,origin);
            OrderEvent(EventType.MouseUp,origin);
            Check(OrderDestination==origin && NumberWaiting==0,"releasing Shift before release replaces the route");
            RightOrder(FirstStop,null,true);
            SwitchEngine(h);
            Check(h.HoverReady && NumberWaiting==0 && h.Drafted,"Stop clears queued route over a blocked pad before movement starts");
            RightOrder(origin);
            RightOrder(FinalStop,null,true);
            Check(h.LandAt(origin,Rot4.East) && NumberWaiting==0,"manual landing clears route");
            phase=3;
        }
        if(phase==3 && !h.Airborne){
            VerifyTank();
            Check(!h.Drafted && h.Position==origin && h.Rotation==Rot4.East && Claims.ClaimedBy(origin)==h,"touchdown restores VF pad claim and chosen facing");
            float left=h.CompFueledTravel.Fuel;
            h.CompFueledTravel.ConsumeFuelFromInventory(2);
            Check(Mathf.Approximately(left+2,h.CompFueledTravel.Fuel) &&
                  h.inventory.innerContainer.TotalStackCountOfDef(ThingDefOf.Chemfuel)==3,"cargo fuel usable again on the ground");
            End("COMPLETE");
        }
    }

    Vector3 stoppedFrom,stoppedAt;
    Action stopClick;
    bool capturedFlight;
    int stoppedTick;
    void SetupBrakes()
    {
        if(reloaded){
            h=map.listerThings.AllThings.OfType<Helicopter>().Single();
            SelectCraft(h);
            Check(h.Mode==FlightMode.Hover && h.Drafted && !h.HoverReady && NumberWaiting==0,
                "load preserves braking without reviving the route");
            stoppedFrom=h.GroundCenter;
            phase=3;return;
        }
        Flat(origin,68,54);
        GuideLight();
        HoldBystanders();
        h=Make("Lantern",Relative(-20,-6));
        Crew(h,"pilot");
        SelectCraft(h);
        CameraAt(Relative(-11,-4),12);
        SwitchEngine(h);
        phase=1;
    }
    void RunBrakes()
    {
        if(phase==1 && h.HoverReady){
            RightOrder(Relative(24,-6),Relative(24,-1));
            RightOrder(FinalStop,null,true);
            phase=2;
        }
        if(phase==2 && h.Position.x>=origin.x-16 && run.Contains("guide") && !capturedFlight){
            capturedFlight=true;
            ShowActions(h);
            Capture("moving");
        }
        if(phase==2 && h.Position.x>=origin.x-11){
            var stop=EngineSwitch(h);
            Check(h.InMotion && NumberWaiting==1 && !stop.Disabled &&
                stop.defaultLabel=="VF_StopVehicle".Translate() && stop.icon==VehicleTex.HaltVehicle,
                "VF Stop label and brake artwork for powered flight");
            stoppedFrom=h.GroundCenter;
            stopClick=stop.toggleAction;
            stopClick();
            Check(h.Mode==FlightMode.Hover && !h.HoverReady && h.InMotion && h.Drafted && NumberWaiting==0,
                "Stop brakes smoothly and clears all pending stops");
            Check(EngineSwitch(h).Disabled,"a second press during deceleration cannot land");
            if(run.Contains("save")){Reload();return;}
            phase=3;
        }
        if(phase==3 && h.HoverReady){
            var landed=EngineSwitch(h);
            stoppedAt=h.GroundCenter;
            float distance=(stoppedAt-stoppedFrom).MagnitudeHorizontal();
            Write("BRAKE  "+distance+" cells");
            Check(distance>.02f && distance<4 && !h.InMotion && h.Drafted && !landed.Disabled &&
                 landed.defaultLabel=="VF_UndraftVehicle".Translate() && landed.icon==VehicleTex.DraftVehicle,
                "short stopping distance, running engine and Turn off for hover");
            stopClick?.Invoke();
            Check(h.HoverReady,"a stale Stop click cannot land a stationary aircraft");
            if(run.Contains("guide")){
                ShowActions(h);
                Capture("hover");
            }
            stoppedTick=Find.TickManager.TicksGame;
            phase=4;
        }
        if(phase==4 && Find.TickManager.TicksGame-stoppedTick>120){
            Check(h.GroundCenter==stoppedAt && h.Drafted && h.HoverReady,"stays airborne without drifting or resuming flight");
            Check(h.Orbit(origin,13),"orbit after a stop");
            phase=5;
        }
        if(phase==5 && Find.TickManager.TicksGame-stoppedTick>240 && h.InMotion){
            Check(EngineSwitch(h).icon==VehicleTex.HaltVehicle,"Stop available in orbit");
            SwitchEngine(h);
            Check(h.Mode==FlightMode.Hover && h.InMotion && h.Drafted,"orbit brakes to hover without landing");
            phase=6;
        }
        if(phase==6 && h.HoverReady){
            var cell=h.Position;
            RightOrder(cell,cell+IntVec3.East*5);
            Check(h.HoverReady && EngineSwitch(h).defaultLabel=="VF_UndraftVehicle".Translate(),
                "turning in place exposes Turn off even before the next game tick");
            phase=7;
        }
        if(phase==7 && h.HoverReady && Mathf.Abs(Mathf.DeltaAngle(h.Heading,90f))<.1f){
            stoppedAt=h.GroundCenter;
            SwitchEngine(h);
            Check(h.Drafted && h.Mode==FlightMode.Approach,"the next press begins touchdown in place");
            phase=8;
        }
        if(phase==8 && !h.Airborne){
            Check(!h.Drafted && h.Position==stoppedAt.ToIntVec3() && h.Rotation==Rot4.East,
                "turned off on the chosen tile facing east");
            End("COMPLETE");
        }
    }
}
