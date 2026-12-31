using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace LowSkies;

public sealed partial class Helicopter
{
    // Use the same live atlas as a map pawn. The game invalidates the frame
    // when hair, apparel, health or a modded part changes. No dummy pawns and
    // no second map registration are needed to draw a seated colonist.
    private delegate Mesh UpdateFrame(PawnRenderer renderer,PawnTextureAtlasFrameSet frames,Rot4 face,PawnDrawMode mode);
    private static readonly UpdateFrame PawnFrame=AccessTools.MethodDelegate<UpdateFrame>(
        AccessTools.Method(typeof(PawnRenderer),"GetBlitMeshUpdatedFrame"));

    // One shared seating mesh per UV slot, independent of pawn, atlas or save.
    // Foreshorten only below the belt. The head and the upper torso retain
    // the game's proportions. The seated figure ends behind the sill.
    private static readonly Dictionary<Rect,Mesh> SeatedFrames=new();
    private static Mesh SeatedFrame(Rect uv)
    {
        if(SeatedFrames.TryGetValue(uv,out var mesh))return mesh;
        float l=uv.xMin,r=uv.xMax,t=uv.yMax,b=uv.yMin,m=(t+b)*.5f;
        mesh=new Mesh{
            vertices=new Vector3[]{ new(-1f,0f,-.41f),new(-1f,0f,0f),new(1f,0f,0f),
                new(1f,0f,-.41f),new(-1f,0f,1f),new(1f,0f,1f) },
            normals=new[]{Vector3.up,Vector3.up,Vector3.up,Vector3.up,Vector3.up,Vector3.up},
            uv=new Vector2[]{new(l,b),new(l,m),new(r,m),new(r,b),new(l,t),new(r,t)},
            triangles=new[]{0,1,2,2,3,0,1,4,5,5,2,1}
        };
        SeatedFrames.Add(uv,mesh);
        return mesh;
    }
    private static void DrawRider(Pawn rider,Vector3 at,Rot4 facing,float scale,float bank)
    {
        if(!GlobalTextureAtlasManager.TryGetPawnFrameSet(rider,out var frames,out _))return;
        PawnFrame(rider.Drawer.renderer,frames,facing,PawnDrawMode.BodyAndHead);
        var mesh=SeatedFrame(frames.uvRects[frames.GetIndex(facing,PawnDrawMode.BodyAndHead)]);
        var mat=MaterialPool.MatFrom(new MaterialRequest(frames.atlas,ShaderDatabase.Cutout));
        Graphics.DrawMesh(mesh,Matrix4x4.TRS(at,Quaternion.AngleAxis(bank,Vector3.up),Vector3.one*scale),mat,0);
    }
    private static readonly Mesh[] SlideMeshes=new Mesh[SlideTicks];
    private void DrawSlide(bool wide,Vector3 bay,Vector3 along,Vector2 extent,float angle,float travel,int frame)
    {
        // Reveal a smaller part of the full panel each tick instead of
        // squeezing its glass and handle. The skin follows the VF base paint.
        var mat=MaterialPool.MatFrom(wide?"LowSkies/Cabin/DoubleSlide":"LowSkies/Cabin/SingleSlide",
            ShaderDatabase.Cutout,Color.Lerp(Color.white,DrawColor,.82f));
        var leaf=SlideMeshes[frame]??=TextureAtlasHelper.CreateMeshForUV(new Rect(travel,0f,1f-travel,1f),.5f);
        var slider=bay-along*(extent.x*travel*.5f);
        slider.y+=.014f;
        var size=new Vector3(extent.x*(1f-travel),1f,extent.y);
        Graphics.DrawMesh(leaf,Matrix4x4.TRS(slider,Quaternion.AngleAxis(angle,Vector3.up),size),mat,0);
    }
    private void DrawHatches(Vector3 center,Rot4 view,float turn)
    {
        int rescueSlide=WinchSlide;
        if(slide==0 && rescueSlide==0)return;
        var handler=GetHandler("doors");
        if(handler==null)return;
        var crew=handler.thingOwner;
        var swing=Quaternion.AngleAxis(turn,Vector3.up);
        var heading=Quaternion.AngleAxis(Heading,Vector3.up);
        bool wide=Spec.doorSpan>=2f,paired=handler.role.Slots>2;
        Vector2 extent=new(Spec.doorSpan,view.IsHorizontal?(wide?1.27f:1.04f):.89f);
        for(int sign=-1;sign<=1;sign+=2){
            int frame=sign>0?System.Math.Max(rescueSlide,slide):slide;
            if(frame==0)continue;
            float travel=Ease(frame/(float)SlideTicks);
            bool far=FarSide(view,sign);
            var anchor=Airframe.Offset(sign>0?Spec.doorRight:Spec.doorLeft,view);
            var outward=heading*Vector3.right*sign;
            var along=heading*Vector3.forward*sign;
            float angle=Heading-(sign>0?90f:270f);
            var bay=center+swing*anchor;
            bay.y+=far?-.022f:.003f;
            DrawPart(wide?(paired?"Cabin/DoubleBay":"Cabin/RescueBay"):"Cabin/SingleBay",bay,extent,angle);
            if(DoorsExposed && (sign<0 || rescueSlide==0)){
                for(int seat=0;seat<crew.Count;seat++){
                    if(DoorSide(seat)!=sign)continue;
                    var pawn=crew[seat];
                    if(pawn.Dead || pawn.Downed || (pawn==rider && rescueSlide>0))continue;
                    var root=RiderAt(seat,center,view,swing,outward);
                    int slot=seat+MountCount;
                    var station=stations!=null && slot<stations.Count?stations[slot]:null;
                    var weapon=pawn.equipment?.Primary;
                    var pose=AtDoor(seat,station,weapon,root,outward,false);
                    DrawRider(pawn,root,Rot4.FromAngleFlat(pose.Angle),
                        view.IsHorizontal?(wide?1f:.94f):.88f,view.IsHorizontal?turn:turn*.25f);
                    if(weapon==null || !weapon.def.IsRangedWeapon || !DoorsOpen || !wantDoors)continue;
                    PawnRenderUtility.DrawEquipmentAiming(weapon,pose.Point,pose.Angle);
                    DrawMuzzle(station,pose.Tip,pose.Angle,.73f);
                }
            }
            if(frame<SlideTicks)DrawSlide(wide,bay,along,extent,angle,travel,frame);
            // The near step masks the seated lower body in broadside views.
            // From the nose or tail the crew lean out past the edge. Keep
            // the step underneath to avoid running a rail across their faces.
            var jamb=bay;
            jamb.y+=view.IsHorizontal?.008f:.002f;
            DrawPart(wide?"Cabin/DoubleSill":"Cabin/SingleSill",jamb,extent,angle);
        }
    }
}
