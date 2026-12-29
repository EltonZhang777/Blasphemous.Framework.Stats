using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Gameplay.GameControllers.Effects.Player.Protection;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Captures and applies PR08 generated shield-system inputs immediately before the native pooled
/// shield system is reused and deployed.
/// </summary>
/// <remarks>
/// <c>PenitentShieldSystem.OnObjectReuse</c> is the native spawn/read point for radius, orbit
/// frequency and deploy time. When no PR08 runtime override is published the prefix is
/// behavior-neutral. Generated instances are keyed by reference, so pooled reuse and multiple
/// simultaneous shield systems keep separate captured originals. Revert restores still-live
/// instances through the same captured state.
/// </remarks>
[HarmonyPatch(typeof(PenitentShieldSystem), nameof(PenitentShieldSystem.OnObjectReuse))]
internal static class PenitentShieldSystem_OnObjectReuse_PR08GeneratedOwner_Patch
{
    [HarmonyPrefix]
    private static void Prefix(PenitentShieldSystem __instance)
    {
        PrayerRuntimeStatePort.Instance.SynchronizePR08ShieldSystem(
            __instance,
            PR08ShieldSystemFields.SystemFields);
    }
}
