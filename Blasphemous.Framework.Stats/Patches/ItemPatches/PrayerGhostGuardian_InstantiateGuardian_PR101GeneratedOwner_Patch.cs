using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Framework.Inventory;
using Gameplay.GameControllers.Entities.Guardian;
using HarmonyLib;
using UnityEngine;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Binds and applies PR101 generated guardian inputs immediately after the native
/// <c>PrayerGhostGuardian.InstantiateGuardian</c> creates or re-activates the guardian.
/// </summary>
/// <remarks>
/// This is the native spawn/read point: the guardian starts after the instantiation, so the
/// native <c>GuardianPrayerAttack.OnStart</c> hit construction still runs inside the guardian
/// with the captured base strength. With no published PR101 override, or for a guardian whose
/// owning effect is not attached to the published PR101 target, the postfix is behavior-neutral.
/// </remarks>
[HarmonyPatch(typeof(PrayerGhostGuardian), nameof(PrayerGhostGuardian.InstantiateGuardian))]
internal static class PrayerGhostGuardian_InstantiateGuardian_PR101GeneratedOwner_Patch
{
    [HarmonyPostfix]
    private static void Postfix(PrayerGhostGuardian __instance)
    {
        GameObject instantiation = TraverseUtils.GetValue<GameObject>(
            __instance,
            "GhostGuardianInstantiation",
            TraverseUtils.TraverseAccessType.Field);
        if (instantiation == null)
            return;

        GuardianPrayer guardian = instantiation.GetComponentInChildren<GuardianPrayer>(true);
        if (guardian != null)
        {
            PrayerRuntimeStatePort.Instance.SynchronizePR101Guardian(
                guardian,
                PR101GuardianFields.All);
        }
    }
}
