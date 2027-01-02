using System;
using System.Collections.Generic;
using System.Linq;
using LowSkies;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    readonly Dictionary<(int airframe,int station),int> times=new();
    void SetupSights()
    {
        Flat(origin,70,66);
        FinishTech("Coaxial");FinishTech("FieldRefits");
        line=new List<Helicopter>();
        for(int i=0;i<4;i++){
            int x=i%2==0?-17:17,z=i<2?0:-20;
            var craft=Make(i<2?"Shrike":"Kestrel",Relative(x,z),Rot4.East);
            line.Add(craft);
            if(i%2==1){
                var nodes=craft.CompUpgradeTree.Props.def.nodes;
                Install(craft,nodes[0]);Install(craft,nodes[2]);
            }
            if(i<2 && run.Contains("integrated"))InstallGun(craft,0,"Lance");
            Crew(craft,"pilot");
            if(i<2){
                Crew(craft,"gunner",true).skills.GetSkill(SkillDefOf.Shooting).Level=12;
                var rider=Crew(craft,"passenger",true);
                rider.skills.GetSkill(SkillDefOf.Shooting).Level=12;
                rider.equipment.DestroyAllEquipment();
                rider.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("Gun_AssaultRifle")));
                if(!run.Contains("integrated"))Check(craft.Fit(0,Add(craft,ThingDef.Named("LS_Lance"))),"fit cannon "+i);
                Supply(craft,1,45);
            }
            Check(craft.Lift(),"departure "+i);
        }
        h=line[0];phase=1;
    }
    void RunSights()
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        for(int step=0;step<7;step++){
            clock.DoSingleTick();
            watchAircraftLoads?.Invoke();
            if(phase==1 && line.All(c=>c.HoverReady)){
                for(int i=0;i<2;i++){
                    int x=i==0?-17:17;
                    Supply(line[i],0,20);
                    Aim(line[i],FireGroup.Mounts,Relative(x+9,15));
                    WatchAircraftLoad(line[i],0,20);
                    Aim(line[i],FireGroup.Doors,Relative(x,-13));
                    Check(line[i+2].FlyTo(Relative(x+12,-20)),"gearbox test route "+i);
                }
                phase=2;continue;
            }
            if(phase<2)continue;
            for(int i=0;i<2;i++)for(int j=0;j<2;j++){
                var op=line[i].GunAt(j);
                if(op.Phase=="Aiming" && !times.ContainsKey((i,j))){
                    times.Add((i,j),op.Remaining);
                    Write($"TIMING airframe {i} station {j} aims for {op.Remaining} ticks");
                }
            }
            if(phase==2 && line[3].HoverReady){
                Check(line[2].Mode==FlightMode.Transit && line[2].GroundCenter.x<origin.x-4.5f,"coaxial upgrade finishes same route sooner");
                phase=3;
            }
            if(phase==3 && times.Count==4 && line.Take(2).All(s=>s.GunAt(0).Shots>0 && s.GunAt(1).Shots>0)){
                Check(times[(1,0)]<times[(0,0)] && Mathf.Abs(times[(1,0)]-times[(0,0)]*.8f)<=1.01f,"mounted sight reduces real warm-up by 20 percent within tick rounding");
                Check(times[(1,1)]==times[(0,1)],"door shooters unchanged");
                foreach(var craft in line.Take(2)){
                    CheckAircraftRounds(craft,0,20);
                    craft.HoldFire();
                }
                End("COMPLETE");return;
            }
        }
        if(Find.TickManager.TicksGame-start>1400){
            Diagnose(line[0]);Diagnose(line[1]);throw new InvalidOperationException("long sight test");
        }
    }
}
