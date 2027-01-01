using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using SmashTools;
using UnityEngine;
using Vehicles;
using Vehicles.Rendering;
using Verse;
using Verse.Sound;

namespace LowSkies;

// A VF turret bound to a hardpoint for the lifetime of its command. Its
// model is the real station, not an additional weapon in the tick queue.
// VF draws the weapon, targeting and halt buttons, fire mode, auto toggle,
// reload menu button and ammunition bar. The helicopter supplies live data.
internal sealed class MountTurret : VehicleTurret
{
    private readonly Helicopter ship;
    internal readonly int Slot;
    internal readonly GunSpec Weapon;
    internal Feed Feed {get; private set;}
    private ThingDef round;
    internal ThingDef Round=>round;
    private GunSpec Partner=>ship.Airborne && ship.MountCount==2 && ship.Context(1-Slot).Gun is {} other &&
        other.Rocket==Weapon.Rocket?other:null;
    private string PairAction=>Weapon.Rocket?"Fire both rocket pods…":"Target with both mounts…";
    internal bool Paired {get; private set;}
    internal bool ShowMenu=>round!=null || Feed.Capacity>0 || Paired;
    internal MountTurret(Helicopter craft,int slot,GunSpec gun):base(craft)
    {
        ship=craft;Slot=slot;Weapon=gun;
        key="LS_Hardpoint"+slot;
        string name=gun.WeaponDef.LabelCap;
        if(!gun.Colony)name=name.Split(' ')[0];
        gizmoLabel=craft.MountCount==2?(slot==0?"L  ":"R  ")+name:name;
        def=new VehicleTurretDef {
            defName=key+"_"+gun.WeaponDef.defName,label=name,
            gizmoIconTexPath=gun.WeaponDef.graphicData?.texPath??"LowSkies/UI/Mount",
            gizmoIconScale=1f,maxRange=gun.Range,
            fireModes={new FireMode{
                label=gun.Burst>1?gun.Burst+"-round burst":"Single shot",
                texPath=gun.Burst>1?"UI/Gizmos/FireRate_Burst":"UI/Gizmos/FireRate_Single",
                shotsPerBurst=new IntRange(gun.Burst,gun.Burst),ticksBetweenShots=gun.Spacing,
                ticksBetweenBursts=new IntRange(gun.Cooldown,gun.Cooldown)
            }}
        };
        if(def.gizmoIconTexPath.NullOrEmpty())def.gizmoIconTexPath="LowSkies/UI/Mount";
    }
    public override Texture2D GizmoIcon=>Weapon.WeaponDef.uiIcon??SkyUI.Icon(Weapon.Rocket?"Rocket":"Mount");
    // A menu or reserve slider may outlive the selected gun or its owner.
    internal bool Current=>ship.OnLiveMap && !ship.Destroyed && ship.Faction==Faction.OfPlayer &&
        !Ballistics.Unavailable && !ship.Refitting && (ship.Airborne || !ship.CompVehicleLauncher.inFlight) &&
        Slot>=0 && Slot<ship.MountCount && ship.Context(Slot).Gun==Weapon;
    internal void Refresh(FiringContext shot)
    {
        Paired=Partner!=null;
        Feed=Ballistics.Current.Inspect(shot);
        round=shot.Preferred ?? Feed.Cartridge;
        if(round==null && shot.Gun.Weapon?.TryGetComp<CompChangeableProjectile>()!=null)
            round=Ballistics.Current.Choices(shot.Gun).FirstOrDefault();
        targetInfo=ship.GunAt(Slot).Target;
        shellCount=Feed.Left;
        loadedAmmo=Feed.Left>0?Feed.Loaded:null;
        savedAmmoType=round;
        def.magazineCapacity=Feed.Capacity;
        def.reloadTimer=Feed.ReloadTicks/60f;
        autoTargeting=!Weapon.Rocket && !Feed.ManualOnly;
        autoTargetingActive=ship.AutomaticAt(Slot);
    }
    public override void SwitchAutoTarget()
    {
        if(!Current || !autoTargeting)return;
        ship.SetMountAutomatic(Slot,!ship.AutomaticAt(Slot));
        autoTargetingActive=ship.AutomaticAt(Slot);
        SoundDefOf.Click.PlayOneShotOnCamera(ship.Map);
    }
    public override void SetTarget(LocalTargetInfo target)
    {
        if(!Current)return;
        if(!target.IsValid)ship.GunAt(Slot).Forget();
        else ship.TargetMountAt(Slot,target);
        targetInfo=ship.GunAt(Slot).Target;
    }
    public override void Reload(ThingDef ammoDef,bool ignoreTimer)
    {
        if(Current)Menu(Slot);
    }
    public override void TryClearChamber()
    {
        if(!Current)return;
        if(Weapon.Magazine is { MissingType:true } belt){
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "The loaded ammunition type is missing from this game. Clear this magazine without returning any rounds to cargo?",()=>{
                    if(!Current || Weapon.Magazine!=belt || !belt.MissingType || ship.GunAt(Slot).reloading)return;
                    belt.DiscardMissing();
                    ship.GunAt(Slot).Forget();
                    ship.statHandler.MarkAllDirty();
                }));
            return;
        }
        if(ship.UnloadMount(Slot))
            SoundDefOf.Artillery_ShellLoaded.PlayOneShot(new TargetInfo(ship.Position,ship.Map));
    }
    public override IEnumerable<SubGizmo> SubGizmos
    {
        get {
            if(round!=null){
                // VF's stock unloading assumes one ammunition item per shell.
                // Keep physical counts for CE charge packs and steel belts.
                string tip=(Feed.Loaded??round).LabelCap+"\n"+Feed.Summary;
                if(Feed.Left>0 && Weapon.Magazine?.MissingType!=true && Helicopter.ControlsFor(ship.Context(Slot))?.CanUnload(ship.Context(Slot))==true)
                    tip+="\nClick to return the magazine to cargo."+
                        (Weapon.Magazine?.SpentItem==true?" Only whole, unused steel can be recovered.":"");
                yield return new SubGizmo(DrawRound,()=>!ship.GunAt(Slot).reloading &&
                    Helicopter.ControlsFor(ship.Context(Slot))?.CanUnload(ship.Context(Slot))==true,TryClearChamber,tip);
            }
            if(ShowMenu){
                var menu=SubGizmo_ReloadFromInventory(this);
                // Unmetered rifles share the same paired order without pretending to reload.
                yield return round==null && Feed.Capacity<=0?
                    new SubGizmo(menu.drawGizmo,menu.canClick,menu.onClick,PairAction):menu;
            }
            yield return SubGizmo_FireMode(this);
            if(autoTargeting)yield return SubGizmo_AutoTarget(this);
        }
    }
    private void DrawRound(Rect rect)
    {
        if(loadedAmmo!=null){SubGizmo_RemoveAmmo(this).drawGizmo(rect);return;}
        var ammo=round;
        Widgets.ThingIcon(rect,ammo);
        var label=ship.inventory.innerContainer.TotalStackCountOfDef(ammo).ToString();
        var area=new Rect(rect.xMax-Text.CalcSize(label).x,rect.center.y,rect.width,rect.height);
        Widgets.Label(area,label);
    }
    internal void Target(int slot,ThingDef round)
    {
        if(round==null || slot!=Slot || !Current)return;
        int goal=ship.AmmoTarget(round);
        int limit=Math.Max(goal,AmmoSupply.TargetLimit(ship,round));
        // VF uses five-item steps. A shell, box or odd saved quantity
        // needs a single-item step so confirmation never changes it.
        float step=goal%5==0 && limit>=100 && !ship.Context(slot).Gun.Rocket?5f:1f;
        string name=round.LabelCap.ToString().Truncate(272f);
        var dialog=new Dialog_Slider(n=>name+"\nKeep "+n.ToString("N0")+" in cargo",0,limit,
            n=>{if(Current)ship.SetReserve(slot,round,n);},goal,step);
        dialog.extraBottomSpace=22f;
        Find.WindowStack.Add(dialog);
    }
    private void Menu(int slot)
    {
        var shot=ship.Context(slot);
        if(shot.Gun==null)return;
        var options=new List<FloatMenuOption>();
        var station=ship.GunAt(slot);
        foreach(var type in Ballistics.Current.Choices(shot.Gun).Distinct()){
            int count=shot.Available(type);
            var feed=Ballistics.Current.Inspect(new FiringContext(ship,shot.Gun,shot.Shooter,false,type));
            if(count<=0 && !feed.CanLoad)continue;
            bool magazine=feed.Capacity>0;
            string label=(magazine?"Reload  ":"Use  ")+type.LabelCap+"  ("+count.ToString("N0")+")";
            string reason=!magazine?null:station.reloading?"Reloading":
                !ship.CanShoot(slot)?"Needs a gunner":feed.Room<=0?"Full":
                count<feed.ItemsPerShot && !feed.CanLoad?"Not enough in cargo":!feed.CanExchange?"Finish the current charge":null;
            if(reason!=null){options.Add(new FloatMenuOption(label+"  ("+reason+")",null));continue;}
            options.Add(new FloatMenuOption(label,()=>{
                if(!Current)return;
                if(magazine?!ship.ReloadMount(slot,type):!ship.ChooseAmmo(slot,type))
                    Messages.Message("Unable to load this ammunition.",ship,MessageTypeDefOf.RejectInput);
            }));
        }
        if(Partner is {} partner)
            options.Add(new FloatMenuOption(PairAction,()=>{
                if(Current && Partner==partner)ship.TargetMount(Slot,true);
            }));
        if(round==null){
            if(Feed.Capacity>0)options.Add(new FloatMenuOption("Reload",ship.CanShoot(slot) && !station.reloading && Feed.CanLoad?
                ()=>{if(Current)ship.ReloadUnmetered(slot);}:null));
            if(options.Count>0)Find.WindowStack.Add(new FloatMenu(options));
            return;
        }
        options.Add(new FloatMenuOption("Choose ammo type…",()=>{
            if(Current)Find.WindowStack.Add(new AmmunitionWindow(ship,slot));
        }));
        options.Add(new FloatMenuOption("Ammo targets…",()=>{
            if(Current)Find.WindowStack.Add(new AmmoSupplyWindow(ship));
        }));
        Find.WindowStack.Add(new FloatMenu(options));
    }
}

