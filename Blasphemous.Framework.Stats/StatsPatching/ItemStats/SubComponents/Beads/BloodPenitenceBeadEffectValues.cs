using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Tools.Items;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Beads;

/// <summary>
/// Effect for RB102: Reliquary of the Suffering Heart
/// </summary>
public class BloodPenitenceBeadEffectValues : ObjectEffectValues<BloodPenitenceBeadEffect>
{
    public float? regenFactorIncrease;

    /// <inheritdoc/>
    protected override void Read(BloodPenitenceBeadEffect obj)
    {
        base.Read((ObjectEffect)obj);

        regenFactorIncrease = TraverseUtils.GetValue<float>(obj, "regenFactorIncrease", TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    protected override void Write(BloodPenitenceBeadEffect obj)
    {
        base.Write((ObjectEffect)obj);

        TraverseUtils.SetValueIfNotNull(ref obj, "regenFactorIncrease", regenFactorIncrease, TraverseUtils.TraverseAccessType.Field);
    }
}
