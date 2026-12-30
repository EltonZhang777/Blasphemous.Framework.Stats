using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Framework.Inventory;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Publishes changed PR15 runtime inputs immediately before the native toxic-cloud effect
/// advances its own spawn timer.
/// </summary>
/// <remarks>
/// <c>ToxicCloudEffect.OnUpdate</c> reads the instantiation interval and spawn helper inputs
/// after this prefix. The prefix does not advance or reset the timer; only the native method
/// controls its lapse and calls the spawn helper. Without an active publication this is
/// behavior-neutral.
/// </remarks>
[HarmonyPatch(typeof(ToxicCloudEffect), "OnUpdate")]
internal static class ToxicCloudEffect_OnUpdate_PR15ToxicCloudInputs_Patch
{
    [HarmonyPrefix]
    private static void Prefix(ToxicCloudEffect __instance)
    {
        PrayerRuntimeStatePort.Instance.SynchronizePR15ToxicCloudEffect(__instance);
    }
}
