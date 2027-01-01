using System;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using UnityEngine;
using Vehicles;
using Vehicles.Rendering;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    Thing disappearingAmmo;
    Command_TargeterCooldownAction[] Cards=>h.GetGizmos().OfType<Command_TargeterCooldownAction>().ToArray();
    void ReserveGear(int amount,bool confirm)
    {
        if(!confirm){
            var card=Cards.Single();
            Check(card.vehicle==h && card.turret.shellCount==30 && card.turret.loadedAmmo==firstType &&
                card.turret.SubGizmos.Count()==4 && Mathf.Abs(card.GetWidth(1000)-208.333f)<.01f,
                "same VF turret command, four stock controls and width as Tango");
            Traverse.Create(card.turret).Method("Target",0,firstType).GetValue();
        }
        var dialog=Find.WindowStack.Windows.OfType<Dialog_Slider>().Single();
        var reserved=h.AmmoTarget(firstType);
        Check(dialog.from==0 && dialog.to==Mathf.RoundToInt(h.GetStatValue(VehicleStatDefOf.CargoCapacity)/
            firstType.GetStatValueAbstract(StatDefOf.Mass)) && dialog.roundTo==5 &&
            Traverse.Create(dialog).Field("curValue").GetValue<int>()==reserved && dialog.textGetter(100).Contains("100"),
            "VF slider follows payload, stock increments and the current spare quantity");
        if(!confirm)return;
        dialog.Close(false);
        Traverse.Create(dialog).Field("confirmAction").GetValue<Action<int>>()(amount);
        Check(h.AmmoTarget(firstType)==amount,"gear stores the spare quantity directly");
    }
    float parkedWidth;
    Action pairedAction;
    void SetupUnmeteredPair()
    {
        Flat(origin,64,68);HoldBystanders();GuideLight();
        Check(!CE,"ordinary vanilla rifles have no magazine");
        h=Make("Kestrel",origin,Rot4.East);
        Crew(h,"pilot");Crew(h,"gunner",true);
        var rifle=ThingDef.Named("Gun_AssaultRifle");
        for(int i=0;i<2;i++)Check(h.Fit(i,Add(h,rifle)) && Magazine(h,i).Capacity==0 &&
            Magazine(h,i).Cartridge==null,"fit an unmetered rifle on side "+i);
        var cards=Cards;
        Check(cards.Length==2 && cards.All(c=>c.turret.SubGizmos.Count()==2),
            "no unused ammunition controls on unmetered rifles while parked");
        parkedWidth=cards[0].GetWidth(UI.screenWidth);
        ShowActions(h);
        Check(h.Lift(),"take off for paired targeting");
        phase=1;
    }
    void RunUnmeteredPair()
    {
        if(phase==1 && h.HoverReady){
            var card=Cards[0];
            Check(card.turret.SubGizmos.Count()==3 && card.GetWidth(UI.screenWidth)>parkedWidth,
                "paired order appears on the unmetered card in flight");
            var menuButton=card.turret.SubGizmos.First();
            Check(menuButton.canClick(),"paired menu enabled");
            menuButton.onClick();
            var menu=Find.WindowStack.FloatMenu;
            var option=Traverse.Create(menu).Field("options").GetValue<System.Collections.Generic.List<FloatMenuOption>>().Single();
            Check(option.Label.StartsWith("Target with both mounts") && !option.Disabled,"paired order in the menu");
            pairedAction=option.action;menu.Close(false);
            pairedAction();
            var aim=new LocalTargetInfo(Relative(0,20));
            Check(Find.Targeter.IsTargeting && Traverse.Create(Find.Targeter).Field("targetValidator")
                .GetValue<Func<LocalTargetInfo,bool>>()(aim),"accept a safe target for both mounts");
            Find.Targeter.StopTargeting();
            Check(h.GunAt(0).Manual && h.GunAt(1).Manual,"one order aims both ordinary rifles");
            h.HoldFire();
            Check(h.LandAt(origin,Rot4.East),"land with both mounts intact");
            phase=2;return;
        }
        if(phase==2 && !h.Airborne){
            Check(Cards[0].GetWidth(UI.screenWidth)==parkedWidth,"parked width restored after landing");
            Check(h.Fit(1,null),"remove the other rifle");
            pairedAction();
            Check(!Find.Targeter.IsTargeting && !h.GunAt(0).Target.IsValid,"stale paired menu action is ignored");
            End("COMPLETE");
        }
    }
    void SetupReserve()
    {
        if(reloaded){
            h=map.listerThings.AllThings.OfType<Helicopter>().Single();
            origin=h.Position;firstType=h.GunAt(0).Cartridge;
            armorer=map.mapPawns.FreeColonistsSpawned.First(p=>p is not VehiclePawn && p.Drafted && p.Position.InHorDistOf(origin,16));
            Check(h.GunAt(0).Reloading && h.GunAt(0).Remaining>0 &&
                h.AmmoTarget(firstType)==100 && SpareCount(firstType)==130 && Magazine(h,0).Left==0,
                "saved manual reload resumes before any rounds change hands");
            phase=7;return;
        }
        Flat(origin,64,68);HoldBystanders();GuideLight();
        Check(!CE || Ammo,"reserve test uses physical ammunition");
        h=Make("Kestrel",origin,Rot4.East);
        var weapon=ThingDef.Named(CE?"Gun_AssaultRifle":"LS_Lance");
        Crew(h,"pilot");Crew(h,"gunner",true);
        Check(h.Fit(0,Add(h,weapon)),"first mount fitted");
        firstType=Magazine(h,0).Cartridge;
        Check(h.AmmoTarget(firstType)==60 && h.TopUpAtHome && h.ChooseAmmo(0,firstType),
            "new gun starts with two spare magazines for one type");
        foreach(var item in map.listerThings.ThingsOfDef(firstType).ToList())item.SetForbidden(true,false);
        Add(h,firstType,70);
        PrimeTestGun(h,0);
        Check(Magazine(h,0).Left==30 && SpareCount(firstType)==40,"start with 30 loaded and 40 spare");
        SpawnArmorer();
        CameraAt(origin,11f);ShowActions(h);
        ReserveGear(100,false);
        frames=0;phase=1;
    }
    void RunReserve()
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        if(phase==1){
            if(++frames==6)Capture("gear");
            if(frames==11){
                ReserveGear(100,true);
                Check(ToLoad(firstType)==0,"a shortage creates no empty cargo order");
                Check(InspectPaneUtility.OpenTab(typeof(ITab_Vehicle_Passengers)) is ITab_Vehicle_Passengers,
                    "the same Pawns tab is available before takeoff");
            }
            if(frames<18)return;
            Capture("parked-pawns");
            checkpoint=clock.TicksGame;phase=2;
        }
        for(int i=0;i<16;i++){
            clock.DoSingleTick();
            int now=clock.TicksGame;
            ObserveHauls();
            if(phase==2 && now>=checkpoint+510){
                Check(h.cargoToLoad.Count==0 && !h.Airborne,"nothing ordered while stock is unavailable");
                disappearingAmmo=PutRounds(firstType,19,-3);phase=3;
            }
            if(phase==3 && h.cargoToLoad.Count>0){
                Check(ToLoad(firstType)==19 && h.RequestAmmo()==0,
                    "stock appearing after landing creates exactly one partial order");
                disappearingAmmo.Destroy();phase=4;
            }
            if(phase==4 && h.cargoToLoad.Count==0){
                Check(!map.GetComponent<VehicleReservationManager>().VehicleListed(h,ReservationType.LoadVehicle),
                    "lost supply stack frees the obsolete VF manifest");
                PutRounds(firstType,60,2);phase=5;
            }
            if(phase==5 && h.cargoToLoad.Count>0){
                Check(ToLoad(firstType)==60,"replacement stock brings the loose quantity to 100");
                CancelLoading();checkpoint=now;phase=6;
            }
            if(phase==6 && now>=checkpoint+650){
                Check(h.cargoToLoad.Count==0 && SpareCount(firstType)==40,"a cancelled order stays cancelled over multiple checks");
                ReserveGear(100,false);ReserveGear(100,true);
                Check(ToLoad(firstType)==60,"confirming the slider resumes automatic deliveries");
                AssignArmorer();phase=61;
            }
            if(phase==61 && h.cargoToLoad.Count==0){
                Check(haulJobIDs.Count>0 && SpareCount(firstType)==100 && Magazine(h,0).Left==30 &&
                    h.RequestAmmo()==0,"VF hauler finished with exactly 100 spares plus 30 loaded");
                armorer.drafter.Drafted=true;
                var card=Cards.Single();
                var unload=card.turret.SubGizmos.First();
                Check(unload.canClick(),"loaded ammo icon can unload the chamber");
                unload.onClick();
                Check(SpareCount(firstType)==130 && Magazine(h,0).Left==0 && !h.GunAt(0).Reloading,
                    "unload returns exact rounds without immediately drawing them back");
                GunMenu(h,0,"Reload  ");
                Check(h.GunAt(0).Reloading && h.GunAt(0).Remaining>0,"VF reload icon starts a real timed reload");
                for(int n=h.GunAt(0).Remaining/2;n>0;n--)clock.DoSingleTick();
                Reload();return;
            }
            if(phase==7 && !h.GunAt(0).Reloading){
                Check(SpareCount(firstType)==100 && Magazine(h,0).Left==30,"manual reload restores 30 without extra deliveries");
                Check(h.Fit(1,Add(h,h.Context(0).Gun.WeaponDef)) && h.ChooseAmmo(1,firstType) &&
                    h.AmmoTarget(firstType)==100 && Cards.Length==2,"two identical guns share one explicit quantity");
                var extra=ThingMaker.MakeThing(firstType);
                Check(h.AddOrTransfer(extra)==1 && h.GunAt(1).Reloading && !h.GunAt(0).Reloading,
                    "VF CargoAdded starts only the empty manned mount");
                phase=8;
            }
            if(phase==8 && !h.GunAt(1).Reloading){
                Check(SpareCount(firstType)==71 && Magazine(h,1).Left==30 && Magazine(h,0).Left==30,
                    "only one additional magazine leaves cargo");
                PutRounds(firstType,29,-5);phase=9;
            }
            if(phase==9 && h.cargoToLoad.Count!=0){
                Check(ToLoad(firstType)==29 && h.RequestAmmo()==0,"shared reserve replenishes after an empty gun reloads");
                CancelLoading();
                Check(h.Lift(),"cancel permits immediate takeoff");
                phase=10;
            }
            if(phase==10 && h.HoverReady){
                InspectAircrew(h);
                var cards=Cards;
                Check(cards.Length==2 && cards[0].turret!=cards[1].turret && !cards[0].GroupsWith(cards[1]),
                    "one independent VF card per mount in flight");
                cards[0].turret.SubGizmos.Last().onClick();
                Check(Cards[0].turret.AutoTarget && !Cards[1].turret.AutoTarget && h.Automatic(FireGroup.Mounts),
                    "left automatic targeting leaves right mount manual");
                var aim=new LocalTargetInfo(Relative(0,20));
                cards[1].FireTurrets();
                var target=Traverse.Create(Find.Targeter);
                Check(Find.Targeter.IsTargeting && target.Field("targetValidator").GetValue<Func<LocalTargetInfo,bool>>()(aim),
                    "right card validates through the airborne targeter");
                Find.Targeter.StopTargeting();
                Check(h.GunAt(1).Manual && !h.GunAt(0).Target.IsValid,"manual target applies only to the clicked mount");
                Cards[1].turret.SetTarget(LocalTargetInfo.Invalid);
                Check(!h.GunAt(1).Target.IsValid && Cards[0].turret.AutoTarget,
                    "VF halt stops only the selected mount");
                h.HoldFire();
                Check(!Cards[0].turret.AutoTarget && !Cards[1].turret.AutoTarget,"cease fire clears all mount toggles");
                phase=11;frames=0;
                return;
            }
            if(phase==11){
                if(++frames==6)Capture("pawns");
                if(frames==9)Check(InspectPaneUtility.OpenTab(typeof(ITab_Vehicle_Cargo)) is ITab_Vehicle_Cargo,
                    "native Cargo tab opens while airborne");
                if(frames==16)Capture("cargo");
                if(frames>=20)End("COMPLETE");
                return;
            }
        }
    }
}
