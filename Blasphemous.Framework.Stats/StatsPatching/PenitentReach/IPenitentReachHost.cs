using Gameplay.GameControllers.Entities;

namespace Blasphemous.Framework.Stats.StatsPatching.PenitentReach;

/// <summary>
/// Narrow port between the host-neutral Penitent reach coordinator and the game. Handles are opaque
/// to the coordinator; the production host maps them to the live Penitent and asks the game's own
/// attribute calculation for current native values. The host never decides ownership or precedence.
/// </summary>
internal interface IPenitentReachHost
{
    /// <summary>
    /// The live Penitent target at a pass/activation boundary, or <c>null</c> when none exists.
    /// </summary>
    object ResolveCurrentTarget();

    /// <summary>
    /// Resolves the Penitent target used by one native consumer invocation.
    /// </summary>
    object ResolveConsumerTarget(object consumerContext);

    /// <summary>
    /// Whether a previously resolved handle still refers to a live target.
    /// </summary>
    bool IsTargetAlive(object target);

    /// <summary>
    /// Reads the current native value of a registered attribute without mutating or normalizing it.
    /// </summary>
    float ReadNativeAttributeValue(object target, EntityStats.StatsTypes attribute);

    /// <summary>
    /// Forwards one coordinator diagnostic to the host's logging surface.
    /// </summary>
    void ReportDiagnostic(string message);
}
