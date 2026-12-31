using System;
using System.Collections.Generic;
using System.Linq;
using LowSkies;
using HarmonyLib;
using RimWorld;
using Verse;
using Vehicles;
using UnityEngine;
namespace SkyTest;

public sealed partial class Bench
{
    readonly List<IntVec3> pads=new();
    float washLowAlpha,washLowDistance;
    void SampleWashFootprint(bool low)
    {
        Vector3 shaft=h.GroundCenter+Vector3.right*h.Spec.mastAhead;
        var dust=Cloud().Where(f=>f.baseData.def.defName=="LS_WashPuff" &&
            (f.baseData.spawnPosition-shaft).MagnitudeHorizontal()<5.5f).ToArray();
        if(dust.Length<4)throw new Exception("insufficient dust to compare footprints");
        float opacity=dust.Average(d=>d.baseData.instanceColor.a);
        float distance=dust.Average(d=>(d.baseData.spawnPosition-shaft).MagnitudeHorizontal());
        Write($"FOOTPRINT  rise={h.VisualLift:F3} radius={distance:F3} opacity={opacity:F3}");
        if(low){washLowAlpha=opacity;washLowDistance=distance;return;}
        Check(distance<washLowDistance*.83f && opacity<washLowAlpha*.70f,"hover contracts and lightens the actual dust plume");
    }
    List<FleckThrown> Cloud()
    {
        return map.flecks.Systems.SelectMany(sys=>sys.EnumerateFlecks())
            .OfType<FleckThrown>().Where(f=>f.baseData.def.defName.StartsWith("LS_Wash")).ToList();
    }
    void SetupWash(ref bool handled)
    {
        if(!run.StartsWith("wash")){SetupWeather(ref handled);return;}
        handled=true;
        Flat(origin,68,59);
        int delta=(12-GenLocalDate.HourOfDay(map)+24)%24;
        Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+delta*2500);
        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        start=last=Find.TickManager.TicksGame;
        foreach(var c in CellRect.CenteredOn(origin,65,56)){
            foreach(var t in c.GetThingList(map).ToList())if(t is Filth)t.Destroy(DestroyMode.Vanish);
            int x=c.x-origin.x,z=c.z-origin.z;
            if(Math.Abs(x)<6 && Math.Abs(z)<6)map.terrainGrid.SetTerrain(c,TerrainDefOf.Concrete);
            else if(z>0 && x>5)map.terrainGrid.SetTerrain(c,TerrainDefOf.WaterShallow);
            else if(x>0 && z<=0)map.terrainGrid.SetTerrain(c,TerrainDefOf.Sand);
            else if(x<0 && z<0)map.snowGrid.SetDepth(c,.60f);
        }
        pads.AddRange(new[]{Relative(-12,7), Relative(12,7), Relative(-12,-7), Relative(12,-7),origin});
        string[] names={"Shrike","Gannet","Lantern","Trestle","Kestrel"};
        var paint=new[]{new Color(.47f,.54f,.35f),new Color(.25f,.56f,.71f),new Color(.92f,.27f,.15f),
            new Color(.92f,.58f,.14f),new Color(.36f,.42f,.48f)};
        line=new List<Helicopter>();
        for(int i=0;i<5;i++){
            var craft=Make(names[i],pads[i],Rot4.East);
            line.Add(craft);Crew(craft,"pilot");
            Paint(craft,"Default",paint[i],Color.white,Color.gray);
        }
        h=line[0];rescue=line[1];
        Flat(new IntVec3(map.Center.x,0,map.Size.z-14),12,11);
        foreach(var craft in line){
            var facing=Traverse.Create(craft).Field("IncomingFacing");
            var original=facing.GetValue<Rot4>();
            facing.SetValue(Rot4.South);
            var (entry,direction)=Traverse.Create(craft).Method("EntryPoint",map).GetValue<(IntVec3,Rot4)>();
            facing.SetValue(original);
            float reach=Mathf.Max(craft.def.graphicData.drawSize.y*.5f,craft.Spec.discRadius+Mathf.Abs(craft.Spec.mastAhead));
            float room=map.Size.z-entry.z-.5f-5.31f-reach;
            Write($"NORTH  {craft.def} room={room:F3} at {entry}");
            Check(direction==Rot4.South && entry.DistanceToEdge(map)<craft.Border+22 && room>1f,
                "north arrival leaves the whole aircraft on screen "+craft.LabelShort);
        }
        CameraAt(Relative(0,2),15.3f);phase=1;
    }
    void RunWash(int elapsed,ref bool handled)
    {
        if(!run.StartsWith("wash")){RunWeather(elapsed,ref handled);return;}
        handled=true;
        Find.ScreenshotModeHandler.Active=true;
        Find.TickManager.CurTimeSpeed=TimeSpeed.Fast;
        if(phase==1 && elapsed>120){
            Check(Cloud().Count==0,"parked aircraft produce no rotor wash");
            foreach(var craft in line)Check(craft.Lift(),"lift "+craft.LabelShort);
            moment=elapsed;phase=2;
        }
        if(phase==2 && elapsed-moment>72){
            SampleWashFootprint(true);
            Capture("lifting");
            Check(Cloud().Count>20,"rotors spool up into visible ground effect");
            phase=3;
        }
        if(phase==3 && elapsed-moment>229 && line.All(c=>c.HoverReady)){
            SampleWashFootprint(false);
            Check(line.All(c=>c.VisualLift>4.4f && c.VisualLift<4.7f && (c.DrawPos.z-c.GroundCenter.z)>4.4f &&
                c.CustomRectForSelector.Value.Contains(c.DrawPos.ToIntVec3())),"all five hover clear of their footprints and are selectable");
            var wash=Cloud();
            Write("WASH  total "+wash.Count);
            for(int i=0;i<5;++i){
                var pos=pads[i].ToVector3Shifted();
                var clouds=wash.Where(v=>v.baseData.def.defName=="LS_WashPuff" &&
                    (v.baseData.spawnPosition-pos).MagnitudeHorizontal()<5.3f).ToArray();
                var foam=wash.Count(v=>v.baseData.def.defName=="LS_WashFoam" &&
                    (v.baseData.spawnPosition-pos).MagnitudeHorizontal()<5.3f);
                Check(clouds.Length>5,"continuous cloud under "+line[i].LabelShort);
                var color=clouds[0].baseData.instanceColor;
                float alpha=clouds.Average(v=>v.baseData.instanceColor.a);
                int outward=clouds.Count(v=>Vector3.Dot(v.velocity,v.baseData.spawnPosition-pos)>0);
                Write($"SURFACE {line[i].LabelShort} clouds={clouds.Length} color={color} opacity={alpha} foam={foam} outward={outward}");
                if(i==1)Check(foam>6 && color.b>color.r,"foam and spray above shallow water");
                else Check(foam==0,"no wake at "+line[i].LabelShort);
                if(i==0)Check(outward>=clouds.Length*.60f && color.r>color.b,"dry dust moves outward");
                if(i==2)Check(color.b>color.r && map.snowGrid.GetDepth(pads[i])>0,"white powder and intact snow");
                if(i==3)Check(color.r>.95f && color.g>.8f && color.b<.7f,"sand colored wash");
                if(i==4)Check(alpha<.23f,"small effect over concrete");
            }
            Check(wash.Count<550,"bounded live wash particles across five helicopters");
            Capture("surfaces");moment=elapsed;phase=4;
        }
        if(phase==4 && elapsed-moment>12){
            CameraAt(pads[1]+IntVec3.North*2,8.5f);phase=5;
        }
        if(phase==5 && elapsed-moment>84){
            Capture("water");phase=6;
        }
        if(phase==6 && elapsed-moment>100){
            for(int i=1;i<5;i++)Check(line[i].LandAt(pads[i],Rot4.East),"set down "+line[i].LabelShort);
            CameraAt(pads[0]+IntVec3.North*2,8.5f);phase=7;
        }
        if(phase==7 && elapsed-moment>310){
            Check(line.Skip(1).All(c=>!c.Airborne),"other aircraft stop and settle");
            Capture("hover");moment=elapsed;phase=8;
        }
        if(phase==8 && elapsed-moment>18){
            Check(h.FlyTo(Relative(-28,7)),"translate across soil");
            CameraAt(Relative(-19,9),9.2f);phase=9;
        }
        if(phase==9 && h.Position.x<=origin.x-21 && h.InMotion){
            var dust=Cloud();
            var center=h.GroundCenter;
            float wake=dust.Average(d=>d.baseData.spawnPosition.x-center.x);
            Write($"WAKE x={wake} n={dust.Count}");
            Check(wake>1 && h.VisualLift>4.95f,"wash trails the higher moving aircraft");
            Capture("trail");phase=10;
        }
        if(phase==10 && h.HoverReady){
            foreach(var c in CellRect.CenteredOn(h.Position,5))
                map.roofGrid.SetRoof(c,RoofDefOf.RoofRockThick);
            phase=11;moment=elapsed;
        }
        if(phase==11 && elapsed-moment>106){
            Check(Cloud().Count==0,"no ground particles through a roof");
            CameraAt(h.Position+IntVec3.North*2,11);
            map.fogGrid.Refog(CellRect.CenteredOn(h.Position,6));
            phase=15;moment=elapsed;
        }
        if(phase==15 && elapsed-moment>64){
            Check(h.def.seeThroughFog && h.Position.Fogged(map) && h.Airborne && Cloud().Count==0,
                  "crossing a ridge keeps terrain hidden and suppresses ground effects");
            Capture("ridge");phase=16;
        }
        if(phase==16 && elapsed-moment>102){
            foreach(var c in CellRect.CenteredOn(h.Position,6))map.fogGrid.Unfog(c);
            foreach(var c in CellRect.CenteredOn(h.Position,5))map.roofGrid.SetRoof(c,null);
            CameraAt(h.Position,9);Check(h.LandAt(h.Position,Rot4.West),"commit landing");phase=12;moment=elapsed;
        }
        if(phase==12 && elapsed-moment>50){
            Capture("landing");phase=13;
        }
        if(phase==13 && elapsed-moment>203){
            Check(!h.Airborne && Cloud().Count==0,"wash dissipates after landing");
            Capture("parked");phase=14;
        }
        if(phase==14 && elapsed-moment>218)End("COMPLETE");
    }
}
