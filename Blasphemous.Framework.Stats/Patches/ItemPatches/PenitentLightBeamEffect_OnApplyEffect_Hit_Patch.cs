using Blasphemous.Framework.Stats.Extensions;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using Framework.Managers;
using Gameplay.GameControllers.Bosses.CommonAttacks;
using Gameplay.GameControllers.Bosses.Quirce.Attack;
using Gameplay.GameControllers.Penitent;
using Gameplay.GameControllers.Penitent.Abilities;
using HarmonyLib;
using System.Collections;
using Tools.Items;
using UnityEngine;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Routes PR03: Debla of the Lights through the resolved <see cref="PrayerHitSpec"/>.
/// </summary>
[HarmonyPatch(typeof(PenitentLightBeamEffect))]
internal static class PenitentLightBeamEffect_OnApplyEffect_Hit_Patch
{
    private static Material _castingTintMaterial;

    [HarmonyPatch("OnApplyEffect")]
    [HarmonyPrefix]
    public static bool OnApplyEffect(
        PenitentLightBeamEffect __instance,
        Penitent ____owner,
        BossAreaSummonAttack ____areaSummonAttack)
    {
        PrayerHitSpec spec = PatchSession.Current.PrayerSpec;
        if (!spec.PR03.IsActive())
            return true;

        ModLogExtensions.WarnIfDebugBuild($"Modifying PR03 hit!");

        ____owner = Core.Logic.Penitent;
        ____areaSummonAttack = ____owner.GetComponentInChildren<PrayerUse>().lightBeamPrayer;

        // create new material for casting tint
        Material castingMaterial = new(_castingTintMaterial)
        {
            color = ResolveCastingColor(spec.PR03PenitentColorWhileCasting)
        };
        __instance.penitentBlueTintMaterial = castingMaterial;

        Core.Logic.CameraManager.ProCamera2DShake.ShakeUsingPreset("SimpleHit");
        BossAreaSummonAttack areaSummonAttack = ____areaSummonAttack;
        Vector3 position = ____areaSummonAttack.transform.position;
        areaSummonAttack.InstantiateDeblaBeamWithCustomHit(spec.PR03, areaSummonAttack.areaPrefab, position);
        __instance.StartCoroutine(ChangePenitentTintCoroutine());
        return false;

        IEnumerator ChangePenitentTintCoroutine()
        {
            yield return new WaitForSeconds(0.4f);
            Material oldMaterial = ____owner.SpriteRenderer.material;
            ____owner.SpriteRenderer.material = __instance.penitentBlueTintMaterial;

            yield return new WaitForSeconds(0.8f);
            ____owner.SpriteRenderer.material = oldMaterial;
            yield break;
        }
    }

    /// <summary>
    /// Clones the vanilla casting tint material so the tint patch can recolour its own instance.
    /// </summary>
    internal static void GetTintMaterial()
    {
        PenitentLightBeamEffect pr03 = Core.InventoryManager.GetInventoryItemFromId("PR03")
            .gameObject.GetComponent<PenitentLightBeamEffect>();
        _castingTintMaterial = pr03.penitentBlueTintMaterial;
    }

    private static Color ResolveCastingColor(string colorWhileCasting)
    {
        Color color = ColorUtility.TryParseHtmlString(
            colorWhileCasting ?? PenitentLightBeamEffectValues.VanillaCastingColor,
            out Color parsed)
            ? parsed
            : new Color32(67, 154, 195, 255); // fallback to the vanilla blue tint color, Tint: (0.2627451, 0.6039216, 0.764706, 1.0)
        color.a = 1f;
        return color;
    }
}
