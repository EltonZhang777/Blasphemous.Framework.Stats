using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Gameplay.GameControllers.Entities.Guardian;
using Gameplay.GameControllers.Entities.Guardian.AI;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Applies PR101 attack-distance tuning before the guardian attack state starts its native
/// forward movement.
/// </summary>
/// <remarks>
/// <c>GuardianPrayerAttackState.OnStateEnter</c> calls <c>ForwardMovement</c>, which reads
/// <c>Behaviour.AttackDistance</c> for the native move tween. Only that input is eligible here.
/// With no active PR101 override the prefix is behavior-neutral.
/// </remarks>
[HarmonyPatch(typeof(GuardianPrayerAttackState), "OnStateEnter")]
internal static class GuardianPrayerAttackState_OnStateEnter_PR101GeneratedOwner_Patch
{
    [HarmonyPrefix]
    private static void Prefix(GuardianPrayerAttackState __instance)
    {
        GuardianPrayer guardian = TraverseUtils.GetValue<GuardianPrayer>(
            __instance,
            "_guardianPrayer",
            TraverseUtils.TraverseAccessType.Field);
        if (guardian != null)
        {
            PrayerRuntimeStatePort.Instance.SynchronizePR101Guardian(
                guardian,
                PR101GuardianFields.AttackDistance);
        }
    }
}
