using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using LowSkies;
using RimWorld;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    ThingDef firstType,secondType;
    Window StationPanel=>Find.WindowStack.Windows.Single(x=>x.GetType().Name=="FlightPanel");
    Window AmmoPicker=>Find.WindowStack.Windows.Single(x=>x.GetType().Name=="AmmunitionWindow");
    int Loose(ThingDef t)=>h.inventory.innerContainer.TotalStackCountOfDef(t);
    int InMagazine(int slot,ThingDef round){
        var feed=Magazine(h,slot);
        return feed.Loaded==round?feed.Left:0;
    }
    int Account(ThingDef d)=>Loose(d)+InMagazine(0,d)+InMagazine(1,d);
    void SetupMountSwitch()
    {
        if(!reloaded && run.Contains("replay"))
            throw new InvalidOperationException("The legacy fixture must load before any new aircraft are created.");
        if(reloaded){
            h=map.listerThings.AllThings.OfType<Helicopter>().Single();
            Check(h.HoverReady && h.GunAt(0).Reloading && h.GunAt(0).Remaining>0,"timed magazine swap survived reload");
            firstType=h.GunAt(0).Cartridge;secondType=h.GunAt(1).Cartridge;
            if(run.Contains("replay")){
                Check(h.TopUpAtHome && h.AmmoTarget(firstType)==0 && h.AmmoTarget(secondType)==0 &&
                    h.cargoToLoad.NullOrEmpty(),"replayed aircraft has no implicit ammunition demand");
                var dlg=NewSupply(h);
                Check(SupplyRow(dlg,firstType).Field("Aboard").GetValue<int>()==Account(firstType) &&
                    SupplyRow(dlg,secondType).Field("Aboard").GetValue<int>()==Account(secondType),
                    "partly loaded magazines and cargo grouped correctly during an existing reload");
                ApplyGoals(h,firstType,50,secondType,20);
                Check(h.GunAt(0).Reloading && h.GunAt(0).Remaining>0 && h.RequestAmmo()==0,
                    "setting targets preserves a reload already running in flight");
            }
            string[] old=File.ReadAllLines(Path.Combine(folder,run+"-chambers.txt"));
            Check(firstType?.defName==old[0] && secondType?.defName==old[1] &&
                h.Context(0).Gun.Weapon.ThingID==old[2] && h.Context(1).Gun.Weapon.ThingID==old[3],
                "gun identities and separate left and right choices survive reload");
            Check(Account(firstType)==21 && Account(secondType)==11 && InMagazine(0,secondType)==11 &&
                InMagazine(1,firstType)==9 && Loose(secondType)==0,"reloading alone moves no cartridges");
            phase=4;return;
        }
        Flat(origin,56,66);
        h=Make("Kestrel",origin);
        Crew(h,"pilot");Crew(h,"gunner",true);
        var rifle=ThingDef.Named("Gun_AssaultRifle");
        var one=Add(h,rifle);
        var two=Add(h,rifle);
        Check(h.Fit(0,one) && h.Fit(1,two) && h.Context(0).Gun.Weapon!=h.Context(1).Gun.Weapon,"matching guns on independent wings");
        var options=Ballistics.Current.Choices(h.Context(0).Gun).ToList();
        if(!Ammo){
            Check(options.Count==0 && !h.ChooseAmmo(0,ThingDefOf.Steel),"no false caliber menu with ammo off");
            Check(h.Lift(),"lift with both rifles");
            phase=7;return;
        }
        Check(options.Count>=2 && options.Count==options.Distinct().Count(),"per-weapon CE list without duplicate entries");
        firstType=options[0];secondType=options[1];
        Write("ROUNDS  "+string.Join(" ",options.Select(x=>x.defName)));
        Check(h.ChooseAmmo(0,firstType) && h.ChooseAmmo(1,secondType),"choose different cartridge types");
        Check(!h.ChooseAmmo(0,ThingDefOf.Steel) && !h.ChooseAmmo(-1,firstType) && !h.ChooseAmmo(h.MountCount,firstType) &&
            h.GunAt(0).Cartridge==firstType,"reject invalid choice and invalid slots");
        var initial=Magazine(h,0);
        Check(initial.Capacity>=12 && initial.Left==0 && initial.PerShot==1,"empty CE rifle magazine");
        Add(h,firstType,9);
        Check(Ballistics.Current.Reload(h.Context(0),Magazine(h,0)) && InMagazine(0,firstType)==9 &&
            Loose(firstType)==0,"load the real magazine from the hold");
        Check(h.ChooseAmmo(0,secondType) && Magazine(h,0).Switching && !Magazine(h,0).CanFire &&
            !Magazine(h,0).CanLoad && !Ballistics.Current.Reload(h.Context(0),Magazine(h,0)),
            "dry preference blocks old rounds without discarding them");
        Check(InMagazine(0,firstType)==9 && h.ChooseAmmo(0,null) && Magazine(h,0).CanFire && Magazine(h,0).Cartridge==firstType,
            "automatic selection uses the existing magazine");
        Check(h.ChooseAmmo(0,secondType),"request immediate change on next reload");
        Add(h,secondType,11);
        var rival=Magazine(h,1);
        Check(rival.CanLoad && Magazine(h,0).CanLoad,"both crews see one last stack");
        Check(Ballistics.Current.Reload(h.Context(0),Magazine(h,0)) && !Ballistics.Current.Reload(h.Context(1),rival),
            "second wing cannot spend the same stack");
        Check(InMagazine(0,secondType)==11 && Loose(firstType)==9 && Account(firstType)==9 &&
            Account(secondType)==11,"every original round returns to the aircraft");
        Check(h.ChooseAmmo(1,firstType) && Ballistics.Current.Reload(h.Context(1),Magazine(h,1)) &&
            InMagazine(1,firstType)==9,"other wing uses the returned rounds");
        Check(h.ChooseAmmo(1,secondType),"pin the dry type on the right wing");
        Add(h,firstType,12);
        CameraAt(origin+IntVec3.West*6,10.5f);
        Button(h,"Fit weapons");
        phase=1;
    }
    void RunMountSwitch()
    {
        if(phase==1){
            Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
            frames++;
            if(frames==5)Traverse.Create(StationPanel).Method("AmmoMenu",0).GetValue();
            if(frames==14)Capture("choices");
            if(frames==18){
                var options=Traverse.Create(AmmoPicker).Field("rounds").GetValue<List<ThingDef>>();
                Check(ExpectedAmmo(h.GunAt(0).Weapon).SetEquals(options),"open the real picker with the complete caliber list");
                Traverse.Create(AmmoPicker).Method("Pick",firstType).GetValue();
                Check(h.GunAt(0).Cartridge==firstType && h.GunAt(1).Cartridge==secondType &&
                    !Find.WindowStack.Windows.Any(w=>w.GetType().Name=="AmmunitionWindow"),"select left without disturbing right");
            }
            if(frames==25)Capture("panel");
            if(frames==30){
                StationPanel.Close();
                Check(h.Lift(),"take off with different magazine and preferred reserve");
                phase=2;
            }
            return;
        }
        if(phase==2 && h.HoverReady){
            Check(h.OrderFire(FireGroup.Mounts,Relative(0,14)) && !h.GunAt(1).Target.IsValid,"only left can engage the order");
            phase=3;
        }
        if(phase==3 && h.GunAt(0).Reloading){
            Check(h.GunAt(0).Remaining>0 && InMagazine(0,secondType)==11 && Loose(firstType)==12,"reload takes time and does not debit early");
            File.WriteAllLines(Path.Combine(folder,run+"-chambers.txt"),new[]{firstType.defName,secondType.defName,
                h.GunAt(0).Weapon.ThingID,h.GunAt(1).Weapon.ThingID});
            Reload();return;
        }
        if(phase==4 && h.GunAt(0).Shots>0){
            h.HoldFire();
            Check(Magazine(h,0).Loaded==firstType && h.GunAt(1).Shots==0 && Loose(secondType)==11 &&
                Account(firstType)+h.GunAt(0).Shots==21 && Account(secondType)==11,"selected rounds only after the exchange, exact balance");
            Check(h.OrderFire(FireGroup.Mounts,Relative(0,14)) && h.GunAt(0).Target.IsValid,"second order in flight");
            Button(h,"Crew panel");
            frames=0;phase=9;return;
        }
        if(phase==9){
            Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
            frames++;
            if(frames==4)Traverse.Create(StationPanel).Method("AmmoMenu",0).GetValue();
            if(frames==11)Capture("airborne");
            if(frames==15){
                Traverse.Create(AmmoPicker).Method("Pick",secondType).GetValue();
                Check(h.GunAt(0).Cartridge==secondType && !h.GunAt(0).Target.IsValid && !h.GunAt(0).Reloading &&
                    h.GunAt(1).Cartridge==secondType,"airborne picker cancels only the changed gun's previous order");
                Traverse.Create(StationPanel).Method("AmmoMenu",1).GetValue();
            }
            if(frames==24){
                AccessTools.Method(AmmoPicker.GetType(),"Pick").Invoke(AmmoPicker,new object[]{null});
                Check(h.GunAt(1).Cartridge==null && h.GunAt(0).Cartridge==secondType,
                    "restore automatic ammunition on the right wing alone");
                StationPanel.Close();
                Check(h.LandAt(origin,Rot4.North),"land after a successful change");
                phase=5;
            }
            return;
        }
        if(phase==5 && !h.Airborne){
            var original=h.GunAt(0).Weapon;
            int left=Magazine(h,0).Left;
            Check(h.Fit(0,null) && h.GunAt(0).Cartridge==null && h.inventory.innerContainer.Contains(original),"unfit clears the station only");
            Check(h.Fit(0,original) && h.GunAt(0).Cartridge==null && Magazine(h,0).Loaded==firstType && Magazine(h,0).Left==left,
                "physical magazine retained on refitting");
            Check(h.Fit(0,null) && h.Fit(0,Add(h,ThingDef.Named("Gun_BoltActionRifle"))) && h.GunAt(0).Cartridge==null,
                "new gun starts without an old preference");
            End("COMPLETE");return;
        }
        if(phase==7 && h.HoverReady){
            Check(h.OrderFire(FireGroup.Mounts,Relative(0,14)),"manual order without loose rounds");
            phase=8;
        }
        if(phase==8 && h.GunAt(0).Shots>0 && h.GunAt(1).Shots>0){
            Check(Magazine(h,0).Reserve==-1 && Magazine(h,1).Reserve==-1,"both guns fire without consuming cargo in this mode");
            End("COMPLETE");
        }
    }
}
