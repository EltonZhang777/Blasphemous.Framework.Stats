using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Gameplay.GameControllers.Entities.Guardian;
using Gameplay.GameControllers.Entities.Guardian.AI;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Applies PR101 follow-distance tuning at the guardian follow state's native movement read.
/// </summary>
/// <remarks>
/// <c>GuardianPrayerFollowState.LateUpdate</c> calls <c>FollowMaster</c>, which reads
/// <c>FollowDistance.x</c> and <c>FollowDistance.y</c> through the follow-speed factor. Only
/// those two inputs are eligible here. With no active PR101 override the prefix is
/// behavior-neutral.
/// </remarks>
[HarmonyPatch(typeof(GuardianPrayerFollowState), "LateUpdate")]
internal static class GuardianPrayerFollowState_LateUpdate_PR101GeneratedOwner_Patch
{
    [HarmonyPrefix]
    private static void Prefix(GuardianPrayerFollowState __instance)
    {
        GuardianPrayerBehaviour behaviour = TraverseUtils.GetValue<GuardianPrayerBehaviour>(
            __instance,
            "_behaviour",
            TraverseUtils.TraverseAccessType.Field);
        if (behaviour == null || behaviour.Guardian == null)
            return;

        PrayerRuntimeStatePort.Instance.SynchronizePR101Guardian(
            behaviour.Guardian,
            PR101GuardianFields.FollowDistance);
    }
}
