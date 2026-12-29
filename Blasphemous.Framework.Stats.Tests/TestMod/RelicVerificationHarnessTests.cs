using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.Framework.Stats.TestMod.RelicVerification;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests.TestMod;

/// <summary>
/// Deterministic coverage for the TestMod Relic verification harness. The game-independent
/// session and JSON model are linked into this test assembly, so these tests exercise the same
/// source that is compiled into TestMod without executing Unity or launching the game.
/// </summary>
public class RelicVerificationHarnessTests
{
    private const string MarkerPrefix = "[StatsRelic] ";
    private const BindingFlags InstanceNonPublic = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Fact]
    public void Catalog_ReportsVerifiedRelicFactsWithoutClaimingGameplayEffect()
    {
        string line = RelicVerificationCatalog.BuildLine("TestOwner");

        Assert.StartsWith(MarkerPrefix, line);
        Assert.DoesNotContain("\n", line);
        JObject root = JObject.Parse(line.Substring(MarkerPrefix.Length));
        Assert.Equal("stats-relic-verification/1", (string?)root["schema"]);
        Assert.Equal("TestOwner", (string?)root["owner"]);
        Assert.Equal("catalog", (string?)root["action"]);
        Assert.Equal("STATIC_REFERENCE_DATA_ONLY", (string?)root["status"]);
        Assert.Equal("data-and-engine-flag-state-only", (string?)root["claimScope"]);
        Assert.False((bool)root["gameplayEffectVerified"]!);
        Assert.Equal("verified-static-docs:docs/engineering/values/relics.md", (string?)root["dataSource"]);

        JArray relics = Assert.IsType<JArray>(root["relics"]);
        Assert.Equal(4, relics.Count);
        Assert.Equal(new[] { "RE01", "RE02", "RE03", "RE07" }, relics.Select(row => (string?)row["relicId"] ?? string.Empty).ToArray());
        foreach (JObject row in relics.Cast<JObject>())
        {
            Assert.False((bool)row["gameplayEffectVerified"]!, "Catalog row claimed gameplay verification for " + (string?)row["relicId"]);
        }

        JObject re01 = Row(relics, "RE01");
        Assert.Equal("REVEAL_FAITH_PLATFORMS", (string?)re01["serializedFlagName"]);
        Assert.Equal("FaithPlatform", (string?)re01["consumer"]);
        Assert.Equal("gameplay-consumer-documented", (string?)re01["consumerStatus"]);
        Assert.Equal("gameplay-flag-consumer", (string?)re01["classification"]);
        Assert.Equal("exclusive-activate-observe-revert-scenario", (string?)re01["harnessHandling"]);
        Assert.Contains("FaithPlatform listens", (string?)re01["note"] ?? string.Empty);
        Assert.Contains("not exercised or claimed", (string?)re01["note"] ?? string.Empty);

        JObject re02 = Row(relics, "RE02");
        Assert.Equal("INCORRUPT_HAND_BELL", (string?)re02["serializedFlagName"]);
        Assert.Equal("none-found", (string?)re02["consumer"]);
        Assert.Equal("no-consumer-found", (string?)re02["consumerStatus"]);
        Assert.Equal("engine-state-only-no-consumer", (string?)re02["classification"]);
        Assert.Equal("reported-only-no-mutation", (string?)re02["harnessHandling"]);
        Assert.Contains("GAP-REL-02", (string?)re02["note"] ?? string.Empty);
        Assert.Contains("own component fields", (string?)re02["note"] ?? string.Empty);
        Assert.Contains("no gameplay effect is exercised or claimed", (string?)re02["note"] ?? string.Empty);

        foreach (string emptyId in new[] { "RE03", "RE07" })
        {
            JObject row = Row(relics, emptyId);
            Assert.Equal(string.Empty, (string?)row["serializedFlagName"]);
            Assert.Equal("none", (string?)row["consumer"]);
            Assert.Equal("empty-name-no-op", (string?)row["consumerStatus"]);
            Assert.Equal("empty-name-inert-data", (string?)row["classification"]);
            Assert.Equal("reported-only-no-mutation", (string?)row["harnessHandling"]);
            Assert.Contains("EventManager.SetFlag returns early", (string?)row["note"] ?? string.Empty);
            Assert.Contains("no gameplay effect is exercised or claimed", (string?)row["note"] ?? string.Empty);
        }
    }

    [Fact]
    public void Activate_RecordsBaselinePatchedEvidenceAndAppliesExactlyOnce()
    {
        FakeRelicIO io = new FakeRelicIO();
        RelicVerificationSession session = new RelicVerificationSession(io, "owner");

        RelicVerificationOutcome outcome = session.Activate();

        Assert.Equal("activate", outcome.Action);
        Assert.Equal("APPLIED_PATCH_OBSERVED", outcome.Status);
        Assert.True(outcome.Match);
        Assert.True(session.IsActive);
        Assert.Equal(1, io.ApplyCalls);
        Assert.Equal(0, io.RevertCalls);
        Assert.Equal(
            "[statstest] relic activate: status=APPLIED_PATCH_OBSERVED scenario=relic_itemflag_reveal_faith relic=RE01 claim=data-and-engine-flag-state-only evidence=[StatsRelic] JSON in BepInEx log",
            outcome.ConsoleLine);

        JObject evidence = ParseEvidence(outcome);
        Assert.Equal("stats-relic-verification/1", (string?)evidence["schema"]);
        Assert.Equal("owner", (string?)evidence["owner"]);
        Assert.Equal("relic_itemflag_reveal_faith", (string?)evidence["scenario"]);
        Assert.Equal("activate", (string?)evidence["action"]);
        Assert.Equal("APPLIED_PATCH_OBSERVED", (string?)evidence["status"]);
        Assert.Equal("RE01", (string?)evidence["relicId"]);
        JObject consumer = Assert.IsType<JObject>(evidence["consumer"]);
        Assert.Equal("FaithPlatform", (string?)consumer["id"]);
        Assert.Equal("Tools/Level/Actionables/FaithPlatform.cs", (string?)consumer["source"]);
        Assert.Equal("REVEAL_FAITH_PLATFORMS", (string?)consumer["flag"]);
        Assert.Equal("TESTMOD_RELIC_VERIFY_REVEAL_FAITH", (string?)evidence["overrideFlagName"]);
        Assert.Equal("InventoryItemData.effectOverrides/ItemFlag-in-place", (string?)evidence["writePath"]);
        Assert.Equal("data-and-engine-flag-state-only", (string?)evidence["claimScope"]);
        Assert.False((bool)evidence["gameplayEffectVerified"]!);
        Assert.True((bool)evidence["match"]!);
        Assert.Equal(string.Empty, (string?)evidence["operationError"]);
        Assert.False(string.IsNullOrEmpty((string?)evidence["note"]));
        AssertObservation(evidence, "expected", RelicVerificationSession.ExpectedPatched());
        AssertObservation(evidence, "actual", RelicVerificationSession.ExpectedPatched());
        AssertObservation(evidence, "baseline", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(evidence, "patched", RelicVerificationSession.ExpectedPatched());
        AssertObservation(evidence, "reverted", null);
    }

    [Theory]
    [InlineData("inventory-unavailable", "ACTIVATE_REFUSED_INVENTORY_UNAVAILABLE")]
    [InlineData("observation-error", "ACTIVATE_REFUSED_OBSERVATION_ERROR")]
    [InlineData("not-owned", "ACTIVATE_REFUSED_NOT_OWNED")]
    [InlineData("not-equipped", "ACTIVATE_REFUSED_NOT_EQUIPPED")]
    [InlineData("itemflag-count-zero", "ACTIVATE_REFUSED_ITEMFLAG_COUNT")]
    [InlineData("itemflag-count-two", "ACTIVATE_REFUSED_ITEMFLAG_COUNT")]
    [InlineData("flags-unreadable", "ACTIVATE_REFUSED_FLAGS_UNREADABLE")]
    [InlineData("flag-name-not-baseline", "ACTIVATE_REFUSED_FLAGNAME_NOT_BASELINE")]
    [InlineData("reveal-flag-not-set", "ACTIVATE_REFUSED_REVEAL_FLAG_NOT_SET")]
    [InlineData("test-flag-already-set", "ACTIVATE_REFUSED_TEST_FLAG_ALREADY_SET")]
    public void Activate_RefusesWhenBaselineGateFailsWithoutWriting(string caseName, string expectedStatus)
    {
        RelicVerificationObservation live = RelicVerificationSession.ExpectedBaseline();
        switch (caseName)
        {
            case "inventory-unavailable":
                live.InventoryReady = false;
                live.Owned = false;
                break;
            case "observation-error":
                live.Error = "synthetic observation failure";
                break;
            case "not-owned":
                live.Owned = false;
                break;
            case "not-equipped":
                live.Equipped = false;
                break;
            case "itemflag-count-zero":
                live.ItemFlagCount = 0;
                live.FlagName = string.Empty;
                break;
            case "itemflag-count-two":
                live.ItemFlagCount = 2;
                break;
            case "flags-unreadable":
                live.FlagsRead = false;
                break;
            case "flag-name-not-baseline":
                live.FlagName = RelicVerificationCatalog.TestFlagName;
                break;
            case "reveal-flag-not-set":
                live.RevealFlag = false;
                break;
            case "test-flag-already-set":
                live.TestFlag = true;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(caseName), caseName, "Unknown gate case");
        }
        FakeRelicIO io = new FakeRelicIO { Live = live };
        RelicVerificationSession session = new RelicVerificationSession(io, "owner");

        RelicVerificationOutcome outcome = session.Activate();

        Assert.Equal(expectedStatus, outcome.Status);
        Assert.False(outcome.Match);
        Assert.False(session.IsActive);
        Assert.Equal(0, io.ApplyCalls);
        Assert.Equal(0, io.RevertCalls);
        JObject evidence = ParseEvidence(outcome);
        Assert.Equal("activate", (string?)evidence["action"]);
        Assert.Equal(expectedStatus, (string?)evidence["status"]);
        Assert.False((bool)evidence["match"]!);
        Assert.Equal(string.Empty, (string?)evidence["operationError"]);
        Assert.Contains("Activation refused before any game change", (string?)evidence["note"] ?? string.Empty);
        AssertObservation(evidence, "expected", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(evidence, "actual", live);
        AssertObservation(evidence, "baseline", live);
        AssertObservation(evidence, "patched", null);
        AssertObservation(evidence, "reverted", null);
    }

    [Fact]
    public void Activate_WhenAlreadyActive_ObservesWithoutApplyingAgain()
    {
        FakeRelicIO io = new FakeRelicIO();
        RelicVerificationSession session = new RelicVerificationSession(io, "owner");
        session.Activate();

        RelicVerificationOutcome repeated = session.Activate();

        Assert.Equal("ALREADY_ACTIVE_PATCH_OBSERVED", repeated.Status);
        Assert.True(repeated.Match);
        Assert.True(session.IsActive);
        Assert.Equal(1, io.ApplyCalls);
        Assert.Equal(0, io.RevertCalls);
        JObject repeatedEvidence = ParseEvidence(repeated);
        Assert.Contains("No override was applied again", (string?)repeatedEvidence["note"] ?? string.Empty);
        AssertObservation(repeatedEvidence, "baseline", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(repeatedEvidence, "patched", RelicVerificationSession.ExpectedPatched());
        AssertObservation(repeatedEvidence, "reverted", null);

        io.Live = RelicVerificationSession.ExpectedBaseline();
        RelicVerificationOutcome drifted = session.Activate();

        Assert.Equal("ALREADY_ACTIVE_PATCH_MISMATCH", drifted.Status);
        Assert.False(drifted.Match);
        Assert.True(session.IsActive);
        Assert.Equal(1, io.ApplyCalls);
        JObject driftedEvidence = ParseEvidence(drifted);
        AssertObservation(driftedEvidence, "expected", RelicVerificationSession.ExpectedPatched());
        AssertObservation(driftedEvidence, "actual", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(driftedEvidence, "baseline", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(driftedEvidence, "patched", RelicVerificationSession.ExpectedPatched());
    }

    [Fact]
    public void ObserveAndStatus_AreReadOnlyInBothPhases()
    {
        FakeRelicIO io = new FakeRelicIO();
        RelicVerificationSession session = new RelicVerificationSession(io, "owner");

        RelicVerificationOutcome inactiveObserve = session.Observe();
        Assert.Equal("BASELINE_OBSERVED", inactiveObserve.Status);
        Assert.True(inactiveObserve.Match);
        Assert.False(session.IsActive);
        Assert.Equal(0, io.ApplyCalls);
        Assert.Equal(0, io.RevertCalls);
        JObject inactiveObserveEvidence = ParseEvidence(inactiveObserve);
        Assert.Equal("observe", (string?)inactiveObserveEvidence["action"]);
        AssertObservation(inactiveObserveEvidence, "expected", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(inactiveObserveEvidence, "actual", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(inactiveObserveEvidence, "baseline", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(inactiveObserveEvidence, "patched", null);
        AssertObservation(inactiveObserveEvidence, "reverted", null);

        RelicVerificationOutcome inactiveStatus = session.Status();
        Assert.Equal("INACTIVE_BASELINE_OBSERVED", inactiveStatus.Status);
        Assert.True(inactiveStatus.Match);
        Assert.Equal("status", ParseEvidence(inactiveStatus)["action"]!.ToString());
        Assert.Equal(0, io.ApplyCalls);

        session.Activate();
        RelicVerificationOutcome activeObserve = session.Observe();
        Assert.Equal("ACTIVE_PATCH_OBSERVED", activeObserve.Status);
        Assert.True(activeObserve.Match);
        JObject activeObserveEvidence = ParseEvidence(activeObserve);
        Assert.Equal("observe", (string?)activeObserveEvidence["action"]);
        AssertObservation(activeObserveEvidence, "expected", RelicVerificationSession.ExpectedPatched());
        AssertObservation(activeObserveEvidence, "actual", RelicVerificationSession.ExpectedPatched());
        AssertObservation(activeObserveEvidence, "baseline", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(activeObserveEvidence, "patched", RelicVerificationSession.ExpectedPatched());

        RelicVerificationOutcome activeStatus = session.Status();
        Assert.Equal("ACTIVE_EXPECTED_OBSERVED", activeStatus.Status);
        Assert.True(activeStatus.Match);
        Assert.Equal("status", (string?)ParseEvidence(activeStatus)["action"]);

        io.Live = RelicVerificationSession.ExpectedBaseline();
        RelicVerificationOutcome activeDriftObserve = session.Observe();
        Assert.Equal("ACTIVE_PATCH_MISMATCH", activeDriftObserve.Status);
        Assert.False(activeDriftObserve.Match);
        JObject activeDriftEvidence = ParseEvidence(activeDriftObserve);
        AssertObservation(activeDriftEvidence, "actual", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(activeDriftEvidence, "patched", RelicVerificationSession.ExpectedPatched());
        RelicVerificationOutcome activeDriftStatus = session.Status();
        Assert.Equal("ACTIVE_MISMATCH", activeDriftStatus.Status);
        Assert.False(activeDriftStatus.Match);
        Assert.Equal(1, io.ApplyCalls);
        Assert.Equal(0, io.RevertCalls);

        FakeRelicIO mismatchIo = new FakeRelicIO();
        mismatchIo.Live.TestFlag = true;
        RelicVerificationSession mismatchSession = new RelicVerificationSession(mismatchIo, "owner");
        Assert.Equal("BASELINE_MISMATCH", mismatchSession.Observe().Status);
        RelicVerificationOutcome mismatchStatus = mismatchSession.Status();
        Assert.Equal("INACTIVE_MISMATCH", mismatchStatus.Status);
        Assert.False(mismatchStatus.Match);
        Assert.Equal(0, mismatchIo.ApplyCalls);
        Assert.Equal(0, mismatchIo.RevertCalls);
    }

    [Fact]
    public void Revert_RestoresBaseline_RepeatsAsNoOp_AndAllowsReactivation()
    {
        FakeRelicIO io = new FakeRelicIO();
        RelicVerificationSession session = new RelicVerificationSession(io, "owner");
        session.Activate();

        RelicVerificationOutcome reverted = session.Revert();

        Assert.Equal("REVERTED_BASELINE_RESTORED", reverted.Status);
        Assert.True(reverted.Match);
        Assert.False(session.IsActive);
        Assert.Equal(1, io.ApplyCalls);
        Assert.Equal(1, io.RevertCalls);
        JObject revertedEvidence = ParseEvidence(reverted);
        Assert.Equal("revert", (string?)revertedEvidence["action"]);
        Assert.Equal("REVERTED_BASELINE_RESTORED", (string?)revertedEvidence["status"]);
        Assert.True((bool)revertedEvidence["match"]!);
        Assert.Equal(string.Empty, (string?)revertedEvidence["operationError"]);
        AssertObservation(revertedEvidence, "expected", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(revertedEvidence, "actual", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(revertedEvidence, "baseline", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(revertedEvidence, "patched", RelicVerificationSession.ExpectedPatched());
        AssertObservation(revertedEvidence, "reverted", RelicVerificationSession.ExpectedBaseline());

        RelicVerificationOutcome repeated = session.Revert();
        Assert.Equal("ALREADY_BASELINE", repeated.Status);
        Assert.True(repeated.Match);
        Assert.False(session.IsActive);
        Assert.Equal(1, io.RevertCalls);
        JObject repeatedEvidence = ParseEvidence(repeated);
        Assert.Contains("RevertValueToAllTargets was not called", (string?)repeatedEvidence["note"] ?? string.Empty);
        AssertObservation(repeatedEvidence, "baseline", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(repeatedEvidence, "patched", RelicVerificationSession.ExpectedPatched());
        AssertObservation(repeatedEvidence, "reverted", RelicVerificationSession.ExpectedBaseline());

        RelicVerificationOutcome reactivated = session.Activate();
        Assert.Equal("APPLIED_PATCH_OBSERVED", reactivated.Status);
        Assert.True(reactivated.Match);
        Assert.True(session.IsActive);
        Assert.Equal(2, io.ApplyCalls);
        Assert.Equal(1, io.RevertCalls);
        AssertObservation(ParseEvidence(reactivated), "baseline", RelicVerificationSession.ExpectedBaseline());

        RelicVerificationOutcome revertedAgain = session.Revert();
        Assert.Equal("REVERTED_BASELINE_RESTORED", revertedAgain.Status);
        Assert.True(revertedAgain.Match);
        Assert.False(session.IsActive);
        Assert.Equal(2, io.ApplyCalls);
        Assert.Equal(2, io.RevertCalls);
    }

    [Fact]
    public void Revert_MismatchAndThrowAreReportedAndActiveStateIsRetainedOnFailure()
    {
        FakeRelicIO mismatchIo = new FakeRelicIO { RevertMutatesLive = false };
        RelicVerificationSession mismatchSession = new RelicVerificationSession(mismatchIo, "owner");
        mismatchSession.Activate();

        RelicVerificationOutcome mismatch = mismatchSession.Revert();

        Assert.Equal("REVERTED_BASELINE_MISMATCH", mismatch.Status);
        Assert.False(mismatch.Match);
        Assert.False(mismatchSession.IsActive);
        Assert.Equal(1, mismatchIo.RevertCalls);
        JObject mismatchEvidence = ParseEvidence(mismatch);
        Assert.Equal(string.Empty, (string?)mismatchEvidence["operationError"]);
        AssertObservation(mismatchEvidence, "expected", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(mismatchEvidence, "actual", RelicVerificationSession.ExpectedPatched());
        AssertObservation(mismatchEvidence, "reverted", RelicVerificationSession.ExpectedPatched());
        Assert.Equal("BASELINE_MISMATCH", mismatchSession.Observe().Status);
        Assert.Equal(1, mismatchIo.RevertCalls);

        FakeRelicIO throwIo = new FakeRelicIO();
        RelicVerificationSession throwSession = new RelicVerificationSession(throwIo, "owner");
        throwSession.Activate();
        throwIo.ThrowOnRevert = true;

        RelicVerificationOutcome thrown = throwSession.Revert();

        Assert.Equal("REVERT_CALL_FAILED", thrown.Status);
        Assert.False(thrown.Match);
        Assert.True(throwSession.IsActive);
        Assert.Equal(1, throwIo.RevertCalls);
        JObject thrownEvidence = ParseEvidence(thrown);
        Assert.Equal("InvalidOperationException:revert-boom", (string?)thrownEvidence["operationError"]);
        AssertObservation(thrownEvidence, "actual", RelicVerificationSession.ExpectedPatched());
        AssertObservation(thrownEvidence, "reverted", RelicVerificationSession.ExpectedPatched());

        throwIo.ThrowOnRevert = false;
        RelicVerificationOutcome retried = throwSession.Revert();
        Assert.Equal("REVERTED_BASELINE_RESTORED", retried.Status);
        Assert.True(retried.Match);
        Assert.False(throwSession.IsActive);
        Assert.Equal(2, throwIo.RevertCalls);
    }

    [Fact]
    public void Revert_FailedResultWithObservedBaseline_StaysActiveForRetry()
    {
        FakeRelicIO io = new FakeRelicIO { RevertResult = RelicVerificationOperationResult.Failed("revert-denied") };
        RelicVerificationSession session = new RelicVerificationSession(io, "owner");
        session.Activate();

        RelicVerificationOutcome outcome = session.Revert();

        Assert.Equal("REVERT_CALL_FAILED_BASELINE_OBSERVED", outcome.Status);
        Assert.True(outcome.Match);
        Assert.True(session.IsActive);
        Assert.Equal(1, io.RevertCalls);
        JObject evidence = ParseEvidence(outcome);
        Assert.Equal("revert-denied", (string?)evidence["operationError"]);
        AssertObservation(evidence, "expected", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(evidence, "actual", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(evidence, "reverted", RelicVerificationSession.ExpectedBaseline());
        Assert.Equal("ACTIVE_PATCH_MISMATCH", session.Observe().Status);

        io.RevertResult = null;
        RelicVerificationOutcome retried = session.Revert();
        Assert.Equal("REVERTED_BASELINE_RESTORED", retried.Status);
        Assert.True(retried.Match);
        Assert.False(session.IsActive);
        Assert.Equal(2, io.RevertCalls);
    }

    [Theory]
    [InlineData("throws", "APPLIED_CALL_FAILED", false, "InvalidOperationException:apply-boom", false)]
    [InlineData("returns-null", "APPLIED_CALL_FAILED_PATCH_OBSERVED", true, "MissingApplyResult", true)]
    [InlineData("returns-failure-with-mutation", "APPLIED_CALL_FAILED_PATCH_OBSERVED", true, "apply-denied", true)]
    [InlineData("returns-failure-without-mutation", "APPLIED_CALL_FAILED", false, "apply-denied", false)]
    public void Activate_ReportsApplyFailuresWithoutThrowing(
        string caseName,
        string expectedStatus,
        bool expectedMatch,
        string expectedError,
        bool expectPatchedLive)
    {
        FakeRelicIO io = new FakeRelicIO();
        switch (caseName)
        {
            case "throws":
                io.ThrowOnApply = true;
                break;
            case "returns-null":
                io.ReturnNullApplyResult = true;
                break;
            case "returns-failure-with-mutation":
                io.ApplyResult = RelicVerificationOperationResult.Failed("apply-denied");
                break;
            case "returns-failure-without-mutation":
                io.ApplyResult = RelicVerificationOperationResult.Failed("apply-denied");
                io.ApplyMutatesLive = false;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(caseName), caseName, "Unknown apply case");
        }
        RelicVerificationSession session = new RelicVerificationSession(io, "owner");

        RelicVerificationOutcome outcome = session.Activate();

        Assert.Equal(expectedStatus, outcome.Status);
        Assert.Equal(expectedMatch, outcome.Match);
        Assert.Equal(expectedError, ParseEvidence(outcome)["operationError"]!.ToString());
        Assert.True(session.IsActive);
        Assert.Equal(1, io.ApplyCalls);
        RelicVerificationObservation expectedLive = expectPatchedLive
            ? RelicVerificationSession.ExpectedPatched()
            : RelicVerificationSession.ExpectedBaseline();
        JObject evidence = ParseEvidence(outcome);
        AssertObservation(evidence, "baseline", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(evidence, "patched", expectedLive);
        AssertObservation(evidence, "actual", expectedLive);
        AssertObservation(evidence, "reverted", null);
        AssertObservation(evidence, "expected", RelicVerificationSession.ExpectedPatched());
    }

    [Fact]
    public void Reset_RevertsActiveOverrideClearsHistory_AndIsIdempotent()
    {
        FakeRelicIO io = new FakeRelicIO();
        RelicVerificationSession session = new RelicVerificationSession(io, "owner");

        RelicVerificationOutcome inactive = session.Reset();
        Assert.Equal("RESET_ALREADY_BASELINE", inactive.Status);
        Assert.True(inactive.Match);
        Assert.False(session.IsActive);
        Assert.Equal(0, io.RevertCalls);
        JObject inactiveEvidence = ParseEvidence(inactive);
        Assert.Equal("reset", (string?)inactiveEvidence["action"]);
        Assert.Contains("No override is active", (string?)inactiveEvidence["note"] ?? string.Empty);
        AssertObservation(inactiveEvidence, "baseline", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(inactiveEvidence, "patched", null);
        AssertObservation(inactiveEvidence, "reverted", null);

        session.Activate();
        RelicVerificationOutcome reset = session.Reset();

        Assert.Equal("RESET_REVERTED_BASELINE_RESTORED", reset.Status);
        Assert.True(reset.Match);
        Assert.False(session.IsActive);
        Assert.Equal(1, io.ApplyCalls);
        Assert.Equal(1, io.RevertCalls);
        JObject evidence = ParseEvidence(reset);
        Assert.Equal("reset", (string?)evidence["action"]);
        Assert.Equal("RESET_REVERTED_BASELINE_RESTORED", (string?)evidence["status"]);
        Assert.Equal(string.Empty, (string?)evidence["operationError"]);
        AssertObservation(evidence, "expected", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(evidence, "actual", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(evidence, "baseline", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(evidence, "patched", RelicVerificationSession.ExpectedPatched());
        AssertObservation(evidence, "reverted", RelicVerificationSession.ExpectedBaseline());

        RelicVerificationOutcome repeated = session.Reset();
        Assert.Equal("RESET_ALREADY_BASELINE", repeated.Status);
        Assert.True(repeated.Match);
        Assert.Equal(1, io.RevertCalls);
        JObject repeatedEvidence = ParseEvidence(repeated);
        AssertObservation(repeatedEvidence, "patched", null);
        AssertObservation(repeatedEvidence, "reverted", null);
        AssertObservation(repeatedEvidence, "baseline", RelicVerificationSession.ExpectedBaseline());

        RelicVerificationOutcome observed = session.Observe();
        Assert.Equal("BASELINE_OBSERVED", observed.Status);
        JObject observedEvidence = ParseEvidence(observed);
        AssertObservation(observedEvidence, "patched", null);
        AssertObservation(observedEvidence, "reverted", null);
    }

    [Theory]
    [InlineData("success-without-restore", "RESET_REVERTED_BASELINE_MISMATCH", false, "", false)]
    [InlineData("failure-without-restore", "RESET_REVERT_CALL_FAILED", false, "reset-denied", false)]
    [InlineData("failure-with-restore", "RESET_REVERT_CALL_FAILED_BASELINE_OBSERVED", true, "reset-denied", true)]
    [InlineData("throws", "RESET_REVERT_CALL_FAILED", false, "InvalidOperationException:revert-boom", false)]
    public void Reset_ReportsFailureOrMismatch_AndClearsHistoryOnlyWhenRevertCallSucceeded(
        string caseName,
        string expectedStatus,
        bool expectedMatch,
        string expectedError,
        bool expectRestored)
    {
        FakeRelicIO io = new FakeRelicIO();
        switch (caseName)
        {
            case "success-without-restore":
                io.RevertMutatesLive = false;
                break;
            case "failure-without-restore":
                io.RevertMutatesLive = false;
                io.RevertResult = RelicVerificationOperationResult.Failed("reset-denied");
                break;
            case "failure-with-restore":
                io.RevertResult = RelicVerificationOperationResult.Failed("reset-denied");
                break;
            case "throws":
                io.ThrowOnRevert = true;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(caseName), caseName, "Unknown reset case");
        }
        RelicVerificationSession session = new RelicVerificationSession(io, "owner");
        session.Activate();

        RelicVerificationOutcome outcome = session.Reset();

        Assert.Equal(expectedStatus, outcome.Status);
        Assert.Equal(expectedMatch, outcome.Match);
        bool callSucceeded = expectedError.Length == 0;
        Assert.Equal(!callSucceeded, session.IsActive);
        Assert.Equal(1, io.ApplyCalls);
        Assert.Equal(1, io.RevertCalls);
        JObject evidence = ParseEvidence(outcome);
        Assert.Equal("reset", (string?)evidence["action"]);
        Assert.Equal(expectedError, (string?)evidence["operationError"]);
        RelicVerificationObservation observedAfterReset = expectRestored
            ? RelicVerificationSession.ExpectedBaseline()
            : RelicVerificationSession.ExpectedPatched();
        AssertObservation(evidence, "expected", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(evidence, "actual", observedAfterReset);
        AssertObservation(evidence, "baseline", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(evidence, "patched", RelicVerificationSession.ExpectedPatched());
        AssertObservation(evidence, "reverted", observedAfterReset);

        RelicVerificationOutcome after = session.Observe();
        string expectedAfterStatus = callSucceeded
            ? (expectRestored ? "BASELINE_OBSERVED" : "BASELINE_MISMATCH")
            : (expectRestored ? "ACTIVE_PATCH_MISMATCH" : "ACTIVE_PATCH_OBSERVED");
        Assert.Equal(expectedAfterStatus, after.Status);
        JObject afterEvidence = ParseEvidence(after);
        if (callSucceeded)
        {
            AssertObservation(afterEvidence, "baseline", observedAfterReset);
            AssertObservation(afterEvidence, "patched", null);
            AssertObservation(afterEvidence, "reverted", null);
        }
        else
        {
            AssertObservation(afterEvidence, "baseline", RelicVerificationSession.ExpectedBaseline());
            AssertObservation(afterEvidence, "patched", RelicVerificationSession.ExpectedPatched());
            AssertObservation(afterEvidence, "reverted", observedAfterReset);
        }
        Assert.Equal(1, io.RevertCalls);
    }

    [Fact]
    public void Reset_FailureRetainsOwnership_ThenRetrySucceedsAndClearsHistory()
    {
        FakeRelicIO io = new FakeRelicIO { RevertResult = RelicVerificationOperationResult.Failed("reset-denied") };
        RelicVerificationSession session = new RelicVerificationSession(io, "owner");
        session.Activate();

        RelicVerificationOutcome failed = session.Reset();

        Assert.Equal("RESET_REVERT_CALL_FAILED_BASELINE_OBSERVED", failed.Status);
        Assert.True(session.IsActive);
        Assert.Equal(1, io.RevertCalls);
        Assert.Contains("harness state is retained", (string?)ParseEvidence(failed)["note"] ?? string.Empty);

        RelicVerificationOutcome repeatedActivate = session.Activate();
        Assert.Equal("ALREADY_ACTIVE_PATCH_MISMATCH", repeatedActivate.Status);
        Assert.Equal(1, io.ApplyCalls);

        io.RevertResult = null;
        RelicVerificationOutcome retried = session.Reset();

        Assert.Equal("RESET_REVERTED_BASELINE_RESTORED", retried.Status);
        Assert.True(retried.Match);
        Assert.False(session.IsActive);
        Assert.Equal(2, io.RevertCalls);
        AssertObservation(ParseEvidence(retried), "baseline", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(ParseEvidence(retried), "patched", RelicVerificationSession.ExpectedPatched());
        AssertObservation(ParseEvidence(retried), "reverted", RelicVerificationSession.ExpectedBaseline());

        RelicVerificationOutcome cleared = session.Observe();
        Assert.Equal("BASELINE_OBSERVED", cleared.Status);
        JObject clearedEvidence = ParseEvidence(cleared);
        AssertObservation(clearedEvidence, "baseline", RelicVerificationSession.ExpectedBaseline());
        AssertObservation(clearedEvidence, "patched", null);
        AssertObservation(clearedEvidence, "reverted", null);
    }

    [Fact]
    public void IoExceptionsAndNullResults_AreReportedAsEvidenceInsteadOfThrown()
    {
        FakeRelicIO observingIo = new FakeRelicIO { ThrowOnObserve = true };
        RelicVerificationSession observing = new RelicVerificationSession(observingIo, "owner");
        RelicVerificationOutcome observeOutcome = observing.Observe();
        Assert.Equal("BASELINE_MISMATCH", observeOutcome.Status);
        Assert.False(observeOutcome.Match);
        JObject observeEvidence = ParseEvidence(observeOutcome);
        JObject actual = Assert.IsType<JObject>(observeEvidence["actual"]);
        Assert.Equal("InvalidOperationException:observe-boom", (string?)actual["error"]);
        Assert.False((bool)actual["inventoryReady"]!);
        Assert.Equal(0, observingIo.ApplyCalls);
        Assert.Equal(0, observingIo.RevertCalls);
        Assert.Equal("ACTIVATE_REFUSED_INVENTORY_UNAVAILABLE", observing.Activate().Status);
        Assert.Equal(0, observingIo.ApplyCalls);

        FakeRelicIO nullObservationIo = new FakeRelicIO { ReturnNullObservation = true };
        RelicVerificationSession nullObservation = new RelicVerificationSession(nullObservationIo, "owner");
        RelicVerificationOutcome nullObservationOutcome = nullObservation.Observe();
        Assert.Equal("BASELINE_MISMATCH", nullObservationOutcome.Status);
        JObject nullActual = Assert.IsType<JObject>(ParseEvidence(nullObservationOutcome)["actual"]);
        Assert.Equal("MissingObservation", (string?)nullActual["error"]);

        FakeRelicIO nullApplyIo = new FakeRelicIO { ReturnNullApplyResult = true };
        RelicVerificationSession nullApply = new RelicVerificationSession(nullApplyIo, "owner");
        RelicVerificationOutcome nullApplyOutcome = nullApply.Activate();
        Assert.Equal("APPLIED_CALL_FAILED_PATCH_OBSERVED", nullApplyOutcome.Status);
        Assert.True(nullApplyOutcome.Match);
        Assert.Equal("MissingApplyResult", (string?)ParseEvidence(nullApplyOutcome)["operationError"]);

        FakeRelicIO nullRevertIo = new FakeRelicIO();
        RelicVerificationSession nullRevert = new RelicVerificationSession(nullRevertIo, "owner");
        nullRevert.Activate();
        nullRevertIo.ReturnNullRevertResult = true;
        RelicVerificationOutcome nullRevertOutcome = nullRevert.Revert();
        Assert.Equal("REVERT_CALL_FAILED_BASELINE_OBSERVED", nullRevertOutcome.Status);
        Assert.True(nullRevertOutcome.Match);
        Assert.True(nullRevert.IsActive);
        Assert.Equal("MissingRevertResult", (string?)ParseEvidence(nullRevertOutcome)["operationError"]);
    }

    [Fact]
    public void Quote_EscapesJsonSyntaxControlsAndLineSeparators()
    {
        Assert.Equal("\"\"", RelicVerificationJson.Quote(null));
        Assert.Equal("\"\"", RelicVerificationJson.Quote(string.Empty));
        Assert.Equal("\"plain\"", RelicVerificationJson.Quote("plain"));
        Assert.Equal("\"a\\\"b\"", RelicVerificationJson.Quote("a\"b"));
        Assert.Equal("\"a\\\\b\"", RelicVerificationJson.Quote("a\\b"));
        Assert.Equal("\"\\b\\f\\n\\r\\t\"", RelicVerificationJson.Quote("\b\f\n\r\t"));
        Assert.Equal("\"\\u0001\\u001f\"", RelicVerificationJson.Quote("\u0001\u001f"));
        Assert.Equal("\"\\u2028\\u2029\"", RelicVerificationJson.Quote("\u2028\u2029"));
    }

    [Fact]
    public void EvidenceLine_EscapesHostileTextAndRemainsOneParseableJsonRecord()
    {
        RelicVerificationObservation expected = RelicVerificationSession.ExpectedBaseline();
        RelicVerificationObservation actual = RelicVerificationSession.ExpectedBaseline();
        actual.Error = "bad\"quote\nnext\\path";

        string line = RelicVerificationJson.BuildEvidenceLine(
            "own\"er\nline",
            "observe",
            "BASELINE_MISMATCH",
            expected,
            null,
            null,
            expected,
            actual,
            false,
            "err\"or\nline",
            "note\twith\r\nbreaks");

        Assert.StartsWith(MarkerPrefix, line);
        Assert.DoesNotContain("\n", line);
        Assert.DoesNotContain("\r", line);
        Assert.DoesNotContain("\t", line);
        JObject evidence = JObject.Parse(line.Substring(MarkerPrefix.Length));
        Assert.Equal("own\"er\nline", (string?)evidence["owner"]);
        Assert.Equal("err\"or\nline", (string?)evidence["operationError"]);
        Assert.Equal("note\twith\r\nbreaks", (string?)evidence["note"]);
        Assert.False((bool)evidence["match"]!);
        AssertObservation(evidence, "expected", expected);
        AssertObservation(evidence, "actual", actual);
        AssertObservation(evidence, "baseline", expected);
        AssertObservation(evidence, "patched", null);
        AssertObservation(evidence, "reverted", null);
    }

    [Fact]
    public void RuntimeAdapter_IsTestModOnly_AndUsesPublicInPlacePathWithReadOnlyFlagQueries()
    {
        Assembly testMod = typeof(EffectProbe).Assembly;
        Assembly production = typeof(Blasphemous.Framework.Stats.ItemExtensions.VanillaItemEffectExtensions).Assembly;
        Assembly tests = typeof(RelicVerificationSession).Assembly;
        const string harnessNamespace = "Blasphemous.Framework.Stats.TestMod.RelicVerification.";

        Type? adapter = testMod.GetType(harnessNamespace + "UnityRelicVerificationIO", false);
        Assert.NotNull(adapter);
        Assert.True(adapter!.IsNotPublic);
        Assert.NotNull(testMod.GetType(harnessNamespace + "RelicVerificationSession", false));
        Assert.NotNull(testMod.GetType(harnessNamespace + "RelicVerificationCatalog", false));
        Assert.Null(production.GetType(harnessNamespace + "UnityRelicVerificationIO", false));
        Assert.Null(production.GetType(harnessNamespace + "RelicVerificationSession", false));
        Assert.Null(tests.GetType(harnessNamespace + "UnityRelicVerificationIO", false));
        Assert.NotNull(tests.GetType(harnessNamespace + "RelicVerificationSession", false));

        List<MethodBase> calls = AllTypes(adapter).SelectMany(AllMethods)
            .Where(method => method.GetMethodBody() != null)
            .SelectMany(method => ReadInstructions(method))
            .Select(instruction => instruction.Operand)
            .OfType<MethodBase>()
            .ToList();

        string inventoryItemData = typeof(InventoryItemData).FullName!;
        List<MethodBase> inventoryCalls = calls.Where(method => method.DeclaringType?.FullName == inventoryItemData).ToList();
        Assert.Contains(inventoryCalls, method => method.Name == "GetValueFrom");
        Assert.Contains(inventoryCalls, method => method.Name == "SetValueToAllTargets");
        Assert.Contains(inventoryCalls, method => method.Name == "RevertValueToAllTargets");
        Assert.All(inventoryCalls, method => Assert.True(
            method.Name == ".ctor" || method.Name == "GetValueFrom" || method.Name == "SetValueToAllTargets" || method.Name == "RevertValueToAllTargets",
            "Unexpected InventoryItemData member call: " + method.Name));
        Assert.True(!calls.Any(method => method.Name == "SetFlag"), Unexpected(calls, method => method.Name == "SetFlag"));
        Assert.True(!calls.Any(method =>
            method.Name == "SetValueTo" || method.Name == "RevertValueTo" || method.Name == "GetValueFromFirstTarget" || method.Name == "TryGetTargets"),
            Unexpected(calls, method => method.Name == "SetValueTo" || method.Name == "RevertValueTo" || method.Name == "GetValueFromFirstTarget" || method.Name == "TryGetTargets"));
        Assert.True(!calls.Any(method => method.DeclaringType != null
            && (method.DeclaringType.Name == "ItemPatchApplier" || method.DeclaringType.Name == "PatchSession" || method.DeclaringType.Name == "TraverseUtils")),
            Unexpected(calls, method => method.DeclaringType != null
            && (method.DeclaringType.Name == "ItemPatchApplier" || method.DeclaringType.Name == "PatchSession" || method.DeclaringType.Name == "TraverseUtils")));
        // Error text uses exception.GetType().Name, which resolves to MemberInfo.get_Name. Any other
        // System.Reflection call would indicate reflection-based access to game state.
        Assert.True(!calls.Any(method =>
            method.DeclaringType?.Namespace?.StartsWith("System.Reflection", StringComparison.Ordinal) == true
            && method.Name != "get_Name"),
            Unexpected(calls, method => method.DeclaringType?.Namespace?.StartsWith("System.Reflection", StringComparison.Ordinal) == true
            && method.Name != "get_Name"));
        Assert.Contains(calls, method => method.Name == "GetFlag");
        Assert.Contains(calls, method => method.Name == "GetRelic");
        Assert.Contains(calls, method => method.Name == "IsRelicOwned");
        Assert.Contains(calls, method => method.Name == "IsRelicEquipped");
        Assert.Contains(calls, method => method.Name == ".ctor" && method.DeclaringType?.Name == "ItemFlagValues");
    }

    [Fact]
    public void ConsoleCommand_ExposesAllExplicitScenarioOperationsThroughTheSession()
    {
        Assembly testMod = typeof(EffectProbe).Assembly;
        Type? command = testMod.GetType("Blasphemous.Framework.Stats.TestMod.Commands.TestModCommand", false);
        Assert.NotNull(command);
        Assert.NotNull(command!.GetMethod("SubCommand_Relic", InstanceNonPublic | BindingFlags.DeclaredOnly));

        List<MethodBase> calls = AllTypes(command).SelectMany(AllMethods)
            .Where(method => method.GetMethodBody() != null)
            .SelectMany(method => ReadInstructions(method))
            .Select(instruction => instruction.Operand)
            .OfType<MethodBase>()
            .ToList();

        const string sessionType = "Blasphemous.Framework.Stats.TestMod.RelicVerification.RelicVerificationSession";
        foreach (string operation in new[] { "Status", "Activate", "Observe", "Revert", "Reset" })
        {
            Assert.Contains(calls, method => method.DeclaringType?.FullName == sessionType
                && method.DeclaringType.Assembly == testMod
                && method.Name == operation);
        }
        Assert.Contains(calls, method => method.DeclaringType?.FullName == "Blasphemous.Framework.Stats.TestMod.RelicVerification.RelicVerificationCatalog"
            && method.DeclaringType.Assembly == testMod
            && method.Name == "BuildLine");
    }

    [Fact]
    public void ConsoleLines_StayWithinTheBoundedConsoleLengthForRepresentativeOutcomes()
    {
        FakeRelicIO io = new FakeRelicIO();
        RelicVerificationSession session = new RelicVerificationSession(io, "owner");
        List<RelicVerificationOutcome> outcomes = new List<RelicVerificationOutcome>
        {
            session.Status(),
            session.Observe(),
            session.Activate(),
            session.Activate(),
            session.Observe(),
            session.Revert(),
            session.Revert(),
            session.Reset(),
        };
        io.Live.TestFlag = true;
        outcomes.Add(session.Observe());
        foreach (RelicVerificationOutcome outcome in outcomes)
        {
            Assert.True(outcome.ConsoleLine.Length <= 240, "Console line exceeded bounded length: " + outcome.ConsoleLine.Length);
            Assert.DoesNotContain("\r", outcome.ConsoleLine);
            Assert.DoesNotContain("\n", outcome.ConsoleLine);
            Assert.StartsWith("[statstest] relic " + outcome.Action + ": status=" + outcome.Status, outcome.ConsoleLine);
            Assert.Contains("evidence=[StatsRelic] JSON in BepInEx log", outcome.ConsoleLine);
            ParseEvidence(outcome);
        }
    }

    private static JObject ParseEvidence(RelicVerificationOutcome outcome)
    {
        Assert.StartsWith(MarkerPrefix, outcome.EvidenceLine);
        Assert.DoesNotContain("\r", outcome.EvidenceLine);
        Assert.DoesNotContain("\n", outcome.EvidenceLine);
        Assert.True(outcome.ConsoleLine.Length <= 240, "Console line exceeded bounded length: " + outcome.ConsoleLine.Length);
        return JObject.Parse(outcome.EvidenceLine.Substring(MarkerPrefix.Length));
    }

    private static void AssertObservation(JObject evidence, string name, RelicVerificationObservation? expected)
    {
        Assert.True(evidence.TryGetValue(name, out JToken? token), "Missing evidence field " + name);
        if (expected == null)
        {
            Assert.NotNull(token);
            Assert.Equal(JTokenType.Null, token!.Type);
            return;
        }
        JObject actual = Assert.IsType<JObject>(token);
        Assert.Equal(expected.InventoryReady, (bool)actual["inventoryReady"]!);
        Assert.Equal(expected.Owned, (bool)actual["owned"]!);
        Assert.Equal(expected.Equipped, (bool)actual["equipped"]!);
        Assert.Equal(expected.ItemFlagCount, (int)actual["itemFlagCount"]!);
        Assert.Equal(expected.FlagName, (string?)actual["flagName"]);
        Assert.Equal(expected.FlagsRead, (bool)actual["flagsRead"]!);
        Assert.Equal(expected.RevealFlag, (bool)actual["revealFlag"]!);
        Assert.Equal(expected.TestFlag, (bool)actual["testFlag"]!);
        Assert.Equal(expected.Error, (string?)actual["error"]);
    }

    private static JObject Row(JArray rows, string relicId)
    {
        return Assert.IsType<JObject>(rows.Single(row => (string?)row["relicId"] == relicId));
    }

    private static string Unexpected(List<MethodBase> calls, Func<MethodBase, bool> predicate)
    {
        return "Unexpected adapter calls: " + string.Join(", ", calls.Where(predicate).Select(method => method.DeclaringType?.FullName + "." + method.Name));
    }

    private static RelicVerificationObservation Copy(RelicVerificationObservation source)
    {
        return new RelicVerificationObservation
        {
            InventoryReady = source.InventoryReady,
            Owned = source.Owned,
            Equipped = source.Equipped,
            ItemFlagCount = source.ItemFlagCount,
            FlagName = source.FlagName,
            FlagsRead = source.FlagsRead,
            RevealFlag = source.RevealFlag,
            TestFlag = source.TestFlag,
            Error = source.Error,
        };
    }

    private sealed class FakeRelicIO : IRelicVerificationIO
    {
        internal RelicVerificationObservation Live = Copy(RelicVerificationSession.ExpectedBaseline());
        internal int ApplyCalls;
        internal int RevertCalls;
        internal bool ApplyMutatesLive = true;
        internal bool RevertMutatesLive = true;
        internal RelicVerificationOperationResult? ApplyResult;
        internal RelicVerificationOperationResult? RevertResult;
        internal bool ThrowOnObserve;
        internal bool ThrowOnApply;
        internal bool ThrowOnRevert;
        internal bool ReturnNullObservation;
        internal bool ReturnNullApplyResult;
        internal bool ReturnNullRevertResult;

        public RelicVerificationObservation Observe()
        {
            if (ThrowOnObserve) throw new InvalidOperationException("observe-boom");
            if (ReturnNullObservation) return null!;
            return Copy(Live);
        }

        public RelicVerificationOperationResult ApplyOverride()
        {
            ApplyCalls++;
            if (ThrowOnApply) throw new InvalidOperationException("apply-boom");
            if (ApplyMutatesLive) Live = Copy(RelicVerificationSession.ExpectedPatched());
            if (ReturnNullApplyResult) return null!;
            return ApplyResult ?? RelicVerificationOperationResult.Ok();
        }

        public RelicVerificationOperationResult RevertOverride()
        {
            RevertCalls++;
            if (ThrowOnRevert) throw new InvalidOperationException("revert-boom");
            if (RevertMutatesLive) Live = Copy(RelicVerificationSession.ExpectedBaseline());
            if (ReturnNullRevertResult) return null!;
            return RevertResult ?? RelicVerificationOperationResult.Ok();
        }
    }

    private static IEnumerable<Type> AllTypes(Type root)
    {
        yield return root;
        foreach (Type nested in root.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
        {
            foreach (Type descendant in AllTypes(nested)) yield return descendant;
        }
    }

    private static IEnumerable<MethodBase> AllMethods(Type type)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        foreach (MethodInfo method in type.GetMethods(flags)) yield return method;
        foreach (ConstructorInfo constructor in type.GetConstructors(flags)) yield return constructor;
        if (type.TypeInitializer != null) yield return type.TypeInitializer;
    }

    private static List<IlInstruction> ReadInstructions(MethodBase method)
    {
        MethodBody body = method.GetMethodBody()!;
        byte[] il = body.GetILAsByteArray()!;
        Module module = method.Module;
        Type[]? typeArguments = method.DeclaringType != null && method.DeclaringType.IsGenericType
            ? method.DeclaringType.GetGenericArguments() : null;
        Type[]? methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
        List<IlInstruction> instructions = new List<IlInstruction>();
        int offset = 0;
        while (offset < il.Length)
        {
            OpCode code = il[offset] == 0xFE ? MultiByteOpCodes[il[offset + 1]] : SingleByteOpCodes[il[offset]];
            Assert.True(code.Size > 0, "Unknown IL opcode in " + method.DeclaringType + "." + method.Name);
            offset += code.Size;
            object? operand = null;
            switch (code.OperandType)
            {
                case OperandType.InlineNone:
                    break;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                    offset += 1;
                    break;
                case OperandType.InlineVar:
                    offset += 2;
                    break;
                case OperandType.InlineBrTarget:
                case OperandType.InlineI:
                case OperandType.InlineSig:
                case OperandType.ShortInlineR:
                    offset += 4;
                    break;
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    offset += 8;
                    break;
                case OperandType.InlineSwitch:
                    int count = BitConverter.ToInt32(il, offset);
                    offset += 4 + (count * 4);
                    break;
                case OperandType.InlineString:
                    offset += 4;
                    break;
                case OperandType.InlineField:
                case OperandType.InlineType:
                    offset += 4;
                    break;
                case OperandType.InlineMethod:
                    operand = module.ResolveMethod(BitConverter.ToInt32(il, offset), typeArguments, methodArguments);
                    offset += 4;
                    break;
                case OperandType.InlineTok:
                    operand = module.ResolveMember(BitConverter.ToInt32(il, offset), typeArguments, methodArguments);
                    offset += 4;
                    break;
                default:
                    throw new InvalidOperationException("Unsupported IL operand type " + code.OperandType);
            }
            instructions.Add(new IlInstruction(code, operand));
        }
        return instructions;
    }

    private static readonly OpCode[] SingleByteOpCodes = new OpCode[256];
    private static readonly OpCode[] MultiByteOpCodes = new OpCode[256];

    static RelicVerificationHarnessTests()
    {
        foreach (FieldInfo field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            OpCode code = (OpCode)field.GetValue(null)!;
            ushort value = unchecked((ushort)code.Value);
            if (code.Size == 1) SingleByteOpCodes[value] = code;
            else MultiByteOpCodes[value & 0xff] = code;
        }
    }

    private sealed class IlInstruction
    {
        internal IlInstruction(OpCode code, object? operand)
        {
            Code = code;
            Operand = operand;
        }

        internal OpCode Code { get; }
        internal object? Operand { get; }
    }
}
