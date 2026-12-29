using Newtonsoft.Json;

namespace Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.SubComponents;

/// <summary>
/// Maintained, Penitent-owned attribute overrides. The first reach slice exposes only the native
/// critical-chance input; later reach slices add fields here without changing the legacy
/// <see cref="AttributeValues"/> document.
/// </summary>
public class PenitentOwnedAttributeValues
{
    /// <summary>
    /// Gets or sets the owned live critical-chance override, or <c>null</c> to make no claim.
    /// </summary>
    [JsonProperty] public float? criticalChance;
}
