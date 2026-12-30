using System;
using Blasphemous.Framework.Stats.TestModBeads.Core;
using Xunit;

namespace Blasphemous.Framework.Stats.TestModBeads.Tests;

/// <summary>
/// Pure state-machine tests linked against the same Core sources as the runtime and policy. These
/// transition the shared AcceptanceState helper directly; no Unity, game, plugin, or production
/// runtime object is instantiated, and a synthetic passing fixture is only an offline policy guard.
/// </summary>
public class AcceptanceStateMachineTests
{
    private static FactCheck Matched(string code)
    {
        return new FactCheck { Status = CheckStatus.Matched, Code = code, Expected = "expected fixture fact", Observed = "observed fixture fact" };
    }

    private static AcceptanceEvidence FixtureEvidence()
    {
        return new AcceptanceEvidence
        {
            ScenarioId = "bead-unconditional-rb06-strength-rewrite",
            ProfileIdentity = "offline-fixture-profile",
            FrameworkIdentity = "assembly=StatsFramework sha256=offline-fixture",
            ConsumerIdentity = "assembly=Blasphemous.Framework.Stats.TestModBeads sha256=offline-fixture",
            FrameworkIdentityAvailable = true,
            ConsumerIdentityAvailable = true,
            ArchiveIdentity = "filename=fixture.zip size-bytes=123 sha256=offline-fixture",
            ArchiveIdentityAvailable = true,
            ObservationOrigin = ObservationOrigin.RealGame,
            ApplyRequested = true,
            CleanupRequested = true,
            ActiveCheck = Matched("ACTIVE_REWRITE_OBSERVED"),
            CleanupCheck = Matched("CLEANUP_RESTORED_BASELINE"),
            Scene = "loaded=true current=current-scene prepared=none",
            SaveState = "lifecycle=level-loaded"
        };
    }

    private static void ReachActiveObserved(out AcceptanceState state, out AcceptanceEvidence evidence)
    {
        state = new AcceptanceState();
        evidence = FixtureEvidence();
        state.FreshSelect(evidence);
        state.IssueWrite(AcceptancePhase.Preparing);
        state.CapturePreparedContext("old-prepared-scene", 3, 4);
        state.DischargeWriteObligation();
        state.SetPhase(AcceptancePhase.Prepared);
        state.IssueWrite(AcceptancePhase.Applying);
        evidence.ActiveCheck = Matched("ACTIVE_REWRITE_OBSERVED");
        state.SetPhase(AcceptancePhase.ActiveObserved);
    }

    private static void BeginCleanupAttempt(AcceptanceState state, AcceptanceEvidence evidence)
    {
        Assert.True(state.BeginCleanup());
        Assert.Equal(AcceptancePhase.CleanupPending, state.Phase);
        evidence.CleanupRequested = true;
        evidence.CleanupCheck = new FactCheck { Status = CheckStatus.NotObserved, Code = "CLEANUP_NOT_OBSERVED", Observed = "attempt pending" };
    }

    private static void CompleteMatchedCleanupRetry(AcceptanceState state, AcceptanceEvidence evidence)
    {
        Assert.True(state.WriteObligationPending);
        BeginCleanupAttempt(state, evidence);
        evidence.CleanupCheck = Matched("CLEANUP_RESTORED_BASELINE");
        Assert.True(state.ConfirmCleanup());
        Assert.Equal(AcceptancePhase.Cleaned, state.Phase);
        Assert.False(state.WriteObligationPending);
    }

    [Fact]
    public void OfflineControl_ActiveMatchedThenCleanupMatched_ReachesOnlyThePolicyPassFixture()
    {
        AcceptanceState state;
        AcceptanceEvidence evidence;
        ReachActiveObserved(out state, out evidence);
        Assert.Equal(AcceptancePhase.ActiveObserved, state.Phase);
        Assert.True(state.WriteObligationPending);
        BeginCleanupAttempt(state, evidence);
        evidence.CleanupCheck = Matched("CLEANUP_RESTORED_BASELINE");
        Assert.True(state.ConfirmCleanup());
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal(AcceptanceVerdict.Pass, decision.Verdict);
        Assert.Equal("REAL_GAME_ACTIVE_AND_CLEANUP_CONFIRMED", decision.Code);
    }

