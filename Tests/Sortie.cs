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
    static Vector3 ReleasePoint(Helicopter craft,int slot)
    {
        var pose=AccessTools.Method(typeof(Helicopter),"FlightGun").Invoke(craft,new object[]{slot,true});
        return (Vector3)AccessTools.Method(typeof(Helicopter),"LaunchPoint").Invoke(craft,new object[]{pose});
    }
    Map homeMap;
    MapParent raidTarget;
    bool RaidSite=>run.Contains("site");
    bool LostSite=>RaidSite && run.Contains("expire");
    bool PadReturn=>run.Contains("direct");
    IntVec3 inboundCell;
    IntVec3 rangeCenter;
    Dictionary<IntVec3,RoofDef> blockedGuns;
    // Choose a firing lane on this actual generated map. The nearest point
    // in the first few cells can be just inside a mountain or a river.
    IntVec3 ChooseRange()
    {
        var aim=inboundCell+h.Rotation.FacingCell*22;
        var best=IntVec3.Invalid;
        int bestScore=0;
        foreach(var c in GenRadial.RadialCellsAround(aim,63,true)){
            if(!h.Inside(c,14) || c.Fogged(map) || c.Roofed(map) || !c.Standable(map) ||
               c.GetEdifice(map)!=null || c.GetFirstPawn(map)!=null || c.GetFirstBuilding(map)!=null)continue;
            int score=0;
            for(int i=0;i<16;i++){
                float radians=i*Mathf.PI/8f;
                var test=c+new IntVec3(Mathf.RoundToInt(12f*Mathf.Cos(radians)),0,Mathf.RoundToInt(12f*Mathf.Sin(radians)));
                if(!test.Fogged(map) && !test.Roofed(map) && GenSight.LineOfSight(test,c,map,true))score++;
            }
            if(score>bestScore){bestScore=score;best=c;}
            if(score==16)break;
        }
        Write($"RANGE  {best} with {bestScore}/16 open approaches");
        return best;
    }
    string RaidRecord=>Path.Combine(folder,run+"-sortie.txt");
    string CrewAndGear()=>TeamRaid?TeamManifest():string.Join(" ",new[]{h.ThingID,h.GetHandler("pilot").thingOwner[0].ThingID,
        h.GetHandler("gunner").thingOwner[0].ThingID,h.GetHandler("passenger").thingOwner[0].ThingID,
        HardwareID(h,0),HardwareID(h,1),h.Context(2).Gun.Weapon.ThingID})+
        (run.Contains("pinned")?" "+h.GunAt(0).Cartridge?.defName+" "+h.GunAt(1).Cartridge?.defName:"");
    bool RaidSave=>run.Contains("save");
    bool UseMenu=>run.Contains("menu");
    FloatMenu arrivals;
    FloatMenuOption airChoice;
    string RaidStage=>Path.Combine(folder,run+"-checkpoint.txt");
    // Compare total rounds, including loaded magazines, across VF takeoff,
    // world travel, local combat and the homecoming. A reload is free to
    // move rounds between a magazine and the stores on the same aircraft.
    bool MeasureStores=>run.Contains("stores");
    string SuppliesFile=>Path.Combine(folder,run+"-stores.txt");
    // VF can complete its timed deployment before our next update. Inspect
    // the same people and equipment whether seated or already on the pad.
    Pawn HomeCrewMember(string[] record,int index,string seat)
    {
        string id=record[index];
        var passenger=h.GetHandler(seat).thingOwner.InnerListForReading.SingleOrDefault(p=>p.ThingID==id);
        var outside=h.Map.mapPawns.AllPawnsSpawned.SingleOrDefault(p=>p.ThingID==id);
        if((passenger==null)==(outside==null) || (passenger??outside).Dead)
            throw new InvalidOperationException("Expected one living "+seat+" crew member "+id+" in the original seat or on the home map");
        return passenger??outside;
    }
    void CheckHomeManifest(string when)
    {
        var record=File.ReadAllText(RaidRecord).Split(' ');
        var crew=new[]{HomeCrewMember(record,1,"pilot"),HomeCrewMember(record,2,"gunner"),HomeCrewMember(record,3,"passenger")};
        int outside=crew.Count(p=>p.Spawned && p.Map==h.Map);
        Write($"HOME CREW  {when} seated={h.AllPawnsAboard.Count} on map={outside} deploy={VehicleMod.settings.main.deployOnLanding}");
        Check(h.ThingID==record[0] && crew.Distinct().Count()==3 && h.AllPawnsAboard.Count+outside==3 &&
            HardwareID(h,0)==record[4] && HardwareID(h,1)==record[5] &&
            crew[2].equipment.Primary?.ThingID==record[6] && (h.GunAt(0).Cartridge?.defName??"")==record[7] &&
            (h.GunAt(1).Cartridge?.defName??"")==record[8],"all original crew, guns and firing preferences "+when);
    }
    FiringContext InspectDoorWeapon()
    {
        var door=h.Context(2);
        if(door.Shooter!=null || !run.Contains("refillsave") || !h.Spawned || h.Airborne || !h.Map.IsPlayerHome)return door;
        var record=File.ReadAllText(RaidRecord).Split(' ');
        var who=HomeCrewMember(record,3,"passenger");
        var primary=who.equipment.Primary;
        if(primary?.ThingID!=record[6])throw new InvalidOperationException("Door gun changed after disembarking");
        return new FiringContext(h,GunSpec.For(primary),who,true,null);
    }
    // The game can advance world flight between LoadedGame and the first
    // rendered update. Take the snapshot at the actual reload tick.
    void ObserveRaidReload()
    {
        Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
        var stage=File.ReadAllText(RaidStage).Split(' ')[1];
        h=stage switch{
            "takeoff"=>(Helicopter)Find.Maps.SelectMany(m=>m.listerThings.AllThings).OfType<VehicleSkyfaller_Leaving>()
                .Single(x=>x.vehicle is Helicopter).vehicle,
            "world"=>(Helicopter)Find.WorldObjects.AllWorldObjects.OfType<AerialVehicleInFlight>().Single(a=>a.Vehicle is Helicopter).Vehicle,
            _=>Find.Maps.SelectMany(m=>m.listerThings.AllThings).OfType<Helicopter>().Single()
        };
        var saved=File.ReadAllLines(SuppliesFile+".before");
        int tick=int.Parse(saved[0]);
        float previous=float.Parse(saved[1],System.Globalization.CultureInfo.InvariantCulture);
        Write($"RELOAD  {stage} tick={Find.TickManager.TicksGame}/{tick} fuel={h.CompFueledTravel.Fuel:R}/{previous:R}");
        Check(Find.TickManager.TicksGame==tick,"same simulation tick across "+stage+" reload");
        Check(Math.Abs(h.CompFueledTravel.Fuel-previous)<.001f,"fuel preserved across "+stage+" reload");
        CheckSupplies("after "+stage);
    }
    string ShotsAndStores()
    {
        if(Ammo && run.Contains("pinned")){
            // A door shooter may draw from the same hold as a fitted gun.
            // Feed.Reserve is the amount accessible to one shooter. Adding it
            // across stations counts cargo twice and loses sight of rounds
            // as soon as the other gun moves them into its magazine.
            var slots=new[]{0,1,2};
            var door=InspectDoorWeapon();
            var feeds=new[]{Magazine(h,0),Magazine(h,1),Ballistics.Current.Inspect(door)};
            var personal=door.Shooter.inventory.innerContainer;
            var hold=h.inventory.innerContainer;
            var types=feeds.SelectMany(f=>new[]{f.Cartridge,f.Left>0?f.Loaded:null})
                .Where(t=>t!=null).Distinct().OrderBy(t=>t.defName,StringComparer.Ordinal);
            return string.Join(" ",types.Select(t=>{
                int cargo=hold.TotalStackCountOfDef(t);
                int carried=personal.TotalStackCountOfDef(t);
                int loaded=feeds.Where(f=>f.Loaded==t).Sum(f=>f.Left);
                int spent=slots.Where(i=>feeds[i].Cartridge==t).Sum(i=>h.GunAt(i).Shots*feeds[i].PerShot);
                Write($"ROUND  {t.defName} cargo={cargo} carried={carried} loaded={loaded} fired={spent}");
                return t.defName+"="+(cargo+carried+loaded+spent);
            }));
        }
        // Track the three distinct feeds in the fixture's original order.
        // Include the remaining shot from a partially consumed Steel item.
        return string.Join(" ",Enumerable.Range(0,3).Select(i=>{
            var mag=i==2?Ballistics.Current.Inspect(InspectDoorWeapon()):Magazine(h,i);
            if(mag.Reserve<0)return "unlimited";
            int credit=mag.UnitsPerItem>1 && h.Context(i).Gun?.Magazine is {} belt?
                Traverse.Create(belt).Field("credit").GetValue<int>():0;
            return mag.Cartridge.defName+"="+(mag.Reserve*mag.UnitsPerItem+
                (mag.Left+credit+mag.PerShot*h.GunAt(i).Shots)*mag.ItemsPerShot);
        }));
    }
    void CheckSupplies(string when)
    {
        if(!MeasureStores)return;
        var saved=File.ReadAllLines(SuppliesFile);
        float initial=float.Parse(saved[0],System.Globalization.CultureInfo.InvariantCulture);
        float now=h.CompFueledTravel.Fuel;
        string current=ShotsAndStores();
        Write($"STORES  {when} fuel={now:F4}/{initial:F4} shots={h.GunAt(0).Shots},{h.GunAt(1).Shots},{h.GunAt(2).Shots} totals={current}");
        Check(current==saved[1],"all ammunition accounted for "+when);
        if(Ammo && run.Contains("pinned"))
            Check(Enumerable.Range(0,2).All(i=>h.GunAt(i).Cartridge!=null && Magazine(h,i).Cartridge==h.GunAt(i).Cartridge),
                "both selected raid rounds retained "+when);
        Check(now>0 && now<=initial && (when!="on landing" || now<initial),"fuel within departure limit "+when);
    }
    DateTime raidObserved;
    int observedTick;
    void SaveSortie(string state)
    {
        if(MeasureStores){
            CheckSupplies("before "+state);
            File.WriteAllLines(SuppliesFile+".before",new[]{
                Find.TickManager.TicksGame.ToString(),h.CompFueledTravel.Fuel.ToString("R",System.Globalization.CultureInfo.InvariantCulture)});
        }
        File.WriteAllText(RaidStage,raidTarget.GetUniqueLoadID()+" "+state);
        Reload();
    }
    // Verify the live VF stat modifiers as well as the saved unlock flags.
    // The test also covers upgrades on an unspawned vehicle in world travel.
    void CheckRaidRefits()
    {
        if(!run.Contains("refit"))return;
        var tree=h.CompUpgradeTree;
        Check(tree.Props.def.nodes.Take(3).All(tree.NodeUnlocked) && !tree.Upgrading,"all paid Kestrel upgrades remain installed");
        RefitStats(h,true);
        Check(Tech("FieldRefits").IsFinished && Tech("Coaxial").IsFinished &&
            !Tech("Turboshaft").IsFinished && !Tech("Amphibious").IsFinished,"only chosen research branches unlocked");
    }
    void SetupRaid()
    {
        homeMap=Find.Maps.First(m=>m.IsPlayerHome);
        if(reloaded){
            var record=File.ReadAllText(RaidStage).Split(' ');
            if(record[1]=="refill"){
                map=homeMap;
                h=map.listerThings.AllThings.OfType<Helicopter>().Single();
                Check(!h.Airborne && h.LastEmergency==FlightFault.None &&
                    Claims.ClaimedBy(h.Position)==h,"parked helicopter after home refill reload");
                CheckHomeManifest("after home refill reload");
                var listing=map.GetComponent<VehicleReservationManager>();
                Check(!map.Disposed && h.GetGizmos().Any(),"parked commands restored on the new map");
                Check(listing.VehicleListed(h,"LoadVehicle") && h.AmmoTarget(Magazine(h,1).Cartridge)==3,
                    "pending top-up and target restored on the home map");
                CheckRaidSupply();
                int count=h.cargoToLoad.Sum(q=>q.CountToTransfer);
                var rifle=Ammo?Magazine(h,0).Cartridge:null;
                Check(count==3+(Ammo?50-Loose(rifle):0),"verified the spare-ammo deficit exactly once after reload");
                if(h.AllPawnsAboard.Count!=0)h.DisembarkAll();
                CheckHomeManifest("after disembarkation");
                Check(h.AllPawnsAboard.Count==0 && h.cargoToLoad.Sum(q=>q.CountToTransfer)==count &&
                    h.RequestAmmo()==0,"crew disembarks without losing or duplicating the order");
                Check(listing.VehicleListed(h,"LoadVehicle") && h.cargoToLoad.Sum(q=>q.CountToTransfer)==count,
                    "request still listed, no second manifest");
                End("COMPLETE");return;
            }
            raidTarget=Find.WorldObjects.AllWorldObjects.OfType<MapParent>().Single(s=>s.GetUniqueLoadID()==record[0]);
            if(record[1] is "insertion" or "extraction"){
                ReloadRaidTeam(record[1]=="extraction");
                return;
            }
            if(record[1]=="takeoff"){
                var leaving=homeMap.listerThings.AllThings.OfType<VehicleSkyfaller_Leaving>().Single();
                Check(leaving.arrivalAction is FlightArrival,"overflight order saved during VF takeoff");
                h=(Helicopter)leaving.vehicle;
                Check(CrewAndGear()==File.ReadAllText(RaidRecord),"same crew and weapons during departure");
                phase=3;
            }else if(record[1]=="world"){
                var plane=Find.WorldObjects.AllWorldObjects.OfType<AerialVehicleInFlight>().Single(a=>a.Vehicle is Helicopter);
                h=(Helicopter)plane.Vehicle;
                Check(plane.flightPath.ArrivalAction is FlightArrival && !h.Spawned,"airborne arrival survives a world save");
                phase=4;
            }else{
                map=raidTarget.Map;
                h=map.listerThings.AllThings.OfType<Helicopter>().Single();
                Check(h.Drafted && EngineSwitch(h).isActive(),"restore ignition on an airborne raid save");
                Check(h.Airborne && h.Mode==FlightMode.Orbit && CrewAndGear()==File.ReadAllText(RaidRecord),"orbit and crew survive a raid-map save");
                Check(map.mapPawns.AnyPawnBlockingMapRemoval,"map remains active after overflight save");
                inboundCell=h.Position;
                phase=9;
            }
            CheckRaidRefits();
            return;
        }
        Flat(origin,60,55);
        // Give the homecoming test a known open approach. A procedurally
        // generated mountain colony can be fogged or roofed on all sides.
        // Enemy settlements still use their original, untouched edges.
        Flat(new IntVec3(map.Center.x,0,9),9,7);
        h=Make(TeamRaid?"Shrike":"Kestrel",origin,Rot4.East);
        if(run.Contains("refit")){
            FinishTech("Coaxial");FinishTech("Ordnance");FinishTech("FieldRefits");
            foreach(var node in h.CompUpgradeTree.Props.def.nodes.Take(3))Install(h,node);
            h.CompFueledTravel.Refuel(36f);
            Check(h.CompFueledTravel.Fuel>235f,"departure with extra fuel");
            CheckRaidRefits();
        }
        if(UseMenu){
            int delta=(12-GenLocalDate.HourOfDay(map)+24)%24;
            Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+delta*2500);
            start=last=Find.TickManager.TicksGame;
            Paint(h,"Tiger",new Color(.44f,.56f,.62f),new Color(.18f,.24f,.27f),new Color(.71f,.79f,.76f));
        }
        if(TeamRaid)LoadRaidTeam();
        else{
            if(run.Contains("integrated")){FinishTech("Coaxial");FinishTech("Ordnance");InstallGun(h,0,"Belt");InstallGun(h,1,"Salvo");}
            Crew(h,"pilot");Crew(h,"gunner",true);
            rifleman=Crew(h,"passenger",true);
            rifleman.equipment.DestroyAllEquipment();
            rifleman.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("Gun_AssaultRifle")));
            if(run.Contains("pinned")){
                Check(h.Fit(0,Add(h,ThingDef.Named("Gun_AssaultRifle"))) && h.Fit(1,Add(h,ThingDef.Named("LS_Salvo"))),"fit a rifle and rocket for a raid");
                if(Ammo){
                    var types=Ballistics.Current.Choices(h.Context(0).Gun);
                    var other=types.First(d=>d!=Magazine(h,2).Cartridge);
                    Check(h.ChooseAmmo(0,other) && h.ChooseAmmo(1,Magazine(h,1).Cartridge),"independent selection for both raid weapons");
                }
            }
            else if(!run.Contains("integrated"))Check(h.Fit(0,Add(h,ThingDef.Named("LS_Belt"))) && h.Fit(1,Add(h,ThingDef.Named("LS_Salvo"))),"load Kestrel before launch");
            ZeroSupplyPolicy(h);
            if(!CE)Check(h.ChooseAmmo(1,ThingDef.Named("Shell_HighExplosive")),"select legacy HE rockets for this raid");
            bool separate=Ammo && run.Contains("pinned") && run.Contains("separate");
            if(separate)Supply(h,2,70);
            Supply(h,0,LiveRaid?120:50);Supply(h,1,1);
            if(!separate)Supply(h,2,70);
            var pod=Magazine(h,1);
            Check(pod.Capacity==(CE?12:16) && Ballistics.Current.Reload(h.Context(1),pod) &&
                Magazine(h,1).Left==(pod.Cartridge==null?pod.Capacity:1),
                "take the installed or legacy rocket pod through departure with its magazine loaded");
            if(h.Context(0).Gun.BuiltIn!=null){
                var belt=Magazine(h,0);
                Check(belt.Capacity>0 && Ballistics.Current.Reload(h.Context(0),belt) && Magazine(h,0).Left>0,
                    "begin the raid with a finite aircraft gun magazine");
            }
            if(Ammo && run.Contains("pinned")){
                Check((Magazine(h,0).Cartridge!=Magazine(h,2).Cartridge)==separate,
                    separate?"different types for door and mount":"shared type for door and mount");
                Check(Magazine(h,2).Cartridge==doorAmmo && Magazine(h,2).PerShot==1 &&
                    Magazine(h,0).PerShot==1,"one rifle round charged per shot");
            }
            if(run.Contains("topup"))SetRaidSupply();
            if(MeasureStores)File.WriteAllLines(SuppliesFile,new[]{
                h.CompFueledTravel.Fuel.ToString("R",System.Globalization.CultureInfo.InvariantCulture),ShotsAndStores()});
        }
        File.WriteAllText(RaidRecord,CrewAndGear());
        if(run.Contains("last")){
            foreach(var p in homeMap.mapPawns.FreeColonistsSpawned.ToList()){
                p.DeSpawn();Find.WorldPawns.PassToWorld(p);
            }
            Check(homeMap.mapPawns.FreeColonistsSpawned.Count==0 && h.AllPawnsAboard.Any(p=>p.IsFreeColonist),
                "all remaining colonists are aboard the helicopter");
        }
        CameraAt(origin);
        phase=1;
    }

    ArrivalOption AirOption(MapParent parent,bool raid)
    {
        var launcher=(ITargeterSource<GlobalTargetInfo,ArrivalOption>)h.CompVehicleLauncher;
        var target=new GlobalTargetInfo(parent);
        Check(launcher.TargeterValid && launcher.CanTarget(target).isValid,"VF accepts world target "+parent.Label);
        var options=launcher.Select(target).options.Cast<ArrivalOption>().ToList();
        Write("ARRIVALS  "+string.Join(" | ",options.Select(o=>o.label.ToString())));
        var stay=options.Single(o=>o.arrivalAction is FlightArrival);
        Check(stay.AcceptanceReport.Accepted,"one usable overflight option");
        string expected=raid?$"Attack {parent.Label}: Stay airborne":$"Stay airborne over {parent.Label}"+(parent.HasMap?"":".");
        Check(stay.label.ToString()==expected,"arrival label uses the game's punctuation and capitalization");
        Check(raid?options.Any(o=>o.arrivalAction is ArrivalAction_AttackSettlement):
            options.Any(o=>o.continueWith!=null || (o.arrivalAction is ArrivalAction_LoadMap && o.arrivalAction is not FlightArrival)),
            "standard VF landing options retained");
        return stay;
    }
    void EstimateTrip(PlanetTile tile)
    {
        float expectedFuel=h.CompVehicleLauncher.FuelNeededToLaunchAtDist(tile);
        File.WriteAllText(Path.Combine(folder,run+".route"),FormattableString.Invariant($"{h.CompFueledTravel.Fuel:R} {expectedFuel:R}"));
        Write($"WORLD LAUNCH  {h.CompFueledTravel.Fuel:0.000} fuel with VF estimate {expectedFuel:0.000}");
    }
    void CheckTrip()
    {
        var prediction=File.ReadAllText(Path.Combine(folder,run+".route")).Split(' ');
        float actual=float.Parse(prediction[0],System.Globalization.CultureInfo.InvariantCulture)-h.CompFueledTravel.Fuel;
        float estimate=float.Parse(prediction[1],System.Globalization.CultureInfo.InvariantCulture);
        Write($"WORLD COST  {actual:F3} measured vs {estimate:F3} estimated");
        Check(actual>0 && Math.Abs(actual-estimate)<Math.Max(.3f,estimate*.075f),"arrival fuel agrees with VF launch estimate");
    }
    void SendFlight(MapParent destination,bool raid)
    {
        var order=AirOption(destination,raid);
        var targets=new TargetData<GlobalTargetInfo>();
        targets.targets.Add(new GlobalTargetInfo(destination));
        ((ITargeterSource<GlobalTargetInfo,ArrivalOption>)h.CompVehicleLauncher).OnTargetingFinished(targets,order);
    }
    // Open the real VF targeting control and choose an option through
    // SmashTools' own menu. Feed it a fixed target in lieu of mouse input.
    void OpenOrderMenu(MapParent parent,bool raid)
    {
        var target=new GlobalTargetInfo(parent);
        var choice=AirOption(parent,raid);
        if(h.Airborne)LaunchButton(h).action();
        else h.CompVehicleLauncher.CompGetGizmosExtra().OfType<Command_ActionHighlighter>().Single().action();
        var picker=Traverse.Create(typeof(TargeterDispatcher)).Property("Current").GetValue() as WorldTargeter<ArrivalOption>;
        Check(picker!=null && picker.TargetTexture!=null,"VF world targeter opened through the flight command");
        CameraJumper.TryJump(target,CameraJumper.MovementMode.Cut);
        var pick=Traverse.Create(picker);
        pick.Field("curTarget").SetValue(target);
        pick.Field("curResult").SetValue(h.CompVehicleLauncher.CanTarget(target));
        pick.Method("PrimaryClick").GetValue<TargeterResult>();
        var result=pick.Method("PrimaryClick").GetValue<TargeterResult>();
        Check(result.options?.Count>1,"targeter exposes multiple arrival choices");
        AccessTools.Method(typeof(SmashTools.Targeting.Targeter<GlobalTargetInfo>),"Finalize",new[]{typeof(List<ITargetOption>)})
            .Invoke(picker,new object[]{result.options});
        arrivals=Find.WindowStack.Windows.OfType<FloatMenu>().Last();
        arrivals.vanishIfMouseDistant=false;
        arrivals.windowRect.position=new Vector2(UI.screenWidth*.54f,UI.screenHeight*.42f);
        airChoice=Traverse.Create(arrivals).Field("options").GetValue<List<FloatMenuOption>>().Single(o=>o.Label==choice.label.ToString());
        Check(!airChoice.Disabled,"native arrival menu contains a selectable stay-airborne order");
        frames=0;
    }
    bool AcceptMenu(string label)
    {
        Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
        if(++frames==22)Capture(label);
        if(frames<28)return false;
        airChoice.Chosen(false,arrivals);arrivals.Close(false);
        return true;
    }
    void RaidEntryChecks(Map destination)
    {
        CheckRaidRefits();
        Check(h.Spawned && h.Map==destination && h.HoverReady && !h.CompVehicleLauncher.inFlight,"arrived in a local hover on the chosen map");
        Check(Find.CurrentMap==destination && Find.Selector.IsSelected(h),"camera and selection follow the arriving helicopter");
        Write($"OWNERSHIP  wp={h.IsWorldPawn()} contains={Find.WorldPawns.Contains(h)} vf={h.GetAerialVehicle()?.GetUniqueLoadID()??"-"} owner={h.holdingOwner?.Owner?.GetType().Name??"-"} objects={Find.WorldObjects.AllWorldObjects.OfType<AerialVehicleInFlight>().Count(a=>a.Vehicle==h)} riders={string.Join(",",h.AllPawnsAboard.Select(p=>p.ThingID+" world="+p.IsWorldPawn()))}");
        Check(!Find.WorldPawns.Contains(h),"aircraft released by the world pawn registry");
        Check(!Find.WorldObjects.AllWorldObjects.OfType<AerialVehicleInFlight>().Any(a=>a.Vehicle==h),"no residual VF world object");
        Check(h.holdingOwner==destination.spawnedThings && destination.spawnedThings.Contains(h),
              "local map owns the returned aircraft");
        Check(h.AllPawnsAboard.Count==(TeamRaid?6:3) && h.AllPawnsAboard.All(p=>!p.Spawned && !p.IsWorldPawn()) &&
            File.ReadAllText(RaidRecord)==CrewAndGear(),"all crew and gear remain aboard");
        Write($"ENTRY  {h.Position} height={h.VisualLift:F3} ground={h.GroundCenter:F3} edge={h.Position.DistanceToEdge(destination)} map={destination.Size}");
        Check(h.Position==h.GroundCenter.ToIntVec3() && h.CustomRectForSelector.Value.Contains(h.DrawPos.ToIntVec3()),"arrival coordinates and raised selector agree");
        Check(h.Position.DistanceToEdge(destination)>=h.Border && h.Position.DistanceToEdge(destination)<h.Border+22,"entry near a map edge");
        Check(Claims.ClaimedBy(h.Position)!=h,"no landing footprint on arrival");
        Find.GameEnder.CheckOrUpdateGameOver();
        Check(!Find.GameEnder.gameEnding,"airborne crew keeps colony alive");
        var commands=h.GetGizmos().OfType<Command>().ToList();
        Check(commands.All(c=>c.defaultLabel is not ("Fly to" or "Hover" or "Land")) &&
              EngineSwitch(h).defaultLabel=="VF_UndraftVehicle".Translate(),"arrival has one engine switch and no redundant flight buttons");
        Check(!LaunchButton(h).Disabled,"world launch available on arrival");
        var mounts=commands.OfType<Vehicles.Rendering.Command_TargeterCooldownAction>().ToArray();
        int expected=Enumerable.Range(0,h.MountCount).Count(i=>h.Context(i).Gun!=null);
        Check(mounts.Length==expected && expected>0 && mounts.All(m=>!m.Disabled && m.vehicle==h),
            "all mounted guns have active VF turret commands on arrival");
        Check(!commands.Any(c=>c.defaultLabel is "Mount fire" or "Auto mounts" or "Fire rocket"),
            "no duplicate firing commands");
        foreach(var title in new[]{"Orbit","Door fire"}
            .Concat(TeamRaid?new[]{"Insert squad","Extract squad"}:Array.Empty<string>())){
            var command=commands.FirstOrDefault(c=>c.defaultLabel==title);
            Check(command!=null && !command.Disabled,"enabled on arrival "+title);
        }
    }

    void RunRaid(int elapsed)
    {
        if(observedTick!=elapsed || raidObserved==default){observedTick=elapsed;raidObserved=DateTime.UtcNow;}
        if((DateTime.UtcNow-raidObserved).TotalSeconds>3){
            var windows=Find.WindowStack.Windows.ToList();
            Write($"STOP  elapsed={elapsed} phase={phase} current={Find.CurrentMap?.Parent} spawned={h?.Spawned} paused={Find.TickManager.ForcePaused} world={h?.GetAerialVehicle()?.flightPath?.Count} windows={string.Join(",",windows.Select(w=>w.GetType().Name))}");
            if(!Environment.GetCommandLineArgs().Contains("-Headless"))Capture("paused");
            raidObserved=DateTime.UtcNow;
        }
        if(phase==1 && elapsed>60){
            var targets=Find.WorldObjects.Settlements.Where(s=>s.Spawned && s.Faction!=null &&
                s.Faction!=Faction.OfPlayer && s.Tile.Layer==homeMap.Tile.Layer && !s.HasMap &&
                (run.Contains("neutral")?!s.Faction.HostileTo(Faction.OfPlayer):s.Faction.HostileTo(Faction.OfPlayer)))
                .OrderBy(s=>Find.WorldGrid.ApproxDistanceInTiles(s.Tile,homeMap.Tile));
            raidTarget=targets.FirstOrDefault(s=>h.CompVehicleLauncher.OptionsAt(new GlobalTargetInfo(s)).Any(o=>o.arrivalAction is ArrivalAction_AttackSettlement));
            if(raidTarget==null && elapsed<560)return;
            Check(raidTarget!=null,"real settlement available for attack");
            if(RaidSite){
                Check(TileFinder.TryFindNewSiteTile(out var siteTile,homeMap.Tile,4,14),"found a valid bandit camp tile");
                var camp=SiteMaker.MakeSite(SitePartDefOf.BanditCamp,siteTile,raidTarget.Faction,true,260);
                Find.WorldObjects.Add(camp);
                raidTarget=camp;
                Check(!camp.HasMap && camp.Spawned,"bandit camp needs a newly generated map");
            }
            Write("RAID  "+raidTarget.Label+"  distance "+Find.WorldGrid.ApproxDistanceInTiles(homeMap.Tile,raidTarget.Tile)+" faction "+raidTarget.Faction+" hostile "+raidTarget.Faction.HostileTo(Faction.OfPlayer));
            var ring=new List<PlanetTile>();Find.WorldGrid.GetTileNeighbors(homeMap.Tile,ring);
            Check(!h.CompVehicleLauncher.OptionsAt(new GlobalTargetInfo(ring[0])).Any(o=>o.arrivalAction is FlightArrival),"no overflight on an empty world tile");
            if(run.Contains("air"))Check(h.Lift(),"local takeoff for departure");
            phase=2;
        }
        if(phase==2 && (!run.Contains("air") || h.HoverReady)){
            EstimateTrip(raidTarget.Tile);
            if(UseMenu){OpenOrderMenu(raidTarget,!RaidSite);phase=21;return;}
            SendFlight(raidTarget,!RaidSite);phase=22;
        }
        if(phase==21 && AcceptMenu("attack-order"))phase=22;
        if(phase==22){
            Check(!h.Spawned && h.CompVehicleLauncher.inFlight,"departure through VF targeter");
            phase=3;moment=elapsed;
            if(RaidSave && !run.Contains("air")){SaveSortie("takeoff");return;}
        }
        if(phase==3 && !h.Spawned && h.GetAerialVehicle()!=null){
            Check(h.GetAerialVehicle().flightPath.ArrivalAction is FlightArrival,"VF world flight carries requested overflight");
            phase=4;
            if(LostSite){
                raidTarget.Destroy();
                Check(!raidTarget.Spawned,"quest site expired in transit");
                phase=25;return;
            }
            if(RaidSave && run.Contains("world")){SaveSortie("world");return;}
        }
        if(phase==25 && h.GetAerialVehicle()==null){
            var caravan=Find.WorldObjects.AllWorldObjects.OfType<VehicleCaravan>().Single(v=>v.Vehicles.Contains(h));
            Check(caravan.Spawned && !raidTarget.HasMap && CrewAndGear()==File.ReadAllText(RaidRecord),"VF caravan keeps the whole crew after destination loss");
            var target=new GlobalTargetInfo(homeMap.Parent);
            var route=new TargetData<GlobalTargetInfo>();
            route.targets.Add(target);
            var picker=(ITargeterSource<GlobalTargetInfo,ArrivalOption>)caravan;
            var over=picker.Select(target).options.Cast<ArrivalOption>().Single(o=>o.arrivalAction is FlightArrival);
            picker.OnTargetingFinished(route,over);
            Check(h.GetAerialVehicle()!=null,"caravan can return home without prior landing");
            phase=10;return;
        }
        if((phase==3 || phase==4) && h.Spawned){
            map=raidTarget.Map;
            Check(map!=null && map!=homeMap && raidTarget.Faction.HostileTo(Faction.OfPlayer),"hostile map generated with correct relations");
            RaidEntryChecks(map);
            Check(h.Drafted && EngineSwitch(h).isActive(),"ignition on after airborne arrival");
            CheckTrip();
            Check(!raidTarget.ShouldRemoveMapNow(out _) && map.mapPawns.AnyPawnBlockingMapRemoval,"crewed helicopter keeps enemy map open");
            inboundCell=h.Position;
            Write("INBOUND  "+inboundCell+" facing "+h.Rotation+" guns "+h.GunAt(0).Shots);
            if(UseMenu)CameraAt(h.Position+h.Rotation.FacingCell*3+IntVec3.North*2,13f);
            phase=5;moment=elapsed;
        }
        if(TeamRaid && (phase==5 || phase is >=61 and <=66)){RunTeamRaid(elapsed);return;}
        if(LiveRaid && phase is 5 or 31 or 32){
            MeetDefenders(elapsed);return;
        }
        if(phase==5 && UseMenu && elapsed-moment>90 && frames!=100){
            frames=100;Capture("entry");
        }
        if(phase==5 && elapsed-moment>195){
            Check(h.HoverReady && h.AllPawnsAboard.Count==3 && h.GunAt(0).Shots==0,"no automatic deployment, landing or opening fire");
            rangeCenter=ChooseRange();
            Check(rangeCenter.IsValid,"find an open approach on the raid map");
            var startPoint=GenRadial.RadialCellsAround(rangeCenter,16,true)
                .Where(c=>h.Inside(c) && c.DistanceToSquared(rangeCenter)>=144 && !c.Roofed(map) && !c.Fogged(map) &&
                     GenSight.LineOfSight(c,rangeCenter,map,true)).OrderBy(c=>c.DistanceToSquared(h.Position)).First();
            Check(h.FlyTo(startPoint),"fly from the entry edge to a firing position");
            phase=26;
        }
        if(phase==26 && h.HoverReady){
            var point=rangeCenter;
            dummy=(Building)ThingMaker.MakeThing(ThingDefOf.Wall,ThingDefOf.Steel);
            dummy.SetFactionDirect(raidTarget.Faction);
            GenSpawn.Spawn(dummy,point,map);
            if(run.Contains("ridge")){
                // A door shooter leans out as the panel opens. Wait until
                // the shooter has reached the firing position before setting
                // a physical roof over the barrel, never the moving door.
                Check(h.OpenDoors(new LocalTargetInfo(dummy)),"open doors for the ridge test");
                phase=41;return;
            }
            Aim(h,FireGroup.Mounts,dummy);Aim(h,FireGroup.Doors,dummy);
            phase=28;
        }
        if(phase==41 && h.DoorsOpen && h.DoorsExposed){
            Aim(h,FireGroup.Mounts,dummy);Aim(h,FireGroup.Doors,dummy);
            blockedGuns=new();
            foreach(int i in new[]{0,2}){
                var tip=ReleasePoint(h,i).Yto0();
                var cell=tip.ToIntVec3();
                Write($"RIDGE  {i} tip={tip:F4} cell={cell} origin={h.Position} heading={h.Heading:F2}");
                Check(cell!=h.Position,"offset gun has a distinct line of fire");
                // The idle bob changes the gun's angle by a fraction of a
                // degree. Cover either cell if the tip lies on their seam.
                foreach(float dx in new[]{-.025f,.025f})
                foreach(float dz in new[]{-.025f,.025f}){
                    var c=(tip+new Vector3(dx,0f,dz)).ToIntVec3();
                    if(c==h.Position || !c.InBounds(map))continue;
                    blockedGuns.TryAdd(c,c.GetRoof(map));
                    map.roofGrid.SetRoof(c,RoofDefOf.RoofRockThick);
                }
            }
            Check(!h.Position.Roofed(map) && !dummy.Position.Roofed(map),"center and target both remain in open air");
            phase=27;moment=elapsed;return;
        }
        if(phase==27 && elapsed-moment>370){
            Diagnose(h);
            foreach(int i in new[]{0,2}){
                var c=ReleasePoint(h,i).Yto0().ToIntVec3();
                Check(c.Roofed(map),"physical barrel is still under the ridge at "+c);
                Check(h.GunAt(i).Shots==0 && h.GunAt(i).Target.Thing==dummy && h.GunAt(i).Manual,
                    "no fire through a ridge, directed target retained at station "+i);
            }
            foreach(var pair in blockedGuns)map.roofGrid.SetRoof(pair.Key,pair.Value);
            phase=28;
        }
        if(phase==28){
            Check(h.Orbit(rangeCenter,12,true),"orbit target on a hostile map");
            if(UseMenu)CameraAt(rangeCenter+IntVec3.North,21f);
            moment=elapsed;phase=6;
        }
        if(phase==6 && UseMenu && elapsed-moment>96 && frames!=101){
            frames=101;Capture("orbit");
        }
        // Give each gun a full reload plus time to aim and find an open arc.
        if(phase==6 && elapsed-moment>255 && (elapsed-moment>1000+Math.Max(Magazine(h,0).ReloadTicks,Magazine(h,2).ReloadTicks) ||
            h.GunAt(0).Shots>0 && h.GunAt(2).Shots>0)){
            Diagnose(h);
            Check(h.Mode==FlightMode.Orbit && h.GunAt(0).Shots>0 && h.GunAt(2).Shots>0,"mounted and personal guns fire during the raid");
            Check(h.GunAt(1).Shots==0,"rocket still requires an explicit order");
            Check(h.AllPawnsAboard.Count==3 && h.Position!=inboundCell && !raidTarget.ShouldRemoveMapNow(out _),"raid still active while maneuvering");
            h.HoldFire();
            Check(h.FlyTo(inboundCell),"fly back toward entry edge");
            phase=7;
        }
        if(phase==7 && h.HoverReady){
            if(RaidSave){
                Check(h.Orbit(map.Center,15),"new orbit before saving");
                SaveSortie("raid");return;
            }
            phase=9;
        }
        if(phase==41 && !h.Airborne){
            var shell=Magazine(h,1).Cartridge;
            Check(!map.IsPlayerHome && h.LastEmergency==FlightFault.None && h.cargoToLoad.NullOrEmpty() &&
                ToLoad(shell)==0 && h.AmmoTarget(shell)==3,"normal touchdown away from home did not issue a request");
            Check(InMagazine(1,shell)==1 && Loose(shell)==0 &&
                SupplyRow(NewSupply(h),shell).Field("Request").GetValue<int>()==3,
                "three spare rockets are available for a voluntary away load despite the loaded pod");
            Check(h.Lift(),"crew lifts off again from the raid");
            phase=42;return;
        }
        bool leavingOutpost=phase==42 && h.HoverReady;
        if(phase==9 || leavingOutpost){
            if(!LiveRaid && !h.HoverReady){
                if(h.Mode!=FlightMode.Hover)Check(h.Hold(),"brake before departure");
                return;
            }
            if(!LiveRaid)Check(h.HoverReady,"can resume orders before departure");
            if(run.Contains("topup"))CheckAwaySupply();
            if(run.Contains("outpost") && !leavingOutpost){
                var away=GenRadial.RadialCellsAround(h.Position,42f,true).First(p=>h.CanSetDown(p,Rot4.North));
                var stack=ThingMaker.MakeThing(Magazine(h,1).Cartridge);
                stack.stackCount=3;
                var store=GenRadial.RadialCellsAround(away,12f,false).First(p=>p.InBounds(map) &&
                    !p.InHorDistOf(away,6f) && !p.Fogged(map) && p.Standable(map) && p.GetItemCount(map)==0);
                GenSpawn.Spawn(stack,store,map);
                stack.SetForbidden(false,false);
                map.areaManager.Home[store]=true;
                Check(!map.IsPlayerHome && h.LandAt(away,Rot4.North),"land voluntarily beside ammo in a marked home area on a hostile map");
                phase=41;return;
            }
            var depart=LaunchButton(h);
            if(depart.Disabled)Write($"BLOCKED  {depart.disabledReason} at {h.Position} mode={h.Mode} fuel={h.CompFueledTravel.Fuel:F1} heading={h.Heading:F1}");
            if(run.Contains("overfire"))
                Check(h.Height>.99f && h.IsBurning() && !h.HasAttachment(ThingDefOf.Fire) && h.AttachedExplosives==0,
                    "reproduced fire below the airborne footprint with a clear airframe");
            Check(!depart.Disabled,"departure control enabled");
            EstimateTrip(homeMap.Tile);
            if(PadReturn){
                var route=new TargetData<GlobalTargetInfo>();
                route.targets.Add(new GlobalTargetInfo(homeMap.Parent));
                LaunchProtocol.StartTargetingLocalMap(h,route,homeMap.Parent,homeMap.Center+new IntVec3(-28,0,-26),Rot4.West);
            }else if(UseMenu){OpenOrderMenu(homeMap.Parent,false);phase=23;return;}
            else SendFlight(homeMap.Parent,false);
            phase=24;
        }
        if(phase==23 && AcceptMenu("home-order"))phase=24;
        if(phase==24){
            Check(!h.Spawned && h.GetAerialVehicle()!=null && h.CompVehicleLauncher.inFlight &&
                !h.Airborne,"leave map directly in world flight");
            Check(!map.listerThings.AllThings.OfType<VehicleSkyfaller_Leaving>().Any(),"no second takeoff animation on leaving the raid");
            Check(!map.mapPawns.AnyPawnBlockingMapRemoval,"departed crew releases the raid map");
            phase=10;return;
        }
        if(phase==10 && h.Spawned){
            map=homeMap;
            if(!LostSite)CheckTrip();
            if(PadReturn){
                Check(!h.Drafted,"engine stays off after a VF world landing");
                Check(h.Map==map && !h.Airborne && h.Position==homeMap.Center+new IntVec3(-28,0,-26) && Claims.ClaimedBy(h.Position)==h,
                    "ordinary VF landing at the home pad after airborne departure");
                Check(h.GunAt(0).Shots>0 && h.GunAt(1).Shots==0,"fitted weapons retain firing history on a normal landing");
                if(run.Contains("topup"))CheckRaidSupply();
                if(run.Contains("refillsave")){CheckHomeManifest("before home refill save");SaveSortie("refill");return;}
                End("COMPLETE");return;
            }
            RaidEntryChecks(map);
            Check(h.Drafted && EngineSwitch(h).isActive(),"ignition on after airborne arrival");
            Check((LostSite || TeamRaid?h.GunAt(0).Shots==0:h.GunAt(0).Shots>0) && h.GunAt(1).Shots==0,"fitted weapons retain firing history");
            if(LiveRaid)Check(!h.Automatic(FireGroup.Mounts) && !h.Automatic(FireGroup.Doors) &&
                !h.GunAt(0).Target.IsValid && !h.GunAt(2).Target.IsValid,"leave combat orders at the enemy settlement");
            if(RecordRaid)CameraAt(h.Position+h.Rotation.FacingCell*2+IntVec3.North*2,12.5f);
            phase=33;
        }
        if(phase==33){
            if(RecordRaid && !RecordSegment("home",56))return;
            if(run.Contains("topup"))Check(h.cargoToLoad.Count==0 && h.Airborne,"no orders on return until touchdown");
            var pad=map.Center+new IntVec3(-28,0,-26);
            Check(h.LandAt(pad,Rot4.West),"choose a voluntary landing at home");
            phase=11;
        }
        if(phase==11 && !h.Airborne){
            CheckRaidRefits();
            Check(h.Spawned && h.Map==homeMap && h.Rotation==Rot4.West && Claims.ClaimedBy(h.Position)==h,"ground claims return after landing");
            Check(h.AllPawnsAboard.Count==(TeamRaid?6:3) && CrewAndGear()==File.ReadAllText(RaidRecord),"same crew and gear through both flights");
            CheckSupplies("on landing");
            if(run.Contains("topup"))CheckRaidSupply();
            if(run.Contains("refillsave")){CheckHomeManifest("before home refill save");SaveSortie("refill");return;}
            h.DisembarkAll();
            Check(h.AllPawnsAboard.Count==0,"unload crew on the home pad");
            End("COMPLETE");
        }
    }
}
