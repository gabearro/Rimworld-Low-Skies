using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using LowSkies;
using RimWorld;
using RimWorld.Planet;
using SmashTools.Targeting;
using Vehicles;
using Vehicles.World;
using Verse;
using UnityEngine;
namespace SkyTest;

public sealed partial class Bench
{
    Pawn rescuePilot;
    Map recoveryHome;
    RecoverySite disaster;
    PlanetTile waypoint;
    float courseIn;
    int waitThreat;
    string LeftBehind=>Path.Combine(folder,run+"-worldflight.txt");
    bool QuietSite=>run.Contains("quiet");
    bool ExistingMap=>run.Contains("home");
    bool LostEngine=>run.Contains("engine");
    bool WorldPod=>run.Contains("pod");
    bool ThreatCheck=>run.Contains("attack") || RetrieveCrew;
    bool RetrieveCrew=>run.Contains("rescue");
    bool HomeRidge=>ExistingMap && run.Contains("ridge");
    IntVec3 homeRock;
    string homeMedicine;

    // The departure pad is near the map center. A real world emergency
    // enters from a different edge on every generated map. Prepare a
    // landing strip on that bearing before the last VF fuel tick.
    void PrepareHomeApproach()
    {
        var direction=Quaternion.AngleAxis(courseIn,Vector3.up)*Vector3.forward;
        float reach=Mathf.Min(map.Size.x,map.Size.z)*.5f-h.Border-21f;
        var center=(map.Center.ToVector3Shifted()-direction*reach).ToIntVec3();
        Flat(center,37,37);
        Write($"APPROACH  prepared soil at {center} on course {courseIn:0.0}");
    }

    void PlaceHomeRidge()
    {
        // Commit to the same entry before adding an obstacle to the path.
        var course=Quaternion.AngleAxis(h.Heading,Vector3.up)*Vector3.forward;
        homeRock=(h.GroundCenter+course*11f).ToIntVec3();
        Check(homeRock.InBounds(map) && homeRock.GetEdifice(map)==null &&
            !homeRock.Roofed(map) && homeRock.GetFirstPawn(map)==null,"ridge test lane was clear");
        GenSpawn.Spawn(ThingMaker.MakeThing(ThingDef.Named("Granite")),homeRock,map);
        map.roofGrid.SetRoof(homeRock,RoofDefOf.RoofRockThick);
    }

    void CheckHomeRidge()
    {
        Check(h.Destroyed && h.LastImpact==ImpactSurface.Mountain &&
            homeRock.GetEdifice(map)?.def.defName=="Granite" && homeRock.GetRoof(map)?.isThickRoof==true,
            "a full speed mountain impact wrecked the helicopter and preserved the ridge");
        Check(map.listerThings.AllThings.Count(t=>t.def.defName==h.def.defName+"_Wreck")==1,
            "one wreck on the original home map");
        Check((rescuePilot.Spawned && rescuePilot.Map==map) || (rescuePilot.Dead && rescuePilot.Corpse?.Map==map),
            "original pilot accounted for at the ridge");
        Check(map.listerThings.AllThings.Single(t=>t.ThingID==homeMedicine).stackCount==9,
            "all nine doses of medicine in the original stack beside the wreck");
        Check(!rescuePilot.IsWorldPawn() && !Find.WorldObjects.AllWorldObjects.OfType<AerialVehicleInFlight>().Any(o=>o.Vehicle==h),
            "no duplicate world flight or stranded pilot");
    }

