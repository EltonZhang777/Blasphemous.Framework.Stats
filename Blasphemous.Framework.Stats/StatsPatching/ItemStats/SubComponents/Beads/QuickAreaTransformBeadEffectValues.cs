using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Beads;

/// <summary>
/// Effect for RB108: Fire Enclosed in Enamel
/// </summary>
public class QuickAreaTransformBeadEffectValues : ObjectEffectValues<QuickAreaTransformBeadEffect>
{
    public float? prayerCastSpeedMultiplier;

    /// <inheritdoc/>
    protected override void Read(QuickAreaTransformBeadEffect obj)
    {
        base.Read((ObjectEffect)obj);

        prayerCastSpeedMultiplier = TraverseUtils.GetValue<float>(obj, "AuraTransformAnimationSpeed", TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    protected override void Write(QuickAreaTransformBeadEffect obj)
    {
        base.Write((ObjectEffect)obj);

        TraverseUtils.SetValueIfNotNull(ref obj, "AuraTransformAnimationSpeed", prayerCastSpeedMultiplier, TraverseUtils.TraverseAccessType.Field);
    }
}
