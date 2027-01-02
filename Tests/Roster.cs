using System;
using System.IO;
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
    ITab_Vehicle_Passengers crewTab;
    Helicopter tandemCrew,fullCrew,rescueCrew,cargoCrew;
    void OpenRoster(VehiclePawn craft)
    {
        Find.ScreenshotModeHandler.Active=false;
        Find.Selector.ClearSelection();
        Find.Selector.Select(craft,false,false);
        CameraAt(craft.Position+new IntVec3(-6,0,-1),13f);
        crewTab=(ITab_Vehicle_Passengers)InspectPaneUtility.OpenTab(typeof(ITab_Vehicle_Passengers));
        Check(crewTab!=null && crewTab.Vehicle==craft && crewTab.IsVisible,"native VF Pawns tab for "+craft.def.defName);
    }
    void CaptureRoster(string name)
    {
        var rect=Traverse.Create(crewTab).Property("TabRect").GetValue<Rect>();
        Write($"CREW  {name} panel={rect} screen={UI.screenWidth}x{UI.screenHeight}");
        Check(rect.yMin>=0 && rect.xMax<=UI.screenWidth,"roster on screen "+name);
        if(crewTab.Vehicle is Helicopter craft){
            var field=Traverse.Create(craft).Field("roster").GetValue();
            var inspect=(MainTabWindow_Inspect)MainButtonDefOf.Inspect.TabWindow;
            int lastDraw=Traverse.Create(field).Field("shownFrame").GetValue<int>();
            Write($"TAB  {inspect.OpenTabType} selected={Find.Selector.SingleSelectedThing} window={Find.MainTabsRoot.OpenTab} draw={lastDraw} frame={Time.frameCount}");
            Check(field!=null && lastDraw>=0 && Time.frameCount-lastDraw<=4,"one integrated roster "+name);
            var view=Traverse.Create(field);
            int seats=craft.handlers.Sum(s=>s.role.Slots);
            Check(view.Field("aboard").GetValue<int>()==craft.AllPawnsAboard.Count && view.Field("seats").GetValue<int>()==seats,"counted seated pawns and capacity "+name);
            int visible=craft.DoorsExposed?Enumerable.Range(0,craft.DoorSeats).Count(i=>craft.Context(craft.MountCount+i).Shooter!=null):0;
            Check(view.Field("exposed").GetValue<int>()==visible,"exposure matches the door crew "+name);
            if(name=="squad" || name=="full")Check(rect.height>=view.Field("height").GetValue<float>()+67,"no hidden seats on "+name);
        }
        Capture(name);
    }
    // Send logical mouse positions to the actual VF tab inside the isolated
    // test window. The player's operating-system cursor is never moved.
    void RosterEvent(EventType type,float x,float y,KeyCode key=KeyCode.None)
    {
        var before=Event.current;
        try{
            var ev=new Event{type=type,rawType=type,button=0,clickCount=1,mousePosition=new Vector2(x,y),keyCode=key};
            Event.current=ev;
            AccessTools.Method(typeof(ITab_Vehicle_Passengers),"FillTab").Invoke(crewTab,null);
        }finally{Event.current=before;}
    }
    void RosterDrag(float from,float to,bool escape=false)
    {
        RosterEvent(EventType.MouseDown,56,from);
        var r=Traverse.Create(crewTab.Vehicle).Field("roster");
        string seat=from==79?"pilot":from==121?"gunner":"passenger";
        Check(r.Field("held").GetValue<Pawn>()==h.GetHandler(seat).thingOwner[0],"picked up "+seat+" at row center "+from);
        RosterEvent(EventType.MouseDrag,148,to);
        if(escape)RosterEvent(EventType.KeyDown,148,to,KeyCode.Escape);
        RosterEvent(EventType.MouseUp,148,to);
        Check(r.Field("held").GetValue<Pawn>()==null,"no drag persists on release");
    }
    void RosterInputs()
    {
        const float pilot=79,gunner=121,door=163,cabin=325;
        var pilotSeat=h.GetHandler("pilot").thingOwner;
        var gunSeat=h.GetHandler("gunner").thingOwner;
        var inside=h.GetHandler("passenger").thingOwner;

        var one=pilotSeat[0];var two=gunSeat[0];var rider=inside[0];
        RosterDrag(door,cabin,true);
        Check(inside[0]==rider && inside.Count==4,"escape cancels a seat change");
        RosterDrag(door,20);
        Check(inside[0]==rider && inside.Count==4,"release over the header cancels the drag");
        RosterDrag(pilot,cabin);
        Check(pilotSeat[0]==one && inside.Count==4 && h.HoverReady,"a stray drop cannot leave the controls empty in flight");
        RosterDrag(door,gunner);
        Check(gunSeat[0]==rider && inside.InnerListForReading.Contains(two) && h.Context(0).Shooter==rider,
            "VF exchanges occupants of full seats and updates the actual gunner");
        RosterDrag(gunner,cabin);
        Check(inside.Count==5 && inside.Contains(rider) && gunSeat.Count==0 && h.Context(0).Shooter==null,
            "VF moves the gunner to an empty cabin seat and the mount is unmanned");
        Check(h.AllPawnsAboard.Count==6 && h.AllPawnsAboard.Distinct().Count()==6 && pilotSeat[0]==one,
            "crew conserved after seat transfers");
    }

    void SetupRoster()
    {
        Check(Safe && !Environment.GetCommandLineArgs().Contains("-Headless"),"isolated graphical roster test");
        Flat(origin,72,62);
        HoldBystanders();GuideLight();
        FinishTech("Coaxial");FinishTech("Ordnance");FinishTech("Turboshaft");FinishTech("Amphibious");
        h=Make("Shrike",origin,Rot4.East);
        foreach(var name in stores){
            var node=GunNode(h,0,name);
            var kit=(HardpointUpgrade)node.upgrades[0];
            var supply=Ballistics.Current.SupplyFor(kit.weapon.GetModExtension<AircraftWeapon>());
            Write("SUPPLY  "+name+" "+(supply??"no cargo requirement"));
            Check(!node.description.Contains(" CE") && !kit.weapon.description.Contains(" CE") &&
                !kit.weapon.description.Contains("Customize"),"one weapon description for "+name);
            if(!CE)Check(supply?.Contains(name=="Salvo"?"chemfuel":"steel")==true,"actual material for "+name);
            else if(!Ammo)Check(supply==null,"no spare rounds advertised for "+name);
            else Check(!supply.NullOrEmpty() && !supply.Contains("steel") && !supply.Contains("chemfuel") &&
                !supply.Contains("No compatible"),"live ammo set for "+name);
        }
        InstallGun(h,0,"Belt");
        Crew(h,"pilot");Crew(h,"gunner",true);
        for(int i=0;i<4;i++){
            var rider=DoorCrew(h,i);
            Supply(h,h.MountCount+i,40);
            PrimeTestGun(h,h.MountCount+i);
            if(i==2)rider.needs.rest.CurLevelPercentage=.18f;
        }
        tandemCrew=Make("Kestrel",Relative(19,-4),Rot4.North);
        InstallGun(tandemCrew,0,"Lance");InstallGun(tandemCrew,1,"Salvo");
        Crew(tandemCrew,"pilot");Crew(tandemCrew,"gunner",true);DoorCrew(tandemCrew,0);
        Supply(tandemCrew,0,9);Supply(tandemCrew,1,6);
        PrimeTestGun(tandemCrew,0);PrimeTestGun(tandemCrew,1);
        fullCrew=Make("Gannet",Relative(0,20),Rot4.East);
        Crew(fullCrew,"pilot");Crew(fullCrew,"gunner",true);
        DoorCrew(fullCrew,0);Crew(fullCrew,"passenger",true).equipment.DestroyAllEquipment();
        while(fullCrew.GetHandler("passenger").AreSlotsAvailable)Crew(fullCrew,"passenger");
        var patient=Crew(fullCrew,"rescue");HealthUtility.TryAnesthetize(patient);
        Check(patient.Downed && fullCrew.AllPawnsAboard.Count==13 && fullCrew.SeatsAvailable==0,"full Gannet including a downed patient");
        rescueCrew=Make("Lantern",Relative(-18,10));
        cargoCrew=Make("Trestle",Relative(-2,-20));
        Crew(cargoCrew,"pilot");Crew(cargoCrew,"passenger");
        OpenRoster(h);
        Check(h.Lift(),"Shrike lifts with four door shooters");
        phase=1;frames=0;
    }
    // A window covered by the desktop can run ticks but skip GUI rendering.
    // Ask the test window for redraws without changing focus or moving it.
    Action rosterRedraw;
    void RunRoster()
    {
        if(rosterRedraw==null){
            var window=Traverse.Create(typeof(Waylith.EngineApplication)).Property("Instance").Property("Window").GetValue();
            var api=AccessTools.TypeByName("Waylith.Windowing.IWindow");
            Write("PRESENT  visible="+api.GetProperty("IsVisible").GetValue(window)+" presenting="+api.GetProperty("ShouldPresent").GetValue(window));
            rosterRedraw=api.GetMethod("RequestRedraw").CreateDelegate<Action>(window);
        }
        rosterRedraw();
        Find.ScreenshotModeHandler.Active=false;
        if(phase==1){
            if(!h.HoverReady)return;
            Check(h.OpenDoors(),"open the doors with no fire order");
            phase=2;return;
        }
        if(phase==2 && !h.DoorsOpen)return;
        Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
        frames++;
        if(frames==4 && phase==2)OpenRoster(h);
        if(frames==7 && (phase==2 || phase==6 || phase==8 || phase==10 || phase==12))
            Check(InspectPaneUtility.OpenTab(typeof(ITab_Vehicle_Passengers))==crewTab,"passenger tab selected after changing craft");
        if(frames<24 || (phase==17 && frames<240 && !File.Exists(Path.Combine(folder,run+"-rocket.png"))))return;
        frames=0;
        switch(phase++){
            case 2:
                Check(h.DoorsExposed && h.AllPawnsAboard.Count==6,"six crew, four exposed");
                CaptureRoster("squad"); break;
            case 3:Traverse.Create(crewTab).Field("specificNeedsTabForPawn").SetValue(h.GetHandler("pilot").thingOwner[0]);break;
            case 4:CaptureRoster("needs");break;
            case 5:OpenRoster(tandemCrew);break;
            case 6:CaptureRoster("paired");break;
            case 7:OpenRoster(fullCrew);break;
            case 8:CaptureRoster("full");break;
            case 9:OpenRoster(rescueCrew);break;
            case 10:CaptureRoster("vacant");break;
            case 11:OpenRoster(cargoCrew);break;
            case 12:CaptureRoster("cargo");break;
            case 13:
                Find.Selector.ClearSelection();
                Find.Selector.Select(tandemCrew,false,false);
                CameraAt(tandemCrew.Position+new IntVec3(-6,0,-1),13f);
                Check(InspectPaneUtility.OpenTab(typeof(ITab_Vehicle_Upgrades)) is ITab_Vehicle_Upgrades,"VF Customize tab opens");
                break;
            case 14:
                var tab=tandemCrew.GetInspectTabs().OfType<ITab_Vehicle_Upgrades>().Single();
                Traverse.Create(tab).Property("SelectedNode").SetValue(GunNode(tandemCrew,1,"Salvo"));break;
            case 15:
                var upgrades=tandemCrew.GetInspectTabs().OfType<ITab_Vehicle_Upgrades>().Single();
                Write($"CREW  rocket panel={Traverse.Create(upgrades).Property("TabRect").GetValue<Rect>()} screen={UI.screenWidth}x{UI.screenHeight}");
                foreach(var name in stores){
                    var card=GunNode(tandemCrew,1,name);
                    var spec=((HardpointUpgrade)card.upgrades[0]).weapon.GetModExtension<AircraftWeapon>();
                    string use=Ballistics.Current.SupplyFor(spec);
                    Check(use==null?!card.description.Contains("Ammo   "):card.description.TrimEnd().EndsWith("Ammo   "+use) &&
                        card.description.IndexOf("Ammo   ")==card.description.LastIndexOf("Ammo   "),"only active ammunition on rendered VF card "+name);
                }
                Capture("rocket");break;
            case 16:OpenRoster(h);break;
            case 17:
                Check(new[]{"squad","needs","paired","full","vacant","cargo","rocket"}.All(n=>
                    File.Exists(Path.Combine(folder,run+"-"+n+".png"))),"all seven tab views captured");
                if(run.Contains("input"))RosterInputs();
                End("COMPLETE");break;
        }
    }
}
