using System;
using System.Collections.Generic;
using System.Linq;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Relics;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using Blasphemous.Framework.Stats.TestMod.RelicVerification;
using Blasphemous.Framework.Stats.Tests;
using Framework.Inventory;
using Newtonsoft.Json.Linq;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests.TestMod;

/// <summary>
/// Deterministic coverage for the TestMod A RE02 bell harness. These tests use plain-data adapters
/// and the same linked session/model source compiled into TestMod. They never instantiate a BepInEx
/// plugin, load Unity, or claim a gameplay pass.
/// </summary>
[Collection("VanillaItemEffectRegistry")]
public class RelicBellHarnessTests
{
    private const string Marker = RelicBellScenarioCatalog.Marker;
    private const string Owner = "TestOwner";

    [Fact]
    public void StatusReadsBaselineWithoutMutationAndCarriesHonestFlagsAndReadbacks()
    {
        var (session, io) = Create();

        RelicBellVerificationOutcome outcome = session.Status();

        Assert.Equal("INACTIVE_BASELINE_DISTANCE_OBSERVED", outcome.Status);
        Assert.True(outcome.Match);
        Assert.Equal(0, io.ApplyCalls);
        Assert.Equal(0, io.RevertCalls);
        Assert.False(session.IsDistanceActive);
        JObject evidence = Parse(outcome.EvidenceLine);
        AssertCommonEvidence(evidence, "status", "INACTIVE_BASELINE_DISTANCE_OBSERVED", true);
        AssertObservation((JObject)evidence["actual"]!, 50f, 4, 1.5f, 0.25f, 1.25f, 2, true);
        Assert.Equal("distance-baseline", (string?)evidence["expected"]!["phase"]);
        Assert.False((bool)evidence["expected"]!["operatorReportedPhase"]!);
        Assert.Equal(JTokenType.Null, evidence["distanceBaseline"]!.Type);
        Assert.DoesNotContain("\n", outcome.EvidenceLine);
        Assert.Contains("gameplayEffectVerified=false", outcome.ConsoleLine);
        Assert.Contains("classification=" + RelicBellScenarioCatalog.Classification, outcome.ConsoleLine);
        Assert.Contains(Marker, outcome.ConsoleLine);
    }

    [Fact]
    public void TypedDistanceLifecycleRecordsBaselinePatchedAndRevertedAndBlocksDuplicateApply()
    {
        var (session, io) = Create();

        session.Status();
        RelicBellVerificationOutcome applied = session.ApplyDistance();

        Assert.Equal("DISTANCE_OVERRIDE_TARGET_OBSERVED", applied.Status);
        Assert.True(applied.Match);
        Assert.True(session.IsDistanceActive);
        Assert.Equal(1, io.ApplyCalls);
        Assert.Equal(50f, io.LastAppliedBaseline);
        Assert.Equal(20f, io.LastAppliedTarget);
        JObject patched = Parse(applied.EvidenceLine);
        AssertCommonEvidence(patched, "apply", "DISTANCE_OVERRIDE_TARGET_OBSERVED", true);
        Assert.True((bool)patched["distanceOverrideActive"]!);
        AssertObservation((JObject)patched["actual"]!, 20f, 4, 1.5f, 0.25f, 1.25f, 2, true);
        AssertObservation((JObject)patched["distanceBaseline"]!, 50f, 4, 1.5f, 0.25f, 1.25f, 2, true);
        Assert.Equal(20f, Number(patched["expected"]!["interactionDistance"]));

        RelicBellVerificationOutcome duplicate = session.ApplyDistance();
        Assert.Equal("ALREADY_ACTIVE_DISTANCE_OBSERVED", duplicate.Status);
        Assert.True(duplicate.Match);
        Assert.Equal(1, io.ApplyCalls);

        RelicBellVerificationOutcome reverted = session.RevertDistance();

        Assert.Equal("REVERTED_BASELINE_RESTORED", reverted.Status);
        Assert.True(reverted.Match);
        Assert.False(session.IsDistanceActive);
        Assert.Equal(1, io.RevertCalls);
        JObject restored = Parse(reverted.EvidenceLine);
        AssertCommonEvidence(restored, "revert", "REVERTED_BASELINE_RESTORED", true);
        Assert.False((bool)restored["distanceOverrideActive"]!);
        AssertObservation((JObject)restored["actual"]!, 50f, 4, 1.5f, 0.25f, 1.25f, 2, true);
        AssertObservation((JObject)restored["distancePatched"]!, 20f, 4, 1.5f, 0.25f, 1.25f, 2, true);
        Assert.Equal(50f, Number(restored["expected"]!["interactionDistance"]));

        RelicBellVerificationOutcome alreadyBaseline = session.RevertDistance();
        Assert.Equal("ALREADY_BASELINE_DISTANCE", alreadyBaseline.Status);
        Assert.True(alreadyBaseline.Match);
        Assert.Equal(1, io.RevertCalls);
        Assert.Equal("BASELINE_DISTANCE_OBSERVED", session.Observe().Status);
    }

    [Fact]
    public void ApplyFailureStillRetainsAnActiveOverrideForAnExplicitRevert()
    {
        var (session, io) = Create();
        io.ApplySucceeds = false;

        RelicBellVerificationOutcome applied = session.ApplyDistance();

        Assert.Equal("APPLY_CALL_FAILED", applied.Status);
        Assert.False(applied.Match);
        Assert.True(session.IsDistanceActive);
        JObject evidence = Parse(applied.EvidenceLine);
        Assert.Equal("ApplyInjected", (string?)evidence["operationError"]);
        AssertObservation((JObject)evidence["actual"]!, 50f, 4, 1.5f, 0.25f, 1.25f, 2, true);

        RelicBellVerificationOutcome reverted = session.RevertDistance();
        Assert.Equal("REVERTED_BASELINE_RESTORED", reverted.Status);
        Assert.True(reverted.Match);
        Assert.False(session.IsDistanceActive);
        Assert.Equal(1, io.RevertCalls);
    }

