using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace LowSkies;

// VF keeps the aircraft in the thing grid beneath its rotor. Exclude it
// only from surface contact. Direct hits, explosions, and the parent of an
// attached fire must still be able to damage a flying vehicle.
[HarmonyPatch]
internal static class SurfaceFire
{
    internal static bool OnPad(Thing t, Helicopter craft) =>
        (t is Fire fire && fire.parent!=craft) || (t is Filth && t.def.defName=="FilthPrometheum");

    static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(Fire),"DoComplexCalcs");
        var fuel=DefDatabase<ThingDef>.GetNamedSilentFail("FilthPrometheum")?.thingClass;
        if(fuel?.FullName=="CombatExtended.IncendiaryFuel" &&
            AccessTools.DeclaredMethod(fuel,"SpawnSetup",new[]{typeof(Map),typeof(bool)}) is MethodInfo spawn)
            yield return spawn;
    }

    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod)
    {
        var grid=AccessTools.Method(typeof(ThingGrid),nameof(ThingGrid.ThingsListAt),new[]{typeof(IntVec3)});
        var cell=AccessTools.Method(typeof(GridsUtility),nameof(GridsUtility.GetThingList),new[]{typeof(IntVec3),typeof(Map)});
        var targets=AccessTools.Method(typeof(SurfaceFire),nameof(GroundTargets));
        bool matched=false;
        foreach(var instruction in instructions){
            yield return instruction;
            if(instruction.operand is MethodInfo method && (method==grid || method==cell)){
                yield return new CodeInstruction(OpCodes.Call,targets);
                matched=true;
            }
        }
        if(!matched)Log.Warning("[Low Skies] Could not filter ground fire contact in "+__originalMethod);
    }

    // At the start of takeoff and close to touchdown the fuselage is still
    // within reach. Never remove anything from the map's own list.
    internal static bool AboveFlames(Thing thing) => thing is Helicopter { Height: >.25f };

    static List<Thing> GroundTargets(List<Thing> things)
    {
        for(int i=0;i<things.Count;i++){
            if(!AboveFlames(things[i]))continue;
            var nearby=new List<Thing>(things);
            nearby.RemoveAll(AboveFlames);
            return nearby;
        }
        return things;
    }
}

public sealed partial class Helicopter
{
    // RimWorld checks static fires anywhere inside a multi-cell Thing's
    // footprint, including under a vehicle already high above the ground.
    // Test the aircraft itself at every height. Keep the pad check for lift-off.
    private string AirframeHazard()
    {
        if(AttachedExplosives>0)return "An explosive is attached to the helicopter.";
        if(this.HasAttachment(ThingDefOf.Fire))return "The helicopter is on fire.";
        if(!SurfaceFire.AboveFlames(this) && this.IsBurning())return "Clear the fire under the helicopter.";
        return null;
    }
}
