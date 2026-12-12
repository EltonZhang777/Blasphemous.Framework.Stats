using Blasphemous.Framework.Stats.Patches;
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
    internal const string VanillaCastingColor = "#439AC3FF";

    /// <inheritdoc/>
    protected override void Read(PenitentLightBeamEffect obj)
    {
        base.Read((ObjectEffect)obj);

        penitentColorWhileCasting = VanillaCastingColor;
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
    }
}
