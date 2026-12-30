using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using System;
using System.Collections.Generic;
using System.Text;

namespace Blasphemous.Framework.Stats.TestMod.RelicVerification;

/// <summary>
/// Game-independent boundary of the RE02 bell scenario. Live reads and the exact typed distance DTO
/// calls are supplied by an adapter; the session alone decides when a change may be requested.
/// </summary>
internal interface IRelicBellVerificationIO
{
    RelicBellObservation Observe();

    RelicVerificationOperationResult ApplyDistanceOverride(float baselineDistance, float targetDistance);

    RelicVerificationOperationResult RevertDistanceOverride();
}

internal sealed class RelicBellVerificationOutcome
{
    internal string Action = string.Empty;
    internal string Status = string.Empty;
    internal bool Match;
    internal string EvidenceLine = string.Empty;
    internal string ConsoleLine = string.Empty;
}

/// <summary>
/// Deterministic TestMod A state machine for the RE02 bell scenario. It controls only TestMod's own
/// distance override and its own dormant invalid-rule carrier. Bell-rule activation stays with the
/// production manual console commands; the session records operator-reported rule phases without
/// claiming that it verified production activation.
/// </summary>
internal sealed class RelicBellVerificationSession
{
    private readonly IRelicBellVerificationIO _io;
    private readonly string _owner;
    private readonly RelicMechanicsPatch _invalidPatch;
    private bool _distanceActive;
    private string _invalidDomain = string.Empty;
    private string _invalidDiagnostic = string.Empty;

    private RelicBellObservation? _baseline;
    private RelicBellObservation? _distancePatched;
    private RelicBellObservation? _distanceReverted;
    private RelicBellObservation? _rulesBaseline;
    private RelicBellObservation? _rulesPatched;
    private RelicBellObservation? _rulesReverted;
    private RelicBellObservation? _invalidObserved;

    internal RelicBellVerificationSession(
        IRelicBellVerificationIO io,
        string owner,
        RelicMechanicsPatch invalidPatch)
    {
        _io = io ?? throw new ArgumentNullException("io");
        _owner = owner ?? string.Empty;
        _invalidPatch = invalidPatch ?? throw new ArgumentNullException("invalidPatch");
        _invalidPatch.bellRules = new List<RelicBellRule>();
    }

    internal string Owner { get { return _owner; } }

    internal bool IsDistanceActive { get { return _distanceActive; } }

    internal string ArmedInvalidDomain { get { return _invalidDomain; } }

    /// <summary>
    /// True only after TestMod's two public registration calls returned. Existing public APIs expose
    /// no acceptance, ownership or activation query, so this is a call-return fact, not verification.
    /// </summary>
    internal bool RegistrationCallReturned { get; set; }

    internal RelicBellVerificationOutcome Status()
    {
        return ReadOnlyDistanceObservation("status");
    }

    internal RelicBellVerificationOutcome Observe()
    {
        return ReadOnlyDistanceObservation("observe");
    }

    internal RelicBellVerificationOutcome ApplyDistance()
    {
        if (_distanceActive)
        {
            RelicBellObservation current = SafeObserve();
            bool activeMatch = current.MatchesDistance(RelicBellScenarioCatalog.OverrideDistance);
            return BuildOutcome(
                "apply",
                activeMatch ? "ALREADY_ACTIVE_DISTANCE_OBSERVED" : "ALREADY_ACTIVE_DISTANCE_MISMATCH",
                Expect("distance-patched", RelicBellScenarioCatalog.OverrideDistance, NoRulesExpectation()),
                current,
                activeMatch,
                string.Empty,
                "No override was applied again; the already-active typed distance and game readbacks were observed only.");
        }

        RelicBellObservation baseline = SafeObserve();
        string? refusal = DistanceActivationRefusal(baseline);
        if (refusal != null)
        {
            return BuildOutcome(
                "apply",
                refusal,
                Expect("apply-refused-baseline", RelicBellScenarioCatalog.VanillaDistance, NoRulesExpectation()),
                baseline,
                false,
                string.Empty,
                "Activation refused before any game change; no override was applied. The gate requires an owned, equipped RE02, exactly one typed bell value and one live bell, readable fields and captured baseline distance 50 in both the fresh snapshot and the live component.");
        }

        _baseline = baseline;
        float capturedBaseline = baseline.LiveDistance!.Value;
        RelicVerificationOperationResult apply = SafeApply(capturedBaseline);
        _distanceActive = true;
        RelicBellObservation patched = SafeObserve();
        _distancePatched = patched;
        _distanceReverted = null;
        bool patchedMatch = patched.MatchesDistance(RelicBellScenarioCatalog.OverrideDistance);
        string status;
        if (!apply.Succeeded)
            status = patchedMatch ? "APPLY_CALL_FAILED_TARGET_OBSERVED" : "APPLY_CALL_FAILED";
        else
            status = patchedMatch ? "DISTANCE_OVERRIDE_TARGET_OBSERVED" : "DISTANCE_OVERRIDE_TARGET_MISMATCH";

        return BuildOutcome(
            "apply",
            status,
            Expect("distance-patched", RelicBellScenarioCatalog.OverrideDistance, NoRulesExpectation()),
            patched,
            patchedMatch,
            apply.Error,
            "Apply requested through public InventoryItemData.effectOverrides with exact IncorruptHandBellValues and SetValueToAllTargets. match covers the deterministic typed distance/readiness checks only; detection gameplay is not verified.");
    }

