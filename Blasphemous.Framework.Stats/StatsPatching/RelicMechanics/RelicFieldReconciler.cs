using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;

/// <summary>
/// Eligibility of a live target for authored field overrides. Only <see cref="Authored"/> targets in
/// a loaded scene can be written without guessing.
/// </summary>
internal enum RelicFieldTargetStatus
{
    Authored,
    RuntimeCreated,
    Ambiguous,
    Unloaded,
}

/// <summary>
/// Plain-data description of a live candidate component. Production adapters fill it from Unity
/// components without exposing Unity types to the core; fake-world tests fill it directly.
/// </summary>
internal sealed class RelicFieldTargetObservation
{
    internal string SceneId { get; set; } = string.Empty;
    internal string HierarchyPath { get; set; } = string.Empty;
    internal string ComponentType { get; set; } = string.Empty;
    internal int Occurrence { get; set; }
    internal RelicFieldTargetStatus Status { get; set; } = RelicFieldTargetStatus.Authored;

    internal bool TryCreateIdentity(out RelicInstanceIdentity identity)
    {
        string sceneId = RelicSceneId.Normalize(SceneId);
        if (string.IsNullOrEmpty(sceneId)
            || string.IsNullOrEmpty(HierarchyPath)
            || string.IsNullOrEmpty(ComponentType)
            || Occurrence < 0)
        {
            identity = null;
            return false;
        }

        identity = new RelicInstanceIdentity(sceneId, HierarchyPath, ComponentType, Occurrence);
        return true;
    }
}

/// <summary>
/// Pure reconciliation pass for Relic consumer fields. It resolves the layered rules, matches them
/// against loaded targets by authored identity, captures each authored value the first time a field
/// is overridden, writes only when the effective value differs, and restores exactly the captured
/// values when a rule stops applying or a layer takes over. Runtime-only fields participate in the
/// same claims but are only held in memory and never read from or written to the component. If a
/// captured authored field is changed externally after this pass last set it, the later value is
/// preserved, the conflict is diagnosed, and further writes to that field are released. No scene
/// asset and no presentation field is ever written.
/// </summary>
internal sealed class RelicFieldOverridePass : IRelicMechanicsRulePass, IRelicTileableGeoPlanSource
{
    private readonly Func<IRelicFieldHost> _hostProvider;
    private readonly Dictionary<object, Dictionary<RelicFieldDefinition, TargetState>> _states =
        new Dictionary<object, Dictionary<RelicFieldDefinition, TargetState>>(ReferenceComparer.Instance);

    internal RelicFieldOverridePass(Func<IRelicFieldHost> hostProvider)
    {
        _hostProvider = hostProvider;
    }

