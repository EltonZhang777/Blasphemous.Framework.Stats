using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Relics;
using Blasphemous.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Tools.Items;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats;

/// <summary>
/// The deep module that owns one item patch's application lifecycle. Its surface is
/// <see cref="Apply"/>, <see cref="Revert"/> and <see cref="IsApplied"/>; effect additions and
/// deletions, inheritance capture and restoration, fervour and cast duration restoration, and the
/// applied-state reset all stay behind it.
/// </summary>
/// <remarks>
/// The applier never writes runtime state back into the JSON DTO. Values are read from the DTO as
/// configuration and captured vanilla values are kept here, so an export still serializes the
/// configuration instead of the applied state.
/// </remarks>
internal sealed class ItemPatchApplier
{
    private readonly InventoryItemData _data;
    private readonly IItemPatchHost _host;

    private readonly List<object> _addedComponents = [];
    private readonly List<DeletedEffect> _deletedEffects = [];
    private readonly List<OverrideCapture> _overrideCaptures = [];

    private object _appliedTarget;
    private InheritanceCapture _inheritance;
    private PrayerCapture _prayer;

    internal ItemPatchApplier(InventoryItemData data, IItemPatchHost host)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <summary>
    /// The patch data this applier drives.
    /// </summary>
    internal InventoryItemData Data => _data;

    /// <summary>
    /// Whether this patch currently holds applied state on a live target.
    /// </summary>
    internal bool IsApplied => _appliedTarget != null;

    /// <summary>
    /// Applies the patch to its target. Applying twice to the same live target does nothing the second
    /// time; a recreated target clears the applied state and is patched again.
    /// </summary>
    /// <returns><c>true</c> when the patch is applied to a live target.</returns>
    internal bool Apply()
    {
        object target = _host.ResolveTarget(_data.itemId);
        if (target == null)
        {
            ModLog.Warn($"No targets found when patching `{_data.itemId}`!");
            return false;
        }

        if (IsApplied)
        {
            if (ReferenceEquals(target, _appliedTarget))
                return true;

            // The game recreated the inventory object, so the previously applied values no longer exist on it
            ModLogExtensions.InfoIfDebugBuild($"Inventory object `{_data.itemId}` was recreated; re-applying patch data");
            Reset();
        }

        _appliedTarget = target;

        CaptureVanillaState(target);
        WriteInheritanceSettings(target);
        WritePrayerValues(target);
        DeleteVanillaEffects(target);
        AddEffects(target);
        ApplyEffectOverrides(target);

        return true;
    }

    /// <summary>
    /// Reverts everything the patch applied. Reverting twice, or reverting after the target was
    /// recreated, only clears the applied state.
    /// </summary>
    /// <returns><c>true</c> when the live target was restored.</returns>
    internal bool Revert()
    {
        if (!IsApplied)
            return false;

        object target = _host.ResolveTarget(_data.itemId);
        if (target == null || !ReferenceEquals(target, _appliedTarget))
        {
            // The patched object no longer exists, so its patched values are already gone
            ModLogExtensions.InfoIfDebugBuild($"Skipping revert of `{_data.itemId}`: the patched inventory object no longer exists");
            Reset();
            return false;
        }

        RestoreInheritanceSettings(target);
        RestorePrayerValues(target);
        RestoreEffectOverrides(target);
        RemoveAddedEffects(target);
        RestoreDeletedEffects(target);

        Reset();
        return true;
    }

    /// <summary>
    /// Captures the vanilla values this patch is about to overwrite, before the first write, so revert
    /// can restore them.
    /// </summary>
    private void CaptureVanillaState(object target)
    {
        _inheritance = new InheritanceCapture();
        _prayer = new PrayerCapture();

        BaseInventoryObjectValues settings = _data.inheritenceSettings;
        if (settings != null)
        {
            if (settings.carryOnStart.HasValue)
                _inheritance.CarryOnStart = _host.ReadCarryOnStart(target);

            if (settings.preserveInNewGamePlus.HasValue)
                _inheritance.PreserveInNewGamePlus = _host.ReadPreserveInNewGamePlus(target);
        }

        if (!_host.IsPrayer(target))
            return;

        _prayer.FervourCost = _host.ReadFervourCost(target);
        _prayer.EffectTime = _host.ReadEffectTime(target);
    }

