using System;
using System.Linq;
using LowSkies;
using RimWorld;
using Verse;
using Vehicles;
namespace SkyTest;

public sealed partial class Bench
{
    Pawn bystander;
    int firstMagazine;
    IntVec3 FireCell=>Relative(0,19);
    IntVec3 RocketCell=>Relative(18,13);
    int DoorRounds=>Enumerable.Range(1,4).Sum(i=>Magazine(h,i).Left);
    int TotalDoorShots=>Enumerable.Range(1,4).Sum(i=>h.GunAt(i).Shots);
    int CargoRounds=>h.inventory.innerContainer.TotalStackCountOfDef(doorAmmo);
    // Exercise the real magazine accounting without spawning a second
    // firefight on the range. Leave the gun empty for the timed volley.
    void CheckRillSteel()
    {
        var shot=h.Context(0);
        var belt=shot.Gun.Magazine;
        var steel=ThingDefOf.Steel;
        int Stock()=>h.inventory.innerContainer.TotalStackCountOfDef(steel);
        void Consume(int count)
        {
            for(int i=0;i<count;i++)
                if(!belt.Consume(shot,Magazine(h,0)))throw new Exception("Dry Rill on shot "+(i+1));
        }
        float empty=MassUtility.InventoryMass(h);
        Supply(h,0,75);
        Check(Stock()==19 && belt.Reload(shot) && Stock()==0 && Magazine(h,0).Left==75,
            "nineteen steel fill a 75-shot belt");
        Consume(75);
        var spent=Magazine(h,0);
        Check(!spent.CanFire && spent.CanLoad && belt.CanReload(shot) && !belt.CanUnload(shot) &&
            Math.Abs(MassUtility.InventoryMass(h)-empty-steel.BaseMass)<.005f,
            "one paid shot remains after the belt empties, with no refundable steel");
        Check(belt.Reload(shot) && Magazine(h,0).Left==1 && Stock()==0,
            "reload the 76th shot without a new steel item");
        Consume(1);
        Check(!belt.CanReload(shot) && !belt.Unload(shot) && !Magazine(h,0).CanFire &&
            Math.Abs(MassUtility.InventoryMass(h)-empty)<.005f,"no 77th shot or phantom cargo");

        Supply(h,0,8);
        Check(belt.Reload(shot) && Magazine(h,0).Left==8,"two fresh steel for partial unloading");
        Consume(1);
        Check(belt.Unload(shot) && Stock()==1 && !belt.Unload(shot),
            "seven unfired shots refund only one whole steel item");
        Check(belt.Reload(shot) && Stock()==0 && belt.Unload(shot) && Stock()==1 && !belt.Unload(shot),
            "a second reload and unload cannot manufacture steel");
        Check(belt.Reload(shot),"load the returned item");
        Consume(Magazine(h,0).Left);
        Check(Stock()==0 && !belt.CanReload(shot) && h.GunAt(0).Shots==0,
            "timed volley starts with no loose steel, credit or recorded shots");
    }
    partial void SetupMore(ref bool handled)
    {
        if(!run.StartsWith("volley")){SetupFallback(ref handled);return;}
        handled=true;
        Flat(origin,54,49);
        h=Make("Shrike",origin);
        Crew(h,"pilot");Crew(h,"gunner",true);
        Check(h.Fit(0,Add(h,ThingDef.Named("LS_Belt"))),"Rill fitted to Shrike");
        if(!CE)CheckRillSteel();
        Supply(h,0,6);
        for(int i=1;i<=4;i++){
            var shooter=Crew(h,"passenger",true);
            shooter.equipment.DestroyAllEquipment();
            shooter.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("Gun_AssaultRifle")));
            Check(h.CanShoot(i),"occupied door position "+i);
        }
        if(Ammo){
            doorAmmo=Magazine(h,1).Cartridge;
            Add(h,doorAmmo,120);
            firstMagazine=DoorRounds+CargoRounds;
            Check(Enumerable.Range(1,4).All(i=>Magazine(h,i).Cartridge==doorAmmo),"door riflemen can share ammunition in cargo");
            var gun=h.Context(0).Gun;
            var choices=Ballistics.Current.Choices(gun).ToList();
            var alternative=choices.First(c=>c!=Magazine(h,0).Cartridge);
            Check(h.ChooseAmmo(0,alternative) && Magazine(h,0).Reserve==0,"honor a specific, unavailable cartridge");
            Check(!h.ChooseAmmo(0,doorAmmo) && !h.ChooseAmmo(1,alternative),"reject wrong caliber and changing a personal gun");
        }
        gunShip=Make("Kestrel",Relative(18,-7));Crew(gunShip,"pilot");Crew(gunShip,"gunner",true);
        Check(gunShip.Fit(0,Add(gunShip,ThingDef.Named("LS_Salvo"))),"fit rocket pod");
        if(Ammo){
            var choices=Ballistics.Current.Choices(gunShip.Context(0).Gun);
            var heat=choices.SingleOrDefault(x=>x.defName=="Ammo_57mmRocket_HEAT");
            if(heat!=null)Check(gunShip.ChooseAmmo(0,heat) && Magazine(gunShip,0).BlastRadius>0,"recognize secondary explosion on HEAT rounds");
        }
        Supply(gunShip,0,1);
        flanker=Make("Gannet",Relative(-18,-5));
        Crew(flanker,"pilot");Crew(flanker,"gunner",true);
        Check(flanker.Fit(0,Add(flanker,ThingDef.Named("LS_Hammer"))),"heavy Rasp on Gannet");
        Supply(flanker,0,3);
        Check(h.Lift() && flanker.Lift() && gunShip.Lift(),"three armed aircraft ready");
        phase=1;
    }
    partial void RunMore(int elapsed,ref bool handled)
    {
        if(!run.StartsWith("volley")){RunFallback(elapsed,ref handled);return;}
        handled=true;
        if(phase==1 && h.HoverReady && flanker.HoverReady && gunShip.HoverReady){
            if(Ammo){
                Check(!h.OrderFire(FireGroup.Mounts,FireCell),"wrong selected ammo rejects fire");
                Check(h.ChooseAmmo(0,null) && Magazine(h,0).CanLoad,"return to available ammunition for reload");
            }
            Check(!h.OrderFire(FireGroup.Doors,flanker.Position),"reject ground target under a friendly vehicle");
            map.roofGrid.SetRoof(FireCell,RoofDefOf.RoofConstructed);
            Check(!h.OrderFire(FireGroup.Mounts,FireCell),"reject roof over an intended impact");
            map.roofGrid.SetRoof(FireCell,null);
            GizmoTarget(h,"Mount fire",FireCell);
            GizmoTarget(h,"Door fire",FireCell);
            GizmoTarget(flanker,"Mount fire",Relative(-18,10));
            GizmoTarget(gunShip,"Fire rocket",RocketCell);
            Check(h.GunAt(0).Manual && Enumerable.Range(1,4).All(i=>h.GunAt(i).Manual),"all four door stations and mount assigned");
            checkpoint=elapsed;
            phase=2;
        }
        if(phase==2 && elapsed-checkpoint>1100)throw new Exception("Rocket never completed its initial reload.");
        if(phase==2 && !gunShip.GunAt(0).Reloading && gunShip.GunAt(0).Target.IsValid &&
           gunShip.GunAt(0).Remaining>0 && Magazine(gunShip,0).CanFire){
            Check(gunShip.GunAt(0).Shots==0 && Magazine(gunShip,0).CanFire,"pod is loaded before the friendly enters");
            bystander=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            GenSpawn.Spawn(bystander,RocketCell+new IntVec3(1,0,0),map);
            bystander.stances.stunner.StunFor(1800,h);
            phase=3;
        }
        if(phase==3 && elapsed-checkpoint>1150){
            Diagnose(h);Diagnose(flanker);Diagnose(gunShip);
            Check(h.GunAt(0).Shots==6 && flanker.GunAt(0).Shots==3,"one ordered burst each for belt and heavy guns");
            Check(Enumerable.Range(1,4).All(i=>h.GunAt(i).Shots==h.Context(i).Gun.Burst),"all four door positions fire their own bursts");
            Check(gunShip.GunAt(0).Shots==0 && !gunShip.GunAt(0).Target.IsValid && !bystander.Dead,"cancel rocket when a friendly enters the blast area during aim");
            CheckAircraftRounds(gunShip,0,1);CheckAircraftRounds(h,0,6);CheckAircraftRounds(flanker,0,3);
            if(!CE)Check(Magazine(h,0).Left==2 && Magazine(flanker,0).Left==1,
                "two steel each leave two light shots and one heavy shot after the first burst");
            if(Ammo){
                Check(DoorRounds+CargoRounds+TotalDoorShots==firstMagazine,"four rifles conserve shared cargo rounds");
                Check(!Magazine(h,0).CanFire && !Magazine(flanker,0).CanFire,"no belt or heavy ammunition remaining");
            }
            var toggle=h.GetGizmos().OfType<Command_Toggle>().Single(c=>c.defaultLabel=="Auto doors");
            toggle.toggleAction();
            Check(h.Automatic(FireGroup.Doors) && !h.Automatic(FireGroup.Mounts),"independent automatic door control");
            Button(h,"Cease fire");
            Check(!h.Automatic(FireGroup.Doors) && !h.Automatic(FireGroup.Mounts),"cease fire command");
            End("COMPLETE");
        }
    }
    partial void SetupFallback(ref bool handled);
    partial void RunFallback(int elapsed,ref bool handled);
}
