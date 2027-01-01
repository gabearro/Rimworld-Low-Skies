using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace LowSkies;

public sealed partial class Helicopter
{
    const int SlideTicks=24, CrossTicks=18;
    private bool wantDoors,legacyHatchSave;
    private int slide,soloSide=1,crossing;
    public bool DoorsRequested => wantDoors;
    public bool DoorsOpen => slide==SlideTicks && Airborne;
    public float DoorTravel => Airborne ? Mathf.SmoothStep(0f,1f,slide/(float)SlideTicks) : 0f;
    public bool DoorsExposed => Airborne && slide>=SlideTicks/2 && crossing==0;
    public string CabinState => slide==0 && !wantDoors ? "Doors closed" :
        crossing>0 && wantDoors ? "Changing sides" : DoorsOpen && wantDoors ? "Doors open" : wantDoors ? "Doors opening" : "Doors closing";
    private int DoorSeats => GetHandler("doors")?.role.Slots ?? 0;
    // A VF ThingOwner compacts its list after a death or a hoist exit.
    // Remember physical places while the doors are open so other riders
    // cannot jump to the opposite side halfway through an incoming burst.
    private List<int> doorPlaces;
    private void RememberPlaces()
    {
        doorPlaces??=new List<int>(DoorSeats);
        doorPlaces.Clear();
        var crew=GetHandler("doors")?.thingOwner;
        if(crew!=null)for(int i=0;i<crew.Count;i++)doorPlaces.Add(crew[i].thingIDNumber);
    }
    private int PlaceNumber(int seat)
    {
        if(doorPlaces is not {Count:>0})return seat;
        var crew=GetHandler("doors")?.thingOwner;
        if(crew==null || seat<0 || seat>=crew.Count)return seat;
        int place=doorPlaces.IndexOf(crew[seat].thingIDNumber);
        return place<0?seat:place;
    }
    private bool LoneRider => doorPlaces is {Count:>0}?doorPlaces.Count==1:GetHandler("doors")?.thingOwner.Count==1;
    internal int DoorSide(int seat) => seat==0 && LoneRider ? soloSide : PlaceNumber(seat)%2==0?1:-1;
    // Allow fire along either side of the nose or tail. A broadside order
    // must use the opening facing the target, never the opposite bulkhead.
    internal bool InDoorArc(int seat,IntVec3 cell)
    {
        var dir=(cell.ToVector3Shifted()-GroundCenter).normalized;
        return Vector3.Dot(dir,Quaternion.AngleAxis(Heading,Vector3.up)*Vector3.right)*DoorSide(seat)>=-.14f;
    }
    private void CrossCabin()
    {
        if(crossing!=0 || !LoneRider)return;
        crossing=CrossTicks;
        RefreshExposure();
    }
    internal float SeatAlong(int seat) => DoorSeats<=2 ? 0f : PlaceNumber(seat)<2?.51f:-.51f;
    internal Vector3 SeatLocal(int seat,Rot4 view)
    {
        int side=DoorSide(seat);
        var anchor=Airframe.Offset(side>0?Spec.doorRight:Spec.doorLeft,view);
        return anchor+Quaternion.AngleAxis(view.AsAngle,Vector3.up)*new Vector3(side*.07f,0f,SeatAlong(seat));
    }
    public bool OpenDoors(LocalTargetInfo? facing=null)
    {
        if(!CombatReady || DoorSeats<1)return false;
        if(!wantDoors && slide==0)RememberPlaces();
        if(!wantDoors && slide==0 && LoneRider){
            // A lone shooter can use either opening. Choose the visible one
            // initially, or the opening toward a directed target.
            var side=Quaternion.AngleAxis(Heading,Vector3.up)*Vector3.right;
            Vector3 direction=facing is {IsValid:true} t ? t.Cell.ToVector3Shifted()-GroundCenter : Vector3.back;
            soloSide=Vector3.Dot(side,direction)<-.001f?-1:1;
        }
        wantDoors=true;
        return true;
    }
    public void CloseDoors()
    {
        wantDoors=doorAuto=false;
        if(stations==null)return;
        for(int i=MountCount;i<stations.Count;i++){
            stations[i].Forget();
            stations[i].reloading=false;
        }
    }
    private void ShutCabin()
    {
        CloseDoors();
        slide=crossing=0;doorPlaces?.Clear();
        RefreshExposure();
    }
    // Temporarily replace VF's random passenger roll with the directional
    // intercept. Removing the modifier restores this seat's own armor upgrades.
    private static readonly VehicleUpgrade.RoleUpgrade OpenDoorRole=new(){
        key="doors",editKey="doors",exposed=true,chanceToHit=0f
    };
    private VehicleRole exposedRole;
    private void RefreshExposure()
    {
        var next=DoorsExposed?GetHandler("doors")?.role:null;
        if(next==exposedRole)return;
        exposedRole?.RemoveUpgrade(OpenDoorRole);
        exposedRole=next;
        exposedRole?.AddUpgrade(OpenDoorRole);
    }
    private void TickCabin()
    {
        if(wantDoors && (forced || !InFlightControl))CloseDoors();
        int step=Math.Sign((wantDoors?SlideTicks:0)-slide);
        if(step==0 && crossing==0)return;
        slide+=step;
        if(slide==0){crossing=0;doorPlaces?.Clear();}
        if(crossing>0 && --crossing==0 && wantDoors && LoneRider)soloSide=-soloSide;
        RefreshExposure();
    }
    private void SaveCabin()
    {
        if(Scribe.mode==LoadSaveMode.LoadingVars)legacyHatchSave=Scribe.loader.curXmlParent["lsHatchRequest"]==null;
        Scribe_Values.Look(ref wantDoors,"lsHatchRequest",false,true);
        Scribe_Values.Look(ref slide,"lsHatchTravel");
        Scribe_Values.Look(ref soloSide,"lsHatchSide",1);
        Scribe_Values.Look(ref crossing,"lsHatchCrossing");
        Scribe_Collections.Look(ref doorPlaces,"lsDoorPlaces",LookMode.Value);
        if(Scribe.mode==LoadSaveMode.PostLoadInit){
            // Before 1.2 a saved door order had no physical hatch state.
            if(legacyHatchSave){
                wantDoors=Airborne && (doorAuto || (stations?.Skip(MountCount).Any(s=>s.target.IsValid)??false));
                slide=wantDoors?SlideTicks:0;
            }
            slide=Mathf.Clamp(slide,0,SlideTicks);
            crossing=Mathf.Clamp(crossing,0,CrossTicks);
            if(!Airborne){wantDoors=false;slide=crossing=0;doorPlaces?.Clear();}
            else if((slide>0 || wantDoors) && doorPlaces is not {Count:>0})RememberPlaces();
            RefreshExposure();
        }
    }
    // A ground shot must first hit this vehicle. Then the incident side and
    // longitudinal impact position decide which occupied opening it can reach.
    // The same side and row indices drive the projectile origin and rendering.
    internal Pawn InterceptAtDoor(DamageInfo hit,IntVec2 local)
    {
        if(!DoorsExposed || !Spawned || hit.Amount<=0 || !hit.Def.harmsHealth || !hit.Def.isRanged || hit.Def.isExplosive ||
           hit.Instigator is not {Spawned:true} from || from==this || from.Map!=Map ||
           from is Helicopter {Airborne:true})return null;
        var seats=GetHandler("doors")?.thingOwner;
        if(seats==null || seats.Count==0)return null;
        var incoming=from.Position.ToVector3Shifted()-GroundCenter;
        incoming.y=0f;
        float broadside=Vector3.Dot(incoming.normalized,Quaternion.AngleAxis(Heading,Vector3.up)*Vector3.right);
        if(Mathf.Abs(broadside)<.25f)return null;
        int side=broadside>0f?1:-1;
        if(side>0 && WinchSlide>0)return null;
        // VF sometimes supplies only a center hit for a ranged projectile.
        // An explicitly off-center impact on the nose or tail cannot hit a seat.
        float along=Spec.doorRight[Rot4.East.AsInt].x;
        bool center=local.z==0;
        float distance=Mathf.Abs(local.z-along);
        if(!center && distance>Spec.doorSpan*.5f+.72f)return null;
        Pawn chosen=null;
        float best=999f;
        for(int i=0;i<seats.Count;i++){
            if(DoorSide(i)!=side || seats[i].Dead || seats[i].Downed || (seats[i]==rider && WinchSlide>0))continue;
            float diff=Mathf.Abs(local.z-along-SeatAlong(i));
            if(DoorSeats>2 && !center && diff>1.08f)continue;
            if(diff>best+.09f || (Mathf.Abs(diff-best)<.09f && Rand.Bool))continue;
            chosen=seats[i];best=diff;
        }
        if(chosen==null)return null;
        float chance=.42f*Mathf.Abs(broadside)*DoorTravel*Mathf.Lerp(1f,.42f,Mathf.Clamp01(best-.45f));
        return Rand.Chance(chance)?chosen:null;
    }
}

