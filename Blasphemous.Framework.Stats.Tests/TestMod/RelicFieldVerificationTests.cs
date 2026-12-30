#nullable disable
using System;
using System.Collections.Generic;
using Blasphemous.Framework.Stats.TestMod.RelicVerification;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests.TestMod;

public class RelicFieldVerificationTests
{
    private sealed class FakeFieldIO : IRelicFieldVerificationIO
    {
        internal RelicFieldRegistration Registration = new RelicFieldRegistration { Attempted = true, CallReturned = true };
        internal RelicFieldObservation Current;
        internal RelicFieldObservation Baseline;
        internal List<RelicFieldRuleSpec> Rules = new List<RelicFieldRuleSpec>();
        internal int ApplyCalls;
        internal int RevertCalls;
        internal bool FailApply;
        internal bool FailRevert;
        internal bool ThrowObserve;

        internal FakeFieldIO(RelicFieldObservation baseline)
        {
            Baseline = baseline;
            Current = Clone(baseline);
        }

        public RelicFieldRegistration ReadRegistration() { return Registration; }

        public RelicFieldObservation Observe()
        {
            if (ThrowObserve) throw new InvalidOperationException("fake-observe");
            return Clone(Current);
        }

        public RelicFieldOperationResult Apply(IList<RelicFieldRuleSpec> rules)
        {
            ApplyCalls++;
            if (FailApply) return RelicFieldOperationResult.Failed("fake-apply");
            Rules = new List<RelicFieldRuleSpec>(rules);
            return RelicFieldOperationResult.Ok();
        }

        public RelicFieldOperationResult Revert()
        {
            RevertCalls++;
            if (FailRevert) return RelicFieldOperationResult.Failed("fake-revert");
            Rules.Clear();
            return RelicFieldOperationResult.Ok();
        }

        // Stand-ins for the production reconciler driven by the operator's statspatch command.
        internal void Activate()
        {
            foreach (RelicFieldRuleSpec rule in Rules)
            {
                foreach (RelicFieldLiveInstance instance in Current.Instances)
                {
                    if (rule.Instance != null && !Matches(rule, instance.Identity)) continue;
                    if (rule.Field == RelicFieldVerificationCatalog.FieldFirstPlatform) instance.FirstPlatform = rule.BoolValue;
                    else if (rule.Field == RelicFieldVerificationCatalog.FieldActivationDelay) instance.ActivationDelay = rule.FloatValue;
                    else if (rule.Field == RelicFieldVerificationCatalog.FieldDeactivationDelay) instance.DeactivationDelay = rule.FloatValue;
                }
            }
        }

        internal void Deactivate()
        {
            Current = Clone(Baseline);
        }

        private static bool Matches(RelicFieldRuleSpec rule, RelicFieldInstanceIdentity identity)
        {
            return rule.Instance != null && rule.Instance.Scene == identity.Scene && rule.Instance.Path == identity.Path
                && rule.Instance.ComponentType == identity.ComponentType && rule.Instance.Occurrence == RelicFieldVerificationCatalog.ParseOccurrence(identity.Occurrence);
        }

        internal static RelicFieldObservation Clone(RelicFieldObservation source)
        {
            RelicFieldObservation copy = new RelicFieldObservation
            {
                InventoryReady = source.InventoryReady, Owned = source.Owned, Equipped = source.Equipped,
                ItemFlagCount = source.ItemFlagCount, FlagsRead = source.FlagsRead, RevealFlag = source.RevealFlag,
                Error = source.Error
            };
            foreach (RelicFieldLiveInstance item in source.Instances)
            {
                copy.Instances.Add(new RelicFieldLiveInstance
                {
                    Identity = item.Identity, ValuesRead = item.ValuesRead, FirstPlatform = item.FirstPlatform,
                    ActivationDelay = item.ActivationDelay, DeactivationDelay = item.DeactivationDelay,
                    ActiveInHierarchy = item.ActiveInHierarchy, ComponentEnabled = item.ComponentEnabled,
                    Showing = item.Showing, HasRenderer = item.HasRenderer, RendererEnabled = item.RendererEnabled,
                    RendererVisible = item.RendererVisible, HasCollision = item.HasCollision, CollisionEnabled = item.CollisionEnabled
                });
            }
            return copy;
        }
    }

