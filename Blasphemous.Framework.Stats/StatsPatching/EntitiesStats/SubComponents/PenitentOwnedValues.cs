using Newtonsoft.Json;

namespace Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.SubComponents;

/// <summary>
/// Optional Penitent-owned reach values. Unlike <see cref="EntityStatsValues_Penitent"/> these are
/// typed live overrides, not legacy attribute snapshots. Every leaf is nullable; omission or
/// <c>null</c> means no claim and never means "write zero".
/// </summary>
public class PenitentOwnedValues
{
    /// <summary>
    /// Gets or sets the typed owned attribute overrides. Omitted or <c>null</c> leaves make no claim.
    /// </summary>
    [JsonProperty] public PenitentOwnedAttributeValues attributes = new();
}
