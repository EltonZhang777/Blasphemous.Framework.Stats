using Blasphemous.Framework.Stats.Extensions;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using Framework.Managers;
using Gameplay.GameControllers.Bosses.Quirce.Attack;
using Gameplay.GameControllers.Penitent;
using HarmonyLib;
using Tools.Items;
using UnityEngine;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Routes PR09: Taranto to My Sister through the resolved <see cref="PrayerHitSpec"/> and the
/// Prayer runtime-state port.
/// </summary>
/// <remarks>
/// The storm controller's seconds, offset, total areas and distance between areas are projected
/// into the shared controller only for each synchronous native storm frame. Outside those
/// transient scopes every consumer reads the captured originals. The derived pool size is never
/// written to the shared controller; it is reported when it does not match the live pool.
/// </remarks>
[HarmonyPatch(typeof(PenitentDivineLightEffect))]
internal static class PenitentDivineLightEffect_OnApplyEffect_Hit_Patch
{
    [HarmonyPatch("OnApplyEffect")]
    [HarmonyPrefix]
    public static bool OnApplyEffect()
    {
        PrayerHitSpec spec = PatchSession.Current.PrayerSpec;
        PrayerRuntimeStatePort runtime = PatchSession.Current.PrayerRuntimeState;
        if (!spec.PR09.IsActive() || runtime == null || !runtime.HasPR09StormOverride)
            return true;
        if (!(runtime.PR09StormController is BossAreaSummonAttack attack))
            return true;

        ModLogExtensions.WarnIfDebugBuild($"Modifying PR09 hit!");
        Penitent penitent = Core.Logic != null ? Core.Logic.Penitent : null;
        if (penitent == null)
            return true;

        Vector3 origin = penitent.transform.position;
        attack.StartCoroutine(attack.CustomHitLightningStormCoroutine(runtime, origin, Vector2.right));
        attack.StartCoroutine(attack.CustomHitLightningStormCoroutine(runtime, origin, Vector2.left));

        Core.Logic.CameraManager.ProCamera2DShake.ShakeUsingPreset("SimpleHit");

        return false;
    }
}
