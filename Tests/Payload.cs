using System;
using System.Linq;
using LowSkies;
using RimWorld;
using Verse;
using Vehicles;

namespace SkyTest;

public sealed partial class Bench
{
    // Query the live VF stat worker after all mod patches and settings.
    // The sample vehicles are actual game pawns on the disposable range.
    void SetupPayload()
    {
        if(run.StartsWith("payloadcrewold")){CheckOldManifest();return;}
        Flat(origin,66,56);
        string[] models={"VVE_Mosquito","VVE_Louie","VVE_Cherokee","LS_Lantern",
            "LS_Gannet","LS_Trestle","LS_Shrike","LS_Kestrel"};
        var cargo=new[]{100,780,4600,225,600,150,450,200};
        var extra=new[]{0,0,0,45,120,100,90,40};
        foreach(var d in DefDatabase<VehicleDef>.AllDefsListForReading.Where(d=>d.type==VehicleType.Air).OrderBy(d=>d.defName))
            Write($"AIR  {d.defName} {d.label} {d.modContentPack?.Name} cargo={d.GetStatValueAbstract(VehicleStatDefOf.CargoCapacity)}");
        FinishTech("Coaxial");FinishTech("Turboshaft");FinishTech("Amphibious");FinishTech("FieldRefits");
        int stock=0;
        foreach(string model in models){
            var d=DefDatabase<VehicleDef>.GetNamedSilentFail(model);
            if(d==null)continue;
            var craft=VehicleSpawner.GenerateVehicle(d,Faction.OfPlayer);
            GenSpawn.Spawn(craft,Relative(-21+14*(stock%4),12-16*(stock/4)),map,Rot4.East);
            float cap=craft.GetStatValue(VehicleStatDefOf.CargoCapacity);
            var stat=VehicleStatDefOf.CargoCapacity;
            float empty=MassUtility.InventoryMass(craft);
            float fuel=craft.CompFueledTravel.FuelCapacity;
            craft.CompFueledTravel.Refuel(fuel);
            float weight=MassUtility.InventoryMass(craft);
            string roles=string.Join(",",craft.handlers.Select(x=>x.role.key+"="+x.role.Slots));
            var nodes=craft.CompUpgradeTree?.Props.def.nodes;
            float kit=nodes?.SelectMany(n=>n.upgrades).OfType<StatUpgrade>()
                .Where(x=>x.vehicleStats!=null).SelectMany(x=>x.vehicleStats)
                .Where(x=>x.def==stat && x.value>0).Sum(x=>x.value)??0f;
            var engine=craft.CompVehicleLauncher;
            float cost=engine.FuelNeededToLaunchAtDist(100f);
            Write($"FUEL  {model} | {fuel:0.#} | {engine.FlightSpeed:0.##} | {craft.CompFueledTravel.FuelEfficiency:0.##} | {engine.FuelConsumptionWorldMultiplier:0.###} | {cost:0.###} | {100f*fuel/cost:0.##}");
            Check(cost>0 && Math.Abs(engine.FuelNeededToLaunchAtDist(50f)*2f-cost)<.001f,"VF launch estimate for "+model);
            Write($"PAYLOAD  {model} | {d.size} | {craft.GetStatValue(VehicleStatDefOf.Mass)} | {cap} | {kit} | {roles} | {craft.CompVehicleLauncher.FlightSpeed} | {fuel} | {empty} | {weight}");
            Check(Math.Abs(cap-d.GetStatValueAbstract(stat))<.01f && cap>0,"spawned cargo limit agrees with VF "+model);
            int index=Array.IndexOf(models,model);
            int seats=new[]{4,6,2,5,13,4,10,3}[index];
            if(craft is Helicopter || run.Contains("compare"))
                Check(craft.TotalSeats==seats && craft.SeatsAvailable==seats,"VF seats including crew "+model+" = "+seats);
            if(craft is Helicopter || run.Contains("compare"))
                Check(Math.Abs(cargo[index]-cap)<.01f && Math.Abs(extra[index]-kit)<.01f,"reference capacity and own upgrade "+model);
            var steel=ThingDefOf.Steel;
            int units=(int)Math.Floor((cap-weight)/steel.BaseMass);
            foreach(var stack in Supplies(new ThingDefCountClass(steel,units)))
                if(!craft.inventory.innerContainer.TryAdd(stack))throw new InvalidOperationException("could not load "+model);
            float full=MassUtility.InventoryMass(craft);
            Check(full<=cap+.001f && full+steel.BaseMass>cap-.001f,"real stacks fit through last unit "+model);
            craft.inventory.innerContainer.ClearAndDestroyContents();
            if(craft is Helicopter helicopter){
                Install(helicopter,nodes.Single(n=>n.key==model+"_Rails"));
                float raised=craft.GetStatValue(stat);
                Check(kit>0 && Math.Abs(raised-cap-kit)<.01f,"rack upgrade adds declared cargo "+model);
            }
            stock++;
        }
        Check(stock>=5 && (!run.Contains("compare") || stock==8),"fleet manifest complete");
        End("COMPLETE");
    }
}
