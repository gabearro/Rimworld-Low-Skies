using System;
using System.IO;
using System.Linq;
using LowSkies;
using RimWorld;
using Verse;
using UnityEngine;
namespace SkyTest;

// Optional encounter with the actual defenders of a generated settlement.
// No spawned targets, forced hits, changes to the defenders or invulnerability.
public sealed partial class Bench
{
    bool LiveRaid=>run.Contains("live");
    bool RecordRaid=>run.Contains("film");
    int demoFrames,preroll,nextSample;
    bool observedEnemy;
    bool BothFired=>h.GunAt(0).Shots>0 && h.GunAt(2).Shots>0;
    Pawn NearestDefender()=>map.mapPawns.AllPawnsSpawned.Where(p=>p!=h && !p.Dead && !p.Downed &&
        p.Faction==raidTarget.Faction && p.HostileTo(h) && h.Inside(p.Position,10) && !p.Position.Fogged(map))
        .OrderBy(p=>p.Position.DistanceToSquared(h.Position)+(p.Position.Roofed(map)?1800:0)).FirstOrDefault();

    bool RecordSegment(string name,int framesInSegment)
    {
        if(!RecordRaid)return true;
        var clock=Find.TickManager;
        clock.CurTimeSpeed=TimeSpeed.Paused;
        if(++preroll<9)return false;
        if(frameCount==0)Directory.CreateDirectory(Path.Combine(folder,run));
        if(frameCount>=7 && !File.Exists(Still(frameCount-7)))return false;
        if(demoFrames>=framesInSegment && (name!="orbit" || BothFired || demoFrames>=700)){
            if(!File.Exists(Still(frameCount-1)))return false;
            Write($"END CLIP  {name} {frameCount}");
            demoFrames=preroll=0;
            return true;
        }
        if(demoFrames>0){clock.DoSingleTick();clock.DoSingleTick();}
        if(demoFrames%45==0)Write($"CLIP  {name} {frameCount} {h.Position} shots={h.GunAt(0).Shots},{h.GunAt(2).Shots}");
        ScreenCapture.CaptureScreenshot(Still(frameCount++));
        demoFrames++;
        return false;
    }

    void MeetDefenders(int elapsed)
    {
        if(!h.Spawned || !h.Airborne)throw new InvalidOperationException("Lost flight during raid");
        if(phase==5){
            if(elapsed-moment<62 || !RecordSegment("inbound",66))return;
            Check(h.HoverReady && h.AllPawnsAboard.Count==3,"arrival stays in a hover with the original crew");
            var target=NearestDefender();
            Check(target!=null,"enemy settlement has live defenders");
            Write("DEFENDERS  "+map.mapPawns.AllPawnsSpawned.Count(p=>p.Faction==raidTarget.Faction));
            Check(h.FlyTo(target.Position),"fly toward defenders");
            phase=31;
        }
        if(phase==31){
            var defender=NearestDefender();
            if(defender==null)throw new InvalidOperationException("No remaining defenders at this settlement.");
            if(h.Position.DistanceTo(defender.Position)>16f){
                if(h.HoverReady || h.IsHashIntervalTick(90))h.FlyTo(defender.Position);
                return;
            }
            rangeCenter=defender.Position;
            Check(h.Orbit(rangeCenter,10f,true),"orbit a defending squad");
            Write($"WEAPONS  mount warmup={h.Context(0).Gun.Warmup} door warmup={h.Context(2).Gun.Warmup} door reload={Magazine(h,2).ReloadTicks}");
            var weapon=h.GetGizmos().OfType<Vehicles.Rendering.Command_TargeterCooldownAction>()
                .First(c=>c.turret.autoTargeting);
            weapon.turret.SubGizmos.Last().onClick();
            Check(weapon.turret.AutoTarget && h.Automatic(FireGroup.Mounts),"VF mount auto-target enabled in game");
            var toggle=h.GetGizmos().OfType<Command_Toggle>().Single(c=>c.defaultLabel=="Auto doors");
            toggle.toggleAction();
            Check(toggle.isActive(),"Auto doors enabled in game");
            CameraAt(rangeCenter+IntVec3.North,20.5f);
            phase=32;moment=elapsed;
        }
        if(phase==32){
            for(int i=0;i<3;i+=2)
                if(h.GunAt(i).Target.Thing is Pawn p && p.HostileTo(h))observedEnemy=true;
            if(elapsed>=nextSample){
                nextSample=elapsed+60;
                var door=h.GunAt(2);
                Write($"PASSAGE  {elapsed-moment} t  mounted={h.GunAt(0).Shots} rifle={door.Shots} {door.Phase} {door.Remaining} {door.Target} roof={h.Position.Roofed(map)}");
            }
            // A defender can move indoors and break sight. Watch up to three
            // complete passes without moving the targets or skipping a reload.
            if(RecordRaid ? !RecordSegment("orbit",270) : elapsed-moment<541 || (!BothFired && elapsed-moment<1400))return;
            Diagnose(h);
            Check(observedEnemy,"acquired hostile defender");
            Check(BothFired,"mounted and personal guns fired on live defenders");
            Check(h.GunAt(1).Shots==0 && h.CanSteer,"aircraft retained its rocket and flight controls");
            Check(h.Mode==FlightMode.Orbit && h.AllPawnsAboard.Count==3,"crew ready to depart directly from an orbit");
            Capture("engagement");
            phase=9;
        }
    }
}
