using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace LowSkies;

// Fitting is a parked operation. VF owns the crew and cargo tabs.
internal sealed class FlightPanel : Window
{
    private readonly Helicopter ship;
    private static int Offset=>Ballistics.Unavailable?70:46;
    public override Vector2 InitialSize=>new Vector2(746,140+Offset+ship.MountCount*80);
    public FlightPanel(Helicopter craft)
    {
        ship=craft;
        doCloseX=true;
        closeOnClickedOutside=true;
        absorbInputAroundWindow=true;
        forcePause=true;
        draggable=true;
    }
    private static void Label(Rect rect,string text,Color color,GameFont font=GameFont.Small)
    {
        var before=GUI.color;
        var style=Text.Font;
        var align=Text.Anchor;
        GUI.color=color;
        Text.Font=font;
        Text.Anchor=TextAnchor.MiddleLeft;
        Widgets.Label(rect,text.Truncate(rect.width));
        if(text.GetWidthCached()>rect.width)TooltipHandler.TipRegion(rect,text);
        GUI.color=before;
        Text.Font=style;
        Text.Anchor=align;
    }
    private void Customize()
    {
        Close();
        ship.ShowCustomize();
    }
    private void FitMenu(int i)
    {
        var entries=new List<FloatMenuOption>{new FloatMenuOption("Install an aircraft weapon in Customize",Customize)};
        var s=ship.GunAt(i);
        if(s.Weapon!=null)entries.Add(new FloatMenuOption("Unfit · keep in cargo",()=>ship.Fit(i,null)));
        foreach(var item in ship.inventory.innerContainer)
        {
            if(item==s.Weapon || (!item.def.IsRangedWeapon && item.def.GetModExtension<AircraftWeapon>()==null))continue;
            string reason=ship.FitProblem(i,item);
            string label=item.LabelCap+" · "+item.GetStatValue(StatDefOf.Mass).ToString("0.#")+" kg";
            if(reason!=null)label+=" · "+reason;
            entries.Add(new FloatMenuOption(label,reason==null?()=>ship.Fit(i,item):null));
        }
        if(entries.Count==1)entries.Add(new FloatMenuOption("Use Load cargo to bring a colony gun aboard.",null));
        SkyUI.Menu(entries);
    }
    private void AmmoMenu(int i)=>Find.WindowStack.Add(new AmmunitionWindow(ship,i));
    private void SupplyMenu()=>Find.WindowStack.Add(new AmmoSupplyWindow(ship));
    private void Row(int index,Rect row)
    {
        var shot=ship.Context(index);
        var gun=shot.Gun;
        var station=ship.GunAt(index);
        string role=ship.MountCount==2?(index==0?"LEFT MOUNT":"RIGHT MOUNT"):"MOUNT";
        bool installed=ship.InstalledGun(index)!=null;
        string source=installed?"Upgrade":gun!=null?"From cargo":"Empty";
        Widgets.DrawBoxSolid(row,new Color(1,1,1,index%2==0?.058f:.028f));
        Label(new Rect(13,row.y+13,112,20),role,SkyUI.Amber,GameFont.Tiny);
        Label(new Rect(13,row.y+34,112,24),source,Color.white);
        float x=128;
        var item=gun?.Weapon;
        if(item!=null)Widgets.ThingIcon(new Rect(x,row.y+12,47,47),item);
        else if(gun?.Integrated==true)Widgets.ThingIcon(new Rect(x,row.y+12,47,47),gun.WeaponDef);
        x+=58;
        float width=row.width-x-174;
        string weapon=gun?.Integrated==true?gun.WeaponDef.LabelCap.ToString():item?.LabelCap.ToString()??"No weapon fitted";
        Label(new Rect(x,row.y+3,width,25),weapon,Color.white);
        string supply="Fits a reusable ranged weapon from cargo";
        string state="or an aircraft weapon upgrade.";
        bool waiting=false;
        if(gun!=null){
            var feed=Ballistics.Current.Inspect(shot);
            supply=feed.Summary;
            waiting=feed.BlockReason!=null;
            if(station.Cartridge!=null && feed.Reserve>=0){
                supply=station.Cartridge.LabelCap+" · "+shot.Available(station.Cartridge)+" in cargo";
                waiting=!(feed.CanFire || feed.CanLoad);
                if(!feed.CanExchange)supply=feed.Summary;
                else if(waiting)supply="Waiting for "+station.Cartridge.LabelCap+" · "+shot.Available(station.Cartridge)+" in cargo";
                else if(feed.Capacity>0)supply+=" · "+(feed.Switching?"Switch on reload":feed.Left+"/"+feed.Capacity+" loaded");
            }
            state=$"{gun.Minimum:0}–{gun.Range:0.#} cells  ·  "+(gun.Rocket?"Manual rocket":gun.Burst+" per burst");
            if(feed.ManualOnly && !gun.Rocket)state+="  ·  Manual";
            if(station.Cartridge!=null && feed.Reserve>=0)TooltipHandler.TipRegion(new Rect(x,row.y,width,70),"Only "+station.Cartridge.LabelCap+" will fire. "+feed.Summary+
                (feed.Switching?" Unused rounds return to cargo when the gunner reloads.":""));
        }
        Label(new Rect(x,row.y+27,width,19),supply,waiting?SkyUI.Amber:SkyUI.Muted,GameFont.Tiny);
        Label(new Rect(x,row.y+46,width,20),state,SkyUI.Muted,GameFont.Tiny);
        bool ammo=gun!=null && Ballistics.Current.Choices(gun).Any();
        if(!ship.Refitting && Widgets.ButtonText(new Rect(row.width-82,row.y+19,72,33),installed?"Refit":gun==null?"Fit":"Change")){
            if(installed)Customize();else FitMenu(index);
        }
        if(ammo && Widgets.ButtonText(new Rect(row.width-161,row.y+19,72,33),"Ammo"))AmmoMenu(index);
    }
    public override void DoWindowContents(Rect rect)
    {
        if(ship.Airborne || !ship.OnLiveMap || ship.Destroyed || ship.Faction!=Faction.OfPlayer){Close();return;}
        float w=rect.width;
        Label(new Rect(0,0,w-262,36),ship.LabelShortCap+"   /   Fit weapons",Color.white,GameFont.Medium);
        if(Ballistics.Unavailable)Label(new Rect(0,36,w,23),"CE adapter missing. Check the installed files and load order.",SkyUI.Amber);
        float cargo=MassUtility.InventoryMass(ship);
        float cap=ship.GetStatValue(VehicleStatDefOf.CargoCapacity);
        var manifest=new Rect(w-235,5,205,27);
        Label(manifest,$"Cargo   {cargo:0.##} / {cap:0.##} kg",cargo>cap?SkyUI.Amber:Color.white);
        if(Mouse.IsOver(manifest)){
            float mounted=0f;
            for(int i=0;i<ship.MountCount;i++)mounted+=ship.InstalledGun(i)?.BaseMass??0f;
            string storage=ship.Spec.freightHook?"Onboard capacity":"Airframe capacity";
            string detail=(cargo>cap+.001f?$"Over capacity by {cargo-cap:0.##} kg":$"{Mathf.Max(0,cap-cargo):0.##} kg of cargo space left")+
                $"\n{storage}   {cap+mounted:0.##} kg"+
                (mounted>0f?$"\nInstalled weapons   −{mounted:0.##} kg":"")+
                $"\nOnboard cargo   −{cargo:0.##} kg"+
                (ship.Pod is {} pod?$"\n\n{pod.CargoSummary}\nThe {pod.def.BaseMass:0} kg frame takes up no cargo space.":"");
            TooltipHandler.TipRegion(manifest,detail);
        }
        for(int i=0;i<ship.MountCount;i++)Row(i,new Rect(0,Offset+80*i,w,73));
        Widgets.DrawLineHorizontal(0,rect.height-104,w);
        bool supply=ship.UsesLooseAmmo();
        string help="Fitted weapons and loaded ammunition count toward the weight limit.";
        if(supply)help+=" Ammo targets apply to spares in cargo.";
        Widgets.Label(new Rect(0,rect.height-98,w,52),help);
        if(Widgets.ButtonText(new Rect(w-126,rect.height-41,126,37),"Done"))Close();
        if(Widgets.ButtonText(new Rect(w-276,rect.height-41,140,37),"Customize"))Customize();
        if(supply && Widgets.ButtonText(new Rect(w-426,rect.height-41,140,37),"Ammo targets"))
            SupplyMenu();
    }
}
