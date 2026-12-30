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
/// route slice can reuse this precedence decision. The three-argument overload applies effective
/// raw damage with efficiency <c>1</c>, driving <c>rawDamage * PrayerStrengthMultiplier</c> as on
/// PR03. A route whose native raw damage has a lower efficiency uses the route-efficiency
/// overload instead: PR12 passes its seeded <c>0.5</c>, so the existing hit arithmetic evaluates
/// <c>rawDamage * (1 + 0.5 * (PrayerStrengthMultiplier - 1))</c>. Explicit hit data is left alone
/// and keeps that route efficiency where it supplies one.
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
    /// PR03 and later hit-route slices reuse this precedence decision after copying their explicit
    /// hit data into the seeded entry. Routes whose native raw damage uses efficiency <c>1</c> may
    /// use this overload; PR12 calls the route-efficiency overload with its seeded <c>0.5</c>.
    /// Legacy fallbacks are not touched by this contract: a route that supplies neither a raw value
    /// nor hit data keeps its existing result.
    /// </remarks>
    internal static bool ApplyRawPrayerDamage(
        HitPatchData activeEntry,
        float? rawPrayerDamage,
        HitPatchData explicitHitData)
    {
        if (activeEntry == null)
            throw new ArgumentNullException(nameof(activeEntry));

        return ApplyRawPrayerDamage(activeEntry, rawPrayerDamage, explicitHitData, 1f);
    }

    /// <summary>
    /// Applies the raw layer to one active Prayer hit entry when it is effective, retaining the
    /// supplied route's native Prayer-bonus efficiency instead of pinning undamped efficiency
    /// <c>1</c>. The raw value becomes <see cref="HitPatchData.basePrayerDamage"/> and the existing
    /// hit-data arithmetic evaluates
    /// <c>rawDamage * (1 + routePrayerBonusEfficiency * (PrayerStrengthMultiplier - 1))</c>.
    /// Returns <c>true</c> when the raw input drove the entry. An omitted raw input or any explicit
    /// hit data leaves the entry completely unchanged, including its efficiency and established
    /// outcome-override meaning. Zero raw damage is effective and therefore drives an explicit
    /// scaled zero.
    /// </summary>
    /// <param name="activeEntry">The active hit-route entry to update when raw input wins.</param>
    /// <param name="rawPrayerDamage">The route's validated raw damage input, including zero.</param>
    /// <param name="explicitHitData">The explicit outcome layer, which always masks raw input.</param>
    /// <param name="routePrayerBonusEfficiency">
    /// The native Prayer-bonus efficiency of the route's raw damage; PR12 passes its seeded
    /// <c>0.5</c>.
    /// </param>
    internal static bool ApplyRawPrayerDamage(
        HitPatchData activeEntry,
        float? rawPrayerDamage,
        HitPatchData explicitHitData,
        float routePrayerBonusEfficiency)
    {
        if (activeEntry == null)
            throw new ArgumentNullException(nameof(activeEntry));

        if (!IsRawInputEffective(rawPrayerDamage, explicitHitData))
            return false;

        activeEntry.basePrayerDamage = rawPrayerDamage.Value;
        activeEntry.prayerBonusEfficiency = routePrayerBonusEfficiency;
        return true;
    }
}
