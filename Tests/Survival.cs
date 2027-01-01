using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;
using Verse.AI;

namespace SkyTest;

public sealed partial class Bench
{
    // Pick a tick on the desired side of the actual roll, without modifying
    // a live field or changing the game's random stream.
    static float FrameRoll(Helicopter craft)=>Rand.ValueSeeded(Gen.HashCombineInt(craft.thingIDNumber,Find.TickManager.TicksGame));
    static bool LossTick(Helicopter craft)=>FrameRoll(craft)>.65f;
    string KeptFrame=>Path.Combine(folder,run+"-retained.txt");
    bool KeepPod=>run.Contains("pod");
    bool KeepSlow=>run.Contains("slow");
    bool KeepLow=>run.Contains("recoverlow");
    bool FastFrame=>run.Contains("fast");
    bool BraceLoss=>run.Contains("pilot") || run.Contains("ridge") || run.Contains("second") ||
        (FastFrame && run.Contains("mid")) || (KeepSlow && run.Contains("high"));
    bool CriticalTestTick()
    {
        float roll=FrameRoll(h);
        // Use the same intermediate roll ranges at different speeds and
        // heights. The landing conditions should change the outcome.
        if(run.Contains("mid"))return roll is >.33f and <.56f;
        if(run.Contains("high"))return roll is >.64f and <.79f;
        return roll<(KeepLow?.72f:KeepSlow?.55f:.14f);
    }
    string[] Carried()=>new[]{h.ThingID,rescuePilot.ThingID,h.GunAt(0).Weapon.ThingID,h.Pod?.ThingID??"none"};
    void SetupSaveFrame()
    {
        if(reloaded){
            h=map.listerThings.AllThings.OfType<Helicopter>().Single();
            var expected=File.ReadAllLines(KeptFrame);
            rescuePilot=h.AllPawnsAboard.Concat(map.mapPawns.AllPawnsSpawned).First(p=>p.ThingID==expected[1]);
            Check(expected.SequenceEqual(Carried()),"same aircraft, crew, mounted rifle and pod after reload");
            Check(h.LastEmergency==FlightFault.Airframe,"recorded critical impact survived reload");
            if(h.Airborne){
                Check(h.Mode==FlightMode.Crashing && h.Height>0f,"resumed the original descent");
                phase=3;
            }else phase=4;
            return;
        }
        Flat(origin,78,56);
        HoldBystanders();
        h=Make(KeepPod?"Trestle":FastFrame?"Kestrel":"Lantern",origin,Rot4.East);
        rescuePilot=Crew(h,"pilot");
        var rifle=ThingMaker.MakeThing(ThingDef.Named("Gun_BoltActionRifle"));
        var meds=ThingMaker.MakeThing(ThingDefOf.MedicineIndustrial);meds.stackCount=8;
        Check(h.inventory.innerContainer.TryAdd(rifle,false) && h.Fit(0,rifle) &&
            h.inventory.innerContainer.TryAdd(meds,false),"fit a rifle and stow medicine");
        if(KeepPod){
            box=(FreightPod)ThingMaker.MakeThing(ThingDef.Named("LS_TrestleContainer"));
            box.SetFactionDirect(Faction.OfPlayer);GenSpawn.Spawn(box,Relative(5,0),map);
            TransporterUtility.InitiateLoading(new[]{box.Hold});
            var steel=ThingMaker.MakeThing(ThingDefOf.Steel);steel.stackCount=53;
            Check(box.Hold.innerContainer.TryAdd(steel),"pack pod");
        }
        Check(h.Lift(),"liftoff for survival test");
        phase=1;
    }
    void CheckPreserved()
    {
        Check(h.Spawned && !h.Airborne && !h.Destroyed && h.LastImpact==ImpactSurface.Ground &&
            h.LastEmergency==FlightFault.Airframe && Claims.ClaimedBy(h.Position)==h,"grounded repairable hull at touchdown");
        Check(!rescuePilot.Dead && rescuePilot.Spawned && !h.AllPawnsAboard.Contains(rescuePilot),"pilot evacuated");
        Check(File.ReadAllLines(KeptFrame).SequenceEqual(Carried()) &&
              h.inventory.innerContainer.TotalStackCountOfDef(ThingDefOf.MedicineIndustrial)==8 &&
              (!KeepPod || h.Pod is {Spawned:false,Dented:false} &&
                  h.Pod.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==53),
              "original weapon, onboard inventory and sealed pod still aboard");
        Check(!map.listerThings.AllThings.Any(t=>t.def.defName.EndsWith("_Wreck")) &&
              map.listerThings.AllThings.Count(t=>t is Helicopter)==1,"no wreck or replacement vehicle");
        float hp=h.GetStatValue(VehicleStatDefOf.BodyIntegrity);
        Write("SAVED FRAME  integrity="+hp+" at "+h.Position+" damage="+h.GetInspectString().Replace('\n',' '));
        Check(hp>=.01f && hp<.06f && h.statHandler.GetComponent("Power").Health==0 &&
            h.statHandler.GetComponent("Controls").Health==0 && h.statHandler.GetComponent("Mast").Health==0,
            "only a shell remains, critical systems still broken");
        Check(h.statHandler.NeedsRepairs && map.GetComponent<ListerVehiclesRepairable>().RepairsForFaction(Faction.OfPlayer).Contains(h) &&
            !h.CompVehicleLauncher.CanLaunchWithCargoCapacity(out _) && !h.Lift(),"listed for repairs and both launch modes blocked");
    }
    int lastRepair,repairs,shiftEnd,shiftCount;
    float shiftIntegrity;
    Thing foamPopper;
    void ProtectRepairSite()
    {
        // Treat fuel fires like an actual recovery crew. Trigger a stock
        // firefoam popper and let its normal effect reach the parking area.
        var pad=GenRadial.RadialCellsAround(h.Position+IntVec3.South*3,3f,true)
            .First(c=>c.InBounds(map) && c.Standable(map) && !c.Roofed(map) && c.GetEdifice(map)==null &&
                c.GetFirstPawn(map)==null && Claims.ClaimedBy(c)==null && !c.GetThingList(map).Any(t=>t.def.category==ThingCategory.Item));
        foamPopper=ThingMaker.MakeThing(ThingDef.Named("FirefoamPopper"));
        foamPopper.SetFactionDirect(Faction.OfPlayer);
        GenSpawn.Spawn(foamPopper,pad,map);
        foamPopper.TryGetComp<CompExplosive>().StartWick();
        Write($"FOAM  stock popper at {pad} fuel={h.CompFueledTravel.Fuel:0.00} leaking={h.CompFueledTravel.FuelLeaking} fire={h.IsBurning()}");
    }
    void StartHelicopterRepair()
    {
        // A Trestle can need most of a day. Hand off between ordinary
        // repair jobs before a single builder is forced to work all night.
        // Never set repair progress, pawn needs or component health here.
        float integrity=h.GetStatValue(VehicleStatDefOf.BodyIntegrity);
        if(shiftCount==0 && KeepPod && run.Contains("mechanic") && !run.Contains("nofoam"))ProtectRepairSite();
        if(shiftCount>0){
            Check(integrity>shiftIntegrity && worker.CurJobDef!=JobDefOf_Vehicles.RepairVehicle,
                "outgoing builder made progress and finished the current repair job");
            worker.workSettings.SetPriority(WorkTypeDefOf.Construction,0);
        }
        HoldBystanders();
        for(int n=0;n<40;n++){
            worker=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            if(!worker.WorkTypeIsDisabled(WorkTypeDefOf.Construction) &&
                !worker.WorkTypeIsDisabled(DefDatabase<WorkTypeDef>.GetNamed("Firefighter")) && !worker.Downed && !worker.InMentalState)break;
            worker.Destroy();worker=null;
        }
        Check(worker!=null,"made mechanic");
        worker.skills.GetSkill(SkillDefOf.Construction).Level=20;
        var bench=GenRadial.RadialCellsAround(h.Position+IntVec3.South*6,4f,true)
            .First(c=>c.InBounds(map) && c.Standable(map) && c.GetFirstPawn(map)==null &&
                c.GetFirstThing<Fire>(map)==null && Claims.ClaimedBy(c)==null);
        GenSpawn.Spawn(worker,bench,map);
        worker.workSettings.EnableAndInitialize();
        worker.workSettings.SetPriority(WorkTypeDefOf.Construction,1);
        worker.workSettings.SetPriority(DefDatabase<WorkTypeDef>.GetNamed("Firefighter"),1);
        foreach(var c in CellRect.CenteredOn(h.Position,18,18))map.areaManager.Home[c]=true;
        Check(new WorkGiver_RepairVehicle().PotentialWorkThingsGlobal(worker).Contains(h),"vehicle available to the mechanic");
        lastRepair=Find.TickManager.TicksGame-59;
        shiftIntegrity=integrity;
        shiftEnd=Find.TickManager.TicksGame+12000;
        Write($"BUILDER  shift={++shiftCount} worker={worker.ThingID} frame={h.ThingID} integrity={integrity:0.000}");
        phase=5;
    }
    void RepairShift()
    {
        int now=Find.TickManager.TicksGame;
        if(!worker.Spawned || worker.Downed || worker.Dead || worker.InMentalState)
            throw new Exception($"repairer unavailable {worker.ThingID} job={worker.CurJobDef} health={worker.health.summaryHealth.SummaryHealthPercent} "+
                $"spawned={worker.Spawned} down={worker.Downed} dead={worker.Dead} mental={worker.InMentalState} "+
                $"conditions={string.Join(",",worker.health.hediffSet.hediffs.Select(k=>k.def.defName))}");
        if(foamPopper!=null){
            if(!foamPopper.Destroyed || now<start+180)return;
            Check(CellRect.CenteredOn(h.Position,14,14).Any(c=>c.GetFirstThing(map,ThingDefOf.Filth_FireFoam)!=null),
                "ordinary firefoam covered the repair site");
            foamPopper=null;
        }
        if(now%1000==0)Write($"SHOP {worker.CurJobDef} {worker.Position} health {h.GetStatValue(VehicleStatDefOf.BodyIntegrity):0.000} repair {h.GetStatValue(VehicleStatDefOf.RepairRate)} work {worker.GetStatValue(StatDefOf.ConstructionSpeed):0.00}");
        if(now==start+4000 && h.GetStatValue(VehicleStatDefOf.BodyIntegrity)<.04f)
            throw new Exception("no measurable repairs after two shifts");
        if(worker.CurJobDef==JobDefOf_Vehicles.RepairVehicle || worker.CurJobDef==JobDefOf.BeatFire ||
            h.IsBurning() || now-lastRepair<60 || !h.statHandler.NeedsRepairs)return;
        if(now>=shiftEnd){
            StartHelicopterRepair();
            return;
        }
        // The standard VF repair toil finishes after 2,000 ticks. Issue a
        // new ordinary job for each shift in this isolated work area.
        var giver=new WorkGiver_RepairVehicle();
        var next=giver.JobOnThing(worker,h,true);
        lastRepair=now;
        string previous=worker.CurJobDef?.defName;
        bool accepted=next!=null && worker.jobs.TryTakeOrderedJob(next);
        if(accepted)repairs++;
        if(repairs<=2 || !accepted){
            var reserves=map.GetComponent<VehicleReservationManager>();
            Write($"ORDER {now-start} previous={previous} offered={next!=null} accepted={accepted} job={worker.CurJobDef} pos={worker.Position} at={h.Position} working={giver.CanBeWorkedOn(h)} moving={h.vehiclePather.Moving} reachable={worker.CanReach(new LocalTargetInfo(h.Position),PathEndMode.Touch,Danger.Deadly)} reserve={reserves.CanReserve(h,worker,giver.JobDef)} fire={h.IsBurning()} actor={worker.Faction==h.Faction} health={h.GetStatValue(VehicleStatDefOf.BodyIntegrity):0.000} sides={h.SurroundingCells.Count(c=>c.Standable(map))}");
        }
    }
    // One tick before contact, reproduce a fire line from a leaking
    // fuel cell. A pilot cannot choose to land here. An aircraft that
    // has lost all lift is already committed to the ground.
    bool spill,afterSkid;
    void BlockWithFire()
    {
        Check(KeepSlow && h.Rotation==Rot4.East && h.Position==origin,"stationary loss above the test strip");
        foreach(int x in new[]{-1,1})
            foreach(int z in new[]{-2,0,2}){
                var pos=origin+new IntVec3(x,0,z);
                if(pos.GetThingList(map).Any(t=>t is Fire f && f.parent==null))continue;
                var fire=(Fire)ThingMaker.MakeThing(ThingDefOf.Fire);
                fire.fireSize=1.5f;
                GenSpawn.Spawn(fire,pos,map);
            }
        Check(GenRadial.RadialCellsAround(origin,3f,true).All(pos=>!h.CanSetDown(pos,h.Rotation)),
            "no voluntary landing on any part of the burning strip");
        spill=true;
    }
    void InterruptedRepair()
    {
        StartHelicopterRepair();
        // Let VF clear any reservation made by crew just after evacuation.
        HoldBystanders();
        for(int i=0;i<122;i++)Find.TickManager.DoSingleTick();
        var job=new WorkGiver_RepairVehicle().JobOnThing(worker,h,true);
        Check(job!=null,"obtain a normal VF repair order");
        worker.jobs.StartJob(job,JobCondition.InterruptForced);
        var manager=map.GetComponent<VehicleReservationManager>();
        var reservations=manager.GetReservation<VehicleTargetReservation>(h);
        Check(reservations!=null && worker.CurJob==job && reservations.ReservedBy(worker,job.targetB),
            "builder holds the repair spot");
        reservations.VerifyAndValidateClaimants();
        Check(reservations.ReservedBy(worker,job.targetB),"active builder keeps the job");
        var cell=job.targetB;
        worker.jobs.StopAll();
        Check(worker.CurJob==null,"builder has no current job after interruption");
        Write("CANCELLATION  reserved after StopAll="+reservations.ReservedBy(worker,cell));
        reservations.VerifyAndValidateClaimants();
        Check(!reservations.ReservedBy(worker,cell) && reservations.CanReserve(worker,cell),
            "cancelled repair leaves the spot free");
        var next=new WorkGiver_RepairVehicle().JobOnThing(worker,h,true);
        Check(next!=null,"ordinary repair job available again");
        worker.jobs.StartJob(next,JobCondition.InterruptForced);
        Check(worker.CurJob==next && reservations.ReservedBy(worker,next.targetB),
            "builder can resume the same repair");
        End("COMPLETE");
    }
    void RunSaveFrame()
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        if(phase==4){
            CheckPreserved();
            if(run.Contains("cancelrepair")){InterruptedRepair();return;}
            if(!run.Contains("mechanic")){End("COMPLETE");return;}
            StartHelicopterRepair();
        }
        for(int n=0;n<(phase==5?45:6);n++){
            clock.DoSingleTick();
            if(phase==5)RepairShift();
            if(phase==1 && h.HoverReady){
                if(KeepPod && h.Pod==null){
                    if(!h.CableBusy)Check(h.LiftPod(box),"secure pod");
                    continue;
                }
                if(KeepLow)Check(h.LandAt(h.Position,Rot4.East),"descend to low altitude");
                else if(!KeepSlow)Check(h.FlyTo(Relative(36,0)),"accelerate to cruise");
                phase=2;
            }else if(phase==2 && (KeepLow?h.Height<.42f:KeepSlow || h.Position.x>=origin.x+11) && CriticalTestTick()){
                Check(KeepLow?h.Height<.42f:Mathf.Approximately(h.Height,1f),"expected altitude at impact");
                Check(h.InMotion==(!KeepLow && !KeepSlow),"expected ground motion before failure");
                File.WriteAllLines(KeptFrame,Carried());
                var state=Traverse.Create(h);
                var actual=new Vector2(state.Field("vx").GetValue<float>(),state.Field("vz").GetValue<float>());
                Write($"CRITICAL  roll={FrameRoll(h):0.000} at {h.Position} height={h.Height} speed={60f*actual.magnitude:0.00}");
                if(run.Contains("pilot")){
                    HealthUtility.TryAnesthetize(rescuePilot);
                    Check(rescuePilot.Downed,"incapacitated pilot at impact");
                }
                if(run.Contains("ridge")){
                    var ridge=h.Position+IntVec3.East*6;
                    GenSpawn.Spawn(ThingMaker.MakeThing(ThingDef.Named("Granite")),ridge,map);
                    map.roofGrid.SetRoof(ridge,RoofDefOf.RoofRockThick);
                }
                var tail=h.statHandler.GetComponent("Tail");
                foreach(var part in h.statHandler.components)if(part!=tail)part.SetHealth(0);
                h.statHandler.MarkAllDirty();
                BreakComponent(h,"Tail");
                Check(h.Mode==FlightMode.Crashing && !h.Destroyed &&
                    h.GetStatValue(VehicleStatDefOf.BodyIntegrity)<.01f,"real VF fatal threshold reached");
                if(run.Contains("second")){
                    clock.DoSingleTick();
                    var before=h.Height;
                    BreakComponent(h,"Tail");
                    Check(h.Airborne && before==h.Height,"second damage event left the glide intact");
                }
                phase=3;
            }else if(phase==3 && run.Contains("afterskid") && !afterSkid && h.Height==0f && h.InMotion){
                Check(h.Mode==FlightMode.Crashing && !rescuePilot.Downed,"pilot controlled the glide through first contact");
                HealthUtility.TryAnesthetize(rescuePilot);
                Check(rescuePilot.Downed,"pilot down only after the skid began");
                afterSkid=true;
            }else if(phase==3 && run.Contains("spill") && !spill && h.Height is >0f and <.030f){
                BlockWithFire();
            }else if(phase==3 && !reloaded && run.Contains("save") && h.Height is >.4f and <.85f){
                Reload();return;
            }else if(phase==3 && (h.Destroyed || !h.Airborne)){
                if(BraceLoss){
                    Check(h.Destroyed && map.listerThings.AllThings.Count(t=>t.def.defName.EndsWith("_Wreck"))==1,
                        "one wreck on unfavorable impact");
                    Check(h.LastImpact==(run.Contains("ridge")?ImpactSurface.Mountain:ImpactSurface.Ground),
                        "expected impact surface");
                    Check(rescuePilot.Spawned || rescuePilot.Dead,"pilot accounted for on loss");
                    End("COMPLETE");return;
                }
                if(run.Contains("afterskid"))Check(afterSkid,"the remaining slide did not undo the approach");
                if(run.Contains("spill")){
                    Write($"SPILL  position={h.Position} destroyed={h.Destroyed} burning={!h.Destroyed && h.IsBurning()}");
                    Check(spill && h.Spawned && !h.Airborne && h.Position==origin &&
                        h.IsBurning() && !h.CanSetDown(origin,Rot4.East),
                        "fire alone did not erase the saved aircraft or move the crash");
                    Check(Find.LetterStack.LettersListForReading.Any(l=>l.Label.ToString().Contains("Helicopter saved") &&
                        l is StandardLetter letter && letter.Text.ToString().Contains("fire")),
                        "crew warned to fight the fire");
                }
                CheckPreserved();
                if(run.Contains("save")){Reload();return;}
                phase=4;return;
            }else if(phase==5 && !h.statHandler.NeedsRepairs && !h.IsBurning()){
                Check(h.GetStatValue(VehicleStatDefOf.BodyIntegrity)>.985f,"mechanic repaired original vehicle in "+repairs+" ordered jobs");
                if(h.CompFueledTravel.Fuel<h.Spec.fuelPerSecond*8f)h.CompFueledTravel.Refuel(40f);
                Crew(h,"pilot");
                Write($"LAUNCH CHECK  fuel={h.CompFueledTravel.Fuel} fire={h.IsBurning()} attached={h.HasAttachment(ThingDefOf.Fire)} control={h.GetStatValue(VehicleStatDefOf.FlightControl)} issue={h.LiftProblem()}");
                Check(h.Lift(),"repaired vehicle can lift off again");
                phase=6;
            }else if(phase==6 && h.HoverReady){
                Check(h.CanSteer && h.LastEmergency==FlightFault.None && h.ThingID==File.ReadAllLines(KeptFrame)[0] &&
                    h.inventory.innerContainer.TotalStackCountOfDef(ThingDefOf.MedicineIndustrial)==8,
                    "same helicopter returned to service with supplies and no stale emergency");
                Check(File.ReadAllLines(KeptFrame).SequenceEqual(Carried()) &&
                    (!KeepPod || h.Pod.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==53),
                    "original mounted rifle and any sealed freight still aboard after repairs");
                End("COMPLETE");return;
            }
        }
    }
}
