using System;
using System.Linq;
using LowSkies;
using RimWorld;
using Verse;
using Verse.AI;

namespace SkyTest;

// Use the actual frame job without god mode. Supply real stack sizes, withhold
// one unit, test the skill boundary, then accelerate only the remaining labor.
public sealed partial class Bench
{
    readonly WorkGiver_ConstructFinishFrames finishFrame=new();
    Frame commission;
    int aircraftIndex;
    string BuildProduct=>aircraftIndex<kits.Length?"LS_"+kits[aircraftIndex]:"LS_TrestleContainer";
    IntVec3 BuildPad=>Relative(-13+13*(aircraftIndex%3),8-16*(aircraftIndex/3));
    void SetupCommission()
    {
        Flat(origin,64,59);
        foreach(var p in map.mapPawns.FreeColonistsSpawned.ToList())
            p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait,40000),JobCondition.InterruptForced);
        foreach(var p in projects)FinishTech(p);
        for(int i=0;i<60;i++){
            worker=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            if(!worker.WorkTypeIsDisabled(WorkTypeDefOf.Construction) && !worker.Downed && !worker.InMentalState &&
                worker.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))break;
            worker.Destroy();worker=null;
        }
        Check(!DebugSettings.godMode && worker!=null,"ordinary constructor available");
        GenSpawn.Spawn(worker,origin,map);
        worker.workSettings.EnableAndInitialize();
        worker.workSettings.SetPriority(WorkTypeDefOf.Construction,1);
        foreach(var c in CellRect.CenteredOn(origin,23,23))map.areaManager.Home[c]=true;
        aircraftIndex=0;phase=1;
    }
    void RequestConstruction()
    {
        string product=BuildProduct;
        var def=ThingDef.Named(product+(aircraftIndex==kits.Length?"":"_Build"));
        var skill=worker.skills.GetSkill(SkillDefOf.Construction);
        int required=aircraftIndex==kits.Length?6:7+aircraftIndex;
        commission=(Frame)ThingMaker.MakeThing(def.frameDef);
        commission.SetFactionDirect(Faction.OfPlayer);
        GenSpawn.Spawn(commission,BuildPad,map,Rot4.East);
        skill.Level=required;
        Write($"FRAME {product} cost groups {def.costList.Count} work {commission.WorkToBuild} construction {commission.def.constructionSkillPrerequisite}");
        Check(commission.def.constructionSkillPrerequisite==required && commission.WorkToBuild==def.GetStatValueAbstract(StatDefOf.WorkToBuild),"actual skill and work "+product);
        var all=def.costList.SelectMany(Supplies).ToList();
        var final=all.Last();
        if(final.stackCount>1){final=final.SplitOff(1);all.Add(final);}
        foreach(var item in all.Take(all.Count-1))Check(commission.resourceContainer.TryAdd(item),"deliver "+item.Label);
        Check(!commission.IsCompleted() && finishFrame.JobOnThing(worker,commission,true)==null,"cannot finish one unit short "+product);
        Check(commission.resourceContainer.TryAdd(final) && commission.IsCompleted(),"last ingredient completes the bill "+product);
        skill.Level=required-1;
        Check(finishFrame.JobOnThing(worker,commission,true)==null,"construction skill too low "+product);
        skill.Level=required;
        var job=finishFrame.JobOnThing(worker,commission,true);
        Check(job?.def==JobDefOf.FinishFrame && worker.jobs.TryTakeOrderedJob(job),"start frame at skill "+required+" "+product);
        phase=2;
    }
    void RunCommission()
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        for(int tick=0;tick<10;tick++){
            if(phase==1)RequestConstruction();
            clock.DoSingleTick();
            if(phase==2 && commission.workDone>0f){
                Check(worker.CurJobDef==JobDefOf.FinishFrame && commission.WorkLeft>0,"constructor started real work "+BuildProduct);
                commission.workDone=commission.WorkToBuild-1f;
                phase=3;
            }
            if(phase!=3 || !commission.Destroyed)continue;
            string expected=BuildProduct;
            var made=map.listerThings.ThingsOfDef(ThingDef.Named(expected)).Single(t=>t.Position==BuildPad);
            Check(made.Spawned && made.Faction==Faction.OfPlayer && commission.resourceContainer.Count==0,"one completed product and no remaining inputs "+expected);
            if(made is Helicopter craft){
                Check(!craft.Airborne && !craft.Refitting && !craft.CompUpgradeTree.Props.def.nodes.Any(craft.CompUpgradeTree.NodeUnlocked),
                    "no free upgrades "+expected);
                Check(craft.CompFueledTravel.Fuel==0f,"refueling required "+expected);
            }
            foreach(var prompt in Find.WindowStack.Windows.Where(t=>t.GetType().Name=="Dialog_GiveVehicleName").ToArray())prompt.Close(false);
            if(++aircraftIndex>kits.Length){
                Check(map.listerThings.AllThings.OfType<Helicopter>().Count()==5 && map.listerThings.AllThings.OfType<FreightPod>().Count()==1,"five aircraft and one pod");
                End("COMPLETE");return;
            }
            phase=1;
        }
    }
}
