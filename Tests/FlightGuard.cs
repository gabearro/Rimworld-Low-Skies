using System;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    static Bench hitTrace;
    int observedFlames;
    void TraceHits()
    {
        hitTrace=this;
        new Harmony("gabriel.lowskies.isolatedtest").Patch(AccessTools.Method(typeof(Thing),"TakeDamage"),
            prefix:new HarmonyMethod(typeof(Bench),nameof(LogHit)));
    }
    static void LogHit(Thing __instance,DamageInfo dinfo)
    {
        if(__instance is not Helicopter craft)return;
        if(hitTrace.h==craft && dinfo.Def==DamageDefOf.Flame)hitTrace.observedFlames++;
        var source=dinfo.Instigator;
        var frames=Environment.StackTrace;
        hitTrace.Write($"DAMAGE {Find.TickManager.TicksGame} {craft.ThingID} {craft.Position} {dinfo.Def} {dinfo.Amount} from {source?.ThingID} {source?.PositionHeld} {dinfo.Weapon} {dinfo.IntendedTarget?.ThingID} "+frames.Substring(0,Math.Min(1250,frames.Length)));
    }

    void SetupHazard()
    {
        Flat(origin,40,40);
        h=Make("Kestrel",origin,Rot4.East);
        Crew(h,"pilot");Crew(h,"gunner",true);
        var fire=PadFlame();
        Check(h.LiftProblem()!=null && !h.Lift(),"fire on the pad stops a parked helicopter");
        fire.Destroy();
        Check(h.Lift(),"pad clear for takeoff");
        phase=1;
    }
    void CheckNewFire()
    {
        // CE also considers the first pawn when a new fire starts. Put a
        // colonist under the rotor after takeoff so the aircraft is first.
        var pos=h.Position;
        var wood=GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.WoodLog),pos,map);
        var witness=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
        GenSpawn.Spawn(witness,pos,map);
        Check(pos.GetFirstThing<Pawn>(map)==h && witness.Position==pos && h.Height>.99f,
            "a colonist is directly below the hovering aircraft");
        int started=0,air=0,ground=0;
        Rand.PushState(871);
        try{
            for(int i=0;i<64;i++){
                if(!FireUtility.TryStartFireIn(pos,map,1.2f,null))continue;
                started++;
                if(h.HasAttachment(ThingDefOf.Fire))air++;
                if(witness.HasAttachment(ThingDefOf.Fire))ground++;
                foreach(var f in pos.GetThingList(map).OfType<Fire>().ToList())if(!f.Destroyed)f.Destroy();
            }
        }
        finally{Rand.PopState();}
        Write($"IGNITION  fires={started} aircraft={air} ground={ground}");
        Check(started==64 && air==0,"new ground fires cannot ignite a high aircraft");
        Check(CE?ground>0:ground==0,"preserved the usual ignition rules for the pawn underneath");
        witness.DeSpawn();wood.Destroy();
    }
    void RunHazard()
    {
        if(!h.HoverReady)return;
        if(run.Contains("ignition"))CheckNewFire();
        var fire=PadFlame();
        Check(h.IsBurning() && !h.HasAttachment(ThingDefOf.Fire) && h.Height>.99f,"RimWorld sees ground fire inside footprint");
        Check(!h.CanSetDown(h.Position,h.Rotation) && !LaunchButton(h).Disabled,
            "can depart above fire but cannot land on it");
        fire.Destroy();
        if(h.TryGetComp<CompAttachBase>()!=null){
            var attached=(Fire)ThingMaker.MakeThing(ThingDefOf.Fire);
            attached.fireSize=1f;
            attached.AttachTo(h);
            GenSpawn.Spawn(attached,h.Position,map);
            Check(h.HasAttachment(ThingDefOf.Fire) && LaunchButton(h).Disabled,
                "a fire attached to the aircraft blocks departure");
            attached.Destroy();
        }
        Check(!LaunchButton(h).Disabled,"safe airframe can leave");
        h.AddTimedExplosion(new TimedExplosion.Data(new IntVec2(0,0),5000,1,DamageDefOf.Bomb,1));
        Check(h.AttachedExplosives>0 && LaunchButton(h).Disabled,
            "a live attached explosive still blocks departure");
        End("COMPLETE");
    }

    Pawn guardPilot,reliefPilot;
    Fire PadFlame()
    {
        var fire=(Fire)ThingMaker.MakeThing(ThingDefOf.Fire);
        fire.fireSize=1.5f;
        GenSpawn.Spawn(fire,h.Position,map);
        return fire;
    }
    void CheckSurfaceFlames()
    {
        TraceHits();
        Check(h.Height>.99f && h.CableBusy,"high hover with an active rescue");
        var fire=PadFlame();
        bool unsafePad=!h.CanSetDown(h.Position,Rot4.North);
        Traverse.Create(fire).Method("DoComplexCalcs").GetValue();
        var burning=h.HasAttachment(ThingDefOf.Fire);
        Write($"FIRE CONTACT {observedFlames} attached={burning} padRejected={unsafePad}");
        if(!fire.Destroyed)fire.Destroy();
        Check(observedFlames==0 && !burning,"ground fire below the line cannot damage the aircraft");
        Check(unsafePad,"no landing in a ground fire");
        if(CE){
            var fuel=ThingMaker.MakeThing(ThingDef.Named("FilthPrometheum"));
            GenSpawn.Spawn(fuel,h.Position,map);
            Check(!h.HasAttachment(ThingDefOf.Fire) && !h.CanSetDown(h.Position,Rot4.North),"CE ground fuel stays on the ground");
            if(!fuel.Destroyed)fuel.Destroy();
        }
        Check(h.CableBusy && h.LastEmergency==FlightFault.None,"winch still working above the fire");
    }
    void CheckDirectFlames()
    {
        Check(h.HoverReady,"flying clear of the pad");
        h.TryAttachFire(1.25f,guardPilot);
        var attached=h.GetAttachment(ThingDefOf.Fire) as Fire;
        Check(attached!=null,"a direct incendiary hit can still ignite a flying aircraft");
        Traverse.Create(attached).Method("DoComplexCalcs").GetValue();
        Check(observedFlames>0,"attached fire still damages the airframe");
        if(!attached.Destroyed)attached.Destroy();
    }
    IntVec3 guardPad=>origin+new IntVec3(-3,0,3);
    void CheckSuspension()
    {
        var clock=Find.TickManager;
        var state=Traverse.Create(h);
        var control=VehicleStatDefOf.FlightControl;
        var cache=Traverse.Create(h.statHandler.statCache).Field("cachedValues").GetValue<float[]>();
        cache[control.DefIndex]=0f;
        Check(h.GetStatValue(control)==0f,"inject stale control cache");
        clock.DoSingleTick();
        Check(h.Mode==FlightMode.Hover && h.CableBusy && h.GetStatValue(control)>0,"stale control cache rechecked");
        foreach(var mode in new[]{FlightMode.Landing,FlightMode.Approach}){
            state.Field("mode").SetValue(mode);
            clock.DoSingleTick();
            Check(h.HoverReady==false && h.Mode==FlightMode.Hover && h.CableBusy && h.Height==1f,"discard stale "+mode);
        }
        bool InPlace(float progress)=>h.CableBusy && h.Mode==FlightMode.Hover && h.Progress==progress &&
            !h.CanSteer && !h.CombatReady && !patient.Spawned && h.AllPawnsAboard.Contains(patient);
        var progress=h.Progress;
        Check(h.TryRemovePawn(guardPilot,h.GetHandler("pilot")),"temporary seat change");
        for(int i=0;i<19;i++)clock.DoSingleTick();
        Check(InPlace(progress) && h.LastEmergency==FlightFault.None,"no handover or landing during brief pilot change");
        Check(h.TryAddPawn(guardPilot,h.GetHandler("pilot")),"restore pilot");
        clock.DoSingleTick();
        Check(h.Progress>progress && h.CableBusy,"pilot restored, resume cable");
        progress=h.Progress;
        h.statHandler.AddStatOffset(control,-10f);h.statHandler.MarkAllDirty();
        Check(h.GetStatValue(control)<=0f && h.statHandler.StatEfficiency(control)>0,"ambiguous loss of flight control");
        for(int i=0;i<19;i++)clock.DoSingleTick();
        Check(InPlace(progress),"paused exactly at current hoist position");
        h.statHandler.SubtractStatOffset(control,-10f);h.statHandler.MarkAllDirty();
        clock.DoSingleTick();
        Check(h.CableBusy && h.Progress>progress && h.LastEmergency==FlightFault.None,"resume without a descent");
    }
    FlightFault guardFailure;
    IntVec3 burningCell;
    void ForceFault()
    {
        if(run.Contains("hotpad")){
            burningCell=PadFlame().Position;
            Check(burningCell==h.Position && !h.CanSetDown(burningCell,Rot4.North),"unsafe surface at the emergency origin");
        }
        if(run.Contains("fuel")){
            guardFailure=FlightFault.Fuel;
            h.CompFueledTravel.ConsumeFuel(h.CompFueledTravel.Fuel);
        }else if(run.Contains("mental")){
            guardFailure=FlightFault.PilotMentalBreak;
            Check(guardPilot.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Wander_Sad,
                forced:true,forceWake:true,transitionSilently:true) && guardPilot.InMentalState,"captain has a mental break");
        }else if(run.Contains("death")){
            guardPilot.Kill(null);
            Check(guardPilot.Dead,"pilot killed during delivery");
            guardFailure=FlightFault.PilotDead;
            if(run.Contains("savedeath")){Reload();return;}
        }else if(run.Contains("missing")){
            guardFailure=FlightFault.PilotMissing;
            Check(h.TryRemovePawn(guardPilot,h.GetHandler("pilot")),"pilot leaves controls");
            Check(h.TryAddPawn(guardPilot,h.GetHandler("passenger")),"pilot in rear seat");
            for(int i=0;i<19;i++)Find.TickManager.DoSingleTick();
            Check(h.CableBusy && h.LastEmergency==FlightFault.None,"allow time to return to controls");
        }else if(run.Contains("override")){
            guardFailure=FlightFault.ControlSignal;
            VerifyCombinedStat();
            phase=15;
            return;
        }else{
            string key=run.Contains("rotor")?"Mast":run.Contains("motor")?"Power":"Controls";
            guardFailure=key=="Mast"?FlightFault.Rotor:key=="Power"?FlightFault.Engine:FlightFault.Controls;
            h.statHandler.SetComponentHealthPercent(key,0f);
        }
        phase=7;
    }
    void SetupGuard()
    {
        if(reloaded){
            h=map.listerThings.AllThings.OfType<Helicopter>().Single();
            patient=h.GetHandler("rescue").thingOwner[0];
            if(run.Contains("linesave")){
                var state=Traverse.Create(h);
                Check(h.CableBusy && h.Mode==FlightMode.Hover && !patient.Spawned && h.LastEmergency==FlightFault.None,
                    "reload with the original patient still suspended");
                Check(h.Drafted && EngineSwitch(h).Disabled,"active engine protected while resuming a suspended lift");
                Check(state.Field("finishingOnBackup").GetValue<bool>(),"backup check survived the save");
                if(h.GetStatValue(VehicleStatDefOf.FlightControl)>0)OffsetControl(true);
                var progress=h.Progress;
                Find.TickManager.DoSingleTick();
                Check(h.Progress>progress && h.CableBusy,"no duplicate hold after the reload");
                guardPilot=h.GetHandler("pilot").thingOwner[0];
                phase=4;return;
            }
            if(run.Contains("savedeath")){
                Check(h.CableBusy && h.Mode==FlightMode.Hover && h.LastEmergency==FlightFault.None,"reload between death and flight tick");
                guardFailure=FlightFault.PilotDead;
                phase=7;return;
            }
            if(run.Contains("savecheck")){
                Check(h.CableBusy && h.Mode==FlightMode.Hover && h.LastEmergency==FlightFault.None &&
                    Traverse.Create(h).Field("faultTicks").GetValue<int>()==10,"pilot check and load preserved at tick 10");
                var previous=h.Progress;
                for(int i=0;i<9;i++)Find.TickManager.DoSingleTick();
                Check(h.CableBusy && h.Progress==previous,"still on the same handoff at tick 19");
                guardPilot=h.GetHandler("passenger").thingOwner[0];
                Check(h.RemovePawn(guardPilot) && h.TryAddPawn(guardPilot,h.GetHandler("pilot")),"restore pilot after reload");
                if(run.Contains("legacy")){
                    Find.TickManager.DoSingleTick();
                    Check(h.Drafted && h.CableBusy && h.LastEmergency==FlightFault.None,
                        "restore VF ignition when the returning pilot resumes an old winch save");
                    float oldFuel=h.CompFueledTravel.Fuel;
                    Find.TickManager.DoSingleTick();
                    Check(h.CompFueledTravel.ConsumptionRatePerTick<=0f || h.CompFueledTravel.Fuel<oldFuel,
                        "VF resumes fuel use after the pilot returns");
                }
                phase=4;
            }else{
                Check(h.Airborne && h.LastEmergency==FlightFault.Fuel && !h.CableBusy && !h.CanSteer,"actual emergency retained through reload");
                guardFailure=FlightFault.Fuel;
                phase=8;
            }
            return;
        }
        Flat(origin,38,38);
        if(run.Contains("preview")){
            Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+((12-GenLocalDate.HourOfDay(map)+24)%24)*2500);
            start=last=Find.TickManager.TicksGame;
            map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        }
        h=Make("Lantern",origin);
        guardPilot=Crew(h,"pilot");
        if(run.Contains("relief"))reliefPilot=Crew(h,"gunner",true);
        patient=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
        GenSpawn.Spawn(patient,origin+new IntVec3(4,0,-3),map);
        HealthUtility.TryAnesthetize(patient);
        Check(h.Lift(),"begin flight");
        phase=1;
    }
    void RunGuard()
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        if(phase==17){
            if(++frames==38)Capture("suspended");
            if(frames>=44){
                Check(h.CableBusy && h.Mode==FlightMode.Hover && h.GetInspectString().Contains("individual controls"),
                    "the selected Lantern shows the fallback while lowering");
                phase=6;
            }
            return;
        }
        if(phase is 11 or 12){
            frames++;
            if(frames==5)Capture(phase==11?"descent":"landed");
            if(frames>12){
                if(phase==11)phase=8;
                else End("COMPLETE");
            }
            return;
        }
        for(int i=0;i<10;i++){
            clock.DoSingleTick();
            if(phase==1 && h.HoverReady){
                Check(h.Hoist(patient),"hoist patient");phase=2;
            }else if(phase==2 && !patient.Spawned && h.CableBusy){
                if(run.Contains("groundfire"))CheckSurfaceFlames();
                var engine=EngineSwitch(h);
                Check(engine.Disabled && h.Drafted,"engine shutdown is blocked during a hoist");
                h.ignition.Drafted=false;
                engine.toggleAction();
                Check(h.CableBusy && h.Drafted && h.Mode==FlightMode.Hover,"stale shutdown or ground damage cannot strand a passenger");
                Check(!h.LandAt(origin,Rot4.North) && h.HasEnoughOperators && h.GetStatValue(VehicleStatDefOf.FlightControl)>0,"stable hover with a pilot and functioning controls");
                h.CompVehicleLauncher.flightSpeedModifier=-h.GetStatValue(VehicleStatDefOf.FlightSpeed);
                Check(h.CompVehicleLauncher.FlightSpeed==0f,"zero world speed during lift");
                phase=3;
            }else if(phase==3){
                bool forced=Traverse.Create(h).Field("forced").GetValue<bool>();
                Check(!forced && h.CableBusy && h.Mode==FlightMode.Hover,"world flight speed does not force local descent");
                CheckSuspension();
                h.CompVehicleLauncher.flightSpeedModifier=0f;
                if(run.Contains("guardline")){
                    VerifyCombinedStat();
                    if(run.Contains("linesave")){Reload();return;}
                }
                if(run.Contains("savecheck")){
                    Check(h.RemovePawn(guardPilot) && h.TryAddPawn(guardPilot,h.GetHandler("passenger")),"pilot moves before reload");
                    for(int t=0;t<10;t++)clock.DoSingleTick();
                    if(run.Contains("legacy"))Traverse.Create(h.ignition).Field("drafted").SetValue(false);
                    Reload();return;
                }
                phase=4;
            }else if(phase==4 && !h.CableBusy){
                if(run.Contains("guardline"))CheckWinchEnd();
                Check(h.HoverReady && !patient.Spawned && h.AllPawnsAboard.Contains(patient),"patient safely recovered");
                Check(h.Lower(patient,guardPad),"start lowering patient");
                phase=5;
            }else if(phase==5 && h.CableBusy && OverHalfway()){
                CheckSuspension();
                if(run.Contains("guardline")){
                    VerifyCombinedStat();
                    if(run.Contains("preview") && !run.Contains("emergency")){
                        ShowActions(h);
                        CameraAt(h.Position+IntVec3.North*3,12);
                        phase=17;frames=0;return;
                    }
                    if(run.Contains("hit") || run.Contains("empty") || run.Contains("down") || run.Contains("seat")){
                        BreakDuringBackup();
                        continue;
                    }
                }
                if(run.Contains("relief")){
                    guardPilot.Kill(null);
                    Check(guardPilot.Dead && !h.HasEnoughOperators,"VF cleared the seat on pilot death");
                    Check(h.TryRemovePawn(reliefPilot,h.GetHandler("gunner")) && h.TryAddPawn(reliefPilot,h.GetHandler("pilot")) &&
                        h.HasEnoughOperators,"relief pilot takes controls within the same tick");
                    clock.DoSingleTick();
                    Check(h.LastEmergency==FlightFault.None && h.CableBusy && h.Mode==FlightMode.Hover,"a staffed aircraft can keep lowering");
                }
                if(run.Contains("emergency")){
                    ForceFault();
                    if(run.Contains("savedeath"))return;
                }else phase=6;
            }else if(phase==6 && !h.CableBusy){
                if(run.Contains("guardline"))CheckWinchEnd();
                Check(h.HoverReady && !h.AllPawnsAboard.Contains(patient) && patient.Spawned && patient.Position==guardPad && !patient.Dead,"delivery without loss or emergency");
                if(run.Contains("groundfire"))CheckDirectFlames();
                Check(h.LastEmergency==FlightFault.None && h.LandAt(origin,Rot4.North),"manual landing available again");
                phase=9;
            }else if(phase==15 && !h.CableBusy){
                Check(patient.Spawned && patient.Position==guardPad && h.Airborne && h.LastEmergency==FlightFault.None,
                    "persistent override waits through release and cable recovery");
                for(int t=0;t<19;t++)clock.DoSingleTick();
                Check(h.Mode==FlightMode.Hover && !h.CanSteer && h.LastEmergency==FlightFault.None,
                    "fresh control check after the cable is clear");
                clock.DoSingleTick();
                Check(h.LastEmergency==FlightFault.ControlSignal && !h.CanSteer,"sustained ground order honored after winch recovery");
                phase=16;
            }else if(phase==16 && !h.Airborne){
                Check(patient.Spawned && patient.Position==guardPad && !patient.Dead && !h.AllPawnsAboard.Contains(patient),
                    "patient already delivered before the automatic landing");
                End("COMPLETE");return;
            }else if(phase==7){
                Check(!h.CableBusy && !h.CanSteer && h.LastEmergency==guardFailure && h.GetInspectString().Contains("Emergency"),"confirmed "+guardFailure+" interrupts cable");
                if(run.Contains("savefuel")){Reload();return;}
                if(run.Contains("preview")){
                    ShowActions(h);
                    CameraAt(h.Position+IntVec3.North*3,11);
                    phase=11;frames=0;return;
                }
                phase=8;
            }else if(phase==8 && !h.Airborne){
                Check(!patient.Spawned && !patient.Dead && h.AllPawnsAboard.Contains(patient) && Claims.ClaimedBy(h.Position)==h,"grounded safely with patient aboard");
                if(run.Contains("hotpad"))Check(!GenAdj.OccupiedRect(h.Position,h.Rotation,h.def.size).Contains(burningCell),"emergency landing diverts away from the burning pad");
                Check(h.GetInspectString().Contains("Emergency landing") && h.LastEmergency==guardFailure,"cause visible after touchdown");
                if(run.Contains("preview")){
                    CameraAt(h.Position,11);
                    phase=12;frames=0;return;
                }
                if(guardFailure==FlightFault.Fuel && !run.Contains("guardline")){
                    h.CompFueledTravel.Refuel(30f);
                    Check(h.Lift() && h.LastEmergency==FlightFault.None,"next safe flight clears emergency status");
                }
                End("COMPLETE");return;
            }else if(phase==9 && !h.Airborne){
                Check(h.LastEmergency==FlightFault.None && h.Position==origin,"deliberate landing only after cable clears");
                if(run.Contains("groundfire")){
                    var before=observedFlames;
                    var fire=PadFlame();
                    Traverse.Create(fire).Method("DoComplexCalcs").GetValue();
                    Check(observedFlames>before,"ground fire still damages parked helicopters");
                }
                End("COMPLETE");return;
            }
        }
    }
    bool OverHalfway()=>Traverse.Create(h).Property("WireLength").GetValue<float>()>.55f;
}
