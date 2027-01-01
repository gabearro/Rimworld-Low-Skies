using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using SmashTools;
using UnityEngine;
using Vehicles;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    static OrbitTargeter ActiveCircle=>Traverse.Create(typeof(Targeters)).Property("CurrentTargeter").GetValue<BaseTargeter>() as OrbitTargeter;
    bool RightCircle=>Traverse.Create(h).Field("clockwise").GetValue<bool>();
    float CircleSize=>Traverse.Create(h).Field("radius").GetValue<float>();
    void LeftOrder(EventType e,IntVec3 cell)=>OrderEvent(e,cell,button:0);
    void SetupCircle()
    {
        Flat(origin,66,56);
        GuideLight();
        HoldBystanders();
        h=Make("Shrike",Relative(-12,-7));
        Crew(h,"pilot");
        SelectCraft(h);
        SwitchEngine(h);
        CameraAt(Relative(0,-4),23);
        phase=1;
    }
    void GuideLight()
    {
        if(run.Contains("guide")){
            int delta=(12-GenLocalDate.HourOfDay(map)+24)%24;
            Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+delta*2500);
            map.weatherManager.TransitionTo(WeatherDefOf.Clear);
            map.weatherManager.curWeatherAge=4100;
            start=last=Find.TickManager.TicksGame;
        }
    }
    void RunCircle()
    {
        if(phase==1 && h.HoverReady){
            Button(h,"Orbit");
            Check(ActiveCircle?.IsTargeting==true && !Find.Targeter.IsTargeting,"orbit opens directly on the map");
            LeftOrder(EventType.MouseDown,origin);
            LeftOrder(EventType.MouseUp,origin);
            Check(h.HoverReady && ActiveCircle?.IsTargeting==true,"first click sets the center, keeping the original flight");
            OrderEvent(EventType.KeyDown,origin,key:KeyBindingDefOf.Designator_RotateLeft.MainKey);
            Check(!Traverse.Create(ActiveCircle).Field("clockwise").GetValue<bool>(),"left rotation binding previews counterclockwise flight");
            orderCursor=Relative(12,5).ToVector3Shifted();
            phase=2;frames=0;
        }
        if(phase==2){
            frames++;
            if(run.Contains("preview")){
                if(frames==20)Capture("preview");
                if(frames<31)return;
            }
            LeftOrder(EventType.MouseDown,Relative(12,5));
            Check(h.Mode==FlightMode.Orbit && OrderDestination==origin && !RightCircle && CircleSize==13 && ActiveCircle?.IsTargeting!=true,
                "rim click commits the displayed 13-cell counterclockwise circle");
            Button(h,"Orbit");
            LeftOrder(EventType.MouseDown,new IntVec3(1,0,1));
            Check(ActiveCircle?.IsTargeting==true && !Traverse.Create(ActiveCircle).Field("center").GetValue<IntVec3>().IsValid,
                "reject unusable edge center without leaving the tool");
            LeftOrder(EventType.MouseDown,FirstStop);
            OrderEvent(EventType.MouseDown,FinalStop);
            Check(ActiveCircle?.IsTargeting!=true && h.Mode==FlightMode.Orbit && OrderDestination==origin && !RightCircle && CircleSize==13,
                "right-click cancels a preview without redirecting the ship");
            Button(h,"Orbit");
            var edge=new IntVec3(h.Border+9,0,h.Position.z);
            LeftOrder(EventType.MouseDown,edge);
            LeftOrder(EventType.MouseDrag,edge+IntVec3.East*18);
            OrderEvent(EventType.KeyDown,edge,key:KeyBindingDefOf.Designator_RotateRight.MainKey,button:0);
            LeftOrder(EventType.MouseUp,edge+IntVec3.East*18);
            Check(h.Mode==FlightMode.Orbit && OrderDestination==edge && RightCircle && CircleSize==9,
                "a single drag clips exactly at the safe flying boundary");
            Button(h,"Orbit");
            LeftOrder(EventType.MouseDown,origin);
            LeftOrder(EventType.MouseUp,Relative(50,0));
            Check(CircleSize==25,"ring and order share the maximum radius");
            Button(h,"Orbit");
            LeftOrder(EventType.MouseDown,origin);
            LeftOrder(EventType.MouseUp,Relative(2,0));
            Check(CircleSize==6 && OrderDestination==origin && RightCircle,"the smallest circle is six cells");
            phase=3;
        }
        if(phase==3 && Math.Abs((h.GroundCenter-origin.ToVector3Shifted()).MagnitudeHorizontal()-6)<.5f){
            RightOrder(FinalStop,FinalStop+IntVec3.South*3);
            Check(h.Mode==FlightMode.Transit,"direct control leaves the orbit");
            phase=31;
        }
        if(phase==31 && h.HoverReady && Mathf.Abs(Mathf.DeltaAngle(h.Heading,180))<.1f){
            SwitchEngine(h);
            Check(h.Mode==FlightMode.Approach && h.Drafted,"Turn off lands after arrival");
            phase=4;
        }
        if(phase==4 && !h.Airborne){
            Check(h.Position==FinalStop && h.Rotation==Rot4.South && !h.Drafted,"lands south at the requested pad");
            End("COMPLETE");
        }
    }

    void SetupFormation()
    {
        Flat(origin,78,59);
        HoldBystanders();
        line=new List<Helicopter>();
        string[] names={"Lantern","Shrike","Gannet","Kestrel","Trestle"};
        for(int i=0;i<names.Length;i++){
            h=Make(names[i],Relative(12*i-24,-14));
            SelectCraft(h);
            Check(EngineSwitch(h).Disabled,"requires a conscious pilot for "+names[i]);
            Crew(h,"pilot");
            SwitchEngine(h);
            line.Add(h);
        }
        SelectCraft(line.ToArray());
        phase=1;
    }
    void RunFormation()
    {
        if(phase==1 && line.All(x=>x.HoverReady)){
            var menu=FloatMenuMakerMap.GetOptions(line.Cast<Pawn>().ToList(),origin.ToVector3Shifted(),out _);
            Write("FORMATION  "+string.Join(" | ",menu.Select(m=>m.Label)));
            Check(FloatMenuMakerMap.GetAutoTakeOption(menu)?.Label=="GoHere".Translate(),"VF movement menu supports all five at once");
            OrderEvent(EventType.MouseDown,origin);
            OrderEvent(EventType.MouseDrag,origin+IntVec3.East*18);
            var controller=Traverse.Create(ActiveDrag);
            var first=controller.Property("Rotation").GetValue<Rot8>();
            OrderEvent(EventType.KeyDown,origin+IntVec3.East*18,key:KeyBindingDefOf.Designator_RotateRight.MainKey);
            var second=controller.Property("Rotation").GetValue<Rot8>();
            Check(Mathf.Abs(Mathf.DeltaAngle(first.AsAngle,second.AsAngle)-45f)<.1f,"VF clockwise group rotation moves one 45 degree step");
            OrderEvent(EventType.KeyDown,origin+IntVec3.East*18,key:KeyBindingDefOf.Designator_RotateLeft.MainKey);
            Check(controller.Property("Rotation").GetValue<Rot8>()==first,"VF counterclockwise group rotation restores the heading");
            OrderEvent(EventType.KeyDown,origin,key:KeyBindingDefOf.Cancel.MainKey);
            Check(ActiveDrag?.IsTargeting!=true && line.All(s=>s.HoverReady),"escape cancels a whole formation");
            RightOrder(origin);
            for(int i=0;i<line.Count;i++){
                h=line[i];
                Check(h.Mode==FlightMode.Transit && OrderDestination==Relative(12*i-24,0) && !h.vehiclePather.Moving,"group spacing on click "+h.def);
            }
            RightOrder(Relative(-20,10),Relative(20,10),true);
            for(int i=0;i<line.Count;i++){
                h=line[i];
                Check(NumberWaiting==1,"group drag queues a new line "+h.def);
            }
            phase=12;
        }
        if(phase==12 && line.All(s=>s.HoverReady)){
            foreach(var ship in line)SwitchEngine(ship);
            phase=2;
        }
        if(phase==2 && line.All(x=>!x.Airborne)){
            for(int i=0;i<line.Count;i++){
                h=line[i];
                Check(h.Position==Relative(10*i-20,10) && !h.Drafted && Claims.ClaimedBy(h.Position)==h,"exact group landing "+h.def);
            }
            SelectCraft(line[0]);
            h=line[0];
            SwitchEngine(h);
            RightOrder(Relative(-18,-8),Relative(-18,-4));
            phase=3;
        }
        if(phase==3 && h.HoverReady && Mathf.Abs(Mathf.DeltaAngle(h.Heading,0))<.1f){
            Check(h.Position==Relative(-18,-8),"north-facing drag");
            SwitchEngine(h);phase=4;
        }
        if(phase==4 && !h.Airborne){
            Check(h.Rotation==Rot4.North,"land facing north");
            SwitchEngine(h);
            RightOrder(Relative(3,10),Relative(8,10));
            phase=5;
        }
        if(phase==5 && h.HoverReady && Mathf.Abs(Mathf.DeltaAngle(h.Heading,90))<.1f){
            Check(EngineSwitch(h).Disabled && h.Drafted && Claims.ClaimedBy(Relative(0,10))==line[2],
                "refuse to land east across the parked Gannet");
            RightOrder(Relative(3,-9),Relative(8,-9));
            phase=6;
        }
        if(phase==6 && h.HoverReady && Mathf.Abs(Mathf.DeltaAngle(h.Heading,90))<.1f){
            SwitchEngine(h);phase=7;
        }
        if(phase==7 && !h.Airborne){
            Check(h.Rotation==Rot4.East && h.Position==Relative(3,-9),"land facing east");
            SwitchEngine(h);
            RightOrder(Relative(-12,-7),Relative(-16,-3));
            phase=8;
        }
        if(phase==8 && h.HoverReady && Mathf.Abs(Mathf.DeltaAngle(h.Heading,315f))<.1f){
            Check(h.Position==Relative(-12,-7),"diagonal heading retained while flying");
            SwitchEngine(h);phase=9;
        }
        if(phase==9 && !h.Airborne){
            Check(h.Rotation==Rot4.North,"northwest snaps to the nearest cardinal heading at touchdown");
            End("COMPLETE");
        }
    }
}