    internal RelicBellVerificationOutcome RevertDistance()
    {
        if (!_distanceActive)
        {
            RelicBellObservation live = SafeObserve();
            bool baselineMatch = live.MatchesDistance(RelicBellScenarioCatalog.VanillaDistance);
            return BuildOutcome(
                "revert",
                baselineMatch ? "ALREADY_BASELINE_DISTANCE" : "INACTIVE_DISTANCE_STATE_MISMATCH",
                Expect("distance-baseline", RelicBellScenarioCatalog.VanillaDistance, NoRulesExpectation()),
                live,
                baselineMatch,
                string.Empty,
                "No distance override is active in this harness; RevertValueToAllTargets was not called.");
        }

        RelicVerificationOperationResult result = SafeRevert();
        RelicBellObservation reverted = SafeObserve();
        float expectedDistance = CapturedBaselineDistance();
        bool restored = reverted.MatchesDistance(expectedDistance);
        if (result.Succeeded)
        {
            _distanceReverted = reverted;
            _distanceActive = false;
        }
        string status;
        if (!result.Succeeded)
            status = restored ? "REVERT_CALL_FAILED_BASELINE_OBSERVED" : "REVERT_CALL_FAILED";
        else
            status = restored ? "REVERTED_BASELINE_RESTORED" : "REVERTED_BASELINE_MISMATCH";

        return BuildOutcome(
            "revert",
            status,
            Expect("distance-reverted-baseline", expectedDistance, NoRulesExpectation()),
            reverted,
            restored,
            result.Error,
            "Revert requested through InventoryItemData.RevertValueToAllTargets. The expected distance is the captured baseline from the gated apply; only typed distance/readiness are compared, never timers or presentation readbacks.");
    }

    internal RelicBellVerificationOutcome Reset()
    {
        string previousInvalidDomain = _invalidDomain;
        DisarmInvalidCarrier();

        if (_distanceActive)
        {
            RelicVerificationOperationResult result = SafeRevert();
            RelicBellObservation reverted = SafeObserve();
            float expectedDistance = CapturedBaselineDistance();
            bool restored = reverted.MatchesDistance(expectedDistance);
            if (result.Succeeded)
            {
                _distanceReverted = reverted;
                _distanceActive = false;
            }
            string status;
            if (!result.Succeeded)
                status = restored ? "RESET_REVERT_CALL_FAILED_BASELINE_OBSERVED" : "RESET_REVERT_CALL_FAILED";
            else
                status = restored ? "RESET_REVERTED_BASELINE_RESTORED" : "RESET_REVERTED_BASELINE_MISMATCH";

            string note = (result.Succeeded
                ? "Reset requested a revert of the active distance override, disarmed the TestMod invalid-rule carrier and cleared local harness history. "
                : "Reset did not clear distance history because the revert call reported failure; harness state is retained so revert can be retried. The TestMod invalid-rule carrier was disarmed anyway. ")
                + "The harness cannot deactivate externally activated production bell-rule patches; run statspatch deactivate for the valid and invalid TestMod patch names if they were activated.";
            if (previousInvalidDomain.Length > 0)
                note += " Previous invalid-rule mode: " + previousInvalidDomain + ".";

            RelicBellVerificationOutcome outcome = BuildOutcome(
                "reset",
                status,
                Expect("reset-revert-expected-baseline", expectedDistance, NoRulesExpectation()),
                reverted,
                restored,
                result.Error,
                note);
            if (result.Succeeded) ClearDistanceAndRulesHistory();
            return outcome;
        }

        RelicBellObservation live = SafeObserve();
        bool baselineMatch = live.MatchesDistance(RelicBellScenarioCatalog.VanillaDistance);
        string inactiveStatus = baselineMatch ? "RESET_ALREADY_BASELINE" : "RESET_INACTIVE_DISTANCE_STATE_MISMATCH";
        RelicBellVerificationOutcome inactiveOutcome = BuildOutcome(
            "reset",
            inactiveStatus,
            Expect("distance-baseline", RelicBellScenarioCatalog.VanillaDistance, NoRulesExpectation()),
            live,
            baselineMatch,
            string.Empty,
            "No distance override is active in this harness; reset cleared local harness history and disarmed the TestMod invalid-rule carrier. Production bell-rule patches are never deactivated by the harness; use statspatch deactivate externally if needed.");
        ClearDistanceAndRulesHistory();
        return inactiveOutcome;
    }

