using Blasphemous.Framework.Stats.Patches;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Newtonsoft.Json;
using Tools.Items;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;

/// <summary>
/// Effect for PR14: Verdiales of the Forsaken Hamlet
/// </summary>
public class PenitentCrawlerOrbsEffectValues : ObjectEffectValues<PenitentCrawlerOrbsEffect>
{
    /// <summary>
    /// Optional raw orb damage for the effect's own <c>DamageAmount</c> input. Null omits the
    /// write and leaves the component's native value alone. This is the effective raw source for
    /// PR14; the projectile prefab's shadowed damage is not a second input.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public int? rawDamage;

    /// <summary>
    /// Optional explicit hit outcome for the generated orb hit. When non-null it masks
    /// <see cref="rawDamage"/> and is consumed by the PR14 hit route rather than written to the
    /// native orb effect. Null leaves the route's native vanilla fallback in charge when raw
    /// damage is also absent.
    /// </summary>
    public HitPatchData hitData;

    /// <inheritdoc/>
    protected override void Read(PenitentCrawlerOrbsEffect obj)
    {
        base.Read((ObjectEffect)obj);

        int nativeDamage = TraverseUtils.GetValue<int>(obj, "DamageAmount", TraverseUtils.TraverseAccessType.Field);
        rawDamage = nativeDamage;
        hitData = new()
        {
            basePrayerDamage = (float)nativeDamage,
            prayerBonusEfficiency = 1f
        };
    }

    /// <inheritdoc/>
    protected override void Write(PenitentCrawlerOrbsEffect obj)
    {
        base.Write((ObjectEffect)obj);

        TraverseUtils.SetValueIfNotNull(ref obj, "DamageAmount", rawDamage, TraverseUtils.TraverseAccessType.Field);
    }
}
