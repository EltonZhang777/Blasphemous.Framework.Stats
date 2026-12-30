using Blasphemous.Framework.Stats.Patches;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Framework.Managers;
using Gameplay.GameControllers.Bosses.Quirce.Attack;
using Gameplay.GameControllers.Penitent.Abilities;
using Newtonsoft.Json;
using Tools.Items;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;

// WIP
/// <summary>
/// Effect for PR07: Lorquiana
/// </summary>
public class PenitentMultishotEffectValues : ObjectEffectValues<PenitentMultishotEffect>
{
    /// <summary>
    /// Total number of beams fired by the prayer
    /// </summary>
    public int? beamsCount;

    /// <summary>
    /// Delay between each beam shot in seconds
    /// </summary>
    public float? delayBetweenHitsSeconds;

    /// <summary>
    /// The duration in which time is slowed when a beam hits a target
    /// </summary>
    public float? slowTimeDuration;

    /// <summary>
    /// Sound played when a beam is shot
    /// </summary>
    public string beamShootSound;

    /// <summary>
    /// Optional raw beam damage for the effect's own <c>DamageAmount</c> input. Null omits the
    /// write and leaves the component's native value alone. This is the effective raw source for
    /// PR07; the attack prefab's shadowed default damage is not an independent input.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public int? rawDamage;

    public HitPatchData hitData;

    /// <inheritdoc/>
    protected override void Read(PenitentMultishotEffect obj)
    {
        base.Read((ObjectEffect)obj);

        beamsCount = 3;
        delayBetweenHitsSeconds = 0.15f;
        rawDamage = TraverseUtils.GetValue<int>(obj, "DamageAmount", TraverseUtils.TraverseAccessType.Field);
        hitData = new()
        {
            basePrayerDamage = (float)rawDamage.Value,
            prayerBonusEfficiency = 0.35f
        };

        BossInstantProjectileAttack bossInstantProjectileAttack = Core.Logic.Penitent.GetComponentInChildren<PrayerUse>().multishotPrayer;
        slowTimeDuration = TraverseUtils.GetValue<float>(bossInstantProjectileAttack, "slowTimeDuration", TraverseUtils.TraverseAccessType.Field);
        beamShootSound = TraverseUtils.GetValue<string>(bossInstantProjectileAttack, "shotSound", TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    protected override void Write(PenitentMultishotEffect obj)
    {
        base.Write((ObjectEffect)obj);

        TraverseUtils.SetValueIfNotNull(ref obj, "DamageAmount", rawDamage, TraverseUtils.TraverseAccessType.Field);
    }
}
