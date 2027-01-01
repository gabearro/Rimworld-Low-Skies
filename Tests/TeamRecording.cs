using System;
using System.IO;
using System.Linq;
using LowSkies;
using RimWorld;
using UnityEngine;
using Verse;

namespace SkyTest;

// Only records the contents of the isolated game camera. Every frame runs
// the same squad planner, winch, rotor animation and ownership handoffs.
public sealed partial class Bench
{
    void PrepareTeamFilm()
    {
        Directory.CreateDirectory(Path.Combine(folder,run));
        Paint(h,"Tiger",new Color(.47f,.54f,.34f),new Color(.23f,.31f,.23f),new Color(.72f,.72f,.57f));
        Rand.PushState(75877);
        try{
            foreach(var cell in CellRect.CenteredOn(origin,36,26)){
                foreach(var t in cell.GetThingList(map).ToList())if(t is Filth)t.Destroy(DestroyMode.Vanish);
                int x=cell.x-origin.x,z=cell.z-origin.z;
                float r=Mathf.Sqrt((x-1)*(x-1)*.52f+z*z);
                if(r<5.4f+Mathf.Sin(z*.7f)+.6f*Mathf.Cos(x) || Rand.Value>.7f)continue;
                string species=r>7.5f && Rand.Value<.21f?"TreePine":Rand.Value<.3f?"Bush":Rand.Value<.48f?"TallGrass":"Grass";
                var plant=(Plant)ThingMaker.MakeThing(ThingDef.Named("Plant_"+species));
                GenSpawn.Spawn(plant,cell,map);
                plant.Growth=Rand.Range(.65f,1f);
            }
        }
        finally{Rand.PopState();}
        Find.Selector.ClearSelection();
        Find.ScreenshotModeHandler.Active=true;
        CameraAt(Relative(1,1),10f);
    }

    void RecordTeamFilm()
    {
        Find.ScreenshotModeHandler.Active=true;
        var clock=Find.TickManager;
        if(phase==1){
            for(int i=0;i<6 && !h.HoverReady;i++)clock.DoSingleTick();
            if(!h.HoverReady)return;
            phase=20;
        }
        if(frameCount>=5 && !File.Exists(Still(frameCount-5)))return;
        if(phase==23){
            if(File.Exists(Still(frameCount-1)))End("COMPLETE");
            return;
        }
        if(phase==20 && frameCount==16){
            Check(h.InsertSquad(troops,DropPoint),"begin recorded deployment");
            phase=21;
        }
        for(int i=0;i<2;i++){
            clock.DoSingleTick();
            TeamInvariant();
        }
        if(phase==21 && h.HoverReady){
            Check(troops.All(p=>p.Spawned && p.Drafted) && troops.Select(p=>p.Position).Distinct().Count()==troops.Count,
                "all recorded troops are drafted on their own cells");
            phase=22;
        }
        ScreenCapture.CaptureScreenshot(Still(frameCount++));
        if(phase==22 && ++preroll>=34){
            Write($"END CLIP  team {frameCount}");
            phase=23;
        }
    }
}