    [Theory]
    [InlineData("CLEANUP_FACADE_EXCEPTION")]
    [InlineData("PUBLIC_OBSERVATION_UNAVAILABLE")]
    [InlineData("CLEANUP_RUNTIME_CLEANUP_FAILED")]
    [InlineData("CLEANUP_RUNTIME_SCOPE_STILL_OWNED")]
    [InlineData("CLEANUP_NATIVE_MISMATCH")]
    public void CleanupFailure_IsMonotonic_AndMatchedCleanupRetryNeverPasses(string firstCode)
    {
        AcceptanceState state;
        AcceptanceEvidence evidence;
        ReachActiveObserved(out state, out evidence);
        BeginCleanupAttempt(state, evidence);
        Assert.True(state.RecordCleanupFailure(evidence, firstCode, "first cleanup failure at " + firstCode));
        state.SetPhase(AcceptancePhase.CleanupIncomplete);
        state.SetMetadataFrozen(true);
        Assert.False(state.RecordCleanupFailure(evidence, "LATER_CLEANUP_FAILURE", "a later failure must not replace the first"));
        Assert.False(state.RecordFailure(evidence, "ANOTHER_LATER_FAILURE", "a later failure must not replace the first"));

        Assert.Equal(firstCode, state.FailureCode);
        Assert.Equal(firstCode, state.FirstCleanupNonPassCode);
        Assert.Equal(firstCode, evidence.FailureCode);
        Assert.Equal(firstCode, evidence.FirstCleanupNonPassCode);
        Assert.True(state.WriteObligationPending);
        Assert.True(state.ApplyIssued);

        CompleteMatchedCleanupRetry(state, evidence);
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal(AcceptanceVerdict.Fail, decision.Verdict);
        Assert.Equal(firstCode, decision.Code);
        Assert.Equal(firstCode, state.FailureCode);
        Assert.Equal(firstCode, state.FirstCleanupNonPassCode);
        Assert.Equal(firstCode, evidence.FailureCode);
        Assert.Equal(firstCode, evidence.FirstCleanupNonPassCode);
    }

    [Theory]
    [InlineData("CLEANUP_OBSERVATION_TIMED_OUT")]
    [InlineData("CLEANUP_NATIVE_OBSERVATION_UNAVAILABLE")]
    [InlineData("CLEANUP_BASELINE_INVALIDATED")]
    [InlineData("CLEANUP_BASELINE_NOT_CAPTURED")]
    public void CleanupNonPassHistory_IsIrreversible_AndMatchedCleanupRetryRemainsNotObserved(string firstCode)
    {
        AcceptanceState state;
        AcceptanceEvidence evidence;
        ReachActiveObserved(out state, out evidence);
        BeginCleanupAttempt(state, evidence);
        Assert.True(state.RecordCleanupNonPass(evidence, firstCode, "unconfirmed cleanup at " + firstCode));
        state.SetPhase(AcceptancePhase.CleanupIncomplete);
        state.SetMetadataFrozen(true);
        Assert.False(state.RecordCleanupNonPass(evidence, "LATER_NON_PASS", "a later non-pass must not replace the first"));
        Assert.Equal(firstCode, state.FirstCleanupNonPassCode);
        Assert.Equal(firstCode, evidence.FirstCleanupNonPassCode);
        Assert.Equal(string.Empty, state.FailureCode);
        Assert.Equal(string.Empty, evidence.FailureCode);
        Assert.True(state.WriteObligationPending);

        CompleteMatchedCleanupRetry(state, evidence);
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal(AcceptanceVerdict.NotObserved, decision.Verdict);
        Assert.NotEqual(AcceptanceVerdict.Pass, decision.Verdict);
        Assert.Equal(firstCode, decision.Code);
        Assert.Equal(firstCode, state.FirstCleanupNonPassCode);
        Assert.Equal(firstCode, evidence.FirstCleanupNonPassCode);
    }

