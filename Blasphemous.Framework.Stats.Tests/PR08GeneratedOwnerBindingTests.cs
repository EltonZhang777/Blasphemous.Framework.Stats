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
        private const string ShieldState = "shield-system radius, frequency, follow speed and deploy time";

        [Fact]
        public void PR08TuningSerializesOnlySuppliedNullableFieldsAndHasNoStrengthField()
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
        public void UnknownPR08FieldIncludingPerShieldStrengthIsRejectedAndNotRemapped()
        {
            const string json =
                "{\"itemId\":\"PR08\",\"runtimeTuning\":{\"pr08\":{\"shieldStrength\":18}}}";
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
            Assert.Contains("unsupported PR08 runtime tuning field(s) `shieldStrength`", diagnostic);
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
            Assert.Equal(PR08ShieldSystemFields.All, Assert.Single(f.Runtime.PR08WriteMasks));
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
            Assert.Equal(PR08ShieldSystemFields.All, Assert.Single(f.Runtime.PR08RestoreMasks));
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
            Assert.Equal(PR08ShieldSystemFields.All, Assert.Single(f.Runtime.PR08RestoreMasks));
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
            float? deployTime = null)
        {
            return new PrayerRuntimeTuning
            {
                pr08 = new PR08PrayerRuntimeTuning
                {
                    radius = radius,
                    frequency = frequency,
                    followSpeed = followSpeed,
                    deployTime = deployTime,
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
