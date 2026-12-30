using System;
using System.Collections.Generic;
using System.Text;

namespace Blasphemous.Framework.Stats.TestMod.RelicVerification;

internal interface IRelicEffectVerificationIO
{
    RelicEffectObservation Observe();

    RelicEffectOperationResult Apply(RelicEffectOverrideSpec spec);

    RelicEffectOperationResult Revert();
}

internal sealed class RelicEffectOperationResult
{
    internal bool Succeeded;
    internal string Error = string.Empty;

    internal static RelicEffectOperationResult Ok()
    {
        return new RelicEffectOperationResult { Succeeded = true };
    }

    internal static RelicEffectOperationResult Failed(string error)
    {
        return new RelicEffectOperationResult { Succeeded = false, Error = error ?? string.Empty };
    }
}

internal sealed class RelicEffectCondition
{
    internal int Type;
    internal float Value;
}

/// <summary>Nullable partial values: null leaves a field untouched, exactly like ObjectEffectValues.</summary>
internal sealed class RelicEffectOverrideValues
{
    internal string? FlagName;
    internal int? EffectType;
    internal string? AbilityName;
    internal bool? LimitTime;
    internal float? EffectTime;
    internal bool? UsePrayerDurationAddition;
    internal bool? TriggerOnlyOnce;
    internal bool? OnlyWhenUsingPrayer;
    internal int? PercentToExecute;
    internal float? PingTime;
    internal float? TimeToWait;
    internal bool? UseWhenCastingPrayer;
    internal List<RelicEffectCondition>? Conditions;
    internal List<RelicEffectCondition>? StoppingConditions;
    internal string? ActivationFxSound;
}

internal sealed class RelicEffectOverrideSpec
{
    internal string MatchFlagName = RelicEffectVerificationCatalog.BaselineFlagName;
    internal RelicEffectOverrideValues Values = new RelicEffectOverrideValues();
}

/// <summary>Complete live DTO snapshot read from RE01's single ItemFlag effect.</summary>
internal sealed class RelicEffectState
{
    internal string FlagName = string.Empty;
    internal int EffectType;
    internal string AbilityName = string.Empty;
    internal bool LimitTime;
    internal float EffectTime;
    internal bool UsePrayerDurationAddition;
    internal bool TriggerOnlyOnce;
    internal bool OnlyWhenUsingPrayer;
    internal int PercentToExecute;
    internal float PingTime;
    internal float TimeToWait;
    internal bool UseWhenCastingPrayer;
    internal List<RelicEffectCondition> Conditions = new List<RelicEffectCondition>();
    internal List<RelicEffectCondition> StoppingConditions = new List<RelicEffectCondition>();
    internal string ActivationFxSound = string.Empty;

    internal RelicEffectState Clone()
    {
        RelicEffectState copy = new RelicEffectState
        {
            FlagName = FlagName, EffectType = EffectType, AbilityName = AbilityName, LimitTime = LimitTime,
            EffectTime = EffectTime, UsePrayerDurationAddition = UsePrayerDurationAddition,
            TriggerOnlyOnce = TriggerOnlyOnce, OnlyWhenUsingPrayer = OnlyWhenUsingPrayer,
            PercentToExecute = PercentToExecute, PingTime = PingTime, TimeToWait = TimeToWait,
            UseWhenCastingPrayer = UseWhenCastingPrayer, ActivationFxSound = ActivationFxSound
        };
        foreach (RelicEffectCondition condition in Conditions) copy.Conditions.Add(new RelicEffectCondition { Type = condition.Type, Value = condition.Value });
        foreach (RelicEffectCondition condition in StoppingConditions) copy.StoppingConditions.Add(new RelicEffectCondition { Type = condition.Type, Value = condition.Value });
        return copy;
    }
}

internal sealed class RelicEffectObservation
{
    internal bool InventoryReady;
    internal bool Owned;
    internal bool Equipped;
    internal int ItemFlagCount;
    internal bool StateRead;
    internal RelicEffectState State = new RelicEffectState();
    internal bool IsApplied;
    internal float PrayerDurationAdditionFinal;
    internal bool FlagsRead;
    internal bool RevealFlag;
    internal bool TestFlag;
    internal string Error = string.Empty;
}

internal sealed class RelicEffectRecipe
{
    internal string Id = string.Empty;
    internal string Field = string.Empty;
    internal string MatrixClaim = string.Empty;
    internal string Recipe = string.Empty;
    internal string ExpectedBehavior = string.Empty;
    internal string PlayerSteps = string.Empty;
    internal string Caveats = string.Empty;
    internal RelicEffectOverrideSpec Spec = new RelicEffectOverrideSpec();
}

internal static class RelicEffectVerificationCatalog
{
    internal const string Marker = "[StatsRelicObjectEffect]";
    internal const string Schema = "stats-relic-object-effect-verification/1";
    internal const string RelicId = "RE01";
    internal const string BaselineFlagName = "REVEAL_FAITH_PLATFORMS";
    internal const string TestFlagName = "TESTMOD_RELIC_VERIFY_REVEAL_FAITH";
    internal const string AudibleExistingGameEvent = "event:/SFX/UI/EquipItem";
    internal const string Classification = "test-only-relic-objecteffect-observation-not-gameplay-pass";
    internal const string ClaimScope = "relic-itemflag-dto-and-live-objecteffect-state-with-player-observation-only";
    internal const int OnEquip = 0, OnUse = 1, OnHitEnemy = 2, OnInitialization = 3, OnUpdate = 4, OnHitReceived = 5;
    internal const int OnceOnTimer = 6, OnBreakBreakable = 7, OnKillEnemy = 8, OnAdquisition = 9, OnPenitentDead = 10, OnAbilityCast = 11;
    internal const int WhenLifeUnderPercent = 0, WhenExecutionDone = 1, WhenHeavyAttackDone = 2, WhenDamageReceived = 3, WhenNoFlasksLeft = 4;

    internal static readonly List<RelicEffectRecipe> Recipes = BuildRecipes();

    internal static RelicEffectRecipe? Find(string id)
    {
        foreach (RelicEffectRecipe recipe in Recipes)
        {
            if (string.Equals(recipe.Id, id, StringComparison.Ordinal)) return recipe;
        }
        return null;
    }

