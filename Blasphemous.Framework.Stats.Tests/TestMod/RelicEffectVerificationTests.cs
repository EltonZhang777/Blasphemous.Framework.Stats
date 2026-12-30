#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using Blasphemous.Framework.Stats.TestMod.RelicVerification;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests.TestMod;

public class RelicEffectVerificationTests
{
    private sealed class FakeEffectIO : IRelicEffectVerificationIO
    {
        internal RelicEffectObservation Current;
        internal RelicEffectObservation SavedBaseline = null;
        internal string LastApplied = string.Empty;
        internal int ApplyCalls;
        internal int RevertCalls;
        internal bool FailApply;
        internal bool FailRevert;
        internal bool WrongRestore;
        internal bool WrongAppliedRestore;
        internal bool ThrowObserve;

        internal FakeEffectIO()
        {
            Current = Fresh();
        }

        internal static RelicEffectObservation Fresh()
        {
            return new RelicEffectObservation
            {
                InventoryReady = true, Owned = true, Equipped = true, ItemFlagCount = 1, StateRead = true,
                State = RelicEffectVerificationCatalog.VanillaState(), IsApplied = true, PrayerDurationAdditionFinal = 0.25f,
                FlagsRead = true, RevealFlag = true, TestFlag = false
            };
        }

        public RelicEffectObservation Observe()
        {
            if (ThrowObserve) throw new InvalidOperationException("fake-observe");
            RelicEffectObservation copy = Clone(Current);
            if (copy.StateRead) copy.State = copy.State.Clone();
            return copy;
        }

        public RelicEffectOperationResult Apply(RelicEffectOverrideSpec spec)
        {
            ApplyCalls++;
            if (FailApply) return RelicEffectOperationResult.Failed("fake-apply");
            SavedBaseline = Clone(Current);
            SavedBaseline.State = SavedBaseline.State.Clone();
            Current.State = RelicEffectVerificationCatalog.PatchedState(Current.State, spec);
            LastApplied = spec.Values.FlagName ?? string.Empty;
            if (spec.Values.FlagName == RelicEffectVerificationCatalog.TestFlagName)
            {
                Current.RevealFlag = false;
                Current.TestFlag = true;
            }
            return RelicEffectOperationResult.Ok();
        }

        public RelicEffectOperationResult Revert()
        {
            RevertCalls++;
            if (FailRevert) return RelicEffectOperationResult.Failed("fake-revert");
            if (SavedBaseline == null) return RelicEffectOperationResult.Failed("fake-not-active");
            RelicEffectState restored = SavedBaseline.State.Clone();
            if (WrongRestore) restored.PingTime += 1f;
            Current.State = restored;
            Current.IsApplied = WrongAppliedRestore ? !SavedBaseline.IsApplied : SavedBaseline.IsApplied;
            Current.RevealFlag = SavedBaseline.RevealFlag;
            Current.TestFlag = SavedBaseline.TestFlag;
            return RelicEffectOperationResult.Ok();
        }

        internal static RelicEffectObservation Clone(RelicEffectObservation source)
        {
            return new RelicEffectObservation
            {
                InventoryReady = source.InventoryReady, Owned = source.Owned, Equipped = source.Equipped,
                ItemFlagCount = source.ItemFlagCount, StateRead = source.StateRead, State = source.State,
                IsApplied = source.IsApplied, PrayerDurationAdditionFinal = source.PrayerDurationAdditionFinal,
                FlagsRead = source.FlagsRead, RevealFlag = source.RevealFlag, TestFlag = source.TestFlag, Error = source.Error
            };
        }
    }

    private static JObject Json(string evidence, string marker)
    {
        Assert.StartsWith(marker + " ", evidence);
        return JObject.Parse(evidence.Substring(marker.Length + 1));
    }

