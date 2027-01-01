using System;
using System.Collections.Generic;
using System.Linq;
using LowSkies;
using RimWorld;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    void WeaponCatalogue()
    {
        int count=0;
        foreach(var d in DefDatabase<ThingDef>.AllDefsListForReading.Where(def=>def.IsRangedWeapon).OrderBy(def=>def.defName)){
            var list=d.Verbs.Where(v=>!v.IsMeleeAttack).ToList();
            var classes=string.Join(",",d.comps?.Select(p=>p.compClass?.Name)??Enumerable.Empty<string>());
            foreach(var v in list) {
                var ancestry=new List<string>();
                for(var t=v.verbClass;t!=null && t!=typeof(Verb);t=t.BaseType)ancestry.Add(t.Name);
                Write(string.Join("\t",new[]{"WEAPON",d.defName,d.modContentPack?.Name,d.thingClass.Name,d.destroyOnDrop?"intrinsic":"carried",
                    d.stackLimit.ToString(),d.BaseMass.ToString(),string.Join("/",ancestry),v.defaultProjectile?.defName??"-",
                    v.defaultProjectile?.thingClass?.Name??"-",v.defaultProjectile?.projectile?.GetType().Name??"-",
                    v.beamDamageDef?.defName??"-",v.range.ToString(),v.minRange.ToString(),v.isPrimary?"primary":"other",
                    v.violent?"violent":"utility",v.Ranged?"ranged":"short",classes}));
            }
            count++;
        }
        Check(count>10,"read ranged weapons and their firing verbs");
        End("COMPLETE");
    }
}
