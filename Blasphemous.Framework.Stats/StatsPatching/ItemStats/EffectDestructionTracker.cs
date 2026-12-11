using System.Collections.Generic;
using UnityEngine;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats;

/// <summary>
/// Tracks effect components destroyed during an item patch pass.
/// Unity removes destroyed components only at the end of the frame, so a prayer EffectTime
/// recomputation performed later in the same pass must exclude them explicitly.
/// </summary>
internal static class EffectDestructionTracker
{
    private static readonly HashSet<int> _destroyedInstanceIds = [];

    /// <summary>
    /// Clears the tracking state at the start or end of an item patch pass.
    /// </summary>
    internal static void Clear()
    {
        _destroyedInstanceIds.Clear();
    }

    /// <summary>
    /// Records an effect component that is about to be destroyed.
    /// </summary>
    internal static void MarkForDestruction(MonoBehaviour effect)
    {
        // A previous patch may already have destroyed this shared vanilla component
        if (effect == null)
            return;

        _destroyedInstanceIds.Add(effect.GetInstanceID());
    }

    /// <summary>
    /// Whether this effect component was destroyed during the current item patch pass.
    /// </summary>
    internal static bool IsPendingDestruction(MonoBehaviour effect)
    {
        // Destroyed Unity objects compare equal to null; do not call GetInstanceID on them.
        return effect != null && _destroyedInstanceIds.Contains(effect.GetInstanceID());
    }
}
