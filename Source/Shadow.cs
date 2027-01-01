using RimWorld;
using UnityEngine;
using Verse;

namespace LowSkies;

public sealed partial class Helicopter
{
    // One cached material for each original silhouette. Fractional size and
    // opacity belong to this draw call. Never cache a mesh per altitude.
    private sealed class Cast
    {
        public readonly Material Near,High,Blades,LoadedNear,LoadedHigh;
        public Cast(Airframe frame)
        {
            Material Art(string name)=>MaterialPool.MatFrom("LowSkies/Shadows/"+frame.shadow+name,ShaderDatabase.Transparent);
            Near=Art("Low");High=Art("High");Blades=Art("Blades");
            if(frame.freightHook){LoadedNear=Art("LoadedLow");LoadedHigh=Art("LoadedHigh");}
        }
    }
    private Cast cast;
    private static MaterialPropertyBlock shade;
    private const float ShadowMargin=2.2f; // 1.1 cells per side in Art/shadows.cjs
    private static void Project(Material mat,Vector3 position,Vector2 extent,float scale,float angle,float opacity)
    {
        if(mat==null || opacity<=.003f)return;
        var size=new Vector3((extent.x+ShadowMargin)*scale,1f,(extent.y+ShadowMargin)*scale);
        var transform=Matrix4x4.TRS(position,Quaternion.AngleAxis(angle,Vector3.up),size);
        shade??=new MaterialPropertyBlock();
        shade.SetColor("_Color",new Color(1f,1f,1f,opacity));
        Graphics.DrawMesh(MeshPool.plane10,transform,mat,0,null,0,shade);
    }

    // The projected footprint stays under the craft when the nose turns.
    // Follow the map's east/west light without letting long winter shadows
    // drift so far that they no longer read as belonging to this aircraft.
    internal float ShadowScale => Mathf.Lerp(1f,.57f-.052f*ForwardSpeed,Height);
    private Vector3 CastCenter(Vector2 light)
    {
        float rise=Height;
        var p=GroundCenter;
        p.y=AltitudeLayer.Shadows.AltitudeFor();
        p.x+=Mathf.Clamp(light.x*.30f,-1.85f,1.85f)*rise;
        p.z+=-.14f+Mathf.Clamp(light.y*.48f,-1.48f,-.58f)*rise;
        return p;
    }
    partial void DrawFlightShadow()
    {
        if(Map==null || Spec.shadow==null)return;
        cast??=new Cast(Spec);
        var light=GenCelestial.GetLightSourceInfo(Map,GenCelestial.LightType.Shadow);
        float sky=Mathf.Lerp(.48f,1f,Map.skyManager.CurSkyGlow)*Mathf.Lerp(.55f,1f,light.intensity);
        float height=Height,scale=ShadowScale;
        var center=CastCenter(light.vector);
        var size=def.graphicData.drawSize;
        bool loaded=Spec.freightHook && Pod!=null && !PodOnWire && !SheddingPod;
        float high=Mathf.SmoothStep(0f,1f,height);
        Project(loaded?cast.LoadedNear:cast.Near,center,size,scale,Heading,(1f-high)*sky*.50f);
        Project(loaded?cast.LoadedHigh:cast.High,center,size,scale,Heading,high*sky*.39f);

        // Project the rotor over the real shaft. Read VF's current angle,
        // including both counter-rotating heads and the second head's phase.
        float d=2f*Spec.discRadius;
        var hub=center+Quaternion.AngleAxis(Heading,Vector3.up)*Vector3.forward*(Spec.mastAhead*scale);
        hub.y+=.001f;
        foreach(var overlay in DrawTracker.overlayRenderer.Overlays){
            if(overlay.data.identifier is not ("LS_MainRotor0" or "LS_MainRotor1"))continue;
            Project(cast.Blades,hub,new Vector2(d,d),scale,
                Heading+overlay.Transform.rotation+overlay.data.rotation,sky*Mathf.Lerp(.235f,.16f,height));
        }
    }
}
