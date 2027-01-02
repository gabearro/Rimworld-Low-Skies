using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using Vehicles;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    Pawn civilian,firstGun,secondGun,relief;
    bool AtOpening(Pawn p)=>Traverse.Create(h).Method("ExposedGunner",p).GetValue<bool>();
    void SetupSharedCabin()
    {
        Flat(origin,56,48);
        h=Make("Gannet",origin,Rot4.East);
        Crew(h,"pilot");Crew(h,"gunner",true);
        civilian=Crew(h,"passenger");
        civilian.equipment.DestroyAllEquipment();
        firstGun=DoorCrew(h,0);
        secondGun=DoorCrew(h,1);
        relief=DoorCrew(h,2);
        var cabin=h.GetHandler("passenger");
        Check(cabin.role.HandlingTypes==HandlingType.None && h.GetHandler("doors")==null &&
            cabin.thingOwner.Count==4 && h.DoorSeats==2,"shared seats for armed and unarmed passengers");
        Check(h.Context(h.MountCount).Shooter==firstGun && h.Context(h.MountCount+1).Shooter==secondGun,
            "first two eligible passengers take the openings");
        for(int i=0;i<2;i++){
            Supply(h,h.MountCount+i,60);
            PrimeTestGun(h,h.MountCount+i);
        }
        Check(h.Lift(),"lift with a mixed cabin");
        phase=1;
    }

    void RunSharedCabin()
    {
        int right=h.MountCount;
        if(phase==1 && h.HoverReady){
            Check(h.OpenDoors() && !AtOpening(firstGun) && !AtOpening(secondGun),"opening is initially protected");
            phase=2;
        }
        if(phase==2 && h.DoorsOpen){
            Check(!h.Automatic(FireGroup.Doors) && h.GunAt(right).Shots==0,"opening alone is not a fire order");
            Check(AtOpening(firstGun) && AtOpening(secondGun) && !AtOpening(civilian) && !AtOpening(relief) &&
                !h.GetHandler("passenger").role.Exposed,"only the two visible gunners are exposed");
            HealthUtility.TryAnesthetize(firstGun);
            Check(firstGun.Downed && h.Context(right).Shooter==relief && h.Context(right+1).Shooter==secondGun &&
                !AtOpening(firstGun) && AtOpening(relief) && !AtOpening(civilian),"a reserve replaces the casualty on the same side");
            Supply(h,right,60);
            PrimeTestGun(h,right);
            Aim(h,FireGroup.Doors,Relative(0,-13));
            phase=3;
        }
        if(phase==3 && h.GunAt(right).Shots>0){
            Check(h.Context(right).Shooter==relief && h.GunAt(right+1).Shots==0,"replacement fires through the correct door");
            h.CloseDoors();
            phase=4;
        }
        if(phase==4 && h.DoorTravel==0){
            var seat=h.GetHandler("passenger");
            Check(!AtOpening(relief) && !AtOpening(secondGun) && seat.thingOwner.Count==4 &&
                new[]{civilian,firstGun,secondGun,relief}.All(p=>p.ParentHolder==seat && !p.Spawned),
                "all four passengers remain in their original shared cabin");
            End("COMPLETE");
        }
    }

    // Use real VF saves. The writer and reader run with different packages
    // in the same disposable -quicktest profile. Never open a colony save.
    string CrewFixture=>"LS-test-seats-192-"+(run.Contains("CE")?"ce":"standard");
    static string Manifest(Helicopter craft)=>craft.ThingID+" "+string.Join(" ",craft.handlers
        .SelectMany(s=>s.thingOwner.InnerListForReading.Select(p=>s.role.key+"/"+p.ThingID)).OrderBy(k=>k));

    void CheckOldManifest()
    {
        string[] names={"Lantern","Gannet","Shrike","Trestle","Kestrel"};
        int[] old={7,10,9,5,3},now={5,13,10,4,3};
        string proof=Path.Combine(folder,CrewFixture+".txt");
        if(run.Contains("write")){
            Flat(origin,82,42);
            var data=new string[names.Length];
            for(int i=0;i<names.Length;i++){
                var craft=Make(names[i],Relative(15*i-30,0));
                Check(craft.TotalSeats==old[i],"writer uses original VF roles "+names[i]);
                foreach(var seat in craft.handlers)
                    for(int j=0;j<seat.role.Slots;j++)Crew(craft,seat.role.key);
                Check(craft.SeatsAvailable==0 && craft.AllPawnsAboard.Count==old[i],"filled original "+names[i]);
                data[i]=Manifest(craft);
            }
            File.WriteAllLines(proof,data);
            GameDataSaveLoader.SaveGame(CrewFixture);
            End("COMPLETE");return;
        }
        if(!reloaded){
            if(!File.Exists(proof))throw new InvalidOperationException("Run the 1.9.2 seat writer in this test profile first.");
            active=false;
            LongEventHandler.ExecuteWhenFinished(()=>GameDataSaveLoader.LoadGame(CrewFixture));
            return;
        }
        string[] saved=File.ReadAllLines(proof);
        var fleet=map.listerThings.AllThings.OfType<Helicopter>().ToList();
        Check(fleet.Count==names.Length,"all original aircraft loaded");
        for(int i=0;i<names.Length;i++){
            string model=names[i];
            var craft=fleet.Single(x=>x.def.defName=="LS_"+model);
            string Before(string line)=>string.Join(" ",line.Replace("doors/","passenger/").Split(' ').OrderBy(t=>t));
            Check(Before(saved[i])==Before(Manifest(craft)) && craft.AllPawnsAboard.Count==old[i],"same people and crew assignments "+model);
            Check(craft.GetHandler("doors")==null && craft.handlers.Count(h=>h.role.key=="passenger")==1,"one passenger group "+model);
            Check(craft.TotalSeats==Math.Max(old[i],now[i]) && craft.SeatsAvailable==Math.Max(0,now[i]-old[i]),
                "usable places after update "+model);
            Check(craft.VehicleDef.properties.roles.Sum(r=>r.Slots)==now[i],"no global change to "+model);
            foreach(var seat in craft.handlers){
                int target=craft.VehicleDef.GetRole(seat.role.key).Slots;
                while(seat.thingOwner.Count>target){
                    var person=seat.thingOwner[0];
                    int before=craft.TotalSeats;
                    craft.DisembarkPawn(person);
                    Check(person.Spawned && craft.TotalSeats==before-1 && !seat.AreSlotsAvailable &&
                        !craft.TryAddPawn(person,seat) && person.Spawned,"retired place cannot be refilled "+model+" "+seat.role.key);
                }
                while(seat.thingOwner.Count<target)Crew(craft,seat.role.key);
            }
            Check(craft.TotalSeats==now[i] && craft.AllPawnsAboard.Count==now[i] && craft.SeatsAvailable==0,
                "all current places usable "+model);
            var pilot=craft.GetHandler("pilot");
            var pawn=pilot.thingOwner[0];
            craft.DisembarkPawn(pawn);
            Check(craft.SeatsAvailable==1 && craft.TryAddPawn(pawn,pilot) && craft.TotalSeats==now[i],
                "ordinary VF seating after migration "+model);
        }
        End("COMPLETE");
    }
}
