using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;

/// <summary>
/// One rule that authors the computed timing and intensity behavior of a named Relic bell while its
/// owning patch is active.
/// </summary>
/// <remarks>
/// Every authored field is nullable (or, for the mapping, <c>null</c>) so an omitted field keeps its
/// vanilla fallback instead of silently becoming zero. A rule must author at least one field.
/// Glow selection, halo resources, audio and debug state are not part of this contract.
/// </remarks>
public sealed class RelicBellRule
{
    /// <summary>
    /// Stable identifier of the bell Relic. See <see cref="RelicBellIds"/> for supported values.
    /// </summary>
    public string bell;

    /// <summary>
    /// Seconds between detection scans and the threshold that resets the scan timer. The authored
    /// value must be finite and within <see cref="RelicBellDomains.MinDetectionInterval"/> through
    /// <see cref="RelicBellDomains.MaxDetectionInterval"/> inclusive. <c>null</c> keeps vanilla 3 seconds.
    /// </summary>
    public float? detectionInterval;

    /// <summary>
    /// Seconds of warning accumulation required before the bell starts warning. The authored value
    /// must be finite and within <see cref="RelicBellDomains.MinInitialWarningDelay"/> through
    /// <see cref="RelicBellDomains.MaxInitialWarningDelay"/> inclusive. <c>null</c> keeps vanilla 3 seconds.
    /// </summary>
    public float? initialWarningDelay;

    /// <summary>
    /// Number of effective intensity levels consumed by the vanilla bell calculation. The authored
    /// value must be an integer from <see cref="RelicBellDomains.MinIntensityLevels"/> through
    /// <see cref="RelicBellDomains.MaxIntensityLevels"/> inclusive. <c>null</c> keeps vanilla 5 levels.
    /// </summary>
    public int? intensityLevels;

    /// <summary>
    /// Optional distance-to-level mapping. When present it must contain
    /// <see cref="RelicBellDomains.MinMappingBands"/> through <see cref="RelicBellDomains.MaxMappingBands"/>
    /// bands with strictly increasing upper bounds, a final upper bound of exactly 1, and each level
    /// within the rule's effective intensity level count. <c>null</c> keeps the vanilla calculation.
    /// </summary>
    public List<RelicBellIntensityBand> distanceToLevel;
}

/// <summary>
/// One half-open normalized-distance band of an authored bell intensity mapping.
/// </summary>
public sealed class RelicBellIntensityBand
{
    /// <summary>
    /// Exclusive upper bound of the band in normalized distance space. The band after the first starts
    /// at the preceding band's upper bound. Values must be finite, greater than zero, strictly
    /// increasing, and not greater than 1; the final band must end at exactly 1.
    /// </summary>
    public float upperNormalizedDistance;

    /// <summary>
    /// Effective intensity level produced inside this band. Must be within 1 through the rule's
    /// effective intensity level count inclusive.
    /// </summary>
    public int level;
}

/// <summary>
/// Stable identifiers for hardware-free Relic mechanics targets.
/// </summary>
public static class RelicBellIds
{
    /// <summary>
    /// RE02, the Incorrupt Hand Bell. Its vanilla detection cadence and warning delay are both
    /// 3 seconds and its intensity calculation uses 5 levels.
    /// </summary>
    public const string IncorruptHandBell = "RE02";
}

/// <summary>
/// Inclusive authored-value domains and supported cardinalities for <see cref="RelicBellRule"/>.
/// </summary>
public static class RelicBellDomains
{
    /// <summary>Smallest accepted detection interval, in seconds.</summary>
    public const float MinDetectionInterval = 0.05f;

    /// <summary>Largest accepted detection interval, in seconds.</summary>
    public const float MaxDetectionInterval = 60f;

    /// <summary>Smallest accepted initial warning delay, in seconds.</summary>
    public const float MinInitialWarningDelay = 0f;

    /// <summary>Largest accepted initial warning delay, in seconds.</summary>
    public const float MaxInitialWarningDelay = 60f;

    /// <summary>Smallest accepted effective intensity level count.</summary>
    public const int MinIntensityLevels = 1;

    /// <summary>Largest accepted effective intensity level count.</summary>
    public const int MaxIntensityLevels = 5;

    /// <summary>Smallest accepted number of mapping bands when <c>distanceToLevel</c> is authored.</summary>
    public const int MinMappingBands = 1;

    /// <summary>Largest accepted number of mapping bands.</summary>
    public const int MaxMappingBands = 5;
}