    private static RelicFieldLiveInstance Live(string path, bool first, bool eligible)
    {
        return new RelicFieldLiveInstance
        {
            Identity = new RelicFieldInstanceIdentity { Scene = "LevelA", Path = path, Occurrence = "000", ComponentType = RelicFieldVerificationCatalog.ComponentType },
            ValuesRead = true, FirstPlatform = first, ActivationDelay = 0f, DeactivationDelay = 0f,
            ActiveInHierarchy = eligible, ComponentEnabled = eligible, Showing = eligible,
            HasRenderer = true, RendererEnabled = eligible, RendererVisible = eligible,
            HasCollision = true, CollisionEnabled = eligible
        };
    }

    private static RelicFieldObservation Baseline(params RelicFieldLiveInstance[] instances)
    {
        RelicFieldObservation observation = new RelicFieldObservation
        {
            InventoryReady = true, Owned = true, Equipped = true, ItemFlagCount = 1, FlagsRead = true, RevealFlag = true
        };
        observation.Instances.AddRange(instances);
        return observation;
    }

    private static JObject Json(string evidence, string marker)
    {
        Assert.StartsWith(marker + " ", evidence);
        return JObject.Parse(evidence.Substring(marker.Length + 1));
    }

    [Fact]
    public void FirstPlatform_FullLifecycle_StagesManualRules_ObservesPatchedAndRestoresBaseline()
    {
        FakeFieldIO io = new FakeFieldIO(Baseline(Live("Root/A", false, true), Live("Root/B", true, true), Live("Root/Hidden", false, false)));
        RelicFieldVerificationSession session = new RelicFieldVerificationSession(io, "TestMod");

        RelicFieldVerificationOutcome staged = session.Apply("firstPlatform", 0);

        Assert.Equal("RULES_STAGED_AWAITING_STATSPATCH_ACTIVATE", staged.Status);
        Assert.True(staged.Success);
        Assert.True(session.IsStaged);
        Assert.Equal(2, io.Rules.Count);
        Assert.Null(io.Rules[0].Instance);
        Assert.False(io.Rules[0].BoolValue);
        Assert.Null(io.Rules[0].FloatValue);
        Assert.NotNull(io.Rules[1].Instance);
        Assert.Equal("Root/A", io.Rules[1].Instance.Path);
        Assert.Equal("LevelA", io.Rules[1].Instance.Scene);
        Assert.Equal(0, io.Rules[1].Instance.Occurrence);
        Assert.True(io.Rules[1].BoolValue);
        Assert.Equal(0f, io.Current.Instances[0].ActivationDelay); // staging alone never writes a live instance
        Assert.False(io.Current.Instances[0].FirstPlatform); // snapshot is not modified until Activate
        Assert.True(io.Current.Instances[1].FirstPlatform);

        RelicFieldVerificationOutcome waiting = session.Observe();
        Assert.Equal("STAGED_BASELINE_VALUES_OBSERVED_AWAITING_ACTIVATION", waiting.Status);
        Assert.False(waiting.Match);

        io.Activate();
        RelicFieldVerificationOutcome patched = session.Observe();
        Assert.Equal("STAGED_PATCHED_ALL_VALUES_OBSERVED", patched.Status);
        Assert.True(patched.Match);
        Assert.True(io.Current.Instances[0].FirstPlatform); // explicit exception on the selected loaded instance
        Assert.False(io.Current.Instances[1].FirstPlatform);
        Assert.False(io.Baseline.Instances[0].FirstPlatform); // test fake baseline untouched
        Assert.True(io.Baseline.Instances[1].FirstPlatform);

        RelicFieldVerificationOutcome refused = session.Revert();
        Assert.Equal("REVERT_REFUSED_LIVE_VALUES_NOT_BASELINE_RUN_DEACTIVATE_FIRST", refused.Status);
        Assert.False(refused.Success);
        Assert.Equal(0, io.RevertCalls);
        Assert.True(session.IsStaged);

        io.Deactivate();
        RelicFieldVerificationOutcome reverted = session.Revert();
        Assert.Equal("REVERTED_BASELINE_RESTORED", reverted.Status);
        Assert.True(reverted.Success);
        Assert.True(reverted.Match);
        Assert.False(session.IsStaged);
        Assert.Equal(1, io.RevertCalls);
        Assert.Empty(io.Rules);

        JObject json = Json(reverted.EvidenceLine, RelicFieldVerificationCatalog.Marker);
        Assert.Equal("stats-relicfield-verification/1", (string)json["schema"]);
        Assert.Equal("TestMod", (string)json["owner"]);
        Assert.Equal("revert", (string)json["action"]);
        Assert.False((bool)json["gameplayEffectVerified"]);
        Assert.True((bool)json["playerObservationRequired"]);
        Assert.Equal("test-only-visible-target-observation-not-gameplay-pass", (string)json["classification"]);
        Assert.Equal("authored-field-values-and-live-component-state-only", (string)json["claimScope"]);
        Assert.NotNull(json["baseline"]);
        Assert.NotNull(json["patched"]);
        Assert.NotNull(json["reverted"]);
        Assert.NotNull(json["expected"]);
        Assert.NotNull(json["actual"]);
        Assert.NotNull(json["mismatches"]);
        Assert.Equal(2, ((JArray)json["rules"]).Count);
        Assert.Equal("family-default", (string)json["rules"][0]["scope"]);
        Assert.Equal("loaded-instance-exception", (string)json["rules"][1]["scope"]);
        Assert.Equal("Root/A", (string)json["rules"][1]["instance"]["path"]);
        Assert.NotEmpty((string)json["expectedBehavior"]);
        Assert.NotEmpty((string)json["playerSteps"]);
        Assert.True((bool)json["registration"]["attempted"]);
        Assert.True((bool)json["registration"]["callReturned"]);
        Assert.Equal("StatsRelicFieldVerification", (string)json["patchName"]);
        Assert.Empty((JArray)json["mismatches"]);
        Assert.True(reverted.ConsoleLine.Length <= 240);
        Assert.Contains("status=REVERTED_BASELINE_RESTORED", reverted.ConsoleLine);
        Assert.Contains("gameplayEffectVerified=false", reverted.ConsoleLine);
        Assert.Contains("[StatsRelicField]", reverted.ConsoleLine);
    }

