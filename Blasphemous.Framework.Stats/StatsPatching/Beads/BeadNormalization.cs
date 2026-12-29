using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Blasphemous.Framework.Stats.StatsPatching.Beads;

/// <summary>
/// One declaration offered by the session. The raw DTO is only read by the normalizer; runtime state
/// never stores a reference to it.
/// </summary>
internal sealed class BeadDeclarationInput
{
    internal string DeclarationId;
    internal string SourcePatchName;
    internal string DeclaredItemId;
    internal bool Active;
    internal InventoryItemData Data;
}

internal sealed class BeadNormalizationIssue
{
    internal string Code;
    internal string Message;
}

internal sealed class NormalizedBeadStatRule
{
    internal bool EffectTypeSpecified;
    internal int EffectType;
    internal string EffectTypeName;

    internal bool UseHitAsBaseValueSpecified;
    internal bool UseHitAsBaseValue;

    internal bool EffectModeSpecified;
    internal int EffectMode;
    internal string EffectModeName;

    internal bool StatTypeSpecified;
    internal int StatType;
    internal string StatTypeName;
    internal int EffectiveStatType;
    internal string EffectiveStatTypeName;

    internal bool ValueTypeSpecified;
    internal int ValueType;
    internal string ValueTypeName;

    internal bool StatValueTypeSpecified;
    internal int StatValueType;
    internal string StatValueTypeName;
    internal int EffectiveStatValueType;

    internal bool ValueSpecified;
    internal float Value;
    internal bool MultiplierSpecified;
    internal float Multiplier;

    internal BeadStatRuleObservation ToObservation()
    {
        return new BeadStatRuleObservation(
            EffectTypeSpecified, EffectTypeName,
            UseHitAsBaseValueSpecified, UseHitAsBaseValue,
            EffectModeSpecified, EffectModeName, EffectModeSpecified ? EffectMode : BeadNativeDefaults.BonusMode,
            StatTypeSpecified, StatTypeName, EffectiveStatType,
            ValueTypeSpecified, ValueTypeName,
            StatValueTypeSpecified, StatValueTypeName,
            ValueSpecified, ValueSpecified ? Value : 0f,
            MultiplierSpecified, MultiplierSpecified ? Multiplier : 1f);
    }

    internal string Signature()
    {
        // Presence is intentionally not part of the physical signature: omission and an explicit native
        // default are distinct declarations but produce the same native component fields.
        return string.Join("|", new[]
        {
            "mode=" + (EffectModeSpecified ? EffectMode : BeadNativeDefaults.BonusMode).ToString(CultureInfo.InvariantCulture),
            "stat=" + EffectiveStatType.ToString(CultureInfo.InvariantCulture),
            "source=" + (ValueTypeSpecified ? ValueType : 0).ToString(CultureInfo.InvariantCulture),
            "statValueType=" + EffectiveStatValueType.ToString(CultureInfo.InvariantCulture),
            "hit=" + (UseHitAsBaseValueSpecified && UseHitAsBaseValue),
            "value=" + (ValueSpecified ? Value : 0f).ToString("R", CultureInfo.InvariantCulture),
            "multiplier=" + (MultiplierSpecified ? Multiplier : 1f).ToString("R", CultureInfo.InvariantCulture),
        });
    }
}

internal sealed class NormalizedBeadDeclaration
{
    internal string DeclarationId;
    internal string SourcePatchName;
    internal string DeclaredItemId;
    internal bool Active;
    internal List<NormalizedBeadStatRule> Rules = new List<NormalizedBeadStatRule>();
    internal List<BeadNormalizationIssue> Issues = new List<BeadNormalizationIssue>();

    internal bool IsValid => Issues.Count == 0;
}

internal static class BeadNativeDefaults
{
    // Checked against the decompiled native enum declarations in this revision.
    internal const int OnEquipEffectType = 0;
    internal const int BonusMode = 0;
    internal const int AttackSpeedStat = 0;
    internal const int LiteralValueSource = 0;
}

