using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers PR15's prayer-owned toxic-cloud inputs and generated-cloud binding using fake native
    /// timing and damage formulas. Only the active native PR15 publication may write its attached
    /// effect and the exact clouds spawned by that effect; toxic-hit construction and formulas stay
    /// in the fake native cloud rather than in the port.
    /// </summary>
    public sealed class PR15GeneratedCloudBindingTests
    {
        private const string Pr15 = "PR15";
        private const string CloudState = "toxic-cloud effect damage, instantiation interval, spawn offset and generated cloud tick lapse";

        [Fact]
        public void PR15TuningRoundTripsTypedNullableInputsWithoutDerivedDamageFields()
        {
            PrayerRuntimeTuning tuning = Tuning(3.5f, 0.25f, 0.75f, -1.5f, 2f);
            string json = Serialize(new InventoryItemData(Pr15) { runtimeTuning = tuning });
            JObject root = JObject.Parse(json);
            JToken section = root["runtimeTuning"]!["pr15"]!;
            JToken offset = section["spawnOffset"]!;

            Assert.Equal(3.5f, section.Value<float>("effectDamage"));
            Assert.Equal(0.25f, section.Value<float>("instantiationInterval"));
            Assert.Equal(0.75f, section.Value<float>("cloudTickLapse"));
            Assert.Equal(-1.5f, offset.Value<float>("x"));
            Assert.Equal(2f, offset.Value<float>("y"));
            Assert.Null(section["damage"]);
            Assert.Null(section["poisonDamage"]);
            Assert.Null(section["prayerStrengthMultiplier"]);
            Assert.Null(section["strength"]);

            InventoryItemData readBack = ReadBack(json);
            PR15PrayerRuntimeTuning pr15 = readBack.runtimeTuning!.pr15!;
            Assert.Equal(3.5f, pr15.effectDamage);
            Assert.Equal(0.25f, pr15.instantiationInterval);
            Assert.Equal(0.75f, pr15.cloudTickLapse);
            Assert.Equal(-1.5f, pr15.spawnOffset!.x);
            Assert.Equal(2f, pr15.spawnOffset.y);
            Assert.False(pr15.HasUnrecognizedMembers);
            Assert.False(pr15.spawnOffset.HasUnrecognizedMembers);
        }

        [Fact]
        public void OmittedPR15FieldsAreNotSerializedAndExplicitZerosRemainPublishableOverrides()
        {
            string partialJson = Serialize(new InventoryItemData(Pr15)
            {
                runtimeTuning = Tuning(effectDamage: 3.5f),
            });
            JToken partial = JObject.Parse(partialJson)["runtimeTuning"]!["pr15"]!;
            Assert.NotNull(partial["effectDamage"]);
            Assert.Null(partial["instantiationInterval"]);
            Assert.Null(partial["cloudTickLapse"]);
            Assert.Null(partial["spawnOffset"]);

            PrayerRuntimeTuning zeros = Tuning(0f, 0f, 0f, 0f, 0f);
            string zeroJson = Serialize(new InventoryItemData(Pr15) { runtimeTuning = zeros });
            JToken zeroSection = JObject.Parse(zeroJson)["runtimeTuning"]!["pr15"]!;
            Assert.NotNull(zeroSection["effectDamage"]);
            Assert.Equal(0f, zeroSection["instantiationInterval"]!.Value<float>());
            Assert.Equal(0f, zeroSection["cloudTickLapse"]!.Value<float>());
            Assert.Equal(0f, zeroSection["spawnOffset"]!["x"]!.Value<float>());
            Assert.Equal(0f, zeroSection["spawnOffset"]!["y"]!.Value<float>());

            Fixture f = CreateFixture();
            PrayerRuntimeApplyResult acquired = f.Port.Acquire(f.Owner, f.Target, Pr15, zeros);
            Assert.True(acquired.Published);
            Assert.NotNull(f.Port.PR15ToxicCloudOverride);
            Assert.Empty(f.Runtime.RouteCalls);
        }

        [Fact]
        public void PR15SectionOnAnotherPrayerOrANonPrayerIsRejectedWithoutPublishingOrWriting()
        {
            Fixture wrongPrayer = CreateFixture(nativeId: "PR04");
            PrayerRuntimeApplyResult prayerResult = wrongPrayer.Port.Acquire(
                wrongPrayer.Owner,
                wrongPrayer.Target,
                "PR04",
                Tuning(effectDamage: 4f));
            Assert.True(prayerResult.Rejected);
            Assert.Null(wrongPrayer.Port.PR15ToxicCloudOverride);
            Assert.Empty(wrongPrayer.Runtime.RouteCalls);
            string prayerDiagnostic = Assert.Single(wrongPrayer.Runtime.Diagnostics);
            Assert.Contains("PR04", prayerDiagnostic);
            Assert.Contains("PR15", prayerDiagnostic);
            Assert.Contains(CloudState, prayerDiagnostic);
            Assert.Contains("owned only by native Prayer", prayerDiagnostic);
            Assert.Contains("never remapped", prayerDiagnostic);

            Fixture nonPrayer = CreateFixture(nativeId: "RB01", isPrayer: false);
            PrayerRuntimeApplyResult itemResult = nonPrayer.Port.Acquire(
                nonPrayer.Owner,
                nonPrayer.Target,
                "RB01",
                Tuning(effectDamage: 4f));
            Assert.True(itemResult.Rejected);
            Assert.Null(nonPrayer.Port.PR15ToxicCloudOverride);
            Assert.Empty(nonPrayer.Runtime.RouteCalls);
            string itemDiagnostic = Assert.Single(nonPrayer.Runtime.Diagnostics);
            Assert.Contains("RB01", itemDiagnostic);
            Assert.Contains("runtime tuning is valid only on a native Prayer", itemDiagnostic);
        }

        [Fact]
        public void UnknownPR15AndNestedSpawnOffsetFieldsAreRejectedWithoutRemapping()
        {
            const string sectionJson =
                "{\"itemId\":\"PR15\",\"runtimeTuning\":{\"pr15\":{\"effectDamage\":4,\"damage\":18}}}";
            Fixture sectionFixture = CreateFixture();
            InventoryItemData sectionData = ReadBack(sectionJson);
            PrayerRuntimeApplyResult sectionResult = sectionFixture.Port.Acquire(
                sectionFixture.Owner,
                sectionFixture.Target,
                sectionData.itemId,
                sectionData.runtimeTuning);
            Assert.True(sectionResult.Rejected);
            Assert.Null(sectionFixture.Port.PR15ToxicCloudOverride);
            Assert.Empty(sectionFixture.Runtime.RouteCalls);
            string sectionDiagnostic = Assert.Single(sectionFixture.Runtime.Diagnostics);
            Assert.Contains("unsupported PR15 runtime tuning field(s) `damage`", sectionDiagnostic);
            Assert.Contains("never remapped", sectionDiagnostic);

            const string offsetJson =
                "{\"itemId\":\"PR15\",\"runtimeTuning\":{\"pr15\":{\"effectDamage\":4,\"spawnOffset\":{\"x\":2,\"z\":7}}}}";
            Fixture offsetFixture = CreateFixture();
            InventoryItemData offsetData = ReadBack(offsetJson);
            PrayerRuntimeApplyResult offsetResult = offsetFixture.Port.Acquire(
                offsetFixture.Owner,
                offsetFixture.Target,
                offsetData.itemId,
                offsetData.runtimeTuning);
            Assert.True(offsetResult.Rejected);
            Assert.Null(offsetFixture.Port.PR15ToxicCloudOverride);
            Assert.Empty(offsetFixture.Runtime.RouteCalls);
            string offsetDiagnostic = Assert.Single(offsetFixture.Runtime.Diagnostics);
            Assert.Contains("unsupported PR15 spawn-offset field(s) `z`", offsetDiagnostic);
            Assert.Contains("never remapped", offsetDiagnostic);
        }

        [Fact]
        public void InvalidPR15InputsAreRejectedWhileSignedFiniteOffsetComponentsAreAccepted()
        {
            foreach (float invalid in new[] { -0.001f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                foreach (string field in new[] { "effectDamage", "instantiationInterval", "cloudTickLapse" })
                {
                    Fixture f = CreateFixture();
                    PrayerRuntimeApplyResult result = f.Port.Acquire(
                        f.Owner,
                        f.Target,
                        Pr15,
                        TuningForField(field, invalid));
                    Assert.True(result.Rejected);
                    Assert.Null(f.Port.PR15ToxicCloudOverride);
                    Assert.Equal(0, f.Port.PR15ToxicCloudOwnerCount);
                    Assert.Empty(f.Runtime.RouteCalls);
                    string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                    Assert.Contains("PR15", diagnostic);
                    Assert.Contains(CloudState, diagnostic);
                    Assert.Contains(field, diagnostic);
                    Assert.Contains("must be a finite, non-negative number", diagnostic);
                }

            }

            foreach (float invalidOffset in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                foreach (string component in new[] { "x", "y" })
                {
                    Fixture f = CreateFixture();
                    PrayerRuntimeTuning tuning = component == "x"
                        ? Tuning(spawnOffsetX: invalidOffset)
                        : Tuning(spawnOffsetY: invalidOffset);
                    PrayerRuntimeApplyResult result = f.Port.Acquire(f.Owner, f.Target, Pr15, tuning);
                    Assert.True(result.Rejected);
                    Assert.Null(f.Port.PR15ToxicCloudOverride);
                    Assert.Empty(f.Runtime.RouteCalls);
                    string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                    Assert.Contains("spawnOffset." + component, diagnostic);
                    Assert.Contains("negative offset components are allowed", diagnostic);
                }
            }

            Fixture signed = CreateFixture();
            Assert.True(signed.Port.Acquire(
                signed.Owner,
                signed.Target,
                Pr15,
                Tuning(spawnOffsetX: -7.5f, spawnOffsetY: -0.0f)).Published);
            Assert.Equal(-7.5f, signed.Port.PR15ToxicCloudOverride.SpawnOffsetX);
            Assert.Equal(-0.0f, signed.Port.PR15ToxicCloudOverride.SpawnOffsetY);
        }

        [Fact]
        public void AcquirePublishesWithoutWritesAndFirstNativeApplyCapturesThenAppliesOnlySuppliedFields()
        {
            Fixture f = CreateFixture();
            NativeSimulation native = new NativeSimulation(f);
            f.Port.Acquire(f.Owner, f.Target, Pr15, Tuning(effectDamage: 3.5f));

            Assert.NotNull(f.Port.PR15ToxicCloudOverride);
            Assert.Equal(0, f.Port.PR15ToxicCloudOwnerCount);
            Assert.Empty(f.Runtime.RouteCalls);
            Assert.Empty(f.Runtime.PR15EffectWriteMasks);
            Assert.Empty(f.Runtime.PR15CloudWriteMasks);

            native.Apply();

            Assert.Equal(3.5f, native.Effect.DamageAmount);
            Assert.Equal(2f, native.Effect.InstantiateLapse);
            Assert.Equal(0.25f, native.Effect.OffsetX);
            Assert.Equal(-0.5f, native.Effect.OffsetY);
            Assert.Equal(3.5f, native.LastSpawnedCloud.DamageAmount);
            Assert.Equal(0.5f, native.LastSpawnedCloud.EffectLapse);
            Assert.Equal(1, f.Runtime.PR15EffectReadCount);
            Assert.Equal(1, f.Runtime.PR15CloudReadCount);
            Assert.Equal(
                PR15ToxicCloudEffectFields.EffectDamage,
                Assert.Single(f.Runtime.PR15EffectWriteMasks));
            Assert.Empty(f.Runtime.PR15CloudWriteMasks);
            Assert.Equal(1, native.SpawnCount);
            Assert.Equal(0f, native.CurrentLapse);
            Assert.Equal(2, f.Port.PR15ToxicCloudOwnerCount);
            Assert.Contains("read-pr15-effect:", f.Runtime.RouteCalls[0]);
            Assert.StartsWith("write-pr15-effect:EffectDamage:", f.Runtime.RouteCalls[1]);
            Assert.StartsWith("read-pr15-cloud:", f.Runtime.RouteCalls[2]);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(1f, native.Effect.DamageAmount);
            Assert.Equal(2f, native.Effect.InstantiateLapse);
            Assert.Equal(0.25f, native.Effect.OffsetX);
            Assert.Equal(-0.5f, native.Effect.OffsetY);
            Assert.Equal(
                PR15ToxicCloudEffectFields.EffectDamage,
                Assert.Single(f.Runtime.PR15EffectRestoreMasks));
            Assert.Empty(f.Runtime.PR15CloudRestoreMasks);
            Assert.Equal(0, f.Port.PR15ToxicCloudOwnerCount);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void EffectDamageTimesPrayerStrengthDrivesNativeCloudDamageAndHitsUntilTheNextSpawn()
        {
            Fixture f = CreateFixture();
            NativeSimulation native = new NativeSimulation(f);
            native.PoolNext(0.5f);
            native.PoolNext(0.9f);
            native.PrayerStrength = 2f;
            f.Port.Acquire(f.Owner, f.Target, Pr15, Tuning(effectDamage: 3.5f, cloudTickLapse: 0.25f));
            native.Apply();
            FakePR15PoisonAreaEffect first = native.LastSpawnedCloud;

            Assert.Equal(7f, first.DamageAmount);
            Assert.Equal(0.25f, first.EffectLapse);
            native.CloudUpdate(first, 0.25f);
            Assert.Equal(1, first.ToxicHitCount);
            Assert.Equal(7f, first.LastToxicHitDamage);

            native.PrayerStrength = 3f;
            PrayerRuntimeApplyResult changed = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr15,
                Tuning(effectDamage: 5f, cloudTickLapse: 0.25f));
            Assert.True(changed.Published);
            Assert.Equal(3.5f, native.Effect.DamageAmount);
            Assert.Equal(7f, first.DamageAmount);
            Assert.Single(f.Runtime.PR15EffectWriteMasks);

            native.Update(2.1f);
            FakePR15PoisonAreaEffect second = native.LastSpawnedCloud;
            Assert.NotSame(first, second);
            Assert.Equal(5f, native.Effect.DamageAmount);
            Assert.Equal(2, f.Runtime.PR15EffectWriteMasks.Count);
            Assert.Equal(15f, second.DamageAmount);
            Assert.Equal(0.25f, second.EffectLapse);
            Assert.Equal(7f, first.DamageAmount);
            native.CloudUpdate(first, 0.1f);
            native.CloudUpdate(second, 0.25f);
            Assert.Equal(7f, first.LastToxicHitDamage);
            Assert.Equal(15f, second.LastToxicHitDamage);
            Assert.Equal(
                PR15ToxicCloudEffectFields.EffectDamage,
                f.Runtime.PR15EffectWriteMasks[1]);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(1f, native.Effect.DamageAmount);
            Assert.Equal(0.5f, first.EffectLapse);
            Assert.Equal(0.9f, second.EffectLapse);
            Assert.Equal(15f, second.DamageAmount);
            Assert.Equal(0, f.Port.PendingRestorationCount);
        }

        [Fact]
        public void InstantiationIntervalAndPartialSpawnOffsetDriveOnlyNativeSpawnTimingAndPlacement()
        {
            Fixture f = CreateFixture();
            NativeSimulation native = new NativeSimulation(f);
            f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr15,
                Tuning(instantiationInterval: 0.25f, spawnOffsetX: -1.5f));
            native.Apply();

            Assert.Equal(0.25f, native.Effect.InstantiateLapse);
            Assert.Equal(-1.5f, native.Effect.OffsetX);
            Assert.Equal(-0.5f, native.Effect.OffsetY);
            Assert.Equal(1, native.SpawnCount);
            Assert.Equal(8.5f, native.LastSpawnX);
            Assert.Equal(19.5f, native.LastSpawnY);
            Assert.Equal(
                PR15ToxicCloudEffectFields.InstantiationInterval | PR15ToxicCloudEffectFields.SpawnOffsetX,
                Assert.Single(f.Runtime.PR15EffectWriteMasks));

            native.Update(0.2f);
            Assert.Equal(1, native.SpawnCount);
            native.Update(0.05f);
            Assert.Equal(1, native.SpawnCount);
            native.Update(0.001f);
            Assert.Equal(2, native.SpawnCount);
            Assert.Equal(0f, native.CurrentLapse);
            Assert.Equal(8.5f, native.LastSpawnX);
            Assert.Equal(19.5f, native.LastSpawnY);

            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr15,
                Tuning(instantiationInterval: 0.25f, spawnOffsetY: 2f)).Published);
            Assert.Equal(-0.5f, native.Effect.OffsetY);
            native.Update(0.01f);
            Assert.Equal(0.25f, native.Effect.OffsetX);
            Assert.Equal(2f, native.Effect.OffsetY);
            Assert.Equal(2, native.SpawnCount);
            Assert.Equal(8.5f, native.LastSpawnX);
            Assert.Equal(19.5f, native.LastSpawnY);
            Assert.Equal(
                PR15ToxicCloudEffectFields.SpawnOffsetX | PR15ToxicCloudEffectFields.SpawnOffsetY,
                f.Runtime.PR15EffectWriteMasks[1]);

            native.Update(0.25f);
            Assert.Equal(3, native.SpawnCount);
            Assert.Equal(10.25f, native.LastSpawnX);
            Assert.Equal(22f, native.LastSpawnY);
            Assert.Equal(1f, native.Effect.DamageAmount);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(2f, native.Effect.InstantiateLapse);
            Assert.Equal(0.25f, native.Effect.OffsetX);
            Assert.Equal(-0.5f, native.Effect.OffsetY);
            Assert.Equal(
                PR15ToxicCloudEffectFields.InstantiationInterval |
                PR15ToxicCloudEffectFields.SpawnOffsetY,
                Assert.Single(f.Runtime.PR15EffectRestoreMasks));
        }

        [Fact]
        public void GeneratedCloudTickLapseDrivesNativeHitTimingForMultipleLiveCloudsWithPartialNextReadRestore()
        {
            Fixture f = CreateFixture();
            NativeSimulation native = new NativeSimulation(f);
            native.PoolNext(0.5f);
            native.PoolNext(0.75f);
            f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr15,
                Tuning(instantiationInterval: 0.1f, cloudTickLapse: 0.25f));
            native.Apply();
            FakePR15PoisonAreaEffect first = native.LastSpawnedCloud;
            native.Update(0.11f);
            FakePR15PoisonAreaEffect second = native.LastSpawnedCloud;
            Assert.NotSame(first, second);

            Assert.Equal(0.25f, first.EffectLapse);
            Assert.Equal(0.25f, second.EffectLapse);
            Assert.Equal(1f, native.LastSpawnedCloud.DamageAmount);
            Assert.Equal(2, f.Runtime.PR15CloudReadCount);
            Assert.Equal(2, f.Runtime.PR15CloudWriteMasks.Count);
            Assert.Equal(PR15GeneratedCloudFields.TickLapse, f.Runtime.PR15CloudWriteMasks[0]);
            native.CloudUpdate(first, 0.2f);
            Assert.Equal(0, first.ToxicHitCount);
            native.CloudUpdate(first, 0.05f);
            Assert.Equal(1, first.ToxicHitCount);
            native.CloudUpdate(second, 0.24f);
            Assert.Equal(0, second.ToxicHitCount);
            native.CloudUpdate(second, 0.01f);
            Assert.Equal(1, second.ToxicHitCount);

            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr15,
                Tuning(cloudTickLapse: 0.75f)).Published);
            Assert.Equal(0.25f, first.EffectLapse);
            Assert.Equal(0.25f, second.EffectLapse);
            native.CloudUpdate(first, 0.01f);
            Assert.Equal(0.75f, first.EffectLapse);
            Assert.Equal(0.25f, second.EffectLapse);
            Assert.Equal(1, first.ToxicHitCount);
            native.CloudUpdate(second, 0.01f);
            Assert.Equal(0.75f, second.EffectLapse);
            Assert.Equal(1, second.ToxicHitCount);

            native.PoolNext(0.5f);
            native.Update(2.01f);
            FakePR15PoisonAreaEffect third = native.LastSpawnedCloud;
            Assert.NotSame(first, third);
            Assert.NotSame(second, third);
            Assert.Equal(0.75f, third.EffectLapse);
            Assert.Equal(3, f.Runtime.PR15CloudReadCount);
            Assert.Equal(4, f.Port.PR15ToxicCloudOwnerCount);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(0.5f, first.EffectLapse);
            Assert.Equal(0.75f, second.EffectLapse);
            Assert.Equal(0.5f, third.EffectLapse);
            Assert.Equal(2, f.Runtime.PR15CloudRestoreMasks.Count);
            Assert.All(
                f.Runtime.PR15CloudRestoreMasks,
                mask => Assert.Equal(PR15GeneratedCloudFields.TickLapse, mask));
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void RepeatedPooledSpawnsKeepOneOriginalAndOneDirtyCloudEntry()
        {
            Fixture f = CreateFixture();
            NativeSimulation native = new NativeSimulation(f);
            FakePR15PoisonAreaEffect pooled = native.PoolNext(0.5f);
            native.ReuseSpawnedCloud = true;
            native.PrayerStrength = 1f;
            f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr15,
                Tuning(effectDamage: 2f, instantiationInterval: 0.1f, cloudTickLapse: 0.25f));
            native.Apply();

            Assert.Same(pooled, native.LastSpawnedCloud);
            Assert.Equal(2f, pooled.DamageAmount);
            Assert.Equal(0.25f, pooled.EffectLapse);
            Assert.Equal(1, f.Runtime.PR15EffectReadCount);
            Assert.Equal(1, f.Runtime.PR15CloudReadCount);
            Assert.Single(f.Runtime.PR15EffectWriteMasks);
            Assert.Single(f.Runtime.PR15CloudWriteMasks);
            Assert.Equal(2, f.Port.PR15ToxicCloudOwnerCount);

            native.PrayerStrength = 2f;
            for (int spawn = 0; spawn < 4; spawn++)
            {
                native.Update(0.11f);
                Assert.Same(pooled, native.LastSpawnedCloud);
                Assert.Equal(4f, pooled.DamageAmount);
            }

            Assert.Equal(5, native.SpawnCount);
            Assert.Equal(1, f.Runtime.PR15EffectReadCount);
            Assert.Equal(1, f.Runtime.PR15CloudReadCount);
            Assert.Single(f.Runtime.PR15EffectWriteMasks);
            Assert.Single(f.Runtime.PR15CloudWriteMasks);
            Assert.Equal(2, f.Port.PR15ToxicCloudOwnerCount);
            native.CloudUpdate(pooled, 0.25f);
            Assert.Equal(1, pooled.ToxicHitCount);
            Assert.Equal(4f, pooled.LastToxicHitDamage);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(1f, native.Effect.DamageAmount);
            Assert.Equal(2f, native.Effect.InstantiateLapse);
            Assert.Equal(0.5f, pooled.EffectLapse);
            Assert.Equal(4f, pooled.DamageAmount);
            Assert.Single(f.Runtime.PR15EffectRestoreMasks);
            Assert.Single(f.Runtime.PR15CloudRestoreMasks);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void ExplicitZerosRemainActiveAndNativeStrictTimingAndHitRulesStayNative()
        {
            Fixture f = CreateFixture();
            NativeSimulation native = new NativeSimulation(f);
            f.Port.Acquire(f.Owner, f.Target, Pr15, Tuning(0f, 0f, 0f, 0f, 0f));
            native.Apply();
            FakePR15PoisonAreaEffect cloud = native.LastSpawnedCloud;

            Assert.Equal(0f, native.Effect.DamageAmount);
            Assert.Equal(0f, native.Effect.InstantiateLapse);
            Assert.Equal(0f, native.Effect.OffsetX);
            Assert.Equal(0f, native.Effect.OffsetY);
            Assert.Equal(0f, cloud.DamageAmount);
            Assert.Equal(0f, cloud.EffectLapse);
            Assert.Equal(10f, native.LastSpawnX);
            Assert.Equal(20f, native.LastSpawnY);
            Assert.Equal(PR15ToxicCloudEffectFields.All, Assert.Single(f.Runtime.PR15EffectWriteMasks));
            Assert.Equal(PR15GeneratedCloudFields.TickLapse, Assert.Single(f.Runtime.PR15CloudWriteMasks));

            native.Update(0f);
            Assert.Equal(1, native.SpawnCount);
            native.Update(0.001f);
            Assert.Equal(2, native.SpawnCount);
            native.CloudUpdate(cloud, 0f);
            Assert.Equal(1, cloud.ToxicHitCount);
            Assert.Equal(0f, cloud.LastToxicHitDamage);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(1f, native.Effect.DamageAmount);
            Assert.Equal(2f, native.Effect.InstantiateLapse);
            Assert.Equal(0.25f, native.Effect.OffsetX);
            Assert.Equal(-0.5f, native.Effect.OffsetY);
            Assert.Equal(0.5f, cloud.EffectLapse);
        }

        [Fact]
        public void UnrelatedEffectsAndUnknownCloudsAreNeverReadWrittenOrAdopted()
        {
            Fixture f = CreateFixture();
            NativeSimulation native = new NativeSimulation(f);
            f.Port.Acquire(f.Owner, f.Target, Pr15, Tuning(effectDamage: 8f, spawnOffsetX: 3f, cloudTickLapse: 0.1f));
            native.Apply();
            int calls = f.Runtime.RouteCalls.Count;

            FakeItemTarget otherTarget = new FakeItemTarget(Pr15, true);
            FakePR15ToxicCloudEffect unrelatedEffect = new FakePR15ToxicCloudEffect(otherTarget);
            FakePR15PoisonAreaEffect unknownCloud = new FakePR15PoisonAreaEffect(0.9f);
            Assert.False(f.Port.SynchronizePR15ToxicCloudEffect(unrelatedEffect));
            Assert.False(f.Port.CapturePR15GeneratedCloud(unrelatedEffect));
            Assert.False(f.Port.SynchronizePR15GeneratedCloudRead(unknownCloud));
            Assert.Equal(1f, unrelatedEffect.DamageAmount);
            Assert.Equal(2f, unrelatedEffect.InstantiateLapse);
            Assert.Equal(0.25f, unrelatedEffect.OffsetX);
            Assert.Equal(-0.5f, unrelatedEffect.OffsetY);
            Assert.Equal(0.9f, unknownCloud.EffectLapse);
            Assert.Equal(calls, f.Runtime.RouteCalls.Count);
            Assert.Equal(2, f.Port.PR15ToxicCloudOwnerCount);
            Assert.Empty(f.Runtime.Diagnostics);

            Fixture second = CreateFixture();
            NativeSimulation secondNative = new NativeSimulation(second);
            second.Port.Acquire(second.Owner, second.Target, Pr15, Tuning(effectDamage: 1f));
            secondNative.Apply();
            Assert.Equal(8f, native.Effect.DamageAmount);
            Assert.Equal(0.9f, unknownCloud.EffectLapse);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.True(second.Port.Release(second.Owner).Restored);
        }

        [Fact]
        public void SameOwnerRepublishIsIdempotentUntilNativeReadAndAnotherOwnerIsRejected()
        {
            Fixture f = CreateFixture();
            NativeSimulation native = new NativeSimulation(f);
            f.Port.Acquire(f.Owner, f.Target, Pr15, Tuning(effectDamage: 3f, cloudTickLapse: 0.25f));
            native.Apply();
            int calls = f.Runtime.RouteCalls.Count;
            int effectWrites = f.Runtime.PR15EffectWriteMasks.Count;

            PrayerRuntimeApplyResult same = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr15,
                Tuning(effectDamage: 3f, cloudTickLapse: 0.25f));
            Assert.True(same.AlreadyApplied);
            Assert.Equal(calls, f.Runtime.RouteCalls.Count);
            native.Update(0f);
            Assert.Equal(calls, f.Runtime.RouteCalls.Count);
            Assert.Equal(effectWrites, f.Runtime.PR15EffectWriteMasks.Count);

            object anotherOwner = new object();
            PrayerRuntimeApplyResult conflict = f.Port.Acquire(
                anotherOwner,
                f.Target,
                Pr15,
                Tuning(effectDamage: 99f, cloudTickLapse: 0.25f));
            Assert.True(conflict.Rejected);
            Assert.Equal(calls, f.Runtime.RouteCalls.Count);
            Assert.Equal(3f, f.Port.PR15ToxicCloudOverride.EffectDamage);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("already owned by another active patch", diagnostic);
            Assert.Contains("existing override stays published", diagnostic);

            PrayerRuntimeApplyResult update = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr15,
                Tuning(effectDamage: 4f, cloudTickLapse: 0.25f));
            Assert.True(update.Published);
            Assert.Equal(calls, f.Runtime.RouteCalls.Count);
            Assert.Equal(3f, native.Effect.DamageAmount);
            native.Update(0f);
            Assert.Equal(4f, native.Effect.DamageAmount);
            Assert.Equal(
                PR15ToxicCloudEffectFields.EffectDamage,
                f.Runtime.PR15EffectWriteMasks[1]);

            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr15,
                Tuning(effectDamage: 1f, cloudTickLapse: 0.25f)).Published);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(1f, native.Effect.DamageAmount);
            Assert.Equal(
                PR15ToxicCloudEffectFields.EffectDamage,
                Assert.Single(f.Runtime.PR15EffectRestoreMasks));
        }

        [Fact]
        public void LostCloudIsDiagnosedRemovedAndNotRestoredWhileTheLiveEffectStillRestores()
        {
            Fixture f = CreateFixture();
            NativeSimulation native = new NativeSimulation(f);
            f.Port.Acquire(f.Owner, f.Target, Pr15, Tuning(effectDamage: 3f, cloudTickLapse: 0.25f));
            native.Apply();
            FakePR15PoisonAreaEffect cloud = native.LastSpawnedCloud;

            cloud.Alive = false;
            Assert.False(f.Port.SynchronizePR15GeneratedCloudRead(cloud));
            Assert.Equal(1, f.Port.PR15ToxicCloudOwnerCount);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR15", diagnostic);
            Assert.Contains("could not be kept active", diagnostic);
            Assert.Contains("generated toxic-cloud owner", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);

            Assert.False(f.Port.SynchronizePR15GeneratedCloudRead(cloud));
            Assert.Single(f.Runtime.Diagnostics);
            Assert.Equal(0.25f, cloud.EffectLapse);
            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.HadBinding);
            Assert.True(released.Restored);
            Assert.Equal(1f, native.Effect.DamageAmount);
            Assert.Single(f.Runtime.PR15EffectRestoreMasks);
            Assert.Empty(f.Runtime.PR15CloudRestoreMasks);
            Assert.Equal(0, f.Port.PR15ToxicCloudOwnerCount);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.Single(f.Runtime.Diagnostics);
        }

        [Fact]
        public void DestroyedEffectIsReportedPendingOnReleaseWhileLiveCloudStillRestores()
        {
            Fixture f = CreateFixture();
            NativeSimulation native = new NativeSimulation(f);
            f.Port.Acquire(f.Owner, f.Target, Pr15, Tuning(effectDamage: 3f, cloudTickLapse: 0.25f));
            native.Apply();
            FakePR15PoisonAreaEffect cloud = native.LastSpawnedCloud;

            native.Effect.Alive = false;
            Assert.False(f.Port.SynchronizePR15ToxicCloudEffect(native.Effect));
            Assert.Empty(f.Runtime.Diagnostics);
            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.HadBinding);
            Assert.False(released.Restored);
            Assert.Equal(0, f.Port.PR15ToxicCloudOwnerCount);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("could not be fully restored", diagnostic);
            Assert.Contains("native PR15 ToxicCloudEffect owner", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);
            Assert.Equal(3f, native.Effect.DamageAmount);
            Assert.Empty(f.Runtime.PR15EffectRestoreMasks);
            Assert.Equal(0.5f, cloud.EffectLapse);
            Assert.Equal(PR15GeneratedCloudFields.TickLapse, Assert.Single(f.Runtime.PR15CloudRestoreMasks));
        }

        [Fact]
        public void RecreatedTargetCarriesPendingEffectLossRestoresOldLiveCloudAndBindsNewOwnersSeparately()
        {
            Fixture f = CreateFixture();
            NativeSimulation oldNative = new NativeSimulation(f);
            f.Port.Acquire(f.Owner, f.Target, Pr15, Tuning(effectDamage: 7f, cloudTickLapse: 0.25f));
            oldNative.Apply();
            FakePR15PoisonAreaEffect oldCloud = oldNative.LastSpawnedCloud;
            Assert.Equal(7f, oldNative.Effect.DamageAmount);
            Assert.Equal(0.25f, oldCloud.EffectLapse);

            FakeItemTarget recreatedTarget = new FakeItemTarget(Pr15, true);
            NativeSimulation newNative = new NativeSimulation(
                new Fixture
                {
                    Owner = f.Owner,
                    Target = recreatedTarget,
                    Runtime = f.Runtime,
                    Port = f.Port,
                });
            PrayerRuntimeApplyResult reapplied = f.Port.Acquire(
                f.Owner,
                recreatedTarget,
                Pr15,
                Tuning(effectDamage: 5f, cloudTickLapse: 0.4f));
            Assert.True(reapplied.Published);
            Assert.Equal(0, f.Port.PR15ToxicCloudOwnerCount);
            Assert.Equal(0.5f, oldCloud.EffectLapse);
            Assert.Equal(7f, oldNative.Effect.DamageAmount);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("could not be carried to a recreated Prayer target", diagnostic);
            Assert.Contains("native PR15 ToxicCloudEffect owner", diagnostic);
            Assert.Empty(f.Runtime.PR15EffectRestoreMasks);
            Assert.Single(f.Runtime.PR15CloudRestoreMasks);
            Assert.Equal(1, f.Port.PendingRestorationCount);

            newNative.Apply();
            Assert.Equal(5f, newNative.Effect.DamageAmount);
            Assert.Equal(0.4f, newNative.LastSpawnedCloud.EffectLapse);
            Assert.Equal(2, f.Port.PR15ToxicCloudOwnerCount);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(1f, newNative.Effect.DamageAmount);
            Assert.Equal(0.5f, newNative.LastSpawnedCloud.EffectLapse);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.Single(f.Runtime.Diagnostics);
        }

        [Fact]
        public void DestroyedTargetAtRepublishClearsBindingRestoresLiveCloudAndNeverReappliesEffect()
        {
            Fixture f = CreateFixture();
            NativeSimulation native = new NativeSimulation(f);
            f.Port.Acquire(f.Owner, f.Target, Pr15, Tuning(effectDamage: 3f, cloudTickLapse: 0.25f));
            native.Apply();
            FakePR15PoisonAreaEffect cloud = native.LastSpawnedCloud;
            f.Target.Alive = false;
            int calls = f.Runtime.RouteCalls.Count;

            PrayerRuntimeApplyResult result = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr15,
                Tuning(effectDamage: 3f, cloudTickLapse: 0.25f));
            Assert.True(result.RuntimePending);
            Assert.Null(f.Port.PR15ToxicCloudOverride);
            Assert.Equal(0, f.Port.PR15ToxicCloudOwnerCount);
            Assert.Equal(3f, native.Effect.DamageAmount);
            Assert.Equal(1, f.Runtime.PR15EffectWriteMasks.Count);
            Assert.Empty(f.Runtime.PR15EffectRestoreMasks);
            Assert.Equal(0.5f, cloud.EffectLapse);
            Assert.Equal(
                PR15GeneratedCloudFields.TickLapse,
                Assert.Single(f.Runtime.PR15CloudRestoreMasks));
            Assert.NotEqual(calls, f.Runtime.RouteCalls.Count);
            Assert.True(f.Port.PendingRestorationCount > 0);
            Assert.Contains(
                f.Runtime.Diagnostics,
                diagnostic => diagnostic.Contains("the patched Prayer target is destroyed or replaced"));
            Assert.Contains(
                f.Runtime.Diagnostics,
                diagnostic => diagnostic.Contains("native PR15 ToxicCloudEffect owner"));
        }

        [Fact]
        public void StructurallyInvalidEffectReadIsDiagnosedOnceWithoutWritesOrCloudAdoptionLoss()
        {
            Fixture f = CreateFixture();
            NativeSimulation native = new NativeSimulation(f);
            f.Port.Acquire(f.Owner, f.Target, Pr15, Tuning(effectDamage: 9f, cloudTickLapse: 0.25f));
            native.Effect.InvalidEffectStructure = true;
            native.Apply();

            Assert.Equal(1f, native.Effect.DamageAmount);
            Assert.Equal(1, native.LastSpawnedCloud.DamageAmount);
            Assert.Equal(0.25f, native.LastSpawnedCloud.EffectLapse);
            Assert.Empty(f.Runtime.PR15EffectWriteMasks);
            Assert.Equal(PR15GeneratedCloudFields.TickLapse, Assert.Single(f.Runtime.PR15CloudWriteMasks));
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("could not be applied", diagnostic);
            Assert.Contains("structurally invalid", diagnostic);
            Assert.Contains("No native owner was guessed or replaced", diagnostic);

            native.Update(0.1f);
            Assert.Single(f.Runtime.Diagnostics);
            Assert.Empty(f.Runtime.PR15EffectWriteMasks);
            Assert.Equal(0, f.Runtime.PR15EffectReadCount);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(0.5f, native.LastSpawnedCloud.EffectLapse);
            Assert.Equal(1, f.Port.PendingRestorationCount);
        }

        [Fact]
        public void StructurallyInvalidGeneratedCloudPropertyAndCloudReadAreDiagnosedWithoutGuessing()
        {
            Fixture resolve = CreateFixture();
            NativeSimulation resolveNative = new NativeSimulation(resolve);
            resolve.Port.Acquire(resolve.Owner, resolve.Target, Pr15, Tuning(effectDamage: 4f, cloudTickLapse: 0.25f));
            resolveNative.Effect.InvalidGeneratedCloudStructure = true;
            resolveNative.Apply();

            Assert.Equal(4f, resolveNative.Effect.DamageAmount);
            Assert.Equal(4f, resolveNative.LastSpawnedCloud.DamageAmount);
            Assert.Equal(0.5f, resolveNative.LastSpawnedCloud.EffectLapse);
            Assert.Equal(1, resolve.Port.PR15ToxicCloudOwnerCount);
            Assert.Empty(resolve.Runtime.PR15CloudWriteMasks);
            Assert.Equal(1, resolve.Port.PendingRestorationCount);
            string resolveDiagnostic = Assert.Single(resolve.Runtime.Diagnostics);
            Assert.Contains("generated-cloud property is structurally invalid", resolveDiagnostic);
            Assert.Contains("No native owner was guessed or replaced", resolveDiagnostic);
            resolveNative.Update(0.1f);
            Assert.Single(resolve.Runtime.Diagnostics);
            Assert.True(resolve.Port.Release(resolve.Owner).Restored);
            Assert.Equal(1f, resolveNative.Effect.DamageAmount);
            Assert.Equal(1, resolve.Port.PendingRestorationCount);

            Fixture read = CreateFixture();
            NativeSimulation readNative = new NativeSimulation(read);
            FakePR15PoisonAreaEffect cloud = readNative.PoolNext(0.5f);
            cloud.InvalidCloudStructure = true;
            read.Port.Acquire(read.Owner, read.Target, Pr15, Tuning(effectDamage: 4f, cloudTickLapse: 0.25f));
            readNative.Apply();

            Assert.Equal(4f, readNative.Effect.DamageAmount);
            Assert.Equal(4f, cloud.DamageAmount);
            Assert.Equal(0.5f, cloud.EffectLapse);
            Assert.Empty(read.Runtime.PR15CloudWriteMasks);
            Assert.Equal(0, read.Runtime.PR15CloudReadCount);
            Assert.Equal(1, read.Port.PendingRestorationCount);
            string readDiagnostic = Assert.Single(read.Runtime.Diagnostics);
            Assert.Contains("generated toxic cloud is structurally invalid", readDiagnostic);
            Assert.Contains("No native owner was guessed or replaced", readDiagnostic);
            readNative.Update(0.1f);
            Assert.Single(read.Runtime.Diagnostics);
            Assert.Empty(read.Runtime.PR15CloudWriteMasks);
            Assert.True(read.Port.Release(read.Owner).Restored);
            Assert.Equal(1f, readNative.Effect.DamageAmount);
            Assert.Equal(0.5f, cloud.EffectLapse);
            Assert.Equal(1, read.Port.PendingRestorationCount);
        }

        [Fact]
        public void EachLostCloudIsDiagnosedOnceWithoutSuppressingLaterOwnerLosses()
        {
            Fixture f = CreateFixture();
            NativeSimulation native = new NativeSimulation(f);
            FakePR15PoisonAreaEffect first = native.PoolNext(0.5f);
            FakePR15PoisonAreaEffect second = native.PoolNext(0.5f);
            f.Port.Acquire(f.Owner, f.Target, Pr15, Tuning(cloudTickLapse: 0.2f));
            native.Apply();
            Assert.Same(first, native.LastSpawnedCloud);
            native.Update(2.1f);
            Assert.Same(second, native.LastSpawnedCloud);
            Assert.Equal(3, f.Port.PR15ToxicCloudOwnerCount);
            Assert.Equal(2, native.SpawnCount);

            first.Alive = false;
            second.Alive = false;
            Assert.False(f.Port.SynchronizePR15GeneratedCloudRead(first));
            Assert.Single(f.Runtime.Diagnostics);
            Assert.False(f.Port.SynchronizePR15GeneratedCloudRead(second));
            Assert.Equal(2, f.Runtime.Diagnostics.Count);
            Assert.All(
                f.Runtime.Diagnostics,
                diagnostic => Assert.Contains("could not be kept active", diagnostic));
            Assert.False(f.Port.SynchronizePR15GeneratedCloudRead(first));
            Assert.Equal(2, f.Runtime.Diagnostics.Count);
            Assert.Equal(2, f.Port.PendingRestorationCount);
            Assert.Equal(1, f.Port.PR15ToxicCloudOwnerCount);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.HadBinding);
            Assert.True(released.Restored);
            Assert.False(released.RuntimePending);
            Assert.Equal(1f, native.Effect.DamageAmount);
            Assert.Equal(2, f.Runtime.Diagnostics.Count);
            Assert.DoesNotContain(f.Runtime.Diagnostics, diagnostic => diagnostic.Contains("could not be fully restored"));
        }

        private static Fixture CreateFixture(string nativeId = Pr15, bool isPrayer = true)
        {
            var runtime = new FakePrayerRuntimeHost();
            var target = new FakeItemTarget(nativeId, isPrayer);
            var port = new PrayerRuntimeStatePort(runtime);
            return new Fixture
            {
                Owner = new object(),
                Target = target,
                Runtime = runtime,
                Port = port,
            };
        }

        private static PrayerRuntimeTuning Tuning(
            float? effectDamage = null,
            float? instantiationInterval = null,
            float? cloudTickLapse = null,
            float? spawnOffsetX = null,
            float? spawnOffsetY = null)
        {
            return new PrayerRuntimeTuning
            {
                pr15 = new PR15PrayerRuntimeTuning
                {
                    effectDamage = effectDamage,
                    instantiationInterval = instantiationInterval,
                    cloudTickLapse = cloudTickLapse,
                    spawnOffset = spawnOffsetX.HasValue || spawnOffsetY.HasValue
                        ? new PR15SpawnOffset { x = spawnOffsetX, y = spawnOffsetY }
                        : null,
                },
            };
        }

        private static PrayerRuntimeTuning TuningForField(string field, float value)
        {
            switch (field)
            {
                case "effectDamage":
                    return Tuning(effectDamage: value);
                case "instantiationInterval":
                    return Tuning(instantiationInterval: value);
                case "cloudTickLapse":
                    return Tuning(cloudTickLapse: value);
                default:
                    throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown PR15 field.");
            }
        }

        private static InventoryItemData ReadBack(string json)
        {
            return JsonConvert.DeserializeObject<InventoryItemData>(
                json,
                JsonSerializerSettingsFactory.CreateStatsPatchSettings())!;
        }

        private static string Serialize(InventoryItemData data)
        {
            return JsonConvert.SerializeObject(
                data,
                Formatting.None,
                JsonSerializerSettingsFactory.CreateStatsPatchSettings());
        }

        private sealed class Fixture
        {
            internal object Owner { get; set; } = null!;
            internal FakeItemTarget Target { get; set; } = null!;
            internal FakePrayerRuntimeHost Runtime { get; set; } = null!;
            internal PrayerRuntimeStatePort Port { get; set; } = null!;
        }

        /// <summary>
        /// Faithful fake of the native PR15 read/spawn/hit order. The port hooks run at the same
        /// points as the Harmony patches; arithmetic and timing below belong only to this fake
        /// native owner, never to the production host or port.
        /// </summary>
        private sealed class NativeSimulation
        {
            private readonly Fixture _fixture;
            private readonly Queue<FakePR15PoisonAreaEffect> _pool = new Queue<FakePR15PoisonAreaEffect>();

            internal NativeSimulation(Fixture fixture)
            {
                _fixture = fixture;
                Effect = new FakePR15ToxicCloudEffect(fixture.Target);
            }

            internal FakePR15ToxicCloudEffect Effect { get; }
            internal float PrayerStrength { get; set; } = 1f;
            internal float PlayerX { get; } = 10f;
            internal float PlayerY { get; } = 20f;
            internal bool ReuseSpawnedCloud { get; set; }
            internal float CurrentLapse { get; private set; }
            internal int SpawnCount { get; private set; }
            internal float LastSpawnX { get; private set; }
            internal float LastSpawnY { get; private set; }
            internal FakePR15PoisonAreaEffect LastSpawnedCloud { get; private set; } = null!;

            internal FakePR15PoisonAreaEffect PoolNext(float tickLapse)
            {
                var cloud = new FakePR15PoisonAreaEffect(tickLapse);
                _pool.Enqueue(cloud);
                return cloud;
            }

            internal void Apply()
            {
                _fixture.Port.SynchronizePR15ToxicCloudEffect(Effect);
                SpawnNative();
                _fixture.Port.CapturePR15GeneratedCloud(Effect);
                CurrentLapse = 0f;
            }

            internal void Update(float deltaTime)
            {
                _fixture.Port.SynchronizePR15ToxicCloudEffect(Effect);
                CurrentLapse += deltaTime;
                if (CurrentLapse <= Effect.InstantiateLapse)
                    return;
                SpawnNative();
                _fixture.Port.CapturePR15GeneratedCloud(Effect);
                CurrentLapse = 0f;
            }

            internal void CloudUpdate(FakePR15PoisonAreaEffect cloud, float deltaTime)
            {
                _fixture.Port.SynchronizePR15GeneratedCloudRead(cloud);
                cloud.CurrentEffectLapse += deltaTime;
                if (cloud.CurrentEffectLapse < cloud.EffectLapse)
                    return;
                cloud.CurrentEffectLapse = 0f;
                cloud.ToxicHitCount++;
                cloud.LastToxicHitDamage = cloud.DamageAmount;
            }

            private void SpawnNative()
            {
                SpawnCount++;
                FakePR15PoisonAreaEffect cloud = _pool.Count > 0
                    ? _pool.Dequeue()
                    : new FakePR15PoisonAreaEffect(0.5f);
                cloud.Alive = true;
                Effect.GeneratedCloud = cloud;
                LastSpawnedCloud = cloud;
                LastSpawnX = PlayerX + Effect.OffsetX;
                LastSpawnY = PlayerY + Effect.OffsetY;
                cloud.DamageAmount = PrayerStrength * Effect.DamageAmount;
                if (ReuseSpawnedCloud)
                    _pool.Enqueue(cloud);
            }
        }
    }
}
