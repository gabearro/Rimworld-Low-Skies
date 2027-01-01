using System;
using System.Linq;
using System.Collections.Generic;
using LowSkies;
using RimWorld;
using Vehicles;
using Verse;
using Verse.AI;

namespace SkyTest;

// Give a construction worker one bill of materials at a time. Exercise VF's
// real reserve, haul, deliver and install jobs at normal construction speed.
public sealed partial class Bench
{
    readonly WorkGiver_BringUpgradeMaterial fetch=new();
    readonly WorkGiver_WorkOnUpgrade fit=new();
    int fetches,lastJob=-200;
    UpgradeNode task;
    int paidJobs;
    bool PaidGun=>run.StartsWith("mechanicgun");
    bool WholeKit=>run.StartsWith("mechanicset");
    void ClearMechanicRange()
    {
        // Opening a ruin or disturbing a hive can spawn more defenders on
        // an initially empty map. The long trial measures uninterrupted work.
        if((!WholeKit && !PaidGun) || !Safe || reloaded || run.Contains("wild"))return;
        var intruders=map.mapPawns.AllPawnsSpawned.Where(p=>p.Faction!=Faction.OfPlayer &&
            p is not VehiclePawn && (p.HostileTo(Faction.OfPlayer) || p.RaceProps.IsMechanoid)).ToList();
        foreach(var p in intruders)if(p.Spawned){
            Write($"RANGE  {p.ThingID} left at {p.Position}");
            p.ExitMap(false,Rot4.North);
        }
    }
    void SetupMechanic()
    {
        Flat(origin,42,42);
        ClearMechanicRange();
        string model=WholeKit || PaidGun?kits.Single(s=>run.Contains(s)):"Lantern";
        FinishTech(projects[Array.IndexOf(kits,model)]);
        if(WholeKit)FinishTech("FieldRefits");
        if(PaidGun){FinishTech("Ordnance");FinishTech("Amphibious");}
        h=Make(model,origin);
        RefitStats(h,false);
        foreach(var p in map.mapPawns.FreeColonistsSpawned.ToList())
            p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait,100000),JobCondition.InterruptForced);
        for(int i=0;i<60;i++){
            worker=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            if(!worker.WorkTagIsDisabled(WorkTags.ManualDumb) && !worker.WorkTypeIsDisabled(WorkTypeDefOf.Construction)
                && !worker.Downed && !worker.InMentalState)break;
            worker.Destroy();worker=null;
        }
        Check(worker!=null,"able mechanic generated");
        worker.skills.GetSkill(SkillDefOf.Construction).Level=16;
        GenSpawn.Spawn(worker,Relative(-5,0),map);
        worker.workSettings.EnableAndInitialize();
        worker.workSettings.SetPriority(WorkTypeDefOf.Construction,1);
        foreach(var c in CellRect.CenteredOn(origin,22,22))map.areaManager.Home[c]=true;
        StartPaidWork();
    }
    void StartPaidWork()
    {
        fetches=0;
        task=PaidGun?GunNode(h,run.Contains("Right")?1:0,stores.Single(s=>run.Contains(s))):h.CompUpgradeTree.Props.def.nodes[paidJobs];
        int spot=0;
        foreach(var input in task.ingredients){
            foreach(var stack in Supplies(input))
                GenSpawn.Spawn(stack,Relative(-7,-5+spot++),map);
        }
        h.CompUpgradeTree.StartUnlock(task);
        Check(h.Refitting && fetch.PotentialWorkThingsGlobal(worker).Contains(h) && !fit.CanBeWorkedOn(h),"material delivery listed, assembly gated");
        Check(h.CompUpgradeTree.upgrade.WorkLeft==task.work && task.work>0,"full work requirement at start "+task.key);
        phase=1;
    }
    void RunMechanic()
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        ClearMechanicRange();
        for(int i=0;i<30;i++){
            if(worker.Dead || worker.Downed || !worker.Spawned || worker.InMentalState){
                Write($"INTERRUPTED  {worker.ThingID} job={worker.CurJobDef} mental={worker.InMentalState} temperature={map.mapTemperature.OutdoorTemp} injuries="+
                    string.Join(",",worker.health.hediffSet.hediffs.Select(t=>t.ToString())));
                throw new InvalidOperationException("builder unavailable during "+task.key);
            }
            var tree=h.CompUpgradeTree;
            if(tree.NodeUnlocked(task)){
                Check(fetches>0 && phase==3 && !h.Refitting && tree.upgradeContainer.Count==0,"worker completed paid upgrade "+task.key);
                Check(task.ingredients.All(cost=>!map.listerThings.ThingsOfDef(cost.thingDef).Any(t=>t.Position.InHorDistOf(origin,12f))),"exact bill consumed");
                paidJobs++;
                if(WholeKit && paidJobs<3){StartPaidWork();continue;}
                if(PaidGun){
                    var gun=(HardpointUpgrade)task.upgrades[0];
                    Check(h.InstalledGun(gun.slot)==gun.weapon && h.Context(gun.slot).Gun.Integrated && !h.inventory.innerContainer.Any(t=>t.def==gun.weapon),"assembled directly on hardpoint");
                }else if(WholeKit){
                    RefitStats(h,true);
                    Check(tree.Props.def.nodes.Take(3).All(tree.NodeUnlocked),"three fully paid upgrades on "+h.def.defName);
                }else Check(h.GetStatValue(VehicleStatDefOf.CargoCapacity)==270f,"installed litter rack capacity");
                End("COMPLETE");return;
            }
            if(tree.StoredCostSatisfied && phase==1){
                Check(fit.CanBeWorkedOn(h) && fit.PotentialWorkThingsGlobal(worker).Contains(h),"assembly available after final delivery");
                phase=2;
            }
            if(phase==2 && tree.upgrade.WorkLeft<task.work){
                Check(worker.CurJobDef==fit.JobDef,"constructor working on airframe");
                phase=3;
            }
            if(worker.CurJobDef!=fit.JobDef && worker.CurJobDef!=fetch.JobDef && clock.TicksGame-lastJob>20){
                lastJob=clock.TicksGame;
                if(worker.needs.food!=null)worker.needs.food.CurLevelPercentage=1;
                if(worker.needs.rest!=null)worker.needs.rest.CurLevelPercentage=1;
                var job=tree.StoredCostSatisfied?fit.JobOnThing(worker,h,true):fetch.JobOnThing(worker,h,true);
                if(job!=null){
                    Check(worker.jobs.TryTakeOrderedJob(job),"start "+job.def.defName);
                    if(job.def==fetch.JobDef)fetches++;
                }
            }
            if(worker.CurJobDef==fetch.JobDef && fetches==0)fetches=1;
            if(clock.TicksGame%1100==0)Write($"SHOP {worker.CurJobDef} {worker.Position} {tree.upgrade?.WorkLeft} {tree.CompInspectStringExtra()}");
            clock.DoSingleTick();
        }
    }
}