    [Theory]
    [InlineData("activationDelay", "activationDelay", 1f, 2f)]
    [InlineData("deactivationDelay", "deactivationDelay", 1f, 2f)]
    public void DelayFields_TargetNonFirst_DefaultAppliesToOthers_ExceptionOnlyToLoadedInstance(string field, string jsonField, float defaultValue, float exceptionValue)
    {
        RelicFieldLiveInstance first = Live("Root/A0_First", true, true);
        first.FirstPlatform = true;
        first.ActivationDelay = 0f; first.DeactivationDelay = 3f;
        RelicFieldLiveInstance target = Live("Root/B_Target", false, true);
        target.ActivationDelay = 0f; target.DeactivationDelay = 3f;
        RelicFieldLiveInstance other = Live("Root/C_Other", false, true);
        other.ActivationDelay = 0f; other.DeactivationDelay = 3f;
        RelicFieldLiveInstance hidden = Live("Root/Hidden", false, false);
        hidden.ActivationDelay = 0f; hidden.DeactivationDelay = 3f;
        FakeFieldIO io = new FakeFieldIO(Baseline(first, target, other, hidden));
        RelicFieldVerificationSession session = new RelicFieldVerificationSession(io, "TestMod");

        RelicFieldVerificationOutcome staged = session.Apply(field, 1);
        Assert.Equal("RULES_STAGED_AWAITING_STATSPATCH_ACTIVATE", staged.Status);
        Assert.Null(io.Rules[0].Instance);
        Assert.Equal(defaultValue, io.Rules[0].FloatValue);
        Assert.Equal(exceptionValue, io.Rules[1].FloatValue);
        Assert.Equal("Root/B_Target", io.Rules[1].Instance.Path);

        io.Activate();
        RelicFieldVerificationOutcome patched = session.Observe();
        Assert.Equal("STAGED_PATCHED_ALL_VALUES_OBSERVED", patched.Status);
        JObject json = Json(patched.EvidenceLine, RelicFieldVerificationCatalog.Marker);
        JArray instances = (JArray)json["actual"]["instances"];
        Assert.Equal("true", (string)instances[0]["firstPlatform"]);
        Assert.Equal("2", (string)instances[1][jsonField]);
        Assert.Equal("1", (string)instances[0][jsonField]);
        Assert.Equal("1", (string)instances[2][jsonField]);
        Assert.Equal("1", (string)instances[3][jsonField]);
        Assert.Equal("family-default", (string)json["rules"][0]["scope"]);
        Assert.Equal("loaded-instance-exception", (string)json["rules"][1]["scope"]);
        Assert.NotEmpty((string)json["expectedBehavior"]);
        Assert.NotEmpty((string)json["playerSteps"]);

        io.Deactivate();
        Assert.Equal("REVERTED_BASELINE_RESTORED", session.Revert().Status);
        Assert.All(io.Current.Instances, instance => Assert.Equal(0f, instance.ActivationDelay));
        Assert.All(io.Current.Instances, instance => Assert.Equal(3f, instance.DeactivationDelay));
    }

