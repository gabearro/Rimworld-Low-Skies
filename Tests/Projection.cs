using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using UnityEngine;
using Verse;

namespace SkyTest;

// Measure real rounds at the end of IAmmunition.Fire, before Verse or CE can
// advance the projectile. Compare with the tip received by the actual draw
// call on that tick. These hooks are in the scratch driver only.
public sealed partial class Bench
{
    sealed class Sample
    {
        public int tick,slot;
        public bool moving,seen,rocket,tube,flight;
        public Vector3 actual,aim,axis;
        public Thing projectile;
        public float error=float.PositiveInfinity;
    }
    static Bench projection;
    readonly List<Sample> samples=new();
    readonly HashSet<int> seenRounds=new();
    string probeError;
    static void InspectRound(FiringContext __0,Feed __1,LocalTargetInfo __2,Vector3 __3,bool __result)
    {
        var b=projection;
        if(!__result || b==null || b.h!=__0.Ship)return;
        try{
            var craft=__0.Ship;
            int slot=Enumerable.Range(0,craft.StationCount).Single(i=>craft.Context(i).Gun==__0.Gun);
            var expected=new Vector3(__3.x,0f,__3.z+__3.y);
            var projectiles=__3.Yto0().ToIntVec3().GetThingList(craft.Map)
                .Where(t=>t.def==__1.Projectile && b.seenRounds.Add(t.thingIDNumber)).ToList();
            if(projectiles.Count==0)throw new Exception("No new round at the physical barrel "+__3);
            int tick=Find.TickManager.TicksGame;
            foreach(var p in projectiles){
                var pos=p.DrawPos.Yto0();
                var exact=Traverse.Create(p).Property("ExactPosition").GetValue<Vector3>();
                float delta=(pos-expected).magnitude;
                b.Write($"ROUND  t={tick} slot={slot} airspeed={craft.InMotion} yaw={craft.Heading:F1} lift={craft.VisualLift:F3} tip={expected:F3} shown={pos:F3} physical={exact:F3} err={delta:F6}");
                if(Mathf.Abs(__3.y-craft.VisualLift)>.001f || __3.y<4f || delta>.001f ||
                   (exact-__3).MagnitudeHorizontal()>.001f)throw new Exception("projectile start mismatch");
                if(b.CE && Mathf.Abs(exact.y*.84f-__3.y)>.001f)throw new Exception("unexpected CE elevation");
                if(__0.Gun.Rocket && p.DrawPos.y>=craft.DrawPos.y-.019f)
                    throw new Exception("emerging rocket drawn in front of the launcher");
                var aim=__2.HasThing?__2.Thing.DrawPos.Yto0():__2.Cell.ToVector3Shifted();
                b.samples.Add(new Sample{tick=tick,slot=slot,moving=craft.InMotion,actual=pos,
                    projectile=p,aim=aim,rocket=__0.Gun.Rocket});
            }
        }
        catch(Exception ex){b.probeError=ex.ToString();}
    }
    // Independent of the aiming math. Read the actual quad and the
    // center bore's front edge (pixel 243 of the 256 px equipment art).
    static void InspectHardware(string __0,Vector3 __1,Vector2 __2,float __3)
    {
        var b=projection;
        if(b==null || __0!="Equipment/Salvo")return;
        int now=Find.TickManager.TicksGame;
        var axis=Quaternion.AngleAxis(__3+90f,Vector3.up)*Vector3.forward;
        var mouth=__1.Yto0()+axis*(__2.x*(243f/256f-.5f));
        foreach(var sample in b.samples){
            if(!sample.rocket || sample.tube || sample.tick!=now || (mouth-sample.actual).sqrMagnitude>.000004f)continue;
            sample.tube=true;
            sample.axis=axis;
            float trained=Vector3.Angle(axis,sample.aim-mouth);
            float parallel=Mathf.Abs(Mathf.DeltaAngle(__3+90f,b.h.Heading));
            float below=b.h.DrawPos.y-__1.y;
            b.Write($"TUBE  t={now} slot={sample.slot} seam={Mathf.Repeat(b.h.Heading+45f,90f):F1} err={(mouth-sample.actual).magnitude:F6} aim={trained:F3} parallel={parallel:F4} below={below:F4}");
            if(trained>.17f || parallel>.01f || below<.005f)b.probeError="tube, bearing or layer mismatch";
        }
    }
    void CheckDeparture()
    {
        foreach(var s in samples){
            if(!s.rocket || s.flight || Find.TickManager.TicksGame<=s.tick)continue;
            if(!s.tube || s.projectile.Destroyed)throw new Exception("No visible rail or prematurely lost the test rocket.");
            var delta=s.projectile.DrawPos.Yto0()-s.actual;
            if(delta.sqrMagnitude<.0001f)continue;
            s.flight=true;
            float angle=Vector3.Angle(s.axis,delta);
            Write($"DIRECTION  t={s.tick} span={delta.magnitude:F3} deviation={angle:F3}");
            if(Vector3.Dot(delta,s.axis)<=0 || angle>15f)throw new Exception("rocket flew outside the forward dispersion cone");
        }
    }
    void InstallProbes()
    {
        var patch=new Harmony("gabriel.skytest.projectiles");
        projection=this;
        patch.Patch(AccessTools.Method(Ballistics.Current.GetType(),"Fire"),postfix:new HarmonyMethod(typeof(Bench),nameof(InspectRound)));
        patch.Patch(AccessTools.Method(typeof(Helicopter),"DrawMuzzle"),prefix:new HarmonyMethod(typeof(Bench),nameof(InspectFlash)));
        patch.Patch(AccessTools.Method(typeof(Helicopter),"DrawPart"),prefix:new HarmonyMethod(typeof(Bench),nameof(InspectHardware)));
    }
    static void InspectFlash(Station __0,Vector3 __1)
    {
        var b=projection;
        if(b==null || __0==null)return;
        int now=Find.TickManager.TicksGame;
        foreach(var sample in b.samples){
            if(sample.seen || sample.tick!=now || b.h.GunAt(sample.slot)!=__0)continue;
            sample.seen=true;
            sample.error=(__1-sample.actual).MagnitudeHorizontal();
            b.Write($"FLASH  t={now} slot={sample.slot} tip={__1:F3} err={sample.error:F6}");
        }
    }
    void SetupProjection()
    {
        Flat(origin,53,55);
        int delta=(12-GenLocalDate.HourOfDay(map)+24)%24;
        Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+delta*2500);
        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        map.weatherManager.curWeatherAge=4100;
        start=last=Find.TickManager.TicksGame;
        h=Make("Kestrel",origin,Rot4.East);
        Crew(h,"pilot");Crew(h,"gunner",true);DoorCrew(h,0);
        string gun=run.Contains("stock")?"Gun_AssaultRifle":"LS_Lance";
        Check(h.Fit(0,Add(h,ThingDef.Named(gun))) && h.Fit(1,Add(h,ThingDef.Named("LS_Salvo"))),"fit gun and rockets");
        if(!CE && run.Contains("stock"))
            Check(h.ChooseAmmo(1,ThingDef.Named("Shell_HighExplosive")),"use the old one-shell rocket load");
        Supply(h,0,45);Supply(h,1,3);Supply(h,2,60);
        // This frame-by-frame test follows muzzle alignment, including a
        // change of heading. The combat tests exercise the reload timers.
        for(int i=0;i<3;i++)PrimeTestGun(h,i);
        InstallProbes();
        CameraAt(Relative(0,2),9f);
        Check(h.Lift(),"lift for projectile checks");
        phase=1;
    }
    void OrderSalvo(IntVec3 target)
    {
        Aim(h,FireGroup.Mounts,target);
        Aim(h,FireGroup.Doors,target);
        // The orbit radius stays outside the Thistle's minimum range.
        Aim(h,FireGroup.Rockets,target);
    }
    void RunProjection(int elapsed)
    {
        if(phase==1 && h.HoverReady){
            Check(h.VisualLift>4f && h.CustomRectForSelector.Value.Contains(h.DrawPos.ToIntVec3()),"raised, selectable airframe");
            Check(h.CustomRectForSelector.Value.Contains(h.Position)==false,"broadside hover is clear of ground center");
            OrderSalvo(Relative(13,-11));moment=elapsed;phase=2;
        }
        if(phase<2)return;
        if(probeError!=null)throw new Exception(probeError);
        Find.ScreenshotModeHandler.Active=true;
        var clock=Find.TickManager;
        clock.CurTimeSpeed=TimeSpeed.Paused;
        if(phase==2 && elapsed-moment>=185){
            Diagnose(h);
            for(int i=0;i<3;i++)Check(samples.Any(s=>!s.moving && s.slot==i && s.seen),"on-frame hover gun "+i);
            Check(h.Orbit(Relative(0,-14),14,true),"enter moving orbit");
            OrderSalvo(Relative(0,-14));phase=3;moment=elapsed;
        }
        // A second rocket needs the rest of the 290-tick cooldown and
        // then the new moving warmup. Keep observing through release.
        if(phase==3 && ((elapsed-moment>260 && h.GunAt(1).Shots>=2 &&
            samples.Any(s=>s.moving && s.slot==1 && s.seen && s.flight)) || elapsed-moment>=540)){
            Diagnose(h);
            for(int i=0;i<3;i++)Check(samples.Any(s=>s.moving && s.slot==i && s.seen),"on-frame moving gun "+i);
            Check(samples.All(s=>s.seen && s.error<.001f),"every drawn flash coincides with projectile start");
            Check(samples.Where(s=>s.rocket).All(s=>s.tube && s.flight),"both rockets departed forward from the rendered center tube");
            Check(h.GunAt(1).Shots==2 && h.GunAt(0).Shots+h.GunAt(1).Shots+h.GunAt(2).Shots==samples.Count,"all live rounds accounted for");
            CheckAircraftRounds(h,1,3);
            if(!run.Contains("stock"))CheckAircraftRounds(h,0,45);
            Write($"MEASURED  shots={samples.Count}, peak error={samples.Max(s=>s.error):F6} cells");
            projection=null;End("COMPLETE");return;
        }
        if(phase==3)CameraAt(h.Position+IntVec3.North*2,9f);
        int n=samples.Count;
        clock.DoSingleTick();
        CheckDeparture();
        if(n<samples.Count){
            var latest=samples.Last();
            if(samples.Count(s=>s.slot==latest.slot && s.moving==latest.moving)==1)
                Capture((latest.moving?"flight":"hover")+latest.slot);
        }
    }
}
