using System;
using System.Collections;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using UnityEngine;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    // Synthetic edge cases run on one throwaway quicktest map. The
    // installed mods, user settings and save files are never altered.
    void CheckChargePacks()
    {
        Flat(origin,64,64);
        h=Make("Lantern",origin);
        Crew(h,"pilot");Crew(h,"gunner",true);
        var gun=(ThingWithComps)Add(h,ThingDef.Named("Gun_AssaultRifle"));
        var adapter=Ballistics.Current;
        bool ShootOne()=>adapter.Fire(h.Context(0),Magazine(h,0),Relative(0,14),
            origin.ToVector3Shifted()+new Vector3(.7f,3.8f,1f));
        if(run.Contains("calibers")){
            CheckCalibers(gun,ShootOne);
            End("COMPLETE");
            return;
        }
        if(!CE){
            var pack=new CompApparelReloadable{parent=gun};
            var settings=new CompProperties_ApparelReloadable{
                maxCharges=1,destroyOnEmpty=true,ammoDef=ThingDefOf.Steel,ammoCountPerCharge=2};
            pack.Initialize(settings);
            gun.AllComps.Add(pack);
            AccessTools.Field(typeof(CompApparelVerbOwner_Charged),"remainingCharges").SetValue(pack,1);
            Check(!h.Fit(0,gun),"refuse a charged primary that destroys its weapon on first use");
            settings.destroyOnEmpty=false;settings.maxCharges=3;
            Check(h.Fit(0,gun) && h.ChooseAmmo(0,ThingDefOf.Steel),"reusable primary charge component fits");
            Check(ShootOne() && pack.RemainingCharges==0 && !gun.Destroyed,"consume one primary charge");
            Add(h,ThingDefOf.Steel,1);
            Check(!Magazine(h,0).CanFire && !Magazine(h,0).CanLoad,"insufficient material blocks reload");
            Add(h,ThingDefOf.Steel,4);
            Check(adapter.Reload(h.Context(0),Magazine(h,0)) && pack.RemainingCharges==2 &&
                Loose(ThingDefOf.Steel)==1,"replenish two charges and retain the extra item");
            Check(ShootOne() && pack.RemainingCharges==1 && Loose(ThingDefOf.Steel)==1,
                "firing draws from charges only");
            Check(SupplyRow(NewSupply(h),ThingDefOf.Steel).Field("Aboard").GetValue<int>()==3,
                "one remaining charge and one loose item count as three reload materials");
        }
        else{
            Check(Ammo && h.Fit(0,gun),"fit a real CE magazine");
            var list=adapter.Choices(h.Context(0).Gun).Take(3).ToArray();
            Check(list.Length==3,"three compatible test rounds");
            var a=list[0];var b=list[1];var fragment=list[2];
            // Temporarily model a pack worth four shots and an optional
            // loose-round definition. Restore the original fields in finally.
            var size=AccessTools.Field(a.GetType(),"ammoCount");
            var rest=AccessTools.Field(a.GetType(),"partialUnloadAmmoDef");
            var oldSize=size.GetValue(a);
            var oldPart=rest.GetValue(a);
            try{
                size.SetValue(a,4);
                rest.SetValue(a,null);
                Add(h,a,3);Add(h,b,2);
                Check(h.ChooseAmmo(0,a) && adapter.Reload(h.Context(0),Magazine(h,0)) &&
                    InMagazine(0,a)==12 && Loose(a)==0,"consume three packs for twelve shots");
                Check(SupplyRow(NewSupply(h),a).Field("Aboard").GetValue<int>()==3,
                    "three loaded packs count as three supply items");
                Check(ShootOne() && InMagazine(0,a)==11,"fire one unit from the third pack");
                Check(h.ChooseAmmo(0,b) && !Magazine(h,0).CanExchange && !Magazine(h,0).CanFire &&
                    !adapter.Reload(h.Context(0),Magazine(h,0)) && Loose(b)==2 && InMagazine(0,a)==11,
                    "refuse an unrepresentable partial return without spending or firing");
                Check(SupplyRow(NewSupply(h),a).Field("Aboard").GetValue<int>()==2 &&
                    SupplyRow(NewSupply(h),b).Field("Aboard").GetValue<int>()==2,
                    "credit the complete packs remaining in the old magazine while a different type is selected");
                rest.SetValue(a,fragment);
                Check(adapter.Reload(h.Context(0),Magazine(h,0)) && InMagazine(0,b)==2 && Loose(b)==0 &&
                    Loose(a)==2 && Loose(fragment)==3,"exchange returns two packs and three loose rounds");
                var plan=NewSupply(h);
                Check(SupplyRow(plan,a).Field("Aboard").GetValue<int>()==2 &&
                    SupplyRow(plan,b).Field("Aboard").GetValue<int>()==2 &&
                    SupplyRow(plan,fragment).Field("Aboard").GetValue<int>()==3,
                    "the exchanged packs, magazine and loose rounds appear on their respective sliders");
                Check(h.ChooseAmmo(0,a) && adapter.Reload(h.Context(0),Magazine(h,0)) && InMagazine(0,a)==8 &&
                    Loose(b)==2 && Loose(a)==0 && Loose(fragment)==3,"swap back and conserve the partial stack");
            }finally{
                rest.SetValue(a,oldPart);
                size.SetValue(a,oldSize);
            }
        }
        Check(h.Fit(0,null) && h.inventory.innerContainer.Contains(gun) && !gun.Destroyed,
            "original weapon stays aboard");
        End("COMPLETE");
    }

    // No CE types in the test driver's assembly references. Use the real
    // CompAmmoListUser to model a modded gun supporting two different sets.
    void CheckCalibers(ThingWithComps gun,Func<bool> shoot)
    {
        Check(Ammo,"CE ammunition active for the variable-caliber check");
        var adapter=Ballistics.Current;
        ThingComp User(ThingWithComps item)=>item.AllComps.Single(c=>c.GetType().GetProperty("CurAmmoSet")!=null);
        object Set(ThingComp c)=>Traverse.Create(c).Property("CurAmmoSet").GetValue();
        var original=User(gun);
        var other=(ThingWithComps)MakeEquipment(ThingDef.Named("Gun_Autopistol"));
        var first=Set(original);
        var second=Set(User(other));
        var rifle=ExpectedAmmo(gun);
        var pistol=ExpectedAmmo(other);
        Check(rifle.Count>1 && pistol.Count>1 && !rifle.Overlaps(pistol),"independent sets of supported rounds");
        var settings=(CompProperties)Activator.CreateInstance(AccessTools.TypeByName("CombatExtended.CompProperties_AmmoListUser"));
        var configuration=Traverse.Create(settings);
        configuration.Field("ammoSet").SetValue(first);
        configuration.Field("magazineSize").SetValue(30);
        ((IList)configuration.Field("additionalAmmoSets").GetValue()).Add(second);
        var test=(ThingComp)Activator.CreateInstance(settings.compClass);
        var index=gun.AllComps.IndexOf(original);
        test.parent=gun;
        // RimWorld 1.7 normally fills a type cache after all components
        // initialize. Replacing one in the middle preserves count and tail,
        // so the normal fast path would still return the old component.
        var cache=AccessTools.Method(typeof(ThingWithComps),"RebuildCompsByType",Type.EmptyTypes);
        bool Cached(ThingComp expected){
            var method=AccessTools.Method(typeof(ThingWithComps),"GetComp",Type.EmptyTypes,
                new[]{AccessTools.TypeByName("CombatExtended.CompAmmoUser")});
            return ReferenceEquals(method.Invoke(gun,null),expected);
        }
        gun.AllComps[index]=test;
        try{
            test.Initialize(settings);
            Write("SETS  previous ammo component cached="+Cached(original));
            cache.Invoke(gun,null);
            Check(Cached(test),"game sees the multi-caliber test component");
            Check(h.Fit(0,gun),"fit a variable-caliber weapon");
            var spec=h.Context(0).Gun;
            var options=adapter.Choices(spec).ToList();
            var expected=ExpectedAmmo(gun);
            Write("SETS  initial="+first+" alternative="+second+" actual="+Set(test)+" usable="+
                string.Join(",",((IEnumerable)Traverse.Create(test).Property("UsableAmmoSets").GetValue()).Cast<object>()));
            Write("SETS  rifle="+string.Join(",",rifle)+" pistol="+string.Join(",",pistol));
            Write("SETS  expected="+string.Join(",",expected)+" actual="+string.Join(",",options));
            Check(expected.IsSupersetOf(rifle) && expected.IsSupersetOf(pistol) &&
                options.Count==expected.Count && expected.SetEquals(options),"all usable sets offered exactly once");
            var targets=DraftRows(NewSupply(h)).Select(r=>r.Field("Type").GetValue<ThingDef>()).ToList();
            Check(targets.Count==expected.Count && expected.SetEquals(targets),
                "the supply window offers each allowed caliber once");
            var a=options.First(rifle.Contains);
            var b=options.First(pistol.Contains);
            // CE's generic mode maps gun-specific initial sets to the
            // usable generic sets once a variable-caliber gun changes type.
            // Compare against the live component's links in both modes.
            var usable=(IEnumerable)Traverse.Create(test).Property("UsableAmmoSets").GetValue();
            object Link(object set,ThingDef round){
                var rows=(IEnumerable)Traverse.Create(set).Field("ammoTypes").GetValue();
                return rows.Cast<object>().FirstOrDefault(x=>Traverse.Create(x).Field("ammo").GetValue()==round);
            }
            object For(ThingDef round)=>usable.Cast<object>().First(s=>Link(s,round)!=null);
            ThingDef Projectile(object set,ThingDef round)=>Traverse.Create(Link(set,round)).Field("projectile").GetValue<ThingDef>();
            var firstUsable=For(a);
            var secondUsable=For(b);
            Add(h,a,5);Add(h,b,3);
            Check(h.ChooseAmmo(0,a) && adapter.Reload(h.Context(0),Magazine(h,0)) && shoot() &&
                InMagazine(0,a)==4 && Loose(a)==0,"fire first caliber");
            Check(h.ChooseAmmo(0,b) && Set(test)==first && InMagazine(0,a)==4 && Loose(b)==3 &&
                !Magazine(h,0).CanFire,"choosing another caliber does not move rounds early");
            Check(adapter.Reload(h.Context(0),Magazine(h,0)),"reload the second caliber");
            Write("SETS  selected="+Set(test)+" expected="+secondUsable+" projectile="+Magazine(h,0).Projectile);
            Check(Set(test)==secondUsable && InMagazine(0,b)==3 &&
                Magazine(h,0).Projectile==Projectile(secondUsable,b) && Loose(a)==4 && Loose(b)==0 &&
                shoot() && InMagazine(0,b)==2,"fire second caliber from the correct set");
            Check(h.ChooseAmmo(0,a) && adapter.Reload(h.Context(0),Magazine(h,0)) && Set(test)==firstUsable &&
                Magazine(h,0).Projectile==Projectile(firstUsable,a) && InMagazine(0,a)==4 &&
                Loose(a)==0 && Loose(b)==2,"return to first caliber without changing the balance");

            var banned=(IList)Traverse.Create(spec.Verb).Field("disallowedProjectileDefs").GetValue();
            var candidate=options.Last(pistol.Contains);
            object projectile=Projectile(For(candidate),candidate);
            Check(!banned.Contains(projectile),"alternate projectile initially allowed");
            banned.Add(projectile);
            try{
                Check(!adapter.Choices(spec).Contains(candidate) && !h.ChooseAmmo(0,candidate) &&
                    h.GunAt(0).Cartridge==a,"explicitly disallowed projectile cannot be selected");
            }finally{banned.Remove(projectile);}
            Check(adapter.Choices(spec).Contains(candidate),"allowed projectile is available again");
        }finally{
            h.Fit(0,null);
            gun.AllComps[index]=original;
            cache.Invoke(gun,null);
            other.Destroy();
        }
    }
}
