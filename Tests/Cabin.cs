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
    Pawn DoorCrew(Helicopter craft,int index)
    {
        // The previous release is also used to write the migration fixture.
        var p=Crew(craft,craft.GetHandler("doors")!=null?"doors":"passenger",true);
        p.equipment.DestroyAllEquipment();
        var type=index%2==0?"Gun_AssaultRifle":"Gun_HeavySMG";
        p.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(ThingDef.Named(type)));
        p.skills.GetSkill(SkillDefOf.Shooting).Level=16;
        return p;
    }
    void SetupCabin()
    {
        if(reloaded){
            line=map.listerThings.AllThings.OfType<Helicopter>().ToList();
            h=line.Single(c=>c.def.defName=="LS_Shrike");
            Check(line.Count==5 && line.All(c=>c.DoorsOpen && c.DoorsRequested && c.DoorsExposed &&
               !c.GetHandler("passenger").role.Exposed && c.Context(c.MountCount).Shooter!=null),"door gunners and protected cabin survive a save");
            Check(h.GetHandler("passenger").thingOwner.Count==4,"original shooters seated on reload");
            CameraAt(h.Position,8f);phase=5;return;
        }
        Flat(origin,54,49);
        int delta=(12-GenLocalDate.HourOfDay(map)+24)%24;
        Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+delta*2500);
        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        map.weatherManager.curWeatherAge=4100;
        start=last=Find.TickManager.TicksGame;
        var face=run.Contains("west")?Rot4.West:run.Contains("north")?Rot4.North:run.Contains("south")?Rot4.South:Rot4.East;
        line=new List<Helicopter>{
            Make("Lantern",Relative(-12,6),face),Make("Gannet",Relative(-2,6),face),
            Make("Trestle",Relative(10,6),face),Make("Shrike",Relative(-8,-6),face),Make("Kestrel",Relative(4,-6),face)
        };
        h=line[3];
        FinishTech("Assault");
        InstallGun(h,0,"Belt");
        var paint=new[]{new Color(.84f,.22f,.13f),new Color(.21f,.54f,.66f),new Color(1f,.68f,.18f),
            new Color(.41f,.51f,.28f),new Color(.42f,.52f,.60f)};
        for(int i=0;i<5;i++){
            var craft=line[i];Crew(craft,"pilot");Crew(craft,"gunner",true);
            Paint(craft,"Default",paint[i],Color.white,Color.gray);
            for(int j=0;j<craft.DoorSeats;j++)DoorCrew(craft,j);
            Check(!craft.GetHandler("passenger").role.Exposed && !craft.OpenDoors(),"closed behind hull on ground "+craft.def);
            Check(craft.Lift(),"lift fully crewed "+craft.def);
        }
        Check(h.FitProblem(0,null)!=null,"cannot refit midair");
        CameraAt(origin,13.8f);phase=1;
    }
    void RunCabin(int elapsed)
    {
        if(phase==1 && line.All(c=>c.HoverReady)){phase=2;frames=0;}
        if(phase==2){
            var timer=Find.TickManager;timer.CurTimeSpeed=TimeSpeed.Paused;
            Find.ScreenshotModeHandler.Active=true;
            frames++;
            if(frames==10)Capture("closed");
            if(frames==18){
                foreach(var craft in line){
                    CargoButton(craft,"Open doors","Open");Button(craft,"Open doors");
                    Check(craft.DoorsRequested && !craft.DoorsOpen && !craft.DoorsExposed,"opening takes time");
                }
                Find.Selector.ClearSelection();
            }
            if(frames>=19 && frames<=50)timer.DoSingleTick();
            if(frames==28)Capture("travel");
            if(frames==50){
                Check(line.All(c=>c.DoorsOpen && c.DoorsExposed && !c.GetHandler("passenger").role.Exposed && c.Context(c.MountCount).Shooter!=null),"opening exposes gunners only");
                Capture("all");
            }
            if(frames>=53 && frames<103 && (frames-53)%10==0)CameraAt(line[(frames-53)/10].Position,7.8f);
            if(frames>=59 && frames<109 && (frames-59)%10==0)Capture("view"+((frames-59)/10));
            if(frames==111){Find.ScreenshotModeHandler.Active=false;CameraAt(h.Position,10);ShowActions(h);}
            if(frames==121)Capture("menu");
            if(frames==125)InspectAircrew(h);
            if(frames==132)Capture("panel");
            if(frames==138){
                Find.Selector.ClearSelection();
                if(run.Contains("save")){Reload();return;}
                phase=5;
            }
        }
        if(phase==5){
            Find.ScreenshotModeHandler.Active=false;
            h.SetAutomatic(FireGroup.Mounts,true);h.SetAutomatic(FireGroup.Doors,true);
            foreach(var craft in line){
                CargoButton(craft,"Close doors","Seal");Button(craft,"Close doors");
                Check(!craft.DoorsRequested && craft.DoorsExposed,"crew withdraws before the door shuts");
            }
            Check(!h.Automatic(FireGroup.Doors) && h.Automatic(FireGroup.Mounts),"close doors stops just the riders");
            phase=6;moment=elapsed;
        }
        if(phase==6 && elapsed-moment>50){
            Check(line.All(c=>!c.DoorsExposed && c.DoorTravel==0 && !c.GetHandler("passenger").role.Exposed),
                "all seats back under armor");
            h.SetAutomatic(FireGroup.Doors,true);
            Check(h.DoorsRequested,"automatic door fire opens the cabin");
            phase=7;moment=elapsed;
        }
        if(phase==7 && elapsed-moment>50){
            Check(h.DoorsOpen && line.Where(c=>c!=h).All(c=>!c.DoorsOpen && !c.GetHandler("passenger").role.Exposed),"independent doors by vehicle");
            Button(h,"Cease fire");phase=8;moment=elapsed;
        }
        if(phase==8 && elapsed-moment>46){
            Check(!h.DoorsExposed && !h.DoorsOpen && !h.Automatic(FireGroup.Mounts),"cease fire secures the cabin");
            End("COMPLETE");
        }
    }
}
