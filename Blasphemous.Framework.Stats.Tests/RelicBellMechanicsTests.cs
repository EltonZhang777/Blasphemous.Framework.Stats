using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.Patches.RelicMechanicsPatches;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using Blasphemous.NewbieEltonLibs.Serialization;
using HarmonyLib;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Plain-data tests for the independent bell mechanics pass: authored domains, resolution,
    /// binding lifecycle, the real-computation completion seam, and Release IL adapter shapes. No
    /// Unity scene, game object, audio device, or FMOD event participates.
    /// </summary>
    public sealed class RelicBellMechanicsTests
    {
        [Fact]
        public void JsonContractRoundTripsBellRulesAndKeepsRuntimeStateOut()
        {
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
            var patch = new RelicMechanicsPatch
            {
                name = "relic-bells",
                activeType = BaseStatsPatch.ActiveType.Manually,
                activeFlag = "",
                gateRules = [new RelicGateRule { gate = RelicGateIds.Re04LeftPuzzleCheck, forceResult = true }],
                bellRules =
                [
                    new RelicBellRule
                    {
                        bell = RelicBellIds.IncorruptHandBell,
                        detectionInterval = 0.75f,
                        initialWarningDelay = 1.25f,
                        intensityLevels = 3,
                        distanceToLevel =
                        [
                            new RelicBellIntensityBand { upperNormalizedDistance = 0.25f, level = 3 },
                            new RelicBellIntensityBand { upperNormalizedDistance = 0.75f, level = 2 },
                            new RelicBellIntensityBand { upperNormalizedDistance = 1f, level = 1 },
                        ],
                    },
                    new RelicBellRule { bell = RelicBellIds.IncorruptHandBell, detectionInterval = 2f },
                ],
            };

            BaseStatsPatch authored = patch;
            string json = JsonConvert.SerializeObject(authored, Formatting.None, settings);
            RelicMechanicsPatch copy = Assert.IsType<RelicMechanicsPatch>(
                JsonConvert.DeserializeObject<BaseStatsPatch>(json, settings));

            Assert.Equal("relic-bells", copy.name);
            Assert.Single(copy.gateRules);
            Assert.True(copy.gateRules[0].forceResult);
            Assert.Equal(2, copy.bellRules.Count);
            RelicBellRule first = copy.bellRules[0];
            Assert.Equal(RelicBellIds.IncorruptHandBell, first.bell);
            Assert.Equal(0.75f, first.detectionInterval);
            Assert.Equal(1.25f, first.initialWarningDelay);
            Assert.Equal(3, first.intensityLevels);
            Assert.Equal(3, first.distanceToLevel.Count);
            Assert.Equal(0.25f, first.distanceToLevel[0].upperNormalizedDistance);
            Assert.Equal(3, first.distanceToLevel[0].level);
            Assert.Equal(0.75f, first.distanceToLevel[1].upperNormalizedDistance);
            Assert.Equal(2, first.distanceToLevel[1].level);
            Assert.Equal(1f, first.distanceToLevel[2].upperNormalizedDistance);
            Assert.Equal(1, first.distanceToLevel[2].level);
            RelicBellRule second = copy.bellRules[1];
            Assert.Equal(2f, second.detectionInterval);
            Assert.Null(second.initialWarningDelay);
            Assert.Null(second.intensityLevels);
            Assert.Null(second.distanceToLevel);
            Assert.Contains("\"bellRules\":", json);
            Assert.Contains("RelicMechanics.RelicMechanicsPatch", json);
            Assert.DoesNotContain("isActive", json);
            Assert.DoesNotContain("isApplied", json);
            Assert.DoesNotContain("RelicBellPlan", json);
        }

        [Fact]
        public void JsonIgnoresUnsupportedFieldsInsteadOfTurningThemIntoBellState()
        {
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
            BaseStatsPatch authored = BellPatch("unsupported-fields", new RelicBellRule
            {
                bell = RelicBellIds.IncorruptHandBell,
                detectionInterval = 1.5f,
            });
            string json = JsonConvert.SerializeObject(authored, Formatting.None, settings);
            json = json.Substring(0, json.Length - 1)
                + ",\"haloTransparency\":0.02,\"audioId\":\"other\",\"debugCache\":7,"
                + "\"haloDuration\":99,\"glow\":\"OtherGlow\",\"fmodParameter\":\"Authored\"}";

            RelicMechanicsPatch copy = Assert.IsType<RelicMechanicsPatch>(
                JsonConvert.DeserializeObject<BaseStatsPatch>(json, settings));

            Assert.Single(copy.bellRules);
            Assert.Equal(1.5f, copy.bellRules[0].detectionInterval);
            Assert.Null(copy.bellRules[0].initialWarningDelay);
            Assert.Null(copy.bellRules[0].intensityLevels);
            Assert.Null(copy.bellRules[0].distanceToLevel);
            string reserialized = JsonConvert.SerializeObject(copy, Formatting.None, settings);
            Assert.DoesNotContain("haloTransparency", reserialized);
            Assert.DoesNotContain("haloDuration", reserialized);
            Assert.DoesNotContain("audioId", reserialized);
            Assert.DoesNotContain("debugCache", reserialized);
            Assert.DoesNotContain("fmodParameter", reserialized);
        }

        [Fact]
        public void InvalidAuthoredRulesAreRejectedAsAWholeWithADiagnostic()
        {
            Action<RelicBellRule>[] invalid =
            [
                rule => { },
                rule => rule.detectionInterval = 0.049f,
                rule => rule.detectionInterval = 60.01f,
                rule => rule.detectionInterval = float.NaN,
                rule => rule.detectionInterval = float.PositiveInfinity,
                rule => rule.initialWarningDelay = -0.001f,
                rule => rule.initialWarningDelay = 60.01f,
                rule => rule.initialWarningDelay = float.NaN,
                rule => rule.initialWarningDelay = float.NegativeInfinity,
                rule => rule.intensityLevels = 0,
                rule => rule.intensityLevels = 6,
                rule => rule.intensityLevels = -1,
                rule => rule.distanceToLevel = [],
                rule => rule.distanceToLevel = [null],
                rule => rule.distanceToLevel = [Band(0.1f, 1), Band(0.2f, 1), Band(0.3f, 1), Band(0.4f, 1), Band(0.5f, 1), Band(1f, 1)],
                rule => rule.distanceToLevel = [Band(0f, 1), Band(1f, 1)],
                rule => rule.distanceToLevel = [Band(0.5f, 1), Band(0.5f, 1), Band(1f, 1)],
                rule => rule.distanceToLevel = [Band(0.7f, 1), Band(0.6f, 1), Band(1f, 1)],
                rule => rule.distanceToLevel = [Band(1.01f, 1)],
                rule => rule.distanceToLevel = [Band(float.NaN, 1), Band(1f, 1)],
                rule => rule.distanceToLevel = [Band(0.5f, 1), Band(0.9f, 1)],
                rule => rule.distanceToLevel = [Band(0.5f, 0), Band(1f, 1)],
                rule => rule.distanceToLevel = [Band(0.5f, 6), Band(1f, 1)],
                rule => { rule.intensityLevels = 2; rule.distanceToLevel = [Band(0.5f, 3), Band(1f, 1)]; },
            ];

            foreach (Action<RelicBellRule> configure in invalid)
            {
                var rule = new RelicBellRule { bell = RelicBellIds.IncorruptHandBell };
                configure(rule);
                var patch = BellPatch("invalid", rule);
                var diagnostics = new List<string>();

                RelicBellResolution resolution = RelicBellResolver.Resolve([patch], _ => true, diagnostics.Add);

                Assert.Empty(resolution.Claims);
                Assert.Single(diagnostics);
                Assert.Contains("invalid", diagnostics[0]);
                Assert.Contains("skipping the rule", diagnostics[0]);
            }
        }

        [Fact]
        public void NullEmptyAndUnknownBellRulesAreDiagnosedWithoutClaims()
        {
            var diagnostics = new List<string>();
            var patch = new RelicMechanicsPatch
            {
                name = "structure",
                bellRules = [null, new RelicBellRule { bell = "", detectionInterval = 1f }, new RelicBellRule { bell = "RE99", detectionInterval = 1f }],
            };

            RelicBellResolution resolution = RelicBellResolver.Resolve([patch], _ => true, diagnostics.Add);

            Assert.Empty(resolution.Claims);
            Assert.Equal(3, diagnostics.Count);
            Assert.Contains("null bell rule", diagnostics[0]);
            Assert.Contains("without a bell", diagnostics[1]);
            Assert.Contains("unknown Relic bell `RE99`", diagnostics[2]);
        }

        [Fact]
        public void SupportedDomainBoundariesResolveAndOmittedFieldsKeepVanillaFallbacks()
        {
            (Action<RelicBellRule> Configure, Action<RelicBellValidatedRule> Verify)[] accepted =
            [
                (rule => rule.detectionInterval = RelicBellDomains.MinDetectionInterval, value => Assert.Equal(0.05f, value.DetectionInterval)),
                (rule => rule.detectionInterval = RelicBellDomains.MaxDetectionInterval, value => Assert.Equal(60f, value.DetectionInterval)),
                (rule => rule.initialWarningDelay = RelicBellDomains.MinInitialWarningDelay, value => Assert.Equal(0f, value.InitialWarningDelay)),
                (rule => rule.initialWarningDelay = RelicBellDomains.MaxInitialWarningDelay, value => Assert.Equal(60f, value.InitialWarningDelay)),
                (rule => rule.intensityLevels = RelicBellDomains.MinIntensityLevels, value => Assert.Equal(1, value.IntensityLevels)),
                (rule => rule.intensityLevels = RelicBellDomains.MaxIntensityLevels, value => Assert.Equal(5, value.IntensityLevels)),
                (rule => { rule.intensityLevels = 1; rule.distanceToLevel = [Band(1f, 1)]; }, value =>
                {
                    Assert.Equal(1, value.IntensityLevels);
                    Assert.Single(value.DistanceToLevel);
                    Assert.Equal(1f, value.DistanceToLevel[0].UpperNormalizedDistance);
                    Assert.Equal(1, value.DistanceToLevel[0].Level);
                }),
                (rule => rule.distanceToLevel = [Band(0.1f, 5), Band(0.2f, 4), Band(0.3f, 3), Band(0.4f, 2), Band(1f, 1)], value => Assert.Equal(5, value.DistanceToLevel.Length)),
            ];

            var diagnostics = new List<string>();
            foreach (var entry in accepted)
            {
                var rule = new RelicBellRule { bell = RelicBellIds.IncorruptHandBell };
                entry.Configure(rule);
                RelicBellResolution resolution = RelicBellResolver.Resolve([BellPatch("bounds", rule)], _ => true, diagnostics.Add);
                RelicBellClaim claim = Assert.Single(resolution.Claims);
                entry.Verify(claim.Validated);
                Assert.Equal(rule.detectionInterval ?? 3f, claim.Validated.DetectionInterval);
                Assert.Equal(rule.initialWarningDelay ?? 3f, claim.Validated.InitialWarningDelay);
                Assert.Equal(rule.intensityLevels ?? 5, claim.Validated.IntensityLevels);
                if (rule.distanceToLevel == null)
                    Assert.Empty(claim.Validated.DistanceToLevel);
            }

            Assert.Empty(diagnostics);

            RelicBellResolution defaultResolution = RelicBellResolver.Resolve(
                [BellPatch("defaults", new RelicBellRule { bell = RelicBellIds.IncorruptHandBell, initialWarningDelay = 1f })],
                _ => true,
                diagnostics.Add);
            RelicBellClaim defaultClaim = Assert.Single(defaultResolution.Claims);
            Assert.Equal(3f, defaultClaim.Validated.DetectionInterval);
            Assert.Equal(1f, defaultClaim.Validated.InitialWarningDelay);
            Assert.Equal(5, defaultClaim.Validated.IntensityLevels);
            Assert.Empty(defaultClaim.Validated.DistanceToLevel);
        }

        [Fact]
        public void InvalidAuthoredRuleDoesNotChangeAnActiveQuery()
        {
            var host = new FakeBellHost();
            var diagnostics = new List<string>();
            var target = new object();
            host.Add(target, RelicBellIds.IncorruptHandBell);
            var session = new PatchSession { IsGameSceneLoaded = () => true, RelicMechanicsHost = host, RelicBellMechanicsHost = host, ReportConflict = diagnostics.Add };
            var patch = BellPatch("bad-interval", new RelicBellRule
            {
                bell = RelicBellIds.IncorruptHandBell,
                detectionInterval = 0.01f,
                intensityLevels = 3,
            });
            session.Register(patch);

            session.Activate(patch);

            Assert.True(session.IsActive(patch));
            Assert.False(session.IsApplied(patch));
            Assert.False(session.TryGetRelicBellPlan(target, out _));
            Assert.False(session.CompleteRelicBellIntensity(target, 2, 0.4f, out int level));
            Assert.Equal(2, level);
            Assert.Single(diagnostics);
            Assert.Contains("invalid detectionInterval", diagnostics[0]);
        }

        [Fact]
        public void BellOnlyPatchKeepsGateRulesOptionalWithoutNoiseOrGateClaims()
        {
            var host = new FakeBellHost();
            var diagnostics = new List<string>();
            var target = new object();
            host.Add(target, RelicBellIds.IncorruptHandBell);
            var session = new PatchSession { IsGameSceneLoaded = () => true, RelicMechanicsHost = host, RelicBellMechanicsHost = host, ReportConflict = diagnostics.Add };
            var patch = BellPatch("bell-only", new RelicBellRule { bell = RelicBellIds.IncorruptHandBell, detectionInterval = 1f });

            session.Register(patch);
            session.Activate(patch);

            Assert.Empty(patch.gateRules);
            Assert.True(session.IsApplied(patch));
            Assert.True(session.TryGetRelicBellPlan(target, out RelicBellPlan plan));
            Assert.Equal(1f, plan.DetectionInterval);
            Assert.Empty(diagnostics);
        }

        [Fact]
        public void AuthoredLevelCountFeedsTheRealCandidateAndOnlyInvalidEffectiveLevelsFallBack()
        {
            var host = new FakeBellHost();
            var diagnostics = new List<string>();
            var target = new object();
            host.Add(target, RelicBellIds.IncorruptHandBell);
            var session = new PatchSession { IsGameSceneLoaded = () => true, RelicMechanicsHost = host, RelicBellMechanicsHost = host, ReportConflict = diagnostics.Add };
            var patch = BellPatch("three-levels", new RelicBellRule
            {
                bell = RelicBellIds.IncorruptHandBell,
                detectionInterval = 0.75f,
                initialWarningDelay = 1.25f,
                intensityLevels = 3,
            });
            session.Register(patch);
            session.Activate(patch);

            Assert.True(session.TryGetRelicBellPlan(target, out RelicBellPlan plan));
            Assert.Equal(0.75f, plan.DetectionInterval);
            Assert.Equal(1.25f, plan.InitialWarningDelay);
            Assert.Equal(3, plan.IntensityLevels);
            Assert.Empty(plan.DistanceToLevel);
            Assert.Empty(diagnostics);

            (float Progress, int Candidate, int Expected)[] supported =
            [
                (0f, GameArithmeticCandidate(3, 0f), 3),
                (0.1f, GameArithmeticCandidate(3, 0.1f), 3),
                (0.5f, GameArithmeticCandidate(3, 0.5f), 2),
                (0.9f, GameArithmeticCandidate(3, 0.9f), 1),
            ];
            foreach (var query in supported)
            {
                Assert.True(session.CompleteRelicBellIntensity(target, query.Candidate, query.Progress, out int effective));
                Assert.Equal(query.Expected, effective);
            }
            Assert.Empty(diagnostics);

            // The completion seam consumes the already-computed candidate; it does not maintain an
            // independent authored-level formula. This in-domain injected result is preserved.
            Assert.True(session.CompleteRelicBellIntensity(target, 2, 0.4f, out int injected));
            Assert.Equal(2, injected);

            Assert.True(session.CompleteRelicBellIntensity(target, 6, -0.2f, out int tooHigh));
            Assert.Equal(6, tooHigh);
            Assert.Single(diagnostics);
            Assert.Contains("computed effective intensity 6", diagnostics[0]);
            Assert.Contains("domain 1..3", diagnostics[0]);
            Assert.True(session.CompleteRelicBellIntensity(target, 6, -0.2f, out int repeated));
            Assert.Equal(6, repeated);
            Assert.Single(diagnostics);

            // Four is inside the global capacity of five, but outside this rule's three effective
            // levels. The next real arithmetic result for slightly negative progress is four, and
            // its fallback must use the vanilla five-level formula (six), not the authored one.
            int outOfPlanDomain = GameArithmeticCandidate(3, -0.1f);
            Assert.Equal(4, outOfPlanDomain);
            Assert.True(session.CompleteRelicBellIntensity(target, outOfPlanDomain, -0.1f, out int fallback));
            Assert.Equal(6, fallback);
            Assert.Contains("domain 1..3", diagnostics[1]);
            Assert.Contains("vanilla result 6 for this query", diagnostics[1]);

            Assert.True(session.CompleteRelicBellIntensity(target, GameArithmeticCandidate(3, 1f), 1f, out int zero));
            Assert.Equal(0, zero);
            Assert.Equal(3, diagnostics.Count);
            Assert.Contains("vanilla result 0 for this query", diagnostics[2]);

            // The invalid query did not clear or replace the live binding.
            Assert.True(session.CompleteRelicBellIntensity(target, 2, 0.5f, out int stillActive));
            Assert.Equal(2, stillActive);
            Assert.Equal(3, diagnostics.Count);
        }

        [Fact]
        public void DistanceMappingUsesHalfOpenBandsAndFallsBackForThatQueryOnly()
        {
            var host = new FakeBellHost();
            var diagnostics = new List<string>();
            var target = new object();
            host.Add(target, RelicBellIds.IncorruptHandBell);
            var session = new PatchSession { IsGameSceneLoaded = () => true, RelicMechanicsHost = host, RelicBellMechanicsHost = host, ReportConflict = diagnostics.Add };
            var patch = BellPatch("mapping", new RelicBellRule
            {
                bell = RelicBellIds.IncorruptHandBell,
                intensityLevels = 4,
                distanceToLevel = [Band(0.25f, 4), Band(0.5f, 2), Band(0.75f, 3), Band(1f, 1)],
            });
            session.Register(patch);
            session.Activate(patch);
            Assert.Empty(diagnostics);

            (float Progress, int Expected)[] supported =
            [
                (0f, 4), (0.2499f, 4), (0.25f, 2), (0.4999f, 2), (0.5f, 3), (0.7499f, 3), (0.75f, 1), (0.9999f, 1),
            ];
            foreach (var query in supported)
            {
                Assert.True(session.CompleteRelicBellIntensity(target, GameArithmeticCandidate(4, query.Progress), query.Progress, out int effective));
                Assert.Equal(query.Expected, effective);
            }
            Assert.Empty(diagnostics);

            Assert.True(session.CompleteRelicBellIntensity(target, GameArithmeticCandidate(4, 1f), 1f, out int noBand));
            Assert.Equal(0, noBand);
            Assert.Single(diagnostics);
            Assert.Contains("has no authored band", diagnostics[0]);
            Assert.Contains("using vanilla result 0 for this query", diagnostics[0]);

            Assert.True(session.CompleteRelicBellIntensity(target, GameArithmeticCandidate(4, -0.1f), -0.1f, out int beforeFirst));
            Assert.Equal(6, beforeFirst);
            Assert.Equal(2, diagnostics.Count);
            Assert.Contains("using vanilla result 6 for this query", diagnostics[1]);

            // Repeated identical bad queries are diagnosed once, and valid queries still use the map.
            Assert.True(session.CompleteRelicBellIntensity(target, GameArithmeticCandidate(4, -0.1f), -0.1f, out int repeated));
            Assert.Equal(6, repeated);
            Assert.Equal(2, diagnostics.Count);
            Assert.True(session.CompleteRelicBellIntensity(target, GameArithmeticCandidate(4, 0.25f), 0.25f, out int afterFallback));
            Assert.Equal(2, afterFallback);
            Assert.Equal(2, diagnostics.Count);
        }

        [Fact]
        public void ActivationDeactivationEditingAndRepeatedPassesReconcileImmediately()
        {
            var host = new FakeBellHost();
            var diagnostics = new List<string>();
            var target = new object();
            host.Add(target, RelicBellIds.IncorruptHandBell);
            var session = new PatchSession { IsGameSceneLoaded = () => true, RelicMechanicsHost = host, RelicBellMechanicsHost = host, ReportConflict = diagnostics.Add };
            var rule = new RelicBellRule
            {
                bell = RelicBellIds.IncorruptHandBell,
                detectionInterval = 0.5f,
                initialWarningDelay = 1f,
                intensityLevels = 3,
                distanceToLevel = [Band(0.25f, 3), Band(0.75f, 2), Band(1f, 1)],
            };
            var patch = BellPatch("live", rule);
            session.Register(patch);

            Assert.True(session.Activate(patch));
            Assert.True(session.IsApplied(patch));
            Assert.True(session.TryGetRelicBellPlan(target, out RelicBellPlan firstPlan));
            Assert.Equal(0.5f, firstPlan.DetectionInterval);
            Assert.Equal(1f, firstPlan.InitialWarningDelay);
            Assert.Equal(3, firstPlan.IntensityLevels);
            Assert.Equal(3, firstPlan.DistanceToLevel.Length);
            Assert.Empty(diagnostics);

            session.RunRelicMechanicsPass();
            session.RunRelicMechanicsPass();
            Assert.True(session.IsApplied(patch));
            Assert.True(session.CompleteRelicBellIntensity(target, 1, 0.1f, out int mapped));
            Assert.Equal(3, mapped);
            Assert.True(session.CompleteRelicBellIntensity(target, 1, 0.5f, out mapped));
            Assert.Equal(2, mapped);
            Assert.True(session.CompleteRelicBellIntensity(target, 1, 0.9f, out mapped));
            Assert.Equal(1, mapped);
            Assert.Empty(diagnostics);

            rule.detectionInterval = 0.125f;
            rule.initialWarningDelay = 0f;
            rule.intensityLevels = 4;
            rule.distanceToLevel[0].level = 2;
            Assert.Equal(0.5f, firstPlan.DetectionInterval);
            Assert.Equal(3, firstPlan.DistanceToLevel[0].Level);
            Assert.True(session.CompleteRelicBellIntensity(target, 1, 0.1f, out mapped));
            Assert.Equal(3, mapped);

            session.RunRelicMechanicsPass();
            Assert.True(session.TryGetRelicBellPlan(target, out RelicBellPlan secondPlan));
            Assert.NotSame(firstPlan, secondPlan);
            Assert.Equal(0.125f, secondPlan.DetectionInterval);
            Assert.Equal(0f, secondPlan.InitialWarningDelay);
            Assert.Equal(4, secondPlan.IntensityLevels);
            Assert.Equal(2, secondPlan.DistanceToLevel[0].Level);
            Assert.True(session.CompleteRelicBellIntensity(target, 1, 0.1f, out mapped));
            Assert.Equal(2, mapped);
            Assert.Empty(diagnostics);

            Assert.True(session.Deactivate(patch));
            Assert.False(session.IsActive(patch));
            Assert.False(session.IsApplied(patch));
            Assert.False(session.TryGetRelicBellPlan(target, out _));
            Assert.False(session.CompleteRelicBellIntensity(target, GameArithmeticCandidate(4, 0.5f), 0.5f, out int vanilla));
            Assert.Equal(2, vanilla);
            Assert.Empty(diagnostics);

            rule.detectionInterval = 2f;
            Assert.True(session.Activate(patch));
            Assert.True(session.IsApplied(patch));
            Assert.True(session.TryGetRelicBellPlan(target, out RelicBellPlan thirdPlan));
            Assert.Equal(2f, thirdPlan.DetectionInterval);
            Assert.False(ReferenceEquals(thirdPlan, secondPlan));
        }

        [Fact]
        public void ConflictingActiveRulesUseRegistrationOrderAndReleaseOnDeactivation()
        {
            var host = new FakeBellHost();
            var diagnostics = new List<string>();
            var target = new object();
            host.Add(target, RelicBellIds.IncorruptHandBell);
            var session = new PatchSession { IsGameSceneLoaded = () => true, RelicMechanicsHost = host, RelicBellMechanicsHost = host, ReportConflict = diagnostics.Add };
            var first = BellPatch("first", new RelicBellRule { bell = RelicBellIds.IncorruptHandBell, detectionInterval = 1f });
            var second = BellPatch("second", new RelicBellRule { bell = RelicBellIds.IncorruptHandBell, detectionInterval = 2f });
            session.Register(first);
            session.Register(second);

            Assert.True(session.Activate(second));
            Assert.True(session.TryGetRelicBellPlan(target, out RelicBellPlan plan));
            Assert.Equal(2f, plan.DetectionInterval);
            Assert.True(session.IsApplied(second));
            Assert.False(session.IsApplied(first));
            Assert.Empty(diagnostics);

            Assert.True(session.Activate(first));
            Assert.True(session.TryGetRelicBellPlan(target, out plan));
            Assert.Equal(1f, plan.DetectionInterval);
            Assert.Equal("first", plan.Patch.name);
            Assert.True(session.IsApplied(first));
            Assert.False(session.IsApplied(second));
            Assert.Contains(diagnostics, message => message.Contains("Skipping Relic bell `RE02` in stats patch `second`")
                && message.Contains("already controlled by `first`"));

            diagnostics.Clear();
            session.RunRelicMechanicsPass();
            Assert.Equal(1f, plan.DetectionInterval);
            Assert.Single(diagnostics);
            Assert.Contains("Skipping Relic bell `RE02` in stats patch `second`", diagnostics[0]);

            diagnostics.Clear();
            Assert.True(session.Deactivate(first));
            Assert.True(session.TryGetRelicBellPlan(target, out plan));
            Assert.Equal(2f, plan.DetectionInterval);
            Assert.Equal("second", plan.Patch.name);
            Assert.False(session.IsApplied(first));
            Assert.True(session.IsApplied(second));
            Assert.Empty(diagnostics);

            Assert.True(session.Deactivate(second));
            Assert.False(session.TryGetRelicBellPlan(target, out _));
            Assert.False(session.IsApplied(second));
        }

        [Fact]
        public void DuplicateBellRuleInsideOnePatchKeepsTheFirstValidOwner()
        {
            var host = new FakeBellHost();
            var diagnostics = new List<string>();
            var target = new object();
            host.Add(target, RelicBellIds.IncorruptHandBell);
            var session = new PatchSession { IsGameSceneLoaded = () => true, RelicMechanicsHost = host, RelicBellMechanicsHost = host, ReportConflict = diagnostics.Add };
            var patch = BellPatch(
                "duplicate",
                new RelicBellRule { bell = RelicBellIds.IncorruptHandBell, detectionInterval = 0.5f },
                new RelicBellRule { bell = RelicBellIds.IncorruptHandBell, detectionInterval = 0.7f });
            session.Register(patch);

            session.Activate(patch);

            Assert.True(session.TryGetRelicBellPlan(target, out RelicBellPlan plan));
            Assert.Equal(0.5f, plan.DetectionInterval);
            Assert.Single(diagnostics);
            Assert.Contains("Skipping duplicate Relic bell `RE02`", diagnostics[0]);
        }

        [Fact]
        public void UnknownTargetsAndMissingLiveHandlesNeverBindOrAffectUnrelatedHandles()
        {
            var host = new FakeBellHost();
            var diagnostics = new List<string>();
            var target = new object();
            host.Add(target, "RE99");
            var session = new PatchSession { IsGameSceneLoaded = () => true, RelicMechanicsHost = host, RelicBellMechanicsHost = host, ReportConflict = diagnostics.Add };
            var unknownPatch = BellPatch("unknown", new RelicBellRule { bell = "RE99", detectionInterval = 1f });
            session.Register(unknownPatch);

            session.Activate(unknownPatch);
            Assert.False(session.IsApplied(unknownPatch));
            Assert.False(session.TryGetRelicBellPlan(target, out _));
            Assert.Single(diagnostics);
            Assert.Contains("unknown Relic bell `RE99`", diagnostics[0]);

            diagnostics.Clear();
            var bellTarget = new object();
            var wrongTarget = new object();
            host.Add(wrongTarget, "RE99");
            var patch = BellPatch("known", new RelicBellRule { bell = RelicBellIds.IncorruptHandBell, detectionInterval = 1.5f });
            var knownSession = new PatchSession { IsGameSceneLoaded = () => true, RelicMechanicsHost = host, RelicBellMechanicsHost = host, ReportConflict = diagnostics.Add };
            knownSession.Register(patch);
            knownSession.Activate(patch);

            Assert.False(knownSession.IsApplied(patch));
            Assert.False(knownSession.TryGetRelicBellPlan(bellTarget, out _));
            Assert.False(knownSession.TryGetRelicBellPlan(wrongTarget, out _));
            Assert.False(knownSession.CompleteRelicBellIntensity(wrongTarget, 7, 0.2f, out int wrongLevel));
            Assert.Equal(7, wrongLevel);
            Assert.Single(diagnostics);
            Assert.Contains("No live target found for Relic bell `RE02`", diagnostics[0]);

            diagnostics.Clear();
            host.Add(bellTarget, RelicBellIds.IncorruptHandBell);
            knownSession.RunRelicMechanicsPass();
            Assert.True(knownSession.IsApplied(patch));
            Assert.True(knownSession.TryGetRelicBellPlan(bellTarget, out RelicBellPlan plan));
            Assert.Equal(1.5f, plan.DetectionInterval);
            Assert.False(knownSession.TryGetRelicBellPlan(wrongTarget, out _));
            Assert.Empty(diagnostics);
        }

        [Fact]
        public void LifecycleAndQueriesNeverWriteGlowHaloAudioDebugOrFmodState()
        {
            var host = new FakeBellHost();
            var diagnostics = new List<string>();
            var target = new BellSentinel();
            host.Add(target, RelicBellIds.IncorruptHandBell);
            var session = new PatchSession { IsGameSceneLoaded = () => true, RelicMechanicsHost = host, RelicBellMechanicsHost = host, ReportConflict = diagnostics.Add };
            var patch = BellPatch("no-writes", new RelicBellRule
            {
                bell = RelicBellIds.IncorruptHandBell,
                detectionInterval = 0.5f,
                initialWarningDelay = 0.75f,
                intensityLevels = 3,
            });
            session.Register(patch);

            session.Activate(patch);
            for (int pass = 0; pass < 3; pass++)
                session.RunRelicMechanicsPass();
            Assert.True(session.CompleteRelicBellIntensity(target, 6, -0.2f, out _));
            Assert.True(session.CompleteRelicBellIntensity(target, 2, 0.5f, out _));
            session.Deactivate(patch);

            Assert.Equal(0.35f, target.HaloTransparency);
            Assert.Equal(1.5f, target.HaloDuration);
            Assert.Equal("RE02_Glow", target.GlowName);
            Assert.Equal("event:/RE02", target.AudioId);
            Assert.Equal("Distance", target.FmodParameter);
            Assert.Equal(17, target.DebugCache);
            Assert.Equal("RE02", target.HaloColor);
        }

        [Fact]
        public void TimingTranspilersReplaceOnlyTheExpectedConstantsWithPerHandleRuntimeQueries()
        {
            List<CodeInstruction> detection = IncorruptHandBell_OnUpdate_RelicBellDetectionPatch.Transpiler(
                [new CodeInstruction(OpCodes.Ldc_R4, 3f), new CodeInstruction(OpCodes.Ret)]).ToList();
            List<CodeInstruction> seed = IncorruptHandBell_OnApplyEffect_RelicBellDetectionPatch.Transpiler(
                [new CodeInstruction(OpCodes.Ldc_R4, 3f), new CodeInstruction(OpCodes.Ret)]).ToList();
            List<CodeInstruction> warning = IncorruptHandBell_UpdateItemLogic_RelicBellWarningDelayPatch.Transpiler(
                [new CodeInstruction(OpCodes.Ldc_R4, 3f), new CodeInstruction(OpCodes.Ret)]).ToList();
            MethodInfo detectionMethod = RelicBellIl.OwnRuntimeMethod(nameof(RelicBellRuntime.GetDetectionInterval));
            MethodInfo warningMethod = RelicBellIl.OwnRuntimeMethod(nameof(RelicBellRuntime.GetInitialWarningDelay));

            AssertReplacedConstant(detection, detectionMethod);
            AssertReplacedConstant(seed, detectionMethod);
            AssertReplacedConstant(warning, warningMethod);
            Assert.NotSame(detectionMethod, warningMethod);
        }

        [Fact]
        public void TimingTranspilersRejectAChangedGameShapeInsteadOfEmittingBrokenIl()
        {
            InvalidOperationException onUpdate = Assert.Throws<InvalidOperationException>(() =>
                IncorruptHandBell_OnUpdate_RelicBellDetectionPatch.Transpiler(
                    [new CodeInstruction(OpCodes.Ldc_R4, 2f), new CodeInstruction(OpCodes.Ret)]).ToList());
            InvalidOperationException onApply = Assert.Throws<InvalidOperationException>(() =>
                IncorruptHandBell_OnApplyEffect_RelicBellDetectionPatch.Transpiler(
                    [new CodeInstruction(OpCodes.Ldc_R4, 3f), new CodeInstruction(OpCodes.Ldc_R4, 3f)]).ToList());
            InvalidOperationException onWarning = Assert.Throws<InvalidOperationException>(() =>
                IncorruptHandBell_UpdateItemLogic_RelicBellWarningDelayPatch.Transpiler(
                    [new CodeInstruction(OpCodes.Ldc_R4, 3f), new CodeInstruction(OpCodes.Ldc_R4, 3f)]).ToList());

            Assert.Contains("OnUpdate", onUpdate.Message);
            Assert.Contains("expected 1", onUpdate.Message);
            Assert.Contains("OnApplyEffect", onApply.Message);
            Assert.Contains("expected 1", onApply.Message);
            Assert.Contains("UpdateItemLogic", onWarning.Message);
            Assert.Contains("expected 1", onWarning.Message);
        }

        [Fact]
        public void IntensityTranspilerChangesBothLevelOperandsAndCompletesTheRealCeilResult()
        {
            MethodInfo getter = typeof(IntensityProbe).GetProperty(nameof(IntensityProbe.NormalizedProgress))!.GetGetMethod()!;
            MethodInfo ceil = typeof(Mathf).GetMethod(nameof(Mathf.CeilToInt), new[] { typeof(float) })!;
            MethodInfo levels = RelicBellIl.OwnRuntimeMethod(nameof(RelicBellRuntime.GetIntensityLevels));
            MethodInfo complete = RelicBellIl.OwnRuntimeMethod(nameof(RelicBellRuntime.CompleteIntensity));
            var source = new List<CodeInstruction>
            {
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldc_R4, 5f),
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Call, getter),
                new CodeInstruction(OpCodes.Ldc_R4, 5f),
                new CodeInstruction(OpCodes.Mul),
                new CodeInstruction(OpCodes.Sub),
                new CodeInstruction(OpCodes.Call, ceil),
                new CodeInstruction(OpCodes.Nop),
                new CodeInstruction(OpCodes.Ret),
            };

            List<CodeInstruction> output = RelicBellIl.TransformIntensity(source, getter, levels, complete, "test");

            Assert.Equal(16, output.Count);
            Assert.Equal(OpCodes.Ldarg_0, output[0].opcode);
            Assert.Equal(OpCodes.Ldarg_0, output[1].opcode);
            Assert.Equal(OpCodes.Call, output[2].opcode);
            Assert.Same(levels, output[2].operand);
            Assert.Equal(OpCodes.Ldarg_0, output[3].opcode);
            Assert.Equal(OpCodes.Call, output[4].opcode);
            Assert.Same(getter, output[4].operand);
            Assert.Equal(OpCodes.Ldarg_0, output[5].opcode);
            Assert.Equal(OpCodes.Call, output[6].opcode);
            Assert.Same(levels, output[6].operand);
            Assert.Equal(OpCodes.Mul, output[7].opcode);
            Assert.Equal(OpCodes.Sub, output[8].opcode);
            Assert.Equal(OpCodes.Call, output[9].opcode);
            Assert.Same(ceil, output[9].operand);
            Assert.Equal(OpCodes.Ldarg_0, output[10].opcode);
            Assert.Equal(OpCodes.Call, output[11].opcode);
            Assert.Same(getter, output[11].operand);
            Assert.Equal(OpCodes.Ldarg_0, output[12].opcode);
            Assert.Equal(OpCodes.Call, output[13].opcode);
            Assert.Same(complete, output[13].operand);
            Assert.Equal(OpCodes.Nop, output[14].opcode);
            Assert.Equal(OpCodes.Ret, output[15].opcode);
            Assert.Equal(2, output.Count(instruction => instruction.opcode == OpCodes.Call && ReferenceEquals(instruction.operand, levels)));
            Assert.Equal(1, output.Count(instruction => ReferenceEquals(instruction.operand, complete)));
            Assert.Equal(1, output.Count(instruction => ReferenceEquals(instruction.operand, ceil)));
            Assert.DoesNotContain(output, instruction => instruction.opcode == OpCodes.Ldc_R4 && Equals(instruction.operand, 5f));
        }

        [Fact]
        public void IntensityTranspilerRejectsWrongConstantCountsAndWrongCeilShape()
        {
            MethodInfo getter = typeof(IntensityProbe).GetProperty(nameof(IntensityProbe.NormalizedProgress))!.GetGetMethod()!;
            MethodInfo ceil = typeof(Mathf).GetMethod(nameof(Mathf.CeilToInt), new[] { typeof(float) })!;
            MethodInfo levels = RelicBellIl.OwnRuntimeMethod(nameof(RelicBellRuntime.GetIntensityLevels));
            MethodInfo complete = RelicBellIl.OwnRuntimeMethod(nameof(RelicBellRuntime.CompleteIntensity));

            InvalidOperationException constants = Assert.Throws<InvalidOperationException>(() =>
                RelicBellIl.TransformIntensity(
                    [new CodeInstruction(OpCodes.Ldc_R4, 5f), new CodeInstruction(OpCodes.Call, ceil)],
                    getter, levels, complete, "test"));
            InvalidOperationException missingCeil = Assert.Throws<InvalidOperationException>(() =>
                RelicBellIl.TransformIntensity(
                    [new CodeInstruction(OpCodes.Ldc_R4, 5f), new CodeInstruction(OpCodes.Ldc_R4, 5f), new CodeInstruction(OpCodes.Mul)],
                    getter, levels, complete, "test"));
            InvalidOperationException duplicateCeil = Assert.Throws<InvalidOperationException>(() =>
                RelicBellIl.TransformIntensity(
                    [new CodeInstruction(OpCodes.Ldc_R4, 5f), new CodeInstruction(OpCodes.Call, ceil),
                     new CodeInstruction(OpCodes.Ldc_R4, 5f), new CodeInstruction(OpCodes.Call, ceil)],
                    getter, levels, complete, "test"));

            Assert.Contains("expected 2", constants.Message);
            Assert.Contains("expected 1 Mathf.CeilToInt call but found 0", missingCeil.Message);
            Assert.Contains("expected 1 Mathf.CeilToInt call but found 2", duplicateCeil.Message);
        }

        [Fact]
        public void ProductionBellAdaptersAreAttachedAndUnboundRuntimeQueriesReturnVanillaValues()
        {
            AssertProductionTranspiler(typeof(IncorruptHandBell_OnUpdate_RelicBellDetectionPatch));
            AssertProductionTranspiler(typeof(IncorruptHandBell_OnApplyEffect_RelicBellDetectionPatch));
            AssertProductionTranspiler(typeof(IncorruptHandBell_UpdateItemLogic_RelicBellWarningDelayPatch));
            AssertProductionTranspiler(typeof(IncorruptHandBell_UpdateIntensity_RelicBellPatch));

            Assert.Equal(3f, RelicBellRuntime.GetDetectionInterval(null));
            Assert.Equal(3f, RelicBellRuntime.GetInitialWarningDelay(null));
            Assert.Equal(5f, RelicBellRuntime.GetIntensityLevels(null));
            Assert.Equal(4, RelicBellRuntime.CompleteIntensity(4, 0.3f, null));
            Assert.Equal(0, RelicBellRuntime.CompleteIntensity(0, 1f, null));
        }

        private static RelicMechanicsPatch BellPatch(string name, params RelicBellRule[] rules)
        {
            return new RelicMechanicsPatch
            {
                name = name,
                activeType = BaseStatsPatch.ActiveType.Manually,
                activeFlag = "",
                bellRules = rules.ToList(),
            };
        }

        private static RelicBellIntensityBand Band(float upperNormalizedDistance, int level)
        {
            return new RelicBellIntensityBand { upperNormalizedDistance = upperNormalizedDistance, level = level };
        }

        private static int GameArithmeticCandidate(int effectiveLevels, float normalizedProgress)
        {
            return (int)Math.Ceiling(effectiveLevels - normalizedProgress * effectiveLevels);
        }

        private static void AssertReplacedConstant(List<CodeInstruction> output, MethodInfo replacement)
        {
            Assert.Equal(3, output.Count);
            Assert.Equal(OpCodes.Ldarg_0, output[0].opcode);
            Assert.Equal(OpCodes.Call, output[1].opcode);
            Assert.Same(replacement, output[1].operand);
            Assert.Equal(OpCodes.Ret, output[2].opcode);
        }

        private static void AssertProductionTranspiler(Type patchType)
        {
            MethodInfo transpiler = patchType.GetMethod("Transpiler", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!;
            Assert.NotNull(transpiler);
            Assert.NotEmpty(transpiler.GetCustomAttributes(typeof(HarmonyTranspiler), false));
            Assert.NotEmpty(patchType.GetCustomAttributes(typeof(HarmonyPatch), false));
        }

        private sealed class FakeBellHost : IRelicMechanicsHost, IRelicBellMechanicsHost
        {
            private readonly List<RelicBellLiveTarget> _targets = [];

            internal void Add(object target, string bell)
            {
                _targets.Add(new RelicBellLiveTarget(target, bell));
            }

            public IEnumerable<RelicBellLiveTarget> FindLiveBellTargets()
            {
                return _targets;
            }

            public IEnumerable<RelicGateLiveTarget> FindLiveGateTargets()
            {
                return [];
            }
        }

        private sealed class BellSentinel
        {
            public float HaloTransparency = 0.35f;
            public float HaloDuration = 1.5f;
            public string GlowName = "RE02_Glow";
            public string HaloColor = "RE02";
            public string AudioId = "event:/RE02";
            public string FmodParameter = "Distance";
            public int DebugCache = 17;
        }

        private sealed class IntensityProbe
        {
            public float NormalizedProgress { get; set; }
        }
    }
}