    [Fact]
    public void Catalog_ListsAllFifteenSharedFields_WithHonestEvidenceFlags()
    {
        FakeEffectIO io = new FakeEffectIO();
        RelicEffectVerificationSession session = new RelicEffectVerificationSession(io, "TestMod");
        JObject json = Json(session.BuildCatalogEvidence(), RelicEffectVerificationCatalog.Marker);
        Assert.Equal("stats-relic-object-effect-verification/1", (string)json["schema"]);
        Assert.Equal("test-only-relic-objecteffect-observation-not-gameplay-pass", (string)json["classification"]);
        Assert.False((bool)json["gameplayEffectVerified"]);
        Assert.True((bool)json["playerObservationRequired"]);
        Assert.Equal("RE01", (string)json["relicId"]);
        Assert.Equal("REVEAL_FAITH_PLATFORMS", (string)json["vanillaBaselineFlagName"]);
        Assert.False((bool)json["recipeAssumedBaselineIsLiveRead"]);
        Assert.Equal("REVEAL_FAITH_PLATFORMS", (string)json["recipeAssumedBaseline"]["flagName"]);
        Assert.NotEmpty((string)json["recipeAssumedBaselineNote"]);

        string[] expectedFields =
        {
            "flagName", "effectType", "abilityName", "limitTime", "effectTime", "usePrayerDurationAddition",
            "triggerOnlyOnce", "onlyWhenUsingPrayer", "percentToExecute", "pingTime", "timeToWait",
            "useWhenCastingPrayer", "conditions", "stoppingConditions", "activationFxSound"
        };
        JArray recipes = (JArray)json["recipes"];
        Assert.Equal(15, recipes.Count);
        Assert.Equal(expectedFields.OrderBy(x => x), recipes.Select(r => (string)r["field"]).OrderBy(x => x));
        Assert.Equal(15, recipes.Select(r => (string)r["id"]).Distinct().Count());
        foreach (JToken recipe in recipes)
        {
            Assert.False(string.IsNullOrWhiteSpace((string)recipe["id"]));
            Assert.False(string.IsNullOrWhiteSpace((string)recipe["matrixClaim"]));
            Assert.False(string.IsNullOrWhiteSpace((string)recipe["recipe"]));
            Assert.False(string.IsNullOrWhiteSpace((string)recipe["expectedBehavior"]));
            Assert.False(string.IsNullOrWhiteSpace((string)recipe["playerSteps"]));
            Assert.False(string.IsNullOrWhiteSpace((string)recipe["caveats"]));
        }
        RelicEffectRecipe percent = RelicEffectVerificationCatalog.Find("percent-to-execute");
        Assert.Contains("NOT A DETERMINISTIC PASS", (percent.Caveats + percent.MatrixClaim).ToUpperInvariant());
        Assert.Equal(2f, RelicEffectVerificationCatalog.Find("time-to-wait").Spec.Values.TimeToWait);
        Assert.Equal(0, io.ApplyCalls);
        Assert.True(session.Status().ConsoleLine.Length <= 240);
    }

