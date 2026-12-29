using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;
using Blasphemous.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Framework.Inventory;
using Framework.Managers;
using Gameplay.GameControllers.Penitent.Attack;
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
internal sealed class UnityItemPatchHost : IItemPatchHost, ISwordHeartRuntimeHost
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
    public bool IsTrackedEffect(object component)
    {
        return component is ObjectEffect effect && TrackedEffectHostRegistry<ObjectEffect>.IsTracked(effect);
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

        Traverse.Create((MonoBehaviour)component).Method("OnUnEquipInventoryObject").GetValue(null);
    }

    /// <inheritdoc/>
    public ObjectEffectValues ReadEffectValues(object component)
    {
        if (RefuseTracked(component, "read a snapshot of"))
            return null;

        ObjectEffectValues values = EffectTypeRegistry.CreateReadValuesInstance(
            component.GetType(), out string diagnostic);
        if (values != null)
        {
            values.GetValueFrom(component);
            return values;
        }

        ReportDiagnostic(diagnostic);
        return null;
    }

    /// <inheritdoc/>
    public void ApplyEffectValues(object component, ObjectEffectValues values)
    {
        if (RefuseTracked(component, "apply JSON values to"))
            return;

        values.SetValueTo(component);
    }

    /// <inheritdoc/>
    public bool IsPowerSlashEffectApplied(string itemId)
    {
        object target = ResolveTarget(itemId);
        if (!(target is BaseInventoryObject inventory) || inventory == null)
            return false;

        foreach (PowerSlashesSwordHeartEffect effect in inventory.gameObject
                     .GetComponents<PowerSlashesSwordHeartEffect>())
        {
            if (effect == null
                || EffectDestructionTracker.IsPendingDestruction(effect)
                || TrackedEffectHostRegistry<ObjectEffect>.IsPendingDestruction(effect))
                continue;

            if (effect.IsApplied)
                return true;
        }

        return false;
    }

    /// <inheritdoc/>
    public PowerSlashLiveState CapturePowerSlashState()
    {
        PenitentAttack attack = GetPenitentAttack();
        if (attack == null)
            return null;

        Animator animator = GetSwordAnimator(attack);
        return new PowerSlashLiveState(
            attack.CurrentLevel,
            attack.AttackColor.ToPowerSlashColor(),
            animator != null,
            animator != null ? animator.GetInteger("TYPE") : 0,
            animator != null ? animator.GetInteger("LEVEL") : 0,
            animator != null ? animator.GetInteger("COLOR") : 0);
    }

    /// <inheritdoc/>
    public void ApplyPowerSlash(PowerSlashSelection selection)
    {
        if (selection == null)
            return;

        PenitentAttack attack = GetPenitentAttack();
        if (attack == null)
            return;

        // The next native sword-slash evaluation consumes these two values. Animator parameters
        // are written by that native evaluation, not by this adapter.
        WritePowerSlashState(attack, selection.AttackLevel, selection.AttackColor);
    }

    /// <inheritdoc/>
    public void RestorePowerSlash(PowerSlashLiveState state)
    {
        if (state == null)
            return;

        PenitentAttack attack = GetPenitentAttack();
        if (attack == null)
            return;

        WritePowerSlashState(attack, state.AttackLevel, state.AttackColor);

        if (!state.HasAnimator)
            return;

        Animator animator = GetSwordAnimator(attack);
        if (animator == null)
            return;

        animator.SetInteger("TYPE", state.AnimatorType);
        animator.SetInteger("LEVEL", state.AnimatorLevel);
        animator.SetInteger("COLOR", state.AnimatorColor);
    }

    private static PenitentAttack GetPenitentAttack()
    {
        if (Core.Logic == null || Core.Logic.Penitent == null)
            return null;

        return Core.Logic.Penitent.PenitentAttack;
    }

    private static void WritePowerSlashState(
        PenitentAttack attack,
        int attackLevel,
        PowerSlashColor color)
    {
        attack.CurrentLevel = attackLevel;
        attack.AttackColor = color.ToNativeAttackColor();
    }

    private static Animator GetSwordAnimator(PenitentAttack attack)
    {
        PenitentSword sword = attack.CurrentPenitentWeapon as PenitentSword;
        if (sword == null || sword.SlashAnimator == null)
            return null;

        return sword.SlashAnimator.SwordAnimator;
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