    public void Reconcile(
        RelicMechanicsPatch[] patches,
        Func<RelicMechanicsPatch, bool> isActive,
        Action<string> reportDiagnostic)
    {
        RelicFieldResolution resolution = RelicFieldResolver.Resolve(patches, isActive, reportDiagnostic);
        if (resolution.Claims.Count == 0 && _states.Count == 0)
            return;

        IRelicFieldHost host = _hostProvider();
        if (host == null)
        {
            foreach (RelicFieldClaim claim in resolution.Claims)
            {
                reportDiagnostic($"No live Relic field host available for `{claim.Field.QualifiedName}` claimed by stats patch `{claim.Patch.name}`; no override applied");
            }
            return;
        }

        // Match live targets by authored identity first so duplicate identities are known before any
        // rule is assigned.
        var targetEntries = new List<TargetEntry>();
        var byIdentity = new Dictionary<RelicInstanceIdentity, List<TargetEntry>>();
        var seenHandles = new HashSet<object>(ReferenceComparer.Instance);
        IEnumerable<RelicFieldLiveTarget> liveTargets = host.FindLiveFieldTargets();
        if (liveTargets != null)
        {
            foreach (RelicFieldLiveTarget liveTarget in liveTargets)
            {
                if (liveTarget == null || liveTarget.Target == null || liveTarget.Observation == null)
                    continue;

                if (!seenHandles.Add(liveTarget.Target))
                    continue;

                if (!RelicFieldCatalog.TryFindFamilyByComponentType(liveTarget.Observation.ComponentType, out RelicFieldFamily family))
                    continue;

                var entry = new TargetEntry(liveTarget.Target, liveTarget.Observation, family);
                if (entry.Observation.TryCreateIdentity(out RelicInstanceIdentity identity))
                {
                    entry.Identity = identity;
                    if (!byIdentity.TryGetValue(identity, out List<TargetEntry> group))
                    {
                        group = new List<TargetEntry>();
                        byIdentity[identity] = group;
                    }
                    group.Add(entry);
                }

                targetEntries.Add(entry);
            }
        }

        foreach (TargetEntry entry in targetEntries)
        {
            entry.GroupCount = entry.Identity != null ? byIdentity[entry.Identity].Count : 0;
            entry.IneligibleReason = GetIneligibleReason(entry);
        }

        var targetLabels = new Dictionary<object, string>(ReferenceComparer.Instance);
        foreach (TargetEntry entry in targetEntries)
            targetLabels[entry.Target] = DescribeTarget(entry);

        var liveHandles = new HashSet<object>(ReferenceComparer.Instance);
        foreach (TargetEntry entry in targetEntries)
            liveHandles.Add(entry.Target);

        var instanceScopes = new HashSet<RelicFieldScopeKey>();
        foreach (RelicFieldClaim claim in resolution.Claims)
        {
            if (claim.IsInstance)
                instanceScopes.Add(claim.ScopeKey);
        }

        var desired = new Dictionary<object, Dictionary<RelicFieldDefinition, RelicFieldClaim>>(ReferenceComparer.Instance);

        // Family defaults first: they reach every eligible matching loaded instance except positions
        // explicitly taken by an instance rule for the same field.
        foreach (RelicFieldClaim claim in resolution.Claims)
        {
            if (claim.IsInstance)
                continue;

            var familyTargets = new List<TargetEntry>();
            foreach (TargetEntry entry in targetEntries)
            {
                if (ReferenceEquals(entry.Family, claim.Field.Family))
                    familyTargets.Add(entry);
            }

            if (familyTargets.Count == 0)
            {
                reportDiagnostic($"No live target found for Relic field `{claim.Field.QualifiedName}` default claimed by stats patch `{claim.Patch.name}`; no override applied");
                continue;
            }

            foreach (TargetEntry entry in familyTargets)
            {
                if (entry.Identity != null
                    && instanceScopes.Contains(new RelicFieldScopeKey(claim.Field, entry.Identity)))
                {
                    continue;
                }

                if (!entry.IsEligible)
                {
                    ReportIneligible(claim, entry, reportDiagnostic);
                    continue;
                }

                AddAssignment(desired, entry.Target, claim);
            }
        }

        // Explicit loaded-instance exceptions replace the family default for one field. If the
        // instance is not loaded, missing, duplicated, or ineligible, diagnose it and write nothing.
        foreach (RelicFieldClaim claim in resolution.Claims)
        {
            if (!claim.IsInstance)
                continue;

            if (!byIdentity.TryGetValue(claim.Instance, out List<TargetEntry> matches) || matches.Count == 0)
            {
                string loadedScene = RelicSceneId.Normalize(host.LoadedSceneId);
                if (!string.Equals(loadedScene, claim.Instance.SceneId, StringComparison.Ordinal))
                {
                    reportDiagnostic($"Relic field `{claim.Field.QualifiedName}` instance target in scene `{claim.Instance.SceneId}` at `{claim.Instance.HierarchyPath}` ({claim.Instance.ComponentType}#{claim.Instance.Occurrence}) is not loaded (active scene: `{loadedScene}`) for stats patch `{claim.Patch.name}`; no override applied");
                }
                else
                {
                    reportDiagnostic($"No live target found for Relic field `{claim.Field.QualifiedName}` instance `{claim.Instance.SceneId}:{claim.Instance.HierarchyPath}` ({claim.Instance.ComponentType}#{claim.Instance.Occurrence}) claimed by stats patch `{claim.Patch.name}`; no override applied");
                }
                continue;
            }

            foreach (TargetEntry entry in matches)
            {
                if (!entry.IsEligible)
                {
                    ReportIneligible(claim, entry, reportDiagnostic);
                    continue;
                }

                AddAssignment(desired, entry.Target, claim);
            }
        }

        // Restore or drop captures that no longer have any desired assignment. Restoration only
        // touches the captured authored field and only when the current value differs.
        foreach (object handle in new List<object>(_states.Keys))
        {
            Dictionary<RelicFieldDefinition, TargetState> capturedFields = _states[handle];
            var fieldsToRemove = new List<RelicFieldDefinition>();
            foreach (KeyValuePair<RelicFieldDefinition, TargetState> pair in capturedFields)
            {
                if (desired.TryGetValue(handle, out Dictionary<RelicFieldDefinition, RelicFieldClaim> assignments)
                    && assignments.ContainsKey(pair.Key))
                {
                    continue;
                }

                TargetState state = pair.Value;
                if (liveHandles.Contains(handle))
                {
                    if (state.Field.IsAuthored && !state.HasExternalConflict)
                    {
                        RelicFieldValue current = host.ReadField(handle, state.Field);
                        if (!current.Equals(state.AppliedValue))
                        {
                            state.HasExternalConflict = true;
                            reportDiagnostic(DescribeExternalConflict(
                                state.Field,
                                DescribeHandle(targetLabels, handle),
                                state.Owner));
                        }
                        else if (!current.Equals(state.AuthoredValue))
                        {
                            host.WriteField(handle, state.Field, state.AuthoredValue);
                        }
                    }
                }

                fieldsToRemove.Add(pair.Key);
            }

            foreach (RelicFieldDefinition field in fieldsToRemove)
                capturedFields.Remove(field);

            if (capturedFields.Count == 0)
                _states.Remove(handle);
        }

        // Apply desired assignments. A continuing assignment keeps the originally captured authored
        // value; a changed value or a changed layer owner only updates the current field and owner.
        // A runtime-only field is just an in-memory binding and never reaches the host. A later value
        // written outside this facility after our last write is preserved and releases further writes.
        foreach (KeyValuePair<object, Dictionary<RelicFieldDefinition, RelicFieldClaim>> targetPair in desired)
        {
            object handle = targetPair.Key;
            if (!_states.TryGetValue(handle, out Dictionary<RelicFieldDefinition, TargetState> capturedFields))
            {
                capturedFields = new Dictionary<RelicFieldDefinition, TargetState>();
                _states[handle] = capturedFields;
            }

            foreach (KeyValuePair<RelicFieldDefinition, RelicFieldClaim> assignmentPair in targetPair.Value)
            {
                RelicFieldDefinition field = assignmentPair.Key;
                RelicFieldClaim claim = assignmentPair.Value;
                RelicFieldValue current;
                if (!capturedFields.TryGetValue(field, out TargetState state))
                {
                    if (!field.IsAuthored)
                    {
                        capturedFields[field] = new TargetState(field, default(RelicFieldValue), claim.Patch, claim.Value);
                        continue;
                    }

                    RelicFieldValue authored = host.ReadField(handle, field);
                    state = new TargetState(field, authored, claim.Patch, authored);
                    capturedFields[field] = state;
                    current = authored;
                }
                else
                {
                    state.Owner = claim.Patch;
                    if (!field.IsAuthored)
                    {
                        state.AppliedValue = claim.Value;
                        continue;
                    }

                    if (state.HasExternalConflict)
                        continue;

                    current = host.ReadField(handle, field);
                    if (!current.Equals(state.AppliedValue))
                    {
                        state.HasExternalConflict = true;
                        reportDiagnostic(DescribeExternalConflict(
                            field,
                            DescribeHandle(targetLabels, handle),
                            claim.Patch));
                        continue;
                    }
                }

                state.AppliedValue = claim.Value;
                if (!current.Equals(claim.Value))
                    host.WriteField(handle, field, claim.Value);
            }
        }
    }

