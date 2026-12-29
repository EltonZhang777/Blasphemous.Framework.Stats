using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Framework.Inventory;
using System;

namespace Blasphemous.Framework.Stats.StatsPatching.Beads;

internal enum BeadNativeCallKind
{
    Equip,
    Unequip
}

/// <summary>
/// One external native equip/unequip call reported by the thin Harmony call-site adapter. It is a
/// fact about the game call, not a policy decision or a cleanup receipt.
/// </summary>
internal sealed class BeadNativeCallFact
{
    internal string Token;
    internal BeadNativeCallKind Kind;
    internal bool ContributionActive;
}

/// <summary>
/// Pure gate between native call-site postfixes and the world queue. Calls initiated by the world
/// itself run inside <see cref="RunOwnCall"/> and are suppressed so they cannot recursively report
/// themselves or other tracked calls made synchronously by the native method.
/// </summary>
internal static class BeadNativeCallGate
{
    [ThreadStatic]
    private static int _ownCallDepth;

    internal static bool IsSuppressed => _ownCallDepth > 0;

    internal static bool IsStatEffect(object instance) => instance is ObjectEffect_Stat;

    internal static void RunOwnCall(Action action)
    {
        if (action == null)
            return;
        _ownCallDepth++;
        try
        {
            action();
        }
        finally
        {
            _ownCallDepth--;
        }
    }

    /// <summary>
    /// Forward only an external call on a target accepted by the caller-supplied type test. The type
    /// test is injected so this gate and its tests do not instantiate or depend on Unity objects.
    /// </summary>
    internal static void Report(object instance, BeadNativeCallKind kind,
        Func<object, bool> isBeadStat, Action<object, BeadNativeCallKind> forward)
    {
        if (_ownCallDepth != 0 || instance == null || isBeadStat == null || !isBeadStat(instance))
            return;
        if (forward != null)
            forward(instance, kind);
    }
}

/// <summary>
/// Pure evidence bookkeeping for one production stat component. "Confirmed inactive" means a native
/// call returned normally with no contribution, or a previously confirmed active contribution was
/// observed inactive. An attach that threw before that evidence exists stays uncertain and cannot be
/// converted into proof of removal merely by observing IsApplied == false.
/// </summary>
internal sealed class BeadAttachmentEvidence
{
    internal bool EverConfirmedActive { get; private set; }
    internal bool ContributionConfirmedInactive { get; private set; } = true;
    internal bool AttachUncertain { get; private set; }

    internal void BeginAttachEquip()
    {
        ContributionConfirmedInactive = false;
        AttachUncertain = true;
    }

    internal bool CompleteAttachEquip(bool applied)
    {
        AttachUncertain = false;
        ObserveApplied(applied);
        return applied;
    }

    internal void ObserveApplied(bool applied)
    {
        if (applied)
        {
            EverConfirmedActive = true;
            ContributionConfirmedInactive = false;
            AttachUncertain = false;
        }
        else if (!AttachUncertain)
        {
            // A completed native call reporting no contribution (or a natural unequip after an
            // observed active state) is direct evidence. Uncertainty is never cleared here.
            ContributionConfirmedInactive = true;
        }
    }
}
