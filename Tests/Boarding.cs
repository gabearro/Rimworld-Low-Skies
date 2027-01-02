using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using Verse;
using Vehicles;

namespace SkyTest;

// Ground-to-air smoke test using normal VF menu options and real pawn jobs.
public sealed partial class Bench
{
    Pawn[] boarders;
    readonly string[] seats={"pilot","gunner","passenger"};
    int boarding;
    void AssignSeat()
    {
        var pawn=boarders[boarding];
        var role=h.GetHandler(seats[boarding]).role;
        var options=h.GetFloatMenuOptions(pawn).ToList();
        Write("BOARD  "+seats[boarding]+" "+string.Join(" | ",options.Select(o=>o.Label)));
        var seat=options.FirstOrDefault(o=>o.Label.IndexOf(role.label,StringComparison.OrdinalIgnoreCase)>=0);
        Check(seat!=null && !seat.Disabled,"can pick "+seats[boarding]+" in the VF menu");
        seat.action();
        Write("BOARD ORDER  "+pawn+" spawned="+pawn.Spawned+" job="+pawn.CurJobDef+" aboard="+h.GetHandler(seats[boarding]).thingOwner.Contains(pawn));
    }
    void SetupBoard(ref bool handled)
    {
        if(!run.StartsWith("board")){SetupWash(ref handled);return;}
        handled=true;
        Flat(origin,54,46);
        h=Make("Kestrel",origin,Rot4.East);
        boarders=seats.Select((key,i)=>{
            Pawn pawn;
            while(true){
                pawn=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
                if(!pawn.WorkTagIsDisabled(WorkTags.ManualDumb|WorkTags.Violent) &&
                   h.GetHandler(key).CanOperateRole(pawn) && h.IdeoAllowsBoarding(pawn))break;
                pawn.Destroy();
            }
            GenSpawn.Spawn(pawn,Relative(-10,6-i*2),map);
            pawn.drafter.Drafted=true;
            return pawn;
        }).ToArray();
        rifleman=boarders[2];rifleman.equipment.DestroyAllEquipment();
        rifleman.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("Gun_AssaultRifle")));
        stock=ThingMaker.MakeThing(ThingDef.Named("LS_Belt"));
        GenSpawn.Spawn(stock,Relative(-7,1),map);
        map.areaManager.Home[stock.Position]=true;
        map.areaManager.Home[h.Position]=true;
        CameraAt(origin);phase=1;
    }
    void RunBoard(int elapsed,ref bool handled)
    {
        if(!run.StartsWith("board")){RunWash(elapsed,ref handled);return;}
        handled=true;
        if(phase==1 && elapsed>18){
            AssignSeat();phase=2;return;
        }
        if(phase==2 && !boarders[boarding].Spawned){
            Check(h.GetHandler(seats[boarding]).thingOwner.Contains(boarders[boarding]),"boarded intended seat by walking "+seats[boarding]);
            if(++boarding<2){AssignSeat();return;}
            Button(h,"Load cargo");frames=0;phase=3;return;
        }
        if(phase==3 && ++frames>4){
            var dialog=Find.WindowStack.Windows.OfType<Dialog_LoadCargo>().Single();
            var view=Traverse.Create(dialog);
            var items=view.Field("transferables").GetValue<List<TransferableOneWay>>();
            var cargo=items.FirstOrDefault(t=>t.things.Contains(stock));
            Check(cargo!=null,"VF lists an aircraft weapon as loadable cargo");
            cargo.AdjustTo(1);view.Method("CountToTransferChanged").GetValue();view.Method("Accept").GetValue();
            Check(h.LiftProblem()!=null && h.cargoToLoad.Count==1,"do not leave the loader at the pad");
            rifleman.drafter.Drafted=false;
            var job=new WorkGiver_PackVehicle().JobOnThing(rifleman,h,true);
            Check(job!=null && rifleman.jobs.TryTakeOrderedJob(job),"start VF weapon loading job");
            phase=4;return;
        }
        if(phase==4 && h.inventory.innerContainer.Contains(stock)){
            Check(h.cargoToLoad.Count==0 && !stock.Spawned,"VF loaded the original gun");
            rifleman.drafter.Drafted=true;
            AssignSeat();phase=5;return;
        }
        if(phase==5 && !rifleman.Spawned){
            Check(h.GetHandler("passenger").thingOwner.Contains(rifleman),"armed rider uses the passenger option");
            Button(h,"Fit weapons");frames=0;phase=6;return;
        }
        if(phase==6 && ++frames>4){
            var panel=Find.WindowStack.Windows.Single(x=>x.GetType().Name=="FlightPanel");
            Traverse.Create(panel).Method("FitMenu",0).GetValue();
            var menu=Find.WindowStack.Windows.OfType<FloatMenu>().Last();
            var opts=Traverse.Create(menu).Field("options").GetValue<List<FloatMenuOption>>();
            var choice=opts.Single(x=>x.Label.IndexOf("Rill",StringComparison.OrdinalIgnoreCase)>=0);
            Check(!choice.Disabled,"fit menu accepts a gun loaded by a pawn");choice.action();
            menu.Close(false);panel.Close(false);
            Check(h.GunAt(0).Weapon==stock,"same gun moved from floor to cargo to active mount");
            Check(h.Context(0).Shooter==boarders[1] && h.Context(2).Shooter==rifleman,"VF crew assigned to both weapon types");
            SwitchEngine(h);phase=7;return;
        }
        if(phase==7 && h.HoverReady){
            var who=map.mapPawns.FreeColonistsSpawned.First();
            Check(!h.GetFloatMenuOptions(who).Any(),"hide boarding menus in flight");
            Check(h.HasGun(FireGroup.Mounts) && h.HasGun(FireGroup.Doors),"both fire groups available");
            Check(h.LandAt(origin,Rot4.East),"land after loading via the UI");phase=8;
        }
        if(phase==8 && !h.Airborne){
            h.DisembarkAll();
            Check(boarders.All(p=>p.Spawned && p.Map==map) && rifleman.equipment.Primary!=null,"real crew disembarks with equipment");
            End("COMPLETE");
        }
    }
}
