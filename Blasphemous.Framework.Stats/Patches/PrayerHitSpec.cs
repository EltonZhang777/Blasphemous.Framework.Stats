using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.Patches;

/// <summary>
/// The hit and presentation parameters of the five prayers for one patch pass.
/// </summary>
/// <remarks>
/// The spec is keyed by each effect type's canonical prayer target, not by the owning item id, so an
/// effect addition carried by one item's entry can still update the prayer it belongs to. It is a
/// runtime aggregate built from the existing JSON fields, not a second configuration surface.
/// </remarks>
internal sealed class PrayerHitSpec
{
    /// <summary>
    /// A spec with no resolved target; every prayer falls back to its vanilla behaviour.
    /// </summary>
    internal static PrayerHitSpec Empty { get; } = new();

    private bool _pr03;
    private bool _pr07;
    private bool _pr09;
    private bool _pr12;
    private bool _pr14;

    private const float PR12NativePrayerBonusEfficiency = 0.5f;

    internal PrayerHitSpec()
    {
        // The per-prayer efficiencies are the ones the deleted HitPatchController used to seed
        PR03 = CreateEntry(() => _pr03, 1f);
        PR07 = CreateEntry(() => _pr07, 0.35f);
        PR09 = CreateEntry(() => _pr09, 1f);
        PR12 = CreateEntry(() => _pr12, PR12NativePrayerBonusEfficiency);
        PR14 = CreateEntry(() => _pr14, 1f);
    }

    /// <summary>
    /// PR03: Debla of the Lights hit data.
    /// </summary>
    internal HitPatchData PR03 { get; }

    /// <summary>
    /// PR07: Lorquiana hit data.
    /// </summary>
    internal HitPatchData PR07 { get; }

    /// <summary>
    /// PR09: Taranto to My Sister hit data.
    /// </summary>
    internal HitPatchData PR09 { get; }

    /// <summary>
    /// PR12: Cante Jondo of the Three Sisters hit data.
    /// </summary>
    internal HitPatchData PR12 { get; }

    /// <summary>
    /// PR14: Verdiales of the Forsaken Hamlet hit data.
    /// </summary>
    internal HitPatchData PR14 { get; }

    /// <summary>
    /// Hex colour applied to the penitent while PR03 is casting, or <c>null</c> for the vanilla tint.
    /// </summary>
    internal string PR03PenitentColorWhileCasting { get; private set; }

    /// <summary>
    /// Number of beams PR07 fires.
    /// </summary>
    internal int? PR07BeamsCount { get; private set; }

    /// <summary>
    /// Delay between PR07 beams, in seconds.
    /// </summary>
    internal float? PR07DelayBetweenHitsSeconds { get; private set; }

    /// <summary>
    /// Time-slow duration applied when a PR07 beam hits.
    /// </summary>
    internal float? PR07SlowTimeDuration { get; private set; }

    /// <summary>
    /// Sound played when a PR07 beam is shot.
    /// </summary>
    internal string PR07BeamShootSound { get; private set; }

    /// <summary>
    /// Total PR09 storm duration, in seconds.
    /// </summary>
    internal float? PR09TotalPrayerDuration { get; private set; }

    /// <summary>
    /// Scale multiplier for the x offset the PR09 bolts start from.
    /// </summary>
    internal float? PR09InitialXOffsetScale { get; private set; }

    /// <summary>
    /// Number of PR09 lightning bolts.
    /// </summary>
    internal int? PR09TotalLightningBoltsCount { get; private set; }

    /// <summary>
    /// Distance between PR09 lightning bolts.
    /// </summary>
    internal float? PR09DistanceBetweenLightningBolts { get; private set; }

    /// <summary>
    /// Pool size PR09 scales its lightning bolt pool to.
    /// </summary>
    internal int? PR09LightningBoltPoolSize { get; private set; }

    /// <summary>
    /// The explicit PR09 Values <c>hitData</c> object supplied for this pass, or <c>null</c> when
    /// omitted. Raw generated-area damage is effective only when this is <c>null</c>.
    /// </summary>
    internal HitPatchData PR09ExplicitHitData { get; private set; }

    /// <summary>
    /// Resolves the spec from the effect additions of the active patches in one pass. A later addition
    /// for the same target replaces the earlier values.
    /// </summary>
    internal static PrayerHitSpec Resolve(IEnumerable<ObjectEffectValues> additions)
    {
        var spec = new PrayerHitSpec();
        if (additions == null)
            return spec;

        // A later addition for the same target replaces the earlier one instead of merging with it
        Dictionary<Type, ObjectEffectValues> winners = [];
        foreach (ObjectEffectValues addition in additions)
        {
            if (addition != null)
                winners[addition.GetType()] = addition;
        }

        foreach (ObjectEffectValues winner in winners.Values)
            spec.Apply(winner);

        return spec;
    }

    private void Apply(ObjectEffectValues addition)
    {
        switch (addition)
        {
            case PenitentLightBeamEffectValues pr03:
                _pr03 = true;
                pr03.hitData?.CopyNonNullValuesTo(PR03);
                PrayerRawInputPrecedence.ApplyRawPrayerDamage(PR03, pr03.rawDamage, pr03.hitData);
                PR03PenitentColorWhileCasting = pr03.penitentColorWhileCasting;
                break;

            case PenitentMultishotEffectValues pr07:
                _pr07 = true;
                pr07.hitData?.CopyNonNullValuesTo(PR07);
                PrayerRawInputPrecedence.ApplyRawPrayerDamagePreservingEfficiency(PR07, pr07.rawDamage, pr07.hitData);
                PR07BeamsCount = pr07.beamsCount;
                PR07DelayBetweenHitsSeconds = pr07.delayBetweenHitsSeconds;
                PR07SlowTimeDuration = pr07.slowTimeDuration;
                PR07BeamShootSound = pr07.beamShootSound;
                break;

            case PenitentDivineLightEffectValues pr09:
                _pr09 = true;
                PR09ExplicitHitData = pr09.hitData;
                pr09.hitData?.CopyNonNullValuesTo(PR09);
                PR09TotalPrayerDuration = pr09.totalPrayerDuration;
                PR09InitialXOffsetScale = pr09.initialXOffsetScale;
                PR09TotalLightningBoltsCount = pr09.totalLightningBoltsCount;
                PR09DistanceBetweenLightningBolts = pr09.distanceBetweenLightningBolts;
                PR09LightningBoltPoolSize = pr09.LightningBoltPoolSize;
                break;

            case PenitentAreaAttackValues pr12:
                _pr12 = true;
                pr12.hitData?.CopyNonNullValuesTo(PR12);
                PrayerRawInputPrecedence.ApplyRawPrayerDamage(
                    PR12, pr12.ValidRawDamage, pr12.hitData, PR12NativePrayerBonusEfficiency);
                break;

            case PenitentCrawlerOrbsEffectValues pr14:
                _pr14 = true;
                pr14.hitData?.CopyNonNullValuesTo(PR14);
                PrayerRawInputPrecedence.ApplyRawPrayerDamage(PR14, pr14.rawDamage, pr14.hitData);
                break;
        }
    }

    /// <summary>
    /// Creates one prayer hit target with the framework defaults the old static hit data carried:
    /// a zero base damage, a zero attack damage multiplier and the per-prayer bonus efficiency.
    /// </summary>
    private static HitPatchData CreateEntry(Func<bool> isActive, float prayerBonusEfficiency)
    {
        return new HitPatchData
        {
            baseDamage = 0f,
            attackDamageMultiplier = 0f,
            prayerBonusEfficiency = prayerBonusEfficiency,
            IsActive = isActive,
        };
    }
}