    [Fact]
    public void FlagNameScenario_FullLifecycle_ReadsState_RecordsPatchedAndRestoresTrueBaseline()
    {
        FakeEffectIO io = new FakeEffectIO();
        RelicEffectVerificationSession session = new RelicEffectVerificationSession(io, "TestMod");
        Assert.Equal("IDLE_OBSERVED_NO_ACTIVE_SCENARIO", session.Observe().Status);
        Assert.Equal("ALREADY_IDLE_NO_ACTIVE_PATCH", session.Revert().Status);

        RelicEffectVerificationOutcome applied = session.Apply("flag-name");
        Assert.Equal("PATCH_APPLIED_DTO_OBSERVED_MATCH", applied.Status);
        Assert.True(applied.Success);
        Assert.True(applied.Match);
        Assert.True(session.IsActive);
        Assert.Equal(RelicEffectVerificationCatalog.TestFlagName, io.LastApplied);
        Assert.Equal(RelicEffectVerificationCatalog.TestFlagName, io.Current.State.FlagName);
        Assert.False(io.Current.RevealFlag);
        Assert.True(io.Current.TestFlag);

        RelicEffectVerificationOutcome observed = session.Observe();
        Assert.Equal("ACTIVE_PATCH_DTO_OBSERVED_MATCH", observed.Status);
        Assert.True(observed.Match);
        JObject activeJson = Json(observed.EvidenceLine, RelicEffectVerificationCatalog.Marker);
        Assert.Equal("flag-name", (string)activeJson["scenarioId"]);
        Assert.Equal("flagName", (string)activeJson["field"]);
        Assert.False((bool)activeJson["gameplayEffectVerified"]);
        Assert.True((bool)activeJson["playerObservationRequired"]);
        Assert.Equal("REVEAL_FAITH_PLATFORMS", (string)activeJson["baseline"]["state"]["flagName"]);
        Assert.Equal("TESTMOD_RELIC_VERIFY_REVEAL_FAITH", (string)activeJson["patched"]["state"]["flagName"]);
        Assert.False((bool)activeJson["patched"]["revealFlag"]);
        Assert.True((bool)activeJson["patched"]["testFlag"]);
        Assert.NotEmpty((string)activeJson["playerSteps"]);

        RelicEffectVerificationOutcome reverted = session.Revert();
        Assert.Equal("REVERTED_BASELINE_RESTORED", reverted.Status);
        Assert.True(reverted.Success);
        Assert.True(reverted.Match);
        Assert.False(session.IsActive);
        Assert.Equal("REVEAL_FAITH_PLATFORMS", io.Current.State.FlagName);
        Assert.True(io.Current.RevealFlag);
        Assert.False(io.Current.TestFlag);
        JObject json = Json(reverted.EvidenceLine, RelicEffectVerificationCatalog.Marker);
        Assert.Equal("revert", (string)json["action"]);
        Assert.Equal("test-only-relic-objecteffect-observation-not-gameplay-pass", (string)json["classification"]);
        Assert.Equal("relic-itemflag-dto-and-live-objecteffect-state-with-player-observation-only", (string)json["claimScope"]);
        Assert.False((bool)json["gameplayEffectVerified"]);
        Assert.True((bool)json["match"]);
        Assert.Equal("TESTMOD_RELIC_VERIFY_REVEAL_FAITH", (string)json["patched"]["state"]["flagName"]);
        Assert.Equal("REVEAL_FAITH_PLATFORMS", (string)json["reverted"]["state"]["flagName"]);
        Assert.True((bool)json["reverted"]["revealFlag"]);
        Assert.NotNull(json["expectedState"]);
        Assert.True(reverted.ConsoleLine.Length <= 240);
        Assert.Contains("gameplayEffectVerified=false", reverted.ConsoleLine);
        Assert.Contains("[StatsRelicObjectEffect]", reverted.ConsoleLine);

        Assert.Equal("IDLE_BASELINE_OBSERVED", session.Observe().Status);
        RelicEffectVerificationOutcome reset = session.Reset();
        Assert.Equal("RESET_IDLE_HISTORY_CLEARED_BASELINE_OBSERVED", reset.Status);
        Assert.Equal("IDLE_OBSERVED_NO_ACTIVE_SCENARIO", session.Observe().Status);
    }

    [Fact]
    public void RuntimeTimerOrTriggerChanges_AreRecordedButNeverClaimedAsPlayerObserved()
    {
        FakeEffectIO io = new FakeEffectIO();
        RelicEffectVerificationSession session = new RelicEffectVerificationSession(io, "TestMod");
        RelicEffectVerificationOutcome applied = session.Apply("limit-time");
        Assert.Equal("PATCH_APPLIED_DTO_OBSERVED_MATCH", applied.Status);
        Assert.True(io.Current.State.LimitTime);
        Assert.Equal(2f, io.Current.State.EffectTime);

        // Emulate the real ObjectEffect timer expiring and clearing the REVEAL flag; only the DTO value is asserted here.
        io.Current.IsApplied = false;
        io.Current.RevealFlag = false;
        RelicEffectVerificationOutcome during = session.Observe();
        Assert.Equal("ACTIVE_PATCH_DTO_OBSERVED_MATCH", during.Status);
        JObject json = Json(during.EvidenceLine, RelicEffectVerificationCatalog.Marker);
        Assert.False((bool)json["patched"]["isApplied"]);
        Assert.False((bool)json["patched"]["revealFlag"]);
        Assert.False((bool)json["gameplayEffectVerified"]);
        Assert.NotEmpty((string)json["caveats"]);

        io.Current.IsApplied = true; // fake's public Revert restores the captured equipped baseline observation
        Assert.Equal("REVERTED_BASELINE_RESTORED", session.Revert().Status);
        Assert.Equal("REVEAL_FAITH_PLATFORMS", io.Current.State.FlagName);
        Assert.False(io.Current.State.LimitTime);
        Assert.True(io.Current.RevealFlag);
    }

