using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    IntVec3 Offshore=>new IntVec3(h.Border+5,0,map.Center.z);
    IntVec3 ShorePad=>new IntVec3(27,0,map.Center.z);
    void SetupCoastEntry()
    {
        if(!reloaded){
            var zone=new IntVec3(17,0,map.Center.z);
            Flat(zone,33,27);
            foreach(var c in CellRect.CenteredOn(zone,33,27)){
                foreach(var t in c.GetThingList(map).ToList())if(t is Filth)t.Destroy(DestroyMode.Vanish);
                if(c.x<=20)map.terrainGrid.SetTerrain(c,TerrainDefOf.WaterDeep);
            }
            h=Make("Kestrel",ShorePad,Rot4.East);
            Crew(h,"pilot");Crew(h,"gunner",true);
            Check(h.Fit(1,Add(h,ThingDef.Named("LS_Salvo"))),"fit pod for coastal arrival");
            if(!CE)Check(h.ChooseAmmo(1,ThingDef.Named("Shell_HighExplosive")),"select legacy rocket supply");
            Supply(h,1,2);
            PrimeTestGun(h,1);
            h.DeSpawn();
            Traverse.Create(h).Field("IncomingFacing").SetValue(Rot4.East);
            AccessTools.Method(typeof(Helicopter),"EnterAirspace").Invoke(h,new object[]{map});
            Check(Find.Selector.IsSelected(h),"camera follows the aircraft over water");
        }else h=map.listerThings.AllThings.OfType<Helicopter>().Single();
        Write($"COAST  requested={Offshore} grid={h.Position} shadow={h.GroundCenter} rotor={h.DrawPos}");
        Check(h.Spawned && h.HoverReady && h.Position==Offshore && h.GroundCenter.ToIntVec3()==Offshore,
            "hover, impact cell and shadow agree over deep water");
        Check(h.CustomRectForSelector.Value.Contains(h.DrawPos.ToIntVec3()),"raised aircraft can be selected");
        Check(Offshore.GetThingList(map).Count(t=>t==h)==1 && Claims.ClaimedBy(Offshore)==null,
            "single aircraft in the correct grid with no ground claim");
        Check(Offshore.GetTerrain(map)==TerrainDefOf.WaterDeep && !h.CanSetDown(Offshore,Rot4.East),
            "flying preserves the sea and does not permit a water landing");
        Check(h.AllPawnsAboard.Count==2 && h.GunAt(1).Weapon.def.defName=="LS_Salvo","crew and rocket pod remain aboard");
        CheckAircraftRounds(h,1,2);
        if(!CE)Check(h.GunAt(1).Cartridge==ThingDef.Named("Shell_HighExplosive") &&
            Magazine(h,1).Loaded==h.GunAt(1).Cartridge && Magazine(h,1).Left==2,
            "legacy HE selection and loaded rockets survive airborne arrival and save");
        if(reloaded)Check(h.FlyTo(ShorePad),"leave the offshore hover after loading");
    }
    void RunCoastEntry(int elapsed)
    {
        if(!reloaded){
            if(elapsed>80){Check(h.Position==Offshore,"stays at the entry point");Reload();}
            return;
        }
        if(!h.HoverReady)return;
        Check(h.Position==ShorePad && !Offshore.GetThingList(map).Contains(h),"no duplicate offshore after flying inland");
        End("COMPLETE");
    }
}