    internal RelicBellVerificationOutcome RulesBaseline()
    {
        RelicBellObservation live = SafeObserve();
        _rulesBaseline = live;
        _rulesPatched = null;
        _rulesReverted = null;
        bool match = live.MatchesDistance(RelicBellScenarioCatalog.VanillaDistance);
        string note = "Read-only observation recorded as the rules baseline; nothing was activated. The operator must externally run statspatch activate "
            + RelicBellScenarioCatalog.ValidPatchName + " after this observation.";
        if (_distanceActive)
            note += " The distance override is still active in this harness; the rules scenario expects the vanilla distance 50.";
        return BuildOutcome(
            "rules-baseline",
            match ? "RULES_BASELINE_OBSERVED" : "RULES_BASELINE_DISTANCE_MISMATCH",
            RulesExpectation("rules-baseline", false, string.Empty,
                "Operator must activate " + RelicBellScenarioCatalog.ValidPatchName + " externally after this read-only baseline for distance 50."),
            live,
            match,
            string.Empty,
            note);
    }

    internal RelicBellVerificationOutcome RulesActive()
    {
        RelicBellObservation live = SafeObserve();
        _rulesPatched = live;
        bool distanceMatch = live.MatchesDistance(RelicBellScenarioCatalog.VanillaDistance);
        bool hasBaseline = _rulesBaseline != null;
        bool baselineMatch = _rulesBaseline != null && _rulesBaseline.MatchesDistance(RelicBellScenarioCatalog.VanillaDistance);
        bool match = baselineMatch && distanceMatch;
        string status;
        if (!hasBaseline)
            status = "RULES_ACTIVE_WITHOUT_BASELINE_OBSERVATION";
        else if (!baselineMatch)
            status = "RULES_ACTIVE_BASELINE_OBSERVATION_MISMATCH";
        else if (!distanceMatch)
            status = "RULES_ACTIVE_DISTANCE_MISMATCH";
        else
            status = "RULES_ACTIVE_OBSERVED_ACTIVATION_UNVERIFIED";

        return BuildOutcome(
            "rules-active",
            status,
            RulesExpectation("rules-active-operator-reported", true, string.Empty,
                "Operator-reported activation of " + RelicBellScenarioCatalog.ValidPatchName + "; the harness cannot read or verify production activation, ownership, or the immutable plan."),
            live,
            match,
            string.Empty,
            "Read-only observation recorded after the operator's external statspatch activate command. ruleActivationVerified=false: only actual game readbacks and the deterministic baseline-distance invariant are recorded; cadence, warning timing and effective levels require player observation and raw log correlation.");
    }

