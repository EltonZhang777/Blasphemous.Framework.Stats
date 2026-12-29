namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats;

/// <summary>
/// The narrow game port driven only by <see cref="PrayerRuntimeStatePort"/>.
/// </summary>
/// <remarks>
/// Handles are opaque. The production adapter alone resolves live Prayer items, Penitent
/// controllers and game fields, while tests supply plain data, so the port never references a
/// Unity type. Later Prayer runtime tickets extend the typed state operations here instead of
/// adding a generic reflection or object-path API.
/// </remarks>
internal interface IPrayerRuntimeHost
{
    /// <summary>
    /// The native Prayer id of a live item target (for example <c>PR04</c>), or <c>null</c>
    /// when the target is not a native Prayer.
    /// </summary>
    string GetNativePrayerId(object target);

    /// <summary>
    /// Whether the live Prayer item target is the same reachable object.
    /// </summary>
    bool IsTargetAlive(object target);

    /// <summary>
    /// Resolves the live Penitent attack controller owning the equipped-sword Life-drain field,
    /// or <c>null</c> when the controller is unreachable.
    /// </summary>
    object ResolveEquippedSwordController();

    /// <summary>
    /// Whether a captured controller handle is still the current, live controller.
    /// </summary>
    bool IsControllerAlive(object controller);

    /// <summary>
    /// Reads <c>PenitentAttack.LifeDrainedByPrayerUse</c> from the captured controller.
    /// </summary>
    float ReadEquippedSwordLifeDrain(object controller);

    /// <summary>
    /// Writes <c>PenitentAttack.LifeDrainedByPrayerUse</c> on the captured controller.
    /// </summary>
    void WriteEquippedSwordLifeDrain(object controller, float value);

    /// <summary>
    /// Reports a rejected tuning value, lost runtime owner, or runtime-pending restoration.
    /// </summary>
    void ReportDiagnostic(string message);
}
