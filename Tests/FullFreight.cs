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
    // Both holds can be full at the same time. The Rasp uses only onboard space.
    bool FullFreight=>run.Contains("maxload");
    bool Braced=>run.Contains("braced");
    int CabinKg=>Braced?238:138;
    int ExpectedCabin=>run.Contains("former") && !Braced?38:CabinKg;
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
        Check(h.GetStatValue(VehicleStatDefOf.CargoCapacity)==CabinKg,"Rasp subtracts 12 kg from the correct airframe limit");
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
        Check(Reason()?.Contains("onboard storage")==true,"overweight warning identifies the aircraft hold");
        over.Destroy();
        Check(h.CanHook(box) && MassUtility.InventoryMass(h)==CabinKg,"exactly full aircraft can take the pod");
        Check(Magazine(h,0).Left==0,"packing steel does not auto-load the Rasp");
        if(!CE){
            var shot=h.Context(0);
            Check(Ballistics.Current.Reload(shot,Magazine(h,0)) && Magazine(h,0).Left==50 &&
                h.inventory.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==SteelFor(CabinKg)-25 &&
                MassUtility.InventoryMass(h)==CabinKg && h.CanHook(box),"loaded Rasp still occupies 25 steel worth of onboard space");
            var surplus=Add(h,ThingDefOf.Steel);
            Check(!h.CanHook(box),"a loaded magazine cannot create spare freight capacity");
            surplus.Destroy();
            Check(shot.Gun.Magazine.Unload(shot) && Magazine(h,0).Left==0 && MassUtility.InventoryMass(h)==CabinKg &&
                h.inventory.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==SteelFor(CabinKg),
                "return the same 25 steel to the cabin without touching the pod");
        }
    }
    // Replay a save from 1.7.0. Capacity changed without moving or deleting
    // goods. A formerly legal extra 200 kg stays aboard until explicitly unloaded.
    void CheckFormerFlight()
    {
        int prior=Braced?438:38;
        Check(h.Pod==box && box.Hold.MassUsage==2000 && h.SuspendedMass==2100 &&
            h.GetStatValue(VehicleStatDefOf.CargoCapacity)==CabinKg && MassUtility.InventoryMass(h)==prior &&
            h.inventory.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==SteelFor(prior),
            $"old flight retains {prior} kg onboard and 2000 kg in the separate pod");
        if(!Braced){
            CheckHeavyLift();
            FreightFlight(h);FreightFlight(rescue);phase=6;return;
        }
        Check(h.HoverReady && h.LastEmergency==FlightFault.None &&
            !h.CompVehicleLauncher.CanLaunchWithCargoCapacity(out var why) && why.Contains("onboard storage"),
            "overweight old save stays airborne and explains why it cannot leave the map");
        Check(h.LandAt(origin,Rot4.North),"pilot orders a normal landing with the whole legacy load");
        phase=101;
    }
    void FinishFormerFlight()
    {
        if(phase==101 && !h.Airborne){
            Check(h.LiftProblem()?.Contains("onboard storage")==true && !h.Lift() &&
                !h.CompVehicleLauncher.CanLaunchWithCargoCapacity(out var reason) && reason.Contains("onboard storage") &&
                h.Pod==box && MassUtility.InventoryMass(h)==438,"both launch controls explain the overweight hold after landing");
            var bin=h.inventory.innerContainer;
            int units=SteelFor(438-CabinKg);
            int Outside()=>map.listerThings.ThingsOfDef(ThingDefOf.Steel).Sum(t=>t.stackCount);
            int before=Outside();
            foreach(var item in bin.Where(t=>t.def==ThingDefOf.Steel).ToList()){
                int n=Math.Min(item.stackCount,units);
                if(!bin.TryDrop(item,origin+new IntVec3(8,0,-8),map,ThingPlaceMode.Near,n,out _))
                    throw new InvalidOperationException("Could not unload old hold.");
                units-=n;
                if(units==0)break;
            }
            Check(units==0 && Outside()-before==SteelFor(200) && h.Pod==box && box.Hold.MassUsage==2000,
                "every surplus unit recovered on the ground without unpacking freight");
            CheckHeavyLift();
            Check(h.Lift(),"flight restored after the excess is removed");
            phase=102;
        }
        if(phase==102 && h.HoverReady){
            FreightFlight(h);FreightFlight(rescue);phase=6;
        }
    }
    void CheckHeavyLift()
    {
        Check(h.Pod==box && box.LoadedMass==2100 && h.InstalledGun(0)==ThingDef.Named("LS_Hammer") &&
            h.GetStatValue(VehicleStatDefOf.CargoCapacity)==CabinKg && MassUtility.InventoryMass(h)==ExpectedCabin &&
            h.inventory.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==SteelFor(ExpectedCabin),
            "onboard cargo and Rasp remain in their original hold");
        Check(Magazine(h,0).Left==0,"freight remains cargo until a gunner reloads");
        Check(box.CargoManifest().Split('\n').Length==3 && box.CargoManifest().Contains(PackedSteel.ToString("N0")),
            "pod manifest combines all steel stacks into a single accurate total");
        Check(h.SuspendedMass==2100 && h.Pod.Hold.MassUsage==2000 &&
            h.Pod.Hold.MassCapacity==2000 && MassUtility.InventoryMass(h)==ExpectedCabin,
            $"independent loads: onboard {ExpectedCabin} kg plus 12 kg gun, pod 2000 kg plus 100 kg frame");
    }
}