    internal RelicBellVerificationOutcome RulesReverted()
    {
        RelicBellObservation live = SafeObserve();
        _rulesReverted = live;
        bool distanceMatch = live.MatchesDistance(RelicBellScenarioCatalog.VanillaDistance);
        bool hasPair = _rulesBaseline != null && _rulesPatched != null;
        bool baselineMatch = _rulesBaseline != null && _rulesBaseline.MatchesDistance(RelicBellScenarioCatalog.VanillaDistance);
        bool patchedMatch = _rulesPatched != null && _rulesPatched.MatchesDistance(RelicBellScenarioCatalog.VanillaDistance);
        bool match = baselineMatch && patchedMatch && distanceMatch;
        string status;
        if (!hasPair)
            status = "RULES_REVERTED_WITHOUT_BASELINE_PATCHED_PAIR";
        else if (!baselineMatch)
            status = "RULES_REVERTED_BASELINE_OBSERVATION_MISMATCH";
        else if (!patchedMatch)
            status = "RULES_REVERTED_PATCHED_OBSERVATION_MISMATCH";
        else if (!distanceMatch)
            status = "RULES_REVERTED_DISTANCE_MISMATCH";
        else
            status = "RULES_REVERTED_OBSERVED_DEACTIVATION_UNVERIFIED";

        return BuildOutcome(
            "rules-reverted",
            status,
            RulesExpectation("rules-reverted-operator-reported", true, string.Empty,
                "Operator-reported deactivation of " + RelicBellScenarioCatalog.ValidPatchName + "; the harness cannot read or verify production deactivation or binding removal."),
            live,
            match,
            string.Empty,
            "Read-only observation recorded after the operator's external statspatch deactivate command. ruleDeactivationVerified=false. The game's elapsed timers, stored intensity and presentation caches are not reset by the harness or production; only the actual current fields are reported.");
    }

    internal RelicBellVerificationOutcome ArmInvalidRule(string domain)
    {
        string normalized = (domain ?? string.Empty).Trim().ToLowerInvariant();
        RelicBellRule rule;
        string diagnostic;
        if (!RelicBellScenarioCatalog.TryBuildInvalidRule(normalized, out rule)
            || !RelicBellScenarioCatalog.TryBuildInvalidDiagnostic(normalized, out diagnostic))
        {
            RelicBellObservation current = SafeObserve();
            return BuildOutcome(
                "arm-invalid",
                "UNKNOWN_INVALID_DOMAIN",
                Expect("invalid-arm-refused", null, NoRulesExpectation()),
                current,
                false,
                "UnknownInvalidDomain",
                "The TestMod invalid-rule carrier was not changed. Supported modes: "
                + string.Join(", ", RelicBellScenarioCatalog.GetInvalidModes()) + ".");
        }

        _invalidPatch.bellRules = new List<RelicBellRule> { rule };
        _invalidDomain = normalized;
        _invalidDiagnostic = diagnostic;
        _invalidObserved = null;
        RelicBellObservation actual = SafeObserve();
        return BuildOutcome(
            "arm-invalid",
            "INVALID_RULES_ARMED_NOT_ACTIVATED",
            RulesExpectation("invalid-rule-armed-in-memory", false, diagnostic,
                "In-memory invalid rule is armed only; the harness has not activated it. Externally run statspatch activate "
                + RelicBellScenarioCatalog.InvalidPatchName + " and copy the raw production diagnostic."),
            actual,
            false,
            string.Empty,
            "Only the TestMod-owned in-memory invalid carrier DTO was changed, and it produces no claim because the rule is invalid. No production default, asset, save or valid scenario rule was changed. Activation and diagnostic readback remain external.");
    }

    internal RelicBellVerificationOutcome ClearInvalidRule()
    {
        DisarmInvalidCarrier();
        RelicBellObservation actual = SafeObserve();
        return BuildOutcome(
            "clear-invalid",
            "INVALID_RULES_CLEARED_IN_MEMORY",
            RulesExpectation("invalid-rule-cleared-in-memory", false, string.Empty,
                "The TestMod invalid carrier now has no bell rules. If it was activated externally, run statspatch deactivate "
                + RelicBellScenarioCatalog.InvalidPatchName + " to clear its manual activation state."),
            actual,
            false,
            string.Empty,
            "The TestMod-owned invalid carrier rules were replaced with an empty in-memory list. Registration is process-lifetime and has no unregister API; external deactivation remains the operator's responsibility.");
    }

