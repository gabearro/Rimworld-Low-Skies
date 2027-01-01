using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LowSkies;
using Vehicles;
using RimWorld;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    readonly List<Helicopter> rangeFleet=new();
    readonly Dictionary<Helicopter,IntVec3> targets=new();
    readonly Dictionary<Helicopter,int> issuedRounds=new();
    readonly Dictionary<Helicopter,ThingDef> cartridgeTypes=new();
    readonly Dictionary<Helicopter,int> fireAtTick=new();
    int nextRangeLog;
    int Units(Helicopter craft,ThingDef def)
    {
        if(def==null)return -1;
        var feed=Magazine(craft,0);
        return (feed.Loaded==def?feed.Left:0)+craft.inventory.innerContainer.TotalStackCountOfDef(def)*feed.UnitsPerItem;
    }
    void SetupMountRange()
    {
        TraceHits();
        Write($"RANGE MAP  seed={Find.World.info.seedString} tile={map.Tile}");
        Pawn hidden=null;
        if(run.Contains("sleeper")){
            var landingLane=map.Center+new IntVec3(34,0,27);
            var ruin=GenRadial.RadialCellsAround(landingLane,10,true).First(c=>c.Standable(map) && c.GetFirstPawn(map)==null);
            hidden=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("Mech_Lancer"),Faction.OfMechanoids);
            GenSpawn.Spawn(hidden,ruin,map);
            hidden.mindState.Active=false;
            Check(hidden.Spawned && !map.mapPawns.AllPawnsSpawned.Contains(hidden) && ruin.GetThingList(map).Contains(hidden),
                "reproduced a hostile in the cell grid missing from the active pawn list");
        }
        var names=new[]{"Gun_BeamGraser","Gun_Incinerator","Weapon_GrenadeFrag","Weapon_GrenadeEMP",
            "Weapon_GrenadeMolotov","VWE_Gun_ChargeRocketLauncher","RTMI_Gun_Autocannon",
            "Eccentric_Gun_E15CR","CE_FlareGun","Gun_AssaultRifle_Unique","Bow_Great_Unique","Bow_Great","Gun_ChainShotgun"};
        var choices=names.Select(DefDatabase<ThingDef>.GetNamedSilentFail)
            .Where(d=>d!=null && d.IsRangedWeapon && d.Verbs.Any(v=>!v.IsMeleeAttack && !IsSpent(v.verbClass))).Take(10).ToList();
        if(run.Contains("beamonly"))choices.RemoveAll(d=>d.defName!="Gun_BeamGraser" && d.defName!="Gun_Incinerator");
        for(int i=0;i<choices.Count;i++){
            int side=i<5?1:-1;
            var def=choices[i];
            var pad=map.Center+new IntVec3(34*(i%5-2),0,side*27);
            Flat(pad+new IntVec3(0,0,side*17),28,60);
            var heli=Make(i==0?"Kestrel":"Lantern",pad);
            if(i==0)h=heli;
            Crew(heli,"pilot");Crew(heli,"gunner",true);
            var item=MakeEquipment(def);
            Check(heli.inventory.innerContainer.TryAdd(item,false) && heli.Fit(0,item),"fit "+def.defName);
            var gun=heli.Context(0).Gun;
            var rounds=Ballistics.Current.Choices(gun).ToList();
            var feed=Magazine(heli,0);
            if(feed.Cartridge!=null){
                var type=feed.Cartridge;
                if(feed.Left==0 && rounds.Count>1 && run.Contains("alternate"))type=rounds[1];
                Check(heli.ChooseAmmo(0,type),"select supported "+type.defName+" for "+def.defName);
                int added=Math.Min(type.stackLimit,Math.Max(3,Math.Min(12,feed.Capacity)));
                Add(heli,type,added);
            }
            feed=Magazine(heli,0);
            if(feed.Explosive || feed.Native || feed.Projectile?.projectile?.flyOverhead==true)
                Check(feed.ManualOnly,"explicit order required for "+def.defName);
            cartridgeTypes[heli]=feed.Cartridge;
            issuedRounds[heli]=Units(heli,feed.Cartridge);
            int distance=(int)Math.Min(Math.Floor(gun.Range),Math.Max(28,gun.Minimum+3));
            targets[heli]=new IntVec3(0,0,side*distance);
            Write($"RANGE  {def} range={gun.Minimum}-{gun.Range} distance={distance} explosive={feed.BlastRadius} speed={feed.Projectile?.projectile?.speed} {feed.Summary} native={feed.Native}");
            Check((feed.CanLoad || feed.CanFire) && heli.Lift(),"begin flight with "+def.defName);
            rangeFleet.Add(heli);
        }
        HoldBystanders();
        if(hidden!=null)Check(!hidden.Spawned,"inactive defender left the range without being moved to the fourth pad");
        if(!run.Contains("wild"))Check(!map.listerThings.AllThings.OfType<Pawn>().Any(p=>
            p.Spawned && !p.Dead && p.HostileTo(Faction.OfPlayer)),"no hidden defenders relocated to the flight line");
        Check(rangeFleet.Count>0,"flight range populated");
        CameraAt(h.Position+IntVec3.North*7,16f);
        phase=1;
    }
    void RunMountRange(int elapsed)
    {
        if(phase==1 && rangeFleet.All(c=>c.HoverReady)){
            foreach(var craft in rangeFleet){
                var gun=craft.Context(0).Gun;
                Write($"STATION  {craft.ThingID} {craft.Position} {gun.WeaponDef} controls={craft.GetStatValue(VehicleStatDefOf.FlightControl)} pilot={craft.GetHandler("pilot").thingOwner[0]}");
                var feed=Magazine(craft,0);
                // VF can reposition a spawned vehicle to a clear pad before hover.
                LocalTargetInfo aim=craft.Position+targets[craft];
                if(run.Contains("overwall")){
                    int step=targets[craft].z>0?1:-1;
                    int offset=Math.Max(4,Math.Abs(targets[craft].z)/3);
                    for(int x=-4;x<=4;x++){
                        var c=craft.Position+new IntVec3(x,0,offset*step);
                        GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall,ThingDefOf.Steel),c,map);
                        map.roofGrid.SetRoof(c,RoofDefOf.RoofConstructed);
                    }
                    Check(!GenSight.LineOfSight(craft.Position,aim.Cell,map),"ground line blocked in native range "+gun.WeaponDef);
                }
                if(!craft.OrderFire(FireGroup.Mounts,aim)){
                    var state=Traverse.Create(craft);
                    var cell=aim.Cell;
                    Write($"DECLINED  {gun.WeaponDef} position={craft.Position} at={cell} target={craft.TargetAllowed(aim,true)} combat={craft.CombatReady} shooter={craft.CanShoot(0)} " +
                        $"manual={feed.ManualOnly} ready={feed.CanFire} reload={feed.CanLoad} sight={state.Method("InSight",gun,aim,0).GetValue<bool>()} clear={state.Method("BlastClear",aim,feed).GetValue<bool>()} " +
                        $"range={gun.Minimum}-{gun.Range} roof={cell.Roofed(map)} fog={cell.Fogged(map)} items={string.Join(",",cell.GetThingList(map))} crew={craft.Context(0).Shooter} {feed.Summary}");
                    throw new InvalidOperationException("order declined "+gun.WeaponDef);
                }
                Check(true,"manual fire accepted "+gun.WeaponDef);
            }
            phase=2;nextRangeLog=elapsed+400;
        }
        if(phase!=2)return;
        foreach(var craft in rangeFleet){
            var station=craft.GunAt(0);
            if(!craft.HoverReady){
                var controls=craft.GetStatValue(VehicleStatDefOf.FlightControl);
                var parts=string.Join(" ",new[]{"Power","Mast","Controls"}.Select(k=>k+"="+craft.statHandler.GetComponent(k)?.HealthPercent));
                Write($"OFF RANGE  {craft.ThingID} mode={craft.Mode} fault={craft.LastEmergency} {station.Weapon} control={controls} parts={parts}");
                if(craft.LastEmergency!=FlightFault.None)throw new InvalidOperationException("flight emergency on "+craft.ThingID);
            }
            if(station.Shots>0 && !fireAtTick.ContainsKey(craft)){
                fireAtTick[craft]=elapsed;
                var type=cartridgeTypes[craft];
                var gun=craft.Context(0).Gun;
                Check(station.Weapon!=null && !station.Weapon.Destroyed &&
                    craft.inventory.innerContainer.Contains(station.Weapon),"fired with gun retained "+gun.WeaponDef);
                if(type!=null)Check(Units(craft,type)+station.Shots*Magazine(craft,0).PerShot==issuedRounds[craft],
                    "actual shot and remaining rounds reconcile "+gun.WeaponDef);
                if(craft==h)Capture("first");
            }
        }
        if(elapsed>1600 && fireAtTick.Count<rangeFleet.Count)throw new InvalidOperationException("incomplete range");
        if(elapsed>nextRangeLog){
            nextRangeLog=elapsed+400;
            foreach(var craft in rangeFleet.Where(c=>!fireAtTick.ContainsKey(c)))
                Write("WAITING  "+craft.GunAt(0).Weapon.def+" "+craft.GunAt(0).Phase+" "+craft.GunAt(0).Remaining+" "+Magazine(craft,0).Summary);
        }
        if(fireAtTick.Count!=rangeFleet.Count || elapsed-fireAtTick.Values.Max()<180)return;
        foreach(var craft in rangeFleet){
            var type=cartridgeTypes[craft];
            var gun=craft.Context(0).Gun;
            Check(craft.HoverReady && craft.GunAt(0).Shots>0 && (type==null ||
                Units(craft,type)+craft.GunAt(0).Shots*Magazine(craft,0).PerShot==issuedRounds[craft]),
                "full burst accounted for "+gun.WeaponDef);
            craft.HoldFire();
        }
        End("COMPLETE");
    }
}
