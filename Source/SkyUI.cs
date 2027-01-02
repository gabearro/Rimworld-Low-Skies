using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using RimWorld;
using Verse;
using Vehicles;
using Vehicles.Rendering;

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
        =>Edge(GenAdj.OccupiedRect(cell,facing,size),valid);
    public static void Edge(CellRect area,bool valid)
    {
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
    private void ChoosePodSite()
    {
        if(Pod==null)return;
        var size=Pod.def.size;
        var choices=new List<FloatMenuOption>();
        foreach(var f in new[]{Rot4.North,Rot4.East}){
            string label=f.IsHorizontal?$"{size.z} wide × {size.x} long":$"{size.x} wide × {size.z} long";
            choices.Add(new FloatMenuOption(label,()=>Pick(OnMap(),"Release",t=>LowerPod(t.Cell,f),
                $"Choose clear, unroofed ground within {SlingReach} cells of the helicopter.",
                t=>{
                    GenDraw.DrawRadiusRing(Position,SlingReach,SkyUI.Sea);
                    if(!t.IsValid || !t.Cell.InBounds(Map) || Pod==null)return;
                    bool valid=CheckPad(t.Cell,f,false,out var blocked)==null;
                    SkyUI.Edge(t.Cell,f,Pod.def.size,valid);
                    if(blocked.IsValid)GenDraw.DrawFieldEdges(new List<IntVec3>{blocked},SkyUI.Amber);
                },t=>DeliveryProblem(t.Cell,f,false))));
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
    private string GroupProblem(FireGroup group,int slot=-1)
    {
        if(Ballistics.Unavailable)return "CE was detected but the adapter is unavailable.";
        if(!CombatReady)return "Wait for local flight and a clear cable.";
        bool manned=false;
        string blocked=null;
        for(int i=0;i<StationCount;i++){
            if((slot>=0 && slot!=i) || GroupAt(i)!=group || !CanShoot(i))continue;
            manned=true;
            var feed=Ballistics.Current.Inspect(Context(i));
            if(feed.CanFire || feed.CanLoad)return null;
            blocked??=feed.BlockReason;
        }
        if(blocked!=null)return blocked;
        if(manned)return group==FireGroup.Doors?"Out of ammunition. Check the door gunners’ gear.":
            "Out of ammunition. Open Cargo and choose Ammo targets.";
        return group==FireGroup.Doors?"Board a passenger with a direct-fire weapon.":"Board a capable mount gunner.";
    }
    private void PickTarget(FireGroup group,string icon,int slot=-1)
    {
        Pick(OnMap(true,true),icon,t=>OrderFire(group,t,slot),
            "Check range, ammunition, roof, line of sight and nearby friendlies.",t=>{
                float range=0,min=999;
                for(int i=0;i<StationCount;i++){
                    if((slot>=0 && slot!=i) || GroupAt(i)!=group || !CanShoot(i))continue;
                    var gun=Context(i).Gun;
                    range=Mathf.Max(range,gun.Range);min=Mathf.Min(min,gun.Minimum);
                }
                if(range>0 && range<GenRadial.MaxRadialPatternRadius)GenDraw.DrawRadiusRing(Position,range,SkyUI.Amber);
                if(min>=4 && min<GenRadial.MaxRadialPatternRadius)GenDraw.DrawRadiusRing(Position,min,Color.red);
                if(t.IsValid && group==FireGroup.Rockets)GenDraw.DrawRadiusRing(t.Cell,6f,Color.red);
            },t=>ShotProblem(group,t,slot));
    }
    private string ShotProblem(FireGroup group,LocalTargetInfo target,int slot=-1)
    {
        if(!TargetAllowed(target,true))return "Choose a visible hostile or a clear cell away from friendlies.";
        if(target.Cell.Roofed(Map))return "A roof covers the target. Choose a target in the open.";
        bool inRange=false;
        int distance=Position.DistanceToSquared(target.Cell);
        for(int i=0;i<StationCount;i++){
            if((slot>=0 && slot!=i) || GroupAt(i)!=group || !CanShoot(i))continue;
            var gun=Context(i).Gun;
            if(distance<gun.Minimum*gun.Minimum || distance>gun.Range*gun.Range)continue;
            inRange=true;
            if(InSight(gun,target,i))return null;
        }
        return inRange?"A wall or roof blocks the shot. Try another angle.":"The target is outside weapon range.";
    }
    private IEnumerable<Gizmo> CombatCommands()
    {
        foreach(var gizmo in MountCommands())yield return gizmo;
        if(HasGun(FireGroup.Doors)){
            yield return SkyUI.Button("Doors","Door fire",
                "Open the doors and fire at a target. Ground fire can hit exposed door gunners.",
                ()=>PickTarget(FireGroup.Doors,"Doors"),GroupProblem(FireGroup.Doors));
            yield return new Command_Toggle {
                icon=SkyUI.Icon("AutoDoors"),
                defaultLabel="Auto doors",
                defaultDesc="Armed passengers act as door gunners and fire at visible hostiles. Ground fire can hit them.",
                isActive=()=>doorAuto,
                toggleAction=()=>SetAutomatic(FireGroup.Doors,!doorAuto)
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
        var engine=ignition.GetGizmos().OfType<Command_Toggle>()
            .FirstOrDefault(cmd=>cmd.hotKey==KeyBindingDefOf.Command_ColonistDraft);
        if(!Airborne){
            // VF hides the switch on immobile vehicles. When it does offer
            // the switch, keep its existing position in the command group.
            if(engine!=null && (MovementPermissions & VehiclePermissions.Mobile)==0)yield return FlightSwitch(engine);
            foreach(var g in base.GetGizmos())yield return engine!=null && g==engine?FlightSwitch(engine):CargoCommand(g);
            foreach(var gizmo in MountCommands())yield return gizmo;
            yield return SkyUI.Button("Fit","Fit weapons","Fit reusable guns from cargo or change aircraft weapons.",()=>Find.WindowStack.Add(new FlightPanel(this)));
            yield break;
        }
        if(engine!=null)yield return FlightSwitch(engine);
        // Reuse VF's cached tank slider, including its order, hotkey, target
        // and auto-refuel state. VF shows it for a single selection only.
        foreach(var gizmo in CompFueledTravel.CompGetGizmosExtra())
            if(gizmo is Gizmo_RefuelableFuelTravel)yield return gizmo;
        string busy=SteeringProblem;
        string stow=CableBusy?"Stow the winch first.":busy;
        if(CanHoldWinch)yield return new Command_Toggle {
            icon=SkyUI.Icon("Winch"),
            defaultLabel="Hold winch",
            defaultDesc="Keep the load suspended during flight. The crew reels it in near obstacles.",
            isActive=()=>WinchHeld,
            toggleAction=()=>SetWinchHeld(!WinchHeld)
        };
        if(SquadActive)yield return SkyUI.Button("Abort","Stop squad","Cancel the remaining lifts and bring anyone on the cable aboard.",StopSquad);
        else if(CableBusy)yield return SkyUI.Button("Abort","Stop lift","Reel in the cable and any attached load.",AbortHoist,
            CanRewind?null:trip?.reverse==true?"Reeling in.":"The handoff is complete.");
        string sling=trip==null?"":trip.picking?" Wait for lift clearance, then fly with the load. Enable Hold winch to keep it suspended.":
            " Moving before touchdown cancels the delivery and brings the load back up.";
        yield return SkyUI.Button("Orbit","Orbit","Circle a point on the map. Drag outward to set the radius."+sling,SelectOrbit,busy);
        foreach(var gizmo in CompVehicleLauncher.CompGetGizmosExtra()){
            if(gizmo is Command_ActionHighlighter launch &&
               (launch.icon==Vehicles.TexData.LaunchCommandTex || launch.defaultLabel=="CommandLaunchGroup".Translate()))
                PrepareAirLaunch(launch);
            yield return gizmo;
        }
        if(wantDoors)
            yield return SkyUI.Button("Seal","Close doors","Pull door gunners inside. Mounted guns keep their orders.",CloseDoors);
        else
            yield return SkyUI.Button("Open","Open doors",$"Armed passengers take up to {DoorSeats} firing {(DoorSeats==1?"position":"positions")}. They wait for orders. Ground fire can hit them.",()=>OpenDoors(),stow);
        string needHover=HoverReady?null:"Hover and wait for the cable to clear.";
        if(RescueRadius>0){
            string reach=$" Range {RescueRadius} cells with a clear cable path.";
            yield return SkyUI.Button("Insert","Insert squad","Troops slide down one rope in quick succession and land drafted on separate cells."+reach,
                ()=>Find.WindowStack.Add(new SquadWindow(this,false)),needHover);
            yield return SkyUI.Button("Extract","Extract squad","Winch a squad aboard one at a time. Each pawn must stay at the pickup point."+reach,
                ()=>Find.WindowStack.Add(new SquadWindow(this,true)),needHover);
            yield return SkyUI.Button("Hoist","Hoist pawn","Lift one pawn aboard by harness or stretcher."+reach,
                ()=>Pick(OnMap(true,false,false),"Hoist",t=>Hoist(t.Thing as Pawn),
                "Choose an unroofed colonist within reach and leave a suitable seat free.",_=>GenDraw.DrawRadiusRing(Position,RescueRadius,SkyUI.Sea)),needHover);
            yield return SkyUI.Button("Lower","Lower pawn","Lower one passenger to the ground. Armed troops arrive drafted."+reach,SelectRider,needHover);
        }
        if(Spec.freightHook){
            if(Pod==null)
                yield return SkyUI.Button("Hook","Hook pod",$"Lift a freight pod within {SlingReach} cells. Its contents stay separate from onboard cargo.",
                    ()=>Pick(OnMap(false,true,false),"Hook",t=>LiftPod(t.Thing as FreightPod),
                    "Choose a freight pod with a clear cable path.",_=>GenDraw.DrawRadiusRing(Position,SlingReach,SkyUI.Sea),
                    t=>HookProblem(t.Thing as FreightPod)),needHover);
            else yield return SkyUI.Button("Release","Lower pod",$"Set the loaded pod down on clear ground within {SlingReach} cells.",ChoosePodSite,needHover);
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
        DrawRoute();
        if(moveAfterClimb)GenDraw.DrawLineBetween(DrawPos,destination.ToVector3Shifted());
        if(MovingLoad){
            // The route line shows the destination. A separate arrow near
            // the shadow follows the actual velocity, including braking.
            var travel=new Vector3(vx,0f,vz).normalized;
            GenDraw.DrawArrowRotated(GroundCenter+travel*1.52f-Vector3.forward*.55f,TravelAngle,false);
        }
        if(!OrbitTargeter.Editing(this) && trip is {order:FlightMode.Transit or FlightMode.Orbit} && trip.goal.IsValid){
            if(trip.order==FlightMode.Orbit)OrbitTargeter.DrawRing(trip.goal,trip.circle,trip.clockwise,false);
            else GenDraw.DrawLineBetween(DrawPos,trip.goal.ToVector3Shifted());
        }
        if(mode is FlightMode.Transit or FlightMode.Approach or FlightMode.Landing or FlightMode.Orbit && destination.IsValid){
            if(mode!=FlightMode.Orbit)GenDraw.DrawLineBetween(DrawPos,destination.ToVector3Shifted());
            else if(!OrbitTargeter.Editing(this) && trip is not {order:FlightMode.Orbit})
                OrbitTargeter.DrawRing(destination,radius,clockwise,false);
            if(mode is FlightMode.Approach or FlightMode.Landing)SkyUI.Edge(this.VehicleRect(destination,padFacing),CanSetDown(destination,padFacing));
        }
        if(stations==null)return;
        for(int i=0;i<stations.Count;i++){
            var s=stations[i];
            if(!s.target.IsValid || !s.target.Cell.InBounds(Map))continue;
            if(IsDoor(i) && DoorGunner(i-MountCount)==null)continue;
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
        // VF already shows fuel, seats, doors and each gun's current order.
        // Leave the inspector for flight state and time-sensitive information.
        if(mode==FlightMode.Crashing)return $"Emergency · {CrashStatus} ({EmergencyText})";
        if(forced)return $"Emergency descent ({EmergencyText})";
        if(CheckingFlight)return "Checking flight controls";
        string status=LinePaused || trip is {fastRope:true}?LiftStatus:CableBusy?$"{LiftStatus} · {Progress:P0}":mode switch {
            FlightMode.Lifting=>"Taking off",
            FlightMode.Hover=>Braking?"Braking to a hover":"Hovering",
            FlightMode.Transit=>"Flying",
            FlightMode.Orbit=>ApproachingOrbit?$"Flying to orbit · {radius:0.#} cells":$"Orbiting · {radius:0.#} cells",
            FlightMode.Approach=>"Approaching landing site",
            FlightMode.Landing=>"Landing",
            _=>mode.ToString()
        };
        if(SquadActive)status=SquadStatus+status;
        if(finishingOnBackup && CableBusy)status+=" · Checking individual controls";
        return status;
    }
}
