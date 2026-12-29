using System.Globalization;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats;

/// <summary>
/// Pure gates queried by native Prayer adapters. A gate has no Unity or game dependency; it only
/// decides whether a published override applies and what effective value it supplies.
/// </summary>
internal static class PrayerRuntimeGates
{
    internal const string PR04Id = "PR04";
    internal const string PR04DrainState = "equipped-sword Life-drain coefficient";

    /// <summary>
    /// Resolves the coefficient used by PR04's native equipped-sword Life-drain branch.
    /// Returns <c>false</c> when no override is published, preserving the native field.
    /// </summary>
    internal static bool TryResolvePR04EquippedSwordDrain(
        float? publishedOverride,
        out float coefficient)
    {
        if (!publishedOverride.HasValue)
        {
            coefficient = 0f;
            return false;
        }

        coefficient = publishedOverride.Value;
        return true;
    }

    /// <summary>
    /// Whether a PR04 equipped-sword Life-drain coefficient satisfies the native
    /// finite, non-negative invariant. No balance upper bound is imposed.
    /// </summary>
    internal static bool IsValidPR04EquippedSwordDrain(float coefficient)
    {
        return !float.IsNaN(coefficient)
            && !float.IsInfinity(coefficient)
            && coefficient >= 0f;
    }

    /// <summary>
    /// Formats a coefficient invariantly for diagnostics.
    /// </summary>
    internal static string FormatCoefficient(float coefficient)
    {
        return coefficient.ToString("R", CultureInfo.InvariantCulture);
    }
}
