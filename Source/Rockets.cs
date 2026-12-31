using UnityEngine;
using Verse;

namespace LowSkies;

public sealed partial class Helicopter
{
    // The aft portion of an emerging rocket is occluded by the tube.
    public static float InsideTubeLayer=>AltitudeLayer.Skyfaller.AltitudeFor()-.028f;

    // One pilot, one bearing. Hold the firing angle for the exhaust flash,
    // then move to the next prepared pod. A blocked rail yields to a clear
    // one. An empty pod or one still cooling down cannot steer the aircraft.
    private bool PointRocketRail()
    {
        if(stations==null || !CombatReady || Ballistics.Unavailable)return false;
        int lead=-1;
        for(int i=0;i<MountCount && i<stations.Count;i++){
            var s=stations[i];
            if(s.gun?.Rocket!=true)continue;
            if(s.ShotAge is >=0 and <5)return true;
            if(!s.manual || !s.aimed || !s.target.IsValid || !s.target.Cell.InBounds(Map))continue;
            if(lead<0 || (stations[lead].obstructed!=0 && s.obstructed==0))lead=i;
        }
        if(lead<0)return false;

        // Work in the same projection as the raised hull. The parallel
        // line through the selected rail is offset from the helicopter's
        // centerline. Account for that offset even at minimum range.
        var aim=SightPoint(stations[lead].target)-DrawPos.Yto0();
        float distance=aim.magnitude;
        if(distance<.01f)return false;
        var view=FlightView;
        var anchor=MountAnchor(lead,true,view,Mathf.DeltaAngle(view.AsAngle,yaw));
        float lateral=Vector3.Dot(anchor,Quaternion.AngleAxis(view.AsAngle,Vector3.up)*Vector3.right);
        float heading=Mathf.Atan2(aim.x,aim.z)-Mathf.Asin(Mathf.Clamp(lateral/distance,-1f,1f));
        yaw=Mathf.MoveTowardsAngle(yaw,heading*Mathf.Rad2Deg,2.85f);
        return true;
    }

    private static bool RailAligned(GunPose pose,LocalTargetInfo target)
    {
        var path=SightPoint(target)-pose.Tip.Yto0();
        // Do not release at a target beside or behind the actual tube.
        return Vector3.Dot(path,pose.Bearing)>0f && Vector3.Angle(path,pose.Bearing)<.15f;
    }
}
