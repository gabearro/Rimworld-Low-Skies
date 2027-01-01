using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using RimWorld;
using Verse;
using Vehicles;

namespace LowSkies;

internal static class SkyUI
{
    private static readonly Dictionary<string,Texture2D> Icons=new();
    public static Texture2D Icon(string key)
    {
        if(!Icons.TryGetValue(key,out var texture))Icons.Add(key,texture=ContentFinder<Texture2D>.Get("LowSkies/UI/"+key));
        return texture;
    }
    public static Command_Action Button(string icon,string title,string hint,Action action,string disabled=null)
    {
        var cmd=new Command_Action{defaultLabel=title,defaultDesc=hint,icon=Icon(icon),action=action};
        if(!disabled.NullOrEmpty())cmd.Disable(disabled);
        return cmd;
    }
    public static void Menu(List<FloatMenuOption> entries)=>Find.WindowStack.Add(new FloatMenu(entries));
    public static void Edge(IntVec3 cell,Rot4 facing,IntVec2 size,bool valid)
    {
        var area=GenAdj.OccupiedRect(cell,facing,size);
        if(area.InBounds(Find.CurrentMap))GenDraw.DrawFieldEdges(area.Cells.ToList(),valid?Color.green:Color.red);
    }
    public static readonly Color Amber=new(.95f,.84f,.60f);
    public static readonly Color Sea=new(.40f,.80f,.94f);
    public static readonly Color Muted=new(.73f,.78f,.81f);
}