    internal RelicBellVerificationOutcome InvalidObserve()
    {
        RelicBellObservation actual = SafeObserve();
        if (_invalidDomain.Length == 0)
        {
            return BuildOutcome(
                "invalid-observe",
                "INVALID_OBSERVE_WITHOUT_ARMED_RULE",
                RulesExpectation("invalid-rule-not-armed", true, string.Empty,
                    "No invalid rule is armed in this harness; run arm-invalid <mode> and activate the invalid carrier externally first."),
                actual,
                false,
                string.Empty,
                "Read-only observation only; no activation or diagnostic happened.");
        }

        _invalidObserved = actual;
        bool distanceMatch = actual.MatchesDistance(RelicBellScenarioCatalog.VanillaDistance);
        return BuildOutcome(
            "invalid-observe",
            distanceMatch
                ? "INVALID_OBSERVE_DISTANCE_UNCHANGED_DIAGNOSTIC_OPERATOR_CHECK"
                : "INVALID_OBSERVE_DISTANCE_MISMATCH_DIAGNOSTIC_OPERATOR_CHECK",
            RulesExpectation("invalid-rule-operator-reported-active", true, _invalidDiagnostic,
                "Operator-reported activation of " + RelicBellScenarioCatalog.InvalidPatchName + "; production activation and raw diagnostics are not read or verified by the harness."),
            actual,
            distanceMatch,
            string.Empty,
            "Actual game fields were read after the operator's external invalid-patch activation. match covers only the unchanged baseline-distance check; it does not prove rejection. Copy the raw BepInEx production diagnostic and externally deactivate the invalid carrier afterward.");
    }

    private RelicBellVerificationOutcome ReadOnlyDistanceObservation(string action)
    {
        RelicBellObservation current = SafeObserve();
        if (_distanceActive)
        {
            bool patchedMatch = current.MatchesDistance(RelicBellScenarioCatalog.OverrideDistance);
            string status = action == "status"
                ? (patchedMatch ? "ACTIVE_DISTANCE_OBSERVED" : "ACTIVE_DISTANCE_MISMATCH")
                : (patchedMatch ? "DISTANCE_PATCHED_OBSERVED" : "DISTANCE_PATCHED_MISMATCH");
            return BuildOutcome(
                action,
                status,
                Expect("distance-patched", RelicBellScenarioCatalog.OverrideDistance, NoRulesExpectation()),
                current,
                patchedMatch,
                string.Empty,
                "Read-only observation; no game change was requested. Dynamic timer and intensity fields are point-in-time readbacks only, not gameplay acceptance.");
        }

        bool baselineMatch = current.MatchesDistance(RelicBellScenarioCatalog.VanillaDistance);
        string inactiveStatus = action == "status"
            ? (baselineMatch ? "INACTIVE_BASELINE_DISTANCE_OBSERVED" : "INACTIVE_BASELINE_DISTANCE_MISMATCH")
            : (baselineMatch ? "BASELINE_DISTANCE_OBSERVED" : "BASELINE_DISTANCE_MISMATCH");
        return BuildOutcome(
            action,
            inactiveStatus,
            Expect("distance-baseline", RelicBellScenarioCatalog.VanillaDistance, NoRulesExpectation()),
            current,
            baselineMatch,
            string.Empty,
            "Read-only observation; no game change was requested. Dynamic timer and intensity fields are point-in-time readbacks only, not gameplay acceptance.");
    }

    private static string? DistanceActivationRefusal(RelicBellObservation observation)
    {
        if (!string.IsNullOrEmpty(observation.Error)) return "APPLY_REFUSED_OBSERVATION_ERROR";
        if (!observation.InventoryReady) return "APPLY_REFUSED_INVENTORY_UNAVAILABLE";
        if (!observation.Owned) return "APPLY_REFUSED_NOT_OWNED";
        if (!observation.Equipped) return "APPLY_REFUSED_NOT_EQUIPPED";
        if (!observation.SnapshotCaptured) return "APPLY_REFUSED_SNAPSHOT_UNAVAILABLE";
        if (observation.BellValueCount != 1) return "APPLY_REFUSED_BELL_VALUE_COUNT";
        if (observation.LiveBellCount != 1) return "APPLY_REFUSED_LIVE_BELL_COUNT";
        if (!string.IsNullOrEmpty(observation.LiveFieldsError)) return "APPLY_REFUSED_LIVE_FIELDS_UNREADABLE";
        if (!observation.LiveFieldsRead) return "APPLY_REFUSED_LIVE_FIELDS_UNREADABLE";
        if (!observation.SnapshotDistance.HasValue || !observation.LiveDistance.HasValue)
            return "APPLY_REFUSED_DISTANCE_UNREADABLE";
        if (observation.SnapshotDistance.Value != RelicBellScenarioCatalog.VanillaDistance
            || observation.LiveDistance.Value != RelicBellScenarioCatalog.VanillaDistance)
            return "APPLY_REFUSED_DISTANCE_NOT_BASELINE";
        return null;
    }

