using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace LowSkies;

// Each window is tied to one weapon on one hardpoint. A selection records
// the cartridge def, never a stack reference or a package-specific label.
internal sealed class AmmunitionWindow : Window
{
    private readonly Helicopter ship;
    private readonly int slot;
    private readonly GunSpec gun;
    private readonly List<ThingDef> rounds;
    private Vector2 scroll;
    private const float Step=49f;
    public override Vector2 InitialSize=>new Vector2(620f,248f+Step*Mathf.Clamp(rounds.Count,2,7));
    internal AmmunitionWindow(Helicopter craft,int mount)
    {
        ship=craft;slot=mount;
        gun=ship.Context(slot).Gun;
        rounds=Ballistics.Current.Choices(gun).Distinct().ToList();
        doCloseX=true;
        closeOnClickedOutside=true;
        forcePause=true;
        absorbInputAroundWindow=true;
        draggable=true;
    }
    private static void Label(Rect rect,string value,Color color,GameFont font=GameFont.Small)
    {
        var before=GUI.color;
        var style=Text.Font;
        var anchor=Text.Anchor;
        GUI.color=color;
        Text.Font=font;
        Text.Anchor=TextAnchor.MiddleLeft;
        Widgets.Label(rect,value.Truncate(rect.width));
        if(value.GetWidthCached()>rect.width)TooltipHandler.TipRegion(rect,value);
        GUI.color=before;
        Text.Font=style;
        Text.Anchor=anchor;
    }
    private void Pick(ThingDef type)
    {
        if(ship.ChooseAmmo(slot,type))Close();
    }
    private void Option(FiringContext shot,ThingDef round,int i,float w)
    {
        float y=i*Step;
        var rect=new Rect(0,y,w,Step-2);
        bool chosen=shot.Preferred==round;
        int cargo=shot.Available(round);
        if(chosen)Widgets.DrawBoxSolid(rect,new Color(.27f,.55f,.71f,.22f));
        else if(i%2==0)Widgets.DrawBoxSolid(rect,new Color(1f,1f,1f,.045f));
        Widgets.DrawHighlightIfMouseover(rect);
        Widgets.ThingIcon(new Rect(8,y+5,37,37),round);
        Label(new Rect(55,y+3,w-206,40),round.LabelCap,chosen?SkyUI.Sea:Color.white);
        Label(new Rect(w-143,y+3,72,40),cargo.ToString("N0"),cargo>0?Color.white:SkyUI.Muted);
        var button=new Rect(0,y,w-47,Step-2);
        if(Widgets.RadioButtonLabeled(button,"",chosen))Pick(round);
        Widgets.InfoCardButton(w-32,y+11,round);
        if(Mouse.IsOver(button)){
            var test=new FiringContext(ship,gun,shot.Shooter,false,round);
            var proposed=Ballistics.Current.Inspect(test);
            string note=proposed.CanFire || proposed.CanLoad?"":"Load this type into cargo before firing.\n";
            if(proposed.ManualOnly)note+="Requires a direct fire order.\n";
            if(proposed.Switching && !proposed.CanExchange)note+="Finish the current charge pack before changing types.\n";
            TooltipHandler.TipRegion(button,note+round.LabelCap);
        }
    }
    public override void DoWindowContents(Rect rect)
    {
        if(ship.Destroyed || !ship.OnLiveMap || ship.Faction!=Faction.OfPlayer){Close();return;}
        var shot=ship.Context(slot);
        if(shot.Gun!=gun || gun==null){Close();return;}
        float w=rect.width;
        var feed=Ballistics.Current.Inspect(shot);
        string title=ship.MountCount==1?"Mount ammunition":slot==0?"Left mount ammunition":"Right mount ammunition";
        Label(new Rect(0,0,w-36,37),title,Color.white,GameFont.Medium);
        string mag=feed.Capacity<=0?"Feeds from cargo":feed.Left==0?"Empty magazine":
            feed.Left+"/"+feed.Capacity+" loaded · "+(feed.Loaded?.LabelCap.ToString()??"");
        Label(new Rect(0,38,w,26),gun.WeaponDef.LabelCap+"   /   "+mag,SkyUI.Muted);
        if(Widgets.RadioButtonLabeled(new Rect(0,70,w-65,32),"Use available ammunition",shot.Preferred==null))
            Pick(null);
        float inside=w-18;
        Label(new Rect(0,111,w-180,22),"SUPPORTED AMMUNITION",SkyUI.Muted,GameFont.Tiny);
        Label(new Rect(inside-143,111,85,22),"IN CARGO",SkyUI.Muted,GameFont.Tiny);
        var clip=new Rect(0,136,w,rect.height-207);
        Widgets.BeginScrollView(clip,ref scroll,new Rect(0,0,inside,Step*rounds.Count));
        for(int i=0;i<rounds.Count;i++)Option(shot,rounds[i],i,inside);
        Widgets.EndScrollView();
        Widgets.DrawLineHorizontal(0,rect.height-63,w);
        string help=gun.Magazine!=null && Ballistics.Current is StandardAmmunition?
            (gun.Rocket?"One rocket uses 10 chemfuel or one high-explosive shell.":
             feed.UnitsPerItem==1?"One shot uses one steel.":$"One steel supplies {feed.UnitsPerItem} shots."):
            feed.Capacity>0?
            "Unused rounds go back to cargo on reload. The gun waits for the chosen type.":
            "The mount waits if the chosen round runs out. Use Ammo targets to request more.";
        Widgets.Label(new Rect(0,rect.height-57,w-253,58),help);
        if(Widgets.ButtonText(new Rect(w-242,rect.height-48,136,39),"Ammo targets"))
            Find.WindowStack.Add(new AmmoSupplyWindow(ship));
        if(Widgets.ButtonText(new Rect(w-96,rect.height-48,96,39),"Close"))Close();
    }
}