    [Fact]
    public void HiddenOrInvisibleObjects_AreNeverEligibleTargets_AndRefusalsCarryExcludedDiagnostics()
    {
        RelicFieldLiveInstance hidden = Live("Root/Hidden", false, true);
        hidden.RendererVisible = false; // renderer exists/enabled but culled or not visible
        RelicFieldLiveInstance inactive = Live("Root/Inactive", false, true);
        inactive.ActiveInHierarchy = false;
        FakeFieldIO io = new FakeFieldIO(Baseline(Live("Root/Visible", true, true), hidden, inactive));
        RelicFieldVerificationSession session = new RelicFieldVerificationSession(io, "TestMod");

        Assert.Single(RelicFieldVerificationSession.EligibleInstances(io.Current));
        RelicFieldVerificationOutcome outOfRange = session.Apply("firstPlatform", 1);
        Assert.Equal("APPLY_REFUSED_TARGET_INDEX_OUT_OF_RANGE", outOfRange.Status);
        Assert.Equal(0, io.ApplyCalls);
        JObject json = Json(outOfRange.EvidenceLine, RelicFieldVerificationCatalog.Marker);
        JArray instances = (JArray)json["actual"]["instances"];
        Assert.Equal(3, instances.Count);
        Assert.Contains(instances, item => (string)item["identity"]["path"] == "Root/Hidden" && (bool)item["eligible"] == false && (string)item["excludedReason"] == "renderer-not-visible");
        Assert.Contains(instances, item => (string)item["identity"]["path"] == "Root/Inactive" && (string)item["excludedReason"] == "gameobject-inactive");
        Assert.False((bool)json["gameplayEffectVerified"]);
    }

