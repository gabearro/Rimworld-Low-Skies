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
    partial void SetupMore(ref bool handled)
    {
        if(!run.StartsWith("volley")){SetupFallback(ref handled);return;}
        handled=true;
        Flat(origin,54,49);
        h=Make("Shrike",origin);
        Crew(h,"pilot");Crew(h,"gunner",true);
        Check(h.Fit(0,Add(h,ThingDef.Named("LS_Belt"))),"Rill fitted to Shrike");
        Supply(h,0,6);
        for(int i=1;i<=4;i++){
            var shooter=Crew(h,"doors",true);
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
                Check(h.ChooseAmmo(0,null) && Magazine(h,0).CanFire,"return to available ammunition");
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
        if(phase==2 && elapsed-checkpoint>14){
            bystander=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            GenSpawn.Spawn(bystander,RocketCell+new IntVec3(1,0,0),map);
            bystander.stances.stunner.StunFor(1000,h);
            phase=3;
        }
        if(phase==3 && elapsed-checkpoint>700){
            Diagnose(h);Diagnose(flanker);Diagnose(gunShip);
            Check(h.GunAt(0).Shots==6 && flanker.GunAt(0).Shots==3,"one ordered burst each for belt and heavy guns");
            Check(Enumerable.Range(1,4).All(i=>h.GunAt(i).Shots==h.Context(i).Gun.Burst),"all four door positions fire their own bursts");
            Check(gunShip.GunAt(0).Shots==0 && !gunShip.GunAt(0).Target.IsValid && !bystander.Dead,"cancel rocket when a friendly enters the blast area during aim");
            if(Ammo || !CE)Check(Magazine(gunShip,0).Reserve==1,"safety cancellation did not consume a rocket");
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
