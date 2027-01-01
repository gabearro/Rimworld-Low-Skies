using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using LowSkies;
using RimWorld;
using Verse;
using Vehicles;
using UnityEngine;
namespace SkyTest;

public sealed partial class Bench
{
    Building dummy,pier;
    Pawn rifleman,raider;
    ThingDef doorAmmo;
    int checkpoint,previous,initialMag,initialReserve;
    bool CE => ModsConfig.IsActive("CETeam.CombatExtended");
    bool Ammo => CE && run.IndexOf("noammo",StringComparison.OrdinalIgnoreCase)<0;
    bool ReloadSeen;
    Helicopter flanker,gunShip;
    IntVec3 Relative(int x,int z)=>origin+new IntVec3(x,0,z);
    Thing Add(Pawn p,ThingDef def,int count=1)
    {
        var item=ThingMaker.MakeThing(def);item.stackCount=count;
        if(!p.inventory.innerContainer.TryAdd(item,false))throw new Exception("Could not load "+item);
        return item;
    }
    void Supply(Helicopter craft,int slot,int count=36)
    {
        var s=craft.Context(slot);
        if(s.Gun==null)throw new Exception("No gun for "+craft.def+" #"+slot);
        var feed=Ballistics.Current.Inspect(s);
        Write("FEED  "+s.Gun.WeaponDef+" => "+feed.Projectile+" "+feed.Summary);
        if(Ammo || (!CE && s.Gun.Rocket)){
            Check(feed.Cartridge!=null,"ammunition required on "+s.Gun.WeaponDef+" ("+feed.Cartridge+")");
            if(s.Door){doorAmmo=feed.Cartridge;initialMag=feed.Left;initialReserve=feed.Reserve+count;}
            Add(s.Door?s.Shooter:craft,feed.Cartridge,count);
        }
        else Check(feed.Reserve==-1,"unlimited feed on "+s.Gun.WeaponDef);
    }
    Building Wall(int x,int z)
    {
        var wall=(Building)ThingMaker.MakeThing(ThingDefOf.Wall,ThingDefOf.Steel);
        GenSpawn.Spawn(wall,Relative(x,z),map);
        return wall;
    }
    Feed Magazine(Helicopter craft,int slot)=>Ballistics.Current.Inspect(craft.Context(slot));
    void Diagnose(Helicopter craft)
    {
        for(int i=0;i<craft.StationCount;i++){
            var c=craft.Context(i);var s=craft.GunAt(i);
            if(c.Gun!=null)Write($"  {craft.def.defName} {i} {c.Shooter} {c.Gun.Weapon} {s.Phase} {s.Target} shots={s.Shots} {Magazine(craft,i).Summary}");
        }
    }
    void Aim(Helicopter craft,FireGroup group,LocalTargetInfo target)
    {
        if(!craft.OrderFire(group,target)){
            Diagnose(craft);
            throw new Exception($"Order failed {craft.def} {group} {target} at {target.Cell} from {craft.Position} valid={craft.TargetAllowed(target,true)}");
        }
        Write($"PASS  order {craft.def} {group} at {target.Cell}");
    }
    partial void SetupCombat(ref bool handled)
    {
        if(!run.StartsWith("fire")){SetupExtra(ref handled);return;}
        handled=true;
        Check(!Ballistics.Unavailable && (Ballistics.Current.GetType().Assembly==typeof(Helicopter).Assembly)!=CE,"correct ammunition backend");
        Check(!CE || Ballistics.Current.Description.Contains("system off")==!Ammo,"CE ammo toggle honored");
        var data=Path.Combine(folder,run+"-gun.txt");
        if(reloaded){
            h=map.listerThings.AllThings.OfType<Helicopter>().Single(x=>x.def.defName=="LS_Kestrel");
            Check(File.ReadAllText(data)==h.GunAt(0).Weapon.ThingID+" "+h.GunAt(1).Weapon.ThingID+" "+h.Context(2).Gun.Weapon.ThingID,"weapon identities survived save");
            Check(h.Airborne && h.Mode==FlightMode.Orbit && h.Automatic(FireGroup.Mounts) && !h.Automatic(FireGroup.Doors),"mode and independently selected fire policy persisted");
            Check(!h.Automatic(FireGroup.Rockets) && h.GunAt(1).Shots==1,"rocket order stays single");
            h.HoldFire();
            Check(!h.Automatic(FireGroup.Mounts) && !h.GunAt(0).Target.IsValid,"cease fire clears automatic and manual orders");
            h.Hold();
            previous=h.GunAt(0).Shots;
            raider=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("Mech_Scyther"),Faction.OfMechanoids);
            var cell=h.Position+new IntVec3(h.Position.x>origin.x?-8:8,0,h.Position.z>origin.z?-7:7);
            GenSpawn.Spawn(raider,cell,map);
            raider.stances.stunner.StunFor(1000,h);
            Write($"AUTO  target={raider} at {cell}, allowed={h.TargetAllowed(raider,false)} hostile={h.HostileTo(raider)} LOS={GenSight.LineOfSight(h.Position,cell,map,true)} threat={raider.ThreatDisabled(h)} active={raider.mindState.Active} ready={h.CanShoot(0)} cache={map.attackTargetsCache.GetPotentialTargetsFor(h).Count} fog={cell.Fogged(map)}");
            h.SetAutomatic(FireGroup.Mounts,true);
            h.SetAutomatic(FireGroup.Rockets,true);
            Check(!h.Automatic(FireGroup.Rockets),"cannot automate rockets");
            phase=7;return;
        }
        Flat(Relative(0,5),54,66);
        foreach(var name in new[]{"Belt","Hammer","Lance","Salvo"}){
            var recipe=DefDatabase<RecipeDef>.GetNamed("Make_LS_"+name);
            var bench=ThingDef.Named(name=="Belt" || name=="Hammer"?"TableMachining":"FabricationBench");
            Check(bench.AllRecipes.Contains(recipe),"craft "+name+" at "+bench);
        }
        if(Ammo){
            foreach(var name in new[]{"MakeAmmo_57mmRocket_HE","MakeAmmo_20x102mmNATO_AP"}){
                var recipe=DefDatabase<RecipeDef>.GetNamed(name);
                Check(DefDatabase<ThingDef>.AllDefsListForReading.Any(d=>d.IsWorkTable && d.AllRecipes.Contains(recipe)),"CE injector enabled "+name);
            }
        }
        h=Make("Kestrel",Relative(-2,0));Crew(h,"pilot");Crew(h,"gunner",true).skills.GetSkill(SkillDefOf.Shooting).Level=17;
        rifleman=Crew(h,"doors",true);
        rifleman.skills.GetSkill(SkillDefOf.Shooting).Level=17;
        rifleman.equipment.DestroyAllEquipment();
        var personal=(ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("Gun_AssaultRifle"));
        rifleman.equipment.AddEquipment(personal);
        Write("RIFLE  "+personal.def.Verbs[0].verbClass+" projectile="+personal.def.Verbs[0].defaultProjectile+" "+string.Join(" ",personal.AllComps.Select(c=>c.GetType().Name)));
        var cannon=Add(h,ThingDef.Named("LS_Lance"));var rockets=Add(h,ThingDef.Named("LS_Salvo"));
        Check(h.Fit(0,cannon) && !h.Fit(1,cannon) && h.Fit(1,rockets),"fit two distinct weapons");
        Check(h.CanShoot(0) && h.CanShoot(1) && h.CanShoot(2),"gunner and rifleman ready");
        Supply(h,0,20);Supply(h,1,1);Supply(h,2,45);
        File.WriteAllText(data,cannon.ThingID+" "+rockets.ThingID+" "+personal.ThingID);
        flanker=Make("Gannet",Relative(-19,-12));Crew(flanker,"pilot");Crew(flanker,"gunner",true);
        var gun=Add(flanker,ThingDef.Named("Gun_AssaultRifle"));
        Check(flanker.Fit(0,gun),"fit a stock assault rifle from cargo");
        Supply(flanker,0,32);
        gunShip=Make("Shrike",Relative(17,-13));Crew(gunShip,"pilot");
        Check(gunShip.Fit(0,Add(gunShip,ThingDef.Named("LS_Belt"))),"fit uncrewed mount");
        Supply(gunShip,0);
        dummy=Wall(-2,16);
        pier=Wall(-21,6);
        Check(h.Lift() && flanker.Lift() && gunShip.Lift(),"three simultaneous takeoffs");
        Check(!h.Fit(0,null),"weapon change locked in flight");
        phase=1;
    }
    partial void RunCombat(int elapsed,ref bool handled)
    {
        if(!run.StartsWith("fire")){RunExtra(elapsed,ref handled);return;}
        handled=true;

        if(!reloaded && (h.GunAt(2).Reloading || flanker.GunAt(0).Reloading))ReloadSeen=true;
        if(phase==1 && h.HoverReady && flanker.HoverReady && gunShip.HoverReady){
            Check(!gunShip.OrderFire(FireGroup.Mounts,Relative(16,3)) && !h.OrderFire(FireGroup.Doors,flanker),"no pilot gunnery or deliberate friendly target");
            if(Ammo || !CE)Check(!h.OrderFire(FireGroup.Rockets,Relative(17,-12)),"avoid friendly blast zone");
            Check(h.Orbit(Relative(-2,16),16),"enter combat orbit");
            Aim(h,FireGroup.Mounts,dummy);
            Aim(h,FireGroup.Doors,dummy);
            Aim(h,FireGroup.Rockets,Relative(18,9));
            Aim(flanker,FireGroup.Mounts,pier);
            phase=2;checkpoint=elapsed;
        }
        if(phase==2 && elapsed-checkpoint>1000){
            Diagnose(h);Diagnose(flanker);
            Check(h.GunAt(0).Shots>0 && h.GunAt(2).Shots>0 && h.Mode==FlightMode.Orbit,"mounted cannon and door rifle fired in moving orbit");
            Check(flanker.GunAt(0).Shots>0,"mounted colony rifle fired");
            Check(gunShip.GunAt(0).Shots==0,"vacant gunner seat did not fire");
            Check(dummy.Destroyed || dummy.HitPoints<dummy.MaxHitPoints,"damage from orbit");
            Check(pier.Destroyed || pier.HitPoints<pier.MaxHitPoints,"damage from hovering colony rifle");
            Check(h.GunAt(1).Shots==1,"one deliberate rocket");
            if(CE)Check(ReloadSeen,"timed magazine reload");
            if(Ammo){
                var mag=Magazine(h,2);
                Check(mag.Reserve+mag.Left+h.GunAt(2).Shots==initialReserve+initialMag,"conserve rifleman ammunition across reloads");
                Check(Magazine(h,0).Reserve+h.GunAt(0).Shots==20,"cannon draws exact ammunition from cargo");
                var f=Magazine(flanker,0);
                Check(f.Reserve+f.Left+flanker.GunAt(0).Shots==32,"mounted colony rifle conserves magazine plus cargo");
            }
            if(Ammo || !CE)Check(Magazine(h,1).Reserve==0 && !h.OrderFire(FireGroup.Rockets,Relative(10,9)),"empty pod cannot fire");
            h.HoldFire();flanker.HoldFire();
            h.SetAutomatic(FireGroup.Mounts,true);
            Reload();return;
        }
        if(phase==7 && (h.GunAt(0).Shots>previous || elapsed>650)){
            Diagnose(h);
            Check(h.GunAt(0).Shots>previous,"automatic fire acquired a hostile mech");
            Check(h.GunAt(1).Shots==1,"automatic fire never spent another rocket");
            h.HoldFire();End("COMPLETE");
        }
    }
    partial void SetupExtra(ref bool handled);
    partial void RunExtra(int elapsed,ref bool handled);
}