    public bool TryGetPlan(object target, out RelicTileableGeoPlan plan)
    {
        plan = null;
        if (target == null || !_states.TryGetValue(target, out Dictionary<RelicFieldDefinition, TargetState> states))
            return false;

        RelicFieldFamily family = RelicFieldCatalog.TileableGeo;
        bool belongsToFamily = false;
        foreach (RelicFieldDefinition field in states.Keys)
        {
            if (ReferenceEquals(field.Family, family))
            {
                belongsToFamily = true;
                break;
            }
        }

        if (!belongsToFamily)
            return false;

        if (!family.TryFindField(RelicFieldIds.AffectedByRelic, out RelicFieldDefinition affectedField)
            || !family.TryFindField(RelicFieldIds.RelicEffectiveRadius, out RelicFieldDefinition radiusField)
            || !family.TryFindField(RelicFieldIds.RelicEquipped, out RelicFieldDefinition equippedField))
        {
            return false;
        }

        bool anyEffectiveState = false;
        bool? equippedOverride = null;
        if (states.TryGetValue(equippedField, out TargetState equippedState) && !equippedState.HasExternalConflict)
        {
            anyEffectiveState = true;
            if (!equippedState.AppliedValue.IsFloat)
                equippedOverride = equippedState.AppliedValue.BoolValue;
        }

        IRelicFieldHost host = _hostProvider();
        if (!TryGetEffectiveValue(
                target,
                affectedField,
                states,
                host,
                ref anyEffectiveState,
                out RelicFieldValue affectedValue)
            || !TryGetEffectiveValue(
                target,
                radiusField,
                states,
                host,
                ref anyEffectiveState,
                out RelicFieldValue radiusValue))
        {
            return false;
        }

        if (!anyEffectiveState || affectedValue.IsFloat || !radiusValue.IsFloat)
            return false;

        plan = new RelicTileableGeoPlan(
            affectedValue.BoolValue,
            radiusValue.FloatValue,
            equippedOverride);
        return true;
    }

    public bool IsApplied(RelicMechanicsPatch patch)
    {
        foreach (Dictionary<RelicFieldDefinition, TargetState> capturedFields in _states.Values)
        {
            foreach (TargetState state in capturedFields.Values)
            {
                if (!state.HasExternalConflict && ReferenceEquals(state.Owner, patch))
                    return true;
            }
        }

        return false;
    }