/// <summary>
/// Pure authoring-to-model normalization. It uses only serialized values, never a live game object,
/// and is the only place that knows the JSON <see cref="ObjectEffect_StatValues"/> surface.
/// </summary>
internal static class BeadAuthoringNormalizer
{
    internal static NormalizedBeadDeclaration Normalize(BeadDeclarationInput input)
    {
        NormalizedBeadDeclaration normalized = new NormalizedBeadDeclaration
        {
            DeclarationId = input.DeclarationId,
            SourcePatchName = input.SourcePatchName,
            DeclaredItemId = input.DeclaredItemId,
            Active = input.Active,
        };

        InventoryItemData data = input.Data;
        if (data == null)
        {
            Add(normalized, BeadIssueCodes.InvalidDeclaration, "The declaration has no inventory entry data.");
            return normalized;
        }

        if (string.IsNullOrEmpty(input.DeclaredItemId) || input.DeclaredItemId.Trim().Length == 0)
            Add(normalized, BeadIssueCodes.InvalidDeclaration, "The declaration itemId is empty.");

        // These members write through the legacy item applier or carry prayer-only behavior. They are
        // deliberately refused rather than silently ignored on a bead entry.
        if (data.inheritenceSettings != null)
            Add(normalized, BeadIssueCodes.UnsupportedField, "inheritenceSettings is not implemented on the bead rewrite path.");
        if (data.fervourCost.HasValue)
            Add(normalized, BeadIssueCodes.UnsupportedField, "fervourCost is prayer-only and cannot be applied to a bead.");
        if (data.prayerDuration.HasValue)
            Add(normalized, BeadIssueCodes.UnsupportedField, "prayerDuration is prayer-only and cannot be applied to a bead.");
        if (data.effectDeletions != null && data.effectDeletions.Count > 0)
            Add(normalized, BeadIssueCodes.UnsupportedField, "effectDeletions is not implemented on the bead rewrite path.");

        if (data.effectAdditions == null)
        {
            Add(normalized, BeadIssueCodes.InvalidDeclaration, "The bead declaration has no effectAdditions; no supported rule was supplied.");
            return normalized;
        }
        if (data.effectAdditions.Count == 0)
            Add(normalized, BeadIssueCodes.InvalidDeclaration, "The bead declaration has an empty effectAdditions list; no supported rule was supplied.");

        for (int index = 0; index < data.effectAdditions.Count; index++)
        {
            ObjectEffectValues addition = data.effectAdditions[index];
            NormalizeAddition(normalized, addition, index);
        }

        // A rejected declaration is an all-or-nothing authoring unit. Never expose a successfully
        // shaped rule beside an error: callers must not mistake it for an accepted rule or apply the
        // valid prefix of a rejected declaration.
        if (!normalized.IsValid)
            normalized.Rules.Clear();

        return normalized;
    }

