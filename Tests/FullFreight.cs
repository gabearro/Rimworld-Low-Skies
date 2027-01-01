using System;
using System.Linq;
using LowSkies;
using RimWorld;
using Verse;
using Vehicles;

namespace SkyTest;

public sealed partial class Bench
{
    // One Rasp (12 kg), the 100 kg container and 2,000 kg of packed steel.
    // The remaining room for ordinary cargo is 38 kg or 438 kg.
    bool FullFreight=>run.Contains("maxload");
    bool Braced=>run.Contains("braced");
    int CabinKg=>Braced?438:38;
    static int SteelFor(int mass)=>(int)Math.Round(mass/ThingDefOf.Steel.BaseMass);
    int PackedSteel=>FullFreight?SteelFor(2000):63;
    void PrepareHeavyLift()
    {
        var pilotSeat=h.GetHandler("pilot");
        var pilot=pilotSeat.thingOwner.InnerListForReading.Single();
        FinishTech("Turboshaft");
        FinishTech("Amphibious");
        if(Braced)Install(h,h.CompUpgradeTree.Props.def.nodes.Single(n=>n.key=="LS_Trestle_Rails"));
        InstallGun(h,0,"Hammer");
        Check(pilot.Spawned && !h.AllPawnsAboard.Contains(pilot),"VF sends crew outside for the refit");
        Check(h.TryAddPawn(pilot,pilotSeat) && pilotSeat.thingOwner.Contains(pilot),"same pilot reboards after installation");
        Check(box.Hold.MassCapacity==2000 && box.Hold.MassUsage==2000 && box.LoadedMass==2100 &&
            !box.Hold.OverMassCapacity,"2,000 kg of goods plus the empty 100 kg container");
        Check(h.GetStatValue(VehicleStatDefOf.CargoCapacity)==CabinKg+2100,"Rasp subtracts 12 kg from the correct airframe limit");
    }
    void CheckHookLimits()
    {
        var extra=ThingMaker.MakeThing(ThingDefOf.Steel);
        Check(box.Hold.innerContainer.TryAdd(extra,false) && box.Hold.OverMassCapacity && !h.LiftPod(box) && box.Spawned && !h.CableBusy,
            "one extra unit inside the pod refused even with empty aircraft cargo");
        string Reason()=>HarmonyLib.Traverse.Create(h).Method("HookProblem",box).GetValue<string>();
        Check(Reason()?.Contains("pod holds")==true,"reports the pod's own packing limit");
        extra.Destroy();
        Check(box.LoadedMass==2100 && h.CanHook(box),"unload one unit to restore the sealed load");
        foreach(var piece in Supplies(new ThingDefCountClass(ThingDefOf.Steel,SteelFor(CabinKg))))
            if(!h.inventory.innerContainer.TryAdd(piece,false))throw new InvalidOperationException("cabin packing failed");
        var over=Add(h,ThingDefOf.Steel);
        Check(!h.LiftPod(box) && box.Spawned && h.Pod==null && !h.CableBusy,"one extra unit aboard the helicopter blocks the hook");
        Check(Reason()?.Contains("including its frame")==true,"reports the complete hook weight");
        over.Destroy();
        Check(h.CanHook(box) && MassUtility.InventoryMass(h)==CabinKg,"exactly full aircraft can take the pod");
    }
    void CheckHeavyLift()
    {
        Check(h.Pod==box && box.LoadedMass==2100 && h.InstalledGun(0)==ThingDef.Named("LS_Hammer") &&
            MassUtility.InventoryMass(h)==h.GetStatValue(VehicleStatDefOf.CargoCapacity) &&
            h.inventory.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==SteelFor(CabinKg),
            "aircraft payload and installed Rasp at exact takeoff limit");
    }
}
