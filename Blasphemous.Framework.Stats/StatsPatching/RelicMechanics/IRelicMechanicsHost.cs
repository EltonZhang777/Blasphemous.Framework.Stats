using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;

/// <summary>
/// A live target handle and its plain-data gate identity. The handle is opaque to the core; the
/// production adapter passes the PlayMaker action object and tests pass any private token.
/// </summary>
internal sealed class RelicGateLiveTarget
{
    internal RelicGateLiveTarget(object target, RelicGateObservation observation)
    {
        Target = target;
        Observation = observation;
    }

    internal object Target { get; }
    internal RelicGateObservation Observation { get; }
}

/// <summary>
/// Read-only port from the Relic mechanics core to the loaded game. It enumerates candidate gate
/// call sites; it intentionally has no inventory, slot, save, UI, or camera writer.
/// </summary>
internal interface IRelicMechanicsHost
{
    /// <summary>
    /// Returns the currently live candidate action handles in the loaded scene. Unavailable targets
    /// are simply absent, which lets the pass diagnose a missing live target instead of guessing.
    /// </summary>
    IEnumerable<RelicGateLiveTarget> FindLiveGateTargets();
}
