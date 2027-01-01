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
    void SupplyLimits()
    {
        var preview=NewSupply(h);
        int stockA=SupplyRow(preview,firstType).Field("Available").GetValue<int>();
        Check(stockA==(Ammo?150:4),"unavailable and forbidden stacks excluded");
        int onboard=BoardCount(firstType);
        ApplyGoals(h,firstType,onboard+stockA+50);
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
        ApplyGoals(h,firstType,GoalA);
        Check(h.RequestAmmo()==NeedA,"first aircraft requests its shortfall");
        // Test a second arriving helicopter before any worker reserves the stack.
        var other=Make("Kestrel",Relative(14,0));
        if(Ammo)Check(other.Fit(0,Add(other,ThingDef.Named("Gun_AssaultRifle"))),"second Kestrel takes the same ammunition");
        else InstallGun(other,0,"Salvo");
        Check(other.AmmoTarget(firstType)==0,"aircraft do not inherit each other's loadouts");
        ApplyGoals(other,firstType,stockA);
        int n=other.RequestAmmo();
        Check(n>0 && n+ToLoad(firstType)==stockA && h.RequestAmmo()==0,"two aircraft cannot promise the same last rounds");
        var one=h;h=other;CancelLoading();h=one;
        CancelLoading();
        if(Ammo){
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
        float a=weight(firstType),b=Ammo?weight(secondType):a;
        smallestRound=b;
        limitMass=h.GetStatValue(VehicleStatDefOf.CargoCapacity);
        var steel=ThingDefOf.Steel;
        int steelCount=(int)((limitMass*.4f-MassUtility.InventoryMass(h))/steel.BaseMass);
        for(int i=steelCount;i>0;i-=steel.stackLimit)Add(h,steel,Math.Min(i,steel.stackLimit));
        float free=limitMass-Math.Max(MassUtility.InventoryMass(h),MassUtility.GearAndInventoryMass(h));
        Check(steelCount>0 && free>0 && a>0 && b>0,"real ballast leaves space for ammunition");
        int first=(int)(free*(Ammo?.64:1.15)/a)+1;
        int second=Ammo?(int)(free*.55/b)+1:0;
        PutRounds(firstType,first,-3);
        if(Ammo)PutRounds(secondType,second,3);
        totalFirst=InHangar(firstType)+BoardCount(firstType);
        totalSecond=InHangar(secondType)+BoardCount(secondType);
        ApplyGoals(h,firstType,BoardCount(firstType)+first,secondType,BoardCount(secondType)+second);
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
                Check(ToLoad(firstType)>0 && (Ammo?ToLoad(secondType)>0 && endFirst==h.AmmoTarget(firstType) &&
                    endSecond<h.AmmoTarget(secondType):endFirst<h.AmmoTarget(firstType)),"landing clips a real order at the payload limit");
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
        if(Ammo)Check(wing.Fit(0,Add(wing,ThingDef.Named("Gun_AssaultRifle"))),"fit second arriving aircraft");
        else InstallGun(wing,0,"Salvo");
        Crew(wing,"pilot");Crew(wing,"gunner",true);
        map.areaManager.Home[wing.Position]=true;
        Check(wing.ChooseAmmo(0,firstType),"wing aircraft uses the same ammunition");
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
                    Check(BoardCount(firstType)==GoalA && wingSupply.inventory.innerContainer.TotalStackCountOfDef(firstType)==NeedA,
                        "haulers delivered both independent deficits after reload");
                    Check(InHangar(firstType)==(Ammo?6:0) && leadSupply.RequestAmmo()==0 && wingSupply.RequestAmmo()==0 &&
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
        Check(rocket!=null && (!Ammo || rifle!=null && Account(rifle)==50),"establish the initial ammunition on the raid aircraft");
        PutRounds(rocket,3,7);
        if(Ammo)PutRounds(rifle,50,5);
        ApplyGoals(h,rocket,3,rifle,50);
        Check(h.cargoToLoad.Count==0,"saving a target alone does not dispatch haulers");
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
        var n=Ammo?h.GunAt(0).Shots:0;
        Write($"RAID RESTOCK mounted shots={n} rifle={ToLoad(rifle)} rocket={ToLoad(rocket)}");
        Check(h.TopUpAtHome && h.Map.IsPlayerHome && !h.Airborne && ToLoad(rocket)==2 &&
            ToLoad(rifle)==n && h.cargoToLoad.Sum(t=>t.CountToTransfer)==2+n,
            "returning from raid requests the missing rockets and only the mounted rifle expenditure");
        Check(h.RequestAmmo()==0 && !h.Lift(),"order survives return without double booking");
    }
}