    /// <summary>
    /// Writes only the inheritance fields the JSON actually carries.
    /// </summary>
    private void WriteInheritanceSettings(object target)
    {
        BaseInventoryObjectValues settings = _data.inheritenceSettings;
        if (settings == null)
            return;

        if (_inheritance.CarryOnStart.HasValue)
            _host.WriteCarryOnStart(target, settings.carryOnStart.Value);

        if (_inheritance.PreserveInNewGamePlus.HasValue)
            _host.WritePreserveInNewGamePlus(target, settings.preserveInNewGamePlus.Value);
    }

    private void RestoreInheritanceSettings(object target)
    {
        if (_inheritance == null)
            return;

        if (_inheritance.CarryOnStart.HasValue)
            _host.WriteCarryOnStart(target, _inheritance.CarryOnStart.Value);

        if (_inheritance.PreserveInNewGamePlus.HasValue)
            _host.WritePreserveInNewGamePlus(target, _inheritance.PreserveInNewGamePlus.Value);
    }

    private void WritePrayerValues(object target)
    {
        if (_prayer == null || !_host.IsPrayer(target))
            return;

        if (_data.fervourCost.HasValue)
            _host.WriteFervourCost(target, _data.fervourCost.Value);

        if (_data.prayerDuration.HasValue)
            _host.WriteEffectTime(target, _data.prayerDuration.Value);
    }

    private void RestorePrayerValues(object target)
    {
        if (_prayer == null || !_host.IsPrayer(target))
            return;

        if (_prayer.FervourCost.HasValue)
            _host.WriteFervourCost(target, _prayer.FervourCost.Value);

        if (_prayer.EffectTime.HasValue)
            _host.WriteEffectTime(target, _prayer.EffectTime.Value);
    }

    /// <summary>
    /// Deletes the vanilla effects that match a deletion condition, keeping their serialized snapshot so
    /// revert can recreate them.
    /// </summary>
    private void DeleteVanillaEffects(object target)
    {
        _deletedEffects.Clear();
        if (_data.effectDeletions.Count == 0)
            return;

        foreach (object component in _host.GetComponents(target))
        {
            // Provenance is checked before the snapshot or any deletion condition is evaluated
            if (RefuseTracked(component, "snapshot or delete"))
                continue;

            ObjectEffectValues snapshot = _host.ReadEffectValues(component);
            if (snapshot == null)
                continue;

            if (!MatchesAnyDeletion(snapshot))
                continue;

            _host.DisableComponent(component);
            _host.DestroyComponent(component);
            _deletedEffects.Add(new DeletedEffect(snapshot));
            ModLogExtensions.WarnIfDebugBuild($"Disabling MonoBehavior of type `{snapshot.GetType()}` on inventory object `{_data.itemId}`!");
        }
    }

    /// <summary>
    /// Adds the JSON effect additions to the target.
    /// </summary>
    private void AddEffects(object target)
    {
        _addedComponents.Clear();
        foreach (ObjectEffectValues addition in _data.effectAdditions)
        {
            object component = AddComponentOf(target, addition.GetType(), addition.GetType().ToString());
            if (component == null)
                continue;
            if (RefuseTracked(component, "apply a JSON addition to"))
                continue;

            // An addition that replaces a deleted vanilla effect inherits the values the JSON model does
            // not carry (layer masks, VFX prefabs, ...) before its own JSON overrides are applied
            addition.InheritVanillaValues(FindDeletedEffect(addition.GetType()));
            ApplyNewEffectValues(target, component, addition);
            _addedComponents.Add(component);
        }
    }

    /// <summary>
    /// Recreates the vanilla effects this patch deleted.
    /// </summary>
    private void RestoreDeletedEffects(object target)
    {
        foreach (DeletedEffect deleted in _deletedEffects)
        {
            object component = AddComponentOf(target, deleted.Values.GetType(), $"for inventory object `{_data.itemId}`");
            if (component == null)
                continue;
            if (RefuseTracked(component, "recreate a deleted vanilla effect on"))
                continue;

            ApplyNewEffectValues(target, component, deleted.Values);
            ModLogExtensions.WarnIfDebugBuild($"Successfully reverted vanilla ObjectEffect `{component}` of type `{component.GetType()}`!");
        }
    }

