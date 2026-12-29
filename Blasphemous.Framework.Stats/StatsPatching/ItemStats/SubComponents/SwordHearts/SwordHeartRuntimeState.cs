using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;

/// <summary>
/// Session-owned Sword Heart runtime state shared by the registered Sword Heart appliers and the
/// thin native evaluation adapters. At most one operation (a reserved addition, an active addition,
/// or a matched deletion) owns the shared runtime state at a time. Unowned native observations keep
/// only read-only bookkeeping and never write live game state.
/// </summary>
internal sealed class SwordHeartRuntimeState
{
    // Neutral state observed before an unowned native HE201 application for its current native
    // cycle. An entry is consumed by ownership or cleared when the unowned native effect removes.
    private readonly Dictionary<string, PowerSlashLiveState> _nativeBaselines =
        new Dictionary<string, PowerSlashLiveState>(StringComparer.OrdinalIgnoreCase);
    private Ownership _owner;

    /// <summary>
    /// Whether any Stats operation currently owns the shared Sword Heart runtime state.
    /// </summary>
    internal bool HasPowerSlashOwnership => _owner != null;

    /// <summary>
    /// Whether the current owner is a deletion-only operation and therefore not an active
    /// color/level override.
    /// </summary>
    internal bool HasPowerSlashDeletionOwnership =>
        _owner != null && _owner.Kind == OwnershipKind.DeletionOnly;

    /// <summary>
    /// Whether an addition override is currently active for native equip and attack evaluations.
    /// </summary>
    internal bool HasActivePowerSlash => _owner != null && _owner.Kind == OwnershipKind.ActiveOverride;

    /// <summary>
    /// The selection of the active addition override, or <c>null</c> when none is active.
    /// </summary>
    internal PowerSlashSelection ActivePowerSlash => HasActivePowerSlash ? _owner.Selection : null;

    /// <summary>
    /// Whether the active addition override has written its selection into live state and has not
    /// yet restored that state.
    /// </summary>
    internal bool LiveOverrideApplied => HasActivePowerSlash && _owner.OverrideApplied;

    /// <summary>
    /// Captures read-only neutral state immediately before an unowned native power-slash
    /// application. The entry is bookkeeping for that native application only and is cleared when
    /// the unowned native effect removes. When a Stats operation already owns this item, the
    /// captured neutral baseline is retained and the upcoming native write is marked for restoration.
    /// </summary>
    /// <returns><c>true</c> only when a new neutral baseline was captured.</returns>
    internal bool BeforeNativePowerSlashApply(string itemId, ISwordHeartRuntimeHost host)
    {
        if (string.IsNullOrEmpty(itemId) || host == null)
            return false;

        Ownership owned = FindOwned(itemId);
        if (owned != null)
        {
            // The native original is about to mutate live state. Release/revert must restore the
            // neutral baseline even if the native equip postfix does not get to write the override.
            owned.RestoreNeeded = true;
            return false;
        }

        // If HE201 is already applied without a pre-application observation, the live state may
        // already be polluted; do not record it as a neutral baseline. Otherwise each fresh native
        // application replaces any bookkeeping left by an interrupted cycle.
        if (host.IsPowerSlashEffectApplied(itemId))
            return false;

        PowerSlashLiveState neutral = host.CapturePowerSlashState();
        if (neutral == null)
            return false;

        _nativeBaselines[itemId] = neutral;
        return true;
    }

