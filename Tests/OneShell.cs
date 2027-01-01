using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    // Use real VF CargoAdded callbacks and the player's reload menu, without
    // changing a weapon definition or linking the vanilla test DLL to CE.
    void CheckOneShell()
    {
        var clock=Find.TickManager;
        clock.CurTimeSpeed=TimeSpeed.Paused;
        var record=Path.Combine(folder,run+"-one-shell.txt");
        void Step(int ticks){
            for(int i=0;i<ticks;i++)clock.DoSingleTick();
        }
        if(!reloaded){
            Check(Ammo,"one-shell test requires CE with physical ammunition");
            Flat(origin,56,56);HoldBystanders();
            h=Make("Kestrel",origin);
            Crew(h,"pilot");Crew(h,"gunner",true);
            var shotgun=Add(h,ThingDef.Named("Gun_PumpShotgun"));
            Check(shotgun.def.comps.Any(c=>c.GetType().Name=="CompProperties_AmmoUser" &&
                Traverse.Create(c).Field("reloadOneAtATime").GetValue<bool>()) && h.Fit(0,shotgun),
                "fit a real CE shotgun with per-shell reload timing");
            ZeroSupplyPolicy(h);
            var empty=Magazine(h,0);
            firstType=empty.Cartridge;
            Check(firstType!=null && empty.Left==0 && empty.Capacity>=5 && empty.UnitsPerItem==1 &&
                empty.PerShot==1 && h.ChooseAmmo(0,firstType),"empty tube accepts five individual shells");
            var gun=h.GunAt(0);
            Check(h.AddOrTransfer(ThingMaker.MakeThing(firstType))==1 && gun.Reloading &&
                gun.Remaining==Magazine(h,0).ReloadTicks && gun.Remaining>=4 && Loose(firstType)==1,
                "VF delivery starts a one-shell timer and leaves the shell in cargo");
            int ticks=gun.Remaining;
            int deadline=clock.TicksGame+ticks;
            Step(ticks/2);
            var extra=ThingMaker.MakeThing(firstType);
            extra.stackCount=4;
            Check(h.AddOrTransfer(extra)==4 && gun.Reloading && gun.Remaining>0 &&
                clock.TicksGame+gun.Remaining==deadline && Loose(firstType)==5 &&
                Magazine(h,0).Left==0 && Magazine(h,0).ReloadTicks==ticks*5,
                "four more shells arrive halfway through without restarting or extending the first reload");
            File.WriteAllText(record,$"{shotgun.ThingID} {firstType.defName} {ticks} {deadline}");
            Reload();return;
        }
        h=map.listerThings.AllThings.OfType<Helicopter>().Single();
        var fields=File.ReadAllText(record).Split(' ');
        firstType=ThingDef.Named(fields[1]);
        int one=int.Parse(fields[2]),due=int.Parse(fields[3]);
        var state=h.GunAt(0);
        Check(state.Weapon?.ThingID==fields[0] && state.Cartridge==firstType && state.Reloading &&
            state.Remaining>0 && clock.TicksGame+state.Remaining==due &&
            Magazine(h,0).Left==0 && Loose(firstType)==5,"same gun, cargo and one-shell deadline after loading the save");
        Step(state.Remaining-1);
        Check(state.Reloading && state.Remaining==1 && Magazine(h,0).Left==0 && Loose(firstType)==5,
            "no shell leaves cargo before the original deadline");
        Step(1);
        Check(clock.TicksGame==due && !state.Reloading && InMagazine(0,firstType)==1 && Loose(firstType)==4,
            "only one shell enters the tube at the original deadline");
        GunMenu(h,0,"Reload  "+firstType.LabelCap);
        Check(state.Reloading && state.Remaining==4*one,"the next four shells require four more shell delays");
        Step(4*one-1);
        Check(state.Reloading && state.Remaining==1 && InMagazine(0,firstType)==1 && Loose(firstType)==4,
            "manual top-up spends nothing before the fourth delay expires");
        Step(1);
        Check(!state.Reloading && InMagazine(0,firstType)==5 && Loose(firstType)==0 &&
            h.cargoToLoad.NullOrEmpty(),"all five shells loaded once with no replacement order");
        End("COMPLETE");
    }
}
