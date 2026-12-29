using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Linq;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers PR08's reusable generated-owner binding: typed nullable tuning, non-PR08 owner
    /// rejection, identity-keyed multiple live instances, capture-before-write, next read/spawn
    /// application, isolation, restore, idempotence, conflicts, recreation and lost owners.
    /// </summary>
    public sealed class PR08GeneratedOwnerBindingTests
    {
        private const string Pr08 = "PR08";
        private const string ShieldState =
            "shield-system radius, frequency, follow speed and deploy time, and generated shield-child Strength values in native child order";

        [Fact]
        public void PR08TuningSerializesOnlySuppliedNullableFieldsWithoutPerChildStrengthWhenOmitted()
        {
            PrayerRuntimeTuning full = Tuning(2.5f, 1.25f, 9f, 0.75f);
            string json = Serialize(new InventoryItemData(Pr08) { runtimeTuning = full });
            JObject root = JObject.Parse(json);
            JToken section = root["runtimeTuning"]!["pr08"]!;

            Assert.Equal(2.5f, section.Value<float>("radius"));
            Assert.Equal(1.25f, section.Value<float>("frequency"));
            Assert.Equal(9f, section.Value<float>("followSpeed"));
            Assert.Equal(0.75f, section.Value<float>("deployTime"));
            Assert.Null(section["strength"]);
            Assert.Null(section["shieldStrength"]);

            InventoryItemData readBack = ReadBack(json);
            PR08PrayerRuntimeTuning pr08 = readBack.runtimeTuning!.pr08!;
            Assert.Equal(2.5f, pr08.radius);
            Assert.Equal(1.25f, pr08.frequency);
            Assert.Equal(9f, pr08.followSpeed);
            Assert.Equal(0.75f, pr08.deployTime);
        }

        [Fact]
        public void OmittedPR08FieldsAreNotSerializedAndExplicitZeroIsAnOverride()
        {
            string partialJson = Serialize(new InventoryItemData(Pr08)
            {
                runtimeTuning = Tuning(radius: 3.5f),
            });
            JObject partialRoot = JObject.Parse(partialJson);
            JToken partial = partialRoot["runtimeTuning"]!["pr08"]!;

            Assert.NotNull(partial["radius"]);
            Assert.Null(partial["frequency"]);
            Assert.Null(partial["followSpeed"]);
            Assert.Null(partial["deployTime"]);

            InventoryItemData partialRead = ReadBack(partialJson);
            PR08PrayerRuntimeTuning partialTuning = partialRead.runtimeTuning!.pr08!;
            Assert.Equal(3.5f, partialTuning.radius);
            Assert.Null(partialTuning.frequency);
            Assert.Null(partialTuning.followSpeed);
            Assert.Null(partialTuning.deployTime);

            string zeroJson = Serialize(new InventoryItemData(Pr08)
            {
                runtimeTuning = Tuning(radius: 0f),
            });
            JToken zeroSection = JObject.Parse(zeroJson)["runtimeTuning"]!["pr08"]!;
            Assert.NotNull(zeroSection["radius"]);
            Assert.Equal(0f, zeroSection.Value<float>("radius"));
        }

        [Fact]
        public void PR08SectionOnAnotherPrayerIsRejectedWithoutPublishingOrWriting()
        {
            Fixture f = CreateFixture(nativeId: "PR04");

            PrayerRuntimeApplyResult result = f.Port.Acquire(
                f.Owner,
                f.Target,
                "PR04",
                Tuning(4f, 4f, 4f, 4f));

            Assert.True(result.Rejected);
            Assert.False(result.Published);
            Assert.Null(f.Port.PR08ShieldSystemOverride);
            Assert.Empty(f.Runtime.Calls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR04", diagnostic);
            Assert.Contains("PR08", diagnostic);
            Assert.Contains(ShieldState, diagnostic);
            Assert.Contains("owned only by native Prayer", diagnostic);
            Assert.Contains("never remapped", diagnostic);
        }

        [Fact]
        public void PR08SectionOnANonPrayerIsRejectedWithANonRemappedOwnerDiagnostic()
        {
            Fixture f = CreateFixture(nativeId: "RB01", isPrayer: false);

            PrayerRuntimeApplyResult result = f.Port.Acquire(
                f.Owner,
                f.Target,
                "RB01",
                Tuning(4f, 4f, 4f, 4f));

            Assert.True(result.Rejected);
            Assert.False(result.Published);
            Assert.Null(f.Port.PR08ShieldSystemOverride);
            Assert.Empty(f.Runtime.Calls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("RB01", diagnostic);
            Assert.Contains("runtime tuning is valid only on a native Prayer", diagnostic);
        }

        [Fact]
        public void UnknownPR08StrengthAliasIsRejectedAndNotRemapped()
        {
            const string json =
                "{\"itemId\":\"PR08\",\"runtimeTuning\":{\"pr08\":{\"shieldStrengths\":[24,30]}}}";
            InventoryItemData data = ReadBack(json);
            Fixture f = CreateFixture();

            PrayerRuntimeApplyResult result = f.Port.Acquire(
                f.Owner,
                f.Target,
                data.itemId,
                data.runtimeTuning);

            Assert.True(result.Rejected);
            Assert.Null(f.Port.PR08ShieldSystemOverride);
            Assert.Empty(f.Runtime.Calls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR08", diagnostic);
            Assert.Contains("unsupported PR08 runtime tuning field(s) `shieldStrengths`", diagnostic);
            Assert.Contains("never remapped", diagnostic);
        }

        [Fact]
        public void InvalidPR08InputsAreRejectedWithoutPublishingOrWriting()
        {
            foreach (float invalid in new[] { -0.001f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                foreach (string field in new[] { "radius", "frequency", "followSpeed", "deployTime" })
                {
                    Fixture f = CreateFixture();
                    PrayerRuntimeTuning tuning = TuningForField(field, invalid);

                    PrayerRuntimeApplyResult result = f.Port.Acquire(
                        f.Owner,
                        f.Target,
                        Pr08,
                        tuning);

                    Assert.True(result.Rejected);
                    Assert.False(result.Published);
                    Assert.Null(f.Port.PR08ShieldSystemOverride);
                    Assert.Equal(0, f.Port.PR08ShieldSystemOwnerCount);
                    Assert.Empty(f.Runtime.Calls);
                    string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                    Assert.Contains("PR08", diagnostic);
                    Assert.Contains(ShieldState, diagnostic);
                    Assert.Contains(field, diagnostic);
                    Assert.Contains("must be a finite, non-negative number", diagnostic);
                }
            }
        }

        [Fact]
        public void ShieldStrengthSerializesNativeOrderWithPartialAndExplicitZeroSlots()
        {
            string fullJson = Serialize(new InventoryItemData(Pr08)
            {
                runtimeTuning = Tuning(firstShieldStrength: 30f, secondShieldStrength: 24f),
            });
            JArray full = Assert.IsType<JArray>(
                JObject.Parse(fullJson)["runtimeTuning"]!["pr08"]!["shieldStrength"]);
            Assert.Equal(new[] { 30f, 24f }, full.Values<float>().ToArray());

            InventoryItemData fullRead = ReadBack(fullJson);
            Assert.Equal(30f, fullRead.runtimeTuning!.pr08!.shieldStrength.first);
            Assert.Equal(24f, fullRead.runtimeTuning.pr08.shieldStrength.second);

            string zeroJson = Serialize(new InventoryItemData(Pr08)
            {
                runtimeTuning = Tuning(firstShieldStrength: 0f, secondShieldStrength: 0f),
            });
            JArray zero = (JArray)JObject.Parse(zeroJson)["runtimeTuning"]!["pr08"]!["shieldStrength"]!;
            Assert.Equal(JTokenType.Float, zero[0].Type);
            Assert.Equal(JTokenType.Float, zero[1].Type);
            Assert.Equal(0f, zero[0].Value<float>());
            Assert.Equal(0f, zero[1].Value<float>());

            string firstOnlyJson = Serialize(new InventoryItemData(Pr08)
            {
                runtimeTuning = Tuning(firstShieldStrength: 24f),
            });
            JArray firstOnly = (JArray)JObject.Parse(firstOnlyJson)["runtimeTuning"]!["pr08"]!["shieldStrength"]!;
            Assert.Equal(24f, firstOnly[0].Value<float>());
            Assert.Equal(JTokenType.Null, firstOnly[1].Type);

            string secondOnlyJson = Serialize(new InventoryItemData(Pr08)
            {
                runtimeTuning = Tuning(secondShieldStrength: 30f),
            });
            JArray secondOnly = (JArray)JObject.Parse(secondOnlyJson)["runtimeTuning"]!["pr08"]!["shieldStrength"]!;
            Assert.Equal(JTokenType.Null, secondOnly[0].Type);
            Assert.Equal(30f, secondOnly[1].Value<float>());
            InventoryItemData secondOnlyRead = ReadBack(secondOnlyJson);
            Assert.Null(secondOnlyRead.runtimeTuning!.pr08!.shieldStrength.first);
            Assert.Equal(30f, secondOnlyRead.runtimeTuning.pr08.shieldStrength.second);

            string omittedJson = Serialize(new InventoryItemData(Pr08)
            {
                runtimeTuning = Tuning(radius: 3f),
            });
            Assert.Null(JObject.Parse(omittedJson)["runtimeTuning"]!["pr08"]!["shieldStrength"]);

            string emptySlotsJson = Serialize(new InventoryItemData(Pr08)
            {
                runtimeTuning = Tuning(includeShieldStrength: true),
            });
            JArray emptySlots = (JArray)JObject.Parse(emptySlotsJson)["runtimeTuning"]!["pr08"]!["shieldStrength"]!;
            Assert.Equal(2, emptySlots.Count);
            Assert.All(emptySlots, token => Assert.Equal(JTokenType.Null, token.Type));
            InventoryItemData emptySlotsRead = ReadBack(emptySlotsJson);
            Assert.NotNull(emptySlotsRead.runtimeTuning!.pr08!.shieldStrength);
            Assert.Null(emptySlotsRead.runtimeTuning.pr08.shieldStrength.first);
            Assert.Null(emptySlotsRead.runtimeTuning.pr08.shieldStrength.second);
        }

        [Fact]
        public void InvalidShieldStrengthShapesAreRetainedForConcreteRejectionAndNeverRemapped()
        {
            foreach (string value in new[]
            {
                "18",
                "[]",
                "[18]",
                "[18,30,42]",
                "{}",
                "{\"first\":18,\"second\":30}",
                "\"18\"",
                "[18,\"30\"]",
                "[18,true]",
                "[18,{}]",
                "[[18],30]",
            })
            {
                string json =
                    "{\"itemId\":\"PR08\",\"runtimeTuning\":{\"pr08\":{\"shieldStrength\":" +
                    value + "}}}";
                InventoryItemData data = ReadBack(json);
                Assert.NotNull(data.runtimeTuning!.pr08!.shieldStrength);
                Assert.False(data.runtimeTuning.pr08.shieldStrength.IsShapeValid);
                Fixture f = CreateFixture();

                PrayerRuntimeApplyResult result = f.Port.Acquire(
                    f.Owner,
                    f.Target,
                    data.itemId,
                    data.runtimeTuning);

                Assert.True(result.Rejected);
                Assert.False(result.Published);
                Assert.Null(f.Port.PR08ShieldSystemOverride);
                Assert.Empty(f.Runtime.Calls);
                string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                Assert.Contains("PR08", diagnostic);
                Assert.Contains(ShieldState, diagnostic);
                Assert.Contains("`shieldStrength`", diagnostic);
                Assert.Contains("exactly two slots", diagnostic);
                Assert.Contains("native shield-child order", diagnostic);
                Assert.Contains("number or null", diagnostic);

                Assert.Throws<JsonSerializationException>(() => Serialize(data));
            }
        }

        [Fact]
        public void InvalidShieldStrengthSlotValuesUseSlotSpecificDiagnosticsAndRejectWholePublication()
        {
            foreach (float invalid in new[] { -0.001f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                foreach (string slot in new[] { "first", "second" })
                {
                    Fixture f = CreateFixture();
                    PrayerRuntimeTuning tuning = slot == "first"
                        ? Tuning(firstShieldStrength: invalid, secondShieldStrength: 30f)
                        : Tuning(firstShieldStrength: 24f, secondShieldStrength: invalid);

                    PrayerRuntimeApplyResult result = f.Port.Acquire(
                        f.Owner,
                        f.Target,
                        Pr08,
                        tuning);

                    Assert.True(result.Rejected);
                    Assert.False(result.Published);
                    Assert.Null(f.Port.PR08ShieldSystemOverride);
                    Assert.Equal(0, f.Port.PR08ShieldSystemOwnerCount);
                    Assert.Empty(f.Runtime.Calls);
                    string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                    Assert.Contains("PR08", diagnostic);
                    Assert.Contains(ShieldState, diagnostic);
                    Assert.Contains(slot == "first" ? "`shieldStrength[0]`" : "`shieldStrength[1]`", diagnostic);
                    Assert.Contains("must be a finite, non-negative number", diagnostic);
                }
            }

            const string negativeJson =
                "{\"itemId\":\"PR08\",\"runtimeTuning\":{\"pr08\":{\"shieldStrength\":[24,-1]}}}";
            InventoryItemData data = ReadBack(negativeJson);
            Fixture jsonFixture = CreateFixture();
            PrayerRuntimeApplyResult jsonResult = jsonFixture.Port.Acquire(
                jsonFixture.Owner,
                jsonFixture.Target,
                data.itemId,
                data.runtimeTuning);
            Assert.True(jsonResult.Rejected);
            Assert.Null(jsonFixture.Port.PR08ShieldSystemOverride);
            Assert.Contains("`shieldStrength[1]`", Assert.Single(jsonFixture.Runtime.Diagnostics));
        }

        [Fact]
        public void ShieldStrengthOwnedByAnotherPrayerOrNonPrayerIsRejectedWithoutPublishingOrWriting()
        {
            foreach (bool prayerOwner in new[] { true, false })
            {
                Fixture f = CreateFixture(nativeId: prayerOwner ? "PR04" : "RB01", isPrayer: prayerOwner);
                PrayerRuntimeApplyResult result = f.Port.Acquire(
                    f.Owner,
                    f.Target,
                    prayerOwner ? "PR04" : "RB01",
                    Tuning(firstShieldStrength: 24f, secondShieldStrength: 30f));

                Assert.True(result.Rejected);
                Assert.False(result.Published);
                Assert.Null(f.Port.PR08ShieldSystemOverride);
                Assert.Empty(f.Runtime.Calls);
                string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                if (prayerOwner)
                {
                    Assert.Contains("PR08", diagnostic);
                    Assert.Contains("PR04", diagnostic);
                    Assert.Contains("owned only by native Prayer", diagnostic);
                    Assert.Contains("never remapped", diagnostic);
                }
                else
                {
                    Assert.Contains("runtime tuning is valid only on a native Prayer", diagnostic);
                }
            }
        }

        [Fact]
        public void AcquirePublishesWithoutImmediateWriteAndSpawnCapturesBeforeApplyingAllInputs()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem shield = f.Runtime.InstallPR08ShieldSystem();

            PrayerRuntimeApplyResult acquired = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(4f, 1.25f, 9f, 0.75f));

            Assert.True(acquired.Published);
            Assert.True(f.Port.PR08ShieldSystemOverride != null);
            Assert.Equal(0, f.Port.PR08ShieldSystemOwnerCount);
            Assert.Empty(f.Runtime.Calls);

            bool handled = f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All);

            Assert.True(handled);
            Assert.Equal(4f, shield.Radius);
            Assert.Equal(1.25f, shield.Frequency);
            Assert.Equal(9f, shield.FollowSpeed);
            Assert.Equal(0.75f, shield.DeployTime);
            Assert.Equal(1, f.Runtime.PR08ReadCount);
            Assert.Equal(PR08ShieldSystemFields.SystemFields, Assert.Single(f.Runtime.PR08WriteMasks));
            Assert.Equal(1, f.Port.PR08ShieldSystemOwnerCount);
            Assert.Equal("read-pr08:2:2:3:5", f.Runtime.RouteCalls[0]);
        }

        [Fact]
        public void LateUpdateAppliesOnlyFollowSpeedUntilTheNextNativeSpawnReadsTheOtherInputs()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem shield = f.Runtime.InstallPR08ShieldSystem();
            f.Port.Acquire(f.Owner, f.Target, Pr08, Tuning(4f, 1.25f, 9f, 0.75f));

            bool readHandled = f.Port.SynchronizePR08ShieldSystem(
                shield,
                PR08ShieldSystemFields.FollowSpeed);

            Assert.True(readHandled);
            Assert.Equal(9f, shield.FollowSpeed);
            Assert.Equal(2f, shield.Radius);
            Assert.Equal(2f, shield.Frequency);
            Assert.Equal(5f, shield.DeployTime);
            Assert.Equal(
                PR08ShieldSystemFields.FollowSpeed,
                Assert.Single(f.Runtime.PR08WriteMasks));

            bool spawnHandled = f.Port.SynchronizePR08ShieldSystem(
                shield,
                PR08ShieldSystemFields.All);

            Assert.True(spawnHandled);
            Assert.Equal(4f, shield.Radius);
            Assert.Equal(1.25f, shield.Frequency);
            Assert.Equal(9f, shield.FollowSpeed);
            Assert.Equal(0.75f, shield.DeployTime);
            Assert.Equal(
                PR08ShieldSystemFields.Radius
                    | PR08ShieldSystemFields.Frequency
                    | PR08ShieldSystemFields.DeployTime,
                f.Runtime.PR08WriteMasks[1]);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.Restored);
            Assert.Equal(2f, shield.Radius);
            Assert.Equal(2f, shield.Frequency);
            Assert.Equal(3f, shield.FollowSpeed);
            Assert.Equal(5f, shield.DeployTime);
            Assert.Equal(PR08ShieldSystemFields.SystemFields, Assert.Single(f.Runtime.PR08RestoreMasks));
            Assert.Equal(0, f.Port.PR08ShieldSystemOwnerCount);
            Assert.Null(f.Port.PR08ShieldSystemOverride);
        }

        [Fact]
        public void MultipleLiveInstancesAreCapturedAndRestoredIndependentlyByIdentity()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem first = f.Runtime.InstallPR08ShieldSystem(2f, 2f, 3f, 5f);
            FakePR08ShieldSystem second = f.Runtime.InstallPR08ShieldSystem(1f, 1f, 1f, 1f);
            f.Port.Acquire(f.Owner, f.Target, Pr08, Tuning(4f, 4f, 4f, 4f));

            Assert.True(f.Port.SynchronizePR08ShieldSystem(first, PR08ShieldSystemFields.All));
            Assert.True(f.Port.SynchronizePR08ShieldSystem(second, PR08ShieldSystemFields.All));

            Assert.Equal(4f, first.Radius);
            Assert.Equal(4f, second.Radius);
            Assert.Equal(2, f.Runtime.PR08ReadCount);
            Assert.Equal(2, f.Port.PR08ShieldSystemOwnerCount);
            Assert.Equal(2, f.Runtime.PR08WriteMasks.Count);

            // The same reference is already captured and applied: another native hook is a no-op.
            Assert.True(f.Port.SynchronizePR08ShieldSystem(first, PR08ShieldSystemFields.All));
            Assert.Equal(2, f.Runtime.PR08ReadCount);
            Assert.Equal(2, f.Runtime.PR08WriteMasks.Count);

            // An object that is not a captured live PR08 owner is ignored without a diagnostic.
            Assert.False(f.Port.SynchronizePR08ShieldSystem(new object(), PR08ShieldSystemFields.All));
            Assert.Empty(f.Runtime.Diagnostics);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.Restored);
            Assert.Equal(2f, first.Radius);
            Assert.Equal(2f, first.Frequency);
            Assert.Equal(3f, first.FollowSpeed);
            Assert.Equal(5f, first.DeployTime);
            Assert.Equal(1f, second.Radius);
            Assert.Equal(1f, second.Frequency);
            Assert.Equal(1f, second.FollowSpeed);
            Assert.Equal(1f, second.DeployTime);
            Assert.Equal(2, f.Runtime.PR08RestoreMasks.Count);
            Assert.Equal(0, f.Port.PR08ShieldSystemOwnerCount);
        }

        [Fact]
        public void UnpatchedAndOtherPrayerHooksRemainNative()
        {
            Fixture noBinding = CreateFixture();
            FakePR08ShieldSystem shield = noBinding.Runtime.InstallPR08ShieldSystem();

            Assert.False(noBinding.Port.SynchronizePR08ShieldSystem(
                shield,
                PR08ShieldSystemFields.All));
            Assert.Equal(2f, shield.Radius);
            Assert.Equal(2f, shield.Frequency);
            Assert.Equal(3f, shield.FollowSpeed);
            Assert.Equal(5f, shield.DeployTime);
            Assert.Equal(0, noBinding.Runtime.PR08ReadCount);
            Assert.Empty(noBinding.Runtime.PR08WriteMasks);
            Assert.Empty(noBinding.Runtime.Diagnostics);

            Fixture wrongPrayer = CreateFixture(nativeId: "PR04");
            PrayerRuntimeApplyResult rejected = wrongPrayer.Port.Acquire(
                wrongPrayer.Owner,
                wrongPrayer.Target,
                "PR04",
                Tuning(4f, 4f, 4f, 4f));
            Assert.True(rejected.Rejected);

            FakePR08ShieldSystem wrongShield = wrongPrayer.Runtime.InstallPR08ShieldSystem();
            Assert.False(wrongPrayer.Port.SynchronizePR08ShieldSystem(
                wrongShield,
                PR08ShieldSystemFields.All));
            Assert.Equal(2f, wrongShield.Radius);
            Assert.Empty(wrongPrayer.Runtime.PR08WriteMasks);
        }

        [Fact]
        public void RepeatedAcquireIsIdempotentUpdatesWaitForNextHookAndRevertStopsInjection()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem shield = f.Runtime.InstallPR08ShieldSystem();
            f.Port.Acquire(f.Owner, f.Target, Pr08, Tuning(4f, 1.25f, 9f, 0.75f));
            f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All);
            int writesAfterSpawn = f.Runtime.PR08WriteMasks.Count;

            PrayerRuntimeApplyResult repeated = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(4f, 1.25f, 9f, 0.75f));
            Assert.True(repeated.AlreadyApplied);
            Assert.Equal(writesAfterSpawn, f.Runtime.PR08WriteMasks.Count);

            PrayerRuntimeApplyResult updated = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(7f, 1.25f, 9f, 0.75f));
            Assert.True(updated.Published);
            Assert.False(updated.AlreadyApplied);
            Assert.Equal(4f, shield.Radius);

            // FollowSpeed is unchanged, so a read hook does not write the deferred radius value.
            f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.FollowSpeed);
            Assert.Equal(4f, shield.Radius);
            Assert.Equal(writesAfterSpawn, f.Runtime.PR08WriteMasks.Count);

            // The next native spawn reads radius and applies the changed publication.
            f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All);
            Assert.Equal(7f, shield.Radius);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.HadBinding);
            Assert.True(released.Restored);
            Assert.Equal(2f, shield.Radius);
            int restoreCount = f.Runtime.PR08RestoreMasks.Count;
            int writeCount = f.Runtime.PR08WriteMasks.Count;

            PrayerRuntimeReleaseResult releasedAgain = f.Port.Release(f.Owner);
            Assert.False(releasedAgain.HadBinding);
            Assert.True(releasedAgain.Restored);
            Assert.Equal(restoreCount, f.Runtime.PR08RestoreMasks.Count);

            // Revert removed the publication: future native hooks are behavior-neutral.
            Assert.False(f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All));
            Assert.Equal(writeCount, f.Runtime.PR08WriteMasks.Count);
            Assert.Equal(2f, shield.Radius);
            Assert.Null(f.Port.PR08ShieldSystemOverride);

            PrayerRuntimeApplyResult reapplied = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(5f, 2f, 4f, 1f));
            Assert.True(reapplied.Published);
            Assert.True(f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All));
            Assert.Equal(5f, shield.Radius);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(2f, shield.Radius);
        }

        [Fact]
        public void PartialOverrideLeavesOmittedInputsNativeAndRestoresOnlyDirtyInputs()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem shield = f.Runtime.InstallPR08ShieldSystem(
                radius: 2f,
                frequency: 1.15f,
                followSpeed: 15f,
                deployTime: 0.5f);
            f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(frequency: 2.5f, deployTime: 0f));

            Assert.True(f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All));

            Assert.Equal(2f, shield.Radius);
            Assert.Equal(2.5f, shield.Frequency);
            Assert.Equal(15f, shield.FollowSpeed);
            Assert.Equal(0f, shield.DeployTime);
            Assert.Equal(
                PR08ShieldSystemFields.Frequency | PR08ShieldSystemFields.DeployTime,
                Assert.Single(f.Runtime.PR08WriteMasks));

            // An explicit zero stays applied; only inputs that differ from the captured native
            // originals are restored at revert.
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(2f, shield.Radius);
            Assert.Equal(1.15f, shield.Frequency);
            Assert.Equal(15f, shield.FollowSpeed);
            Assert.Equal(0.5f, shield.DeployTime);
            Assert.Equal(
                PR08ShieldSystemFields.Frequency | PR08ShieldSystemFields.DeployTime,
                Assert.Single(f.Runtime.PR08RestoreMasks));
        }

        [Fact]
        public void SuppliedValueEqualToTheCapturedOriginalIsNotWrittenOrRestored()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem shield = f.Runtime.InstallPR08ShieldSystem();
            f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(radius: 2f, frequency: 2f, followSpeed: 9f, deployTime: 5f));

            Assert.True(f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All));
            Assert.Equal(9f, shield.FollowSpeed);
            Assert.Equal(
                PR08ShieldSystemFields.FollowSpeed,
                Assert.Single(f.Runtime.PR08WriteMasks));

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(3f, shield.FollowSpeed);
            Assert.Equal(
                PR08ShieldSystemFields.FollowSpeed,
                Assert.Single(f.Runtime.PR08RestoreMasks));
        }

        [Fact]
        public void ConflictingOwnerCannotReplaceThePublishedPR08Override()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem shield = f.Runtime.InstallPR08ShieldSystem();
            f.Port.Acquire(f.Owner, f.Target, Pr08, Tuning(4f, 4f, 4f, 4f));
            f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All);

            object otherOwner = new object();
            PrayerRuntimeApplyResult conflict = f.Port.Acquire(
                otherOwner,
                f.Target,
                Pr08,
                Tuning(9f, 9f, 9f, 9f));

            Assert.True(conflict.Rejected);
            Assert.Equal(4f, f.Port.PR08ShieldSystemOverride!.Radius);
            Assert.Equal(4f, shield.Radius);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR08", diagnostic);
            Assert.Contains("already owned by another active patch", diagnostic);

            Assert.False(f.Port.Release(otherOwner).HadBinding);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(2f, shield.Radius);
        }

        [Fact]
        public void DestroyedGeneratedOwnerAtReleaseIsPendingWhileLiveOwnersAreRestored()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem live = f.Runtime.InstallPR08ShieldSystem(2f, 2f, 3f, 5f);
            FakePR08ShieldSystem lost = f.Runtime.InstallPR08ShieldSystem(1f, 1f, 1f, 1f);
            f.Port.Acquire(f.Owner, f.Target, Pr08, Tuning(4f, 4f, 4f, 4f));
            f.Port.SynchronizePR08ShieldSystem(live, PR08ShieldSystemFields.All);
            f.Port.SynchronizePR08ShieldSystem(lost, PR08ShieldSystemFields.All);

            f.Runtime.DestroyPR08ShieldSystem(lost);
            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.HadBinding);
            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.NotNull(released.Diagnostic);
            Assert.Contains("PR08", released.Diagnostic);
            Assert.Contains(ShieldState, released.Diagnostic);
            Assert.Contains("one generated shield-system owner", released.Diagnostic);
            Assert.Contains("destroyed, replaced, or unreachable", released.Diagnostic);
            Assert.Contains("runtime result is pending", released.Diagnostic);

            Assert.Equal(2f, live.Radius);
            Assert.Equal(2f, live.Frequency);
            Assert.Equal(3f, live.FollowSpeed);
            Assert.Equal(5f, live.DeployTime);
            Assert.Equal(PR08ShieldSystemFields.SystemFields, Assert.Single(f.Runtime.PR08RestoreMasks));
            Assert.Equal(0, f.Port.PR08ShieldSystemOwnerCount);
            Assert.Null(f.Port.PR08ShieldSystemOverride);
            Assert.Equal(1, f.Port.PendingRestorationCount);

            PrayerRuntimeReleaseResult again = f.Port.Release(f.Owner);
            Assert.False(again.HadBinding);
        }

        [Fact]
        public void DestroyedOwnerObservedAtANativeHookIsDiagnosedAndRemovedFromTheLedger()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem shield = f.Runtime.InstallPR08ShieldSystem();
            f.Port.Acquire(f.Owner, f.Target, Pr08, Tuning(4f, 4f, 4f, 4f));
            f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All);

            f.Runtime.DestroyPR08ShieldSystem(shield);
            bool handled = f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All);

            Assert.False(handled);
            Assert.Equal(0, f.Port.PR08ShieldSystemOwnerCount);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR08", diagnostic);
            Assert.Contains(ShieldState, diagnostic);
            Assert.Contains("could not be kept active", diagnostic);
            Assert.Contains("destroyed, replaced, or unreachable", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);

            // The publication is still removed by revert; the already-pending lost owner is not
            // restored or diagnosed a second time by release cleanup.
            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.HadBinding);
            Assert.True(released.Restored);
            Assert.Single(f.Runtime.Diagnostics);
        }

        [Fact]
        public void ANewLiveInstanceAfterALostOwnerIsCapturedAndRestoredWhilePendingIsRetained()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem lost = f.Runtime.InstallPR08ShieldSystem();
            f.Port.Acquire(f.Owner, f.Target, Pr08, Tuning(4f, 4f, 4f, 4f));
            Assert.True(f.Port.SynchronizePR08ShieldSystem(lost, PR08ShieldSystemFields.All));
            f.Runtime.DestroyPR08ShieldSystem(lost);
            Assert.False(f.Port.SynchronizePR08ShieldSystem(lost, PR08ShieldSystemFields.All));

            FakePR08ShieldSystem replacement = f.Runtime.InstallPR08ShieldSystem(1f, 1f, 1f, 1f);
            Assert.True(f.Port.SynchronizePR08ShieldSystem(
                replacement,
                PR08ShieldSystemFields.All));
            Assert.Equal(4f, replacement.Radius);
            Assert.Equal(1, f.Port.PR08ShieldSystemOwnerCount);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(1f, replacement.Radius);
            Assert.Equal(1f, replacement.Frequency);
            Assert.Equal(1f, replacement.FollowSpeed);
            Assert.Equal(1f, replacement.DeployTime);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.Single(f.Runtime.Diagnostics);
        }

        [Fact]
        public void RecreatedPrayerTargetRestoresLiveGeneratedOwnersBeforeTheNextAcquire()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem shield = f.Runtime.InstallPR08ShieldSystem();
            f.Port.Acquire(f.Owner, f.Target, Pr08, Tuning(4f, 4f, 4f, 4f));
            f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All);
            Assert.Equal(4f, shield.Radius);

            f.Port.ForgetForRecreatedTarget(f.Owner);

            Assert.Equal(2f, shield.Radius);
            Assert.Equal(2f, shield.Frequency);
            Assert.Equal(3f, shield.FollowSpeed);
            Assert.Equal(5f, shield.DeployTime);
            Assert.Equal(0, f.Port.PR08ShieldSystemOwnerCount);
            Assert.Null(f.Port.PR08ShieldSystemOverride);
            Assert.Empty(f.Runtime.Diagnostics);

            var recreatedTarget = new FakeItemTarget(Pr08, true);
            PrayerRuntimeApplyResult reapplied = f.Port.Acquire(
                f.Owner,
                recreatedTarget,
                Pr08,
                Tuning(6f, 6f, 6f, 6f));
            Assert.True(reapplied.Published);

            Assert.True(f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All));
            Assert.Equal(6f, shield.Radius);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(2f, shield.Radius);
        }

        [Fact]
        public void EachShieldChildGetsItsOwnStrengthAtItsNextNativeAttackAndIndependentRestore()
        {
            Fixture f = CreateFixture();
            var shield = f.Runtime.InstallPR08ShieldSystem(
                firstShieldStrength: 18f,
                secondShieldStrength: 26f);

            PrayerRuntimeApplyResult applied = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(firstShieldStrength: 24f, secondShieldStrength: 30f));

            Assert.True(applied.Published);
            Assert.Equal(0, f.Port.PR08ShieldSystemOwnerCount);
            Assert.Empty(f.Runtime.Calls);
            Assert.Equal(18f, shield.FirstShield.Strength);
            Assert.Equal(26f, shield.SecondShield.Strength);

            // Spawn/read setup captures both originals but never injects Strength eagerly.
            Assert.True(f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All));
            Assert.Equal(1, f.Runtime.PR08ReadCount);
            Assert.Empty(f.Runtime.PR08WriteMasks);
            Assert.Empty(f.Runtime.PR08RestoreMasks);
            Assert.Equal(18f, shield.FirstShield.Strength);
            Assert.Equal(26f, shield.SecondShield.Strength);

            // A first-child hit writes only the first child before native Attack reads it.
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.FirstShield));
            Assert.Equal(24f, shield.FirstShield.Strength);
            Assert.Equal(26f, shield.SecondShield.Strength);
            Assert.Equal(
                new[] { PR08ShieldSystemFields.FirstShieldStrength },
                f.Runtime.PR08WriteMasks);
            Assert.Equal(1, f.Runtime.PR08ReadCount);

            // The sibling's next read uses its own value, not the first child's value.
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.SecondShield));
            Assert.Equal(24f, shield.FirstShield.Strength);
            Assert.Equal(30f, shield.SecondShield.Strength);
            Assert.Equal(
                new[]
                {
                    PR08ShieldSystemFields.FirstShieldStrength,
                    PR08ShieldSystemFields.SecondShieldStrength,
                },
                f.Runtime.PR08WriteMasks);

            // Repeated hits and the other lifecycle hooks are idempotent: no second write or capture.
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.FirstShield));
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.SecondShield));
            Assert.True(f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All));
            Assert.Equal(2, f.Runtime.PR08WriteMasks.Count);
            Assert.Equal(1, f.Runtime.PR08ReadCount);
            Assert.Empty(f.Runtime.PR08RestoreMasks);
            Assert.Empty(f.Runtime.Diagnostics);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.Restored);
            Assert.False(released.RuntimePending);
            Assert.Equal(18f, shield.FirstShield.Strength);
            Assert.Equal(26f, shield.SecondShield.Strength);
            Assert.Equal(
                new[]
                {
                    PR08ShieldSystemFields.FirstShieldStrength | PR08ShieldSystemFields.SecondShieldStrength,
                },
                f.Runtime.PR08RestoreMasks);
            Assert.Equal(0, f.Port.PR08ShieldSystemOwnerCount);
            Assert.Null(f.Port.PR08ShieldSystemOverride);
            Assert.Equal(0, f.Port.PendingRestorationCount);

            // Publication is gone: a future native hit is not an injection point anymore.
            Assert.False(f.Port.SynchronizePR08ShieldAttack(shield, shield.FirstShield));
            Assert.False(f.Port.SynchronizePR08ShieldAttack(shield, shield.SecondShield));
            Assert.Equal(2, f.Runtime.PR08WriteMasks.Count);
            Assert.Equal(1, f.Runtime.PR08RestoreMasks.Count);
            Assert.Equal(18f, shield.FirstShield.Strength);
            Assert.Equal(26f, shield.SecondShield.Strength);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void ShieldStrengthSupportsPartialUpdateExplicitZeroAndExactOriginalWithoutDirtyRestore()
        {
            foreach (int tunedSlot in new[] { 0, 1 })
            {
                Fixture f = CreateFixture();
                var shield = f.Runtime.InstallPR08ShieldSystem(
                    firstShieldStrength: 18f,
                    secondShieldStrength: 26f);
                PrayerRuntimeTuning tuning = tunedSlot == 0
                    ? Tuning(firstShieldStrength: 0f)
                    : Tuning(secondShieldStrength: 0f);

                Assert.True(f.Port.Acquire(f.Owner, f.Target, Pr08, tuning).Published);
                Assert.True(f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All));
                Assert.Empty(f.Runtime.PR08WriteMasks);

                // The untuned child is omitted: its native hit is handled but never written.
                FakePR08ShieldChild untuned = tunedSlot == 0
                    ? shield.SecondShield
                    : shield.FirstShield;
                FakePR08ShieldChild zeroed = tunedSlot == 0
                    ? shield.FirstShield
                    : shield.SecondShield;
                Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, untuned));
                Assert.Empty(f.Runtime.PR08WriteMasks);
                Assert.Equal(18f, shield.FirstShield.Strength);
                Assert.Equal(26f, shield.SecondShield.Strength);

                // Explicit zero is valid and is injected only into its slot.
                Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, zeroed));
                Assert.Equal(0f, zeroed.Strength);
                Assert.Equal(tunedSlot == 0 ? 26f : 18f, untuned.Strength);
                Assert.Equal(
                    new[]
                    {
                        tunedSlot == 0
                            ? PR08ShieldSystemFields.FirstShieldStrength
                            : PR08ShieldSystemFields.SecondShieldStrength,
                    },
                    f.Runtime.PR08WriteMasks);

                PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
                Assert.True(released.Restored);
                Assert.Equal(tunedSlot == 0 ? 18f : 26f, zeroed.Strength);
                Assert.Equal(tunedSlot == 0 ? 26f : 18f, untuned.Strength);
                Assert.Equal(
                    new[]
                    {
                        tunedSlot == 0
                            ? PR08ShieldSystemFields.FirstShieldStrength
                            : PR08ShieldSystemFields.SecondShieldStrength,
                    },
                    f.Runtime.PR08RestoreMasks);
                Assert.Empty(f.Runtime.Diagnostics);
            }

            Fixture exactFixture = CreateFixture();
            FakePR08ShieldSystem exactShield = exactFixture.Runtime.InstallPR08ShieldSystem(
                firstShieldStrength: 18f,
                secondShieldStrength: 26f);
            Assert.True(exactFixture.Port.Acquire(
                exactFixture.Owner,
                exactFixture.Target,
                Pr08,
                Tuning(firstShieldStrength: 18f, secondShieldStrength: 26f)).Published);
            Assert.True(exactFixture.Port.SynchronizePR08ShieldSystem(
                exactShield,
                PR08ShieldSystemFields.All));
            Assert.True(exactFixture.Port.SynchronizePR08ShieldAttack(exactShield, exactShield.FirstShield));
            Assert.True(exactFixture.Port.SynchronizePR08ShieldAttack(exactShield, exactShield.SecondShield));
            Assert.Empty(exactFixture.Runtime.PR08WriteMasks);
            Assert.True(exactFixture.Port.Release(exactFixture.Owner).Restored);
            Assert.Empty(exactFixture.Runtime.PR08RestoreMasks);
            Assert.Equal(18f, exactShield.FirstShield.Strength);
            Assert.Equal(26f, exactShield.SecondShield.Strength);
        }

        [Fact]
        public void MultipleGeneratedShieldSystemsKeepIndependentChildrenAndOriginalStrengths()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem first = f.Runtime.InstallPR08ShieldSystem(
                radius: 2f,
                firstShieldStrength: 18f,
                secondShieldStrength: 19f);
            FakePR08ShieldSystem second = f.Runtime.InstallPR08ShieldSystem(
                radius: 2f,
                firstShieldStrength: 40f,
                secondShieldStrength: 50f);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(radius: 4f, firstShieldStrength: 24f, secondShieldStrength: 30f)).Published);

            Assert.True(f.Port.SynchronizePR08ShieldSystem(first, PR08ShieldSystemFields.SystemFields));
            Assert.True(f.Port.SynchronizePR08ShieldSystem(second, PR08ShieldSystemFields.SystemFields));
            Assert.Equal(2, f.Port.PR08ShieldSystemOwnerCount);
            Assert.Equal(4f, first.Radius);
            Assert.Equal(4f, second.Radius);
            Assert.Equal(2, f.Runtime.PR08ReadCount);
            Assert.Equal(
                new[] { PR08ShieldSystemFields.Radius, PR08ShieldSystemFields.Radius },
                f.Runtime.PR08WriteMasks);
            Assert.Equal(new[] { 18f, 19f, 40f, 50f }, new[]
            {
                first.FirstShield.Strength,
                first.SecondShield.Strength,
                second.FirstShield.Strength,
                second.SecondShield.Strength,
            });

            Assert.True(f.Port.SynchronizePR08ShieldAttack(first, first.FirstShield));
            Assert.Equal(new[] { 24f, 19f, 40f, 50f }, new[]
            {
                first.FirstShield.Strength,
                first.SecondShield.Strength,
                second.FirstShield.Strength,
                second.SecondShield.Strength,
            });
            Assert.True(f.Port.SynchronizePR08ShieldAttack(second, second.SecondShield));
            Assert.Equal(new[] { 24f, 19f, 40f, 30f }, new[]
            {
                first.FirstShield.Strength,
                first.SecondShield.Strength,
                second.FirstShield.Strength,
                second.SecondShield.Strength,
            });

            // A child cannot be rebound to another live generated owner by passing that owner.
            Assert.False(f.Port.SynchronizePR08ShieldAttack(first, second.FirstShield));
            Assert.Equal(40f, second.FirstShield.Strength);
            Assert.Equal(4, f.Runtime.PR08WriteMasks.Count);

            Assert.True(f.Port.SynchronizePR08ShieldAttack(first, first.SecondShield));
            Assert.True(f.Port.SynchronizePR08ShieldAttack(second, second.FirstShield));
            Assert.Equal(new[] { 24f, 30f, 24f, 30f }, new[]
            {
                first.FirstShield.Strength,
                first.SecondShield.Strength,
                second.FirstShield.Strength,
                second.SecondShield.Strength,
            });
            Assert.Equal(2, f.Runtime.PR08ReadCount);
            Assert.Equal(6, f.Runtime.PR08WriteMasks.Count);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.Restored);
            Assert.Equal(new[] { 18f, 19f, 40f, 50f }, new[]
            {
                first.FirstShield.Strength,
                first.SecondShield.Strength,
                second.FirstShield.Strength,
                second.SecondShield.Strength,
            });
            Assert.Equal(2, f.Runtime.PR08RestoreMasks.Count);
            PR08ShieldSystemFields expectedRestoreMask =
                PR08ShieldSystemFields.Radius
                | PR08ShieldSystemFields.FirstShieldStrength
                | PR08ShieldSystemFields.SecondShieldStrength;
            Assert.Equal(expectedRestoreMask, f.Runtime.PR08RestoreMasks[0]);
            Assert.Equal(expectedRestoreMask, f.Runtime.PR08RestoreMasks[1]);
            Assert.Equal(0, f.Port.PR08ShieldSystemOwnerCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void StrengthUpdateWaitsForEachNextHitAndReleaseClearsDirtySlotsThenReapplyRecaptures()
        {
            Fixture f = CreateFixture();
            var shield = f.Runtime.InstallPR08ShieldSystem(
                firstShieldStrength: 18f,
                secondShieldStrength: 26f);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(firstShieldStrength: 24f, secondShieldStrength: 30f)).Published);
            Assert.True(f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All));
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.FirstShield));
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.SecondShield));
            Assert.Equal(24f, shield.FirstShield.Strength);
            Assert.Equal(30f, shield.SecondShield.Strength);
            Assert.Equal(2, f.Runtime.PR08WriteMasks.Count);

            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(firstShieldStrength: 24f, secondShieldStrength: 30f)).AlreadyApplied);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(radius: 4f, firstShieldStrength: 40f, secondShieldStrength: 30f)).Published);
            Assert.Equal(2, f.Runtime.PR08WriteMasks.Count);
            Assert.Equal(24f, shield.FirstShield.Strength);
            Assert.Equal(30f, shield.SecondShield.Strength);

            // A publication change never eagerly writes the child; only its next hit does.
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.FirstShield));
            Assert.Equal(40f, shield.FirstShield.Strength);
            Assert.Equal(PR08ShieldSystemFields.FirstShieldStrength, f.Runtime.PR08WriteMasks[2]);
            Assert.Equal(30f, shield.SecondShield.Strength);
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.SecondShield));
            Assert.Equal(30f, shield.SecondShield.Strength);
            Assert.Equal(3, f.Runtime.PR08WriteMasks.Count);

            // Returning one slot to its original at the next hit clears only that restore bit.
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(radius: 4f, firstShieldStrength: 40f, secondShieldStrength: 26f)).Published);
            Assert.Equal(30f, shield.SecondShield.Strength);
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.SecondShield));
            Assert.Equal(26f, shield.SecondShield.Strength);
            Assert.Equal(PR08ShieldSystemFields.SecondShieldStrength, f.Runtime.PR08WriteMasks[3]);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(18f, shield.FirstShield.Strength);
            Assert.Equal(26f, shield.SecondShield.Strength);
            Assert.Equal(PR08ShieldSystemFields.FirstShieldStrength, Assert.Single(f.Runtime.PR08RestoreMasks));

            // Released injection is stopped. A later publication captures fresh native originals.
            int writesBeforeRelease = f.Runtime.PR08WriteMasks.Count;
            int readsBeforeRelease = f.Runtime.PR08ReadCount;
            shield.FirstShield.Strength = 50f;
            shield.SecondShield.Strength = 60f;
            Assert.False(f.Port.SynchronizePR08ShieldAttack(shield, shield.FirstShield));
            Assert.False(f.Port.SynchronizePR08ShieldAttack(shield, shield.SecondShield));
            Assert.Equal(writesBeforeRelease, f.Runtime.PR08WriteMasks.Count);
            Assert.Equal(readsBeforeRelease, f.Runtime.PR08ReadCount);
            Assert.Equal(50f, shield.FirstShield.Strength);
            Assert.Equal(60f, shield.SecondShield.Strength);

            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(firstShieldStrength: 22f, secondShieldStrength: 66f)).Published);
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.FirstShield));
            Assert.Equal(22f, shield.FirstShield.Strength);
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.SecondShield));
            Assert.Equal(66f, shield.SecondShield.Strength);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(50f, shield.FirstShield.Strength);
            Assert.Equal(60f, shield.SecondShield.Strength);
            Assert.Equal(
                PR08ShieldSystemFields.FirstShieldStrength | PR08ShieldSystemFields.SecondShieldStrength,
                f.Runtime.PR08RestoreMasks[1]);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void MissingChildAtFirstAttackIsConcretelyPendingAndSiblingStillInjectsAndRestores()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem shield = f.Runtime.InstallPR08ShieldSystem(
                firstShieldStrength: 18f,
                secondShieldStrength: 26f);
            shield.RemoveShield(0);

            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(firstShieldStrength: 24f, secondShieldStrength: 30f)).Published);

            // The sibling's first attack performs the initial capture and observes the missing slot.
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.SecondShield));
            Assert.Equal(30f, shield.SecondShield.Strength);
            Assert.Null(shield.FirstShield);
            Assert.Equal(
                PR08ShieldSystemFields.SecondShieldStrength,
                Assert.Single(f.Runtime.PR08WriteMasks));
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR08", diagnostic);
            Assert.Contains(ShieldState, diagnostic);
            Assert.Contains("generated shield child 0", diagnostic);
            Assert.Contains("first native child", diagnostic);
            Assert.Contains("missing, destroyed, or replaced", diagnostic);
            Assert.Contains("no replacement is written or resurrected", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.HadBinding);
            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.Equal(diagnostic, released.Diagnostic);
            Assert.Single(f.Runtime.Diagnostics);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.Equal(26f, shield.SecondShield.Strength);
            Assert.Equal(
                PR08ShieldSystemFields.SecondShieldStrength,
                Assert.Single(f.Runtime.PR08RestoreMasks));

            Assert.False(f.Port.SynchronizePR08ShieldAttack(shield, shield.SecondShield));
            Assert.Equal(1, f.Runtime.PR08WriteMasks.Count);
            Assert.Equal(1, f.Runtime.PR08RestoreMasks.Count);
        }

        [Fact]
        public void DestroyedChildDuringActiveHooksIsNotResurrectedAndSiblingRestoreContinues()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem shield = f.Runtime.InstallPR08ShieldSystem(
                firstShieldStrength: 18f,
                secondShieldStrength: 26f);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(firstShieldStrength: 24f, secondShieldStrength: 30f)).Published);
            Assert.True(f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All));
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.FirstShield));
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.SecondShield));

            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(firstShieldStrength: 40f, secondShieldStrength: 36f)).Published);
            FakePR08ShieldChild destroyedFirst = shield.FirstShield;
            shield.DestroyShield(0);

            // The live sibling still receives its next native read value.
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.SecondShield));
            Assert.Equal(36f, shield.SecondShield.Strength);
            Assert.Equal(24f, destroyedFirst.Strength);

            // A late native hit from the destroyed child cannot write or rebind that slot.
            Assert.False(f.Port.SynchronizePR08ShieldAttack(shield, destroyedFirst));
            Assert.Equal(24f, destroyedFirst.Strength);
            Assert.Equal(3, f.Runtime.PR08WriteMasks.Count);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("generated shield child 0", diagnostic);
            Assert.Contains("first native child", diagnostic);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.Equal(diagnostic, released.Diagnostic);
            Assert.Single(f.Runtime.Diagnostics);
            Assert.Equal(1, f.Port.PendingRestorationCount);

            // The dead handle is not restored or revived; only the still-live sibling is restored.
            Assert.False(destroyedFirst.Alive);
            Assert.Same(destroyedFirst, shield.FirstShield);
            Assert.Equal(24f, destroyedFirst.Strength);
            Assert.Equal(26f, shield.SecondShield.Strength);
            Assert.Equal(
                PR08ShieldSystemFields.SecondShieldStrength,
                Assert.Single(f.Runtime.PR08RestoreMasks));
        }

        [Fact]
        public void ReplacedChildIsNotWrittenOrRestoredAndReplacementRemainsUntouched()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem shield = f.Runtime.InstallPR08ShieldSystem(
                firstShieldStrength: 18f,
                secondShieldStrength: 26f);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(firstShieldStrength: 24f, secondShieldStrength: 30f)).Published);
            Assert.True(f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All));
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.FirstShield));
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.SecondShield));
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(firstShieldStrength: 40f, secondShieldStrength: 36f)).Published);

            FakePR08ShieldChild oldFirst = shield.FirstShield;
            FakePR08ShieldChild replacement = shield.ReplaceShield(0, 55f);

            // The replacement resolves to slot 0, but the captured original handle is stale, so the
            // port must not inject the old child's pending value into the replacement.
            Assert.False(f.Port.SynchronizePR08ShieldAttack(shield, replacement));
            Assert.Equal(55f, replacement.Strength);
            Assert.Equal(24f, oldFirst.Strength);

            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.SecondShield));
            Assert.Equal(36f, shield.SecondShield.Strength);
            Assert.Equal(55f, replacement.Strength);
            Assert.Equal(24f, oldFirst.Strength);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("generated shield child 0", diagnostic);
            Assert.Contains("missing, destroyed, or replaced", diagnostic);
            Assert.Contains("no replacement is written or resurrected", diagnostic);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.Equal(diagnostic, released.Diagnostic);
            Assert.Single(f.Runtime.Diagnostics);
            Assert.Equal(1, f.Port.PendingRestorationCount);

            Assert.False(oldFirst.Alive);
            Assert.True(replacement.Alive);
            Assert.Same(replacement, shield.FirstShield);
            Assert.Equal(24f, oldFirst.Strength);
            Assert.Equal(55f, replacement.Strength);
            Assert.Equal(26f, shield.SecondShield.Strength);
            Assert.Equal(
                PR08ShieldSystemFields.SecondShieldStrength,
                Assert.Single(f.Runtime.PR08RestoreMasks));
        }

        [Fact]
        public void ChildLostOnlyAtReleaseIsPendingOnceAndLiveSiblingIsRestored()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem shield = f.Runtime.InstallPR08ShieldSystem(
                firstShieldStrength: 18f,
                secondShieldStrength: 26f);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(firstShieldStrength: 24f, secondShieldStrength: 30f)).Published);
            Assert.True(f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All));
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.FirstShield));
            Assert.True(f.Port.SynchronizePR08ShieldAttack(shield, shield.SecondShield));

            FakePR08ShieldChild removedFirst = shield.FirstShield;
            shield.RemoveShield(0);
            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.HadBinding);
            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.NotNull(released.Diagnostic);
            Assert.Contains("generated shield child 0", released.Diagnostic);
            Assert.Contains("first native child", released.Diagnostic);
            Assert.Contains("missing, destroyed, or replaced", released.Diagnostic);
            Assert.Contains("runtime result is pending", released.Diagnostic);
            Assert.Equal(released.Diagnostic, Assert.Single(f.Runtime.Diagnostics));
            Assert.Equal(1, f.Port.PendingRestorationCount);

            Assert.False(removedFirst.Alive);
            Assert.Null(shield.FirstShield);
            Assert.Equal(24f, removedFirst.Strength);
            Assert.Equal(26f, shield.SecondShield.Strength);
            Assert.Equal(
                PR08ShieldSystemFields.SecondShieldStrength,
                Assert.Single(f.Runtime.PR08RestoreMasks));
        }

        [Fact]
        public void DeadWholeShieldSystemDoesNotBlockAnotherLiveSystemOrItsChildRestore()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem live = f.Runtime.InstallPR08ShieldSystem(
                firstShieldStrength: 18f,
                secondShieldStrength: 19f);
            FakePR08ShieldSystem lost = f.Runtime.InstallPR08ShieldSystem(
                firstShieldStrength: 40f,
                secondShieldStrength: 50f);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(firstShieldStrength: 24f, secondShieldStrength: 30f)).Published);
            Assert.True(f.Port.SynchronizePR08ShieldSystem(live, PR08ShieldSystemFields.All));
            Assert.True(f.Port.SynchronizePR08ShieldSystem(lost, PR08ShieldSystemFields.All));
            Assert.True(f.Port.SynchronizePR08ShieldAttack(live, live.FirstShield));
            Assert.True(f.Port.SynchronizePR08ShieldAttack(live, live.SecondShield));
            Assert.True(f.Port.SynchronizePR08ShieldAttack(lost, lost.FirstShield));
            Assert.True(f.Port.SynchronizePR08ShieldAttack(lost, lost.SecondShield));
            Assert.Equal(new[] { 24f, 30f, 24f, 30f }, new[]
            {
                live.FirstShield.Strength,
                live.SecondShield.Strength,
                lost.FirstShield.Strength,
                lost.SecondShield.Strength,
            });

            f.Runtime.DestroyPR08ShieldSystem(lost);
            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.HadBinding);
            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.Contains("one generated shield-system owner", released.Diagnostic);
            Assert.Equal(1, f.Runtime.Diagnostics.Count);
            Assert.Equal(1, f.Port.PendingRestorationCount);

            Assert.Equal(18f, live.FirstShield.Strength);
            Assert.Equal(19f, live.SecondShield.Strength);
            Assert.Equal(24f, lost.FirstShield.Strength);
            Assert.Equal(30f, lost.SecondShield.Strength);
            Assert.Equal(
                PR08ShieldSystemFields.FirstShieldStrength | PR08ShieldSystemFields.SecondShieldStrength,
                Assert.Single(f.Runtime.PR08RestoreMasks));
            Assert.Equal(0, f.Port.PR08ShieldSystemOwnerCount);
        }

        [Fact]
        public void SystemOnlyTuningDoesNotManageOrDiagnoseMissingShieldChildren()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem shield = f.Runtime.InstallPR08ShieldSystem(
                firstShieldStrength: 18f,
                secondShieldStrength: 26f);
            FakePR08ShieldChild removedFirst = shield.FirstShield;
            shield.RemoveShield(0);

            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr08,
                Tuning(radius: 4f, frequency: 6f, followSpeed: 7f, deployTime: 8f)).Published);
            Assert.True(f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All));
            Assert.Equal(4f, shield.Radius);
            Assert.Equal(26f, shield.SecondShield.Strength);
            Assert.Empty(f.Runtime.Diagnostics);

            Assert.False(f.Port.SynchronizePR08ShieldAttack(shield, shield.SecondShield));
            Assert.False(f.Port.SynchronizePR08ShieldAttack(shield, removedFirst));
            Assert.Equal(
                new[] { PR08ShieldSystemFields.SystemFields },
                f.Runtime.PR08WriteMasks);
            Assert.DoesNotContain(
                f.Runtime.PR08WriteMasks,
                mask => (mask & PR08ShieldSystemFields.ShieldStrengths) != 0);
            Assert.Empty(f.Runtime.Diagnostics);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.Restored);
            Assert.False(released.RuntimePending);
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Equal(
                PR08ShieldSystemFields.SystemFields,
                Assert.Single(f.Runtime.PR08RestoreMasks));
            Assert.Equal(2f, shield.Radius);
            Assert.Equal(26f, shield.SecondShield.Strength);
        }

        [Fact]
        public void ShieldAttackWithoutAnActivePR08BindingIsANoOp()
        {
            Fixture f = CreateFixture();
            FakePR08ShieldSystem shield = f.Runtime.InstallPR08ShieldSystem();

            Assert.False(f.Port.SynchronizePR08ShieldAttack(shield, shield.FirstShield));
            Assert.Empty(f.Runtime.Calls);
            Assert.Empty(f.Runtime.PR08WriteMasks);
            Assert.Empty(f.Runtime.PR08RestoreMasks);
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.Equal(18f, shield.FirstShield.Strength);
        }

        private static Fixture CreateFixture(string nativeId = Pr08, bool isPrayer = true)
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
            float? radius = null,
            float? frequency = null,
            float? followSpeed = null,
            float? deployTime = null,
            float? firstShieldStrength = null,
            float? secondShieldStrength = null,
            bool includeShieldStrength = false)
        {
            return new PrayerRuntimeTuning
            {
                pr08 = new PR08PrayerRuntimeTuning
                {
                    radius = radius,
                    frequency = frequency,
                    followSpeed = followSpeed,
                    deployTime = deployTime,
                    shieldStrength = includeShieldStrength
                        || firstShieldStrength.HasValue
                        || secondShieldStrength.HasValue
                        ? new PR08ShieldStrengthTuning
                        {
                            first = firstShieldStrength,
                            second = secondShieldStrength,
                        }
                        : null,
                },
            };
        }

        private static PrayerRuntimeTuning TuningForField(string field, float value)
        {
            switch (field)
            {
                case "radius":
                    return Tuning(radius: value);
                case "frequency":
                    return Tuning(frequency: value);
                case "followSpeed":
                    return Tuning(followSpeed: value);
                case "deployTime":
                    return Tuning(deployTime: value);
                default:
                    throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown PR08 field.");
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
