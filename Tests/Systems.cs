using System;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using Verse;
using Vehicles;
using Vehicles.Rendering;
using UnityEngine;
namespace SkyTest;

public sealed partial class Bench
{
    IntVec3 Lake=>Relative(11,10);
    IntVec3 Deep=>Relative(16,-11);
    IntVec3 Relay=>Relative(-10,6);
    IntVec3 Shelter=>Relative(-3,-8);
    void InspectAircrew(Helicopter craft)
    {
        Find.ScreenshotModeHandler.Active=false;
        Find.Selector.ClearSelection();Find.Selector.Select(craft,false,false);
        Check(craft.Airborne && !craft.GetGizmos().OfType<Command>().Any(c=>c.defaultLabel=="Crew panel") &&
            craft.GetInspectTabs().Any(t=>t is ITab_Vehicle_Cargo && t.IsVisible) &&
            InspectPaneUtility.OpenTab(typeof(ITab_Vehicle_Passengers)) is ITab_Vehicle_Passengers,
            "airborne crew uses the VF Pawns tab, with Cargo available");
        string status=craft.GetInspectString();
        Check(status.Length>0 && !status.Contains("chemfuel") && !status.Contains("aboard") &&
            !status.Contains("Doors ") && !status.Contains("Holding fire") && !status.Contains("automatic") &&
            !status.Contains("Engaging designated target") && !status.Contains('\n'),
            "compact flight status without duplicate fuel, crew, door or firing details: "+status);
    }
    void GunMenu(Helicopter craft,int slot,string choice)
    {
        var weapon=craft.GetGizmos().OfType<Command_TargeterCooldownAction>()
            .Single(c=>Traverse.Create(c.turret).Field("Slot").GetValue<int>()==slot);
        weapon.turret.SubGizmos.Skip(1).First().onClick();
        var menu=Find.WindowStack.FloatMenu;
        var entry=Traverse.Create(menu).Field("options").GetValue<System.Collections.Generic.List<FloatMenuOption>>()
            .Single(o=>o.Label.StartsWith(choice,StringComparison.Ordinal));
        Check(!entry.Disabled,"VF reload menu offers "+choice);
        menu.Close(false);
        entry.action();
    }
    void Button(Helicopter craft,string name)
    {
        Find.Selector.ClearSelection();
        Find.Selector.Select(craft,false,false);
        var button=craft.GetGizmos().OfType<Command_Action>().First(x=>x.defaultLabel==name);
        if(button.Disabled)throw new Exception(name+" disabled - "+button.disabledReason);
        button.action();
    }
    void GizmoTarget(Helicopter craft,string name,LocalTargetInfo target)
    {
        if(name is "Mount fire" or "Fire rocket"){
            Find.Selector.ClearSelection();Find.Selector.Select(craft,false,false);
            var guns=craft.GetGizmos().OfType<Command_TargeterCooldownAction>()
                .Where(c=>craft.GroupAt(Traverse.Create(c.turret).Field("Slot").GetValue<int>())==
                    (name=="Mount fire"?FireGroup.Mounts:FireGroup.Rockets)).ToArray();
            Check(guns.Length>0 && guns.All(c=>!c.Disabled),"VF commands ready for "+name);
            if(guns.Length==1)guns[0].FireTurrets();
            else{
                guns[0].turret.Reload();
                var menu=Find.WindowStack.FloatMenu;
                var entry=Traverse.Create(menu).Field("options").GetValue<System.Collections.Generic.List<FloatMenuOption>>()
                    .Single(m=>m.Label.Contains("both"));
                menu.Close(false);
                entry.action();
                Check(Find.Targeter.IsTargeting,"targeting both from the shared reload menu");
            }
        }
        else Button(craft,name);
        var tr=Traverse.Create(Find.Targeter);
        var parameters=tr.Field("targetParams").GetValue<TargetingParameters>();
        TargetInfo info=target.HasThing?new TargetInfo(target.Thing):new TargetInfo(target.Cell,map);
        Check(Find.Targeter.IsTargeting && parameters.CanTarget(info) &&
            tr.Field("targetValidator").GetValue<Func<LocalTargetInfo,bool>>()(target),name+" validates through the game targeter");
        tr.Field("action").GetValue<Action<LocalTargetInfo>>()(target);
        Find.Targeter.StopTargeting();
    }
    partial void SetupCases(ref bool handled)
    {
        if(!run.StartsWith("systems")){SetupMore(ref handled);return;}
        handled=true;
        if(reloaded){
            h=map.listerThings.AllThings.OfType<Helicopter>().Single(x=>x.def.defName=="LS_Gannet");
            rescue=map.listerThings.AllThings.OfType<Helicopter>().Single(x=>x.def.defName=="LS_Lantern");
            Check(h.Airborne && h.HoverReady && h.Position==Shelter && h.DrawPos.ToIntVec3().x==Shelter.x,"saved aircraft stays over building");
            Write($"SHELTER wall={Shelter.GetEdifice(map)} roof={Shelter.GetRoof(map)} occupied={string.Join(",",Shelter.GetThingList(map))} pos={h.Position}");
            Check(Shelter.GetEdifice(map)!=null && Shelter.Roofed(map),"building and roof survive aircraft reload");
            Check(rescue.Position==Relay && !rescue.Airborne && Claims.ClaimedBy(Relay)==rescue,"nearby pad still claimed by its own craft");
            Check(!h.CanSetDown(Shelter,Rot4.East) && !h.CanSetDown(Relay,Rot4.North),"reject roof and another vehicle");
            if(run.Contains("remote")){
                // A shrinking clear zone with no remaining pad near the aircraft or at home.
                foreach(var c in CellRect.CenteredOn(Shelter,27))
                    if(c!=Shelter && c.GetEdifice(map)==null && Claims.ClaimedBy(c)==null)
                        map.terrainGrid.SetTerrain(c,TerrainDefOf.WaterDeep);
                Flat(Relative(-3,-43),14,11);
                Check(!h.CanSetDown(Lake,Rot4.East),"departure pad no longer accessible");
            }
            h.CompFueledTravel.ConsumeFuel(h.CompFueledTravel.Fuel);
            h.SetAutomatic(FireGroup.Mounts,true);
            phase=7;return;
        }
        Flat(origin,54,46);
        foreach(var c in CellRect.CenteredOn(Lake,10,10))map.terrainGrid.SetTerrain(c,TerrainDefOf.WaterShallow);
        foreach(var c in CellRect.CenteredOn(Deep,9,10))map.terrainGrid.SetTerrain(c,TerrainDefOf.WaterDeep);
        dummy=Wall(-3,-8);map.roofGrid.SetRoof(Shelter,RoofDefOf.RoofConstructed);
        h=Make("Gannet",origin);
        rescue=Make("Lantern",Relay);
        var pilot=Crew(h,"pilot");Crew(rescue,"pilot");
        var light=Add(rescue,ThingDef.Named("LS_Belt"));
        var heavy=Add(rescue,ThingDef.Named("LS_Hammer"));
        Check(!rescue.Fit(0,heavy) && rescue.Fit(0,light) && !rescue.Fit(1,light),"legacy aircraft hardware and mount count limits");
        Check(rescue.inventory.innerContainer.TryDrop(light,Relative(-16,6),map,ThingPlaceMode.Near,out var dropped) && dropped==light,"remove actual fitted weapon from cargo");
        Check(rescue.Context(0).Gun==null && rescue.GunAt(0).Weapon==null,"remove stale fitted weapon");
        Check(!h.Fit(0,heavy),"reject weapon in another aircraft");
        Check(!h.Fit(0,Add(h,ThingDef.Named("LS_Lance"))),"Gannet cannot fit a cannon");
        map.roofGrid.SetRoof(Relative(1,2),RoofDefOf.RoofConstructed);
        Check(h.LiftProblem()!=null,"reject roof over an outer airframe cell");
        map.roofGrid.SetRoof(Relative(1,2),null);
        var site=GenAdj.OccupiedRect(Lake,Rot4.East,h.def.size);
        foreach(var c in site)
            if(c.GetTerrain(map)!=TerrainDefOf.WaterShallow || c.Roofed(map) || c.Fogged(map) || Claims.ClaimedBy(c)!=null || c.GetThingList(map).Count>0)
                Write($"LAKE  {c} terrain={c.GetTerrain(map)} roof={c.Roofed(map)} fog={c.Fogged(map)} claim={Claims.ClaimedBy(c)} things={string.Join(",",c.GetThingList(map))}");
        Check(site.All(c=>c.GetTerrain(map)==TerrainDefOf.WaterShallow),"entire approach pad is shallow water");
        Check(h.CanSetDown(Lake,Rot4.East),"Gannet accepts a clear shallow water pad");
        Check(!rescue.CanSetDown(Lake,Rot4.East),"Lantern rejects the same shallow water pad");
        var swimmer=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
        var edge=Lake+new IntVec3(3,0,1);
        GenSpawn.Spawn(swimmer,edge,map);
        Check(!h.CanSetDown(Lake,Rot4.East),"pawn under the outermost cell blocks a water landing");
        swimmer.DeSpawn();swimmer.Destroy();
        Check(h.CanSetDown(Lake,Rot4.East),"water landing available after pawn leaves");
        Check(!h.CanSetDown(Deep,Rot4.North),"deep water not a landing site");
        SwitchEngine(h);Check(h.Airborne,"takeoff gizmo");
        phase=1;
    }
    partial void RunCases(int elapsed,ref bool handled)
    {
        if(!run.StartsWith("systems")){RunMore(elapsed,ref handled);return;}
        handled=true;
        if(phase==1 && h.HoverReady){
            h.DisembarkAll();
            Check(h.AllPawnsAboard.Count==1 && !h.DeconstructibleBy(Faction.OfPlayer),"block airborne exit and deconstruction");
            Check(!h.CanLower(h.AllPawnsAboard[0],Relative(-4,0)),"pilot cannot leave by winch");
            Check(h.LandAt(Lake,Rot4.East),"begin water approach");phase=2;
        }
        if(phase==2 && !h.Airborne){
            Check(h.Position==Lake && h.Rotation==Rot4.East && Claims.ClaimedBy(Lake)==h,"touchdown on shallow water");
            Check(h.Lift(),"lift off from floats");phase=3;
        }
        if(phase==3 && h.HoverReady){
            Check(!h.Orbit(new IntVec3(1,0,1),20) && !h.FlyTo(new IntVec3(1,0,1)),"deny edge clipping");
            Check(h.FlyTo(Shelter),"fly toward shelter");
            phase=4;
        }
        if(phase==4 && h.HoverReady){
            Write($"SHELTER wall={Shelter.GetEdifice(map)} roof={Shelter.GetRoof(map)} occupied={string.Join(",",Shelter.GetThingList(map))} pos={h.Position}");
            Check(h.Position==Shelter && dummy.Spawned && !dummy.Destroyed,"fly over a roofed wall");
            Check(!LaunchButton(h).Disabled,"can depart from the air above a roof");
            Reload();return;
        }
        if(phase==7 && !h.Airborne){
            Check(h.CompFueledTravel.EmptyTank && !h.Automatic(FireGroup.Mounts) && h.Position!=Shelter && Claims.ClaimedBy(h.Position)==h,"fuel exhaustion forces safe touchdown and ceasefire");
            Check(Shelter.GetEdifice(map)!=null && !h.Lift(),"empty aircraft cannot relaunch");
            if(run.Contains("remote"))
                Check(h.Position.DistanceToSquared(Shelter)>625,"emergency search reaches beyond 25 cells");
            h.CompFueledTravel.Refuel(100);
            Check(h.Lift(),"relaunch after refuel");phase=8;
        }
        if(phase==8 && h.HoverReady){
            Check(h.FlyTo(origin),"start transit before pilot loss");
            HealthUtility.TryAnesthetize(h.GetHandler("pilot").thingOwner[0]);
            phase=9;
        }
        if(phase==9 && !h.Airborne){
            Check(!h.Lift() && h.GetHandler("pilot").thingOwner[0].Downed,"pilot incapacitation grounds aircraft");
            End("COMPLETE");
        }
    }
    partial void SetupMore(ref bool handled);
    partial void RunMore(int elapsed,ref bool handled);
}