    private object AddComponentOf(object target, Type jsonType, string failureContext)
    {
        if (!EffectTypeRegistry.TryResolveScriptType(jsonType, out Type scriptType, out string diagnostic))
        {
            ModLog.Error(diagnostic);
            return null;
        }

        object component = _host.AddComponent(target, scriptType);
        if (component == null)
        {
            ModLog.Error($"Failed to create MonoBehavior of script type `{scriptType}` {failureContext}!");
            return null;
        }
        return component;
    }

    private void RemoveAddedEffects(object target)
    {
        foreach (object component in _addedComponents)
        {
            if (RefuseTracked(component, "destroy JSON-added effect"))
                continue;

            // A JSON-added ItemFlag on a Relic owns whatever flag state it established. Clear that
            // owned state through its un-equip hook before destroying it, otherwise a flag set during
            // a pass or a later equip would outlive the component.
            if (IsRelicItemFlag(target, component))
                _host.DisableComponent(component);

            _host.DestroyComponent(component);
        }
    }

    /// <summary>
    /// Applies the optional Relic-only in-place overrides after additions. Each valid pair selects
    /// exactly one live component by exact registered type and registered match semantics, captures
    /// the original value of each field it will actually change, and writes only those changed
    /// fields. Invalid, missing, ambiguous, and tracked candidates produce diagnostics and writes
    /// nothing. The JSON DTO is only read.
    /// </summary>
    private void ApplyEffectOverrides(object target)
    {
        if (_data.effectOverrides == null || _data.effectOverrides.Count == 0)
            return;

        if (!_host.IsRelic(target))
        {
            _host.ReportDiagnostic(
                $"Ignoring effectOverrides for `{_data.itemId}`: in-place Relic overrides are only supported on Relic targets; " +
                "no effect values were read or written.");
            return;
        }

        for (int index = 0; index < _data.effectOverrides.Count; index++)
        {
            ObjectEffectOverrideValues entry = _data.effectOverrides[index];
            if (!TryValidateOverride(entry, index, out Type valuesType))
                continue;

            List<object> matches = [];
            foreach (object component in _host.GetComponents(target))
            {
                if (component == null)
                    continue;

                // Unity removes a destroyed component at end of frame, so GetComponents can still
                // surface a component deleted by this same patch. It is not a live override target.
                if (_host.IsPendingDestruction(component))
                    continue;

                Type scriptType = _host.GetComponentType(component);
                if (!EffectTypeRegistry.TryResolveJsonType(scriptType, out Type jsonType, out _)
                    || jsonType != valuesType)
                    continue;

                if (RefuseTracked(component, "override values on"))
                    continue;

                ObjectEffectValues snapshot = _host.ReadEffectValues(component);
                if (snapshot == null)
                    continue;

                // Reuse the registered match semantics: same actual type and every non-null condition
                // field equals the live snapshot. The match DTO is never written.
                if (EffectTypeRegistry.Matches(snapshot, entry.match))
                    matches.Add(component);
            }

            string condition = DescribeCondition(entry.match);
            if (matches.Count == 0)
            {
                _host.ReportDiagnostic(
                    $"No live components matched effectOverrides[{index}] condition `{condition}` on Relic `{_data.itemId}`; " +
                    "no values were written.");
                continue;
            }
            if (matches.Count > 1)
            {
                _host.ReportDiagnostic(
                    $"Found {matches.Count} live components matching effectOverrides[{index}] condition `{condition}` on Relic " +
                    $"`{_data.itemId}`; an override must select exactly one component, so none were written.");
                continue;
            }

            object matched = matches[0];
            ObjectEffectValues live = _host.ReadEffectValues(matched);
            if (live == null)
                continue;

            ObjectEffectValues changed = CreateChangedPartial(valuesType, entry.values, live, matched);
            if (!HasAnyNonNullPublicField(changed))
                continue;

            WriteExistingEffectValuesInPlace(target, matched, changed);
        }
    }

