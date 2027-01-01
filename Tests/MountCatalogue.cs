using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LowSkies;
using RimWorld;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    static bool IsSpent(Type t)
    {
        for(;t!=null;t=t.BaseType)
            if(t==typeof(Verb_ShootOneUse) || t==typeof(Verb_LaunchProjectileStaticOneUse) ||
               t.FullName=="CombatExtended.Verb_ShootCEOneUse")return true;
        return false;
    }
    static Thing MakeEquipment(ThingDef d)
    {
        var item=ThingMaker.MakeThing(d,d.MadeFromStuff?GenStuff.DefaultStuffFor(d):null);
        item.stackCount=1;
        return item;
    }
    // Query the live weapon separately from Low Skies. Use reflection so
    // this same test assembly works in an installation without CE.
    static HashSet<ThingDef> ExpectedAmmo(Thing gun)
    {
        var choices=new HashSet<ThingDef>();
        if(gun is not ThingWithComps with)return choices;
        var comp=with.AllComps.FirstOrDefault(x=>x.GetType().GetProperty("CurAmmoSet")!=null);
        if(comp==null || !(bool)Traverse.Create(comp).Property("UseAmmo").GetValue())return choices;
        object current=Traverse.Create(comp).Property("CurAmmoSet").GetValue();
        var sets=comp.GetType().GetProperty("UsableAmmoSets")?.GetValue(comp) as IEnumerable;
        foreach(var set in sets??new object[]{current}){
            var links=Traverse.Create(set).Field("ammoTypes").GetValue() as IEnumerable;
            if(links==null)continue;
            var props=gun.def.Verbs.FirstOrDefault(v=>v.isPrimary && !v.IsMeleeAttack);
            var excluded=props?.GetType().GetField("disallowedProjectileDefs")?.GetValue(props) as IList;
            foreach(var pair in links){
                var data=Traverse.Create(pair);
                if(excluded?.Contains(data.Field("projectile").GetValue())==true)continue;
                choices.Add((ThingDef)data.Field("ammo").GetValue());
            }
        }
        return choices;
    }
    void InspectMounts()
    {
        Flat(origin,70,44);
        var fleet=new List<Helicopter>();
        string[] names={"Kestrel","Shrike","Lantern","Gannet","Trestle"};
        for(int i=0;i<names.Length;i++)fleet.Add(Make(names[i],Relative(i*11-21,0)));
        h=fleet[0];
        int eligible=0,unfit=0,types=0,fits=0;
        var failed=new List<string>();
        foreach(var d in DefDatabase<ThingDef>.AllDefsListForReading.Where(def=>def.IsRangedWeapon &&
            !def.destroyOnDrop).OrderBy(def=>def.defName)){
            var useful=d.Verbs.Any(v=>!v.IsMeleeAttack && !IsSpent(v.verbClass));
            string key=d.defName;
            try{
                var item=MakeEquipment(d);
                // Optional, local-only compatibility table for the tested profile.
                var row=new List<string>{key,d.LabelCap,d.modContentPack?.Name??"Unknown",useful?"Reusable":"Single-use",
                    item.GetStatValue(StatDefOf.Mass).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)};
                foreach(var craft in fleet){
                    var inv=craft.inventory.innerContainer;
                    if(!inv.TryAdd(item,false))throw new Exception("add to hold");
                    bool accepted=craft.Fit(0,item);
                    if(accepted!=useful)throw new Exception("eligibility "+(craft.FitProblem(0,item)??"allowed"));
                    if(useful){
                        var context=craft.Context(0);
                        if(context.Gun?.Weapon!=item)throw new Exception("different weapon");
                        if(craft==h){
                            if(h.Fit(1,item) || h.ChooseAmmo(0,ThingDefOf.Steel))throw new Exception("duplicate or unrelated round accepted");
                            var expected=ExpectedAmmo(item);
                            var choices=Ballistics.Current.Choices(context.Gun).ToList();
                            if(choices.Count!=expected.Count || !expected.SetEquals(choices))
                                throw new Exception("expected "+expected.Count+", offered "+choices.Count);
                            var feed=Magazine(h,0);
                            if(!feed.Native && feed.Projectile==null)throw new Exception("no firing path");
                            Write("ELIGIBLE  "+key+"  kg="+item.GetStatValue(StatDefOf.Mass)+
                                " ammo="+choices.Count+" capacity="+feed.Capacity+" units="+feed.UnitsPerItem+
                                " shot="+feed.PerShot+" left="+feed.Left+" manual="+feed.ManualOnly+
                                " projectile="+(feed.Projectile?.defName??"native"));
                            row.Add(feed.Capacity.ToString());
                            row.Add(feed.ManualOnly?"Manual":"Standard");
                            foreach(var option in choices){
                                if(!h.ChooseAmmo(0,option))throw new Exception("not selectable "+option);
                                var selected=Magazine(h,0);
                                if(selected.Cartridge!=option || selected.Projectile==null || h.GunAt(0).Cartridge!=option)
                                    throw new Exception("wrong selected type "+option);
                                if(selected.Cartridge!=selected.Loaded && selected.Reserve==0 && selected.CanFire)
                                    throw new Exception("dry selected feed could fire");
                                row.Add(option.defName+"|"+option.LabelCap+"|"+(selected.ManualOnly?"M":"A"));
                                types++;
                            }
                            if(!h.ChooseAmmo(0,null))throw new Exception("clear selection");
                            eligible++;
                        }
                        if(!craft.Fit(0,null) || craft.GunAt(0).Cartridge!=null)throw new Exception("unfit");
                        fits++;
                    }else if(craft==h)unfit++;
                    if(item.Destroyed || item.stackCount!=1 || !inv.Remove(item))throw new Exception("ownership");
                }
                item.Destroy();
                if(run.Contains("table"))Write("WEAPONROW\t"+string.Join("\t",row.Select(part=>part.Replace('\t',' ').Replace('\n',' ').Replace('\r',' '))));
                Check(true,(useful?"fit and remove on all five ":"refuse single use on all five ")+key);
            }
            catch(Exception e){
                failed.Add(key);
                Write("MISMATCH  "+key+" "+e.GetType().Name+" "+e.Message+" "+(e.StackTrace??"").Split('\n').FirstOrDefault());
                foreach(var craft in fleet)craft.Fit(0,null);
            }
        }
        Write("CATALOGUE  reusable="+eligible+" singleUse="+unfit+" fits="+fits+" ammoChoices="+types+" failed="+failed.Count);
        Check(eligible>10 && unfit>=2 && fits==eligible*5 && (!Ammo || types>30),"all airframes and weapon-specific ammo");
        Check(failed.Count==0,"all gun definitions handled "+string.Join(", ",failed));
        End("COMPLETE");
    }
}
