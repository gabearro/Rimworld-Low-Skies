using System;
using System.Collections.Generic;
using System.Linq;
using LowSkies;
using RimWorld;
using UnityEngine;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    // Component range. Cycle the real Fit and ChooseAmmo calls on a parked
    // Kestrel. Exercise each launch path at flight height, independently of
    // the in-flight target scheduler tested by MountRange and MountSwitch.
    readonly Queue<ThingDef> sweepDefs=new();
    readonly List<string> failures=new();
    int firedTypes,successfulWeapons,clearAfter;
    void SetupSweep()
    {
        Flat(origin+IntVec3.North*26,48,88);
        HoldBystanders();
        h=Make("Kestrel",origin);
        Crew(h,"pilot");Crew(h,"gunner",true);
        foreach(var def in DefDatabase<ThingDef>.AllDefsListForReading.Where(d=>d.IsRangedWeapon &&
                !d.destroyOnDrop && d.Verbs.Any(v=>!v.IsMeleeAttack && !IsSpent(v.verbClass))).OrderBy(d=>d.defName))
            sweepDefs.Enqueue(def);
        phase=1;
    }
    void SweepGun(ThingDef def)
    {
        var item=MakeEquipment(def);
        var inv=h.inventory.innerContainer;
        var adapter=Ballistics.Current;
        if(!inv.TryAdd(item,false) || !h.Fit(0,item))throw new Exception("fit failed");
        var gun=h.Context(0).Gun;
        bool spotting=def.defName=="Gun_BinocularsRadio" && CE;
        if(spotting){
            var before=Magazine(h,0);
            Check(before.Native && before.ManualOnly && !before.CanFire && before.BlockReason!=null,
                "no dummy bullet or radio marker without a friendly mortar");
            var turret=MakeEquipment(ThingDef.Named("Turret_Mortar"));
            turret.SetFactionDirect(Faction.OfPlayer);
            GenSpawn.Spawn(turret,Relative(10,9),map);
            Check(Magazine(h,0).CanFire,"friendly mortar enables CE spotting");
        }
        var rounds=adapter.Choices(gun).ToList();
        if(rounds.Count==0)rounds.Add(null);
        int distance=Math.Min((int)gun.Range,Math.Max(25,(int)gun.Minimum+4));
        var target=new LocalTargetInfo(Relative(0,distance));
        var muzzle=origin.ToVector3Shifted()+new Vector3(.65f,3.8f,1f);
        foreach(var type in rounds){
            if(!h.ChooseAmmo(0,type))throw new Exception("choose "+type);
            var shot=h.Context(0);
            var feed=adapter.Inspect(shot);
            if(type!=null){
                if(feed.Cartridge!=type)throw new Exception("wrong type "+type);
                int number=Math.Min(type.stackLimit,Math.Max(2,feed.PerShot));
                Add(h,type,number);
                feed=adapter.Inspect(shot);
            }
            int balance=Units(h,type);
            if(feed.CanLoad && !adapter.Reload(shot,feed))throw new Exception("reload "+type);
            feed=adapter.Inspect(shot);
            if(!feed.CanFire || (type!=null && Units(h,type)!=balance))throw new Exception("not ready "+type+" "+feed.Summary);
            if(!adapter.Fire(shot,feed,target,muzzle))throw new Exception("refused "+type+" "+feed.Projectile+" "+feed.Summary);
            if(spotting)Check(target.Cell.GetThingList(map).Any(t=>t.def.defName=="ArtilleryMarker"),
                "CE put a real artillery marker on the requested cell");
            if(type!=null && Units(h,type)+feed.PerShot!=balance)throw new Exception("round count "+type);
            if(item.Destroyed || !inv.Contains(item))throw new Exception("lost weapon");
            firedTypes++;
        }
        Check(h.Fit(0,null) && inv.Contains(item),"launch and retain "+def+" types="+rounds.Count);
        successfulWeapons++;
    }
    void RunSweep(int elapsed)
    {
        if(phase==1){
            if(sweepDefs.Count!=0){
                var def=sweepDefs.Dequeue();
                try{SweepGun(def);}
                catch(Exception e){
                    failures.Add(def.defName);
                    Write("MISFIRE  "+def+" "+e.GetType().Name+" "+e.Message+" "+(e.StackTrace??"").Split('\n').FirstOrDefault());
                    h.Fit(0,null);
                }
                h.inventory.innerContainer.ClearAndDestroyContents();
                return;
            }
            clearAfter=elapsed+260;phase=2;
        }
        if(elapsed<clearAfter)return;
        Write($"SWEEP  weapons={successfulWeapons} combinations={firedTypes} failures={failures.Count}");
        Check(successfulWeapons>10 && firedTypes>=successfulWeapons && failures.Count==0,
            "all supported launches "+string.Join(", ",failures));
        End("COMPLETE");
    }
}