    /// <summary>
    /// Restores the captured original fields of the live components this patch overrode in place.
    /// Captures belonging to JSON-added components are intentionally not restored: those components
    /// are removed by their owner after this step, after their owned flag state is cleared.
    /// </summary>
    private void RestoreEffectOverrides(object target)
    {
        if (_overrideCaptures.Count == 0)
            return;

        List<object> liveComponents = _host.GetComponents(target)?.ToList() ?? [];
        foreach (IGrouping<object, OverrideCapture> group in _overrideCaptures.GroupBy(capture => capture.Component, ReferenceEqualityComparer.Instance))
        {
            object component = group.Key;
            if (_addedComponents.Any(added => ReferenceEquals(added, component)))
                continue;
            if (_host.IsPendingDestruction(component))
                continue;
            if (!liveComponents.Any(live => ReferenceEquals(live, component)))
                continue;
            if (RefuseTracked(component, "restore overridden values on"))
                continue;

            Type valuesType = group.First().ValuesType;
            var partial = (ObjectEffectValues)Activator.CreateInstance(valuesType);
            foreach (OverrideCapture capture in group)
            {
                FieldInfo field = valuesType.GetField(capture.FieldName, BindingFlags.Public | BindingFlags.Instance);
                if (field == null)
                    continue;

                field.SetValue(partial, capture.OriginalValue);
                if (capture.OriginalValue == null)
                    partial.MarkNullRestore(capture.FieldName);
            }

            if (HasAnyNonNullPublicField(partial) || group.Any(capture => capture.OriginalValue == null))
                WriteExistingEffectValuesInPlace(target, component, partial);
        }
    }

    /// <summary>
    /// Validates one exact-typed Relic override pair. Diagnostics are reported through the host and
    /// contain the override index and the relevant reason.
    /// </summary>
    private bool TryValidateOverride(ObjectEffectOverrideValues entry, int index, out Type valuesType)
    {
        valuesType = null;
        string prefix = $"Invalid effectOverrides[{index}] for `{_data.itemId}`: ";
        if (entry == null)
        {
            _host.ReportDiagnostic(prefix + "the entry is null.");
            return false;
        }
        if (entry.match == null)
        {
            _host.ReportDiagnostic(prefix + "match is null and must name a registered condition type.");
            return false;
        }
        if (entry.values == null)
        {
            _host.ReportDiagnostic(prefix + "values is null and must name the registered values type to write.");
            return false;
        }

        Type matchType = entry.match.GetType();
        valuesType = entry.values.GetType();
        if (matchType != valuesType)
        {
            _host.ReportDiagnostic(
                prefix + $"match and values must have the same exact registered Values type; match is `{matchType.FullName}` " +
                $"and values is `{valuesType.FullName}`.");
            valuesType = null;
            return false;
        }
        if (entry.match is IncorruptHandBellValues bellMatch && bellMatch.TryGetUnmodeledJsonMemberNames(out string[] matchUnmodeled))
        {
            _host.ReportDiagnostic(
                prefix + $"refusing to match on unsupported fields in `match` ({string.Join(", ", matchUnmodeled)}); " +
                "they are not part of the modeled data contract and no component was modified.");
            valuesType = null;
            return false;
        }
        if (entry.values is IncorruptHandBellValues bellValues && bellValues.TryGetUnmodeledJsonMemberNames(out string[] valuesUnmodeled))
        {
            _host.ReportDiagnostic(
                prefix + $"refusing to write unsupported fields in `values` ({string.Join(", ", valuesUnmodeled)}); " +
                "they are not part of the modeled data contract and no component was modified.");
            valuesType = null;
            return false;
        }
        string typeDiagnostic = null;
        if (!typeof(ObjectEffectValues).IsAssignableFrom(valuesType)
            || !EffectTypeRegistry.TryResolveScriptType(valuesType, out _, out typeDiagnostic))
        {
            _host.ReportDiagnostic(
                prefix + $"`{valuesType.FullName}` is not a registered ObjectEffectValues type" +
                (string.IsNullOrEmpty(typeDiagnostic) ? "." : ": " + typeDiagnostic));
            valuesType = null;
            return false;
        }
        if (!HasAnyNonNullPublicField(entry.match))
        {
            _host.ReportDiagnostic(prefix + "match has no non-null field to use as a condition; an empty condition matches nothing.");
            return false;
        }
        if (!HasAnyNonNullPublicField(entry.values))
        {
            _host.ReportDiagnostic(prefix + "values has no non-null field to write; null fields mean leave the field alone.");
            return false;
        }
        return true;
    }

