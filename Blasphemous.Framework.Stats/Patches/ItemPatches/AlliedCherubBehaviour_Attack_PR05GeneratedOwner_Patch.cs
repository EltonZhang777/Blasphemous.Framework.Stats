using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Gameplay.GameControllers.AlliedCherub.AI;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Synchronizes one generated cherub's own base projectile damage immediately before the native
/// PR05 <c>AlliedCherubBehaviour.Attack</c> reads that field in <c>SetAttackDamage</c>.
/// </summary>
/// <remarks>
/// The prefix never suppresses the native Attack and never rewrites its damage rounding or
/// projectile setup. It resolves the owning generated cherub system and the hitting cherub's
/// native slot by identity and slot offset order. Only that captured live child can receive its
/// effective base damage; a missing or replaced child is diagnosed as runtime-pending and is
/// never recreated, rebound, or written. With no published PR05 base-damage override and no
/// dirty child bit the prefix performs no host reads or writes.
/// </remarks>
[HarmonyPatch(typeof(AlliedCherubBehaviour), nameof(AlliedCherubBehaviour.Attack))]
internal static class AlliedCherubBehaviour_Attack_PR05GeneratedOwner_Patch
{
    [HarmonyPrefix]
    private static void Prefix(AlliedCherubBehaviour __instance)
    {
        PrayerRuntimeStatePort.Instance.SynchronizePR05CherubAttack(__instance);
    }
}
