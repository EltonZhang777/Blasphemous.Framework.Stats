using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Gameplay.GameControllers.Environment.AreaEffects;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Publishes a changed PR15 tick lapse immediately before a captured generated cloud's native
/// area-effect update reads it.
/// </summary>
/// <remarks>
/// <c>AreaEffect.Update</c> advances and resets the native interval accumulator and invokes the
/// derived effect's periodic stay logic. The prefix only synchronizes an already captured cloud
/// owned by the active PR15 effect; unknown area effects and unrelated clouds remain untouched.
/// It never advances, resets or replaces the native timer or periodic toxic-hit rule.
/// </remarks>
[HarmonyPatch(typeof(AreaEffect), "Update")]
internal static class AreaEffect_Update_PR15GeneratedCloudTickLapse_Patch
{
    [HarmonyPrefix]
    private static void Prefix(AreaEffect __instance)
    {
        PrayerRuntimeStatePort.Instance.SynchronizePR15GeneratedCloudRead(__instance);
    }
}
