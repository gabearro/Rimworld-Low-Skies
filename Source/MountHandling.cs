using System;
using System.Linq;
using RimWorld;
using SmashTools;
using Vehicles;
using Verse;

namespace LowSkies;

// Optional ammunition backend for guns that reload one item at a time.
// The station saves an item limit, never an ammo stack or a CE component.
public interface IItemizedReload
{
    int CountItems(FiringContext shot,Feed feed);
    bool ReloadUpTo(FiringContext shot,Feed feed,int count);
}

public sealed partial class Helicopter
{
    private object mountEvents;
    private bool returningRounds;
    private void RegisterArmamentEvents()
    {
        if(mountEvents==EventRegistry)return;
        mountEvents=EventRegistry;
        this.AddEvent(VehicleEventDefOf.PawnEntered,CrewChanged);
        this.AddEvent(VehicleEventDefOf.PawnChangedSeats,CrewChanged);
        this.AddEvent(VehicleEventDefOf.PawnRemoved,CrewChanged);
        this.AddEvent(VehicleEventDefOf.PawnExited,CrewChanged);
        this.AddEvent(VehicleEventDefOf.PawnKilled,CrewChanged);
        // Match CompVehicleTurrets.EventRegistration. This callback only
        // starts a timer. VF has not finished updating its manifest yet.
        this.AddEvent(VehicleEventDefOf.PawnEntered,ReloadEmptyMounts);
        this.AddEvent(VehicleEventDefOf.PawnChangedSeats,ReloadEmptyMounts);
        this.AddEvent(VehicleEventDefOf.CargoAdded,ReloadEmptyMounts);
    }
    private void ReloadEmptyMounts()
    {
        if(returningRounds || !OnLiveMap || Airborne || CompVehicleLauncher.inFlight ||
           Faction!=Faction.OfPlayer || Refitting || LastEmergency!=FlightFault.None ||
           Ballistics.Unavailable || Scribe.mode!=LoadSaveMode.Inactive)return;
        for(int i=0;i<MountCount;i++){
            var shot=Context(i);
            var station=GunAt(i);
            if(!StationReady(shot) || station.reloading)continue;
            var feed=Ballistics.Current.Inspect(shot);
            if(feed.Capacity>0 && feed.Left==0 && feed.Cartridge!=null && feed.CanLoad)
                station.StartReload(feed,Find.TickManager.TicksGame,shot:shot);
        }
    }
    internal static IMagazineControl ControlsFor(FiringContext shot)=>
        (IMagazineControl)shot.Gun?.Magazine ?? Ballistics.Current as IMagazineControl;
    private bool CanHandle(int slot)=>slot>=0 && slot<MountCount && OnLiveMap && !Destroyed &&
        Faction==Faction.OfPlayer && !Ballistics.Unavailable && !Refitting &&
        (Airborne?CombatReady:!CompVehicleLauncher.inFlight);
    internal bool UnloadMount(int slot)
    {
        if(!CanHandle(slot))return false;
        var shot=Context(slot);
        var station=GunAt(slot);
        if(station.reloading || ControlsFor(shot) is not {} control || !control.CanUnload(shot))return false;
        returningRounds=true;
        try{
            if(!control.Unload(shot))return false;
            station.Forget();
            return true;
        }
        finally{returningRounds=false;}
    }
    internal bool ReloadMount(int slot,ThingDef type)
    {
        if(!CanHandle(slot))return false;
        var shot=Context(slot);
        var station=GunAt(slot);
        if(!StationReady(shot) || station.reloading || type==null || !Ballistics.Current.Choices(shot.Gun).Contains(type))
            return false;
        var proposed=Ballistics.Current.Inspect(new FiringContext(this,shot.Gun,shot.Shooter,false,type));
        if(proposed.Capacity<=0 || proposed.Cartridge!=type || (proposed.Reserve<=0 && !proposed.CanLoad) ||
           proposed.Room<=0 || !proposed.CanExchange)return false;
        // Selecting an actual reload fixes the type just as a VF turret
        // records its chosen shell. A firing order must be reissued on swap.
        var old=shot.Preferred;
        if(!ChooseAmmo(slot,type))return false;
        shot=Context(slot);
        var feed=Ballistics.Current.Inspect(shot);
        if(!feed.CanLoad && ControlsFor(shot)?.CanReload(shot)!=true){
            ChooseAmmo(slot,old);
            return false;
        }
        station.Forget();
        station.StartReload(feed,Find.TickManager.TicksGame,requested:true,shot:shot);
        return true;
    }
    private void CompleteReload(int slot,FiringContext shot)
    {
        var station=GunAt(slot);
        if(!station.reloading)return;
        try{
            if(!StationReady(shot) || Ballistics.Unavailable || Refitting || (!Airborne && CompVehicleLauncher.inFlight))return;
            var feed=Ballistics.Current.Inspect(shot);
            if(station.reloadDuration>0 && station.reloadType!=feed.Cartridge?.defName)return;
            if(station.reloadItems>0){
                if(Ballistics.Current is IItemizedReload loader &&
                    (feed.CanLoad || station.requestedReload && ControlsFor(shot)?.CanReload(shot)==true))
                    loader.ReloadUpTo(shot,feed,station.reloadItems);
                return;
            }
            if(feed.CanLoad)Ballistics.Current.Reload(shot,feed);
            else if(station.requestedReload)ControlsFor(shot)?.Reload(shot);
        }
        finally{station.StopReload();}
    }
}
