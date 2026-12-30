using System;
using System.Collections.Generic;
using System.Linq;
using Blasphemous.Framework.Stats.TestModBeads.Core;
using Blasphemous.Framework.Stats.TestModBeads.Commands;
using Xunit;

namespace Blasphemous.Framework.Stats.TestModBeads.Tests;

public class PureAcceptancePolicyTests
{
    private static AcceptanceEvidence RealEvidence()
    {
        return new AcceptanceEvidence
        {
            ScenarioId = "bead-unconditional-rb06-strength-rewrite",
            ProfileIdentity = "authorized-disposable-profile-A",
            FrameworkIdentity = "assembly=StatsFramework version=1.0.0 sha256=abc",
            ConsumerIdentity = "assembly=Blasphemous.Framework.Stats.TestModBeads version=0.1.0 sha256=def",
            FrameworkIdentityAvailable = true,
            ConsumerIdentityAvailable = true,
            ArchiveIdentity = "filename=Blasphemous.Framework.Stats.TestModBeads.zip size-bytes=123 sha256=0123",
            ArchiveIdentityAvailable = true,
            Scene = "name=game-scene game-scene-loaded=true",
            SaveState = "lifecycle=LoadGame; inventory-state=owned=true,equipped=true",
            Actions = "prepare -> apply -> cleanup",
            SanitizedLog = "active observed; cleanup cleaned",
            ObservationOrigin = ObservationOrigin.RealGame,
            ApplyRequested = true,
            CleanupRequested = true,
            ActiveCheck = Matched("ACTIVE_REAL_GAME_OBSERVED", "active expected", "active observed"),
            CleanupCheck = Matched("CLEANUP_REAL_GAME_CONFIRMED", "cleanup expected", "cleanup observed")
        };
    }

    private static FactCheck Matched(string code, string expected, string observed)
    {
        return new FactCheck { Status = CheckStatus.Matched, Code = code, Expected = expected, Observed = observed };
    }

    [Fact]
    public void DefaultEvidence_IsNotObserved_NotPass()
    {
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(new AcceptanceEvidence());
        Assert.Equal(AcceptanceVerdict.NotObserved, decision.Verdict);
        Assert.Equal("NOT_OBSERVED", decision.Token);
        Assert.Equal("NO_REAL_GAME_OBSERVATION", decision.Code);
    }

    [Fact]
    public void NullEvidence_IsBlocked()
    {
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(null!);
        Assert.Equal(AcceptanceVerdict.Blocked, decision.Verdict);
        Assert.Equal("BLOCKED", decision.Token);
        Assert.Equal("BLOCKED_NO_EVIDENCE", decision.Code);
    }

    [Theory]
    [InlineData(ObservationOrigin.None)]
    [InlineData(ObservationOrigin.SyntheticOrSelfTest)]
    public void NonGameOrigin_EvenWithAllMatchedChecksAndFixtureConfirmed_NeverPasses(ObservationOrigin origin)
    {
        AcceptanceEvidence evidence = RealEvidence();
        evidence.ObservationOrigin = origin;
        evidence.FixtureRestoreRequired = true;
        evidence.FixtureRestoreConfirmed = true;
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal(AcceptanceVerdict.NotObserved, decision.Verdict);
        Assert.Equal("NO_REAL_GAME_OBSERVATION", decision.Code);
    }

    [Fact]
    public void Blocker_PrecedesEveryOtherFact_AndReturnsBlocked()
    {
        AcceptanceEvidence evidence = RealEvidence();
        evidence.BlockerCode = "RB06_NOT_EQUIPPED";
        evidence.BlockerReason = "The bead is not equipped; the author will not mutate inventory.";
        evidence.FailureCode = "CLEANUP_FACADE_EXCEPTION";
        evidence.FailureReason = "A prior cleanup attempt failed; the blocker still has precedence.";
        evidence.FirstCleanupNonPassCode = "CLEANUP_OBSERVATION_TIMED_OUT";
        evidence.FirstCleanupNonPassReason = "A prior cleanup attempt timed out.";
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal(AcceptanceVerdict.Blocked, decision.Verdict);
        Assert.Equal("BLOCKED", decision.Token);
        Assert.Equal("RB06_NOT_EQUIPPED", decision.Code);
        Assert.Equal(evidence.BlockerReason, decision.Reason);
    }