    internal static RelicEffectState VanillaState()
    {
        return new RelicEffectState
        {
            FlagName = BaselineFlagName,
            EffectType = OnEquip,
            AbilityName = string.Empty,
            LimitTime = false,
            EffectTime = 0f,
            UsePrayerDurationAddition = false,
            TriggerOnlyOnce = true,
            OnlyWhenUsingPrayer = false,
            PercentToExecute = 100,
            PingTime = 0.4f,
            TimeToWait = 3f,
            UseWhenCastingPrayer = true,
            Conditions = new List<RelicEffectCondition>(),
            StoppingConditions = new List<RelicEffectCondition>(),
            ActivationFxSound = string.Empty
        };
    }

    internal static RelicEffectState PatchedState(RelicEffectState baseline, RelicEffectOverrideSpec spec)
    {
        RelicEffectState state = baseline.Clone();
        RelicEffectOverrideValues v = spec.Values;
        if (v.FlagName != null) state.FlagName = v.FlagName;
        if (v.EffectType.HasValue) state.EffectType = v.EffectType.Value;
        if (v.AbilityName != null) state.AbilityName = v.AbilityName;
        if (v.LimitTime.HasValue) state.LimitTime = v.LimitTime.Value;
        if (v.EffectTime.HasValue) state.EffectTime = v.EffectTime.Value;
        if (v.UsePrayerDurationAddition.HasValue) state.UsePrayerDurationAddition = v.UsePrayerDurationAddition.Value;
        if (v.TriggerOnlyOnce.HasValue) state.TriggerOnlyOnce = v.TriggerOnlyOnce.Value;
        if (v.OnlyWhenUsingPrayer.HasValue) state.OnlyWhenUsingPrayer = v.OnlyWhenUsingPrayer.Value;
        if (v.PercentToExecute.HasValue) state.PercentToExecute = v.PercentToExecute.Value;
        if (v.PingTime.HasValue) state.PingTime = v.PingTime.Value;
        if (v.TimeToWait.HasValue) state.TimeToWait = v.TimeToWait.Value;
        if (v.UseWhenCastingPrayer.HasValue) state.UseWhenCastingPrayer = v.UseWhenCastingPrayer.Value;
        if (v.ActivationFxSound != null) state.ActivationFxSound = v.ActivationFxSound;
        if (v.Conditions != null)
        {
            state.Conditions = new List<RelicEffectCondition>();
            foreach (RelicEffectCondition c in v.Conditions) state.Conditions.Add(new RelicEffectCondition { Type = c.Type, Value = c.Value });
        }
        if (v.StoppingConditions != null)
        {
            state.StoppingConditions = new List<RelicEffectCondition>();
            foreach (RelicEffectCondition c in v.StoppingConditions) state.StoppingConditions.Add(new RelicEffectCondition { Type = c.Type, Value = c.Value });
        }
        return state;
    }

    internal static bool StateEquals(RelicEffectState a, RelicEffectState b)
    {
        if (!string.Equals(a.FlagName, b.FlagName, StringComparison.Ordinal)
            || a.EffectType != b.EffectType || !string.Equals(a.AbilityName, b.AbilityName, StringComparison.Ordinal)
            || a.LimitTime != b.LimitTime || !ProbeVerificationJson.FloatEquals(a.EffectTime, b.EffectTime)
            || a.UsePrayerDurationAddition != b.UsePrayerDurationAddition || a.TriggerOnlyOnce != b.TriggerOnlyOnce
            || a.OnlyWhenUsingPrayer != b.OnlyWhenUsingPrayer || a.PercentToExecute != b.PercentToExecute
            || !ProbeVerificationJson.FloatEquals(a.PingTime, b.PingTime) || !ProbeVerificationJson.FloatEquals(a.TimeToWait, b.TimeToWait)
            || a.UseWhenCastingPrayer != b.UseWhenCastingPrayer
            || !string.Equals(a.ActivationFxSound, b.ActivationFxSound, StringComparison.Ordinal)) return false;
        return ConditionsEqual(a.Conditions, b.Conditions) && ConditionsEqual(a.StoppingConditions, b.StoppingConditions);
    }

    internal static bool ConditionsEqual(List<RelicEffectCondition> a, List<RelicEffectCondition> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
        {
            if (a[i].Type != b[i].Type || !ProbeVerificationJson.FloatEquals(a[i].Value, b[i].Value)) return false;
        }
        return true;
    }

