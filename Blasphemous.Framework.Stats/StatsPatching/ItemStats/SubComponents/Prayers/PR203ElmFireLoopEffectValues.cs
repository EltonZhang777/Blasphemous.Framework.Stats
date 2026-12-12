using Framework.Inventory;
using Tools.Items;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;

// PLACEHOLDER: forwards to the base effect values for now; reserved for PR203-specific fields.
/// <summary>
/// Effect for PR203: Tirana of the Celestial Bastion
/// </summary>
public class PR203ElmFireLoopEffectValues : ObjectEffectValues<PR203ElmFireLoopEffect>
{
    /// <inheritdoc/>
    protected override void Read(PR203ElmFireLoopEffect obj)
    {
        base.Read((ObjectEffect)obj);
    }

    /// <inheritdoc/>
    protected override void Write(PR203ElmFireLoopEffect obj)
    {
        base.Write((ObjectEffect)obj);
    }
}