    [Fact]
    public void Apply_Gates_RefuseUnsafeBaselineWithoutCallingPublicOverride_AndRetryIsClean()
    {
        FakeEffectIO io = new FakeEffectIO();
        RelicEffectVerificationSession session = new RelicEffectVerificationSession(io, "TestMod");
        Assert.Equal("APPLY_REFUSED_UNKNOWN_SCENARIO", session.Apply("no-such-scenario").Status);

        io.Current.Error = "fake-read-error";
        Assert.Equal("APPLY_REFUSED_OBSERVATION_ERROR", session.Apply("effect-type").Status);
        io.Current.Error = string.Empty;

        io.Current.InventoryReady = false;
        Assert.Equal("APPLY_REFUSED_INVENTORY_UNAVAILABLE", session.Apply("effect-type").Status);
        io.Current = FakeEffectIO.Fresh(); io.Current.Owned = false;
        Assert.Equal("APPLY_REFUSED_NOT_OWNED", session.Apply("effect-type").Status);
        io.Current = FakeEffectIO.Fresh(); io.Current.Equipped = false;
        Assert.Equal("APPLY_REFUSED_NOT_EQUIPPED", session.Apply("effect-type").Status);
        io.Current = FakeEffectIO.Fresh(); io.Current.ItemFlagCount = 2;
        Assert.Equal("APPLY_REFUSED_ITEMFLAG_COUNT", session.Apply("effect-type").Status);
        io.Current = FakeEffectIO.Fresh(); io.Current.ItemFlagCount = 0; io.Current.StateRead = false;
        Assert.Equal("APPLY_REFUSED_ITEMFLAG_COUNT", session.Apply("effect-type").Status);
        io.Current = FakeEffectIO.Fresh(); io.Current.FlagsRead = false;
        Assert.Equal("APPLY_REFUSED_FLAGS_UNREADABLE", session.Apply("effect-type").Status);
        io.Current = FakeEffectIO.Fresh(); io.Current.State.EffectType = RelicEffectVerificationCatalog.OnHitEnemy;
        Assert.Equal("APPLY_REFUSED_ITEMFLAG_NOT_VANILLA_BASELINE", session.Apply("effect-type").Status);
        io.Current = FakeEffectIO.Fresh(); io.Current.IsApplied = false;
        Assert.Equal("APPLY_REFUSED_ITEMFLAG_NOT_VANILLA_BASELINE", session.Apply("effect-type").Status);
        io.Current = FakeEffectIO.Fresh(); io.Current.RevealFlag = false;
        Assert.Equal("APPLY_REFUSED_REVEAL_FLAG_NOT_SET", session.Apply("effect-type").Status);
        io.Current = FakeEffectIO.Fresh(); io.Current.TestFlag = true;
        Assert.Equal("APPLY_REFUSED_TEST_FLAG_ALREADY_SET", session.Apply("effect-type").Status);

        io.ThrowObserve = true;
        Assert.Equal("APPLY_REFUSED_OBSERVATION_ERROR", session.Apply("effect-type").Status);
        io.ThrowObserve = false;
        Assert.Equal(0, io.ApplyCalls);
        Assert.False(session.IsActive);

        io.Current = FakeEffectIO.Fresh();
        io.FailApply = true;
        RelicEffectVerificationOutcome failed = session.Apply("effect-type");
        Assert.Equal("APPLY_CALL_FAILED", failed.Status);
        Assert.False(session.IsActive);
        Assert.Equal("fake-apply", Json(failed.EvidenceLine, RelicEffectVerificationCatalog.Marker)["operationError"].ToString());
        io.FailApply = false;
        RelicEffectVerificationOutcome retried = session.Apply("effect-type");
        Assert.Equal("PATCH_APPLIED_DTO_OBSERVED_MATCH", retried.Status);
        Assert.True(session.IsActive);
        Assert.Equal(2, io.ApplyCalls);
    }

