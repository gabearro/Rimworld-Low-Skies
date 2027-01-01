using RimWorld;
using UnityEngine;
using Verse;

namespace LowSkies;

public sealed partial class Helicopter
{
    private bool SheddingPod=>fall is {separatedCrane:true} && fall.drop.IsValid && Pod!=null;
    private bool SafePodSite(IntVec3 aim,Rot4 first,float radius,out IntVec3 site,out Rot4 face,Vector3 side=default)
    {
        foreach(var c in GenRadial.RadialCellsAround(aim,radius,true)){
            if(!c.InBounds(Map) || !GenSight.LineOfSight(Position,c,Map,true))continue;
            for(int turn=0;turn<2;turn++){
                var test=new Rot4((first.AsInt+turn)%4);
                if(!CanRelease(c,test,true))continue;
                var box=GenAdj.OccupiedRect(c,test,Pod.def.size);
                if(box.Overlaps(this.OccupiedRect()))continue;
                if(side!=Vector3.zero && !ClearOfSlide(box,side))continue;
                bool clear=true;
                foreach(var tile in box){
                    if(tile.GetFirstItem(Map)!=null || tile.GetFirstBuilding(Map)!=null){
                        clear=false;break;
                    }
                }
                if(!clear)continue;
                face=test;site=c;return true;
            }
        }
        site=IntVec3.Invalid;face=first;
        return false;
    }

    private void PlanPodSeparation()
    {
        // Only a doomed crane can shear the locks. A repairable descent
        // keeps the original pod aboard. When there is a clear, long runout,
        // let the crate fall first and the heavy fuselage slide beyond it.
        if(fall.Speed<3.6f || fall.altitude<.8f)return;
        var axis=new Vector3(fall.dx,0f,fall.dz).normalized;
        var side=new Vector3(axis.z,0f,-axis.x);
        var face=Rot4.FromAngleFlat(Mathf.Atan2(axis.x,axis.z)*Mathf.Rad2Deg);
        for(float d=0;d<=17f;d+=.5f){
            var cell=(GroundCenter+axis*d).ToIntVec3();
            if(!Inside(cell) || Contact(Map,cell,face,0f,out _,out _)!=ImpactSurface.Ground)return;
        }
        // The long VF footprint is cardinal even along a diagonal course.
        // Leave extra space for the outer rear corner on oblique slides.
        float offset=SlideWidth(side)+2f+1.5f*Mathf.Min(Mathf.Abs(side.x),Mathf.Abs(side.z));
        foreach(int sign in new[]{1,-1}){
            var aim=(GroundCenter+axis*2.35f+side*(offset*sign)).ToIntVec3();
            if(!SafePodSite(aim,face,1.6f,out var drop,out var turn,side))continue;
            fall.separatedCrane=true;
            fall.duration=Mathf.RoundToInt(104f*Mathf.Sqrt(fall.altitude));
            fall.separationTicks=Mathf.RoundToInt(fall.duration*.5f);
            fall.drop=drop;fall.dropFace=turn;
            fall.attachment=GroundCenter+Quaternion.AngleAxis(Mathf.DeltaAngle(FlightView.AsAngle,yaw),Vector3.up)*
                Airframe.Offset(Spec.podCenter,FlightView);
            fall.releaseHeight=VisualLift;
            fall.releaseYaw=yaw;
            return;
        }
    }

    private float SlideWidth(Vector3 side)
    {
        float a=Mathf.Abs(side.x),b=Mathf.Abs(side.z);
        return Mathf.Max(2.1f,(def.size.z*Mathf.Min(a,b)+def.size.x*Mathf.Max(a,b))*.5f+.1f);
    }

    private bool ClearOfSlide(CellRect rect,Vector3 side)
    {
        float threshold=SlideWidth(side);
        foreach(var tile in rect)
            if(Mathf.Abs(Vector3.Dot(tile.ToVector3Shifted()-GroundCenter,side))<threshold)return false;
        return true;
    }

    private void DrawSeparatedPod(Vector3 center)
    {
        float t=Mathf.Clamp01(fall.age/(float)fall.separationTicks);
        var rect=GenAdj.OccupiedRect(fall.drop,fall.dropFace,Pod.def.size);
        var foot=new Vector3((rect.minX+rect.maxX+1)*.5f,0f,(rect.minZ+rect.maxZ+1)*.5f);
        var floor=Vector3.Lerp(fall.attachment,foot,t*(1.17f-.17f*t));
        float angle=Mathf.LerpAngle(fall.releaseYaw,fall.dropFace.AsAngle,t)+Mathf.Sin(t*Mathf.PI)*13f;
        var view=Rot4.FromAngleFlat(angle);
        float height=1f-t*t;
        var draw=(floor+Vector3.forward*(fall.releaseHeight*height)).WithY(center.y-.033f);
        var extent=Pod.def.graphicData.drawSize;
        if(view.IsHorizontal)extent=new Vector2(extent.y,extent.x);
        WeightShadow(floor,height,Spec.podSpan.x+.92f,Spec.podSpan.y+1.12f,angle);
        DrawPart((Pod.Dented?BentLoosePod:LoosePod)[view.AsInt],draw,extent,Mathf.DeltaAngle(view.AsAngle,angle));
    }

    private void SeparatePod()
    {
        // One owner throughout the animation. Validate again at ground
        // contact in case a pawn has walked onto the original landing area.
        var side=new Vector3(fall.dz,0f,-fall.dx).normalized;
        var pod=Pod;
        if(SafePodSite(fall.drop,fall.dropFace,2f,out var cell,out var face,side) &&
           SetPod(cell,face,true)){
            fall.detached=pod;
            pod.Crumple(fall.Speed);
            ImpactEffect(cell,ImpactSurface.Ground,.49f);
            Log.Message($"[Low Skies] {ThingID} shed {pod.ThingID} at {cell}, {pod.HitPoints}/{pod.MaxHitPoints} HP.");
        }
        fall.drop=IntVec3.Invalid;
    }
}
