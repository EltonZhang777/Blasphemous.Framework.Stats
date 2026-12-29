using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Framework.Inventory;
using System;
using System.Collections.Generic;
using System.Linq;
using Tools.Items;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats;

/// <summary>
/// How an ObjectEffect trigger reaches a Relic component in the vanilla engine.
/// </summary>
internal enum RelicEffectTriggerReach
{
    RuntimeEffective,
    ConditionalOnAbilityResolution,
    NotDispatchedToRelic,
    UnsupportedOnRelic,
}

/// <summary>
/// What a flag name can accomplish: no flag state at all, engine flag state with no known vanilla
/// gameplay reader, or a flag read by a vanilla gameplay system.
/// </summary>
internal enum RelicFlagCoverage
{
    NoEffect,
    EngineStateOnly,
    GameplayDriving,
}

internal sealed class RelicEffectTriggerRow
{
    internal ObjectEffect.EffectType EffectType { get; }
    internal RelicEffectTriggerReach Reach { get; }
    internal string Evidence { get; }
    internal string Notes { get; }

    internal RelicEffectTriggerRow(
        ObjectEffect.EffectType effectType,
        RelicEffectTriggerReach reach,
        string evidence,
        string notes)
    {
        EffectType = effectType;
        Reach = reach;
        Evidence = evidence;
        Notes = notes;
    }
}

internal sealed class RelicEffectFieldRow
{
    internal string FieldName { get; }
    internal string SourceType { get; }
    internal bool RuntimeEffectiveOnRelic { get; }
    internal string Applicability { get; }
    internal string InertWhen { get; }
    internal string VanillaEvidence { get; }

    internal RelicEffectFieldRow(
        string fieldName,
        string sourceType,
        bool runtimeEffectiveOnRelic,
        string applicability,
        string inertWhen,
        string vanillaEvidence)
    {
        FieldName = fieldName;
        SourceType = sourceType;
        RuntimeEffectiveOnRelic = runtimeEffectiveOnRelic;
        Applicability = applicability;
        InertWhen = inertWhen;
        VanillaEvidence = vanillaEvidence;
    }
}

internal sealed class RelicFlagConsumerRow
{
    internal string CarrierItemId { get; }
    internal string FlagName { get; }
    internal bool HasVanillaGameplayConsumer { get; }
    internal string Evidence { get; }

    internal RelicFlagConsumerRow(string carrierItemId, string flagName, bool hasVanillaGameplayConsumer, string evidence)
    {
        CarrierItemId = carrierItemId;
        FlagName = flagName;
        HasVanillaGameplayConsumer = hasVanillaGameplayConsumer;
        Evidence = evidence;
    }
}

/// <summary>
/// Shared consumption matrix for <see cref="ObjectEffect"/> fields on Relic components. It
/// distinguishes faithful read/write reach from runtime-effective combinations, lists the static
/// vanilla evidence for each claim, and reports inert combinations without inventing a consumer.
/// It is authored evidence from the decompiled Assembly-CSharp source (v4.0.67), not a live game probe.
/// </summary>
internal static class RelicObjectEffectConsumptionMatrix
{
    internal const string RevealFaithFlag = "REVEAL_FAITH_PLATFORMS";
    internal const string IncorruptHandBellFlag = "INCORRUPT_HAND_BELL";