    /// <summary>
    /// Builds a fresh partial values instance containing only requested non-null fields that differ
    /// from the live snapshot, capturing the original value of each changed field once per component.
    /// </summary>
    private ObjectEffectValues CreateChangedPartial(
        Type valuesType,
        ObjectEffectValues requested,
        ObjectEffectValues live,
        object component)
    {
        var partial = (ObjectEffectValues)Activator.CreateInstance(valuesType);
        foreach (FieldInfo field in valuesType.GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            object requestedValue = field.GetValue(requested);
            if (requestedValue == null)
                continue;

            object originalValue = field.GetValue(live);
            if (ValuesEqual(requestedValue, originalValue))
                continue;

            field.SetValue(partial, requestedValue);
            if (!_overrideCaptures.Any(capture =>
                ReferenceEquals(capture.Component, component)
                && string.Equals(capture.FieldName, field.Name, StringComparison.Ordinal)))
            {
                _overrideCaptures.Add(new OverrideCapture(component, valuesType, field.Name, originalValue));
            }
        }
        return partial;
    }

    /// <summary>
    /// Writes changed fields to an existing component. A Relic ItemFlag is re-run through its own
    /// un-equip hook before the write and its equip hook afterwards when the Relic is equipped: the
    /// old flag is cleared while the old name is still live, then the new field values establish the
    /// new owned flag immediately. Other components and non-Relic items keep plain value writes.
    /// </summary>
    private void WriteExistingEffectValuesInPlace(object target, object component, ObjectEffectValues values)
    {
        if (!IsRelicItemFlag(target, component))
        {
            _host.ApplyEffectValues(component, values);
            return;
        }

        bool equipped = _host.IsRelicEquipped(target);
        _host.DisableComponent(component);
        _host.ApplyEffectValues(component, values);
        if (equipped)
            _host.EnableComponent(component);
    }

    /// <summary>
    /// Writes values to a newly created component. A JSON-added or recreated Relic ItemFlag on an
    /// equipped Relic gets its equip hook immediately, so its flag is established without waiting for
    /// an unrelated later equip. An unequipped Relic leaves the component for the game's equip path.
    /// </summary>
    private void ApplyNewEffectValues(object target, object component, ObjectEffectValues values)
    {
        _host.ApplyEffectValues(component, values);
        if (IsRelicItemFlag(target, component) && _host.IsRelicEquipped(target))
            _host.EnableComponent(component);
    }

    private bool IsRelicItemFlag(object target, object component)
    {
        if (!_host.IsRelic(target))
            return false;

        Type scriptType = _host.GetComponentType(component);
        return scriptType != null && typeof(ItemFlag).IsAssignableFrom(scriptType);
    }

    private static bool HasAnyNonNullPublicField(object values)
    {
        if (values == null)
            return false;

        return values.GetType()
            .GetFields(BindingFlags.Public | BindingFlags.Instance)
            .Any(field => field.GetValue(values) != null);
    }

    /// <summary>
    /// Structural equality for DTO values: scalars and strings by value, lists element by element,
    /// and simple value objects such as <c>ObjectEffect.Condition</c> by their public fields.
    /// </summary>
    private static bool ValuesEqual(object left, object right)
    {
        if (ReferenceEquals(left, right))
            return true;
        if (left == null || right == null)
            return false;

        Type leftType = left.GetType();
        if (leftType != right.GetType())
            return false;
        if (left is string || leftType.IsPrimitive || leftType.IsEnum || left is decimal || left is DateTime || left is Guid)
            return left.Equals(right);
        if (left is IEnumerable leftItems && right is IEnumerable rightItems)
        {
            IEnumerator leftEnumerator = leftItems.GetEnumerator();
            IEnumerator rightEnumerator = rightItems.GetEnumerator();
            while (true)
            {
                bool hasLeft = leftEnumerator.MoveNext();
                bool hasRight = rightEnumerator.MoveNext();
                if (hasLeft != hasRight)
                    return false;
                if (!hasLeft)
                    return true;
                if (!ValuesEqual(leftEnumerator.Current, rightEnumerator.Current))
                    return false;
            }
        }

        FieldInfo[] fields = leftType.GetFields(BindingFlags.Public | BindingFlags.Instance);
        if (fields.Length == 0)
            return left.Equals(right);
        foreach (FieldInfo field in fields)
        {
            if (!ValuesEqual(field.GetValue(left), field.GetValue(right)))
                return false;
        }
        return true;
    }

