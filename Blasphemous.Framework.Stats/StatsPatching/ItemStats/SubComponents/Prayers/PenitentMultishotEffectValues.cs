using Blasphemous.Framework.Stats.Patches;
using Blasphemous.Framework.Stats.Patches.ItemPatches;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Framework.Managers;
using Gameplay.GameControllers.Bosses.Quirce.Attack;
using Gameplay.GameControllers.Penitent.Abilities;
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

    public HitPatchData hitData;

    /// <inheritdoc/>
    protected override void Read(PenitentMultishotEffect obj)
    {
        base.Read((ObjectEffect)obj);

        beamsCount = 3;
        delayBetweenHitsSeconds = 0.15f;
        hitData = new()
        {
            basePrayerDamage = TraverseUtils.GetValue<int>(obj, "DamageAmount", TraverseUtils.TraverseAccessType.Field),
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

        PR07_HitPatch.beamsCount = beamsCount;
        PR07_HitPatch.delayBetweenHitsSeconds = delayBetweenHitsSeconds;
        hitData.CopyNonNullValuesTo(PatchController.Hits.PR07);

        PR07_HitPatch.slowTimeDuration = slowTimeDuration;
        PR07_HitPatch.beamShootSound = beamShootSound;
    }
}
