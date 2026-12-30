using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using Blasphemous.Framework.Stats.TestMod.RelicVerification;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests.TestMod;

/// <summary>
/// Contract coverage for the test-only RE02 scenario definitions when consumed by the existing
/// production Relic bell resolver, immutable plan and pure override pass with plain-data targets.
/// No BepInEx plugin, Harmony patch application, Unity component, FMOD instance or player input is
/// executed here; these are not real-game evidence.
/// </summary>
public class RelicBellRuleScenarioTests
{
    private static readonly string[] Modes = RelicBellScenarioCatalog.GetInvalidModes();

    [Fact]
    public void ValidScenarioRuleResolvesAllEffectiveInputsAndMapsNormalizedDistanceToAuthoredLevels()
    {
        RelicMechanicsPatch patch = RelicBellScenarioCatalog.CreateValidPatch();
        var diagnostics = new List<string>();

        RelicBellResolution resolution = RelicBellResolver.Resolve(
            new[] { patch }, candidate => ReferenceEquals(candidate, patch), diagnostics.Add);

        RelicBellClaim claim = Assert.Single(resolution.Claims);
        Assert.Same(patch, claim.Patch);
        Assert.Same(patch.bellRules[0], claim.Rule);
        Assert.Equal(0, claim.RuleIndex);
        Assert.Empty(diagnostics);
        var plan = new RelicBellPlan(claim);
        Assert.Equal("RE02", plan.Bell);
        Assert.Equal(0.75f, plan.DetectionInterval);
        Assert.Equal(1.25f, plan.InitialWarningDelay);
        Assert.Equal(3, plan.IntensityLevels);
        Assert.Equal(new[] { 0.25f, 0.75f, 1f }, plan.DistanceToLevel.Select(b => b.UpperNormalizedDistance).ToArray());
        Assert.Equal(new[] { 3, 2, 1 }, plan.DistanceToLevel.Select(b => b.Level).ToArray());

        var cases = new[]
        {
            (progress: 0f, expected: 3),
            (progress: 0.2499f, expected: 3),
            (progress: 0.25f, expected: 2),
            (progress: 0.7499f, expected: 2),
            (progress: 0.75f, expected: 1),
            (progress: 0.9999f, expected: 1),
        };
        foreach ((float progress, int expected) in cases)
        {
            int computedCandidate = RelicBellIntensity.VanillaIntensity(progress);
            int effective = RelicBellIntensity.Complete(computedCandidate, progress, plan, diagnostics.Add);
            Assert.Equal(expected, effective);
            Assert.InRange(effective, 1, plan.IntensityLevels);
        }
        Assert.Empty(diagnostics);
        Assert.Equal(0.75f, plan.DetectionInterval);
        Assert.Equal(1.25f, plan.InitialWarningDelay);
        Assert.Equal(3, plan.IntensityLevels);
    }

    public static IEnumerable<object[]> InvalidModeAndActivationStates()
    {
        foreach (string mode in Modes)
        {
            yield return new object[] { mode, true };
            yield return new object[] { mode, false };
        }
    }

    [Theory]
    [MemberData(nameof(InvalidModeAndActivationStates))]
    public void InvalidAuthoredDomainIsRejectedWithTheExactReplayableDiagnosticEvenWhenInactive(
        string mode,
        bool active)
    {
        RelicMechanicsPatch carrier = RelicBellScenarioCatalog.CreateInvalidCarrierPatch();
        Assert.True(RelicBellScenarioCatalog.TryBuildInvalidRule(mode, out RelicBellRule rule));
        carrier.bellRules.Add(rule);
        var diagnostics = new List<string>();

        RelicBellResolution resolution = RelicBellResolver.Resolve(
            new[] { carrier }, candidate => active && ReferenceEquals(candidate, carrier), diagnostics.Add);

        Assert.Empty(resolution.Claims);
        string diagnostic = Assert.Single(diagnostics);
        Assert.True(RelicBellScenarioCatalog.TryBuildInvalidDiagnostic(mode, out string expected));
        Assert.Equal(expected, diagnostic);
        Assert.Contains("Relic mechanics patch `testmod_a_re02_bell_invalid` bell rule `RE02` at index 0 has invalid ", diagnostic);
        Assert.EndsWith("; skipping the rule", diagnostic);
        Assert.Single(carrier.bellRules);
        Assert.Same(rule, carrier.bellRules[0]);
    }