// The built-in selector assumes a ground-level muzzle, a drivable cell and
// a CompVehicleTurrets queue. Only the targeting handoff is flight-specific.
internal sealed class MountGizmo : Command_TargeterCooldownAction
{
    internal readonly MountTurret Mount;
    private readonly Helicopter ship;
    internal MountGizmo(Helicopter craft,int index,GunSpec gun)
    {
        ship=craft;vehicle=craft;
        turret=Mount=new MountTurret(craft,index,gun);
        defaultLabel=Mount.gizmoLabel;
        icon=Mount.GizmoIcon;
        iconDrawScale=Mount.def.gizmoIconScale;
        targetingParams=new TargetingParameters{canTargetLocations=true};
    }
    internal void Refresh(FiringContext shot)
    {
        bool quantity=Mount.Round!=null,automatic=Mount.autoTargeting,menu=Mount.ShowMenu;
        Mount.Refresh(shot);
        if(quantity!=(Mount.Round!=null) || automatic!=Mount.autoTargeting || menu!=Mount.ShowMenu)
            cachedGizmoWidth=-1f;
        canReload=Mount.Feed.Capacity>0;
        var state=ship.GunAt(Mount.Slot);
        string supply=Mount.Feed.Summary;
        defaultDesc=ship.HardpointName(Mount.Slot)+"  ·  "+shot.Gun.WeaponDef.LabelCap+"\n"+
            (supply.NullOrEmpty()?"":supply+"\n")+(state.reloading?$"Reloading   {state.Remaining/60f:0.0} s":
            !ship.Airborne?"Fires in flight.":!ship.CanShoot(Mount.Slot)?"Needs a mount gunner.":
            shot.Gun.Rocket?"The pilot turns toward the target and fires one rocket.":
            "Tracks a target or fires one burst at a location.");
        if(Mount.Paired)defaultDesc+="\nPaired fire is available from the reload menu.";
        Disabled=false;disabledReason=null;
        if(ship.Refitting)Disable("VF_DisabledByVehicleUpgrading".Translate(ship.LabelCap));
    }
    public override void FireTurret(VehicleTurret selected)
    {
        if(Mount.Current && !Disabled)ship.TargetMount(Mount.Slot,false);
    }
    protected override float DrawGizmoButton(Rect rect,Material material,out bool over,
        out bool loaded,out bool fire,out bool halt)
    {
        var station=ship.GunAt(Mount.Slot);
        bool ready=ship.CombatReady && ship.CanShoot(Mount.Slot) && (Mount.Feed.CanFire || Mount.Feed.CanLoad);
        // An overhead shell in VF is grounded by a roof at the firing
        // cell. Our projectile starts above it. Preserve the public ammo
        // state outside this one draw call and validate at the actual muzzle.
        var loadedType=Mount.loadedAmmo;
        if(loadedType?.projectileWhenLoaded?.projectile?.flyOverhead==true)Mount.loadedAmmo=null;
        float width;
        try{width=base.DrawGizmoButton(rect,ready?material:TexUI.GrayscaleGUI,out over,out loaded,out fire,out halt);}
        finally{Mount.loadedAmmo=loadedType;}
        if(!ready)Widgets.DrawBoxSolid(rect.ContractedBy(2),DarkGrey);
        if(station.reloading)
            UIElements.VerticalFillableBar(rect.ContractedBy(2),Mathf.Clamp01((float)station.Remaining/Math.Max(1,station.reloadDuration)),
                UIData.FillableBarTexture,UIData.ClearBarTexture);
        return width;
    }
    protected override void DrawBottomBar(Rect rect,ref bool mouseOver)
    {
        // VF's quota callback assumes a static ground turret. A colony gun
        // can instead share multiple per-type reserves with the other wing.
        var type=Mount.Round;
        if(Mount.Feed.Capacity>0)base.DrawBottomBar(rect,ref mouseOver);
        else{
            Widgets.FillableBar(rect,type==null?1:0,Vehicles.TexData.FullBarTex,Vehicles.TexData.EmptyBarTex,true);
            using(new TextBlock(GameFont.Small,TextAnchor.MiddleCenter))
                Widgets.Label(rect,type==null?"∞":"Cargo");
        }
        if(type==null)return;
        var gear=new Rect(rect.xMax-20f,rect.yMax-20f,20f,20f);
        string reserve=$"{type.LabelCap}\nIn cargo  {ship.inventory.innerContainer.TotalStackCountOfDef(type):N0}\nTarget  {ship.AmmoTarget(type):N0}";
        if(!ship.TopUpAtHome)reserve+="\nAutomatic top-up off.";
        else if(ship.SupplyPaused)reserve+="\nPaused until the next home landing or target change.";
        TooltipHandler.TipRegion(gear,"VF_SetReloadLevelTooltip".Translate()+"\n"+reserve);
        if(Mouse.IsOver(gear))mouseOver=true;
        if(Widgets.ButtonImageFitted(gear,VehicleTex.Settings) && Mount.Current)Mount.Target(Mount.Slot,type);
        var bar=new Rect(rect.x,rect.y,rect.width-21f,rect.height);
        TooltipHandler.TipRegion(bar,reserve+"\nClick to edit all ammo targets.");
        if(Widgets.ButtonInvisible(bar) && Mount.Current)Find.WindowStack.Add(new AmmoSupplyWindow(ship));
    }
}

