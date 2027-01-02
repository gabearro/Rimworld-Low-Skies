using System.Linq;
using LowSkies;
using RimWorld;
using Verse;

namespace SkyTest;

public sealed partial class Bench
{
    int leftBefore,rightBefore;

    void SetupSplitFire()
    {
        Flat(origin,70,70);HoldBystanders();
        h=Make("Kestrel",origin);
        bool fitted=run.Contains("fitted");
        if(!fitted)FinishTech(projects[System.Array.IndexOf(kits,"Kestrel")]);
        for(int i=0;i<2;i++){
            if(fitted)Check(h.Fit(i,Add(h,ThingDef.Named("Gun_AssaultRifle"))),"fit rifle "+i);
            else InstallGun(h,i,"Belt");
        }
        Crew(h,"pilot");Crew(h,"gunner",true);
        for(int i=0;i<2;i++){Supply(h,i,45);PrimeTestGun(h,i);}
        Check(h.Lift(),"take off with matching guns");
        phase=1;
    }

    void RunSplitFire()
    {
        if(!h.HoverReady)return;
        var clock=Find.TickManager;
        clock.CurTimeSpeed=TimeSpeed.Paused;
        var left=h.GunAt(0);var right=h.GunAt(1);
        bool Both(Pawn p)=>left.Target.Thing==p && right.Target.Thing==p;
        bool Separate()=>left.Target.HasThing && right.Target.HasThing && left.Target.Thing!=right.Target.Thing;
        if(phase==1){
            ShowActions(h);
            herdAnimal=RangeAnimal(12,5,null,MentalStateDefOf.ManhunterPermanent);
            packAnimal=RangeAnimal(-15,8,null,MentalStateDefOf.ManhunterPermanent);
            RangeAnimal(0,-9,Faction.OfPlayer);
            var covered=RangeAnimal(-8,-4,null,MentalStateDefOf.ManhunterPermanent);
            map.roofGrid.SetRoof(covered.Position,RoofDefOf.RoofConstructed);
            foreach(var card in Cards)card.turret.SubGizmos.Last().onClick();
            Check(Cards.Length==2 && Cards.All(c=>c.turret.AutoTarget),"two independent VF toggles enabled");
            clock.DoSingleTick();
            Write($"TARGETS  left={left.Target.Thing} right={right.Target.Thing}");
            Check(!left.Manual && !right.Manual && left.Target.Thing==herdAnimal && right.Target.Thing==packAnimal,
                "choose separate, nearest visible hostiles over livestock and a closer roofed threat");
            GizmoTarget(h,"Mount fire",herdAnimal);
            clock.DoSingleTick();
            Check(Both(herdAnimal) && left.Manual && right.Manual,"paired order overrides automatic separation");
            Cards[1].turret.SetTarget(packAnimal);
            Check(left.Target.Thing==herdAnimal && right.Target.Thing==packAnimal && left.Manual && right.Manual,
                "right gun can be redirected alone");
            Cards[0].turret.SetTarget(LocalTargetInfo.Invalid);
            map.roofGrid.SetRoof(herdAnimal.Position,RoofDefOf.RoofConstructed);
            checkpoint=clock.TicksGame;phase=2;
        }
        for(int i=0;i<15;i++){
            // Keep the same two threats standing while we move the roof.
            // Restore the game's setting after each simulation tick. The last
            // phase requires fresh shots with ordinary damage enabled.
            bool damage=DebugSettings.enableDamage;
            try{
                if(phase<6)DebugSettings.enableDamage=false;
                clock.DoSingleTick();
            }finally{DebugSettings.enableDamage=damage;}
            int age=clock.TicksGame-checkpoint;
            if(phase==2 && (Both(packAnimal) || age>300)){
                Check(Both(packAnimal) && !left.Manual && right.Manual,"share the only clear target with a directed gun");
                map.roofGrid.SetRoof(herdAnimal.Position,null);
                phase=3;
            }
            if(phase==3 && (Separate() || age>600)){
                Write($"REOPEN  left={left.Target.Thing} right={right.Target.Thing} directed={right.Manual} shots={left.Shots}/{right.Shots} downed={packAnimal.Downed} dead={packAnimal.Dead}");
                Check(left.Target.Thing==herdAnimal && !left.Manual && right.Target.Thing==packAnimal && right.Manual,
                    "automatic gun finds the reopened shot without changing the other gun's order");
                Cards[1].turret.SetTarget(LocalTargetInfo.Invalid);
                map.roofGrid.SetRoof(packAnimal.Position,RoofDefOf.RoofConstructed);
                phase=4;
            }
            if(phase==4 && (Both(herdAnimal) || age>900)){
                Check(Both(herdAnimal) && !left.Manual && !right.Manual,"two automatic guns share the only opening");
                map.roofGrid.SetRoof(packAnimal.Position,null);
                phase=5;
            }
            if(phase==5 && (Separate() || age>1400)){
                Check(Separate() && !left.Manual && !right.Manual,"both automatic guns cover separate threats again");
                leftBefore=left.Shots;rightBefore=right.Shots;
                phase=6;
            }
            if(phase==6 && (left.Shots>leftBefore && right.Shots>rightBefore || age>1950)){
                Check(damage && left.Shots>leftBefore && right.Shots>rightBefore,"both barrels fire with damage enabled");
                h.HoldFire();
                Check(!left.Target.IsValid && !right.Target.IsValid && !h.Automatic(FireGroup.Mounts),
                    "cease fire clears both orders and toggles");
                End("COMPLETE");return;
            }
        }
    }
}