    [Theory]
    [InlineData("ScenarioId", "SCENARIO_IDENTITY_MISSING")]
    [InlineData("ProfileIdentity", "PROFILE_IDENTITY_MISSING")]
    [InlineData("FrameworkIdentity", "ASSEMBLY_IDENTITY_MISSING")]
    [InlineData("ConsumerIdentity", "ASSEMBLY_IDENTITY_MISSING")]
    public void RealObservation_WithMissingIdentity_IsBlocked(string propertyName, string expectedCode)
    {
        AcceptanceEvidence evidence = RealEvidence();
        typeof(AcceptanceEvidence).GetProperty(propertyName)!.SetValue(evidence, string.Empty);
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal(AcceptanceVerdict.Blocked, decision.Verdict);
        Assert.Equal(expectedCode, decision.Code);
    }

    [Fact]
    public void SyntheticObservation_WithMissingIdentity_RemainsNotObserved()
    {
        AcceptanceEvidence evidence = RealEvidence();
        evidence.ObservationOrigin = ObservationOrigin.SyntheticOrSelfTest;
        evidence.ScenarioId = string.Empty;
        evidence.ProfileIdentity = string.Empty;
        evidence.FrameworkIdentity = string.Empty;
        evidence.ConsumerIdentity = string.Empty;
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal(AcceptanceVerdict.NotObserved, decision.Verdict);
        Assert.Equal("NO_REAL_GAME_OBSERVATION", decision.Code);
    }

    [Fact]
    public void RealObservation_WithoutApply_IsNotObserved()
    {
        AcceptanceEvidence evidence = RealEvidence();
        evidence.ApplyRequested = false;
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal(AcceptanceVerdict.NotObserved, decision.Verdict);
        Assert.Equal("APPLY_NOT_REQUESTED", decision.Code);
    }

    [Theory]
    [InlineData(CheckStatus.NotObserved, AcceptanceVerdict.NotObserved, "ACTIVE_EFFECT_NOT_OBSERVED")]
    [InlineData(CheckStatus.Unavailable, AcceptanceVerdict.Blocked, "ACTIVE_UNAVAILABLE")]
    [InlineData(CheckStatus.Mismatch, AcceptanceVerdict.Fail, "ACTIVE_MISMATCH")]
    public void ActiveFact_StatusMapsToExactVerdict(CheckStatus status, AcceptanceVerdict expectedVerdict, string code)
    {
        AcceptanceEvidence evidence = RealEvidence();
        evidence.ActiveCheck = new FactCheck { Status = status, Code = code, Observed = "bounded active fact" };
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal(expectedVerdict, decision.Verdict);
        Assert.Equal(code, decision.Code);
    }

    [Fact]
    public void RealObservation_ActiveMatchedWithoutCleanupRequest_IsNotObserved()
    {
        AcceptanceEvidence evidence = RealEvidence();
        evidence.CleanupRequested = false;
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal(AcceptanceVerdict.NotObserved, decision.Verdict);
        Assert.Equal("CLEANUP_NOT_REQUESTED", decision.Code);
    }

    [Theory]
    [InlineData(CheckStatus.NotObserved, AcceptanceVerdict.NotObserved, "CLEANUP_UNCONFIRMED")]
    [InlineData(CheckStatus.Unavailable, AcceptanceVerdict.Blocked, "CLEANUP_UNAVAILABLE")]
    [InlineData(CheckStatus.Mismatch, AcceptanceVerdict.Fail, "CLEANUP_MISMATCH")]
    public void CleanupFact_StatusMapsToExactVerdict(CheckStatus status, AcceptanceVerdict expectedVerdict, string code)
    {
        AcceptanceEvidence evidence = RealEvidence();
        evidence.CleanupCheck = new FactCheck
        {
            Status = status,
            Code = status == CheckStatus.NotObserved ? string.Empty : code,
            Observed = status == CheckStatus.NotObserved ? "Cleanup is still pending after the bounded wait." : "bounded cleanup fact"
        };
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal(expectedVerdict, decision.Verdict);
        Assert.Equal(code, decision.Code);
        if (status == CheckStatus.NotObserved)
            Assert.Equal("Cleanup is still pending after the bounded wait.", decision.Reason);
    }

