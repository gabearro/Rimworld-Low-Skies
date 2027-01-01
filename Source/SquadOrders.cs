using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace LowSkies;

// Only references and the intended ground cells are queued. The active rider
// remains governed by the normal winch handoff. No second pawn owner exists.
internal sealed class SquadOrder : IExposable
{
    internal bool extracting;
    internal int total,completed;
    internal List<Pawn> waiting=new();
    internal List<IntVec3> cells=new();
    public void ExposeData()
    {
        Scribe_Values.Look(ref extracting,"pickup");
        Scribe_Values.Look(ref total,"total");
        Scribe_Values.Look(ref completed,"completed");
        Scribe_Collections.Look(ref waiting,"waiting",LookMode.Reference);
        Scribe_Collections.Look(ref cells,"sites",LookMode.Value);
    }
}

public sealed partial class Helicopter
{
    private SquadOrder squad;
    public bool SquadActive=>squad!=null;
    public int SquadWaiting=>squad?.waiting?.Count??0;
    public int SquadCompleted=>squad?.completed??0;
    public Pawn CurrentRider=>rider;
    private string SquadStatus=>squad==null?"":(squad.extracting?"Extract":"Insert")+" "+
        (squad.total-SquadWaiting)+"/"+squad.total+" · "+rider?.LabelShortCap+" · ";

    internal bool FlightCrew(Pawn p)=>GetHandler("gunner")?.thingOwner.Contains(p)==true;
    private bool Pilot(Pawn p)=>GetHandler("pilot")?.thingOwner.Contains(p)==true;
    private bool Trooper(Pawn p)=>p!=null && !p.Destroyed && !p.Dead && !p.Downed && !p.InMentalState &&
        p.RaceProps.Humanlike && p.IsColonist && p.Faction==Faction.OfPlayer && !p.IsPrisoner &&
        !Pilot(p) && AllPawnsAboard.Contains(p);
    private bool BookedElsewhere(Pawn p)
    {
        if(Map==null || p==null)return false;
        foreach(var pawn in Map.mapPawns.SpawnedPawnsInFaction(Faction))
            if(pawn!=this && pawn is Helicopter other && other.CableBusy &&
                (other.rider==p || other.squad?.waiting?.Contains(p)==true))return true;
        return false;
    }

    // Use real VF roles including freed door positions. A noncombatant isn't
    // assigned to a gun. Keep litter spaces for casualties wherever possible.
    // The local reservation counts let the picker validate the entire roster
    // using the same rules that the cable uses at the ground handoff.
    private bool NeedsCabin(Pawn p)=>p!=null && !p.Destroyed && !p.Dead &&
        (p.Downed || GetHandler("doors")?.CanOperateRole(p)!=true);
    private VehicleRoleHandler SeatFor(Pawn p,Dictionary<VehicleRoleHandler,int> reserved=null,bool protectCabin=false)
    {
        if(p==null)return null;
        VehicleRoleHandler Free(string key)
        {
            var seat=GetHandler(key);
            if(seat==null || !seat.AreSlotsAvailable)return null;
            int extra=0;
            reserved?.TryGetValue(seat,out extra);
            return seat.thingOwner.Count+extra<seat.role.Slots?seat:null;
        }
        VehicleRoleHandler Turret(string key)
        {
            var station=Free(key);
            return !p.Downed && station?.CanOperateRole(p)==true?station:null;
        }
        if(p.Downed)return Free("rescue")??Free("passenger");
        // Keep ordinary seats available if another member of this team
        // cannot operate a weapon. A single pickup still prefers the cabin.
        if(protectCabin)return Turret("doors")??Turret("gunner")??Free("passenger")??Free("rescue");
        return Free("passenger")??Turret("doors")??Free("rescue")??Turret("gunner");
    }
    internal List<Pawn> SquadCandidates(bool extracting)
    {
        if(!Spawned || RescueRadius<=0)return new List<Pawn>();
        if(!extracting)return AllPawnsAboard.Where(Trooper).OrderBy(FlightCrew)
            .ThenBy(p=>GetHandler("doors").thingOwner.Contains(p)).ToList();
        return Map.mapPawns.SpawnedPawnsInFaction(Faction).Where(p=>p!=this && p is not VehiclePawn &&
            p.RaceProps.Humanlike && Position.InHorDistOf(p.Position,RescueRadius) && CanHoist(p) && !BookedElsewhere(p))
            .OrderByDescending(p=>p.Downed).ThenByDescending(p=>p.Drafted)
            .ThenBy(p=>p.Position.DistanceToSquared(Position))
            .ThenBy(p=>p.thingIDNumber).ToList();
    }

