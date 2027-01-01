using System;
using System.IO;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace SkyTest;

// Native research jobs, including the first points at ordinary speed and
// a mid-project reload. Only the outside prerequisites use FinishProject.
public sealed partial class Bench
{
    void CoverWorkbenches()
    {
        // Rain can short out powered equipment on an open test map. A
        // supported workshop roof keeps this test about the actual bills.
        foreach(int x in new[]{-8,0,8})foreach(int z in new[]{-7,-1,6}){
            var support=ThingMaker.MakeThing(ThingDefOf.Wall,ThingDefOf.Steel);
            support.SetFactionDirect(Faction.OfPlayer);
            GenSpawn.Spawn(support,Relative(x,z),map);
        }
        foreach(var c in CellRect.CenteredOn(origin,19,15))
            map.roofGrid.SetRoof(c,RoofDefOf.RoofConstructed);
    }

    Building_ResearchBench scienceDesk;
    Thing analyzer;
    WorkGiver_Researcher scientistJobs;
    string ResearchSave=>Path.Combine(folder,run+"-research.txt");
    static readonly string[] studyOrder={"RotaryFlight","Amphibious","FieldRefits","Turboshaft","Assault","Ordnance","Coaxial"};
    static readonly int[] studyCosts={1800,1400,1600,2800,3000,1600,2800};
    ResearchProjectDef Subject=>Tech(studyOrder[phase]);
    int jobTicks;
    float startingPoints;
    void SupplyLab()
    {
        scienceDesk.GetComp<CompPowerTrader>().PowerOn=true;
        if(analyzer!=null)analyzer.TryGetComp<CompPowerTrader>().PowerOn=true;
    }
    void SetupScientist()
    {
        var clock=Find.TickManager;
        clock.CurTimeSpeed=TimeSpeed.Paused;
        var giver=DefDatabase<WorkGiverDef>.GetNamed("Research");
        scientistJobs=(WorkGiver_Researcher)giver.Worker;
        if(reloaded){
            phase=2;
            scienceDesk=(Building_ResearchBench)map.listerThings.ThingsOfDef(ThingDef.Named("HiTechResearchBench")).Single();
            analyzer=map.listerThings.ThingsOfDef(ThingDef.Named("MultiAnalyzer")).Single();
            var data=File.ReadAllLines(ResearchSave);
            worker=map.mapPawns.FreeColonistsSpawned.Single(p=>p.ThingID==data[0]);
            Check(Find.ResearchManager.GetProject()==Subject && Math.Abs(Subject.ProgressReal-float.Parse(data[1]))<.01f
                && Subject.ProgressReal>0 && !Subject.IsFinished,"same active project and earned points after reloading");
            Check(studyOrder.Take(2).All(x=>Tech(x).IsFinished) && studyOrder.Skip(2).All(x=>!Tech(x).IsFinished),
                "only completed rescue projects are available after reload");
            SupplyLab();
            DebugSettings.fastResearch=true;
            return;
        }
        DebugSettings.fastResearch=false;
        Flat(origin,64,55);
        CoverWorkbenches();
        foreach(var p in map.mapPawns.FreeColonistsSpawned.ToList())
            p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait,40000),JobCondition.InterruptForced);
        Check(!DebugSettings.godMode && studyOrder.All(x=>Tech(x).ProgressReal==0),"a new colony starts with zero helicopter points");
        for(int i=0;i<60;i++){
            worker=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            if(!worker.WorkTypeIsDisabled(giver.workType) && !worker.Downed && !worker.InMentalState &&
                worker.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))break;
            worker.Destroy();worker=null;
        }
        Check(worker!=null,"a capable researcher");
        LabBuilding("SimpleResearchBench",5,0);
        var basic=(Building_ResearchBench)map.listerThings.ThingsOfDef(ThingDef.Named("SimpleResearchBench")).Single();
        foreach(var p in studyOrder.SelectMany(x=>Tech(x).prerequisites).Where(x=>!x.defName.StartsWith("LS_")).Distinct())
            if(!p.IsFinished)Find.ResearchManager.FinishProject(p,false,null,false);
        phase=0;
        Check(!Subject.CanBeResearchedAt(basic,false),"the simple bench cannot start Lantern");
        LabBuilding("HiTechResearchBench",-5,0);
        scienceDesk=(Building_ResearchBench)map.listerThings.ThingsOfDef(ThingDef.Named("HiTechResearchBench")).Single();
        GenSpawn.Spawn(worker,scienceDesk.InteractionCell,map);
        worker.workSettings.EnableAndInitialize();
        worker.workSettings.SetPriority(giver.workType,1);
        worker.skills.GetSkill(SkillDefOf.Intellectual).Level=16;
        startingPoints=worker.records.GetValue(RecordDefOf.ResearchPointsResearched);
        foreach(var c in CellRect.CenteredOn(origin,23,23))map.areaManager.Home[c]=true;
        TechnologyState();
        BeginProject();
    }
    void BeginProject()
    {
        if(phase==2){
            Check(!Subject.CanBeResearchedAt(scienceDesk,false),"refits need an analyzer");
            LabBuilding("MultiAnalyzer",-5,4);
            analyzer=map.listerThings.ThingsOfDef(ThingDef.Named("MultiAnalyzer")).Single();
        }
        SupplyLab();
        var project=Subject;
        Check(project.Cost==studyCosts[phase] && project.ProgressReal==0 && project.CanStartNow &&
            project.CanBeResearchedAt(scienceDesk,false),"ready for a new bench project "+project.defName);
        if(phase<2)Check(analyzer==null,"rescue projects need no analyzer");
        Find.ResearchManager.SetCurrentProject(project);
        if(phase==0){
            scienceDesk.GetComp<CompPowerTrader>().PowerOn=false;
            Check(!scientistJobs.HasJobOnThing(worker,scienceDesk,true),"no job at an unpowered bench");
            SupplyLab();
        }
        jobTicks=0;
    }
    void RunScientist()
    {
        var clock=Find.TickManager;
        clock.CurTimeSpeed=TimeSpeed.Paused;
        for(int i=0;i<20;i++){
            SupplyLab();
            var project=Subject;
            if(worker.CurJobDef!=JobDefOf.Research && scientistJobs.HasJobOnThing(worker,scienceDesk,true)){
                var job=scientistJobs.JobOnThing(worker,scienceDesk,true);
                Check(worker.jobs.TryTakeOrderedJob(job),"started native research job");
            }
            float previous=project.ProgressReal;
            clock.DoSingleTick();
            if(project.ProgressReal>previous)jobTicks++;
            if(phase==0 && !DebugSettings.fastResearch && jobTicks>=12){
                float points=worker.records.GetValue(RecordDefOf.ResearchPointsResearched)-startingPoints;
                Write($"BENCH  job={worker.CurJobDef} bench={worker.CurJob?.targetA.Thing} researcher={points} project={project.ProgressReal} fast={DebugSettings.fastResearch}");
                Check(worker.CurJobDef==JobDefOf.Research && worker.CurJob.targetA.Thing==scienceDesk &&
                    !project.IsFinished && points>0 && Math.Abs(project.ProgressReal-points)<.01f,"first points from an ordinary researcher at normal speed");
                DebugSettings.fastResearch=true;
            }
            if(phase==2 && !reloaded && project.ProgressPercent>.38f){
                Check(!project.IsFinished && worker.CurJobDef==JobDefOf.Research,"research active before save");
                File.WriteAllLines(ResearchSave,new[]{worker.ThingID,project.ProgressReal.ToString("R")});
                Reload();return;
            }
            if(!project.IsFinished)continue;
            Check(jobTicks>1 && project.ProgressReal==project.Cost && Find.ResearchManager.GetProject()!=project,
                "earned "+project.Cost+" RP for "+project.defName);
            Find.WindowStack.Windows.OfType<Dialog_NodeTree>().LastOrDefault()?.Close(false);
            TechnologyState();
            Check(studyOrder.Skip(phase+1).All(x=>Tech(x).ProgressReal==0),"unrelated branches still locked");
            if(++phase==studyOrder.Length){
                Check(studyOrder.All(x=>Tech(x).IsFinished) && studyCosts.Sum()==15000,"all seven projects earned at a bench");
                DebugSettings.fastResearch=false;
                End("COMPLETE");return;
            }
            BeginProject();
        }
    }
}