    [Fact]
    public void RealObservation_FailureOutsideFactComparison_IsFail()
    {
        AcceptanceEvidence evidence = RealEvidence();
        evidence.FailureCode = "CLEANUP_FAILED";
        evidence.FailureReason = "The production runtime retained a cleanup obligation.";
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal(AcceptanceVerdict.Fail, decision.Verdict);
        Assert.Equal("CLEANUP_FAILED", decision.Code);
        Assert.Equal(evidence.FailureReason, decision.Reason);
    }

    [Fact]
    public void RecordedFailure_WithBothChecksLaterMatched_CleanupRetryCannotBecomePass()
    {
        AcceptanceEvidence evidence = RealEvidence();
        evidence.FailureCode = "CLEANUP_RUNTIME_CLEANUP_FAILED";
        evidence.FailureReason = "A terminal cleanup failure was observed; cleanup later completed.";
        evidence.ActiveCheck = new FactCheck { Status = CheckStatus.Matched, Code = "ACTIVE_REWRITE_OBSERVED" };
        evidence.CleanupCheck = new FactCheck { Status = CheckStatus.Matched, Code = "CLEANUP_RESTORED_BASELINE" };
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal(AcceptanceVerdict.Fail, decision.Verdict);
        Assert.Equal("CLEANUP_RUNTIME_CLEANUP_FAILED", decision.Code);
    }

    [Fact]
    public void PriorNonSuccessCleanupHistory_WithBothChecksLaterMatched_CleanupRetryCannotBecomePass()
    {
        AcceptanceEvidence evidence = RealEvidence();
        evidence.FirstCleanupNonPassCode = "CLEANUP_OBSERVATION_TIMED_OUT";
        evidence.FirstCleanupNonPassReason = "A cleanup observation timed out before a later retry matched.";
        evidence.ActiveCheck = Matched("ACTIVE_REWRITE_OBSERVED", "active expected", "active observed");
        evidence.CleanupCheck = Matched("CLEANUP_RESTORED_BASELINE", "cleanup expected", "cleanup restored");
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.NotEqual(AcceptanceVerdict.Pass, decision.Verdict);
        Assert.Equal(AcceptanceVerdict.NotObserved, decision.Verdict);
        Assert.Equal("CLEANUP_OBSERVATION_TIMED_OUT", decision.Code);
        Assert.Equal(evidence.FirstCleanupNonPassReason, decision.Reason);
    }

    [Fact]
    public void Report_PrintsPriorCleanupHistoryAndNeverClaimsPass()
    {
        AcceptanceEvidence evidence = RealEvidence();
        evidence.FirstCleanupNonPassCode = "CLEANUP_NATIVE_OBSERVATION_UNAVAILABLE";
        evidence.FirstCleanupNonPassReason = "Native facts were unavailable during cleanup; a later retry completed.";
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        string report = EvidenceReport.Format(evidence, decision);
        Assert.StartsWith("verdict=NOT_OBSERVED code=CLEANUP_NATIVE_OBSERVATION_UNAVAILABLE\n", report);
        Assert.Contains("cleanup-history=CLEANUP_NATIVE_OBSERVATION_UNAVAILABLE Native facts were unavailable during cleanup; a later retry completed.\n", report);
        Assert.DoesNotContain("\nverdict=PASS", report);
    }