    private static readonly List<RelicEffectTriggerRow> _triggers = new List<RelicEffectTriggerRow>
    {
        new RelicEffectTriggerRow(
            ObjectEffect.EffectType.OnEquip,
            RelicEffectTriggerReach.RuntimeEffective,
            "ObjectEffect.OnEquipInventoryObject (ObjectEffect.cs:178-194) calls ApplyEffect when effectType is OnEquip; EquipableInventoryObject.Equip broadcasts OnEquipInventoryObject to the Relic's components.",
            "Established immediately while the Relic is equipped. The item-patch lifecycle drives this hook after an in-place ItemFlag write, addition, or restoration."),
        new RelicEffectTriggerRow(
            ObjectEffect.EffectType.OnUse,
            RelicEffectTriggerReach.UnsupportedOnRelic,
            "ObjectEffect.Awake (ObjectEffect.cs:38-56) logs an error when OnUse is placed on a non-Prayer item; ObjectEffect.OnUseInventoryObject (ObjectEffect.cs:220-230) is reached by the Prayer use path, and Relic slots have no Use trigger.",
            "Unsupported on a Relic: kept as faithful writable data, but no runtime effect is claimed."),
        new RelicEffectTriggerRow(
            ObjectEffect.EffectType.OnHitEnemy,
            RelicEffectTriggerReach.RuntimeEffective,
            "InventoryManager.OnDamageInflicted (InventoryManager.cs:248-254) sends the hit event to Relic entries; ObjectEffect.OnHitEnemy (ObjectEffect.cs:233-244) applies for effectType OnHitEnemy and its prayer gate.",
            "Applies when a hit is dispatched to the equipped Relic. Hit-triggered multiples may roll percentToExecute and use OnlyWhenUsingPrayer."),
        new RelicEffectTriggerRow(
            ObjectEffect.EffectType.OnInitialization,
            RelicEffectTriggerReach.RuntimeEffective,
            "ObjectEffect.OnAddInventoryObject (ObjectEffect.cs:148-162) calls ApplyEffect for OnInitialization when the inventory object is added; BaseInventoryObject.Add broadcasts OnAddInventoryObject (BaseInventoryObject.cs).",
            "Inventory-ownership lifecycle, not the Relic equip slot. Removal calls RemoveEffect for an applied OnInitialization effect."),
        new RelicEffectTriggerRow(
            ObjectEffect.EffectType.OnUpdate,
            RelicEffectTriggerReach.RuntimeEffective,
            "ObjectEffect.IsTimeBasedEvent (ObjectEffect.cs:551-554) includes OnUpdate; OnEquipInventoryObject applies time-based effects and ObjectEffect.Update (ObjectEffect.cs:65-139) calls OnUpdate and re-applies after the countdown.",
            "Requires the Relic to be equipped and Unity Update frames to run. The plain-data test host does not simulate frames."),
        new RelicEffectTriggerRow(
            ObjectEffect.EffectType.OnHitReceived,
            RelicEffectTriggerReach.RuntimeEffective,
            "InventoryManager.OnPenitentHit (InventoryManager.cs:266-272) sends the received-hit event to Relic entries; ObjectEffect.OnHitReceived (ObjectEffect.cs:260-271) applies for effectType OnHitReceived and its prayer gate.",
            "Applies when the Penitent takes a hit while the Relic is equipped."),
        new RelicEffectTriggerRow(
            ObjectEffect.EffectType.OnceOnTimer,
            RelicEffectTriggerReach.RuntimeEffective,
            "ObjectEffect.IsTimeBasedEvent (ObjectEffect.cs:551-554) includes OnceOnTimer; OnEquipInventoryObject calls ApplyEffect; ApplyEffect (ObjectEffect.cs:346-395) arms timeLeft = TimeToWait while not applied, and Update (ObjectEffect.cs:65-139) expires it into ApplyEffect.",
            "The first application is delayed by timeToWait and then repeats on the timer. The plain-data host does not simulate timers."),
        new RelicEffectTriggerRow(
            ObjectEffect.EffectType.OnBreakBreakable,
            RelicEffectTriggerReach.RuntimeEffective,
            "InventoryManager.OnBreakBreakable (InventoryManager.cs:275-281) sends the breakable-broken event to Relic entries; ObjectEffect.OnBreakBreakable (ObjectEffect.cs:286-297) applies for effectType OnBreakBreakable and its prayer gate.",
            "Applies when a breakable is broken while the Relic is equipped."),
        new RelicEffectTriggerRow(
            ObjectEffect.EffectType.OnKillEnemy,
            RelicEffectTriggerReach.RuntimeEffective,
            "InventoryManager.OnEnemyKilled (InventoryManager.cs:257-263) sends the kill event to Relic entries; ObjectEffect.OnKillEnemy (ObjectEffect.cs:247-257) applies for effectType OnKillEnemy and its prayer gate.",
            "Applies on an enemy kill dispatched to the equipped Relic; an already-applied effect is removed only when all applying conditions pass."),
        new RelicEffectTriggerRow(
            ObjectEffect.EffectType.OnAdquisition,
            RelicEffectTriggerReach.RuntimeEffective,
            "ObjectEffect.OnAddInventoryObject (ObjectEffect.cs:148-162) calls ApplyEffect when OnAdquisition is set and IsApplied is false; BaseInventoryObject.Add broadcasts OnAddInventoryObject (BaseInventoryObject.cs).",
            "Inventory-ownership acquisition event, not the Relic equip slot. The !IsApplied guard means it does not re-apply an already active effect."),
        new RelicEffectTriggerRow(
            ObjectEffect.EffectType.OnPenitentDead,
            RelicEffectTriggerReach.NotDispatchedToRelic,
            "InventoryManager.OnPenitentDead (InventoryManager.cs:284-290) sends the death message only to RosaryBead, Prayer, and Sword entries; no Relic entry is in the dispatch list, so ObjectEffect.OnPenitentDead (ObjectEffect.cs:300-306) is never invoked on a Relic.",
            "Not dispatched to Relic components: kept as faithful writable data, but no runtime effect is claimed."),
        new RelicEffectTriggerRow(
            ObjectEffect.EffectType.OnAbilityCast,
            RelicEffectTriggerReach.ConditionalOnAbilityResolution,
            "ObjectEffect.OnEquipInventoryObject (ObjectEffect.cs:178-194) arms IsApplied for OnAbilityCast and resolves Type.GetType(abilityNamePrefix + abilityName) on the Penitent's child abilities; ObjectEffect.Update (ObjectEffect.cs:65-139) returns while the resolved ability is null and handles the cast start/end when it exists.",
            "Needs a non-empty abilityName that resolves to a Penitent ability component during equip. Otherwise no runtime effect is claimed."),
    };

