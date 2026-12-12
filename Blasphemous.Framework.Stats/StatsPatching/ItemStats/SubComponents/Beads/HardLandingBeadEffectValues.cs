using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Beads;

/// <summary>
/// Effect for RB15: Piece of a Tombstone
/// </summary>
public class HardLandingBeadEffectValues : ObjectEffect_StatValues<HardLandingBeadEffect>
{
    public float? fallRecoveryAnimationSpeed;

    /// <inheritdoc/>
    protected override void Read(HardLandingBeadEffect obj)
    {
        base.Read((ObjectEffect_Stat)obj);

        fallRecoveryAnimationSpeed = TraverseUtils.GetValue<float>(obj, "AnimatorNormalizedSpeed", TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    protected override void Write(HardLandingBeadEffect obj)
    {
        base.Write((ObjectEffect_Stat)obj);

        TraverseUtils.SetValueIfNotNull(ref obj, "AnimatorNormalizedSpeed", fallRecoveryAnimationSpeed, TraverseUtils.TraverseAccessType.Field);
    }
}