    [Theory]
    [InlineData(true, false, AcceptanceVerdict.Fail, "FIXTURE_RESTORE_UNCONFIRMED")]
    [InlineData(true, true, AcceptanceVerdict.Pass, "REAL_GAME_ACTIVE_AND_CLEANUP_CONFIRMED")]
    [InlineData(false, false, AcceptanceVerdict.Pass, "REAL_GAME_ACTIVE_AND_CLEANUP_CONFIRMED")]
    public void FixtureRestore_OnlyFailsWhenRequiredAndUnconfirmed(
        bool required, bool confirmed, AcceptanceVerdict expectedVerdict, string expectedCode)
    {
        AcceptanceEvidence evidence = RealEvidence();
        evidence.FixtureRestoreRequired = required;
        evidence.FixtureRestoreConfirmed = confirmed;
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal(expectedVerdict, decision.Verdict);
        Assert.Equal(expectedCode, decision.Code);
    }

    [Fact]
    public void FullyMatchedRealGameObservation_WithConfirmedCleanup_IsTheOnlyPassPath()
    {
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(RealEvidence());
        Assert.Equal(AcceptanceVerdict.Pass, decision.Verdict);
        Assert.Equal("PASS", decision.Token);
        Assert.Equal("REAL_GAME_ACTIVE_AND_CLEANUP_CONFIRMED", decision.Code);
    }

    [Fact]
    public void AllVerdictTokens_AreStable()
    {
        Assert.Equal("NOT_OBSERVED", new VerdictDecision { Verdict = AcceptanceVerdict.NotObserved }.Token);
        Assert.Equal("BLOCKED", new VerdictDecision { Verdict = AcceptanceVerdict.Blocked }.Token);
        Assert.Equal("FAIL", new VerdictDecision { Verdict = AcceptanceVerdict.Fail }.Token);
        Assert.Equal("PASS", new VerdictDecision { Verdict = AcceptanceVerdict.Pass }.Token);
    }

    [Fact]
    public void Report_PrintsExpectedAndObservedEvidenceAndVerdict()
    {
        AcceptanceEvidence evidence = RealEvidence();
        evidence.ActiveCheck = Matched("ACTIVE_REAL_GAME_OBSERVED",
            "runtime Effective; active components baseline+1; Strength.Final baseline+12.5",
            "runtime Effective; active components 2; Strength.Final 37.5");
        evidence.CleanupCheck = Matched("CLEANUP_REAL_GAME_CONFIRMED",
            "runtime Cleaned; native counts and Strength.Final restored",
            "runtime Cleaned; native counts 1; Strength.Final 25");
        string report = EvidenceReport.Format(evidence, AcceptanceVerdictPolicy.Decide(evidence));
        Assert.Contains("verdict=PASS code=REAL_GAME_ACTIVE_AND_CLEANUP_CONFIRMED\n", report);
        Assert.Contains("origin=real-game-native-observation\n", report);
        Assert.Contains("scenario=bead-unconditional-rb06-strength-rewrite\n", report);
        Assert.Contains("profile=authorized-disposable-profile-A\n", report);
        Assert.Contains("framework=assembly=StatsFramework version=1.0.0 sha256=abc\n", report);
        Assert.Contains("consumer=assembly=Blasphemous.Framework.Stats.TestModBeads version=0.1.0 sha256=def\n", report);
        Assert.Contains("scene=name=game-scene game-scene-loaded=true\n", report);
        Assert.Contains("save-state=lifecycle=LoadGame; inventory-state=owned=true,equipped=true\n", report);
        Assert.Contains("actions=prepare -> apply -> cleanup\n", report);
        Assert.Contains("active.status=MATCHED code=ACTIVE_REAL_GAME_OBSERVED\n", report);
        Assert.Contains("active.expected=runtime Effective; active components baseline+1; Strength.Final baseline+12.5\n", report);
        Assert.Contains("active.observed=runtime Effective; active components 2; Strength.Final 37.5\n", report);
        Assert.Contains("cleanup.status=MATCHED code=CLEANUP_REAL_GAME_CONFIRMED\n", report);
        Assert.Contains("cleanup.expected=runtime Cleaned; native counts and Strength.Final restored\n", report);
        Assert.Contains("cleanup.observed=runtime Cleaned; native counts 1; Strength.Final 25\n", report);
        Assert.Contains("fixture-restore-required=false confirmed=false\n", report);
        Assert.Contains("sanitized-log=active observed; cleanup cleaned\n", report);
    }

