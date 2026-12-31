using System;
using System.Linq;
using System.Collections.Generic;
using LowSkies;
using RimWorld;
using Vehicles;
using Verse;
using Verse.AI;

namespace SkyTest;

// Only labor speed is accelerated. Use the actual work givers, stack sizes,
// skill checks, carrying, bench jobs, ingredient consumption and output.
public sealed partial class Bench
{
    Building_WorkTable mill,fabricator,jobTable;
    WorkGiver_DoBill operatorJobs;
    Bill_Production gunBill;
    int order;
    readonly List<Thing> issued=new();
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
    Building_WorkTable ShopTable(string name,int x)
    {
        var def=ThingDef.Named(name);
        var bench=(Building_WorkTable)ThingMaker.MakeThing(def,def.MadeFromStuff?ThingDefOf.Steel:null);
        bench.SetFactionDirect(Faction.OfPlayer);
        GenSpawn.Spawn(bench,Relative(x,2),map,Rot4.North);
        bench.TryGetComp<CompPowerTrader>().PowerOn=true;
        return bench;
    }
    void SetupMachining()
    {
        Flat(origin,50,42);
        CoverWorkbenches();
        foreach(var p in map.mapPawns.FreeColonistsSpawned.ToList())
            p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait,40000),JobCondition.InterruptForced);
        h=Make("Kestrel",Relative(14,3));
        mill=ShopTable("TableMachining",-5);fabricator=ShopTable("FabricationBench",5);
        Check(new[]{mill,fabricator}.All(table=>table.OccupiedRect().All(c=>c.Roofed(map))),"powered workbenches sheltered");
        for(int i=0;i<60;i++){
            worker=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            if(!worker.WorkTagIsDisabled(WorkTags.ManualDumb) && !worker.WorkTypeIsDisabled(WorkTypeDefOf.Smithing)
                && !worker.Downed && !worker.InMentalState)break;
            worker.Destroy();worker=null;
        }
        Check(worker!=null,"able machinist");
        GenSpawn.Spawn(worker,Relative(0,-2),map);
        worker.workSettings.EnableAndInitialize();
        foreach(var c in CellRect.CenteredOn(origin,36,32))map.areaManager.Home[c]=true;
        DebugSettings.fastCrafting=true;
        phase=1;
    }
    void MachineOrder()
    {
        string part=stores[order];
        var recipe=AircraftRecipe(part);
        var product=recipe.ProducedThingDef;
        jobTable=order<2?mill:fabricator;
        operatorJobs=(WorkGiver_DoBill)DefDatabase<WorkGiverDef>.GetNamed(order<2?"DoBillsMachiningTable":"DoBillsFabricationBench").Worker;
        Check(!recipe.AvailableNow,"unavailable before research "+part);
        FinishTech(new[]{"RotaryFlight","Amphibious","Assault","Ordnance"}[order]);
        Check(recipe.AvailableNow && jobTable.def.AllRecipes.Contains(recipe) && !Tech("Coaxial").IsFinished,"available after research "+part);
        gunBill=new Bill_Production(recipe);
        gunBill.SetStoreMode(BillStoreModeDefOf.DropOnFloor);
        jobTable.BillStack.AddBill(gunBill);
        issued.Clear();
        int slot=0;
        foreach(var cost in product.costList){
            foreach(var stack in Supplies(cost)){
                GenSpawn.Spawn(stack,Relative(slot++-4,-6),map);
                issued.Add(stack);
            }
        }
        int skill=recipe.skillRequirements.Single().minLevel;
        worker.skills.GetSkill(SkillDefOf.Crafting).Level=skill-1;
        Check(operatorJobs.JobOnThing(worker,jobTable,true)==null,"reject below Crafting "+skill);
        worker.skills.GetSkill(SkillDefOf.Crafting).Level=skill;
        phase=2;lastJob=-100;
    }
    void RunMachining()
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        for(int i=0;i<18;i++){
            if(worker.Dead || worker.Downed || !worker.Spawned || worker.InMentalState){
                Write($"INTERRUPTED  {worker.ThingID} job={worker.CurJobDef} mental={worker.InMentalState} weather={map.weatherManager.curWeather} injuries="+
                    string.Join(",",worker.health.hediffSet.hediffs.Select(t=>t.ToString())));
                throw new InvalidOperationException("machinist unavailable while making "+stores[order]);
            }
            mill.TryGetComp<CompPowerTrader>().PowerOn=true;
            fabricator.TryGetComp<CompPowerTrader>().PowerOn=true;
            if(phase==1)MachineOrder();
            if(gunBill.repeatCount<=0){
                var product=gunBill.recipe.ProducedThingDef;
                var outputs=map.listerThings.ThingsOfDef(product).ToList();
                Check(outputs.Count==1 && outputs[0].stackCount==1 && issued.All(t=>t.Destroyed),"consumed bill and produced exactly one "+product.defName);
                jobTable.BillStack.Delete(gunBill);
                if(++order==stores.Length){
                    DebugSettings.fastCrafting=false;
                    End("COMPLETE");return;
                }
                phase=1;continue;
            }
            if(worker.CurJobDef!=JobDefOf.DoBill && clock.TicksGame-lastJob>25){
                lastJob=clock.TicksGame;
                if(worker.needs.food!=null)worker.needs.food.CurLevelPercentage=1;
                if(worker.needs.rest!=null)worker.needs.rest.CurLevelPercentage=1;
                var job=operatorJobs.JobOnThing(worker,jobTable,true);
                if(job!=null)Check(worker.jobs.TryTakeOrderedJob(job),"bench job "+job.def.defName);
            }
            if(clock.TicksGame%1100==0)Write($"MILL {worker.CurJobDef} {worker.Position} {gunBill.Label} {gunBill.repeatCount}");
            clock.DoSingleTick();
        }
    }
}
