using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace LowSkies;

// A node describes a single, permanently installed rail until VF removes or
// replaces it. The shared definition never holds state for a particular ship.
// VF already stores the paid node keys and replays UnlockOnLoad during Scribe.
public sealed class HardpointUpgrade : Upgrade
{
    public ThingDef weapon;
    public int slot;
    public override bool UnlockOnLoad=>true;
    public override IEnumerable<string> ConfigErrors {
        get {
            if(weapon?.GetModExtension<AircraftWeapon>()==null)yield return "Expected an aircraft weapon profile.";
            if(slot<0 || slot>1)yield return "Invalid hardpoint number.";
        }
    }
    // VF 1.7 measures and draws node.description for both the hover and
    // selected cards. UpgradeDescription is not displayed on these cards.
    // The text is shared by every aircraft, just like the active ammo rules.
    private string baseText,lastSupply,caption;
    internal void RefreshDescription(UpgradeNode node)
    {
        if(weapon?.GetModExtension<AircraftWeapon>() is not {} spec)return;
        var supply=Ballistics.Unavailable?null:Ballistics.Current.SupplyFor(spec);
        if(node.description==caption && lastSupply==supply)return;
        if(node.description!=caption)baseText=node.description;
        lastSupply=supply;
        // Leave the bottom line clear for VF's Upgrade/Remove button.
        caption=(supply==null?baseText:baseText+"\n\nAmmo   "+supply)+"\n";
        node.description=caption;
    }
    public override void Unlock(VehiclePawn vehicle,bool unlockingPostLoad)
    {
        if(vehicle is Helicopter h && h.ValidRail(this))h.InstallRail(slot,weapon,unlockingPostLoad);
    }
    public override void Refund(VehiclePawn vehicle)
    {
        if(vehicle is Helicopter h && h.InstalledGun(slot)==weapon)h.InstallRail(slot,null,false);
    }
}

public sealed partial class Helicopter
{
    // Equipment installed by VF has a definition, never a cargo Thing. This
    // keeps it out of unloading, caravan splitting, trading and salvage.
    private ThingDef[] fixedGuns;
    public ThingDef InstalledGun(int slot)=>slot>=0 && slot<(fixedGuns?.Length??0)?fixedGuns[slot]:null;
    internal bool ValidRail(HardpointUpgrade rail)=>rail.slot>=0 && rail.slot<MountCount &&
        rail.weapon?.GetModExtension<AircraftWeapon>()!=null && rail.weapon.BaseMass<=Spec.maxGunMass+.001f;
    internal void InstallRail(int slot,ThingDef weapon,bool restoring)
    {
        if(!restoring){ReleaseMagazine(slot);SetMountAutomatic(slot,false);}
        fixedGuns??=new ThingDef[MountCount];
        fixedGuns[slot]=weapon;
        if(restoring)return; // Saved ammunition, targets, bursts and timers belong to this gun.
        var s=GunAt(slot);
        // Fitting over an old item only releases its mount. Its owner is still
        // the aircraft inventory, including any loaded CE magazine.
        s.fitted=null;
        s.cartridge=null;
        s.Forget();
        s.StopReload();
        s.checkedWeapon=false;
        s.lastShot=-100;
        s.due=s.scanAt=0;
        Synchronize(slot);
        InitialQuota(slot);
    }
    internal string RailProblem(HardpointUpgrade rail)
    {
        if(!ValidRail(rail))return "This weapon does not fit this hardpoint.";
        // A replacement restores the previous weight on the same rail.
        // Loose weapons remain on board, so only a paid upgrade earns credit.
        float change=rail.weapon.BaseMass-(InstalledGun(rail.slot)?.BaseMass??0f);
        if(change<=0)return null;
        float excess=MassUtility.InventoryMass(this)+change-GetStatValue(VehicleStatDefOf.CargoCapacity);
        return excess>.001f?$"Unload at least {Mathf.Ceil(excess*10f)/10f:0.#} kg first. A loose gun will stay in cargo.":null;
    }

    internal string HardpointName(int i)=>MountCount==1?"Hardpoint":i==0?"Left hardpoint":"Right hardpoint";
    internal bool ShowCustomize()
    {
        if(!Spawned || Airborne || CompVehicleLauncher.inFlight || Faction!=Faction.OfPlayer)return false;
        Find.Selector.ClearSelection();
        Find.Selector.Select(this);
        return InspectPaneUtility.OpenTab(typeof(ITab_Vehicle_Upgrades)) is ITab_Vehicle_Upgrades;
    }
}

// Add group headings behind VF's native buttons and info card. VF alone
// handles selection, research locks, construction orders and refunds.
[HarmonyPatch(typeof(ITab_Vehicle_Upgrades),"DrawUpgradeNodes")]
internal static class HardpointCaptions
{
    static void Prefix(VehiclePawn ___openedFor)
    {
        if(___openedFor is not Helicopter h || Event.current.type!=EventType.Repaint)return;
        var font=Text.Font;
        var anchor=Text.Anchor;
        var color=GUI.color;
        try{
            Text.Font=GameFont.Small;
            Text.Anchor=TextAnchor.MiddleCenter;
            var grid=ITab_Vehicle_Upgrades.GridSpacing;
            var start=ITab_Vehicle_Upgrades.GridOrigin-grid/2f+new Vector2(0f,20f);
            float Center(int col)=>start.x+grid.x*col;
            float Row(int row)=>start.y+grid.y*row;
            GUI.color=SkyUI.Amber;
            Widgets.Label(new Rect(Center(8)-144,Row(6)-81,288,26),"Airframe");
            for(int i=0;i<h.MountCount;i++){
                int y=h.MountCount==1?11:6+10*i;
                Widgets.Label(new Rect(Center(31)-202,Row(y)-81,404,26),h.HardpointName(i));
            }
            GUI.color=new Color(1f,1f,1f,.18f);
            Widgets.DrawBoxSolid(new Rect(Center(18),Row(6)-77,1,Row(16)-Row(6)+150),GUI.color);
            Text.Font=GameFont.Tiny;
            foreach(var n in h.CompUpgradeTree.Props.def.nodes){
                if(n.hidden || n.upgrades==null || n.upgrades.Count==0 || n.upgrades[0] is not HardpointUpgrade rail)continue;
                rail.RefreshDescription(n);
                var cell=n.GridCoordinate;
                GUI.color=h.CompUpgradeTree.NodeUnlocked(n)?SkyUI.Sea:h.CompUpgradeTree.PrerequisitesMet(n)?Color.white:SkyUI.Muted;
                string name=rail.weapon.label;
                int blank=name.IndexOf(' ');
                Widgets.Label(new Rect(Center(cell.x)-56,Row(cell.z)+42,112,23),blank>0?name.Substring(0,blank):name);
                Widgets.Label(new Rect(Center(cell.x)-56,Row(cell.z)+61,112,23),rail.weapon.BaseMass.ToString("0.#")+" kg");
            }
        }
        finally{GUI.color=color;Text.Font=font;Text.Anchor=anchor;}
    }
}
