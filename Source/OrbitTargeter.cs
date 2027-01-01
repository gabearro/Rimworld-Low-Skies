using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;
using Verse.Sound;

namespace LowSkies;

public sealed partial class Helicopter
{
    internal const int MinCircle=6,MaxCircle=25;
    internal int OrbitLimit(IntVec3 center)=>Inside(center)?
        Mathf.Min(MaxCircle,center.DistanceToEdge(Map)-Border):0;

    private void SelectOrbit()=>OrbitTargeter.Begin(this,radius,clockwise);
}

// Pick the center, then the rim. A single drag and two distinct clicks both
// work. The aircraft keeps its original orders until the player commits.
[StaticConstructorOnStartup]
public sealed class OrbitTargeter : BaseTargeter
{
    private static OrbitTargeter instance;
    private static readonly Material PreviewStroke=SolidColorMaterials.SimpleSolidColorMaterial(SkyUI.Sea);
    private static readonly Material RadiusStroke=SolidColorMaterials.SimpleSolidColorMaterial(SkyUI.Amber);
    private IntVec3 lastPointer=IntVec3.Invalid;
    private Helicopter ship;
    private IntVec3 center=IntVec3.Invalid;
    private float radius;
    private bool clockwise,pressed;
    private const int PanelId=4845913;
    private static Rect Panel=>new((UI.screenWidth-404f)*.5f,76f,404f,76f);
    private static KeyBindingDef Left=>KeyBindingDefOf.Designator_RotateLeft;
    private static KeyBindingDef Right=>KeyBindingDefOf.Designator_RotateRight;
    private static bool OverPanel=>Panel.Contains(Event.current.mousePosition);
    public override bool IsTargeting=>ship!=null && ship.CanSteer &&
        FlightMoveProvider.Pilotable(ship,Find.CurrentMap) && Find.Selector.IsSelected(ship);
    public override void PostInit()=>instance=this;
    internal static bool Editing(Helicopter h)=>instance?.ship==h && instance.IsTargeting;

    internal static void Begin(Helicopter h,float distance,bool turnRight)
    {
        if(!h.CanSteer || !h.Spawned || h.Map!=Find.CurrentMap)return;
        var order=instance??=new OrbitTargeter();
        order.StopTargeting();
        order.vehicle=order.ship=h;
        order.radius=distance;
        order.clockwise=turnRight;
        order.OnStart();
    }
    public override void StopTargeting()
    {
        ship=null;vehicle=null;
        center=lastPointer=IntVec3.Invalid;pressed=false;
    }

    private float Distance(IntVec3 anchor,IntVec3 pointer)
    {
        int limit=ship.OrbitLimit(anchor);
        if(limit<Helicopter.MinCircle)return 0;
        float desired=center.IsValid?Mathf.Round(anchor.DistanceTo(pointer)):radius;
        return Mathf.Clamp(desired,Helicopter.MinCircle,limit);
    }
    private void Turn(bool right)
    {
        clockwise=right;
        SoundDefOf.DragSlider.PlayOneShotOnCamera();
    }
    private void Commit(IntVec3 cell)
    {
        float distance=Distance(center,cell);
        if(distance>0 && ship.Orbit(center,distance,clockwise)){
            SoundDefOf.ColonistOrdered.PlayOneShotOnCamera();
            StopTargeting();
        }else Messages.Message("Choose a center farther from the map edge.",MessageTypeDefOf.RejectInput,false);
    }

    public override void ProcessInputEvents()
    {
        var e=Event.current;
        if(e.type==EventType.MouseDown && e.button==1 || KeyBindingDefOf.Cancel.KeyDownEvent){
            StopTargeting();
            e.Use();
            return;
        }
        if(Left.KeyDownEvent || Right.KeyDownEvent){
            Turn(Right.KeyDownEvent);
            e.Use();
            return;
        }
        if(e.button!=0 || OverPanel)return;
        var cell=UI.MouseMapPosition().ToIntVec3();
        if(e.type==EventType.MouseDown){
            if(!cell.InBounds(ship.Map))return;
            if(center.IsValid)Commit(cell);
            else if(ship.OrbitLimit(cell)<Helicopter.MinCircle)
                Messages.Message("Choose a center farther from the map edge.",MessageTypeDefOf.RejectInput,false);
            else{center=cell;pressed=true;}
            e.Use();
        }else if(e.type==EventType.MouseUp && pressed){
            pressed=false;
            if(cell.InBounds(ship.Map) && center.DistanceToSquared(cell)>=4)Commit(cell);
            e.Use();
        }else if(e.type==EventType.MouseDrag && pressed)e.Use();
    }

