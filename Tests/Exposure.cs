using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LowSkies;
using RimWorld;
using Verse;
using Verse.AI;
using Vehicles;
using UnityEngine;
namespace SkyTest;

public sealed partial class Bench
{
    readonly VehicleUpgrade.RoleUpgrade doorArmor=new(){key="passenger",editKey="passenger",chanceToHit=.08f};
    Pawn shooterOnGround, frontRider, rearRider;
    Pawn[] seated;
    ThingDef testGun;
    float[] baseline;
    int attempts;
    bool EnemyFire=>run.Contains("enemy");
    static int realImpacts, directHits;
    static Bench tracing;
    static readonly System.Collections.Generic.HashSet<string> traceTypes=new();
    static void WitnessFleck(FleckCreationData __0)
    {
        if(tracing?.h is not {DoorsExposed:true} ship || __0.def.defName.StartsWith("LS_") ||
           (__0.spawnPosition-ship.GroundCenter).MagnitudeHorizontalSquared()>49f)return;
        var type=__0.def.defName;
        bool first=traceTypes.Add(type);
        tracing.Write($"FX  {type} on {__0.spawnPosition:F2} at {Find.TickManager.TicksGame}"+(first?"\n"+
            string.Join("\n",Environment.StackTrace.Split('\n').Skip(2).Take(12)):""));
    }
    static Pawn witness;
    static readonly MethodInfo Interception=AccessTools.Method(typeof(Helicopter),"InterceptAtDoor");
    static float Injury(Pawn pawn)=>pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(x=>x.Severity);
    static void WitnessImpact(DamageInfo hit,IntVec2 local,Pawn __result)
    {
        if(witness==null || hit.Instigator!=witness)return;
        realImpacts++;if(__result!=null)directHits++;
        if(realImpacts<15 || __result!=null)Log.Message($"[DoorWitness] {hit.Def} ranged={hit.Def.isRanged} cell={local} amount={hit.Amount} rider={__result?.LabelShort}");
    }
    void SetupExposure()
    {
        // The CE assault rifle can reach the random starting colonists at
        // map center from the default pad. Give this test a remote clearing.
        // Leave the actual AI scan, target scoring and weapon unchanged.
        origin=new IntVec3(50,0,50);
        Flat(origin,42,38);
        int delta=(12-GenLocalDate.HourOfDay(map)+24)%24;
        Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+delta*2500);
        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        map.weatherManager.curWeatherAge=4100;
        start=last=Find.TickManager.TicksGame;
        h=Make("Shrike",origin,Rot4.East);
        if(run.Contains("trace")){
            tracing=this;
            new Harmony("gabriel.skytest.cabinfx").Patch(AccessTools.Method(typeof(FleckManager),"CreateFleck"),
                prefix:new HarmonyMethod(typeof(Bench),nameof(WitnessFleck)));
        }
        var pilot=Crew(h,"pilot");var gunner=Crew(h,"gunner",true);
        var passengers=Enumerable.Range(0,4).Select(i=>DoorCrew(h,i)).ToArray();
        frontRider=passengers[0];rearRider=passengers[2];
        seated=passengers.Concat(new[]{pilot,gunner}).ToArray();
        foreach(var p in passengers)p.apparel.DestroyAll();
        for(int i=0;i<40;i++){
            shooterOnGround=EnemyFire?PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("Pirate"),Find.WorldObjects.Settlements.Select(s=>s.Faction).First(f=>f!=null && f.HostileTo(Faction.OfPlayer) && f.def.humanlikeFaction)):
                PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            if(!shooterOnGround.WorkTagIsDisabled(WorkTags.Violent) && !shooterOnGround.Downed &&
               shooterOnGround.health.capacities.GetLevel(PawnCapacityDefOf.Sight)>.92f)break;
            shooterOnGround.Destroy();
        }
        var attacker=shooterOnGround;
        GenSpawn.Spawn(attacker,Relative(0,-11),map);
        Write($"DEFENSE  shooter={attacker} faction={attacker.Faction} target={h.Faction} hostile={attacker.HostileTo(h)}");
        if(EnemyFire)attacker.stances.stunner.StunFor(220,h);
        else attacker.drafter.Drafted=true;
        attacker.equipment.DestroyAllEquipment();
        testGun=ThingDef.Named("Gun_AssaultRifle");
        attacker.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(testGun));
        attacker.skills.GetSkill(SkillDefOf.Shooting).Level=19;
        if(EnemyFire)attacker.inventory.innerContainer.ClearAndDestroyContents();
        if(Ammo)Add(attacker,Magazine(h,1).Cartridge,90);
        LoadGroundGun();
        CameraAt(Relative(0,-2),11.5f);
        Check(h.Lift(),"crew airborne for ground fire");
        phase=1;
    }
    void LoadGroundGun()
    {
        var ammo=shooterOnGround.equipment.Primary.AllComps.FirstOrDefault(x=>x.GetType().Name=="CompAmmoUser");
        if(ammo!=null)AccessTools.Method(ammo.GetType(),"ResetAmmoCount").Invoke(ammo,new object[]{null});
    }
    DamageInfo TestHit(DamageDef def)=>new DamageInfo(def,5,3f,0f,shooterOnGround,null,testGun,DamageInfo.SourceCategory.ThingOrUnknown,h);
    Pawn PickHit(DamageInfo shot,IntVec2 cell)=>(Pawn)Interception.Invoke(h,new object[]{shot,cell});
    int ProbeSeats(int side,int row,Pawn only,DamageDef def)
    {
        var hit=TestHit(def);var cell=new IntVec2(side,row);
        int n=0;
        Rand.PushState(725);
        try{
            for(int j=0;j<256;j++){
                var intercept=PickHit(hit,cell);
                if(intercept==null)continue;
                if(intercept!=only)throw new InvalidOperationException($"Unexpected seat hit in {cell} {def} selected {intercept} expected {only}");
                n++;
            }
        }finally{Rand.PopState();}
        Write($"ROLLS  {cell}  {def}  {n}/256  allowed={only?.LabelShort}");
        return n;
    }
    void TestDamage()
    {
        Check(ProbeSeats(1,1,frontRider,DamageDefOf.Bullet) is >70 and <150 &&
            ProbeSeats(1,-1,rearRider,DamageDefOf.Bullet) is >70 and <150,"right doors reference their actual seated riders");
        Check(ProbeSeats(1,3,null,DamageDefOf.Bullet)==0 && ProbeSeats(1,-3,null,DamageDefOf.Bullet)==0,"nose and tail do not hit the door");
        Check(ProbeSeats(1,1,null,DamageDefOf.Blunt)==0,"ordinary impact damage stays with VF");
        shooterOnGround.Position=Relative(11,0);
        Check(ProbeSeats(0,0,null,DamageDefOf.Bullet)==0,"fire from straight ahead cannot enter a side opening");
        shooterOnGround.Position=Relative(0,11);
        Check(ProbeSeats(-1,1,seated[1],DamageDefOf.Bullet)>70 && ProbeSeats(-1,-1,seated[3],DamageDefOf.Bullet)>70,"left doors mirror across hull");
        shooterOnGround.Position=Relative(0,-11);
        var raw=TestHit(DamageDefOf.Bullet);var local=new IntVec2(1,1);
        int seed=0;
        for(;seed<150;seed++){
            Rand.PushState(seed);var pick=PickHit(raw,local);Rand.PopState();
            if(pick==frontRider)break;
        }
        Check(seed<150,"intercept chosen");
        var initial=seated.Select(Injury).ToArray();
        var hull=h.statHandler.ComponentsPrioritized.Sum(c=>c.Health);
        Rand.PushState(seed);
        try{h.statHandler.ApplyDamage(raw,local);}finally{Rand.PopState();}
        Check(Injury(frontRider)>initial[0],"selected occupant took the wound");
        Check(seated.Skip(1).Select(Injury).SequenceEqual(initial.Skip(1)),"no other seat or pilot received that hit");
        Check(h.statHandler.ComponentsPrioritized.Sum(c=>c.Health)==hull,"the intercepted round was consumed before hull damage");
        Check(frontRider.ParentHolder==h.GetHandler("passenger") && !frontRider.Spawned,"wounded rider still seated, never spawned on map");
        baseline=seated.Select(Injury).ToArray();
        witness=shooterOnGround;
        new Harmony("gabriel.skytest.doorwitness").Patch(Interception,postfix:new HarmonyMethod(typeof(Bench),nameof(WitnessImpact)));
    }
    void RunExposure(int elapsed)
    {
        if(phase==1 && h.HoverReady){
            Check(ProbeSeats(1,1,null,DamageDefOf.Bullet)==0,"closed has no direct route to a rider");
            h.GetHandler("passenger").role.AddUpgrade(doorArmor);
            Check(h.OpenDoors(),"open the cabin");phase=2;
        }
        if(phase==2 && h.DoorsOpen){
            var role=h.GetHandler("passenger").role;
            Check(!role.Exposed && role.ChanceToHit==0f,"open doors suppress the extra VF armor roll");
            TestDamage();
            phase=3;moment=elapsed;
        }
        if(phase==3){
            var attacker=shooterOnGround;
            if(directHits>0 && (Injury(frontRider)>baseline[0] || Injury(rearRider)>baseline[2])){
                Write($"GROUND  {attempts} orders / {realImpacts} hits on airframe / {directHits} door interceptions");
                Check(attacker.Spawned && h.Airborne && h.Spawned,"a projectile fired by a map pawn wounded an airborne rider");
                Check(h.GetHandler("passenger").thingOwner.Count==seated.Take(4).Count(p=>!p.Dead) && !seated.Take(4).Any(p=>p.Spawned),"surviving roster still seated");
                Check(seated.Where((x,i)=>i!=0 && i!=2).All(p=>Injury(p)<=baseline[Array.IndexOf(seated,p)]),"opposite-side riders, gunner and pilot untouched by the volley");
                Capture("hit");witness=null;h.CloseDoors();
                phase=4;moment=elapsed;return;
            }
            if(elapsed-moment>3400)throw new InvalidOperationException($"Ground shots not reaching riders. Casts={attempts} impacts={realImpacts} interceptions={directHits} at {attacker.Position} facing {h.Heading}.");
            if(attacker.stances.FullBodyBusy || attacker.CurJobDef==JobDefOf.AttackStatic)return;
            if(EnemyFire){
                if(attacker.stances.stunner.Stunned || attacker.CurJobDef==JobDefOf.Wait_Combat)return;
                var flags=TargetScanFlags.NeedLOSToAll|TargetScanFlags.NeedThreat|TargetScanFlags.NeedAutoTargetable;
                var chosen=AttackTargetFinder.BestShootTargetFromCurrentPosition(attacker,flags);
                Write($"DEFENSE  {chosen} at={chosen?.Thing?.Position} hostile={attacker.HostileTo(h)} disabled={h.ThreatDisabled(attacker)} ready={h.mindState.Active} position={attacker.Position} job={attacker.CurJobDef} targets={map.attackTargetsCache.GetPotentialTargetsFor(attacker).Count}");
                Check(attacker.HostileTo(h) && chosen?.Thing==h,"ground enemy AI independently selects helicopter");
                var watch=JobMaker.MakeJob(JobDefOf.Wait_Combat);
                watch.expiryInterval=3500;watch.canUseRangedWeapon=true;
                attacker.jobs.StartJob(watch,JobCondition.InterruptForced);
                attempts++;
                return;
            }
            if(attacker.equipment?.Primary==null){
                Write($"GROUND  equipment dropped, dead={attacker.Dead}, downed={attacker.Downed}, injury={Injury(attacker)}, job={attacker.CurJobDef}, inventory={attacker.inventory.innerContainer}");
                if(attacker.Dead || attacker.Downed)throw new InvalidOperationException("Ground shooter incapacitated.");
                attacker.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(testGun));
                LoadGroundGun();
            }
            if(attempts>0 && attempts%7==0)LoadGroundGun();
            var job=JobMaker.MakeJob(JobDefOf.AttackStatic,h);
            job.maxNumStaticAttacks=1;job.playerForced=true;
            job.verbToUse=attacker.equipment.Primary.TryGetComp<CompEquippable>().PrimaryVerb;
            if(attempts==0)Write($"GROUND  {job.verbToUse} can hit {job.verbToUse.CanHitTarget(h)} from {attacker.Position}");
            attacker.jobs.StartJob(job,JobCondition.InterruptForced);
            attempts++;
        }
        if(phase==4 && elapsed-moment>60){
            Check(!h.DoorsExposed && ProbeSeats(1,1,null,DamageDefOf.Bullet)==0,"closing restores protection from direct hits");
            var role=h.GetHandler("passenger").role;
            Check(!role.Exposed && role.ChanceToHit==.08f,"closing restores the VF seat upgrade");
            role.RemoveUpgrade(doorArmor);
            Check(role.ChanceToHit==h.VehicleDef.GetRole("passenger").chanceToHit,"original seat chance survives a door cycle");
            if(!run.Contains("loss")){End("COMPLETE");return;}
            shooterOnGround.stances.stunner.StunFor(2000,h);
            Check(h.OpenDoors(),"reopen for incapacitation check");
            phase=5;
        }
        if(phase==5 && h.DoorsOpen){
            // The live rounds on the right can already have incapacitated
            // either rider. Use the undamaged left pair for this separate case.
            frontRider=seated[3];rearRider=seated[1];
            var crew=h.GetHandler("passenger").thingOwner;
            int Place(Pawn p)=>Enumerable.Range(0,h.DoorSeats).FirstOrDefault(i=>h.Context(h.MountCount+i).Shooter==p,-1);
            var savedPlaces=crew.InnerListForReading.Where(p=>Place(p)>=0).ToDictionary(p=>p,p=>(SideOf(h,Place(p)),RowOf(h,Place(p))));
            shooterOnGround.Position=Relative(0,11);
            if(!frontRider.Downed)HealthUtility.TryAnesthetize(frontRider);
            Check(frontRider.Downed && Place(frontRider)<0,"incapacitated shooter cannot fire");
            Check(ProbeSeats(-1,0,rearRider,DamageDefOf.Bullet)>0,"incapacitated rider is no longer exposed");
            var heavy=new DamageInfo(DamageDefOf.Bullet,350,55f,0f,shooterOnGround,null,testGun,DamageInfo.SourceCategory.ThingOrUnknown,h);
            var cell=new IntVec2(-1,1);
            for(int i=1;i<200 && !rearRider.Dead && !rearRider.Downed;i++){
                Rand.PushState(i);var chosen=PickHit(heavy,cell);Rand.PopState();
                if(chosen!=rearRider)continue;
                Rand.PushState(i);
                try{h.statHandler.ApplyDamage(heavy,cell);}finally{Rand.PopState();}
            }
            Check(rearRider.Downed || rearRider.Dead,"incapacitation from an intercepted round");
            Write($"CASUALTY  dead={rearRider.Dead}, held={rearRider.ParentHolder}, roster={h.AllPawnsAboard.Count}");
            Check(!rearRider.Dead || !h.AllPawnsAboard.Contains(rearRider),"no dead shooter in active crew");
            Check(crew.InnerListForReading.Where(p=>!p.Downed && !p.Dead).All(p=>Place(p)>=0 && savedPlaces[p]==(SideOf(h,Place(p)),RowOf(h,Place(p)))),
                "surviving riders keep the same side and row after a casualty");
            Check(!h.AllPawnsAboard.Any(p=>p.Spawned) && h.HasEnoughOperators && h.CanSteer,"intact pilot and roster after crew loss");
            h.HoldFire();
            Check(h.LandAt(origin,Rot4.East),"land with wounded passengers");
            phase=6;return;
        }
        if(phase==6 && !h.Airborne){
            h.DisembarkAll();
            Check(frontRider.Spawned && frontRider.Downed && h.AllPawnsAboard.Count==0,"surviving casualty disembarks");
            End("COMPLETE");
        }
    }
}
