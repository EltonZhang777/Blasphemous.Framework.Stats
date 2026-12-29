using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.PenitentStats;
using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.SubComponents;
using Gameplay.GameControllers.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Blasphemous.Framework.Stats.StatsPatching.PenitentReach;

/// <summary>
/// The one owner of Penitent reach claims, first-registered-active ownership, conflict decisions,
/// native baseline capture, effective consumer values and release reconciliation. It works only on
/// host-neutral patch data and opaque target handles, so the same rules run against the Unity host
/// and a fake host in tests.
/// </summary>
/// <remarks>
/// The critical-chance slice is a maintained consumer-boundary override. The coordinator captures
/// the native input for reconciliation but never writes it, so removing an override cannot leave a
/// framework-owned native layer behind. Native drift observed while the override was active is
/// diagnosed on release rather than being called an exact restoration.
/// </remarks>
internal sealed class PenitentReachCoordinator
{
    private const float ComparisonTolerance = 1e-5f;
    private const string IssueSeparator = "\u001f";

    private readonly IPenitentReachHost _host;
    private readonly Dictionary<PenitentReachField, FieldState> _fields = new();
    private readonly List<PenitentReachDiagnostic> _diagnostics = new();
    private readonly HashSet<string> _reportedConflicts = new();
    private readonly HashSet<string> _reportedIssues = new();
    private readonly HashSet<PenitentReachField> _unverifiedFields = new();

