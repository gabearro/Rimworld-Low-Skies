using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using SmashTools;
using UnityEngine;
using Vehicles;
using Verse;

namespace LowSkies;

// The native Pawns tab remains responsible for seats, needs and dragging.
// Append only the information that the passenger list cannot show.
[HarmonyPatch(typeof(VehicleTabHelper_Passenger),nameof(VehicleTabHelper_Passenger.DrawPassengersFor))]
internal static class CrewStations
{
    static void Postfix(ref float curY,Rect viewRect,VehiclePawn vehicle)
    {
        if(vehicle is not Helicopter {OnLiveMap:true} h || h.Faction!=Faction.OfPlayer ||
            Find.Selector.SingleSelectedThing!=h || Ballistics.Unavailable)return;
        float width=viewRect.width;
        bool title=false;
        for(int i=0;i<h.StationCount;i++){
            var shot=h.Context(i);
            if(shot.Gun==null && (!shot.Door || shot.Shooter==null))continue;
            if(!title){Widgets.ListSeparator(ref curY,width,"Weapons");title=true;}
            var station=h.GunAt(i);
            var gun=shot.Gun;
            var feed=Ballistics.Current.Inspect(shot);
            var box=new Rect(0,curY,width,48);
            Widgets.DrawHighlightIfMouseover(box);
            if(gun!=null)Widgets.ThingIcon(new Rect(2,curY+4,38,38),gun.WeaponDef);
            string who=shot.Shooter?.LabelShortCap.ToString()??"No gunner";
            string seat=!shot.Door?h.HardpointName(i):"Door "+(i+1-h.MountCount);
            bool exposed=shot.Door && h.DoorsExposed && !shot.Shooter.Downed && !shot.Shooter.Dead;
            if(exposed)seat+=h.DoorSide(i-h.MountCount)>0?" right":" left";
            string condition=shot.Shooter?.Downed==true?"Downed":exposed?"Exposed":
                shot.Door?h.CabinState:!h.CanShoot(i)?"Unmanned":station.Phase;
            string line=$"{seat}   ·   {who}   ·   {condition}";
            string detail=gun==null?"No usable gun":$"{gun.WeaponDef.LabelCap}   ·   {station.Shots} fired";
            if(gun!=null && feed.Capacity>0)detail+=$"   ·   {feed.Left}/{feed.Capacity} loaded";
            using(new TextBlock(GameFont.Small,TextAnchor.MiddleLeft)){
                Widgets.Label(new Rect(46,curY,width-46,24),line.Truncate(width-46));
                Text.Font=GameFont.Tiny;
                Widgets.Label(new Rect(46,curY+24,width-46,20),detail.Truncate(width-46));
            }
            string tip=line+"\n"+detail;
            if(shot.Shooter!=null)tip+="\nShooting "+shot.Skill;
            if(gun!=null)tip+=$"\n{gun.Minimum:0}–{gun.Range:0.#} cells   ·   {station.Phase}\n"+feed.Summary;
            if(exposed)tip+="\nThis rider can be hit from the ground.";
            TooltipHandler.TipRegion(box,tip);
            curY+=48f;
        }
    }
}

// Use the existing scroll view even when onboard inventory is empty. The
// pod belongs to its own ThingOwner and can only be unloaded on the ground.
[HarmonyPatch(typeof(ITab_Vehicle_Cargo),"DrawAdditionalRows")]
internal static class AircraftCargoRows
{
    static void Postfix(ref float curY,Rect rect)
    {
        if(Find.Selector.SingleSelectedThing is not Helicopter {OnLiveMap:true} h || h.Faction!=Faction.OfPlayer)return;
        if(h.UsesLooseAmmo()){
            var settings=new Rect(0,curY+5f,Math.Min(148f,rect.width),30f);
            if(Widgets.ButtonText(settings,"Ammo targets"))Find.WindowStack.Add(new AmmoSupplyWindow(h));
            curY+=40f;
        }
        if(h.Pod is not {} pod)return;
        Widgets.ListSeparator(ref curY,rect.width,pod.CargoSummary);
        if(!pod.Hold.innerContainer.Any){
            Widgets.Label(new Rect(2,curY,rect.width-4,24),"The freight pod is empty.");
            curY+=26;return;
        }
        foreach(var group in pod.Hold.innerContainer.GroupBy(item=>item.LabelNoCount)){
            var item=group.First();
            var row=new Rect(0,curY,rect.width,30);
            Widgets.DrawHighlightIfMouseover(row);
            Widgets.ThingIcon(new Rect(4,curY,27,27),item);
            var label=group.Key.CapitalizeFirst()+"   × "+group.Sum(x=>x.stackCount).ToString("N0");
            Widgets.Label(new Rect(36,curY+3,rect.width-66,25),label.Truncate(rect.width-66));
            Widgets.InfoCardButton(rect.width-24,curY+2,item);
            TooltipHandler.TipRegion(row,label+"\nLower the pod to unload it. Its contents are separate from onboard cargo.");
            curY+=30;
        }
    }
}
