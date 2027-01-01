using System;
using System.Linq;
using LowSkies;
using RimWorld;
using Vehicles.Rendering;
using Verse;
using Verse.AI;

namespace SkyTest;

public sealed partial class Bench
{
    Pawn herdAnimal,packAnimal;
    bool sawAutoMount,sawAutoDoor;
    int autoRifleShots,autoMountShots;

    Pawn RangeAnimal(int x,int z,Faction faction=null,MentalStateDef state=null)
    {
        var p=PawnGenerator.GeneratePawn(PawnKindDef.Named("Muffalo"),faction);
        GenSpawn.Spawn(p,Relative(x,z),map);
        if(state!=null)Check(p.mindState.mentalStateHandler.TryStartMentalState(state,forced:true,forceWake:true),
            "animal enters "+state);
        p.stances.stunner.StunFor(2200,h);
        return p;
    }
    void SetupAnimals()
    {
        Flat(origin,60,54);
        HoldBystanders();
        string model=kits.FirstOrDefault(name=>run.Contains(name))??"Shrike";
        h=Make(model,origin);
        if(run.Contains("fitted"))Check(h.Fit(0,Add(h,ThingDef.Named("Gun_AssaultRifle"))),"fit colony rifle");
        else {FinishTech(projects[Array.IndexOf(kits,model)]);InstallGun(h,0,"Belt");}
        Crew(h,"pilot");Crew(h,"gunner",true);
        DoorCrew(h,0);
        Supply(h,0,44);Supply(h,h.MountCount,44);
        PrimeTestGun(h,0);PrimeTestGun(h,h.MountCount);
        Check(h.Lift(),"armed "+model+" takes off");
        phase=1;
    }
    void AnimalFireToggles()
    {
        var weapon=h.GetGizmos().OfType<Command_TargeterCooldownAction>().Single(c=>c.turret.autoTargeting);
        if(!h.Automatic(FireGroup.Mounts))weapon.turret.SubGizmos.Last().onClick();
        var toggle=h.GetGizmos().OfType<Command_Toggle>().Single(c=>c.defaultLabel=="Auto doors");
        if(!toggle.isActive())toggle.toggleAction();
        Check(h.Automatic(FireGroup.Mounts) && h.Automatic(FireGroup.Doors),"both automatic fire controls enabled");
    }
    void RunAnimals(int elapsed)
    {
        var mount=h.GunAt(0);var door=h.GunAt(h.MountCount);
        if(phase==1 && h.HoverReady){
            herdAnimal=RangeAnimal(10,9);
            var pet=RangeAnimal(10,-9,Faction.OfPlayer);
            foreach(var p in new[]{herdAnimal,pet})
                Check(!h.TargetAllowed(p,false) && !h.OrderFire(FireGroup.Mounts,p) && !h.OrderFire(FireGroup.Doors,p),
                    "no targeting calm wildlife or colony livestock "+p.ThingID);
            var enemy=Find.FactionManager.AllFactionsListForReading.First(f=>f.def.humanlikeFaction && f.HostileTo(Faction.OfPlayer));
            var enemyAnimal=RangeAnimal(-14,0,enemy);
            Check(h.TargetAllowed(enemyAnimal,false) && h.OrderFire(FireGroup.Mounts,enemyAnimal) && h.OrderFire(FireGroup.Doors,enemyAnimal),
                "hostile faction animals still valid");
            h.HoldFire();ExitRange(enemyAnimal);
            AnimalFireToggles();
            checkpoint=elapsed;phase=2;return;
        }
        if(phase==2 && elapsed-checkpoint>100){
            Check(h.DoorsOpen && !mount.Target.IsValid && !door.Target.IsValid && mount.Shots+door.Shots==0,"open doors and auto fire ignore calm animals");
            Check(herdAnimal.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Manhunter,forced:true,forceWake:true),
                "previously neutral herd animal turns manhunter");
            var cache=map.attackTargetsCache;
            bool direct=cache.GetPotentialTargetsFor(h).Contains(herdAnimal);
            bool colony=cache.TargetsHostileToFaction(h.Faction).Contains(herdAnimal);
            bool aimedMount=h.OrderFire(FireGroup.Mounts,herdAnimal);
            bool aimedDoor=h.OrderFire(FireGroup.Doors,herdAnimal);
            Write($"MANHUNTER  hostile to ship={herdAnimal.HostileTo(h)} faction={herdAnimal.HostileTo(h.Faction)} vehicle list={direct} faction list={colony} mount order={aimedMount} door order={aimedDoor}");
            Check(colony && herdAnimal.HostileTo(h.Faction) && !herdAnimal.ThreatDisabled(h),"active colony threat on RimWorld's faction list");
            Check(aimedMount && aimedDoor && mount.Manual && door.Manual && mount.Target.Thing==herdAnimal && door.Target.Thing==herdAnimal,
                "both directed orders track a temporary manhunter");
            herdAnimal.MentalState.RecoverFromState();
            Check(!h.TargetAllowed(herdAnimal,false) && !h.TargetAllowed(herdAnimal,true),"recovered animal is no longer a target");
            phase=3;checkpoint=elapsed;return;
        }
        if(phase==3 && elapsed-checkpoint>100){
            Check(!mount.Target.IsValid && !door.Target.IsValid && mount.Shots+door.Shots==0,"both stations cancel stale orders before firing");
            packAnimal=RangeAnimal(14,0,null,MentalStateDefOf.ManhunterPermanent);
            map.roofGrid.SetRoof(packAnimal.Position,RoofDefOf.RoofConstructed);
            Check(!h.OrderFire(FireGroup.Mounts,packAnimal) && !h.OrderFire(FireGroup.Doors,packAnimal),
                "a roof still blocks manual fire on a permanent manhunter");
            phase=4;checkpoint=elapsed;return;
        }
        if(phase==4 && elapsed-checkpoint>90){
            Check(!mount.Target.IsValid && !door.Target.IsValid && mount.Shots+door.Shots==0,"automatic fire respects the roof");
            map.roofGrid.SetRoof(packAnimal.Position,null);
            // A belt gun can down the entire pack before the rifle finishes
            // aiming. Give each station an uninterrupted automatic shot.
            h.SetAutomatic(FireGroup.Mounts,false);
            phase=5;checkpoint=elapsed;return;
        }
        if(phase==5){
            sawAutoDoor|=door.Target.Thing==packAnimal && !door.Manual;
            if(door.Shots==0 && elapsed-checkpoint<=520)return;
            Diagnose(h);
            Check(sawAutoDoor && door.Shots>0 && mount.Shots==0,"door rifle acquires and shoots the uncovered manhunter alone");
            h.SetAutomatic(FireGroup.Doors,false);
            autoRifleShots=door.Shots;
            RangeAnimal(12,-5,null,MentalStateDefOf.ManhunterPermanent);
            h.SetAutomatic(FireGroup.Mounts,true);
            phase=6;checkpoint=elapsed;return;
        }
        if(phase==6){
            sawAutoMount|=mount.Target.Thing is Pawn {MentalState:MentalState_Manhunter} && !mount.Manual;
            if(mount.Shots>0 || elapsed-checkpoint>520){
                Diagnose(h);
                Check(sawAutoMount && mount.Shots>0 && door.Shots==autoRifleShots,"mounted gun acquires and shoots a permanent manhunter alone");
                Check(h.Airborne && h.DoorsOpen && !herdAnimal.Dead && !herdAnimal.Downed && !herdAnimal.InMentalState,"crew still airborne and calm bystander safe");
                autoMountShots=mount.Shots;
                h.HoldFire();
                // Give each gun a different target, clear of the previous burst.
                var a=RangeAnimal(-14,6,null,MentalStateDefOf.Manhunter);
                var b=RangeAnimal(-14,-6,null,MentalStateDefOf.Manhunter);
                if(run.Contains("orbit"))Check(h.Orbit(Relative(-14,0),14),"start an orbit over the targets");
                GizmoTarget(h,"Mount fire",a);GizmoTarget(h,"Door fire",b);
                Check(!h.Automatic(FireGroup.Mounts) && !h.Automatic(FireGroup.Doors) &&
                    mount.Manual && door.Manual && mount.Target.Thing==a && door.Target.Thing==b,"independent orders with auto fire disabled");
                phase=7;checkpoint=elapsed;return;
            }
        }
        if(phase==7 && (mount.Shots>autoMountShots && door.Shots>autoRifleShots || elapsed-checkpoint>520)){
            Diagnose(h);
            Check(mount.Shots>autoMountShots && door.Shots>autoRifleShots,"both directed fire orders launch rounds at temporary manhunters");
            if(run.Contains("orbit"))Check(h.Mode==FlightMode.Orbit && h.Position!=origin,"both weapons fired while circling");
            h.HoldFire();End("COMPLETE");
        }
    }
}