    [Fact]
    public void CleanupBlocker_PrecedesFailure_WhileFailureSurvivesBlockerClearanceAndRetry()
    {
        AcceptanceState state;
        AcceptanceEvidence evidence;
        ReachActiveObserved(out state, out evidence);
        BeginCleanupAttempt(state, evidence);
        Assert.True(state.RecordCleanupFailure(evidence, "PUBLIC_OBSERVATION_UNAVAILABLE", "public observation threw during cleanup"));
        evidence.BlockerCode = "PUBLIC_OBSERVATION_UNAVAILABLE";
        evidence.BlockerReason = "Public observation threw; verdict is BLOCKED.";
        state.SetPhase(AcceptancePhase.CleanupIncomplete);
        state.SetMetadataFrozen(true);

        VerdictDecision blocked = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal(AcceptanceVerdict.Blocked, blocked.Verdict);
        Assert.Equal("PUBLIC_OBSERVATION_UNAVAILABLE", blocked.Code);

        evidence.BlockerCode = string.Empty;
        evidence.BlockerReason = string.Empty;
        CompleteMatchedCleanupRetry(state, evidence);
        VerdictDecision failed = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal(AcceptanceVerdict.Fail, failed.Verdict);
        Assert.Equal("PUBLIC_OBSERVATION_UNAVAILABLE", failed.Code);
        Assert.Equal("PUBLIC_OBSERVATION_UNAVAILABLE", state.FailureCode);
        Assert.Equal("PUBLIC_OBSERVATION_UNAVAILABLE", evidence.FailureCode);
        Assert.Equal("PUBLIC_OBSERVATION_UNAVAILABLE", state.FirstCleanupNonPassCode);
    }

    [Fact]
    public void FirstCleanupHistory_RemainsTheFirstUnknownAttempt_EvenIfLaterAttemptFailsHard()
    {
        AcceptanceState state;
        AcceptanceEvidence evidence;
        ReachActiveObserved(out state, out evidence);
        BeginCleanupAttempt(state, evidence);
        Assert.True(state.RecordCleanupNonPass(evidence, "CLEANUP_OBSERVATION_TIMED_OUT", "first cleanup observation timed out"));
        state.SetPhase(AcceptancePhase.CleanupIncomplete);
        BeginCleanupAttempt(state, evidence);
        Assert.True(state.RecordCleanupFailure(evidence, "CLEANUP_NATIVE_MISMATCH", "retry observed native mismatch"));
        state.SetPhase(AcceptancePhase.CleanupFailedEvidence);
        CompleteMatchedCleanupRetry(state, evidence);
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal("CLEANUP_NATIVE_MISMATCH", state.FailureCode);
        Assert.Equal("CLEANUP_NATIVE_MISMATCH", evidence.FailureCode);
        Assert.Equal("CLEANUP_OBSERVATION_TIMED_OUT", state.FirstCleanupNonPassCode);
        Assert.Equal("CLEANUP_OBSERVATION_TIMED_OUT", evidence.FirstCleanupNonPassCode);
        Assert.Equal(AcceptanceVerdict.Fail, decision.Verdict);
        Assert.Equal("CLEANUP_NATIVE_MISMATCH", decision.Code);
    }

