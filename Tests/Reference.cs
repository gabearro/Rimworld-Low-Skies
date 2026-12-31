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
    readonly List<VehiclePawn> compare=new List<VehiclePawn>();
    void CompareShip(string id,int x,int z)
    {
        var def=DefDatabase<VehicleDef>.GetNamed(id);
        VehiclePawn craft;
        if(id.StartsWith("LS_")){
            var build=def.buildDef;
            Check(build.blueprintDef!=null && build.frameDef!=null && build.designationCategory!=null && build.costList.Count>=3,"architect and frame "+id);
            var frame=(Frame)ThingMaker.MakeThing(build.frameDef);
            frame.SetFactionDirect(Faction.OfPlayer);
            GenSpawn.Spawn(frame,Relative(x,z),map,Rot4.East);
            foreach(var resource in build.costList){
                var ingredient=ThingMaker.MakeThing(resource.thingDef);
                ingredient.stackCount=resource.count;
                frame.resourceContainer.TryAdd(ingredient);
            }
            Check(frame.IsCompleted() && frame.TotalMaterialCost().Count==build.costList.Count,"frame fully paid "+id);
            bool original=DebugSettings.godMode;
            // Suppress five rename prompts, then exercise VF's real completion hook.
            try{
                DebugSettings.godMode=true;
                frame.CompleteConstruction(map.mapPawns.FreeColonists.First());
            }
            finally{DebugSettings.godMode=original;}
            craft=map.listerThings.AllThings.OfType<Helicopter>().Single(v=>v.def==def);
            Check(craft.Spawned && craft.Rotation==Rot4.East && craft.Position==Relative(x,z),"constructed in place "+id);
        }else{
            craft=VehicleSpawner.GenerateVehicle(def,Faction.OfPlayer);
            GenSpawn.Spawn(craft,Relative(x,z),map,Rot4.East);
        }
        craft.CompFueledTravel.Refuel(craft.CompFueledTravel.FuelCapacity);compare.Add(craft);
        Write("VIEW "+id+" "+craft.Rotation+" "+craft.FullRotation+" "+craft.DrawColor+" "+craft.VehicleDef.graphicData.drawSize);
    }
    void PaintAll(PatternDef pattern,bool patterned)
    {
        foreach(var craft in compare){
            craft.patternToPaint=new PatternData(patterned?new Color(.44f,.56f,.58f):new Color(.66f,.66f,.66f),
                new Color(.2f,.25f,.31f),new Color(.8f,.77f,.68f),pattern,Vector2.zero,1f);
            craft.SetColor();
        }
    }
    partial void SetupSystems(ref bool handled)
    {
        if(!run.StartsWith("ref")){SetupOps(ref handled);return;}
        handled=true;
        Flat(origin,58,50);
        foreach(var c in CellRect.CenteredOn(origin,54,49)){
            map.terrainGrid.SetTerrain(c,TerrainDefOf.Concrete);
            foreach(var t in c.GetThingList(map).ToList())if(t is Filth)t.Destroy(DestroyMode.Vanish);
        }
        int delta=(12-GenLocalDate.HourOfDay(map)+24)%24;
        Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+delta*2500);
        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        start=last=Find.TickManager.TicksGame;
        CompareShip("VVE_Mosquito",-13,12);
        CompareShip("VVE_Louie",-3,12);
        CompareShip("VVE_Cherokee",10,12);
        CompareShip("LS_Lantern",-13,0);
        CompareShip("LS_Gannet",-3,0);
        CompareShip("LS_Trestle",10,0);
        CompareShip("LS_Shrike",-12,-12);
        CompareShip("VVE_Louie",0,-12);
        CompareShip("LS_Kestrel",12,-12);
        h=(Helicopter)compare[3];
        CameraAt(Relative(0,6),13.1f);
        phase=1;
    }
    partial void RunSystems(int elapsed,ref bool handled)
    {
        if(!run.StartsWith("ref")){RunOps(elapsed,ref handled);return;}
        handled=true;
        if(elapsed<200)return;
        Find.ScreenshotModeHandler.Active=true;
        Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
        frames++;
        if(frames==18)Capture("default");
        if(frames==22)PaintAll(DefDatabase<PatternDef>.GetNamed("Default"),false);
        if(frames==38)Capture("uniform");
        if(frames==42)CameraAt(Relative(0,-6),13.1f);
        if(frames==57)Capture("attack");
        if(frames==61){CameraAt(Relative(0,6),13.1f);foreach(var c in compare)c.Rotation=Rot4.North;}
        if(frames==72)Capture("north");
        if(frames==76)foreach(var c in compare)c.Rotation=Rot4.South;
        if(frames==87)Capture("south");
        if(frames==91){foreach(var c in compare)c.Rotation=Rot4.West;PaintAll(DefDatabase<PatternDef>.GetNamed("Woodland"),true);}
        if(frames==103)Capture("pattern");
        if(frames==108){
            foreach(var c in compare)c.Rotation=Rot4.East;
            PaintAll(DefDatabase<PatternDef>.GetNamed("Default"),false);
            CameraAt(origin,19.5f);
        }
        if(frames==126)Capture("fleet");
        if(frames==129)CameraAt(Relative(4,-12),9f);
        if(frames==144)Capture("attack-close");
        if(frames==147)CameraAt(Relative(10,6),12.8f);
        if(frames==164)Capture("big");
        if(frames==171)End("COMPLETE");
    }
    partial void SetupOps(ref bool handled);
    partial void RunOps(int elapsed, ref bool handled);
}
