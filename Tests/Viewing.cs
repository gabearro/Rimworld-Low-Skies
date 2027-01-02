using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using LowSkies;
using RimWorld;
using Verse;
using Vehicles;
using UnityEngine;
namespace SkyTest;

public sealed partial class Bench
{
    List<Helicopter> line;
    int frames;
    void CameraAt(IntVec3 c,float size=11){
        Find.CameraDriver.JumpToCurrentMapLoc(c);
        Find.CameraDriver.SetRootSize(size);
    }
    void Capture(string name)
    {
        string path=Path.Combine(folder,run+"-"+name+".png");
        ScreenCapture.CaptureScreenshot(path);
        Write("CAPTURE  "+name);
    }
    void ShowActions(Helicopter craft)
    {
        Write("COMMANDS  "+craft.def+" "+string.Join(" | ",craft.GetGizmos().OfType<Command>().Select(c=>c.defaultLabel)));
        Find.Selector.ClearSelection();
        Find.Selector.Select(craft,false,false);
    }
    static void Paint(Helicopter craft,string pattern,Color one,Color two,Color three)
    {
        craft.patternToPaint=new PatternData(one,two,three,DefDatabase<PatternDef>.GetNamed(pattern),Vector2.zero,1f);
        craft.SetColor();
    }
    partial void SetupExtra(ref bool handled)
    {
        if(!run.StartsWith("look")){SetupSystems(ref handled);return;}
        handled=true;
        Flat(origin,54,48);
        int delta=(12-GenLocalDate.HourOfDay(map)+24)%24;
        Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+delta*2500);
        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        map.weatherManager.curWeatherAge=4100;
        start=last=Find.TickManager.TicksGame;
        line=new List<Helicopter>{
            Make("Lantern",Relative(-12,6),Rot4.East),
            Make("Gannet",Relative(-2,6),Rot4.East),
            Make("Trestle",Relative(9,6),Rot4.East),
            Make("Shrike",Relative(-9,-5),Rot4.East),
            Make("Kestrel",Relative(2,-5),Rot4.East)
        };
        h=line[4];rescue=line[0];
        foreach(var craft in line)Crew(craft,"pilot");
        Crew(h,"gunner",true);
        rifleman=Crew(h,"passenger",true);
        rifleman.equipment.DestroyAllEquipment();
        rifleman.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("Gun_AssaultRifle")));
        h.Fit(0,Add(h,ThingDef.Named("LS_Lance")));h.Fit(1,Add(h,ThingDef.Named("LS_Salvo")));
        Supply(h,0,20);Supply(h,1,1);Supply(h,2,45);
        box=(FreightPod)ThingMaker.MakeThing(ThingDef.Named("LS_TrestleContainer"));box.SetFactionDirect(Faction.OfPlayer);
        GenSpawn.Spawn(box,Relative(10,0),map,Rot4.North);
        Write("POD  "+string.Join(" / ",box.GetGizmos().OfType<Command>().Select(x=>x.defaultLabel)));
        CameraAt(origin);
        phase=1;
    }
    partial void RunExtra(int elapsed, ref bool handled)
    {
        if(!run.StartsWith("look")){RunSystems(elapsed,ref handled);return;}
        handled=true;
        if(phase==1 || phase==3 || phase==5)Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
        if(phase==1){
            frames++;
            if(frames==20)Capture("parked");
            if(frames==21 && run.Contains("icons")){
                DebugSettings.godMode=true;
                Find.MainTabsRoot.SetCurrentTab(MainButtonDefOf.Architect,false);
                var win=(MainTabWindow_Architect)MainButtonDefOf.Architect.TabWindow;
                var cat=((VehicleDef)h.def).buildDef.designationCategory;
                win.selectedDesPanel=new ArchitectCategoryTab(cat,new QuickSearchFilter());
                Write("CATEGORY  "+cat+" "+string.Join(" | ",cat.ResolvedAllowedDesignators.Select(t=>t.Label)));
            }
            if(frames==25 && run.Contains("icons"))Capture("build");
            if(frames==26 && run.Contains("icons")){
                Find.MainTabsRoot.SetCurrentTab(null,false);
                DebugSettings.godMode=false;
            }
            if(frames==27){
                Paint(line[0],"Default",new Color(.83f,.19f,.17f),Color.white,Color.gray);
                Paint(line[1],"Digital",new Color(.17f,.46f,.58f),Color.gray,Color.white);
                Paint(line[2],"Default",new Color(.99f,.63f,.18f),Color.gray,Color.white);
                Paint(line[3],"Woodland",new Color(.4f,.48f,.25f),new Color(.22f,.28f,.14f),new Color(.56f,.54f,.41f));
                Paint(h,"Tiger",new Color(.38f,.46f,.54f),new Color(.16f,.2f,.25f),new Color(.6f,.68f,.71f));
                Check(h.Pattern.defName=="Tiger","vehicle paint applied");
            }
            if(frames==37)Capture("paint");
            if(frames==45){CameraAt(h.Position,11);ShowActions(h);}
            if(frames==53)Capture("gizmos");
            if(frames==58)h.GetGizmos().OfType<Command_Action>().First(x=>x.defaultLabel=="Fit weapons").action();
            if(frames==67)Capture("panel");
            if(frames==72){
                var panel=Find.WindowStack.Windows.FirstOrDefault(x=>x.GetType().Name=="FlightPanel");
                Check(panel!=null,"open flight panel");
                panel.Close(false);Find.Selector.ClearSelection();CameraAt(origin);
                foreach(var craft in line)Check(craft.Lift(),craft.def+" lift");
                frames=0;phase=2;
            }
        }
        else if(phase==2 && line.All(c=>c.HoverReady)){
            foreach(var craft in line)Write("COMMANDS  "+craft.def+" "+string.Join(" | ",craft.GetGizmos().OfType<Command>().Select(c=>c.defaultLabel)));
            Check(line[2].LiftPod(box),"pickup during render");
            CameraAt(Relative(0,2),15.8f);
            phase=4;
        }
        else if(phase==4 && line[2].Progress>.48f){
            phase=3;frames=0;
        }
        else if(phase==3){
            frames++;
            if(frames==2 && run.Contains("icons"))ShowActions(line[2]);
            if(frames==10)Capture("hoist");
            if(frames==13 && run.Contains("icons"))Find.Selector.ClearSelection();
            if(frames==16)phase=6;
        }
        else if(phase==6 && !line[2].CableBusy){
            Check(line[2].Pod==box,"attached pod during flight");
            foreach(var craft in line)Check(craft.FlyTo(craft.Position+new IntVec3(3,0,3)),"move "+craft.def);
            CameraAt(Relative(3,5),16f);
            phase=8;
        }
        else if(phase==8 && line.All(c=>c.HoverReady)){phase=5;frames=0;}
        else if(phase==5){
            frames++;
            if(frames==10)Capture("airborne");
            if(frames==15){ShowActions(h);CameraAt(h.Position+IntVec3.North*2,9f);}
            if(frames==24)Capture("flight");
            if(frames==26 && run.Contains("icons")){
                h.SetAutomatic(FireGroup.Mounts,true);
                h.SetAutomatic(FireGroup.Doors,true);
            }
            if(frames==30 && run.Contains("icons"))Capture("automatic");
            if(frames==33 && run.Contains("icons")){ShowActions(rescue);CameraAt(rescue.Position+IntVec3.North*2,8.5f);}
            if(frames==39 && run.Contains("icons"))Capture("rescue");
            if(frames==41 && run.Contains("icons")){ShowActions(line[2]);CameraAt(line[2].Position+IntVec3.North*2,10.5f);}
            if(frames==48 && run.Contains("icons"))Capture("freight");
            if(frames==(run.Contains("icons")?51:29)){
                Find.Selector.ClearSelection();
                foreach(var craft in line){
                    if(!craft.CanSetDown(craft.Position,Rot4.East)){
                        foreach(var c in GenAdj.OccupiedRect(craft.Position,Rot4.East,craft.def.size))
                            Write("PAD "+c+" "+c.GetTerrain(map)+" "+string.Join(" ",c.GetThingList(map).Select(t=>t.ToString())));
                    }
                    var site=GenRadial.RadialCellsAround(craft.Position,3,true).First(x=>craft.CanSetDown(x,Rot4.East));
                    Check(craft.LandAt(site,Rot4.East),"land "+craft.def);
                }
                phase=9;
            }
        }
        else if(phase==9 && line.All(c=>!c.Airborne)){
            if(++frames==31)CameraAt(line[2].Position,11);
            if(frames==(run.Contains("icons")?64:42))Capture("delivery");
            if(frames==(run.Contains("icons")?69:49))End("COMPLETE");
        }
    }
    partial void SetupSystems(ref bool handled);
    partial void RunSystems(int elapsed,ref bool handled);
}