    internal static string BuildCatalogLine()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("[statstest] relicobjecteffect catalog (test-only, gameplayEffectVerified=false): ");
        foreach (RelicEffectRecipe recipe in Recipes)
        {
            sb.Append(recipe.Id).Append(" [").Append(recipe.Field).Append("] ");
        }
        sb.Append("| Recipes are one-probe-per-field overrides of live RE01 effectOverrides; all restore the captured baseline. Detailed claims, player steps and caveats are in the [StatsRelicObjectEffect] JSON evidence lines emitted for each action.");
        return sb.ToString();
    }

    private static List<RelicEffectRecipe> BuildRecipes()
    {
        List<RelicEffectRecipe> list = new List<RelicEffectRecipe>();
        list.Add(R("flag-name", "flagName",
            "ItemFlag OnApplyEffect writes flagName and OnRemoveEffect clears it; REVEAL_FAITH_PLATFORMS drives FaithPlatform reveal/hide.",
            "values.flagName=TESTMOD_RELIC_VERIFY_REVEAL_FAITH",
            "On apply the reveal flag becomes false and revealed FaithPlatforms hide; the test flag becomes true. Revert restores reveal=true, test=false and platforms reveal again.",
            "With RE01 equipped and platforms visible, apply; watch platforms hide. Revert; watch platforms reveal and collision standable again.",
            "This is the already-recorded #128 engine-flag probe pattern reused as a positive control.",
            new RelicEffectOverrideValues { FlagName = TestFlagName }));
        list.Add(R("effect-type", "effectType",
            "effectType selects the trigger. OnEquip applies on equip; OnHitEnemy only applies on an enemy hit (subject to conditions).",
            "values.effectType=2 (OnHitEnemy)",
            "Immediately after re-equip, reveal flag stays false and platforms stay hidden; hitting an enemy while wielding RE01 applies the effect and reveals them. Revert re-enables OnEquip and restores baseline.",
            "Apply while hidden target is avoided: first unequip/equip RE01 by normal inventory input, observe platforms hide. Strike an enemy once; observe reveal. Revert; observe true baseline reveal.",
            "Apply/revert may briefly disable the component; final state is read automatically. Enemy hit is a player step.",
            new RelicEffectOverrideValues { EffectType = OnHitEnemy }));
        list.Add(R("ability-name", "abilityName",
            "abilityName is resolved with Type.GetType('Gameplay.GameControllers.Penitent.Abilities.'+abilityName) on equip for OnAbilityCast.",
            "values.effectType=11 (OnAbilityCast); values.abilityName=RangeAttack",
            "Re-equip hides platforms; while the range attack ability is actively being used the flag is applied and platforms appear, then removal on ability end hides them. Revert restores OnEquip baseline.",
            "Apply. Unequip then equip RE01. Use the RangeAttack ability; observe platforms appear only while the ability is active. Stop the ability; observe hide. Revert; observe baseline reveal.",
            "Requires the player's save to have the range attack ability available. If the ability cannot be performed, the observation is inconclusive, not a pass.",
            new RelicEffectOverrideValues { EffectType = OnAbilityCast, AbilityName = "RangeAttack" }));
        list.Add(R("limit-time", "limitTime",
            "limitTime=true with triggerOnlyOnce=true and effectType!=OnUpdate enables the EffectTime countdown in ApplyEffect/Update.",
            "values.limitTime=true; values.effectTime=2.0",
            "On equip the reveal flag is set, then the ObjectEffect Update countdown expires after about 2 seconds and RemoveEffect clears it, hiding platforms. Revert restores persistent baseline reveal.",
            "Apply. Unequip/equip RE01. Observe platforms reveal then hide on their own within roughly 2 seconds. Revert; observe persistent baseline reveal.",
            "Observed wall-clock expiry is player-observed; the harness only reads the moment's state and configured values.",
            new RelicEffectOverrideValues { LimitTime = true, EffectTime = 2.0f }));
        list.Add(R("effect-time", "effectTime",
            "While limitTime=true, effectType!=OnUpdate and triggerOnlyOnce=true, timeLeft is set to EffectTime.",
            "values.limitTime=true; values.effectTime=4.0",
            "Re-equip reveals platforms and the countdown removes the effect after about 4 seconds. Contrast with baseline persistent reveal. Revert restores baseline.",
            "Apply. Unequip/equip RE01. Time how long platforms remain revealed; they should hide after about 4 seconds. Revert; observe persistent baseline reveal.",
            "A stopwatch/visual timing is a player judgement; no timing is fabricated by the harness.",
            new RelicEffectOverrideValues { LimitTime = true, EffectTime = 4.0f }));
        list.Add(R("prayer-duration-addition", "usePrayerDurationAddition",
            "When limitTime=true, effectType!=OnUpdate and triggerOnlyOnce=true, ApplyEffect adds Core.Logic.Penitent.Stats.PrayerDurationAddition.Final to EffectTime.",
            "values.limitTime=true; values.effectTime=1.0; values.usePrayerDurationAddition=true",
            "Re-equip reveals platforms; the countdown length is about 1 + PrayerDurationAddition.Final seconds instead of 1 second. Observation records the live Final read at probe time; revert restores baseline.",
            "Apply. Read the recorded prayerDurationAdditionFinal in the evidence. Unequip/equip RE01 and observe the reveal duration; compare with the recorded Final. Revert; observe persistent baseline reveal.",
            "If prayerDurationAdditionFinal is 0 the extension is not discriminating. Final is read only; TestMod never changes it.",
            new RelicEffectOverrideValues { LimitTime = true, EffectTime = 1.0f, UsePrayerDurationAddition = true }));
        list.Add(R("trigger-only-once", "triggerOnlyOnce",
            "triggerOnlyOnce=false makes IsTimeBasedEvent true and selects the PingTime timeLeft branch after each apply; limitTime/effectTime branch is skipped.",
            "values.limitTime=true; values.effectTime=1.5; values.triggerOnlyOnce=false",
            "Despite limitTime=true and effectTime=1.5, triggerOnlyOnce=false makes the effect time-based: each application loads PingTime (0.4s), not effectTime, and expiry re-applies the effect. The flag therefore stays applied instead of removing at 1.5 seconds. Revert restores triggerOnlyOnce=true baseline.",
            "Apply. Unequip/equip RE01. Observe platforms remain revealed beyond 2 seconds with the configured limitTime/effectTime; revert; observe normal baseline.",
            "The visible discriminator is persistence beyond effectTime, not an exact duration.",
            new RelicEffectOverrideValues { LimitTime = true, EffectTime = 1.5f, TriggerOnlyOnce = false }));
        list.Add(R("only-when-using-prayer", "onlyWhenUsingPrayer",
            "Hit-triggered handlers guard effectType==OnHitEnemy && (PrayerCast.IsUsingAbility || !OnlyWhenUsingPrayer).",
            "values.effectType=2 (OnHitEnemy); values.onlyWhenUsingPrayer=true",
            "Unequip/equip leaves platforms hidden. A normal sword hit while not casting a prayer does not apply. A hit landed while casting a damaging prayer applies reveal. With limitTime=false and no stopping condition it persists after the cast ends. Revert restores OnEquip baseline.",
            "Apply. Unequip/equip RE01; observe hidden. Hit an enemy without casting; observe still hidden. Cast a damaging prayer and hit an enemy during the cast; observe reveal. Revert; observe baseline reveal.",
            "Depends on player timing and an enemy target. Missed timing is inconclusive, not a pass.",
            new RelicEffectOverrideValues { EffectType = OnHitEnemy, OnlyWhenUsingPrayer = true }));
        list.Add(R("percent-to-execute", "percentToExecute",
            "Hit-triggered multiple effects with percentToExecute<100 pass Random.Range(0,100)<=value. Unity int Range upper bound is exclusive, so 0 still succeeds with about 1% probability.",
            "values.effectType=2 (OnHitEnemy); values.percentToExecute=0",
            "After re-equip platforms stay hidden on most enemy hits; an occasional hit reveals them. There is no deterministic always-fail value in the documented 0..100 range. Revert restores OnEquip baseline.",
            "Apply. Unequip/equip RE01. Strike enemies repeatedly while watching for reveal; record how many hits occurred and whether reveal occurred. Revert; observe baseline reveal.",
            "PROBABILISTIC, NOT A DETERMINISTIC PASS: value 0 yields ~1% success per eligible hit. A no-reveal run does not prove the roll was consumed; only a reveal after a hit demonstrates positive execution. Do not claim deterministic coverage.",
            new RelicEffectOverrideValues { EffectType = OnHitEnemy, PercentToExecute = 0 }));
        list.Add(R("ping-time", "pingTime",
            "OnUpdate or triggerOnlyOnce=false assigns timeLeft=PingTime after each ApplyEffect; expiry re-applies and each successful application plays activationFxSound.",
            "values.effectType=4 (OnUpdate); values.pingTime=1.0; values.activationFxSound='" + AudibleExistingGameEvent + "'",
            "On equip the flag is applied and a chime plays; while active the effect re-applies roughly every 1 second, playing the chime repeatedly. Revert returns to silent OnEquip baseline.",
            "With game audio audible, apply; listen after equipping RE01 for repeated chimes about once per second. Revert; listen for silence after the immediate re-equip/revert sounds.",
            "Audible observation is player-only. The sound id is an existing event string present in unpacked game code; its presence in the player's audio bank is not auto-verified. Harness adds no custom audio.",
            new RelicEffectOverrideValues { EffectType = OnUpdate, PingTime = 1.0f, ActivationFxSound = AudibleExistingGameEvent }));
        list.Add(R("time-to-wait", "timeToWait",
            "ApplyEffect for effectType OnceOnTimer and !IsApplied sets IsApplied=true and timeLeft=TimeToWait; Update applies when timeLeft expires.",
            "values.effectType=6 (OnceOnTimer); values.timeToWait=2.0 (baseline is 3.0)",
            "Re-equip leaves reveal flag false/platforms hidden immediately; after about 2 seconds the timer expires and applies the flag, revealing platforms. The shorter delay distinguishes this from the vanilla 3-second TimeToWait. Revert restores immediate OnEquip baseline.",
            "Apply. Unequip/equip RE01; observe platforms remain hidden, then reveal after roughly 2 seconds. Revert; observe baseline reveal.",
            "Wall-clock wait is player-observed. Revert after the delayed apply has occurred to exercise removal; if reverted earlier, record that the delayed reveal was never observed.",
            new RelicEffectOverrideValues { EffectType = OnceOnTimer, TimeToWait = 2.0f }));
        list.Add(R("use-when-casting-prayer", "useWhenCastingPrayer",
            "Update returns without decrementing timeLeft while !UseWhenCastingPrayer && PrayerCast.IsUsingAbility, pausing a positive countdown.",
            "values.limitTime=true; values.effectTime=4.0; values.useWhenCastingPrayer=false",
            "Re-equip reveals platforms with a ~4s countdown; while a prayer is being cast the countdown pauses, so reveal lingers for roughly 4 seconds plus the overlap spent casting. Revert restores baseline.",
            "Apply. Unequip/equip RE01; immediately cast a prayer so casting overlaps the countdown. Compare hide time with the ~4s expectation and record the cast overlap. Observe whether platforms stay revealed longer than ~4 seconds. Revert; observe baseline reveal.",
            "Timing-sensitive; baseline cast duration and prayer availability vary by save. A non-discriminating run is inconclusive, not a pass.",
            new RelicEffectOverrideValues { LimitTime = true, EffectTime = 4.0f, UseWhenCastingPrayer = false }));
        list.Add(R("conditions", "conditions",
            "ApplyEffect requires every Conditions entry to pass (AND). WhenLifeUnderPercent compares life/max*100<=value. Health change can re-evaluate while waiting.",
            "values.conditions=[{type:0 WhenLifeUnderPercent,value:95}]",
            "At full health re-equip does not apply: reveal flag false/platforms hidden. When a health-change event reports life/max*100 <= 95 it re-evaluates and applies, revealing platforms. Revert restores unconditional OnEquip baseline.",
            "Apply at full health. Unequip/equip RE01; observe hidden. Take damage so health is at or below 95%; observe reveal. Revert; observe baseline reveal.",
            "Player must arrange health above 95% before re-equip and then damage to at or below 95% (the game comparison is <=, inclusive). Harness records but does not alter health.",
            new RelicEffectOverrideValues { Conditions = new List<RelicEffectCondition> { new RelicEffectCondition { Type = WhenLifeUnderPercent, Value = 95f } } }));
        list.Add(R("stopping-conditions", "stoppingConditions",
            "Update checks CheckAnyStoppingCondition (OR) before decrementing timeLeft. With base OnEquip and triggerOnlyOnce=true this is non-time-based, so a true stop calls RemoveEffect on the next Update; health-change events themselves only re-evaluate applying Conditions, not stoppingConditions.",
            "values.limitTime=true; values.effectTime=15.0; values.stoppingConditions=[{type:0 WhenLifeUnderPercent,value:95}]",
            "Re-equip at full health reveals platforms with a 15s safety countdown. When health is at or below 95% (life/max*100 <= 95), the next Update sees the stopping condition and removes the effect early, clearing the flag and hiding platforms well before 15s. Revert restores unconditional persistent baseline.",
            "Apply at full health. Unequip/equip RE01; observe reveal. Take damage until health is at or below 95%; observe platforms hide on the next frames instead of remaining for 15 seconds. Revert; observe baseline reveal.",
            "Player must start above 95% health and then drop to at or below 95% (inclusive <=). If the 15s timer already expired first, the run is inconclusive.",
            new RelicEffectOverrideValues { LimitTime = true, EffectTime = 15.0f, StoppingConditions = new List<RelicEffectCondition> { new RelicEffectCondition { Type = WhenLifeUnderPercent, Value = 95f } } }));
        list.Add(R("activation-fx-sound", "activationFxSound",
            "On successful OnApplyEffect, non-empty ActivationFxSound calls Core.Audio.PlaySfx(eventId) each application.",
            "values.activationFxSound='" + AudibleExistingGameEvent + "'",
            "On re-equip the reveal flag still applies normally, and one activation sound is audible when the effect applies. Revert returns to baseline with empty activationFxSound and no such activation sound.",
            "With game audio audible, apply. Unequip/equip RE01; listen for one extra activation sound at apply. Revert; unequip/equip again and listen for absence.",
            "Audible observation is player-only. The sound id is an existing event string present in unpacked game code; its presence in the player's audio bank is not auto-verified. Other UI sounds can mask it.",
            new RelicEffectOverrideValues { ActivationFxSound = AudibleExistingGameEvent }));
        return list;
    }

    private static RelicEffectRecipe R(string id, string field, string claim, string recipe, string expected, string steps, string caveats, RelicEffectOverrideValues values)
    {
        return new RelicEffectRecipe
        {
            Id = id, Field = field, MatrixClaim = claim, Recipe = recipe, ExpectedBehavior = expected,
            PlayerSteps = steps, Caveats = caveats,
            Spec = new RelicEffectOverrideSpec { MatchFlagName = BaselineFlagName, Values = values }
        };
    }
}

