using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Vehicles;
using Verse;
using Verse.Sound;

namespace LowSkies;

// Keep the real VF tab, its selected pawn, its needs card and its info buttons.
// The roster is local UI state. World vehicles and all other VF tabs draw as usual.
public sealed partial class Helicopter
{
    private CrewRoster roster;
    internal CrewRoster Roster=>roster??=new CrewRoster(this);
}

[HarmonyPatch(typeof(ITab_Vehicle_Passengers))]
internal static class CrewTab
{
    static CrewRoster Active(ITab_Vehicle_Passengers tab)=>
        tab.Vehicle is Helicopter {OnLiveMap:true} h && h.Faction==Faction.OfPlayer &&
        !Ballistics.Unavailable && CrewRoster.Supported?h.Roster:null;

    [HarmonyPostfix,HarmonyPatch("UpdateSize")]
    static void Fit(ITab_Vehicle_Passengers __instance,ref Vector2 ___size,Pawn ___specificNeedsTabForPawn)
    {
        if(Active(__instance) is {} crew)___size=crew.Size(___specificNeedsTabForPawn);
    }

    [HarmonyPrefix,HarmonyPatch("FillTab")]
    static bool Draw(ITab_Vehicle_Passengers __instance,Vector2 ___size,ref Pawn ___specificNeedsTabForPawn,
        ref Vector2 ___thoughtScrollPosition)
    {
        if(Active(__instance) is not {} crew)return true;
        crew.Draw(___size,ref ___specificNeedsTabForPawn,ref ___thoughtScrollPosition);
        return false;
    }

    [HarmonyPrefix,HarmonyPatch("CloseTab")]
    static void Close(ITab_Vehicle_Passengers __instance)=>Active(__instance)?.Cancel();
}

internal sealed class CrewRoster
{
    // Use VF's existing operation for swaps, holder transfers, role checks and
    // notifications. If the signature changes, leave the original VF UI intact.
    private static readonly Action<Pawn,Pawn,IThingHolder> Transfer=AccessTools.Method(
        typeof(VehicleTabHelper_Passenger),"TransferPawn",new[]{typeof(Pawn),typeof(Pawn),typeof(IThingHolder)})
        ?.CreateDelegate<Action<Pawn,Pawn,IThingHolder>>();
    internal static bool Supported=>Transfer!=null;

    private const float Margin=9f, Top=58f, RowHeight=42f, VacancyHeight=30f;
    private static readonly Color Rule=new(1f,1f,1f,.14f),Stripe=new(1f,1f,1f,.034f);
    private static readonly Color Bad=new(1f,.52f,.45f),Meter=new(.21f,.76f,.81f);
    private readonly Helicopter ship;
    private readonly List<Row> rows=new(12);
    private Vector2 scroll;
    private Pawn held;
    private IThingHolder source;
    private CursorSettings.Type? cursor;
    private int shownFrame=-1;
    private int aboard,seats,exposed;
    private float height;
    internal CrewRoster(Helicopter h)=>ship=h;

    private readonly record struct Row(IThingHolder Holder,Pawn Person,int Index,int Free,float Y,float Height)
    {
        public VehicleRoleHandler Seat=>Holder as VehicleRoleHandler;
        public string Key=>Seat?.role.key;
        public bool Exposed(Helicopter h)=>h.ExposedGunner(Person);
        public string Title(Helicopter h)=>Exposed(h)?"Door gunner":Key switch{
            "pilot"=>"Pilot", "gunner"=>"Gunner",
            "passenger"=>"Passenger",
            "rescue"=>"Stretcher",null=>"Cargo",_=>Seat.role.label.CapitalizeFirst()
        };
    }

