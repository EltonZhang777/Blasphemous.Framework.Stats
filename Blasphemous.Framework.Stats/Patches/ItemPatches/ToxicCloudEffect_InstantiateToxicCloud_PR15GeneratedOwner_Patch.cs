using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Framework.Inventory;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Captures the generated toxic cloud immediately after the native spawn helper resolves it.
/// </summary>
/// <remarks>
/// <c>ToxicCloudEffect.InstantiateToxicCloud</c> keeps the pool result in its private
/// <c>PoisonAreaEffect</c> property. The postfix records that exact instance for the active PR15
/// publication and publishes only its original tick-lapse input. The native helper remains the
/// sole spawner and the sole writer of damage derived from raw effect damage and Prayer
/// strength. A null result is ignored; unrelated clouds are never guessed from the pool.
/// </remarks>
[HarmonyPatch(typeof(ToxicCloudEffect), "InstantiateToxicCloud")]
internal static class ToxicCloudEffect_InstantiateToxicCloud_PR15GeneratedOwner_Patch
{
    [HarmonyPostfix]
    private static void Postfix(ToxicCloudEffect __instance)
    {
        PrayerRuntimeStatePort.Instance.CapturePR15GeneratedCloud(__instance);
    }
}
