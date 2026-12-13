using Framework.Inventory;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;

// PLACEHOLDER: forwards to the base effect values for now; reserved for PR15-specific fields.
/// <summary>
/// Effect for PR15: Romance to the Crimson Mist
/// </summary>
public class ToxicCloudEffectValues : ObjectEffect_StatValues<ToxicCloudEffect>
{
    /// <inheritdoc/>
    protected override void Read(ToxicCloudEffect obj)
    {
        base.Read((ObjectEffect_Stat)obj);
    }

    /// <inheritdoc/>
    protected override void Write(ToxicCloudEffect obj)
    {
        base.Write((ObjectEffect_Stat)obj);
    }
}
