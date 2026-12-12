using Blasphemous.Framework.Stats.Extensions;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using Framework.Managers;
using Gameplay.GameControllers.Bosses.CommonAttacks;
using Gameplay.GameControllers.Bosses.Quirce.Attack;
using Gameplay.GameControllers.Penitent;
using Gameplay.GameControllers.Penitent.Abilities;
using HarmonyLib;
using Tools.Items;
using UnityEngine;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Routes PR09: Taranto to My Sister through the resolved <see cref="PrayerHitSpec"/>.
/// </summary>
[HarmonyPatch(typeof(PenitentDivineLightEffect))]
internal static class PenitentDivineLightEffect_OnApplyEffect_Hit_Patch
{
    [HarmonyPatch("OnApplyEffect")]
    [HarmonyPrefix]
    public static bool OnApplyEffect(
        Penitent ____owner,
        BossAreaSummonAttack ____areaSummonAttack)
    {
        PrayerHitSpec spec = PatchSession.Current.PrayerSpec;
        if (!spec.PR09.IsActive())
            return true;

        ModLogExtensions.WarnIfDebugBuild($"Modifying PR09 hit!");
        ____owner = Core.Logic.Penitent;
        ____areaSummonAttack = ____owner.GetComponentInChildren<PrayerUse>().divineLightPrayer;

        ____areaSummonAttack.SetDamageStrength(1);
        TraverseUtils.SetValueIfNotNull(ref ____areaSummonAttack, "seconds", spec.PR09TotalPrayerDuration, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref ____areaSummonAttack, "offset", spec.PR09InitialXOffsetScale, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref ____areaSummonAttack, "totalAreas", spec.PR09TotalLightningBoltsCount, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref ____areaSummonAttack, "distanceBetweenAreas", spec.PR09DistanceBetweenLightningBolts, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref ____areaSummonAttack, "poolSize", spec.PR09LightningBoltPoolSize, TraverseUtils.TraverseAccessType.Field);

        // summon lightning
        ____areaSummonAttack.StartCoroutine(____areaSummonAttack.CustomHitLightningStormCoroutine(spec.PR09, Core.Logic.Penitent.transform.position, Vector2.right));
        ____areaSummonAttack.StartCoroutine(____areaSummonAttack.CustomHitLightningStormCoroutine(spec.PR09, Core.Logic.Penitent.transform.position, Vector2.left));

        Core.Logic.CameraManager.ProCamera2DShake.ShakeUsingPreset("SimpleHit");

        return false;
    }
}