    [Fact]
    public void ProfileGate_LocksAfterAnyIssuedWrite_IncludingPreparedAfterBootstrapObligationDischarged()
    {
        AcceptanceState state = new AcceptanceState();
        AcceptanceEvidence evidence = FixtureEvidence();
        state.FreshSelect(evidence);
        Assert.True(ProbeRules.ProfileGate(state.Phase, state.WriteObligationPending, state.ApplyIssued).Allowed);

        state.IssueWrite(AcceptancePhase.Preparing);
        ProbeGate preparing = ProbeRules.ProfileGate(state.Phase, state.WriteObligationPending, state.ApplyIssued);
        Assert.False(preparing.Allowed);
        Assert.Equal("PROFILE_LOCKED", preparing.Code);

        state.CapturePreparedContext("prepared-scene", 3, 4);
        state.DischargeWriteObligation();
        state.SetPhase(AcceptancePhase.Prepared);
        Assert.False(state.WriteObligationPending);
        Assert.True(state.ApplyIssued);
        ProbeGate prepared = ProbeRules.ProfileGate(state.Phase, state.WriteObligationPending, state.ApplyIssued);
        Assert.False(prepared.Allowed);
        Assert.Equal("PROFILE_LOCKED", prepared.Code);

        state.FreshSelect(evidence);
        Assert.True(ProbeRules.ProfileGate(state.Phase, state.WriteObligationPending, state.ApplyIssued).Allowed);
        Assert.False(state.ApplyIssued);
    }

    [Fact]
    public void PhaseAndObligationTransitions_FollowTheSharedGateMatrix()
    {
        AcceptanceState state = new AcceptanceState();
        AcceptanceEvidence evidence = FixtureEvidence();
        state.FreshSelect(evidence);
        Assert.Equal(AcceptancePhase.Idle, state.Phase);
        Assert.True(ProbeRules.SelectGate(state.Phase, state.WriteObligationPending).Allowed);
        Assert.True(ProbeRules.PrepareGate(state.Phase, state.WriteObligationPending).Allowed);
        Assert.Equal("PREPARE_REQUIRED", ProbeRules.ApplyGate(state.Phase, state.WriteObligationPending, false).Code);

        state.IssueWrite(AcceptancePhase.Preparing);
        Assert.Equal(AcceptancePhase.Preparing, state.Phase);
        Assert.True(state.WriteObligationPending);
        Assert.True(state.ApplyIssued);
        Assert.Equal("CLEANUP_REQUIRED_BEFORE_SELECT", ProbeRules.SelectGate(state.Phase, state.WriteObligationPending).Code);
        Assert.Equal("CLEANUP_REQUIRED_BEFORE_REPREPARE", ProbeRules.PrepareGate(state.Phase, state.WriteObligationPending).Code);
        Assert.Equal("CLEANUP_REQUIRED_BEFORE_APPLY", ProbeRules.ApplyGate(state.Phase, state.WriteObligationPending, true).Code);

        state.CapturePreparedContext("prepared-scene", 3, 4);
        state.DischargeWriteObligation();
        state.SetPhase(AcceptancePhase.Prepared);
        Assert.False(state.WriteObligationPending);
        Assert.True(state.ApplyIssued);
        Assert.True(ProbeRules.ApplyGate(state.Phase, state.WriteObligationPending, true).Allowed);
        Assert.True(ProbeRules.SelectGate(state.Phase, state.WriteObligationPending).Allowed);
        Assert.True(ProbeRules.PrepareGate(state.Phase, state.WriteObligationPending).Allowed);

        state.IssueWrite(AcceptancePhase.Applying);
        Assert.Equal(AcceptancePhase.Applying, state.Phase);
        Assert.True(state.WriteObligationPending);
        Assert.Equal("CLEANUP_REQUIRED_BEFORE_APPLY", ProbeRules.ApplyGate(state.Phase, state.WriteObligationPending, true).Code);
        state.SetPhase(AcceptancePhase.ActiveObserved);
        Assert.True(state.WriteObligationPending);
        Assert.True(state.BeginCleanup());
        Assert.Equal(AcceptancePhase.CleanupPending, state.Phase);
        Assert.True(state.ConfirmCleanup());
        Assert.Equal(AcceptancePhase.Cleaned, state.Phase);
        Assert.False(state.WriteObligationPending);
        Assert.Equal("FRESH_SELECT_REQUIRED", ProbeRules.PrepareGate(state.Phase, state.WriteObligationPending).Code);
        Assert.Equal("PREPARE_REQUIRED", ProbeRules.ApplyGate(state.Phase, state.WriteObligationPending, true).Code);
        Assert.True(ProbeRules.SelectGate(state.Phase, state.WriteObligationPending).Allowed);
        Assert.False(state.ConfirmCleanup());
        Assert.False(state.BeginCleanup());
    }

