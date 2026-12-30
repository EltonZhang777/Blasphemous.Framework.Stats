using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers PR203 prayer-owned trap-loop runtime inputs: typed nullable tuning, owner and
    /// structural rejection diagnostics, generated-owner capture/restore per live loop instance,
    /// isolation, idempotence, lost owners, and the native-equivalent damage and pulse schedule.
    /// </summary>
    public sealed class PR203TrapLoopRuntimeTests
    {
        private const string Pr203 = "PR203";
        private const string TrapLoopState =
            "trap-loop pulse count, show wait, charge lapse, between-pulse wait, hide wait, " +
            "base lightning damage and pulse-growth coefficient";

        [Fact]
        public void PR203TuningRoundTripsAllInputsAndHasNoTrapCountField()
        {
            PrayerRuntimeTuning full = Tuning(
                numPulses: 4,
                waitTimeToShowEachTrap: 0.25f,
                lightningChargeLapse: 0.1f,
                waitTimeBetweenPulses: 0.75f,
                waitTimeToHideEachTrap: 0.2f,
                baseLightningDamage: 20,
                effectTimeToPulsesRatio: 0.8f);
            string json = Serialize(new InventoryItemData(Pr203) { runtimeTuning = full });
            JObject root = JObject.Parse(json);
            JToken section = root["runtimeTuning"]!["pr203"]!;

            Assert.Equal(4, section.Value<int>("numPulses"));
            Assert.Equal(0.25f, section.Value<float>("waitTimeToShowEachTrap"));
            Assert.Equal(0.1f, section.Value<float>("lightningChargeLapse"));
            Assert.Equal(0.75f, section.Value<float>("waitTimeBetweenPulses"));
            Assert.Equal(0.2f, section.Value<float>("waitTimeToHideEachTrap"));
            Assert.Equal(20, section.Value<int>("baseLightningDamage"));
            Assert.Equal(0.8f, section.Value<float>("effectTimeToPulsesRatio"));
            Assert.Null(section["numTraps"]);
            Assert.Null(section["trapCount"]);
            Assert.Null(section["fixedTrapCount"]);

            InventoryItemData readBack = ReadBack(json);
            PR203PrayerRuntimeTuning pr203 = readBack.runtimeTuning!.pr203!;
            Assert.Equal(4, pr203.numPulses);
            Assert.Equal(0.25f, pr203.waitTimeToShowEachTrap);
            Assert.Equal(0.1f, pr203.lightningChargeLapse);
            Assert.Equal(0.75f, pr203.waitTimeBetweenPulses);
            Assert.Equal(0.2f, pr203.waitTimeToHideEachTrap);
            Assert.Equal(20, pr203.baseLightningDamage);
            Assert.Equal(0.8f, pr203.effectTimeToPulsesRatio);

            FieldInfo[] fields = typeof(PR203PrayerRuntimeTuning)
                .GetFields(BindingFlags.Public | BindingFlags.Instance);
            Assert.Equal(
                new[]
                {
                    "baseLightningDamage",
                    "effectTimeToPulsesRatio",
                    "lightningChargeLapse",
                    "numPulses",
                    "waitTimeBetweenPulses",
                    "waitTimeToHideEachTrap",
                    "waitTimeToShowEachTrap",
                },
                fields.Select(field => field.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray());
            Assert.Equal(typeof(int?), typeof(PR203PrayerRuntimeTuning).GetField("numPulses")!.FieldType);
            Assert.Equal(typeof(int?), typeof(PR203PrayerRuntimeTuning).GetField("baseLightningDamage")!.FieldType);
            Assert.Equal(typeof(float?), typeof(PR203PrayerRuntimeTuning).GetField("waitTimeToShowEachTrap")!.FieldType);
            Assert.Equal(typeof(float?), typeof(PR203PrayerRuntimeTuning).GetField("lightningChargeLapse")!.FieldType);
            Assert.Equal(typeof(float?), typeof(PR203PrayerRuntimeTuning).GetField("waitTimeBetweenPulses")!.FieldType);
            Assert.Equal(typeof(float?), typeof(PR203PrayerRuntimeTuning).GetField("waitTimeToHideEachTrap")!.FieldType);
            Assert.Equal(typeof(float?), typeof(PR203PrayerRuntimeTuning).GetField("effectTimeToPulsesRatio")!.FieldType);
        }

        [Fact]
        public void OmittedPR203FieldsAreNotSerializedAndExplicitZeroIsAnOverride()
        {
            string partialJson = Serialize(new InventoryItemData(Pr203)
            {
                runtimeTuning = Tuning(numPulses: 5),
            });
            JToken partial = JObject.Parse(partialJson)["runtimeTuning"]!["pr203"]!;

            Assert.NotNull(partial["numPulses"]);
            Assert.Null(partial["waitTimeToShowEachTrap"]);
            Assert.Null(partial["lightningChargeLapse"]);
            Assert.Null(partial["waitTimeBetweenPulses"]);
            Assert.Null(partial["waitTimeToHideEachTrap"]);
            Assert.Null(partial["baseLightningDamage"]);
            Assert.Null(partial["effectTimeToPulsesRatio"]);

            PR203PrayerRuntimeTuning partialTuning = ReadBack(partialJson).runtimeTuning!.pr203!;
            Assert.Equal(5, partialTuning.numPulses);
            Assert.Null(partialTuning.waitTimeToShowEachTrap);
            Assert.Null(partialTuning.lightningChargeLapse);
            Assert.Null(partialTuning.waitTimeBetweenPulses);
            Assert.Null(partialTuning.waitTimeToHideEachTrap);
            Assert.Null(partialTuning.baseLightningDamage);
            Assert.Null(partialTuning.effectTimeToPulsesRatio);

            string zeroJson = Serialize(new InventoryItemData(Pr203)
            {
                runtimeTuning = Tuning(
                    numPulses: 0,
                    waitTimeToShowEachTrap: 0f,
                    lightningChargeLapse: 0f,
                    waitTimeBetweenPulses: 0f,
                    waitTimeToHideEachTrap: 0f,
                    baseLightningDamage: 0,
                    effectTimeToPulsesRatio: 0f),
            });
            JToken zero = JObject.Parse(zeroJson)["runtimeTuning"]!["pr203"]!;
            Assert.Equal(0, zero.Value<int>("numPulses"));
            Assert.Equal(0f, zero.Value<float>("waitTimeToShowEachTrap"));
            Assert.Equal(0f, zero.Value<float>("lightningChargeLapse"));
            Assert.Equal(0f, zero.Value<float>("waitTimeBetweenPulses"));
            Assert.Equal(0f, zero.Value<float>("waitTimeToHideEachTrap"));
            Assert.Equal(0, zero.Value<int>("baseLightningDamage"));
            Assert.Equal(0f, zero.Value<float>("effectTimeToPulsesRatio"));
        }

        [Fact]
        public void PR203SectionOnAnotherPrayerIsRejectedWithoutPublishingOrWriting()
        {
            Fixture f = CreateFixture(nativeId: "PR04");

            PrayerRuntimeApplyResult result = f.Port.Acquire(
                f.Owner,
                f.Target,
                "PR04",
                Tuning(numPulses: 4, baseLightningDamage: 20));

            Assert.True(result.Rejected);
            Assert.False(result.Published);
            Assert.Null(f.Port.PR203TrapLoopOverride);
            Assert.Equal(0, f.Port.PR203TrapLoopOwnerCount);
            Assert.Empty(f.Runtime.Calls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR04", diagnostic);
            Assert.Contains("PR203", diagnostic);
            Assert.Contains(TrapLoopState, diagnostic);
            Assert.Contains("owned only by native Prayer", diagnostic);
            Assert.Contains("never remapped", diagnostic);
        }

        [Fact]
        public void PR203SectionOnANonPrayerIsRejectedWithANonRemappedOwnerDiagnostic()
        {
            Fixture f = CreateFixture(nativeId: "RB01", isPrayer: false);

            PrayerRuntimeApplyResult result = f.Port.Acquire(
                f.Owner,
                f.Target,
                "RB01",
                Tuning(numPulses: 4, baseLightningDamage: 20));

            Assert.True(result.Rejected);
            Assert.False(result.Published);
            Assert.Null(f.Port.PR203TrapLoopOverride);
            Assert.Empty(f.Runtime.Calls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("RB01", diagnostic);
            Assert.Contains("runtime tuning is valid only on a native Prayer", diagnostic);
        }

        [Fact]
        public void UnknownPR203FieldsIncludingTheFixedTrapCountAreRejectedAndNotRemapped()
        {
            const string json =
                "{\"itemId\":\"PR203\",\"runtimeTuning\":{\"pr203\":{\"numTraps\":7," +
                "\"trapCount\":14,\"baseLightningDamage\":20}}}";
            InventoryItemData data = ReadBack(json);
            Fixture f = CreateFixture();

            PrayerRuntimeApplyResult result = f.Port.Acquire(
                f.Owner,
                f.Target,
                data.itemId,
                data.runtimeTuning);

            Assert.True(result.Rejected);
            Assert.Null(f.Port.PR203TrapLoopOverride);
            Assert.Equal(0, f.Port.PR203TrapLoopOwnerCount);
            Assert.Empty(f.Runtime.Calls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR203", diagnostic);
            Assert.Contains("unsupported PR203 runtime tuning field(s) `numTraps, trapCount`", diagnostic);
            Assert.Contains("never remapped", diagnostic);
        }

        [Fact]
        public void InvalidPR203IntegerInputsAreRejectedWithoutPublishingOrWriting()
        {
            foreach (int invalid in new[] { -1, int.MinValue })
            {
                foreach (string field in new[] { "numPulses", "baseLightningDamage" })
                {
                    Fixture f = CreateFixture();
                    FakePR203TrapLoop loop = f.Runtime.InstallPR203TrapLoop(f.Target);
                    PrayerRuntimeTuning tuning = TuningForIntegerField(field, invalid);

                    PrayerRuntimeApplyResult result = f.Port.Acquire(
                        f.Owner,
                        f.Target,
                        Pr203,
                        tuning);

                    Assert.True(result.Rejected);
                    Assert.False(result.Published);
                    Assert.Null(f.Port.PR203TrapLoopOverride);
                    Assert.Equal(0, f.Port.PR203TrapLoopOwnerCount);
                    Assert.Equal(0, f.Runtime.PR203ReadCount);
                    Assert.Empty(f.Runtime.PR203WriteMasks);
                    Assert.Empty(f.Runtime.Calls);
                    Assert.Equal(3, loop.NumPulses);
                    Assert.Equal(10, loop.BaseLightningDamage);
                    string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                    Assert.Contains("PR203", diagnostic);
                    Assert.Contains(TrapLoopState, diagnostic);
                    Assert.Contains(field, diagnostic);
                    Assert.Contains(invalid.ToString(), diagnostic);
                    Assert.Contains("must be a non-negative integer", diagnostic);
                }
            }
        }

        [Fact]
        public void InvalidPR203FloatingInputsAreRejectedWithoutPublishingOrWriting()
        {
            foreach (float invalid in new[] { -0.001f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                foreach (string field in new[]
                {
                    "waitTimeToShowEachTrap",
                    "lightningChargeLapse",
                    "waitTimeBetweenPulses",
                    "waitTimeToHideEachTrap",
                    "effectTimeToPulsesRatio",
                })
                {
                    Fixture f = CreateFixture();
                    FakePR203TrapLoop loop = f.Runtime.InstallPR203TrapLoop(f.Target);
                    PrayerRuntimeTuning tuning = TuningForFloatField(field, invalid);

                    PrayerRuntimeApplyResult result = f.Port.Acquire(
                        f.Owner,
                        f.Target,
                        Pr203,
                        tuning);

                    Assert.True(result.Rejected);
                    Assert.False(result.Published);
                    Assert.Null(f.Port.PR203TrapLoopOverride);
                    Assert.Equal(0, f.Port.PR203TrapLoopOwnerCount);
                    Assert.Equal(0, f.Runtime.PR203ReadCount);
                    Assert.Empty(f.Runtime.PR203WriteMasks);
                    Assert.Empty(f.Runtime.Calls);
                    string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                    Assert.Contains("PR203", diagnostic);
                    Assert.Contains(TrapLoopState, diagnostic);
                    Assert.Contains(field, diagnostic);
                    Assert.Contains("must be a finite, non-negative number", diagnostic);
                    Assert.Equal(0.6f, loop.EffectTimeToPulsesRatio);
                }
            }
        }

        [Fact]
        public void AcquirePublishesWithoutImmediateWriteAndTheNativeApplyCapturesBeforeApplyingAllInputs()
        {
            Fixture f = CreateFixture();
            FakePR203TrapLoop loop = f.Runtime.InstallPR203TrapLoop(
                f.Target,
                numPulses: 3,
                waitTimeToShowEachTrap: 0.1f,
                lightningChargeLapse: 0.05f,
                waitTimeBetweenPulses: 1.2f,
                waitTimeToHideEachTrap: 0.1f,
                baseLightningDamage: 10,
                effectTimeToPulsesRatio: 0.6f);

            PrayerRuntimeApplyResult acquired = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr203,
                Tuning(
                    numPulses: 4,
                    waitTimeToShowEachTrap: 0.2f,
                    lightningChargeLapse: 0.1f,
                    waitTimeBetweenPulses: 0.5f,
                    waitTimeToHideEachTrap: 0.25f,
                    baseLightningDamage: 20,
                    effectTimeToPulsesRatio: 1.2f));

            Assert.True(acquired.Published);
            Assert.Equal(4, f.Port.PR203TrapLoopOverride!.NumPulses);
            Assert.Equal(20, f.Port.PR203TrapLoopOverride.BaseLightningDamage);
            Assert.Equal(0, f.Port.PR203TrapLoopOwnerCount);
            Assert.Equal(0, f.Runtime.PR203ReadCount);
            Assert.Empty(f.Runtime.PR203WriteMasks);
            Assert.Empty(f.Runtime.Calls);
            Assert.Equal(3, loop.NumPulses);
            Assert.Equal(10, loop.BaseLightningDamage);
            Assert.Equal(0.6f, loop.EffectTimeToPulsesRatio);
            Assert.Equal(0, loop.CastCount);

            Assert.True(f.Port.SynchronizePR203TrapLoop(loop));

            Assert.Equal(1, f.Port.PR203TrapLoopOwnerCount);
            Assert.Equal(1, f.Runtime.PR203ReadCount);
            Assert.Equal(PR203TrapLoopFields.All, Assert.Single(f.Runtime.PR203WriteMasks));
            Assert.Equal(2, f.Runtime.RouteCalls.Count);
            Assert.StartsWith("read-pr203:3:0.1:", f.Runtime.RouteCalls[0]);
            Assert.StartsWith("write-pr203:All:", f.Runtime.RouteCalls[1]);
            Assert.Equal(4, loop.NumPulses);
            Assert.Equal(0.2f, loop.WaitTimeToShowEachTrap);
            Assert.Equal(0.1f, loop.LightningChargeLapse);
            Assert.Equal(0.5f, loop.WaitTimeBetweenPulses);
            Assert.Equal(0.25f, loop.WaitTimeToHideEachTrap);
            Assert.Equal(20, loop.BaseLightningDamage);
            Assert.Equal(1.2f, loop.EffectTimeToPulsesRatio);
            Assert.Equal(7, loop.NumTraps);
            Assert.Equal(0, loop.CastCount);
        }

        [Fact]
        public void UnpatchedAndForeignLoopOwnersRemainNativeAndUndiagnosed()
        {
            Fixture unpatched = CreateFixture();
            FakePR203TrapLoop nativeLoop = unpatched.Runtime.InstallPR203TrapLoop(unpatched.Target);

            Assert.False(unpatched.Port.SynchronizePR203TrapLoop(nativeLoop));
            Assert.Equal(0, unpatched.Runtime.PR203ReadCount);
            Assert.Empty(unpatched.Runtime.PR203WriteMasks);
            Assert.Empty(unpatched.Runtime.Diagnostics);
            Assert.Equal(3, nativeLoop.NumPulses);
            Assert.Equal(10, nativeLoop.BaseLightningDamage);
            Assert.False(unpatched.Port.SynchronizePR203TrapLoop(null));

            Fixture f = CreateFixture();
            f.Port.Acquire(f.Owner, f.Target, Pr203, Tuning(numPulses: 3));
            var foreignTarget = new FakeItemTarget(Pr203, true);
            FakePR203TrapLoop foreign = f.Runtime.InstallPR203TrapLoop(
                foreignTarget,
                numPulses: 5,
                baseLightningDamage: 30);

            Assert.False(f.Port.SynchronizePR203TrapLoop(foreign));
            Assert.Equal(5, foreign.NumPulses);
            Assert.Equal(30, foreign.BaseLightningDamage);
            Assert.Equal(0, f.Port.PR203TrapLoopOwnerCount);
            Assert.Equal(0, f.Runtime.PR203ReadCount);
            Assert.Empty(f.Runtime.PR203WriteMasks);
            Assert.Empty(f.Runtime.Diagnostics);

            FakePR203TrapLoop own = f.Runtime.InstallPR203TrapLoop(f.Target);
            Assert.True(f.Port.SynchronizePR203TrapLoop(own));
            Assert.Equal(1, f.Runtime.PR203ReadCount);
            Assert.Equal(1, f.Port.PR203TrapLoopOwnerCount);
            Assert.Equal(5, foreign.NumPulses);
            Assert.Equal(30, foreign.BaseLightningDamage);
        }

        [Fact]
        public void MultipleLiveLoopOwnersCaptureAndRestoreIndependentlyAndRepeatSyncIsIdempotent()
        {
            Fixture f = CreateFixture();
            FakePR203TrapLoop first = f.Runtime.InstallPR203TrapLoop(
                f.Target,
                numPulses: 3,
                waitTimeToShowEachTrap: 0.1f,
                lightningChargeLapse: 0.05f,
                waitTimeBetweenPulses: 1.2f,
                waitTimeToHideEachTrap: 0.1f,
                baseLightningDamage: 10,
                effectTimeToPulsesRatio: 0.6f);
            FakePR203TrapLoop second = f.Runtime.InstallPR203TrapLoop(
                f.Target,
                numPulses: 5,
                waitTimeToShowEachTrap: 0.3f,
                lightningChargeLapse: 0.15f,
                waitTimeBetweenPulses: 0.9f,
                waitTimeToHideEachTrap: 0.4f,
                baseLightningDamage: 30,
                effectTimeToPulsesRatio: 0.4f);
            f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr203,
                Tuning(
                    numPulses: 2,
                    waitTimeToShowEachTrap: 0.2f,
                    lightningChargeLapse: 0.08f,
                    waitTimeBetweenPulses: 0.5f,
                    waitTimeToHideEachTrap: 0.25f,
                    baseLightningDamage: 20,
                    effectTimeToPulsesRatio: 1f));

            Assert.True(f.Port.SynchronizePR203TrapLoop(first));
            Assert.True(f.Port.SynchronizePR203TrapLoop(second));
            Assert.Equal(2, f.Port.PR203TrapLoopOwnerCount);
            Assert.Equal(2, f.Runtime.PR203ReadCount);
            Assert.Equal(2, f.Runtime.PR203WriteMasks.Count);
            Assert.Equal(2, first.NumPulses);
            Assert.Equal(2, second.NumPulses);
            Assert.Equal(20, first.BaseLightningDamage);
            Assert.Equal(20, second.BaseLightningDamage);
            Assert.Equal(0.2f, first.WaitTimeToShowEachTrap);
            Assert.Equal(0.2f, second.WaitTimeToShowEachTrap);
            Assert.Equal(1f, first.EffectTimeToPulsesRatio);
            Assert.Equal(1f, second.EffectTimeToPulsesRatio);

            // The same live reference observed again is a no-op: no second capture, no write.
            Assert.True(f.Port.SynchronizePR203TrapLoop(first));
            Assert.Equal(2, f.Runtime.PR203ReadCount);
            Assert.Equal(2, f.Runtime.PR203WriteMasks.Count);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.HadBinding);
            Assert.True(released.Restored);
            Assert.Equal(2, f.Runtime.PR203RestoreMasks.Count);
            Assert.All(f.Runtime.PR203RestoreMasks, mask => Assert.Equal(PR203TrapLoopFields.All, mask));
            Assert.Equal(3, first.NumPulses);
            Assert.Equal(0.1f, first.WaitTimeToShowEachTrap);
            Assert.Equal(0.05f, first.LightningChargeLapse);
            Assert.Equal(1.2f, first.WaitTimeBetweenPulses);
            Assert.Equal(0.1f, first.WaitTimeToHideEachTrap);
            Assert.Equal(10, first.BaseLightningDamage);
            Assert.Equal(0.6f, first.EffectTimeToPulsesRatio);
            Assert.Equal(5, second.NumPulses);
            Assert.Equal(0.3f, second.WaitTimeToShowEachTrap);
            Assert.Equal(0.15f, second.LightningChargeLapse);
            Assert.Equal(0.9f, second.WaitTimeBetweenPulses);
            Assert.Equal(0.4f, second.WaitTimeToHideEachTrap);
            Assert.Equal(30, second.BaseLightningDamage);
            Assert.Equal(0.4f, second.EffectTimeToPulsesRatio);
            Assert.Equal(0, f.Port.PR203TrapLoopOwnerCount);
            Assert.Null(f.Port.PR203TrapLoopOverride);
            Assert.Empty(f.Runtime.Diagnostics);

            PrayerRuntimeReleaseResult releasedAgain = f.Port.Release(f.Owner);
            Assert.False(releasedAgain.HadBinding);
            Assert.True(releasedAgain.Restored);
            Assert.Equal(2, f.Runtime.PR203RestoreMasks.Count);

            // After revert the hook is behavior-neutral for existing and new loop owners.
            Assert.False(f.Port.SynchronizePR203TrapLoop(first));
            Assert.Equal(2, f.Runtime.PR203WriteMasks.Count);
            Assert.Equal(3, first.NumPulses);
            Assert.Equal(10, first.BaseLightningDamage);
        }

        [Fact]
        public void PartialOverrideLeavesOmittedInputsNativeAndRestoresOnlyDirtyInputs()
        {
            Fixture f = CreateFixture();
            FakePR203TrapLoop loop = f.Runtime.InstallPR203TrapLoop(
                f.Target,
                numPulses: 3,
                waitTimeToShowEachTrap: 0.1f,
                lightningChargeLapse: 0.05f,
                waitTimeBetweenPulses: 1.2f,
                waitTimeToHideEachTrap: 0.1f,
                baseLightningDamage: 10,
                effectTimeToPulsesRatio: 0.6f);
            f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr203,
                Tuning(waitTimeBetweenPulses: 0.5f, baseLightningDamage: 20));

            Assert.True(f.Port.SynchronizePR203TrapLoop(loop));

            Assert.Equal(3, loop.NumPulses);
            Assert.Equal(0.1f, loop.WaitTimeToShowEachTrap);
            Assert.Equal(0.05f, loop.LightningChargeLapse);
            Assert.Equal(0.5f, loop.WaitTimeBetweenPulses);
            Assert.Equal(0.1f, loop.WaitTimeToHideEachTrap);
            Assert.Equal(20, loop.BaseLightningDamage);
            Assert.Equal(0.6f, loop.EffectTimeToPulsesRatio);
            Assert.Equal(
                PR203TrapLoopFields.BaseLightningDamage | PR203TrapLoopFields.WaitTimeBetweenPulses,
                Assert.Single(f.Runtime.PR203WriteMasks));

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(3, loop.NumPulses);
            Assert.Equal(1.2f, loop.WaitTimeBetweenPulses);
            Assert.Equal(10, loop.BaseLightningDamage);
            Assert.Equal(
                PR203TrapLoopFields.BaseLightningDamage | PR203TrapLoopFields.WaitTimeBetweenPulses,
                Assert.Single(f.Runtime.PR203RestoreMasks));
        }

        [Fact]
        public void SuppliedValuesEqualToTheNativeInputsAreNotWrittenOrRestored()
        {
            Fixture f = CreateFixture();
            FakePR203TrapLoop loop = f.Runtime.InstallPR203TrapLoop(f.Target);
            f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr203,
                Tuning(numPulses: 3, baseLightningDamage: 10, waitTimeBetweenPulses: 0.5f));

            Assert.True(f.Port.SynchronizePR203TrapLoop(loop));
            Assert.Equal(0.5f, loop.WaitTimeBetweenPulses);
            Assert.Equal(
                PR203TrapLoopFields.WaitTimeBetweenPulses,
                Assert.Single(f.Runtime.PR203WriteMasks));

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(1.2f, loop.WaitTimeBetweenPulses);
            Assert.Equal(
                PR203TrapLoopFields.WaitTimeBetweenPulses,
                Assert.Single(f.Runtime.PR203RestoreMasks));
        }

        [Fact]
        public void RepeatedAcquireIsIdempotentAndChangedValuesApplyOnlyAtTheNextNativeApply()
        {
            Fixture f = CreateFixture();
            FakePR203TrapLoop loop = f.Runtime.InstallPR203TrapLoop(f.Target);
            PrayerRuntimeTuning initial = Tuning(
                numPulses: 2,
                waitTimeToShowEachTrap: 0.2f,
                lightningChargeLapse: 0.1f,
                waitTimeBetweenPulses: 0.5f,
                waitTimeToHideEachTrap: 0.25f,
                baseLightningDamage: 20,
                effectTimeToPulsesRatio: 1f);
            Assert.True(f.Port.Acquire(f.Owner, f.Target, Pr203, initial).Published);
            Assert.True(f.Port.SynchronizePR203TrapLoop(loop));
            int readCount = f.Runtime.PR203ReadCount;
            int writeCount = f.Runtime.PR203WriteMasks.Count;

            PrayerRuntimeApplyResult repeated = f.Port.Acquire(f.Owner, f.Target, Pr203, initial);
            Assert.True(repeated.AlreadyApplied);
            Assert.Equal(readCount, f.Runtime.PR203ReadCount);
            Assert.Equal(writeCount, f.Runtime.PR203WriteMasks.Count);
            Assert.Equal(2, loop.NumPulses);

            PrayerRuntimeApplyResult changed = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr203,
                Tuning(
                    numPulses: 4,
                    waitTimeToShowEachTrap: 0.2f,
                    lightningChargeLapse: 0.1f,
                    waitTimeBetweenPulses: 0.5f,
                    waitTimeToHideEachTrap: 0.25f,
                    baseLightningDamage: 20,
                    effectTimeToPulsesRatio: 1f));
            Assert.True(changed.Published);
            Assert.Equal(4, f.Port.PR203TrapLoopOverride!.NumPulses);
            Assert.Equal(2, loop.NumPulses);
            Assert.Equal(readCount, f.Runtime.PR203ReadCount);
            Assert.Equal(writeCount, f.Runtime.PR203WriteMasks.Count);

            Assert.True(f.Port.SynchronizePR203TrapLoop(loop));
            Assert.Equal(4, loop.NumPulses);
            Assert.Equal(readCount, f.Runtime.PR203ReadCount);
            Assert.Equal(writeCount + 1, f.Runtime.PR203WriteMasks.Count);
            Assert.Equal(PR203TrapLoopFields.NumPulses, f.Runtime.PR203WriteMasks[writeCount]);
            Assert.Equal(20, loop.BaseLightningDamage);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(3, loop.NumPulses);
            Assert.Equal(10, loop.BaseLightningDamage);
            Assert.Equal(PR203TrapLoopFields.All, Assert.Single(f.Runtime.PR203RestoreMasks));

            FakePR203TrapLoop fresh = f.Runtime.InstallPR203TrapLoop(f.Target);
            Assert.True(f.Port.Acquire(f.Owner, f.Target, Pr203, Tuning(numPulses: 6)).Published);
            Assert.True(f.Port.SynchronizePR203TrapLoop(fresh));
            Assert.Equal(6, fresh.NumPulses);
            Assert.Equal(
                PR203TrapLoopFields.NumPulses,
                f.Runtime.PR203WriteMasks[f.Runtime.PR203WriteMasks.Count - 1]);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(3, fresh.NumPulses);
        }

        [Fact]
        public void ConflictingOwnerCannotReplaceThePublishedPR203Override()
        {
            Fixture f = CreateFixture();
            FakePR203TrapLoop loop = f.Runtime.InstallPR203TrapLoop(f.Target);
            f.Port.Acquire(f.Owner, f.Target, Pr203, Tuning(numPulses: 2, baseLightningDamage: 20));
            Assert.True(f.Port.SynchronizePR203TrapLoop(loop));

            object otherOwner = new object();
            PrayerRuntimeApplyResult conflict = f.Port.Acquire(
                otherOwner,
                f.Target,
                Pr203,
                Tuning(numPulses: 5, baseLightningDamage: 50));

            Assert.True(conflict.Rejected);
            Assert.Equal(2, f.Port.PR203TrapLoopOverride!.NumPulses);
            Assert.Equal(20, f.Port.PR203TrapLoopOverride.BaseLightningDamage);
            Assert.Equal(2, loop.NumPulses);
            Assert.Equal(20, loop.BaseLightningDamage);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR203", diagnostic);
            Assert.Contains("already owned by another active patch", diagnostic);

            Assert.False(f.Port.Release(otherOwner).HadBinding);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(3, loop.NumPulses);
            Assert.Equal(10, loop.BaseLightningDamage);
        }

        [Fact]
        public void DestroyedLoopOwnerAtReleaseIsPendingWhileLiveOwnersAreRestored()
        {
            Fixture f = CreateFixture();
            FakePR203TrapLoop live = f.Runtime.InstallPR203TrapLoop(f.Target);
            FakePR203TrapLoop lost = f.Runtime.InstallPR203TrapLoop(f.Target);
            f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr203,
                Tuning(numPulses: 2, baseLightningDamage: 20, waitTimeToHideEachTrap: 0.25f));
            Assert.True(f.Port.SynchronizePR203TrapLoop(live));
            Assert.True(f.Port.SynchronizePR203TrapLoop(lost));

            f.Runtime.DestroyPR203TrapLoop(lost);
            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.HadBinding);
            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.NotNull(released.Diagnostic);
            Assert.Contains("PR203", released.Diagnostic);
            Assert.Contains(TrapLoopState, released.Diagnostic);
            Assert.Contains("one PR203 trap-loop owner", released.Diagnostic);
            Assert.Contains("destroyed, replaced, or unreachable", released.Diagnostic);
            Assert.Contains("runtime result is pending", released.Diagnostic);
            Assert.Contains("could not be fully restored", released.Diagnostic);

            Assert.Equal(3, live.NumPulses);
            Assert.Equal(10, live.BaseLightningDamage);
            Assert.Equal(0.1f, live.WaitTimeToHideEachTrap);
            Assert.Equal(
                PR203TrapLoopFields.NumPulses
                    | PR203TrapLoopFields.BaseLightningDamage
                    | PR203TrapLoopFields.WaitTimeToHideEachTrap,
                Assert.Single(f.Runtime.PR203RestoreMasks));
            Assert.Equal(0, f.Port.PR203TrapLoopOwnerCount);
            Assert.Null(f.Port.PR203TrapLoopOverride);
            Assert.Equal(1, f.Port.PendingRestorationCount);

            PrayerRuntimeReleaseResult again = f.Port.Release(f.Owner);
            Assert.False(again.HadBinding);
        }

        [Fact]
        public void DestroyedLoopOwnerObservedAtTheNativeApplyIsDiagnosedAndRemoved()
        {
            Fixture f = CreateFixture();
            FakePR203TrapLoop loop = f.Runtime.InstallPR203TrapLoop(f.Target);
            f.Port.Acquire(f.Owner, f.Target, Pr203, Tuning(numPulses: 2, baseLightningDamage: 20));
            Assert.True(f.Port.SynchronizePR203TrapLoop(loop));

            f.Runtime.DestroyPR203TrapLoop(loop);
            bool handled = f.Port.SynchronizePR203TrapLoop(loop);

            Assert.False(handled);
            Assert.Equal(0, f.Port.PR203TrapLoopOwnerCount);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR203", diagnostic);
            Assert.Contains(TrapLoopState, diagnostic);
            Assert.Contains("could not be kept active", diagnostic);
            Assert.Contains("destroyed, replaced, or unreachable", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.HadBinding);
            Assert.True(released.Restored);
            Assert.Single(f.Runtime.Diagnostics);
            Assert.Equal(1, f.Port.PendingRestorationCount);
        }

        [Fact]
        public void ANativeApplyWithAStaleNonLoopHandleIsIgnoredWithoutTouchingLiveOwners()
        {
            Fixture f = CreateFixture();
            FakePR203TrapLoop loop = f.Runtime.InstallPR203TrapLoop(f.Target);
            f.Port.Acquire(f.Owner, f.Target, Pr203, Tuning(numPulses: 2));
            Assert.True(f.Port.SynchronizePR203TrapLoop(loop));

            Assert.False(f.Port.SynchronizePR203TrapLoop(new object()));
            Assert.Equal(1, f.Port.PR203TrapLoopOwnerCount);
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.Equal(2, loop.NumPulses);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(3, loop.NumPulses);
        }

        [Fact]
        public void ANewLiveLoopAfterALostOwnerIsCapturedAndRestoredWhilePendingIsRetained()
        {
            Fixture f = CreateFixture();
            FakePR203TrapLoop lost = f.Runtime.InstallPR203TrapLoop(f.Target);
            f.Port.Acquire(f.Owner, f.Target, Pr203, Tuning(numPulses: 2, baseLightningDamage: 20));
            Assert.True(f.Port.SynchronizePR203TrapLoop(lost));
            f.Runtime.DestroyPR203TrapLoop(lost);
            Assert.False(f.Port.SynchronizePR203TrapLoop(lost));

            FakePR203TrapLoop replacement = f.Runtime.InstallPR203TrapLoop(
                f.Target,
                numPulses: 5,
                baseLightningDamage: 30);
            Assert.True(f.Port.SynchronizePR203TrapLoop(replacement));
            Assert.Equal(2, replacement.NumPulses);
            Assert.Equal(20, replacement.BaseLightningDamage);
            Assert.Equal(1, f.Port.PR203TrapLoopOwnerCount);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(5, replacement.NumPulses);
            Assert.Equal(30, replacement.BaseLightningDamage);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.Single(f.Runtime.Diagnostics);
        }

        [Fact]
        public void RecreatedPrayerTargetRestoresLiveLoopOwnersBeforeTheNextAcquire()
        {
            Fixture f = CreateFixture();
            FakePR203TrapLoop loop = f.Runtime.InstallPR203TrapLoop(f.Target);
            f.Port.Acquire(f.Owner, f.Target, Pr203, Tuning(numPulses: 2, baseLightningDamage: 20));
            Assert.True(f.Port.SynchronizePR203TrapLoop(loop));
            Assert.Equal(2, loop.NumPulses);

            f.Port.ForgetForRecreatedTarget(f.Owner);

            Assert.Equal(3, loop.NumPulses);
            Assert.Equal(10, loop.BaseLightningDamage);
            Assert.Equal(0.6f, loop.EffectTimeToPulsesRatio);
            Assert.Equal(0, f.Port.PR203TrapLoopOwnerCount);
            Assert.Null(f.Port.PR203TrapLoopOverride);
            Assert.Empty(f.Runtime.Diagnostics);

            var recreatedTarget = new FakeItemTarget(Pr203, true);
            PrayerRuntimeApplyResult reapplied = f.Port.Acquire(
                f.Owner,
                recreatedTarget,
                Pr203,
                Tuning(numPulses: 6, baseLightningDamage: 40));
            Assert.True(reapplied.Published);

            // The old loop belongs to the replaced Prayer target and is no longer adopted.
            Assert.False(f.Port.SynchronizePR203TrapLoop(loop));
            Assert.Equal(3, loop.NumPulses);
            Assert.Equal(0, f.Port.PR203TrapLoopOwnerCount);

            FakePR203TrapLoop recreatedLoop = f.Runtime.InstallPR203TrapLoop(recreatedTarget);
            Assert.True(f.Port.SynchronizePR203TrapLoop(recreatedLoop));
            Assert.Equal(6, recreatedLoop.NumPulses);
            Assert.Equal(40, recreatedLoop.BaseLightningDamage);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(3, recreatedLoop.NumPulses);
            Assert.Equal(10, recreatedLoop.BaseLightningDamage);
        }

        [Fact]
        public void ForgetForRecreatedTargetWithADestroyedLoopOwnerIsPendingWhileLiveOwnersRestore()
        {
            Fixture f = CreateFixture();
            FakePR203TrapLoop live = f.Runtime.InstallPR203TrapLoop(f.Target);
            FakePR203TrapLoop lost = f.Runtime.InstallPR203TrapLoop(f.Target);
            f.Port.Acquire(f.Owner, f.Target, Pr203, Tuning(numPulses: 2, baseLightningDamage: 20));
            Assert.True(f.Port.SynchronizePR203TrapLoop(live));
            Assert.True(f.Port.SynchronizePR203TrapLoop(lost));
            f.Runtime.DestroyPR203TrapLoop(lost);

            f.Port.ForgetForRecreatedTarget(f.Owner);

            Assert.Equal(3, live.NumPulses);
            Assert.Equal(10, live.BaseLightningDamage);
            Assert.Equal(0, f.Port.PR203TrapLoopOwnerCount);
            Assert.Null(f.Port.PR203TrapLoopOverride);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR203", diagnostic);
            Assert.Contains(TrapLoopState, diagnostic);
            Assert.Contains("could not be carried to a recreated Prayer target", diagnostic);
            Assert.Contains("one PR203 trap-loop owner", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);
        }

        [Fact]
        public void DestroyedPrayerTargetAtAcquireIsRejectedOrPendingAndRestoresLiveLoops()
        {
            Fixture dead = CreateFixture();
            dead.Target.Alive = false;

            PrayerRuntimeApplyResult rejected = dead.Port.Acquire(
                dead.Owner,
                dead.Target,
                Pr203,
                Tuning(numPulses: 2));

            Assert.True(rejected.Rejected);
            Assert.Null(dead.Port.PR203TrapLoopOverride);
            string rejectedDiagnostic = Assert.Single(dead.Runtime.Diagnostics);
            Assert.Contains("PR203", rejectedDiagnostic);
            Assert.Contains("the Prayer target is destroyed or unreachable", rejectedDiagnostic);

            Fixture f = CreateFixture();
            FakePR203TrapLoop loop = f.Runtime.InstallPR203TrapLoop(f.Target);
            f.Port.Acquire(f.Owner, f.Target, Pr203, Tuning(numPulses: 2, baseLightningDamage: 20));
            Assert.True(f.Port.SynchronizePR203TrapLoop(loop));
            f.Target.Alive = false;

            PrayerRuntimeApplyResult pending = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr203,
                Tuning(numPulses: 5));

            Assert.True(pending.RuntimePending);
            Assert.Equal(3, loop.NumPulses);
            Assert.Equal(10, loop.BaseLightningDamage);
            Assert.Equal(0, f.Port.PR203TrapLoopOwnerCount);
            Assert.Null(f.Port.PR203TrapLoopOverride);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR203", diagnostic);
            Assert.Contains("could not be kept active: the patched Prayer target is destroyed or replaced", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);
        }

        [Fact]
        public void ZeroOverridesStopPulsesWaitsAndNativeBaseDamage()
        {
            Fixture f = CreateFixture();
            f.Runtime.PrayerStrengthMultiplier = 2.5f;
            f.Runtime.PrayerDurationAddition = 5f;
            FakePR203TrapLoop loop = f.Runtime.InstallPR203TrapLoop(f.Target);
            f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr203,
                Tuning(
                    numPulses: 0,
                    waitTimeToShowEachTrap: 0f,
                    lightningChargeLapse: 0f,
                    waitTimeBetweenPulses: 0f,
                    waitTimeToHideEachTrap: 0f,
                    baseLightningDamage: 0,
                    effectTimeToPulsesRatio: 0f));

            Assert.True(f.Port.SynchronizePR203TrapLoop(loop));
            Assert.Equal(PR203TrapLoopFields.All, Assert.Single(f.Runtime.PR203WriteMasks));

            FakePR203Cast cast = loop.Cast();

            Assert.Equal(0, cast.RealNumPulses);
            Assert.Empty(cast.ChargeWaits);
            Assert.Empty(cast.BetweenPulseWaits);
            Assert.Equal(0f, cast.ShowPhaseWait);
            Assert.Equal(0f, cast.HidePhaseWait);
            Assert.Equal(0f, cast.TotalWaitSeconds);
            Assert.Equal(0f, cast.ScaledDamage);
            Assert.All(loop.Traps, trap => Assert.Equal(0f, trap.Damage));
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(PR203TrapLoopFields.All, Assert.Single(f.Runtime.PR203RestoreMasks));
            Assert.Equal(3, loop.NumPulses);
            Assert.Equal(1.2f, loop.WaitTimeBetweenPulses);
            Assert.Equal(10, loop.BaseLightningDamage);
            Assert.Equal(0.6f, loop.EffectTimeToPulsesRatio);
            Assert.Equal(1, loop.CastCount);
            Assert.All(loop.Traps, trap => Assert.Equal(0f, trap.Damage));
        }

        [Fact]
        public void RawBaseLightningDamageDrivesPrayerStrengthScaledDamageOnEveryTrap()
        {
            Fixture f = CreateFixture();
            FakePR203TrapLoop loop = f.Runtime.InstallPR203TrapLoop(f.Target, baseLightningDamage: 10);
            Assert.Equal(7, loop.NumTraps);
            Assert.Equal(7, loop.Traps.Count);

            f.Runtime.PrayerStrengthMultiplier = 1f;
            FakePR203Cast nativeCast = loop.Cast();
            Assert.Equal(10f, nativeCast.ScaledDamage);
            Assert.All(loop.Traps, trap => Assert.Equal(10f, trap.Damage));

            f.Runtime.PrayerStrengthMultiplier = 2.5f;
            f.Runtime.PrayerDurationAddition = 5f;
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr203,
                Tuning(baseLightningDamage: 20)).Published);
            Assert.True(f.Port.SynchronizePR203TrapLoop(loop));

            // The raw base value is written, never a pre-scaled value.
            Assert.Equal(20, loop.BaseLightningDamage);
            Assert.Equal(20, f.Port.PR203TrapLoopOverride!.BaseLightningDamage);
            Assert.Equal(2.5f, f.Runtime.PrayerStrengthMultiplier);
            Assert.Equal(5f, f.Runtime.PrayerDurationAddition);

            FakePR203Cast tunedCast = loop.Cast();

            Assert.Equal(20, tunedCast.BaseLightningDamage);
            Assert.Equal(2.5f, tunedCast.PrayerStrengthMultiplier);
            Assert.Equal(50f, tunedCast.ScaledDamage);
            Assert.Equal(7, tunedCast.DamagePerTrap.Length);
            Assert.All(tunedCast.DamagePerTrap, damage => Assert.Equal(50f, damage));
            Assert.All(loop.Traps, trap => Assert.Equal(50f, trap.Damage));
            Assert.Equal(2.5f, f.Runtime.PrayerStrengthMultiplier);
            Assert.Equal(5f, f.Runtime.PrayerDurationAddition);

            // Restoring an input never rewrites damage already dealt to the native traps; the
            // next native apply uses the restored raw base with the untouched Prayer strength.
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(10, loop.BaseLightningDamage);
            Assert.All(loop.Traps, trap => Assert.Equal(50f, trap.Damage));
            Assert.Equal(2, loop.CastCount);
            Assert.All(tunedCast.DamagePerTrap, damage => Assert.Equal(50f, damage));

            FakePR203Cast afterRelease = loop.Cast();
            Assert.Equal(3, loop.CastCount);
            Assert.Equal(25f, afterRelease.ScaledDamage);
            Assert.All(loop.Traps, trap => Assert.Equal(25f, trap.Damage));
            Assert.Equal(2.5f, f.Runtime.PrayerStrengthMultiplier);
        }

        [Fact]
        public void NativeStrengthAndDurationAttributesDriveTheUnpatchedSchedule()
        {
            Fixture f = CreateFixture();
            f.Runtime.PrayerStrengthMultiplier = 2.5f;
            f.Runtime.PrayerDurationAddition = 5f;
            FakePR203TrapLoop loop = f.Runtime.InstallPR203TrapLoop(f.Target);

            FakePR203Cast cast = loop.Cast();

            Assert.Equal(25f, cast.ScaledDamage);
            Assert.Equal(3, cast.NumPulses);
            Assert.Equal(5f, cast.PrayerDurationAddition);
            Assert.Equal(0.6f, cast.EffectTimeToPulsesRatio);
            Assert.Equal(6, cast.RealNumPulses);
            Assert.Equal(7, cast.NumTraps);
            Assert.Equal(0.7f, cast.ShowPhaseWait, 4);
            Assert.Equal(6, cast.ChargeWaits.Count);
            Assert.All(cast.ChargeWaits, wait => Assert.Equal(0.35f, wait, 4));
            Assert.Equal(5, cast.BetweenPulseWaits.Count);
            Assert.All(cast.BetweenPulseWaits, wait => Assert.Equal(1.2f, wait, 4));
            Assert.Equal(0.7f, cast.HidePhaseWait, 4);
            Assert.Equal(9.5f, cast.TotalWaitSeconds, 3);
        }

        [Fact]
        public void TunedPhaseTimingsAndCoefficientChangeOnlyTheNativeSchedule()
        {
            Fixture f = CreateFixture();
            f.Runtime.PrayerStrengthMultiplier = 2.5f;
            f.Runtime.PrayerDurationAddition = 5f;
            FakePR203TrapLoop loop = f.Runtime.InstallPR203TrapLoop(f.Target);
            f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr203,
                Tuning(
                    numPulses: 2,
                    waitTimeToShowEachTrap: 0.2f,
                    lightningChargeLapse: 0.1f,
                    waitTimeBetweenPulses: 0.5f,
                    waitTimeToHideEachTrap: 0.3f,
                    baseLightningDamage: 20,
                    effectTimeToPulsesRatio: 1.2f));
            Assert.True(f.Port.SynchronizePR203TrapLoop(loop));

            FakePR203Cast cast = loop.Cast();

            // Native formula: NumPulses + (int)(coefficient * PrayerDurationAddition.Final),
            // applied only while the untouched native addition is positive.
            Assert.Equal(2, cast.NumPulses);
            Assert.Equal(1.2f, cast.EffectTimeToPulsesRatio);
            Assert.Equal(5f, cast.PrayerDurationAddition);
            Assert.Equal(8, cast.RealNumPulses);
            Assert.Equal(7, cast.NumTraps);
            Assert.Equal(7, loop.NumTraps);
            Assert.Equal(0.2f, cast.ShowEachTrapWait);
            Assert.Equal(1.4f, cast.ShowPhaseWait, 4);
            Assert.Equal(8, cast.ChargeWaits.Count);
            Assert.All(cast.ChargeWaits, wait => Assert.Equal(0.7f, wait, 4));
            Assert.Equal(7, cast.BetweenPulseWaits.Count);
            Assert.All(cast.BetweenPulseWaits, wait => Assert.Equal(0.5f, wait, 4));
            Assert.Equal(0.3f, cast.HideEachTrapWait);
            Assert.Equal(2.1f, cast.HidePhaseWait, 4);
            Assert.Equal(12.6f, cast.TotalWaitSeconds, 3);
            Assert.Equal(50f, cast.ScaledDamage);
            Assert.All(loop.Traps, trap => Assert.Equal(50f, trap.Damage));

            // Global attributes are read natively by the loop and are never rewritten by tuning.
            Assert.Equal(2.5f, f.Runtime.PrayerStrengthMultiplier);
            Assert.Equal(5f, f.Runtime.PrayerDurationAddition);
            Assert.Equal(1, loop.CastCount);
        }

        [Fact]
        public void DurationDrivenPulsesAreAddedOnlyUnderTheNativePositiveAdditionCondition()
        {
            Fixture f = CreateFixture();
            FakePR203TrapLoop loop = f.Runtime.InstallPR203TrapLoop(f.Target);
            f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr203,
                Tuning(numPulses: 4, effectTimeToPulsesRatio: 1.5f));
            Assert.True(f.Port.SynchronizePR203TrapLoop(loop));
            Assert.Equal(4, loop.NumPulses);
            Assert.Equal(1.5f, loop.EffectTimeToPulsesRatio);

            f.Runtime.PrayerDurationAddition = 0f;
            FakePR203Cast zeroAddition = loop.Cast();
            Assert.Equal(0f, zeroAddition.PrayerDurationAddition);
            Assert.Equal(4, zeroAddition.RealNumPulses);
            Assert.Equal(4, zeroAddition.ChargeWaits.Count);
            Assert.Equal(3, zeroAddition.BetweenPulseWaits.Count);

            f.Runtime.PrayerDurationAddition = -5f;
            FakePR203Cast negativeAddition = loop.Cast();
            Assert.Equal(-5f, negativeAddition.PrayerDurationAddition);
            Assert.Equal(4, negativeAddition.RealNumPulses);
            Assert.Equal(4, negativeAddition.ChargeWaits.Count);
            Assert.Equal(3, negativeAddition.BetweenPulseWaits.Count);

            f.Runtime.PrayerDurationAddition = 1f;
            FakePR203Cast truncatedAddition = loop.Cast();
            Assert.Equal(1f, truncatedAddition.PrayerDurationAddition);
            Assert.Equal(5, truncatedAddition.RealNumPulses);
            Assert.Equal(5, truncatedAddition.ChargeWaits.Count);
            Assert.Equal(4, truncatedAddition.BetweenPulseWaits.Count);

            f.Runtime.PrayerDurationAddition = 5f;
            FakePR203Cast positiveAddition = loop.Cast();
            Assert.Equal(5f, positiveAddition.PrayerDurationAddition);
            Assert.Equal(11, positiveAddition.RealNumPulses);
            Assert.Equal(11, positiveAddition.ChargeWaits.Count);
            Assert.Equal(10, positiveAddition.BetweenPulseWaits.Count);
            Assert.Equal(5f, f.Runtime.PrayerDurationAddition);
            Assert.Equal(1.5f, loop.EffectTimeToPulsesRatio);
            Assert.Equal(7, loop.NumTraps);
            Assert.Equal(4, loop.CastCount);
        }

        [Fact]
        public void AlreadyRunningNativeCastIsNotReplayedByChangedOrReleasedTuning()
        {
            Fixture f = CreateFixture();
            f.Runtime.PrayerStrengthMultiplier = 2.5f;
            f.Runtime.PrayerDurationAddition = 5f;
            FakePR203TrapLoop loop = f.Runtime.InstallPR203TrapLoop(f.Target);
            f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr203,
                Tuning(
                    numPulses: 2,
                    waitTimeToShowEachTrap: 0.2f,
                    lightningChargeLapse: 0.1f,
                    waitTimeBetweenPulses: 0.5f,
                    waitTimeToHideEachTrap: 0.3f,
                    baseLightningDamage: 20,
                    effectTimeToPulsesRatio: 1.2f));
            Assert.True(f.Port.SynchronizePR203TrapLoop(loop));

            FakePR203Cast running = loop.Cast();
            Assert.Equal(1, loop.CastCount);
            Assert.Equal(8, running.RealNumPulses);
            Assert.Equal(12.6f, running.TotalWaitSeconds, 3);
            Assert.All(running.DamagePerTrap, damage => Assert.Equal(50f, damage));

            // Publishing different values does not touch the live loop or the running cast.
            PrayerRuntimeApplyResult changed = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr203,
                Tuning(
                    numPulses: 1,
                    waitTimeToShowEachTrap: 0.05f,
                    lightningChargeLapse: 0.02f,
                    waitTimeBetweenPulses: 0.1f,
                    waitTimeToHideEachTrap: 0.05f,
                    baseLightningDamage: 4,
                    effectTimeToPulsesRatio: 0.25f));
            Assert.True(changed.Published);
            Assert.Equal(1, loop.CastCount);
            Assert.Equal(2, loop.NumPulses);
            Assert.Equal(20, loop.BaseLightningDamage);
            Assert.Equal(1.2f, loop.EffectTimeToPulsesRatio);
            Assert.Equal(1, f.Runtime.PR203ReadCount);
            Assert.Equal(1, f.Runtime.PR203WriteMasks.Count);
            Assert.Equal(8, running.RealNumPulses);
            Assert.Equal(12.6f, running.TotalWaitSeconds, 3);
            Assert.All(running.DamagePerTrap, damage => Assert.Equal(50f, damage));
            Assert.All(loop.Traps, trap => Assert.Equal(50f, trap.Damage));

            // Release restores the native inputs immediately but still never replays the cast.
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(1, loop.CastCount);
            Assert.Equal(3, loop.NumPulses);
            Assert.Equal(10, loop.BaseLightningDamage);
            Assert.Equal(0.6f, loop.EffectTimeToPulsesRatio);
            Assert.Equal(8, running.RealNumPulses);
            Assert.Equal(12.6f, running.TotalWaitSeconds, 3);
            Assert.All(running.DamagePerTrap, damage => Assert.Equal(50f, damage));
            Assert.All(loop.Traps, trap => Assert.Equal(50f, trap.Damage));
            Assert.Equal(5f, f.Runtime.PrayerDurationAddition);

            // Only the next native apply starts new work, using the restored native inputs.
            Assert.False(f.Port.SynchronizePR203TrapLoop(loop));
            FakePR203Cast nextNative = loop.Cast();
            Assert.Equal(2, loop.CastCount);
            Assert.Equal(6, nextNative.RealNumPulses);
            Assert.Equal(9.5f, nextNative.TotalWaitSeconds, 3);
            Assert.All(nextNative.DamagePerTrap, damage => Assert.Equal(25f, damage));
            Assert.All(loop.Traps, trap => Assert.Equal(25f, trap.Damage));
            Assert.Equal(8, running.RealNumPulses);
            Assert.Equal(12.6f, running.TotalWaitSeconds, 3);
            Assert.All(running.DamagePerTrap, damage => Assert.Equal(50f, damage));
        }

        private static Fixture CreateFixture(string nativeId = Pr203, bool isPrayer = true)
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
            int? numPulses = null,
            float? waitTimeToShowEachTrap = null,
            float? lightningChargeLapse = null,
            float? waitTimeBetweenPulses = null,
            float? waitTimeToHideEachTrap = null,
            int? baseLightningDamage = null,
            float? effectTimeToPulsesRatio = null)
        {
            return new PrayerRuntimeTuning
            {
                pr203 = new PR203PrayerRuntimeTuning
                {
                    numPulses = numPulses,
                    waitTimeToShowEachTrap = waitTimeToShowEachTrap,
                    lightningChargeLapse = lightningChargeLapse,
                    waitTimeBetweenPulses = waitTimeBetweenPulses,
                    waitTimeToHideEachTrap = waitTimeToHideEachTrap,
                    baseLightningDamage = baseLightningDamage,
                    effectTimeToPulsesRatio = effectTimeToPulsesRatio,
                },
            };
        }

        private static PrayerRuntimeTuning TuningForIntegerField(string field, int value)
        {
            switch (field)
            {
                case "numPulses":
                    return Tuning(numPulses: value);
                case "baseLightningDamage":
                    return Tuning(baseLightningDamage: value);
                default:
                    throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown PR203 integer field.");
            }
        }

        private static PrayerRuntimeTuning TuningForFloatField(string field, float value)
        {
            switch (field)
            {
                case "waitTimeToShowEachTrap":
                    return Tuning(waitTimeToShowEachTrap: value);
                case "lightningChargeLapse":
                    return Tuning(lightningChargeLapse: value);
                case "waitTimeBetweenPulses":
                    return Tuning(waitTimeBetweenPulses: value);
                case "waitTimeToHideEachTrap":
                    return Tuning(waitTimeToHideEachTrap: value);
                case "effectTimeToPulsesRatio":
                    return Tuning(effectTimeToPulsesRatio: value);
                default:
                    throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown PR203 floating field.");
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
    }
}
