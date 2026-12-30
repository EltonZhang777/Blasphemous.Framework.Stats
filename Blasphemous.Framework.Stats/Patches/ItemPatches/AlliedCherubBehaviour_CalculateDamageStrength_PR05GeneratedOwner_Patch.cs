using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Gameplay.GameControllers.AlliedCherub.AI;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Supplies the PR05 Prayer-strength efficiency coefficient at the native cherub damage-strength
/// calculation when a typed PR05 efficiency override is published and its generated owner is live.
/// </summary>
/// <remarks>
/// The native private <c>AlliedCherubBehaviour.CalculateDamageStrength(float)</c> hardcodes
/// <c>1f + 0.125f * (prayerStrMult - 1f)</c>. When the port reports an active PR05 binding with
/// a published efficiency override and a live captured system, this prefix returns the
/// native-equivalent formula <c>1f + efficiency * (prayerStrMult - 1f)</c> by setting the result
/// and skipping only this pure calculation. Otherwise it returns true so the native method runs
/// unchanged. The global <c>PrayerStrengthMultiplier</c> attribute is only read as an argument
/// and is never rewritten, and the native 0.125 default remains the behavior without an override.
/// </remarks>
[HarmonyPatch(typeof(AlliedCherubBehaviour), "CalculateDamageStrength")]
internal static class AlliedCherubBehaviour_CalculateDamageStrength_PR05GeneratedOwner_Patch
{
    [HarmonyPrefix]
    private static bool Prefix(
        AlliedCherubBehaviour __instance,
        float prayerStrMult,
        ref float __result)
    {
        if (!PrayerRuntimeStatePort.Instance.TryGetPR05CherubDamageStrength(
                __instance,
                prayerStrMult,
                out float strength))
        {
            return true;
        }

        __result = strength;
        return false;
    }
}
