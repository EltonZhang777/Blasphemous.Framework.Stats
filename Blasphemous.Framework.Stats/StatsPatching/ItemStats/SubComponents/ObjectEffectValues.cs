using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;

/// <summary>
/// Values of a vanilla <see cref="ObjectEffect"/>. This is also the JSON <c>$type</c> target
/// for effects that have no more specific values class.
/// </summary>
public class ObjectEffectValues : ValuesAdapter<ObjectEffect>, IItemEffectValues
{
    void IItemEffectValues.ReadEffectFrom(object component) => GetValueFrom((ObjectEffect)component);

    void IItemEffectValues.WriteEffectTo(object component) => SetValueTo((ObjectEffect)component);

    public ObjectEffect.EffectType? effectType;
    public string abilityName;
    public bool? limitTime;
    public float? effectTime;
    public bool? usePrayerDurationAddition;
    public bool? triggerOnlyOnce;
    public bool? onlyWhenUsingPrayer;
    public int? percentToExecute;
    public float? pingTime;
    public float? timeToWait;
    public bool? useWhenCastingPrayer;
    public List<ObjectEffect.Condition> conditions;
    public List<ObjectEffect.Condition> stoppingConditions;
    public string activationFxSound;

    // Internal request flags used only for partial writes: lets revert restore a captured null
    // reference field without turning every null DTO field into a write. Never serialized and never
    // populated by the read/export path.
    private readonly HashSet<string> _nullRestoreFields = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>
    /// Marks a reference field as an explicit restore-to-null write instead of a "leave untouched"
    /// null. Used by the Relic override lifecycle with a captured original null value.
    /// </summary>
    internal void MarkNullRestore(string fieldName)
    {
        if (!string.IsNullOrEmpty(fieldName))
            _nullRestoreFields.Add(fieldName);
    }

    /// <summary>
    /// Whether the field is marked as an explicit restore-to-null write.
    /// </summary>
    internal bool IsNullRestoreRequested(string fieldName)
    {
        return !string.IsNullOrEmpty(fieldName) && _nullRestoreFields.Contains(fieldName);
    }

    /// <inheritdoc/>
    protected override void Read(ObjectEffect obj)
    {
        effectType = TraverseUtils.GetValue<ObjectEffect.EffectType>(obj, "effectType", TraverseUtils.TraverseAccessType.Field);
        abilityName = TraverseUtils.GetValue<string>(obj, "abilityName", TraverseUtils.TraverseAccessType.Field);
        limitTime = TraverseUtils.GetValue<bool>(obj, "LimitTime", TraverseUtils.TraverseAccessType.Field);
        effectTime = TraverseUtils.GetValue<float>(obj, "EffectTime", TraverseUtils.TraverseAccessType.Field);
        usePrayerDurationAddition = TraverseUtils.GetValue<bool>(obj, "UsePrayerDurationAddition", TraverseUtils.TraverseAccessType.Field);
        triggerOnlyOnce = TraverseUtils.GetValue<bool>(obj, "TriggerOnlyOnce", TraverseUtils.TraverseAccessType.Field);
        onlyWhenUsingPrayer = TraverseUtils.GetValue<bool>(obj, "OnlyWhenUsingPrayer", TraverseUtils.TraverseAccessType.Field);
        percentToExecute = TraverseUtils.GetValue<int>(obj, "percentToExecute", TraverseUtils.TraverseAccessType.Field);
        pingTime = TraverseUtils.GetValue<float>(obj, "PingTime", TraverseUtils.TraverseAccessType.Field);
        timeToWait = TraverseUtils.GetValue<float>(obj, "TimeToWait", TraverseUtils.TraverseAccessType.Field);
        useWhenCastingPrayer = TraverseUtils.GetValue<bool>(obj, "UseWhenCastingPrayer", TraverseUtils.TraverseAccessType.Field);
        conditions = TraverseUtils.GetValue<List<ObjectEffect.Condition>>(obj, "Conditions", TraverseUtils.TraverseAccessType.Field);
        stoppingConditions = TraverseUtils.GetValue<List<ObjectEffect.Condition>>(obj, "StoppingConditions", TraverseUtils.TraverseAccessType.Field);
        activationFxSound = TraverseUtils.GetValue<string>(obj, "ActivationFxSound", TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    protected override void Write(ObjectEffect obj)
    {
        TraverseUtils.SetValueIfNotNull(ref obj, "effectType", effectType, TraverseUtils.TraverseAccessType.Field);
        if (IsNullRestoreRequested(nameof(abilityName)))
            TraverseUtils.SetValue(ref obj, "abilityName", (string)null, TraverseUtils.TraverseAccessType.Field);
        else
            TraverseUtils.SetValueIfNotNull(ref obj, "abilityName", abilityName, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "LimitTime", limitTime, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "EffectTime", effectTime, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "UsePrayerDurationAddition", usePrayerDurationAddition, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "TriggerOnlyOnce", triggerOnlyOnce, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "OnlyWhenUsingPrayer", onlyWhenUsingPrayer, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "percentToExecute", percentToExecute, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "PingTime", pingTime, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "TimeToWait", timeToWait, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "UseWhenCastingPrayer", useWhenCastingPrayer, TraverseUtils.TraverseAccessType.Field);
        if (IsNullRestoreRequested(nameof(conditions)))
            TraverseUtils.SetValue(ref obj, "Conditions", (List<ObjectEffect.Condition>)null, TraverseUtils.TraverseAccessType.Field);
        else
            TraverseUtils.SetValueIfNotNull(ref obj, "Conditions", conditions, TraverseUtils.TraverseAccessType.Field);
        if (IsNullRestoreRequested(nameof(stoppingConditions)))
            TraverseUtils.SetValue(ref obj, "StoppingConditions", (List<ObjectEffect.Condition>)null, TraverseUtils.TraverseAccessType.Field);
        else
            TraverseUtils.SetValueIfNotNull(ref obj, "StoppingConditions", stoppingConditions, TraverseUtils.TraverseAccessType.Field);
        if (IsNullRestoreRequested(nameof(activationFxSound)))
            TraverseUtils.SetValue(ref obj, "ActivationFxSound", (string)null, TraverseUtils.TraverseAccessType.Field);
        else
            TraverseUtils.SetValueIfNotNull(ref obj, "ActivationFxSound", activationFxSound, TraverseUtils.TraverseAccessType.Field);
    }

    /// <summary>
    /// Lets an addition that replaces a deleted vanilla effect inherit the values that the JSON
    /// model does not carry. Called before the addition's own JSON values are applied.
    /// </summary>
    internal virtual void InheritVanillaValues(ObjectEffectValues vanilla) { }
}