    [Fact]
    public void ActiveScenario_IsIdempotent_OtherScenarioRefused_AndMismatchIsReported()
    {
        FakeEffectIO io = new FakeEffectIO();
        RelicEffectVerificationSession session = new RelicEffectVerificationSession(io, "TestMod");
        Assert.Equal("PATCH_APPLIED_DTO_OBSERVED_MATCH", session.Apply("ping-time").Status);
        Assert.Equal("ALREADY_ACTIVE_PATCH_OBSERVED_NO_REAPPLY", session.Apply("ping-time").Status);
        Assert.Equal(1, io.ApplyCalls);
        Assert.Equal("ALREADY_ACTIVE_OTHER_SCENARIO_RUN_REVERT_FIRST", session.Apply("time-to-wait").Status);
        Assert.Equal(1, io.ApplyCalls);

        io.Current.State.TimeToWait = 9f; // conflicting live value than the requested patch
        RelicEffectVerificationOutcome mismatch = session.Observe();
        Assert.Equal("ACTIVE_PATCH_DTO_OBSERVED_MISMATCH", mismatch.Status);
        Assert.False(mismatch.Match);
        Assert.False(Json(mismatch.EvidenceLine, RelicEffectVerificationCatalog.Marker)["match"].Value<bool>());
        Assert.Equal("REVERTED_BASELINE_RESTORED", session.Revert().Status);
    }

    [Fact]
    public void RevertFailure_KeepsScenarioActiveForRetry_AndBaselineMismatchIsNotRestored()
    {
        FakeEffectIO io = new FakeEffectIO();
        RelicEffectVerificationSession session = new RelicEffectVerificationSession(io, "TestMod");
        session.Apply("trigger-only-once");
        io.FailRevert = true;
        RelicEffectVerificationOutcome failed = session.Revert();
        Assert.Equal("REVERT_CALL_FAILED", failed.Status);
        Assert.False(failed.Success);
        Assert.True(session.IsActive);
        io.FailRevert = false;
        io.WrongRestore = true;
        RelicEffectVerificationOutcome mismatch = session.Revert();
        Assert.Equal("REVERT_BASELINE_MISMATCH", mismatch.Status);
        Assert.False(mismatch.Success);
        Assert.False(session.IsActive);
        Assert.False(mismatch.Match);
        Assert.Equal("IDLE_BASELINE_MISMATCH", session.Observe().Status);

        // New Apply is allowed after the failed restoration only when live baseline gates pass again.
        io.Current = FakeEffectIO.Fresh();
        Assert.Equal("PATCH_APPLIED_DTO_OBSERVED_MATCH", session.Apply("trigger-only-once").Status);
        io.WrongRestore = false;
        Assert.Equal("REVERTED_BASELINE_RESTORED", session.Revert().Status);
        Assert.False(session.IsActive);
    }

    [Fact]
    public void Reset_WithActiveOverride_RevertsFirstThenClearsHistory()
    {
        FakeEffectIO io = new FakeEffectIO();
        RelicEffectVerificationSession session = new RelicEffectVerificationSession(io, "TestMod");
        Assert.Equal("RESET_IDLE_HISTORY_CLEARED", session.Reset().Status);
        Assert.Equal("PATCH_APPLIED_DTO_OBSERVED_MATCH", session.Apply("stopping-conditions").Status);
        // Reset while active runs the framework revert first; it is never a history-only discard.
        RelicEffectVerificationOutcome reset = session.Reset();
        Assert.Equal("RESET_REVERTED_BASELINE_RESTORED_HISTORY_CLEARED", reset.Status);
        Assert.True(reset.Success);
        Assert.True(reset.Match);
        Assert.Equal(1, io.RevertCalls);
        Assert.False(session.IsActive);
        Assert.Equal(RelicEffectVerificationCatalog.BaselineFlagName, io.Current.State.FlagName);
        Assert.Empty(io.Current.State.StoppingConditions);
        Assert.False(io.Current.State.LimitTime);
        Assert.Equal("IDLE_OBSERVED_NO_ACTIVE_SCENARIO", session.Observe().Status);
        Assert.Equal("ALREADY_IDLE_NO_ACTIVE_PATCH", session.Revert().Status);
        Assert.Equal(1, io.RevertCalls);
    }

