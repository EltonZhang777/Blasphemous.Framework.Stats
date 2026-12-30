using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using HarmonyLib;
using Tools.Items;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Captures and applies PR203 trap-loop inputs immediately before the native Prayer effect reads
/// them and starts its trap-loop coroutine.
/// </summary>
/// <remarks>
/// <c>PR203ElmFireLoopEffect.OnApplyEffect</c> is the native read point for the pulse count, the
/// show/charge/between-pulse/hide waits, the raw base lightning damage and the pulse-growth
/// coefficient. When no PR203 runtime override is published the prefix is behavior-neutral.
/// Loop owners are keyed by reference, so every live <c>PR203ElmFireLoopEffect</c> owned by the
/// bound native Prayer keeps its own captured originals and only the seven typed inputs are
/// written. The prefix never starts, restarts or replays the native coroutine, never changes its
/// control flow, and never writes the readonly trap count, the global Prayer duration attribute
/// or the Prayer strength attribute. Revert restores still-live loop owners through the same
/// captured state.
/// </remarks>
[HarmonyPatch(typeof(PR203ElmFireLoopEffect), "OnApplyEffect")]
internal static class PR203ElmFireLoopEffect_OnApplyEffect_PR203TrapLoop_Patch
{
    [HarmonyPrefix]
    private static void Prefix(PR203ElmFireLoopEffect __instance)
    {
        PrayerRuntimeStatePort.Instance.SynchronizePR203TrapLoop(__instance);
    }
}
