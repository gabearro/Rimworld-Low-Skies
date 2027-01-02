using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace SkyTest;

public sealed partial class Bench
{
    Pawn pursuer;
    Verb blade;
    List<Building> shelterWalls;
    int wallHealth;
    IntVec3 CloseContact=>origin+new IntVec3(h.def.size.x/2+1,0,0);
    void SetupReach()
    {
        Flat(origin,54,46);
        HoldBystanders();
        h=Make("Lantern",origin);
        Crew(h,"pilot");
        pursuer=PawnGenerator.GeneratePawn(PawnKindDef.Named("Mech_Scyther"),Faction.OfMechanoids);
        GenSpawn.Spawn(pursuer,CloseContact,map);
        blade=pursuer.meleeVerbs.TryGetMeleeVerb(h);
        Check(blade!=null && blade.CanHitTarget(h),"a Scyther can strike a parked helicopter");
        Write("MELEE  "+blade.GetType().FullName);
        pursuer.Position=Relative(15,0);
        pursuer.Notify_Teleported();
        var job=JobMaker.MakeJob(JobDefOf.AttackMelee,h);
        job.maxNumMeleeAttacks=50;
        pursuer.jobs.StartJob(job,JobCondition.InterruptForced);
        Check(pursuer.CurJobDef==JobDefOf.AttackMelee,"pursuit began while parked");
        Check(h.Lift(),"lift before the attacker arrives");
        phase=1;
    }
    void RunReach()
    {
        if(phase==1 && h.HoverReady){
            Check(pursuer.CurJobDef!=JobDefOf.AttackMelee || pursuer.CurJob.targetA.Thing!=h,"attacker drops the old pursuit after takeoff");
            pursuer.jobs.StopAll();
            pursuer.Position=CloseContact;
            pursuer.Notify_Teleported();
            Check(!blade.CanHitTarget(h) && !blade.CanHitTargetFrom(CloseContact,h),"a prepared melee verb cannot connect with the hull");
            Check(!pursuer.meleeVerbs.TryMeleeAttack(h,blade) && !pursuer.meleeVerbs.TryMeleeAttack(h),"no contact attacks with a supplied or automatic verb");
            Check(FloatMenuUtility.GetMeleeAttackAction(pursuer,h,out _,true)==null,"no manual melee order against an airborne target");
            var target=AttackTargetFinder.BestAttackTarget(pursuer,TargetScanFlags.None,t=>t==h,maxDist:35);
            Check(target==null,"melee target search omits the helicopter");
            var ground=Make("Gannet",Relative(10,0));
            target=AttackTargetFinder.BestAttackTarget(pursuer,TargetScanFlags.None,t=>t==ground || t==h,maxDist:35);
            Check(target?.Thing==ground,"a reachable parked aircraft is chosen over the nearby shadow");
            var job=JobMaker.MakeJob(JobDefOf.AttackMelee,h);
            job.maxNumMeleeAttacks=50;
            pursuer.jobs.StartJob(job,JobCondition.InterruptForced);
            wallHealth=(int)h.statHandler.ComponentsPrioritized.Sum(c=>c.Health);
            checkpoint=Find.TickManager.TicksGame+140;phase=2;
        }
        if(phase==2 && Find.TickManager.TicksGame>=checkpoint){
            Check(pursuer.CurJobDef!=JobDefOf.AttackMelee || pursuer.CurJob.targetA.Thing!=h,"a forced sky attack ends instead of following the shadow");
            Check(wallHealth==(int)h.statHandler.ComponentsPrioritized.Sum(c=>c.Health),"no contact damage to a hovering aircraft");
            pursuer.jobs.StopAll();
            pursuer.Position=Relative(-12,-7);
            pursuer.Notify_Teleported();
            pursuer.stances.stunner.StunFor(1000,h);
            Check(h.LandAt(origin,Rot4.North),"land after contact test");
            phase=3;
        }
        if(phase==3 && !h.Airborne){
            pursuer.Position=CloseContact;
            pursuer.Notify_Teleported();
            Check(blade.CanHitTargetFrom(CloseContact,h) && pursuer.meleeVerbs.TryGetMeleeVerb(h)!=null,"normal melee is restored on touchdown");
            End("COMPLETE");
        }
    }