internal sealed class RelicEffectVerificationOutcome
{
    internal string Action = string.Empty;
    internal string Status = string.Empty;
    internal bool Success;
    internal bool Match;
    internal string EvidenceLine = string.Empty;
    internal string ConsoleLine = string.Empty;
}

internal sealed class RelicEffectVerificationSession
{
    private readonly IRelicEffectVerificationIO _io;
    private readonly string _owner;
    private bool _active;
    private string _scenarioId = string.Empty;
    private RelicEffectRecipe? _recipe;
    private RelicEffectObservation? _baseline;
    private RelicEffectObservation? _patched;
    private RelicEffectObservation? _reverted;
    private string _operationError = string.Empty;

    internal RelicEffectVerificationSession(IRelicEffectVerificationIO io, string owner)
    {
        _io = io ?? throw new ArgumentNullException("io");
        _owner = owner ?? string.Empty;
    }

    internal bool IsActive { get { return _active; } }

    internal string BuildCatalogEvidence()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(RelicEffectVerificationCatalog.Marker).Append(" {");
        bool first = true;
        ProbeVerificationJson.AppendString(sb, ref first, "schema", RelicEffectVerificationCatalog.Schema);
        ProbeVerificationJson.AppendString(sb, ref first, "owner", _owner);
        ProbeVerificationJson.AppendString(sb, ref first, "action", "catalog");
        ProbeVerificationJson.AppendString(sb, ref first, "classification", RelicEffectVerificationCatalog.Classification);
        ProbeVerificationJson.AppendString(sb, ref first, "claimScope", RelicEffectVerificationCatalog.ClaimScope);
        ProbeVerificationJson.AppendBool(sb, ref first, "gameplayEffectVerified", false);
        ProbeVerificationJson.AppendBool(sb, ref first, "playerObservationRequired", true);
        ProbeVerificationJson.AppendString(sb, ref first, "relicId", RelicEffectVerificationCatalog.RelicId);
        ProbeVerificationJson.AppendString(sb, ref first, "vanillaBaselineFlagName", RelicEffectVerificationCatalog.BaselineFlagName);
        ProbeVerificationJson.AppendRaw(sb, ref first, "recipeAssumedBaseline", StateJson(RelicEffectVerificationCatalog.VanillaState()));
        ProbeVerificationJson.AppendBool(sb, ref first, "recipeAssumedBaselineIsLiveRead", false);
        ProbeVerificationJson.AppendString(sb, ref first, "recipeAssumedBaselineNote", "Reference copied from the documented/source initializers for recipe authoring. It is not read from the live game. Apply refuses unless the live RE01 ItemFlag DTO equals this reference; consult baseline evidence for the actual runtime values.");
        StringBuilder recipes = new StringBuilder();
        recipes.Append('[');
        bool recipeFirst = true;
        foreach (RelicEffectRecipe recipe in RelicEffectVerificationCatalog.Recipes)
        {
            if (!recipeFirst) recipes.Append(',');
            recipeFirst = false;
            recipes.Append('{');
            bool itemFirst = true;
            ProbeVerificationJson.AppendString(recipes, ref itemFirst, "id", recipe.Id);
            ProbeVerificationJson.AppendString(recipes, ref itemFirst, "field", recipe.Field);
            ProbeVerificationJson.AppendString(recipes, ref itemFirst, "matrixClaim", recipe.MatrixClaim);
            ProbeVerificationJson.AppendString(recipes, ref itemFirst, "recipe", recipe.Recipe);
            ProbeVerificationJson.AppendString(recipes, ref itemFirst, "expectedBehavior", recipe.ExpectedBehavior);
            ProbeVerificationJson.AppendString(recipes, ref itemFirst, "playerSteps", recipe.PlayerSteps);
            ProbeVerificationJson.AppendString(recipes, ref itemFirst, "caveats", recipe.Caveats);
            recipes.Append('}');
        }
        recipes.Append(']');
        ProbeVerificationJson.AppendRaw(sb, ref first, "recipes", recipes.ToString());
        sb.Append('}');
        return sb.ToString();
    }

    internal RelicEffectVerificationOutcome Status()
    {
        RelicEffectObservation current = SafeObserve();
        return BuildOutcome("status", "STATUS_READ_ONLY", true, current, _baseline, null, _patched, "Read-only observation; no override was changed.");
    }

    internal RelicEffectVerificationOutcome Observe()
    {
        RelicEffectObservation current = SafeObserve();
        if (!_active)
        {
            bool verified = _reverted != null && RuntimeBaselineRestored(current, _baseline!);
            string status = _reverted == null ? "IDLE_OBSERVED_NO_ACTIVE_SCENARIO" : (verified ? "IDLE_BASELINE_OBSERVED" : "IDLE_BASELINE_MISMATCH");
            return BuildOutcome("observe", status, true, current, _baseline, _reverted == null ? null : _baseline?.State, _patched, "No override is active; current state was compared with the last reverted observation only.");
        }
        RelicEffectState expected = RelicEffectVerificationCatalog.PatchedState(_baseline!.State, _recipe!.Spec);
        bool match = current.Error.Length == 0 && RelicEffectVerificationCatalog.StateEquals(current.State, expected);
        _patched = current;
        return BuildOutcome("observe", match ? "ACTIVE_PATCH_DTO_OBSERVED_MATCH" : "ACTIVE_PATCH_DTO_OBSERVED_MISMATCH", true, current, _baseline, expected, _patched,
            "Live fields/flags/IsApplied are recorded. Player must still observe the described gameplay behavior: " + _recipe!.PlayerSteps);
    }

    internal RelicEffectVerificationOutcome Apply(string scenarioId)
    {
        _operationError = string.Empty;
        RelicEffectRecipe? requested = RelicEffectVerificationCatalog.Find(scenarioId ?? string.Empty);
        if (_active)
        {
            RelicEffectObservation existing = SafeObserve();
            RelicEffectState expectedExisting = RelicEffectVerificationCatalog.PatchedState(_baseline!.State, _recipe!.Spec);
            bool same = string.Equals(scenarioId, _scenarioId, StringComparison.Ordinal);
            _patched = existing;
            return BuildOutcome("apply", same ? "ALREADY_ACTIVE_PATCH_OBSERVED_NO_REAPPLY" : "ALREADY_ACTIVE_OTHER_SCENARIO_RUN_REVERT_FIRST",
                true, existing, _baseline, expectedExisting, _patched, same
                    ? "The active scenario was observed again without writing the override."
                    : "A different scenario cannot be applied until the active override is reverted.");
        }
        if (requested == null)
        {
            return BuildOutcome("apply", "APPLY_REFUSED_UNKNOWN_SCENARIO", false, null, null, null, null,
                "Unknown scenario id. Run 'statstest relicobjecteffect catalog' for the supported ids; no override was applied.");
        }
        RelicEffectObservation baseline = SafeObserve();
        string? refusal = Gate(baseline);
        if (refusal != null)
        {
            return BuildOutcome("apply", refusal, false, baseline, baseline, null, null, RefusalNote(refusal));
        }
        RelicEffectOperationResult applied = SafeApply(requested.Spec);
        if (!applied.Succeeded)
        {
            _operationError = applied.Error;
            RelicEffectObservation failed = SafeObserve();
            return BuildOutcome("apply", "APPLY_CALL_FAILED", false, failed, baseline, null, failed,
                "Applying the public override DTO failed; the post-failure observation is recorded, not the pre-apply baseline. " + applied.Error
                + ". Retry is allowed; the Unity adapter first attempts public cleanup of a retained DTO.");
        }
        _active = true;
        _scenarioId = requested.Id;
        _recipe = requested;
        _baseline = baseline;
        _patched = null;
        _reverted = null;
        _operationError = string.Empty;
        RelicEffectObservation post = SafeObserve();
        RelicEffectState expected = RelicEffectVerificationCatalog.PatchedState(baseline.State, requested.Spec);
        _patched = post;
        bool match = post.Error.Length == 0 && RelicEffectVerificationCatalog.StateEquals(post.State, expected);
        return BuildOutcome("apply", match ? "PATCH_APPLIED_DTO_OBSERVED_MATCH" : "PATCH_APPLIED_DTO_OBSERVED_MISMATCH", true, post, baseline, expected, post,
            "Override applied through public InventoryItemData.effectOverrides/SetValueToAllTargets. This is not a gameplay pass. " + requested.PlayerSteps);
    }

    internal RelicEffectVerificationOutcome Revert()
    {
        return RevertCore("revert", false);
    }

    internal RelicEffectVerificationOutcome Reset()
    {
        return RevertCore("reset", true);
    }

    private RelicEffectVerificationOutcome RevertCore(string action, bool clearHistory)
    {
        if (!_active)
        {
            RelicEffectObservation idle = SafeObserve();
            bool verified = _reverted != null && RuntimeBaselineRestored(idle, _baseline!);
            bool hadHistory = _reverted != null || _baseline != null;
            RelicEffectObservation? priorBaseline = _baseline;
            RelicEffectObservation? priorPatched = _patched;
            RelicEffectObservation? priorReverted = _reverted;
            if (clearHistory)
            {
                _baseline = null; _patched = null; _reverted = null; _operationError = string.Empty;
            }
            string status = clearHistory
                ? (hadHistory ? (verified ? "RESET_IDLE_HISTORY_CLEARED_BASELINE_OBSERVED" : "RESET_IDLE_HISTORY_CLEARED_BASELINE_MISMATCH") : "RESET_IDLE_HISTORY_CLEARED")
                : "ALREADY_IDLE_NO_ACTIVE_PATCH";
            RelicEffectVerificationOutcome outcome = BuildOutcome(action, status, true, idle, priorBaseline, priorBaseline?.State, idle,
                clearHistory ? "Harness history was cleared; no override was active." : "No override is active; no framework revert was called.");
            if (clearHistory)
            {
                outcome.EvidenceLine = BuildEvidence(_owner, action, status, priorBaseline, priorPatched, priorReverted, idle,
                    priorBaseline?.State, verified, "Harness history was cleared after this observation.");
                _recipe = null; _scenarioId = string.Empty;
            }
            return outcome;
        }
        string prefix = clearHistory ? "RESET" : "REVERT";
        RelicEffectOperationResult reverted = SafeRevert();
        if (!reverted.Succeeded)
        {
            _operationError = reverted.Error;
            RelicEffectObservation failed = SafeObserve();
            return BuildOutcome(action, prefix + "_CALL_FAILED", false, failed, _baseline, RelicEffectVerificationCatalog.PatchedState(_baseline!.State, _recipe!.Spec), _patched,
                "Public RevertValueToAllTargets failed: " + reverted.Error + ". Retry is allowed; active state was kept.");
        }
        RelicEffectObservation post = SafeObserve();
        bool restored = _baseline != null && RuntimeBaselineRestored(post, _baseline);
        _active = false;
        if (!restored)
        {
            _patched = post;
            _reverted = post;
            _operationError = string.Empty;
            return BuildOutcome(action, prefix + "_BASELINE_MISMATCH", false, post, _baseline, RelicEffectVerificationCatalog.PatchedState(_baseline!.State, _recipe!.Spec), post,
                "The framework revert call returned, but the observed DTO state or engine flags do not match the captured baseline. This is not restored evidence; inspect the snapshots.");
        }
        _reverted = post;
        if (clearHistory)
        {
            RelicEffectObservation? historyBaseline = _baseline;
            RelicEffectObservation? historyPatched = _patched;
            RelicEffectObservation? historyReverted = post;
            _baseline = null; _patched = null; _reverted = null; _operationError = string.Empty;
            RelicEffectVerificationOutcome resetOutcome = BuildOutcome(action, "RESET_REVERTED_BASELINE_RESTORED_HISTORY_CLEARED", true, post, null, null, null,
                "Public revert returned and the observed baseline matched before history was cleared.");
            resetOutcome.EvidenceLine = BuildEvidence(_owner, action, resetOutcome.Status, historyBaseline, historyPatched, historyReverted, post,
                historyBaseline?.State, true, "Harness history was cleared after verified restoration.");
            resetOutcome.Match = true;
            _recipe = null; _scenarioId = string.Empty;
            return resetOutcome;
        }
        return BuildOutcome(action, "REVERTED_BASELINE_RESTORED", true, post, _baseline, _baseline!.State, _patched,
            "Public revert returned and the observed DTO state, IsApplied flag, reveal/test engine flags matched the captured baseline. Player must confirm the true in-game baseline.");
    }

    private static bool RuntimeBaselineRestored(RelicEffectObservation current, RelicEffectObservation baseline)
    {
        if (current.Error.Length != 0 || !current.InventoryReady || !current.Owned || !current.Equipped
            || !current.StateRead || !current.FlagsRead) return false;
        if (current.ItemFlagCount != baseline.ItemFlagCount) return false;
        if (!RelicEffectVerificationCatalog.StateEquals(current.State, baseline.State)) return false;
        return current.IsApplied == baseline.IsApplied
            && current.RevealFlag == baseline.RevealFlag && current.TestFlag == baseline.TestFlag;
    }

    private static string? Gate(RelicEffectObservation baseline)
    {
        if (baseline.Error.Length != 0) return "APPLY_REFUSED_OBSERVATION_ERROR";
        if (!baseline.InventoryReady) return "APPLY_REFUSED_INVENTORY_UNAVAILABLE";
        if (!baseline.Owned) return "APPLY_REFUSED_NOT_OWNED";
        if (!baseline.Equipped) return "APPLY_REFUSED_NOT_EQUIPPED";
        if (!baseline.StateRead || baseline.ItemFlagCount != 1) return "APPLY_REFUSED_ITEMFLAG_COUNT";
        if (!baseline.FlagsRead) return "APPLY_REFUSED_FLAGS_UNREADABLE";
        RelicEffectState vanilla = RelicEffectVerificationCatalog.VanillaState();
        if (!RelicEffectVerificationCatalog.StateEquals(baseline.State, vanilla)) return "APPLY_REFUSED_ITEMFLAG_NOT_VANILLA_BASELINE";
        if (!baseline.IsApplied) return "APPLY_REFUSED_ITEMFLAG_NOT_VANILLA_BASELINE";
        if (!baseline.RevealFlag) return "APPLY_REFUSED_REVEAL_FLAG_NOT_SET";
        if (baseline.TestFlag) return "APPLY_REFUSED_TEST_FLAG_ALREADY_SET";
        return null;
    }

    private static string RefusalNote(string status)
    {
        switch (status)
        {
            case "APPLY_REFUSED_OBSERVATION_ERROR": return "Live observation failed; no override was applied.";
            case "APPLY_REFUSED_INVENTORY_UNAVAILABLE": return "Core.InventoryManager was unavailable; no override was applied.";
            case "APPLY_REFUSED_NOT_OWNED": return "RE01 is not owned. TestMod does not grant or modify inventory; no override was applied.";
            case "APPLY_REFUSED_NOT_EQUIPPED": return "RE01 is not equipped. TestMod does not equip Relics; no override was applied.";
            case "APPLY_REFUSED_ITEMFLAG_COUNT": return "Expected exactly one readable ItemFlag component on live RE01 before probing; no override was applied.";
            case "APPLY_REFUSED_FLAGS_UNREADABLE": return "Engine flags were unreadable; no override was applied.";
            case "APPLY_REFUSED_ITEMFLAG_NOT_VANILLA_BASELINE": return "Live RE01 ItemFlag DTO or IsApplied does not match the vanilla equipped baseline expected for the probe. The scene may already be modified; no override was applied.";
            case "APPLY_REFUSED_REVEAL_FLAG_NOT_SET": return "REVEAL_FAITH_PLATFORMS is not set. Equip RE01 normally first and ensure no prior timed probe has expired; no override was applied.";
            case "APPLY_REFUSED_TEST_FLAG_ALREADY_SET": return "The TestMod-only flag is already set, so it is not a clean baseline. Clear it by reverting the earlier TestMod probe if present; TestMod never sets it directly; no override was applied.";
            default: return string.Empty;
        }
    }

    private RelicEffectObservation SafeObserve()
    {
        try
        {
            RelicEffectObservation observation = _io.Observe() ?? new RelicEffectObservation { Error = "ObservationNull" };
            if (observation.State == null || observation.State.Conditions == null || observation.State.StoppingConditions == null)
                return new RelicEffectObservation { Error = "ObservationStateNull" };
            return observation;
        }
        catch (Exception ex) { return new RelicEffectObservation { Error = ex.GetType().Name + ":" + (ex.Message ?? string.Empty) }; }
    }

    private RelicEffectOperationResult SafeApply(RelicEffectOverrideSpec spec)
    {
        try { return _io.Apply(spec) ?? RelicEffectOperationResult.Failed("ApplyResultNull"); }
        catch (Exception ex) { return RelicEffectOperationResult.Failed(ex.GetType().Name + ":" + (ex.Message ?? string.Empty)); }
    }

    private RelicEffectOperationResult SafeRevert()
    {
        try { return _io.Revert() ?? RelicEffectOperationResult.Failed("RevertResultNull"); }
        catch (Exception ex) { return RelicEffectOperationResult.Failed(ex.GetType().Name + ":" + (ex.Message ?? string.Empty)); }
    }

    private RelicEffectVerificationOutcome BuildOutcome(string action, string status, bool success, RelicEffectObservation? actual,
        RelicEffectObservation? baseline, RelicEffectState? expectedState, RelicEffectObservation? patched, string note)
    {
        bool match = actual != null && expectedState != null && actual.Error.Length == 0 && RelicEffectVerificationCatalog.StateEquals(actual.State, expectedState);
        RelicEffectRecipe? recipe = _recipe;
        string evidence = BuildEvidence(_owner, action, status, baseline, patched, _reverted, actual, expectedState, match, note);
        string console = "[statstest] relicobjecteffect " + action + ": status=" + status + " scenario=" + (_scenarioId.Length == 0 ? "none" : _scenarioId)
            + " gameplayEffectVerified=false evidence=" + RelicEffectVerificationCatalog.Marker + " JSON in BepInEx log";
        return new RelicEffectVerificationOutcome { Action = action, Status = status, Success = success, Match = match, EvidenceLine = evidence, ConsoleLine = console };
    }

    private string BuildEvidence(string owner, string action, string status, RelicEffectObservation? baseline, RelicEffectObservation? patched,
        RelicEffectObservation? reverted, RelicEffectObservation? actual, RelicEffectState? expectedState, bool match, string note)
    {
        RelicEffectRecipe? recipe = _recipe;
        StringBuilder sb = new StringBuilder();
        sb.Append(RelicEffectVerificationCatalog.Marker).Append(" {");
        bool first = true;
        ProbeVerificationJson.AppendString(sb, ref first, "schema", RelicEffectVerificationCatalog.Schema);
        ProbeVerificationJson.AppendString(sb, ref first, "owner", owner);
        ProbeVerificationJson.AppendString(sb, ref first, "action", action);
        ProbeVerificationJson.AppendString(sb, ref first, "status", status);
        ProbeVerificationJson.AppendString(sb, ref first, "classification", RelicEffectVerificationCatalog.Classification);
        ProbeVerificationJson.AppendString(sb, ref first, "claimScope", RelicEffectVerificationCatalog.ClaimScope);
        ProbeVerificationJson.AppendBool(sb, ref first, "gameplayEffectVerified", false);
        ProbeVerificationJson.AppendBool(sb, ref first, "playerObservationRequired", true);
        ProbeVerificationJson.AppendString(sb, ref first, "relicId", RelicEffectVerificationCatalog.RelicId);
        ProbeVerificationJson.AppendString(sb, ref first, "scenarioId", recipe == null ? string.Empty : recipe.Id);
        ProbeVerificationJson.AppendString(sb, ref first, "field", recipe == null ? string.Empty : recipe.Field);
        ProbeVerificationJson.AppendString(sb, ref first, "matrixClaim", recipe == null ? string.Empty : recipe.MatrixClaim);
        ProbeVerificationJson.AppendString(sb, ref first, "recipe", recipe == null ? string.Empty : recipe.Recipe);
        ProbeVerificationJson.AppendString(sb, ref first, "expectedBehavior", recipe == null ? string.Empty : recipe.ExpectedBehavior);
        ProbeVerificationJson.AppendString(sb, ref first, "playerSteps", recipe == null ? string.Empty : recipe.PlayerSteps);
        ProbeVerificationJson.AppendString(sb, ref first, "caveats", recipe == null ? string.Empty : recipe.Caveats);
        ProbeVerificationJson.AppendString(sb, ref first, "writePath", "public InventoryItemData.effectOverrides match/value DTO on fresh RE01; SetValueToAllTargets/RevertValueToAllTargets");
        ProbeVerificationJson.AppendBool(sb, ref first, "match", match);
        ProbeVerificationJson.AppendRaw(sb, ref first, "expectedState", expectedState == null ? "null" : StateJson(expectedState));
        ProbeVerificationJson.AppendRaw(sb, ref first, "actual", ObservationJson(actual));
        ProbeVerificationJson.AppendRaw(sb, ref first, "baseline", ObservationJson(baseline));
        ProbeVerificationJson.AppendRaw(sb, ref first, "patched", ObservationJson(patched));
        ProbeVerificationJson.AppendRaw(sb, ref first, "reverted", ObservationJson(reverted));
        ProbeVerificationJson.AppendString(sb, ref first, "operationError", _operationError);
        ProbeVerificationJson.AppendString(sb, ref first, "note", note);
        sb.Append('}');
        return sb.ToString();
    }

    private static string ObservationJson(RelicEffectObservation? observation)
    {
        if (observation == null) return "null";
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        ProbeVerificationJson.AppendBool(sb, ref first, "inventoryReady", observation.InventoryReady);
        ProbeVerificationJson.AppendBool(sb, ref first, "owned", observation.Owned);
        ProbeVerificationJson.AppendBool(sb, ref first, "equipped", observation.Equipped);
        ProbeVerificationJson.AppendInt(sb, ref first, "itemFlagCount", observation.ItemFlagCount);
        ProbeVerificationJson.AppendBool(sb, ref first, "stateRead", observation.StateRead);
        ProbeVerificationJson.AppendRaw(sb, ref first, "state", StateJson(observation.State));
        ProbeVerificationJson.AppendBool(sb, ref first, "isApplied", observation.IsApplied);
        ProbeVerificationJson.AppendFloat(sb, ref first, "prayerDurationAdditionFinal", observation.PrayerDurationAdditionFinal);
        ProbeVerificationJson.AppendBool(sb, ref first, "flagsRead", observation.FlagsRead);
        ProbeVerificationJson.AppendBool(sb, ref first, "revealFlag", observation.RevealFlag);
        ProbeVerificationJson.AppendBool(sb, ref first, "testFlag", observation.TestFlag);
        ProbeVerificationJson.AppendString(sb, ref first, "error", observation.Error);
        sb.Append('}');
        return sb.ToString();
    }

    private static string StateJson(RelicEffectState state)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        ProbeVerificationJson.AppendString(sb, ref first, "flagName", state.FlagName);
        ProbeVerificationJson.AppendInt(sb, ref first, "effectType", state.EffectType);
        ProbeVerificationJson.AppendString(sb, ref first, "abilityName", state.AbilityName);
        ProbeVerificationJson.AppendBool(sb, ref first, "limitTime", state.LimitTime);
        ProbeVerificationJson.AppendFloat(sb, ref first, "effectTime", state.EffectTime);
        ProbeVerificationJson.AppendBool(sb, ref first, "usePrayerDurationAddition", state.UsePrayerDurationAddition);
        ProbeVerificationJson.AppendBool(sb, ref first, "triggerOnlyOnce", state.TriggerOnlyOnce);
        ProbeVerificationJson.AppendBool(sb, ref first, "onlyWhenUsingPrayer", state.OnlyWhenUsingPrayer);
        ProbeVerificationJson.AppendInt(sb, ref first, "percentToExecute", state.PercentToExecute);
        ProbeVerificationJson.AppendFloat(sb, ref first, "pingTime", state.PingTime);
        ProbeVerificationJson.AppendFloat(sb, ref first, "timeToWait", state.TimeToWait);
        ProbeVerificationJson.AppendBool(sb, ref first, "useWhenCastingPrayer", state.UseWhenCastingPrayer);
        ProbeVerificationJson.AppendRaw(sb, ref first, "conditions", ConditionsJson(state.Conditions));
        ProbeVerificationJson.AppendRaw(sb, ref first, "stoppingConditions", ConditionsJson(state.StoppingConditions));
        ProbeVerificationJson.AppendString(sb, ref first, "activationFxSound", state.ActivationFxSound);
        sb.Append('}');
        return sb.ToString();
    }

    private static string ConditionsJson(List<RelicEffectCondition> conditions)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('[');
        for (int i = 0; i < conditions.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append('{');
            bool first = true;
            ProbeVerificationJson.AppendInt(sb, ref first, "type", conditions[i].Type);
            ProbeVerificationJson.AppendFloat(sb, ref first, "value", conditions[i].Value);
            sb.Append('}');
        }
        sb.Append(']');
        return sb.ToString();
    }
}