    [Fact]
    public void Revert_WithLiveIsAppliedDrift_IsBaselineMismatchNotRestored()
    {
        FakeEffectIO io = new FakeEffectIO();
        RelicEffectVerificationSession session = new RelicEffectVerificationSession(io, "TestMod");
        Assert.Equal("PATCH_APPLIED_DTO_OBSERVED_MATCH", session.Apply("ping-time").Status);
        io.WrongAppliedRestore = true;
        RelicEffectVerificationOutcome mismatch = session.Revert();
        Assert.Equal("REVERT_BASELINE_MISMATCH", mismatch.Status);
        Assert.False(mismatch.Success);
        Assert.False(session.IsActive);
        JObject json = Json(mismatch.EvidenceLine, RelicEffectVerificationCatalog.Marker);
        Assert.True((bool)json["baseline"]["isApplied"]);
        Assert.False((bool)json["reverted"]["isApplied"]);
        Assert.False((bool)json["gameplayEffectVerified"]);
    }

    [Fact]
    public void ApplyCallFailure_RecordsPostFailureObservation_AndClearsStaleErrorOnNextAttempt()
    {
        FakeEffectIO io = new FakeEffectIO();
        RelicEffectVerificationSession session = new RelicEffectVerificationSession(io, "TestMod");
        io.FailApply = true;
        RelicEffectVerificationOutcome failed = session.Apply("effect-type");
        Assert.Equal("APPLY_CALL_FAILED", failed.Status);
        JObject failedJson = Json(failed.EvidenceLine, RelicEffectVerificationCatalog.Marker);
        Assert.NotNull(failedJson["actual"]);
        Assert.Equal("fake-apply", (string)failedJson["operationError"]);
        io.FailApply = false;
        RelicEffectVerificationOutcome retried = session.Apply("effect-type");
        Assert.Equal("PATCH_APPLIED_DTO_OBSERVED_MATCH", retried.Status);
        JObject retriedJson = Json(retried.EvidenceLine, RelicEffectVerificationCatalog.Marker);
        Assert.Equal(string.Empty, (string)retriedJson["operationError"]);
    }

    [Fact]
    public void CommandLine_ParsesEffectActions_AndRejectsBadArguments()
    {
        Assert.Equal("help", RelicEffectCommandLine.Parse(new[] { "statstest" }).Action);
        RelicEffectCommandRequest apply = RelicEffectCommandLine.Parse(new[] { "statstest", "apply", "FLAG-NAME" });
        Assert.True(apply.IsValid);
        Assert.Equal("apply", apply.Action);
        Assert.Equal("flag-name", apply.ScenarioId);
        Assert.True(RelicEffectCommandLine.Parse(new[] { "statstest", "catalog" }).IsValid);
        Assert.True(RelicEffectCommandLine.Parse(new[] { "statstest", "observe" }).IsValid);
        Assert.True(RelicEffectCommandLine.Parse(new[] { "statstest", "revert" }).IsValid);
        Assert.True(RelicEffectCommandLine.Parse(new[] { "statstest", "reset" }).IsValid);
        Assert.False(RelicEffectCommandLine.Parse(new[] { "statstest", "apply" }).IsValid);
        Assert.False(RelicEffectCommandLine.Parse(new[] { "statstest", "apply", "flag-name", "extra" }).IsValid);
        Assert.False(RelicEffectCommandLine.Parse(new[] { "statstest", "apply", "" }).IsValid);
        Assert.False(RelicEffectCommandLine.Parse(new[] { "statstest", "unknown" }).IsValid);
        Assert.False(RelicEffectCommandLine.Parse(new[] { "statstest", "status", "extra" }).IsValid);
    }
}
