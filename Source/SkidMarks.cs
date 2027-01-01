using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace LowSkies;

// A cosmetic map overlay rather than spawned items or modified terrain.
// It has no path cost, beauty, cleaning job, cover or fuel value.
public sealed class SkidMarks : MapComponent
{
    private List<GroundScrape> marks;
    public SkidMarks(Map map):base(map){}
    public int Count=>marks?.Count??0;
    internal void Keep(GroundScrape mark)
    {
        if(mark==null)return;
        marks??=new List<GroundScrape>();
        marks.Add(mark);
    }
    public override void ExposeData()=>Scribe_Collections.Look(ref marks,"lsSkidMarks",LookMode.Deep);
    public override void MapComponentTick()
    {
        if(Count==0 || Find.TickManager.TicksGame%250!=0)return;
        for(int i=marks.Count-1;i>=0;i--)
            if(marks[i].Expired)marks.RemoveAt(i);
    }
    public override void MapComponentDraw()
    {
        if(Count==0)return;
        foreach(var mark in marks)mark.Draw();
    }
}

[StaticConstructorOnStartup]
internal sealed class GroundScrape : IExposable
{
    private static readonly Material ruts=MaterialPool.MatFrom("LowSkies/Effects/Gouge",ShaderDatabase.Transparent);
    private static readonly Material scrapes=MaterialPool.MatFrom("LowSkies/Effects/Scrape",ShaderDatabase.Transparent);
    private static readonly MaterialPropertyBlock ink=new();
    private Vector3 start,finish;
    private float width,opacity;
    private int date;
    private bool stone;
    internal bool Expired=>Find.TickManager.TicksGame-date>=120000;
    public GroundScrape(){}
    internal GroundScrape(Vector3 start,Vector3 finish,float width,bool stone,float strength)
    {
        this.start=start;this.finish=finish;this.width=width;
        this.stone=stone;opacity=strength;date=Find.TickManager.TicksGame;
    }
    public void ExposeData()
    {
        Scribe_Values.Look(ref start,"start");
        Scribe_Values.Look(ref finish,"end");
        Scribe_Values.Look(ref width,"width");
        Scribe_Values.Look(ref stone,"stone");
        Scribe_Values.Look(ref opacity,"opacity");
        Scribe_Values.Look(ref date,"tick");
    }
    internal void Draw()
    {
        float fade=Mathf.Clamp01((date+120000-Find.TickManager.TicksGame)/90000f);
        if(fade>0f)Render(start,finish,width,stone,opacity*fade);
    }
    internal static void Render(Vector3 a,Vector3 b,float width,bool stone,float strength)
    {
        var axis=b-a;
        float length=axis.magnitude;
        if(length<.33f)return;
        var center=(a+b)*.5f;
        center.y=AltitudeLayer.Filth.AltitudeFor()-.003f;
        var facing=Quaternion.AngleAxis(Mathf.Atan2(axis.x,axis.z)*Mathf.Rad2Deg,Vector3.up);
        var scale=new Vector3(width,1f,length);
        ink.SetColor("_Color",new Color(1f,1f,1f,strength*Mathf.Clamp01(length/1.5f)));
        Graphics.DrawMesh(MeshPool.plane10,Matrix4x4.TRS(center,facing,scale),stone?scrapes:ruts,0,null,0,ink);
    }
}

public sealed partial class Helicopter
{
    private float TraceWidth=>Mathf.Clamp(1.88f+Spec.dryMass/820f,2.4f,4.2f);
    private float AftScuff=>Mathf.Min(Border+1.25f,fall.Speed*.48f);
    private bool HardSurface(Vector3 spot)
    {
        var terrain=spot.ToIntVec3().GetTerrain(Map);
        return terrain.IsRock || terrain.IsFloor;
    }
    private void DrawSlide()
    {
        if(Map!=Find.CurrentMap || fall.Speed<=.7f)return;
        var axis=new Vector3(fall.dx,0f,fall.dz).normalized;
        float contact=Mathf.Min(1f,(fall.age-fall.duration)/14f);
        var tail=fall.touchdown-axis*(AftScuff*contact);
        GroundScrape.Render(tail,GroundCenter,TraceWidth,HardSurface(fall.touchdown),.88f);
    }
    private void MarkImpact(bool wreck,ImpactSurface surface)
    {
        if(fall.Speed<=.7f || surface==ImpactSurface.Water)return;
        var dir=new Vector3(fall.dx,0f,fall.dz).normalized;
        var stop=GroundCenter;
        // A hard stop throws dirt behind the tail. For an ordinary slide,
        // use the actual point of first contact, including across saves.
        float length=fall.Touched?Vector3.Distance(fall.touchdown,stop)+AftScuff:0f;
        if(wreck)length=Mathf.Max(length,Mathf.Min(13f,def.size.z*.8f+fall.Speed*.7f+.8f));
        else if(surface is ImpactSurface.Structure or ImpactSurface.Mountain or ImpactSurface.Vehicle)
            length=Mathf.Max(length,Mathf.Min(7f,Border+fall.Speed*.48f));
        if(length<.7f)return;
        float clear=0f;
        for(float d=.25f;d<=length+.01f;d+=.25f){
            var cell=(stop-dir*d).ToIntVec3();
            if(!cell.InBounds(Map) || cell.Fogged(Map) || cell.GetTerrain(Map).IsWater ||
               cell.GetEdifice(Map)?.def.passability==Traversability.Impassable)break;
            clear=d;
        }
        if(clear<.7f)return;
        var start=stop-dir*clear;
        Map.GetComponent<SkidMarks>().Keep(new GroundScrape(start,stop,TraceWidth,HardSurface(start),wreck?1f:.83f));
    }
}
