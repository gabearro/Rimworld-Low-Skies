using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace LowSkies;

public sealed partial class Helicopter
{
    private static readonly string[] BentLoosePod={"Cargo/DamagedPod_north","Cargo/DamagedPod_east","Cargo/DamagedPod_south","Cargo/DamagedPod_west"};
    private static readonly string[] LoosePod={"Cargo/Pod_north","Cargo/Pod_east","Cargo/Pod_south","Cargo/Pod_west"};
    private static Material edge,steel,cloth,rigShadow;
    private static readonly Vector3 Rise=Vector3.forward;
    private int WinchSlide=>trip==null || trip.pod?0:Mathf.Clamp(
        Math.Min(lineTicks-trip.approach+13,trip.Return-lineTicks+13),0,SlideTicks);

    // Every line has its own layer. Put the dark edge behind the core and
    // keep the remote slings behind the load. GenDraw uses a unit mesh.
    private static void Rope(Vector3 a,Vector3 b,float layer,float width=.066f,bool webbing=false)
    {
        if((a-b).MagnitudeHorizontalSquared()<.0001f)return;
        edge??=SolidColorMaterials.SimpleSolidColorMaterial(new Color(.065f,.068f,.07f));
        steel??=SolidColorMaterials.SimpleSolidColorMaterial(new Color(.76f,.79f,.79f));
        cloth??=SolidColorMaterials.SimpleSolidColorMaterial(new Color(.95f,.64f,.25f));
        GenDraw.DrawLineBetween(a.WithY(layer),b.WithY(layer),edge,width);
        GenDraw.DrawLineBetween(a.WithY(layer+.0014f),b.WithY(layer+.0014f),webbing?cloth:steel,width*.46f);
    }

    private void WeightShadow(Vector3 below,float height,float width,float depth,float angle=0f)
    {
        if(height>=1f)return;
        rigShadow??=MaterialPool.MatFrom("LowSkies/Rig/Shadow",ShaderDatabase.Transparent);
        var light=GenCelestial.GetLightSourceInfo(Map,GenCelestial.LightType.Shadow);
        float scale=1f-.29f*height;
        below.y=AltitudeLayer.Shadows.AltitudeFor()+.002f;
        below.x+=Mathf.Clamp(light.vector.x*.25f,-1.7f,1.7f)*height;
        below.z+=-.16f-.72f*height;
        float alpha=.47f*(1f-Ease(height)) * Mathf.Lerp(.55f,1f,Map.skyManager.CurSkyGlow);
        var size=new Vector3(width*scale,1f,depth*scale);
        shade??=new MaterialPropertyBlock();
        shade.SetColor("_Color",new Color(1f,1f,1f,alpha));
        Graphics.DrawMesh(MeshPool.plane10,Matrix4x4.TRS(below,Quaternion.AngleAxis(angle,Vector3.up),size),
            rigShadow,0,null,0,shade);
    }

    // The aircraft model exports the offsets of all four eyes and locks.
    // The eyes top out at z = 62. The closed stop is z = 66.
    // The oblique projection is 0.62 cell vertically per model cell.
    private Vector3 CratePose(Vector3 center,float f)
    {
        var dock=center+Airframe.Offset(Spec.podCenter,podFacing);
        return (Vector3.Lerp(dock,WireFoot,f)+ProjectedSway).WithY(center.y-.033f);
    }

