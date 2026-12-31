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
    private void FitMenu(int i)
    {
        var entries=new List<FloatMenuOption>();
        var s=ship.GunAt(i);
        if(s.Weapon!=null)entries.Add(new FloatMenuOption("Unfit · keep in cargo",()=>ship.Fit(i,null)));
        foreach(var item in ship.inventory.innerContainer)
        {
            if(item==s.Weapon || (!item.def.IsRangedWeapon && item.def.GetModExtension<AircraftWeapon>()==null))continue;
            string reason=ship.FitProblem(i,item);
            string label=item.LabelCap+" · "+item.GetStatValue(StatDefOf.Mass).ToString("0.#")+" kg";
            if(reason!=null)label+=" — "+reason;
            entries.Add(new FloatMenuOption(label,reason==null?()=>ship.Fit(i,item):null));
        }
        if(entries.Count==0)entries.Add(new FloatMenuOption("Use Load cargo to bring a weapon aboard first.",null));
        SkyUI.Menu(entries);
    }
    private void AmmoMenu(int i)
    {
        var shot=ship.Context(i);
        var options=new List<FloatMenuOption>{
            new FloatMenuOption("Use available ammunition",()=>ship.ChooseAmmo(i,null))};
        foreach(var ammo in Ballistics.Current.Choices(shot.Gun)){
            int count=shot.Available(ammo);
            options.Add(new FloatMenuOption(ammo.LabelCap+"  × "+count,()=>ship.ChooseAmmo(i,ammo)));
        }
        SkyUI.Menu(options);
    }
    private void Row(int index,Rect row)
    {
        var shot=ship.Context(index);
        var gun=shot.Gun;
        var station=ship.GunAt(index);
        bool ready=ship.CanShoot(index);
        string role=shot.Door?"DOOR "+(1+index-ship.MountCount):"MOUNT "+(index+1);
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
        x+=58;
        float width=row.width-x-174;
        string weapon=gun?.Weapon.LabelCap.ToString() ?? (item!=null?"Incompatible weapon":shot.Door?"No personal weapon":"Empty cradle");
        Label(new Rect(x,row.y+3,width,25),weapon,Color.white);
        string supply=shot.Door?"Equip a firearm before boarding.":"Fit from loaded cargo.";
        string state=shot.Door?"Personal weapon":"Limit "+ship.Spec.maxGunMass.ToString("0.#")+" kg";
        if(gun!=null){
            var feed=Ballistics.Current.Inspect(shot);
            supply=feed.Summary;
            state=$"{gun.Minimum:0}–{gun.Range:0.#} cells  ·  "+(gun.Rocket?"Manual rocket":gun.Burst+" per burst");
            if(ship.Airborne)state+="  ·  "+(!ready?"No operator":shot.Door && (!ship.DoorsOpen || !ship.DoorsRequested || !ship.DoorsExposed)?ship.CabinState:shot.Door && station.Target.IsValid && !ship.InDoorArc(index-ship.MountCount,station.Target.Cell)?"Behind hull":!feed.CanFire && !feed.CanLoad?"Empty":station.Phase);
            if(station.Cartridge!=null)TooltipHandler.TipRegion(new Rect(x,row.y,width,70),"Selected ammunition — "+station.Cartridge.LabelCap+". A loaded magazine is used first.");
        }
        else if(item!=null)supply="Use a repeating, direct-fire gun.";
        Label(new Rect(x,row.y+27,width,19),supply,SkyUI.Muted,GameFont.Tiny);
        Label(new Rect(x,row.y+46,width,20),state,SkyUI.Muted,GameFont.Tiny);
        if(!shot.Door){
            bool ammo=gun!=null && Ballistics.Current.Choices(gun).Skip(1).Any();
            if(!ship.Airborne && Widgets.ButtonText(new Rect(row.width-82,row.y+19,72,33),gun==null?"Fit":"Change"))FitMenu(index);
            if(ammo && Widgets.ButtonText(new Rect(row.width-(ship.Airborne?84:161),row.y+19,72,33),"Ammo"))AmmoMenu(index);
        }
        if(gun!=null && ship.Airborne)Label(new Rect(row.width-161,row.y+21,76,27),station.Shots+" fired",SkyUI.Muted,GameFont.Tiny);
    }
    public override void DoWindowContents(Rect rect)
    {
        if(!ship.Spawned || ship.Destroyed || ship.Faction!=Faction.OfPlayer){Close();return;}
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
        Label(new Rect(0,66,w,25),$"{ship.Mode}  ·  {pilotName}  ·  {occupancy}  ·  {fuel.Fuel:0.#} fuel  ·  {cargo:0.#} / {cap:0} kg",Color.white);
        string special=ship.Spec.freightHook?(ship.Pod==null?$"Hook clear · pick up a packed pod within {ship.SlingReach} cells.":$"On hook · {ship.Pod.Hold.MassUsage:0.#} kg of freight plus {ship.Pod.def.BaseMass:0} kg frame"):
            ship.RescueRadius>0?$"Hoist · {ship.RescueRadius} cells  /  Litter spaces used · {ship.GetHandler("rescue").thingOwner.Count} of {ship.GetHandler("rescue").role.Slots}":
            "A single mount gunner operates all fitted weapons. Fire rockets separately.";
        Label(new Rect(0,92,w,24),special,SkyUI.Muted);
        var clip=new Rect(0,127,w,Math.Max(84,rect.height-251));
        var inside=new Rect(0,0,w-18,ship.StationCount*80);
        Widgets.BeginScrollView(clip,ref scroll,inside);
        for(int i=0;i<ship.StationCount;i++)Row(i,new Rect(0,80*i,inside.width,73));
        Widgets.EndScrollView();
        Widgets.DrawLineHorizontal(0,rect.height-115,w);
        string help=ship.Airborne?"Door fire opens the cabin. Ground fire can hit exposed riders from their side. Close doors stops the riders. Cease fire stops all weapons.":
            "Load a weapon as cargo, then fit it while parked. Board a mount gunner to operate it. Door shooters use their equipped firearms.";
        Widgets.Label(new Rect(0,rect.height-106,w,55),help);
        if(Widgets.ButtonText(new Rect(w-126,rect.height-41,126,37),"Done"))Close();
        if(ship.Pod!=null && Widgets.ButtonText(new Rect(0,rect.height-41,156,37),"Pod contents")){
            string contents=string.Join("\n",ship.Pod.Hold.innerContainer.Select(t=>t.LabelCap.ToString()));
            Find.WindowStack.Add(new Dialog_MessageBox(contents.NullOrEmpty()?"The freight pod is empty.":contents));
        }
    }
}
