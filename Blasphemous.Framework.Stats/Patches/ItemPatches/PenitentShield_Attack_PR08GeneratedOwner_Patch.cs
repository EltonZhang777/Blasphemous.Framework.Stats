using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Gameplay.GameControllers.Effects.Player.Protection;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Synchronizes one generated shield child's own Strength immediately before the native PR08
/// <c>PenitentShield.Attack</c> reads that field and builds its hit damage.
/// </summary>
/// <remarks>
/// The prefix never suppresses the native Attack and never rewrites its damage formula. It
/// resolves the owning generated shield system and the hitting child's native-order slot by
/// identity. Only that captured live child can receive its effective Strength; a missing or
/// replaced child is diagnosed as runtime-pending and is never recreated, rebound, or written.
/// With no published PR08 Strength override and no dirty Strength bit the prefix performs no
/// host reads or writes, leaving unpatched, other-Prayer, and system-only tuning behavior native.
/// </remarks>
[HarmonyPatch(typeof(PenitentShield), nameof(PenitentShield.Attack))]
internal static class PenitentShield_Attack_PR08GeneratedOwner_Patch
{
    [HarmonyPrefix]
    private static void Prefix(PenitentShield __instance)
    {
        PenitentShieldSystem shieldSystem = __instance.GetComponentInParent<PenitentShieldSystem>();
        if (shieldSystem == null)
            return;

        PrayerRuntimeStatePort.Instance.SynchronizePR08ShieldAttack(shieldSystem, __instance);
    }
}