    void SetupAirCover()
    {
        Flat(origin,60,54);
        HoldBystanders();
        h=Make("Shrike",origin);
        Crew(h,"pilot");Crew(h,"gunner",true);
        Check(h.Fit(0,Add(h,ThingDef.Named("LS_Belt"))),"fitted Rill");
        Supply(h,0,160);
        Check(Ballistics.Current.Reload(h.Context(0),Magazine(h,0)) && Magazine(h,0).CanFire,"load the mount before testing roof interruptions");
        rifleman=Crew(h,"passenger",true);
        rifleman.equipment.DestroyAllEquipment();
        rifleman.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("Gun_AssaultRifle")));
        Supply(h,1,100);
        shelterWalls=new();
        for(int z=-4;z<=4;z++){
            shelterWalls.Add(Wall(6,z));
            shelterWalls.Add(Wall(9,z));
            for(int x=6;x<=9;x++)map.roofGrid.SetRoof(Relative(x,z),RoofDefOf.RoofConstructed);
        }
        dummy=Wall(19,0);
        Check(h.Lift(),"take off opposite a roofed building");
        phase=1;
    }
    void CoverOrder(bool accepted,string why)
    {
        bool gun=h.OrderFire(FireGroup.Mounts,dummy);
        bool door=h.OrderFire(FireGroup.Doors,dummy);
        Check(gun==accepted && door==accepted,why+" · mount "+gun+" door "+door);
        h.HoldFire();
    }
    // Advance a missed vanilla shot the full distance in one interval.
    // The target wall is outside. A second wall lies behind the roof edge.
    void FastRound()
    {
        var wall=Wall(16,3);
        void Shoot(){
            var start=Relative(0,3);
            var from=start.ToVector3Shifted();
            from.y=5.1f*AirSight.RisePerUnit;
            var bullet=rifleman.equipment.Primary.def.Verbs.First().defaultProjectile;
            var round=(Projectile)GenSpawn.Spawn(bullet,start,map);
            round.Launch(h,from,Relative(19,3),dummy,ProjectileHitFlags.NonTargetWorld);
            AccessTools.Method(typeof(Projectile),"TickInterval").Invoke(round,new object[]{99});
            Check(round.Destroyed,"rapid vanilla round resolved in one interval");
        }
        for(int x=11;x<=14;x++)map.roofGrid.SetRoof(Relative(x,3),RoofDefOf.RoofConstructed);
        Shoot();
        Check(wall.HitPoints==wall.MaxHitPoints,"the roof stops a miss before it can hit a wall farther along the same step");
        for(int x=11;x<=14;x++)map.roofGrid.SetRoof(Relative(x,3),null);
        Shoot();
        Check(wall.HitPoints<wall.MaxHitPoints,"the same path reaches the wall when the roof is removed");
        wall.Destroy(DestroyMode.Vanish);
    }
    void RunAirCover()
    {
        int now=Find.TickManager.TicksGame;
        if(phase==1 && h.HoverReady){
            Check(!GenSight.LineOfSight(h.Position,dummy.Position,map,true),"ground sight line crosses two solid walls");
            CoverOrder(true,"see an outdoor target over a low building");
            if(Ballistics.Current is StandardAmmunition)FastRound();
            map.roofGrid.SetRoof(dummy.Position,RoofDefOf.RoofConstructed);
            CoverOrder(false,"no firing through a roof at the target");
            map.roofGrid.SetRoof(dummy.Position,null);
            for(int z=-4;z<=4;z++)map.roofGrid.SetRoof(Relative(7,z),RoofDefOf.RoofRockThick);
            CoverOrder(false,"an intervening mountain stops the shot");
            for(int z=-4;z<=4;z++)map.roofGrid.SetRoof(Relative(7,z),RoofDefOf.RoofConstructed);
            var barrier=new List<Building>();
            for(int z=-3;z<=3;z++)barrier.Add(Wall(18,z));
            CoverOrder(false,"wall immediately in front of the target protects it");
            foreach(var wall in barrier)wall.Destroy(DestroyMode.Vanish);
            // Put a second roof under the craft and both projected muzzles.
            for(int z=-5;z<=5;z++)
                for(int x=-5;x<=4;x++)map.roofGrid.SetRoof(Relative(x,z),RoofDefOf.RoofConstructed);
            Check(h.Position.Roofed(map),"hover above a roof");
            Check(h.OrderFire(FireGroup.Mounts,dummy),"mounted fire clears the roof below the gun");
            map.roofGrid.SetRoof(dummy.Position,RoofDefOf.RoofConstructed);
            checkpoint=now+120;phase=2;
        }
        if(phase==2 && now>=checkpoint){
            Check(h.GunAt(0).Shots==0 && dummy.HitPoints==dummy.MaxHitPoints,"new roof interrupts the shot before ammunition is spent");
            h.HoldFire();
            map.roofGrid.SetRoof(dummy.Position,null);
            Check(h.OrderFire(FireGroup.Mounts,dummy),"mounted weapon can reacquire outside");
            checkpoint=now+2100;phase=3;
        }
        if(phase==3 && (dummy.Destroyed || dummy.HitPoints<dummy.MaxHitPoints || now>=checkpoint)){
            Write("MOUNT SHOTS  "+h.GunAt(0).Shots+" hp "+dummy.HitPoints);
            Check(h.GunAt(0).Shots>0 && (dummy.Destroyed || dummy.HitPoints<dummy.MaxHitPoints),"mounted bullets reach the far target");
            h.HoldFire();
            checkpoint=now+150;phase=4;
        }
        if(phase==4 && now>=checkpoint){
            if(dummy.Destroyed)dummy=Wall(19,0);
            dummy.HitPoints=dummy.MaxHitPoints;
            Check(h.OrderFire(FireGroup.Doors,dummy),"rider can fire from over the same roof");
            checkpoint=now+3000;phase=5;
        }
        if(phase==5 && (dummy.Destroyed || dummy.HitPoints<dummy.MaxHitPoints || now>=checkpoint)){
            Write("DOOR SHOTS  "+h.GunAt(1).Shots+" hp "+dummy.HitPoints);
            Check(h.GunAt(1).Shots>0 && (dummy.Destroyed || dummy.HitPoints<dummy.MaxHitPoints),"door rounds reach the far target");
            Check(shelterWalls.All(w=>!w.Destroyed && w.HitPoints==w.MaxHitPoints),"cleared walls have no bullet damage");
            Check(Relative(7,0).Roofed(map),"the intervening roof remains intact");
            h.HoldFire();
            End("COMPLETE");
        }
    }
}
