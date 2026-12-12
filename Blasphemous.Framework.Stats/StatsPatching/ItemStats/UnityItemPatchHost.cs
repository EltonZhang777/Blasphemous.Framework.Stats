using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Framework.Inventory;
using Framework.Managers;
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
    public IEnumerable<object> GetComponents(object target)
    {
        return ((BaseInventoryObject)target).gameObject.GetComponents<MonoBehaviour>().Cast<object>();
    }

    /// <inheritdoc/>
    public object AddComponent(object target, Type scriptType)
    {
        return ((BaseInventoryObject)target).gameObject.AddComponent(scriptType);
    }

    /// <inheritdoc/>
    public void DestroyComponent(object component)
    {
        MonoBehaviour behaviour = (MonoBehaviour)component;
        if (behaviour == null)
            return;

        EffectDestructionTracker.MarkForDestruction(behaviour);
        MonoBehaviour.Destroy(behaviour);
    }

    /// <inheritdoc/>
    public void DisableComponent(object component)
    {
        Traverse.Create((MonoBehaviour)component).Method("OnUnEquipInventoryObject").GetValue(null);
    }

    /// <inheritdoc/>
    public ObjectEffectValues ReadEffectValues(object component)
    {
        object instance = EffectTypeRegistry.CreateJsonValuesInstance(component.GetType(), out string diagnostic);
        if (instance is ObjectEffectValues values)
        {
            values.GetValueFrom(component);
            return values;
        }

        if (!string.IsNullOrEmpty(diagnostic))
            ModLog.Error(diagnostic);
        return null;
    }

    /// <inheritdoc/>
    public void ApplyEffectValues(object component, ObjectEffectValues values)
    {
        values.SetValueTo(component);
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
            if (effect == null || EffectDestructionTracker.IsPendingDestruction(effect))
                continue;

            if (effect.effectType == ObjectEffect.EffectType.OnUse && effect.LimitTime && effect.EffectTime > effectTime)
                effectTime = effect.EffectTime;
        }
        return effectTime;
    }
}
