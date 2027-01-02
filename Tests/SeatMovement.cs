using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using Verse;
using Vehicles;
using UnityEngine;
namespace SkyTest;

public sealed partial class Bench
{
    static int SideOf(Helicopter craft,int seat)=>Traverse.Create(craft).Method("DoorSide",seat).GetValue<int>();
    static float RowOf(Helicopter craft,int seat)=>Traverse.Create(craft).Method("SeatAlong",seat).GetValue<float>();
    string SeatRecord=>Path.Combine(folder,run+"-rider.txt");
    void SetupSeatChange()
    {
        if(reloaded){
            h=map.listerThings.AllThings.OfType<Helicopter>().Single();
            Check(h.DoorsOpen && !h.DoorsExposed && h.CabinState=="Changing sides","mid-transfer reload under cover");
            Check(File.ReadAllText(SeatRecord)==h.GetHandler("passenger").thingOwner[0].ThingID,"saved rider identity");
            phase=4;return;
        }
        Flat(origin,50,48);
        h=Make(run.Contains("pair")?"Gannet":"Kestrel",origin,Rot4.East);
        Crew(h,"pilot");Crew(h,"gunner",true);
        var passenger=DoorCrew(h,0);Supply(h,h.MountCount,55);
        File.WriteAllText(SeatRecord,passenger.ThingID);
        Check(h.Lift(),"take off for a change of side");
        CameraAt(origin,9f);phase=1;
    }
    void RunSeatChange(int elapsed)
    {
        int i=h.MountCount;
        if(phase==3 && h.DoorsExposed){Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;Find.TickManager.DoSingleTick();}
        if(phase==1 && h.HoverReady){
            Aim(h,FireGroup.Doors,Relative(0,-14));
            Check(h.DoorsRequested && !h.DoorsExposed && !h.DoorsOpen && SideOf(h,0)==1,"door fire opens toward target");
            phase=2;return;
        }
        if(phase==2 && !h.GunAt(i).Target.IsValid && h.GunAt(i).Shots>0){
            Check(h.DoorsOpen && h.DoorsExposed && SideOf(h,0)==1 && h.GunAt(i).Shots==h.Context(i).Gun.Burst,
                "completed first burst on right");
            Aim(h,FireGroup.Doors,Relative(0,14));phase=3;return;
        }
        if(phase==3 && !h.DoorsExposed){
            Check(h.DoorsOpen && h.CabinState=="Changing sides" && !h.GetHandler("passenger").role.Exposed,"gun silent while switching sides");
            if(run.Contains("save")){Reload();return;}
            phase=4;
        }
        if(phase==4 && !h.GunAt(i).Target.IsValid && h.DoorsExposed){
            Check(SideOf(h,0)==-1 && h.GunAt(i).Shots==h.Context(i).Gun.Burst*2,"second burst from left with same weapon");
            Check(h.LandAt(origin,Rot4.East),"land with doors open");phase=5;
        }
        if(phase==5 && !h.Airborne){
            Check(!h.DoorsRequested && !h.DoorsExposed && h.DoorTravel==0,"touchdown retracts riders and shuts doors");
            h.DisembarkAll();
            Check(h.AllPawnsAboard.Count==0,"disembark normally");End("COMPLETE");
        }
    }

    // Use "oldwrite" with the preceding build and "oldread" with the new one.
    // The pair of runs shares just one test colony and an identity record.
    string LegacyName=>run.Contains("open")?"LS-test-open-192":"LS-prior-doors";
    void SetupUpgrade()
    {
        if(reloaded){VerifyUpgrade();return;}
        if(run.StartsWith("oldread")){
            active=false;Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
            LongEventHandler.ExecuteWhenFinished(()=>GameDataSaveLoader.LoadGame(LegacyName));return;
        }
        Flat(origin,42,37);
        h=Make("Shrike",origin,Rot4.East);
        Crew(h,"pilot");Crew(h,"gunner",true);
        for(int i=0;i<4;i++)DoorCrew(h,i);
        Make("Lantern",Relative(-12,-7),Rot4.North);
        Check(h.Lift(),"old build lifts");phase=1;
    }
    void VerifyUpgrade()
    {
        var old=map.listerThings.AllThings.OfType<Helicopter>().ToList();
        h=old.Single(c=>c.def.defName=="LS_Shrike");
        var parked=old.Single(c=>c.def.defName=="LS_Lantern");
        Check(!parked.Airborne && !parked.DoorsRequested && !parked.GetHandler("passenger").role.Exposed,"old parked vehicle protected");
        Check(h.Airborne && h.Automatic(FireGroup.Doors) && h.DoorsOpen && h.DoorsRequested && h.DoorsExposed,"old automatic order opens the doors");
        Check(!h.GetHandler("passenger").role.Exposed && h.AllPawnsAboard.Count==6,"correct VF role and crew after migration");
        Check(File.ReadAllText(Path.Combine(folder,LegacyName+".txt"))==LegacyRoster(),"all operators, equipment, and seat order migrated");
        Check(h.GetHandler("passenger").thingOwner.InnerListForReading.All(p=>!p.Spawned),"no duplicated riders after loading");
        CameraAt(origin,10);phase=2;
    }
    string LegacyRoster()=>string.Join(" ",h.AllPawnsAboard.Select(p=>p.ThingID+"-"+p.equipment?.Primary?.ThingID));
    void RunUpgrade(int elapsed)
    {
        if(phase==1 && h.HoverReady){
            h.SetAutomatic(FireGroup.Doors,true);
            if(run.Contains("open") && !h.DoorsOpen)return;
            File.WriteAllText(Path.Combine(folder,LegacyName+".txt"),LegacyRoster());
            GameDataSaveLoader.SaveGame(LegacyName);
            Write("SAVED  "+LegacyName);End("COMPLETE");
        }
        // The 1.1 driver must also be JIT-compilable when the new door controls do not exist.
        if(phase>1)RunUpgradedDoor(elapsed);
    }
    void RunUpgradedDoor(int elapsed)
    {
        if(phase==2 && elapsed>61){h.CloseDoors();phase=3;moment=elapsed;}
        if(phase==3 && elapsed-moment>42){
            Check(!h.DoorsExposed && !h.Automatic(FireGroup.Doors),"new close control works on old save");End("COMPLETE");
        }
    }
}
