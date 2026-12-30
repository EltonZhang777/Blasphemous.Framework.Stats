using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Framework.Inventory;
using Framework.Managers;
using Gameplay.GameControllers.Environment.AreaEffects;
using Gameplay.GameControllers.Entities;
using Gameplay.GameControllers.Penitent;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats;

/// <summary>
/// The production <see cref="IItemPatchHost"/>: maps the applier's opaque handles to the real
/// <see cref="BaseInventoryObject"/> and <see cref="MonoBehaviour"/> instances.
/// </summary>
internal sealed class UnityItemPatchHost : IItemPatchHost
{
    /// <summary>
    /// The host used by the running mod.
    /// </summary>
    internal static UnityItemPatchHost Instance { get; } = new();

    /// <inheritdoc/>
    public object ResolveTarget(string itemId) => Core.InventoryManager.GetInventoryItemFromId(itemId);

    /// <inheritdoc/>
    public bool IsPrayer(object target) => target is Prayer;

    /// <inheritdoc/>
    public bool IsRelic(object target) => target is Relic;

    /// <inheritdoc/>
    public bool IsRelicEquipped(object target) => target is Relic relic && relic.IsEquiped;

    /// <inheritdoc/>
    public IEnumerable<object> GetComponents(object target)
    {
        return ((BaseInventoryObject)target).gameObject.GetComponents<MonoBehaviour>().Cast<object>();
    }

    /// <inheritdoc/>
    public bool IsTrackedEffect(object component)
    {
        return (component is ObjectEffect effect && TrackedEffectHostRegistry<ObjectEffect>.IsTracked(effect))
            || (component is RelicEffect relicEffect && TrackedEffectHostRegistry<RelicEffect>.IsTracked(relicEffect));
    }

    /// <inheritdoc/>
    public bool IsPendingDestruction(object component)
    {
        return component is MonoBehaviour behaviour && EffectDestructionTracker.IsPendingDestruction(behaviour);
    }

    /// <inheritdoc/>
    public Type GetComponentType(object component) => component?.GetType();

    /// <inheritdoc/>
    public void ReportDiagnostic(string message)
    {
        if (!string.IsNullOrEmpty(message))
            ModLog.Error(message);
    }

    /// <inheritdoc/>
    public object AddComponent(object target, Type scriptType)
    {
        return ((BaseInventoryObject)target).gameObject.AddComponent(scriptType);
    }

    /// <inheritdoc/>
    public void DestroyComponent(object component)
    {
        if (RefuseTracked(component, "destroy"))
            return;

        MonoBehaviour behaviour = (MonoBehaviour)component;
        if (behaviour == null)
            return;

        EffectDestructionTracker.MarkForDestruction(behaviour);
        MonoBehaviour.Destroy(behaviour);
    }

    /// <inheritdoc/>
    public void DisableComponent(object component)
    {
        if (RefuseTracked(component, "disable"))
            return;

        InvokeLifecycleHook(component, "OnUnEquipInventoryObject");
    }

    /// <inheritdoc/>
    public void EnableComponent(object component)
    {
        if (RefuseTracked(component, "enable"))
            return;

        InvokeLifecycleHook(component, "OnEquipInventoryObject");
    }

    /// <summary>
    /// Invokes the Unity lifecycle message used by the existing item-patch path. The game's
    /// <c>ObjectEffect.OnEquipInventoryObject</c> and <c>OnUnEquipInventoryObject</c> are private, and
    /// the vendored TraverseUtils only exposes field/property access, so this retains the module's
    /// existing single Traverse invocation pattern rather than reflecting a new private member.
    /// </summary>
    private static void InvokeLifecycleHook(object component, string hookName)
    {
        if (component is MonoBehaviour behaviour)
            Traverse.Create(behaviour).Method(hookName).GetValue(null);
    }

    /// <inheritdoc/>
    public IItemEffectValues ReadEffectValues(object component)
    {
        if (RefuseTracked(component, "read a snapshot of"))
            return null;

        IItemEffectValues values = EffectTypeRegistry.CreateReadEffectValuesInstance(
            component.GetType(), out string diagnostic);
        if (values != null)
        {
            values.ReadEffectFrom(component);
            return values;
        }

        ReportDiagnostic(diagnostic);
        return null;
    }

    /// <inheritdoc/>
    public void ApplyEffectValues(object component, IItemEffectValues values)
    {
        if (RefuseTracked(component, "apply JSON values to"))
            return;

        values.WriteEffectTo(component);
    }

    /// <inheritdoc/>
    public IEnumerable<object> GetCherubTrapTargets(object target)
    {
        // Mirrors CherubRelicEffect.SetTrapDamage's Penitent lookup, but enumerates every candidate
        // so the applier can refuse an ambiguous layout instead of letting the game choose one.
        Penitent penitent = Core.Logic.Penitent;
        if (penitent == null)
            return [];

        return penitent.GetComponentsInChildren<CheckTrap>(true).Cast<object>().ToList();
    }

    /// <inheritdoc/>
    public bool IsRelicStateTargetAlive(object stateTarget)
    {
        return stateTarget is CheckTrap trap && trap != null;
    }

    /// <inheritdoc/>
    public bool TryReadAvoidTrapDamage(object stateTarget, out bool value)
    {
        value = false;
        if (!(stateTarget is CheckTrap trap) || trap == null)
            return false;

        value = trap.AvoidTrapDamage;
        return true;
    }

