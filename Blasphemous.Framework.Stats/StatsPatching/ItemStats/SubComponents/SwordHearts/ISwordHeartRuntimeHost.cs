namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;

/// <summary>
/// The game port used by the shared Sword Heart runtime state. It exposes only the live power-slash
/// color, attack level, and animator parameters that a registered Sword Heart override may capture,
/// consume, or restore.
/// </summary>
internal interface ISwordHeartRuntimeHost
{
    /// <summary>
    /// Whether the live inventory item currently has an applied native power-slash effect.
    /// </summary>
    bool IsPowerSlashEffectApplied(string itemId);

    /// <summary>
    /// Captures the current attack level, slash color, and animator parameters, or returns
    /// <c>null</c> when the live state is unavailable. The runtime calls this read-only capture
    /// immediately before native HE201 applies, or while reserving with no native effect applied.
    /// </summary>
    PowerSlashLiveState CapturePowerSlashState();

    /// <summary>
    /// Writes the override's attack level and slash color into the live penitent state. The next
    /// native attack evaluation consumes these values.
    /// </summary>
    void ApplyPowerSlash(PowerSlashSelection selection);

    /// <summary>
    /// Restores a previously captured attack level, slash color, and animator parameters.
    /// </summary>
    void RestorePowerSlash(PowerSlashLiveState state);
}