public sealed partial class Helicopter
{
    private MountGizmo[] commands;
    private IEnumerable<Gizmo> MountCommands()
    {
        if(Ballistics.Unavailable)yield break;
        commands??=new MountGizmo[MountCount];
        for(int i=0;i<MountCount;i++){
            var shot=Context(i);
            if(shot.Gun==null){commands[i]=null;continue;}
            if(commands[i]?.Mount.Weapon!=shot.Gun)commands[i]=new MountGizmo(this,i,shot.Gun);
            commands[i].Refresh(shot);
            yield return commands[i];
        }
    }
    internal void TargetMount(int slot,bool both)
    {
        var group=GroupAt(slot);
        int selected=both?-1:slot;
        if(GroupProblem(group,selected) is {} problem){Reject(problem);return;}
        PickTarget(group,group==FireGroup.Rockets?"Rocket":"Mount",selected);
    }
    internal bool TargetMountAt(int slot,LocalTargetInfo target)=>OrderFire(GroupAt(slot),target,slot);
    internal void ReloadUnmetered(int slot)
    {
        if(!CanHandle(slot) || !CanShoot(slot) || GunAt(slot).reloading)return;
        var feed=Ballistics.Current.Inspect(Context(slot));
        if(feed.Cartridge==null && feed.CanLoad)GunAt(slot).StartReload(feed,Find.TickManager.TicksGame);
    }
}