    [Fact]
    public void FirstValidActiveOwnerWinsWhileInvalidCarrierAndLaterRulesAreDiagnosedWithoutClaim()
    {
        RelicMechanicsPatch invalidCarrier = RelicBellScenarioCatalog.CreateInvalidCarrierPatch();
        Assert.True(RelicBellScenarioCatalog.TryBuildInvalidRule("interval", out RelicBellRule invalidRule));
        invalidCarrier.bellRules.Add(invalidRule);
        RelicMechanicsPatch owner = RelicBellScenarioCatalog.CreateValidPatch();
        RelicMechanicsPatch later = RelicBellScenarioCatalog.CreateValidPatch();
        later.name = "testmod_a_re02_bell_rules_later";
        later.bellRules[0].detectionInterval = 2f;
        var diagnostics = new List<string>();

        RelicBellResolution resolution = RelicBellResolver.Resolve(
            new[] { invalidCarrier, owner, later }, _ => true, diagnostics.Add);

        RelicBellClaim claim = Assert.Single(resolution.Claims);
        Assert.Same(owner, claim.Patch);
        var plan = new RelicBellPlan(claim);
        Assert.Equal(0.75f, plan.DetectionInterval);
        Assert.Equal(2, diagnostics.Count);
        Assert.True(RelicBellScenarioCatalog.TryBuildInvalidDiagnostic("interval", out string expectedInvalid));
        Assert.Equal(expectedInvalid, diagnostics[0]);
        Assert.Equal(
            "Skipping Relic bell `RE02` in stats patch `testmod_a_re02_bell_rules_later`: already controlled by `testmod_a_re02_bell_rules` in this pass",
            diagnostics[1]);
        Assert.Equal(2f, later.bellRules[0].detectionInterval);
    }

    [Fact]
    public void InactiveValidRuleDoesNotClaimAndTheLaterActiveValidRuleOwnsThePlan()
    {
        RelicMechanicsPatch inactive = RelicBellScenarioCatalog.CreateValidPatch();
        inactive.name = "testmod_a_re02_bell_rules_inactive";
        inactive.bellRules[0].detectionInterval = 5f;
        RelicMechanicsPatch active = RelicBellScenarioCatalog.CreateValidPatch();
        active.bellRules[0].detectionInterval = 1.5f;
        var diagnostics = new List<string>();

        RelicBellResolution resolution = RelicBellResolver.Resolve(
            new[] { inactive, active },
            candidate => ReferenceEquals(candidate, active),
            diagnostics.Add);

        RelicBellClaim claim = Assert.Single(resolution.Claims);
        Assert.Same(active, claim.Patch);
        Assert.Equal(1.5f, new RelicBellPlan(claim).DetectionInterval);
        Assert.Empty(diagnostics);
    }

    [Fact]
    public void ReconcileWithoutALiveBellReportsTheMissingTargetAndNeverBindsOrMutatesAnything()
    {
        RelicMechanicsPatch patch = RelicBellScenarioCatalog.CreateValidPatch();
        var diagnostics = new List<string>();
        var pass = new RelicBellOverridePass(() => new FakeBellHost());
        var unrelated = new SentinelBell();

        pass.Reconcile(new[] { patch }, _ => true, diagnostics.Add);

        Assert.Equal(
            "No live target found for Relic bell `RE02` claimed by stats patch `testmod_a_re02_bell_rules`; no override applied",
            Assert.Single(diagnostics));
        Assert.False(pass.IsApplied(patch));
        Assert.False(pass.TryGetPlan(unrelated, out _));
        Assert.False(pass.TryCompleteIntensity(unrelated, 5, 0.1f, out int effective));
        Assert.Equal(5, effective);
        Assert.Single(diagnostics);
        AssertSentinelUnchanged(unrelated);
    }

