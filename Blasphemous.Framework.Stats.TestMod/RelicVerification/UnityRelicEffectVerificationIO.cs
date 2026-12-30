using System;
using System.Collections.Generic;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Framework.Inventory;
using Framework.Managers;
using Tools.Items;

namespace Blasphemous.Framework.Stats.TestMod.RelicVerification;

/// <summary>
/// Live-game adapter for the #130 Relic ObjectEffect matrix probes. It uses the same public,
/// Relic-only InventoryItemData.effectOverrides DTO as the #128 probe, but supplies a recipe per
/// runtime-effective field. Observation reads a fresh DTO snapshot, live ItemFlag.IsApplied,
/// the two engine flags and PrayerDurationAddition.Final. It never equips/grants the Relic.
/// </summary>
internal sealed class UnityRelicEffectVerificationIO : IRelicEffectVerificationIO
{
    private InventoryItemData? _patch;

    public RelicEffectObservation Observe()
    {
        RelicEffectObservation observation = new RelicEffectObservation();
        try
        {
            InventoryManager inventory = Core.InventoryManager;
            if (inventory == null)
            {
                observation.Error = "Core.InventoryManager-is-null";
                return observation;
            }
            observation.InventoryReady = true;
            observation.Owned = inventory.IsRelicOwned(RelicEffectVerificationCatalog.RelicId);
            observation.Equipped = inventory.IsRelicEquipped(RelicEffectVerificationCatalog.RelicId);
            BaseInventoryObject? relic = inventory.GetRelic(RelicEffectVerificationCatalog.RelicId);
            if (relic != null)
            {
                InventoryItemData snapshot = new InventoryItemData(RelicEffectVerificationCatalog.RelicId);
                snapshot.GetValueFrom(relic);
                ItemFlagValues? itemFlag = null;
                foreach (IItemEffectValues effect in snapshot.vanillaEffects)
                {
                    ItemFlagValues? flag = effect as ItemFlagValues;
                    if (flag == null) continue;
                    observation.ItemFlagCount++;
                    if (itemFlag == null) itemFlag = flag;
                }
                if (itemFlag != null)
                {
                    observation.State = ToState(itemFlag);
                    observation.StateRead = true;
                }
                foreach (ObjectEffect effect in relic.GetComponentsInChildren<ObjectEffect>(true))
                {
                    ItemFlag? liveFlag = effect as ItemFlag;
                    if (liveFlag != null)
                    {
                        observation.IsApplied = liveFlag.IsApplied;
                        break;
                    }
                }
            }
            observation.PrayerDurationAdditionFinal = Core.Logic.Penitent.Stats.PrayerDurationAddition.Final;
            EventManager events = Core.Events;
            if (events == null)
            {
                observation.Error = "Core.Events-is-null";
                return observation;
            }
            observation.RevealFlag = events.GetFlag(RelicEffectVerificationCatalog.BaselineFlagName);
            observation.TestFlag = events.GetFlag(RelicEffectVerificationCatalog.TestFlagName);
            observation.FlagsRead = true;
            return observation;
        }
        catch (Exception ex)
        {
            observation.Error = ex.GetType().Name + ":" + (ex.Message ?? string.Empty);
            return observation;
        }
    }

    public RelicEffectOperationResult Apply(RelicEffectOverrideSpec spec)
    {
        // A previous Apply may have thrown after the public DTO retained ownership. Retry is
        // explicit: first ask the public API to restore that pending DTO, then re-apply.
        if (_patch != null)
        {
            try
            {
                _patch.RevertValueToAllTargets();
                _patch = null;
            }
            catch (Exception cleanup)
            {
                return RelicEffectOperationResult.Failed("PatchDtoAlreadyActive; cleanup-revert-failed:"
                    + cleanup.GetType().Name + ":" + (cleanup.Message ?? string.Empty));
            }
        }
        try
        {
            InventoryItemData patch = new InventoryItemData(RelicEffectVerificationCatalog.RelicId);
            patch.effectOverrides = new List<ObjectEffectOverrideValues>
            {
                new ObjectEffectOverrideValues
                {
                    match = new ItemFlagValues { flagName = spec.MatchFlagName },
                    values = ToDto(spec.Values)
                }
            };
            _patch = patch;
            try
            {
                patch.SetValueToAllTargets();
                return RelicEffectOperationResult.Ok();
            }
            catch (Exception ex)
            {
                string error = ex.GetType().Name + ":" + (ex.Message ?? string.Empty);
                try
                {
                    patch.RevertValueToAllTargets();
                    _patch = null;
                    return RelicEffectOperationResult.Failed(error + "; cleanup-revert-returned");
                }
                catch (Exception cleanup)
                {
                    _patch = patch;
                    return RelicEffectOperationResult.Failed(error + "; cleanup-revert-failed:"
                        + cleanup.GetType().Name + ":" + (cleanup.Message ?? string.Empty)
                        + "; next Apply retries cleanup through the public RevertValueToAllTargets entry point");
                }
            }
        }
        catch (Exception ex)
        {
            return RelicEffectOperationResult.Failed(ex.GetType().Name + ":" + (ex.Message ?? string.Empty));
        }
    }

