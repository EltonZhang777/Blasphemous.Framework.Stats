using Blasphemous.Framework.Stats.Extensions;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using Framework.Managers;
using Gameplay.GameControllers.Bosses.CommonAttacks;
using Gameplay.GameControllers.Bosses.Quirce.Attack;
using Gameplay.GameControllers.Enemies.BellGhost;
using Gameplay.GameControllers.Enemies.Projectiles;
using Gameplay.GameControllers.Entities;
using Gameplay.GameControllers.Penitent;
using Gameplay.GameControllers.Penitent.Abilities;
using HarmonyLib;
using Tools.Items;
using UnityEngine;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Routes PR14: Verdiales of the Forsaken Hamlet through the resolved <see cref="PrayerHitSpec"/>.
/// </summary>
[HarmonyPatch(typeof(PenitentCrawlerOrbsEffect))]
internal static class PenitentCrawlerOrbsEffect_OnApplyEffect_Hit_Patch
{
    [HarmonyPatch("OnApplyEffect")]
    [HarmonyPrefix]
    public static bool OnApplyEffect(
        Penitent ____owner,
        BossStraightProjectileAttack ____crawlerOrbs)
    {
        PrayerHitSpec spec = PatchSession.Current.PrayerSpec;
        if (!spec.PR14.IsActive())
        {
            // The vanilla PR14 body still performs its own two orb spawns. Mark that spawn so
            // the generated-projectile binding reaches only PR14's pooled orbs.
            PrayerRuntimeStatePort.Instance.BeginPR14ProjectileSpawn();
            return true;
        }

        if (!spec.PR14.basePrayerDamage.HasValue || !spec.PR14.prayerBonusEfficiency.HasValue)
        {
            // No effective hit input: preserve the vanilla PR14 body exactly, including its own
            // damage assignment, while still scoping projectile inputs to this PR14 spawn.
            PrayerRuntimeStatePort.Instance.BeginPR14ProjectileSpawn();
            return true;
        }

        ModLogExtensions.WarnIfDebugBuild($"Modding PR14 hit!");
        ____owner = Core.Logic.Penitent;
        ____crawlerOrbs = ____owner.GetComponentInChildren<PrayerUse>().crawlerBallsPrayer;
        Core.Logic.CameraManager.ProCamera2DShake.ShakeUsingPreset("SimpleHit");

        StraightProjectile straightProjectile;

        PrayerRuntimeStatePort projectileRuntime = PrayerRuntimeStatePort.Instance;
        projectileRuntime.BeginPR14ProjectileSpawn();
        try
        {
            straightProjectile = ____crawlerOrbs.Shoot(Vector2.right, Vector2.right * 0.01f, 1);
            SetProjectileDamage(straightProjectile);

            straightProjectile = ____crawlerOrbs.Shoot(Vector2.left, Vector2.left * 0.01f, 1);
            SetProjectileDamage(straightProjectile);
        }
        finally
        {
            projectileRuntime.EndPR14ProjectileSpawn();
        }

#if DEBUG
        Hit displayHit = Traverse.Create(straightProjectile.GetComponent<ProjectileWeapon>()).Field("weaponHit").GetValue<Hit>();
        ModLog.Warn($"PR14 hit final damage: `{displayHit.DamageAmount}`!");
        ModLog.Warn($"PR14 hit element: `{displayHit.DamageElement}`!");
#endif

        return false;

        void SetProjectileDamage(StraightProjectile proj)
        {
            ProjectileWeapon projectileWeapon = proj.GetComponent<ProjectileWeapon>();
            projectileWeapon.CreateCustomHit(
                PR14OrbHitComposition.CreateEffectiveHit(projectileWeapon, spec.PR14));
        }
    }

    [HarmonyPostfix]
    private static void OnApplyEffect_Postfix()
    {
        PrayerRuntimeStatePort.Instance.EndPR14ProjectileSpawn();
    }

    [HarmonyFinalizer]
    private static void OnApplyEffect_Finalizer()
    {
        // Balances the vanilla-path scope even when the native body throws. Clamped so the
        // custom-hit path (already balanced in its own finally) and a completed vanilla call are
        // both safe.
        PrayerRuntimeStatePort.Instance.EndPR14ProjectileSpawn();
    }
}