    internal string SquadProblem(IReadOnlyList<Pawn> people,bool extracting)
    {
        if(!Spawned || Faction!=Faction.OfPlayer || !HoverReady || RescueRadius<=0)
            return "Hover with a clear winch before ordering a squad lift.";
        if(people==null || people.Count==0)return "Choose at least one colonist.";
        var reserved=new Dictionary<VehicleRoleHandler,int>();
        var seen=new HashSet<Pawn>();
        int needSeats=extracting?people.Count(NeedsCabin):0;
        foreach(var p in people){
            if(p==null || !seen.Add(p))return "Choose each colonist only once.";
            if(!extracting){
                if(!Trooper(p))return "Choose standing colonists aboard. The pilot stays with the aircraft.";
                continue;
            }
            if(!CanHoist(p) || BookedElsewhere(p))return p.LabelShortCap+" is no longer available for pickup.";
            if(NeedsCabin(p))needSeats--;
            var seat=SeatFor(p,reserved,needSeats>0);
            if(seat==null)return "Too few suitable seats. Select fewer colonists.";
            reserved.TryGetValue(seat,out int count);
            reserved[seat]=count+1;
        }
        return null;
    }

    // Reserve separate cells around the user's precise first point. Preview
    // and execution share this planner. Never choose a different target zone.
    internal List<IntVec3> InsertionCells(IReadOnlyList<Pawn> people,IntVec3 center)
    {
        var cells=new List<IntVec3>();
        if(!HoverReady || people==null || people.Count==0 || !center.IsValid || !center.InBounds(Map))return cells;
        int n=GenRadial.NumCellsInRadius(2.5f);
        for(int i=0;i<n && cells.Count<people.Count;i++){
            var c=center+GenRadial.RadialPattern[i];
            if(CanLower(people[cells.Count],c) && ChooseStation(false,c.ToVector3Shifted().Yto0(),out _,out _))
                cells.Add(c);
            if(i==0 && cells.Count==0)break;
        }
        return cells;
    }

    public bool InsertSquad(IReadOnlyList<Pawn> people,IntVec3 center)
    {
        if(SquadProblem(people,false)!=null)return false;
        var cells=InsertionCells(people,center);
        if(cells.Count!=people.Count)return false;
        return NextRider(new SquadOrder{waiting=people.ToList(),cells=cells,total=people.Count});
    }
    public bool ExtractSquad(IReadOnlyList<Pawn> people)
    {
        if(SquadProblem(people,true)!=null)return false;
        return NextRider(new SquadOrder{extracting=true,waiting=people.ToList(),
            cells=people.Select(p=>p.Position).ToList(),total=people.Count});
    }

    private bool NextRider(SquadOrder order)
    {
        while(HoverReady && order.waiting is {Count:>0} && order.cells is {Count:>0}){
            Pawn next=order.waiting[0];
            IntVec3 cell=order.cells[0];
            order.waiting.RemoveAt(0);
            order.cells.RemoveAt(0);
            // Do not chase someone away from the pickup zone or commandeer
            // another cable's patient. Waiting troops can keep fighting.
            if(next==null || next.Destroyed || next.Dead)continue;
            bool began=order.extracting?
                next.Spawned && next.Position==cell && !BookedElsewhere(next) && Hoist(next):
                Trooper(next) && Lower(next,cell);
            if(!began)continue;
            squad=order;
            return true;
        }
        if(order.completed!=order.total)Reject($"Winch completed {order.completed} of {order.total} transfers. Check the remaining troops, seats and landing spots.");
        return false;
    }

    private void FinishLift()
    {
        var order=squad;
        if(order!=null && trip.attached && !trip.reverse)order.completed++;
        CancelCable();
        // Queue the next leg in the same tick, after returning to the original
        // hover. No window for a landing, a second order or automatic fire.
        if(order!=null && HoverReady)NextRider(order);
    }
    public void StopSquad()
    {
        if(squad==null)return;
        squad=null;
        if(trip!=null)trip.hold=false;
        AbortHoist();
    }

    private void DraftAfterInsertion(Pawn pawn,bool requested)
    {
        if(!requested || pawn.Dead || pawn.Downed || !pawn.Spawned || pawn.InMentalState ||
            !pawn.IsColonistPlayerControlled || pawn.drafter==null)return;
        pawn.drafter.Drafted=true;
    }

    internal void ChooseInsertion(List<Pawn> team)
    {
        Pick(OnMap(),"Insert",t=>InsertSquad(team,t.Cell),
            "Choose open, dry ground with a clear cell for each selected pawn.",t=>{
                GenDraw.DrawRadiusRing(Position,RescueRadius,SkyUI.Sea);
                if(!t.IsValid || !t.Cell.InBounds(Map))return;
                var cells=InsertionCells(team,t.Cell);
                bool enough=cells.Count==team.Count;
                if(cells.Count==0)cells.Add(t.Cell);
                foreach(var c in cells)SkyUI.Edge(c,Rot4.North,new IntVec2(1,1),enough);
            },_=>SquadProblem(team,false));
    }
}
