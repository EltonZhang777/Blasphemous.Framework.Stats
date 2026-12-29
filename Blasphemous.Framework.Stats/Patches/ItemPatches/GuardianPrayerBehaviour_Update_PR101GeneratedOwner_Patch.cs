using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Gameplay.GameControllers.Entities.Guardian;
using Gameplay.GameControllers.Entities.Guardian.AI;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Applies PR101 action-cooldown tuning at the guardian behaviour's native per-frame update.
/// </summary>
/// <remarks>
/// <c>GuardianPrayerBehaviour.Update</c> advances the action cooldown timer and the native
/// action gates compare it with <c>ActionCooldown</c>. Only that input is eligible here; the
/// other guardian inputs wait for their own native read or spawn. With no active PR101 override
/// the prefix is behavior-neutral.
/// </remarks>
[HarmonyPatch(typeof(GuardianPrayerBehaviour), "Update")]
internal static class GuardianPrayerBehaviour_Update_PR101GeneratedOwner_Patch
{
    [HarmonyPrefix]
    private static void Prefix(GuardianPrayerBehaviour __instance)
    {
        GuardianPrayer guardian = __instance.Guardian;
        if (guardian != null)
        {
            PrayerRuntimeStatePort.Instance.SynchronizePR101Guardian(
                guardian,
                PR101GuardianFields.ActionCooldown);
        }
    }
}
