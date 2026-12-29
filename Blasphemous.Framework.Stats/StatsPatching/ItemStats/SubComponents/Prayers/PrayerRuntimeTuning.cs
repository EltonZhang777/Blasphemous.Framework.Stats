using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;

/// <summary>
/// Optional Prayer-owned runtime tuning carried by an <see cref="InventoryItemData"/>.
/// </summary>
/// <remarks>
/// Runtime tuning is separate from the Values hierarchy: it is never exported, matched as an
/// effect value, or passed to an effect component writer. Each typed subsection belongs only to
/// the native Prayer that owns the behavior it tunes. A null section or null field omits the
/// override; a supplied value, including zero, is an active override.
/// </remarks>
public sealed class PrayerRuntimeTuning
{
    /// <summary>
    /// Runtime tuning owned by the native Prayer <c>PR04</c> (Distressing Saeta).
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public PR04PrayerRuntimeTuning pr04;

    /// <summary>
    /// Unknown sections are retained so the runtime port can reject them with a concrete
    /// diagnostic instead of silently treating a typo as an omission.
    /// </summary>
    [JsonExtensionData]
    private IDictionary<string, JToken> UnrecognizedMembers { get; set; }

    internal bool HasUnrecognizedMembers
    {
        get { return UnrecognizedMembers != null && UnrecognizedMembers.Count > 0; }
    }

    internal string DescribeUnrecognizedMembers()
    {
        if (!HasUnrecognizedMembers)
            return string.Empty;

        var names = new List<string>(UnrecognizedMembers.Keys);
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names.ToArray());
    }
}

/// <summary>
/// Runtime tuning for the native Prayer <c>PR04</c> (Distressing Saeta).
/// </summary>
public sealed class PR04PrayerRuntimeTuning
{
    /// <summary>
    /// Optional override for the equipped-sword Life-drain coefficient.
    /// </summary>
    /// <remarks>
    /// The native PR04 equipped-sword branch multiplies the accepted sword hit damage by this
    /// coefficient and by <c>100</c>. A null value preserves the native field; <c>0</c> is a
    /// supplied override that drains no life. The value must be finite and non-negative.
    /// </remarks>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? equippedSwordLifeDrainCoefficient;

    /// <summary>
    /// Unknown fields are retained so the runtime port can reject them with a concrete
    /// diagnostic instead of silently treating a typo as an omission.
    /// </summary>
    [JsonExtensionData]
    private IDictionary<string, JToken> UnrecognizedMembers { get; set; }

    internal bool HasUnrecognizedMembers
    {
        get { return UnrecognizedMembers != null && UnrecognizedMembers.Count > 0; }
    }

    internal string DescribeUnrecognizedMembers()
    {
        if (!HasUnrecognizedMembers)
            return string.Empty;

        var names = new List<string>(UnrecognizedMembers.Keys);
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names.ToArray());
    }
}