// Both the vanilla VF and CE armor paths enter ApplyDamage. Intercept once,
// before either armor solver handles the hull. A round taken by a rider is
// consumed there. Misses continue through the active framework's armor code.
[HarmonyPatch(typeof(VehicleStatHandler),nameof(VehicleStatHandler.ApplyDamage))]
[HarmonyBefore("CombatExtended.Compatibility.VehiclesCompat")]
[HarmonyPriority(Priority.First)]
internal static class OpenDoorDamage
{
    static bool Prefix(VehicleStatHandler __instance,VehiclePawn ___vehicle,DamageInfo dinfo,IntVec2 hitCell)
    {
        if(___vehicle is not Helicopter {DoorsExposed:true} h)return true;
        var rider=h.InterceptAtDoor(dinfo,hitCell);
        if(rider==null)return true;
        __instance.DeregisterImpacter(dinfo.Instigator);
        dinfo.SetHitPart(null);
        dinfo.SetBodyRegion(Rand.Chance(.22f)?BodyPartHeight.Top:BodyPartHeight.Middle,BodyPartDepth.Outside);
        var label=rider.LabelShortCap;
        var seat=h.RiderPoint(rider);
        var hit=rider.TakeDamage(dinfo);
        if(h.Spawned && hit.totalDamageDealt>0){
            MoteMaker.ThrowText(seat,h.Map,label+"  −"+Mathf.CeilToInt(hit.totalDamageDealt),new Color(1f,.61f,.48f));
            if(rider.Downed || rider.Dead)
                Messages.Message(label+" was hit in an open helicopter door.",h,MessageTypeDefOf.ThreatSmall);
        }
        return false;
    }
}