    [Fact]
    public void AppliedTargetMismatchIsReportedAsNonMatchAndStillRevertsToCapturedBaseline()
    {
        var (session, io) = Create();
        io.AppliedDistance = 21f;

        RelicBellVerificationOutcome applied = session.ApplyDistance();

        Assert.Equal("DISTANCE_OVERRIDE_TARGET_MISMATCH", applied.Status);
        Assert.False(applied.Match);
        Assert.True(session.IsDistanceActive);
        AssertObservation((JObject)Parse(applied.EvidenceLine)["actual"]!, 21f, 4, 1.5f, 0.25f, 1.25f, 2, true);

        io.AppliedDistance = null;
        RelicBellVerificationOutcome reverted = session.RevertDistance();
        Assert.Equal("REVERTED_BASELINE_RESTORED", reverted.Status);
        Assert.True(reverted.Match);
        Assert.False(session.IsDistanceActive);
    }

    [Fact]
    public void RevertFailureRetainsActiveStateAndResetCanRetryBeforeClearingHistory()
    {
        var (session, io) = Create();
        Assert.Equal("DISTANCE_OVERRIDE_TARGET_OBSERVED", session.ApplyDistance().Status);
        io.RevertSucceeds = false;

        RelicBellVerificationOutcome failed = session.RevertDistance();

        Assert.Equal("REVERT_CALL_FAILED", failed.Status);
        Assert.False(failed.Match);
        Assert.True(session.IsDistanceActive);
        JObject failedEvidence = Parse(failed.EvidenceLine);
        Assert.Equal("RevertInjected", (string?)failedEvidence["operationError"]);
        Assert.Equal(JTokenType.Null, failedEvidence["distanceReverted"]!.Type);
        Assert.Equal("INVALID_RULES_ARMED_NOT_ACTIVATED", session.ArmInvalidRule("interval").Status);
        Assert.Single(InvalidCarrier(session).bellRules);

        io.RevertSucceeds = true;
        RelicBellVerificationOutcome reset = session.Reset();

        Assert.Equal("RESET_REVERTED_BASELINE_RESTORED", reset.Status);
        Assert.True(reset.Match);
        Assert.False(session.IsDistanceActive);
        Assert.Equal(2, io.RevertCalls);
        Assert.Empty(InvalidCarrier(session).bellRules);
        Assert.Equal(string.Empty, session.ArmedInvalidDomain);

        RelicBellVerificationOutcome afterReset = session.RevertDistance();
        JObject afterEvidence = Parse(afterReset.EvidenceLine);
        Assert.Equal("ALREADY_BASELINE_DISTANCE", afterReset.Status);
        Assert.Equal(JTokenType.Null, afterEvidence["distanceBaseline"]!.Type);
        Assert.Equal(JTokenType.Null, afterEvidence["distancePatched"]!.Type);
        Assert.Equal(JTokenType.Null, afterEvidence["distanceReverted"]!.Type);
    }

    [Fact]
    public void ResetWhileInactiveDisarmsOnlyTheTestModCarrierAndNeverDeactivatesRules()
    {
        var (session, io) = Create();
        session.Observe();
        session.ArmInvalidRule("warning");
        Assert.Single(InvalidCarrier(session).bellRules);

        RelicBellVerificationOutcome reset = session.Reset();

        Assert.Equal("RESET_ALREADY_BASELINE", reset.Status);
        Assert.True(reset.Match);
        Assert.Equal(0, io.ApplyCalls);
        Assert.Equal(0, io.RevertCalls);
        Assert.Empty(InvalidCarrier(session).bellRules);
        Assert.Equal(string.Empty, session.ArmedInvalidDomain);
        RelicBellVerificationOutcome afterReset = session.Observe();
        JObject evidence = Parse(afterReset.EvidenceLine);
        Assert.Equal(JTokenType.Null, evidence["distanceBaseline"]!.Type);
        Assert.Equal(JTokenType.Null, evidence["rulesBaseline"]!.Type);
        Assert.Equal(JTokenType.Null, evidence["invalidRuleObserved"]!.Type);
    }

    public static IEnumerable<object[]> DistanceGateFailures()
    {
        yield return new object[] { "inventory", "APPLY_REFUSED_INVENTORY_UNAVAILABLE" };
        yield return new object[] { "observation-error", "APPLY_REFUSED_OBSERVATION_ERROR" };
        yield return new object[] { "not-owned", "APPLY_REFUSED_NOT_OWNED" };
        yield return new object[] { "not-equipped", "APPLY_REFUSED_NOT_EQUIPPED" };
        yield return new object[] { "no-snapshot", "APPLY_REFUSED_SNAPSHOT_UNAVAILABLE" };
        yield return new object[] { "no-bell-values", "APPLY_REFUSED_BELL_VALUE_COUNT" };
        yield return new object[] { "two-bell-values", "APPLY_REFUSED_BELL_VALUE_COUNT" };
        yield return new object[] { "no-live-bells", "APPLY_REFUSED_LIVE_BELL_COUNT" };
        yield return new object[] { "two-live-bells", "APPLY_REFUSED_LIVE_BELL_COUNT" };
        yield return new object[] { "live-fields-error", "APPLY_REFUSED_LIVE_FIELDS_UNREADABLE" };
        yield return new object[] { "live-fields-unread", "APPLY_REFUSED_LIVE_FIELDS_UNREADABLE" };
        yield return new object[] { "snapshot-distance-missing", "APPLY_REFUSED_DISTANCE_UNREADABLE" };
        yield return new object[] { "live-distance-missing", "APPLY_REFUSED_DISTANCE_UNREADABLE" };
        yield return new object[] { "snapshot-not-vanilla", "APPLY_REFUSED_DISTANCE_NOT_BASELINE" };
        yield return new object[] { "live-not-vanilla", "APPLY_REFUSED_DISTANCE_NOT_BASELINE" };
    }

