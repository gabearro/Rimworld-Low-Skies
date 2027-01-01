using RimWorld;
using UnityEngine;
using Verse;

namespace LowSkies;

[DefOf]
internal static class WashFlecks
{
    public static FleckDef LS_WashPuff=null,LS_WashDebris=null,LS_WashFoam=null;
    static WashFlecks()=>DefOfHelper.EnsureInitializedInCtor(typeof(WashFlecks));
}

public sealed partial class Helicopter
{
    // Cosmetic values only. Ticks and real aircraft state completely determine
    // the next sample, so a save needs neither suspended dust nor a second clock.
    private float discLoading;
    private int refreshLoadAt;

    // Project the rotor over the terrain. The extra height painted onto the
    // mast in the oblique views is a screen offset, not a forward displacement.
    private Vector3 DiscCenter=>GroundCenter+Quaternion.AngleAxis(Heading,Vector3.up)*Vector3.forward*Spec.mastAhead;
    private const float HoverRise=4.56f,CruiseRise=5.20f;
    private float ForwardSpeed => Mathf.Clamp01(60f*Mathf.Sqrt(vx*vx+vz*vz)/Spec.mapSpeed);
    // Lift is a projection in map cells. It is also the vertical distance
    // the projectile must travel on screen from the muzzle to the surface.
    public float VisualLift
    {
        get{
            if(!Airborne)return 0f;
            float phase=(Find.TickManager.TicksGame+thingIDNumber%593)*.043f;
            float speed=ForwardSpeed;
            float bob=(.082f*Mathf.Sin(phase)+.031f*Mathf.Sin(1.63f*phase))*(1f-.62f*speed);
            return Height*(Mathf.SmoothStep(HoverRise,CruiseRise,speed)+bob);
        }
    }
    private float WashScale => Mathf.Lerp(.89f,.54f-.085f*ForwardSpeed,Height);
    private float WashOpacity => Mathf.Lerp(1f,.40f-.13f*ForwardSpeed,Height);
    private static void Spray(Map map,FleckDef kind,Vector3 point,Vector3 velocity,
        Color tint,float size,float angle,float roll)
    {
        var data=FleckMaker.GetDataStatic(point,map,kind,size);
        data.instanceColor=tint;
        data.velocity=velocity;
        data.rotation=angle;
        data.rotationRate=roll;
        map.flecks.CreateFleck(data);
    }
    private static bool Exposed(IntVec3 c,Map map)
        => c.InBounds(map) && !c.Roofed(map) && !c.Fogged(map) && !c.Filled(map);