    void SetupRecovery()
    {
        if(reloaded){
            var record=File.ReadAllLines(LeftBehind);
            recoveryHome=Find.Maps.Single(m=>m.IsPlayerHome);
            disaster=Find.WorldObjects.AllWorldObjects.OfType<RecoverySite>().SingleOrDefault();
            map=ExistingMap?recoveryHome:disaster.Map;
            h=map.listerThings.AllThings.OfType<Helicopter>().Single();
            rescuePilot=h.AllPawnsAboard.Single();
            Check(h.Mode==FlightMode.Crashing && h.ThingID==record[0] && rescuePilot.ThingID==record[1],
                "original aircraft and pilot restored on crash map");
            Check(h.Height.ToString()==record[2] && h.GroundCenter.ToString()==record[3],"world descent height and position restored");
            if(ExistingMap){
                Check(disaster==null && h.Map==recoveryHome,"reloaded flight still over home with no extra map");
                if(HomeRidge){
                    homeRock=new IntVec3(int.Parse(record[6]),0,int.Parse(record[7]));
                    homeMedicine=record[8];
                }
            }else Check(disaster.TicksToScavengers.ToString()==record[4],"no reroll of scavengers or deadline on load");
            if(WorldPod){box=h.Pod;Check(box.ThingID==record[5],"same attached pod after map reload");}
            Current.Game.CurrentMap=map;
            phase=4;
            return;
        }
        recoveryHome=map;
        Flat(origin,50,45);HoldBystanders();
        h=Make(WorldPod?"Trestle":"Lantern",origin);
        rescuePilot=Crew(h,"pilot");
        var supplies=ThingMaker.MakeThing(ThingDefOf.MedicineIndustrial);supplies.stackCount=9;
        homeMedicine=supplies.ThingID;
        Check(h.inventory.innerContainer.TryAdd(supplies,false),"medical supplies loaded");
        if(WorldPod){
            box=(FreightPod)ThingMaker.MakeThing(ThingDef.Named("LS_TrestleContainer"));
            box.SetFactionDirect(Faction.OfPlayer);GenSpawn.Spawn(box,HookSite,map);
            TransporterUtility.InitiateLoading(new[]{box.Hold});
            var metal=ThingMaker.MakeThing(ThingDefOf.Steel);metal.stackCount=53;box.Hold.innerContainer.TryAdd(metal);
        }
        var ring=new List<PlanetTile>();
        var next=new List<PlanetTile>();
        var search=new Queue<PlanetTile>();
        var visited=new HashSet<PlanetTile>{map.Tile};
        search.Enqueue(map.Tile);
        waypoint=PlanetTile.Invalid;
        while(search.Count!=0 && !waypoint.Valid){
            var current=search.Dequeue();
            ring.Clear();Find.WorldGrid.GetTileNeighbors(current,ring);
            foreach(var t in ring){
                if(!visited.Add(t))continue;
                search.Enqueue(t);
                if(t.Tile.WaterCovered || t.Tile.hilliness==Hilliness.Impassable ||
                   !t.Tile.PrimaryBiome.canBuildBase || !t.Tile.PrimaryBiome.implemented ||
                   Find.WorldObjects.MapParentAt(t)!=null)continue;
                waypoint=t;break;
            }
        }
        if(QuietSite)Find.Storyteller.difficulty.allowBigThreats=false;
        if(ThreatCheck)Find.Storyteller.difficulty.allowBigThreats=true;
        Check(waypoint.Valid && h.Lift(),"liftoff for world exhaustion");
        phase=1;
    }
    void SendHome(bool detour)
    {
        var target=new GlobalTargetInfo(recoveryHome.Parent);
        var route=new TargetData<GlobalTargetInfo>();
        if(detour)route.targets.Add(new GlobalTargetInfo(waypoint));
        route.targets.Add(target);
        var picker=(ITargeterSource<GlobalTargetInfo,ArrivalOption>)h.CompVehicleLauncher;
        var arrival=picker.Select(target).options.Cast<ArrivalOption>().Single(o=>o.arrivalAction is FlightArrival);
        picker.OnTargetingFinished(route,arrival);
        Check(!h.Spawned && h.GetAerialVehicle()!=null,"VF owns the aircraft on its world route");
    }
    void VerifyManifest()
    {
        Check(h.inventory.innerContainer.TotalStackCountOfDef(ThingDefOf.MedicineIndustrial)==9 &&
            (!WorldPod || (h.Pod==box && !box.Spawned && box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==53)),
            "no lost or duplicated medical supplies or freight");
        Check(!h.IsWorldPawn() && !rescuePilot.IsWorldPawn() &&
            !Find.WorldObjects.AllWorldObjects.OfType<AerialVehicleInFlight>().Any(o=>o.Vehicle==h),
            "no leftover world vehicle or world pawn");
    }
    void RunRecovery()
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        if(phase==8){
            if(++frames==17)Capture("recovery");
            if(frames>=21){phase=5;frames=0;}
            return;
        }
        for(int i=0;i<5;i++){
            if(LongEventHandler.ShouldWaitForEvent)return;
            clock.DoSingleTick();
            if(phase==1 && h.HoverReady){
                if(WorldPod && h.Pod==null){
                    if(!h.CableBusy)Check(h.LiftPod(box),"attach loaded pod");
                    continue;
                }
                SendHome(true);phase=2;
            }else if(phase==2){
                var flight=h.GetAerialVehicle();
                if(flight==null)throw new Exception("Missed the world leg.");
                if(!ExistingMap && (flight.DrawPos-waypoint.Layer.GetTileCenter(waypoint)).sqrMagnitude>
                    .16f*(waypoint.Layer.GetTileCenter(recoveryHome.Tile)-waypoint.Layer.GetTileCenter(waypoint)).sqrMagnitude)continue;
                courseIn=Find.WorldGrid.GetHeadingFromTo(flight.Tile.Layer,flight.DrawPos,flight.flightPath.First.GetCenter(flight));
                Write($"WORLD  home={recoveryHome.Tile} waypoint={waypoint} course={courseIn} fuel={h.CompFueledTravel.Fuel}");
                if(ExistingMap)PrepareHomeApproach();
                if(LostEngine)h.statHandler.SetComponentHealthPercent("Power",0f);
                else{
                    h.CompFueledTravel.ConsumeFuel(float.MaxValue);
                    h.CompFueledTravel.Refuel(h.CompFueledTravel.ConsumptionRatePerTick*h.CompVehicleLauncher.FuelConsumptionWorldMultiplier*.5f);
                    Check(!h.CompFueledTravel.EmptyTank,"last fuel burned by VF itself on the next world tick");
                }
                phase=3;
            }else if(phase==3 && h.Spawned){
                Check(h.Mode==FlightMode.Crashing && !h.CompVehicleLauncher.inFlight && !h.CanSteer &&
                    h.LastEmergency==(LostEngine?FlightFault.Engine:FlightFault.Fuel),"world loss of lift entered a real descent");
                Check(Math.Abs(Mathf.DeltaAngle(courseIn,h.Heading))<2f,"course from the active leg");
                map=h.Map;disaster=map.Parent as RecoverySite;
                VerifyManifest();
                if(ExistingMap){
                    Check(recoveryHome==map && disaster==null && !Find.WorldObjects.AllWorldObjects.OfType<RecoverySite>().Any(),
                        "dry over home uses existing map with no new encounter");
                    if(HomeRidge)PlaceHomeRidge();
                }else{
                    Check(disaster!=null && map.Tile==waypoint && map!=recoveryHome,"new encounter on the tile under the flight");
                    Check(!disaster.ShouldRemoveMapNow(out _) && disaster.GetGizmos().Any(),"crash map retained with player controls");
                    Check(disaster.GetComponent<FormCaravanComp>()!=null,"form caravan command available");
                    Write($"RECOVERY  site={map.Tile} size={map.Size} eta={disaster.TicksToScavengers} inspect={disaster.GetInspectString()}");
                    if(QuietSite)Check(disaster.TicksToScavengers<0,"Peaceful blocks hostile scavengers");
                    if(ThreatCheck){
                        // Exercise the threat path even if the natural roll was quiet.
                        var fields=Traverse.Create(disaster);
                        if(disaster.TicksToScavengers<0){
                            Check(PawnGroupMakerUtility.TryGetRandomFactionForCombatPawnGroup(210f,out Faction enemy,
                                validator:f=>!f.IsPlayer && PawnGroupMakerUtility.CanGenerateAnyNormalGroup(f,210f),
                                allowNonHumanlike:false),"eligible hostile faction for the simulated attack");
                            fields.Field("points").SetValue(210f);
                            fields.Field("scavengers").SetValue(enemy);
                            fields.Field("due").SetValue(clock.TicksGame+12500);
                            Write("RECOVERY  forcing the hostile branch on a quiet roll");
                        }
                        Check(disaster.TicksToScavengers>=9900 && disaster.TicksToScavengers<=22500 &&
                            disaster.GetInspectString().Contains("hours"),"visible warning with several hours to act");
                    }
                }
                phase=4;
            }else if(phase==4){
                if(!reloaded && run.Contains("save") && h.Height<.84f && h.Height>.4f){
                    File.WriteAllLines(LeftBehind,new[]{h.ThingID,rescuePilot.ThingID,h.Height.ToString(),h.GroundCenter.ToString(),
                        disaster?.TicksToScavengers.ToString()??"home",h.Pod?.ThingID??"none",
                        homeRock.x.ToString(),homeRock.z.ToString(),homeMedicine});
                    Reload();return;
                }
                if(h.Airborne)continue;
                if(HomeRidge){CheckHomeRidge();End("COMPLETE");return;}
                if(ExistingMap)Check(h.LastImpact==ImpactSurface.Ground,"clear approach ended on open ground");
                Check(h.Spawned && !h.Destroyed && h.GetInspectString().Contains("Emergency landing") && h.LastImpact!=ImpactSurface.None,
                    "recoverable forced landing on the incident map");
                VerifyManifest();
                Check(!h.CompVehicleLauncher.CompInspectStringExtra().Contains("Ready for launch") &&
                       h.CompVehicleLauncher.CompInspectStringExtra().Contains(LostEngine?"Repair":"Refuel"),
                       "inspect panel explains why the crew cannot launch");
                Check(rescuePilot.Spawned && rescuePilot.Map==map && !rescuePilot.Dead && !h.AllPawnsAboard.Contains(rescuePilot),
                    "original survivor outside the grounded helicopter");
                Check(LostEngine?!h.CompFueledTravel.EmptyTank:h.CompFueledTravel.EmptyTank,"right fuel state after world crash");
                if(run.Contains("preview")){
                    Current.Game.CurrentMap=map;CameraAt(h.Position,14f);ShowActions(h);phase=8;return;
                }
                phase=5;
            }else if(phase==5){
                if(RetrieveCrew){
                    HoldBystanders();
                    map=recoveryHome;
                    rescue=Make("Gannet",map.Center+new IntVec3(-28,0,-26));
                    Crew(rescue,"pilot");
                    Check(rescue.Lift(),"second crew launched from home");
                    phase=10;continue;
                }
                if(ThreatCheck){
                    var fields=Traverse.Create(disaster);
                    var faction=fields.Field("scavengers").GetValue<Faction>();
                    Check(faction!=null && faction.HostileTo(Faction.OfPlayer),"hostile group owns the warning");
                    fields.Field("due").SetValue(clock.TicksGame+5);
                    waitThreat=clock.TicksGame+10;
                    phase=6;continue;
                }
                Check(h.TryAddPawn(rescuePilot,h.GetHandler("pilot")) && !h.Lift(),"cannot leave without fuel or repairs");
                if(LostEngine)h.statHandler.SetComponentHealthPercent("Power",1f);
                h.CompFueledTravel.Refuel(100f);
                Check(h.Lift(),"refuel or repair and lift from crash site");
                if(ExistingMap){End("COMPLETE");return;}
                phase=7;
            }else if(phase==6 && clock.TicksGame>=waitThreat){
                var faction=Traverse.Create(disaster).Field("scavengers").GetValue<Faction>();
                var group=map.mapPawns.SpawnedPawnsInFaction(faction);
                Check(group.Count>0 && group.All(p=>p.lord!=null && p.Position.DistanceToEdge(map)<12) &&
                    group.Select(p=>p.lord).Distinct().Count()==1,"a single hostile group arrived from the edge");
                Check(disaster.TicksToScavengers<0 && !disaster.ShouldRemoveMapNow(out _),"threat consumed and crew still on recovery map");
                clock.DebugSetTicksGame(clock.TicksGame+60001);
                Check(!disaster.ShouldRemoveMapNow(out _),"stranded crew keeps the site after the first day");
                Write("SCAVENGERS  "+group.Count+" "+faction.Name);
                End("COMPLETE");return;
            }else if(phase==10 && rescue.HoverReady){
                // Use the ordinary menu action to enter a live incident.
                (h,rescue)=(rescue,h);
                SendFlight(disaster,false);
                phase=11;
            }else if(phase==11 && h.Spawned && h.HoverReady){
                map=disaster.Map;
                Check(h.Map==map && h.CanSteer && rescuePilot.Spawned && rescuePilot.Map==map &&
                    h.FlyTo(rescuePilot.Position),"arrive in a hover and approach survivor");
                phase=12;
            }else if(phase==12 && h.HoverReady){
                Check(h.Hoist(rescuePilot),"hoist survivor from the actual incident map");
                phase=13;
            }else if(phase==13 && h.HoverReady && !h.CableBusy){
                Check(h.AllPawnsAboard.Contains(rescuePilot) && !rescuePilot.Spawned && !rescuePilot.Dead,
                    "same survivor aboard rescue helicopter");
                Check(Traverse.Create(disaster).Method("Survivor").GetValue<Pawn>()==h,"crew in helicopter counted as survivors");
                SendFlight(recoveryHome.Parent,false);phase=14;
            }else if(phase==14 && h.Spawned){
                Check(h.Map==recoveryHome && h.Airborne && h.AllPawnsAboard.Contains(rescuePilot) &&
                    !rescuePilot.IsWorldPawn(),"rescue pilot returned home with the evacuee");
                Check(rescue.Spawned && rescue.Map==map && rescue.inventory.innerContainer.TotalStackCountOfDef(ThingDefOf.MedicineIndustrial)==9 &&
                    !disaster.ShouldRemoveMapNow(out _),"abandoned airframe and supplies remain for the first day");
                var f=Traverse.Create(disaster);
                Check(f.Method("Survivor").GetValue<Pawn>()==null,"empty aircraft is not a survivor");
                f.Field("due").SetValue(clock.TicksGame+4);
                waitThreat=clock.TicksGame+9;phase=15;
            }else if(phase==15 && clock.TicksGame>=waitThreat){
                var faction=Traverse.Create(disaster).Field("scavengers").GetValue<Faction>();
                Check(disaster.TicksToScavengers<0 && map.mapPawns.SpawnedPawnsInFaction(faction).Count==0,
                    "no scavengers sent after the airlift");
                clock.DebugSetTicksGame(clock.TicksGame+60001);
                Check(disaster.ShouldRemoveMapNow(out bool remove) && remove,"abandoned site can expire after evacuation");
                disaster.CheckRemoveMapNow();
                Check(disaster.Destroyed && h.Map==recoveryHome && h.AllPawnsAboard.Contains(rescuePilot),
                    "closing the old map leaves evacuee home");
                End("COMPLETE");return;
            }else if(phase==7 && h.HoverReady){
                SendHome(false);phase=9;
            }else if(phase==9 && h.Spawned){
                Check(h.Map==recoveryHome && h.Airborne && h.CanSteer && h.AllPawnsAboard.Contains(rescuePilot),
                    "recovered aircraft and original crew returned home");
                VerifyManifest();
                Check(!disaster.ShouldRemoveMapNow(out _),"one day grace for returning to supplies");
                clock.DebugSetTicksGame(clock.TicksGame+60001);
                Check(disaster.ShouldRemoveMapNow(out bool remove) && remove,"empty incident map can expire");
                disaster.CheckRemoveMapNow();
                Check(disaster.Destroyed && h.Spawned && h.Map==recoveryHome && h.AllPawnsAboard.Contains(rescuePilot),
                    "cleanly removed the empty map without losing the returning pilot");
                VerifyManifest();
                End("COMPLETE");return;
            }
        }
    }
}
