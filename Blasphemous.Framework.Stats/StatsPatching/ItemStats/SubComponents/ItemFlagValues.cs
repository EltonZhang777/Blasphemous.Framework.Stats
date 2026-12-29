using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Tools.Items;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;

/// <summary>
/// Values of a vanilla <see cref="ItemFlag"/>: the shared <see cref="ObjectEffect"/> fields plus the
/// flag name written through <c>EventManager.SetFlag</c>.
/// </summary>
public class ItemFlagValues : ObjectEffectValues<ItemFlag>
{
    /// <summary>
    /// The flag key owned by this component. A null or empty name is faithful inert data: the engine
    /// returns early from <c>SetFlag</c>, while the effect itself still reports as applied.
    /// </summary>
    public string flagName;

    /// <inheritdoc/>
    protected override void Read(ItemFlag obj)
    {
        base.Read((ObjectEffect)obj);

        flagName = TraverseUtils.GetValue<string>(obj, "flagName", TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    protected override void Write(ItemFlag obj)
    {
        base.Write((ObjectEffect)obj);

        if (IsNullRestoreRequested(nameof(flagName)))
            TraverseUtils.SetValue(ref obj, "flagName", (string)null, TraverseUtils.TraverseAccessType.Field);
        else
            TraverseUtils.SetValueIfNotNull(ref obj, "flagName", flagName, TraverseUtils.TraverseAccessType.Field);
    }
}