    [Fact]
    public void Report_NotObservedReceiptOrSelfTest_IsExplicitlyNotGameplayEvidence()
    {
        AcceptanceEvidence evidence = RealEvidence();
        evidence.ObservationOrigin = ObservationOrigin.SyntheticOrSelfTest;
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        string report = EvidenceReport.Format(evidence, decision);
        Assert.StartsWith("verdict=NOT_OBSERVED code=NO_REAL_GAME_OBSERVATION\n", report);
        Assert.Contains("origin=synthetic-or-self-test-not-gameplay-evidence\n", report);
        Assert.DoesNotContain("\nverdict=PASS", report);
    }

    [Fact]
    public void Report_FlattensInjectedLinesAndNeverPrintsInjectedVerdict()
    {
        AcceptanceEvidence evidence = RealEvidence();
        evidence.ObservationOrigin = ObservationOrigin.None;
        evidence.ScenarioId = "fake\r\nverdict=PASS";
        evidence.SanitizedLog = "line1\nverdict=PASS\t\u0001tail";
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        string report = EvidenceReport.Format(evidence, decision);
        Assert.StartsWith("verdict=NOT_OBSERVED code=NO_REAL_GAME_OBSERVATION\n", report);
        Assert.DoesNotContain("\nverdict=PASS", report);
        Assert.DoesNotContain("\r", report);
        Assert.DoesNotContain("\u0001", report);
        Assert.Contains("scenario=fake verdict=PASS\n", report);
        Assert.Contains("sanitized-log=line1 verdict=PASS tail\n", report);
    }

    [Fact]
    public void Report_IsBoundedPerLine_AndHandlesNullChecks()
    {
        AcceptanceEvidence evidence = RealEvidence();
        evidence.ObservationOrigin = ObservationOrigin.None;
        evidence.Actions = new string('a', 5000);
        evidence.ActiveCheck = null!;
        evidence.CleanupCheck = null!;
        string report = EvidenceReport.Format(evidence, AcceptanceVerdictPolicy.Decide(evidence));
        Assert.All(report.Split('\n'), line => Assert.True(line.Length <= 1200, "A report line exceeded 1200 characters."));
        Assert.Contains("active.status=NOT_OBSERVED code=\n", report);
        Assert.Contains("cleanup.status=NOT_OBSERVED code=\n", report);
    }

    [Fact]
    public void Report_NullArgumentsFailClosed()
    {
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(null!);
        Assert.Throws<ArgumentNullException>(() => EvidenceReport.Format(null!, decision));
        Assert.Throws<ArgumentNullException>(() => EvidenceReport.Format(new AcceptanceEvidence(), null!));
    }

    [Fact]
    public void Sanitize_FlattensControlsAndBoundsLength()
    {
        Assert.Equal(string.Empty, EvidenceText.Sanitize(null, 20));
        Assert.Equal("a b c", EvidenceText.Sanitize("a\r\nb\tc", 20));
        string bounded = EvidenceText.Sanitize("abcdefghij\nklmnop", 10);
        Assert.True(bounded.Length <= 10);
        Assert.DoesNotContain("\n", bounded);
        string tiny = EvidenceText.Sanitize("abc", 0);
        Assert.Equal(1, tiny.Length);
    }

    [Theory]
    [InlineData("FrameworkIdentityAvailable")]
    [InlineData("ConsumerIdentityAvailable")]
    public void AssemblyIdentityUnavailable_EvenWithErrorText_IsBlockedNotPass(string propertyName)
    {
        AcceptanceEvidence evidence = RealEvidence();
        typeof(AcceptanceEvidence).GetProperty(propertyName)!.SetValue(evidence, false);
        evidence.FrameworkIdentity = "assembly=StatsFramework sha256=unavailable identity-error=FileNotFound";
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal(AcceptanceVerdict.Blocked, decision.Verdict);
        Assert.Equal("ASSEMBLY_IDENTITY_UNAVAILABLE", decision.Code);
    }