    private static bool TryGetEffectiveValue(
        object target,
        RelicFieldDefinition field,
        Dictionary<RelicFieldDefinition, TargetState> states,
        IRelicFieldHost host,
        ref bool anyEffectiveState,
        out RelicFieldValue value)
    {
        if (states.TryGetValue(field, out TargetState state) && !state.HasExternalConflict)
        {
            anyEffectiveState = true;
            value = state.AppliedValue;
            return true;
        }

        if (host == null)
        {
            value = default(RelicFieldValue);
            return false;
        }

        value = host.ReadField(target, field);
        return true;
    }

    private static string DescribeExternalConflict(
        RelicFieldDefinition field,
        string target,
        RelicMechanicsPatch patch)
    {
        return $"External conflict on Relic field `{field.QualifiedName}` for target `{target}` required by stats patch `{patch.name}`: the current value differs from the last applied override; preserving the later value and skipping further writes";
    }

    private static string DescribeHandle(Dictionary<object, string> labels, object handle)
    {
        return labels.TryGetValue(handle, out string label)
            ? label
            : handle != null ? handle.GetType().FullName : "<null>";
    }

    private static void AddAssignment(
        Dictionary<object, Dictionary<RelicFieldDefinition, RelicFieldClaim>> desired,
        object handle,
        RelicFieldClaim claim)
    {
        if (!desired.TryGetValue(handle, out Dictionary<RelicFieldDefinition, RelicFieldClaim> assignments))
        {
            assignments = new Dictionary<RelicFieldDefinition, RelicFieldClaim>();
            desired[handle] = assignments;
        }

        assignments[claim.Field] = claim;
    }

    private static string GetIneligibleReason(TargetEntry entry)
    {
        if (entry.Identity == null)
            return "its target identity is incomplete";

        switch (entry.Observation.Status)
        {
            case RelicFieldTargetStatus.RuntimeCreated:
                return "the target was created at runtime";
            case RelicFieldTargetStatus.Ambiguous:
                return "the target identity is ambiguous";
            case RelicFieldTargetStatus.Unloaded:
                return "the target is not loaded";
        }

        if (entry.GroupCount > 1)
            return "multiple live targets share its identity";

        return null;
    }

    private static void ReportIneligible(RelicFieldClaim claim, TargetEntry entry, Action<string> reportDiagnostic)
    {
        reportDiagnostic($"Skipping Relic field `{claim.Field.QualifiedName}` for target `{DescribeTarget(entry)}` required by stats patch `{claim.Patch.name}`: {entry.IneligibleReason}; no override applied");
    }

    private static string DescribeTarget(TargetEntry entry)
    {
        if (entry.Identity != null)
        {
            return $"{entry.Identity.SceneId}:{entry.Identity.HierarchyPath} ({entry.Identity.ComponentType}#{entry.Identity.Occurrence})";
        }

        RelicFieldTargetObservation observation = entry.Observation;
        return $"{RelicSceneId.Normalize(observation.SceneId)}:{observation.HierarchyPath} ({observation.ComponentType}#{observation.Occurrence})";
    }

    private sealed class TargetEntry
    {
        internal TargetEntry(object target, RelicFieldTargetObservation observation, RelicFieldFamily family)
        {
            Target = target;
            Observation = observation;
            Family = family;
        }

        internal object Target { get; }
        internal RelicFieldTargetObservation Observation { get; }
        internal RelicFieldFamily Family { get; }
        internal RelicInstanceIdentity Identity { get; set; }
        internal int GroupCount { get; set; }
        internal string IneligibleReason { get; set; }
        internal bool IsEligible => IneligibleReason == null;
    }

    private sealed class TargetState
    {
        internal TargetState(
            RelicFieldDefinition field,
            RelicFieldValue authoredValue,
            RelicMechanicsPatch owner,
            RelicFieldValue appliedValue)
        {
            Field = field;
            AuthoredValue = authoredValue;
            Owner = owner;
            AppliedValue = appliedValue;
        }

        internal RelicFieldDefinition Field { get; }
        internal RelicFieldValue AuthoredValue { get; }
        internal RelicMechanicsPatch Owner { get; set; }
        internal RelicFieldValue AppliedValue { get; set; }
        internal bool HasExternalConflict { get; set; }
    }

    private sealed class ReferenceComparer : IEqualityComparer<object>
    {
        internal static readonly ReferenceComparer Instance = new ReferenceComparer();

        public new bool Equals(object x, object y)
        {
            return ReferenceEquals(x, y);
        }

        public int GetHashCode(object obj)
        {
            return RuntimeHelpers.GetHashCode(obj);
        }
    }
}
