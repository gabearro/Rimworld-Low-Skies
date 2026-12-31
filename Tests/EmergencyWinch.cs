using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using LowSkies;
using RimWorld;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    // Interrupt each type of winch at four points surrounding the two
    // ownership transfers. One column per point, all twelve at once.
    readonly HashSet<LiftSite> releasing=new(), failedPilot=new(), forcedFlight=new(), parked=new();
    void CheckLoadOwnership(LiftSite site, string when)
    {
        bool retained=site.heading.AsInt is 1 or 2;
        var target=site.Load;
        bool safe=retained ? site.Aboard && !target.Spawned :
            target.Spawned && target.Map==map && !site.Aboard &&
            (site.pod!=null ? site.ship.Pod==null : !site.ship.AllPawnsAboard.Contains(site.person));
        if(site.pod!=null){
            safe &= site.pod.Hold.innerContainer.Count==1 && site.pod.Hold.innerContainer[0]==site.freight &&
                site.freight.stackCount==40+site.heading.AsInt &&
                (retained || site.pod.Position==(site.heading.AsInt==0 ? site.Start : site.Goal));
        }else safe &= !site.person.Dead;
        Check(safe && !target.Destroyed,when+" "+site.Key+(retained?" retained ":" on ground ")+target.ThingID);
    }

    void RunInterruptedLifts()
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        for(int tick=0;tick<6;tick++){
            clock.DoSingleTick();
            if(phase==1 && sites.All(s=>s.ship.HoverReady)){
                foreach(var s in sites)
                    Check(s.pod!=null?s.ship.LiftPod(s.pod):s.ship.Hoist(s.person),"start recovery "+s.Key);
                phase=2;
            }
            if(phase<2)continue;
            foreach(var s in sites){
                if(parked.Contains(s))continue;
                var craft=s.ship;
                var state=Traverse.Create(craft);
                if(failedPilot.Contains(s)){
                    if(!forcedFlight.Contains(s)){
                        Check(!craft.CableBusy && state.Field("forced").GetValue<bool>() && !craft.CanSteer && craft.LastEmergency==FlightFault.PilotDown,
                            "emergency descent cancels cable "+s.Key);
                        forcedFlight.Add(s);
                    }
                    if(craft.Airborne)continue;
                    Check(craft.Spawned && Claims.ClaimedBy(craft.Position)==craft && !craft.Lift(),
                        "emergency landing retained pad and grounded pilot "+s.Key);
                    CheckLoadOwnership(s,"after touchdown");
                    parked.Add(s);
                    continue;
                }
                CheckFleetFlight(s);
                int column=s.heading.AsInt;
                if(craft.HoverReady){
                    Check(column>=2 && releasing.Add(s) && s.Aboard,"ready to deliver "+s.Key);
                    Check(s.pod!=null?craft.LowerPod(s.Goal,s.Turn):craft.Lower(s.person,s.Goal),
                        "start delivery "+s.Key);
                }
                if(!craft.CableBusy || (column>=2)!=releasing.Contains(s))continue;
                bool loaded=state.Property("LoadOnWire").GetValue<bool>();
                float length=state.Property("WireLength").GetValue<float>();
                if(loaded!=(column is 1 or 2) || length<.45f || length>.55f)continue;
                CheckLoadOwnership(s,"at interruption");
                var pilot=craft.GetHandler("pilot").thingOwner[0];
                HealthUtility.TryAnesthetize(pilot);
                Check(pilot.Downed && !craft.HasEnoughOperators,"pilot incapacitated "+s.Key);
                failedPilot.Add(s);
            }
            if(parked.Count!=sites.Count)continue;
            foreach(var s in sites)CheckLoadOwnership(s,"final accounting");
            Check(failedPilot.Count==12 && forcedFlight.Count==12 && releasing.Count==6 &&
                map.listerThings.ThingsOfDef(ThingDef.Named("LS_TrestleContainer")).Count==2 &&
                sites.Select(s=>s.Load).Distinct().Count()==12,
                "twelve emergency landings, two pods attached, two on the ground");
            End("COMPLETE");return;
        }
    }
}