    private static void NormalizeAddition(NormalizedBeadDeclaration normalized, ObjectEffectValues addition, int index)
    {
        string prefix = "effectAdditions[" + index.ToString(CultureInfo.InvariantCulture) + "]: ";
        if (addition == null)
        {
            Add(normalized, BeadIssueCodes.UnsupportedRule, prefix + "null is not an unconditional OnEquip stat declaration.");
            return;
        }

        if (addition.GetType() != typeof(ObjectEffect_StatValues))
        {
            Add(normalized, BeadIssueCodes.UnsupportedRule,
                prefix + "`" + addition.GetType().FullName + "` is not an unconditional OnEquip stat declaration.");
            return;
        }

        ObjectEffect_StatValues values = (ObjectEffect_StatValues)addition;
        if (!ValidateNeutralBase(normalized, values, prefix))
            return;

        NormalizedBeadStatRule rule = new NormalizedBeadStatRule();
        bool valid = true;

        if (values.effectType.HasValue)
        {
            if (!BeadEnum.TryParseName(values.effectType.Value, out int effectType, out string effectTypeName))
            {
                Add(normalized, BeadIssueCodes.InvalidEnum, prefix + "effectType is not a defined native member.");
                valid = false;
            }
            else if (effectType != BeadNativeDefaults.OnEquipEffectType)
            {
                Add(normalized, BeadIssueCodes.UnsupportedEffectType, prefix + "only effectType OnEquip is implemented.");
                valid = false;
            }
            else
            {
                rule.EffectTypeSpecified = true;
                rule.EffectType = effectType;
                rule.EffectTypeName = effectTypeName;
            }
        }

        if (values.useHitAsBaseValue.HasValue)
        {
            rule.UseHitAsBaseValueSpecified = true;
            rule.UseHitAsBaseValue = values.useHitAsBaseValue.Value;
            if (rule.UseHitAsBaseValue)
            {
                Add(normalized, BeadIssueCodes.UnsupportedBehavior, prefix + "useHitAsBaseValue=true is a hit-dependent effect and is not implemented.");
                valid = false;
            }
        }

        if (values.effectMode.HasValue)
        {
            if (!BeadEnum.TryParseName(values.effectMode.Value, out int mode, out string modeName))
            {
                Add(normalized, BeadIssueCodes.InvalidEnum, prefix + "effectMode is not a defined native member.");
                valid = false;
            }
            else if (mode != BeadNativeDefaults.BonusMode)
            {
                Add(normalized, BeadIssueCodes.UnsupportedBehavior,
                    prefix + "effectMode " + modeName + " is not implemented by this unconditional Bonus stat vertical slice.");
                valid = false;
            }
            else
            {
                rule.EffectModeSpecified = true;
                rule.EffectMode = mode;
                rule.EffectModeName = modeName;
            }
        }

        if (values.statType.HasValue)
        {
            if (!BeadEnum.TryParseName(values.statType.Value, out int stat, out string statName))
            {
                Add(normalized, BeadIssueCodes.InvalidEnum, prefix + "statType is not a defined native member.");
                valid = false;
            }
            else
            {
                rule.StatTypeSpecified = true;
                rule.StatType = stat;
                rule.StatTypeName = statName;
                rule.EffectiveStatType = stat;
                rule.EffectiveStatTypeName = statName;
            }
        }
        else
        {
            rule.EffectiveStatType = BeadNativeDefaults.AttackSpeedStat;
            rule.EffectiveStatTypeName = "AttackSpeed";
        }

        if (values.valueType.HasValue)
        {
            if (!BeadEnum.TryParseName(values.valueType.Value, out int valueType, out string valueTypeName))
            {
                Add(normalized, BeadIssueCodes.InvalidEnum, prefix + "valueType is not a defined native member.");
                valid = false;
            }
            else if (valueType != BeadNativeDefaults.LiteralValueSource)
            {
                Add(normalized, BeadIssueCodes.UnsupportedValueSource, prefix + "only literal Value source is implemented; current/max-stat scaling is unsupported.");
                valid = false;
            }
            else
            {
                rule.ValueTypeSpecified = true;
                rule.ValueType = valueType;
                rule.ValueTypeName = valueTypeName;
            }
        }

        if (values.statValueType.HasValue)
        {
            if (!BeadEnum.TryParseName(values.statValueType.Value, out int statValueType, out string statValueTypeName))
            {
                Add(normalized, BeadIssueCodes.InvalidEnum, prefix + "statValueType is not a defined native member.");
                valid = false;
            }
            else
            {
                rule.StatValueTypeSpecified = true;
                rule.StatValueType = statValueType;
                rule.StatValueTypeName = statValueTypeName;
                rule.EffectiveStatValueType = statValueType;
            }
        }

        if (values.value.HasValue)
        {
            if (!IsFinite(values.value.Value))
            {
                Add(normalized, BeadIssueCodes.NonFiniteNumber, prefix + "value must be a finite single-precision number.");
                valid = false;
            }
            else
            {
                rule.ValueSpecified = true;
                rule.Value = values.value.Value;
            }
        }

        if (values.multiplier.HasValue)
        {
            if (!IsFinite(values.multiplier.Value))
            {
                Add(normalized, BeadIssueCodes.NonFiniteNumber, prefix + "multiplier must be a finite single-precision number.");
                valid = false;
            }
            else
            {
                rule.MultiplierSpecified = true;
                rule.Multiplier = values.multiplier.Value;
            }
        }

        if (valid)
            normalized.Rules.Add(rule);
    }