    private IntVec3 Pointer()
    {
        if(!lastPointer.IsValid || !Panel.Contains(UI.MousePositionOnUI))
            lastPointer=UI.MouseMapPosition().ToIntVec3();
        return lastPointer;
    }

    public override void TargeterUpdate()
    {
        var mouse=Pointer();
        var anchor=center.IsValid?center:mouse;
        if(!anchor.InBounds(ship.Map))return;
        float r=Distance(anchor,mouse);
        if(r==0){
            GenDraw.DrawCircleOutline(anchor.ToVector3Shifted(),Helicopter.MinCircle,SimpleColor.Red);
            return;
        }
        DrawRing(anchor,r,clockwise,true);
        if(center.IsValid){
            var origin=center.ToVector3Shifted().WithY(AltitudeLayer.MetaOverlays.AltitudeFor());
            var direction=(mouse-center).ToVector3().normalized;
            if(direction==Vector3.zero)direction=Vector3.right;
            var rim=origin+direction*r;
            GenDraw.DrawLineBetween(origin,rim,RadiusStroke,.095f);
            GenDraw.DrawCircleOutline(rim,.36f,RadiusStroke);
        }
    }

    internal static void DrawRing(IntVec3 cell,float r,bool right,bool preview)
    {
        var center=cell.ToVector3Shifted();
        center.y=AltitudeLayer.MetaOverlays.AltitudeFor();
        if(preview)GenDraw.DrawCircleOutline(center,r,PreviewStroke);
        else GenDraw.DrawCircleOutline(center,r,SimpleColor.White);
        GenDraw.DrawTargetHighlight(cell);
        for(int i=0;i<4;i++){
            // Heading is measured clockwise from map north. Place an arrow
            // tangent to the circle on each quadrant of the flight path.
            float angle=45+i*90;
            Vector3 position=center+Quaternion.AngleAxis(angle,Vector3.up)*Vector3.forward*r;
            GenDraw.DrawArrowRotated(position,angle+(right?90:-90),false);
        }
    }

    public override void TargeterOnGUI()
    {
        var mouse=Pointer();
        var anchor=center.IsValid?center:mouse;
        float r=Distance(anchor,mouse);
        string title=r==0?"Too close to the map edge":$"Radius {r:0}  ·  "+(clockwise?"Clockwise":"Counterclockwise");
        string hint=!center.IsValid?"Click the center or drag out a circle":
            pressed?"Release at the desired radius":"Move to resize. Click to start the orbit.";
        Find.WindowStack.ImmediateWindow(PanelId,Panel,WindowLayer.GameUI,()=>{
            var oldFont=Text.Font;var oldAlign=Text.Anchor;var oldColor=GUI.color;
            try{
                Text.Anchor=TextAnchor.MiddleCenter;
                Text.Font=GameFont.Small;
                GUI.color=r>0?SkyUI.Amber:Color.red;
                Widgets.Label(new Rect(68,10,268,26),title);
                GUI.color=Color.white;
                Widgets.Label(new Rect(64,36,276,24),hint);
                DrawTurn(new Rect(10,10,56,56),false);
                DrawTurn(new Rect(338,10,56,56),true);
            }finally{Text.Font=oldFont;Text.Anchor=oldAlign;GUI.color=oldColor;}
        });
        if(!OverPanel)GenUI.DrawMouseAttachment(SkyUI.Icon("Orbit"));
    }
    private void DrawTurn(Rect rect,bool right)
    {
        if(clockwise==right)Widgets.DrawHighlightSelected(rect);
        if(Widgets.ButtonImage(rect,right?TexUI.RotRightTex:TexUI.RotLeftTex))Turn(right);
        Widgets.Label(rect,(right?Right:Left).MainKeyLabel);
        TooltipHandler.TipRegion(rect,right?"Fly clockwise":"Fly counterclockwise");
    }
}
