using System;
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
    static UpgradeNode GunNode(Helicopter craft,int slot,string name)=>
        craft.CompUpgradeTree.Props.def.nodes.Single(n=>n.upgrades[0] is HardpointUpgrade u && u.slot==slot && u.weapon.defName=="LS_"+name);
    static string HardwareID(Helicopter craft,int slot)=>craft.InstalledGun(slot)?.defName??craft.GunAt(slot).Weapon?.ThingID;
    static float HardwareWeight(Helicopter craft)=>Enumerable.Range(0,craft.MountCount).Sum(i=>craft.InstalledGun(i)?.BaseMass??0f);
    void InstallGun(Helicopter craft,int slot,string name)
    {
        var node=GunNode(craft,slot,name);
        var tree=craft.CompUpgradeTree;
        Install(craft,node);
        var spec=craft.Context(slot).Gun;
        Check(spec is {Integrated:true,Weapon:null} && spec.WeaponDef==ThingDef.Named("LS_"+name) &&
            spec.WeaponDef==craft.InstalledGun(slot) && craft.GunAt(slot).Weapon==null,"VF drives the hardpoint "+node.key);
        Check(tree.Props.def.nodes.Count(n=>n.upgrades[0] is HardpointUpgrade a && a.slot==slot && tree.NodeUnlocked(n))==1,
            "only one active node on mount "+slot);
        Check(Magazine(craft,slot).Projectile!=null,"combat backend recognized "+name);
    }

    void SetupHardware()
    {
        Flat(origin,65,56);
        if(run.Contains("view")){
            DaylightTeam();
            FinishTech("Coaxial");FinishTech("Ordnance");FinishTech("Amphibious");FinishTech("FieldRefits");
            h=Make("Kestrel",origin,Rot4.East);
            Paint(h,"Tiger",new Color(.44f,.56f,.62f),new Color(.18f,.24f,.27f),new Color(.71f,.79f,.76f));
            InstallGun(h,0,"Lance");
            Check(!h.Refitting && h.InstalledGun(1)==null,"right wing free after left wing installation");
            var pistol=Add(h,ThingDef.Named("Gun_Autopistol"));
            Check(h.Fit(1,pistol) && h.Context(1).Gun.Weapon==pistol && h.Context(0).Gun.Integrated,
                "colony gun and paid upgrade share the same helicopter");
            CameraAt(origin+IntVec3.West*8+IntVec3.North,10.5f);
            ShowActions(h);
            phase=1;return;
        }
        foreach(var name in stores){
            var recipe=AircraftRecipe(name);
            Check(recipe.defName=="Make_LS_"+name && !recipe.AllRecipeUsers.Any() &&
                !ThingDef.Named("TableMachining").AllRecipes.Contains(recipe) &&
                !ThingDef.Named("FabricationBench").AllRecipes.Contains(recipe),"previous bill resolves without production menu "+name);
        }
        var k=Make("Kestrel",origin,Rot4.East);
        var locked=GunNode(k,1,"Salvo");
        k.CompUpgradeTree.StartUnlock(locked);
        Check(!k.Refitting,"research gates an early order");
        FinishTech("Coaxial");
        k.CompUpgradeTree.StartUnlock(locked);
        Check(!k.Refitting,"Kestrel alone does not unlock rockets");
        FinishTech("Ordnance");
        FinishTech("Turboshaft");
        FinishTech("Amphibious");
        Check(!Tech("FieldRefits").IsFinished,"weapon installs do not require tank tech");
        for(int i=0;i<kits.Length;i++){
            var craft=i==4?k:Make(kits[i],Relative(i*13-24,-19),Rot4.East);
            var tree=craft.CompUpgradeTree;
            float initial=craft.GetStatValue(VehicleStatDefOf.CargoCapacity);
            var choices=tree.Props.def.nodes.Skip(3).ToList();
            Check(choices.Count==new[]{1,2,2,4,8}[i],"compatible options "+kits[i]);
            var ordinary=Add(craft,ThingDef.Named("Gun_Autopistol"));
            var old=Add(craft,ThingDef.Named("LS_Belt"));
            Check(craft.Fit(0,ordinary) && craft.Fit(0,old),"colony gun and old loose weapon mount "+kits[i]);
            foreach(var node in choices){
                var upgrade=(HardpointUpgrade)node.upgrades[0];
                int slot=upgrade.slot;
                var before=HardwareID(craft,slot);
                var other=craft.MountCount==2?HardwareID(craft,1-slot):null;
                int count=craft.inventory.innerContainer.Count;
                tree.StartUnlock(node);
                Check(craft.Refitting && !craft.Fit(slot,ordinary) && before==HardwareID(craft,slot),"no free gear or swap before completion");
                tree.ClearUpgrade();
                Check(before==HardwareID(craft,slot),"cancel preserves current hardpoint");
                InstallGun(craft,slot,upgrade.weapon.defName.Substring(3));
                Check(craft.inventory.innerContainer.Count==count && craft.inventory.innerContainer.Contains(ordinary) &&
                    craft.inventory.innerContainer.Contains(old),"cargo ownership unchanged");
                Check(!craft.Fit(slot,null) && !craft.Fit(slot,ordinary),"fit menu cannot overwrite a paid rail");
                Check(craft.MountCount==1 || HardwareID(craft,1-slot)==other,"independent wings");
                Check(Math.Abs(craft.GetStatValue(VehicleStatDefOf.CargoCapacity)+HardwareWeight(craft)-initial)<.01f,"payload deducted exactly once");
            }
            foreach(var node in choices.Where(tree.NodeUnlocked).ToList()){
                var upgrade=(HardpointUpgrade)node.upgrades[0];
                tree.RemoveUnlock(node);
                Check(tree.upgrade?.Removal==true,"removal job accepted");
                tree.FinishUnlock(node);
                tree.ClearUpgrade();
                Check(craft.InstalledGun(upgrade.slot)==null && craft.Context(upgrade.slot).Gun==null,"no phantom gun after removal");
            }
            Check(Math.Abs(craft.GetStatValue(VehicleStatDefOf.CargoCapacity)-initial)<.01f &&
                !choices.Any(tree.NodeUnlocked) && craft.Fit(0,ordinary) && craft.Fit(0,null),"payload and free slot restored");
        }
        h=k;
        var load=Add(h,ThingDefOf.Steel,Mathf.FloorToInt(184f/ThingDefOf.Steel.BaseMass));
        var rocket=GunNode(h,1,"Salvo");
        h.CompUpgradeTree.StartUnlock(rocket);
        Check(!h.Refitting,"payload checked before work");
        load.Destroy();
        InstallGun(h,0,"Belt");
        BeginInstallation(h,rocket);
        load=Add(h,ThingDefOf.Steel,Mathf.FloorToInt(178f/ThingDefOf.Steel.BaseMass));
        h.CompUpgradeTree.FinishUnlock(rocket);
        Check(!h.CompUpgradeTree.NodeUnlocked(rocket) && h.CompUpgradeTree.StoredCostSatisfied,"late overload preserves paid materials");
        h.CompUpgradeTree.ClearUpgrade();
        load.Destroy();
        InstallGun(h,1,"Salvo");
        InstallGun(h,0,"Lance");
        Check(h.InstalledGun(1)==ThingDef.Named("LS_Salvo") && !h.Context(0).Gun.Rocket && h.Context(1).Gun.Rocket,"cannon and pod pair");
        Supply(h,0,12);Supply(h,1,1);
        CameraAt(origin+IntVec3.West*6,10.5f);
        ShowActions(h);
        phase=1;
    }
    void RunHardware()
    {
        Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
        frames++;
        if(frames==5)InspectPaneUtility.OpenTab(typeof(ITab_Vehicle_Upgrades));
        if(frames==15)Capture("weapons");
        if(frames==20){
            var tab=h.GetInspectTabs().OfType<ITab_Vehicle_Upgrades>().Single();
            Traverse.Create(tab).Property("SelectedNode").SetValue(GunNode(h,1,"Salvo"));
        }
        if(frames==26)Capture("rocket");
        if(run.Contains("view")){
            if(frames==32)Button(h,"Fit weapons");
            if(frames==42)Capture("mixed");
            if(frames==50)End("COMPLETE");
        }else if(frames==32)End("COMPLETE");
    }
}