    /// <summary>
    /// Validates and reserves an addition override and selects a neutral baseline without changing
    /// live game state. A pre-application baseline observed before native HE201 applied is
    /// consumed into this ownership period. If native HE201 is already applied but no such
    /// observation exists, reservation is rejected rather than capturing the already-polluted live
    /// state. A reservation becomes active only when committed.
    /// </summary>
    internal bool TryReservePowerSlash(
        object owner,
        string itemId,
        PowerSlashesSwordHeartEffectValues values,
        ISwordHeartRuntimeHost host,
        out string diagnostic)
    {
        diagnostic = null;
        if (owner == null || string.IsNullOrEmpty(itemId) || values == null || host == null)
        {
            diagnostic = "Cannot reserve a power-slash override without an owner, item id, values, and runtime host.";
            return false;
        }

        if (!values.TryValidate(out diagnostic))
            return false;

        PowerSlashSelection selection = new PowerSlashSelection(
            itemId,
            values.EffectiveAttackLevel,
            values.EffectiveSlashColor);

        if (_owner != null)
        {
            if (_owner.Kind != OwnershipKind.DeletionOnly
                && ReferenceEquals(_owner.Owner, owner)
                && string.Equals(_owner.ItemId, selection.ItemId, StringComparison.OrdinalIgnoreCase)
                && _owner.Selection.AttackLevel == selection.AttackLevel
                && _owner.Selection.AttackColor == selection.AttackColor)
            {
                return true;
            }

            diagnostic =
                $"Cannot reserve power-slash override for `{itemId}`: `{_owner.ItemId}` already owns " +
                "the shared Sword Heart runtime state in this session.";
            return false;
        }

        if (!TryTakeNeutralBaseline(
            itemId,
            host,
            "reserve power-slash override",
            out PowerSlashLiveState captured,
            out _,
            out diagnostic))
        {
            return false;
        }

        _owner = new Ownership(
            owner,
            itemId,
            selection,
            captured,
            OwnershipKind.ReservedOverride);
        return true;
    }

