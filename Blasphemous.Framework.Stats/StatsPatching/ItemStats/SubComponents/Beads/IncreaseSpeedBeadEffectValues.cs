using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Gameplay.GameControllers.Penitent.Abilities;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Beads;

/// <summary>
/// Effect for RB203: The Young Mason's Wheel
/// </summary>
public class IncreaseSpeedBeadEffectValues : ObjectEffectValues<IncreaseSpeedBeadEffect>
{
    public Dash.MoveSetting? movementSetting;

    /// <inheritdoc/>
    protected override void Read(IncreaseSpeedBeadEffect obj)
    {
        base.Read((ObjectEffect)obj);

        movementSetting = TraverseUtils.GetValue<Dash.MoveSetting>(obj, "BeadMoveSettings", TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    protected override void Write(IncreaseSpeedBeadEffect obj)
    {
        base.Write((ObjectEffect)obj);

        TraverseUtils.SetValueIfNotNull(ref obj, "BeadMoveSettings", movementSetting, TraverseUtils.TraverseAccessType.Field);
    }
}
