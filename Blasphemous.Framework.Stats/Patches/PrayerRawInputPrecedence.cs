using System;

namespace Blasphemous.Framework.Stats.Patches;

/// <summary>
/// Shared precedence contract between a Prayer's raw damage input and its explicit
/// <see cref="HitPatchData"/> outcome layer.
/// </summary>
/// <remarks>
/// A raw input is the Prayer's own effective damage before its native Prayer-strength scaling
/// (for example PR03's <c>PenitentLightBeamEffect.DamageAmount</c>). It is the lower layer: the
/// raw value drives the route's existing hit-data arithmetic only when it is explicitly supplied
/// (a non-null value, including zero) and no explicit <see cref="HitPatchData"/> outcome was
/// supplied. An explicit <see cref="HitPatchData"/> always wins and keeps its established
/// meaning, including explicit zero damage, multiplier or Prayer-efficiency overrides and an
/// explicit hit data object without a damage value. When neither layer is supplied the active
/// route keeps its existing legacy fallback exactly as it was before raw inputs existed. Any hit-
/// route slice can reuse this contract: effective raw damage is the undamped native Prayer input,
/// so it drives <c>rawDamage * PrayerStrengthMultiplier</c> regardless of the route's legacy
/// seeded efficiency. Explicit hit data is left alone and keeps that route efficiency where it
/// supplies one.
/// </remarks>
internal static class PrayerRawInputPrecedence
{
    /// <summary>
    /// Whether a raw Prayer damage input is effective for one active hit-route entry: it must be
    /// explicitly supplied and no explicit <see cref="HitPatchData"/> outcome may mask it.
    /// </summary>
    internal static bool IsRawInputEffective(float? rawPrayerDamage, HitPatchData explicitHitData)
    {
        return rawPrayerDamage.HasValue && explicitHitData == null;
    }

    /// <summary>
    /// Applies the raw layer to one active Prayer hit entry when it is effective: the raw value
    /// becomes <see cref="HitPatchData.basePrayerDamage"/> and the efficiency is pinned to
    /// <c>1</c>, so the existing hit-data arithmetic evaluates the native-equivalent
    /// <c>rawDamage * PrayerStrengthMultiplier</c> result even on routes whose legacy seed used a
    /// lower efficiency. Returns <c>true</c> when the raw input drove the entry; an omitted raw
    /// input or any explicit hit data leaves the entry completely unchanged, including its
    /// efficiency and established outcome-override meaning.
    /// </summary>
    /// <remarks>
    /// Later hit-route slices (PR07, PR09, PR12 and PR14) reuse this method after copying their
    /// explicit hit data into the seeded entry. Their legacy fallbacks are not touched by this
    /// contract: a route that supplies neither a raw value nor hit data keeps its existing result.
    /// </remarks>
    internal static bool ApplyRawPrayerDamage(
        HitPatchData activeEntry,
        float? rawPrayerDamage,
        HitPatchData explicitHitData)
    {
        if (activeEntry == null)
            throw new ArgumentNullException(nameof(activeEntry));

        if (!IsRawInputEffective(rawPrayerDamage, explicitHitData))
            return false;

        activeEntry.basePrayerDamage = rawPrayerDamage.Value;
        activeEntry.prayerBonusEfficiency = 1f;
        return true;
    }
}
