using System;
using System.IO;
using System.Linq;
using LowSkies;
using RimWorld;
using UnityEngine;
using Vehicles;
using Vehicles.Rendering;
using Verse;

namespace SkyTest;

// Graphical -quicktest only. Keep both vehicles on the same pad, at the same
// zoom, and change selection through the real Selector. Do not draw fake UI.
public sealed partial class Bench
{
    VehiclePawn guideTango;
    VehicleTurret guideCannon;
    readonly string[] mountGuideShots={
        "01-tango-parked","02-kestrel-parked","03-tango-loaded","04-kestrel-loaded",
        "05-tango-drafted","06-kestrel-hover","07-both"
    };
    void SelectMountGuide(params VehiclePawn[] craft)
    {
        Find.Selector.ClearSelection();
        foreach(var v in craft)Find.Selector.Select(v,false,false);
    }

    void SetupMountGuide()
    {
        Check(Safe && !Environment.GetCommandLineArgs().Contains("-Headless"),
            "weapon comparison needs a graphical isolated quicktest");
        Flat(origin,64,52);
        HoldBystanders();
        GuideLight();
        Find.ScreenshotModeHandler.Active=false;
        var def=DefDatabase<VehicleDef>.GetNamedSilentFail("VVE_Tango");
        Check(def!=null,"Vehicles Expanded Tango is loaded");
        guideTango=VehicleSpawner.GenerateVehicle(def,Faction.OfPlayer);
        guideTango.CompFueledTravel.Refuel(guideTango.CompFueledTravel.FuelCapacity);
        GenSpawn.Spawn(guideTango,Relative(-6,0),map,Rot4.East);
        Crew(guideTango,"driver");
        Crew(guideTango,"gunner",true);
        guideCannon=guideTango.CompVehicleTurrets?.GetTurret("mainTurret");
        Check(guideCannon!=null && guideCannon.IsManned,"Tango has a manned stock main turret");

        FinishTech("Coaxial");FinishTech("Ordnance");
        h=Make("Kestrel",Relative(6,0),Rot4.East);
        InstallGun(h,0,"Lance");
        if(run.Contains("rifle"))
            Check(h.Fit(1,Add(h,ThingDef.Named("Gun_AssaultRifle"))),"fit a real colony rifle on the right");
        else InstallGun(h,1,"Salvo");
        // Upgrades empty the crew seats. Board after completing both installs.
        Crew(h,"pilot");Crew(h,"gunner",true);
        // Preserve the actual quotas in the gear dialog, but keep the test
        // independent of whatever usable stock spawned with the quickstart.
        var plan=NewSupply(h);
        Find.WindowStack.Add(plan);
        SaveSupply(plan,false,false);
        Check(!h.TopUpAtHome && !h.Airborne && !guideTango.Drafted,"both vehicles start parked");
        CameraAt(Relative(0,-2),11.5f);
        SelectMountGuide(guideTango);
        phase=0;frames=0;
    }

    void LoadGuideWeapons()
    {
        var gun=guideCannon;
        var type=gun.loadedAmmo ?? gun.def.ammunition?.AllowedThingDefs.FirstOrDefault();
        var quota=guideTango.CompVehicleTurrets.GetQuotaLevel(gun);
        if(type!=null){
            int remaining=Mathf.CeilToInt(gun.def.magazineCapacity*gun.def.chargePerAmmoCount)+quota;
            while(remaining>0){
                int n=Math.Min(remaining,Math.Max(1,type.stackLimit));
                var stack=ThingMaker.MakeThing(type);
                stack.stackCount=n;
                Check(guideTango.AddOrTransfer(stack)==n,"load "+n+" "+type+" through VF cargo");
                remaining-=n;
            }
        }
        // CargoAdded normally fills an empty VF magazine. This also handles a
        // legitimately ammo-free profile without inventing a physical stack.
        if(gun.shellCount==0)gun.Reload(type);
        Check(gun.HasAmmo,"Tango loaded with its configured ammunition");
        Write($"TANGO {gun.loadedAmmo} {gun.shellCount}/{gun.def.magazineCapacity} quota={quota} reload={gun.ReloadTicks}");
        Supply(h,0,Magazine(h,0).Capacity+10);
        Supply(h,1,run.Contains("rifle")?45:6);
        for(int i=0;i<h.MountCount;i++){
            PrimeTestGun(h,i);
            var feed=Magazine(h,i);
            Write($"KESTREL {i} {feed.Loaded} {feed.Left}/{feed.Capacity} spare={feed.Reserve} quota={h.AmmoTarget(feed.Cartridge)}");
        }
    }

    void RecordMountGuide(VehiclePawn craft)
    {
        var commands=craft.GetGizmos().OfType<Command>().ToArray();
        Write("GIZMOS "+craft.def.defName+" "+string.Join(" | ",commands.Select(c=>
            c.GetType().Name+" "+c.defaultLabel+(c.Disabled?" (disabled)":""))));
        var weapons=commands.OfType<Command_Turret>().ToArray();
        foreach(var cmd in weapons){
            var t=cmd.turret;
            Write($"WEAPON {cmd.defaultLabel} width={cmd.GetWidth(UI.screenWidth)} subgizmos={t.SubGizmos.Count()} loaded={t.loadedAmmo} magazine={t.shellCount}/{t.def.magazineCapacity} disabled={cmd.disabledReason}");
        }
        if(craft==guideTango)Check(weapons.Any(g=>g.turret==guideCannon),"native VVE weapon command visible");
        else if(run.Contains("strict"))Check(weapons.OfType<Command_TargeterCooldownAction>().Count()==h.MountCount,
            "one VF targeting command per occupied hardpoint in "+h.Mode);
    }

    void RunMountGuide()
    {
        Find.ScreenshotModeHandler.Active=false;
        // Only advance the simulation while waiting for real VF reloads and
        // rotor spin-up. All UI settling and capture delays count frames.
        if((phase==2 && guideCannon.ReloadTicks>0) || (phase==5 && !h.HoverReady)){
            Find.TickManager.CurTimeSpeed=TimeSpeed.Ultrafast;
            return;
        }
        Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
        frames++;
        if(phase==mountGuideShots.Length){
            if(frames<10)return;
            var missing=mountGuideShots.Where(s=>{
                var file=new FileInfo(Path.Combine(folder,run+"-"+s+".png"));
                return !file.Exists || file.Length<1024;
            }).ToArray();
            if(missing.Length!=0 && frames<240)return;
            Check(missing.Length==0,"all seven screenshots written. Missing "+string.Join(", ",missing));
            End("COMPLETE");
            return;
        }
        if(frames==16){
            if(phase!=6)RecordMountGuide(phase%2==0?guideTango:h);
            if(phase==5)Check(h.HoverReady && h.Drafted && guideTango.Drafted,"both vehicles active in the flight comparison");
            Capture(mountGuideShots[phase]);
        }
        if(frames<21)return;
        frames=0;
        switch(++phase){
            case 1:SelectMountGuide(h);break;
            case 2:LoadGuideWeapons();SelectMountGuide(guideTango);break;
            case 3:SelectMountGuide(h);break;
            case 4:
                guideTango.ignition.Drafted=true;
                Check(guideTango.Drafted,"Tango ignition on");
                SelectMountGuide(guideTango);
                break;
            case 5:
                SelectMountGuide(h);
                SwitchEngine(h);
                Check(h.Airborne,"Kestrel lifting from the same pad");
                break;
            case 6:SelectMountGuide(guideTango,h);break;
        }
    }
}
