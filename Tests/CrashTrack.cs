using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    Vector3 tangent,fallOrigin;
    int lostOn;
    Helicopter targetCraft;
    IntVec3 Track(int i,int dx=0)=>map.Center+new IntVec3(dx-17,0,(i-3)*20);
    void SetupTrack()
    {
        Flat(map.Center,110,152);
        HoldBystanders();
        line=new List<Helicopter>();
        for(int i=0;i<7;i++){
            var craft=Make(i==0?"Kestrel":"Lantern",Track(i),Rot4.East);
            Crew(craft,"pilot");
            Check(craft.Lift(),"flight "+i);
            line.Add(craft);
        }
        // Stationary aircraft and an adjacent bystander wall are never
        // eligible for silent replacement by vehicle placement.
        // At cruise the aircraft clears the old target at +27 before dropping to vehicle height.
        targetCraft=Make("Lantern",Track(2,42),Rot4.East);
        GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall,ThingDefOf.Steel),Track(2,46),map);
        h=line[0];
        phase=1;
    }

    static void BreakComponent(Helicopter craft,string key)
    {
        var part=craft.statHandler.GetComponent(key);
        part.TakeDamage(craft,new DamageInfo(DamageDefOf.Blunt,part.MaxHealth+3f),true);
    }
    void RunTrack()
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        for(int i=0;i<8;i++){
            clock.DoSingleTick();
            if(phase==1 && line.All(c=>c.HoverReady)){
                Check(h.Orbit(Track(0,14)),"bank onto the circle");
                Check(line[1].LandAt(Track(1),Rot4.North),"begin an ordinary descent");
                Check(line[2].FlyTo(Track(2,52)),"cross the ground vehicle's lane");
                Check(line[3].FlyTo(Track(3,52)),"run toward a distant waypoint");
                var fragile=line[4];
                foreach(var part in fragile.statHandler.components)
                    part.SetHealth(part.props.key is "Mast" or "Power" or "Controls"?part.MaxHealth*.40f:0f);
                fragile.statHandler.MarkAllDirty();
                Check(fragile.GetStatValue(VehicleStatDefOf.BodyIntegrity)<.15f &&
                    fragile.GetStatValue(VehicleStatDefOf.FlightControl)>0f,"severe structural loss while all three critical systems still operate");
                BreakComponent(line[5],"Controls");
                Check(line[6].FlyTo(Track(6,52)),"accelerate on the sixth lane");
                phase=2;
            }else if(phase==2 && line[1].Height is <.5f and >.3f){
                Check(line[4].LastEmergency==FlightFault.Integrity && line[5].LastEmergency==FlightFault.Controls,
                    "real VF control damage and very low airframe health both force a descent");
                Check(!line[5].CanSteer && line[5].Position==Track(5),"a hover falls in place");
                BreakComponent(line[1],"Mast");
                phase=3;
            }else if(phase==3 && line[2].Position.x>=Track(2,10).x){
                Check(line[1].LastEmergency==FlightFault.Rotor && line[1].Position==Track(1),"rotor failure partway through landing");
                BreakComponent(line[2],"Power");
                Check(line[3].FlyTo(Track(3,-23)),"order a reversal");
                BreakComponent(line[6],"Power");
                lostOn=clock.TicksGame;
                phase=4;
            }else if(phase==4 && clock.TicksGame>=lostOn+5){
                Check(Traverse.Create(line[3]).Field("vx").GetValue<float>()>0f,"old velocity persists while braking");
                BreakComponent(line[3],"Power");
                var check=Traverse.Create(h);
                tangent=new Vector3(check.Field("vx").GetValue<float>(),0,check.Field("vz").GetValue<float>()).normalized;
                fallOrigin=h.GroundCenter;
                Check(tangent.sqrMagnitude>.95f && h.Mode==FlightMode.Orbit && Mathf.Abs(tangent.z)>.1f,"diagonal orbit at impact");
                // The rail faces away from the flight path.
                check.Field("yaw").SetValue(Mathf.Atan2(tangent.x,tangent.z)*Mathf.Rad2Deg+160f);
                BreakComponent(h,"Power");
                phase=5;
            }else if(phase==5 && clock.TicksGame>=lostOn+40){
                float before=line[6].Height;
                line[6].Kill(new DamageInfo(DamageDefOf.Blunt,240f),DestroyMode.KillFinalize,true);
                clock.DoSingleTick();
                before=line[6].Height;
                line[6].Kill(new DamageInfo(DamageDefOf.Blunt,240f),DestroyMode.KillFinalize,true);
                Check(!line[6].Destroyed && line[6].Height==before && before<1f,"repeated fatal hits do not restart a fall");
                phase=6;
            }else if(phase==6 && line.All(c=>!c.Airborne || c.Destroyed)){
                var actual=h.GroundCenter-fallOrigin;
                Write($"TANGENT  start={fallOrigin} velocity={tangent} actual={actual} dot={Vector3.Dot(actual.normalized,tangent)}");
                foreach(var c in line)Write($"LANE  {c.ThingID} {c.Position} {c.LastEmergency} {c.LastImpact} destroyed={c.Destroyed}");
                Check(Vector3.Dot(actual.normalized,tangent)>.99f && actual.magnitude>8f,"orbit follows real tangent, ignoring aim and orbit center");
                Check(line[2].LastImpact==ImpactSurface.Vehicle && !targetCraft.Destroyed &&
                    targetCraft.GetStatValue(VehicleStatDefOf.BodyIntegrity)<1f && Track(2,46).GetEdifice(map)!=null,
                    "first vehicle hit, neighboring wall untouched");
                Check(line[3].Position.x>Track(3,17).x,"braking helicopter kept its momentum away from the new order");
                Check(line[5].Position==Track(5) && !line[5].Destroyed,"stationary descent did not invent momentum");
                Check(line[6].Destroyed && map.listerThings.AllThings.Count(t=>t.def.defName=="LS_Lantern_Wreck" &&
                    Math.Abs(t.Position.z-Track(6).z)<7)==1,"one terminal impact and wreck");
                Check(line[4].Destroyed || line[4].LiftProblem()!=null,"blocked flight until the aircraft is fit");
                End("COMPLETE");return;
            }
        }
    }
}