    private void RotorWash(float rotorSpeed)
    {
        if(rotorSpeed<.19f || !this.IsHashIntervalTick(3) || Map!=Find.CurrentMap ||
           !Position.ShouldSpawnMotesAt(Map))return;
        var map=Map;
        float height=Height, radius=Spec.discRadius;
        if(radius<=0)return;
        var speed=new Vector3(vx*60,0,vz*60);
        float forward=Mathf.Clamp01(speed.magnitude/Spec.mapSpeed);
        // Downwash takes a moment to reach the ground. The trailing offset
        // depends on actual velocity, including drift around an orbit.
        var hub=DiscCenter-speed*(.045f+.33f*height);
        // Keep a compact core of visible wash at cruise, breaking into
        // small wisps. The broad, dense burst belongs to lift and touchdown.
        float scale=WashScale,opacity=WashOpacity;
        var middle=hub.ToIntVec3();
        if(!Exposed(middle,map) || middle.GetTerrain(map).exposesToVacuum)return;
        int now=Find.TickManager.TicksGame;
        if(now>=refreshLoadAt || discLoading==0f){
            // Induced velocity scales with the square root of mass per unit
            // rotor area. The pod and its frame add physical weight even
            // though neither takes space in the aircraft's onboard hold.
            float gross=Spec.dryMass+MassUtility.InventoryMass(this)+SuspendedMass;
            discLoading=Mathf.Clamp(Mathf.Sqrt(gross/(Mathf.PI*radius*radius*28f)),.74f,1.42f);
            refreshLoadAt=now+30;
        }
        float power=rotorSpeed*rotorSpeed*discLoading;
        float groundEffect=Mathf.Lerp(1.47f,1f,height);
        float thrust=power*groundEffect*(1f-.23f*forward);
        float wind=map.windManager.WindSpeed;
        float wet=Mathf.Clamp01(map.weatherManager.RainRate);
        float gust=now*.0037f;
        Vector3 breeze=new Vector3(.38f+.21f*Mathf.Sin(gust),0,.22f*Mathf.Cos(gust*.84f))*wind;
        // A camera move must not alter combat, weather or pawn random rolls.
        Rand.PushState(unchecked(thingIDNumber*205019+now));
        try{
            int step=(now+thingIDNumber)/3;
            float azimuth=(step%144)*137.508f+(thingIDNumber%360);
            int count=height<.88f?3:2;
            if(middle.GetTerrain(map).IsWater && step%(height>.8f?21:9)==0 && thrust>.47f)
                FleckMaker.WaterRipple(hub,map,radius*scale*1.08f);
            for(int i=0;i<count;i++){
                if(Rand.Value>Mathf.Min(1f,thrust*.93f))continue;
                float angle=azimuth+i*(360f/count)+Rand.Range(-17f,17f);
                var outward=Quaternion.AngleAxis(angle,Vector3.up)*Vector3.forward;
                var tangential=new Vector3(outward.z,0,-outward.x);
                // Two drifting lobes break up the annular wake into uneven
                // patches. Hard maneuvers throw the visible dust farther aft.
                float ripple=1f+.11f*Mathf.Sin(2f*angle*Mathf.Deg2Rad+now*.026f)
                                +.08f*Mathf.Sin(3f*angle*Mathf.Deg2Rad-now*.017f);
                float distance=radius*Rand.Range(.42f,.92f)*ripple*scale;
                var point=hub+outward*distance;
                var cell=point.ToIntVec3();
                if(!Exposed(cell,map))continue;
                // Don't originate effects through the other side of a roof.
                if(!Exposed((hub+outward*(distance*.5f)).ToIntVec3(),map))continue;
                var surface=cell.GetTerrain(map);
                if(surface.exposesToVacuum || surface==TerrainDefOf.LavaShallow || surface==TerrainDefOf.LavaDeep)continue;
                bool water=surface.IsWater;
                bool snow=!water && map.snowGrid.GetDepth(cell)>.025f;
                bool sand=!water && !snow && (surface==TerrainDefOf.Sand || surface==TerrainDefOf.SoftSand ||
                    map.sandGrid?.GetDepth(cell)>.03f);
                bool loose=surface.natural && surface!=TerrainDefOf.Ice && surface!=TerrainDefOf.Marsh;
                float strength=thrust;
                if(!water && !snow){
                    strength*=1f-.79f*wet;
                    if(!loose && !sand)strength*=.29f;
                }
                if(strength<.10f)continue;
                float flow=Mathf.Sqrt(scale)*(1.68f+.69f*radius)*Rand.Range(.82f,1.18f)*Mathf.Sqrt(thrust);
                var velocity=(outward+tangential*Spec.swirl)*flow+breeze*(1f-height*.45f)-speed*.072f;
                float size=scale*(.70f+.33f*radius)*Rand.Range(.78f,1.38f);
                Color tint=water?new Color(.83f,.95f,1f,.30f):
                    snow?new Color(.94f,.98f,1f,.37f):
                    sand?new Color(1f,.84f,.58f,.45f):
                    loose?new Color(.88f,.72f,.52f,.42f):
                    new Color(.78f,.77f,.72f,.44f);
                tint.a*=opacity*Mathf.Min(strength,1.4f)*Rand.Range(.75f,1.14f);
                Spray(map,WashFlecks.LS_WashPuff,point,velocity,tint,size,angle,Rand.Range(-43f,43f));
                if(water){
                    var crest=new Color(.83f,.96f,1f,opacity*Mathf.Min(.73f,.57f*strength));
                    Spray(map,WashFlecks.LS_WashFoam,point,velocity*.82f,crest,size,angle,Rand.Range(-9f,9f));
                }else if((loose || snow || sand) && Rand.Value<.49f*strength*opacity){
                    var speck=snow?Color.white:sand?new Color(.88f,.73f,.45f,.84f):
                        new Color(.46f,.34f,.19f,.86f);
                    speck.a*=opacity;
                    Spray(map,WashFlecks.LS_WashDebris,point,velocity*1.35f,speck,
                        scale*Rand.Range(.68f,1.32f),angle,Rand.Range(-200f,200f));
                }
            }
        }
        finally{Rand.PopState();}
    }
}
