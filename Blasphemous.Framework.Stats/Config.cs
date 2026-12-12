using Newtonsoft.Json;

namespace Blasphemous.Framework.Stats;

/// <summary>
/// Framework configuration. It is read once at startup, so a change takes effect on the next launch.
/// </summary>
internal class Config
{
    /// <summary>
    /// Raise every attribute's effective maximum to <see cref="float.MaxValue"/>.
    /// When off, the vanilla <c>MaxValue</c> getter runs unchanged.
    /// </summary>
    [JsonProperty]
    public bool uncapMaxValue = true;

    /// <summary>
    /// Let enemies respect a non-zero damage reduction.
    /// When off, the vanilla <c>EnemyDamageArea.TakeDamageAmount</c> runs unchanged.
    /// </summary>
    [JsonProperty]
    public bool applyEnemyDamageReduction = true;
}
