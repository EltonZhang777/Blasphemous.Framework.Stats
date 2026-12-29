using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;

/// <summary>
/// A live bell component handle and its plain-data identity. The handle is opaque to the core; the
/// production adapter passes the game component and tests pass any reference token.
/// </summary>
internal sealed class RelicBellLiveTarget
{
    internal RelicBellLiveTarget(object target, string bell)
    {
        Target = target;
        Bell = bell ?? string.Empty;
    }

    internal object Target { get; }
    internal string Bell { get; }
}

/// <summary>
/// Read-only port from the Relic bell mechanics core to live components in loaded scenes. It has no
/// glow, halo, audio, FMOD, debug, or other writer.
/// </summary>
internal interface IRelicBellMechanicsHost
{
    /// <summary>
    /// Returns candidate live bell handles. Unavailable targets are absent so the pass can diagnose
    /// a missing target without mutating it.
    /// </summary>
    IEnumerable<RelicBellLiveTarget> FindLiveBellTargets();
}