    [Fact]
    public void NoVisibleEligibleTarget_IsRefused_WithRetryAfterPlayerRevealsIt()
    {
        RelicFieldLiveInstance hidden = Live("Root/A", false, false);
        hidden.Showing = true; // visible inputs still false; never a target while hidden
        FakeFieldIO io = new FakeFieldIO(Baseline(hidden, Live("Root/B", true, false)));
        RelicFieldVerificationSession session = new RelicFieldVerificationSession(io, "TestMod");
        RelicFieldVerificationOutcome refused = session.Apply("firstPlatform", 0);
        Assert.Equal("APPLY_REFUSED_NO_VISIBLE_ELIGIBLE_TARGET", refused.Status);
        Assert.Equal(0, io.ApplyCalls);
        Assert.Empty(io.Rules);
        JObject json = Json(refused.EvidenceLine, RelicFieldVerificationCatalog.Marker);
        Assert.Equal("false", (string)json["actual"]["instances"][0]["firstPlatform"]);
        Assert.Equal("gameobject-inactive", (string)json["actual"]["instances"][0]["excludedReason"]);

        // Operator reveals both platforms normally and retries with no harness state left behind.
        foreach (RelicFieldLiveInstance instance in io.Current.Instances)
        {
            instance.HasCollision = true; instance.ActiveInHierarchy = true; instance.ComponentEnabled = true;
            instance.RendererEnabled = true; instance.RendererVisible = true; instance.CollisionEnabled = true; instance.Showing = true;
        }
        RelicFieldVerificationOutcome retried = session.Apply("firstPlatform", 0);
        Assert.Equal("RULES_STAGED_AWAITING_STATSPATCH_ACTIVATE", retried.Status);
        Assert.Equal(1, io.ApplyCalls);
    }

    [Fact]
    public void AmbiguousOccurrence_IsNeverAnEligibleTargetOrMatchingWitness()
    {
        RelicFieldLiveInstance ambiguousTarget = Live("Root/Duplicate", false, true);
        ambiguousTarget.Identity.Occurrence = "ambiguous";
        RelicFieldLiveInstance ambiguousWitness = Live("Root/Witness", true, true);
        ambiguousWitness.Identity.Occurrence = "ambiguous";
        FakeFieldIO io = new FakeFieldIO(Baseline(ambiguousTarget, ambiguousWitness));
        RelicFieldVerificationSession session = new RelicFieldVerificationSession(io, "TestMod");

        Assert.Empty(RelicFieldVerificationSession.EligibleInstances(io.Current));
        Assert.Equal("ambiguous-or-invalid-identity", ambiguousTarget.ExcludedReason);
        RelicFieldVerificationOutcome refused = session.Apply("firstPlatform", 0);
        Assert.Equal("APPLY_REFUSED_NO_VISIBLE_ELIGIBLE_TARGET", refused.Status);
        Assert.Equal(0, io.ApplyCalls);
        JObject json = Json(refused.EvidenceLine, RelicFieldVerificationCatalog.Marker);
        Assert.All((JArray)json["actual"]["instances"], item => Assert.False((bool)item["eligible"]));
    }

    [Fact]
    public void DelayField_RejectsFirstPlatformTarget_AndRequiresAnotherVisibleNonFirstComparisonTarget()
    {
        FakeFieldIO io = new FakeFieldIO(Baseline(Live("Root/A_First", true, true), Live("Root/B", false, true), Live("Root/Hidden", false, false)));
        RelicFieldVerificationSession session = new RelicFieldVerificationSession(io, "TestMod");
        Assert.Equal("APPLY_REFUSED_TARGET_FIRST_PLATFORM_REQUIRED", session.Apply("activationDelay", 0).Status);
        io.Current = FakeFieldIO.Clone(io.Baseline);
        io.Current.Instances.RemoveAt(1); // only first visible + hidden non-first, hidden is ineligible
        io.Current.Instances[0].FirstPlatform = false;
        RelicFieldVerificationOutcome noComparison = session.Apply("deactivationDelay", 0);
        Assert.Equal("APPLY_REFUSED_NO_COMPARISON_TARGET", noComparison.Status);
        Assert.Equal(0, io.ApplyCalls);
    }

