using Blasphemous.Framework.Stats.Patches;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Tools.Items;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;

// WIP
/// <summary>
/// Effect for PR14: Verdiales of the Forsaken Hamlet
/// </summary>
public class PenitentCrawlerOrbsEffectValues : ObjectEffectValues<PenitentCrawlerOrbsEffect>
{
    public HitPatchData hitData;

    /// <inheritdoc/>
    protected override void Read(PenitentCrawlerOrbsEffect obj)
    {
        base.Read((ObjectEffect)obj);

        hitData = new()
        {
            basePrayerDamage = (float)TraverseUtils.GetValue<int>(obj, "DamageAmount", TraverseUtils.TraverseAccessType.Field),
            prayerBonusEfficiency = 1f
        };
    }

    /// <inheritdoc/>
    protected override void Write(PenitentCrawlerOrbsEffect obj)
    {
        base.Write((ObjectEffect)obj);

        TraverseUtils.SetValueIfNotNull(ref obj, "DamageAmount", (int?)hitData.basePrayerDamage, TraverseUtils.TraverseAccessType.Field);

        // Register hit changes to patch controller
        hitData.CopyNonNullValuesTo(PatchController.Hits.PR14);
    }
}
