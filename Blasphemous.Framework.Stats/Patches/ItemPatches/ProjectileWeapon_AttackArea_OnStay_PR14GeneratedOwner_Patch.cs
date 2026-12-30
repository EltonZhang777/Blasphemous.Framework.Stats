using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Gameplay.GameControllers.Enemies.BellGhost;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Suppresses PR14's native repeated-contact attack when the runtime binding turned its hit
/// multiplicity off. The native subscription was made once at prefab start from the shipped
/// value, so the runtime-disabled path must not enter that already-subscribed hit handler.
/// Only projectiles tracked by an active PR14 binding with an effective change are suppressed.
/// </summary>
[HarmonyPatch(typeof(ProjectileWeapon), "AttackArea_OnStay")]
internal static class ProjectileWeapon_AttackArea_OnStay_PR14GeneratedOwner_Patch
{
    [HarmonyPrefix]
    private static bool Prefix(ProjectileWeapon __instance)
    {
        return !PrayerRuntimeStatePort.Instance.ShouldSuppressPR14Stay(
            __instance.projectile,
            __instance.multiHit);
    }
}