public sealed partial class Helicopter
{
    // VF passes the struck armor cell to its effecter, with no reference
    // to the vehicle. Retain the owner only during VF's own notification.
    public override void Notify_DamageImpact(VehicleComponent.DamageResult damageResult)
    {
        ObserveImpact(damageResult.damageInfo);
        var saved=AirHitVisual.Impact;
        try{
            AirHitVisual.Impact=Airborne && Spawned?this:null;
            base.Notify_DamageImpact(damageResult);
        }finally{AirHitVisual.Impact=saved;}
    }
}

// For a held pawn, TargetInfo resolves to the vehicle's ground cell.
// Redirect just the wound/armor visuals, preserving real hit locations.
[HarmonyPatch(typeof(Effecter),nameof(Effecter.Trigger))]
internal static class AirHitVisual
{
    [ThreadStatic] internal static Helicopter Impact;
    static void Prefix(Effecter __instance,TargetInfo __0,out Vector3? __state)
    {
        __state=null;
        Vector3 point;
        if(Impact is {} craft && craft.health.deflectionEffecter==__instance && !__0.HasThing){
            var local=(__0.CenterVector3-craft.Position.ToVector3Shifted()).Yto0();
            point=craft.DrawPos+Quaternion.AngleAxis(craft.Heading-craft.Rotation.AsAngle,Vector3.up)*local;
        }else if(__0.Thing is Pawn {ParentHolder:VehicleRoleHandler role} rider &&
           role.vehicle is Helicopter {DoorsExposed:true,Spawned:true} h &&
           (rider.health?.woundedEffecter==__instance || rider.health?.deflectionEffecter==__instance) &&
           h.GetHandler("doors")==role)point=h.RiderPoint(rider);
        else return;
        if(!point.InBounds(__0.Map))return;
        __state=__instance.offset;
        __instance.offset+=(point-__0.CenterVector3).Yto0();
    }
    static void Postfix(Effecter __instance,Vector3? __state)
    {
        if(__state.HasValue)__instance.offset=__state.Value;
    }
}
