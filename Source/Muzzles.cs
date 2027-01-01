using UnityEngine;
using Verse;

namespace LowSkies;

public sealed partial class Helicopter
{
    // One world-space pose feeds the gun sprite, flash, aim line and round.
    // Unity Y is the draw layer here. At release, detach the pose from the
    // aircraft and convert it to ground XZ plus projected height.
    private readonly struct GunPose
    {
        public readonly Vector3 Point,Bearing,Tip;
        public readonly float Scale,Angle;
        public GunPose(Vector3 point,Vector3 bearing,float reach,float scale=1f)
        {
            Point=point;Bearing=bearing;Scale=scale;
            Angle=Mathf.Repeat(Mathf.Atan2(bearing.x,bearing.z)*Mathf.Rad2Deg,360f);
            Tip=point+bearing*reach;
        }
    }
    private static Vector3 SightPoint(LocalTargetInfo target)
        =>target.HasThing && target.Thing.Spawned?target.Thing.DrawPos.Yto0():target.Cell.ToVector3Shifted();

    private Vector3 Bearing(Station s,Vector3 pivot,Vector3 rest,bool track,bool release,LocalTargetInfo? planned=null)
    {
        if(!release && s!=null && s.ShotAge<9 && s.lastBearing.sqrMagnitude>.5f)return s.lastBearing;
        if(!track || s==null)return rest;
        var aim=planned??s.target;
        if(!aim.IsValid || !aim.Cell.InBounds(Map))return rest;
        var delta=SightPoint(aim)-pivot.Yto0();
        return delta.sqrMagnitude>.0001f?delta.normalized:rest;
    }
    // Cardinal views project the vertical distance between a wing and
    // its rail in slightly different directions. Blend the cross-axis
    // component at the seam. Otherwise an order exactly between views
    // can make the pilot hunt back and forth across 45 degrees forever.
    private Vector3 MountAnchor(int slot,bool pod,Rot4 view,float turn)
    {
        var table=slot==0?(pod?Spec.podRail:null)??Spec.mount:Spec.mount2;
        var anchor=Airframe.Offset(table,view);
        if(!pod || Mathf.Abs(turn)<=30f)return anchor;
        var next=new Rot4((view.AsInt+(turn>0?1:3))%4);
        var other=Quaternion.AngleAxis(next.AsAngle-view.AsAngle,Vector3.down)*Airframe.Offset(table,next);
        var right=Quaternion.AngleAxis(view.AsAngle,Vector3.up)*Vector3.right;
        float weight=Mathf.SmoothStep(0f,.5f,(Mathf.Abs(turn)-30f)/15f);
        return anchor+right*(Vector3.Dot(other-anchor,right)*weight);
    }
    private GunPose OnMount(int slot,Station station,AircraftWeapon weapon,Vector3 center,
                             Rot4 view,float turn,bool flying,bool release,LocalTargetInfo? planned=null)
    {
        bool pod=weapon?.rocket==true;
        var anchor=MountAnchor(slot,pod,view,turn);
        var pivot=center+Quaternion.AngleAxis(turn,Vector3.up)*anchor;
        // Vehicle Framework uses Y for draw order. The receiver sits
        // behind the wing, its fixed shoe and the painted airframe.
        pivot.y-=.019f;
        var ahead=Quaternion.AngleAxis(view.AsAngle+turn,Vector3.up)*Vector3.forward;
        float scale=pod?1.44f:weapon==null?1.12f:1.32f;
        // Front edges on the 256 px equipment textures. Include the
        // fractional coverage of the final pixel on each centerline.
        float length=weapon?.sprite switch {
            "Belt"=>118.75f/256f,"Hammer"=>120f/256f,"Lance"=>122.5f/256f,
            "Salvo"=>115f/256f,_=>113.75f/256f
        };
        var axis=pod?ahead:Bearing(flying?station:null,pivot,ahead,flying,release,planned);
        return new GunPose(pivot,axis,length*scale,scale);
    }
    private Vector3 DoorRoot(int seat)
    {
        var view=FlightView;
        var outward=Quaternion.AngleAxis(Heading,Vector3.up)*Vector3.right*DoorSide(seat);
        return RiderAt(seat,DrawPos,view,Quaternion.AngleAxis(Heading-view.AsAngle,Vector3.up),outward);
    }
    internal Vector3 RiderPoint(Pawn rider)
    {
        var seats=GetHandler("doors")?.thingOwner;
        if(seats!=null)for(int i=0;i<seats.Count;i++)if(seats[i]==rider)return DoorRoot(i);
        return DrawPos;
    }
    private bool FarSide(Rot4 view,int side)=>view==Rot4.East ? side<0 : view==Rot4.West && side>0;
    private Vector3 RiderAt(int seat,Vector3 center,Rot4 view,Quaternion swing,Vector3 outward)
    {
        bool far=FarSide(view,DoorSide(seat));
        var root=center+swing*SeatLocal(seat,view);
        root.y+=(far?-.022f:.003f)+.005f;
        root+=outward*((far?.31f:view.IsHorizontal?.093f:.085f)*DoorTravel);
        if(!view.IsHorizontal)root.z-=.075f;
        return root;
    }
    private GunPose AtDoor(int seat,Station station,Thing weapon,Vector3 root,Vector3 outward,bool release,LocalTargetInfo? planned=null)
    {
        var shoulder=root+outward*.12f;
        bool engaging=station!=null && (planned.HasValue || station.ShotAge<9 ||
            station.Target.IsValid && station.Target.Cell.InBounds(Map) && InDoorArc(seat,station.Target.Cell));
        var rest=outward;
        if(!engaging && weapon?.def.IsRangedWeapon==true && DoorsOpen && wantDoors){
            var ahead=Quaternion.AngleAxis(Heading,Vector3.up)*Vector3.forward;
            rest=(outward+ahead*(DoorSeats>2 && PlaceNumber(seat)>=2?-.55f:.55f)).normalized;
        }
        var aim=Bearing(station,shoulder,rest,engaging,release,planned);
        // Recoil starts after release. At shot age zero the flash and the
        // first projectile position are exactly at the uncompressed muzzle.
        int age=station?.ShotAge??100;
        float recoil=!release && age is >0 and <6?.10f*(6-age)/5f:0f;
        var point=shoulder+aim*((engaging?.39f:.34f)-recoil);
        point.y+=.007f;
        float barrel=weapon?.def.graphicData?.drawSize.x??1f;
        return new GunPose(point,aim,.44f*barrel);
    }
    private GunPose FlightGun(int slot,bool release)=>ProjectedGun(slot,release,null);
    private GunPose ProjectedGun(int slot,bool release,LocalTargetInfo? planned)
    {
        var station=GunAt(slot);
        var view=FlightView;
        float turn=Mathf.DeltaAngle(view.AsAngle,Heading);
        var center=DrawPos;
        if(!IsDoor(slot))return OnMount(slot,station,(InstalledGun(slot)??station.fitted?.def)?.GetModExtension<AircraftWeapon>(),center,view,turn,true,release,planned);
        int seat=slot-MountCount;
        var outward=Quaternion.AngleAxis(Heading,Vector3.up)*Vector3.right*DoorSide(seat);
        var root=RiderAt(seat,center,view,Quaternion.AngleAxis(turn,Vector3.up),outward);
        return AtDoor(seat,station,station.lastWeapon,root,outward,release,planned);
    }
    private Vector3 LaunchPoint(GunPose pose)
    {
        float rise=VisualLift;
        return new Vector3(pose.Tip.x,rise,pose.Tip.z-rise);
    }
}