public sealed partial class Helicopter
{
    private static TargetingParameters OnMap(bool pawns=false,bool buildings=false,bool cells=true) =>
        new TargetingParameters{canTargetPawns=pawns,canTargetBuildings=buildings,canTargetLocations=cells,
            canTargetAnimals=pawns,mapObjectTargetsMustBeAutoAttackable=false};
    private void Pick(TargetingParameters parameters,string icon,Func<LocalTargetInfo,bool> act,
        string why,Action<LocalTargetInfo> overlay=null,Func<LocalTargetInfo,string> problem=null)
    {
        // RimWorld keeps this mode open after a failed validation. All order
        // handlers validate again against the current map and flight state.
        Find.Targeter.BeginTargeting(parameters,_=>{},t=>{
            if(!Spawned || Map!=Find.CurrentMap)return;
            if(t.IsValid && t.Cell.InBounds(Map))GenDraw.DrawTargetHighlight(t);
            overlay?.Invoke(t);
        },t=>{
            if(Spawned && Map==Find.CurrentMap && t.IsValid && t.Cell.InBounds(Map)){
                if(act(t))return true;
                Reject(problem?.Invoke(t)??why);return false;
            }
            Reject(why);return false;
        },this,mouseAttachment:SkyUI.Icon(icon));
    }
    private void SelectOrbit()
    {
        var choices=new List<FloatMenuOption>();
        foreach(int distance in new[]{10,16,24})
            foreach(bool clockwiseTurn in new[]{true,false}){
                string turn=clockwiseTurn?"clockwise":"counterclockwise";
                choices.Add(new FloatMenuOption(distance+" cells · "+turn,()=>
                    Pick(OnMap(),"Orbit",t=>Orbit(t.Cell,distance,clockwiseTurn),
                    "Choose a center farther from the map edge.",t=>{
                        if(t.IsValid && Inside(t.Cell))GenDraw.DrawRadiusRing(t.Cell,distance,SkyUI.Amber);
                    })));
            }
        SkyUI.Menu(choices);
    }
    private void ChoosePad(bool pod)
    {
        if(pod && Pod==null)return;
        var size=pod?Pod.def.size:def.size;
        var choices=new List<FloatMenuOption>();
        foreach(var f in new[]{Rot4.North,Rot4.East,Rot4.South,Rot4.West}){
            if(pod && (f==Rot4.South || f==Rot4.West))continue;
            string label=pod?(f.IsHorizontal?$"{size.z} wide × {size.x} long":$"{size.x} wide × {size.z} long"):"Face "+f.ToStringHuman();
            choices.Add(new FloatMenuOption(label,()=>Pick(OnMap(),pod?"Release":"Land",
                t=>pod?LowerPod(t.Cell,f):LandAt(t.Cell,f),
                pod?$"Choose clear, unroofed ground within {SlingReach} cells of the helicopter.":"Choose a clear, unroofed landing site.",
                t=>{
                    if(pod)GenDraw.DrawRadiusRing(Position,SlingReach,SkyUI.Sea);
                    if(!t.IsValid || !t.Cell.InBounds(Map) || (pod && Pod==null))return;
                    if(!pod){SkyUI.Edge(t.Cell,f,def.size,CanSetDown(t.Cell,f));return;}
                    bool valid=CheckPad(t.Cell,f,false,out var blocked)==null;
                    SkyUI.Edge(t.Cell,f,Pod.def.size,valid);
                    if(blocked.IsValid)GenDraw.DrawFieldEdges(new List<IntVec3>{blocked},SkyUI.Amber);
                },pod?t=>DeliveryProblem(t.Cell,f,false):null)));
        }
        SkyUI.Menu(choices);
    }
    private void SelectRider()
    {
        var riders=AllPawnsAboard.Where(p=>!p.Dead && !GetHandler("pilot").thingOwner.Contains(p)).ToList();
        if(riders.Count==0){Reject("No living passengers aboard.");return;}
        SkyUI.Menu(riders.Select(who=>new FloatMenuOption(who.LabelShortCap+(who.Downed?" · downed":""),()=>
            Pick(OnMap(),"Lower",t=>Lower(who,t.Cell),
                "Choose a safe, empty cell on dry ground within hoist range.",t=>{
                    GenDraw.DrawRadiusRing(Position,RescueRadius,SkyUI.Sea);
                    if(t.IsValid)SkyUI.Edge(t.Cell,Rot4.North,new IntVec2(1,1),CanLower(who,t.Cell));
                }))).ToList());
    }
    private string GroupProblem(FireGroup group)
    {
        if(Ballistics.Unavailable)return "CE was detected but the adapter is unavailable.";
        if(!CombatReady)return "Wait for local flight and a clear cable.";
        bool manned=false;
        string blocked=null;
        for(int i=0;i<StationCount;i++){
            if(GroupAt(i)!=group || !CanShoot(i))continue;
            manned=true;
            var feed=Ballistics.Current.Inspect(Context(i));
            if(feed.CanFire || feed.CanLoad)return null;
            blocked??=feed.BlockReason;
        }
        if(blocked!=null)return blocked;
        if(manned)return "Out of ammunition. Check the crew panel.";
        return group==FireGroup.Doors?"Board a capable door shooter with a direct-fire gun.":"Board a capable mount gunner.";
    }
    private void PickTarget(FireGroup group,string icon)
    {
        Pick(OnMap(true,true),icon,t=>OrderFire(group,t),
            "Check range, ammunition, roof, line of sight and nearby friendlies.",t=>{
                float range=0,min=999;
                for(int i=0;i<StationCount;i++){
                    if(GroupAt(i)!=group || !CanShoot(i))continue;
                    var gun=Context(i).Gun;
                    range=Mathf.Max(range,gun.Range);min=Mathf.Min(min,gun.Minimum);
                }
                if(range>0 && range<GenRadial.MaxRadialPatternRadius)GenDraw.DrawRadiusRing(Position,range,SkyUI.Amber);
                if(min>=4 && min<GenRadial.MaxRadialPatternRadius)GenDraw.DrawRadiusRing(Position,min,Color.red);
                if(t.IsValid && group==FireGroup.Rockets)GenDraw.DrawRadiusRing(t.Cell,6f,Color.red);
            });
    }
    private IEnumerable<Gizmo> CombatCommands()
    {
        foreach(var group in new[]{FireGroup.Mounts,FireGroup.Doors,FireGroup.Rockets}){
            if(!HasGun(group))continue;
            bool doors=group==FireGroup.Doors, rockets=group==FireGroup.Rockets;
            string icon=doors?"Doors":rockets?"Rocket":"Mount";
            string label=doors?"Door fire":rockets?"Fire rocket":"Mount fire";
            string desc=rockets?"Turn the aircraft to line up each pod, then fire one rocket per pod. The pilot keeps your flight path. The short yellow line shows the tube direction. It turns red when lined up. Manual only. Keep the blast area clear.":
                (doors?"Open the doors and use the riders’ own guns. Riders can be hit by ground fire.":"Use the gunner’s fitted weapons.")+
                " Track a hostile target or fire one burst at a cell. Orders take priority over automatic fire.";
            yield return SkyUI.Button(icon,label,desc,()=>PickTarget(group,icon),GroupProblem(group));
            if(rockets)continue;
            yield return new Command_Toggle {
                icon=SkyUI.Icon(doors?"AutoDoors":"AutoMount"),
                defaultLabel=doors?"Auto doors":"Auto mounts",
                defaultDesc=(doors?"Opens the side doors and exposes the shooters to ground fire. ":"")+"Engage visible hostiles automatically when there is no manual order. Explosives, overhead fire and special effects require a direct order. Cease fire clears all orders.",
                isActive=()=>Automatic(group),
                toggleAction=()=>SetAutomatic(group,!Automatic(group))
            };
        }
        if(stations!=null && (mountAuto || doorAuto || stations.Any(s=>s.target.IsValid || s.reloading)))
            yield return SkyUI.Button("Cease","Cease fire","Cancel all target orders, reloads and automatic fire.",HoldFire);
    }
    public override IEnumerable<Gizmo> GetGizmos()
    {
        // Loading a save disposes the map before the last UI repaint. An
        // aircraft can still be selected and Spawned in that frame. VF's
        // disembark command would check the old map's released path grid.
        if(Map is {Disposed:true})yield break;
        if(!Spawned || Faction!=Faction.OfPlayer){
            foreach(var g in base.GetGizmos())yield return g;
            yield break;
        }
        if(!Airborne){
            yield return SkyUI.Button("Takeoff","Lift off","Start a flight on this map. Use the standard Vehicle Framework launcher to travel to another tile.",()=>Lift(),LiftProblem());
            yield return SkyUI.Button("Fit","Fit weapons","Install aircraft weapons through Customize, fit colony guns from cargo or choose ammunition.",()=>Find.WindowStack.Add(new FlightPanel(this)));
            foreach(var g in base.GetGizmos())yield return g;
            yield break;
        }
        string busy=CanSteer?null:forced?$"Emergency descent ({EmergencyText}).":CheckingFlight?"Checking flight controls.":CableBusy?"Wait for the winch to line up or finish.":"Wait for takeoff or landing to finish.";
        string stow=CableBusy?"Stow the winch first.":busy;
        if(CanHoldWinch)yield return new Command_Toggle {
            icon=SkyUI.Icon("Winch"),
            defaultLabel="Hold winch",
            defaultDesc="Keep the load suspended once clear of the ground. Fly to or orbit with it hanging, or hover to let the swing settle. Switch off to reel it in. The crew recovers the line automatically near obstacles.",
            isActive=()=>WinchHeld,
            toggleAction=()=>SetWinchHeld(!WinchHeld)
        };
        if(SquadActive)yield return SkyUI.Button("Abort","Stop squad","Cancel the remaining lifts. Reel back a passenger still above the ground, or finish a pickup already attached to the cable.",StopSquad);
        else if(CableBusy)yield return SkyUI.Button("Abort","Stop lift","Reel the line back in. Before pickup the load stays on the ground. During delivery it comes back aboard.",AbortHoist,
            CanRewind?null:trip?.reverse==true?"Reeling in.":"The handoff is complete.");
        string sling=trip==null?"":trip.picking?" Wait for lift clearance, then fly with the load. Enable Hold winch to keep it suspended.":
            " Moving before touchdown cancels the delivery and brings the load back up.";
        yield return SkyUI.Button("Move","Fly to","Move to a cell and hover. Fly over obstacles while keeping the hull inside the map."+sling,
            ()=>Pick(OnMap(),"Move",t=>FlyTo(t.Cell),"Choose a point farther from the edge."),busy);
        yield return SkyUI.Button("Hover","Hover",CableBusy?"Cancel a queued move or brake gently with a load on the line.":"Hold here. A stationary hover enables hoist and freight operations.",()=>Hold(),busy);
        yield return SkyUI.Button("Orbit","Orbit","Choose a radius and direction, then select the center. The radius shortens near map edges."+sling,SelectOrbit,busy);
        yield return SkyUI.Button("Land","Land","Choose a facing, then click a clear site. The entire footprint must stay clear until touchdown."+
            (Spec.amphibious?" The floats permit shallow-water landings.":""),()=>ChoosePad(false),stow);
        yield return SkyUI.Button("Depart","Leave map","Choose a world destination without landing. Everyone aboard travels with the aircraft. Pawns outside stay behind.",ChooseWorldRoute,busy??ExitProblem());
        yield return SkyUI.Button("Panel","Crew panel","Inspect the crew, magazine levels, cargo and fitted ammunition.",()=>Find.WindowStack.Add(new FlightPanel(this)));
        if(wantDoors)
            yield return SkyUI.Button("Seal","Close doors","Stop the door shooters and pull them behind the hull. The mounted guns keep their orders.",CloseDoors);
        else
            yield return SkyUI.Button("Open","Open doors","Expose the door seats without giving a fire order. Ground fire can hit riders in an open doorway. Door fire and Auto doors also open the doors.",()=>OpenDoors(),stow);
        string needHover=HoverReady?null:"Hover and wait for the cable to clear.";
        if(RescueRadius>0){
            string reach=$" Reach {RescueRadius} cells. The line must be free of roofs and walls.";
            yield return SkyUI.Button("Insert","Insert squad","Select troops and a drop zone. Lower them one by one onto separate cells, drafted and ready. The pilot stays aboard."+reach,
                ()=>Find.WindowStack.Add(new SquadWindow(this,false)),needHover);
            yield return SkyUI.Button("Extract","Extract squad","Pick a group within reach. They keep fighting until their turn on the winch. Leave them at their pickup cells."+reach,
                ()=>Find.WindowStack.Add(new SquadWindow(this,true)),needHover);
            yield return SkyUI.Button("Hoist","Hoist pawn","Extract one colonist by harness or lift a downed pawn on a litter. The pilot returns here."+reach,
                ()=>Pick(OnMap(true,false,false),"Hoist",t=>Hoist(t.Thing as Pawn),
                "Choose an unroofed colonist within reach and leave a suitable seat free.",_=>GenDraw.DrawRadiusRing(Position,RescueRadius,SkyUI.Sea)),needHover);
            yield return SkyUI.Button("Lower","Lower pawn","Deploy a passenger at a safe cell. Armed troops arrive drafted. The pilot returns here."+reach,SelectRider,needHover);
        }
        if(Spec.freightHook){
            if(Pod==null)
                yield return SkyUI.Button("Hook","Hook pod",$"Line up over a pod within {SlingReach} cells. Winch it up on four cables and return to this hover. The freight pod has its own storage. Attaching it leaves onboard cargo space unchanged.",
                    ()=>Pick(OnMap(false,true,false),"Hook",t=>LiftPod(t.Thing as FreightPod),
                    "Choose a freight pod with a clear cable path.",_=>GenDraw.DrawRadiusRing(Position,SlingReach,SkyUI.Sea),
                    t=>HookProblem(t.Thing as FreightPod)),needHover);
            else yield return SkyUI.Button("Release","Lower pod",$"Choose the facing and a clear patch of ground within {SlingReach} cells. The pilot turns to match and returns here after delivery. Contents stay inside.",()=>ChoosePad(true),needHover);
        }
        if(!forced && !CheckingFlight && !CableBusy)foreach(var command in CombatCommands())yield return command;
    }
    public override void DrawExtraSelectionOverlays()
    {
        if(!Airborne){base.DrawExtraSelectionOverlays();return;}
        if(mode==FlightMode.Crashing){
            DrawDescentPath();
            return;
        }
        if(MovingLoad){
            // The route line shows the destination. A separate arrow near
            // the shadow follows the actual velocity, including braking.
            var travel=new Vector3(vx,0f,vz).normalized;
            GenDraw.DrawArrowRotated(GroundCenter+travel*1.52f-Vector3.forward*.55f,TravelAngle,false);
        }
        if(trip is {order:FlightMode.Transit or FlightMode.Orbit} && trip.goal.IsValid){
            GenDraw.DrawLineBetween(DrawPos,trip.goal.ToVector3Shifted());
            if(trip.order==FlightMode.Orbit)GenDraw.DrawRadiusRing(trip.goal,trip.circle,SkyUI.Amber);
        }
        if(mode is FlightMode.Transit or FlightMode.Approach or FlightMode.Landing or FlightMode.Orbit && destination.IsValid){
            GenDraw.DrawLineBetween(DrawPos,destination.ToVector3Shifted());
            if(mode==FlightMode.Orbit)GenDraw.DrawRadiusRing(destination,radius,SkyUI.Amber);
            if(mode is FlightMode.Approach or FlightMode.Landing)SkyUI.Edge(destination,padFacing,def.size,CanSetDown(destination,padFacing));
        }
        if(stations==null)return;
        for(int i=0;i<stations.Count;i++){
            var s=stations[i];
            if(!s.target.IsValid || !s.target.Cell.InBounds(Map))continue;
            if(IsDoor(i) && i-MountCount>=(GetHandler("doors")?.thingOwner.Count??0))continue;
            var pose=FlightGun(i,false);
            // Until the pilot lines up, show the actual pointing direction.
            // A straight line to a target behind the aircraft would look
            // like a possible backwards shot from a fixed launcher.
            if(s.gun?.Rocket==true && !RailAligned(pose,s.target))
                GenDraw.DrawLineBetween(pose.Tip,pose.Tip+pose.Bearing*2.35f,SimpleColor.Yellow,.085f);
            else GenDraw.DrawLineBetween(pose.Tip,SightPoint(s.target),SimpleColor.Red,.07f);
            GenDraw.DrawTargetHighlight(s.target);
        }
    }
}

