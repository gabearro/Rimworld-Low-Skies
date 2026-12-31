using System;
using System.IO;
using System.Linq;
using LowSkies;
using RimWorld;
using Verse;

namespace SkyTest;

// This fixture also compiles against 1.3.0. Write with that DLL first.
// No hand editing of savegame XML or progress values is needed.
public sealed partial class Bench
{
    string OldTechStage=>run.Contains("early")?"early":run.Contains("eligible")?"eligible":
        run.Contains("almost")?"almost":run.Contains("partial")?"partial":run.Contains("basic")?"basic":"all";
    string OldTechName=>"LS-legacy-tech-"+OldTechStage;
    static ResearchProjectDef Tech(string name)=>DefDatabase<ResearchProjectDef>.GetNamed("LS_"+name);
    string OldCrew=>string.Join(",",h.AllPawnsAboard.Select(p=>p.ThingID).OrderBy(x=>x));
    void SetupLegacyResearch()
    {
        if(reloaded){
            h=map.listerThings.AllThings.OfType<Helicopter>().Single();
            Check(h.Airborne && h.CableBusy && h.Operation==LiftJob.Rescue && OldCrew==File.ReadAllText(Path.Combine(folder,OldTechName+".txt")),"old winch and both occupants resumed");
            Check(h.CompUpgradeTree?.upgradeContainer!=null && !h.CompUpgradeTree.Upgrading && !h.CompUpgradeTree.Props.def.nodes.Any(h.CompUpgradeTree.NodeUnlocked),"old aircraft receives empty upgrade tree");
            bool all=OldTechStage=="all";
            if(OldTechStage is "early" or "eligible"){
                bool ready=OldTechStage=="eligible";
                var activeProject=Tech("RotaryFlight");
                Check(!activeProject.IsFinished && activeProject.ProgressReal==900f && Tech("Amphibious").ProgressReal==0,
                    "keep early progress on the first helicopter");
                Check(activeProject.PrerequisitesCompleted==ready &&
                    Find.ResearchManager.IsCurrentProject(activeProject)==ready,"pause only projects missing outside research");
            }else Check(Tech("RotaryFlight").IsFinished && Tech("Amphibious").IsFinished==(OldTechStage!="partial"),"old rescue unlocks preserved");
            Check(Tech("Turboshaft").IsFinished==(all || OldTechStage=="almost") && Tech("Assault").IsFinished==all &&
                Tech("Coaxial").IsFinished==all && Tech("Ordnance").IsFinished==all,"old heavy unlocks preserved");
            Check(!Tech("FieldRefits").IsFinished && !DefDatabase<ResearchProjectDef>.GetNamed("AdvancedFabrication").IsFinished,"no free refits or outside research");
            var site=map.listerThings.AllThings.OfType<Frame>().Single(f=>f.def.entityDefToBuild==ThingDef.Named("LS_Lantern_Build"));
            int amount(ThingDef resource)=>site.resourceContainer.TotalStackCountOfDef(resource);
            int spare(ThingDef resource)=>map.listerThings.ThingsOfDef(resource).Where(t=>t.Position.InHorDistOf(site.Position,8f)).Sum(t=>t.stackCount);
            Check(site.workDone==10000f && !site.IsCompleted() && amount(ThingDefOf.Steel)==360,"old frame retains work and steel");
            foreach(var (id,prior) in new[]{("ComponentIndustrial",22),("Plasteel",40),("ComponentSpacer",3)}){
                var res=ThingDef.Named(id);
                int required=site.TotalMaterialCost().Single(c=>c.thingDef==res).count;
                Check(amount(res)==Math.Min(required,prior) && spare(res)==Math.Max(0,prior-required),"return exact excess "+id);
            }
            if(OldTechStage=="partial")Check(Tech("Amphibious").ProgressReal==500f,"carry 500 research points into Gannet");
            if(OldTechStage=="almost")Check(Tech("Assault").ProgressReal==650f,"carry 650 research points into Shrike");
            if(run.Contains("gate")){
                var fabrication=DefDatabase<ResearchProjectDef>.GetNamed("Fabrication");
                var gas=DefDatabase<ResearchProjectDef>.GetNamed("GasOperation");
                var branches=new[]{"Turboshaft","FieldRefits","Assault"}.Select(Tech).ToArray();
                if(!gas.IsFinished)Find.ResearchManager.FinishProject(gas,false,null,false);
                Check(!fabrication.IsFinished && Tech("RotaryFlight").IsFinished,"old rescue project came before Fabrication");
                foreach(var project in branches)
                    Write($"GATE {project.defName} ready={project.PrerequisitesCompleted} visible={project.prerequisites.Contains(fabrication)} implicit={project.hiddenPrerequisites?.Contains(fabrication)}");
                Check(branches.All(p=>!p.PrerequisitesCompleted && !p.IsFinished),"all three advanced branches still require Fabrication");
                Find.ResearchManager.FinishProject(fabrication,false,null,false);
                Check(branches.All(p=>p.PrerequisitesCompleted && !p.IsFinished),"Fabrication makes the branches eligible without awarding them");
            }
            phase=4;return;
        }
        if(run.StartsWith("techread")){
            active=false;Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
            LongEventHandler.ExecuteWhenFinished(()=>GameDataSaveLoader.LoadGame(OldTechName));return;
        }
        Check(Tech("RotaryFlight").Cost==2600 && Tech("Turboshaft").Cost==4300,"using old projects");
        var rm=Find.ResearchManager;
        if(OldTechStage is "partial" or "early" or "eligible"){
            foreach(var r in Tech("RotaryFlight").prerequisites)rm.FinishProject(r,false,null,false);
            if(OldTechStage=="eligible")
                rm.FinishProject(DefDatabase<ResearchProjectDef>.GetNamed("BiofuelRefining"),false,null,false);
            rm.SetCurrentProject(Tech("RotaryFlight"));rm.AddProgress(Tech("RotaryFlight"),OldTechStage=="partial"?2300:900);
            Check(rm.IsCurrentProject(Tech("RotaryFlight")),"active research saved");
        }else{
            rm.FinishProject(Tech("RotaryFlight"),false,null,false);
            if(OldTechStage=="almost"){
                foreach(var r in Tech("Turboshaft").prerequisites)if(!r.IsFinished)rm.FinishProject(r,false,null,false);
                rm.SetCurrentProject(Tech("Turboshaft"));rm.AddProgress(Tech("Turboshaft"),3450);
            }else if(OldTechStage=="all")rm.FinishProject(Tech("Turboshaft"),false,null,false);
        }
        Flat(origin,40,40);
        var oldBuild=ThingDef.Named("LS_Lantern_Build");
        var frame=(Frame)ThingMaker.MakeThing(oldBuild.frameDef);
        frame.SetFactionDirect(Faction.OfPlayer);
        GenSpawn.Spawn(frame,Relative(-13,-12),map);
        foreach(var input in oldBuild.costList){
            for(int i=input.count;i>0;i-=input.thingDef.stackLimit){
                var item=ThingMaker.MakeThing(input.thingDef);
                item.stackCount=Math.Min(input.thingDef.stackLimit,i);
                frame.resourceContainer.TryAdd(item);
            }
        }
        frame.workDone=10000;
        Check(frame.IsCompleted(),"part-built old Lantern with all ingredients delivered");
        h=Make("Lantern",origin);
        Crew(h,"pilot");
        patient=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
        GenSpawn.Spawn(patient,origin+new IntVec3(4,0,3),map);
        HealthUtility.TryAnesthetize(patient);
        Check(h.Lift(),"old rescue launch");
        phase=1;
    }
    void RunLegacyResearch()
    {
        if(phase==1 && h.HoverReady){
            Check(h.Hoist(patient),"old hoist");phase=2;
        }
        if(phase==2 && !patient.Spawned && h.CableBusy){
            Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
            File.WriteAllText(Path.Combine(folder,OldTechName+".txt"),OldCrew);
            GameDataSaveLoader.SaveGame(OldTechName);
            Write("SAVED  "+OldTechName);End("COMPLETE");return;
        }
        if(phase==4 && !h.CableBusy){
            Check(h.HoverReady && OldCrew==File.ReadAllText(Path.Combine(folder,OldTechName+".txt")),"old pilot completes recovery aboard the same aircraft");
            End("COMPLETE");
        }
    }
}
