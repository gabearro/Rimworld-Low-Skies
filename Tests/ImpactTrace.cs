using System;
using System.Collections.Generic;
using System.Linq;
using LowSkies;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;
using Vehicles;

namespace SkyTest;

public sealed partial class Bench
{
    readonly List<Pawn> attackGroup=new();
    string previousCore;
    int attackStart;
    // Controlled attack on the same lane used in the ten-aircraft run.
    // The enemy fires real verbs. Never write vehicle HP or flight stats.
    void SetupForensic()
    {
        origin=map.Center+new IntVec3(34,0,27);
        Flat(origin,60,58);
        TraceHits();
        h=Make("Lantern",origin);
        Crew(h,"pilot");Crew(h,"gunner",true);
        var control=VehicleStatDefOf.FlightControl;
        Write($"CONTROL base={control.Worker.GetBaseValue(h)} offset={h.statHandler.GetStatOffset(control)} aggregate={control.operationType} stat={h.GetStatValue(control)}");
        Check(h.GetStatValue(control)==1f && h.statHandler.GetStatOffset(control)==0f && h.statHandler.GetComponent("Controls").HealthPercent==1f,
            "healthy flight controls before contact");
        var type=DefDatabase<ThingDef>.GetNamedSilentFail("RTMI_Gun_Autocannon")??ThingDef.Named("Gun_AssaultRifle");
        var gun=Add(h,type);
        Check(h.Fit(0,gun),"fit "+type.defName+" for a static hover");
        var types=Ballistics.Current.Choices(h.Context(0).Gun).ToList();
        if(types.Count>0){
            var pick=types[Math.Min(1,types.Count-1)];
            h.ChooseAmmo(0,pick);Add(h,pick,Math.Min(10,pick.stackLimit));
        }
        Check(h.Lift(),"lift from the fourth firing lane with weapons held");
        CameraAt(origin,11f);
        phase=1;
    }
    void RunForensic(int elapsed)
    {
        var clock=Find.TickManager;clock.CurTimeSpeed=TimeSpeed.Paused;
        for(int tick=0;tick<5;tick++){
            clock.DoSingleTick();
            int now=clock.TicksGame;
            if(phase==1 && h.HoverReady){
                var kind=DefDatabase<PawnKindDef>.GetNamed("Mech_Lancer");
                var f=Faction.OfMechanoids;
                for(int offset=-3;offset<=3;offset+=2){
                    var hostile=PawnGenerator.GeneratePawn(kind,f);
                    var cell=origin+new IntVec3(offset,0,run.Contains("near")?5:12);
                    GenSpawn.Spawn(hostile,cell,map,Rot4.South);
                    hostile.GetComp<CompCanBeDormant>()?.WakeUp();
                    attackGroup.Add(hostile);
                    Write("CONTACT "+now+" "+hostile.ThingID+" "+hostile.Position+" hostile="+hostile.HostileTo(Faction.OfPlayer)+" "+hostile.equipment?.Primary);
                }
                LordMaker.MakeNewLord(f,new LordJob_AssaultColony(f,false,false,false,false,false),map,attackGroup);
                foreach(var enemy in attackGroup){
                    var attack=JobMaker.MakeJob(JobDefOf.AttackStatic,h);
                    attack.verbToUse=enemy.TryGetAttackVerb(h);
                    attack.maxNumStaticAttacks=50;
                    if(attack.verbToUse!=null)enemy.jobs.StartJob(attack,JobCondition.InterruptForced);
                }
                attackStart=now;phase=2;
            }
            if(phase==2){
                if(h.Destroyed)throw new InvalidOperationException("Aircraft destroyed before the flight check");
                var core=string.Join(" ",new[]{"Cockpit","Power","Mast","Controls"}.Select(k=>k+"="+h.statHandler.GetComponent(k)?.Health))+" C="+h.GetStatValue(VehicleStatDefOf.FlightControl);
                if(core!=previousCore){Write("PARTS "+now+" "+core);previousCore=core;}
                if(now-attackStart==67)Capture("contact");
                if(now-attackStart==255)Write("OPPONENTS "+string.Join(" / ",attackGroup.Select(p=>p.CurJobDef+" "+p.CurJob?.targetA.Thing)));
                if(h.LastEmergency!=FlightFault.None || now-attackStart>1100){
                    Check(h.GunAt(0).Shots==0 && !h.CableBusy,"no outgoing fire or winch operation");
                    Check(h.statHandler.NeedsRepairs || h.LastEmergency is FlightFault.PilotDown or FlightFault.PilotDead,
                        "at least one real incoming hit");
                    var failed=h.LastEmergency switch{
                        FlightFault.Controls=>"Controls",FlightFault.Engine=>"Power",FlightFault.Rotor=>"Mast",_=>null};
                    if(failed!=null)Check(h.statHandler.GetComponent(failed).Efficiency<=0f &&
                        h.GetStatValue(VehicleStatDefOf.FlightControl)<=0f && h.GetInspectString().Contains("HP"),
                        "log and pilot warning identify the inoperative component");
                    Check(h.LastEmergency!=FlightFault.ControlSignal,"incoming fire does not create an unexplained signal loss");
                    Write($"RESULT {now} emergency={h.LastEmergency} {core}");
                    Capture("result");phase=3;frames=0;
                    return;
                }
            }else if(phase==3 && ++frames>=8){End("COMPLETE");return;}
        }
    }
}