public sealed partial class Helicopter
{
    public override bool DeconstructibleBy(Faction faction)=>!Airborne && base.DeconstructibleBy(faction);
    public override string GetInspectString()
    {
        if(Map is {Disposed:true})return string.Empty;
        if(!Airborne || !Spawned){
            string info=base.GetInspectString();
            if(Spawned && Pod is {} attached)info=info.TrimEnd()+"\n"+attached.CargoSummary;
            return emergency==FlightFault.None?info:$"Emergency landing ({EmergencyText}){ImpactSummary}\n"+info;
        }
        float left=CompFueledTravel.Fuel;
        string status=mode==FlightMode.Crashing?$"Emergency · {CrashStatus} ({EmergencyText})":forced?$"Emergency descent ({EmergencyText})":CheckingFlight?"Checking flight controls":LinePaused?LiftStatus:CableBusy?$"{LiftStatus} · {Progress:P0}":
            mode==FlightMode.Orbit?$"Orbit · {radius:0.#} cells":mode.ToString();
        if(SquadActive && !forced && !CheckingFlight)status=SquadStatus+status;
        if(finishingOnBackup && CableBusy)status+=" · Checking individual controls";
        string load=Pod!=null?$" · Pod {Pod.Hold.MassUsage:0.#}/{Pod.Hold.MassCapacity:0.#} kg":"";
        string weapons=mountAuto && doorAuto?"Mounts and doors on automatic":mountAuto?"Mounts on automatic":doorAuto?"Door shooters on automatic":
            stations?.Any(s=>s.target.IsValid)==true?"Engaging designated target":"Holding fire";
        return $"{status}  ·  {left:0.#} chemfuel\n{AllPawnsAboard.Count} aboard{load}  ·  {CabinState}\n{weapons}";
    }
}