    private static readonly List<RelicFlagConsumerRow> _flagConsumers = new List<RelicFlagConsumerRow>
    {
        new RelicFlagConsumerRow(
            "RE01",
            RevealFaithFlag,
            true,
            "FaithPlatform.cs:75 and :79 compare the changed flag id with REVEAL_FAITH_PLATFORMS to show or hide the hidden platform. The RE01 ItemFlag is the vanilla Relic carrier."),
        new RelicFlagConsumerRow(
            "RE02",
            IncorruptHandBellFlag,
            false,
            "Static audit of the decompiled Assembly-CSharp source found no gameplay reader of INCORRUPT_HAND_BELL; the RE02 ItemFlag only writes EventManager flag state (GAP-REL-02). No synthetic consumer is claimed."),
    };

    private static readonly List<RelicEffectFieldRow> _fields = new List<RelicEffectFieldRow>
    {
        new RelicEffectFieldRow(
            nameof(ObjectEffectValues.effectType),
            nameof(ObjectEffect),
            true,
            "Selects which lifecycle message can call ApplyEffect on the component. Supported Relic triggers are listed in Triggers.",
            "OnUse logs an error on a non-Prayer Relic; OnPenitentDead is never dispatched to a Relic. Other unsupported combinations produce no runtime effect.",
            "ObjectEffect.OnEquipInventoryObject, OnHitEnemy, OnKillEnemy, OnHitReceived, OnBreakBreakable, OnAddInventoryObject, and Update dispatch on effectType (ObjectEffect.cs:65-306); IsTimeBasedEvent reads it at ObjectEffect.cs:551-554."),
        new RelicEffectFieldRow(
            nameof(ObjectEffectValues.abilityName),
            nameof(ObjectEffect),
            true,
            "Only effectType OnAbilityCast with a non-empty abilityName resolving to a Penitent Ability while equipping the Relic.",
            "Any other effectType, or an empty or unresolvable name: the ability cast path cannot produce a runtime effect.",
            "ObjectEffect.OnEquipInventoryObject (ObjectEffect.cs:178-194) builds Type.GetType(\"Gameplay.GameControllers.Penitent.Abilities.\" + abilityName) and searches the Penitent; ObjectEffect.Update (ObjectEffect.cs:65-139) returns while the resolved ability is null."),
        new RelicEffectFieldRow(
            nameof(ObjectEffectValues.limitTime),
            nameof(ObjectEffect),
            true,
            "Keeps a hit-triggered multiple applied. Together with triggerOnlyOnce true and an effectType other than OnUpdate, it enables the EffectTime countdown and its optional prayer-duration addition.",
            "No inert trigger exists on a supported Relic trigger, but limitTime false leaves effectTime and usePrayerDurationAddition unread and resets a hit-triggered multiple after ApplyEffect. OnUpdate or triggerOnlyOnce false selects the PingTime branch instead of the EffectTime countdown even when limitTime is true.",
            "ObjectEffect.ApplyEffect (ObjectEffect.cs:383-394) resets IsApplied for a triggered multiple when LimitTime is false. Its else-if branch reads UsePrayerDurationAddition only when IsApplied && LimitTime after the earlier IsApplied && (OnUpdate || !TriggerOnlyOnce) PingTime branch did not run; Update decrements timeLeft at ObjectEffect.cs:65-139."),
        new RelicEffectFieldRow(
            nameof(ObjectEffectValues.effectTime),
            nameof(ObjectEffect),
            true,
            "limitTime true, effectType other than OnUpdate, and triggerOnlyOnce true on a supported trigger: sets the countdown duration for an applied effect.",
            "limitTime false, effectType OnUpdate, or triggerOnlyOnce false: the EffectTime branch is not taken; PingTime may still schedule the next application.",
            "ObjectEffect.ApplyEffect (ObjectEffect.cs:383-394) assigns timeLeft = EffectTime only in the else-if reached when IsApplied && LimitTime and after the IsApplied && (OnUpdate || !TriggerOnlyOnce) PingTime branch was false; ObjectEffect.Update (ObjectEffect.cs:65-139) decrements timeLeft and removes or re-applies at zero."),
        new RelicEffectFieldRow(
            nameof(ObjectEffectValues.usePrayerDurationAddition),
            nameof(ObjectEffect),
            true,
            "limitTime true, effectType other than OnUpdate, and triggerOnlyOnce true: adds Core.Logic.Penitent.Stats.PrayerDurationAddition.Final to EffectTime when the effect applies.",
            "limitTime false, effectType OnUpdate, or triggerOnlyOnce false: the additive term is never read; PingTime may still schedule the next application.",
            "ObjectEffect.ApplyEffect (ObjectEffect.cs:383-394) reads UsePrayerDurationAddition only in the else-if taken when IsApplied && LimitTime and after the IsApplied && (OnUpdate || !TriggerOnlyOnce) PingTime branch was false."),
        new RelicEffectFieldRow(
            nameof(ObjectEffectValues.triggerOnlyOnce),
            nameof(ObjectEffect),
            true,
            "Makes an effect time-based when false: IsTimeBasedEvent becomes true and a PingTime timer drives repeated applications; for OnAbilityCast it selects immediate cast-time removal and the ability timer.",
            "Never fully inert on a supported trigger, but pingTime is used only when OnUpdate is set or triggerOnlyOnce is false.",
            "ObjectEffect.IsTimeBasedEvent (ObjectEffect.cs:551-554) is OnUpdate || OnceOnTimer || !TriggerOnlyOnce; OnEquipInventoryObject (ObjectEffect.cs:178-194), ApplyEffect (ObjectEffect.cs:346-395), and Update (ObjectEffect.cs:65-139) branch on it."),
        new RelicEffectFieldRow(
            nameof(ObjectEffectValues.onlyWhenUsingPrayer),
            nameof(ObjectEffect),
            true,
            "Only the hit-triggered multiple triggers (OnHitEnemy, OnKillEnemy, OnHitReceived, OnBreakBreakable): true makes their handlers ignore events unless a prayer is being cast.",
            "Any other effectType: the field is never read.",
            "ObjectEffect.OnHitEnemy, OnKillEnemy, OnHitReceived, and OnBreakBreakable (ObjectEffect.cs:233-271, 286-297) guard with PrayerCast.IsUsingAbility || !OnlyWhenUsingPrayer."),
        new RelicEffectFieldRow(
            nameof(ObjectEffectValues.percentToExecute),
            nameof(ObjectEffect),
            true,
            "Only a hit-triggered multiple trigger with a value below 100: rolls the application chance before the effect applies.",
            "Any other effectType, or a value of 100 or higher: no random roll changes the outcome.",
            "ObjectEffect.ApplyEffect (ObjectEffect.cs:346-395): when CanBeTriggeredMultiple() and percentToExecute < 100, flag = Random.Range(0, 100) <= percentToExecute; CanBeTriggeredMultiple is OnHitEnemy || OnKillEnemy || OnHitReceived || OnBreakBreakable (ObjectEffect.cs:557-560)."),
        new RelicEffectFieldRow(
            nameof(ObjectEffectValues.pingTime),
            nameof(ObjectEffect),
            true,
            "effectType OnUpdate or triggerOnlyOnce false: sets the repeated application interval, and the OnAbilityCast timer when not one-shot.",
            "effectType not OnUpdate and triggerOnlyOnce true: PingTime is never assigned to timeLeft.",
            "ObjectEffect.ApplyEffect (ObjectEffect.cs:346-395) sets timeLeft = PingTime when IsApplied && (OnUpdate || !TriggerOnlyOnce); OnEquipInventoryObject (ObjectEffect.cs:178-194) uses PingTime for OnAbilityCast when not TriggerOnlyOnce."),
        new RelicEffectFieldRow(
            nameof(ObjectEffectValues.timeToWait),
            nameof(ObjectEffect),
            true,
            "Only effectType OnceOnTimer: the delay before the first application.",
            "Any other effectType: the field is never read.",
            "ObjectEffect.ApplyEffect (ObjectEffect.cs:346-395) branches on !IsApplied && effectType == OnceOnTimer and sets IsApplied = true, timeLeft = TimeToWait; Update (ObjectEffect.cs:65-139) counts it down to the first ApplyEffect."),
        new RelicEffectFieldRow(
            nameof(ObjectEffectValues.useWhenCastingPrayer),
            nameof(ObjectEffect),
            true,
            "A positive active countdown can be armed (OnUpdate, triggerOnlyOnce false, OnceOnTimer, or limitTime true with EffectTime > 0 or a possible prayer-duration addition): false pauses the countdown while the Penitent casts a prayer.",
            "No positive countdown can arm: Update returns at timeLeft <= 0 before reading UseWhenCastingPrayer. A zero EffectTime with no prayer-duration addition gives a zero countdown when limitTime is the only timing source.",
            "ObjectEffect.Update (ObjectEffect.cs:65-139): after timeLeft <= 0 returns, if !UseWhenCastingPrayer && PrayerCast.IsUsingAbility it returns without decrementing timeLeft."),
        new RelicEffectFieldRow(
            nameof(ObjectEffectValues.conditions),
            nameof(ObjectEffect),
            true,
            "Every ApplyEffect attempt on any supported trigger; all conditions must pass (AND). Health and flask changes can also remove or re-apply an active effect from CheckNewEventForConditions.",
            "An empty list contributes no condition to fail; this is a no-condition list, not a runtime effect by itself.",
            "ObjectEffect.ApplyEffect (ObjectEffect.cs:346-395) calls CheckAllApplyingConditions (ObjectEffect.cs:428-461), whose conditions include life percent, execution, charged heavy attack, damage received, and no flasks; CheckNewEventForConditions (ObjectEffect.cs:500-512) re-evaluates them on health and flask changes dispatched to Relics at InventoryManager.cs:79-98."),
        new RelicEffectFieldRow(
            nameof(ObjectEffectValues.stoppingConditions),
            nameof(ObjectEffect),
            true,
            "A positive active countdown can be armed (OnUpdate, triggerOnlyOnce false, OnceOnTimer, or limitTime true with EffectTime > 0 or a possible prayer-duration addition): any true stopping condition (OR) removes a non-time-based effect or resets the OnAbilityCast cast state without counting down.",
            "No positive countdown can arm: Update returns at timeLeft <= 0 before CheckAnyStoppingCondition. A zero EffectTime with no prayer-duration addition gives a zero countdown when limitTime is the only timing source.",
            "ObjectEffect.Update (ObjectEffect.cs:65-139) checks CheckAnyStoppingCondition only while timeLeft > 0; CheckAnyStoppingCondition (ObjectEffect.cs:464-497) evaluates stopping conditions and removes the effect when true."),
        new RelicEffectFieldRow(
            nameof(ObjectEffectValues.activationFxSound),
            nameof(ObjectEffect),
            true,
            "Whenever OnApplyEffect returns true after conditions pass: a non-empty sound event id is played on each application.",
            "Null or empty string: PlayFxSound returns early and no sound is played; an inert trigger combination also never reaches application.",
            "ObjectEffect.ApplyEffect (ObjectEffect.cs:346-395) calls PlayFxSound when IsApplied && ActivationFxSound != string.Empty; PlayFxSound (ObjectEffect.cs:398-405) returns for null or empty and otherwise calls Core.Audio.PlaySfx(eventId, 0f)."),
        new RelicEffectFieldRow(
            nameof(ItemFlagValues.flagName),
            nameof(ItemFlag),
            true,
            "A non-empty ItemFlag name on any supported trigger that applies or removes the component: writes the normalized flag key when applied and clears it on removal. It is gameplay-driving only when a vanilla consumer reads the key (see FlagConsumers).",
            "Null or empty: EventManager.SetFlag returns early (no flag state is written), while ItemFlag.OnApplyEffect still returns true so IsApplied becomes true as inert data. A non-empty name with no vanilla reader is engine state only, not gameplay-driving coverage.",
            "ItemFlag.OnApplyEffect calls Core.Events.SetFlag(flagName, true, false) and returns true; ItemFlag.OnRemoveEffect calls Core.Events.SetFlag(flagName, false, false). EventManager.SetFlag (EventManager.cs:82-137) returns early for null or empty ids, otherwise writes the normalized flag entry and invokes OnFlagChanged; GetFlag returns false for an absent key."),
    };

