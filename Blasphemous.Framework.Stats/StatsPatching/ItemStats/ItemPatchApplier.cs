using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Relics;
using Blasphemous.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Framework.Inventory;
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
    private readonly Dictionary<object, CherubCapture> _cherubCaptures =
        new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<object> _enabledAddedRelicEffects =
        new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<RelicAreaEffectKind, RelicAreaOwnership> _relicAreaOwnerships = [];
    private readonly HashSet<object> _managedAreaComponents =
        new(ReferenceEqualityComparer.Instance);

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
            {
                ReconcileRelicAreaEffects(target);
                return true;
            }

            // The game recreated the inventory object, so the previously applied values no longer exist on it
            ModLogExtensions.InfoIfDebugBuild($"Inventory object `{_data.itemId}` was recreated; re-applying patch data");
            StopAllRelicAreaConsequences("before re-applying to a recreated Relic target");
            Reset();
        }

        _appliedTarget = target;

        CaptureVanillaState(target);
        WriteInheritanceSettings(target);
        WritePrayerValues(target);
        DeleteVanillaEffects(target);
        AddEffects(target);
        ApplyEffectOverrides(target);
        ReconcileRelicAreaEffects(target);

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
            StopAllRelicAreaConsequences("after the patched Relic target disappeared or was replaced");
            Reset();
            return false;
        }

        RestoreInheritanceSettings(target);
        RestorePrayerValues(target);
        RestoreEffectOverrides(target);
        RemoveAddedEffects(target);
        RestoreDeletedEffects(target);
        ReconcileRelicAreaEffects(target);

        Reset();
        return true;
    }

    /// <summary>
    /// Reconciles DirtyNail/SilverLung area ownership after a Relic field pass or another existing
    /// patch-pass boundary. A missing or replaced Relic target stops only the area consequences this
    /// applier owns; it never guesses writes to the Relic component itself.
    /// </summary>
    internal void ReconcileRelicAreaEffectsDuringPass()
    {
        if (!IsApplied)
            return;

        object target = _host.ResolveTarget(_data.itemId);
        if (target == null || !ReferenceEquals(target, _appliedTarget))
        {
            StopAllRelicAreaConsequences("after the patched Relic target disappeared or was replaced");
            return;
        }

        ReconcileRelicAreaEffects(target);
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

            IItemEffectValues snapshot = _host.ReadEffectValues(component);
            if (snapshot == null)
                continue;

            if (!MatchesAnyDeletion(snapshot))
                continue;

            CherubCapture cherub = null;
            bool isAreaEffect = TryGetRelicAreaEffectKind(target, component, out RelicAreaEffectKind areaKind);
            if (isAreaEffect)
            {
                // DirtyNail/SilverLung's vanilla un-equip hook is lossy: it force-enables every loaded
                // area and erases state this patch does not own. Deleting the component must not run
                // that path. The patch also does not claim area state the vanilla component may have
                // changed before deletion, so pre-disabled and exempt areas are left untouched.
                ModLogExtensions.InfoIfDebugBuild(
                    $"Skipping the lossy un-equip hook for {areaKind} area RelicEffect on `{_data.itemId}`.");
            }
            else if (IsRelicCherub(target, component))
            {
                cherub = CaptureCherubOwnership(target, component, "deleting");
                if (_host.IsRelicEquipped(target))
                {
                    if (cherub.CanInvokeHook)
                    {
                        _host.DisableComponent(component);
                        ObserveCherubDeactivation(cherub.Ownership, "after deleting active");
                    }
                }
                else
                {
                    // A Cherub that was never equipped has not written trap state. Avoid calling
                    // its un-equip hook, which in the real component always writes false.
                    ModLogExtensions.InfoIfDebugBuild(
                        $"Skipping unequip hook for inactive CherubRelicEffect on `{_data.itemId}`.");
                }
            }
            else
            {
                _host.DisableComponent(component);
            }
            _host.DestroyComponent(component);
            _deletedEffects.Add(new DeletedEffect(snapshot, cherub));
            ModLogExtensions.WarnIfDebugBuild($"Disabling MonoBehavior of type `{snapshot.GetType()}` on inventory object `{_data.itemId}`!");
        }
    }

    /// <summary>
    /// Adds the JSON effect additions to the target.
    /// </summary>
    private void AddEffects(object target)
    {
        _addedComponents.Clear();
        foreach (IItemEffectValues addition in _data.effectAdditions)
        {
            object component = AddComponentOf(target, addition.GetType(), addition.GetType().ToString());
            if (component == null)
                continue;
            if (RefuseTracked(component, "apply a JSON addition to"))
                continue;

            // An addition that replaces a deleted vanilla effect inherits the values the JSON model does
            // not carry (layer masks, VFX prefabs, ...) before its own JSON overrides are applied
            if (addition is ObjectEffectValues objectAddition)
            {
                ObjectEffectValues vanilla = FindDeletedEffect(addition.GetType());
                if (vanilla != null)
                    objectAddition.InheritVanillaValues(vanilla);
            }
            if (IsRelicCherub(target, component))
                _cherubCaptures[component] = CaptureCherubOwnership(target, component, "adding");
            bool isAreaEffect = TryGetRelicAreaEffectKind(target, component, out _);
            if (isAreaEffect)
                _managedAreaComponents.Add(component);
            ApplyNewEffectValues(target, component, addition);
            if (!isAreaEffect && IsRelicEffect(target, component) && _host.IsRelicEquipped(target))
                _enabledAddedRelicEffects.Add(component);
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

            if (deleted.Cherub != null && deleted.Cherub.Ownership != null)
                PrepareRestoreCherubOwnership(deleted.Cherub.Ownership);
            ApplyNewEffectValues(target, component, deleted.Values, deleted.Cherub);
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

            // Relic components own runtime state established by their hooks. Clear only that owned
            // state through the real un-equip path before destroying JSON-added components.
            if (IsRelicItemFlag(target, component))
            {
                _host.DisableComponent(component);
            }
            else if (IsRelicCherub(target, component))
            {
                RemoveAddedCherub(target, component);
            }
            else if (TryGetRelicAreaEffectKind(target, component, out _))
            {
                // Area consequences are restored by the post-removal Relic area reconcile. Never run
                // the lossy vanilla un-equip hook for DirtyNail/SilverLung JSON additions.
                _managedAreaComponents.Remove(component);
            }
            else if (IsRelicEffect(target, component)
                && (_host.IsRelicEquipped(target) || _enabledAddedRelicEffects.Contains(component)))
            {
                _host.DisableComponent(component);
            }

            _host.DestroyComponent(component);
            _cherubCaptures.Remove(component);
            _enabledAddedRelicEffects.Remove(component);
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

                ObjectEffectValues snapshot = _host.ReadEffectValues(component) as ObjectEffectValues;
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
            ObjectEffectValues live = _host.ReadEffectValues(matched) as ObjectEffectValues;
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
    private void ApplyNewEffectValues(
        object target,
        object component,
        IItemEffectValues values,
        CherubCapture restoredCherub = null)
    {
        _host.ApplyEffectValues(component, values);
        if (!_host.IsRelic(target) || !_host.IsRelicEquipped(target))
            return;

        if (IsRelicItemFlag(target, component))
        {
            _host.EnableComponent(component);
            return;
        }
        if (!IsRelicEffect(target, component))
            return;

        if (TryGetRelicAreaEffectKind(target, component, out _))
        {
            // DirtyNail/SilverLung area state is established only by the ownership reconciler for
            // JSON-added components. A recreated vanilla component is restored by exact type/values,
            // but its raw equip hook is not replayed, and an unequipped component waits for the game's
            // own later equip broadcast.
            return;
        }

        if (IsRelicCherub(target, component))
        {
            CherubCapture capture = restoredCherub ?? (_cherubCaptures.TryGetValue(component, out CherubCapture added)
                ? added
                : null);
            if (capture == null || !capture.CanInvokeHook)
                return;
            if (restoredCherub != null && HasNoLiveOwnedTarget(capture.Ownership))
                return;

            _host.EnableComponent(component);
            if (restoredCherub != null)
                RestoreOwnedCherubState(capture.Ownership, "after recreating");
            else
                ObserveCherubActivation(capture.Ownership);
            return;
        }

        _host.EnableComponent(component);
    }

    private bool IsRelicItemFlag(object target, object component)
    {
        if (!_host.IsRelic(target))
            return false;

        Type scriptType = _host.GetComponentType(component);
        return scriptType != null && typeof(ItemFlag).IsAssignableFrom(scriptType);
    }

    private bool IsRelicEffect(object target, object component)
    {
        if (!_host.IsRelic(target))
            return false;

        Type scriptType = _host.GetComponentType(component);
        return scriptType != null && typeof(RelicEffect).IsAssignableFrom(scriptType);
    }

    private bool IsRelicCherub(object target, object component)
    {
        if (!_host.IsRelic(target))
            return false;

        Type scriptType = _host.GetComponentType(component);
        return scriptType != null && typeof(CherubRelicEffect).IsAssignableFrom(scriptType);
    }

    private bool TryGetRelicAreaEffectKind(object target, object component, out RelicAreaEffectKind kind)
    {
        kind = default;
        if (!_host.IsRelic(target))
            return false;

        Type scriptType = _host.GetComponentType(component);
        if (scriptType == null)
            return false;

        if (typeof(DirtyNailRelicEffect).IsAssignableFrom(scriptType))
        {
            kind = RelicAreaEffectKind.Mud;
            return true;
        }

        if (typeof(SilverLungRelicEffect).IsAssignableFrom(scriptType))
        {
            kind = RelicAreaEffectKind.Poison;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Establishes, updates, or stops the loaded mud/poison area consequences owned by JSON-added
    /// DirtyNail/SilverLung components. Areas already disabled, exempt mud, missing targets, and
    /// externally changed values are never overwritten without a conflict diagnostic.
    /// </summary>
    private void ReconcileRelicAreaEffects(object target)
    {
        if (_managedAreaComponents.Count == 0 && _relicAreaOwnerships.Count == 0)
            return;

        var liveManagedComponents = new HashSet<object>(ReferenceEqualityComparer.Instance);
        foreach (object component in _host.GetComponents(target))
        {
            if (component == null || !_managedAreaComponents.Contains(component))
                continue;

            if (_host.IsPendingDestruction(component))
            {
                ReportStoppedManagedAreaComponent(component);
                _managedAreaComponents.Remove(component);
                continue;
            }

            liveManagedComponents.Add(component);
        }

        foreach (object component in _managedAreaComponents
            .Where(component => !liveManagedComponents.Contains(component))
            .ToList())
        {
            ReportStoppedManagedAreaComponent(component);
            _managedAreaComponents.Remove(component);
        }

        var activeKinds = new HashSet<RelicAreaEffectKind>();
        bool relicEquipped = _host.IsRelic(target) && _host.IsRelicEquipped(target);
        if (relicEquipped)
        {
            foreach (object component in liveManagedComponents)
            {
                if (TryGetRelicAreaEffectKind(target, component, out RelicAreaEffectKind activeKind))
                    activeKinds.Add(activeKind);
            }
        }

        RelicAreaEffectKind[] kinds = [RelicAreaEffectKind.Mud, RelicAreaEffectKind.Poison];
        foreach (RelicAreaEffectKind kind in kinds)
        {
            bool effectActive = activeKinds.Contains(kind);
            List<object> loadedAreas = (_host.GetRelicAreaTargets(kind) ?? Enumerable.Empty<object>())
                .Where(area => area != null)
                .ToList();
            var loadedSet = new HashSet<object>(loadedAreas, ReferenceEqualityComparer.Instance);
            _relicAreaOwnerships.TryGetValue(kind, out RelicAreaOwnership ownership);

            if (!effectActive)
            {
                if (ownership == null)
                    continue;

                foreach (RelicAreaEntry entry in ownership.Entries.ToList())
                {
                    if (!entry.Missing)
                        RestoreRelicAreaEntryState(kind, entry, "while stopping the Relic area consequence");
                }

                ownership.Entries.Clear();
                _relicAreaOwnerships.Remove(kind);
                continue;
            }

            if (ownership == null)
            {
                ownership = new RelicAreaOwnership(kind);
                _relicAreaOwnerships[kind] = ownership;
            }

            foreach (RelicAreaEntry entry in ownership.Entries.ToList())
            {
                if (entry.Missing)
                {
                    if (!loadedSet.Contains(entry.Target) || !_host.IsRelicAreaTargetAlive(entry.Target, kind))
                        continue;

                    entry.Missing = false;
                }

                if (!loadedSet.Contains(entry.Target)
                    || !_host.IsRelicAreaTargetAlive(entry.Target, kind)
                    || !_host.TryReadRelicAreaState(entry.Target, kind, out bool isDisabled, out bool isExempt))
                {
                    entry.Missing = true;
                    _host.ReportDiagnostic(
                        $"{RelicAreaEffectName(kind)} on Relic `{_data.itemId}`: {RelicAreaLabel(kind)} area " +
                        $"`{DescribeRelicArea(entry.Target)}` is missing, destroyed, or outside the loaded active vanilla scope; " +
                        "its IsDisabled state was not guessed or written.");
                    continue;
                }

                bool affected = kind != RelicAreaEffectKind.Mud || !isExempt;
                if (!affected)
                {
                    RestoreRelicAreaEntryState(kind, entry, "after the area became effectively exempt");
                    ownership.Entries.Remove(entry);
                    continue;
                }

                if (entry.Conflict)
                {
                    if (entry.LaterValue != isDisabled)
                        RecordRelicAreaConflict(kind, entry, isDisabled, "while reconciling an active Relic area consequence");
                    continue;
                }

                if (isDisabled != entry.LastObservedIsDisabled)
                    RecordRelicAreaConflict(kind, entry, isDisabled, "while reconciling an active Relic area consequence");
            }

            var ownedTargets = new HashSet<object>(
                ownership.Entries.Select(entry => entry.Target),
                ReferenceEqualityComparer.Instance);
            foreach (object area in loadedAreas)
            {
                if (ownedTargets.Contains(area))
                    continue;

                if (!_host.IsRelicAreaTargetAlive(area, kind))
                {
                    _host.ReportDiagnostic(
                        $"{RelicAreaEffectName(kind)} on Relic `{_data.itemId}`: {RelicAreaLabel(kind)} area " +
                        $"`{DescribeRelicArea(area)}` is missing or destroyed; its IsDisabled state was not guessed or written.");
                    continue;
                }

                if (!_host.TryReadRelicAreaState(area, kind, out bool isDisabled, out bool isExempt))
                {
                    _host.ReportDiagnostic(
                        $"{RelicAreaEffectName(kind)} on Relic `{_data.itemId}`: {RelicAreaLabel(kind)} area " +
                        $"`{DescribeRelicArea(area)}` could not be read; its IsDisabled state was not guessed or written.");
                    continue;
                }

                if (kind == RelicAreaEffectKind.Mud && isExempt)
                    continue;

                // The patch only owns an enabled -> disabled transition it performs itself. An area
                // already disabled before this pass is never claimed or later force-enabled.
                if (isDisabled)
                    continue;

                var entry = new RelicAreaEntry(area, isDisabled)
                {
                    LastObservedIsDisabled = true,
                };
                ownership.Entries.Add(entry);
                if (_host.TryWriteRelicAreaDisabled(area, kind, true))
                    continue;

                ownership.Entries.Remove(entry);
                _host.ReportDiagnostic(
                    $"{RelicAreaEffectName(kind)} on Relic `{_data.itemId}`: {RelicAreaLabel(kind)} area " +
                    $"`{DescribeRelicArea(area)}` refused the IsDisabled write `True`; the current state was retained and is not owned by this patch.");
            }

            if (ownership.Entries.Count == 0)
                _relicAreaOwnerships.Remove(kind);
        }
    }

    private void ReportStoppedManagedAreaComponent(object component)
    {
        string componentName = _host.GetComponentType(component)?.Name ?? "RelicEffect";
        _host.ReportDiagnostic(
            $"{componentName} on Relic `{_data.itemId}`: a managed area-effect component is missing, destroyed, or pending destruction; " +
            "its owned area consequence was stopped without guessing the component state.");
    }

    private void RecordRelicAreaConflict(
        RelicAreaEffectKind kind,
        RelicAreaEntry entry,
        bool laterValue,
        string context)
    {
        entry.Conflict = true;
        entry.LaterValue = laterValue;
        _host.ReportDiagnostic(
            $"Conflict {context} on Relic `{_data.itemId}`: {RelicAreaEffectName(kind)} changed {RelicAreaLabel(kind)} area " +
            $"`{DescribeRelicArea(entry.Target)}` IsDisabled from `{entry.LastObservedIsDisabled}` to `{laterValue}` " +
            "after this patch's write; the later value is preserved instead of being overwritten.");
    }

    private void RestoreRelicAreaEntryState(
        RelicAreaEffectKind kind,
        RelicAreaEntry entry,
        string context)
    {
        bool inLoadedScope = (_host.GetRelicAreaTargets(kind) ?? Enumerable.Empty<object>())
            .Any(area => ReferenceEquals(area, entry.Target));
        if (entry.Missing
            || !inLoadedScope
            || !_host.IsRelicAreaTargetAlive(entry.Target, kind)
            || !_host.TryReadRelicAreaState(entry.Target, kind, out bool current, out _))
        {
            entry.Missing = true;
            _host.ReportDiagnostic(
                $"{RelicAreaEffectName(kind)} on Relic `{_data.itemId}` {context}: {RelicAreaLabel(kind)} area " +
                $"`{DescribeRelicArea(entry.Target)}` is missing, destroyed, or outside the loaded active vanilla scope; " +
                "its IsDisabled state was not guessed or written.");
            return;
        }

        if (entry.Conflict)
        {
            if (entry.LaterValue != current)
                RecordRelicAreaConflict(kind, entry, current, context);
        }
        else if (current != entry.LastObservedIsDisabled)
        {
            RecordRelicAreaConflict(kind, entry, current, context);
        }

        bool desired = entry.Conflict && entry.LaterValue.HasValue
            ? entry.LaterValue.Value
            : entry.PriorIsDisabled;
        if (current == desired)
        {
            entry.LastObservedIsDisabled = desired;
            return;
        }

        if (_host.TryWriteRelicAreaDisabled(entry.Target, kind, desired))
        {
            entry.LastObservedIsDisabled = desired;
            return;
        }

        entry.LastObservedIsDisabled = current;
        _host.ReportDiagnostic(
            $"{RelicAreaEffectName(kind)} on Relic `{_data.itemId}` {context}: {RelicAreaLabel(kind)} area " +
            $"`{DescribeRelicArea(entry.Target)}` refused the IsDisabled write `{desired}`; the current value `{current}` was retained.");
    }

    private void StopAllRelicAreaConsequences(string context)
    {
        foreach (RelicAreaEffectKind kind in _relicAreaOwnerships.Keys.ToList())
        {
            RelicAreaOwnership ownership = _relicAreaOwnerships[kind];
            foreach (RelicAreaEntry entry in ownership.Entries.ToList())
            {
                if (!entry.Missing)
                    RestoreRelicAreaEntryState(kind, entry, context);
            }
        }

        _relicAreaOwnerships.Clear();
    }

    private static string RelicAreaEffectName(RelicAreaEffectKind kind)
    {
        return kind == RelicAreaEffectKind.Mud
            ? nameof(DirtyNailRelicEffect)
            : nameof(SilverLungRelicEffect);
    }

    private static string RelicAreaLabel(RelicAreaEffectKind kind)
    {
        return kind == RelicAreaEffectKind.Mud ? "mud" : "poison";
    }

    private static string DescribeRelicArea(object target)
    {
        return target?.ToString() ?? "<destroyed area>";
    }

    /// <summary>
    /// Captures each affected trap's prior AvoidTrapDamage before this patch lets a Cherub hook
    /// change it. Exactly one live target is required; missing, ambiguous, and destroyed targets
    /// only produce diagnostics. A successful capture owns that single value until revert.
    /// </summary>
    private CherubCapture CaptureCherubOwnership(object target, object component, string action)
    {
        var capture = new CherubCapture();
        string prefix = $"CherubRelicEffect `{_host.GetComponentType(component)?.FullName}` on Relic `{_data.itemId}` ({action}): ";
        List<object> candidates = (_host.GetCherubTrapTargets(target) ?? Enumerable.Empty<object>())
            .Where(candidate => candidate != null)
            .ToList();
        if (candidates.Count == 0)
        {
            _host.ReportDiagnostic(prefix + "no CheckTrap target is available, so AvoidTrapDamage was not captured or written.");
            return capture;
        }
        if (candidates.Count > 1)
        {
            _host.ReportDiagnostic(
                prefix + $"{candidates.Count} CheckTrap targets are ambiguous; AvoidTrapDamage was not captured or written.");
            return capture;
        }

        object trap = candidates[0];
        if (!_host.IsRelicStateTargetAlive(trap))
        {
            _host.ReportDiagnostic(prefix + "the CheckTrap target is already destroyed; AvoidTrapDamage was not captured or written.");
            return capture;
        }
        if (!_host.TryReadAvoidTrapDamage(trap, out bool prior))
        {
            _host.ReportDiagnostic(prefix + "the CheckTrap target could not be read; AvoidTrapDamage was not captured or written.");
            return capture;
        }

        capture.Ownership = new CherubOwnership(trap, prior);
        capture.CanInvokeHook = true;
        return capture;
    }

    /// <summary>
    /// Records the state produced by the real equip hook. From this point a value different from
    /// this observation is a later write and must be preserved with a conflict diagnostic.
    /// </summary>
    private void ObserveCherubActivation(CherubOwnership ownership)
    {
        ownership.ActivatedByPatch = true;
        string prefix = $"CherubRelicEffect on Relic `{_data.itemId}` after equip hook: ";
        foreach (CherubTrapState entry in ownership.Entries)
        {
            if (!_host.IsRelicStateTargetAlive(entry.Target))
            {
                entry.Missing = true;
                _host.ReportDiagnostic(prefix + "the CheckTrap target is destroyed; no state was guessed.");
                continue;
            }
            if (!_host.TryReadAvoidTrapDamage(entry.Target, out bool observed))
            {
                entry.Missing = true;
                _host.ReportDiagnostic(prefix + "the CheckTrap target could not be read; no state was guessed.");
                continue;
            }
            entry.LastObserved = observed;
        }
    }

    /// <summary>
    /// Records the state left by the real un-equip hook after an active vanilla Cherub is deleted.
    /// The stopped value stays in effect while the patch is active; revert restores the captured
    /// prior or preserves a later conflicting write. A vanished target is only diagnosed.
    /// </summary>
    private void ObserveCherubDeactivation(CherubOwnership ownership, string context)
    {
        string prefix = $"CherubRelicEffect on Relic `{_data.itemId}` {context}: ";
        foreach (CherubTrapState entry in ownership.Entries)
        {
            if (!_host.IsRelicStateTargetAlive(entry.Target)
                || !_host.TryReadAvoidTrapDamage(entry.Target, out bool observed))
            {
                entry.Missing = true;
                _host.ReportDiagnostic(prefix + "the CheckTrap target is missing or destroyed; the un-equip result was not observed or guessed.");
                continue;
            }
            entry.LastObserved = observed;
        }
    }

    /// <summary>
    /// Checks a JSON-added Cherub before its un-equip hook runs. An added component that the patch
    /// enabled has an observed last value; when the game later un-equips it, the expected lifecycle
    /// value is false. An added component that the patch never enabled is observed as true when the
    /// game equips it later, and a false value then is a later write even if the captured prior was
    /// also false.
    /// </summary>
    private void PrepareAddedCherubRemoval(CherubOwnership ownership, bool relicEquipped, bool canInvokeHook)
    {
        foreach (CherubTrapState entry in ownership.Entries)
        {
            if (!_host.IsRelicStateTargetAlive(entry.Target) || !_host.TryReadAvoidTrapDamage(entry.Target, out bool current))
            {
                entry.Missing = true;
                _host.ReportDiagnostic(
                    $"CherubRelicEffect on Relic `{_data.itemId}` while removing: the CheckTrap target is missing or destroyed; " +
                    "AvoidTrapDamage was not read, written, or guessed.");
                continue;
            }

            if (!ownership.ActivatedByPatch && relicEquipped && canInvokeHook)
            {
                // The patch did not observe its own equip hook here: the component was added while
                // the Relic was unequipped and the game equipped it later. The expected hook value is
                // true, so false is a later write even when the captured prior was false. Recording
                // that expected value first makes the diagnostic name true -> false, not prior -> false.
                entry.LastObserved = true;
                if (!current)
                    RecordCherubConflict(entry, current, "removing an added active Cherub");
            }
            else if (ownership.ActivatedByPatch && !relicEquipped)
            {
                // This patch enabled the added component while equipped. The Relic is now unequipped,
                // so the game's later un-equip hook is the expected lifecycle write of false. A true
                // value contradicts that consequence and is preserved as a later write.
                entry.LastObserved = false;
                if (current)
                    RecordCherubConflict(entry, current, "removing an added Cherub after the game unequipped its Relic");
            }
            else if (current != entry.LastObserved)
            {
                RecordCherubConflict(entry, current, "removing an added Cherub");
            }
        }
    }

    /// <summary>
    /// Checks the live trap against the value this patch last left before a deleted vanilla Cherub
    /// is recreated. The later value is retained instead of being overwritten by restoration.
    /// </summary>
    private void PrepareRestoreCherubOwnership(CherubOwnership ownership)
    {
        foreach (CherubTrapState entry in ownership.Entries)
        {
            if (!_host.IsRelicStateTargetAlive(entry.Target) || !_host.TryReadAvoidTrapDamage(entry.Target, out bool current))
            {
                entry.Missing = true;
                _host.ReportDiagnostic(
                    $"CherubRelicEffect on Relic `{_data.itemId}` while restoring: the CheckTrap target is missing or destroyed; " +
                    "AvoidTrapDamage was not read, written, or guessed.");
                continue;
            }
            if (current != entry.LastObserved)
                RecordCherubConflict(entry, current, "restoring a deleted Cherub");
        }
    }

    private void RecordCherubConflict(CherubTrapState entry, bool laterValue, string context)
    {
        entry.Conflict = true;
        entry.LaterValue = laterValue;
        _host.ReportDiagnostic(
            $"Conflict {context} on Relic `{_data.itemId}`: AvoidTrapDamage changed from `{entry.LastObserved}` to `{laterValue}` " +
            "after this patch's write; the later value is preserved where possible instead of being overwritten.");
    }

    /// <summary>
    /// Restores this patch's captured prior state after a Cherub hook has run, or retains the later
    /// value recorded by a conflict diagnostic. A target that vanished is only diagnosed.
    /// </summary>
    private void RestoreOwnedCherubState(CherubOwnership ownership, string context)
    {
        foreach (CherubTrapState entry in ownership.Entries)
        {
            if (entry.Missing)
                continue;
            bool desired = entry.Conflict && entry.LaterValue.HasValue
                ? entry.LaterValue.Value
                : entry.Prior;
            if (!_host.IsRelicStateTargetAlive(entry.Target)
                || !_host.TryReadAvoidTrapDamage(entry.Target, out bool current))
            {
                entry.Missing = true;
                _host.ReportDiagnostic(
                    $"CherubRelicEffect on Relic `{_data.itemId}` {context}: the CheckTrap target disappeared; " +
                    "AvoidTrapDamage was not guessed or written.");
                continue;
            }
            if (current == desired)
            {
                entry.LastObserved = desired;
                continue;
            }
            if (_host.TryWriteAvoidTrapDamage(entry.Target, desired))
            {
                entry.LastObserved = desired;
                continue;
            }

            entry.LastObserved = current;
            _host.ReportDiagnostic(
                $"CherubRelicEffect on Relic `{_data.itemId}` {context}: the CheckTrap target refused the AvoidTrapDamage " +
                $"write `{desired}`; the current value `{current}` is retained.");
        }
    }

    /// <summary>
    /// Removes a JSON-added Cherub, clearing only its owned trap consequence. An unusable capture
    /// never invokes the hook, because doing so would guess at an ambiguous or missing target.
    /// </summary>
    private void RemoveAddedCherub(object target, object component)
    {
        if (!_cherubCaptures.TryGetValue(component, out CherubCapture capture) || capture?.Ownership == null)
            return;

        bool equipped = _host.IsRelicEquipped(target);
        bool active = equipped && capture.CanInvokeHook;
        PrepareAddedCherubRemoval(capture.Ownership, equipped, capture.CanInvokeHook);
        if (active && !HasNoLiveOwnedTarget(capture.Ownership))
            _host.DisableComponent(component);
        RestoreOwnedCherubState(capture.Ownership, "after removing");
    }

    private static bool HasNoLiveOwnedTarget(CherubOwnership ownership)
    {
        return ownership == null || ownership.Entries.Count == 0 || ownership.Entries.All(entry => entry.Missing);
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
        _cherubCaptures.Clear();
        _enabledAddedRelicEffects.Clear();
        _relicAreaOwnerships.Clear();
        _managedAreaComponents.Clear();
    }

    private bool MatchesAnyDeletion(IItemEffectValues snapshot)
    {
        return _data.effectDeletions.Any(deletion => EffectTypeRegistry.Matches(snapshot, deletion));
    }

    private ObjectEffectValues FindDeletedEffect(Type additionType)
    {
        return _deletedEffects
            .Select(x => x.Values)
            .OfType<ObjectEffectValues>()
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
        internal DeletedEffect(IItemEffectValues values, CherubCapture cherub)
        {
            Values = values;
            Cherub = cherub;
        }

        internal IItemEffectValues Values { get; }
        internal CherubCapture Cherub { get; }
    }

    /// <summary>
    /// The result of trying to claim one Cherub's AvoidTrapDamage consequence. An unusable capture
    /// deliberately keeps a null Ownership so hooks are never invoked against a guessed target.
    /// </summary>
    private sealed class CherubCapture
    {
        internal CherubOwnership Ownership { get; set; }
        internal bool CanInvokeHook { get; set; }
    }

    /// <summary>
    /// Ownership of the AvoidTrapDamage value on exactly one CheckTrap target for one Cherub
    /// component. #125 can add an analogous ownership object for DirtyNail/SilverLung area state
    /// without changing this trap-specific port or its conflict rules.
    /// </summary>
    private sealed class CherubOwnership
    {
        internal CherubOwnership(object target, bool prior)
        {
            Entries.Add(new CherubTrapState(target, prior));
        }

        internal List<CherubTrapState> Entries { get; } = [];
        internal bool ActivatedByPatch { get; set; }
    }

    private sealed class CherubTrapState
    {
        internal CherubTrapState(object target, bool prior)
        {
            Target = target;
            Prior = prior;
            LastObserved = prior;
        }

        internal object Target { get; }
        internal bool Prior { get; }
        internal bool LastObserved { get; set; }
        internal bool Conflict { get; set; }
        internal bool? LaterValue { get; set; }
        internal bool Missing { get; set; }
    }

    /// <summary>
    /// All area consequences one DirtyNail/SilverLung component established during the current
    /// application, keyed by the loaded vanilla area set.
    /// </summary>
    private sealed class RelicAreaOwnership
    {
        internal RelicAreaOwnership(RelicAreaEffectKind kind)
        {
            Kind = kind;
        }

        internal RelicAreaEffectKind Kind { get; }
        internal List<RelicAreaEntry> Entries { get; } = [];
    }

    /// <summary>
    /// One patch-owned area IsDisabled transition. Prior is always the enabled state observed before
    /// this patch wrote disabled; areas already disabled are never represented by an entry.
    /// </summary>
    private sealed class RelicAreaEntry
    {
        internal RelicAreaEntry(object target, bool priorIsDisabled)
        {
            Target = target;
            PriorIsDisabled = priorIsDisabled;
            LastObservedIsDisabled = priorIsDisabled;
        }

        internal object Target { get; }
        internal bool PriorIsDisabled { get; }
        internal bool LastObservedIsDisabled { get; set; }
        internal bool Conflict { get; set; }
        internal bool? LaterValue { get; set; }
        internal bool Missing { get; set; }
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
