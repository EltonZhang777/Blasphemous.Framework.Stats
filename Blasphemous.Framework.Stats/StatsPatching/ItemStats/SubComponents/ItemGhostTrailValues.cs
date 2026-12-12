using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Tools.Items;
using UnityEngine;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;

public class ItemGhostTrailValues : ObjectEffectValues<ItemGhostTrail>
{
    public string trailColor;

    private Color? TrailColor => !string.IsNullOrEmpty(trailColor)
        ? ColorUtility.TryParseHtmlString(trailColor, out global::UnityEngine.Color color)
            ? color
            : null
        : null;

    /// <inheritdoc/>
    protected override void Read(ItemGhostTrail obj)
    {
        base.Read((ObjectEffect)obj);

        trailColor = ColorUtility.ToHtmlStringRGBA(TraverseUtils.GetValue<Color>(obj, "color", TraverseUtils.TraverseAccessType.Field));
    }

    /// <inheritdoc/>
    protected override void Write(ItemGhostTrail obj)
    {
        base.Write((ObjectEffect)obj);

        TraverseUtils.SetValueIfNotNull(ref obj, "color", TrailColor, TraverseUtils.TraverseAccessType.Field);
    }
}