    internal static IList<RelicEffectTriggerRow> Triggers => _triggers;
    internal static IList<RelicEffectFieldRow> Fields => _fields;
    internal static IList<RelicFlagConsumerRow> FlagConsumers => _flagConsumers;

    internal static RelicEffectTriggerRow Trigger(ObjectEffect.EffectType effectType)
    {
        return _triggers.Single(row => row.EffectType == effectType);
    }

    internal static RelicEffectFieldRow Field(string fieldName)
    {
        return _fields.Single(row => string.Equals(row.FieldName, fieldName, StringComparison.Ordinal));
    }

    internal static RelicFlagConsumerRow FlagConsumer(string flagName)
    {
        return _flagConsumers.Single(row => string.Equals(row.FlagName, flagName, StringComparison.Ordinal));
    }

    internal static RelicFlagCoverage ClassifyFlag(string flagName)
    {
        if (string.IsNullOrEmpty(flagName))
            return RelicFlagCoverage.NoEffect;

        RelicFlagConsumerRow row = _flagConsumers.FirstOrDefault(
            candidate => string.Equals(candidate.FlagName, flagName, StringComparison.Ordinal));
        return row != null && row.HasVanillaGameplayConsumer
            ? RelicFlagCoverage.GameplayDriving
            : RelicFlagCoverage.EngineStateOnly;
    }

