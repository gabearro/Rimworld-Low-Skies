using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;
namespace SkyTest;

// A close pass through the actual commands and projectile path. "film" also
// writes a PNG sequence in the isolated profile for a short demonstration.
public sealed partial class Bench
{
    int ceilingShots;
    static Apparel FlightKit(string id)
    {
        var def=ThingDef.Named(id);
        return (Apparel)ThingMaker.MakeThing(def,def.MadeFromStuff?GenStuff.DefaultStuffFor(def):null);
    }
    void SetupDoorPass()
    {
        Flat(origin,54,49);
        int delta=(12-GenLocalDate.HourOfDay(map)+24)%24;
        Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+delta*2500);
        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        map.weatherManager.curWeatherAge=4100;
        start=last=Find.TickManager.TicksGame;
        Rand.PushState(6647);
        try{
            foreach(var c in CellRect.CenteredOn(origin,36,26)){
                foreach(var t in c.GetThingList(map).ToList())if(t is Filth)t.Destroy(DestroyMode.Vanish);
                int x=c.x-origin.x,z=c.z-origin.z;
                float r=x*x+z*z;
                if(r<=15f || Rand.Value>.45f || (z<0 && x>0 && Mathf.Abs(x+z)<3.5f))continue;
                string type=r>55 && Rand.Value<.16f?"TreePine":Rand.Value<.26f?"Bush":Rand.Value<.52f?"TallGrass":"Grass";
                var plant=(Plant)ThingMaker.MakeThing(ThingDef.Named("Plant_"+type));
                GenSpawn.Spawn(plant,c,map);plant.Growth=Rand.Range(.46f,1f);
            }
        }finally{Rand.PopState();}
        Rand.PushState(18191);
        try{
            h=Make("Shrike",origin,Rot4.East);
            Crew(h,"pilot");Crew(h,"gunner",true);
            Paint(h,run.Contains("paint")?"Tiger":"Default",new Color(.44f,.56f,.31f),new Color(.23f,.25f,.19f),new Color(.77f,.72f,.55f));
            Check(h.Fit(0,Add(h,ThingDef.Named("LS_Belt"))),"mount gunner equipped");
            for(int i=0;i<4;i++){
                var p=DoorCrew(h,i);
                p.apparel.DestroyAll();
                var jacket=FlightKit(i<2?"Apparel_FlakJacket":"Apparel_CollarShirt");
                p.apparel.Wear(jacket);
                if(i==0)p.apparel.Wear(FlightKit("Apparel_SimpleHelmet"));
                if(i==2)p.apparel.Wear(FlightKit("Apparel_FlakVest"));
            }
            Supply(h,0,45);
            PrimeTestGun(h,0);
            if(CE){
                for(int i=1;i<5;i++){
                    var gun=h.Context(i).Gun;
                    var ammo=(gun.Weapon as ThingWithComps)?.AllComps.FirstOrDefault(x=>x.GetType().Name=="CompAmmoUser");
                    if(ammo!=null)AccessTools.Method(ammo.GetType(),"ResetAmmoCount").Invoke(ammo,new object[]{null});
                    if(Ammo)Supply(h,i,45);
                }
            }
        }finally{Rand.PopState();}
        Check(h.Lift(),"crew and fitted gun take off");
        if(RecordRaid)Directory.CreateDirectory(Path.Combine(folder,run));
        CameraAt(Relative(0,4),8f);
        phase=1;
    }
    void RunDoorPass(int elapsed)
    {
        if(phase==1 && h.HoverReady){frames=0;phase=2;}
        if(phase!=2)return;
        var clock=Find.TickManager;
        clock.CurTimeSpeed=TimeSpeed.Paused;
        Find.ScreenshotModeHandler.Active=true;
        if(++frames<14)return;
        if(RecordRaid && frameCount>=7 && !File.Exists(Still(frameCount-7)))return;
        if(frameCount>=276){
            if(RecordRaid && !File.Exists(Still(frameCount-1)))return;
            Diagnose(h);
            Check(h.GunAt(0).Shots>0 && TotalDoorShots>0,"mounted and door guns release in sequence");
            Check(!h.DoorsExposed && !h.DoorsRequested && h.DoorTravel==0,"all riders inside, hatches shut");
            End("COMPLETE");return;
        }
        int f=frameCount;
        int stride=f>=42 && f<80 || f>=202 && f<238?1:2;
        for(int i=0;i<stride;i++)clock.DoSingleTick();
        if(f==22)Capture("closed");
        if(f==42){Button(h,"Open doors");Find.Selector.ClearSelection();}
        if(f==52)Capture("travel");
        if(f==68)Check(h.DoorsOpen && h.DoorsExposed,"crew in open doors");
        if(f==74 || f==81 || f==91)Capture("open"+f);
        if(f==97 || f==160){
            GizmoTarget(h,"Door fire",Relative(11,-12));
            Check(h.GunAt(1).Manual && !h.GunAt(2).Manual && h.GunAt(3).Manual && !h.GunAt(4).Manual,"only facing riders accept a broadside burst");
            Find.Selector.ClearSelection();
        }
        if(f==134||f==149||f==176)Capture("aim"+f);
        if(ceilingShots<TotalDoorShots){
            ceilingShots=TotalDoorShots;
            Capture("shot"+ceilingShots);Write("ROUND  "+f+" "+ceilingShots);
        }
        if(f==196){
            Write($"BROADSIDE  {h.GunAt(1).Shots} {h.GunAt(2).Shots} {h.GunAt(3).Shots} {h.GunAt(4).Shots}");
            Check(h.GunAt(1).Shots>0 && h.GunAt(2).Shots==0 && h.GunAt(3).Shots>0 && h.GunAt(4).Shots==0,"facing rifles shoot, hull shields far side");
            GizmoTarget(h,"Mount fire",Relative(13,-9));Find.Selector.ClearSelection();
        }
        if(f==202){
            Button(h,"Close doors");Find.Selector.ClearSelection();
            Check(h.GunAt(0).Manual && !h.GunAt(1).Manual && !h.GunAt(3).Manual,"close preserves the pending mounted shot");
        }
        if(f==216)Capture("shutting");
        if(f==249)Capture("secured");
        if(RecordRaid)ScreenCapture.CaptureScreenshot(Still(frameCount));
        frameCount++;
    }
}