    [Theory]
    [MemberData(nameof(DistanceGateFailures))]
    public void DistanceApplyGateRefusesEveryIncompleteOrNonBaselineObservation(string defect, string expectedStatus)
    {
        var (session, io) = Create();
        ApplyGateDefect(io.Current, defect);

        RelicBellVerificationOutcome outcome = session.ApplyDistance();

        Assert.Equal(expectedStatus, outcome.Status);
        Assert.False(outcome.Match);
        Assert.False(session.IsDistanceActive);
        Assert.Equal(0, io.ApplyCalls);
        Assert.Equal(0, io.RevertCalls);
        JObject evidence = Parse(outcome.EvidenceLine);
        AssertCommonEvidence(evidence, "apply", expectedStatus, false);
        Assert.Equal("apply-refused-baseline", (string?)evidence["expected"]!["phase"]);
        Assert.Equal(JTokenType.Null, evidence["distanceBaseline"]!.Type);
        Assert.Equal(JTokenType.Null, evidence["distancePatched"]!.Type);
    }

    [Fact]
    public void ObserveExceptionIsCaughtAndTheGateRefusesWithoutTouchingTheGame()
    {
        var (session, io) = Create();
        io.ThrowOnObserve = true;

        RelicBellVerificationOutcome applied = session.ApplyDistance();

        Assert.Equal("APPLY_REFUSED_OBSERVATION_ERROR", applied.Status);
        Assert.False(applied.Match);
        JObject evidence = Parse(applied.EvidenceLine);
        Assert.Contains("InvalidOperationException:ObserveInjected", (string?)evidence["actual"]!["error"]);
        Assert.Equal(0, io.ApplyCalls);

        RelicBellVerificationOutcome status = session.Status();
        Assert.Equal("INACTIVE_BASELINE_DISTANCE_MISMATCH", status.Status);
        Assert.False(status.Match);
        Assert.Contains("ObserveInjected", (string?)Parse(status.EvidenceLine)["actual"]!["error"]);
    }

    [Fact]
    public void RulesPhasesRecordActualReadbacksInOrderButNeverClaimActivationOrDeactivation()
    {
        var (session, io) = Create();
        io.Current.AudioIntensity = 4;
        RelicBellVerificationOutcome baseline = session.RulesBaseline();
        Assert.Equal("RULES_BASELINE_OBSERVED", baseline.Status);
        Assert.True(baseline.Match);
        io.Current.AudioIntensity = 2;
        io.Current.HaloDurationReadback = 0.75f;
        io.Current.UpdateLapse = 0.40f;

        RelicBellVerificationOutcome active = session.RulesActive();

        Assert.Equal("RULES_ACTIVE_OBSERVED_ACTIVATION_UNVERIFIED", active.Status);
        Assert.True(active.Match);
        JObject activeEvidence = Parse(active.EvidenceLine);
        AssertCommonEvidence(activeEvidence, "rules-active", "RULES_ACTIVE_OBSERVED_ACTIVATION_UNVERIFIED", true);
        Assert.True((bool)activeEvidence["expected"]!["operatorReportedPhase"]!);
        AssertObservation((JObject)activeEvidence["rulesBaseline"]!, 50f, 4, 1.5f, 0.25f, 1.25f, 2, true);
        AssertObservation((JObject)activeEvidence["rulesPatched"]!, 50f, 2, 0.75f, 0.40f, 1.25f, 2, true);
        AssertObservation((JObject)activeEvidence["actual"]!, 50f, 2, 0.75f, 0.40f, 1.25f, 2, true);
        Assert.Equal(3, ((JArray)activeEvidence["ruleTarget"]!["authoredFields"]!["distanceToLevel"]!).Count);
        Assert.Equal(0, io.ApplyCalls);
        Assert.Equal(0, io.RevertCalls);

        io.Current.AudioIntensity = 0;
        io.Current.HaloDurationReadback = 1.0f;
        RelicBellVerificationOutcome reverted = session.RulesReverted();
        Assert.Equal("RULES_REVERTED_OBSERVED_DEACTIVATION_UNVERIFIED", reverted.Status);
        Assert.True(reverted.Match);
        JObject revertedEvidence = Parse(reverted.EvidenceLine);
        AssertCommonEvidence(revertedEvidence, "rules-reverted", "RULES_REVERTED_OBSERVED_DEACTIVATION_UNVERIFIED", true);
        Assert.True((bool)revertedEvidence["expected"]!["operatorReportedPhase"]!);
        AssertObservation((JObject)revertedEvidence["rulesReverted"]!, 50f, 0, 1.0f, 0.40f, 1.25f, 2, true);
        Assert.Equal(0, io.ApplyCalls);
        Assert.Equal(0, io.RevertCalls);
    }

    [Fact]
    public void RulesObservationOrderAndBaselineDistanceAreDeterministicGates()
    {
        var (session, io) = Create();

        RelicBellVerificationOutcome active = session.RulesActive();
        Assert.Equal("RULES_ACTIVE_WITHOUT_BASELINE_OBSERVATION", active.Status);
        Assert.False(active.Match);
        Assert.True((bool)Parse(active.EvidenceLine)["expected"]!["operatorReportedPhase"]!);
        RelicBellVerificationOutcome reverted = session.RulesReverted();
        Assert.Equal("RULES_REVERTED_WITHOUT_BASELINE_PATCHED_PAIR", reverted.Status);
        Assert.False(reverted.Match);

        var cascaded = Create();
        cascaded.io.Current.SnapshotDistance = 40f;
        cascaded.io.Current.LiveDistance = 40f;
        RelicBellVerificationOutcome badBaseline = cascaded.session.RulesBaseline();
        Assert.Equal("RULES_BASELINE_DISTANCE_MISMATCH", badBaseline.Status);
        Assert.False(badBaseline.Match);

        cascaded.io.Current.SnapshotDistance = 50f;
        cascaded.io.Current.LiveDistance = 50f;
        RelicBellVerificationOutcome activeAfterBadBaseline = cascaded.session.RulesActive();
        Assert.Equal("RULES_ACTIVE_BASELINE_OBSERVATION_MISMATCH", activeAfterBadBaseline.Status);
        Assert.False(activeAfterBadBaseline.Match);
        Assert.Equal("RULES_REVERTED_BASELINE_OBSERVATION_MISMATCH", cascaded.session.RulesReverted().Status);

        var mismatched = Create();
        Assert.True(mismatched.session.RulesBaseline().Match);
        Assert.True(mismatched.session.RulesActive().Match);
        SetDistance(mismatched.io, 40f);
        RelicBellVerificationOutcome revertedAtWrongDistance = mismatched.session.RulesReverted();
        Assert.Equal("RULES_REVERTED_DISTANCE_MISMATCH", revertedAtWrongDistance.Status);
        Assert.False(revertedAtWrongDistance.Match);
        AssertObservation((JObject)Parse(revertedAtWrongDistance.EvidenceLine)["rulesReverted"]!, 40f, 4, 1.5f, 0.25f, 1.25f, 2, true);
        AssertObservation((JObject)Parse(revertedAtWrongDistance.EvidenceLine)["rulesBaseline"]!, 50f, 4, 1.5f, 0.25f, 1.25f, 2, true);
        AssertObservation((JObject)Parse(revertedAtWrongDistance.EvidenceLine)["rulesPatched"]!, 50f, 4, 1.5f, 0.25f, 1.25f, 2, true);
    }