    [Fact]
    public void Apply_RefusesUnsupportedField_RegistrationGates_AndInventoryFlags()
    {
        FakeFieldIO io = new FakeFieldIO(Baseline(Live("Root/A", false, true), Live("Root/B", true, true)));
        RelicFieldVerificationSession session = new RelicFieldVerificationSession(io, "TestMod");
        Assert.Equal("APPLY_REFUSED_UNSUPPORTED_FIELD", session.Apply("showing", 0).Status);
        Assert.Equal("APPLY_REFUSED_UNSUPPORTED_FIELD", session.Apply("FirstPlatform", 0).Status);

        io.Registration = new RelicFieldRegistration();
        Assert.Equal("APPLY_REFUSED_PATCH_NOT_REGISTERED", session.Apply("firstPlatform", 0).Status);
        io.Registration = new RelicFieldRegistration { Attempted = true, CallReturned = false, Error = "duplicate" };
        Assert.Equal("APPLY_REFUSED_PATCH_REGISTRATION_ERROR", session.Apply("firstPlatform", 0).Status);
        io.Registration = new RelicFieldRegistration { Attempted = true, CallReturned = true };

        io.Current.Owned = false;
        Assert.Equal("APPLY_REFUSED_NOT_OWNED", session.Apply("firstPlatform", 0).Status);
        io.Current = FakeFieldIO.Clone(io.Baseline); io.Current.Equipped = false;
        Assert.Equal("APPLY_REFUSED_NOT_EQUIPPED", session.Apply("firstPlatform", 0).Status);
        io.Current = FakeFieldIO.Clone(io.Baseline); io.Current.RevealFlag = false;
        Assert.Equal("APPLY_REFUSED_REVEAL_FLAG_NOT_SET", session.Apply("firstPlatform", 0).Status);
        io.Current = FakeFieldIO.Clone(io.Baseline); io.ThrowObserve = true;
        Assert.Equal("APPLY_REFUSED_OBSERVATION_ERROR", session.Apply("firstPlatform", 0).Status);
        io.ThrowObserve = false;
        Assert.Equal(0, io.ApplyCalls);
        Assert.False(session.IsStaged);
    }

    [Fact]
    public void StagingFailureAndRevertFailure_AreRetryable_AndUnexpectedLiveValuesAreReported()
    {
        FakeFieldIO io = new FakeFieldIO(Baseline(Live("Root/A", false, true), Live("Root/B", true, true)));
        RelicFieldVerificationSession session = new RelicFieldVerificationSession(io, "TestMod");
        io.FailApply = true;
        RelicFieldVerificationOutcome failed = session.Apply("firstPlatform", 0);
        Assert.Equal("APPLY_CALL_FAILED", failed.Status);
        Assert.False(session.IsStaged);
        io.FailApply = false;
        Assert.Equal("RULES_STAGED_AWAITING_STATSPATCH_ACTIVATE", session.Apply("firstPlatform", 0).Status);

        // A conflicting writer changes an unrelated platform: mismatch is reported, never fabricated success.
        io.Activate();
        io.Current.Instances[0].FirstPlatform = false; // the explicit exception promotion of the target was overwritten
        RelicFieldVerificationOutcome conflict = session.Observe();
        Assert.Equal("STAGED_UNEXPECTED_VALUES_OBSERVED", conflict.Status);
        JObject json = Json(conflict.EvidenceLine, RelicFieldVerificationCatalog.Marker);
        Assert.NotEmpty((JArray)json["mismatches"]);

        io.Deactivate();
        io.FailRevert = true;
        Assert.Equal("REVERT_CALL_FAILED", session.Revert().Status);
        Assert.True(session.IsStaged);
        io.FailRevert = false;
        RelicFieldVerificationOutcome retried = session.Revert();
        Assert.Equal("REVERTED_BASELINE_RESTORED", retried.Status);
        Assert.False(session.IsStaged);
        Assert.Equal("ALREADY_IDLE_NO_STAGED_RULES", session.Revert().Status);
    }