    private void Add(IThingHolder holder,Pawn pawn,int index,int free)
    {
        float step=free>0?VacancyHeight:RowHeight;
        if(holder is VehicleRoleHandler {role.key:"gunner"})step=RowHeight*ship.MountCount;
        var row=new Row(holder,pawn,index,free,height,step);
        rows.Add(row);
        height+=step;
        if(row.Exposed(ship))exposed++;
    }
    private void ReadSeats()
    {
        rows.Clear();height=0;aboard=seats=exposed=0;
        foreach(var seat in ship.handlers){
            var people=seat.thingOwner;
            seats+=seat.role.Slots;
            aboard+=people.Count;
            for(int i=0;i<people.Count;i++)Add(seat,people[i],i,0);
            if(seat.role.Slots>people.Count)Add(seat,null,people.Count,seat.role.Slots-people.Count);
        }
        foreach(var p in ship.AllInventoryPawns)Add(ship.inventory,p,0,0);
    }
    internal Vector2 Size(Pawn details)
    {
        ReadSeats();
        float width=646f;
        float wanted=Top+height+Margin;
        if(details!=null){
            var needs=NeedsCardUtility.GetSize(details);
            width=Mathf.Min(width,UI.screenWidth-needs.x);
            wanted=Mathf.Max(wanted,needs.y);
        }
        var pane=(MainTabWindow_Inspect)MainButtonDefOf.Inspect.TabWindow;
        return new Vector2(Mathf.Min(UI.screenWidth,Mathf.Max(430f,width)),Mathf.Min(wanted,pane.PaneTopY-32f));
    }

    // One header for the whole manifest. Keep the buttons and the magazine
    // column visible if VF opens the needs card beside a narrow game window.
    private readonly struct Columns
    {
        public readonly float Width,Role,Gun,Ammo,Needs,Buttons,Step;
        public Columns(float w)
        {
            Width=w;
            Buttons=w-49;
            Step=w>=510?Mathf.Clamp((w-410)/3f,36,46):0;
            Needs=Buttons-Step*3-5;
            Ammo=Needs-60;
            Role=w<550?103:124;
            Gun=Role+(w<550?84:94);
        }
    }

    private static void Label(Rect rect,string text,Color color,GameFont font=GameFont.Small,TextAnchor anchor=TextAnchor.MiddleLeft)
    {
        using(new TextBlock(font,anchor,color))Widgets.Label(rect,text.Truncate(rect.width));
    }
    private void Header(Columns c,string hint)
    {
        var box=new Rect(Margin,4,c.Width-17,25);
        Label(new Rect(box.x,box.y,110,25),$"{aboard} / {seats} aboard",Color.white);
        string cabin=exposed>0?$"{ship.CabinState}  ·  {exposed} exposed":ship.CabinState;
        Label(new Rect(box.x+118,box.y,206,25),cabin,exposed>0?SkyUI.Amber:SkyUI.Muted);
        if(c.Width>=526)
            Label(new Rect(box.x+318,box.y,box.width-318,25),hint,SkyUI.Muted,GameFont.Tiny,TextAnchor.MiddleRight);
        Widgets.DrawBoxSolid(new Rect(Margin,32,c.Width,25),new Color(.25f,.31f,.36f,.43f));
        void Head(float x,float width,string name,bool center=false)=>Label(new Rect(Margin+x,32,width,25),name,
            SkyUI.Muted,GameFont.Small,center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft);
        Head(7,c.Role-7,"Pawn");Head(c.Role,c.Gun-c.Role,"Seat");Head(c.Gun,c.Ammo-c.Gun,"Weapon");
        Head(c.Ammo,60,"Ammo",true);
        if(c.Step>0){
            Head(c.Needs,c.Step,"Mood",true);
            Head(c.Needs+c.Step,c.Step,"Food",true);
            Head(c.Needs+2*c.Step,c.Step,"Rest",true);
        }
    }

    private static void NeedBar(Rect box,Need need,float warning)
    {
        if(need==null)return;
        float value=Mathf.Clamp01(need.CurLevelPercentage);
        var track=new Rect(box.x+4,Mathf.Floor(box.center.y)-4,box.width-8,8);
        Widgets.DrawBoxSolid(track,new Color(.025f,.034f,.046f));
        Widgets.DrawBoxSolid(new Rect(track.x,track.y,track.width*value,track.height),
            value<warning?Bad:value<warning+.08f?SkyUI.Amber:Meter);
        if(Mouse.IsOver(box))TooltipHandler.TipRegion(box,need.LabelCap+"  "+value.ToStringPercent());
    }