    public RelicEffectOperationResult Revert()
    {
        if (_patch == null) return RelicEffectOperationResult.Failed("NoPatchDto");
        try
        {
            InventoryItemData patch = _patch;
            patch.RevertValueToAllTargets();
            _patch = null;
            return RelicEffectOperationResult.Ok();
        }
        catch (Exception ex)
        {
            return RelicEffectOperationResult.Failed(ex.GetType().Name + ":" + (ex.Message ?? string.Empty));
        }
    }

    private static ItemFlagValues ToDto(RelicEffectOverrideValues values)
    {
        ItemFlagValues dto = new ItemFlagValues();
        dto.flagName = values.FlagName;
        dto.effectType = values.EffectType.HasValue ? (ObjectEffect.EffectType?)values.EffectType.Value : null;
        dto.abilityName = values.AbilityName;
        dto.limitTime = values.LimitTime;
        dto.effectTime = values.EffectTime;
        dto.usePrayerDurationAddition = values.UsePrayerDurationAddition;
        dto.triggerOnlyOnce = values.TriggerOnlyOnce;
        dto.onlyWhenUsingPrayer = values.OnlyWhenUsingPrayer;
        dto.percentToExecute = values.PercentToExecute;
        dto.pingTime = values.PingTime;
        dto.timeToWait = values.TimeToWait;
        dto.useWhenCastingPrayer = values.UseWhenCastingPrayer;
        dto.activationFxSound = values.ActivationFxSound;
        if (values.Conditions != null) dto.conditions = ToDto(values.Conditions);
        if (values.StoppingConditions != null) dto.stoppingConditions = ToDto(values.StoppingConditions);
        return dto;
    }

    private static List<ObjectEffect.Condition> ToDto(List<RelicEffectCondition> conditions)
    {
        List<ObjectEffect.Condition> result = new List<ObjectEffect.Condition>();
        foreach (RelicEffectCondition condition in conditions)
        {
            result.Add(new ObjectEffect.Condition
            {
                type = (ObjectEffect.ConditionType)condition.Type,
                value = condition.Value
            });
        }
        return result;
    }

    private static RelicEffectState ToState(ItemFlagValues flag)
    {
        if (!flag.effectType.HasValue) throw new InvalidOperationException("ItemFlagValues.effectType-is-null");
        if (!flag.limitTime.HasValue) throw new InvalidOperationException("ItemFlagValues.limitTime-is-null");
        if (!flag.effectTime.HasValue) throw new InvalidOperationException("ItemFlagValues.effectTime-is-null");
        if (!flag.usePrayerDurationAddition.HasValue) throw new InvalidOperationException("ItemFlagValues.usePrayerDurationAddition-is-null");
        if (!flag.triggerOnlyOnce.HasValue) throw new InvalidOperationException("ItemFlagValues.triggerOnlyOnce-is-null");
        if (!flag.onlyWhenUsingPrayer.HasValue) throw new InvalidOperationException("ItemFlagValues.onlyWhenUsingPrayer-is-null");
        if (!flag.percentToExecute.HasValue) throw new InvalidOperationException("ItemFlagValues.percentToExecute-is-null");
        if (!flag.pingTime.HasValue) throw new InvalidOperationException("ItemFlagValues.pingTime-is-null");
        if (!flag.timeToWait.HasValue) throw new InvalidOperationException("ItemFlagValues.timeToWait-is-null");
        if (!flag.useWhenCastingPrayer.HasValue) throw new InvalidOperationException("ItemFlagValues.useWhenCastingPrayer-is-null");
        return new RelicEffectState
        {
            FlagName = flag.flagName ?? string.Empty,
            EffectType = (int)flag.effectType.Value,
            AbilityName = flag.abilityName ?? string.Empty,
            LimitTime = flag.limitTime.Value,
            EffectTime = flag.effectTime.Value,
            UsePrayerDurationAddition = flag.usePrayerDurationAddition.Value,
            TriggerOnlyOnce = flag.triggerOnlyOnce.Value,
            OnlyWhenUsingPrayer = flag.onlyWhenUsingPrayer.Value,
            PercentToExecute = flag.percentToExecute.Value,
            PingTime = flag.pingTime.Value,
            TimeToWait = flag.timeToWait.Value,
            UseWhenCastingPrayer = flag.useWhenCastingPrayer.Value,
            ActivationFxSound = flag.activationFxSound ?? string.Empty,
            Conditions = FromDto(flag.conditions),
            StoppingConditions = FromDto(flag.stoppingConditions)
        };
    }

    private static List<RelicEffectCondition> FromDto(List<ObjectEffect.Condition>? conditions)
    {
        List<RelicEffectCondition> result = new List<RelicEffectCondition>();
        if (conditions == null) return result;
        foreach (ObjectEffect.Condition condition in conditions)
        {
            if (condition == null) continue;
            result.Add(new RelicEffectCondition { Type = (int)condition.type, Value = condition.value });
        }
        return result;
    }
}