    [Fact]
    public void Reset_WithStagedRules_ClearsOnlyAfterObservedBaseline_AndIdleObserveReportsReadState()
    {
        FakeFieldIO io = new FakeFieldIO(Baseline(Live("Root/A", false, true), Live("Root/B", true, true)));
        RelicFieldVerificationSession session = new RelicFieldVerificationSession(io, "TestMod");
        Assert.Equal("RESET_IDLE_HISTORY_CLEARED", session.Reset().Status);
        Assert.Equal("RULES_STAGED_AWAITING_STATSPATCH_ACTIVATE", session.Apply("firstPlatform", 0).Status);
        io.Activate();
        RelicFieldVerificationOutcome refusedActiveReset = session.Reset();
        Assert.Equal("RESET_REFUSED_LIVE_VALUES_NOT_BASELINE_RUN_DEACTIVATE_FIRST", refusedActiveReset.Status);
        Assert.False(refusedActiveReset.Success);
        Assert.True(session.IsStaged);
        Assert.Equal(0, io.RevertCalls);
        io.Deactivate();
        RelicFieldVerificationOutcome reset = session.Reset();
        Assert.Equal("RESET_REVERTED_BASELINE_RESTORED_HISTORY_CLEARED", reset.Status);
        Assert.True(reset.Match);
        Assert.False(session.IsStaged);
        Assert.Equal(1, io.RevertCalls);
        Assert.Empty(io.Rules);
        Assert.False(io.Current.Instances[0].FirstPlatform);
        Assert.True(io.Current.Instances[1].FirstPlatform);
        io.Deactivate();
        Assert.Equal("IDLE_OBSERVED_NO_ACTIVE_SCENARIO", session.Observe().Status);
        Assert.Equal("STATUS_READ_ONLY", session.Status().Status);
    }

    [Fact]
    public void AlreadyStagedApply_DoesNotReapplyRules()
    {
        FakeFieldIO io = new FakeFieldIO(Baseline(Live("Root/A", false, true), Live("Root/B", true, true)));
        RelicFieldVerificationSession session = new RelicFieldVerificationSession(io, "TestMod");
        session.Apply("firstPlatform", 0);
        RelicFieldVerificationOutcome again = session.Apply("firstPlatform", 0);
        Assert.Equal("ALREADY_STAGED_OBSERVED_NO_REAPPLY", again.Status);
        Assert.Equal(1, io.ApplyCalls);
        Assert.Equal("ALREADY_STAGED_OTHER_PARAMETERS_RUN_REVERT_FIRST", session.Apply("firstPlatform", 1).Status);
        Assert.Equal(1, io.ApplyCalls);
    }

    [Fact]
    public void FirstPlatform_RequiresNonFirstTarget_AndDemotableVisibleWitness_ThenRetryCanStage()
    {
        FakeFieldIO io = new FakeFieldIO(Baseline(Live("Root/A", true, true), Live("Root/B", false, true)));
        RelicFieldVerificationSession session = new RelicFieldVerificationSession(io, "TestMod");
        Assert.Equal("APPLY_REFUSED_FIRST_PLATFORM_TARGET_NOT_NON_FIRST", session.Apply("firstPlatform", 0).Status);
        io.Baseline.Instances[0].FirstPlatform = false;
        io.Current = FakeFieldIO.Clone(io.Baseline);
        Assert.Equal("APPLY_REFUSED_NO_COMPARISON_TARGET", session.Apply("firstPlatform", 0).Status);
        Assert.Equal(0, io.ApplyCalls);
        Assert.False(session.IsStaged);

        io.Baseline.Instances[1].FirstPlatform = true;
        io.Current = FakeFieldIO.Clone(io.Baseline);
        RelicFieldVerificationOutcome retried = session.Apply("firstPlatform", 0);
        Assert.Equal("RULES_STAGED_AWAITING_STATSPATCH_ACTIVATE", retried.Status);
        Assert.Equal(1, io.ApplyCalls);
        JObject staged = Json(retried.EvidenceLine, RelicFieldVerificationCatalog.Marker);
        Assert.NotEmpty((string)staged["expectedBehavior"]);
        Assert.NotEmpty((string)staged["playerSteps"]);
        Assert.Equal("Root/A", (string)staged["rules"][1]["instance"]["path"]);
    }

