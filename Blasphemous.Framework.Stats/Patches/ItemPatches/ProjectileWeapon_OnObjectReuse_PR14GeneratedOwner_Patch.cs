using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Gameplay.GameControllers.Enemies.BellGhost;
using Gameplay.GameControllers.Enemies.Projectiles;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Captures and applies PR14 generated-orb inputs immediately before the native pooled
/// <c>ProjectileWeapon.OnObjectReuse</c> resets its hit budget, lifetime and hit. Only a reuse
/// inside a PR14 orb spawn scope reaches the port; unrelated pooled projectiles are untouched.
/// </summary>
[HarmonyPatch(typeof(ProjectileWeapon), nameof(ProjectileWeapon.OnObjectReuse))]
internal static class ProjectileWeapon_OnObjectReuse_PR14GeneratedOwner_Patch
{
    [HarmonyPrefix]
    private static void Prefix(ProjectileWeapon __instance)
    {
        object projectile = __instance.projectile != null
            ? (object)__instance.projectile
            : __instance.GetComponent<Projectile>();
        PrayerRuntimeStatePort.Instance.SynchronizePR14ProjectileOnReuse(projectile);
    }
}
