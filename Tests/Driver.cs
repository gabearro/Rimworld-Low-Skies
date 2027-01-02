using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using LowSkies;
using RimWorld;
using Verse;
using Vehicles;
using SmashTools;
using SmashTools.Performance;
using UnityEngine;
namespace SkyTest;

// Only run on an isolated -quicktest map. This helper is excluded from the game download.
public sealed partial class Bench : GameComponent
{
    readonly string folder=Environment.GetEnvironmentVariable("LOW_SKIES_TEST_DIR");
    readonly string run=Environment.GetEnvironmentVariable("LOW_SKIES_CASE");
    bool active,started; int start,last,phase;
    Map map; IntVec3 origin; Helicopter h;
    public Bench(Game game){}
    bool Safe => !string.IsNullOrEmpty(folder) && !string.IsNullOrEmpty(run) &&
        Environment.GetCommandLineArgs().Contains("-quicktest") &&
        Environment.GetCommandLineArgs().Contains("-savedatafolder="+folder) &&
        Path.GetFullPath(GenFilePaths.SaveDataFolderPath).TrimEnd('/')==Path.GetFullPath(folder).TrimEnd('/');
    void Write(string msg)
    {
        Log.Message("[SkyTest] "+msg);
        File.AppendAllText(Path.Combine(folder,run+".txt"),msg+"\n");
    }
    void Check(bool yes,string msg){if(!yes)throw new InvalidOperationException(msg);Write("PASS  "+msg);}
    DateTime stopping;
    void End(string result){
        active=false;Write(result);
        if(Environment.GetCommandLineArgs().Contains("-Headless")){Root.Shutdown();return;}
        Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
        stopping=DateTime.UtcNow;
    }
    public override void StartedNewGame()
    {
        if(!Safe)return;
        PrepareBackgroundCapture();
        active=true;Write("NEW GAME  "+run);
        Write("GUNS  "+Ballistics.Current.Description+" activation="+!Ballistics.Unavailable);
    }
    public override void GameComponentUpdate()
    {
        if(stopping!=default){
            // VF rebuilds region grids asynchronously after loading a game.
            // Wait before disposing the native world arrays on lab shutdown.
            var path=Vehicles.World.WorldVehiclePathGrid.Instance;
            var task=path==null ? null : HarmonyLib.Traverse.Create(path).Field("curTask").GetValue<System.Threading.Tasks.Task>();
            double elapsed=(DateTime.UtcNow-stopping).TotalSeconds;
            if(elapsed>15 || (elapsed>.65 && (task==null || task.IsCompleted)))Root.Shutdown();
            return;
        }
        if(!active || Current.ProgramState!=ProgramState.Playing || LongEventHandler.ShouldWaitForEvent)return;
        try{
            Find.TickManager.CurTimeSpeed=TimeSpeed.Ultrafast;
            if(!started){
                started=true;map=Find.CurrentMap;start=last=Find.TickManager.TicksGame;
                origin=new IntVec3(map.Center.x-28,0,map.Center.z-26);
                StartCase();
            }
            int now=Find.TickManager.TicksGame;
            if(now-last>300){last=now;Write("tick "+(now-start)+" phase "+phase+" "+h?.Mode+" "+h?.Position);}
            int limit=run.StartsWith("mechanic") || run.StartsWith("crashrecover")?120000:run.StartsWith("crashdebris") && run.Contains("repair")?18000:run.StartsWith("rigfleet") || run.StartsWith("sling") || run.StartsWith("mountstocktrim") || run.StartsWith("mountreserve")?18000:run.StartsWith("raid")?48000:
                run.StartsWith("squad") || run.StartsWith("hardware") || run.StartsWith("scientist")?36000:8000;
            if(now-start>limit)throw new TimeoutException($"Test did not finish in {limit} ticks.");
            if(active)Advance(now-start);
        }catch(Exception ex){End("FAIL  "+ex);}
    }
    bool IsolatedRange=>run.StartsWith("animal") || run.StartsWith("roster") || run.StartsWith("aircover") || run.StartsWith("reach") || run.StartsWith("controls") || run.StartsWith("crash") || run.StartsWith("mount") || run.StartsWith("payload") || run.StartsWith("squad") || run.StartsWith("sling") || run.StartsWith("refits") || run.StartsWith("rigfleet") || run.StartsWith("guard") ||
        run.StartsWith("commission") || run.StartsWith("hardware") || run.StartsWith("mechanic") || run.StartsWith("scientist");
    bool clearedRange;
    void HoldBystanders()
    {
        foreach(var p in map.mapPawns.FreeColonistsSpawned.ToList())
            if(!p.Downed && p is not VehiclePawn)p.jobs.StartJob(JobMaker.MakeJob(RimWorld.JobDefOf.Wait,14000),
                Verse.AI.JobCondition.InterruptForced);
    }
    void Flat(IntVec3 center,int width=20,int length=20)
    {
        // Only a new disposable map is permitted. Make a deterministic landing zone.
        if(!Safe)throw new InvalidOperationException();
        // Moving ancient defenders out of ruins can start an unscripted
        // firefight during a construction or winch test. Keep generated
        // wildlife and hostiles off the range before adding the test actors.
        // Combat maps, saved scenarios and explicit traffic are untouched.
        if(!reloaded && !clearedRange && IsolatedRange && !run.Contains("wild")){
            clearedRange=true;
            // MapPawns.RegisterPawn skips inactive minds. A sleeping defender
            // can still occupy a cell in a ruin. Moving it in the loop below
            // used to wake it beside the fourth aircraft on the firing range.
            var occupants=map.listerThings.AllThings.OfType<Pawn>().Where(p=>p.Spawned && p.Map==map && !p.Dead &&
                p.Faction!=Faction.OfPlayer && p is not VehiclePawn &&
                (p.RaceProps.Animal || p.RaceProps.IsMechanoid || p.HostileTo(Faction.OfPlayer))).ToList();
            foreach(var p in occupants.Where(p=>!p.mindState.Active))
                Write($"TEST RANGE  inactive defender {p.ThingID} at {p.Position}");
            // Use the normal exit so a hive or ancient defender group drops
            // the pawn from its roster before the next simulation tick.
            var wakes=map.listerThings.AllThings.OfType<SignalAction_DormancyWakeUp>()
                .Where(x=>x.lord?.ownedPawns?.Any(occupants.Contains)==true).ToList();
            foreach(var p in occupants)if(p.Spawned)ExitRange(p);
            // An untriggered ancient-room alarm can still point to a departed
            // group. Clean up only alarms orphaned by this fixture.
            foreach(var wake in wakes)if(wake.Spawned && wake.ShouldRemoveNow &&
                (wake.lord==null || wake.lord.ownedPawns.NullOrEmpty() || !map.lordManager.lords.Contains(wake.lord))){
                Write("TEST RANGE  removing the untriggered wake signal for a departed group");
                wake.Destroy();
            }
            Write("TEST RANGE  moved "+occupants.Count+" non-player pawns off the generated map");
        }
        var clearing=CellRect.CenteredOn(center,width,length);
        foreach(var c in clearing){
            if(!c.InBounds(map))throw new InvalidOperationException("Bad test area");
            map.roofGrid.SetRoof(c,null);
            foreach(var t in c.GetThingList(map).ToList())
                if(t is Plant || t is Building)t.DeSpawn();
            foreach(var t in c.GetThingList(map).ToList()){
                if(t is Pawn p && p is not VehiclePawn){
                    if(clearedRange && p.Faction!=Faction.OfPlayer && p.HostileTo(Faction.OfPlayer)){
                        Write($"TEST RANGE  late defender {p.ThingID} at {c}");
                        ExitRange(p);
                        continue;
                    }
                    if(p.IsColonist)Write($"CLEAR PAD  moving a starting colonist from {c}");
                    // A fixed relocation point can be in solid rock on a
                    // generated map, trapping a whole group in one cell.
                    var open=GenRadial.RadialCellsAround(map.Center+new IntVec3(34,0,31),66f,true)
                        .First(cell=>cell.InBounds(map) && !clearing.ExpandedBy(2).Contains(cell) &&
                            !cell.Fogged(map) && cell.Standable(map) && cell.GetFirstPawn(map)==null &&
                            !cell.GetTerrain(map).IsWater && Claims.ClaimedBy(cell)==null);
                    p.DeSpawn();GenSpawn.Spawn(p,open,map);
                }
                if(t.def.category==ThingCategory.Item && t.def.destroyable)t.Destroy(DestroyMode.Vanish);
            }
            // SetTerrain only sets the base layer. Ice, bridge foundations and
            // snow from map generation can otherwise hide the intended surface.
            if(map.terrainGrid.TempTerrainAt(c)!=null)map.terrainGrid.RemoveTempTerrain(c,false,true);
            if(map.terrainGrid.FoundationAt(c)!=null)map.terrainGrid.RemoveFoundation(c,false);
            if(map.snowGrid.GetDepth(c)>0)map.snowGrid.SetDepth(c,0);
            map.terrainGrid.SetTerrain(c,TerrainDefOf.Soil);
            map.fogGrid.Unfog(c);
        }
    }
    void ExitRange(Pawn p)
    {
        // A sleeping lord refuses ordinary exits until the defender wakes.
        // Detach it from its group first, while it still belongs to this map.
        if(p.lord?.LordJob is LordJob_SleepThenAssaultColony)p.lord.RemovePawn(p);
        p.ExitMap(false,Rot4.North);
    }
    Helicopter Make(string name,IntVec3 cell,Rot4? rot=null)
    {
        VehicleDef d=DefDatabase<VehicleDef>.GetNamed("LS_"+name);
        var craft=(Helicopter)VehicleSpawner.GenerateVehicle(d,Faction.OfPlayer);
        craft.CompFueledTravel.Refuel(craft.CompFueledTravel.FuelCapacity);
        GenSpawn.Spawn(craft,cell,map,rot??Rot4.North);
        Write("SPAWN  "+d.defName+" "+cell+"  seats="+craft.handlers.Sum(x=>x.role.Slots)+"  armor="+craft.GetStatValue(StatDefOf.ArmorRating_Sharp)+"  flight="+craft.CompVehicleLauncher.FlightSpeed);
        return craft;
    }
    Pawn Crew(VehiclePawn craft,string role,bool violent=false)
    {
        for(int i=0;i<30;i++){
            var p=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            if(!craft.GetHandler(role).CanOperateRole(p) || (violent && p.WorkTagIsDisabled(WorkTags.Violent))){p.Destroy();continue;}
            if(!craft.TryAddPawn(p,craft.GetHandler(role)))throw new Exception("Unable to seat "+p);
            return p;
        }
        throw new Exception("Unable to generate crew");
    }
    VehiclePositionManager Claims => map.GetDetachedMapComponent<VehiclePositionManager>();
    void StartCase()
    {
        if(run.StartsWith("payloadshared")){SetupSharedCabin();return;}
        if(run.StartsWith("animal")){SetupAnimals();return;}
        if(run.StartsWith("aircover")){SetupAirCover();return;}
        if(run.StartsWith("reach")){SetupReach();return;}
        if(run.StartsWith("controls")){SetupControlCheck();return;}
        if(run.StartsWith("guardtrace")){SetupForensic();return;}
        if(run.StartsWith("mountsplit")){SetupSplitFire();return;}
        if(run.StartsWith("mountpair")){SetupUnmeteredPair();return;}
        if(run.StartsWith("mountreserve")){SetupReserve();return;}
        if(run.StartsWith("roster")){SetupRoster();return;}
        if(run.StartsWith("mountguide")){SetupMountGuide();return;}
        if(run.StartsWith("mountstockoneshell")){CheckOneShell();return;}
        if(run.StartsWith("mountstockdropsave")){CheckDroppedMount();return;}
        if(run.StartsWith("mountstock")){SetupSupply();return;}
        if(run.StartsWith("mountpacks")){CheckChargePacks();return;}
        if(run.StartsWith("mounthazard")){SetupHazard();return;}
        if(run.StartsWith("mountsweep")){SetupSweep();return;}
        if(run.StartsWith("mountrange")){SetupMountRange();return;}
        if(run.StartsWith("mountlist")){InspectMounts();return;}
        if(run.StartsWith("arsenal")){WeaponCatalogue();return;}
        bool handled=false;SetupScenario(ref handled);if(handled)return;
        Flat(origin,56,52);
        h=Make("Lantern",origin);
        Check(h.LiftProblem()!=null,"reject missing pilot");
        Crew(h,"pilot");Write("lift status = "+(h.LiftProblem()??"ready"));
        Check(Claims.ClaimedBy(origin)==h,"ground claim acquired");
        Check(h.Lift(),"local takeoff");
        Check(Claims.ClaimedBy(origin)==null,"pad claim released");
        phase=1;
    }
    void Advance(int elapsed)
    {
        if(run.StartsWith("payloadshared")){RunSharedCabin();return;}
        if(run.StartsWith("animal")){RunAnimals(elapsed);return;}
        if(run.StartsWith("aircover")){RunAirCover();return;}
        if(run.StartsWith("reach")){RunReach();return;}
        if(run.StartsWith("controls")){RunControlCheck();return;}
        if(run.StartsWith("guardtrace")){RunForensic(elapsed);return;}
        if(run.StartsWith("mountsplit")){RunSplitFire();return;}
        if(run.StartsWith("mountpair")){RunUnmeteredPair();return;}
        if(run.StartsWith("mountreserve")){RunReserve();return;}
        if(run.StartsWith("roster")){RunRoster();return;}
        if(run.StartsWith("mountguide")){RunMountGuide();return;}
        if(run.StartsWith("mountstock")){RunSupply(elapsed);return;}
        if(run.StartsWith("mounthazard")){RunHazard();return;}
        if(run.StartsWith("mountsweep")){RunSweep(elapsed);return;}
        if(run.StartsWith("mountrange")){RunMountRange(elapsed);return;}
        if(run.StartsWith("mountswitch")){RunMountSwitch();return;}
        bool handled=false;RunScenario(elapsed,ref handled);if(handled)return;
        if(phase==1 && h.Mode==FlightMode.Hover){
            Check(h.HasEnoughOperators && h.AllPawnsAboard.Count==1,"pilot held in hover");
            Check(h.FlyTo(origin+new IntVec3(16,0,9)),"accept transit");phase=2;
        }
        if(phase==2 && h.Mode==FlightMode.Hover){
            Check(h.Position==origin+new IntVec3(16,0,9),"arrive at order");
            Check(h.Orbit(origin,13),"orbit");
            phase=elapsed+400;
        }
        if(phase>20 && elapsed>=phase){
            Write("orbit radius "+h.Position.DistanceTo(origin));
            Check(Math.Abs(h.Position.DistanceTo(origin)-13)<2,"follow radius");
            Check(h.LandAt(origin,Rot4.East),"accept approach");phase=3;
        }
        if(phase==3 && !h.Airborne){
            Check(h.Position==origin && h.Rotation==Rot4.East,"landed at requested pad and facing");
            Check(Claims.ClaimedBy(origin)==h,"restore pad claim");
            Check(h.CompFueledTravel.Fuel<h.CompFueledTravel.FuelCapacity-.02f,"burn chemfuel");
            h.DisembarkAll();Check(h.AllPawnsAboard.Count==0,"safe exit after landing");
            End("COMPLETE");
        }
    }
    partial void SetupScenario(ref bool handled);
    partial void RunScenario(int elapsed,ref bool handled);
}
