using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    static readonly string[] kits={"Lantern","Gannet","Trestle","Shrike","Kestrel"};
    static readonly string[] projects={"RotaryFlight","Amphibious","Turboshaft","Assault","Coaxial","Ordnance","FieldRefits"};
    static readonly string[] stores={"Belt","Hammer","Lance","Salvo"};
    bool Garage=>ModsConfig.IsActive("oskarpotocki.vanillavehiclesexpanded");
    static RecipeDef AircraftRecipe(string name)=>DefDatabase<RecipeDef>.AllDefs.Single(d=>d.ProducedThingDef==ThingDef.Named("LS_"+name) && d.IsSurgery==false);
    static void FinishTech(string name)=>Find.ResearchManager.FinishProject(Tech(name),false,null,false);
    void TechnologyState()
    {
        foreach(string craft in kits.Append("TrestleContainer")){
            var index=craft=="TrestleContainer"?2:Array.IndexOf(kits,craft);
            var b=ThingDef.Named("LS_"+craft+(craft=="TrestleContainer"?"":"_Build"));
            bool correct=Tech(projects[index]).IsFinished;
            Check(b.IsResearchFinished==correct && new Designator_Build(b).Visible==correct && b.researchPrerequisites.Single()==Tech(projects[index]),
                craft+(correct?" build available":" blueprint locked"));
        }
        foreach(string item in stores){
            int index=item switch {"Belt"=>0,"Hammer"=>1,"Lance"=>3,_=>5};
            var recipe=AircraftRecipe(item);
            var choices=DefDatabase<UpgradeTreeDef>.AllDefs.Where(d=>d.defName.StartsWith("LS_")).SelectMany(d=>d.nodes)
                .Where(n=>n.upgrades[0] is HardpointUpgrade rail && rail.weapon==recipe.ProducedThingDef).ToList();
            Check(!recipe.AllRecipeUsers.Any() && choices.Count==new[]{6,5,3,3}[Array.IndexOf(stores,item)] &&
                choices.All(n=>n.researchPrerequisites.Contains(Tech(projects[index]))),item+" has compatible hardpoints and no workbench bill");
        }
    }
    void AuditBill(string label,List<ThingDefCountClass> materials,float work)
    {
        bool containsParts=materials.Any(m=>m.thingDef.defName.StartsWith("VVE_"));
        Check(materials.Count>=2 && materials.Select(m=>m.thingDef).Distinct().Count()==materials.Count &&
            materials.All(m=>m.count>0) && work>=2000 && containsParts==(Garage && !label.Contains("_Mount")),"materials and assembly "+label);
        Write("BILL "+label+" "+work+" "+string.Join(" ",materials.Select(m=>m.thingDef.defName+"="+m.count)));
        foreach(var m in materials)if(m.thingDef.defName.StartsWith("VVE_"))
            Check(DefDatabase<RecipeDef>.AllDefs.Any(d=>d.ProducedThingDef==m.thingDef && d.AvailableNow),"available part "+m.thingDef.defName);
    }
    void LabBuilding(string name,int x,int z)
    {
        var building=ThingDef.Named(name);
        var t=ThingMaker.MakeThing(building,building.MadeFromStuff?ThingDefOf.Steel:null);t.SetFactionDirect(Faction.OfPlayer);
        GenSpawn.Spawn(t,Relative(x,z),map);
        var power=t.TryGetComp<CompPowerTrader>();
        if(power!=null)power.PowerOn=true;
    }
    void SetupCatalog()
    {
        Flat(origin,74,60);
        Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+((12-GenLocalDate.HourOfDay(map)+24)%24)*2500);
        start=last=Find.TickManager.TicksGame;
        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        if(ModsConfig.IsActive("mlie.researchtree")){
            var view=AccessTools.TypeByName("FluffyResearchTree.Tree");
            foreach(var p in projects){
                var entry=AccessTools.Method(view,"ResearchToNode").Invoke(null,new object[]{Tech(p)});
                Check(entry!=null && Traverse.Create(entry).Property("IsVisible").GetValue<bool>(),"Research Tree shows "+p);
            }
        }
        Check(!DebugSettings.godMode && projects.All(p=>!Tech(p).IsFinished),"new colony starts without helicopter projects");
        TechnologyState();
        LabBuilding("HiTechResearchBench",-19,1);
        LabBuilding("MultiAnalyzer",-19,5);
        foreach(var tech in projects.SelectMany(p=>Tech(p).prerequisites).Where(d=>!d.defName.StartsWith("LS_")).Distinct())
            if(!tech.IsFinished)Find.ResearchManager.FinishProject(tech,false,null,false);
        Check(Tech("RotaryFlight").CanStartNow && projects.Skip(1).All(p=>!Tech(p).CanStartNow),"Lantern accessible at high-tech bench, rest gated");
        FinishTech("RotaryFlight");TechnologyState();
        foreach(var project in projects.Skip(1))
            Check(Tech(project).CanStartNow==(project!="Ordnance" && project!="Coaxial"),"branch prerequisites "+project);
        FinishTech("Turboshaft");TechnologyState();
        FinishTech("Assault");TechnologyState();
        Check(Tech("Ordnance").CanStartNow && Tech("Coaxial").CanStartNow,"independent gunship branches");
        Find.MainTabsRoot.SetCurrentTab(MainButtonDefOf.Research,false);
        var win=(MainTabWindow_Research)MainButtonDefOf.Research.TabWindow;
        win.Select(Tech("Ordnance"));
        Check(projects.All(p=>win.VisibleResearchProjects.Contains(Tech(p))),"all seven projects visible");
        phase=1;
    }
    void StockUpgradeWorkshop()
    {
        FinishTech("FieldRefits");
        var tree=h.CompUpgradeTree;
        var nodes=tree.Props.def.nodes;
        Install(h,nodes[0]);
        var stockpile=new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile,map.zoneManager);
        map.zoneManager.RegisterZone(stockpile);
        var selected=nodes[2];
        int next=0;
        foreach(var cost in selected.ingredients)
        foreach(var stack in Supplies(cost)){
            var cell=Relative(-30+next%6,16+next/6);
            next++;
            stockpile.AddCell(cell);
            GenSpawn.Spawn(stack,cell,map);
        }
        map.resourceCounter.UpdateResourceCounts();
        Check(nodes.Skip(1).All(tree.PrerequisitesMet) && selected.ingredients.All(m=>map.resourceCounter.GetCount(m.thingDef)>=m.count),
            "specialist option available with stocked materials");
        ShowActions(h);
        var tab=(ITab_Vehicle_Upgrades)InspectPaneUtility.OpenTab(typeof(ITab_Vehicle_Upgrades));
        Traverse.Create(tab).Property("SelectedNode").SetValue(selected);
    }
    void RunCatalog()
    {
        Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
        frames++;
        if((frames==5 || frames==12) && ModsConfig.IsActive("mlie.researchtree")){
            var tab=DefDatabase<MainButtonDef>.GetNamed("FluffyResearchTree").TabWindow;
            var tree=AccessTools.TypeByName("FluffyResearchTree.Tree");
            var focus=Tech(frames==5?"Assault":"RotaryFlight");
            var item=AccessTools.Method(tree,"ResearchToNode").Invoke(null,new object[]{focus});
            AccessTools.Method(tab.GetType(),"CenterOn").Invoke(tab,new[]{item});
        }
        if(frames==8)Capture("tech");
        if(frames==11)((MainTabWindow_Research)MainButtonDefOf.Research.TabWindow).Select(Tech("RotaryFlight"));
        if(frames==16)Capture("lantern");
        if(frames==21){
            Find.MainTabsRoot.SetCurrentTab(null,false);
            FinishTech("Ordnance");TechnologyState();
            Check(!Tech("Coaxial").IsFinished,"rockets do not require Kestrel");
            FinishTech("Coaxial");FinishTech("Amphibious");TechnologyState();
            Check(!Tech("FieldRefits").IsFinished,"refit project independent");
            for(int i=0;i<kits.Length;i++){
                string name=kits[i];
                var build=ThingDef.Named("LS_"+name+"_Build");
                Check(build.constructionSkillPrerequisite==7+i,"constructor skill "+name);
                AuditBill(name,build.costList,build.GetStatValueAbstract(StatDefOf.WorkToBuild));
                CompareShip("LS_"+name,-10+12*(i%3),i<3?0:-14);
                var craft=compare.OfType<Helicopter>().Single(c=>c.def.defName=="LS_"+name);
                var tree=craft.CompUpgradeTree;
                Check(tree!=null && tree.Props.def.nodes.Count==3+new[]{1,2,2,4,8}[i] && craft.GetInspectTabs().OfType<ITab_Vehicle_Upgrades>().Count()==1,"upgrade tab "+name);
                foreach(var node in tree.Props.def.nodes){
                    Check(node.UpgradeImage!=BaseContent.BadTex && node.researchPrerequisites.Contains(Tech(projects[i])),"icon and project "+node.key);
                    AuditBill(node.key,node.ingredients,node.work);
                }
                Check(tree.PrerequisitesMet(tree.Props.def.nodes[0]) && tree.Props.def.nodes.Skip(1).Take(2).All(n=>!tree.PrerequisitesMet(n)) && tree.Props.def.nodes.Skip(3).All(tree.PrerequisitesMet),"weapons independent of supports "+name);
            }
            h=compare.OfType<Helicopter>().First();
            CameraAt(h.Position+IntVec3.West*4,11);ShowActions(h);
        }
        if(frames==28){
            var tab=(ITab_Vehicle_Upgrades)InspectPaneUtility.OpenTab(typeof(ITab_Vehicle_Upgrades));
            Check(tab!=null,"open live upgrade tab");
        }
        if(frames==33 || frames==41){
            var tab=h.GetInspectTabs().OfType<ITab_Vehicle_Upgrades>().Single();
            Traverse.Create(tab).Property("SelectedNode").SetValue(h.CompUpgradeTree.Props.def.nodes[frames==33?0:2]);
        }
        if(frames==37)Capture("rack");
        if(frames==45)Capture("upgrade");
        if(frames==48)StockUpgradeWorkshop();
        if(frames==55)Capture("ready");
        if(frames==60)End("COMPLETE");
    }
}
