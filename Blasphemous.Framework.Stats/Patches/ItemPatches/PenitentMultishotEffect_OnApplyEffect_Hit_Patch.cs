using Blasphemous.Framework.Stats.Extensions;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using Framework.FrameworkCore;
using Framework.Managers;
using Gameplay.GameControllers.Bosses.Quirce.Attack;
using Gameplay.GameControllers.Penitent;
using Gameplay.GameControllers.Penitent.Abilities;
using HarmonyLib;
using System.Collections;
using Tools.Items;
using UnityEngine;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Routes PR07: Lorquiana through the resolved <see cref="PrayerHitSpec"/>.
/// </summary>
[HarmonyPatch(typeof(PenitentMultishotEffect))]
internal static class PenitentMultishotEffect_OnApplyEffect_Hit_Patch
{
    [HarmonyPatch("OnApplyEffect")]
    [HarmonyPrefix]
    public static bool OnApplyEffect(
        PenitentMultishotEffect __instance,
        Penitent ____owner,
        BossInstantProjectileAttack ____instantProjectileAttack)
    {
        PrayerHitSpec spec = PatchSession.Current.PrayerSpec;
        if (!spec.PR07.IsActive())
            return true;

        ModLogExtensions.WarnIfDebugBuild($"Modifying PR07 hit!");
        __instance.StartCoroutine(LorquianaCoroutine());

        return false;

        IEnumerator LorquianaCoroutine()
        {
            ____owner = Core.Logic.Penitent;
            ____instantProjectileAttack = ____owner.GetComponentInChildren<PrayerUse>().multishotPrayer;

            // modify slowTimeDuration and shotSound
            TraverseUtils.SetValueIfNotNull(ref ____instantProjectileAttack, "slowTimeDuration", spec.PR07SlowTimeDuration, TraverseUtils.TraverseAccessType.Field);
            TraverseUtils.SetValueIfNotNull(ref ____instantProjectileAttack, "shotSound", spec.PR07BeamShootSound, TraverseUtils.TraverseAccessType.Field);

            // generate modded hit and apply it to the shots
            ____instantProjectileAttack.SetDamageStrength(1f);
            ____instantProjectileAttack.CreateLorquianaModdedHit(spec.PR07);

            // initialize position
            Vector3 projectilePosition;
            Vector2 projectileDirection;
            InitializeProjectilePosition(____instantProjectileAttack, ____owner.Status.Orientation, out projectilePosition, out projectileDirection);

            // first beam shot
            ____instantProjectileAttack.Shoot(projectilePosition, projectileDirection);

            // repeat beam shots until count is reached
            for (int beamsFired = 1; beamsFired < BeamsCount(spec); beamsFired++)
            {
                yield return new WaitForSeconds(DelayBetweenBeamsSeconds(spec));
                InitializeProjectilePosition(____instantProjectileAttack, ____owner.Status.Orientation, out projectilePosition, out projectileDirection);
                ____instantProjectileAttack.Shoot(projectilePosition + (Vector3.up * GetRandomOffset(-1f, 1f)), projectileDirection);
            }

            yield break;
        }

        float GetRandomOffset(float min, float max)
        {
            return UnityEngine.Random.Range(min, max);
        }

        void InitializeProjectilePosition(
            BossInstantProjectileAttack bossInstantProjectileAttack,
            EntityOrientation orientation,
            out Vector3 position,
            out Vector2 direction)
        {
            direction = ____owner.Status.Orientation.ToDirectionalVector();
            bossInstantProjectileAttack.transform.localPosition = direction;
            position = bossInstantProjectileAttack.transform.position;
        }
    }

    private static int BeamsCount(PrayerHitSpec spec) => spec.PR07BeamsCount ?? 3;

    private static float DelayBetweenBeamsSeconds(PrayerHitSpec spec) => spec.PR07DelayBetweenHitsSeconds ?? 0.15f;
}
