using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Gameplay.GameControllers.Enemies.Projectiles;
using HarmonyLib;
using UnityEngine;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Observes the native initialization of a PR14 orb. Native <c>Init</c> has already assigned
/// the direction-scaled velocity when this postfix runs, so the binding can capture the native
/// speed once and then substitute only the authored speed for this spawn.
/// </summary>
[HarmonyPatch(typeof(StraightProjectile), nameof(StraightProjectile.Init), new[] { typeof(Vector3), typeof(float) })]
internal static class StraightProjectile_Init_PR14GeneratedOwner_Patch
{
    [HarmonyPostfix]
    private static void Postfix(StraightProjectile __instance)
    {
        PrayerRuntimeStatePort.Instance.SynchronizePR14ProjectileSpeedOnInit(__instance);
    }
}
