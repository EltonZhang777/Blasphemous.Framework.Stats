using Framework.Inventory;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;

// PLACEHOLDER: forwards to the base effect values for now; reserved for PR16-specific fields.
/// <summary>
/// Effect for PR16: Zambra to the Resplendent Crown
/// </summary>
public class ZambraTearsHarvestEffectValues : ObjectEffectValues<ZambraTearsHarvestEffect>
{
    /// <inheritdoc/>
    protected override void Read(ZambraTearsHarvestEffect obj)
    {
        base.Read((ObjectEffect)obj);
    }

    /// <inheritdoc/>
    protected override void Write(ZambraTearsHarvestEffect obj)
    {
        base.Write((ObjectEffect)obj);
    }
}