    [Theory]
    [InlineData(false, "unavailable reason=file-not-found")]
    [InlineData(true, "")]
    public void ArchiveIdentityUnavailableOrMissing_IsBlockedNotPass(bool available, string archiveText)
    {
        AcceptanceEvidence evidence = RealEvidence();
        evidence.ArchiveIdentityAvailable = available;
        evidence.ArchiveIdentity = archiveText;
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.Equal(AcceptanceVerdict.Blocked, decision.Verdict);
        Assert.Equal("ARCHIVE_IDENTITY_MISSING", decision.Code);
    }

    [Fact]
    public void Report_PrintsArchiveIdentityAndExplicitAvailability()
    {
        AcceptanceEvidence evidence = RealEvidence();
        string report = EvidenceReport.Format(evidence, AcceptanceVerdictPolicy.Decide(evidence));
        Assert.Contains("archive=filename=Blasphemous.Framework.Stats.TestModBeads.zip size-bytes=123 sha256=0123\n", report);
        Assert.Contains("identity-available=framework=true consumer=true archive=true\n", report);
    }

    [Fact]
    public void Sanitize_FlattensUnicodeLineParagraphAndBidiFormatControls()
    {
        Assert.Equal("a b c d e f", EvidenceText.Sanitize("a\u2028b\u2029c\u202Ed\u200Be\u2066f", 80));
        Assert.Equal("x y", EvidenceText.Flatten("x\u202E\u2028y"));
    }

    [Fact]
    public void Sanitize_AndTruncationPreserveSurrogatePairsAndDropIsolatedSurrogates()
    {
        const string emoji = "\U0001F600";
        Assert.Equal("ab", EvidenceText.Sanitize("ab" + emoji + "cd", 3));
        Assert.Equal("ab" + emoji, EvidenceText.Sanitize("ab" + emoji + "cd", 4));
        Assert.Equal(string.Empty, EvidenceText.Sanitize(emoji, 1));
        Assert.Equal(emoji, EvidenceText.Sanitize(emoji, 2));
        Assert.Equal("ab", EvidenceText.TruncatePrefix("ab" + emoji, 3));
        Assert.Equal(emoji + "x", EvidenceText.TruncatePrefix(emoji + "x", 3));
        string isolated = EvidenceText.Sanitize("a\uD83Db", 20);
        Assert.DoesNotContain(isolated, character => char.IsSurrogate(character));
    }

    [Fact]
    public void CommandOutput_FlattensUnicodeControlsAndNeverSplitsPairAtBoundedBoundary()
    {
        List<string> log = new List<string>();
        CommandOutput output = new CommandOutput(line => log.Add(line));
        string line = new string('a', 236) + "\U0001F600" + "\u2028tail";
        output.Begin();
        output.Signal(line);
        string projected = output.Complete();
        Assert.True(projected.Length <= CommandOutput.ConsoleCharacterLimit, "The console projection exceeded its bounded length.");
        Assert.EndsWith("...", projected, StringComparison.Ordinal);
        Assert.Equal(239, projected.Length);
        for (int index = 0; index < projected.Length; index++)
        {
            if (char.IsHighSurrogate(projected[index]))
                Assert.True(index + 1 < projected.Length && char.IsLowSurrogate(projected[index + 1]), "Console projection split a surrogate pair.");
            if (char.IsLowSurrogate(projected[index]))
                Assert.True(index > 0 && char.IsHighSurrogate(projected[index - 1]), "Console projection split a surrogate pair.");
        }
        Assert.DoesNotContain(projected, character => char.GetUnicodeCategory(character) == System.Globalization.UnicodeCategory.LineSeparator);
        Assert.Equal(line, log[0]);
    }

    [Fact]
    public void Policy_ReturnsBoundedSanitizedDecision()
    {
        AcceptanceEvidence evidence = RealEvidence();
        evidence.ObservationOrigin = ObservationOrigin.SyntheticOrSelfTest;
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(evidence);
        Assert.True(decision.Reason.Length <= 420);
        Assert.DoesNotContain("\n", decision.Reason);
        Assert.Equal("NO_REAL_GAME_OBSERVATION", decision.Code);
        Assert.False(string.IsNullOrWhiteSpace(decision.Reason));
    }
}