    [Fact]
    public void OutOfBandGameComputationFallsBackReportsOncePerPassRetainsBindingAndNeverWritesPresentationOrDebugState()
    {
        RelicMechanicsPatch patch = RelicBellScenarioCatalog.CreateValidPatch();
        var sentinel = new SentinelBell();
        var unrelated = new SentinelBell();
        var host = new FakeBellHost(sentinel);
        var pass = new RelicBellOverridePass(() => host);
        var diagnostics = new List<string>();

        pass.Reconcile(new[] { patch }, _ => true, diagnostics.Add);

        Assert.Empty(diagnostics);
        Assert.True(pass.IsApplied(patch));
        Assert.True(pass.TryGetPlan(sentinel, out RelicBellPlan boundPlan));
        Assert.False(pass.TryGetPlan(unrelated, out _));
        Assert.Equal(0.75f, boundPlan.DetectionInterval);
        Assert.Equal(1.25f, boundPlan.InitialWarningDelay);
        Assert.Equal(3, boundPlan.IntensityLevels);

        // The game's own candidate at normalized progress 1.0 is ceil(5 - 1*5) = 0. No
        // authored band matches progress exactly 1, so the query falls back to that vanilla result.
        int candidateAtOne = RelicBellIntensity.VanillaIntensity(1f);
        Assert.Equal(0, candidateAtOne);
        Assert.True(pass.TryCompleteIntensity(sentinel, candidateAtOne, 1f, out int fallbackAtOne));
        Assert.Equal(0, fallbackAtOne);
        string expectedAtOne = ExpectedFallbackDiagnostic(0, 1f, 0, "normalized distance has no authored band");
        Assert.Equal(expectedAtOne, Assert.Single(diagnostics));

        // A repeated query in the same pass still uses the fallback but does not spam the report.
        Assert.True(pass.TryCompleteIntensity(sentinel, candidateAtOne, 1f, out int repeatedFallback));
        Assert.Equal(0, repeatedFallback);
        Assert.Single(diagnostics);

        // Progress beyond 1 is also out of domain; its vanilla result is negative. The framework
        // reports it without writing audio/FMOD or halo indices; the game's existing consumer decides
        // what to do with the returned value.
        int candidateBeyond = RelicBellIntensity.VanillaIntensity(1.5f);
        Assert.Equal(-2, candidateBeyond);
        Assert.True(pass.TryCompleteIntensity(sentinel, candidateBeyond, 1.5f, out int fallbackBeyond));
        Assert.Equal(-2, fallbackBeyond);
        Assert.Equal(2, diagnostics.Count);
        Assert.Equal(ExpectedFallbackDiagnostic(-2, 1.5f, -2, "normalized distance has no authored band"), diagnostics[1]);

        // Returning inside the authored bands still uses the retained binding and authored mapping.
        Assert.True(pass.TryCompleteIntensity(sentinel, RelicBellIntensity.VanillaIntensity(0.1f), 0.1f, out int insideHigh));
        Assert.Equal(3, insideHigh);
        Assert.True(pass.TryCompleteIntensity(sentinel, RelicBellIntensity.VanillaIntensity(0.3f), 0.3f, out int insideMiddle));
        Assert.Equal(2, insideMiddle);
        Assert.True(pass.TryCompleteIntensity(sentinel, RelicBellIntensity.VanillaIntensity(0.8f), 0.8f, out int insideLow));
        Assert.Equal(1, insideLow);
        Assert.Equal(2, diagnostics.Count);
        Assert.True(pass.TryGetPlan(sentinel, out RelicBellPlan retained));
        Assert.Same(boundPlan, retained);

        // Deactivation drops the in-memory binding; TryCompleteIntensity then returns false and the
        // unmodified candidate to the game's own caller without a fallback report.
        var deactivatedDiagnostics = new List<string>();
        pass.Reconcile(new[] { patch }, _ => false, deactivatedDiagnostics.Add);
        Assert.Empty(deactivatedDiagnostics);
        Assert.False(pass.IsApplied(patch));
        Assert.False(pass.TryGetPlan(sentinel, out _));
        Assert.False(pass.TryCompleteIntensity(sentinel, candidateBeyond, 1.5f, out int unboundResult));
        Assert.Equal(candidateBeyond, unboundResult);
        Assert.Empty(deactivatedDiagnostics);

        // A second pass starts a fresh once-per-pass report set and can bind the same handle again.
        var secondPassDiagnostics = new List<string>();
        pass.Reconcile(new[] { patch }, _ => true, secondPassDiagnostics.Add);
        Assert.True(pass.TryCompleteIntensity(sentinel, candidateAtOne, 1f, out int secondPassFallback));
        Assert.Equal(0, secondPassFallback);
        Assert.Equal(expectedAtOne, Assert.Single(secondPassDiagnostics));

        AssertSentinelUnchanged(sentinel);
        AssertSentinelUnchanged(unrelated);
    }

    private static string ExpectedFallbackDiagnostic(int computedEffective, float progress, int vanilla, string reason)
    {
        return "Relic bell `RE02` claimed by stats patch `testmod_a_re02_bell_rules` computed effective intensity "
            + computedEffective.ToString(CultureInfo.InvariantCulture)
            + " outside the supported domain 1..3 at normalized progress "
            + progress.ToString("R", CultureInfo.InvariantCulture)
            + " (" + reason + "); using vanilla result "
            + vanilla.ToString(CultureInfo.InvariantCulture)
            + " for this query";
    }

    private static void AssertSentinelUnchanged(SentinelBell sentinel)
    {
        Assert.Equal(777, sentinel.AudioIntensity);
        Assert.Equal(9.25f, sentinel.HaloDuration);
        Assert.Equal(123456, sentinel.HaloColor);
        Assert.Equal(888, sentinel.GlowColor);
        Assert.Equal(1, sentinel.FmodDistanceParameter);
        Assert.Equal(0, sentinel.FmodPlaybackWrites);
        Assert.Equal(0, sentinel.DebugCacheWrites);
        Assert.Equal(0, sentinel.PresentationWrites);
    }

    private sealed class FakeBellHost : IRelicBellMechanicsHost
    {
        private readonly object[] _targets;

        internal FakeBellHost(params object[] targets)
        {
            _targets = targets;
        }

        public IEnumerable<RelicBellLiveTarget> FindLiveBellTargets()
        {
            return _targets.Select(target => new RelicBellLiveTarget(target, RelicBellIds.IncorruptHandBell)).ToArray();
        }
    }

    /// <summary>
    /// Fields a buggy override implementation might write. The production pass has only a read-only
    /// host port and returns numbers; it never receives a writer for any of these fields.
    /// </summary>
    private sealed class SentinelBell
    {
        internal int AudioIntensity = 777;
        internal float HaloDuration = 9.25f;
        internal int HaloColor = 123456;
        internal int GlowColor = 888;
        internal int FmodDistanceParameter = 1;
        internal int FmodPlaybackWrites = 0;
        internal int DebugCacheWrites = 0;
        internal int PresentationWrites = 0;
    }
}