    [Theory]
    [InlineData("activationDelay")]
    [InlineData("deactivationDelay")]
    public void DelayFields_RequireBaselinesWhereFamilyAndExceptionProbesBothChangeSomething(string field)
    {
        RelicFieldLiveInstance target = Live("Root/A_Target", false, true);
        RelicFieldLiveInstance witness = Live("Root/B_Witness", false, true);
        target.ActivationDelay = 0f; target.DeactivationDelay = 3f;
        witness.ActivationDelay = 0f; witness.DeactivationDelay = 3f;
        FakeFieldIO io = new FakeFieldIO(Baseline(target, witness));
        RelicFieldVerificationSession session = new RelicFieldVerificationSession(io, "TestMod");

        if (field == "activationDelay") io.Current.Instances[1].ActivationDelay = 1f; else io.Current.Instances[1].DeactivationDelay = 1f;
        Assert.Equal("APPLY_REFUSED_NO_COMPARISON_TARGET", session.Apply(field, 0).Status);
        if (field == "activationDelay") { io.Current.Instances[0].ActivationDelay = 2f; io.Current.Instances[1].ActivationDelay = 0f; }
        else { io.Current.Instances[0].DeactivationDelay = 2f; io.Current.Instances[1].DeactivationDelay = 3f; }
        Assert.Equal("APPLY_REFUSED_TARGET_BASELINE_EQUALS_EXCEPTION_VALUE", session.Apply(field, 0).Status);
        Assert.Equal(0, io.ApplyCalls);
        Assert.False(session.IsStaged);
    }

    [Fact]
    public void CommandLine_ParsesActions_AndRejectsBadArguments()
    {
        Assert.Equal("help", RelicFieldCommandLine.Parse(new[] { "statstest" }).Action);
        RelicFieldCommandRequest apply = RelicFieldCommandLine.Parse(new[] { "statstest", "apply", "activationDelay", "2" });
        Assert.True(apply.IsValid);
        Assert.Equal("apply", apply.Action);
        Assert.Equal("activationDelay", apply.Field);
        Assert.Equal(2, apply.TargetIndex);
        Assert.False(RelicFieldCommandLine.Parse(new[] { "statstest", "apply", "activationDelay", "-1" }).IsValid);
        Assert.False(RelicFieldCommandLine.Parse(new[] { "statstest", "apply", "activationDelay", "x" }).IsValid);
        Assert.False(RelicFieldCommandLine.Parse(new[] { "statstest", "apply", "activationDelay" }).IsValid);
        Assert.False(RelicFieldCommandLine.Parse(new[] { "statstest", "apply", "activationDelay", "1", "extra" }).IsValid);
        Assert.False(RelicFieldCommandLine.Parse(new[] { "statstest", "explode" }).IsValid);
        Assert.False(RelicFieldCommandLine.Parse(new[] { "statstest", "status", "extra" }).IsValid);
        Assert.True(RelicFieldCommandLine.Parse(new[] { "statstest", "STATUS" }).IsValid);
        Assert.True(RelicFieldCommandLine.Parse(new[] { "statstest", "revert" }).IsValid);
    }
}
