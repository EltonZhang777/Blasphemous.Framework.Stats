using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using System.Collections.Generic;
using Tools.Items;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Relics;

/// <summary>
/// Effect for QI75, QI76, and QI77: Chalice of Inverted Verses
/// </summary>
public class ChaliceEffectValues : ObjectEffectValues<ChaliceEffect>
{
    public List<string> targetEnemyNames;

    /// <inheritdoc/>
    protected override void Read(ChaliceEffect obj)
    {
        base.Read((ObjectEffect)obj);

        targetEnemyNames = TraverseUtils.GetValue<List<string>>(obj, "EnemiesNames", TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    protected override void Write(ChaliceEffect obj)
    {
        base.Write((ObjectEffect)obj);

        TraverseUtils.SetValueIfNotNull(ref obj, "EnemiesNames", targetEnemyNames, TraverseUtils.TraverseAccessType.Field);
    }
}
