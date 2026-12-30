using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Framework.Inventory;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Publishes PR15 runtime inputs to the native toxic-cloud effect immediately before its first
/// spawn on application.
/// </summary>
/// <remarks>
/// <c>ToxicCloudEffect.OnApplyEffect</c> first calls the private native
/// <c>InstantiateToxicCloud</c> helper, which reads damage, interval and offset. The prefix only
/// updates the effect component attached to the exact Prayer target owning the active PR15
/// publication. No cloud is spawned or modified here; the native method keeps its original
/// timing, pooling, Prayer-strength scaling and toxicity rules. Without an active publication
/// this prefix is behavior-neutral.
/// </remarks>
[HarmonyPatch(typeof(ToxicCloudEffect), "OnApplyEffect")]
internal static class ToxicCloudEffect_OnApplyEffect_PR15ToxicCloudInputs_Patch
{
    [HarmonyPrefix]
    private static void Prefix(ToxicCloudEffect __instance)
    {
        PrayerRuntimeStatePort.Instance.SynchronizePR15ToxicCloudEffect(__instance);
    }
}
