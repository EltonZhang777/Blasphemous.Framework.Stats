using Blasphemous.Framework.Stats.Patches;
using Blasphemous.Framework.Stats.Patches.ItemPatches;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Tools.Items;
using UnityEngine;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;

// WIP
/// <summary>
/// Effect for PR03: Debla of the Lights
/// </summary>
public class PenitentLightBeamEffectValues : ObjectEffectValues<PenitentLightBeamEffect>
{
    public string penitentColorWhileCasting;
    public HitPatchData hitData;
    private string _vanillaDefaultColor = "#439AC3FF";

    /// <inheritdoc/>
    protected override void Read(PenitentLightBeamEffect obj)
    {
        base.Read((ObjectEffect)obj);

        penitentColorWhileCasting = _vanillaDefaultColor;
        hitData = new()
        {
            basePrayerDamage = (float)TraverseUtils.GetValue<int>(obj, "DamageAmount", TraverseUtils.TraverseAccessType.Field),
            prayerBonusEfficiency = 1f
        };
    }

    /// <inheritdoc/>
    protected override void Write(PenitentLightBeamEffect obj)
    {
        base.Write((ObjectEffect)obj);

        hitData.CopyNonNullValuesTo(PatchController.Hits.PR03);

        // copy color while casting to the Harmony patch
        Color color = ColorUtility.TryParseHtmlString(penitentColorWhileCasting ?? _vanillaDefaultColor, out Color c)
            ? c
            : new Color32(67, 154, 195, 255); // fallback to the vanilla blue tint color, Tint: (0.2627451, 0.6039216, 0.764706, 1.0)
        color.a = 1f;
        PR03_HitPatch.penitentColorWhileCasting = color;
    }
}
