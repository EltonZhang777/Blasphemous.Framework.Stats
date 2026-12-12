using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Tools.Items;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;

// WIP
/// <summary>
/// Effect for PR11: Tiento to your Thorned Hairs
/// </summary>
public class PenitentGuardianEffectValues : ObjectEffectValues<PenitentGuardianEffect>
{
    /// <summary>
    /// Y offset of the thorned lady VFX to Penitent
    /// </summary>
    public float? yOffset;

    /// <inheritdoc/>
    protected override void Read(PenitentGuardianEffect obj)
    {
        base.Read((ObjectEffect)obj);

        yOffset = TraverseUtils.GetValue<float>(obj, "YOffset", TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    protected override void Write(PenitentGuardianEffect obj)
    {
        base.Write((ObjectEffect)obj);

        TraverseUtils.SetValueIfNotNull(ref obj, "YOffset", yOffset, TraverseUtils.TraverseAccessType.Field);
    }
}