    internal PenitentReachCoordinator(IPenitentReachHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <summary>
    /// Diagnostic history in decision order. Repeated passes do not duplicate unchanged conflict or
    /// invalid-value reports.
    /// </summary>
    internal IEnumerable<PenitentReachDiagnostic> Diagnostics => _diagnostics.AsReadOnly();

    /// <summary>
    /// Reconciles the active Penitent patches in registration order. Legacy data is deliberately not
    /// inspected here: the caller still applies legacy values exactly as before this pass runs.
    /// </summary>
    internal void Reconcile(BaseStatsPatch[] snapshot, Func<BaseStatsPatch, bool> isActive)
    {
        if (isActive == null)
            throw new ArgumentNullException(nameof(isActive));

        Dictionary<PenitentReachField, PendingOwner> owners = new();
        List<PendingConflict> conflicts = new();
        HashSet<string> currentIssueKeys = new();

        if (snapshot != null)
        {
            foreach (BaseStatsPatch candidate in snapshot)
            {
                if (!(candidate is PenitentStatsPatch patch) || !isActive(patch))
                    continue;

                HashSet<PenitentReachField> fieldsClaimedByThisPatch = new();
                if (patch.statsPatches == null)
                    continue;

                foreach (PenitentData data in patch.statsPatches)
                {
                    PenitentOwnedValues owned = data == null ? null : data.owned;
                    if (owned == null)
                        continue;

                    foreach (PenitentReachFieldDefinition definition in PenitentReachFieldRegistry.All)
                    {
                        float? configured = definition.ReadValue(owned);
                        if (!configured.HasValue)
                            continue;

                        float value = configured.Value;
                        if (float.IsNaN(value) || float.IsInfinity(value))
                        {
                            string issueKey = IssueKey("invalid", patch.name, definition.Id);
                            currentIssueKeys.Add(issueKey);
                            if (_reportedIssues.Add(issueKey))
                            {
                                Emit(new PenitentReachDiagnostic
                                {
                                    Patch = patch.name,
                                    Field = definition.Id,
                                    NativeOwner = definition.NativeOwner,
                                    Capability = definition.CapabilityLabel,
                                    Outcome = PenitentReachOutcome.InvalidValue,
                                    PatchActive = true,
                                    CurrentOwner = currentOwnerName(owners, definition.Field),
                                    EffectiveValue = null,
                                    PendingNativeBoundary = false,
                                    Decision = "non-finite-owned-value-skipped",
                                    Detail = "The owned leaf is not a finite number, so this field is skipped without touching the native input. A finite value in another field or patch is unaffected."
                                });
                            }
                            continue;
                        }

                        if (fieldsClaimedByThisPatch.Contains(definition.Field))
                        {
                            string issueKey = IssueKey("duplicate", patch.name, definition.Id);
                            currentIssueKeys.Add(issueKey);
                            if (_reportedIssues.Add(issueKey))
                            {
                                Emit(new PenitentReachDiagnostic
                                {
                                    Patch = patch.name,
                                    Field = definition.Id,
                                    NativeOwner = definition.NativeOwner,
                                    Capability = definition.CapabilityLabel,
                                    Outcome = PenitentReachOutcome.Skipped,
                                    PatchActive = true,
                                    CurrentOwner = currentOwnerName(owners, definition.Field),
                                    EffectiveValue = null,
                                    PendingNativeBoundary = false,
                                    Decision = "duplicate-field-in-patch-skipped",
                                    Detail = $"Patch `{patch.name}` lists the owned field `{definition.Id}` more than once; the first value in the patch is the claim and later duplicates are skipped."
                                });
                            }
                            continue;
                        }

                        fieldsClaimedByThisPatch.Add(definition.Field);

                        if (owners.TryGetValue(definition.Field, out PendingOwner existingOwner))
                        {
                            conflicts.Add(new PendingConflict
                            {
                                Field = definition.Field,
                                Owner = existingOwner,
                                Rejected = new PendingOwner(patch, value)
                            });
                            continue;
                        }

                        owners[definition.Field] = new PendingOwner(patch, value);
                    }
                }
            }
        }

        foreach (PenitentReachFieldDefinition definition in PenitentReachFieldRegistry.All)
        {
            _fields.TryGetValue(definition.Field, out FieldState oldState);
            owners.TryGetValue(definition.Field, out PendingOwner newOwner);

            if (oldState != null && newOwner != null && ReferenceEquals(oldState.Owner, newOwner.Patch))
            {
                if (oldState.Value != newOwner.Value)
                {
                    oldState.Value = newOwner.Value;
                    oldState.PendingNativeBoundary = true;
                    oldState.Decision = "owned-value-changed";
                    Emit(AppliedDiagnostic(definition, oldState, true, "owned-value-changed",
                        $"Patch `{oldState.OwnerName}` changed its owned value to {Format(newOwner.Value)}; the new value applies at the next native evaluation."));
                }

                RefreshPassRelationship(definition, oldState, isNewClaim: false);
                continue;
            }

            if (oldState != null)
            {
                ReleaseField(definition, oldState, newOwner);
                _fields.Remove(definition.Field);
            }

            if (newOwner != null)
            {
                FieldState state = new(newOwner.Patch, newOwner.Value);
                _fields[definition.Field] = state;
                RefreshPassRelationship(definition, state, isNewClaim: true);
            }
        }

        HashSet<string> currentConflictKeys = new();
        foreach (PendingConflict conflict in conflicts)
        {
            PenitentReachFieldDefinition definition = PenitentReachFieldRegistry.Get(conflict.Field);
            string key = IssueKey(conflict.Owner.Patch.name, conflict.Rejected.Patch.name, definition.Id);
            currentConflictKeys.Add(key);
            if (!_reportedConflicts.Contains(key))
            {
                _fields.TryGetValue(conflict.Field, out FieldState ownerState);
                Emit(new PenitentReachDiagnostic
                {
                    Patch = conflict.Rejected.Patch.name,
                    OtherPatch = conflict.Owner.Patch.name,
                    Field = definition.Id,
                    NativeOwner = definition.NativeOwner,
                    Capability = definition.CapabilityLabel,
                    Outcome = PenitentReachOutcome.RejectedConflict,
                    PatchActive = true,
                    CurrentOwner = conflict.Owner.Patch.name,
                    EffectiveValue = conflict.Owner.Value,
                    PendingNativeBoundary = ownerState != null && ownerState.PendingNativeBoundary,
                    Decision = "conflict-rejected-for-field-only",
                    Detail = $"Owned field `{definition.Id}` is already owned by first-registered active patch `{conflict.Owner.Patch.name}`; patch `{conflict.Rejected.Patch.name}` is rejected for this field only and its unrelated fields remain eligible. The losing value {Format(conflict.Rejected.Value)} is ignored without stacking."
                });
            }
        }

        RemoveStaleKeys(_reportedConflicts, currentConflictKeys);
        RemoveStaleKeys(_reportedIssues, currentIssueKeys);
    }

    /// <summary>
    /// Resolves the field at an actual native consumer boundary. The host is not touched at all when
    /// no active patch owns the field, which keeps the native path behavior-neutral.
    /// </summary>
    internal bool TryResolveConsumerValue(PenitentReachField field, object consumerContext, out float effectiveValue)
    {
        effectiveValue = 0f;
        if (!_fields.TryGetValue(field, out FieldState state) || state == null)
            return false;

        PenitentReachFieldDefinition definition = PenitentReachFieldRegistry.Get(field);
        object target = _host.ResolveConsumerTarget(consumerContext);
        bool targetAlive = target != null && _host.IsTargetAlive(target);

        if (!targetAlive)
        {
            if (state.Relation != null)
            {
                bool oldTargetAlive = _host.IsTargetAlive(state.Relation.Target);
                EndLiveRelationship(definition, state,
                    oldTargetAlive ? "consumer-target-unavailable-relationship-ended" : "target-destroyed-relationship-ended",
                    "The native consumer target is unavailable or destroyed; the previous live relationship ends without claiming restoration.");
            }

            state.PendingNativeBoundary = true;
            state.Decision = "unverified-target-unavailable";
            if (_unverifiedFields.Add(field))
            {
                Emit(new PenitentReachDiagnostic
                {
                    Patch = state.OwnerName,
                    Field = definition.Id,
                    NativeOwner = definition.NativeOwner,
                    Capability = definition.CapabilityLabel,
                    Outcome = PenitentReachOutcome.Unverified,
                    PatchActive = true,
                    CurrentOwner = state.OwnerName,
                    EffectiveValue = null,
                    PendingNativeBoundary = true,
                    Decision = "target-unavailable-no-override-returned",
                    Detail = "The owned claim remains active, but this native consumer has no live target. No effective value is returned, so the guarded native path stays behavior-neutral until a live target boundary exists."
                });
            }
            return false;
        }

        _unverifiedFields.Remove(field);
        float currentNative = _host.ReadNativeAttributeValue(target, definition.StatsType);
        bool freshRelationship = false;

        if (state.Relation != null)
        {
            bool oldTargetAlive = _host.IsTargetAlive(state.Relation.Target);
            if (!oldTargetAlive || !ReferenceEquals(state.Relation.Target, target))
            {
                EndLiveRelationship(definition, state,
                    oldTargetAlive ? "target-replaced-relationship-ended" : "target-destroyed-relationship-ended",
                    "The previous live relationship ends without claiming restoration of its captured baseline; the new target is claimed freshly.");
            }
            else
            {
                ObserveNative(state.Relation, currentNative);
            }
        }

        if (state.Relation == null)
        {
            state.Relation = new ConsumerRelationship(target, currentNative);
            freshRelationship = true;
        }

        bool wasPending = state.PendingNativeBoundary;
        state.PendingNativeBoundary = false;
        state.Decision = "override-at-consumer";
        effectiveValue = state.Value;

        if (wasPending || freshRelationship)
        {
            Emit(AppliedDiagnostic(definition, state, false,
                freshRelationship ? "override-at-consumer-fresh-claim" : "override-at-consumer",
                $"Native consumer uses owned {definition.Id}={Format(state.Value)} while `{state.OwnerName}` owns the field; native {Format(currentNative)} is captured as the baseline for release reconciliation. No native attribute or cache was written."));
        }

        return true;
    }

    internal bool TryGetFieldStatus(PenitentReachField field, out PenitentReachFieldStatus status)
    {
        status = null;
        if (!_fields.TryGetValue(field, out FieldState state) || state == null)
            return false;

        PenitentReachFieldDefinition definition = PenitentReachFieldRegistry.Get(field);
        ConsumerRelationship relation = state.Relation;
        status = new PenitentReachFieldStatus
        {
            Field = field,
            CurrentOwner = state.OwnerName,
            EffectiveValue = state.Value,
            PendingNativeBoundary = state.PendingNativeBoundary,
            Decision = state.Decision,
            Capability = definition.CapabilityLabel,
            NativeOwner = definition.NativeOwner,
            HasLiveRelationship = relation != null,
            CapturedNativeBaseline = relation == null ? (float?)null : relation.BaselineNativeValue,
            LastObservedNativeValue = relation == null ? (float?)null : relation.LastObservedNativeValue,
            NativeDriftObserved = relation != null && relation.DriftObserved
        };
        return true;
    }

    private void RefreshPassRelationship(PenitentReachFieldDefinition definition, FieldState state, bool isNewClaim)
    {
        object currentTarget = _host.ResolveCurrentTarget();
        bool currentAlive = currentTarget != null && _host.IsTargetAlive(currentTarget);

        if (state.Relation != null)
        {
            bool oldAlive = _host.IsTargetAlive(state.Relation.Target);
            if (oldAlive && (!currentAlive || ReferenceEquals(state.Relation.Target, currentTarget)))
                return;

            EndLiveRelationship(definition, state,
                oldAlive ? "target-replaced-relationship-ended" : "target-destroyed-relationship-ended",
                "A scene/pass boundary ended the previous live relationship without claiming restoration; a new target is claimed freshly when available.");
        }

        if (!currentAlive)
        {
            state.PendingNativeBoundary = true;
            state.Decision = isNewClaim ? "owned-override-claimed-awaiting-live-target" : "awaiting-live-target";
            if (isNewClaim)
            {
                Emit(AppliedDiagnostic(definition, state, true, state.Decision,
                    $"Patch `{state.OwnerName}` owns {definition.Id}={Format(state.Value)}; no live native target exists at this boundary, so the claim remains pending until a consumer target is available."));
            }
            return;
        }

        float baseline = _host.ReadNativeAttributeValue(currentTarget, definition.StatsType);
        state.Relation = new ConsumerRelationship(currentTarget, baseline);
        state.PendingNativeBoundary = true;
        state.Decision = isNewClaim ? "owned-override-claimed" : "fresh-target-claim";
        Emit(AppliedDiagnostic(definition, state, true, state.Decision,
            isNewClaim
                ? $"Patch `{state.OwnerName}` owns maintained {definition.Id}={Format(state.Value)}; native baseline {Format(baseline)} captured for release reconciliation. The value applies at the next native evaluation, not retroactively, and no native attribute was written."
                : $"The live relationship was claimed freshly against current native {Format(baseline)} for `{state.OwnerName}`; the owned {definition.Id}={Format(state.Value)} applies at the next native evaluation."));
    }

    private void EndLiveRelationship(PenitentReachFieldDefinition definition, FieldState state, string decision, string detail)
    {
        ConsumerRelationship relation = state.Relation;
        state.Relation = null;
        state.PendingNativeBoundary = true;
        state.Decision = decision;
        Emit(new PenitentReachDiagnostic
        {
            Patch = state.OwnerName,
            Field = definition.Id,
            NativeOwner = definition.NativeOwner,
            Capability = definition.CapabilityLabel,
            Outcome = PenitentReachOutcome.StaleTarget,
            PatchActive = true,
            CurrentOwner = state.OwnerName,
            EffectiveValue = state.Value,
            PendingNativeBoundary = true,
            Decision = decision,
            Detail = relation == null
                ? detail
                : $"{detail} Old captured baseline was {Format(relation.BaselineNativeValue)} (last observed native {Format(relation.LastObservedNativeValue)}).",
            Ambiguous = true,
            RestorationPending = true
        });
    }

    private void ReleaseField(PenitentReachFieldDefinition definition, FieldState state, PendingOwner replacement)
    {
        ConsumerRelationship relation = state.Relation;
        string replacementName = replacement == null ? null : replacement.Patch.name;
        float? replacementValue = replacement == null ? (float?)null : replacement.Value;
        bool ambiguous = false;
        bool restorationPending = false;
        string decision;
        string detail;
        PenitentReachOutcome outcome;
        float? effective;

        if (relation == null)
        {
            outcome = replacement == null ? PenitentReachOutcome.Released : PenitentReachOutcome.OwnershipTransferred;
            decision = replacement == null ? "released-without-live-relationship" : "ownership-transferred-without-live-relationship";
            effective = replacementValue;
            detail = replacement == null
                ? $"Owned field released; patch `{state.OwnerName}` never established a live native consumer relationship, so the coordinator made no native change to restore."
                : $"Patch `{state.OwnerName}` releases `{definition.Id}` and ownership transfers to `{replacementName}` without stacking; no live consumer relationship existed for the previous owner.";
        }
        else if (!_host.IsTargetAlive(relation.Target))
        {
            ambiguous = true;
            restorationPending = true;
            outcome = replacement == null ? PenitentReachOutcome.StaleTarget : PenitentReachOutcome.OwnershipTransferred;
            decision = replacement == null ? "released-target-unavailable-pending-restoration" : "ownership-transferred-after-target-became-unavailable";
            effective = replacementValue;
            detail = $"The live consumer target became unavailable before `{state.OwnerName}` released `{definition.Id}`; its captured baseline {Format(relation.BaselineNativeValue)} is not claimed restored. " +
                     (replacement == null
                         ? "The old live relationship ends and exact restoration remains pending/unverifiable."
                         : $"Ownership transfers to `{replacementName}` for a fresh claim without stacking.");
        }
        else
        {
            float currentNative = _host.ReadNativeAttributeValue(relation.Target, definition.StatsType);
            ObserveNative(relation, currentNative);
            if (relation.DriftObserved)
            {
                ambiguous = true;
                restorationPending = true;
                outcome = replacement == null ? PenitentReachOutcome.ReleasedWithAmbiguity : PenitentReachOutcome.OwnershipTransferred;
                decision = replacement == null ? "released-with-ambiguity-pending-restoration" : "ownership-transferred-with-native-drift";
                effective = replacement == null ? currentNative : replacementValue;
                detail = $"Native {definition.NativeOwner} changed while `{state.OwnerName}` owned `{definition.Id}` (captured baseline {Format(relation.BaselineNativeValue)}, current native {Format(currentNative)}). The owned layer is removed and the consumer resolves the current native state; exact baseline restoration is not claimed and remains pending because legacy residue cannot be distinguished from baseline or native/external state. " +
                         (replacement == null
                             ? $"Current native value {Format(currentNative)} is the effective value after release."
                             : $"Ownership transfers to `{replacementName}` with value {Format(replacement.Value)} without stacking.");
            }
            else
            {
                outcome = replacement == null ? PenitentReachOutcome.Released : PenitentReachOutcome.OwnershipTransferred;
                decision = replacement == null ? "released-to-native" : "ownership-transferred";
                effective = replacement == null ? currentNative : replacementValue;
                detail = $"The read-only owned layer is removed; native {definition.NativeOwner} resolves to current native {Format(currentNative)} (captured baseline {Format(relation.BaselineNativeValue)}). " +
                         (replacement == null
                             ? "No native value was modified or left as framework residue, so the native path is neutral after release."
                             : $"Ownership transfers to `{replacementName}` with value {Format(replacement.Value)} without stacking.");
            }
        }

        Emit(new PenitentReachDiagnostic
        {
            Patch = state.OwnerName,
            OtherPatch = replacementName,
            Field = definition.Id,
            NativeOwner = definition.NativeOwner,
            Capability = definition.CapabilityLabel,
            Outcome = outcome,
            PatchActive = false,
            CurrentOwner = replacementName,
            EffectiveValue = effective,
            PendingNativeBoundary = false,
            Decision = decision,
            Detail = detail,
            Ambiguous = ambiguous,
            RestorationPending = restorationPending
        });
        _unverifiedFields.Remove(definition.Field);
    }

    private PenitentReachDiagnostic AppliedDiagnostic(
        PenitentReachFieldDefinition definition,
        FieldState state,
        bool pendingNativeBoundary,
        string decision,
        string detail)
    {
        return new PenitentReachDiagnostic
        {
            Patch = state.OwnerName,
            Field = definition.Id,
            NativeOwner = definition.NativeOwner,
            Capability = definition.CapabilityLabel,
            Outcome = PenitentReachOutcome.Applied,
            PatchActive = true,
            CurrentOwner = state.OwnerName,
            EffectiveValue = state.Value,
            PendingNativeBoundary = pendingNativeBoundary,
            Decision = decision,
            Detail = detail,
            Ambiguous = false,
            RestorationPending = false
        };
    }

    private void Emit(PenitentReachDiagnostic diagnostic)
    {
        _diagnostics.Add(diagnostic);
        _host.ReportDiagnostic(diagnostic.ToMessage());
    }

    private static void ObserveNative(ConsumerRelationship relation, float currentNative)
    {
        if (!IsApproximately(currentNative, relation.LastObservedNativeValue))
            relation.DriftObserved = true;
        relation.LastObservedNativeValue = currentNative;
    }

    private static bool IsApproximately(float left, float right)
    {
        return Math.Abs(left - right) < ComparisonTolerance;
    }

    private static string Format(float value)
    {
        return value.ToString("R", CultureInfo.InvariantCulture);
    }

    private static string IssueKey(string first, string second, string third)
    {
        return $"{first}{IssueSeparator}{second}{IssueSeparator}{third}";
    }

    private static void RemoveStaleKeys(HashSet<string> reported, HashSet<string> current)
    {
        foreach (string key in reported.ToList())
        {
            if (!current.Contains(key))
                reported.Remove(key);
        }
        reported.UnionWith(current);
    }

    private static string currentOwnerName(Dictionary<PenitentReachField, PendingOwner> owners, PenitentReachField field)
    {
        return owners.TryGetValue(field, out PendingOwner owner) ? owner.Patch.name : null;
    }

    private sealed class PendingOwner
    {
        internal PendingOwner(PenitentStatsPatch patch, float value)
        {
            Patch = patch;
            Value = value;
        }

        internal PenitentStatsPatch Patch { get; }
        internal float Value { get; }
    }

    private sealed class PendingConflict
    {
        internal PenitentReachField Field { get; set; }
        internal PendingOwner Owner { get; set; }
        internal PendingOwner Rejected { get; set; }
    }

    private sealed class FieldState
    {
        internal FieldState(PenitentStatsPatch owner, float value)
        {
            Owner = owner;
            OwnerName = owner.name;
            Value = value;
            Decision = "claimed";
        }

        internal PenitentStatsPatch Owner { get; }
        internal string OwnerName { get; }
        internal float Value { get; set; }
        internal ConsumerRelationship Relation { get; set; }
        internal bool PendingNativeBoundary { get; set; }
        internal string Decision { get; set; }
    }

    private sealed class ConsumerRelationship
    {
        internal ConsumerRelationship(object target, float baselineNativeValue)
        {
            Target = target;
            BaselineNativeValue = baselineNativeValue;
            LastObservedNativeValue = baselineNativeValue;
        }

        internal object Target { get; }
        internal float BaselineNativeValue { get; }
        internal float LastObservedNativeValue { get; set; }
        internal bool DriftObserved { get; set; }
    }
}
