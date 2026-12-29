using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Gameplay.GameControllers.Penitent.Attack;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Applies PR04's published equipped-sword Life-drain coefficient only while the native
/// <see cref="PenitentSword"/> percentage-drained formula runs.
/// </summary>
/// <remarks>
/// Vanilla <c>PenitentSword.OnHit</c> already gates this method on the PR04 Prayer being equipped
/// and the Penitent being alive. When no active PR04 runtime override exists the prefix and
/// postfix are behavior-neutral. Otherwise the prefix writes the override transiently into the
/// captured <c>PenitentAttack.LifeDrainedByPrayerUse</c> field for the synchronous native
/// formula, and the postfix restores the captured original before returning. Other sword
/// consumers keep reading the original field.
/// </remarks>
[HarmonyPatch(typeof(PenitentSword), "PercentageDrained")]
internal static class PenitentSword_PercentageDrained_Drain_Patch
{
    [HarmonyPrefix]
    private static void Prefix()
    {
        PrayerRuntimeStatePort.Instance.TryBeginPR04EquippedSwordDrainRead();
    }

    [HarmonyPostfix]
    private static void Postfix()
    {
        PrayerRuntimeStatePort.Instance.EndPR04EquippedSwordDrainRead();
    }
}