    private void DrawCrane(Vector3 center)
    {
        if(lineTicks<trip.FirstLine || lineTicks>trip.Top)return;
        float f=WireLength;
        var body=CratePose(center,f);
        float scale=Spec.craneUnit;
        float roll=-Swing*Mathf.Rad2Deg*.37f;
        var bank=Quaternion.AngleAxis(roll,Vector3.up);
        var along=Quaternion.AngleAxis(podFacing.AsAngle,Vector3.up);
        var roof=Pulley(center);
        if(PodOnWire){
            var extent=Pod.def.graphicData.drawSize;
            if(podFacing.IsHorizontal)extent=new Vector2(extent.y,extent.x);
            WeightShadow(MovingFoot+PendulumOffset,1f-f,Spec.podSpan.x+.92f,Spec.podSpan.y+1.12f,podFacing.AsAngle+roll);
            DrawPart((Pod.Dented?BentLoosePod:LoosePod)[podFacing.AsInt],body,extent,roll);
        }
        // On the ground the original building takes over. The empty
        // connectors stay on the same four eyes until the hooks are clear.
        for(int i=-1;i<=1;i+=2)
        for(int j=-1;j<=1;j+=2){
            var corner=along*new Vector3(i*Spec.eyeSpacing.x,0f,j*Spec.eyeSpacing.y);
            var eye=body+bank*(corner+Rise*(32f*.62f*scale));
            bool far=corner.z>0f;
            // The rear sheave sits just inboard of the lock. Separate
            // the two legs of each pair in the oblique projection, with
            // the last short length guided directly into its socket.
            var high=roof+corner;
            float guide=Ease(f*5f)*(far?-.27f:.065f);
            var lead=high+Vector3.right*Mathf.Sign(corner.x)*guide;
            float layer=center.y-(far?.047f:.021f);
            Rope(high,lead,layer,.11f);
            Rope(lead,eye,layer,far?.065f:.085f);
            DrawPart("Rig/Block",(eye+Rise*.056f).WithY(center.y-.017f),new Vector2(.255f,.314f),roll);
        }
    }

    private static void DrawPerson(Pawn who,Vector3 point,Rot4 look,float roll,float scale=1f)
    {
        if(!GlobalTextureAtlasManager.TryGetPawnFrameSet(who,out var frames,out _))return;
        var mesh=PawnFrame(who.Drawer.renderer,frames,look,PawnDrawMode.BodyAndHead);
        var mat=MaterialPool.MatFrom(new MaterialRequest(frames.atlas,ShaderDatabase.Cutout));
        Graphics.DrawMesh(mesh,Matrix4x4.TRS(point,Quaternion.AngleAxis(roll,Vector3.up),Vector3.one*scale),mat,0);
    }

    private Vector3 HoistPose(Vector3 center,float f)
    {
        var right=Quaternion.AngleAxis(Heading,Vector3.up)*Vector3.right;
        var threshold=center+Starboard(FlightView,Heading);
        var hanging=threshold+right*Outboard-Rise*(trip.litter?.18f:.34f);
        var hand=Vector3.Lerp(threshold-right*.055f,hanging,HandOff);
        return Vector3.Lerp(hand,WireFoot,f)+ProjectedSway;
    }

    private Vector3 Pulley(Vector3 center)
    {
        if(trip.pod)return center+Airframe.Offset(Spec.hook,podFacing);
        var view=FlightView;
        var turn=Quaternion.AngleAxis(Mathf.DeltaAngle(view.AsAngle,Heading),Vector3.up);
        var winch=center+turn*Airframe.Offset(Spec.hook,view);
        var outer=center+Starboard(view,Heading)+Quaternion.AngleAxis(Heading,Vector3.up)*Vector3.right*Outboard;
        return Vector3.Lerp(winch,outer+Rise*.87f,Boom);
    }

