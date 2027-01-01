using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace LowSkies;

// This is an ordinary temporary encounter map. Aircraft, crew, sealed
// pods and supplies are the originals. No replacement crew or loot rolls.
public sealed class RecoverySite : MapParent
{
    private int opened=-1;
    private int due=-1;
    private Faction scavengers;
    private float points;
    public int TicksToScavengers=>due<0?-1:Mathf.Max(0,due-Find.TickManager.TicksGame);
    private static bool ThreatsAllowed=>Find.Storyteller.difficulty.allowBigThreats;
    private string Warning {
        get{
            if(due<0)return "";
            int hours=Mathf.CeilToInt(TicksToScavengers/2500f);
            string when=hours<=1?"within the hour":$"in about {hours} hours";
            return $"Scavengers from {scavengers?.Name??"a hostile faction"} will reach the crash site {when}.";
        }
    }
    internal string RecoveryOrders=>
        "\n\nYou can send another helicopter or take the survivors out by caravan. The site stays open for at least a day and while survivors remain."+
        (due<0?"":"\n\n"+Warning);
    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref opened,"opened",-1);
        Scribe_Values.Look(ref due,"scavengersDue",-1);
        Scribe_References.Look(ref scavengers,"scavengers");
        Scribe_Values.Look(ref points,"scavengerPoints");
    }
    internal void BeginRecovery(Helicopter craft,bool diverted)
    {
        if(opened>=0)return;
        opened=Find.TickManager.TicksGame;
        // A single, modest party. Do not select hidden, defeated, temporary,
        // friendly, non-human or non-raiding factions, or force a raid on Peaceful.
        if(ThreatsAllowed && Rand.Chance(.45f)){
            points=Mathf.Clamp((95f+craft.AllPawnsAboard.Count*42f)*Find.Storyteller.difficulty.threatScale,100f,440f);
            if(PawnGroupMakerUtility.TryGetRandomFactionForCombatPawnGroup(points,out scavengers,
               validator:f=>!f.IsPlayer && PawnGroupMakerUtility.CanGenerateAnyNormalGroup(f,points),
               allowNonHumanlike:false))due=opened+Rand.RangeInclusive(4,9)*2500;
        }
        string where=diverted?" The pilot headed for the nearest available land.":"";
        string why=craft.LastEmergency==FlightFault.Fuel?"ran out of chemfuel in flight":"lost lift in flight";
        Messages.Message($"{craft.LabelShortCap} {why}.{where}",craft,MessageTypeDefOf.CautionInput);
        Find.TickManager.slower.SignalForceNormalSpeed();
    }

    public override string GetInspectString()
    {
        string main=base.GetInspectString();
        return due<0?main:(main+"\n"+Warning).Trim();
    }

    private Pawn Survivor()
    {
        foreach(var pawn in Map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer)){
            if(pawn is Helicopter h){
                if(h.AllPawnsAboard.Any(p=>p.IsFreeColonist && !p.Dead))return h;
            }else if(pawn.IsFreeColonist && !pawn.Dead)return pawn;
        }
        return null;
    }

    protected override void Tick()
    {
        base.Tick();
        if(due<0 || Find.TickManager.TicksGame<due)return;
        due=-1;
        if(!HasMap || !ThreatsAllowed || scavengers==null || scavengers.defeated ||
           !scavengers.HostileTo(Faction.OfPlayer) || Survivor() is not {} survivor)return;
        var map=Map;
        if(!CellFinder.TryFindRandomEdgeCellWith(c=>c.Standable(map) && !c.Fogged(map) &&
           map.reachability.CanReach(c,survivor,Verse.AI.PathEndMode.Touch,
               TraverseParms.For(TraverseMode.PassDoors)),map,CellFinder.EdgeRoadChance_Hostile,out var entry))return;
        var parms=IncidentParmsUtility.GetDefaultPawnGroupMakerParms(PawnGroupKindDefOf.Combat,
            new IncidentParms{target=map,faction=scavengers,points=points},true);
        parms.generateFightersOnly=true;
        parms.dontUseSingleUseRocketLaunchers=true;
        var party=PawnGroupMakerUtility.GeneratePawns(parms,false).ToList();
        if(party.Count==0)return;
        foreach(var pawn in party)
            GenSpawn.Spawn(pawn,CellFinder.RandomSpawnCellForPawnNear(entry,map),map,Rot4.Random);
        LordMaker.MakeNewLord(scavengers,new LordJob_AssaultColony(scavengers,canKidnap:true,
            canTimeoutOrFlee:true,canSteal:true),map,party);
        Find.LetterStack.ReceiveLetter("Scavengers at the crash site",
            $"A group from {scavengers.Name} has reached the crash site. They are moving in on the survivors.",
            LetterDefOf.ThreatBig,party[0],scavengers);
        Find.TickManager.slower.SignalForceNormalSpeed();
    }

    public override bool ShouldRemoveMapNow(out bool alsoRemoveWorldObject)
    {
        alsoRemoveWorldObject=false;
        if(!HasMap || opened<0 || Find.TickManager.TicksGame-opened<60000 ||
           Map.mapPawns.AnyPawnBlockingMapRemoval || Survivor()!=null ||
           TransporterUtility.IncomingTransporterPreventingMapRemoval(Map))return false;
        if(ModsConfig.OdysseyActive && Map.listerThings.AnyThingWithDef(ThingDefOf.GravAnchor))return false;
        foreach(var pocket in Find.World.pocketMaps)
            if(pocket.sourceMap==Map && pocket.Map.mapPawns.AnyPawnBlockingMapRemoval)return false;
        alsoRemoveWorldObject=true;
        return true;
    }
}
