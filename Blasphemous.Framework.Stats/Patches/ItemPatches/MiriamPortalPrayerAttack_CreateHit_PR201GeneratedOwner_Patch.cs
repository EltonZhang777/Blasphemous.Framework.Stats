using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Gameplay.GameControllers.Entities.MiriamPortal;
using HarmonyLib;
using System.Collections.Generic;
using System.Reflection.Emit;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Binds PR201's portal Strength and damage factor at the native hit-construction boundary.
/// </summary>
/// <remarks>
/// The prefix captures or synchronizes the generated portal before <c>CreateHit</c> reads it.
/// The transpiler substitutes only the literal <c>0.5f</c> factor inside this method; the native
/// optional-stunt hit, shared Penitent damage multiplier and target behavior remain untouched.
/// </remarks>
[HarmonyPatch(typeof(MiriamPortalPrayerAttack), nameof(MiriamPortalPrayerAttack.CreateHit))]
internal static class MiriamPortalPrayerAttack_CreateHit_PR201GeneratedOwner_Patch
{
    [HarmonyPrefix]
    private static void Prefix(MiriamPortalPrayerAttack __instance)
    {
        if (__instance.EntityOwner is MiriamPortalPrayer portal)
        {
            PrayerRuntimeStatePort.Instance.SynchronizePR201Portal(
                portal,
                PR201PortalFields.BaseStrength | PR201PortalFields.DamageFactor);
        }
    }

    [HarmonyTranspiler]
    internal static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
    {
        var result = new List<CodeInstruction>(instructions);
        foreach (CodeInstruction instruction in result)
        {
            if (instruction.opcode == OpCodes.Ldc_R4
                && instruction.operand is float literal
                && literal == PrayerRuntimeGates.PR201NativeDamageFactor)
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(
                    typeof(MiriamPortalPrayerAttack_CreateHit_PR201GeneratedOwner_Patch),
                    nameof(ResolvePR201PortalDamageFactor));
            }
        }
        return result;
    }

    private static float ResolvePR201PortalDamageFactor()
    {
        return PrayerRuntimeStatePort.Instance.ResolvePR201PortalDamageFactor();
    }
}