    private static bool ValidateNeutralBase(
        NormalizedBeadDeclaration normalized, ObjectEffect_StatValues values, string prefix)
    {
        bool valid = true;
        if (!string.IsNullOrEmpty(values.abilityName))
        {
            Add(normalized, BeadIssueCodes.UnsupportedBehavior, prefix + "abilityName is not implemented for OnEquip stats.");
            valid = false;
        }

        if (values.limitTime.HasValue && values.limitTime.Value)
        {
            Add(normalized, BeadIssueCodes.UnsupportedBehavior, prefix + "timed effects are not implemented.");
            valid = false;
        }

        if (values.effectTime.HasValue)
        {
            if (!IsFinite(values.effectTime.Value))
                Add(normalized, BeadIssueCodes.NonFiniteNumber, prefix + "effectTime must be finite.");
            else if (values.effectTime.Value != 0f)
                Add(normalized, BeadIssueCodes.UnsupportedBehavior, prefix + "non-zero effectTime is not implemented.");
            if (!IsFinite(values.effectTime.Value) || values.effectTime.Value != 0f)
                valid = false;
        }

        if (values.usePrayerDurationAddition.HasValue && values.usePrayerDurationAddition.Value)
        {
            Add(normalized, BeadIssueCodes.UnsupportedBehavior, prefix + "prayer duration behavior is not implemented for beads.");
            valid = false;
        }

        if (values.triggerOnlyOnce.HasValue && !values.triggerOnlyOnce.Value)
        {
            Add(normalized, BeadIssueCodes.UnsupportedBehavior, prefix + "multi-trigger behavior is not implemented for OnEquip stats.");
            valid = false;
        }

        if (values.onlyWhenUsingPrayer.HasValue && values.onlyWhenUsingPrayer.Value)
        {
            Add(normalized, BeadIssueCodes.UnsupportedBehavior, prefix + "onlyWhenUsingPrayer is not implemented for OnEquip stats.");
            valid = false;
        }

        if (values.percentToExecute.HasValue && values.percentToExecute.Value != 100)
        {
            Add(normalized, BeadIssueCodes.UnsupportedBehavior, prefix + "probability gating is not implemented in this revision.");
            valid = false;
        }

        valid &= ValidateNeutralSingle(normalized, values.pingTime, 0.4f, "pingTime", prefix);
        valid &= ValidateNeutralSingle(normalized, values.timeToWait, 3f, "timeToWait", prefix);

        if (values.useWhenCastingPrayer.HasValue && !values.useWhenCastingPrayer.Value)
        {
            Add(normalized, BeadIssueCodes.UnsupportedBehavior, prefix + "useWhenCastingPrayer=false is not implemented.");
            valid = false;
        }

        if (values.conditions != null && values.conditions.Count > 0)
        {
            Add(normalized, BeadIssueCodes.UnsupportedConditions, prefix + "conditions are not implemented in this revision.");
            valid = false;
        }

        if (values.stoppingConditions != null && values.stoppingConditions.Count > 0)
        {
            Add(normalized, BeadIssueCodes.UnsupportedConditions, prefix + "stoppingConditions are not implemented in this revision.");
            valid = false;
        }

        if (!string.IsNullOrEmpty(values.activationFxSound))
        {
            Add(normalized, BeadIssueCodes.UnsupportedBehavior, prefix + "activation effects are not implemented in this revision.");
            valid = false;
        }

        return valid;
    }

    private static bool ValidateNeutralSingle(
        NormalizedBeadDeclaration normalized, float? actual, float nativeDefault, string field, string prefix)
    {
        if (!actual.HasValue)
            return true;
        if (!IsFinite(actual.Value))
        {
            Add(normalized, BeadIssueCodes.NonFiniteNumber, prefix + field + " must be finite.");
            return false;
        }
        if (actual.Value != nativeDefault)
        {
            Add(normalized, BeadIssueCodes.UnsupportedBehavior,
                prefix + field + " is non-default timing and is not implemented for unconditional OnEquip stats.");
            return false;
        }
        return true;
    }

    internal static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    private static void Add(NormalizedBeadDeclaration declaration, string code, string message)
    {
        declaration.Issues.Add(new BeadNormalizationIssue { Code = code, Message = message });
    }

    /// <summary>Checked enum normalization: reject undefined members and overflow.</summary>
    internal static bool TryCheckedInt32(long value, out int result)
    {
        try
        {
            result = checked((int)value);
            return true;
        }
        catch (OverflowException)
        {
            result = 0;
            return false;
        }
    }

    /// <summary>Checked real-to-integer normalization used by typed numeric seams.</summary>
    internal static bool TryCheckedInt32(double value, out int result)
    {
        result = 0;
        if (double.IsNaN(value) || double.IsInfinity(value))
            return false;
        if (value != Math.Truncate(value))
            return false;
        try
        {
            result = checked((int)value);
            return true;
        }
        catch (OverflowException)
        {
            return false;
        }
    }
}

internal static class BeadEnum
{
    internal static bool TryParseName<TEnum>(TEnum value, out int integerValue, out string name)
        where TEnum : struct
    {
        integerValue = 0;
        name = null;
        Type enumType = value.GetType();
        if (enumType == null || !enumType.IsEnum || !System.Enum.IsDefined(enumType, value))
            return false;
        long raw = Convert.ToInt64(value, CultureInfo.InvariantCulture);
        if (!BeadAuthoringNormalizer.TryCheckedInt32(raw, out integerValue))
            return false;
        name = System.Enum.GetName(enumType, value);
        return name != null;
    }
}
