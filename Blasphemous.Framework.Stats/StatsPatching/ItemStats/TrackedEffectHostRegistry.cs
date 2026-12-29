using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats;

/// <summary>
/// The provenance boundary for effect host instances provisioned outside the JSON item-patch
/// machinery. Membership is recorded by the bridge that provisions a host and is always keyed by
/// instance identity; the script type is never consulted, so an unmanaged vanilla subclass and a
/// tracked host of the same type remain distinct.
/// </summary>
/// <typeparam name="T">
/// The host handle type. The existing production bridge closes this registry over
/// <c>Framework.Inventory.ObjectEffect</c>, and the Relic item patch host also probes a closure over
/// <c>Framework.Inventory.RelicEffect</c> for externally tracked Relic effects. The plain-data test
/// host closes the same state machine over its own component records so both answer provenance from
/// one implementation.
/// </typeparam>
/// <remarks>
/// This is the classification boundary only. Registering hosts here does not mount, patch, or
/// discover anything. A pending-destruction host leaves the active set as soon as its owner gives
/// the explicit <see cref="NotifyPendingDestruction"/> notice, but stays quarantined from JSON reads
/// and destructive actions until Unity has actually destroyed it, at which point it is pruned.
/// Pending provenance is deliberately independent of the pass-scoped <see cref="EffectDestructionTracker"/>,
/// because an external owner destroys hosts outside Stats' item pass and each pass clears that tracker.
/// </remarks>
internal static class TrackedEffectHostRegistry<T> where T : class
{
    private static readonly HashSet<T> _activeHosts = new(ReferenceComparer.Instance);
    private static readonly HashSet<T> _pendingDestructionHosts = new(ReferenceComparer.Instance);

    /// <summary>
    /// Records a host instance as tracked. Called by the mounting path that provisions external hosts.
    /// Re-tracking a host that is already pending destruction does not revive it.
    /// </summary>
    internal static void Track(T host)
    {
        PruneDestroyed();
        if (IsDestroyed(host) || _pendingDestructionHosts.Contains(host))
            return;

        _activeHosts.Add(host);
    }

    /// <summary>
    /// Removes a host instance from tracking when its owner tears it down explicitly.
    /// </summary>
    internal static void Untrack(T host)
    {
        PruneDestroyed();
        if (IsDestroyed(host))
            return;

        _activeHosts.Remove(host);
        _pendingDestructionHosts.Remove(host);
    }

    /// <summary>
    /// Records that a tracked host is about to be destroyed by its external owner. The caller is the
    /// mounting bridge or external teardown, which must give this notice before handing the host to
    /// Unity's destruction, outside any Stats item pass. The host leaves active runtime contributions
    /// immediately and remains tracked, and therefore quarantined from JSON, until it is destroyed.
    /// Untracked instances are ignored.
    /// </summary>
    internal static void NotifyPendingDestruction(T host)
    {
        PruneDestroyed();
        if (IsDestroyed(host))
            return;

        if (_activeHosts.Remove(host))
            _pendingDestructionHosts.Add(host);
    }

    /// <summary>
    /// Whether the host instance is tracked. Destroyed hosts are pruned and return <c>false</c>; a
    /// live host waiting for destruction is retired from the active set but still returns <c>true</c>
    /// so JSON never reclassifies a dying external host as vanilla.
    /// </summary>
    internal static bool IsTracked(T host)
    {
        PruneDestroyed();
        if (IsDestroyed(host))
            return false;

        return _activeHosts.Contains(host) || _pendingDestructionHosts.Contains(host);
    }

    /// <summary>
    /// Whether a tracked host has left active runtime contributions because its owner gave the
    /// explicit pending-destruction notice and Unity has not destroyed it yet. Untracked components
    /// are never classified here.
    /// </summary>
    internal static bool IsPendingDestruction(T host)
    {
        PruneDestroyed();
        return !IsDestroyed(host) && _pendingDestructionHosts.Contains(host);
    }

    private static void PruneDestroyed()
    {
        _activeHosts.RemoveWhere(host => IsDestroyed(host));
        _pendingDestructionHosts.RemoveWhere(host => IsDestroyed(host));
    }

    private static bool IsDestroyed(T host)
    {
        if (host == null)
            return true;

        // Destroyed UnityEngine.Object references compare equal to null even though the managed wrapper remains.
        return host is UnityEngine.Object unityObject && unityObject == null;
    }

    private sealed class ReferenceComparer : IEqualityComparer<T>
    {
        internal static readonly ReferenceComparer Instance = new();

        public bool Equals(T x, T y) => ReferenceEquals(x, y);

        public int GetHashCode(T obj) => RuntimeHelpers.GetHashCode(obj);
    }
}
