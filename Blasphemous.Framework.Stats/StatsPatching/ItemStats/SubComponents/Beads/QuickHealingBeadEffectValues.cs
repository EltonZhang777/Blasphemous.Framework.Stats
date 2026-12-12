using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Beads;

/// <summary>
/// Effect for RB106: Bead of Gold Thread
/// </summary>
public class QuickHealingBeadEffectValues : ObjectEffectValues<QuickHealingBeadEffect>
{
    public float? flaskUseSpeedMultiplier;

    /// <inheritdoc/>
    protected override void Read(QuickHealingBeadEffect obj)
    {
        base.Read((ObjectEffect)obj);

        flaskUseSpeedMultiplier = TraverseUtils.GetValue<float>(obj, "AnimatorSpeed", TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    protected override void Write(QuickHealingBeadEffect obj)
    {
        base.Write((ObjectEffect)obj);

        TraverseUtils.SetValueIfNotNull(ref obj, "AnimatorSpeed", flaskUseSpeedMultiplier, TraverseUtils.TraverseAccessType.Field);
    }
}
