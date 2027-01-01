using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using UnityEngine;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    bool Axial=>run.Contains("axial");
    bool Continuous=>run.Contains("auto");
    bool Obstacle=>run.Contains("roof");
    bool CircleTest=>run.Contains("orbit");
    bool BreakOff=>run.Contains("divert");
    bool SwingControls=>run.Contains("controls");
    bool LateHold=>run.Contains("late");
    bool SlingForward=>run.Contains("forward");
    bool AutoBrake=>run.Contains("arrive");
    IntVec3 SlingFirst=>Axial?Relative(3,-14):Relative(AutoBrake?7:SlingForward?16:-14,-1);
    IntVec3 SlingEnd=>SlingForward?Relative(11,-1):Relative(4,0);
    IntVec3 DivertEnd=>Relative(-3,-2);
    IntVec3 SlingDelivery=>BreakOff?Relative(-7,-1):SlingForward?Relative(7,-2):Relative(0,-1);
    T SlingValue<T>(string field)=>Traverse.Create(RigTravel).Field(field).GetValue<T>();
    Vector3 SwayPosition=>Traverse.Create(h).Property("PendulumOffset").GetValue<Vector3>();
    Vector3 SwayUnit=>SlingValue<Vector3>("direction");
    Vector3 SwaySpeed=>SlingValue<Vector3>("velocity");
    string resumedSling;
    float lag,overshoot,settle,radialPeak,holdLength,travelAfterBraking;
    Vector3 initialSupport,brakingAt;
    bool sawReel,sawBrake,sawRecovery,sawRelease;
    int filmTail;
    string SlingState()
    {
        var who=Crate?h.Pod.ThingID:RigGet<Pawn>("rider").ThingID;
        return who+" "+h.Mode+" "+h.WinchHeld+" "+RigGet<int>("lineTicks")+" "+h.GroundCenter.ToString("R")+
            " "+LineExtension.ToString("R")+" "+SwayUnit.ToString("R")+" "+SwaySpeed.ToString("R")+
            " "+SlingValue<Vector3>("previousSpeed").ToString("R")+" "+SlingValue<float>("length").ToString("R");
    }
    void SetupSlingFlight()
    {
        if(!reloaded){
            SetupRig();
            if(CircleTest || Axial || Continuous || SlingForward){
                foreach(var c in CellRect.CenteredOn(origin,36,36))
                    foreach(var plant in c.GetThingList(map).OfType<Plant>().ToList())
                        if(plant.def.plant.IsTree)plant.DeSpawn();
            }
            return;
        }
        origin=new IntVec3(64,0,62);
        h=map.listerThings.AllThings.OfType<Helicopter>().Single();
        if(Crate)box=h.Pod;else patient=RigGet<Pawn>("rider");
        string saved=File.ReadAllText(RigRecord);
        Write("SUSPENDED  "+saved+" -> "+resumedSling);
        Check(resumedSling==saved,"exact saved hook, velocity and pendulum state");
        Check(resumedWithLoad && h.Mode==FlightMode.Transit && h.WinchHeld,"active route and held line after reload");
        phase=3;rigClock=0;rigTick=62;
        initialSupport=SlingValue<Vector3>("station");
        holdLength=LineExtension;
        lag=Axial?SwayPosition.z:SwayPosition.x;
        RigCamera();
    }
    void ToggleRig()
    {
        var control=h.GetGizmos().OfType<Command_Toggle>().Single(c=>c.defaultLabel=="Hold winch");
        bool before=control.isActive();
        Check(!control.Disabled && control.icon==ContentFinder<Texture2D>.Get("LowSkies/UI/Winch"),"winch toggle available");
        control.toggleAction();
        Check(control.isActive()!=before && h.WinchHeld==!before,"winch change via gizmo");
    }
    void SwingSample(string name)
    {
        Write($"SWING  {name} frame={frameCount} tick={rigTick-rigClock} mode={h.Mode} support={h.GroundCenter:F3} pendulum={SwayPosition:F4} cable={LineExtension:F4} motion={h.InMotion}");
        var tip=Traverse.Create(h).Method("Pulley",h.DrawPos).GetValue<Vector3>();
        var load=WirePoint(LineExtension);
        float speed=RigGet<float>("vx")*60f;
        Write($"VISIBLE  {name} heading={h.Heading:F1} eastSpeed={speed:F4} pulley={tip.x:F4} load={load.x:F4} relative={load.x-tip.x:F4}");
        if(!Axial && name=="lag"){
            Check((SlingForward?1:-1)*speed>.2f && (load.x-tip.x)*speed<-.07f,
                "drawn load hangs behind the moving pulley");
            if(SlingForward)Check(h.Heading==90f && load.x<tip.x,"eastbound nose and load on left");
        }
        if(!Axial && name=="overshoot")
            Check((SlingForward?1:-1)*(load.x-tip.x)>.04f && Mathf.Abs(speed)<.02f,"drawn load swings past the stopped pulley");
        if(!RecordRaid)Capture(name);
    }
    void SwingIntegrity()
    {
        if(!h.CableBusy || !OnWire || LineExtension<.002f){wasLoaded=false;return;}
        var p=WirePoint(LineExtension);
        if(wasLoaded){
            float delta=(p-lastLoad).MagnitudeHorizontal();
            peakStep=Math.Max(peakStep,delta);
            if(float.IsInfinity(delta) || float.IsNaN(delta) || delta>.21f)throw new Exception($"Load jumped {delta:F3} at {rigTick} from {lastLoad} to {p}");
        }
        lastLoad=p;wasLoaded=true;
        var n=SwayUnit;
        if(Mathf.Abs(n.magnitude-1f)>.00003f || n.y>-.82f || Mathf.Abs(Vector3.Dot(n,SwaySpeed))>.00003f)
            throw new Exception("constraint drift "+n+" "+SwaySpeed);
        if(Crate?box==null || box.Spawned || h.Pod!=box || box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)!=1320:
            patient.Spawned || !h.AllPawnsAboard.Contains(patient))throw new Exception("lost or duplicated suspended load");
        if(h.Position!=h.GroundCenter.ToIntVec3())throw new Exception("wrong grid location under aircraft");
    }
    void RunSlingFlight()
    {
        var clock=Find.TickManager;
        clock.CurTimeSpeed=TimeSpeed.Paused;
        Find.ScreenshotModeHandler.Active=!(SwingControls && phase==3 && rigTick-rigClock>=49 && rigTick-rigClock<=82);
        if(++frames<8)return;
        if(RecordRaid && frameCount>=6 && !File.Exists(Still(frameCount-6)))return;
        if(phase==11){
            if(!RecordRaid || File.Exists(Still(frameCount-1)))End("COMPLETE");
            return;
        }
        bool show=phase>1 && phase<=5;
        int stride=RecordRaid?run.Contains("smooth")?1:2:4;
        for(int i=0;i<stride;i++){
            clock.DoSingleTick();rigTick++;
            if(phase==1 && h.HoverReady){
                RigCamera();phase=12;rigClock=rigTick;
            }
            if(phase==12 && rigTick-rigClock>=31){
                if(Crate)GizmoTarget(h,"Hook pod",box);else GizmoTarget(h,"Hoist pawn",patient);
                RigCamera();
                Check(!h.CanSteer && h.CableBusy,"initial approach waits for the hook");
                initialSupport=SlingValue<Vector3>("station");
                if(!Continuous && !LateHold)ToggleRig();
                phase=2;Write("START UP  "+frameCount);
            }
            SwingIntegrity();
            if(phase==2){
                int t=RigGet<int>("lineTicks");
                if(t==Mark("FirstLine")+10){
                    Check(h.FlyTo(SlingFirst),"queue pickup departure");RigCamera();
                    Check(h.Mode==FlightMode.Hover && SlingValue<FlightMode>("order")==FlightMode.Transit,
                        "early order waits at the rescue site");
                    Check(!h.LandAt(ReallyClear,Rot4.East) && LaunchButton(h).Disabled &&
                        !EngineSwitch(h).Disabled && !h.CombatReady,"landing, world travel and weapons interlocked, braking available");
                    SwitchEngine(h);
                    Check(SlingValue<FlightMode>("order")==FlightMode.Hover && h.CableBusy && h.Drafted &&
                        EngineSwitch(h).Disabled,"Stop cancels only the departure, not the winch");
                    Check(h.FlyTo(SlingFirst),"restore queued departure");
                }
                if(t>=Mark("FirstLine") && (t<Mark("Haul") || LineExtension>.731f) &&
                    (h.GroundCenter-initialSupport).MagnitudeHorizontal()>.001f)
                    throw new Exception("dragged a load during hookup");
                if(h.Mode==FlightMode.Transit){
                    Check(OnWire && LineExtension>0f && LineExtension<=(Crate?.62f:.73f),"pilot leaves only after lifting clear");
                    phase=3;rigClock=rigTick;
                    SwingSample("depart");
                }
            }
            if(phase==3){
                int t=rigTick-rigClock;
                if(Continuous && !h.CableBusy){
                    Check(lag>.12f && h.Mode==FlightMode.Transit && h.InMotion,"moving pickup reels in with measurable lag and follows the route");
                    phase=9;continue;
                }
                if(!h.CableBusy || !OnWire)throw new Exception("line ended before release");
                float x=Axial?SwayPosition.z:SlingForward?-SwayPosition.x:SwayPosition.x;
                if(t<=84)lag=Mathf.Max(lag,x);
                if(Continuous)continue;
                if(t==18 && LateHold){
                    Check(h.InMotion && !h.WinchHeld && LineExtension<.60f,"request a hold after moving off");
                    ToggleRig();
                }
                if(t==30){
                    holdLength=LineExtension;
                    Check(holdLength>(LateHold?.29f:.51f) && holdLength<=.60f && h.WinchHeld,"hold clear of ground at a fixed extension");
                    SwingSample("accelerate");
                }
                if(t>30 && Mathf.Abs(LineExtension-holdLength)>.00001f)throw new Exception("winch crept during hold");
                if(t==62 && RigSave && !reloaded){
                    File.WriteAllText(RigRecord,SlingState());Reload();return;
                }
                if(t==50 && SwingControls)ShowActions(h);
                if(t==72)SwingSample("lag");
                if(t==84){
                    Check(h.InMotion && lag>(Crate?.25f:.60f),"load trails acceleration on the commanded map axis");
                    brakingAt=h.GroundCenter;
                    if(AutoBrake)Check(h.Mode==FlightMode.Transit && h.InMotion,"in motion approaching assigned hover");
                    else{
                        SwitchEngine(h);Find.Selector.ClearSelection();
                        Check(h.Mode==FlightMode.Hover && h.InMotion,"hover starts braking without an instant stop");
                    }
                    SwingSample("brake");
                }
                if(t>84 && !sawBrake && !h.InMotion){
                    travelAfterBraking=(h.GroundCenter-brakingAt).MagnitudeHorizontal();
                    Check(travelAfterBraking>.15f,"stopping distance recorded");
                    sawBrake=true;
                }
                if(t>84)overshoot=Mathf.Max(overshoot,-x);
                if(t==174){
                    SwingSample("overshoot");
                    if(AutoBrake)Check(h.Mode==FlightMode.Hover && h.Position==SlingFirst &&
                        (h.GroundCenter-SlingFirst.ToVector3Shifted().Yto0()).MagnitudeHorizontal()<.0001f,
                        "braking ended exactly over the assigned cell");
                }
                if(t>=325)settle=Mathf.Max(settle,SwayPosition.magnitude);
                if(t==366){
                    Write($"INERTIA  lag={lag:F4} overshoot={overshoot:F4} settling={settle:F4} stopping={travelAfterBraking:F4} step={peakStep:F4}");
                    Check(sawBrake && overshoot>(Crate?.10f:.45f),"load swings ahead after braking");
                    Check(settle<Mathf.Max(.22f,lag*.53f),"swing dies away in hover");
                    SwingSample("settled");
                    phase=4;rigClock=rigTick;
                    if(CircleTest)Check(h.Orbit(h.Position+IntVec3.North*6,6,false),"orbit with the line out");
                    else{
                        if(Obstacle){
                            var barrier=h.Position+IntVec3.East*5;
                            foreach(var c in CellRect.CenteredOn(barrier,1,13))map.roofGrid.SetRoof(c,RoofDefOf.RoofConstructed);
                        }
                        Check(h.FlyTo(Obstacle?Relative(10,0):SlingEnd),"carry the suspended load");
                        Find.Selector.ClearSelection();
                    }
                }
            }
            if(phase==4){
                int t=rigTick-rigClock;
                if(Obstacle){
                    if(h.CableBusy && LineExtension>.10f){
                        var centre=Traverse.Create(h).Property("MovingFoot").GetValue<Vector3>()+SwayPosition;
                        if(centre.ToIntVec3().Roofed(map))throw new Exception("slung load entered a roof");
                    }
                    if(h.CableBusy && SlingValue<bool>("clearanceStop")){
                        sawRecovery=true;
                        if(h.WinchHeld)throw new Exception("winch stayed out near roof");
                    }
                    if(!h.CableBusy){
                        Check(sawRecovery && h.Mode==FlightMode.Transit,"brake, reel in and continue before crossing a roof");
                        phase=9;
                    }
                    continue;
                }
                if(CircleTest && t<220){
                    radialPeak=Mathf.Max(radialPeak,Mathf.Abs(SwayPosition.z));continue;
                }
                if(CircleTest && t==220){
                    Check(radialPeak>.10f && h.Mode==FlightMode.Orbit && h.WinchHeld,"two-axis load movement during a turn");
                    Check(h.FlyTo(SlingEnd),"redirect orbit while still suspended");
                }
                if(t==(CircleTest?270:52)){
                    Check(OnWire && h.InMotion && h.WinchHeld,"release line during second acceleration");
                    ToggleRig();SwingSample("resume");phase=5;
                }
            }
            if(phase==5){
                if(h.CableBusy && LineExtension>.05f && LineExtension<.4f && h.InMotion)sawReel=true;
                if(!h.CableBusy){
                    if(filmTail++==0){
                        Check(sawReel,"winch runs while the aircraft keeps moving");
                        Write("END REEL  "+frameCount);
                    }
                    if(h.HoverReady && filmTail>30){
                        Check(h.Position==SlingEnd,"new flight order replaces original return");
                        Write("END FLIGHT  "+frameCount);
                        if(BreakOff){
                            var site=Relative(0,0);
                            Check(Crate?h.LowerPod(site,Rot4.North):h.Lower(patient,site),"start delivery before diversion");
                            phase=6;
                        }else phase=7;
                    }
                }
            }
            if(phase==6 && LineExtension>.86f){
                Check(h.FlyTo(DivertEnd) && SlingValue<bool>("reverse"),"diverting during delivery reels back up");
                phase=10;
            }
            if(phase==10 && !h.CableBusy && h.HoverReady){
                Check(h.Position==DivertEnd && (Crate?h.Pod==box && !box.Spawned:!patient.Spawned && h.AllPawnsAboard.Contains(patient)),
                    "rescued the original load through the diversion");
                phase=7;
            }
            if(phase==7){
                if(Crate && !h.CanRelease(SlingDelivery,Rot4.West)){
                    foreach(var cell in GenAdj.OccupiedRect(SlingDelivery,Rot4.West,box.def.size))
                        Write($"FLOOR  {cell} {cell.Walkable(map)} {cell.GetTerrain(map)} roof={cell.Roofed(map)} "+string.Join(",",cell.GetThingList(map)));
                }
                Check(Crate?h.LowerPod(SlingDelivery,Rot4.West):h.Lower(patient,SlingDelivery),"lower at a new site");
                phase=8;
            }
            // A healthy colonist can start walking again while the empty
            // hook is still winding in. Test the actual handoff tick.
            if(phase==8 && h.CableBusy && !OnWire && !sawRelease){
                Thing who=Crate?box:patient;
                Write($"DELIVERED  {who.ThingID} cell={who.Position} requested={SlingDelivery}");
                Check(who.Spawned && who.Position==SlingDelivery && SlingDelivery.GetThingList(map).Count(thing=>thing==who)==1 &&
                    (Crate?h.Pod==null && box.Hold.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==1320:
                      !h.AllPawnsAboard.Contains(patient) && patient.Downed==Litter),"single safe delivery after manoeuvring");
                sawRelease=true;
            }
            if(phase==8 && h.HoverReady){
                Thing who=Crate?box:patient;
                Write($"AFTER DELIVERY  {who.ThingID} cell={who.Position} requested={SlingDelivery}");
                Check(sawRelease && who.Spawned && who.Position.GetThingList(map).Count(thing=>thing==who)==1,
                      "one map registration after retrieval of empty line");
                phase=11;break;
            }
            if(phase==9 && h.HoverReady){
                Check(h.Position==(Obstacle?Relative(10,0):SlingFirst),"finish the original route with load aboard");
                phase=11;break;
            }
        }
        if(RecordRaid && show)ScreenCapture.CaptureScreenshot(Still(frameCount++));
    }
    IntVec3 ReallyClear=>Relative(13,2);
}