    private static string NoRulesExpectation()
    {
        return "none; the harness did not activate or deactivate production bell rules";
    }

    private static RelicBellExpectation Expect(
        string phase,
        float? distance,
        string ruleExpectation)
    {
        return new RelicBellExpectation
        {
            Phase = phase,
            InteractionDistance = distance,
            RuleExpectation = ruleExpectation,
            OperatorReportedPhase = false,
            ExpectedDiagnostic = string.Empty,
        };
    }

    private static RelicBellExpectation RulesExpectation(
        string phase,
        bool operatorReported,
        string expectedDiagnostic,
        string ruleExpectation)
    {
        return new RelicBellExpectation
        {
            Phase = phase,
            InteractionDistance = RelicBellScenarioCatalog.VanillaDistance,
            RuleExpectation = ruleExpectation,
            OperatorReportedPhase = operatorReported,
            ExpectedDiagnostic = expectedDiagnostic ?? string.Empty,
        };
    }

    private float CapturedBaselineDistance()
    {
        if (_baseline != null && _baseline.LiveDistance.HasValue)
            return _baseline.LiveDistance.Value;
        return RelicBellScenarioCatalog.VanillaDistance;
    }

    private void DisarmInvalidCarrier()
    {
        _invalidPatch.bellRules = new List<RelicBellRule>();
        _invalidDomain = string.Empty;
        _invalidDiagnostic = string.Empty;
        _invalidObserved = null;
    }

    private void ClearDistanceAndRulesHistory()
    {
        _baseline = null;
        _distancePatched = null;
        _distanceReverted = null;
        _rulesBaseline = null;
        _rulesPatched = null;
        _rulesReverted = null;
    }

    private RelicBellObservation SafeObserve()
    {
        try
        {
            RelicBellObservation? observation = _io.Observe();
            if (observation == null) return new RelicBellObservation { Error = "MissingObservation" };
            return observation;
        }
        catch (Exception ex)
        {
            return new RelicBellObservation { Error = Describe(ex) };
        }
    }

    private RelicVerificationOperationResult SafeApply(float baselineDistance)
    {
        try
        {
            return _io.ApplyDistanceOverride(baselineDistance, RelicBellScenarioCatalog.OverrideDistance)
                ?? RelicVerificationOperationResult.Failed("MissingApplyResult");
        }
        catch (Exception ex)
        {
            return RelicVerificationOperationResult.Failed(Describe(ex));
        }
    }

    private RelicVerificationOperationResult SafeRevert()
    {
        try
        {
            return _io.RevertDistanceOverride()
                ?? RelicVerificationOperationResult.Failed("MissingRevertResult");
        }
        catch (Exception ex)
        {
            return RelicVerificationOperationResult.Failed(Describe(ex));
        }
    }

    private static string Describe(Exception ex)
    {
        return ex.GetType().Name + ":" + (ex.Message ?? string.Empty);
    }

    private RelicBellVerificationOutcome BuildOutcome(
        string action,
        string status,
        RelicBellExpectation expectation,
        RelicBellObservation actual,
        bool match,
        string operationError,
        string note)
    {
        string evidenceLine = BuildEvidenceLine(
            _owner,
            action,
            status,
            expectation,
            actual,
            match,
            operationError,
            note);
        string consoleLine = "[statstest] relicbell " + action + ": " + status
            + " gameplayEffectVerified=false classification=" + RelicBellScenarioCatalog.Classification
            + "; JSON=" + RelicBellScenarioCatalog.Marker + " BepInEx log";
        return new RelicBellVerificationOutcome
        {
            Action = action,
            Status = status,
            Match = match,
            EvidenceLine = evidenceLine,
            ConsoleLine = consoleLine,
        };
    }