    private static void Details(Pawn p,Columns c,float y,ref Pawn details,ref Vector2 thoughtScroll)
    {
        Widgets.InfoCardButton(c.Width-24,y-12,p);
        if(p.Dead || p.needs==null)return;
        bool selected=details==p;
        bool toggle=Widgets.ButtonImage(new Rect(c.Buttons,y-12,24,24),CaravanThingsTabUtility.SpecificTabButtonTex,
            selected?SkyUI.Sea:Color.white,GenUI.MouseoverColor,tooltip:"OpenSpecificTabButtonTip".Translate());
        if(c.Step>0){
            Rect Box(int n)=>new(c.Needs+n*c.Step,y-16,c.Step,32);
            NeedBar(Box(0),p.needs.mood,p.mindState?.mentalBreaker?.BreakThresholdMinor??.25f);
            NeedBar(Box(1),p.needs.food,.20f);
            NeedBar(Box(2),p.needs.rest,.20f);
            toggle|=Widgets.ButtonInvisible(new Rect(c.Needs,y-16,c.Step*3,32),false);
        }
        if(toggle){
            details=selected?null:p;
            thoughtScroll=Vector2.zero;
            (selected?SoundDefOf.TabClose:SoundDefOf.TabOpen).PlayOneShotOnCamera();
        }
    }

    private void Gun(int index,Columns c,float y,bool twin)
    {
        var shot=ship.Context(index);
        var gun=shot.Gun;
        float x=c.Gun;
        var box=new Rect(x,y-20,c.Needs-x,40);
        if(twin){
            Label(new Rect(x,y-10,15,20),index==0?"L":"R",SkyUI.Muted,GameFont.Tiny);
            x+=15;
        }
        if(gun==null){
            var label=shot.Door?(shot.Shooter?.equipment?.Primary==null?"Unarmed":"No usable gun"):"No gun fitted";
            Label(new Rect(x,y-12,c.Needs-x,24),label,SkyUI.Muted);
            return;
        }
        var station=ship.GunAt(index);
        var feed=Ballistics.Current.Inspect(shot);
        string status=WeaponState(shot,feed,station);
        bool warning=!station.Reloading && !feed.CanFire;
        Widgets.ThingIcon(new Rect(x,y-15,30,30),gun.WeaponDef);
        x+=35;
        string name=gun.WeaponDef.LabelCap;
        string title=gun.WeaponDef.defName switch{
            "LS_Lance"=>"Borer 20 mm","LS_Salvo"=>"Thistle rockets",_=>name
        };
        Label(new Rect(x,y-(status==null?12:20),c.Ammo-x,23),title,Color.white);
        if(status!=null)Label(new Rect(x,y,c.Ammo-x,19),status,warning?SkyUI.Amber:SkyUI.Muted,GameFont.Tiny);
        if(feed.Capacity>0)Label(new Rect(c.Ammo,y-12,60,24),$"{feed.Left}/{feed.Capacity}",
            warning?SkyUI.Amber:Color.white,GameFont.Small,TextAnchor.MiddleCenter);
        if(Mouse.IsOver(box)){
            string tip=name+"  ·  "+(shot.Door?"Door gun":ship.HardpointName(index))+
                $"\n{gun.Minimum:0}–{gun.Range:0.#} cells  ·  {station.Shots} fired";
            if(shot.Shooter!=null)tip+="  ·  Shooting "+shot.Skill;
            if(feed.Capacity>0 || feed.Cartridge!=null || feed.BlockReason!=null)tip+="\n"+feed.Summary;
            TooltipHandler.TipRegion(box,tip);
        }
    }
    private string WeaponState(FiringContext shot,Feed feed,Station station)
    {
        if(shot.Shooter==null)return "No gunner";
        if(!ship.GetHandler("gunner").CanOperateRole(shot.Shooter))return "Cannot fire";
        if(station.Reloading)return "Reloading";
        if(feed.BlockReason!=null || (!feed.Native && feed.Projectile==null))return "Unavailable";
        if(!feed.CanFire)return feed.CanLoad?(feed.Switching?"Change ammo":"Empty"):"No ammo";
        return station.Phase=="Ready"?null:station.Phase;
    }

