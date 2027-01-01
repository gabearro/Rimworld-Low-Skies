using System.Collections.Generic;
using UnityEngine;
using Verse;
using Vehicles;
using SmashTools;

namespace LowSkies;

public sealed partial class Helicopter
{
    private static readonly Dictionary<string,Material> Hardware=new();
    private static void DrawPart(string part,Vector3 position,Vector2 size,float yaw=0,bool transparent=false)
    {
        if(!Hardware.TryGetValue(part,out var mat)){
            mat=MaterialPool.MatFrom("LowSkies/"+part,transparent?ShaderDatabase.Transparent:ShaderDatabase.Cutout);
            Hardware.Add(part,mat);
        }
        Graphics.DrawMesh(MeshPool.GridPlane(size),position,Quaternion.AngleAxis(yaw,Vector3.up),mat,0);
    }
    // The flash inherits the barrel's layer. The wing can occlude its
    // inner edge while a door rifle remains in front of the open cabin.
    private static void DrawMuzzle(Station station,Vector3 tip,float angle,float size)
    {
        if(station==null || station.ShotAge is <0 or >=5)return;
        size*=1f-station.ShotAge*.14f;
        if(station.gun?.Rocket==true){
            // A small ignition at the bore, under the rim of the tube.
            tip.y-=.012f;
            DrawPart("Equipment/Flash",tip,new Vector2(size*.66f,size*.48f),angle-90f,true);
            return;
        }
        tip.y+=.003f;
        DrawPart("Equipment/Flash",tip,new Vector2(size,size),angle-90f,true);
    }
    // This plume belongs to the moving projectile. Its forward end stays
    // on the nozzle as the rocket drops away from the raised aircraft.
    public static void DrawRocketMotor(Vector3 pos,Quaternion direction,float travel,float length)
    {
        float tail=length*.37f;
        float burn=Mathf.Min(travel-tail,1.44f);
        if(burn<.045f)return;
        var axis=direction*Vector3.forward;
        var center=pos-axis*(tail+burn*.5f);
        center.y-=.004f;
        DrawPart("Equipment/Exhaust",center,new Vector2(burn,Mathf.Min(.49f,burn*.67f)),
                 Mathf.Atan2(axis.x,axis.z)*Mathf.Rad2Deg-90f,true);
    }
    private static readonly string[] BentPodArt={"Cargo/DamagedSling_north","Cargo/DamagedSling_east","Cargo/DamagedSling_south","Cargo/DamagedSling_west"};
    private static readonly string[] PodArt={"Cargo/Sling_north","Cargo/Sling_east","Cargo/Sling_south","Cargo/Sling_west"};

    // VF draws takeoffs and arrivals through this overload, bypassing normal
    // map drawing. Use the same hardpoints there as on the ground.
    public override void DrawAt(in Vector3 drawLoc,Rot8 rot,float rotation)
    {
        base.DrawAt(in drawLoc,rot,rotation);
        HardwareAt(drawLoc,Rot4.FromAngleFlat(rot.AsAngle),rotation,false);
    }
    private void DrawSling(Vector3 center,Rot4 view,float turn,bool flying)
    {
        if(Pod==null || (flying && PodOnWire))return;
        if(flying && SheddingPod){DrawSeparatedPod(center);return;}
        center.y-=.008f;
        var size=def.graphicData.drawSize;
        if(view.IsHorizontal)size=new Vector2(size.y,size.x);
        DrawPart((Pod.Dented?BentPodArt:PodArt)[view.AsInt],center,size,turn);
    }
    partial void DrawAttachments(Vector3 center,bool flying)
    {
        if(!flying){
            Vector2 size=def.graphicData.drawSize;
            var shadow=center;
            shadow.y=AltitudeLayer.Shadows.AltitudeFor();
            if(Rotation.IsHorizontal){
                shadow.z-=size.x*.29f;
                shadow.x+=(Rotation==Rot4.East?1:-1)*size.y*.115f;
                DrawPart("Equipment/Contact",shadow,new Vector2(size.y*.73f,size.x*.34f),0,true);
            }
            else DrawPart("Equipment/Contact",shadow,new Vector2(size.x*.89f,size.y*.97f),0,true);
        }
        var view=flying?FlightView:Rotation;
        HardwareAt(center,view,flying?Mathf.DeltaAngle(view.AsAngle,Heading):0f,flying);
    }
    private void HardwareAt(Vector3 center,Rot4 view,float turn,bool flying)
    {
        DrawSling(center,view,turn,flying);
        if(flying)DrawHatches(center,view,turn);
        if(stations==null)return;
        for(int i=0;i<MountCount && i<stations.Count;i++){
            var s=stations[i];
            var hardware=InstalledGun(i);
            if(hardware==null && (s.fitted==null || s.fitted.Destroyed || inventory==null || !inventory.innerContainer.Contains(s.fitted)))continue;
            var spec=(hardware??s.fitted.def).GetModExtension<AircraftWeapon>();
            var pose=OnMount(i,s,spec,center,view,turn,flying,false);
            DrawPart("Equipment/"+(spec?.sprite??"Swivel"),pose.Point,new Vector2(pose.Scale,pose.Scale),pose.Angle-90f);
            DrawPart("Equipment/Socket",pose.Point+Vector3.up*.005f,new Vector2(1.48f,1.48f),view.AsAngle+turn-90f);
            if(flying)DrawMuzzle(s,pose.Tip,pose.Angle,spec?.rocket==true?1.45f:.88f);
        }
    }
}