    private string BuildEvidenceLine(
        string owner,
        string action,
        string status,
        RelicBellExpectation expectation,
        RelicBellObservation actual,
        bool match,
        string operationError,
        string note)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(RelicBellScenarioCatalog.Marker);
        sb.Append('{');
        bool first = true;
        RelicVerificationJson.AppendString(sb, ref first, "schema", RelicBellScenarioCatalog.Schema);
        RelicVerificationJson.AppendString(sb, ref first, "owner", owner ?? string.Empty);
        RelicVerificationJson.AppendString(sb, ref first, "scenario", RelicBellScenarioCatalog.ScenarioId);
        RelicVerificationJson.AppendString(sb, ref first, "relicId", RelicBellScenarioCatalog.RelicId);
        RelicVerificationJson.AppendString(sb, ref first, "action", action);
        RelicVerificationJson.AppendString(sb, ref first, "status", status);
        RelicVerificationJson.AppendString(sb, ref first, "classification", RelicBellScenarioCatalog.Classification);
        RelicVerificationJson.AppendString(sb, ref first, "claimScope", RelicBellScenarioCatalog.ClaimScope);
        RelicVerificationJson.AppendBool(sb, ref first, "gameplayEffectVerified", false);
        RelicVerificationJson.AppendBool(sb, ref first, "ruleActivationVerified", false);
        RelicVerificationJson.AppendBool(sb, ref first, "ruleDeactivationVerified", false);
        RelicVerificationJson.AppendBool(sb, ref first, "rulePlanReadbackByHarness", false);
        RelicVerificationJson.AppendBool(sb, ref first, "diagnosticReadbackByHarness", false);
        RelicVerificationJson.AppendBool(sb, ref first, "harnessControlsRuleActivation", false);
        RelicVerificationJson.AppendBool(sb, ref first, "distanceOverrideActive", _distanceActive);
        RelicVerificationJson.AppendBool(sb, ref first, "invalidRuleArmed", _invalidDomain.Length > 0);
        RelicVerificationJson.AppendString(sb, ref first, "invalidRuleDomain", _invalidDomain);
        RelicVerificationJson.AppendBool(sb, ref first, "match", match);
        RelicVerificationJson.AppendString(sb, ref first, "matchMeaning",
            "deterministic harness invariant only (typed distance and readiness); never gameplay, rule-activation or diagnostic verification");
        RelicVerificationJson.AppendRaw(sb, ref first, "expected", RelicBellJson.BuildExpectationJson(expectation));
        RelicVerificationJson.AppendRaw(sb, ref first, "actual", RelicBellJson.BuildObservationJson(actual));
        RelicVerificationJson.AppendRaw(sb, ref first, "distanceBaseline", RelicBellJson.BuildObservationJson(_baseline));
        RelicVerificationJson.AppendRaw(sb, ref first, "distancePatched", RelicBellJson.BuildObservationJson(_distancePatched));
        RelicVerificationJson.AppendRaw(sb, ref first, "distanceReverted", RelicBellJson.BuildObservationJson(_distanceReverted));
        RelicVerificationJson.AppendRaw(sb, ref first, "rulesBaseline", RelicBellJson.BuildObservationJson(_rulesBaseline));
        RelicVerificationJson.AppendRaw(sb, ref first, "rulesPatched", RelicBellJson.BuildObservationJson(_rulesPatched));
        RelicVerificationJson.AppendRaw(sb, ref first, "rulesReverted", RelicBellJson.BuildObservationJson(_rulesReverted));
        RelicVerificationJson.AppendRaw(sb, ref first, "invalidRuleObserved", RelicBellJson.BuildObservationJson(_invalidObserved));
        RelicVerificationJson.AppendRaw(sb, ref first, "ruleTarget", RelicBellJson.BuildRuleTargetJson());
        RelicVerificationJson.AppendString(sb, ref first, "operationError", operationError ?? string.Empty);
        RelicVerificationJson.AppendString(sb, ref first, "note", note ?? string.Empty);
        sb.Append('}');
        return sb.ToString();
    }
}

internal sealed class RelicBellCommandResult
{
    internal List<string> DetailLines = new List<string>();
    internal string? EvidenceLine;
    internal string? ConsoleLine;
}