    private static string DescribeCondition(ObjectEffectValues condition)
    {
        IEnumerable<string> fields = condition.GetType()
            .GetFields(BindingFlags.Public | BindingFlags.Instance)
            .Where(field => field.GetValue(condition) != null)
            .Select(field => $"{field.Name}={FormatConditionValue(field.GetValue(condition))}");
        return $"{condition.GetType().Name} {{ {string.Join(", ", fields.ToArray())} }}";
    }

    private static string FormatConditionValue(object value)
    {
        if (value == null)
            return "null";
        if (value is string text)
            return text.Length == 0 ? "\"\"" : text;
        if (value is IEnumerable items)
        {
            List<string> rendered = [];
            foreach (object item in items)
                rendered.Add(item?.ToString() ?? "null");
            return $"[{string.Join(", ", rendered.ToArray())}]";
        }
        return value.ToString();
    }

    /// <summary>
    /// Fail-safe provenance guard: a tracked external host is diagnosed and never handed to a
    /// destructive or mutating JSON operation.
    /// </summary>
    private bool RefuseTracked(object component, string action)
    {
        if (!_host.IsTrackedEffect(component))
            return false;

        _host.ReportDiagnostic(
            $"Refusing to {action} tracked external effect host `{_host.GetComponentType(component)?.FullName}` " +
            $"for inventory object `{_data.itemId}`; the external host is left intact.");
        return true;
    }

    /// <summary>
    /// Clears the applied state so the patch can be applied to a (possibly recreated) inventory object.
    /// It does not touch the previously patched object; that object is either gone or already reverted.
    /// </summary>
    private void Reset()
    {
        _appliedTarget = null;
        _inheritance = null;
        _prayer = null;
        _addedComponents.Clear();
        _deletedEffects.Clear();
        _overrideCaptures.Clear();
    }

    private bool MatchesAnyDeletion(ObjectEffectValues snapshot)
    {
        return _data.effectDeletions.Any(deletion => EffectTypeRegistry.Matches(snapshot, deletion));
    }

    private ObjectEffectValues FindDeletedEffect(Type additionType)
    {
        return _deletedEffects
            .Select(x => x.Values)
            .FirstOrDefault(values => values.GetType() == additionType);
    }

    /// <summary>
    /// The vanilla inheritance values captured before the patch first wrote them.
    /// </summary>
    private sealed class InheritanceCapture
    {
        internal bool? CarryOnStart;
        internal bool? PreserveInNewGamePlus;
    }

    /// <summary>
    /// The vanilla prayer values captured before the patch first wrote them.
    /// </summary>
    private sealed class PrayerCapture
    {
        internal int? FervourCost;
        internal float? EffectTime;
    }

    /// <summary>
    /// A vanilla effect this patch deleted, kept as the serialized snapshot revert recreates it from.
    /// </summary>
    private sealed class DeletedEffect
    {
        internal DeletedEffect(ObjectEffectValues values)
        {
            Values = values;
        }

        internal ObjectEffectValues Values { get; }
    }

    /// <summary>
    /// One original field value captured before the first in-place write to a live component.
    /// </summary>
    private sealed class OverrideCapture
    {
        internal OverrideCapture(object component, Type valuesType, string fieldName, object originalValue)
        {
            Component = component;
            ValuesType = valuesType;
            FieldName = fieldName;
            OriginalValue = originalValue;
        }

        internal object Component { get; }
        internal Type ValuesType { get; }
        internal string FieldName { get; }
        internal object OriginalValue { get; }
    }

    /// <summary>
    /// Groups captures by component instance identity rather than by any overridden Equals.
    /// </summary>
    private sealed class ReferenceEqualityComparer : IEqualityComparer<object>
    {
        internal static ReferenceEqualityComparer Instance { get; } = new();

        public new bool Equals(object x, object y) => ReferenceEquals(x, y);

        public int GetHashCode(object obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
    }
}