    private void DrawPerson(Row row,Columns c,float y,ref Pawn details,ref Vector2 thoughtScroll)
    {
        var p=row.Person;
        bool vacant=p==null;
        if(vacant){
            Label(new Rect(8,y-12,c.Role-10,24),row.Free==1?"Empty":row.Free+" free",SkyUI.Muted);
        }else{
            Widgets.ThingIcon(new Rect(3,y-17,34,34),p);
            GenMapUI.DrawPawnLabel(p,new Rect(40,y-9,c.Role-46,18),1f,c.Role-50,null,GameFont.Small,false,false);
            var name=new Rect(0,y-18,c.Role,36);
            if(Mouse.IsOver(name) && held==null)TooltipHandler.TipRegion(name,p.LabelCap.ToString());
            Details(p,c,y,ref details,ref thoughtScroll);
        }
        string status=vacant?null:p.Dead?"Dead":p.Downed?"Downed":p.InMentalState?"Mental break":
            row.Key=="pilot" && !row.Seat.CanOperateRole(p)?"Unable to fly":null;
        bool exposed=row.Exposed(ship);
        bool side=exposed && status==null;
        if(side)status=ship.DoorSide(ship.GunnerPosition(p))>0?"Right door":"Left door";
        var role=new Rect(c.Role,y-(status==null?12:20),c.Gun-c.Role-3,23);
        string title=row.Title(ship);
        var face=title.GetWidthCached()>role.width?GameFont.Tiny:GameFont.Small;
        Label(role,title,vacant?SkyUI.Muted:exposed?SkyUI.Amber:Color.white,face);
        if(exposed && held==null && Mouse.IsOver(role))
            TooltipHandler.TipRegion(role,p.LabelShortCap+" is exposed to ground fire.");
        if(row.Key=="passenger" && !exposed && held==null && Mouse.IsOver(role))
            TooltipHandler.TipRegion(role,"Passengers with suitable weapons can act as door gunners when the doors open.");
        if(status!=null)Label(new Rect(c.Role,y,c.Gun-c.Role-3,19),status,side?SkyUI.Amber:Bad,GameFont.Tiny);
        if(row.Key=="gunner"){
            bool twin=ship.MountCount==2;
            for(int i=0;i<ship.MountCount;i++)Gun(i,c,y+(twin?(i==0?-21:21):0),twin);
        }else if(!vacant && row.Key is "passenger" or "rescue"){
            int position=ship.GunnerPosition(p);
            if(position>=0)Gun(ship.MountCount+position,c,y,false);
            else if(p.equipment?.Primary is {} weapon){
                Widgets.ThingIcon(new Rect(c.Gun,y-15,30,30),weapon);
                Label(new Rect(c.Gun+35,y-12,c.Needs-c.Gun-35,24),weapon.LabelCap,SkyUI.Muted);
            }
        }
    }

    private void Hand(CursorSettings.Type? next)
    {
        if(cursor==next)return;
        cursor=next;
        if(next.HasValue)CursorSettings.SetCursor(next.Value);
        else CursorSettings.Reset();
    }
    internal void Cancel(){held=null;source=null;Hand(null);}

