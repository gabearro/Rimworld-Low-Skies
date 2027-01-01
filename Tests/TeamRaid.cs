using System;
using System.IO;
using System.Linq;
using LowSkies;
using RimWorld;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    bool TeamRaid=>run.Contains("team");
    string TeamManifest()=>h.ThingID+" "+HardwareID(h,0)+" "+string.Join(" ",h.AllPawnsAboard
        .Select(p=>p.ThingID+"."+p.equipment.Primary?.ThingID).OrderBy(id=>id));
    void LoadRaidTeam()
    {
        FinishTech("Assault");
        InstallGun(h,0,"Belt");
        Crew(h,"pilot");Crew(h,"gunner",true);
        for(int i=0;i<4;i++){
            var p=Crew(h,i==3?"doors":"passenger",true);
            p.equipment.DestroyAllEquipment();
            p.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("Gun_AssaultRifle")));
            if(i<3)troops.Add(p);
        }
        Supply(h,0,50);Supply(h,1,70);
        File.WriteAllText(SquadRecord,TroopIDs());
    }
    void ReadRaidTeam()
    {
        troops.Clear();
        var all=h.AllPawnsAboard.Concat(map.mapPawns.FreeColonistsSpawned).ToList();
        string initial=File.ReadAllText(SquadRecord);
        foreach(var id in initial.Split(' '))
            troops.Add(all.Single(p=>p.ThingID==id.Split('.')[0]));
        Check(TroopIDs()==initial && troops.Count==3,"troop identities and weapons match the original manifest");
    }
    void ReloadRaidTeam(bool pulling)
    {
        map=raidTarget.Map;
        h=map.listerThings.AllThings.OfType<Helicopter>().Single();
        ReadRaidTeam();
        Check(h.Airborne && h.SquadActive && h.CableBusy && h.SquadCompleted==1 && h.SquadWaiting==1 &&
            h.CurrentRider==troops[1] && !raidTarget.ShouldRemoveMapNow(out _),"middle of a three-person raid lift survives reloading");
        phase=pulling?66:63;
    }
    readonly System.Collections.Generic.List<IntVec3> approachOptions=new();
    int nextApproach;
    bool ReachClearing()
    {
        if(approachOptions.Count==0){
            var defenders=map.mapPawns.AllPawnsSpawned.Where(p=>p.HostileTo(Faction.OfPlayer) && !p.Downed).ToList();
            // The aircraft can hover over trees or water. Only the drop
            // cells need safe, dry ground. Do not flatten the settlement.
            foreach(var c in GenRadial.RadialCellsAround(inboundCell,52f,true)){
                if(!h.Inside(c,4) || c.Roofed(map) || c.Fogged(map) || c.DistanceToEdge(map)>35 ||
                    defenders.Any(p=>p.Position.InHorDistOf(c,43f)) || approachOptions.Any(x=>x.InHorDistOf(c,6f)))continue;
                int available=GenRadial.RadialCellsAround(c,5.75f,true).Count(x=>x.InBounds(map) &&
                    !x.Fogged(map) && !x.Roofed(map) && !x.GetTerrain(map).IsWater && x.Standable(map) &&
                    x.GetFirstBuilding(map)==null && x.GetFirstPawn(map)==null);
                if(available>=4)approachOptions.Add(c);
                if(approachOptions.Count>=10)break;
            }
        }
        while(nextApproach<approachOptions.Count){
            var dest=approachOptions[nextApproach++];
            Write($"WINCH  approach {nextApproach}/{approachOptions.Count} at {dest}");
            if(h.FlyTo(dest))return true;
        }
        return false;
    }
    bool StartRaidDrop()
    {
        // Use the mod's planner without modifying any pawns or terrain.
        var aim=h.Position+IntVec3.South*3+IntVec3.East;
        foreach(var c in GenRadial.RadialCellsAround(h.Position,h.RescueRadius,true).Where(x=>x.InBounds(map))
            .OrderBy(x=>x.DistanceToSquared(aim))){
            if(!h.InsertSquad(troops,c))continue;
            Write($"WINCH  accepted {c} from {h.Position}");
            return true;
        }
        return false;
    }
    void RunTeamRaid(int elapsed)
    {
        if(phase==5){
            if(elapsed-moment<145)return;
            ReadRaidTeam();
            Check(h.HoverReady && h.AllPawnsAboard.Count==6 && troops.All(p=>!p.Spawned),"squad awaits orders over a hostile settlement");
            Check(ReachClearing(),"fly to an open drop zone on the generated raid map");
            phase=61;
        }
        if(phase==61 && h.HoverReady){
            CameraAt(h.Position+IntVec3.North,10f);
            if(!StartRaidDrop()){
                Check(ReachClearing(),"change hover if no safe landing cells are reachable");
                return;
            }
            Check(h.CableBusy && h.SquadActive && h.SquadWaiting==2,"queue the entire team over the raid map");
            Check(CargoButton(h,"Leave map","Depart").Disabled,"cannot depart while inserting troops");
            phase=62;
        }
        if(phase==62 && RaidSave && h.SquadCompleted==1 && h.Progress>.4f){
            SaveSortie("insertion");return;
        }
        if((phase==62 || phase==63) && h.HoverReady){
            Check(troops.All(p=>p.Spawned && p.Map==map && p.Drafted && p.equipment.Primary!=null) &&
                h.AllPawnsAboard.Count==3 && !raidTarget.ShouldRemoveMapNow(out _),"fully armed team on the ground, crew in a hover");
            Capture("inserted");
            Check(h.ExtractSquad(troops),"order tactical extraction");
            Check(CargoButton(h,"Leave map","Depart").Disabled,"cannot depart during extraction");
            phase=65;
        }
        if(phase==65 && RaidSave && h.SquadCompleted==1 && h.Progress>.61f){
            SaveSortie("extraction");return;
        }
        if((phase==65 || phase==66) && h.HoverReady){
            Check(h.AllPawnsAboard.Count==6 && CrewAndGear()==File.ReadAllText(RaidRecord) &&
                troops.All(p=>!p.Spawned && h.AllPawnsAboard.Contains(p)),"all six board with their original firearms");
            Check(h.LastEmergency==FlightFault.None,"no unintended landing on the raid map");
            phase=9;
        }
    }
}
