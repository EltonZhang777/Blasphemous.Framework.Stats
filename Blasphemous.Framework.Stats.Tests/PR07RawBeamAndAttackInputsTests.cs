using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.Patches;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Linq;
using System.Runtime.Serialization;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers #171's PR07 raw beam and native attack inputs using production resolvers, the
    /// scoped runtime port and the plain-data host. These tests do not execute the game coroutine,
    /// native multishot flow, Unity randomness or the live controller; those remain pending
    /// in-game evidence under #175.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class PR07RawBeamAndAttackInputsTests
    {
        private const string Pr07 = "PR07";
        private const string Pr09 = "PR09";
        private const string MultishotState = "multishot slow-time and attack inputs";
        private const float NativeSlow = 0.08f;
        private const float NativeWidth = 2f;
        private const float NativeRange = 15f;

        [Fact]
        public void RawDamageAndModeledShotInputsRoundTripThroughPR07ValuesJson()
        {
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
            var values = new PenitentMultishotEffectValues
            {
                rawDamage = 77,
                beamsCount = 5,
                delayBetweenHitsSeconds = 0.05f,
                slowTimeDuration = 0.4f,
                beamShootSound = "mod-shot",
                hitData = new HitPatchData
                {
                    basePrayerDamage = 90f,
                    prayerBonusEfficiency = 0.35f,
                },
            };

            JObject json = JObject.Parse(JsonConvert.SerializeObject(values, settings));
            Assert.Equal(77, json.Value<int>("rawDamage"));
            Assert.Equal(5, json.Value<int>("beamsCount"));
            Assert.Equal(0.05f, json.Value<float>("delayBetweenHitsSeconds"));
            Assert.Equal(0.4f, json.Value<float>("slowTimeDuration"));
            Assert.Equal("mod-shot", json.Value<string>("beamShootSound"));

            var readBack = JsonConvert.DeserializeObject<PenitentMultishotEffectValues>(
                json.ToString(),
                settings)!;
            Assert.Equal(77, readBack.rawDamage);
            Assert.Equal(5, readBack.beamsCount);
            Assert.Equal(0.05f, readBack.delayBetweenHitsSeconds);
            Assert.Equal(0.4f, readBack.slowTimeDuration);
            Assert.Equal("mod-shot", readBack.beamShootSound);
            Assert.Equal(90f, readBack.hitData.basePrayerDamage);
            Assert.Equal(1f, readBack.hitData.finalMultiplier);
        }

        [Fact]
        public void OmittedRawDamageIsNotSerializedAndExplicitZeroIsPreserved()
        {
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
            JObject omitted = JObject.Parse(JsonConvert.SerializeObject(
                new PenitentMultishotEffectValues(),
                settings));
            Assert.Null(omitted["rawDamage"]);
            Assert.Null(JsonConvert.DeserializeObject<PenitentMultishotEffectValues>(
                omitted.ToString(),
                settings)!.rawDamage);

            JObject zero = JObject.Parse(JsonConvert.SerializeObject(
                new PenitentMultishotEffectValues { rawDamage = 0 },
                settings));
            Assert.NotNull(zero["rawDamage"]);
            Assert.Equal(0, zero.Value<int>("rawDamage"));
        }

        [Fact]
        public void WriterPersistsRawDamageOnAddedAndRecreatedEffectsAndOmittedLeavesNativeUntouched()
        {
            var added = (PenitentMultishotEffect)FormatterServices.GetUninitializedObject(
                typeof(PenitentMultishotEffect));
            new PenitentMultishotEffectValues
            {
                rawDamage = 77,
                beamsCount = 5,
                delayBetweenHitsSeconds = 0.05f,
                slowTimeDuration = 0.4f,
                beamShootSound = "mod-shot",
            }.SetValueTo(added);
            Assert.Equal(77, added.DamageAmount);

            var recreated = (PenitentMultishotEffect)FormatterServices.GetUninitializedObject(
                typeof(PenitentMultishotEffect));
            recreated.DamageAmount = 55;
            new PenitentMultishotEffectValues { rawDamage = 44 }.SetValueTo(recreated);
            Assert.Equal(44, recreated.DamageAmount);

            var zero = (PenitentMultishotEffect)FormatterServices.GetUninitializedObject(
                typeof(PenitentMultishotEffect));
            zero.DamageAmount = 55;
            new PenitentMultishotEffectValues { rawDamage = 0 }.SetValueTo(zero);
            Assert.Equal(0, zero.DamageAmount);

            var omitted = (PenitentMultishotEffect)FormatterServices.GetUninitializedObject(
                typeof(PenitentMultishotEffect));
            omitted.DamageAmount = 55;
            var values = new PenitentMultishotEffectValues
            {
                hitData = new HitPatchData { basePrayerDamage = 99f, prayerBonusEfficiency = 1f },
            };
            values.SetValueTo(omitted);
            Assert.Equal(55, omitted.DamageAmount);
            Assert.Null(values.rawDamage);
        }

        [Fact]
        public void RawOnlyPR07DamageUsesNativeEquivalentPrayerStrengthFormula()
        {
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentMultishotEffectValues { rawDamage = 90 },
            });

            Assert.True(spec.PR07.IsActive());
            Assert.Equal(90f, spec.PR07.basePrayerDamage);
            Assert.Equal(0.35f, spec.PR07.prayerBonusEfficiency);
            Assert.Equal(121.5f, spec.PR07.ResolveFinalDamage(1f, 2f).GetValueOrDefault(float.NaN), 3);
            Assert.Equal(137.25f, spec.PR07.ResolveFinalDamage(1f, 2.5f).GetValueOrDefault(float.NaN), 3);
            Assert.Equal(90f, spec.PR07.ResolveFinalDamage(1f, 1f).GetValueOrDefault(float.NaN), 3);

            PrayerHitSpec zero = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentMultishotEffectValues { rawDamage = 0 },
            });
            Assert.Equal(0f, zero.PR07.basePrayerDamage);
            Assert.Equal(0.35f, zero.PR07.prayerBonusEfficiency);
            Assert.Equal(0f, zero.PR07.ResolveFinalDamage(1f, 2.5f).GetValueOrDefault(float.NaN), 3);
        }

        [Fact]
        public void ExplicitPR07HitDataDamageMultiplierAndZeroWinOverRawDamage()
        {
            PrayerHitSpec damage = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentMultishotEffectValues
                {
                    rawDamage = 100,
                    hitData = new HitPatchData { basePrayerDamage = 70f, prayerBonusEfficiency = 1f },
                },
            });
            Assert.Equal(70f, damage.PR07.basePrayerDamage);
            Assert.Equal(1f, damage.PR07.prayerBonusEfficiency);
            Assert.Equal(210f, damage.PR07.ResolveFinalDamage(1f, 3f));

            PrayerHitSpec multiplier = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentMultishotEffectValues
                {
                    rawDamage = 100,
                    hitData = new HitPatchData { basePrayerDamage = 70f, prayerBonusEfficiency = 0.5f },
                },
            });
            Assert.Equal(70f, multiplier.PR07.basePrayerDamage);
            Assert.Equal(0.5f, multiplier.PR07.prayerBonusEfficiency);
            Assert.Equal(140f, multiplier.PR07.ResolveFinalDamage(1f, 3f));

            PrayerHitSpec zero = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentMultishotEffectValues
                {
                    rawDamage = 100,
                    hitData = new HitPatchData { basePrayerDamage = 0f, prayerBonusEfficiency = 1f },
                },
            });
            Assert.Equal(0f, zero.PR07.basePrayerDamage);
            Assert.Equal(0f, zero.PR07.ResolveFinalDamage(1f, 2.5f));

            PrayerHitSpec finalMultiplier = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentMultishotEffectValues
                {
                    rawDamage = 100,
                    hitData = new HitPatchData
                    {
                        basePrayerDamage = 70f,
                        prayerBonusEfficiency = 0.35f,
                        finalMultiplier = 0.5f,
                    },
                },
            });
            Assert.Equal(70f, finalMultiplier.PR07.basePrayerDamage);
            Assert.Equal(59.5f, finalMultiplier.PR07.ResolveFinalDamage(1f, 3f).GetValueOrDefault(float.NaN), 3);

            PrayerHitSpec attackMultiplier = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentMultishotEffectValues
                {
                    rawDamage = 100,
                    hitData = new HitPatchData
                    {
                        basePrayerDamage = 70f,
                        prayerBonusEfficiency = 0.35f,
                        attackDamageMultiplier = 2f,
                    },
                },
            });
            Assert.Equal(121f, attackMultiplier.PR07.ResolveFinalDamage(1f, 3f).GetValueOrDefault(float.NaN), 3);

            // Multiplier-only hit data still masks raw under the existing hit-data arithmetic.
            // With no hit-data prayer damage, FinalDamage stays null and the legacy fresh hit
            // remains; the raw 100 never leaks into the result.
            PrayerHitSpec multiplierWithoutDamage = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentMultishotEffectValues
                {
                    rawDamage = 100,
                    hitData = new HitPatchData { baseDamage = 10f, finalMultiplier = 0.5f },
                },
            });
            Assert.Null(multiplierWithoutDamage.PR07.basePrayerDamage);
            Assert.Null(multiplierWithoutDamage.PR07.ResolveFinalDamage(1f, 3f));

            PrayerHitSpec multiplierOnly = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentMultishotEffectValues
                {
                    rawDamage = 100,
                    hitData = new HitPatchData { prayerBonusEfficiency = 0.5f },
                },
            });
            Assert.Null(multiplierOnly.PR07.basePrayerDamage);
            Assert.Equal(0.5f, multiplierOnly.PR07.prayerBonusEfficiency);
            Assert.Null(multiplierOnly.PR07.ResolveFinalDamage(1f, 3f));
        }

        [Fact]
        public void PR07WithoutRawOrHitDataKeepsLegacyUnscaledFreshAttackDamage()
        {
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentMultishotEffectValues
                {
                    beamsCount = 4,
                    delayBetweenHitsSeconds = 0.02f,
                    slowTimeDuration = 0.2f,
                },
            });

            Assert.True(spec.PR07.IsActive());
            Assert.Null(spec.PR07.basePrayerDamage);
            Assert.Null(spec.PR07.ResolveFinalDamage(1f, 2.5f));
            Assert.Equal(0.35f, spec.PR07.prayerBonusEfficiency);
            const float freshAttackComponentDamage = 55f;
            float? resolved = spec.PR07.ResolveFinalDamage(1f, 2.5f);
            Assert.Equal(55f, resolved.HasValue ? resolved.Value : freshAttackComponentDamage);
        }

        [Fact]
        public void UnknownAndOmittedPR07RuntimeFieldsKeepNullableOmissionSemantics()
        {
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
            var tuning = new PR07PrayerRuntimeTuning
            {
                areaWidth = 0f,
                maxRange = 9f,
                slowTimeDuration = 0.25f,
                canBeParried = false,
                verticalSpread = 0f,
            };
            string json = JsonConvert.SerializeObject(
                new InventoryItemData(Pr07)
                {
                    runtimeTuning = new PrayerRuntimeTuning { pr07 = tuning },
                },
                settings);
            JToken section = JObject.Parse(json)["runtimeTuning"]!["pr07"]!;
            Assert.Equal(0f, section.Value<float>("areaWidth"));
            Assert.Equal(9f, section.Value<float>("maxRange"));
            Assert.Equal(0.25f, section.Value<float>("slowTimeDuration"));
            Assert.False(section.Value<bool>("canBeParried"));
            Assert.Equal(0f, section.Value<float>("verticalSpread"));
            Assert.Null(section["damageAmount"]);
            Assert.Null(section["areaPrefabDamage"]);
            Assert.Null(section["beamsCount"]);

            InventoryItemData readBack = JsonConvert.DeserializeObject<InventoryItemData>(json, settings)!;
            PR07PrayerRuntimeTuning pr07 = readBack.runtimeTuning.pr07;
            Assert.Equal(0f, pr07.areaWidth);
            Assert.Equal(9f, pr07.maxRange);
            Assert.Equal(0.25f, pr07.slowTimeDuration);
            Assert.False(pr07.canBeParried);
            Assert.Equal(0f, pr07.verticalSpread);

            InventoryItemData partial = JsonConvert.DeserializeObject<InventoryItemData>(
                "{\"itemId\":\"PR07\",\"runtimeTuning\":{\"pr07\":{\"areaWidth\":3}}}",
                settings)!;
            Assert.Equal(3f, partial.runtimeTuning.pr07.areaWidth);
            Assert.Null(partial.runtimeTuning.pr07.maxRange);
            Assert.Null(partial.runtimeTuning.pr07.slowTimeDuration);
            Assert.Null(partial.runtimeTuning.pr07.canBeParried);
            Assert.Null(partial.runtimeTuning.pr07.verticalSpread);
        }

        [Fact]
        public void PR07SectionOnAnotherPrayerOrNonPrayerIsRejectedWithoutWriting()
        {
            Fixture wrongPrayer = CreateRuntimeFixture();
            object wrongPrayerTarget = wrongPrayer.Items.AddTarget(Pr09, isPrayer: true);
            PrayerRuntimeApplyResult prayerResult = wrongPrayer.Port.Acquire(
                wrongPrayer.Owner,
                wrongPrayerTarget,
                Pr09,
                TuningWith(width: 3f));

            Assert.True(prayerResult.Rejected);
            Assert.False(wrongPrayer.Port.HasPR07MultishotOverride);
            Assert.Empty(wrongPrayer.Runtime.RouteCalls);
            string prayerDiagnostic = Assert.Single(wrongPrayer.Runtime.Diagnostics);
            Assert.Contains("PR09", prayerDiagnostic);
            Assert.Contains("PR07", prayerDiagnostic);
            Assert.Contains(MultishotState, prayerDiagnostic);
            Assert.Contains("owned only by native Prayer", prayerDiagnostic);
            Assert.Contains("never remapped", prayerDiagnostic);

            Fixture nonPrayer = CreateRuntimeFixture();
            FakeItemTarget nonPrayerTarget = nonPrayer.Items.AddTarget("RB01");
            PrayerRuntimeApplyResult nonPrayerResult = nonPrayer.Port.Acquire(
                nonPrayer.Owner,
                nonPrayerTarget,
                "RB01",
                TuningWith(width: 3f));

            Assert.True(nonPrayerResult.Rejected);
            Assert.False(nonPrayer.Port.HasPR07MultishotOverride);
            Assert.Empty(nonPrayer.Runtime.RouteCalls);
            string nonPrayerDiagnostic = Assert.Single(nonPrayer.Runtime.Diagnostics);
            Assert.Contains("RB01", nonPrayerDiagnostic);
            Assert.Contains("runtime tuning is valid only on a native Prayer", nonPrayerDiagnostic);
        }

        [Fact]
        public void UnknownPR07RuntimeFieldsIncludingShadowedDamageAreRejectedAndNotRemapped()
        {
            const string json =
                "{\"itemId\":\"PR07\",\"runtimeTuning\":{\"pr07\":{\"damageAmount\":40,\"areaPrefabDamage\":40}}}";
            var settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
            InventoryItemData data = JsonConvert.DeserializeObject<InventoryItemData>(json, settings)!;
            Fixture f = CreateRuntimeFixture();

            PrayerRuntimeApplyResult result = f.Port.Acquire(
                f.Owner,
                f.Target,
                data.itemId,
                data.runtimeTuning);

            Assert.True(result.Rejected);
            Assert.False(f.Port.HasPR07MultishotOverride);
            Assert.Empty(f.Runtime.RouteCalls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR07", diagnostic);
            Assert.Contains("unsupported PR07 runtime tuning field(s) `areaPrefabDamage, damageAmount`", diagnostic);
            Assert.Contains("never remapped", diagnostic);
        }

        [Fact]
        public void InvalidPR07NumericInputsAreRejectedWithFieldDiagnosticsAndNoPublication()
        {
            foreach (float invalid in new[] { -0.001f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                foreach (string field in new[] { "areaWidth", "maxRange", "slowTimeDuration", "verticalSpread" })
                {
                    Fixture f = CreateRuntimeFixture();

                    PrayerRuntimeApplyResult result = f.Port.Acquire(
                        f.Owner,
                        f.Target,
                        Pr07,
                        TuningForField(field, invalid));

                    Assert.True(result.Rejected);
                    Assert.False(result.Published);
                    Assert.False(f.Port.HasPR07MultishotOverride);
                    Assert.Empty(f.Runtime.RouteCalls);
                    Assert.Equal(NativeSlow, f.PR07.SlowTimeDuration);
                    string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                    Assert.Contains("PR07", diagnostic);
                    Assert.Contains(MultishotState, diagnostic);
                    Assert.Contains(field, diagnostic);
                    Assert.Contains("must be a finite, non-negative number", diagnostic);
                }
            }
        }

        [Fact]
        public void TuningOnlyCapturePreservesNativeDamageAndProjectsAllInputsOnlyDuringShot()
        {
            Fixture f = CreateRuntimeFixture();
            object originalHit = f.PR07.Hit;

            PrayerRuntimeApplyResult acquired = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr07,
                TuningWith(
                    width: 3f,
                    range: 9f,
                    slow: 0.25f,
                    parry: true,
                    spread: 0.35f));

            Assert.True(acquired.Published);
            Assert.True(f.Port.HasPR07MultishotOverride);
            PR07MultishotOverride published = f.Port.PR07MultishotOverride;
            Assert.Equal(3f, published.AreaWidth);
            Assert.Equal(9f, published.MaxRange);
            Assert.Equal(0.25f, published.SlowTimeDuration);
            Assert.True(published.CanBeParried);
            Assert.Equal(0.35f, published.VerticalSpread);
            Assert.True(published.PreserveNativeHit);
            Assert.Equal(new[] { "read-pr07:0.08:native-shot" }, f.Runtime.RouteCalls);
            Assert.Equal(NativeSlow, f.PR07.SlowTimeDuration);
            Assert.Equal(NativeWidth, f.PR07.AreaWidth);
            Assert.Equal(NativeRange, f.PR07.MaxRange);
            Assert.False(f.PR07.CanBeParried);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);
            Assert.Equal(2f, f.PR09.Seconds);

            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.25f, f.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal(3f, f.PR07.AreaWidth);
            Assert.Equal(9f, f.PR07.MaxRange);
            Assert.True(f.PR07.CanBeParried);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);
            Assert.Equal(2f, f.PR09.Seconds);
            Assert.Equal("write-pr07:0.25:<omit>", f.Runtime.RouteCalls[1]);

            f.Port.EndPR07MultishotShot();
            Assert.Equal(NativeSlow, f.PR07.SlowTimeDuration);
            Assert.Equal(NativeWidth, f.PR07.AreaWidth);
            Assert.Equal(NativeRange, f.PR07.MaxRange);
            Assert.False(f.PR07.CanBeParried);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);
            Assert.Equal("restore-pr07:0.08:native-shot", f.Runtime.RouteCalls[2]);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void RawRouteAndTypedTuningComposeWithRuntimeSlowTimeWinningAndFinalHitRebuilt()
        {
            Fixture f = CreateRuntimeFixture();
            object originalHit = f.PR07.Hit;
            InventoryItemData data = new(Pr07)
            {
                effectAdditions =
                [
                    new PenitentMultishotEffectValues
                    {
                        rawDamage = 40,
                        beamsCount = 4,
                        delayBetweenHitsSeconds = 0.05f,
                        slowTimeDuration = 0.42f,
                        beamShootSound = "values-shot",
                    },
                ],
                runtimeTuning = TuningWith(
                    width: 3f,
                    range: 9f,
                    slow: 0.25f,
                    parry: true,
                    spread: 0.25f),
            };

            InventoryItemStatsPatch patch = Activate(f, data);

            Assert.True(f.Session.PrayerSpec.PR07.IsActive());
            Assert.Equal(40f, f.Session.PrayerSpec.PR07.basePrayerDamage);
            Assert.Equal(0.35f, f.Session.PrayerSpec.PR07.prayerBonusEfficiency);
            Assert.Equal(54f, f.Session.PrayerSpec.PR07.ResolveFinalDamage(1f, 2f).GetValueOrDefault(float.NaN), 3);
            Assert.Equal(4, f.Session.PrayerSpec.PR07BeamsCount);
            Assert.Equal(0.05f, f.Session.PrayerSpec.PR07DelayBetweenHitsSeconds);
            PR07MultishotOverride effective = f.Port.PR07MultishotOverride;
            Assert.NotNull(effective);
            Assert.False(effective.PreserveNativeHit);
            Assert.Equal(0.25f, effective.SlowTimeDuration);
            Assert.Equal("values-shot", effective.ShotSound);
            Assert.Same(f.Session.PrayerSpec.PR07, effective.HitData);
            Assert.Equal(3f, effective.AreaWidth);
            Assert.Equal(9f, effective.MaxRange);
            Assert.True(effective.CanBeParried);
            Assert.Equal(0.25f, effective.VerticalSpread);
            Assert.False(effective.PreserveNativeHit);
            Assert.Equal(new[] { "read-pr07:0.08:native-shot" }, f.Runtime.RouteCalls);

            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.25f, f.PR07.SlowTimeDuration);
            Assert.Equal("values-shot", f.PR07.ShotSound);
            Assert.Equal(3f, f.PR07.AreaWidth);
            Assert.Equal(9f, f.PR07.MaxRange);
            Assert.True(f.PR07.CanBeParried);
            Assert.Equal(1f, f.PR07.DamageStrength);
            Assert.Equal("modded-hit", f.PR07.Hit);

            f.Port.EndPR07MultishotShot();
            Assert.Equal(NativeSlow, f.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal(NativeWidth, f.PR07.AreaWidth);
            Assert.Equal(NativeRange, f.PR07.MaxRange);
            Assert.False(f.PR07.CanBeParried);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);

            Assert.True(f.Session.Deactivate(patch));
            Assert.False(f.Port.HasPR07MultishotOverride);
            Assert.False(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(3, f.Runtime.RouteCalls.Count);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void ExplicitZeroAndFalseOverridesWaitForNextUseAndRestoreOriginals()
        {
            Fixture f = CreateRuntimeFixture();
            object originalHit = f.PR07.Hit;
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr07,
                TuningWith(width: 3f, range: 9f, slow: 0.25f, parry: true, spread: 0.35f)).Published);
            Assert.True(f.Port.TryBeginPR07MultishotShot());
            f.Port.EndPR07MultishotShot();
            Assert.Equal(3, f.Runtime.RouteCalls.Count);

            PrayerRuntimeApplyResult repeated = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr07,
                TuningWith(width: 3f, range: 9f, slow: 0.25f, parry: true, spread: 0.35f));
            Assert.True(repeated.AlreadyApplied);
            Assert.Equal(3, f.Runtime.RouteCalls.Count);

            var zeroTuning = new PR07PrayerRuntimeTuning
            {
                areaWidth = 0f,
                maxRange = 0f,
                slowTimeDuration = 0f,
                canBeParried = false,
                verticalSpread = 0f,
            };
            PrayerRuntimeApplyResult updated = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr07,
                new PrayerRuntimeTuning { pr07 = zeroTuning });
            Assert.True(updated.Published);
            Assert.False(updated.AlreadyApplied);
            Assert.Equal(3, f.Runtime.RouteCalls.Count);
            Assert.Equal(NativeSlow, f.PR07.SlowTimeDuration);
            Assert.Equal(NativeWidth, f.PR07.AreaWidth);
            Assert.Equal(NativeRange, f.PR07.MaxRange);
            Assert.False(f.PR07.CanBeParried);

            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0f, f.PR07.SlowTimeDuration);
            Assert.Equal(0f, f.PR07.AreaWidth);
            Assert.Equal(0f, f.PR07.MaxRange);
            Assert.False(f.PR07.CanBeParried);
            Assert.Equal(0f, f.Port.PR07MultishotOverride.VerticalSpread);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);
            f.Port.EndPR07MultishotShot();

            Assert.Equal(NativeSlow, f.PR07.SlowTimeDuration);
            Assert.Equal(NativeWidth, f.PR07.AreaWidth);
            Assert.Equal(NativeRange, f.PR07.MaxRange);
            Assert.False(f.PR07.CanBeParried);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);
            Assert.Equal(2, f.Runtime.RouteCalls.Count(call => call.StartsWith("write-pr07:")));
            Assert.Equal(2, f.Runtime.RouteCalls.Count(call => call.StartsWith("restore-pr07:")));
            Assert.Single(f.Runtime.RouteCalls, call => call.StartsWith("read-pr07:"));
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void DeactivateDuringOpenCombinedShotDefersFullRestoreUntilOutermostEnd()
        {
            Fixture f = CreateRuntimeFixture();
            object originalHit = f.PR07.Hit;
            InventoryItemData data = new(Pr07)
            {
                effectAdditions = [new PenitentMultishotEffectValues { rawDamage = 40 }],
                runtimeTuning = TuningWith(width: 3f, range: 9f, slow: 0.25f, parry: true, spread: 0.25f),
            };
            InventoryItemStatsPatch patch = Activate(f, data);
            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(3f, f.PR07.AreaWidth);

            Assert.True(f.Session.Deactivate(patch));

            Assert.False(f.Port.HasPR07MultishotOverride);
            Assert.False(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.25f, f.PR07.SlowTimeDuration);
            Assert.Equal(3f, f.PR07.AreaWidth);
            Assert.True(f.PR07.CanBeParried);
            Assert.Equal(1f, f.PR07.DamageStrength);
            Assert.Equal("modded-hit", f.PR07.Hit);
            Assert.DoesNotContain(f.Runtime.RouteCalls, call => call.StartsWith("restore-pr07:"));

            f.Port.EndPR07MultishotShot();

            Assert.Equal(NativeSlow, f.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal(NativeWidth, f.PR07.AreaWidth);
            Assert.Equal(NativeRange, f.PR07.MaxRange);
            Assert.False(f.PR07.CanBeParried);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);
            Assert.Single(f.Runtime.RouteCalls, call => call.StartsWith("restore-pr07:"));
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void AnotherOwnerCannotReplacePublishedPR07Tuning()
        {
            Fixture f = CreateRuntimeFixture();
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr07,
                TuningWith(width: 3f, slow: 0.25f)).Published);

            PrayerRuntimeApplyResult conflict = f.Port.Acquire(
                new object(),
                f.Target,
                Pr07,
                TuningWith(width: 8f, slow: 0.7f));

            Assert.True(conflict.Rejected);
            Assert.False(conflict.Published);
            Assert.Equal(3f, f.Port.PR07MultishotOverride.AreaWidth);
            Assert.Equal(0.25f, f.Port.PR07MultishotOverride.SlowTimeDuration);
            Assert.Equal(NativeWidth, f.PR07.AreaWidth);
            Assert.Equal(NativeSlow, f.PR07.SlowTimeDuration);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("already owned by another active patch", diagnostic);
            Assert.Contains(MultishotState, diagnostic);
            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(3f, f.PR07.AreaWidth);
            Assert.Equal(0.25f, f.PR07.SlowTimeDuration);
            f.Port.EndPR07MultishotShot();
            Assert.Equal(NativeWidth, f.PR07.AreaWidth);
            Assert.Equal(NativeSlow, f.PR07.SlowTimeDuration);
        }

        [Fact]
        public void DestroyedControllerBeforeUseAndOnReleaseReportsPendingWithoutWrites()
        {
            Fixture f = CreateRuntimeFixture();
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr07,
                TuningWith(width: 3f, slow: 0.25f)).Published);
            f.Runtime.DestroyPR07Controller();

            Assert.False(f.Port.TryBeginPR07MultishotShot());
            Assert.False(f.Port.HasPR07MultishotOverride);
            Assert.DoesNotContain(f.Runtime.RouteCalls, call => call.StartsWith("write-pr07:"));
            string applyDiagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("could not be applied", applyDiagnostic);
            Assert.Contains("runtime result is pending", applyDiagnostic);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.Contains("PR07: " + MultishotState, f.Port.PendingRestorations);

            Fixture released = CreateRuntimeFixture();
            Assert.True(released.Port.Acquire(
                released.Owner,
                released.Target,
                Pr07,
                TuningWith(width: 3f, slow: 0.25f)).Published);
            released.Runtime.DestroyPR07Controller();

            PrayerRuntimeReleaseResult result = released.Port.Release(released.Owner);

            Assert.True(result.RuntimePending);
            Assert.Equal(1, released.Port.PendingRestorationCount);
            string releaseDiagnostic = Assert.Single(released.Runtime.Diagnostics);
            Assert.Contains("could not be restored", releaseDiagnostic);
            Assert.Contains("runtime result is pending", releaseDiagnostic);
            Assert.Single(released.Runtime.RouteCalls, call => call.StartsWith("read-pr07:"));
        }

        [Fact]
        public void TuningOnlyPatchDeactivateRestoresNothingBecauseBetweenShotsOnlyOriginalsExist()
        {
            Fixture f = CreateRuntimeFixture();
            InventoryItemData data = new(Pr07)
            {
                runtimeTuning = TuningWith(width: 3f, range: 9f, slow: 0.25f, parry: true, spread: 0.25f),
            };
            InventoryItemStatsPatch patch = Activate(f, data);
            Assert.Equal(3f, f.Port.PR07MultishotOverride.AreaWidth);
            Assert.True(f.Port.PR07MultishotOverride.PreserveNativeHit);
            Assert.Equal(NativeWidth, f.PR07.AreaWidth);
            Assert.Equal(NativeSlow, f.PR07.SlowTimeDuration);
            Assert.Equal(1, f.Runtime.RouteCalls.Count);

            Assert.True(f.Session.Deactivate(patch));

            Assert.False(f.Port.HasPR07MultishotOverride);
            Assert.Equal(1, f.Runtime.RouteCalls.Count);
            Assert.Equal(NativeWidth, f.PR07.AreaWidth);
            Assert.Equal(NativeRange, f.PR07.MaxRange);
            Assert.Equal(NativeSlow, f.PR07.SlowTimeDuration);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void TuningAcquiredAfterRouteOnlyPublicationPairsBothOwnersWithoutRecapturing()
        {
            Fixture f = CreateRuntimeFixture();
            object routeOwner = new object();
            object tuningOwner = new object();
            object originalHit = f.PR07.Hit;
            f.Port.PublishPR07Multishot(
                routeOwner,
                new PR07MultishotOverride
                {
                    SlowTimeDuration = 0.42f,
                    ShotSound = "values-shot",
                });
            Assert.False(f.Port.PR07MultishotOverride.PreserveNativeHit);
            Assert.Equal(new[] { "read-pr07:0.08:native-shot" }, f.Runtime.RouteCalls);

            PrayerRuntimeApplyResult acquired = f.Port.Acquire(
                tuningOwner,
                f.Target,
                Pr07,
                TuningWith(width: 3f, range: 9f, parry: true, spread: 0.25f));

            Assert.True(acquired.Published);
            PR07MultishotOverride effective = f.Port.PR07MultishotOverride;
            Assert.False(effective.PreserveNativeHit);
            Assert.Equal(0.42f, effective.SlowTimeDuration);
            Assert.Equal("values-shot", effective.ShotSound);
            Assert.Equal(3f, effective.AreaWidth);
            Assert.Equal(9f, effective.MaxRange);
            Assert.True(effective.CanBeParried);
            Assert.Equal(0.25f, effective.VerticalSpread);
            Assert.Equal(new[] { "read-pr07:0.08:native-shot" }, f.Runtime.RouteCalls);
            Assert.Equal(NativeWidth, f.PR07.AreaWidth);
            Assert.Equal(1.5f, f.PR07.DamageStrength);

            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.42f, f.PR07.SlowTimeDuration);
            Assert.Equal("values-shot", f.PR07.ShotSound);
            Assert.Equal(3f, f.PR07.AreaWidth);
            Assert.Equal(9f, f.PR07.MaxRange);
            Assert.True(f.PR07.CanBeParried);
            Assert.Equal(1f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);
            f.Port.EndPR07MultishotShot();
            Assert.Equal(NativeSlow, f.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal(NativeWidth, f.PR07.AreaWidth);
            Assert.Equal(NativeRange, f.PR07.MaxRange);
            Assert.False(f.PR07.CanBeParried);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);
            Assert.Equal(3, f.Runtime.RouteCalls.Count);

            f.Port.Release(tuningOwner);
            Assert.False(f.Port.HasPR07MultishotOverride);
            Assert.False(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(3, f.Runtime.RouteCalls.Count);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void ReleasingRouteContributionKeepsPairedTuningAndNextSyncRepublishesRoute()
        {
            Fixture f = CreateRuntimeFixture();
            object originalHit = f.PR07.Hit;
            InventoryItemStatsPatch patch = Activate(f, new InventoryItemData(Pr07)
            {
                effectAdditions =
                [
                    new PenitentMultishotEffectValues
                    {
                        rawDamage = 40,
                        slowTimeDuration = 0.42f,
                        beamShootSound = "values-shot",
                    },
                ],
                runtimeTuning = TuningWith(width: 3f, range: 9f, slow: 0.25f, parry: true, spread: 0.25f),
            });
            Assert.Equal(0.25f, f.Port.PR07MultishotOverride.SlowTimeDuration);
            Assert.Equal("values-shot", f.Port.PR07MultishotOverride.ShotSound);
            Assert.False(f.Port.PR07MultishotOverride.PreserveNativeHit);

            PrayerRuntimeReleaseResult routeReleased = f.Port.ReleaseHitRoute(f.Session, Pr07);

            Assert.True(routeReleased.HadBinding);
            Assert.True(routeReleased.Restored);
            Assert.False(routeReleased.RuntimePending);
            Assert.True(f.Port.HasPR07MultishotOverride);
            PR07MultishotOverride tuningOnly = f.Port.PR07MultishotOverride;
            Assert.True(tuningOnly.PreserveNativeHit);
            Assert.Null(tuningOnly.HitData);
            Assert.Null(tuningOnly.ShotSound);
            Assert.Equal(0.25f, tuningOnly.SlowTimeDuration);
            Assert.Equal(3f, tuningOnly.AreaWidth);
            Assert.Equal(new[] { "read-pr07:0.08:native-shot" }, f.Runtime.RouteCalls);

            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.25f, f.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal(3f, f.PR07.AreaWidth);
            Assert.Equal(9f, f.PR07.MaxRange);
            Assert.True(f.PR07.CanBeParried);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);
            f.Port.EndPR07MultishotShot();
            Assert.Equal(NativeSlow, f.PR07.SlowTimeDuration);
            Assert.Equal(NativeWidth, f.PR07.AreaWidth);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);
            Assert.Equal(3, f.Runtime.RouteCalls.Count);

            f.Port.SyncHitRoutes(f.Session, f.Session.PrayerSpec);
            PR07MultishotOverride republished = f.Port.PR07MultishotOverride;
            Assert.False(republished.PreserveNativeHit);
            Assert.Same(f.Session.PrayerSpec.PR07, republished.HitData);
            Assert.Equal("values-shot", republished.ShotSound);
            Assert.Equal(0.25f, republished.SlowTimeDuration);
            Assert.Equal(new[] { "read-pr07:0.08:native-shot" }, f.Runtime.RouteCalls.Take(1));
            Assert.Equal(3, f.Runtime.RouteCalls.Count);

            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.25f, f.PR07.SlowTimeDuration);
            Assert.Equal("values-shot", f.PR07.ShotSound);
            Assert.Equal(1f, f.PR07.DamageStrength);
            Assert.Equal("modded-hit", f.PR07.Hit);
            f.Port.EndPR07MultishotShot();
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);

            Assert.True(f.Port.ReleaseHitRoute(f.Session, Pr07).Restored);
            Assert.True(f.Port.PR07MultishotOverride.PreserveNativeHit);
            Assert.Null(f.Port.PR07MultishotOverride.HitData);
            f.Port.SyncHitRoutes(f.Session, null);
            Assert.True(f.Port.PR07MultishotOverride.PreserveNativeHit);
            Assert.Null(f.Port.PR07MultishotOverride.ShotSound);
            Assert.Equal(0.25f, f.Port.PR07MultishotOverride.SlowTimeDuration);
            Assert.Equal(3f, f.Port.PR07MultishotOverride.AreaWidth);
            Assert.Equal(2, f.Runtime.RouteCalls.Count(call => call.StartsWith("write-pr07:")));
            Assert.Equal(2, f.Runtime.RouteCalls.Count(call => call.StartsWith("restore-pr07:")));
            Assert.Single(f.Runtime.RouteCalls, call => call.StartsWith("read-pr07:"));
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.True(f.Session.Deactivate(patch));
        }

        [Fact]
        public void CombinedPatchReapplyDuringDeferredShotReusesCaptureAndPublishesUpdatedInputs()
        {
            Fixture f = CreateRuntimeFixture();
            object originalHit = f.PR07.Hit;
            InventoryItemData data = new(Pr07)
            {
                effectAdditions =
                [
                    new PenitentMultishotEffectValues
                    {
                        rawDamage = 40,
                        slowTimeDuration = 0.42f,
                        beamShootSound = "first-shot",
                    },
                ],
                runtimeTuning = TuningWith(width: 3f, range: 9f, slow: 0.25f, parry: true, spread: 0.25f),
            };
            InventoryItemStatsPatch patch = Activate(f, data);
            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.25f, f.PR07.SlowTimeDuration);
            Assert.Equal(3f, f.PR07.AreaWidth);
            Assert.Equal(1f, f.PR07.DamageStrength);

            Assert.True(f.Session.Deactivate(patch));
            Assert.False(f.Port.HasPR07MultishotOverride);
            Assert.Equal(0.25f, f.PR07.SlowTimeDuration);
            Assert.Equal(3f, f.PR07.AreaWidth);
            Assert.Single(f.Runtime.RouteCalls, call => call.StartsWith("read-pr07:"));
            Assert.Single(f.Runtime.RouteCalls, call => call.StartsWith("write-pr07:"));
            Assert.DoesNotContain(f.Runtime.RouteCalls, call => call.StartsWith("restore-pr07:"));

            var values = (PenitentMultishotEffectValues)data.effectAdditions[0];
            values.rawDamage = 70;
            values.beamShootSound = "second-shot";
            data.runtimeTuning.pr07.areaWidth = 6f;
            data.runtimeTuning.pr07.maxRange = 12f;
            data.runtimeTuning.pr07.slowTimeDuration = 0.6f;
            data.runtimeTuning.pr07.canBeParried = false;
            data.runtimeTuning.pr07.verticalSpread = 0f;
            f.Session.SetActive(patch, true);
            f.Session.RunItemPass();

            Assert.True(f.Port.HasPR07MultishotOverride);
            PR07MultishotOverride updated = f.Port.PR07MultishotOverride;
            Assert.False(updated.PreserveNativeHit);
            Assert.Equal(6f, updated.AreaWidth);
            Assert.Equal(12f, updated.MaxRange);
            Assert.Equal(0.6f, updated.SlowTimeDuration);
            Assert.False(updated.CanBeParried);
            Assert.Equal(0f, updated.VerticalSpread);
            Assert.Equal(70f, updated.HitData.basePrayerDamage);
            Assert.Equal(0.35f, updated.HitData.prayerBonusEfficiency);
            Assert.Equal(94.5f, updated.HitData.ResolveFinalDamage(1f, 2f).GetValueOrDefault(float.NaN), 3);
            Assert.Equal("second-shot", updated.ShotSound);
            Assert.Single(f.Runtime.RouteCalls, call => call.StartsWith("read-pr07:"));
            Assert.Single(f.Runtime.RouteCalls, call => call.StartsWith("write-pr07:"));
            Assert.Equal(0.25f, f.PR07.SlowTimeDuration);
            Assert.Equal(3f, f.PR07.AreaWidth);

            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.25f, f.PR07.SlowTimeDuration);
            Assert.Equal(3f, f.PR07.AreaWidth);
            f.Port.EndPR07MultishotShot();
            Assert.Equal(0.25f, f.PR07.SlowTimeDuration);
            Assert.Equal(3f, f.PR07.AreaWidth);
            Assert.DoesNotContain(f.Runtime.RouteCalls, call => call.StartsWith("restore-pr07:"));

            f.Port.EndPR07MultishotShot();
            Assert.Equal(NativeSlow, f.PR07.SlowTimeDuration);
            Assert.Equal(NativeWidth, f.PR07.AreaWidth);
            Assert.Equal(NativeRange, f.PR07.MaxRange);
            Assert.False(f.PR07.CanBeParried);
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);
            Assert.Single(f.Runtime.RouteCalls, call => call.StartsWith("restore-pr07:"));
            Assert.Equal("restore-pr07:0.08:native-shot", f.Runtime.RouteCalls.Last());

            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.6f, f.PR07.SlowTimeDuration);
            Assert.Equal("second-shot", f.PR07.ShotSound);
            Assert.Equal(6f, f.PR07.AreaWidth);
            Assert.Equal(12f, f.PR07.MaxRange);
            Assert.False(f.PR07.CanBeParried);
            Assert.Equal(1f, f.PR07.DamageStrength);
            Assert.Equal("modded-hit", f.PR07.Hit);
            f.Port.EndPR07MultishotShot();
            Assert.Equal(NativeSlow, f.PR07.SlowTimeDuration);
            Assert.Equal(NativeWidth, f.PR07.AreaWidth);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);
            Assert.Single(f.Runtime.RouteCalls, call => call.StartsWith("read-pr07:"));
            Assert.Equal(2, f.Runtime.RouteCalls.Count(call => call.StartsWith("write-pr07:")));
            Assert.Equal(2, f.Runtime.RouteCalls.Count(call => call.StartsWith("restore-pr07:")));

            Assert.True(f.Session.Deactivate(patch));
            Assert.False(f.Port.HasPR07MultishotOverride);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void ForeignSessionOrDirectRouteCannotDropOrStealPairedPR07Contributions()
        {
            Fixture f = CreateRuntimeFixture();
            InventoryItemStatsPatch patch = Activate(f, new InventoryItemData(Pr07)
            {
                effectAdditions =
                [
                    new PenitentMultishotEffectValues
                    {
                        rawDamage = 40,
                        slowTimeDuration = 0.42f,
                        beamShootSound = "values-shot",
                    },
                ],
                runtimeTuning = TuningWith(width: 3f, range: 9f, slow: 0.25f, parry: true, spread: 0.25f),
            });
            PR07MultishotOverride published = f.Port.PR07MultishotOverride;
            Assert.False(published.PreserveNativeHit);
            Assert.Equal("values-shot", published.ShotSound);
            Assert.Equal(new[] { "read-pr07:0.08:native-shot" }, f.Runtime.RouteCalls);

            object foreign = new object();
            f.Port.SyncHitRoutes(foreign, PrayerHitSpec.Empty);

            Assert.Same(published, f.Port.PR07MultishotOverride);
            Assert.False(f.Port.PR07MultishotOverride.PreserveNativeHit);
            Assert.Equal("values-shot", f.Port.PR07MultishotOverride.ShotSound);
            Assert.Equal(0.25f, f.Port.PR07MultishotOverride.SlowTimeDuration);
            Assert.Empty(f.Runtime.Diagnostics);

            PrayerHitSpec foreignSpec = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentMultishotEffectValues
                {
                    rawDamage = 99,
                    slowTimeDuration = 0.9f,
                    beamShootSound = "foreign-shot",
                },
            });
            f.Port.SyncHitRoutes(foreign, foreignSpec);

            Assert.Same(published, f.Port.PR07MultishotOverride);
            Assert.False(f.Port.PR07MultishotOverride.PreserveNativeHit);
            Assert.Equal("values-shot", f.Port.PR07MultishotOverride.ShotSound);
            Assert.Equal(0.25f, f.Port.PR07MultishotOverride.SlowTimeDuration);
            Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("owned by another active Prayer patch", f.Runtime.Diagnostics[0]);

            // Only the session that owns the route contribution may drop it while the
            // separate tuning owner keeps the capture and its typed inputs alive.
            f.Port.SyncHitRoutes(f.Session, PrayerHitSpec.Empty);
            Assert.True(f.Port.HasPR07MultishotOverride);
            Assert.True(f.Port.PR07MultishotOverride.PreserveNativeHit);
            Assert.Null(f.Port.PR07MultishotOverride.HitData);
            Assert.Null(f.Port.PR07MultishotOverride.ShotSound);
            Assert.Equal(0.25f, f.Port.PR07MultishotOverride.SlowTimeDuration);
            Assert.Equal(3f, f.Port.PR07MultishotOverride.AreaWidth);

            // A direct route-only publication must not strip the existing tuning owner.
            f.Port.PublishPR07Multishot(
                foreign,
                new PR07MultishotOverride
                {
                    SlowTimeDuration = 0.9f,
                    ShotSound = "foreign-shot",
                });
            Assert.True(f.Port.PR07MultishotOverride.PreserveNativeHit);
            Assert.Equal(0.25f, f.Port.PR07MultishotOverride.SlowTimeDuration);
            Assert.Null(f.Port.PR07MultishotOverride.ShotSound);
            Assert.Equal(2, f.Runtime.Diagnostics.Count);
            Assert.Contains("owned by another active Prayer patch", f.Runtime.Diagnostics[1]);

            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.25f, f.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal(3f, f.PR07.AreaWidth);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Equal("native-hit", f.PR07.Hit);
            f.Port.EndPR07MultishotShot();
            Assert.Equal(NativeSlow, f.PR07.SlowTimeDuration);
            Assert.Equal(NativeWidth, f.PR07.AreaWidth);
            Assert.Equal(new[] { "read-pr07:0.08:native-shot" }, f.Runtime.RouteCalls.Take(1));
            Assert.Equal(3, f.Runtime.RouteCalls.Count);

            Assert.True(f.Session.Deactivate(patch));
            Assert.False(f.Port.HasPR07MultishotOverride);
            Assert.Equal(0, f.Port.PendingRestorationCount);
        }

        private static PrayerRuntimeTuning TuningWith(
            float? width = null,
            float? range = null,
            float? slow = null,
            bool? parry = null,
            float? spread = null)
        {
            return new PrayerRuntimeTuning
            {
                pr07 = new PR07PrayerRuntimeTuning
                {
                    areaWidth = width,
                    maxRange = range,
                    slowTimeDuration = slow,
                    canBeParried = parry,
                    verticalSpread = spread,
                },
            };
        }

        private static PrayerRuntimeTuning TuningForField(string field, float value)
        {
            var pr07 = new PR07PrayerRuntimeTuning();
            switch (field)
            {
                case "areaWidth":
                    pr07.areaWidth = value;
                    break;
                case "maxRange":
                    pr07.maxRange = value;
                    break;
                case "slowTimeDuration":
                    pr07.slowTimeDuration = value;
                    break;
                case "verticalSpread":
                    pr07.verticalSpread = value;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(field));
            }
            return new PrayerRuntimeTuning { pr07 = pr07 };
        }

        private static InventoryItemStatsPatch Activate(Fixture f, InventoryItemData data)
        {
            var patch = new InventoryItemStatsPatch
            {
                name = "raw-pr07-" + data.itemId,
                activeType = BaseStatsPatch.ActiveType.Manually,
                statsPatches = [data],
            };
            f.Session.Register(patch);
            f.Session.SetActive(patch, true);
            f.Session.RunItemPass();
            return patch;
        }

        private static Fixture CreateRuntimeFixture()
        {
            var items = new FakeItemPatchHost();
            FakeItemTarget target = items.AddTarget(Pr07, isPrayer: true);
            var runtime = new FakePrayerRuntimeHost();
            FakePR07MultishotController pr07 = runtime.InstallPR07Controller(
                NativeSlow,
                "native-shot",
                1.5f,
                "native-hit",
                NativeWidth,
                NativeRange,
                false);
            FakePR09StormController pr09 = runtime.InstallPR09Controller();
            var port = new PrayerRuntimeStatePort(runtime);
            var session = new PatchSession
            {
                Host = items,
                PrayerRuntimeState = port,
                IsGameSceneLoaded = () => true,
                ReportConflict = _ => { },
            };
            return new Fixture
            {
                Items = items,
                Target = target,
                Owner = new object(),
                Runtime = runtime,
                PR07 = pr07,
                PR09 = pr09,
                Port = port,
                Session = session,
            };
        }

        private sealed class Fixture
        {
            internal FakeItemPatchHost Items { get; set; } = null!;
            internal object Target { get; set; } = null!;
            internal object Owner { get; set; } = null!;
            internal FakePrayerRuntimeHost Runtime { get; set; } = null!;
            internal FakePR07MultishotController PR07 { get; set; } = null!;
            internal FakePR09StormController PR09 { get; set; } = null!;
            internal PrayerRuntimeStatePort Port { get; set; } = null!;
            internal PatchSession Session { get; set; } = null!;
        }
    }
}
