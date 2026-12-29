using Blasphemous.Framework.Stats.Extensions;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using Framework.FrameworkCore;
using Framework.Managers;
using Gameplay.GameControllers.Bosses.Quirce.Attack;
using Gameplay.GameControllers.Penitent;
using HarmonyLib;
using System.Collections;
using Tools.Items;
using UnityEngine;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Routes PR07: Lorquiana through the resolved <see cref="PrayerHitSpec"/> and the Prayer
/// runtime-state port.
/// </summary>
/// <remarks>
/// The multishot controller's slow-time, shot sound and hit inputs are projected into the shared
/// controller only for the synchronous native <see cref="BossInstantProjectileAttack.Shoot"/>
/// call of each gated beam. Outside those transient scopes every consumer reads the captured
/// original values. When no published override exists the prefix is behavior-neutral.
/// </remarks>
[HarmonyPatch(typeof(PenitentMultishotEffect))]
internal static class PenitentMultishotEffect_OnApplyEffect_Hit_Patch
{
    [HarmonyPatch("OnApplyEffect")]
    [HarmonyPrefix]
    public static bool OnApplyEffect(PenitentMultishotEffect __instance)
    {
        PrayerHitSpec spec = PatchSession.Current.PrayerSpec;
        PrayerRuntimeStatePort runtime = PatchSession.Current.PrayerRuntimeState;
        if (!spec.PR07.IsActive() || runtime == null || !runtime.HasPR07MultishotOverride)
            return true;
        if (!(runtime.PR07MultishotController is BossInstantProjectileAttack))
            return true;

        ModLogExtensions.WarnIfDebugBuild($"Modifying PR07 hit!");
        __instance.StartCoroutine(LorquianaCoroutine(spec, runtime));

        return false;

        IEnumerator LorquianaCoroutine(PrayerHitSpec activeSpec, PrayerRuntimeStatePort activeRuntime)
        {
            Penitent owner = Core.Logic != null ? Core.Logic.Penitent : null;
            BossInstantProjectileAttack attack = activeRuntime.PR07MultishotController as BossInstantProjectileAttack;
            if (owner == null || attack == null)
                yield break;

            Vector3 projectilePosition;
            Vector2 projectileDirection;
            InitializeProjectilePosition(attack, owner, out projectilePosition, out projectileDirection);

            // first beam shot
            if (!TryShoot(activeRuntime, attack, projectilePosition, projectileDirection))
                yield break;

            // repeat beam shots until count is reached
            for (int beamsFired = 1; beamsFired < BeamsCount(activeSpec); beamsFired++)
            {
                yield return new WaitForSeconds(DelayBetweenBeamsSeconds(activeSpec));
                attack = activeRuntime.PR07MultishotController as BossInstantProjectileAttack;
                if (owner == null || attack == null)
                    yield break;
                InitializeProjectilePosition(attack, owner, out projectilePosition, out projectileDirection);
                if (!TryShoot(activeRuntime, attack, projectilePosition + (Vector3.up * GetRandomOffset(-1f, 1f)), projectileDirection))
                    yield break;
            }

            yield break;
        }

        bool TryShoot(
            PrayerRuntimeStatePort activeRuntime,
            BossInstantProjectileAttack attack,
            Vector3 position,
            Vector2 direction)
        {
            if (!activeRuntime.TryBeginPR07MultishotShot())
                return false;
            try
            {
                attack.Shoot(position, direction);
                return true;
            }
            finally
            {
                activeRuntime.EndPR07MultishotShot();
            }
        }

        float GetRandomOffset(float min, float max)
        {
            return UnityEngine.Random.Range(min, max);
        }

        void InitializeProjectilePosition(
            BossInstantProjectileAttack bossInstantProjectileAttack,
            Penitent owner,
            out Vector3 position,
            out Vector2 direction)
        {
            direction = owner.Status.Orientation.ToDirectionalVector();
            bossInstantProjectileAttack.transform.localPosition = direction;
            position = bossInstantProjectileAttack.transform.position;
        }
    }

    private static int BeamsCount(PrayerHitSpec spec) => spec.PR07BeamsCount ?? 3;

    private static float DelayBetweenBeamsSeconds(PrayerHitSpec spec) => spec.PR07DelayBetweenHitsSeconds ?? 0.15f;
}
