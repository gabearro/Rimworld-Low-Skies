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
    bool ReloadSeen,cannonReloadSeen,podReloadSeen;
    Helicopter flanker,gunShip;
    IntVec3 Relative(int x,int z)=>origin+new IntVec3(x,0,z);
    Thing Add(Pawn p,ThingDef def,int count=1)
    {
        var item=ThingMaker.MakeThing(def);item.stackCount=count;
        if(!p.inventory.innerContainer.TryAdd(item,false))throw new Exception("Could not load "+item);
        return item;
    }
    // Aircraft quantities are shots. Supply physical items only, leaving
    // both loading and timing to the gun unless a test explicitly preloads.
    void Supply(Helicopter craft,int slot,int count=36)
    {
        var s=craft.Context(slot);
        if(s.Gun==null)throw new Exception("No gun for "+craft.def+" #"+slot);
        var feed=Ballistics.Current.Inspect(s);
        Write("FEED  "+s.Gun.WeaponDef+" => "+feed.Projectile+" "+feed.Summary);
        if(s.Gun.BuiltIn!=null){
            var (capacity,ticks,perItem)=s.Gun.WeaponDef.defName switch{
                "LS_Belt"=>(CE?200:75,CE?468:144,CE?1:4),
                "LS_Hammer"=>(CE?100:50,CE?468:144,CE?1:2),
                "LS_Lance"=>(CE?50:30,CE?468:210,1),
                "LS_Salvo"=>(CE?12:16,CE?432:732,1),
                _=>throw new Exception("Unknown aircraft gun "+s.Gun.WeaponDef)
            };
            int perShot=!CE && feed.Cartridge==ThingDefOf.Chemfuel?10:1;
            Check(feed.Capacity==capacity && feed.ReloadTicks==ticks && feed.UnitsPerItem==perItem &&
                feed.ItemsPerShot==perShot,"aircraft magazine, timer and item conversion for "+s.Gun.WeaponDef);
            if(!CE)Check(feed.Cartridge==(s.Gun.Rocket?s.Preferred??ThingDefOf.Chemfuel:ThingDefOf.Steel),
                "vanilla hardpoint uses steel, chemfuel or the selected legacy shell");
            count=(count+perItem-1)/perItem*perShot;
        }
        if(Ammo || (!CE && s.Gun.BuiltIn!=null)){
            Check(feed.Cartridge!=null,"ammunition required on "+s.Gun.WeaponDef+" ("+feed.Cartridge+")");
            if(s.Door){doorAmmo=feed.Cartridge;initialMag=feed.Left;initialReserve=feed.Reserve+count;}
            while(count>0){
                int stack=Math.Min(count,feed.Cartridge.stackLimit);
                Add(s.Door?s.Shooter:craft,feed.Cartridge,stack);
                count-=stack;
            }
        }
        else Check(feed.Reserve==-1 && feed.Cartridge==null,"no loose ammunition required on "+s.Gun.WeaponDef);
    }
    void PrimeTestGun(Helicopter craft,int slot)
    {
        var shot=craft.Context(slot);
        var feed=Ballistics.Current.Inspect(shot);
        if(feed.CanLoad)Check(Ballistics.Current.Reload(shot,feed),"load test gun from its actual supplies");
        Check(Magazine(craft,slot).CanFire,"gun ready after preloading "+slot);
    }
    // For these tests each aircraft gun has its own cargo type. Count the
    // physical stacks rather than deriving a second copy from Feed.Reserve.
    void CheckAircraftRounds(Helicopter craft,int slot,int issued)
    {
        var feed=Magazine(craft,slot);
        int shots=craft.GunAt(slot).Shots;
        if(CE && !Ammo){
            Check(feed.Cartridge==null && feed.Reserve==-1 && feed.Left+shots==feed.Capacity,
                "CE ammo off uses one timed magazine without consuming cargo");
            return;
        }
        var ammo=feed.Loaded??feed.Cartridge;
        int loose=craft.inventory.innerContainer.TotalStackCountOfDef(ammo);
        int supplied=(issued+feed.UnitsPerItem-1)/feed.UnitsPerItem*feed.UnitsPerItem;
        Check(loose==feed.Reserve && loose%feed.ItemsPerShot==0 &&
            loose/feed.ItemsPerShot*feed.UnitsPerItem+feed.Left+shots==supplied,
            $"conserved {ammo} on {craft.def} slot {slot}, cargo {loose}, loaded {feed.Left}, fired {shots}");
    }
    void ObserveInitialLoad(int slot,int issued,ref bool observed)
    {
        var station=h.GunAt(slot);
        if(observed || !station.Reloading || station.Remaining<=0)return;
        var feed=Magazine(h,slot);
        Check(station.Shots==0 && feed.Left==0 && station.Remaining<=feed.ReloadTicks &&
            (feed.Reserve<0 || feed.Reserve==issued*feed.ItemsPerShot),
            "reload timer started before any cargo was spent on slot "+slot);
        observed=true;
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
            CheckAircraftRounds(h,0,20);CheckAircraftRounds(h,1,1);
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
            var recipe=AircraftRecipe(name);
            Check(recipe.defName=="Make_LS_"+name && !recipe.AllRecipeUsers.Any(),
                "older "+name+" bills resolve without offering a separate weapon recipe");
        }
        if(Ammo){
            foreach(var name in new[]{"MakeAmmo_57mmRocket_HE","MakeAmmo_20x102mmNATO_AP"}){
                var recipe=DefDatabase<RecipeDef>.GetNamed(name);
                Check(DefDatabase<ThingDef>.AllDefsListForReading.Any(d=>d.IsWorkTable && d.AllRecipes.Contains(recipe)),"CE injector enabled "+name);
            }
        }
        h=Make("Kestrel",Relative(-2,0));Crew(h,"pilot");Crew(h,"gunner",true).skills.GetSkill(SkillDefOf.Shooting).Level=17;
        rifleman=Crew(h,"passenger",true);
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
            // The pod may finish reloading anywhere on this circuit. The
            // mark stays 15–25 cells away, outside its 13-cell minimum.
            Check(h.Orbit(Relative(-2,16),20),"enter combat orbit");
            Aim(h,FireGroup.Mounts,dummy);
            Aim(h,FireGroup.Doors,dummy);
            Aim(h,FireGroup.Rockets,Relative(3,16));
            Aim(flanker,FireGroup.Mounts,pier);
            phase=2;checkpoint=elapsed;
        }
        if(phase==2){
            ObserveInitialLoad(0,20,ref cannonReloadSeen);
            ObserveInitialLoad(1,1,ref podReloadSeen);
        }
        if(phase==2 && elapsed-checkpoint>1150){
            Diagnose(h);Diagnose(flanker);
            Check(h.GunAt(0).Shots>0 && h.GunAt(2).Shots>0 && h.Mode==FlightMode.Orbit,"mounted cannon and door rifle fired in moving orbit");
            Check(flanker.GunAt(0).Shots>0,"mounted colony rifle fired");
            Check(gunShip.GunAt(0).Shots==0,"vacant gunner seat did not fire");
            Check(dummy.Destroyed || dummy.HitPoints<dummy.MaxHitPoints,"damage from orbit");
            Check(pier.Destroyed || pier.HitPoints<pier.MaxHitPoints,"damage from hovering colony rifle");
            Check(h.GunAt(1).Shots==1,"one deliberate rocket");
            if(CE)Check(ReloadSeen,"timed colony gun reload");
            Check(cannonReloadSeen && podReloadSeen,"both aircraft weapons observed reloading before firing");
            CheckAircraftRounds(h,0,20);CheckAircraftRounds(h,1,1);
            if(Ammo){
                var mag=Magazine(h,2);
                Check(mag.Reserve+mag.Left+h.GunAt(2).Shots==initialReserve+initialMag,"conserve rifleman ammunition across reloads");
                var f=Magazine(flanker,0);
                Check(f.Reserve+f.Left+flanker.GunAt(0).Shots==32,"mounted colony rifle conserves magazine plus cargo");
            }
            if(Ammo || !CE)Check(Magazine(h,1).Left==0 && Magazine(h,1).Reserve==0 &&
                !h.OrderFire(FireGroup.Rockets,Relative(3,16)),"empty pod cannot fire at the same in-range mark");
            h.HoldFire();flanker.HoldFire();
            h.SetAutomatic(FireGroup.Mounts,true);
            Reload();return;
        }
        if(phase==7 && (h.GunAt(0).Shots>previous || elapsed>650)){
            Diagnose(h);
            Check(h.GunAt(0).Shots>previous,"automatic fire acquired a hostile mech");
            Check(h.GunAt(1).Shots==1,"automatic fire never spent another rocket");
            CheckAircraftRounds(h,0,20);CheckAircraftRounds(h,1,1);
            h.HoldFire();End("COMPLETE");
        }
    }
    partial void SetupExtra(ref bool handled);
    partial void RunExtra(int elapsed,ref bool handled);
}
