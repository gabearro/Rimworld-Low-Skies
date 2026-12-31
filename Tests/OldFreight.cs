using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    // Use a saved safety or sling scenario and its recorded ThingIDs from
    // the same isolated quicktest profile. Never load a normal player save.
    string OldFreightCase=>run.Substring(run.IndexOf('-')+1);
    bool OldGround=>OldFreightCase.StartsWith("safety");
    int OldStack=>OldGround?53:63;

    void CheckPodOptions(bool original)
    {
        var visible=DefDatabase<ThingDef>.AllDefs.Where(d=>d.thingClass==typeof(FreightPod)
            && d.canGenerateDefaultDesignator && d.designationCategory!=null).ToList();
        Check(visible.Count==1 && visible[0].defName=="LS_TrestleContainer","one full-size pod in the build menu");
        var size=box.def.size;
        Check((original?size.x==2 && size.z==3:size.x==3 && size.z==4) &&
            box.def.graphicData.drawSize.x==4.5f && Math.Abs(box.def.graphicData.drawSize.y-5.8f)<.001f,
            "correct occupied cells and common shell");
        Button(h,"Lower pod");
        var menu=Find.WindowStack.Windows.OfType<FloatMenu>().Last();
        var choices=Traverse.Create(menu).Field("options").GetValue<List<FloatMenuOption>>();
        Check(choices.Count==2 && choices.Any(c=>c.Label.Contains($"{size.x} wide × {size.z} long")) &&
            choices.Any(c=>c.Label.Contains($"{size.z} wide × {size.x} long")),"placement labels follow the actual footprint");
        menu.Close(false);
        Find.Selector.ClearSelection();
        if(!original){
            var old=ThingDef.Named("LS_FreightPod").size;
            foreach(var face in new[]{Rot4.North,Rot4.East,Rot4.South,Rot4.West}){
                var previous=GenAdj.OccupiedRect(RigDrop,face,old);
                var larger=GenAdj.OccupiedRect(RigDrop,face,size);
                var added=larger.Where(c=>!previous.Contains(c)).ToList();
                if(!h.CanRelease(RigDrop,face))DescribePad(RigDrop,face);
                Check(h.CanRelease(RigDrop,face),"clear twelve-cell site "+face);
                Check(added.Count==6,"six additional cells "+face);
                foreach(var edge in added){
                    map.roofGrid.SetRoof(edge,RoofDefOf.RoofConstructed);
                    Check(!h.CanRelease(RigDrop,face),"new outer cell blocked by a roof "+face+" "+edge);
                    map.roofGrid.SetRoof(edge,null);
                    var item=ThingMaker.MakeThing(ThingDefOf.Steel);
                    GenSpawn.Spawn(item,edge,map);
                    Check(!h.CanRelease(RigDrop,face) && item.Spawned,"loose gear on outer cell stays safe "+face+" "+edge);
                    item.Destroy(DestroyMode.Vanish);
                }
            }
        }
    }
    void SetupOldFreight()
    {
        if(!reloaded){
            if((!OldGround && !OldFreightCase.StartsWith("sling")) || !OldFreightCase.All(char.IsLetterOrDigit))
                throw new Exception("Expected a lab case name");
            active=false;Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
            LongEventHandler.ExecuteWhenFinished(()=>GameDataSaveLoader.LoadGame("LS-test-"+OldFreightCase));return;
        }
        var aircraft=map.listerThings.AllThings.OfType<Helicopter>().ToList();
        h=aircraft.Single(a=>a.Spec.freightHook);
        rescue=aircraft.Single(a=>a.Spec.rescueRadius>0);
        box=h.Pod??map.listerThings.AllThings.OfType<FreightPod>().Single();
        var saved=File.ReadAllText(Path.Combine(folder,OldFreightCase+(OldGround?"-riders.txt":"-ids.txt"))).Split(' ');
        Check(box.ThingID==saved[OldGround?1:0] && box.def.defName=="LS_FreightPod" &&
            box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==OldStack,"pre-upgrade container ID and contents survived");
        if(box.Spawned)Check(box.OccupiedRect().Area==6 && box.OccupiedRect().All(c=>c.GetEdifice(map)==box),
            "old grounded container occupies exactly six cells");
        phase=1;
    }
    void RunOldFreight()
    {
        if(phase==1 && h.HoverReady && rescue.HoverReady){
            Check(h.Pod==box && !box.Spawned && rescue.GetHandler("rescue").thingOwner.Count==1,
                "pre-upgrade sling and passenger completed the lift");
            CheckPodOptions(true);
            Check(h.LowerPod(Relative(5,0),Rot4.North),"lower the original container");phase=2;
        }
        if(phase==2 && h.HoverReady){
            Check(box.Spawned && box.Position==Relative(5,0) && box.OccupiedRect().Area==6 &&
                box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==OldStack,"old pod delivered with exact stack and pad");
            End("COMPLETE");
        }
    }
}
