using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Gameplay.GameControllers.Entities.MiriamPortal.AI;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Synchronizes PR201's area-summon inputs at the native landing check that reads the portal
/// Strength and starts <c>Pillar.SummonAreas</c>.
/// </summary>
/// <remarks>
/// Base Strength is included because this native branch re-reads <c>Strength.Final</c> for area
/// damage. Count, duration and spacing are written only here, not when the hit is constructed.
/// With no numeric PR201 publication the prefix is behavior-neutral.
/// </remarks>
[HarmonyPatch(typeof(MiriamPortalPrayerBehaviour), nameof(MiriamPortalPrayerBehaviour.CheckAndSpawnLandingVfx))]
internal static class MiriamPortalPrayerBehaviour_CheckAndSpawnLandingVfx_PR201GeneratedOwner_Patch
{
    [HarmonyPrefix]
    private static void Prefix(MiriamPortalPrayerBehaviour __instance)
    {
        PrayerRuntimeStatePort.Instance.SynchronizePR201Portal(
            __instance.MiriamPortal,
            PR201PortalFields.BaseStrength
                | PR201PortalFields.AreaCount
                | PR201PortalFields.AreaDuration
                | PR201PortalFields.AreaSpacing);
    }
}
