using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers PR03's reusable generated-owner binding: typed nullable tuning for the pooled beam
    /// area, non-PR03 owner rejection, identity-keyed multiple live instances, capture-before-write,
    /// application at the native OnObjectReuse point inside the PR03 beam spawn scope, PR03-only
    /// isolation from other users of BossSpawnedAreaAttack, dirty restore, idempotence, conflicts,
    /// recreation and lost owners.
    /// </summary>
    public sealed class PR03GeneratedOwnerBindingTests
    {
        private const string Pr03 = "PR03";
        private const string BeamState = "beam-area tick interval, loop duration, unavoidability and ground-detection range";
        private const float NativeTick = 0.28f;
        private const float NativeLoop = 1f;
        private const bool NativeUnavoidable = true;
        private const float NativeGroundRange = 8f;

        [Fact]
        public void PR03TuningSerializesOnlySuppliedNullableFieldsAndHasNoAreaDamageKnob()
        {
            PrayerRuntimeTuning full = Tuning(0.5f, 2f, false, 3f);
            string json = Serialize(new InventoryItemData(Pr03) { runtimeTuning = full });
            JObject root = JObject.Parse(json);
            JToken section = root["runtimeTuning"]!["pr03"]!;

            Assert.Equal(0.5f, section.Value<float>("timeBetweenTicks"));
            Assert.Equal(2f, section.Value<float>("loopSeconds"));
            Assert.False(section.Value<bool>("unavoidable"));
            Assert.Equal(3f, section.Value<float>("groundDetectionRange"));
            Assert.Null(section["damageAmount"]);
            Assert.Null(section["areaDamage"]);
            Assert.Null(section["damage"]);

            InventoryItemData readBack = ReadBack(json);
            PR03PrayerRuntimeTuning pr03 = readBack.runtimeTuning!.pr03!;
            Assert.Equal(0.5f, pr03.timeBetweenTicks);
            Assert.Equal(2f, pr03.loopSeconds);
            Assert.False(pr03.unavoidable);
            Assert.Equal(3f, pr03.groundDetectionRange);
        }

        [Fact]
        public void OmittedPR03FieldsAreNotSerializedAndExplicitZeroAndFalseAreOverrides()
        {
            string partialJson = Serialize(new InventoryItemData(Pr03)
            {
                runtimeTuning = Tuning(timeBetweenTicks: 0.5f, unavoidable: false),
            });
            JToken partial = JObject.Parse(partialJson)["runtimeTuning"]!["pr03"]!;

            Assert.NotNull(partial["timeBetweenTicks"]);
            Assert.NotNull(partial["unavoidable"]);
            Assert.False(partial.Value<bool>("unavoidable"));
            Assert.Null(partial["loopSeconds"]);
            Assert.Null(partial["groundDetectionRange"]);

            InventoryItemData partialRead = ReadBack(partialJson);
            PR03PrayerRuntimeTuning partialTuning = partialRead.runtimeTuning!.pr03!;
            Assert.Equal(0.5f, partialTuning.timeBetweenTicks);
            Assert.False(partialTuning.unavoidable);
            Assert.Null(partialTuning.loopSeconds);
            Assert.Null(partialTuning.groundDetectionRange);

            string explicitJson = Serialize(new InventoryItemData(Pr03)
            {
                runtimeTuning = Tuning(0f, 0f, false, 0f),
            });
            JToken explicitSection = JObject.Parse(explicitJson)["runtimeTuning"]!["pr03"]!;
            Assert.NotNull(explicitSection["timeBetweenTicks"]);
            Assert.Equal(0f, explicitSection.Value<float>("timeBetweenTicks"));
            Assert.NotNull(explicitSection["loopSeconds"]);
            Assert.Equal(0f, explicitSection.Value<float>("loopSeconds"));
            Assert.NotNull(explicitSection["unavoidable"]);
            Assert.False(explicitSection.Value<bool>("unavoidable"));
            Assert.NotNull(explicitSection["groundDetectionRange"]);
            Assert.Equal(0f, explicitSection.Value<float>("groundDetectionRange"));

            PR03PrayerRuntimeTuning explicitRead = ReadBack(explicitJson).runtimeTuning!.pr03!;
            Assert.Equal(0f, explicitRead.timeBetweenTicks);
            Assert.Equal(0f, explicitRead.loopSeconds);
            Assert.False(explicitRead.unavoidable);
            Assert.Equal(0f, explicitRead.groundDetectionRange);
        }

        [Fact]
        public void PR03SectionOnAnotherPrayerIsRejectedWithoutPublishingOrWriting()
        {
            Fixture f = CreateFixture(nativeId: "PR09");

            PrayerRuntimeApplyResult result = f.Port.Acquire(
                f.Owner,
                f.Target,
                "PR09",
                Tuning(0.5f, 2f, false, 3f));

            Assert.True(result.Rejected);
            Assert.False(result.Published);
            Assert.Null(f.Port.PR03BeamAreaOverride);
            Assert.Equal(0, f.Port.PR03BeamAreaOwnerCount);
            Assert.Empty(f.Runtime.Calls);
            Assert.Empty(f.Runtime.RouteCalls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR09", diagnostic);
            Assert.Contains("PR03", diagnostic);
            Assert.Contains(BeamState, diagnostic);
            Assert.Contains("owned only by native Prayer", diagnostic);
            Assert.Contains("never remapped", diagnostic);
        }

        [Fact]
        public void PR03SectionOnANonPrayerIsRejectedWithANonRemappedOwnerDiagnostic()
        {
            Fixture f = CreateFixture(nativeId: "RB01", isPrayer: false);

            PrayerRuntimeApplyResult result = f.Port.Acquire(
                f.Owner,
                f.Target,
                "RB01",
                Tuning(0.5f, 2f, false, 3f));

            Assert.True(result.Rejected);
            Assert.False(result.Published);
            Assert.Null(f.Port.PR03BeamAreaOverride);
            Assert.Empty(f.Runtime.Calls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("RB01", diagnostic);
            Assert.Contains("runtime tuning is valid only on a native Prayer", diagnostic);
        }

        [Fact]
        public void UnknownPR03FieldsIncludingShadowedAreaDamageAreRejectedAndNotRemapped()
        {
            const string json =
                "{\"itemId\":\"PR03\",\"runtimeTuning\":{\"pr03\":{\"damageAmount\":40,\"areaPrefabDamage\":40}}}";
            InventoryItemData data = ReadBack(json);
            Fixture f = CreateFixture();

            PrayerRuntimeApplyResult result = f.Port.Acquire(
                f.Owner,
                f.Target,
                data.itemId,
                data.runtimeTuning);

            Assert.True(result.Rejected);
            Assert.Null(f.Port.PR03BeamAreaOverride);
            Assert.Empty(f.Runtime.Calls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR03", diagnostic);
            Assert.Contains("unsupported PR03 runtime tuning field(s) `areaPrefabDamage, damageAmount`", diagnostic);
            Assert.Contains("never remapped", diagnostic);
        }

        [Fact]
        public void InvalidPR03NumericInputsAreRejectedWithoutPublishingOrWriting()
        {
            foreach (float invalid in new[] { -0.001f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                foreach (string field in new[] { "timeBetweenTicks", "loopSeconds", "groundDetectionRange" })
                {
                    Fixture f = CreateFixture();
                    PrayerRuntimeTuning tuning = TuningForField(field, invalid);

                    PrayerRuntimeApplyResult result = f.Port.Acquire(
                        f.Owner,
                        f.Target,
                        Pr03,
                        tuning);

                    Assert.True(result.Rejected);
                    Assert.False(result.Published);
                    Assert.Null(f.Port.PR03BeamAreaOverride);
                    Assert.Equal(0, f.Port.PR03BeamAreaOwnerCount);
                    Assert.Empty(f.Runtime.Calls);
                    string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                    Assert.Contains("PR03", diagnostic);
                    Assert.Contains(BeamState, diagnostic);
                    Assert.Contains(field, diagnostic);
                    Assert.Contains("must be a finite, non-negative number", diagnostic);
                }
            }
        }

        [Fact]
        public void AcquirePublishesWithoutImmediateWriteAndReuseCapturesBeforeApplyingAllInputs()
        {
            Fixture f = CreateFixture();
            FakePR03BeamArea area = f.Runtime.InstallPR03BeamArea();

            PrayerRuntimeApplyResult acquired = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr03,
                Tuning(0.5f, 2f, false, 3f));

            Assert.True(acquired.Published);
            Assert.NotNull(f.Port.PR03BeamAreaOverride);
            Assert.Equal(0.5f, f.Port.PR03BeamAreaOverride!.TimeBetweenTicks);
            Assert.Equal(2f, f.Port.PR03BeamAreaOverride.LoopSeconds);
            Assert.False(f.Port.PR03BeamAreaOverride.Unavoidable);
            Assert.Equal(3f, f.Port.PR03BeamAreaOverride.GroundDetectionRange);
            Assert.Equal(0, f.Port.PR03BeamAreaOwnerCount);
            Assert.Empty(f.Runtime.Calls);
            Assert.Empty(f.Runtime.RouteCalls);

            bool handled = Reuse(f.Port, area);

            Assert.True(handled);
            Assert.Equal(0.5f, area.TimeBetweenTicks);
            Assert.Equal(2f, area.LoopSeconds);
            Assert.False(area.Unavoidable);
            Assert.Equal(3f, area.GroundDetectionRange);
            Assert.Equal(1, f.Runtime.PR03ReadCount);
            Assert.Equal(PR03BeamAreaFields.All, Assert.Single(f.Runtime.PR03WriteMasks));
            Assert.Equal(1, f.Port.PR03BeamAreaOwnerCount);
            Assert.Equal(
                "read-pr03:0.28:1:true:8",
                f.Runtime.RouteCalls[0]);
            Assert.Equal(
                "write-pr03:" + PR03BeamAreaFields.All + ":0.5:2:false:3",
                f.Runtime.RouteCalls[1]);
            Assert.False(f.Port.IsPR03BeamAreaSpawnActive);
        }

        [Fact]
        public void ChangesWaitForTheNextNativeReuseWhileCapturedOriginalsStayAndReleaseRestores()
        {
            Fixture f = CreateFixture();
            FakePR03BeamArea area = f.Runtime.InstallPR03BeamArea();
            f.Port.Acquire(f.Owner, f.Target, Pr03, Tuning(0.5f, 2f, false, 3f));
            Assert.True(Reuse(f.Port, area));
            int writesAfterSpawn = f.Runtime.PR03WriteMasks.Count;

            PrayerRuntimeApplyResult repeated = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr03,
                Tuning(0.5f, 2f, false, 3f));
            Assert.True(repeated.AlreadyApplied);
            Assert.Equal(writesAfterSpawn, f.Runtime.PR03WriteMasks.Count);

            PrayerRuntimeApplyResult updated = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr03,
                Tuning(0.75f, 4f, true, 5f));
            Assert.True(updated.Published);
            Assert.False(updated.AlreadyApplied);

            // The live instance keeps the values written for its current use until the next
            // native reuse reads the changed publication.
            Assert.Equal(0.5f, area.TimeBetweenTicks);
            Assert.Equal(2f, area.LoopSeconds);
            Assert.False(area.Unavoidable);
            Assert.Equal(3f, area.GroundDetectionRange);
            Assert.Equal(1, f.Runtime.PR03ReadCount);

            Assert.True(Reuse(f.Port, area));
            Assert.Equal(0.75f, area.TimeBetweenTicks);
            Assert.Equal(4f, area.LoopSeconds);
            Assert.True(area.Unavoidable);
            Assert.Equal(5f, area.GroundDetectionRange);
            Assert.Equal(1, f.Runtime.PR03ReadCount);
            Assert.Equal(2, f.Runtime.PR03WriteMasks.Count);

            // The same instance and publication at its next reuse is a no-op: no read or write.
            Assert.True(Reuse(f.Port, area));
            Assert.Equal(1, f.Runtime.PR03ReadCount);
            Assert.Equal(2, f.Runtime.PR03WriteMasks.Count);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.HadBinding);
            Assert.True(released.Restored);
            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Equal(NativeLoop, area.LoopSeconds);
            Assert.Equal(NativeUnavoidable, area.Unavoidable);
            Assert.Equal(NativeGroundRange, area.GroundDetectionRange);
            // Unavoidable was changed again to its captured original (true), so it is no longer
            // dirty and is not restored; the other three inputs still restore their originals.
            Assert.Equal(
                PR03BeamAreaFields.TimeBetweenTicks
                    | PR03BeamAreaFields.LoopSeconds
                    | PR03BeamAreaFields.GroundDetectionRange,
                Assert.Single(f.Runtime.PR03RestoreMasks));
            Assert.Equal(0, f.Port.PR03BeamAreaOwnerCount);
            Assert.Null(f.Port.PR03BeamAreaOverride);
            int restoreCount = f.Runtime.PR03RestoreMasks.Count;
            int writeCount = f.Runtime.PR03WriteMasks.Count;

            PrayerRuntimeReleaseResult releasedAgain = f.Port.Release(f.Owner);
            Assert.False(releasedAgain.HadBinding);
            Assert.True(releasedAgain.Restored);
            Assert.Equal(restoreCount, f.Runtime.PR03RestoreMasks.Count);

            // Revert removed the publication: future native reuse is behavior-neutral.
            Assert.False(Reuse(f.Port, area));
            Assert.Equal(writeCount, f.Runtime.PR03WriteMasks.Count);
            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Null(f.Port.PR03BeamAreaOverride);

            PrayerRuntimeApplyResult reapplied = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr03,
                Tuning(0.4f, loopSeconds: 1.5f));
            Assert.True(reapplied.Published);
            Assert.True(Reuse(f.Port, area));
            Assert.Equal(0.4f, area.TimeBetweenTicks);
            Assert.Equal(1.5f, area.LoopSeconds);
            Assert.Equal(NativeUnavoidable, area.Unavoidable);
            Assert.Equal(NativeGroundRange, area.GroundDetectionRange);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Equal(NativeLoop, area.LoopSeconds);
        }

        [Fact]
        public void PartialOverrideLeavesOmittedInputsNativeAndRestoresOnlyDirtyInputs()
        {
            Fixture f = CreateFixture();
            FakePR03BeamArea area = f.Runtime.InstallPR03BeamArea(
                timeBetweenTicks: NativeTick,
                loopSeconds: NativeLoop,
                unavoidable: NativeUnavoidable,
                groundDetectionRange: NativeGroundRange);
            f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr03,
                Tuning(loopSeconds: 2.5f, unavoidable: false, groundDetectionRange: 0f));

            Assert.True(Reuse(f.Port, area));

            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Equal(2.5f, area.LoopSeconds);
            Assert.False(area.Unavoidable);
            Assert.Equal(0f, area.GroundDetectionRange);
            Assert.Equal(
                PR03BeamAreaFields.LoopSeconds
                    | PR03BeamAreaFields.Unavoidable
                    | PR03BeamAreaFields.GroundDetectionRange,
                Assert.Single(f.Runtime.PR03WriteMasks));

            // Explicit zero and false stay applied; only inputs that differ from the captured
            // native originals are restored at revert.
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Equal(NativeLoop, area.LoopSeconds);
            Assert.Equal(NativeUnavoidable, area.Unavoidable);
            Assert.Equal(NativeGroundRange, area.GroundDetectionRange);
            Assert.Equal(
                PR03BeamAreaFields.LoopSeconds
                    | PR03BeamAreaFields.Unavoidable
                    | PR03BeamAreaFields.GroundDetectionRange,
                Assert.Single(f.Runtime.PR03RestoreMasks));
        }

        [Fact]
        public void SuppliedValueEqualToTheCapturedOriginalIsNotWrittenOrRestored()
        {
            Fixture f = CreateFixture();
            FakePR03BeamArea area = f.Runtime.InstallPR03BeamArea();
            f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr03,
                Tuning(timeBetweenTicks: NativeTick, loopSeconds: NativeLoop, unavoidable: NativeUnavoidable, groundDetectionRange: 3f));

            Assert.True(Reuse(f.Port, area));
            Assert.Equal(3f, area.GroundDetectionRange);
            Assert.Equal(PR03BeamAreaFields.GroundDetectionRange, Assert.Single(f.Runtime.PR03WriteMasks));

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(NativeGroundRange, area.GroundDetectionRange);
            Assert.Equal(PR03BeamAreaFields.GroundDetectionRange, Assert.Single(f.Runtime.PR03RestoreMasks));
        }

        [Fact]
        public void UnpatchedAndOtherPrayerReuseIsIsolatedFromTheActivePR03Binding()
        {
            Fixture noBinding = CreateFixture();
            FakePR03BeamArea area = noBinding.Runtime.InstallPR03BeamArea();
            Assert.False(Reuse(noBinding.Port, area));
            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Equal(NativeLoop, area.LoopSeconds);
            Assert.Equal(NativeUnavoidable, area.Unavoidable);
            Assert.Equal(NativeGroundRange, area.GroundDetectionRange);
            Assert.Equal(0, noBinding.Runtime.PR03ReadCount);
            Assert.Empty(noBinding.Runtime.PR03WriteMasks);
            Assert.Empty(noBinding.Runtime.Diagnostics);

            Fixture wrongPrayer = CreateFixture(nativeId: "PR09");
            PrayerRuntimeApplyResult rejected = wrongPrayer.Port.Acquire(
                wrongPrayer.Owner,
                wrongPrayer.Target,
                "PR09",
                Tuning(0.5f, 2f, false, 3f));
            Assert.True(rejected.Rejected);
            FakePR03BeamArea wrongArea = wrongPrayer.Runtime.InstallPR03BeamArea();
            Assert.False(Reuse(wrongPrayer.Port, wrongArea));
            Assert.Equal(NativeTick, wrongArea.TimeBetweenTicks);
            Assert.Empty(wrongPrayer.Runtime.PR03WriteMasks);

            Fixture f = CreateFixture();
            f.Port.Acquire(f.Owner, f.Target, Pr03, Tuning(0.5f, 2f, false, 3f));
            FakePR03BeamArea otherPrayerArea = f.Runtime.InstallPR03BeamArea(0.12f, 0.5f, true, 2f);

            // BossSpawnedAreaAttack is shared with PR09 storms and boss attacks. A reuse outside
            // a PR03 beam spawn scope never reaches the binding, even while PR03 is published.
            Assert.False(f.Port.SynchronizePR03BeamAreaOnReuse(otherPrayerArea));
            Assert.Equal(0.12f, otherPrayerArea.TimeBetweenTicks);
            Assert.Equal(0.5f, otherPrayerArea.LoopSeconds);
            Assert.True(otherPrayerArea.Unavoidable);
            Assert.Equal(2f, otherPrayerArea.GroundDetectionRange);
            Assert.Equal(0, f.Runtime.PR03ReadCount);
            Assert.Empty(f.Runtime.PR03WriteMasks);
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.Equal(0, f.Port.PR03BeamAreaOwnerCount);

            // The active PR03 binding still applies inside its own transient spawn scope.
            FakePR03BeamArea pr03Area = f.Runtime.InstallPR03BeamArea();
            Assert.True(Reuse(f.Port, pr03Area));
            Assert.Equal(0.5f, pr03Area.TimeBetweenTicks);
            Assert.Equal(1, f.Runtime.PR03ReadCount);
        }

        [Fact]
        public void SpawnScopeIsDepthCountedAndClampsUnmatchedEnd()
        {
            Fixture f = CreateFixture();
            Assert.False(f.Port.IsPR03BeamAreaSpawnActive);
            f.Port.EndPR03BeamAreaSpawn();
            Assert.False(f.Port.IsPR03BeamAreaSpawnActive);

            f.Port.BeginPR03BeamAreaSpawn();
            f.Port.BeginPR03BeamAreaSpawn();
            Assert.True(f.Port.IsPR03BeamAreaSpawnActive);
            f.Port.EndPR03BeamAreaSpawn();
            Assert.True(f.Port.IsPR03BeamAreaSpawnActive);
            f.Port.EndPR03BeamAreaSpawn();
            Assert.False(f.Port.IsPR03BeamAreaSpawnActive);
            f.Port.EndPR03BeamAreaSpawn();
            Assert.False(f.Port.IsPR03BeamAreaSpawnActive);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void MultipleLiveInstancesAreCapturedAndRestoredIndependentlyByIdentity()
        {
            Fixture f = CreateFixture();
            FakePR03BeamArea first = f.Runtime.InstallPR03BeamArea(0.28f, 1f, true, 8f);
            FakePR03BeamArea second = f.Runtime.InstallPR03BeamArea(0.1f, 0.5f, false, 2f);
            f.Port.Acquire(f.Owner, f.Target, Pr03, Tuning(0.5f, 2f, false, 3f));

            Assert.True(Reuse(f.Port, first));
            Assert.True(Reuse(f.Port, second));

            Assert.Equal(0.5f, first.TimeBetweenTicks);
            Assert.Equal(0.5f, second.TimeBetweenTicks);
            Assert.Equal(2, f.Runtime.PR03ReadCount);
            Assert.Equal(2, f.Port.PR03BeamAreaOwnerCount);
            Assert.Equal(2, f.Runtime.PR03WriteMasks.Count);

            // An object that is not a captured PR03 beam owner is ignored without a diagnostic.
            Assert.False(f.Port.SynchronizePR03BeamAreaOnReuse(new object()));
            Assert.Empty(f.Runtime.Diagnostics);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.Restored);
            Assert.Equal(0.28f, first.TimeBetweenTicks);
            Assert.Equal(1f, first.LoopSeconds);
            Assert.True(first.Unavoidable);
            Assert.Equal(8f, first.GroundDetectionRange);
            Assert.Equal(0.1f, second.TimeBetweenTicks);
            Assert.Equal(0.5f, second.LoopSeconds);
            Assert.False(second.Unavoidable);
            Assert.Equal(2f, second.GroundDetectionRange);
            Assert.Equal(2, f.Runtime.PR03RestoreMasks.Count);
            Assert.Equal(0, f.Port.PR03BeamAreaOwnerCount);
        }

        [Fact]
        public void ConflictingOwnerCannotReplaceThePublishedPR03Override()
        {
            Fixture f = CreateFixture();
            FakePR03BeamArea area = f.Runtime.InstallPR03BeamArea();
            f.Port.Acquire(f.Owner, f.Target, Pr03, Tuning(0.5f, 2f, false, 3f));
            Assert.True(Reuse(f.Port, area));

            object otherOwner = new object();
            PrayerRuntimeApplyResult conflict = f.Port.Acquire(
                otherOwner,
                f.Target,
                Pr03,
                Tuning(0.9f, 9f, true, 9f));

            Assert.True(conflict.Rejected);
            Assert.Equal(0.5f, f.Port.PR03BeamAreaOverride!.TimeBetweenTicks);
            Assert.Equal(0.5f, area.TimeBetweenTicks);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR03", diagnostic);
            Assert.Contains("already owned by another active patch", diagnostic);

            Assert.False(f.Port.Release(otherOwner).HadBinding);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Equal(NativeGroundRange, area.GroundDetectionRange);
        }

        [Fact]
        public void DestroyedGeneratedOwnerAtReleaseIsPendingWhileLiveOwnersAreRestored()
        {
            Fixture f = CreateFixture();
            FakePR03BeamArea live = f.Runtime.InstallPR03BeamArea(0.28f, 1f, true, 8f);
            FakePR03BeamArea lost = f.Runtime.InstallPR03BeamArea(0.1f, 0.5f, false, 2f);
            f.Port.Acquire(f.Owner, f.Target, Pr03, Tuning(0.5f, 2f, false, 3f));
            Assert.True(Reuse(f.Port, live));
            Assert.True(Reuse(f.Port, lost));

            f.Runtime.DestroyPR03BeamArea(lost);
            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.HadBinding);
            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.NotNull(released.Diagnostic);
            Assert.Contains("PR03", released.Diagnostic);
            Assert.Contains(BeamState, released.Diagnostic);
            Assert.Contains("one generated beam-area owner", released.Diagnostic);
            Assert.Contains("destroyed, replaced, or unreachable", released.Diagnostic);
            Assert.Contains("runtime result is pending", released.Diagnostic);

            Assert.Equal(0.28f, live.TimeBetweenTicks);
            Assert.Equal(1f, live.LoopSeconds);
            Assert.True(live.Unavoidable);
            Assert.Equal(8f, live.GroundDetectionRange);
            Assert.Equal(PR03BeamAreaFields.All, Assert.Single(f.Runtime.PR03RestoreMasks));
            Assert.Equal(0, f.Port.PR03BeamAreaOwnerCount);
            Assert.Null(f.Port.PR03BeamAreaOverride);
            Assert.Equal(1, f.Port.PendingRestorationCount);

            PrayerRuntimeReleaseResult again = f.Port.Release(f.Owner);
            Assert.False(again.HadBinding);
            Assert.Equal(1, f.Port.PendingRestorationCount);
        }

        [Fact]
        public void DestroyedOwnerObservedAtANativeHookIsDiagnosedAndRemovedFromTheLedger()
        {
            Fixture f = CreateFixture();
            FakePR03BeamArea area = f.Runtime.InstallPR03BeamArea();
            f.Port.Acquire(f.Owner, f.Target, Pr03, Tuning(0.5f, 2f, false, 3f));
            Assert.True(Reuse(f.Port, area));

            f.Runtime.DestroyPR03BeamArea(area);
            bool handled = Reuse(f.Port, area);

            Assert.False(handled);
            Assert.Equal(0, f.Port.PR03BeamAreaOwnerCount);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR03", diagnostic);
            Assert.Contains(BeamState, diagnostic);
            Assert.Contains("could not be kept active", diagnostic);
            Assert.Contains("destroyed, replaced, or unreachable", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);

            // The publication is still removed by revert; the already-pending lost owner is not
            // restored or diagnosed a second time by release cleanup.
            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.HadBinding);
            Assert.True(released.Restored);
            Assert.Single(f.Runtime.Diagnostics);
            Assert.Empty(f.Runtime.PR03RestoreMasks);
        }

        [Fact]
        public void ANewLiveInstanceAfterALostOwnerIsCapturedAndRestoredWhilePendingIsRetained()
        {
            Fixture f = CreateFixture();
            FakePR03BeamArea lost = f.Runtime.InstallPR03BeamArea();
            f.Port.Acquire(f.Owner, f.Target, Pr03, Tuning(0.5f, 2f, false, 3f));
            Assert.True(Reuse(f.Port, lost));
            f.Runtime.DestroyPR03BeamArea(lost);
            Assert.False(Reuse(f.Port, lost));

            FakePR03BeamArea replacement = f.Runtime.InstallPR03BeamArea(0.2f, 0.5f, false, 4f);
            Assert.True(Reuse(f.Port, replacement));
            Assert.Equal(0.5f, replacement.TimeBetweenTicks);
            Assert.Equal(2f, replacement.LoopSeconds);
            Assert.False(replacement.Unavoidable);
            Assert.Equal(3f, replacement.GroundDetectionRange);
            Assert.Equal(1, f.Port.PR03BeamAreaOwnerCount);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(0.2f, replacement.TimeBetweenTicks);
            Assert.Equal(0.5f, replacement.LoopSeconds);
            Assert.False(replacement.Unavoidable);
            Assert.Equal(4f, replacement.GroundDetectionRange);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.Single(f.Runtime.Diagnostics);
        }

        [Fact]
        public void RecreatedPrayerTargetRestoresLiveGeneratedOwnersBeforeTheNextAcquire()
        {
            Fixture f = CreateFixture();
            FakePR03BeamArea area = f.Runtime.InstallPR03BeamArea();
            f.Port.Acquire(f.Owner, f.Target, Pr03, Tuning(0.5f, 2f, false, 3f));
            Assert.True(Reuse(f.Port, area));
            Assert.Equal(0.5f, area.TimeBetweenTicks);

            f.Port.ForgetForRecreatedTarget(f.Owner);

            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Equal(NativeLoop, area.LoopSeconds);
            Assert.Equal(NativeUnavoidable, area.Unavoidable);
            Assert.Equal(NativeGroundRange, area.GroundDetectionRange);
            Assert.Equal(0, f.Port.PR03BeamAreaOwnerCount);
            Assert.Null(f.Port.PR03BeamAreaOverride);
            Assert.Empty(f.Runtime.Diagnostics);

            var recreatedTarget = new FakeItemTarget(Pr03, true);
            PrayerRuntimeApplyResult reapplied = f.Port.Acquire(
                f.Owner,
                recreatedTarget,
                Pr03,
                Tuning(0.6f, 3f, false, 2f));
            Assert.True(reapplied.Published);

            Assert.True(Reuse(f.Port, area));
            Assert.Equal(0.6f, area.TimeBetweenTicks);
            Assert.Equal(3f, area.LoopSeconds);
            Assert.False(area.Unavoidable);
            Assert.Equal(2f, area.GroundDetectionRange);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Equal(NativeGroundRange, area.GroundDetectionRange);
        }

        [Fact]
        public void ApplierApplyAndRevertDriveOnlyThePR03BeamAreaBinding()
        {
            var runtime = new FakePrayerRuntimeHost();
            var items = new FakeItemPatchHost();
            items.AddTarget(Pr03, isPrayer: true);
            var port = new PrayerRuntimeStatePort(runtime);
            InventoryItemData data = ReadBack(Serialize(new InventoryItemData(Pr03)
            {
                runtimeTuning = Tuning(0.5f, 2f, false, 3f),
            }));
            var applier = new ItemPatchApplier(data, items, port);
            FakePR03BeamArea area = runtime.InstallPR03BeamArea();

            Assert.True(applier.Apply());
            Assert.NotNull(port.PR03BeamAreaOverride);
            Assert.Equal(0.5f, port.PR03BeamAreaOverride!.TimeBetweenTicks);
            Assert.Equal(0, runtime.PR03ReadCount);
            Assert.Empty(runtime.RouteCalls);

            Assert.True(Reuse(port, area));
            Assert.Equal(0.5f, area.TimeBetweenTicks);
            Assert.Equal(2f, area.LoopSeconds);
            Assert.False(area.Unavoidable);
            Assert.Equal(3f, area.GroundDetectionRange);

            Assert.True(applier.Revert());
            Assert.Null(port.PR03BeamAreaOverride);
            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Equal(NativeLoop, area.LoopSeconds);
            Assert.Equal(NativeUnavoidable, area.Unavoidable);
            Assert.Equal(NativeGroundRange, area.GroundDetectionRange);
            Assert.Equal(1, runtime.PR03ReadCount);
            Assert.Equal(1, runtime.PR03RestoreMasks.Count);
            Assert.Empty(runtime.Diagnostics);

            Assert.True(applier.Apply());
            Assert.NotNull(port.PR03BeamAreaOverride);
            Assert.True(applier.Revert());
            Assert.Null(port.PR03BeamAreaOverride);
            Assert.Empty(runtime.Diagnostics);
        }

        private static bool Reuse(PrayerRuntimeStatePort port, object area)
        {
            port.BeginPR03BeamAreaSpawn();
            try
            {
                return port.SynchronizePR03BeamAreaOnReuse(area);
            }
            finally
            {
                port.EndPR03BeamAreaSpawn();
            }
        }

        private static Fixture CreateFixture(string nativeId = Pr03, bool isPrayer = true)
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
            float? timeBetweenTicks = null,
            float? loopSeconds = null,
            bool? unavoidable = null,
            float? groundDetectionRange = null)
        {
            return new PrayerRuntimeTuning
            {
                pr03 = new PR03PrayerRuntimeTuning
                {
                    timeBetweenTicks = timeBetweenTicks,
                    loopSeconds = loopSeconds,
                    unavoidable = unavoidable,
                    groundDetectionRange = groundDetectionRange,
                },
            };
        }

        private static PrayerRuntimeTuning TuningForField(string field, float value)
        {
            switch (field)
            {
                case "timeBetweenTicks":
                    return Tuning(timeBetweenTicks: value);
                case "loopSeconds":
                    return Tuning(loopSeconds: value);
                case "groundDetectionRange":
                    return Tuning(groundDetectionRange: value);
                default:
                    throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown PR03 field.");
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
