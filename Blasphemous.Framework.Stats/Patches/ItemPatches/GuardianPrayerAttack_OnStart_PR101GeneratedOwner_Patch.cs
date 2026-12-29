using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Gameplay.GameControllers.Entities.Guardian;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Applies PR101 base-strength tuning before the guardian attack's native <c>OnStart</c> builds
/// its hit through <c>CreateHit</c>.
/// </summary>
/// <remarks>
/// <c>GuardianPrayerAttack.OnStart</c> calls <c>CreateHit</c>, which reads
/// <c>EntityOwner.Stats.Strength.Final</c> and the shared Penitent
/// <c>DamageMultiplier.Final</c>. Only the guardian's own base strength is eligible here; the
/// native hit construction and the shared multiplier stay native-owned. With no active PR101
/// override the prefix is behavior-neutral.
/// </remarks>
[HarmonyPatch(typeof(GuardianPrayerAttack), "OnStart")]
internal static class GuardianPrayerAttack_OnStart_PR101GeneratedOwner_Patch
{
    [HarmonyPrefix]
    private static void Prefix(GuardianPrayerAttack __instance)
    {
        GuardianPrayer guardian = __instance.EntityOwner as GuardianPrayer;
        if (guardian != null)
        {
            PrayerRuntimeStatePort.Instance.SynchronizePR101Guardian(
                guardian,
                PR101GuardianFields.BaseStrength);
        }
    }
}