    private void DrawRescue(Vector3 center)
    {
        var view=FlightView;
        bool far=FarSide(view,1);
        float layer=center.y+(far?-.044f:.010f);
        float f=WireLength,delivery=HandOff;
        var turn=Quaternion.AngleAxis(Mathf.DeltaAngle(view.AsAngle,Heading),Vector3.up);
        var winch=center+turn*Airframe.Offset(Spec.hook,view);
        var head=Pulley(center);
        float reach=trip.litter?.79f:.96f;
        var point=HoistPose(center,f).WithY(layer);
        if(!far && delivery<.58f)point.y=center.y+.0039f;
        float bank=Swing*Mathf.Rad2Deg*(trip.litter?-.18f:-.76f);
        bool show=LoadOnWire && rider is {Destroyed:false,Dead:false} && WinchSlide>0;
        // The rescue rail deploys from the modeled winch above the right
        // door. The yoke hangs clear of the head, above two shoulder lines.
        Rope(winch,head,layer+.009f,.136f);
        DrawPart("Rig/Roller",head.WithY(layer+.013f),new Vector2(.32f,.32f));
        float bar=Ease(Math.Min(lineTicks-trip.FirstLine+23,trip.Top-lineTicks+23)/22f);
        // The spreader travels along the line partway to the passenger.
        // Match its horizontal lead to the angle of the real sling.
        var lead=new Vector3(trip.direction.x,0f,trip.direction.z)*(reach*EndDamping);
        var yoke=Vector3.Lerp(head,point+Rise*reach-lead,bar);
        yoke.z=Mathf.Min(yoke.z,head.z-.18f);
        Rope(head,yoke,layer+.008f,.078f);
        float tow=show?bar:Ease((f-.72f)/.28f);
        var tilt=Quaternion.AngleAxis(bank,Vector3.up);
        int sign=trip.groundRoll>180f || trip.groundRoll<0f?-1:1;
        float flat=sign*90f;
        float contact=trip.picking?1f-Ease((lineTicks-trip.Contact)/(float)trip.dwell):
            Ease((lineTicks-trip.Contact)/(float)trip.dwell);
        float pose=flat+Mathf.DeltaAngle(flat,trip.groundRoll)*contact;
        float litterTurn=bank+pose-90f;
        if(show){
            var shadow=MovingFoot+PendulumOffset;
            WeightShadow(shadow,1f-f,trip.litter?2.36f:1.28f,trip.litter?1.13f:.65f,litterTurn);
            if(trip.litter){
                var axis=Quaternion.AngleAxis(litterTurn,Vector3.up);
                DrawPart("Rig/Litter",point,new Vector2(2.08f,1.02f),litterTurn);
                DrawPerson(rider,point+Vector3.up*.003f+axis*Vector3.right*.035f,Rot4.South,pose+bank,.93f);
                DrawPart("Rig/LitterBelts",point+Vector3.up*.006f,new Vector2(2.08f,1.02f),litterTurn);
            }else{
                if(delivery<.22f)
                    DrawRider(rider,point+Vector3.up*.002f,Rot4.South,1f,bank);
                else{
                    DrawPart("Rig/SlingSeat",point,new Vector2(1f,1.4f),bank);
                    DrawPerson(rider,point+Vector3.up*.003f,Rot4.South,bank);
                    DrawPart("Rig/Harness",point+Vector3.up*.006f,new Vector2(1f,1.4f),bank);
                }
            }
        }
        if(bar<.01f)return;
        if(tow>.005f){
            for(int side=-1;side<=1;side+=2){
                var end=yoke+Vector3.right*(side*.43f);
                if(trip.litter){
                    for(int tether=-1;tether<=1;tether+=2){
                        var corner=point+Quaternion.AngleAxis(bank+pose-flat,Vector3.up)*new Vector3(side*.74f,0f,tether*.36f);
                        Rope(end,Vector3.Lerp(end,corner,tow),layer+(tether<0?.007f:-.004f),.055f,true);
                    }
                }else{
                    var link=point+tilt*new Vector3(side*.337f,0f,-.044f);
                    Rope(end,Vector3.Lerp(end,link,tow),layer+.001f,.068f,true);
                }
            }
        }
        DrawPart("Rig/Spreader",yoke.WithY(layer+.011f),new Vector2(1.10f,.34f));
        DrawPart("Rig/Block",(yoke+Rise*.125f).WithY(layer+.014f),new Vector2(.216f,.266f));
    }

    partial void DrawCable(Vector3 center)
    {
        if(!CableBusy || trip==null || !lineCell.IsValid || !lineCell.InBounds(Map))return;
        if(trip.pod)DrawCrane(center);
        else if(Boom>.001f)DrawRescue(center);
    }
}
