using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace LowSkies;

// A small manifest shared by all five craft. The panel reads the real VF seats
// and ThingOwners each frame, so using the normal cargo tab updates it too.
internal sealed class FlightPanel : Window
{
    private readonly Helicopter ship;
    private Vector2 scroll;
    public override Vector2 InitialSize=>new Vector2(746,Math.Min(698,352+ship.StationCount*81));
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
        bool ready=ship.CanShoot(index);
        string role=shot.Door?"DOOR "+(1+index-ship.MountCount):ship.MountCount==2?(index==0?"LEFT MOUNT":"RIGHT MOUNT"):"MOUNT";
        if(shot.Door && shot.Shooter!=null && ship.Airborne && (ship.DoorsRequested || ship.DoorsExposed))
            role+=ship.DoorSide(index-ship.MountCount)>0?" · RIGHT":" · LEFT";
        string who=shot.Shooter?.LabelShortCap.ToString() ?? "Vacant";
        string info=shot.Shooter==null?"Seat unoccupied":!ready && gun!=null?"Unable to shoot":"Shooting "+shot.Skill;
        bool exposed=shot.Door && ship.DoorsExposed && shot.Shooter!=null && !shot.Shooter.Downed && !shot.Shooter.Dead;
        if(shot.Shooter?.Downed==true)info="Downed";
        else if(exposed)info=ready?"Exposed · Skill "+shot.Skill:"Exposed";
        Widgets.DrawBoxSolid(row,new Color(1,1,1,index%2==0?.058f:.028f));
        Widgets.DrawBoxSolid(new Rect(row.x,row.y,3,row.height),shot.Door?SkyUI.Sea:SkyUI.Amber);
        Label(new Rect(13,row.y+4,124,20),role,shot.Door?SkyUI.Sea:SkyUI.Amber,GameFont.Tiny);
        Label(new Rect(13,row.y+23,124,24),who,Color.white);
        Label(new Rect(13,row.y+47,124,20),info,exposed?SkyUI.Amber:SkyUI.Muted,GameFont.Tiny);
        float x=148;
        var item=gun?.Weapon ?? (shot.Door?shot.Shooter?.equipment?.Primary:null);
        if(item!=null)Widgets.ThingIcon(new Rect(x,row.y+12,47,47),item);
        else if(gun?.Integrated==true)Widgets.ThingIcon(new Rect(x,row.y+12,47,47),gun.WeaponDef);
        x+=58;
        float width=row.width-x-174;
        string weapon=gun?.Integrated==true?gun.WeaponDef.LabelCap.ToString():gun?.Weapon.LabelCap.ToString() ?? (item!=null?"Incompatible weapon":shot.Door?"No personal weapon":"Empty cradle");
        Label(new Rect(x,row.y+3,width,25),weapon,Color.white);
        string supply=shot.Door?"Equip a firearm before boarding.":"Customize or fit a gun from cargo.";
        string state=shot.Door?"Personal weapon":"Reusable ranged weapons";
        bool waiting=false;
        if(gun!=null){
            var feed=Ballistics.Current.Inspect(shot);
            supply=feed.Summary;
            waiting=feed.BlockReason!=null;
            if(station.Cartridge!=null){
                supply=station.Cartridge.LabelCap+" · "+shot.Available(station.Cartridge)+" in cargo";
                waiting=!(feed.CanFire || feed.CanLoad);
                if(!feed.CanExchange)supply=feed.Summary;
                else if(waiting)supply="Waiting for "+station.Cartridge.LabelCap+" · "+shot.Available(station.Cartridge)+" in cargo";
                else if(feed.Capacity>0)supply+=" · "+(feed.Switching?"Switch on reload":feed.Left+"/"+feed.Capacity+" loaded");
            }
            state=$"{gun.Minimum:0}–{gun.Range:0.#} cells  ·  "+(gun.Rocket?"Manual rocket":gun.Burst+" per burst");
            if(!ship.Airborne && gun.Integrated)state+="  ·  Installed";
            if(feed.ManualOnly && !gun.Rocket)state+="  ·  Manual";
            if(ship.Airborne)state+="  ·  "+(!ready?"No operator":shot.Door && (!ship.DoorsOpen || !ship.DoorsRequested || !ship.DoorsExposed)?ship.CabinState:shot.Door && station.Target.IsValid && !ship.InDoorArc(index-ship.MountCount,station.Target.Cell)?"Behind hull":feed.BlockReason!=null?"Unavailable":!feed.CanFire && !feed.CanLoad?"Empty":station.Phase);
            if(station.Cartridge!=null)TooltipHandler.TipRegion(new Rect(x,row.y,width,70),"Only "+station.Cartridge.LabelCap+" will fire. "+feed.Summary+
                (feed.Switching?" Unused rounds return to cargo when the gunner reloads.":""));
        }
        else if(item!=null)supply="Use a reusable direct-fire gun at the door.";
        Label(new Rect(x,row.y+27,width,19),supply,waiting?SkyUI.Amber:SkyUI.Muted,GameFont.Tiny);
        Label(new Rect(x,row.y+46,width,20),state,SkyUI.Muted,GameFont.Tiny);
        if(!shot.Door){
            bool ammo=gun!=null && Ballistics.Current.Choices(gun).Any();
            if(!ship.Airborne && !ship.Refitting){
                bool installed=ship.InstalledGun(index)!=null;
                if(Widgets.ButtonText(new Rect(row.width-82,row.y+19,72,33),installed?"Refit":gun==null?"Fit":"Change")){
                    if(installed)Customize();else FitMenu(index);
                }
            }
            if(ammo && Widgets.ButtonText(new Rect(row.width-(ship.Airborne?84:161),row.y+19,72,33),"Ammo"))AmmoMenu(index);
        }
        if(gun!=null && ship.Airborne)Label(new Rect(row.width-161,row.y+21,76,27),station.Shots+" fired",SkyUI.Muted,GameFont.Tiny);
    }
    public override void DoWindowContents(Rect rect)
    {
        if(!ship.OnLiveMap || ship.Destroyed || ship.Faction!=Faction.OfPlayer){Close();return;}
        float w=rect.width;
        var pilot=ship.GetHandler("pilot");
        string pilotName=pilot.thingOwner.Count==0?"No pilot":pilot.thingOwner[0].LabelShortCap.ToString();
        Label(new Rect(0,0,w-34,36),ship.LabelShortCap+"   /   "+(ship.Airborne?"Flight crew":"Fit weapons"),Color.white,GameFont.Medium);
        string backend=Ballistics.Unavailable?"CE adapter missing. Check the installed files and load order.":Ballistics.Current.Description;
        Label(new Rect(0,36,w,23),backend,SkyUI.Amber);
        var fuel=ship.CompFueledTravel;
        float cargo=MassUtility.InventoryMass(ship);
        float cap=ship.GetStatValue(VehicleStatDefOf.CargoCapacity);
        string occupancy=ship.AllPawnsAboard.Count+" / "+ship.handlers.Sum(s=>s.role.Slots)+" seats";
        var manifest=new Rect(0,66,w,25);
        string onboard=ship.Spec.freightHook?"Onboard ":"";
        Label(manifest,$"{ship.Mode}  ·  {pilotName}  ·  {occupancy}  ·  {fuel.Fuel:0.#} fuel  ·  {onboard}{cargo:0.#} / {cap:0.#} kg",Color.white);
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
        string special=ship.Spec.freightHook?(ship.Pod is {} attached
            ?$"{attached.CargoSummary}   ·   Separate from onboard storage"
            :$"No pod attached   ·   Hover within {ship.SlingReach} cells of a packed pod and choose Hook pod."):
            ship.RescueRadius>0?($"Squad winch · {ship.RescueRadius} cells"+(ship.GetHandler("rescue") is {} beds?$"  /  Litter spaces used · {beds.thingOwner.Count} of {beds.role.Slots}":"  /  Deploy troops and recover to free seats.")):
            "A single mount gunner operates all fitted weapons. Fire rockets separately.";
        Label(new Rect(0,92,w,24),special,SkyUI.Muted);
        var clip=new Rect(0,127,w,Math.Max(84,rect.height-251));
        var inside=new Rect(0,0,w-18,ship.StationCount*80);
        Widgets.BeginScrollView(clip,ref scroll,inside);
        for(int i=0;i<ship.StationCount;i++)Row(i,new Rect(0,80*i,inside.width,73));
        Widgets.EndScrollView();
        Widgets.DrawLineHorizontal(0,rect.height-115,w);
        bool supply=ship.UsesLooseAmmo();
        string help=ship.Airborne?"Door fire opens the cabin. Ground fire can hit exposed riders from their side. Close doors stops the riders. Cease fire stops all weapons.":
            "Use Customize for aircraft guns or fit a reusable ranged weapon from cargo."+
            (supply?" Choose the round under Ammo and the amount to carry under Ammo targets.":"");
        Widgets.Label(new Rect(0,rect.height-106,w,55),help);
        if(Widgets.ButtonText(new Rect(w-126,rect.height-41,126,37),"Done"))Close();
        if(!ship.Airborne && Widgets.ButtonText(new Rect(w-276,rect.height-41,140,37),"Customize"))Customize();
        if(supply && Widgets.ButtonText(new Rect(w-(ship.Airborne?275:426),rect.height-41,140,37),"Ammo targets"))
            SupplyMenu();
        if(ship.Pod!=null && Widgets.ButtonText(new Rect(0,rect.height-41,156,37),"Pod contents")){
            Find.WindowStack.Add(new Dialog_MessageBox(ship.Pod.CargoManifest()));
        }
    }
}
