using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Blasphemous.NewbieEltonLibs.Serialization;
using Framework.Inventory;
using Tools.Items;
using UnityEngine;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Beads;

/// <summary>
/// Effect for RB42: Bust Carved in Ivory
/// </summary>
public class FamiliarSpawnEffectValues : ObjectEffectValues<FamiliarSpawnEffect>
{
    public SerializableVector3? minionOffsetToPenitent;

    /// <inheritdoc/>
    protected override void Read(FamiliarSpawnEffect obj)
    {
        base.Read((ObjectEffect)obj);

        minionOffsetToPenitent = TraverseUtils.GetValue<Vector2>(obj, "Offset", TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    protected override void Write(FamiliarSpawnEffect obj)
    {
        base.Write((ObjectEffect)obj);

        TraverseUtils.SetValueIfNotNull(ref obj, "Offset", minionOffsetToPenitent, TraverseUtils.TraverseAccessType.Field);
    }
}
