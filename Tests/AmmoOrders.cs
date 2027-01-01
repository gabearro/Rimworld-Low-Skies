using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using Vehicles;
using Verse;
using Verse.AI;

namespace SkyTest;

public sealed partial class Bench
{
    Pawn armorer;
    HashSet<int> haulJobIDs=new();
    bool RifleLoads=>Ammo && !run.Contains("rocket");
    bool NormalShift=>run.Contains("shift");
    int GoalA=>RifleLoads?100:3;
    int GoalB=>RifleLoads?60:0;
    int NeedA=>GoalA-(RifleLoads?40:0);
    int NeedB=>GoalB-(RifleLoads?7:0);
    int StockA=>NeedA*2;
    int StockB=>RifleLoads?90:0;
    int InitialMagA=>RifleLoads?30:1;
    int InitialMagB=>RifleLoads?11:0;
    int drawA,drawB;
    int SpareCount(ThingDef type)=>type==null?0:Loose(type);
    bool AtReserves=>SpareCount(firstType)==GoalA && SpareCount(secondType)==GoalB;
    bool OriginalStores=>SpareCount(firstType)==GoalA-NeedA && SpareCount(secondType)==GoalB-NeedB &&
        BoardCount(firstType)==GoalA-NeedA+InitialMagA && BoardCount(secondType)==GoalB-NeedB+InitialMagB;
    int ToLoad(ThingDef type)=>type==null?0:h.cargoToLoad.Where(t=>t.ThingDef==type).Sum(t=>t.CountToTransfer);
    int InHangar(ThingDef type)=>type==null?0:map.listerThings.ThingsOfDef(type).Where(t=>t.Spawned && t.Position.InHorDistOf(origin,22)).Sum(t=>t.stackCount);
    int BoardCount(ThingDef type)=>type==null?0:Account(type);
    Window SupplyDialog=>Find.WindowStack.Windows.Single(x=>x.GetType().Name=="AmmoSupplyWindow");
    static Traverse SupplyDraft(Window dialog)=>Traverse.Create(Traverse.Create(dialog).Field("plan").GetValue());
    static List<Traverse> DraftRows(Window dialog)=>((IEnumerable)SupplyDraft(dialog).Field("Rows").GetValue()).Cast<object>().Select(o=>Traverse.Create(o)).ToList();
    static Traverse SupplyRow(Window dialog,ThingDef def)=>DraftRows(dialog).Single(r=>r.Field("Type").GetValue<ThingDef>()==def);
    void SetSupply(Window dialog,ThingDef type,int amount)
    {
        if(type==null)return;
        var row=SupplyRow(dialog,type);
        AccessTools.Method(dialog.GetType(),"Set").Invoke(null,new object[]{row.GetValue(),amount});
        SupplyDraft(dialog).Method("Recalculate").GetValue();
        Check(row.Field("Target").GetValue<int>()==amount,"set "+type+" target to "+amount);
    }
    void SaveSupply(Window dialog,bool topUp,bool load)
    {
        var view=Traverse.Create(dialog);
        view.Field("automatic").SetValue(topUp);
        view.Method("Save",load).GetValue();
    }
    void CancelLoading()
    {
        var order=h.GetGizmos().OfType<Command_Action>().First(a=>a.defaultLabel=="DesignatorCancel".Translate().ToString()
            && a.hotKey==KeyBindingDefOf.Designator_Cancel);
        Check(!order.Disabled,"VF cargo cancellation available");
        order.action();
        Check(h.cargoToLoad.Count==0 && !map.GetComponent<VehicleReservationManager>().VehicleListed(h,"LoadVehicle"),
            "cancellation cleared the manifest and loader request");
    }
    Thing PutRounds(ThingDef type,int count,int z,bool allow=true)
    {
        Thing result=null;
        for(int i=0;count>0;i++){
            int n=Math.Min(count,type.stackLimit);
            var cell=Relative(-8-i,z);
            var stack=ThingMaker.MakeThing(type);
            stack.stackCount=n;
            map.areaManager.Home[cell]=true;
            result=GenSpawn.Spawn(stack,cell,map);
            result.SetForbidden(!allow,false);
            count-=n;
        }
        return result;
    }
    void CheckRifleDefault(Helicopter craft)
    {
        var types=Ballistics.Current.Choices(craft.Context(0).Gun).Distinct().Where(t=>craft.AmmoTarget(t)>0).ToList();
        var mag=Magazine(craft,0);
        Check(types.Count==1 && mag.Capacity>0 && craft.AmmoTarget(types[0])==2*mag.Capacity,
            "a single two-magazine reserve is shared by identical fitted rifles");
    }
    void ZeroSupplyPolicy(Helicopter craft)
    {
        var dlg=NewSupply(craft);
        foreach(var row in DraftRows(dlg))
            if(row.Field("Target").GetValue<int>()!=0)SetSupply(dlg,row.Field("Type").GetValue<ThingDef>(),0);
        Traverse.Create(craft).Method("RememberSupply",SupplyDraft(dlg).GetValue(),false).GetValue();
        Check(!craft.TopUpAtHome && DraftRows(dlg).All(r=>craft.AmmoTarget(r.Field("Type").GetValue<ThingDef>())==0),
            "explicit zero reserves disable incidental loads during setup");
    }
    void PrepareAmmoStocks()
    {
        if(RifleLoads){
            Add(h,firstType,30);
            Check(Ballistics.Current.Reload(h.Context(0),Magazine(h,0)) && InMagazine(0,firstType)==30,"thirty rounds on left wing");
            Add(h,secondType,11);
            Check(Ballistics.Current.Reload(h.Context(1),Magazine(h,1)) && InMagazine(1,secondType)==11,"eleven rounds on right wing");
            Add(h,firstType,40);Add(h,secondType,7);
            PutRounds(firstType,StockA,-2);PutRounds(secondType,StockB,2);
            PutRounds(firstType,6,6,false);
            var all=Ballistics.Current.Choices(h.Context(0).Gun).Skip(2).Take(4).ToList();
            for(int i=0;i<all.Count;i++)PutRounds(all[i],14+10*i,-5-i);
        }else{
            Add(h,firstType);
            var pod=Magazine(h,0);
            Check(pod.Capacity==(CE?12:16) && pod.Left==0 && pod.Cartridge==firstType &&
                Ballistics.Current.Reload(h.Context(0),pod) && InMagazine(0,firstType)==1 && Loose(firstType)==0,
                "load one physical rocket without creating spare ammunition");
            PutRounds(firstType,StockA,-2);
        }
    }
    void SpawnArmorer()
    {
        for(int i=0;i<60;i++){
            armorer=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            if(!armorer.WorkTagIsDisabled(WorkTags.ManualDumb) && !armorer.Downed && !armorer.InMentalState &&
                !armorer.WorkTypeIsDisabled(DefDatabase<WorkGiverDef>.GetNamed("PackVehicle").workType) &&
                armorer.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))break;
            armorer.Destroy();armorer=null;
        }
        if(armorer==null)throw new InvalidOperationException("No capable hauler");
        GenSpawn.Spawn(armorer,Relative(-10,1),map);
        armorer.drafter.Drafted=true;
        map.areaManager.Home[origin]=true;
    }
    void SetupSupply()
    {
        if(MixedSupply)Check(RifleLoads,"mixed manifest test requires CE ammunition");
        if(reloaded && run.Contains("fleet")){RestoreSupplyPair();return;}
        if(reloaded){
            h=map.listerThings.AllThings.OfType<Helicopter>().Single();origin=h.Position;
            armorer=map.mapPawns.FreeColonistsSpawned.First(p=>p is not VehiclePawn && p.Drafted && p.Position.InHorDistOf(origin,16));
            firstType=h.GunAt(0).Cartridge;secondType=RifleLoads?h.GunAt(1).Cartridge:null;
            if(MixedSupply){RestoreMixedSupply();return;}
            Check(h.AmmoTarget(firstType)==GoalA && h.AmmoTarget(secondType)==GoalB && h.TopUpAtHome,
                "saved aircraft inventory goals, policy and selected rounds restored");
            Check(ToLoad(firstType)==NeedA && ToLoad(secondType)==NeedB && map.GetComponent<VehicleReservationManager>().VehicleListed(h,"LoadVehicle"),
                "pending VF requests persisted exactly once");
            Check(OriginalStores && InMagazine(0,firstType)==InitialMagA &&
                (!RifleLoads || InMagazine(1,secondType)==InitialMagB),
                "reload preserves both physical magazines and each loose reserve independently");
            if(run.Contains("keepselection"))Check(!h.Map.Disposed && h.GetGizmos().Any(),
                "parked commands restored on the new map");
            phase=4;return;
        }
        Flat(origin,64,68);
        HoldBystanders();
        h=Make("Kestrel",origin);
        Check(map.IsPlayerHome && h.AmmoTarget(ThingDefOf.Steel)==0 && h.RequestAmmo()==0,"no implicit starting cargo request");
        if(CE && !run.Contains("rocket")){
            var rifle=ThingDef.Named("Gun_AssaultRifle");
            Check(h.Fit(0,Add(h,rifle)) && h.Fit(1,Add(h,rifle)),"fit two physical rifles");
        }else{
            FinishTech("Coaxial");FinishTech("Ordnance");
            InstallGun(h,0,"Salvo");
        }
        // Vehicle Framework clears the seats before a workshop installation.
        Crew(h,"pilot");Crew(h,"gunner",true);
        var options=Ballistics.Current.Choices(h.Context(0).Gun).ToList();
        if(CE && !Ammo){
            Check(options.Count==0 && !(bool)Traverse.Create(h).Method("UsesLooseAmmo").GetValue() && h.RequestAmmo()==0,
                "CE ammo disabled suppresses supply controls and orders");
            if(run.Contains("rocket")){
                var pod=Magazine(h,0);
                Check(pod.Capacity==12 && pod.Reserve<0 && pod.Cartridge==null && pod.ReloadTicks>0 &&
                    (pod.Left==12 || Ballistics.Current.Reload(h.Context(0),pod)) && Magazine(h,0).Left==12,
                    "an ammunition-free CE pod still has a finite magazine and a reload time");
            }
            End("COMPLETE");return;
        }
        if(RifleLoads)CheckRifleDefault(h);
        ZeroSupplyPolicy(h);
        firstType=CE?options[0]:ThingDef.Named("Shell_HighExplosive");
        if(!CE)Check(options.Contains(firstType) && options.Contains(ThingDefOf.Chemfuel),
            "legacy HE shells remain selectable alongside the standard chemfuel load");
        secondType=RifleLoads?options[1]:null;
        Check(h.ChooseAmmo(0,firstType) && (!RifleLoads || h.ChooseAmmo(1,secondType)),"gunner choices set independently of supply targets");
        PrepareAmmoStocks();
        if(run.Contains("limit")){SupplyLimits();return;}
        SpawnArmorer();
        if(MixedSupply){StartMixedSupply();return;}
        if(run.Contains("fleet")){StartSupplyPair();return;}
        if(run.Contains("trim")){StartTightLoad();return;}
        CameraAt(origin,11f);
        Button(h,"Fit weapons");
        phase=1;frames=0;
    }
    void CheckOrder()
    {
        Write($"SUPPLY A {firstType} goal={h.AmmoTarget(firstType)} on board={BoardCount(firstType)} order={ToLoad(firstType)} B {secondType} goal={h.AmmoTarget(secondType)} on board={BoardCount(secondType)} order={ToLoad(secondType)}");
        Check(ToLoad(firstType)==NeedA && ToLoad(secondType)==NeedB && h.cargoToLoad.Sum(t=>t.CountToTransfer)==NeedA+NeedB,
            "exact shortfalls ordered once per shared type");
        Check(OriginalStores && !h.Lift(),
            "a loading order neither spawns ammunition nor permits departure");
        var first=h.cargoToLoad;
        Check(h.RequestAmmo()==0 && first==h.cargoToLoad && ToLoad(firstType)==NeedA &&
            map.GetComponent<VehicleReservationManager>().VehicleListed(h,"LoadVehicle"),"no duplicate request while workers are assigned");
    }
    void AssignArmorer()
    {
        // Let the ordinary work scanner discover both the saved request and
        // the next automatic one. No explicit job can mask a missing lister.
        if(NormalShift){
            if(!armorer.Drafted)return;
            var hauling=DefDatabase<WorkGiverDef>.GetNamed("PackVehicle").workType;
            Check(!armorer.WorkTypeIsDisabled(hauling) && h.cargoToLoad.Count>0,"hauler ready for normal work, phase "+phase);
            armorer.workSettings.EnableAndInitialize();
            foreach(var type in DefDatabase<WorkTypeDef>.AllDefsListForReading)
                if(!armorer.WorkTypeIsDisabled(type))armorer.workSettings.SetPriority(type,type==hauling?1:0);
            for(int i=0;i<24;i++)armorer.timetable.SetAssignment(i,TimeAssignmentDefOf.Work);
            armorer.drafter.Drafted=false;
            Write($"SHIFT  {armorer.ThingID} starts normal work. {h.ThingID} orders={ToLoad(firstType)}/{ToLoad(secondType)}");
            return;
        }
        if(armorer.Drafted){
            Write($"ARMORER {armorer.ThingID} {armorer.Position} ship={h.ThingID} {h.Position} targets={ToLoad(firstType)}/{ToLoad(secondType)} job={armorer.CurJobDef}");
            armorer.drafter.Drafted=false;
        }
        if(armorer.CurJob?.targetB.Thing==h || armorer.CurJobDef==JobDefOf_Vehicles.LoadVehicle)return;
        var job=new WorkGiver_PackVehicle().JobOnThing(armorer,h,true);
        if(job==null)return;
        if(armorer.CurJobDef==job.def)return;
        Check(armorer.jobs.TryTakeOrderedJob(job),"real VF loading job accepted");
    }
    void ObserveHauls()
    {
        foreach(var worker in map.mapPawns.FreeColonistsSpawned){
            var job=worker.CurJob;
            if(job?.def!=JobDefOf_Vehicles.LoadVehicle || job.targetB.Thing!=h || !haulJobIDs.Add(job.loadID))continue;
            if(NormalShift)Check(!job.playerForced && job.workGiverDef?.defName=="PackVehicle",
                "unforced VF PackVehicle job, phase "+phase);
            if(haulJobIDs.Count<5)Write($"WORKER {worker.ThingID} driving {job.def} to {h.ThingID} with {job.targetA.Thing}");
        }
    }
    void RunSupply(int elapsed)
    {
        if(MixedSupply){RunMixedSupply();return;}
        if(run.Contains("fleet")){RunSupplyPair();return;}
        if(run.Contains("trim")){RunTightLoad();return;}
        if(run.Contains("limit")){RunSupplyLimits();return;}
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        if(phase==1){
            frames++;
            if(frames==5)Capture("weapons");
            if(frames==8)Traverse.Create(StationPanel).Method("SupplyMenu").GetValue();
            if(frames==13){
                var dlg=SupplyDialog;
                var rows=DraftRows(dlg);
                Check(rows.Count==Ballistics.Current.Choices(h.Context(0).Gun).Distinct().Count() &&
                    rows.All(r=>r.Field("Type").GetValue<ThingDef>()!=ThingDefOf.Steel),"one slider per supported type across all fitted guns");
                bool CorrectCounts(ThingDef t)=>SupplyRow(dlg,t).Field("Loose").GetValue<int>()==SpareCount(t) &&
                    SupplyRow(dlg,t).Field("Aboard").GetValue<int>()==BoardCount(t);
                Check(OriginalStores && CorrectCounts(firstType) && (!RifleLoads || CorrectCounts(secondType)),
                    "cargo and the physical total are separate for each supported type");
                SetSupply(dlg,firstType,GoalA);SetSupply(dlg,secondType,GoalB);
                Traverse.Create(dlg).Field("automatic").SetValue(true);
                var stat=SupplyDraft(dlg);
                Check(stat.Field("Requested").GetValue<int>()==NeedA+NeedB,
                    "magazines do not count toward the spare ammunition request");
                Write($"STOCK {SupplyRow(dlg,firstType).Field("Available").GetValue<int>()} order={stat.Field("Requested").GetValue<int>()} mass={stat.Field("LoadMass").GetValue<float>()}");
                Check(h.AmmoTarget(firstType)==0 && h.cargoToLoad.Count==0,"draft is private until applied");
            }
            if(frames==20)Capture("targets");
            if(frames==26){
                SaveSupply(SupplyDialog,true,true);
                StationPanel.Close(false);
                Check(h.AmmoTarget(firstType)==GoalA && h.AmmoTarget(secondType)==GoalB && h.TopUpAtHome,"both inventory targets saved on the airframe");
                CheckOrder();
                CancelLoading();
                phase=2;checkpoint=clock.TicksGame;
            }
            return;
        }
        if(phase==2 && clock.TicksGame-checkpoint>100){
            Check(h.cargoToLoad.Count==0 && h.LiftProblem()==null,"cancellation sticks until another landing or a new order. "+h.LiftProblem());
            Check(h.RequestAmmo()==NeedA+NeedB,"manual re-request uses stored targets");
            CheckOrder();
            if(!run.Contains("keepselection"))Find.Selector.ClearSelection();
            Reload();return;
        }
        if(phase==4){
            if(h.cargoToLoad.Count>0)AssignArmorer();
            else{
                Write($"DELIVERED tick={clock.TicksGame} jobs={haulJobIDs.Count} board={BoardCount(firstType)}/{BoardCount(secondType)} ground={InHangar(firstType)}/{InHangar(secondType)} current job={armorer.CurJobDef} ship={h.ThingID} spawned={h.Spawned}");
                Check(haulJobIDs.Count>0 && AtReserves && BoardCount(firstType)==GoalA+InitialMagA &&
                    BoardCount(secondType)==GoalB+InitialMagB,
                    "VF haulers delivered exact spares after reload without shrinking either magazine");
                Check(InHangar(firstType)==StockA+(RifleLoads?6:0)-NeedA && InHangar(secondType)==StockB-NeedB,
                    "the stockpile lost precisely the ordered quantity");
                haulJobIDs.Clear();
                Check(h.RequestAmmo()==0,"a full load cannot trigger an extra delivery");
                armorer.drafter.Drafted=true;
                Check(h.Lift(),"depart when VF completes the load");
                phase=5;
            }
        }
        if(phase==5 && h.HoverReady){
            Check(h.RequestAmmo()==0,"no resupply while flying");
            Check(h.OrderFire(RifleLoads?FireGroup.Mounts:FireGroup.Rockets,Relative(0,17)),"order a live burst");
            phase=6;
        }
        // The right magazine starts with 11 rounds. Fire enough live bursts to
        // reload it once while the left rifle is still on its first magazine.
        if(phase==6 && RifleLoads && Loose(secondType)==GoalB && h.GunAt(1).Shots>0 &&
            !h.GunAt(0).Target.IsValid && !h.GunAt(1).Target.IsValid)
            Check(h.OrderFire(FireGroup.Mounts,Relative(0,17)),"continue until the right rifle draws from cargo");
        // The first rocket is already chambered. The second order must wait
        // for the pod to reload all three spares, and leave two in the pod.
        if(phase==6 && !RifleLoads && h.GunAt(0).Shots==1){
            Check(Loose(firstType)==GoalA && InMagazine(0,firstType)==0 &&
                h.OrderFire(FireGroup.Rockets,Relative(0,20)),"order a second rocket from an empty pod");
            phase=16;
        }
        if(phase==16 && h.GunAt(0).Reloading && h.GunAt(0).Remaining>0){
            Check(h.GunAt(0).Shots==1 && Loose(firstType)==GoalA && InMagazine(0,firstType)==0,
                "the reload timer runs before cargo is debited or the second rocket launches");
            phase=17;
        }
        if(phase==6 && RifleLoads && h.GunAt(0).Shots>0 && Loose(secondType)<GoalB ||
            phase==17 && h.GunAt(0).Shots==2){
            h.HoldFire();
            drawA=GoalA-SpareCount(firstType);
            drawB=GoalB-SpareCount(secondType);
            Check(RifleLoads || drawA==3 && InMagazine(0,firstType)==2,
                "two rocket shots used the starting rocket and one of three reloaded spares");
            Check(!RifleLoads || drawA==0 && drawB==Magazine(h,1).Capacity && h.GunAt(1).Shots>=InitialMagB,
                "a reload draws one magazine from cargo and shots alone leave the other reserve unchanged");
            Check(BoardCount(firstType)+h.GunAt(0).Shots==GoalA+InitialMagA &&
                (!RifleLoads || BoardCount(secondType)+h.GunAt(1).Shots==GoalB+InitialMagB),
                "both magazines and reserves balance against actual shots");
            InspectAircrew(h);
            phase=9;frames=0;
        }
        if(phase==9){
            frames++;
            if(frames==4)GunMenu(h,0,"Ammo targets");
            if(frames==9){
                var dlg=SupplyDialog;
                Check(SupplyRow(dlg,firstType).Property("Missing").GetValue<int>()==drawA &&
                    (!RifleLoads || SupplyRow(dlg,secondType).Property("Missing").GetValue<int>()==drawB) &&
                    SupplyDraft(dlg).Field("Requested").GetValue<int>()==0,"airborne panel shows deficits and requests nothing");
                Capture("flying-targets");
            }
            if(frames<14)return;
            SaveSupply(SupplyDialog,true,false);
            Find.Selector.ClearSelection();
            Check(h.cargoToLoad.Count==0 && h.TopUpAtHome,"saving the flight plan waits for a home landing");
            Check(h.LandAt(origin,Rot4.North),"accept ordinary return to home pad");
            phase=7;
        }
        if(phase==7 && !h.Airborne){
            int a=h.GunAt(0).Shots,b=RifleLoads?h.GunAt(1).Shots:0;
            Write($"RETURN  used {a}/{b} requested {ToLoad(firstType)}/{ToLoad(secondType)}");
            if(!RifleLoads)Check(a==2 && InMagazine(0,firstType)==2 && ToLoad(firstType)==3 && h.AmmoTarget(firstType)==3,
                "two loaded rockets do not reduce the three-round cargo request");
            Check(a>0 && h.LastEmergency==FlightFault.None && ToLoad(firstType)==drawA && ToLoad(secondType)==drawB &&
                h.cargoToLoad.Sum(t=>t.CountToTransfer)==drawA+drawB,"only the actual cargo deficit is ordered at home");
            phase=8;
        }
        if(phase==8){
            if(h.cargoToLoad.Count>0)AssignArmorer();
            else{
                Check(haulJobIDs.Count>0 && AtReserves && h.LiftProblem()==null,
                    "hauler replenished both spare targets and cleared takeoff");
                Check(InHangar(firstType)==StockA+(RifleLoads?6:0)-NeedA-drawA &&
                    InHangar(secondType)==StockB-NeedB-drawB &&
                    BoardCount(firstType)+h.GunAt(0).Shots==GoalA+InitialMagA+drawA &&
                    (!RifleLoads || BoardCount(secondType)+h.GunAt(1).Shots==GoalB+InitialMagB+drawB),
                    "stock, cargo, magazines and shots balance after the home top-up");
                Check(h.GunAt(0).Cartridge==firstType && (!RifleLoads || h.GunAt(1).Cartridge==secondType),"loading policy leaves firing preferences unchanged");
                End("COMPLETE");return;
            }
        }
        if(elapsed>0 && elapsed%270==0)
            Write($"HAUL {elapsed} phase={phase} job={armorer?.CurJobDef} carry={armorer?.carryTracker?.CarriedThing} requests={ToLoad(firstType)}/{ToLoad(secondType)} loose={Loose(firstType)}");
        for(int i=0;i<6;i++){
            if(phase is 4 or 8)ObserveHauls();
            clock.DoSingleTick();
        }
    }
}
