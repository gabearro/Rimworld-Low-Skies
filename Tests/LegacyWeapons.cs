using System;
using System.IO;
using System.Linq;
using LowSkies;
using RimWorld;
using UnityEngine;
using Verse;

namespace SkyTest;

// This test can also be compiled against the old Low Skies API. Start the
// writer with the old package, then start the reader with the current one.
// Both are guarded by the same isolated quicktest check as the other cases.
public sealed partial class Bench
{
    string GunFixture=>"LS-old-armament-"+(run.Contains("CE")?"ce":"standard");
    string GunFiles=>Path.Combine(folder,GunFixture+".txt");
    string LegacyWeapons()=>string.Join(" ",new[]{h.ThingID,h.GunAt(0).Weapon?.ThingID,h.GunAt(1).Weapon?.ThingID,
        string.Join("/",h.AllPawnsAboard.Select(p=>p.ThingID).OrderBy(n=>n)),
        string.Join("/",h.inventory.innerContainer.Select(t=>t.ThingID).OrderBy(n=>n))});
    void SetupLegacyWeapons()
    {
        if(reloaded){
            h=map.listerThings.AllThings.OfType<Helicopter>().Single();
            Check(h.HoverReady && LegacyWeapons()==File.ReadAllText(GunFiles),"pre-upgrade crew, cargo, loose cannon and rocket pod retained");
            Check(h.Context(0).Gun!=null && h.Context(1).Gun.Rocket,"legacy guns remain active");
            var benches=map.listerThings.AllThings.OfType<Building_WorkTable>().Where(t=>t.def==ThingDef.Named("TableMachining") ||
                t.def==ThingDef.Named("FabricationBench")).ToList();
            var bills=benches.SelectMany(b=>b.BillStack.Bills).ToList();
            Check(bills.Count==4 && bills.All(b=>b.recipe!=null && b.suspended),"old production orders load with their individual settings");
            foreach(string k in stores){
                var bill=bills.Single(b=>b.recipe.ProducedThingDef==ThingDef.Named("LS_"+k));
                Check(bill.recipe==AircraftRecipe(k) && !benches.Any(b=>b.def.AllRecipes.Contains(bill.recipe)),
                    "old "+k+" bill resolves without offering a new bench recipe");
            }
            Check(h.LandAt(origin,Rot4.East),"land an old aircraft after updating");
            phase=2;return;
        }
        if(!run.Contains("write")){
            if(!File.Exists(GunFiles))throw new InvalidOperationException("Run the 1.4 writer in this test profile first.");
            active=false;
            LongEventHandler.ExecuteWhenFinished(()=>GameDataSaveLoader.LoadGame(GunFixture));
            return;
        }
        Check(typeof(Helicopter).GetMethod("InstalledGun")==null,"writer is using the pre-upgrade assembly");
        Flat(origin,64,52);
        FinishTech("Coaxial");FinishTech("Ordnance");FinishTech("Amphibious");
        h=Make("Kestrel",origin,Rot4.East);
        Crew(h,"pilot");Crew(h,"gunner",true);
        foreach(var name in new[]{"TableMachining","FabricationBench"}){
            var def=ThingDef.Named(name);
            var bench=(Building_WorkTable)ThingMaker.MakeThing(def,def.MadeFromStuff?ThingDefOf.Steel:null);
            bench.SetFactionDirect(Faction.OfPlayer);
            GenSpawn.Spawn(bench,Relative(name=="TableMachining"?-14:14,3),map);
            foreach(string profile in stores){
                var recipe=AircraftRecipe(profile);
                if(!def.AllRecipes.Contains(recipe))continue;
                bench.BillStack.AddBill(new Bill_Production(recipe){suspended=true});
            }
            Check(bench.BillStack.Bills.Count==2,name+" has its old two bills");
        }
        Check(h.Fit(0,Add(h,ThingDef.Named("LS_Lance"))) && h.Fit(1,Add(h,ThingDef.Named("LS_Salvo"))),"fit two old guns");
        Add(h,ThingDef.Named("LS_Belt"));Add(h,ThingDef.Named("LS_Hammer"));
        Check(h.Lift(),"fly the original aircraft");
        phase=1;
    }
    void RunLegacyWeapons()
    {
        if(phase==1 && h.HoverReady){
            Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
            File.WriteAllText(GunFiles,LegacyWeapons());
            GameDataSaveLoader.SaveGame(GunFixture);
            End("COMPLETE");return;
        }
        if(phase==2 && !h.Airborne){
            var before=h.inventory.innerContainer.Select(t=>t.ThingID).OrderBy(x=>x).ToArray();
            var pod=h.GunAt(1).Weapon;
            Check(h.Fit(1,null),"release original pod for another wing");
            foreach(string k in stores)
                Check(h.Fit(0,h.inventory.innerContainer.Single(t=>t.def==ThingDef.Named("LS_"+k))),
                    "can fit legacy weapon "+k+" on the old hull");
            Check(h.Fit(0,null) && h.Fit(1,pod) && h.Fit(0,h.inventory.innerContainer.Single(t=>t.def==ThingDef.Named("LS_Lance"))),
                "legacy weapons can be moved between hardpoints");
            var node=h.CompUpgradeTree.Props.def.nodes.Single(n=>n.key=="LS_Kestrel_Mount1_Belt");
            Install(h,node);
            Check(h.GunAt(0).Weapon==null && h.Context(0).Gun!=null && h.GunAt(1).Weapon==pod &&
                before.SequenceEqual(h.inventory.innerContainer.Select(t=>t.ThingID).OrderBy(x=>x)),
                "new installation coexists with the original pod and preserves all old items");
            End("COMPLETE");
        }
    }
}
