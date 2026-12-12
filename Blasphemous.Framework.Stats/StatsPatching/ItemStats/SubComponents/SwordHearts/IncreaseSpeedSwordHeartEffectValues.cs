using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Gameplay.GameControllers.Penitent.Abilities;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;

/// <summary>
/// Effect for HE101: Brilliant Heart of Dawn
/// </summary>
public class IncreaseSpeedSwordHeartEffectValues : ObjectEffectValues<IncreaseSpeedSwordHeartEffect>
{
    public Dash.MoveSetting? movementSetting;

    /// <inheritdoc/>
    protected override void Read(IncreaseSpeedSwordHeartEffect obj)
    {
        base.Read((ObjectEffect)obj);

        movementSetting = TraverseUtils.GetValue<Dash.MoveSetting>(obj, "MotionSettings", TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    protected override void Write(IncreaseSpeedSwordHeartEffect obj)
    {
        base.Write((ObjectEffect)obj);

        TraverseUtils.SetValueIfNotNull(ref obj, "MotionSettings", movementSetting, TraverseUtils.TraverseAccessType.Field);
    }
}
