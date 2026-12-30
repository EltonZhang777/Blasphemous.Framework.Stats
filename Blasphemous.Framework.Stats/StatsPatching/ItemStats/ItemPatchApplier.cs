using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using System;
using System.Collections.Generic;
using System.Linq;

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
    private readonly PrayerRuntimeStatePort _prayerRuntime;

    private readonly List<object> _addedComponents = [];
    private readonly List<DeletedEffect> _deletedEffects = [];

    private object _appliedTarget;
    private InheritanceCapture _inheritance;
    private PrayerCapture _prayer;

    internal ItemPatchApplier(
        InventoryItemData data,
        IItemPatchHost host,
        PrayerRuntimeStatePort prayerRuntime = null)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        // Non-Unity hosts opt into Prayer runtime state explicitly. Production appliers always
        // resolve the single running-mod port through the Unity host.
        _prayerRuntime = prayerRuntime
            ?? (_host is UnityItemPatchHost ? PrayerRuntimeStatePort.Instance : null);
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
            _prayerRuntime?.ForgetForRecreatedTarget(this);
            Reset();
        }

        _appliedTarget = target;

        CaptureVanillaState(target);
        ApplyPrayerRuntimeTuning(target);
        WriteInheritanceSettings(target);
        WritePrayerValues(target);
        DeleteVanillaEffects(target);
        AddEffects(target);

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
            _prayerRuntime?.Release(this, targetReachable: false);
            Reset();
            return false;
        }

        // Stop publishing runtime overrides before restoring the generic item fields.
        _prayerRuntime?.Release(this);
        RestoreInheritanceSettings(target);
        RestorePrayerValues(target);
        RemoveAddedEffects();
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

        if (_data.prayerType.HasValue)
        {
            Prayer.PrayerType prayerType = _data.prayerType.Value;
            if (ValidationUtils.Validate(
                prayerType,
                x => Enum.IsDefined(typeof(Prayer.PrayerType), x),
                false,
                false))
            {
                _prayer.PrayerType = _host.ReadPrayerType(target);
                _prayer.ApplyPrayerType = true;
            }
            else
            {
                _host.ReportDiagnostic(
                    $"Ignoring invalid prayerType `{prayerType}` for inventory item `{_data.itemId}`; " +
                    "the native prayer category is left unchanged.");
            }
        }

        if (_data.decipherMax.HasValue)
        {
            int decipherMax = _data.decipherMax.Value;
            if (ValidationUtils.Validate(decipherMax, x => x >= 0, false, false))
            {
                _prayer.DecipherMax = _host.ReadDecipherMax(target);
                _prayer.ApplyDecipherMax = true;
            }
            else
            {
                _host.ReportDiagnostic(
                    $"Ignoring invalid decipherMax `{decipherMax}` for inventory item `{_data.itemId}`; " +
                    "the native decipher cap is left unchanged.");
            }
        }
    }

    /// <summary>
    /// Validates and publishes the typed runtime tuning through the single Prayer runtime port.
    /// Diagnostics and runtime-pending results are owned by the port; the generic item patch
    /// still applies its other fields when runtime tuning itself is rejected.
    /// </summary>
    private void ApplyPrayerRuntimeTuning(object target)
    {
        if (_data.runtimeTuning == null)
            return;

        _prayerRuntime?.Acquire(this, target, _data.itemId, _data.runtimeTuning);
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

        if (_prayer.ApplyPrayerType)
            _host.WritePrayerType(target, _data.prayerType.Value);

        if (_prayer.ApplyDecipherMax)
            _host.WriteDecipherMax(target, _data.decipherMax.Value);
    }

    private void RestorePrayerValues(object target)
    {
        if (_prayer == null || !_host.IsPrayer(target))
            return;

        if (_prayer.FervourCost.HasValue)
            _host.WriteFervourCost(target, _prayer.FervourCost.Value);

        if (_prayer.EffectTime.HasValue)
            _host.WriteEffectTime(target, _prayer.EffectTime.Value);

        if (_prayer.PrayerType.HasValue)
            _host.WritePrayerType(target, _prayer.PrayerType.Value);

        if (_prayer.DecipherMax.HasValue)
            _host.WriteDecipherMax(target, _prayer.DecipherMax.Value);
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
            ReconcilePrayerEffectResidue(target, component);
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
            _addedComponents.Add(component);
            if (addition is PenitentAreaAttackValues pr12)
            {
                string invalidRawInputs = pr12.DescribeInvalidRawInputs();
                if (invalidRawInputs != null)
                {
                    _host.ReportDiagnostic(
                        $"Applying effect addition `{addition.GetType().FullName}` to Prayer " +
                        $"`{_data.itemId}`: invalid PR12 raw radial input(s): {invalidRawInputs}; " +
                        "invalid inputs were not written.");
                }
            }
            try
            {
                _host.ApplyEffectValues(component, addition);
            }
            catch (Exception exception) when (CanReconcilePrayerEffects(target))
            {
                PrayerEffectReconcileResult result = _prayerRuntime.ReconcileEffect(component);
                string status = result.Reconciled
                    ? "the recorded contribution was reconciled exactly once"
                    : result.Status == PrayerEffectReconcileStatus.NothingToDo
                        ? "no recorded runtime contribution remained"
                        : $"runtime result is {result.Status}";
                _host.ReportDiagnostic(
                    $"Applying effect addition `{addition.GetType().FullName}` to Prayer " +
                    $"`{_data.itemId}` failed: {exception.GetType().Name}: {exception.Message}; {status}.");
                if (result.Status != PrayerEffectReconcileStatus.RuntimePending
                    && result.Status != PrayerEffectReconcileStatus.RefusedTracked)
                {
                    _addedComponents.Remove(component);
                    _host.DestroyComponent(component);
                }
            }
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

            try
            {
                _host.ApplyEffectValues(component, deleted.Values);
            }
            catch (Exception exception) when (CanReconcilePrayerEffects(target))
            {
                PrayerEffectReconcileResult result = _prayerRuntime.ReconcileEffect(component);
                _host.ReportDiagnostic(
                    $"Recreating deleted effect `{deleted.Values.GetType().FullName}` on Prayer " +
                    $"`{_data.itemId}` failed: {exception.GetType().Name}: {exception.Message}; " +
                    $"runtime result is {result.Status}.");
                if (result.Status != PrayerEffectReconcileStatus.RuntimePending
                    && result.Status != PrayerEffectReconcileStatus.RefusedTracked)
                    _host.DestroyComponent(component);
                continue;
            }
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

    private void RemoveAddedEffects()
    {
        foreach (object component in _addedComponents)
        {
            if (RefuseTracked(component, "destroy JSON-added effect"))
                continue;

            ReconcilePrayerEffectResidue(_appliedTarget, component);
            _host.DestroyComponent(component);
        }
    }

    private bool CanReconcilePrayerEffects(object target)
    {
        return _prayerRuntime != null
            && target != null
            && _host.IsPrayer(target);
    }

    private void ReconcilePrayerEffectResidue(object target, object component)
    {
        if (!CanReconcilePrayerEffects(target))
            return;

        _prayerRuntime.ReconcileEffect(component);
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
        internal Prayer.PrayerType? PrayerType;
        internal int? DecipherMax;
        internal bool ApplyPrayerType;
        internal bool ApplyDecipherMax;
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
}