    [Theory]
    [InlineData("interval")]
    [InlineData("warning")]
    [InlineData("levels")]
    [InlineData("mapping")]
    [InlineData("empty")]
    public void InvalidModeArmsOnlyTheTestModCarrierWithAReplayableDiagnosticAndCanBeCleared(string mode)
    {
        var (session, io) = Create();
        Assert.True(RelicBellScenarioCatalog.TryBuildInvalidDiagnostic(mode, out string expectedDiagnostic));

        RelicBellVerificationOutcome armed = session.ArmInvalidRule(mode);

        Assert.Equal("INVALID_RULES_ARMED_NOT_ACTIVATED", armed.Status);
        Assert.False(armed.Match);
        Assert.Equal(mode, session.ArmedInvalidDomain);
        Assert.Single(InvalidCarrier(session).bellRules);
        JObject armedEvidence = Parse(armed.EvidenceLine);
        AssertCommonEvidence(armedEvidence, "arm-invalid", "INVALID_RULES_ARMED_NOT_ACTIVATED", false);
        Assert.True((bool)armedEvidence["invalidRuleArmed"]!);
        Assert.Equal(mode, (string?)armedEvidence["invalidRuleDomain"]);
        Assert.Equal(expectedDiagnostic, (string?)armedEvidence["expected"]!["expectedDiagnostic"]);
        Assert.Equal(0, io.ApplyCalls);
        Assert.Equal(0, io.RevertCalls);

        RelicBellVerificationOutcome observed = session.InvalidObserve();
        Assert.Equal("INVALID_OBSERVE_DISTANCE_UNCHANGED_DIAGNOSTIC_OPERATOR_CHECK", observed.Status);
        Assert.True(observed.Match);
        JObject observedEvidence = Parse(observed.EvidenceLine);
        AssertCommonEvidence(observedEvidence, "invalid-observe", "INVALID_OBSERVE_DISTANCE_UNCHANGED_DIAGNOSTIC_OPERATOR_CHECK", true);
        Assert.True((bool)observedEvidence["expected"]!["operatorReportedPhase"]!);
        Assert.Equal(expectedDiagnostic, (string?)observedEvidence["expected"]!["expectedDiagnostic"]);
        Assert.Equal(50f, Number(observedEvidence["invalidRuleObserved"]!["liveInteractionDistance"]));
        Assert.Equal(0, io.ApplyCalls);
        Assert.Equal(0, io.RevertCalls);

        RelicBellVerificationOutcome cleared = session.ClearInvalidRule();
        Assert.Equal("INVALID_RULES_CLEARED_IN_MEMORY", cleared.Status);
        Assert.False((bool)Parse(cleared.EvidenceLine)["invalidRuleArmed"]!);
        Assert.Empty(InvalidCarrier(session).bellRules);
        Assert.Equal(string.Empty, session.ArmedInvalidDomain);
        Assert.Equal(0, io.ApplyCalls);
        Assert.Equal(0, io.RevertCalls);
    }

    [Fact]
    public void UnknownInvalidModeAndObserveWithoutAnArmedRuleDoNotMutateTheCarrier()
    {
        var (session, io) = Create();

        RelicBellVerificationOutcome unknown = session.ArmInvalidRule("bogus");
        Assert.Equal("UNKNOWN_INVALID_DOMAIN", unknown.Status);
        Assert.False(unknown.Match);
        Assert.Empty(InvalidCarrier(session).bellRules);
        Assert.False(session.ArmedInvalidDomain.Length != 0);
        JObject unknownEvidence = Parse(unknown.EvidenceLine);
        Assert.Equal("UnknownInvalidDomain", (string?)unknownEvidence["operationError"]);
        Assert.Contains("interval, warning, levels, mapping, empty", (string?)unknownEvidence["note"]);

        RelicBellVerificationOutcome observed = session.InvalidObserve();
        Assert.Equal("INVALID_OBSERVE_WITHOUT_ARMED_RULE", observed.Status);
        Assert.False(observed.Match);
        Assert.Equal(JTokenType.Null, Parse(observed.EvidenceLine)["invalidRuleObserved"]!.Type);

        session.ArmInvalidRule("mapping");
        SetDistance(io, 40f);
        RelicBellVerificationOutcome mismatched = session.InvalidObserve();
        Assert.Equal("INVALID_OBSERVE_DISTANCE_MISMATCH_DIAGNOSTIC_OPERATOR_CHECK", mismatched.Status);
        Assert.False(mismatched.Match);
        Assert.Equal(0, io.ApplyCalls);
    }

