using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace LowSkies;

internal sealed class AmmoSupplyWindow : Window
{
    private readonly Helicopter ship;
    private readonly AmmoSupply plan;
    private bool automatic;
    private Vector2 scroll;
    private const float Step=56f;
    public override Vector2 InitialSize=>new Vector2(Math.Min(904,UI.screenWidth-20),
        Math.Min(UI.screenHeight-20,282+Step*Mathf.Clamp(plan.Rows.Count,1,7)));
    public AmmoSupplyWindow(Helicopter craft)
    {
        ship=craft;
        plan=new AmmoSupply(ship);
        automatic=ship.TopUpAtHome;
        forcePause=true;
        absorbInputAroundWindow=true;
        doCloseX=true;
        draggable=true;
    }
    private static void Label(Rect rect,string text,Color color,GameFont font=GameFont.Small,bool center=false)
    {
        var before=GUI.color;
        var style=Text.Font;
        var anchor=Text.Anchor;
        GUI.color=color;
        Text.Font=font;
        Text.Anchor=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
        Widgets.Label(rect,text.Truncate(rect.width));
        if(text.GetWidthCached()>rect.width)TooltipHandler.TipRegion(rect,text);
        GUI.color=before;
        Text.Font=style;
        Text.Anchor=anchor;
    }
    private static void Set(AmmoSupply.Row row,int value)
    {
        row.Target=Math.Clamp(value,0,AmmoSupply.MaxTarget);
        row.Scale=Math.Max(row.Target,row.Scale);
        row.Buffer=row.Target.ToString();
    }
    private void Save(bool fill)
    {
        ship.RememberSupply(plan,automatic);
        if(fill){
            int count=ship.RequestAmmo();
            if(count>0)Messages.Message($"{ship.LabelShortCap} requested {count:N0} {(count==1?"item":"items")} for the mounted guns.",ship,MessageTypeDefOf.TaskCompletion);
            else Messages.Message(ship.SupplyProblem()??"No ammunition available to load.",ship,MessageTypeDefOf.RejectInput);
        }
        Close();
    }
    private static float NameWidth(float w)=>Mathf.Clamp(w*.31f,148f,280f);
    private void DrawRow(int i,float w)
    {
        var row=plan.Rows[i];
        float y=i*Step, left=NameWidth(w);
        var area=new Rect(0,y,w,Step-2);
        if(i%2==0)Widgets.DrawBoxSolid(area,new Color(1,1,1,.045f));
        Widgets.DrawHighlightIfMouseover(area);
        var round=row.Type;
        Widgets.ThingIcon(new Rect(5,y+7,39,39),round);
        Widgets.InfoCardButton(left-27,y+15,round);
        Label(new Rect(51,y+5,left-82,24),round.LabelCap,Color.white);
        string side=ship.MountCount==1?"Mount":row.Mounts==3?"Both mounts":row.Mounts==1?"Left mount":"Right mount";
        if(row.Selected!=0)side+=ship.MountCount==1 || row.Selected==row.Mounts?" · Selected":
            row.Selected==1?" · Selected left":" · Selected right";
        Label(new Rect(51,y+27,left-54,22),side,row.Selected!=0?SkyUI.Sea:SkyUI.Muted,GameFont.Tiny);
        var guns=new Rect(left,y,62,Step);
        Label(guns,row.Magazine.ToString("N0"),Color.white,center:true);
        TooltipHandler.TipRegion(guns,"Ammo items already in the guns. These do not count toward your cargo target.");
        var cargo=new Rect(left+62,y,62,Step);
        Label(cargo,row.Loose.ToString("N0"),Color.white,center:true);
        TooltipHandler.TipRegion(cargo,$"{row.Loose:N0} in cargo"+(row.Pending>0?$"\n{row.Pending:N0} already ordered":""));
        var stock=new Rect(left+124,y,62,Step);
        Label(stock,ship.Airborne?"":row.Available.ToString("N0"),row.Available>0?Color.white:SkyUI.Muted,center:true);
        if(!ship.Airborne)TooltipHandler.TipRegion(stock,$"Available to haulers. Excludes forbidden or reserved stock.\n{row.Mass:0.####} kg each");
        float sliderX=left+(ship.Airborne?132f:194f);
        var slider=new Rect(sliderX,y+9,w-sliderX-213f,36);
        int value=Mathf.RoundToInt(Widgets.HorizontalSlider(slider,row.Target,0,row.Scale,true,roundTo:1f));
        if(value!=row.Target)Set(row,value);
        TooltipHandler.TipRegion(slider,$"Keep up to {row.Scale:N0} of this item in cargo. Type a precise target in the box.");
        float x=w-202;
        if(Widgets.ButtonText(new Rect(x,y+13,26,28),"−"))Set(row,row.Target-1);
        Widgets.TextFieldNumeric(new Rect(x+29,y+12,68,31),ref row.Target,ref row.Buffer,0,AmmoSupply.MaxTarget);
        row.Scale=Math.Max(row.Scale,row.Target);
        if(Widgets.ButtonText(new Rect(x+100,y+13,26,28),"+"))Set(row,row.Target+1);
        var load=new Rect(w-72,y,72,Step);
        bool ordered=!ship.cargoToLoad.NullOrEmpty();
        string amount=ship.Airborne?row.Missing.ToString("N0"):ordered?row.Pending.ToString("N0"):
            row.Request>0?"+"+row.Request.ToString("N0"):"0";
        bool shortfall=!ship.Airborne && !ordered && row.Request<row.Missing;
        Label(load,amount,shortfall?SkyUI.Amber:row.Request>0?SkyUI.Sea:SkyUI.Muted,center:true);
        TooltipHandler.TipRegion(load,ship.Airborne?"Still needed at the next landing.":ordered?"Already requested through Load cargo.":
            shortfall?$"Short by {row.Missing-row.Request:N0}. Check stock and payload.":"New items the haulers will bring.");
    }
    public override void DoWindowContents(Rect rect)
    {
        if(!ship.OnLiveMap || ship.Destroyed || ship.Faction!=Faction.OfPlayer){Close();return;}
        float w=rect.width,inside=w-18,left=NameWidth(inside),bottom=rect.height;
        bool busy=!ship.cargoToLoad.NullOrEmpty();
        Label(new Rect(0,0,w-36,36),ship.LabelShortCap+"   /   Ammo targets",Color.white,GameFont.Medium);
        Label(new Rect(0,38,w,25),"Set how much spare ammo to keep in cargo. Loaded magazines are separate.",SkyUI.Muted);
        void Header(float x,float width,string title,bool middle=true)=>
            Label(new Rect(x,74,width,22),title,SkyUI.Muted,GameFont.Tiny,middle);
        Header(8,left-10,"AMMUNITION",false);
        Header(left,62,"IN GUNS");
        Header(left+62,62,"CARGO");
        if(!ship.Airborne)Header(left+124,62,"STOCK");
        float sliderX=left+(ship.Airborne?132f:194f);
        Header(sliderX,inside-sliderX-75,"KEEP IN CARGO");
        Header(inside-72,72,ship.Airborne?"NEEDED":busy?"ORDERED":"LOAD");
        var clip=new Rect(0,99,w,bottom-225);
        Widgets.BeginScrollView(clip,ref scroll,new Rect(0,0,inside,Step*plan.Rows.Count));
        for(int i=0;i<plan.Rows.Count;i++)DrawRow(i,inside);
        Widgets.EndScrollView();
        plan.Recalculate();
        Widgets.DrawLineHorizontal(0,bottom-121,w);
        string block=ship.SupplyProblem();
        string summary=ship.Airborne?(automatic?
            "After landing at home, haulers will keep your spare ammo topped up.":
            "Automatic top-up is off. After landing, click “Save and load” to request ammunition."):block??
            $"Load {plan.Requested:N0}   ·   {plan.LoadMass:0.##} kg   ·   Cargo after loading   {plan.Used+plan.LoadMass:0.##} / {plan.Capacity:0.##} kg"+
            (plan.Short>0?$"   ·   Short by {plan.Short:N0}":"");
        if(busy && !ship.Airborne)summary=$"Order in progress   ·   Incoming cargo   {plan.PendingMass:0.##} kg   ·   Total   {plan.Used:0.##} / {plan.Capacity:0.##} kg";
        Label(new Rect(0,bottom-115,w,27),summary,plan.Short>0 && !ship.Airborne?SkyUI.Amber:SkyUI.Muted);
        var toggle=new Rect(0,bottom-82,288,28);
        Widgets.CheckboxLabeled(toggle,"Top up while parked at home",ref automatic);
        TooltipHandler.TipRegion(toggle,"Haulers bring missing ammo as it becomes available at home. Lowering a target leaves cargo aboard. Cancelling a delivery pauses top-ups until you save the targets again or land at home.");
        if(ship.SupplyPaused && automatic)
            Label(new Rect(310,bottom-82,w-310,28),"Paused. Save to resume automatic loading.",SkyUI.Amber);
        var clear=new Rect(0,bottom-39,132,37);
        if(Widgets.ButtonText(clear,"Clear targets"))
            foreach(var row in plan.Rows)Set(row,0);
        TooltipHandler.TipRegion(clear,"Set the targets to zero. Cargo stays aboard. Haulers finish any trip already in progress.");
        float end=ship.Airborne?w:w-156;
        if(Widgets.ButtonText(new Rect(end-249,bottom-39,105,37),"Cancel"))Close();
        if(Widgets.ButtonText(new Rect(end-135,bottom-39,135,37),"Save targets"))Save(false);
        if(ship.Airborne)return;
        var fill=new Rect(w-147,bottom-39,147,37);
        bool loadable=block==null && plan.Requested>0;
        if(Widgets.ButtonText(fill,"Save and load",active:loadable) && loadable)Save(true);
        TooltipHandler.TipRegion(fill,block??(loadable?"Save these targets and send haulers for the amounts shown.":"No additional ammunition can be requested right now."));
    }
}
