using System;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using Verse;
using Vehicles;

namespace SkyTest;

public sealed partial class Bench
{
    Window NewSupply(Helicopter craft)=> (Window)Activator.CreateInstance(
        typeof(Helicopter).Assembly.GetType("LowSkies.AmmoSupplyWindow",true),new object[]{craft});
    void ApplyGoals(Helicopter craft,ThingDef a,int one,ThingDef b=null,int two=0,bool home=true)
    {
        Window draft=NewSupply(craft);
        SetSupply(draft,a,one);SetSupply(draft,b,two);
        Traverse.Create(craft).Method("RememberSupply",SupplyDraft(draft).GetValue(),home).GetValue();
        Check(craft.AmmoTarget(a)==one && (b==null || craft.AmmoTarget(b)==two) && craft.TopUpAtHome==home,
            "saved quantities and home policy on "+craft.ThingID);
    }
    void CheckSupplyConflict(Helicopter other,int available)
    {
        // Use VF's normal mixed cargo designation. Its chosen stack must not
        // remain eligible for a second loader, even if it is the closest one.
        var claimed=PutRounds(firstType,2,-13);
        var steel=PutRounds(ThingDefOf.Steel,7,-14);
        ApplyGoals(other,firstType,4,home:false);
        new[]{claimed,steel}.TransferToVehicle(other);
        var dlg=NewSupply(other);
        var draft=SupplyDraft(dlg);
        float mass=claimed.GetStatValue(StatDefOf.Mass)*claimed.stackCount+steel.GetStatValue(StatDefOf.Mass)*steel.stackCount;
        float current=Math.Max(MassUtility.InventoryMass(other),MassUtility.GearAndInventoryMass(other));
        Check(SupplyRow(dlg,firstType).Field("Pending").GetValue<int>()==2 &&
            Math.Abs(draft.Field("PendingMass").GetValue<float>()-mass)<.001f &&
            Math.Abs(draft.Field("Used").GetValue<float>()-current-mass)<.001f,
            "both incoming steel and ammunition hold cargo space while only ammunition offsets the target");
        Check(other.RequestAmmo()==0 && other.cargoToLoad.Sum(t=>t.CountToTransfer)==9,
            "a reserve request cannot overwrite VF's existing mixed manifest");
        ApplyGoals(h,firstType,SpareCount(firstType)+available+2,home:false);
        Check(h.RequestAmmo()==available && !h.cargoToLoad.SelectMany(t=>t.things).Contains(claimed),
            "a dedicated stack cannot be stolen by another aircraft's hauler");
        CancelLoading();
        Check(other.cargoToLoad.Sum(t=>t.CountToTransfer)==9 && other.cargoToLoad.SelectMany(t=>t.things).Contains(claimed),
            "cancelling the second order leaves the first aircraft's manifest alone");
        var first=h;h=other;CancelLoading();h=first;
        Check(h.RequestAmmo()==available+2 && h.cargoToLoad.SelectMany(t=>t.things).Contains(claimed),
            "cancelling the original designation releases the stack immediately");
        CancelLoading();
        claimed.Destroy();steel.Destroy();
    }
    // Work on an automatic request first. VF may later append a player's
    // cargo to this very list, including while a saved request is pending.
    bool MixedSupply=>run.StartsWith("mountstockmixedshift");
    int ReducedTarget=>GoalA-NeedA+10;
    Thing manualSteel;
    void CheckMixedManifest(int first,int second,string stage)
    {
        var entries=h.cargoToLoad;
        Check(ToLoad(firstType)==first && ToLoad(secondType)==second &&
            ToLoad(ThingDefOf.Steel)==7 && entries.Sum(t=>t.CountToTransfer)==first+second+7 &&
            entries.All(t=>t.HasAnyThing && t.CountToTransfer>0) && OriginalStores,
            $"mixed manifest {stage} has {first}/{second} incoming rounds and seven steel, no cargo moved");
        Check(manualSteel.Spawned && manualSteel.stackCount==7 &&
            entries.Single(t=>t.ThingDef==ThingDefOf.Steel).things.Single()==manualSteel &&
            map.GetComponent<VehicleReservationManager>().VehicleListed(h,ReservationType.LoadVehicle) &&
            manualSteel.GetVehiclesToBeTransferredTo().Single()==h,
            "VF still lists the original manual stack "+stage);
    }
    void StartMixedSupply()
    {
        manualSteel=PutRounds(ThingDefOf.Steel,7,9);
        ApplyGoals(h,firstType,GoalA,secondType,GoalB);
        // Wait for the parked supply tick, without RequestAmmo or a forced job.
        phase=111;checkpoint=Find.TickManager.TicksGame;
    }
    void RestoreMixedSupply()
    {
        manualSteel=map.listerThings.ThingsOfDef(ThingDefOf.Steel).Single(t=>t.Position==Relative(-8,9));
        Check(h.TopUpAtHome && h.AmmoTarget(firstType)==ReducedTarget && h.AmmoTarget(secondType)==GoalB,
            "adjusted reserve targets survive loading");
        CheckMixedManifest(10,NeedB,"after reload");
        ApplyGoals(h,firstType,0,secondType,GoalB);
        CheckMixedManifest(0,NeedB,"after clearing the first target in the supply dialog");
        // Keep all rounds physically present. Forbid every possible source
        // for the other type, then let the periodic parked check discover it.
        foreach(var stack in h.cargoToLoad.Where(t=>t.ThingDef==secondType).SelectMany(t=>t.things).ToList())
            stack.SetForbidden(true,false);
        phase=112;checkpoint=Find.TickManager.TicksGame;
    }
    void RunMixedSupply()
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        for(int tick=0;tick<8;tick++){
            if(phase==111 && h.cargoToLoad.Count>0){
                Check(ToLoad(firstType)==60 && ToLoad(secondType)==NeedB,"automatic top-up started with both deficits");
                var order=h.cargoToLoad;
                new[]{manualSteel}.TransferToVehicle(h);
                Check(order==h.cargoToLoad,"VF appended manual cargo to the active manifest");
                CheckMixedManifest(60,NeedB,"before editing");
                Traverse.Create(h).Method("SetReserve",0,firstType,ReducedTarget).GetValue();
                Check(h.AmmoTarget(firstType)==ReducedTarget,"mount slider reduced the spare target to 50");
                CheckMixedManifest(10,NeedB,"after trimming 60 incoming rounds to 10");
                Find.Selector.ClearSelection();
                Reload();return;
            }
            if(phase==112 && ToLoad(secondType)==0){
                Check(h.AmmoTarget(secondType)==GoalB,"source invalidation preserves the target");
                CheckMixedManifest(0,0,"after forbidding the second source");
                Check(h.RequestAmmo()==0 && h.cargoToLoad.Count==1,"the pending steel order blocks duplicate requests");
                phase=113;AssignArmorer();
            }
            if(phase==113){
                ObserveHauls();
                if(h.cargoToLoad.Count==0){
                    Check(haulJobIDs.Count>0 && Loose(ThingDefOf.Steel)==7 && InHangar(ThingDefOf.Steel)==0 &&
                        OriginalStores && InHangar(firstType)==StockA+6 && InHangar(secondType)==StockB,
                        "an unforced VF shift delivered just the selected steel, with every round accounted for");
                    End("COMPLETE");return;
                }
            }else if(clock.TicksGame-checkpoint>1000)
                throw new InvalidOperationException($"mixed manifest stalled in phase {phase}, incoming {ToLoad(firstType)}/{ToLoad(secondType)}");
            clock.DoSingleTick();
        }
    }

    void SupplyLimits()
    {
        var preview=NewSupply(h);
        int stockA=SupplyRow(preview,firstType).Field("Available").GetValue<int>();
        Check(stockA==StockA,"unavailable and forbidden stacks excluded");
        int onboard=BoardCount(firstType);
        ApplyGoals(h,firstType,SpareCount(firstType)+stockA+50);
        Check(h.RequestAmmo()==stockA && ToLoad(firstType)==stockA,"request only real available stock during a shortage");
        Check(h.cargoToLoad.SelectMany(t=>t.things).All(t=>t.Spawned && !t.IsForbidden(Faction.OfPlayer)),
            "no forbidden item included in VF manifest");
        CancelLoading();
        var cap=VehicleStatDefOf.CargoCapacity;
        float used=Math.Max(MassUtility.InventoryMass(h),MassUtility.GearAndInventoryMass(h));
        float stockMass=SupplyRow(preview,firstType).Field("Mass").GetValue<float>();
        float delta=used+stockMass*2.35f-h.GetStatValue(cap);
        h.statHandler.AddStatOffset(cap,delta);h.statHandler.MarkAllDirty();
        Check(h.RequestAmmo()==2 && used+2*stockMass<=h.GetStatValue(cap),"orders stop at the remaining payload");
        CancelLoading();
        h.statHandler.SubtractStatOffset(cap,delta);h.statHandler.MarkAllDirty();
        // A stat offset against a 200 kg base cannot represent every float
        // near an empty hold. Step the draft's real load limit by one ULP.
        var edge=NewSupply(h);
        var draft=SupplyDraft(edge);
        float exact=used+stockMass*2;
        draft.Field("Capacity").SetValue(MathF.BitDecrement(exact));
        draft.Method("Recalculate").GetValue();
        Check(SupplyRow(edge,firstType).Field("Request").GetValue<int>()==1,
            "one float below a two-round limit never overloads the aircraft");
        if(!Ammo){
            draft.Field("Capacity").SetValue(exact);
            draft.Method("Recalculate").GetValue();
            Check(SupplyRow(edge,firstType).Field("Request").GetValue<int>()==2,
                "two exactly fitting shells are both requested");
        }
        ApplyGoals(h,firstType,0,secondType,0);
        Check(h.RequestAmmo()==0 && BoardCount(firstType)==onboard,"zero target keeps current cargo and magazine");
        var other=Make("Kestrel",Relative(14,0));
        if(RifleLoads){
            Check(other.Fit(0,Add(other,ThingDef.Named("Gun_AssaultRifle"))),"second Kestrel takes the same ammunition");
            CheckRifleDefault(other);
        }else InstallGun(other,0,"Salvo");
        ZeroSupplyPolicy(other);
        CheckSupplyConflict(other,stockA);
        // Share remaining quantities before any worker has reserved the stack.
        ApplyGoals(h,firstType,GoalA);
        Check(h.RequestAmmo()==NeedA && other.AmmoTarget(firstType)==4,
            "independent aircraft keep their own reserve levels");
        ApplyGoals(other,firstType,stockA,home:false);
        int n=other.RequestAmmo();
        Check(n>0 && n+ToLoad(firstType)==stockA && h.RequestAmmo()==0,"two aircraft cannot promise the same last rounds");
        var one=h;h=other;CancelLoading();h=one;
        CancelLoading();
        if(RifleLoads){
            var guns=new[]{h.GunAt(0).Weapon,h.GunAt(1).Weapon};
            Check(h.Fit(0,null) && h.Fit(1,null) && h.RequestAmmo()==0,"unmounted calibers are never ordered");
            Check(h.Fit(0,guns[0]) && h.Fit(1,guns[1]) && h.AmmoTarget(firstType)==GoalA,
                "refitting restores the shared quantity");
        }
        ApplyGoals(h,firstType,GoalA,home:false);
        Check(h.Lift(),"begin flight with automatic top-up disabled");
        phase=61;
    }
    void RunSupplyLimits()
    {
        var clock=Find.TickManager;
        clock.CurTimeSpeed=TimeSpeed.Paused;
        for(int i=0;i<8;i++){
            clock.DoSingleTick();
            if(phase==61 && h.HoverReady){
                Check(h.LandAt(origin,Rot4.North),"ordinary touchdown requested with automatic top-up off");
                phase=62;
            }else if(phase==62 && !h.Airborne){
                Check(h.LastEmergency==FlightFault.None && h.cargoToLoad.Count==0 && h.AmmoTarget(firstType)==GoalA,
                    "opting out keeps targets without sending anyone");
                Check(h.Lift(),"second trip for emergency descent");
                phase=63;
            }else if(phase==63 && h.HoverReady){
                ApplyGoals(h,firstType,GoalA);
                Check(h.RequestAmmo()==0 && h.cargoToLoad.Count==0,"changing a goal in flight cannot teleport stock");
                h.CompFueledTravel.ConsumeFuel(h.CompFueledTravel.Fuel);
                phase=64;
            }else if(phase==64 && !h.Airborne){
                Check(h.LastEmergency==FlightFault.Fuel && h.TopUpAtHome && h.cargoToLoad.Count==0,
                    "emergency landing never dispatches a loader");
                h.CompFueledTravel.Refuel(30);
                Check(h.RequestAmmo()==NeedA,"manual loading is still available after recovery");
                CancelLoading();
                End("COMPLETE");return;
            }
        }
    }

    // Load real steel as ballast. Have VF fill the remaining fraction of
    // the hold from multiple stacks, then actually launch the aircraft.
    int totalFirst,totalSecond,endFirst,endSecond;
    float limitMass,smallestRound;
    void StartTightLoad()
    {
        float weight(ThingDef t)=>SupplyRow(NewSupply(h),t).Field("Mass").GetValue<float>();
        float a=weight(firstType),b=RifleLoads?weight(secondType):a;
        smallestRound=b;
        limitMass=h.GetStatValue(VehicleStatDefOf.CargoCapacity);
        var steel=ThingDefOf.Steel;
        int steelCount=(int)((limitMass*.4f-MassUtility.InventoryMass(h))/steel.BaseMass);
        for(int i=steelCount;i>0;i-=steel.stackLimit)Add(h,steel,Math.Min(i,steel.stackLimit));
        float free=limitMass-Math.Max(MassUtility.InventoryMass(h),MassUtility.GearAndInventoryMass(h));
        Check(steelCount>0 && free>0 && a>0 && b>0,"real ballast leaves space for ammunition");
        int first=(int)(free*(RifleLoads?.64:1.15)/a)+1;
        int second=RifleLoads?(int)(free*.55/b)+1:0;
        PutRounds(firstType,first,-3);
        if(RifleLoads)PutRounds(secondType,second,3);
        totalFirst=InHangar(firstType)+BoardCount(firstType);
        totalSecond=InHangar(secondType)+BoardCount(secondType);
        ApplyGoals(h,firstType,SpareCount(firstType)+first,secondType,SpareCount(secondType)+second);
        Write($"PAYLOAD free {free:R} mass {a:R}/{b:R} limits {firstType.stackLimit}/{secondType?.stackLimit} ballast {steelCount}");
        Check(h.Lift(),"depart with ballast before filling the hold");
        phase=101;
    }
    void RunTightLoad()
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        for(int i=0;i<8;i++){
            if(phase==101 && h.HoverReady){
                Check(h.LandAt(origin,Rot4.North),"land for automatic loading into a partially filled hold");
                phase=102;
            }else if(phase==102 && !h.Airborne){
                endFirst=BoardCount(firstType)+ToLoad(firstType);
                endSecond=BoardCount(secondType)+ToLoad(secondType);
                Check(ToLoad(firstType)>0 && (RifleLoads?ToLoad(secondType)>0 && endFirst-InitialMagA==h.AmmoTarget(firstType) &&
                    endSecond-InitialMagB<h.AmmoTarget(secondType):endFirst-InitialMagA<h.AmmoTarget(firstType)),
                    "payload clips the reserve request while existing magazines stay in place");
                Write($"PAYLOAD loading {ToLoad(firstType)}/{ToLoad(secondType)}");
                phase=103;
            }else if(phase==103){
                if(h.cargoToLoad.Count>0){
                    if(i==0)AssignArmorer();
                    ObserveHauls();
                }else{
                    float mass=Math.Max(MassUtility.InventoryMass(h),MassUtility.GearAndInventoryMass(h));
                    Write($"PAYLOAD completed {mass:R}/{limitMass:R} kg, {haulJobIDs.Count} hauling jobs");
                    Check(haulJobIDs.Count>0 && BoardCount(firstType)==endFirst && BoardCount(secondType)==endSecond &&
                        InHangar(firstType)+endFirst==totalFirst && InHangar(secondType)+endSecond==totalSecond,
                        "partial delivery reconciles every round across aircraft and store");
                    Check(mass<=limitMass && limitMass-mass<smallestRound+.002f && h.RequestAmmo()==0,
                        "delivered load fills the hold without exceeding the exact VF limit");
                    Check(h.Lift(),"VF accepts takeoff with a full load");
                    phase=104;
                }
            }else if(phase==104 && h.HoverReady){
                Check(h.LastEmergency==FlightFault.None,"reached controlled hover after filling the hold");
                End("COMPLETE");return;
            }
            clock.DoSingleTick();
        }
    }

    // Both helicopters touch down in the same game tick and require exactly
    // the total in one shared stockpile. Keep the two real orders on reload.
    Helicopter leadSupply,wingSupply;
    void StartSupplyPair()
    {
        leadSupply=h;
        var wing=wingSupply=Make("Kestrel",Relative(14,0));
        if(RifleLoads)Check(wing.Fit(0,Add(wing,ThingDef.Named("Gun_AssaultRifle"))),"fit second arriving aircraft");
        else InstallGun(wing,0,"Salvo");
        Crew(wing,"pilot");Crew(wing,"gunner",true);
        map.areaManager.Home[wing.Position]=true;
        ZeroSupplyPolicy(wing);
        Check(wing.ChooseAmmo(0,firstType),"wing aircraft uses the same ammunition");
        Add(wing,firstType,InitialMagA);
        Check(Ballistics.Current.Reload(wing.Context(0),Magazine(wing,0)) &&
            Magazine(wing,0).Left==InitialMagA && wing.inventory.innerContainer.TotalStackCountOfDef(firstType)==0,
            "a loaded wing gun still needs its whole cargo reserve");
        ApplyGoals(h,firstType,GoalA);
        ApplyGoals(wing,firstType,NeedA);
        Check(h.Lift() && wing.Lift(),"both aircraft depart before the automatic top-up");
        phase=90;
    }
    void PairOrders()
    {
        foreach(var craft in new[]{leadSupply,wingSupply}){
            Check(craft.TopUpAtHome && craft.AmmoTarget(firstType)==(craft==leadSupply?GoalA:NeedA) &&
                craft.cargoToLoad.Sum(t=>t.CountToTransfer)==NeedA &&
                craft.cargoToLoad.All(t=>t.ThingDef==firstType) && craft.RequestAmmo()==0 && !craft.Lift(),
                "one exact top-up order for "+craft.ThingID);
        }
    }
    void RestoreSupplyPair()
    {
        var pair=map.listerThings.AllThings.OfType<Helicopter>().OrderBy(c=>c.Position.x).ToList();
        Check(pair.Count==2,"both landed aircraft persist");
        h=leadSupply=pair[0];wingSupply=pair[1];origin=h.Position;
        firstType=h.GunAt(0).Cartridge;
        armorer=map.mapPawns.FreeColonistsSpawned.First(p=>p is not VehiclePawn && p.Drafted && p.Position.InHorDistOf(origin,16));
        PairOrders();
        phase=92;
    }
    void RunSupplyPair()
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        if(phase==90 && h.HoverReady && wingSupply.HoverReady){
            Check(h.LandAt(origin,Rot4.North) && wingSupply.LandAt(Relative(14,0),Rot4.North),
                "land together on separate pads");
            phase=91;
        }
        for(int i=0;i<8;i++){
            if(phase==92){
                if(leadSupply.cargoToLoad.Count==0 && wingSupply.cargoToLoad.Count==0){
                    h=leadSupply;
                    Check(SpareCount(firstType)==GoalA && BoardCount(firstType)==GoalA+InitialMagA &&
                        wingSupply.inventory.innerContainer.TotalStackCountOfDef(firstType)==NeedA &&
                        Magazine(wingSupply,0).Left==InitialMagA,
                        "both reserves are correct after reload and both magazines remain intact");
                    Check(InHangar(firstType)==(RifleLoads?6:0) && leadSupply.RequestAmmo()==0 && wingSupply.RequestAmmo()==0 &&
                        leadSupply.LiftProblem()==null && wingSupply.LiftProblem()==null,
                        "only forbidden stock remains, no duplicate deliveries and both helicopters free to fly");
                    End("COMPLETE");return;
                }
                h=leadSupply.cargoToLoad.Count>0?leadSupply:wingSupply;
                if(i==0)AssignArmorer();
                ObserveHauls();
            }
            clock.DoSingleTick();
            if(phase==91 && !leadSupply.Airborne && !wingSupply.Airborne){
                PairOrders();
                Find.Selector.ClearSelection();
                Reload();return;
            }
        }
    }

    // Only the rocket is short on departure. An airborne raid fires the
    // left rifle. The two independent shortfalls must wait for touchdown.
    void SetRaidSupply()
    {
        var rocket=Magazine(h,1).Cartridge;
        var rifle=Ammo?Magazine(h,0).Cartridge:null;
        Check(rocket!=null && Loose(rocket)==0 && InMagazine(1,rocket)==1 && (!Ammo || rifle!=null && Account(rifle)==50),
            "start the raid with one rocket in the pod and no loose rockets");
        PutRounds(rocket,3,7);
        if(Ammo)PutRounds(rifle,50,5);
        ApplyGoals(h,rocket,3,rifle,50);
        Check(h.RequestAmmo()==3 && ToLoad(rocket)==3,"the spare target excludes the rocket in the pod");
        CancelLoading();
        Check(h.TopUpAtHome && h.cargoToLoad.Count==0 && h.LiftProblem()==null,
            "VF cancellation pauses automatic resupply until the next landing");
    }
    void CheckAwaySupply()
    {
        Check(!h.Map.IsPlayerHome && h.TopUpAtHome && h.AmmoTarget(Magazine(h,1).Cartridge)==3 &&
            h.cargoToLoad.Count==0 && h.RequestAmmo()==0,"keep targets through the raid without a loading job");
    }
    void CheckRaidSupply()
    {
        var rocket=Magazine(h,1).Cartridge;
        var rifle=Ammo?Magazine(h,0).Cartridge:null;
        int shots=Ammo?h.GunAt(0).Shots:0;
        int draw=Ammo?50-Loose(rifle):0;
        Write($"RAID RESTOCK mounted shots={shots} draw={draw} rifle={ToLoad(rifle)} rocket={ToLoad(rocket)}");
        Check(!Ammo || Account(rifle)+shots==50 && draw==shots+InMagazine(0,rifle) && h.AmmoTarget(rifle)==50,
            "mounted rifle shots and remaining magazine account for the rounds taken from cargo");
        // The saved 1.8.2 raid has one loose rocket and no magazine.
        // The new fixture has that same rocket in the pod. No round should
        // change location on load and only loose rounds count as spares.
        int originalLoose=run.Contains("replay")?1:0;
        int needed=3-originalLoose;
        Check(h.TopUpAtHome && h.Map.IsPlayerHome && !h.Airborne && ToLoad(rocket)==needed &&
            Loose(rocket)==originalLoose && InMagazine(1,rocket)==1-originalLoose &&
            ToLoad(rifle)==draw && h.cargoToLoad.Sum(t=>t.CountToTransfer)==needed+draw,
            "returning from the raid orders the missing rockets and only the loose rifle deficit");
        Check(h.RequestAmmo()==0 && !h.Lift(),"order survives return without double booking");
    }
}