    /// <inheritdoc/>
    public bool TryWriteAvoidTrapDamage(object stateTarget, bool value)
    {
        if (!(stateTarget is CheckTrap trap) || trap == null)
            return false;

        trap.AvoidTrapDamage = value;
        return true;
    }

    /// <inheritdoc/>
    public IEnumerable<object> GetRelicAreaTargets(RelicAreaEffectKind kind)
    {
        switch (kind)
        {
            case RelicAreaEffectKind.Mud:
                return UnityEngine.Object.FindObjectsOfType<MudAreaEffect>().Cast<object>().ToList();
            case RelicAreaEffectKind.Poison:
                return UnityEngine.Object.FindObjectsOfType<PoisonAreaEffect>().Cast<object>().ToList();
            default:
                return [];
        }
    }

    /// <inheritdoc/>
    public bool IsRelicAreaTargetAlive(object areaTarget, RelicAreaEffectKind kind)
    {
        switch (kind)
        {
            case RelicAreaEffectKind.Mud:
                return areaTarget is MudAreaEffect mudArea && mudArea != null;
            case RelicAreaEffectKind.Poison:
                return areaTarget is PoisonAreaEffect poisonArea && poisonArea != null;
            default:
                return false;
        }
    }

    /// <inheritdoc/>
    public bool TryReadRelicAreaState(
        object areaTarget,
        RelicAreaEffectKind kind,
        out bool isDisabled,
        out bool isExempt)
    {
        isDisabled = false;
        isExempt = false;
        switch (kind)
        {
            case RelicAreaEffectKind.Mud:
                if (!(areaTarget is MudAreaEffect mudArea) || mudArea == null)
                    return false;

                isDisabled = mudArea.IsDisabled;
                // The live field is the effective value consumed by vanilla DirtyNail: the Relic
                // field-rule pass writes any override into this component field before this read.
                isExempt = mudArea.unafectedByRelic;
                return true;
            case RelicAreaEffectKind.Poison:
                if (!(areaTarget is PoisonAreaEffect poisonArea) || poisonArea == null)
                    return false;

                isDisabled = poisonArea.IsDisabled;
                return true;
            default:
                return false;
        }
    }

    /// <inheritdoc/>
    public bool TryWriteRelicAreaDisabled(object areaTarget, RelicAreaEffectKind kind, bool isDisabled)
    {
        AreaEffect area;
        switch (kind)
        {
            case RelicAreaEffectKind.Mud:
                area = areaTarget as MudAreaEffect;
                break;
            case RelicAreaEffectKind.Poison:
                area = areaTarget as PoisonAreaEffect;
                break;
            default:
                return false;
        }

        if (area == null)
            return false;

        // Always go through EnableEffect so MudAreaEffect applies/resets its movement settings
        // along with the base IsDisabled flag.
        area.EnableEffect(!isDisabled);
        return true;
    }

    private bool RefuseTracked(object component, string action)
    {
        if (!IsTrackedEffect(component))
            return false;

        ReportDiagnostic(
            $"Refusing to {action} tracked external effect host `{GetComponentType(component)?.FullName}` " +
            "from the JSON item-patch machinery; the external host is left intact.");
        return true;
    }

    /// <inheritdoc/>
    public bool ReadCarryOnStart(object target)
    {
        return TraverseUtils.GetValue<bool>(target, "carryonstart", TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    public bool ReadPreserveInNewGamePlus(object target)
    {
        return TraverseUtils.GetValue<bool>(target, "preserveInNewGamePlus", TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    public void WriteCarryOnStart(object target, bool value)
    {
        TraverseUtils.SetValue(ref target, "carryonstart", value, TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    public void WritePreserveInNewGamePlus(object target, bool value)
    {
        TraverseUtils.SetValue(ref target, "preserveInNewGamePlus", value, TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    public int ReadFervourCost(object target) => ((Prayer)target).fervourNeeded;

    /// <inheritdoc/>
    public void WriteFervourCost(object target, int value)
    {
        ((Prayer)target).fervourNeeded = value;
    }

    /// <inheritdoc/>
    public float ReadEffectTime(object target)
    {
        Prayer prayer = (Prayer)target;
        return TraverseUtils.GetValue<float>(prayer, "EffectTime", TraverseUtils.TraverseAccessType.Property);
    }

    /// <inheritdoc/>
    public void WriteEffectTime(object target, float value)
    {
        Prayer prayer = (Prayer)target;
        TraverseUtils.SetValue(ref prayer, "EffectTime", value, TraverseUtils.TraverseAccessType.Property);
    }

    /// <inheritdoc/>
    public float RecomputeEffectTime(object target)
    {
        // Mirrors Prayer.Awake: the maximum EffectTime across the prayer's OnUse + LimitTime effects
        float effectTime = 0f;
        foreach (ObjectEffect effect in ((Prayer)target).GetComponents<ObjectEffect>())
        {
            // Destroyed Unity objects compare equal to null; ignore them before touching GetInstanceID
            if (effect == null
                || EffectDestructionTracker.IsPendingDestruction(effect)
                || TrackedEffectHostRegistry<ObjectEffect>.IsPendingDestruction(effect))
                continue;

            if (effect.effectType == ObjectEffect.EffectType.OnUse && effect.LimitTime && effect.EffectTime > effectTime)
                effectTime = effect.EffectTime;
        }
        return effectTime;
    }
}
