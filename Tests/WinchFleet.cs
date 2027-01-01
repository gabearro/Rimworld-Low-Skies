using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;
using Verse.AI;

namespace SkyTest;

// Three independent rows, four directions each. Deliberately perform
// simultaneous lifts so one winch cannot take another aircraft's load.
public sealed partial class Bench
{
    sealed class LiftSite
    {
        public Helicopter ship;
        public IntVec3 origin;
        public Rot4 heading;
        public Pawn person;
        public FreightPod pod;
        public Thing freight;
        public IntVec3 Start=>origin+new IntVec3(4,0,-4);
        public int trip;
        public IntVec3 Goal=>trip%2==0?origin+new IntVec3(-4,0,4):Start;
        public Rot4 Turn=>new Rot4((heading.AsInt+1+trip)%4);
        public string Key=>ship.def.defName.Substring(3)+"-"+heading.AsInt;
        public bool landed,sampled,reversed,controlOverride;
        public Thing Load=>pod!=null?pod:person;
        public bool Aboard=>!Load.Spawned && (pod!=null?ship.Pod==pod:ship.AllPawnsAboard.Contains(person));
    }
    readonly List<LiftSite> sites=new();
    int fleetFrames;
    bool FreightYard=>run.Contains("yard");
    bool PadTraffic=>run.Contains("traffic");
    bool PetOnPad=>run.Contains("pettraffic");
    bool CheckLiftControl=>run.Contains("control");
    bool clearedPad;
    IntVec3 trafficCell;
    string Bystander=>PetOnPad?"terrier":"worker";
    readonly Queue<LiftSite> fleetShots=new();
    void CheckFleetFlight(LiftSite site)
    {
        var craft=site.ship;
        if(craft.Mode==FlightMode.Hover && !Traverse.Create(craft).Field("forced").GetValue<bool>())return;
        var seat=craft.GetHandler("pilot");
        var pilot=seat.thingOwner.Count==0?null:seat.thingOwner[0];
        Write($"OFF HOVER  {site.Key} from={site.origin} mode={craft.Mode} at={craft.Position} crew={craft.HasEnoughOperators} pilot={seat.RoleFulfilled} fuel={craft.CompFueledTravel.Fuel} speed={craft.CompVehicleLauncher.FlightSpeed} control={craft.GetStatValue(VehicleStatDefOf.FlightControl)} temperature={map.mapTemperature.OutdoorTemp}");
        if(pilot!=null)Write($"PILOT  {pilot.ThingID} downed={pilot.Downed} dead={pilot.Dead} mental={pilot.InMentalState} health="+
            string.Join(",",pilot.health.hediffSet.hediffs.Select(t=>t.ToString())));
        foreach(var m in Traverse.Create(typeof(Messages)).Field("liveMessages").GetValue<List<Message>>())Write("MESSAGE  "+m.text);
        throw new InvalidOperationException("unexpected flight change "+site.Key);
    }
    void SetupRigFleet()
    {
        if(run.Contains("trace"))TraceHits();
        Flat(new IntVec3(92,0,73),112,82);
        int delta=(12-GenLocalDate.HourOfDay(map)+24)%24;
        Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+delta*2500);
        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        map.weatherManager.curWeatherAge=4100;
        start=last=Find.TickManager.TicksGame;
        // The crashlanded start can supply a pet as well as colonists.
        // Keep both outside the lanes. Traffic tests add their own pawn
        // after the aircraft has already accepted the delivery.
        var pets=map.mapPawns.AllPawnsSpawned.Where(p=>p.Faction==Faction.OfPlayer && p.RaceProps.Animal);
        foreach(var p in map.mapPawns.FreeColonistsSpawned.Concat(pets).Distinct().ToList()){
            Write($"BYSTANDER  {p.ThingID} {p.Position}");
            if(!p.Downed)p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait,18000),JobCondition.InterruptForced);
        }
        Rand.PushState(9876);
        try{
            for(int rig=0;rig<=2;rig++)for(int view=0;view<4;view++){
                var site=new LiftSite{origin=new IntVec3(50+view*28,0,45+rig*28),heading=new Rot4(view)};
                sites.Add(site);
                string name=rig==2 || FreightYard?"Trestle":rig==1?"Gannet":"Lantern";
                var craft=site.ship=Make(name,site.origin,site.heading);
                Crew(craft,"pilot");
                Paint(craft,"Default",rig==2?new Color(.49f,.65f,.7f):rig==1?new Color(.96f,.63f,.18f):
                    new Color(.8f,.26f,.13f),Color.white,Color.gray);
                if(rig==2 || FreightYard){
                    site.pod=(FreightPod)ThingMaker.MakeThing(ThingDef.Named("LS_TrestleContainer"));
                    site.pod.SetFactionDirect(Faction.OfPlayer);
                    GenSpawn.Spawn(site.pod,site.Start,map,site.heading);
                    TransporterUtility.InitiateLoading(new[]{site.pod.Hold});
                    var pack=site.freight=ThingMaker.MakeThing(ThingDefOf.Steel);pack.stackCount=40+view;
                    site.pod.Hold.innerContainer.TryAdd(pack);
                }else{
                    var pawn=site.person=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
                    GenSpawn.Spawn(pawn,site.Start,map,Rot4.South);
                    if((rig==1)!=run.Contains("swap"))HealthUtility.TryAnesthetize(pawn);
                    else pawn.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait,760),JobCondition.InterruptForced);
                }
                Check(craft.Lift(),"liftoff "+site.Key);
            }
        }finally{Rand.PopState();}
        phase=1;h=sites[0].ship;
        CameraAt(sites[0].Start);
    }
    void RunRigFleet()
    {
        if(run.Contains("emergency")){RunInterruptedLifts();return;}
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        Find.ScreenshotModeHandler.Active=true;
        if(fleetShots.Count>0){
            var site=fleetShots.Peek();
            if(fleetFrames==0)CameraAt((phase==2?site.Start:site.Goal)+IntVec3.North*2,9.3f);
            if(++fleetFrames<4)return;
            Capture((phase==2?"up-":"down-")+site.Key);
            fleetShots.Dequeue();fleetFrames=0;
            return;
        }
        for(int tick=0;tick<(FreightYard?12:4);tick++){
            clock.DoSingleTick();
            if(phase==1 && sites.All(s=>s.ship.HoverReady)){
                foreach(var site in sites)
                    Check(site.pod!=null?site.ship.LiftPod(site.pod):site.ship.Hoist(site.person),"rigging "+site.Key);
                phase=2;
            }
            if(phase<2)continue;
            foreach(var site in sites){
                var craft=site.ship;
                CheckFleetFlight(site);
                if(!craft.CableBusy){
                    if(site.controlOverride){
                        Check(Traverse.Create(craft).Field("finishingOnBackup").GetValue<bool>() &&
                            craft.LastEmergency==FlightFault.None && craft.GetStatValue(VehicleStatDefOf.FlightControl)<=0f,
                            "held hover until this line stowed "+site.Key);
                        craft.statHandler.SubtractStatOffset(VehicleStatDefOf.FlightControl,-10f);
                        craft.statHandler.MarkAllDirty();
                        site.controlOverride=false;
                    }
                    if(phase==3 && PadTraffic && site.reversed && !clearedPad && site.Key=="Trestle-3"){
                        Check(craft.HoverReady && craft.Position==site.origin && site.Aboard &&
                            !site.landed && !site.sampled && worker.Spawned && !worker.Dead && worker.Position==trafficCell &&
                            site.pod.Hold.innerContainer.Count==1 && site.pod.Hold.innerContainer[0]==site.freight &&
                            site.freight.stackCount==40+site.heading.AsInt && !craft.CanRelease(site.Goal,site.Turn),
                            $"crew rewound before halfway with the original sealed pod and the {Bystander} still on the pad");
                        worker.Position=site.origin+new IntVec3(10,0,0);
                        clearedPad=true;
                        Check(craft.LowerPod(site.Goal,site.Turn),$"accept the same pad once the {Bystander} leaves");
                        site.reversed=false;
                    }
                    continue;
                }
                var state=Traverse.Create(craft);
                var journey=state.Field("trip").GetValue<object>();
                if(phase==3 && PadTraffic && site.Key=="Trestle-3" && worker==null &&
                    state.Field("lineTicks").GetValue<int>()==Traverse.Create(journey).Property("FirstLine").GetValue<int>()-6){
                    var old=GenAdj.OccupiedRect(site.Goal,site.Turn,ThingDef.Named("LS_FreightPod").size);
                    // A roaming terrier interrupted a real run at (129,105).
                    // Reproduce that exact obstruction inside the footprint.
                    trafficCell=PetOnPad?site.Goal+IntVec3.West:
                        GenAdj.OccupiedRect(site.Goal,site.Turn,site.pod.def.size).First(c=>!old.Contains(c));
                    var kind=PetOnPad?DefDatabase<PawnKindDef>.GetNamed("YorkshireTerrier"):PawnKindDefOf.Colonist;
                    worker=PawnGenerator.GeneratePawn(kind,Faction.OfPlayer);
                    GenSpawn.Spawn(worker,trafficCell,map,Rot4.South);
                    worker.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait,1500),JobCondition.InterruptForced);
                    Check(worker.Spawned && worker.Position==trafficCell && !craft.CanRelease(site.Goal,site.Turn),
                        PetOnPad?"terrier walked under the load after clearance":"worker arrived on the outer edge after clearance");
                }
                if(!site.reversed && Traverse.Create(journey).Field("reverse").GetValue<bool>()){
                    site.reversed=true;
                    Write($"INTERRUPTED  {site.Key} phase={phase} tick={state.Field("lineTicks").GetValue<int>()} facing={craft.Rotation}");
                    if(phase==3 && site.pod!=null)DescribePad(site.Goal,site.Turn,craft,site.pod);
                    var notifications=Traverse.Create(typeof(Messages)).Field("liveMessages").GetValue<List<Message>>();
                    foreach(var msg in notifications.Where(m=>m.text.Contains("Reeling in") || m.text.Contains("Lift stopped")))
                        Write("MESSAGE  "+msg.text);
                }
                float extension=state.Property("WireLength").GetValue<float>();
                bool held=state.Property("LoadOnWire").GetValue<bool>();
                if(held && !site.Aboard)throw new InvalidOperationException("lost load "+site.Key);
                if(!site.sampled && held && extension>=.49f && extension<=.51f){
                    site.sampled=true;
                    if(site.pod==null && craft.Rotation==Rot4.West)
                        throw new InvalidOperationException("rescue hatch hidden "+site.Key);
                    if(craft.Position!=craft.GroundCenter.ToIntVec3() || craft.LandAt(site.Goal,site.heading))
                        throw new InvalidOperationException("aircraft left its lift "+site.Key);
                    if(run.Contains("views"))fleetShots.Enqueue(site);
                    if(CheckLiftControl){
                        var control=VehicleStatDefOf.FlightControl;
                        craft.statHandler.AddStatOffset(control,-10f);
                        craft.statHandler.MarkAllDirty();
                        site.controlOverride=true;
                        Check(craft.GetStatValue(control)<=0f && craft.statHandler.StatEfficiency(control)>0 &&
                            craft.HasEnoughOperators,"suppress combined reading under load "+site.Key);
                    }
                }
                if(phase==3 && !held && !site.landed){
                    Check(site.Load.Spawned && site.Load.Position==site.Goal &&
                        site.Goal.GetThingList(map).Count(t=>t==site.Load)==1,"touchdown "+site.Key);
                    site.landed=true;
                }
            }
            if(fleetShots.Count>0)return;
            if(!sites.All(s=>s.ship.HoverReady))continue;
            foreach(var site in sites){
                Write($"RIG END  {phase} {site.Key} held={site.Aboard} touched={site.landed} pos={site.ship.Position} yaw={site.ship.Heading}");
                Check(site.sampled,"half-extension crossed with the load "+site.Key);
                if(CheckLiftControl)Check(!site.controlOverride && site.ship.GetStatValue(VehicleStatDefOf.FlightControl)>0 &&
                    site.ship.LastEmergency==FlightFault.None,"recovered cleanly in hover "+site.Key);
                Check(site.ship.Position==site.origin && site.ship.Rotation==site.heading,
                    "original hover restored "+site.Key);
                if(phase==2)Check(site.Aboard,"aboard "+site.Key);
                else Check(site.landed && !site.Aboard && (site.pod==null ||
                    site.pod.Rotation==site.Turn && site.pod.Hold.innerContainer.Count==1 &&
                    site.pod.Hold.innerContainer[0]==site.freight && site.freight.stackCount==40+site.heading.AsInt),
                    "released and accounted for "+site.Key);
            }
            if(phase==3){
                var delivered=sites.Where(s=>s.pod!=null).ToList();
                var onMap=map.listerThings.ThingsOfDef(ThingDef.Named("LS_TrestleContainer"));
                Check(onMap.Count==delivered.Count && delivered.All(s=>onMap.Contains(s.pod) && s.ship.Pod==null) &&
                    delivered.Select(s=>s.freight).Distinct().Count()==delivered.Count,
                    "unique original pods and steel stacks, all hooks empty");
                if(FreightYard && sites[0].trip<3){
                    Write("SHUTTLE  completed round "+(sites[0].trip+1));
                    foreach(var site in sites){
                        site.trip++;
                        site.landed=site.sampled=site.reversed=false;
                    }
                    phase=1;continue;
                }
                if(PadTraffic)Check(clearedPad && worker.Spawned && !worker.Dead && worker.Position!=trafficCell,
                    $"safely delivered after the {Bystander} cleared the pad");
                End("COMPLETE");return;
            }
            foreach(var site in sites){
                site.sampled=false;
                if(site.pod!=null && !site.ship.CanRelease(site.Goal,site.Turn))
                    DescribePad(site.Goal,site.Turn,site.ship,site.pod);
                Check(site.pod==null?site.ship.Lower(site.person,site.Goal):site.ship.LowerPod(site.Goal,site.Turn),
                    "delivery accepted "+site.Key);
            }
            phase=3;
        }
    }
}