    /// <summary>
    /// Acquires shared runtime ownership for a Stats patch that matches and deletes a native
    /// power-slash effect without adding a replacement. This records the neutral baseline needed to
    /// restore the native removal residue but never creates an active color/level addition override.
    /// </summary>
    internal bool TryOwnPowerSlashDeletion(
        object owner,
        string itemId,
        ISwordHeartRuntimeHost host,
        out string diagnostic)
    {
        diagnostic = null;
        if (owner == null || string.IsNullOrEmpty(itemId) || host == null)
        {
            diagnostic =
                "Cannot own a power-slash deletion without an owner, item id, and runtime host.";
            return false;
        }

        if (_owner != null)
        {
            if (_owner.Kind == OwnershipKind.DeletionOnly
                && ReferenceEquals(_owner.Owner, owner)
                && string.Equals(_owner.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            diagnostic =
                $"Cannot own power-slash deletion for `{itemId}`: `{_owner.ItemId}` already owns " +
                "the shared Sword Heart runtime state in this session.";
            return false;
        }

        if (!TryTakeNeutralBaseline(
            itemId,
            host,
            "own power-slash deletion",
            out PowerSlashLiveState captured,
            out bool nativeApplied,
            out diagnostic))
        {
            return false;
        }

        _owner = new Ownership(
            owner,
            itemId,
            null,
            captured,
            OwnershipKind.DeletionOnly)
        {
            // If native removal does not invoke the restoration hook, release still restores the
            // neutral baseline instead of leaving the native residue behind.
            RestoreNeeded = nativeApplied,
        };
        return true;
    }

    /// <summary>
    /// Commits a matching addition reservation as the active override. Commit is idempotent for the
    /// owner and does not itself write live state.
    /// </summary>
    internal bool CommitReservedPowerSlash(object owner, out string diagnostic)
    {
        diagnostic = null;
        if (_owner != null
            && _owner.Kind == OwnershipKind.ReservedOverride
            && ReferenceEquals(_owner.Owner, owner))
        {
            _owner.Kind = OwnershipKind.ActiveOverride;
            return true;
        }

        if (_owner != null
            && _owner.Kind == OwnershipKind.ActiveOverride
            && ReferenceEquals(_owner.Owner, owner))
        {
            return true;
        }

        diagnostic = "Cannot commit power-slash override: no matching reservation exists.";
        return false;
    }

    /// <summary>
    /// Discards an uncommitted addition reservation. If native HE201 mutated live state while the
    /// reservation was pending, the neutral baseline is restored before ownership and any baseline
    /// bookkeeping are cleared.
    /// </summary>
    internal void DiscardReservedPowerSlash(object owner, ISwordHeartRuntimeHost host)
    {
        if (_owner == null
            || _owner.Kind != OwnershipKind.ReservedOverride
            || !ReferenceEquals(_owner.Owner, owner))
        {
            return;
        }

        if (_owner.RestoreNeeded)
        {
            if (host == null)
                return;
            host.RestorePowerSlash(_owner.Captured);
        }

        string itemId = _owner.ItemId;
        _owner = null;
        _nativeBaselines.Remove(itemId);
    }

    /// <summary>
    /// Restores the captured neutral baseline for the current Stats owner immediately after native
    /// removal. Native removal resets level and animator parameters but leaves its color behind, so
    /// the postfix restores all captured components. An active addition stays active for re-equip,
    /// and deletion-only ownership stays held until the patch releases it. With no Stats owner this
    /// only clears native-cycle bookkeeping and never writes live state.
    /// </summary>
    internal bool RestoreAfterNativePowerSlashRemove(string itemId, ISwordHeartRuntimeHost host)
    {
        if (string.IsNullOrEmpty(itemId))
            return false;

        Ownership owned = FindOwned(itemId);
        if (owned == null)
        {
            _nativeBaselines.Remove(itemId);
            return false;
        }

        if (host == null)
            return false;

        host.RestorePowerSlash(owned.Captured);
        owned.RestoreNeeded = false;
        owned.OverrideApplied = false;
        _nativeBaselines.Remove(owned.ItemId);
        return true;
    }

    /// <summary>
    /// Releases the matching reservation, active addition, or deletion-only ownership. If live state
    /// was mutated by the override or by native HE201 under this ownership, the neutral baseline is
    /// restored before ownership and all baseline bookkeeping are cleared. A release with no such
    /// live mutation performs no host write.
    /// </summary>
    internal bool ReleasePowerSlash(object owner, ISwordHeartRuntimeHost host)
    {
        if (_owner == null || !ReferenceEquals(_owner.Owner, owner))
            return false;

        if (_owner.RestoreNeeded)
        {
            if (host == null)
                return false;
            host.RestorePowerSlash(_owner.Captured);
        }

        string itemId = _owner.ItemId;
        _owner = null;
        // Once an ownership lifecycle ends, a later patch must establish a fresh neutral baseline
        // instead of reusing bookkeeping from this ownership period.
        _nativeBaselines.Remove(itemId);
        return true;
    }

    /// <summary>
    /// Whether an active addition override owns the given item ID, compared case-insensitively.
    /// </summary>
    internal bool HasActivePowerSlashFor(string itemId)
    {
        return HasActivePowerSlash
            && string.Equals(_owner.ItemId, itemId, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Records that the active addition override wrote live state, so release/revert/native removal
    /// must restore the neutral baseline. Deletion-only ownership is never an active override.
    /// </summary>
    internal void MarkPowerSlashLiveApplied()
    {
        if (!HasActivePowerSlash)
            return;

        _owner.OverrideApplied = true;
        _owner.RestoreNeeded = true;
    }

    private bool TryTakeNeutralBaseline(
        string itemId,
        ISwordHeartRuntimeHost host,
        string action,
        out PowerSlashLiveState captured,
        out bool nativeApplied,
        out string diagnostic)
    {
        diagnostic = null;
        nativeApplied = false;

        if (_nativeBaselines.TryGetValue(itemId, out captured))
        {
            _nativeBaselines.Remove(itemId);
            nativeApplied = host.IsPowerSlashEffectApplied(itemId);
            return true;
        }

        if (host.IsPowerSlashEffectApplied(itemId))
        {
            captured = null;
            nativeApplied = true;
            diagnostic =
                $"Cannot {action} for `{itemId}`: native HE201 is already applied but no " +
                "pre-application neutral baseline was captured; live state was not used and no " +
                "Sword Heart runtime ownership was acquired.";
            return false;
        }

        captured = host.CapturePowerSlashState();
        if (captured != null)
            return true;

        diagnostic =
            $"Cannot capture neutral live power-slash state for `{itemId}`; no Sword Heart runtime " +
            "ownership was acquired.";
        return false;
    }

    private Ownership FindOwned(string itemId)
    {
        return _owner != null
            && string.Equals(_owner.ItemId, itemId, StringComparison.OrdinalIgnoreCase)
                ? _owner
                : null;
    }

    private enum OwnershipKind
    {
        ReservedOverride,
        ActiveOverride,
        DeletionOnly,
    }

    private sealed class Ownership
    {
        internal Ownership(
            object owner,
            string itemId,
            PowerSlashSelection selection,
            PowerSlashLiveState captured,
            OwnershipKind kind)
        {
            Owner = owner;
            ItemId = itemId;
            Selection = selection;
            Captured = captured;
            Kind = kind;
        }

        internal object Owner { get; }
        internal string ItemId { get; }
        internal PowerSlashSelection Selection { get; }
        internal PowerSlashLiveState Captured { get; }
        internal OwnershipKind Kind { get; set; }
        internal bool OverrideApplied;
        internal bool RestoreNeeded;
    }
}
