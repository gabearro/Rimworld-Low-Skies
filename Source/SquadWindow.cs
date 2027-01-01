using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace LowSkies;

internal sealed class SquadWindow : Window
{
    private readonly Helicopter ship;
    private readonly bool extracting;
    private readonly List<Pawn> roster;
    private readonly HashSet<Pawn> selected=new();
    private Vector2 scroll;
    private const float RowHeight=54f;
    public override Vector2 InitialSize=>new(556f,249f+RowHeight*Mathf.Clamp(roster.Count,2,7));

    internal SquadWindow(Helicopter craft,bool pickup)
    {
        ship=craft;
        extracting=pickup;
        roster=ship.SquadCandidates(extracting);
        SelectTeam();
        doCloseX=true;
        closeOnClickedOutside=true;
        forcePause=true;
        absorbInputAroundWindow=true;
        draggable=true;
    }
    private void SelectTeam()
    {
        selected.Clear();
        var people=new List<Pawn>();
        // A drafted fireteam may be right beside a hauler. Do not select
        // working bystanders by default. They can still be checked manually.
        bool teamInPosition=extracting && roster.Any(p=>p.Drafted || p.Downed);
        foreach(var p in roster){
            if(teamInPosition && !p.Drafted && !p.Downed)continue;
            if(!extracting && ship.FlightCrew(p))continue;
            people.Add(p);
            if(ship.SquadProblem(people,extracting)==null)selected.Add(p);
            else people.RemoveAt(people.Count-1);
        }
    }
    private static void Label(Rect rect,string text,GameFont font,Color color)
    {
        var old=Text.Font;
        var before=GUI.color;
        Text.Font=font;GUI.color=color;
        Widgets.Label(rect,text.Truncate(rect.width));
        if(text.GetWidthCached()>rect.width)TooltipHandler.TipRegion(rect,text);
        GUI.color=before;Text.Font=old;
    }
    private void Row(Pawn pawn,int i,float w)
    {
        float y=i*RowHeight;
        var row=new Rect(0,y,w,RowHeight-3);
        bool tick=selected.Contains(pawn);
        if(tick)Widgets.DrawBoxSolid(row,new Color(.27f,.55f,.71f,.17f));
        else if(i%2==0)Widgets.DrawBoxSolid(row,new Color(1f,1f,1f,.04f));
        Widgets.DrawHighlightIfMouseover(row);
        Widgets.ThingIcon(new Rect(8,y+5,41,41),pawn);
        string role=extracting?(pawn.Downed?"Downed":"Standing"):
            ship.FlightCrew(pawn)?"Mount gunner":ship.GetHandler("doors").thingOwner.Contains(pawn)?"Door shooter":"Passenger";
        if(extracting)role+="  ·  "+pawn.Position.DistanceTo(ship.Position).ToString("0.#")+" cells";
        string gear=pawn.equipment?.Primary?.LabelCap.ToString()??"Unarmed";
        Label(new Rect(58,y+4,w-111,25),pawn.LabelShortCap,GameFont.Small,Color.white);
        Label(new Rect(58,y+27,w-111,21),role+"  ·  "+gear,GameFont.Tiny,pawn.Downed?SkyUI.Amber:SkyUI.Muted);
        Widgets.Checkbox(w-36,y+13,ref tick);
        if(Widgets.ButtonInvisible(new Rect(0,y,w-40,RowHeight-3)))tick=!tick;
        if(tick)selected.Add(pawn);else selected.Remove(pawn);
    }
    public override void DoWindowContents(Rect rect)
    {
        if(!ship.OnLiveMap || ship.Destroyed || ship.Map!=Find.CurrentMap || !ship.HoverReady ||
            ship.Faction!=Faction.OfPlayer){Close();return;}
        float w=rect.width, bottom=rect.height;
        Label(new Rect(0,0,w-36,36),extracting?"Extract squad":"Insert squad",GameFont.Medium,Color.white);
        Label(new Rect(1,38,w,24),ship.LabelShortCap+"  ·  "+ship.RescueRadius+"-cell winch",GameFont.Small,SkyUI.Amber);
        Widgets.Label(new Rect(0,66,w,48),extracting?
            "Keep each pawn in position until the harness arrives. Anyone who leaves their pickup cell will be skipped.":
            "Choose a drop zone for the team. Troops land one at a time on separate cells, drafted and ready. The pilot stays aboard.");
        var clip=new Rect(0,118,w,bottom-208);
        if(roster.Count==0)
            Widgets.Label(clip,extracting?"No eligible colonists within reach. Check for empty seats, roofs and walls.":
                "No standing passengers aboard. Use Lower pawn to move a patient.");
        else{
            var inside=new Rect(0,0,w-18,roster.Count*RowHeight);
            Widgets.BeginScrollView(clip,ref scroll,inside);
            for(int i=0;i<roster.Count;i++)Row(roster[i],i,inside.width);
            Widgets.EndScrollView();
        }
        var team=roster.Where(selected.Contains).ToList();
        string problem=ship.SquadProblem(team,extracting);
        Widgets.DrawLineHorizontal(0,bottom-85,w);
        string detail=problem??team.Count+" selected"+(extracting?"  ·  The pilot returns here after each pickup.":
            team.Any(ship.FlightCrew)?"  ·  The mounts will be unmanned.":"  ·  Select a dry, unroofed drop zone.");
        Label(new Rect(0,bottom-77,w,27),detail,GameFont.Small,problem==null?SkyUI.Sea:SkyUI.Amber);
        if(Widgets.ButtonText(new Rect(0,bottom-39,135,37),"Select squad"))SelectTeam();
        if(Widgets.ButtonText(new Rect(144,bottom-39,86,37),"Clear"))selected.Clear();
        var confirm=new Rect(w-204,bottom-39,204,37);
        if(Widgets.ButtonText(confirm,extracting?"Begin extraction":"Choose drop zone",active:problem==null))Submit();
    }
    private void Submit()
    {
        var team=roster.Where(selected.Contains).ToList();
        if(ship.SquadProblem(team,extracting)!=null)return;
        if(extracting){if(ship.ExtractSquad(team))Close();}
        else{Close();ship.ChooseInsertion(team);}
    }
}
