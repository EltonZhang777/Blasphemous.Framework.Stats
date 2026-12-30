using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Framework.Inventory;
using HarmonyLib;
using System;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Projects PR201's optional placement offsets only around the native synchronous
/// <c>PrayerMiriam.CalculateTargetPosition</c> calculation.
/// </summary>
/// <remarks>
/// The prefix returns no skip decision, so the original position formula always runs. The
/// finalizer restores the captured offsets whether the original returns normally or throws.
/// With no numeric PR201 publication on this Prayer target both hooks are behavior-neutral.
/// </remarks>
[HarmonyPatch(typeof(PrayerMiriam), "CalculateTargetPosition")]
internal static class PrayerMiriam_CalculateTargetPosition_PR201Placement_Patch
{
    [HarmonyPrefix]
    private static void Prefix(PrayerMiriam __instance, ref bool __state)
    {
        __state = PrayerRuntimeStatePort.Instance.TryBeginPR201PlacementRead(__instance);
    }

    [HarmonyFinalizer]
    private static Exception Finalizer(bool __state, Exception __exception)
    {
        if (__state)
            PrayerRuntimeStatePort.Instance.EndPR201PlacementRead();
        return __exception;
    }
}