    [Fact]
    public void FreshSelect_ClearsPreparedLifecycleFailureHistoryLocksAndOldPreparedScene()
    {
        AcceptanceState state;
        AcceptanceEvidence evidence;
        ReachActiveObserved(out state, out evidence);
        Assert.Equal("old-prepared-scene", state.PreparedScene);
        Assert.Equal(3, state.PreparedSceneEpoch);
        Assert.Equal(4, state.PreparedSaveEpoch);
        BeginCleanupAttempt(state, evidence);
        Assert.True(state.RecordCleanupFailure(evidence, "CLEANUP_FACADE_EXCEPTION", "first cleanup failure"));
        state.SetPhase(AcceptancePhase.CleanupIncomplete);
        state.SetMetadataFrozen(true);
        Assert.Equal("CLEANUP_FACADE_EXCEPTION", state.FailureCode);
        Assert.Equal("CLEANUP_FACADE_EXCEPTION", state.FirstCleanupNonPassCode);

        AcceptanceEvidence fresh = FixtureEvidence();
        state.FreshSelect(fresh);
        Assert.Equal(AcceptancePhase.Idle, state.Phase);
        Assert.False(state.WriteObligationPending);
        Assert.False(state.ApplyIssued);
        Assert.False(state.MetadataFrozen);
        Assert.Equal(string.Empty, state.FailureCode);
        Assert.Equal(string.Empty, state.FailureReason);
        Assert.Equal(string.Empty, state.FirstCleanupNonPassCode);
        Assert.Equal(string.Empty, state.FirstCleanupNonPassReason);
        Assert.Equal(string.Empty, state.PreparedScene);
        Assert.Equal(0, state.PreparedSceneEpoch);
        Assert.Equal(0, state.PreparedSaveEpoch);
        Assert.Equal(string.Empty, fresh.FailureCode);
        Assert.Equal(string.Empty, fresh.FailureReason);
        Assert.Equal(string.Empty, fresh.FirstCleanupNonPassCode);
        Assert.Equal(string.Empty, fresh.FirstCleanupNonPassReason);
        Assert.True(ProbeRules.ProfileGate(state.Phase, state.WriteObligationPending, state.ApplyIssued).Allowed);
        Assert.True(ProbeRules.SelectGate(state.Phase, state.WriteObligationPending).Allowed);
        Assert.True(ProbeRules.PrepareGate(state.Phase, state.WriteObligationPending).Allowed);

        fresh.Scene = "loaded=true current=current-scene prepared=" + (state.PreparedScene.Length == 0 ? "none" : state.PreparedScene)
            + " scene-epoch=7 prepared-scene-epoch=" + state.PreparedSceneEpoch;
        fresh.SaveState = "lifecycle=fresh-select save-epoch=8 prepared-save-epoch=" + state.PreparedSaveEpoch;
        string report = EvidenceReport.Format(fresh, AcceptanceVerdictPolicy.Decide(fresh));
        Assert.DoesNotContain("old-prepared-scene", report, StringComparison.Ordinal);
        Assert.Contains("prepared=none", report, StringComparison.Ordinal);
        Assert.Contains("prepared-scene-epoch=0", report, StringComparison.Ordinal);
        Assert.Contains("prepared-save-epoch=0", report, StringComparison.Ordinal);
    }
}