    // A seat transfer is submitted once, on release, after drawing the list.
    // VF swaps only when the destination role is full. Never empty the pilot
    // seat in flight by dropping its occupant on a spare seat.
    private bool ValidDrop(Row row)
    {
        if(held==null || held.ParentHolder!=source || row.Holder==source)return false;
        bool swap=row.Seat is {AreSlotsAvailable:false};
        if(ship.Airborne && source is VehicleRoleHandler {RequiredForMovement:true} && !swap)return false;
        if(swap && (row.Person==null || source is not VehicleRoleHandler from || !from.CanOperateRole(row.Person)))return false;
        if(row.Seat==null)return held.ShouldAlwaysTransferToVehiclesCargo();
        // VF permits moving an incapable pawn into a free, non-driving
        // seat with a warning. A full-seat swap requires two able occupants.
        return !swap && !row.Seat.RequiredForMovement || row.Seat.CanOperateRole(held);
    }

    internal void Draw(Vector2 size,ref Pawn details,ref Vector2 thoughtScroll)
    {
        using var style=new TextBlock(GameFont.Small);
        var e=Event.current;
        if(held!=null && (Time.frameCount>shownFrame+1 || held.ParentHolder!=source || held.Destroyed ||
            e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape || e.type==EventType.MouseDown))Cancel();
        shownFrame=Time.frameCount;
        var clip=new Rect(Margin,Top,size.x-2*Margin,size.y-Top-Margin);
        bool inside=Mouse.IsOver(clip);
        bool overflow=height>clip.height;
        var c=new Columns(clip.width-(overflow?16:0));
        scroll.y=Mathf.Clamp(scroll.y,0f,Mathf.Max(0,height-clip.height));
        string hint=held==null?"Drag a pawn to change seats":"Drop on a seat";
        Row? target=null;
        bool hand=false;
        // Hit-test once in the same list coordinates as the rows, regardless
        // of nested GUI transforms or the inspector's position on the screen.
        var pointer=e.mousePosition-clip.position+scroll;
        Widgets.BeginScrollView(clip,ref scroll,new Rect(0,0,c.Width,height));
        try{
            for(int i=0;i<rows.Count;i++){
                var row=rows[i];
                var rect=new Rect(0,row.Y,c.Width,row.Height);
                if(rect.yMax<scroll.y || rect.yMin>scroll.y+clip.height)continue;
                if(i%2==0)Widgets.DrawBoxSolid(rect,Stripe);
                if(i>0 && rows[i-1].Holder!=row.Holder)Widgets.DrawLineHorizontal(0,row.Y,c.Width,Rule);
                if(inside && rect.Contains(pointer)){
                    if(held!=null && source!=row.Holder){
                        bool valid=ValidDrop(row);
                        Widgets.DrawBoxSolid(rect,valid?new Color(.26f,.62f,.8f,.26f):new Color(.86f,.22f,.13f,.19f));
                        if(valid){
                            target=row;
                            hint=row.Seat is {AreSlotsAvailable:false}?"Swap with "+row.Person.LabelShortCap:"Move to "+row.Title(ship);
                        }else hint="Cannot move to this seat";
                    }else if(held==null && row.Person!=null && pointer.x<c.Needs){
                        Widgets.DrawHighlight(rect);
                        hand=true;
                        if(e.type==EventType.MouseDown && e.button==0){
                            held=row.Person;source=row.Holder;
                            e.Use();SoundDefOf.Click.PlayOneShotOnCamera();
                        }
                    }
                }
                if(held!=null && row.Person==held)Widgets.DrawHighlightSelected(rect);
                DrawPerson(row,c,rect.center.y,ref details,ref thoughtScroll);
            }
        }finally{Widgets.EndScrollView();}
        Header(c,hint);
        Hand(held!=null?CursorSettings.Type.CloseHand:hand?CursorSettings.Type.OpenHand:null);
        if(held==null)return;
        if(e.rawType==EventType.MouseUp && e.button==0){
            var pawn=held;
            Cancel();
            if(e.type!=EventType.Used)e.Use();
            if(target is {} dest){
                Transfer(pawn,dest.Person,dest.Holder);
                ReadSeats();
            }
        }else if(e.type==EventType.Repaint){
            if(!Input.GetMouseButton(0))Cancel();
            else Widgets.ThingIcon(new Rect(e.mousePosition.x+6,e.mousePosition.y-15,32,32),held);
        }
    }
}
