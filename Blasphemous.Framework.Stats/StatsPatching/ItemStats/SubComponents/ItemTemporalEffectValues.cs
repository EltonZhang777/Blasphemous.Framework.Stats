using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using System.Collections.Generic;
using Tools.Items;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;

public class ItemTemporalEffectValues : ObjectEffectValues<ItemTemporalEffect>
{
    public List<ItemTemporalEffect.PenitentEffects> temporalEffects;

    /// <inheritdoc/>
    protected override void Read(ItemTemporalEffect obj)
    {
        base.Read((ObjectEffect)obj);

        temporalEffects = TraverseUtils.GetValue<List<ItemTemporalEffect.PenitentEffects>>(obj, "effects", TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    protected override void Write(ItemTemporalEffect obj)
    {
        base.Write((ObjectEffect)obj);

        TraverseUtils.SetValueIfNotNull(ref obj, "effects", temporalEffects, TraverseUtils.TraverseAccessType.Field);
    }
}
