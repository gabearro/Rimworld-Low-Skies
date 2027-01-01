using System.IO;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    void CheckDroppedMount()
    {
        Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
        var record=Path.Combine(folder,run+"-dropped-mount.txt");
        var pod=ThingDef.Named("LS_Salvo");
        if(!reloaded){
            Check(!CE || Ammo,"dropped mount test requires physical ammunition");
            Flat(origin,56,56);HoldBystanders();
            h=Make("Kestrel",origin);
            var weapon=Add(h,pod);
            Check(h.Fit(0,weapon),"fit a legacy physical rocket pod");
            ZeroSupplyPolicy(h);
            if(!CE)Check(h.ChooseAmmo(0,ThingDef.Named("Shell_HighExplosive")),"use legacy HE shells");
            firstType=Magazine(h,0).Cartridge;
            Supply(h,0,3);PrimeTestGun(h,0);
            Add(h,firstType,2);
            Check(InMagazine(0,firstType)==3 && Loose(firstType)==2,"three rounds in the pod plus two loose");
            File.WriteAllText(record,$"{weapon.ThingID} {firstType.defName} 1");
            var state=h.GunAt(0);
            // Do not inspect the mount, open its UI or advance a tick between
            // VF taking the item and saving. ExposeData must notice the drop.
            var dropped=h.TakeFromInventory(weapon,1);
            GenSpawn.Spawn(dropped,Relative(10,0),map);
            Check(dropped==weapon && state.Weapon==weapon && Loose(firstType)==2,
                "save before the stale station has returned its rounds");
            Reload();return;
        }
        h=map.listerThings.AllThings.OfType<Helicopter>().Single();
        var fields=File.ReadAllText(record).Split(' ');
        firstType=ThingDef.Named(fields[1]);
        var restored=h.GunAt(0);
        Check(restored.Weapon==null && Traverse.Create(restored).Field("belt").GetValue()==null &&
            Loose(firstType)==5 && Loose(pod)==0 && map.listerThings.ThingsOfDef(pod).Single().ThingID==fields[0],
            "save "+fields[2]+" restores exactly five loose rounds, one dropped pod and an empty station");
        if(fields[2]=="1"){
            File.WriteAllText(record,$"{fields[0]} {fields[1]} 2");
            Reload();return;
        }
        End("COMPLETE");
    }
}