    [Fact]
    public void ItemBackedAdapterProvesSessionDrivesOnlyTheExactTypedDistanceDtoAndRestoresIt()
    {
        var host = new FakeItemPatchHost();
        FakeItemTarget target = host.AddTarget("RE02", isRelic: true);
        var original = new IncorruptHandBellValues
        {
            effectType = ObjectEffect.EffectType.OnEquip,
            abilityName = string.Empty,
            limitTime = false,
            effectTime = 0f,
            usePrayerDurationAddition = false,
            triggerOnlyOnce = true,
            onlyWhenUsingPrayer = false,
            percentToExecute = 100,
            pingTime = 0.4f,
            timeToWait = 3f,
            useWhenCastingPrayer = true,
            conditions = new List<ObjectEffect.Condition>(),
            stoppingConditions = new List<ObjectEffect.Condition>(),
            activationFxSound = string.Empty,
            interactionDistance = 50f,
        };
        var component = new FakeItemComponent(typeof(IncorruptHandBell)) { Values = original };
        target.Components.Add(component);
        var io = new ItemBackedBellIO(host, component);
        var session = new RelicBellVerificationSession(io, Owner, RelicBellScenarioCatalog.CreateInvalidCarrierPatch());

        RelicBellVerificationOutcome applied = session.ApplyDistance();

        Assert.Equal("DISTANCE_OVERRIDE_TARGET_OBSERVED", applied.Status);
        Assert.True(applied.Match);
        Assert.Equal(20f, Assert.IsType<IncorruptHandBellValues>(component.Values).interactionDistance);
        Assert.Equal(0.4f, Assert.IsType<IncorruptHandBellValues>(component.Values).pingTime);
        Assert.Equal(50f, original.interactionDistance);
        Assert.Equal(new[] { "apply-values:IncorruptHandBell" }, host.Calls.ToArray());

        RelicBellVerificationOutcome reverted = session.RevertDistance();

        Assert.Equal("REVERTED_BASELINE_RESTORED", reverted.Status);
        Assert.True(reverted.Match);
        Assert.Equal(50f, Assert.IsType<IncorruptHandBellValues>(component.Values).interactionDistance);
        Assert.Equal(0.4f, Assert.IsType<IncorruptHandBellValues>(component.Values).pingTime);
        Assert.Equal(ObjectEffect.EffectType.OnEquip, Assert.IsType<IncorruptHandBellValues>(component.Values).effectType);
        Assert.Equal(new[] { "apply-values:IncorruptHandBell", "apply-values:IncorruptHandBell" }, host.Calls.ToArray());
        Assert.Equal(1, io.ApplyCalls);
        Assert.Equal(1, io.RevertCalls);
    }

