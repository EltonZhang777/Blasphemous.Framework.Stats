using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Tools.Items;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;

public class ItemFlagValues : ObjectEffectValues<ItemFlag>
{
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

        TraverseUtils.SetValueIfNotNull(ref obj, "flagName", flagName, TraverseUtils.TraverseAccessType.Field);
    }
}