    /// <summary>
    /// Returns truthful diagnostics for fields or combinations that cannot produce the claimed runtime
    /// effect. A clean, fully runtime-effective snapshot (for example RE01's OnEquip ItemFlag) returns
    /// an empty list. These strings explain static reach; they are not a live game observation.
    /// </summary>
    internal static List<string> DescribeInertness(ObjectEffectValues values, bool isItemFlag)
    {
        var diagnostics = new List<string>();
        if (values == null)
        {
            diagnostics.Add("No effect values were supplied, so no trigger or field reach can be claimed.");
            return diagnostics;
        }

        ObjectEffect.EffectType effectType = values.effectType ?? ObjectEffect.EffectType.OnEquip;
        bool limitTime = values.limitTime ?? false;
        bool triggerOnlyOnce = values.triggerOnlyOnce ?? true;
        bool hitTrigger = IsHitTrigger(effectType);
        bool onUpdate = effectType == ObjectEffect.EffectType.OnUpdate;
        // ApplyEffect checks the PingTime branch first. The LimitTime/EffectTime branch is
        // unreachable for OnUpdate and when triggerOnlyOnce is false, even if limitTime is true.
        bool usesPingBranch = onUpdate || !triggerOnlyOnce;
        bool positiveDuration = (values.effectTime ?? 0f) > 0f
            || values.usePrayerDurationAddition == true;
        // A countdown must receive a positive timeLeft before Update reads either the prayer pause
        // or stopping conditions. Only the once-on-timer path arms TimeToWait before applying.
        bool hasCountdown = usesPingBranch
            || effectType == ObjectEffect.EffectType.OnceOnTimer
            || (limitTime && positiveDuration);

        if (effectType == ObjectEffect.EffectType.OnUse)
        {
            diagnostics.Add(
                "effectType OnUse is unsupported on Relic components: ObjectEffect.Awake logs an error for non-Prayer OnUse effects and Relic components never receive OnUseInventoryObject; no runtime effect is claimed.");
        }
        if (effectType == ObjectEffect.EffectType.OnPenitentDead)
        {
            diagnostics.Add(
                "effectType OnPenitentDead is never dispatched to Relic components: InventoryManager.OnPenitentDead omits wearRellics from its senders, so no runtime effect is claimed on a Relic.");
        }
        if (effectType == ObjectEffect.EffectType.OnAbilityCast)
        {
            if (string.IsNullOrEmpty(values.abilityName))
            {
                diagnostics.Add(
                    "effectType OnAbilityCast cannot produce a runtime effect without a non-empty abilityName that resolves to a Penitent Ability; Update returns while the resolved ability is null.");
            }
        }
        else if (!string.IsNullOrEmpty(values.abilityName))
        {
            diagnostics.Add("abilityName is ignored unless effectType is OnAbilityCast.");
        }

        if (!limitTime)
        {
            if (values.effectTime.HasValue)
                diagnostics.Add("effectTime is ignored unless limitTime is true: no EffectTime countdown starts while LimitTime is false.");
            if (values.usePrayerDurationAddition.HasValue)
                diagnostics.Add("usePrayerDurationAddition is ignored unless limitTime is true: no EffectTime countdown reads the prayer duration addition while LimitTime is false.");
        }
        else if (usesPingBranch)
        {
            if (values.effectTime.HasValue)
                diagnostics.Add("effectTime does not set the countdown when limitTime is true but effectType is OnUpdate or triggerOnlyOnce is false: ApplyEffect selects the earlier PingTime branch and skips the LimitTime/EffectTime branch.");
            if (values.usePrayerDurationAddition.HasValue)
                diagnostics.Add("usePrayerDurationAddition is not read when limitTime is true but effectType is OnUpdate or triggerOnlyOnce is false: ApplyEffect selects the PingTime branch and skips the LimitTime/EffectTime branch.");
        }
        if (values.pingTime.HasValue && !usesPingBranch)
        {
            diagnostics.Add("pingTime is never assigned unless effectType is OnUpdate or triggerOnlyOnce is false.");
        }
        if (values.timeToWait.HasValue && effectType != ObjectEffect.EffectType.OnceOnTimer)
        {
            diagnostics.Add("timeToWait is ignored unless effectType is OnceOnTimer: no initial timer delay is read for this trigger.");
        }
        if (values.onlyWhenUsingPrayer.HasValue && !hitTrigger)
        {
            diagnostics.Add("onlyWhenUsingPrayer is ignored unless effectType is a hit-triggered multi type (OnHitEnemy, OnKillEnemy, OnHitReceived, OnBreakBreakable).");
        }
        if (values.percentToExecute.HasValue && !hitTrigger)
        {
            diagnostics.Add("percentToExecute is ignored unless effectType is a hit-triggered multi type (OnHitEnemy, OnKillEnemy, OnHitReceived, OnBreakBreakable); no random application roll is performed for this trigger.");
        }
        else if (values.percentToExecute.HasValue && values.percentToExecute.Value >= 100)
        {
            diagnostics.Add("percentToExecute is 100 or greater, so ApplyEffect does not roll for this hit-triggered multiple (Random.Range is only consulted when percentToExecute < 100); the configured chance cannot change the outcome.");
        }
        if (values.activationFxSound != null && values.activationFxSound.Length == 0)
        {
            diagnostics.Add("activationFxSound is the empty string: PlayFxSound returns without playing anything, so no activation sound is produced.");
        }
        if (values.stoppingConditions != null && values.stoppingConditions.Count > 0 && !hasCountdown)
        {
            diagnostics.Add("stoppingConditions can never be evaluated because no countdown timer can start: Update returns at timeLeft <= 0 before CheckAnyStoppingCondition.");
        }
        if (values.useWhenCastingPrayer.HasValue && !hasCountdown)
        {
            diagnostics.Add("useWhenCastingPrayer is ignored because no countdown timer can start: Update returns at timeLeft <= 0 before reading UseWhenCastingPrayer.");
        }

        if (isItemFlag)
        {
            string flagName = (values as ItemFlagValues)?.flagName;
            if (string.IsNullOrEmpty(flagName))
            {
                diagnostics.Add(
                    "ItemFlag.flagName is null or empty: EventManager.SetFlag returns early, so no flag state is written; ItemFlag.OnApplyEffect still returns true, leaving IsApplied true as inert data with no flag effect.");
            }
            else if (ClassifyFlag(flagName) != RelicFlagCoverage.GameplayDriving)
            {
                diagnostics.Add(
                    $"ItemFlag.flagName {flagName} writes EventManager flag state when applied, but no vanilla gameplay consumer was found for this flag; it is engine state only and not gameplay-driving coverage.");
            }
        }

        return diagnostics;
    }

    private static bool IsHitTrigger(ObjectEffect.EffectType effectType)
    {
        return effectType == ObjectEffect.EffectType.OnHitEnemy
            || effectType == ObjectEffect.EffectType.OnKillEnemy
            || effectType == ObjectEffect.EffectType.OnHitReceived
            || effectType == ObjectEffect.EffectType.OnBreakBreakable;
    }
}