    [Theory]
    [InlineData(float.NaN, 20f)]
    [InlineData(float.PositiveInfinity, 20f)]
    [InlineData(0f, 20f)]
    [InlineData(50f, float.NaN)]
    [InlineData(50f, float.NegativeInfinity)]
    [InlineData(50f, 0f)]
    public void DistanceDtoFactoryRejectsNonPositiveOrNonFiniteValues(float baseline, float target)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => RelicBellOverrideDtoFactory.CreateDistanceOverride(baseline, target));
    }

    [Fact]
    public void HelpCatalogAndUnknownCommandRoutingAreBoundedAndNeverClaimGameplayVerification()
    {
        var (session, io) = Create();

        RelicBellCommandResult help = RelicBellCommand.Execute(new[] { "relicbell" }, session);
        Assert.Null(help.EvidenceLine);
        Assert.NotNull(help.ConsoleLine);
        Assert.Contains("gameplayEffectVerified=false", help.ConsoleLine);
        Assert.Contains("classification=" + RelicBellScenarioCatalog.Classification, help.ConsoleLine);
        Assert.DoesNotContain(Marker, help.ConsoleLine);
        Assert.True(help.ConsoleLine!.Length <= 240);
        Assert.True(help.DetailLines.Count > 5);
        Assert.All(help.DetailLines, line => Assert.True(line.Length <= 240));
        Assert.Contains("gameplayEffectVerified=false", help.DetailLines[0]);
        Assert.Contains("NOT a gameplay pass", help.DetailLines[0]);
        Assert.Contains("classification=" + RelicBellScenarioCatalog.Classification, help.DetailLines[0]);

        RelicBellCommandResult unknown = RelicBellCommand.Execute(new[] { "relicbell", "not-an-action" }, session);
        Assert.Null(unknown.EvidenceLine);
        Assert.Single(unknown.DetailLines);
        Assert.Contains("unknown action 'not-an-action'", unknown.DetailLines[0]);
        Assert.Equal(unknown.DetailLines[0], unknown.ConsoleLine);
        Assert.Equal(0, io.ApplyCalls);
        Assert.Equal(0, io.RevertCalls);
        Assert.Throws<ArgumentNullException>(() => RelicBellCommand.Execute(null, null!));
    }

    [Fact]
    public void CatalogDescribesTargetsStepsAndPublicApiGapsButIsNeverEvidenceOfGameplayOrRegistration()
    {
        var (session, io) = Create();
        session.RegistrationCallReturned = true;

        RelicBellCommandResult result = RelicBellCommand.Execute(new[] { "relicbell", "catalog" }, session);

        Assert.NotNull(result.EvidenceLine);
        Assert.Null(result.DetailLines.SingleOrDefault());
        Assert.Contains("gameplayEffectVerified=false", result.ConsoleLine);
        Assert.Contains("classification=" + RelicBellScenarioCatalog.Classification, result.ConsoleLine);
        JObject catalog = Parse(result.EvidenceLine!);
        Assert.Equal("stats-relic-bell-verification/1", (string?)catalog["schema"]);
        Assert.Equal(Owner, (string?)catalog["owner"]);
        Assert.Equal("re02_incorrupt_hand_bell_detection_and_rules", (string?)catalog["scenario"]);
        Assert.Equal("RE02", (string?)catalog["relicId"]);
        Assert.Equal("catalog", (string?)catalog["action"]);
        Assert.Equal("STATIC_REFERENCE_DATA_ONLY", (string?)catalog["status"]);
        Assert.Equal(RelicBellScenarioCatalog.Classification, (string?)catalog["classification"]);
        Assert.Equal("test-only-in-memory-dto-and-read-only-game-state", (string?)catalog["claimScope"]);
        Assert.True((bool)catalog["registrationCallReturned"]!);
        Assert.False((bool)catalog["registrationVerified"]!);
        Assert.False((bool)catalog["gameplayEffectVerified"]!);
        Assert.False((bool)catalog["ruleActivationVerified"]!);
        Assert.False((bool)catalog["diagnosticReadbackByHarness"]!);
        Assert.Equal("testmod_a_re02_bell_rules", (string?)catalog["validPatchName"]);
        Assert.Equal("testmod_a_re02_bell_invalid", (string?)catalog["invalidCarrierPatchName"]);
        Assert.Equal("Manually", (string?)catalog["validPatchActiveType"]);
        Assert.Equal("Manually", (string?)catalog["invalidCarrierPatchActiveType"]);

        JObject distance = (JObject)catalog["distanceTarget"]!;
        Assert.Equal("RE02", (string?)distance["relicId"]);
        Assert.Equal("interactionDistance", (string?)distance["liveField"]);
        Assert.Equal(50f, Number(distance["vanillaDistance"]));
        Assert.Equal(20f, Number(distance["overrideDistance"]));
        Assert.Equal("InventoryItemData.effectOverrides + SetValueToAllTargets", (string?)distance["writePath"]);
        Assert.Equal("InventoryItemData.RevertValueToAllTargets", (string?)distance["revertPath"]);
        Assert.Equal(typeof(IncorruptHandBellValues).FullName, (string?)distance["snapshotValuesType"]);

        JObject rule = (JObject)catalog["ruleTarget"]!;
        Assert.Equal("testmod_a_re02_bell_rules", (string?)rule["patchName"]);
        Assert.Equal("statspatch activate testmod_a_re02_bell_rules", (string?)rule["externalActivationCommand"]);
        Assert.Equal("statspatch deactivate testmod_a_re02_bell_rules", (string?)rule["externalDeactivationCommand"]);
        Assert.Equal("RE02", (string?)rule["bell"]);
        JObject authored = (JObject)rule["authoredFields"]!;
        Assert.Equal(0.75f, Number(authored["detectionInterval"]));
        Assert.Equal(1.25f, Number(authored["initialWarningDelay"]));
        Assert.Equal(3, (int)authored["intensityLevels"]!);
        JArray bands = (JArray)authored["distanceToLevel"]!;
        Assert.Equal(3, bands.Count);
        Assert.Equal(new[] { 0.25f, 0.75f, 1f }, bands.Select(b => Number(b["upperNormalizedDistance"])!.Value).ToArray());
        Assert.Equal(new[] { 3, 2, 1 }, bands.Select(b => (int)b["level"]!).ToArray());
        Assert.Equal(new[] { 12.5f, 37.5f, 50f }, ((JArray)rule["thresholdDistancesAtVanillaDistance50"]!).Select(x => x.Value<float>()).ToArray());
        Assert.Contains("outside the supported domain 1..3", (string?)rule["outOfRangeDiagnosticFragment"]);
        JObject vanilla = (JObject)rule["vanillaFallback"]!;
        Assert.Equal(3f, Number(vanilla["detectionInterval"]));
        Assert.Equal(3f, Number(vanilla["initialWarningDelay"]));
        Assert.Equal(5, (int)vanilla["intensityLevels"]!);

        JObject expectedDiagnostics = (JObject)catalog["expectedDiagnostics"]!;
        Assert.Equal(5, expectedDiagnostics.Count);
        foreach (string mode in RelicBellScenarioCatalog.GetInvalidModes())
        {
            Assert.True(RelicBellScenarioCatalog.TryBuildInvalidDiagnostic(mode, out string diagnostic));
            Assert.Equal(diagnostic, (string?)expectedDiagnostics[mode]);
        }
        string[] gaps = ((JArray)catalog["knownPublicApiGaps"]!).Select(x => (string?)x ?? string.Empty).ToArray();
        Assert.Equal(6, gaps.Length);
        Assert.Contains(gaps, gap => gap.Contains("activate or deactivate") && gap.Contains("statspatch"));
        Assert.Contains(gaps, gap => gap.Contains("immutable RelicBellPlan"));
        Assert.Contains(gaps, gap => gap.Contains("Update cadence"));
        Assert.Contains(gaps, gap => gap.Contains("BepInEx log diagnostics"));
        Assert.Contains(gaps, gap => gap.Contains("No production hook"));
        Assert.Contains(gaps, gap => gap.Contains("no unregister"));
        string[] steps = ((JArray)catalog["playerObservationSteps"]!).Select(x => (string?)x ?? string.Empty).ToArray();
        Assert.Equal(9, steps.Length);
        Assert.Contains(steps, step => step.Contains("never grants or equips"));
        Assert.Contains(steps, step => step.Contains("distance between 20 and 50") || step.Contains("between 20 and 50"));
        Assert.Contains(steps, step => step.Contains("observed") || step.Contains("read"));
        Assert.Equal(0, io.ApplyCalls);
        Assert.Equal(0, io.RevertCalls);
    }

    [Fact]
    public void CommandRoutesApplyInvalidEmbargoObservationAndResetThroughTheSameSession()
    {
        var (session, io) = Create();

        RelicBellCommandResult applied = RelicBellCommand.Execute(new[] { "relicbell", "apply" }, session);
        Assert.Equal("DISTANCE_OVERRIDE_TARGET_OBSERVED", (string?)Parse(applied.EvidenceLine!)["status"]);
        Assert.Contains("gameplayEffectVerified=false", applied.ConsoleLine);
        Assert.True(session.IsDistanceActive);

        RelicBellCommandResult armed = RelicBellCommand.Execute(new[] { "relicbell", "arm-invalid", "levels" }, session);
        JObject armedJson = Parse(armed.EvidenceLine!);
        Assert.Equal("INVALID_RULES_ARMED_NOT_ACTIVATED", (string?)armedJson["status"]);
        Assert.Equal(6, Assert.Single(InvalidCarrier(session).bellRules).intensityLevels);

        RelicBellCommandResult observed = RelicBellCommand.Execute(new[] { "relicbell", "invalid-observe" }, session);
        JObject observedJson = Parse(observed.EvidenceLine!);
        Assert.Equal("INVALID_OBSERVE_DISTANCE_MISMATCH_DIAGNOSTIC_OPERATOR_CHECK", (string?)observedJson["status"]);
        Assert.False((bool)observedJson["match"]!);
        Assert.False((bool)observedJson["diagnosticReadbackByHarness"]!);

        RelicBellCommandResult reset = RelicBellCommand.Execute(new[] { "relicbell", "reset" }, session);
        JObject resetJson = Parse(reset.EvidenceLine!);
        Assert.Equal("RESET_REVERTED_BASELINE_RESTORED", (string?)resetJson["status"]);
        Assert.False((bool)resetJson["distanceOverrideActive"]!);
        Assert.False((bool)resetJson["invalidRuleArmed"]!);
        Assert.False(session.IsDistanceActive);
        Assert.Empty(InvalidCarrier(session).bellRules);
        Assert.Equal(1, io.ApplyCalls);
        Assert.Equal(1, io.RevertCalls);
        Assert.Equal(string.Empty, session.ArmedInvalidDomain);
    }

    private static (RelicBellVerificationSession session, FakeBellIO io) Create()
    {
        var io = new FakeBellIO();
        var session = new RelicBellVerificationSession(io, Owner, RelicBellScenarioCatalog.CreateInvalidCarrierPatch());
        return (session, io);
    }

    private static RelicMechanicsPatch InvalidCarrier(RelicBellVerificationSession session)
    {
        var field = typeof(RelicBellVerificationSession).GetField(
            "_invalidPatch",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(field);
        return Assert.IsType<RelicMechanicsPatch>(field!.GetValue(session));
    }

    private static JObject Parse(string line)
    {
        Assert.StartsWith(Marker, line);
        Assert.DoesNotContain("\n", line);
        return JObject.Parse(line.Substring(Marker.Length));
    }

    private static float? Number(JToken? token)
    {
        if (token == null || token.Type == JTokenType.Null) return null;
        return token.Value<float>();
    }

    private static void AssertCommonEvidence(JObject evidence, string action, string status, bool match)
    {
        Assert.Equal("stats-relic-bell-verification/1", (string?)evidence["schema"]);
        Assert.Equal(Owner, (string?)evidence["owner"]);
        Assert.Equal("re02_incorrupt_hand_bell_detection_and_rules", (string?)evidence["scenario"]);
        Assert.Equal("RE02", (string?)evidence["relicId"]);
        Assert.Equal(action, (string?)evidence["action"]);
        Assert.Equal(status, (string?)evidence["status"]);
        Assert.Equal(RelicBellScenarioCatalog.Classification, (string?)evidence["classification"]);
        Assert.Equal("test-only-in-memory-dto-and-read-only-game-state", (string?)evidence["claimScope"]);
        Assert.False((bool)evidence["gameplayEffectVerified"]!);
        Assert.False((bool)evidence["ruleActivationVerified"]!);
        Assert.False((bool)evidence["ruleDeactivationVerified"]!);
        Assert.False((bool)evidence["rulePlanReadbackByHarness"]!);
        Assert.False((bool)evidence["diagnosticReadbackByHarness"]!);
        Assert.False((bool)evidence["harnessControlsRuleActivation"]!);
        Assert.Equal(match, (bool)evidence["match"]!);
        Assert.Contains("never gameplay, rule-activation or diagnostic verification", (string?)evidence["matchMeaning"]);
        Assert.NotNull(evidence["expected"]);
        Assert.NotNull(evidence["actual"]);
        Assert.NotNull(evidence["ruleTarget"]);
        Assert.NotNull(evidence["operationError"]);
        Assert.NotNull(evidence["note"]);
        Assert.Equal("RE02", (string?)evidence["ruleTarget"]!["bell"]);
        Assert.Equal(0.75f, Number(evidence["ruleTarget"]!["authoredFields"]!["detectionInterval"]));
        Assert.Equal(1.25f, Number(evidence["ruleTarget"]!["authoredFields"]!["initialWarningDelay"]));
        Assert.Equal(3, (int)evidence["ruleTarget"]!["authoredFields"]!["intensityLevels"]!);
        Assert.Equal(new[] { 12.5f, 37.5f, 50f }, ((JArray)evidence["ruleTarget"]!["thresholdDistancesAtVanillaDistance50"]!).Select(x => x.Value<float>()).ToArray());
    }

    private static void AssertObservation(
        JObject observation,
        float distance,
        int audioIntensity,
        float haloDuration,
        float updateLapse,
        float warningCounter,
        int secretsCount,
        bool closestTargetPresent)
    {
        Assert.True((bool)observation["inventoryReady"]!);
        Assert.True((bool)observation["owned"]!);
        Assert.True((bool)observation["equipped"]!);
        Assert.True((bool)observation["snapshotCaptured"]!);
        Assert.Equal(1, (int)observation["bellValueCount"]!);
        Assert.Equal(distance, Number(observation["snapshotDistance"]));
        Assert.Equal("FakeScene", (string?)observation["scene"]);
        Assert.Equal(1, (int)observation["liveBellCount"]!);
        Assert.True((bool)observation["liveFieldsRead"]!);
        Assert.Equal(string.Empty, (string?)observation["liveFieldsError"]);
        Assert.Equal(distance, Number(observation["liveInteractionDistance"]));
        Assert.Equal(audioIntensity, (int)observation["audioIntensityReadback"]!);
        Assert.Equal(haloDuration, Number(observation["haloDurationReadback"]));
        Assert.Equal(updateLapse, Number(observation["updateLapseReadback"]));
        Assert.Equal(warningCounter, Number(observation["initialWarningDelayCounterReadback"]));
        Assert.Equal(secretsCount, (int)observation["secretsCountReadback"]!);
        Assert.Equal(closestTargetPresent, (bool)observation["closestTargetPresentReadback"]!);
        Assert.Equal(string.Empty, (string?)observation["error"]);
    }

    private static void ApplyGateDefect(RelicBellObservation o, string defect)
    {
        switch (defect)
        {
            case "inventory": o.InventoryReady = false; break;
            case "observation-error": o.Error = "InjectedObservationError"; break;
            case "not-owned": o.Owned = false; break;
            case "not-equipped": o.Equipped = false; break;
            case "no-snapshot": o.SnapshotCaptured = false; break;
            case "no-bell-values": o.BellValueCount = 0; break;
            case "two-bell-values": o.BellValueCount = 2; break;
            case "no-live-bells": o.LiveBellCount = 0; break;
            case "two-live-bells": o.LiveBellCount = 2; break;
            case "live-fields-error": o.LiveFieldsError = "TraverseBoom"; break;
            case "live-fields-unread": o.LiveFieldsRead = false; break;
            case "snapshot-distance-missing": o.SnapshotDistance = null; break;
            case "live-distance-missing": o.LiveDistance = null; break;
            case "snapshot-not-vanilla": o.SnapshotDistance = 49f; break;
            case "live-not-vanilla": o.LiveDistance = 49f; break;
            default: throw new ArgumentOutOfRangeException(nameof(defect));
        }
    }

    private static void SetDistance(FakeBellIO io, float distance)
    {
        io.Current.SnapshotDistance = distance;
        io.Current.LiveDistance = distance;
    }

    private static RelicBellObservation Clone(RelicBellObservation source)
    {
        return new RelicBellObservation
        {
            InventoryReady = source.InventoryReady,
            Owned = source.Owned,
            Equipped = source.Equipped,
            SnapshotCaptured = source.SnapshotCaptured,
            BellValueCount = source.BellValueCount,
            SnapshotDistance = source.SnapshotDistance,
            LiveBellCount = source.LiveBellCount,
            SceneName = source.SceneName,
            LiveFieldsRead = source.LiveFieldsRead,
            LiveFieldsError = source.LiveFieldsError,
            LiveDistance = source.LiveDistance,
            AudioIntensity = source.AudioIntensity,
            HaloDurationReadback = source.HaloDurationReadback,
            UpdateLapse = source.UpdateLapse,
            InitialWarningDelayCounter = source.InitialWarningDelayCounter,
            SecretsCount = source.SecretsCount,
            ClosestTargetPresent = source.ClosestTargetPresent,
            Error = source.Error,
        };
    }

    private sealed class FakeBellIO : IRelicBellVerificationIO
    {
        internal RelicBellObservation Current = new RelicBellObservation
        {
            InventoryReady = true,
            Owned = true,
            Equipped = true,
            SnapshotCaptured = true,
            BellValueCount = 1,
            SnapshotDistance = 50f,
            LiveBellCount = 1,
            SceneName = "FakeScene",
            LiveFieldsRead = true,
            LiveDistance = 50f,
            AudioIntensity = 4,
            HaloDurationReadback = 1.5f,
            UpdateLapse = 0.25f,
            InitialWarningDelayCounter = 1.25f,
            SecretsCount = 2,
            ClosestTargetPresent = true,
        };

        internal int ApplyCalls;
        internal int RevertCalls;
        internal bool ApplySucceeds = true;
        internal bool RevertSucceeds = true;
        internal bool ThrowOnObserve;
        internal float? LastAppliedBaseline;
        internal float? LastAppliedTarget;
        internal float? AppliedDistance;
        private float _capturedBaseline = 50f;

        public RelicBellObservation Observe()
        {
            if (ThrowOnObserve) throw new InvalidOperationException("ObserveInjected");
            return Clone(Current);
        }

        public RelicVerificationOperationResult ApplyDistanceOverride(float baselineDistance, float targetDistance)
        {
            ApplyCalls++;
            LastAppliedBaseline = baselineDistance;
            LastAppliedTarget = targetDistance;
            _capturedBaseline = baselineDistance;
            if (!ApplySucceeds) return RelicVerificationOperationResult.Failed("ApplyInjected");
            float applied = AppliedDistance ?? targetDistance;
            Current.SnapshotDistance = applied;
            Current.LiveDistance = applied;
            return RelicVerificationOperationResult.Ok();
        }

        public RelicVerificationOperationResult RevertDistanceOverride()
        {
            RevertCalls++;
            if (!RevertSucceeds) return RelicVerificationOperationResult.Failed("RevertInjected");
            Current.SnapshotDistance = _capturedBaseline;
            Current.LiveDistance = _capturedBaseline;
            return RelicVerificationOperationResult.Ok();
        }
    }

    private sealed class ItemBackedBellIO : IRelicBellVerificationIO
    {
        private readonly FakeItemPatchHost _host;
        private readonly FakeItemComponent _component;
        private ItemPatchApplier? _applier;

        internal ItemBackedBellIO(FakeItemPatchHost host, FakeItemComponent component)
        {
            _host = host;
            _component = component;
        }

        internal int ApplyCalls { get; private set; }
        internal int RevertCalls { get; private set; }

        public RelicBellObservation Observe()
        {
            float distance = Assert.IsType<IncorruptHandBellValues>(_component.Values).interactionDistance!.Value;
            return new RelicBellObservation
            {
                InventoryReady = true,
                Owned = true,
                Equipped = true,
                SnapshotCaptured = true,
                BellValueCount = 1,
                SnapshotDistance = distance,
                LiveBellCount = 1,
                SceneName = "FakeItemHostScene",
                LiveFieldsRead = true,
                LiveDistance = distance,
                AudioIntensity = 4,
                HaloDurationReadback = 1.5f,
                UpdateLapse = 0.25f,
                InitialWarningDelayCounter = 1.25f,
                SecretsCount = 2,
                ClosestTargetPresent = true,
            };
        }

        public RelicVerificationOperationResult ApplyDistanceOverride(float baselineDistance, float targetDistance)
        {
            ApplyCalls++;
            if (_applier != null) return RelicVerificationOperationResult.Failed("ApplierAlreadyRetained");
            InventoryItemData data = RelicBellOverrideDtoFactory.CreateDistanceOverride(baselineDistance, targetDistance);
            _applier = new ItemPatchApplier(data, _host);
            return _applier.Apply()
                ? RelicVerificationOperationResult.Ok()
                : RelicVerificationOperationResult.Failed("ItemPatchApplier.Apply-returned-false");
        }

        public RelicVerificationOperationResult RevertDistanceOverride()
        {
            RevertCalls++;
            if (_applier == null) return RelicVerificationOperationResult.Failed("NoRetainedApplier");
            bool reverted = _applier.Revert();
            if (reverted) _applier = null;
            return reverted
                ? RelicVerificationOperationResult.Ok()
                : RelicVerificationOperationResult.Failed("ItemPatchApplier.Revert-returned-false");
        }
    }
}
