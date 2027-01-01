using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using UnityEngine;
using Verse;
namespace SkyTest;

public sealed partial class Bench
{
    string RailSaveFile=>Path.Combine(folder,run+"-rail.txt");
    IntVec3 DistantMark=>Relative(32,-4);
    Thing FlyingRocket()=>map.listerThings.AllThings.FirstOrDefault(x=>x.def.defName=="Bullet_Rocket" ||
        x.def.defName.StartsWith("Bullet_57mmRocket_"));
    void CheckSavedRail(int spent)
    {
        var feed=Magazine(h,1);
        Check(!h.GunAt(1).Reloading && feed.CanFire && feed.Left+spent==(!CE || Ammo?2:feed.Capacity) &&
            (!CE || Ammo?feed.Loaded!=null && feed.Loaded==feed.Cartridge && feed.Reserve==0:feed.Reserve<0),
            "pod rounds survive reload with "+spent+" spent");
        if(!CE)Check(feed.Loaded==(run.Contains("legacy")?ThingDef.Named("Shell_HighExplosive"):ThingDefOf.Chemfuel),
            "saved rocket payload type preserved");
    }
    void SetupRailSave()
    {
        if(!reloaded){
            // Clear the entire firing lane and the blast area at the far end.
            origin=new IntVec3(59,0,64);
            Flat(Relative(12,0),62,49);
            h=Make("Kestrel",origin,Rot4.West);
            if(run.Contains("integrated")){FinishTech("Coaxial");FinishTech("Ordnance");InstallGun(h,1,"Salvo");}
            else Check(h.Fit(1,Add(h,ThingDef.Named("LS_Salvo"))),"fit right pod");
            Crew(h,"pilot");Crew(h,"gunner",true);
            CameraAt(Relative(1,3),10f);
            if(!CE && run.Contains("legacy"))Check(h.ChooseAmmo(1,ThingDef.Named("Shell_HighExplosive")),"select legacy rocket shells");
            Check(h.Lift(),"lift before rail save");
            phase=1;return;
        }
        h=map.listerThings.AllThings.OfType<Helicopter>().Single();
        origin=new IntVec3(59,0,64);
        Check(h.HoverReady && h.Position==origin,"hover survives load");
        string[] fields=File.ReadAllText(RailSaveFile).Split(' ');
        Check(HardwareID(h,1)==fields[0],"fitted pod identity survives reload");
        if(fields[1]=="load"){
            var state=h.GunAt(1);
            int due=int.Parse(fields[2]);
            Check(state.Manual && state.Target.Cell==DistantMark && state.Shots==0 && state.Reloading &&
                state.Remaining>0 && Find.TickManager.TicksGame+state.Remaining==due,"same manual order and reload deadline");
            WatchAircraftLoad(h,1,2,due);
            phase=5;
        }else if(fields[1]=="turn"){
            CheckSavedRail(0);
            Check(h.GunAt(1).Manual && h.GunAt(1).Target.Cell==DistantMark && h.GunAt(1).Shots==0,
                "manual order saved before launch");
            Check(Mathf.Abs(Mathf.DeltaAngle(h.Heading,float.Parse(fields[2])))<4,"pilot heading restored mid-turn");
            phase=3;
        }else{
            var round=FlyingRocket();
            Check(round!=null && round.ThingID==fields[1],"the same projectile is still in flight");
            var launched=Traverse.Create(round).Field("launcher").GetValue<Thing>();
            var mount=CE?Traverse.Create(round).Field("mount").GetValue<Thing>():null;
            var exact=Traverse.Create(round).Property("ExactPosition").GetValue<Vector3>();
            var shown=round.DrawPos;
            Write($"RESTORED  vehicle={h} launcher={launched} mount={mount} exact={exact:F3} draw={shown:F3}");
            Check(launched==h && shown.z-exact.z>2,"restored projectile keeps its launch height");
            Check(shown.y>=AltitudeLayer.Skyfaller.AltitudeFor()-.04f,"restored projectile keeps its flight layer");
            Check(h.GunAt(1).Shots==1 && !h.GunAt(1).Target.IsValid,"manual shot spent once");
            CheckSavedRail(1);
            phase=4;
        }
        Find.Selector.ClearSelection();
        Find.Selector.Select(h,false,false);
        CameraAt(Relative(4,3),11f);
    }
    void RunRailSave(int elapsed)
    {
        var clock=Find.TickManager;
        clock.CurTimeSpeed=TimeSpeed.Paused;
        if(phase==1 && h.HoverReady){
            Supply(h,1,2);
            GizmoTarget(h,"Fire rocket",DistantMark);
            WatchAircraftLoad(h,1,2);
            phase=2;
        }
        var state=h.GunAt(1);
        if(phase==2 && state.Reloading && state.Remaining<=Magazine(h,1).ReloadTicks/2){
            Check(state.Shots==0 && FlyingRocket()==null,"no launch during the first half of a reload");
            File.WriteAllText(RailSaveFile,HardwareID(h,1)+" load "+(clock.TicksGame+state.Remaining));
            Reload();return;
        }
        if(phase==5 && !state.Reloading){
            CheckSavedRail(0);
            phase=6;moment=elapsed;
        }
        // The pilot starts turning only after the magazine is loaded.
        if(phase==6 && elapsed-moment==17)Capture("turn");
        if(phase==6 && elapsed-moment>=22){
            Check(Mathf.Abs(Mathf.DeltaAngle(h.Heading,270f))>10f && state.Shots==0,"turn started before save");
            File.WriteAllText(RailSaveFile,HardwareID(h,1)+" turn "+h.Heading);
            Reload();return;
        }
        if(phase==3 && h.GunAt(1).Shots==1){
            if(++flightTick==3){
                var p=FlyingRocket();
                Check(p!=null,"live round before projectile save");
                CheckSavedRail(1);
                Write($"BEFORE SAVE  {p.DrawPos:F3}");
                File.WriteAllText(RailSaveFile,HardwareID(h,1)+" "+p.ThingID);
                Reload();return;
            }
        }
        if(phase==3 && h.GunAt(1).Shots==0 && h.GunAt(1).Remaining==4)Capture("aligned");
        if(phase==4 && elapsed>100){
            Check(FlyingRocket()==null && h.GunAt(1).Shots==1,"one impact, no repeat firing after reload");
            CheckSavedRail(1);
            End("COMPLETE");return;
        }
        if(elapsed>Magazine(h,1).ReloadTicks+560)throw new Exception("save case stalled at "+phase);
        // Step the reload quickly but sample every game tick. Keep the
        // subsequent heading and projectile checks at one tick per frame.
        int steps=state.Reloading?Math.Min(8,Math.Max(1,state.Remaining)):1;
        for(int i=0;i<steps;i++){
            clock.DoSingleTick();
            watchAircraftLoads?.Invoke();
        }
    }
}
