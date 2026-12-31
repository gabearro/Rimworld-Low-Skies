using System;
using System.Linq;
using RimWorld;
using Vehicles;
using Verse;

namespace LowSkies;

// Pre-1.4 saves recorded two progress totals. Their def names now identify
// Lantern and Trestle. Only convert once, including on an existing colony
// that adds this mod for the first time.
public sealed class FleetResearch : GameComponent
{
    private bool individualProjects;
    public FleetResearch(Game game) {}
    public override void StartedNewGame()=>individualProjects=true;
    public override void ExposeData()
    {
        Scribe_Values.Look(ref individualProjects,"lsIndividualProjects");
    }

    private static ResearchProjectDef Project(string suffix)=>
        DefDatabase<ResearchProjectDef>.GetNamed("LS_"+suffix);

    private static void Credit(ResearchProjectDef project,float total)
    {
        var manager=Find.ResearchManager;
        // An older colony can be actively researching a project whose new
        // requirements it does not meet. Finishing that job would recursively
        // award all the missing technologies. Pause it without losing points.
        if(manager.IsCurrentProject(project) && !project.PrerequisitesCompleted)
            manager.StopProject(project);
        if(total<=0f)return;
        // Never recursively grant unrelated technologies (e.g. VVE aviation)
        // because a previous version had different prerequisite projects.
        if(total>=project.Cost && project.PrerequisitesCompleted)
            manager.FinishProject(project,false,null,false);
        else if(total>project.ProgressReal || project.ProgressReal>project.Cost)
            manager.AddProgress(project,Math.Max(0f,total-project.ProgressReal));
        if(project.IsFinished && manager.IsCurrentProject(project))manager.StopProject(project);
    }

    // VF consumes the entire frame container at completion. An old frame
    // can contain more plasteel or components than the new recipe needs.
    // Keep work and all usable inputs in place and return only the excess.
    private static void ReconcileFrames()
    {
        foreach(var map in Find.Maps)
        foreach(var frame in map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingFrame).OfType<Frame>().ToList()){
            if(frame.Faction!=Faction.OfPlayer ||
               frame.def.entityDefToBuild is not VehicleBuildDef build ||
               build.thingToSpawn?.thingClass!=typeof(Helicopter))continue;
            var cost=frame.TotalMaterialCost();
            var held=frame.resourceContainer;
            foreach(var stack in held.ToList()){
                int needed=cost.Where(c=>c.thingDef==stack.def).Sum(c=>c.count);
                int surplus=held.TotalStackCountOfDef(stack.def)-needed;
                if(surplus>0 && !held.TryDrop(stack,frame.Position,map,ThingPlaceMode.Near,Math.Min(surplus,stack.stackCount),out _))
                    Log.Warning($"[Low Skies] No space to return surplus {stack.def.LabelCap} beside {frame.ThingID}.");
            }
        }
    }
    public override void LoadedGame()
    {
        if(individualProjects)return;
        var light=Project("RotaryFlight");
        var heavy=Project("Turboshaft");
        float rescue=light.ProgressReal,advanced=heavy.ProgressReal;
        Credit(light,rescue);
        Credit(heavy,advanced);
        if(rescue>=2600f)Credit(Project("Amphibious"),Project("Amphibious").Cost);
        else Credit(Project("Amphibious"),rescue-light.Cost);
        if(advanced>=4300f){
            foreach(var name in new[]{"Assault","Ordnance","Coaxial"})
                Credit(Project(name),Project(name).Cost);
        }else Credit(Project("Assault"),advanced-heavy.Cost);
        ReconcileFrames();
        individualProjects=true;
    }
}