/// <summary>
/// Pure argument router for <c>statstest relicbell</c>. Like the existing relic subcommand handler,
/// the handler's argument array starts with the subcommand name at index zero: [relicbell, action,
/// mode]. The console partial only forwards the result to the existing bounded CommandOutput; every
/// branch here is directly testable without a plugin.
/// </summary>
internal static class RelicBellCommand
{
    internal static RelicBellCommandResult Execute(
        string[]? parameters,
        RelicBellVerificationSession session)
    {
        if (session == null) throw new ArgumentNullException("session");
        RelicBellCommandResult result = new RelicBellCommandResult();
        string action = parameters != null && parameters.Length > 1
            ? (parameters[1] ?? string.Empty).Trim().ToLowerInvariant()
            : "help";

        if (action.Length == 0 || action == "help")
        {
            AddHelp(result);
            return result;
        }
        if (action == "catalog")
        {
            result.EvidenceLine = RelicBellJson.BuildCatalogLine(session.Owner, session.RegistrationCallReturned);
            result.ConsoleLine = "[statstest] relicbell catalog: scenario=" + RelicBellScenarioCatalog.ScenarioId
                + " gameplayEffectVerified=false classification=" + RelicBellScenarioCatalog.Classification
                + "; JSON=" + RelicBellScenarioCatalog.Marker + " BepInEx log";
            return result;
        }

        RelicBellVerificationOutcome outcome;
        switch (action)
        {
            case "status":
                outcome = session.Status();
                break;
            case "observe":
                outcome = session.Observe();
                break;
            case "apply":
                outcome = session.ApplyDistance();
                break;
            case "revert":
                outcome = session.RevertDistance();
                break;
            case "reset":
                outcome = session.Reset();
                break;
            case "rules-baseline":
                outcome = session.RulesBaseline();
                break;
            case "rules-active":
                outcome = session.RulesActive();
                break;
            case "rules-reverted":
                outcome = session.RulesReverted();
                break;
            case "arm-invalid":
                outcome = session.ArmInvalidRule(parameters != null && parameters.Length > 2 ? parameters[2] : string.Empty);
                break;
            case "clear-invalid":
                outcome = session.ClearInvalidRule();
                break;
            case "invalid-observe":
                outcome = session.InvalidObserve();
                break;
            default:
                string message = "[statstest] relicbell: unknown action '" + action + "'; use help or catalog. gameplayEffectVerified=false classification="
                    + RelicBellScenarioCatalog.Classification;
                result.DetailLines.Add(message);
                result.ConsoleLine = message;
                return result;
        }

        result.EvidenceLine = outcome.EvidenceLine;
        result.ConsoleLine = outcome.ConsoleLine;
        return result;
    }

    private static void AddHelp(RelicBellCommandResult result)
    {
        result.DetailLines.Add("RE02 IncorruptHandBell verification harness (TestMod A only; NOT a gameplay pass; gameplayEffectVerified=false; classification=" + RelicBellScenarioCatalog.Classification + "):");
        result.DetailLines.Add("  statstest relicbell catalog                 - static targets, raw player-observation steps and public API gaps; no game read or mutation");
        result.DetailLines.Add("  statstest relicbell status | observe        - read-only game readbacks and harness history; deterministic match only checks typed distance/readiness");
        result.DetailLines.Add("  statstest relicbell apply                   - gate on owned/equipped RE02 and vanilla distance 50; request exact typed interactionDistance=20 through public InventoryItemData");
        result.DetailLines.Add("  statstest relicbell revert                  - call RevertValueToAllTargets and compare observed distance with the captured baseline");
        result.DetailLines.Add("  statstest relicbell reset                   - revert distance when active, disarm the invalid-rule carrier and clear local history; never deactivates production rules");
        result.DetailLines.Add("  statstest relicbell rules-baseline          - read-only baseline for rules at vanilla distance 50; then externally run statspatch activate " + RelicBellScenarioCatalog.ValidPatchName);
        result.DetailLines.Add("  statstest relicbell rules-active            - record actual readbacks after operator-reported external activation (activation unverified)");
        result.DetailLines.Add("  statstest relicbell rules-reverted          - record actual readbacks after operator-reported external deactivation (deactivation unverified)");
        result.DetailLines.Add("  statstest relicbell arm-invalid <mode>      - arm TestMod-only invalid carrier in memory; modes: " + string.Join(" | ", RelicBellScenarioCatalog.GetInvalidModes()) + "; then externally statspatch activate " + RelicBellScenarioCatalog.InvalidPatchName);
        result.DetailLines.Add("  statstest relicbell invalid-observe         - read-only actual game readbacks after operator-reported invalid activation; raw diagnostic must be copied by the player");
        result.DetailLines.Add("  statstest relicbell clear-invalid           - remove rules from the TestMod invalid carrier; externally deactivate it if activated");
        result.DetailLines.Add("Rule activation, production plan values and raw BepInEx diagnostics are not readable through existing public production APIs. See catalog/runbook for explicit player-observation steps.");
        result.ConsoleLine = "[statstest] relicbell help: gameplayEffectVerified=false classification=" + RelicBellScenarioCatalog.Classification
            + "; use `statstest relicbell catalog` and see BepInEx log for actions.";
    }
}
