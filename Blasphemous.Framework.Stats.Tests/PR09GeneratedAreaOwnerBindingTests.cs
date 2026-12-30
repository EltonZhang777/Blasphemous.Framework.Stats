using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using System;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers PR09's generated storm-area binding: typed nullable inputs on runtimeTuning.pr09,
    /// publication without immediate writes, capture on the first scoped reuse, next-use updates
    /// without recapture, multiple identity-keyed areas, scope/controller isolation from PR03 and
    /// other boss attacks, dirty restore, idempotence, conflicts, recreation and lost owners.
    /// </summary>
    public sealed class PR09GeneratedAreaOwnerBindingTests
    {
        private const string Pr09 = "PR09";
        private const string AreaState = "generated storm-area damage, tick interval, loop duration and unavoidability";
        private const float NativeDamage = 20f;
        private const float NativeTick = 0.12f;
        private const float NativeLoop = 0.5f;
        private const bool NativeUnavoidable = true;

        [Fact]
        public void AcquirePublishesWithoutImmediateWriteAndFirstScopedReuseCapturesThenAppliesAllInputs()
        {
            Fixture f = CreateFixture();
            FakePR09GeneratedArea area = f.Runtime.InstallPR09GeneratedArea();

            PrayerRuntimeApplyResult acquired = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr09,
                Tuning(30f, 0.25f, 1.25f, false));

            Assert.True(acquired.Published);
            Assert.NotNull(f.Port.PR09GeneratedAreaOverride);
            Assert.Equal(30f, f.Port.PR09GeneratedAreaOverride!.Damage);
            Assert.Equal(0.25f, f.Port.PR09GeneratedAreaOverride.TimeBetweenTicks);
            Assert.Equal(1.25f, f.Port.PR09GeneratedAreaOverride.LoopSeconds);
            Assert.False(f.Port.PR09GeneratedAreaOverride.Unavoidable);
            Assert.Equal(0, f.Port.PR09GeneratedAreaOwnerCount);
            Assert.Empty(f.Runtime.Calls);
            Assert.Empty(f.Runtime.RouteCalls);
            Assert.Empty(f.Runtime.Diagnostics);

            bool handled = Reuse(f.Port, f.Controller, area);

            Assert.True(handled);
            Assert.Equal(30f, area.Damage);
            Assert.Equal(0.25f, area.TimeBetweenTicks);
            Assert.Equal(1.25f, area.LoopSeconds);
            Assert.False(area.Unavoidable);
            Assert.Equal(1, f.Runtime.PR09AreaReadCount);
            Assert.Equal(PR09GeneratedAreaFields.All, Assert.Single(f.Runtime.PR09AreaWriteMasks));
            Assert.Equal(1, f.Port.PR09GeneratedAreaOwnerCount);
            Assert.Equal("read-pr09-area:20:0.12:0.5:true", f.Runtime.RouteCalls[0]);
            Assert.Equal(
                "write-pr09-area:" + PR09GeneratedAreaFields.All + ":30:0.25:1.25:false",
                f.Runtime.RouteCalls[1]);
            Assert.False(f.Port.IsPR09GeneratedAreaSpawnActive);

            // The same instance and publication on its next use is a no-op: no read or write.
            Assert.True(Reuse(f.Port, f.Controller, area));
            Assert.Equal(1, f.Runtime.PR09AreaReadCount);
            Assert.Single(f.Runtime.PR09AreaWriteMasks);
        }

        [Fact]
        public void ChangesWaitForTheNextReuseWithoutRecaptureAndReleaseRestoresOnlyDirtyInputs()
        {
            Fixture f = CreateFixture();
            FakePR09GeneratedArea area = f.Runtime.InstallPR09GeneratedArea();
            f.Port.Acquire(f.Owner, f.Target, Pr09, Tuning(30f, 0.25f, 1.25f, false));
            Assert.True(Reuse(f.Port, f.Controller, area));

            PrayerRuntimeApplyResult repeated = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr09,
                Tuning(30f, 0.25f, 1.25f, false));
            Assert.True(repeated.AlreadyApplied);
            Assert.Single(f.Runtime.PR09AreaWriteMasks);

            PrayerRuntimeApplyResult updated = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr09,
                Tuning(45f, 0.4f, 1.5f, true));
            Assert.True(updated.Published);
            Assert.False(updated.AlreadyApplied);

            // The live instance keeps its current-use values until the next generated-area reuse.
            Assert.Equal(30f, area.Damage);
            Assert.Equal(0.25f, area.TimeBetweenTicks);
            Assert.Equal(1.25f, area.LoopSeconds);
            Assert.False(area.Unavoidable);
            Assert.Equal(1, f.Runtime.PR09AreaReadCount);

            Assert.True(Reuse(f.Port, f.Controller, area));
            Assert.Equal(45f, area.Damage);
            Assert.Equal(0.4f, area.TimeBetweenTicks);
            Assert.Equal(1.5f, area.LoopSeconds);
            Assert.True(area.Unavoidable);
            Assert.Equal(1, f.Runtime.PR09AreaReadCount);
            Assert.Equal(2, f.Runtime.PR09AreaWriteMasks.Count);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.HadBinding);
            Assert.True(released.Restored);
            Assert.Equal(NativeDamage, area.Damage);
            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Equal(NativeLoop, area.LoopSeconds);
            Assert.Equal(NativeUnavoidable, area.Unavoidable);
            // Unavoidable was returned to its captured original (true), so it is no longer dirty.
            Assert.Equal(
                PR09GeneratedAreaFields.Damage
                    | PR09GeneratedAreaFields.TimeBetweenTicks
                    | PR09GeneratedAreaFields.LoopSeconds,
                Assert.Single(f.Runtime.PR09AreaRestoreMasks));
            Assert.Equal(0, f.Port.PR09GeneratedAreaOwnerCount);
            Assert.Null(f.Port.PR09GeneratedAreaOverride);

            PrayerRuntimeReleaseResult again = f.Port.Release(f.Owner);
            Assert.False(again.HadBinding);
            Assert.True(again.Restored);
            Assert.Single(f.Runtime.PR09AreaRestoreMasks);

            // Revert removed the publication: future reuse is behavior-neutral.
            Assert.False(Reuse(f.Port, f.Controller, area));
            Assert.Equal(2, f.Runtime.PR09AreaWriteMasks.Count);
            Assert.Equal(NativeDamage, area.Damage);
            Assert.Null(f.Port.PR09GeneratedAreaOverride);

            PrayerRuntimeApplyResult reapplied = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr09,
                Tuning(timeBetweenTicks: 0.4f, loopSeconds: 1.5f));
            Assert.True(reapplied.Published);
            Assert.True(Reuse(f.Port, f.Controller, area));
            Assert.Equal(NativeDamage, area.Damage);
            Assert.Equal(0.4f, area.TimeBetweenTicks);
            Assert.Equal(1.5f, area.LoopSeconds);
            Assert.Equal(NativeUnavoidable, area.Unavoidable);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Equal(NativeLoop, area.LoopSeconds);
        }

        [Fact]
        public void PartialOverrideLeavesOmittedNativeAndExplicitZeroAndFalseAreOverrides()
        {
            Fixture f = CreateFixture();
            FakePR09GeneratedArea area = f.Runtime.InstallPR09GeneratedArea();
            f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr09,
                Tuning(damage: 0f, loopSeconds: 2.5f, unavoidable: false));

            Assert.True(Reuse(f.Port, f.Controller, area));
            Assert.Equal(0f, area.Damage);
            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Equal(2.5f, area.LoopSeconds);
            Assert.False(area.Unavoidable);
            Assert.Equal(
                PR09GeneratedAreaFields.Damage
                    | PR09GeneratedAreaFields.LoopSeconds
                    | PR09GeneratedAreaFields.Unavoidable,
                Assert.Single(f.Runtime.PR09AreaWriteMasks));

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(NativeDamage, area.Damage);
            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Equal(NativeLoop, area.LoopSeconds);
            Assert.Equal(NativeUnavoidable, area.Unavoidable);
            Assert.Equal(
                PR09GeneratedAreaFields.Damage
                    | PR09GeneratedAreaFields.LoopSeconds
                    | PR09GeneratedAreaFields.Unavoidable,
                Assert.Single(f.Runtime.PR09AreaRestoreMasks));
        }

        [Fact]
        public void SuppliedValueEqualToTheCapturedOriginalIsNotWrittenOrRestored()
        {
            Fixture f = CreateFixture();
            FakePR09GeneratedArea area = f.Runtime.InstallPR09GeneratedArea();
            f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr09,
                Tuning(NativeDamage, NativeTick, NativeLoop, NativeUnavoidable));

            Assert.True(Reuse(f.Port, f.Controller, area));
            Assert.Equal(NativeDamage, area.Damage);
            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Empty(f.Runtime.PR09AreaWriteMasks);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.HadBinding);
            Assert.True(released.Restored);
            Assert.Empty(f.Runtime.PR09AreaRestoreMasks);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void SpawnScopeIsControllerConstrainedDepthCountedAndClamped()
        {
            Fixture f = CreateFixture();
            FakePR09GeneratedArea area = f.Runtime.InstallPR09GeneratedArea();

            // No published PR09 binding: scope and reuse are behavior-neutral.
            Assert.False(f.Port.IsPR09GeneratedAreaSpawnActive);
            Assert.False(f.Port.TryBeginPR09GeneratedAreaSpawn(f.Controller));
            Assert.False(f.Port.IsPR09GeneratedAreaSpawnActive);
            f.Port.EndPR09GeneratedAreaSpawn();
            Assert.False(f.Port.SynchronizePR09GeneratedAreaOnReuse(area));
            Assert.Equal(0, f.Runtime.PR09AreaReadCount);
            Assert.Empty(f.Runtime.RouteCalls);
            Assert.Empty(f.Runtime.Diagnostics);

            f.Port.Acquire(f.Owner, f.Target, Pr09, Tuning(30f, 0.25f, 1.25f, false));

            // A different controller that shares BossAreaSummonAttack (for example PR03's beam
            // controller or a boss attack) cannot enter the PR09 spawn scope.
            var otherController = new FakePR09StormController(2f, 2f, 10, 1f, 20);
            Assert.False(f.Port.TryBeginPR09GeneratedAreaSpawn(otherController));
            Assert.False(f.Port.TryBeginPR09GeneratedAreaSpawn(null!));
            Assert.False(f.Port.IsPR09GeneratedAreaSpawnActive);
            Assert.False(f.Port.SynchronizePR09GeneratedAreaOnReuse(area));
            Assert.Equal(NativeDamage, area.Damage);
            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Equal(0, f.Runtime.PR09AreaReadCount);
            Assert.Empty(f.Runtime.RouteCalls);
            Assert.Empty(f.Runtime.Diagnostics);

            Assert.True(f.Port.TryBeginPR09GeneratedAreaSpawn(f.Controller));
            Assert.True(f.Port.TryBeginPR09GeneratedAreaSpawn(f.Controller));
            Assert.True(f.Port.IsPR09GeneratedAreaSpawnActive);
            f.Port.EndPR09GeneratedAreaSpawn();
            Assert.True(f.Port.IsPR09GeneratedAreaSpawnActive);
            f.Port.EndPR09GeneratedAreaSpawn();
            Assert.False(f.Port.IsPR09GeneratedAreaSpawnActive);
            f.Port.EndPR09GeneratedAreaSpawn();
            Assert.False(f.Port.IsPR09GeneratedAreaSpawnActive);
            Assert.Empty(f.Runtime.Diagnostics);

            // A destroyed controller is never treated as the live PR09 storm controller.
            f.Runtime.DestroyPR09Controller();
            Assert.False(f.Port.TryBeginPR09GeneratedAreaSpawn(f.Controller));
            Assert.False(f.Port.IsPR09GeneratedAreaSpawnActive);
        }

        [Fact]
        public void UnpatchedAndOtherPrayerReuseIsIsolatedFromTheActivePR09Binding()
        {
            Fixture noBinding = CreateFixture();
            FakePR09GeneratedArea unpatchedArea = noBinding.Runtime.InstallPR09GeneratedArea();
            Assert.False(Reuse(noBinding.Port, noBinding.Controller, unpatchedArea));
            Assert.Equal(NativeDamage, unpatchedArea.Damage);
            Assert.Equal(NativeTick, unpatchedArea.TimeBetweenTicks);
            Assert.Equal(NativeLoop, unpatchedArea.LoopSeconds);
            Assert.True(unpatchedArea.Unavoidable);
            Assert.Equal(0, noBinding.Runtime.PR09AreaReadCount);
            Assert.Empty(noBinding.Runtime.PR09AreaWriteMasks);
            Assert.Empty(noBinding.Runtime.Diagnostics);

            Fixture f = CreateFixture();
            FakePR09GeneratedArea area = f.Runtime.InstallPR09GeneratedArea();
            f.Port.Acquire(f.Owner, f.Target, Pr09, Tuning(30f, 0.25f, 1.25f, false));

            // Native PR09 updates its storm/controller binding independently from the generated
            // area binding; both may coexist without reaching PR03 beam areas.
            FakePR03BeamArea pr03Area = f.Runtime.InstallPR03BeamArea();
            f.Port.Acquire(
                new object(),
                new FakeItemTarget("PR03", true),
                "PR03",
                new PrayerRuntimeTuning
                {
                    pr03 = new PR03PrayerRuntimeTuning { timeBetweenTicks = 0.5f },
                });

            Assert.True(Reuse(f.Port, f.Controller, area));
            Assert.Equal(30f, area.Damage);
            Assert.Equal(1, f.Runtime.PR09AreaReadCount);
            Assert.Equal(0, f.Runtime.PR03ReadCount);
            Assert.Equal(0.28f, pr03Area.TimeBetweenTicks);
            Assert.Empty(f.Runtime.PR03WriteMasks);

            f.Port.BeginPR03BeamAreaSpawn();
            try
            {
                Assert.True(f.Port.SynchronizePR03BeamAreaOnReuse(pr03Area));
            }
            finally
            {
                f.Port.EndPR03BeamAreaSpawn();
            }

            Assert.Equal(0.5f, pr03Area.TimeBetweenTicks);
            Assert.Equal(1, f.Runtime.PR03ReadCount);
            Assert.Equal(30f, area.Damage);
            Assert.Equal(1, f.Runtime.PR09AreaReadCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void MultipleLiveInstancesAreCapturedAndRestoredIndependentlyByIdentity()
        {
            Fixture f = CreateFixture();
            FakePR09GeneratedArea first = f.Runtime.InstallPR09GeneratedArea(20f, 0.12f, 0.5f, true);
            FakePR09GeneratedArea second = f.Runtime.InstallPR09GeneratedArea(10f, 0.2f, 0.8f, false);
            f.Port.Acquire(f.Owner, f.Target, Pr09, Tuning(30f, 0.25f, 1.25f, false));

            Assert.True(Reuse(f.Port, f.Controller, first));
            Assert.True(Reuse(f.Port, f.Controller, second));

            Assert.Equal(30f, first.Damage);
            Assert.Equal(30f, second.Damage);
            Assert.Equal(0.25f, first.TimeBetweenTicks);
            Assert.Equal(0.25f, second.TimeBetweenTicks);
            Assert.Equal(2, f.Runtime.PR09AreaReadCount);
            Assert.Equal(2, f.Port.PR09GeneratedAreaOwnerCount);
            Assert.Equal(2, f.Runtime.PR09AreaWriteMasks.Count);

            Assert.False(f.Port.SynchronizePR09GeneratedAreaOnReuse(new object()));
            Assert.Empty(f.Runtime.Diagnostics);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.Restored);
            Assert.Equal(20f, first.Damage);
            Assert.Equal(0.12f, first.TimeBetweenTicks);
            Assert.Equal(0.5f, first.LoopSeconds);
            Assert.True(first.Unavoidable);
            Assert.Equal(10f, second.Damage);
            Assert.Equal(0.2f, second.TimeBetweenTicks);
            Assert.Equal(0.8f, second.LoopSeconds);
            Assert.False(second.Unavoidable);
            Assert.Equal(2, f.Runtime.PR09AreaRestoreMasks.Count);
            Assert.Equal(0, f.Port.PR09GeneratedAreaOwnerCount);
        }

        [Fact]
        public void ConflictingOwnerCannotReplaceThePublishedPR09Override()
        {
            Fixture f = CreateFixture();
            FakePR09GeneratedArea area = f.Runtime.InstallPR09GeneratedArea();
            f.Port.Acquire(f.Owner, f.Target, Pr09, Tuning(30f, 0.25f, 1.25f, false));
            Assert.True(Reuse(f.Port, f.Controller, area));

            object otherOwner = new object();
            PrayerRuntimeApplyResult conflict = f.Port.Acquire(
                otherOwner,
                f.Target,
                Pr09,
                Tuning(45f, 0.4f, 1.5f, true));

            Assert.True(conflict.Rejected);
            Assert.Equal(30f, f.Port.PR09GeneratedAreaOverride!.Damage);
            Assert.Equal(30f, area.Damage);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains(Pr09, diagnostic);
            Assert.Contains("already owned by another active patch", diagnostic);

            Assert.False(f.Port.Release(otherOwner).HadBinding);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(NativeDamage, area.Damage);
        }

        [Fact]
        public void DestroyedOwnerAtReleaseIsPendingWhileLiveOwnersRestore()
        {
            Fixture f = CreateFixture();
            FakePR09GeneratedArea live = f.Runtime.InstallPR09GeneratedArea(20f, 0.12f, 0.5f, true);
            FakePR09GeneratedArea lost = f.Runtime.InstallPR09GeneratedArea(10f, 0.2f, 0.8f, false);
            f.Port.Acquire(f.Owner, f.Target, Pr09, Tuning(30f, 0.25f, 1.25f, false));
            Assert.True(Reuse(f.Port, f.Controller, live));
            Assert.True(Reuse(f.Port, f.Controller, lost));

            f.Runtime.DestroyPR09GeneratedArea(lost);
            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.HadBinding);
            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.NotNull(released.Diagnostic);
            Assert.Contains(Pr09, released.Diagnostic);
            Assert.Contains(AreaState, released.Diagnostic);
            Assert.Contains("one generated storm-area owner", released.Diagnostic);
            Assert.Contains("destroyed, replaced, or unreachable", released.Diagnostic);
            Assert.Contains("runtime result is pending", released.Diagnostic);

            Assert.Equal(NativeDamage, live.Damage);
            Assert.Equal(NativeTick, live.TimeBetweenTicks);
            Assert.Equal(PR09GeneratedAreaFields.All, Assert.Single(f.Runtime.PR09AreaRestoreMasks));
            Assert.Equal(0, f.Port.PR09GeneratedAreaOwnerCount);
            Assert.Null(f.Port.PR09GeneratedAreaOverride);
            Assert.Equal(1, f.Port.PendingRestorationCount);

            PrayerRuntimeReleaseResult again = f.Port.Release(f.Owner);
            Assert.False(again.HadBinding);
            Assert.Equal(1, f.Port.PendingRestorationCount);
        }

        [Fact]
        public void DestroyedOwnerObservedAtTheReuseHookIsDiagnosedAndRemovedFromTheLedger()
        {
            Fixture f = CreateFixture();
            FakePR09GeneratedArea area = f.Runtime.InstallPR09GeneratedArea();
            f.Port.Acquire(f.Owner, f.Target, Pr09, Tuning(30f, 0.25f, 1.25f, false));
            Assert.True(Reuse(f.Port, f.Controller, area));

            f.Runtime.DestroyPR09GeneratedArea(area);
            bool handled = Reuse(f.Port, f.Controller, area);

            Assert.False(handled);
            Assert.Equal(0, f.Port.PR09GeneratedAreaOwnerCount);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains(Pr09, diagnostic);
            Assert.Contains(AreaState, diagnostic);
            Assert.Contains("could not be kept active", diagnostic);
            Assert.Contains("destroyed, replaced, or unreachable", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.HadBinding);
            Assert.True(released.Restored);
            Assert.Single(f.Runtime.Diagnostics);
            Assert.Empty(f.Runtime.PR09AreaRestoreMasks);
        }

        [Fact]
        public void ANewLiveInstanceAfterALostOwnerIsCapturedAndRestoredWhilePendingIsRetained()
        {
            Fixture f = CreateFixture();
            FakePR09GeneratedArea lost = f.Runtime.InstallPR09GeneratedArea();
            f.Port.Acquire(f.Owner, f.Target, Pr09, Tuning(30f, 0.25f, 1.25f, false));
            Assert.True(Reuse(f.Port, f.Controller, lost));
            f.Runtime.DestroyPR09GeneratedArea(lost);
            Assert.False(Reuse(f.Port, f.Controller, lost));

            FakePR09GeneratedArea replacement = f.Runtime.InstallPR09GeneratedArea(15f, 0.3f, 0.9f, false);
            Assert.True(Reuse(f.Port, f.Controller, replacement));
            Assert.Equal(30f, replacement.Damage);
            Assert.Equal(0.25f, replacement.TimeBetweenTicks);
            Assert.Equal(1.25f, replacement.LoopSeconds);
            Assert.False(replacement.Unavoidable);
            Assert.Equal(1, f.Port.PR09GeneratedAreaOwnerCount);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(15f, replacement.Damage);
            Assert.Equal(0.3f, replacement.TimeBetweenTicks);
            Assert.Equal(0.9f, replacement.LoopSeconds);
            Assert.False(replacement.Unavoidable);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.Single(f.Runtime.Diagnostics);
        }

        [Fact]
        public void RecreatedPrayerTargetRestoresLiveGeneratedOwnersBeforeTheNextAcquire()
        {
            Fixture f = CreateFixture();
            FakePR09GeneratedArea area = f.Runtime.InstallPR09GeneratedArea();
            f.Port.Acquire(f.Owner, f.Target, Pr09, Tuning(30f, 0.25f, 1.25f, false));
            Assert.True(Reuse(f.Port, f.Controller, area));
            Assert.Equal(30f, area.Damage);

            f.Port.ForgetForRecreatedTarget(f.Owner);

            Assert.Equal(NativeDamage, area.Damage);
            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Equal(NativeLoop, area.LoopSeconds);
            Assert.Equal(NativeUnavoidable, area.Unavoidable);
            Assert.Equal(0, f.Port.PR09GeneratedAreaOwnerCount);
            Assert.Null(f.Port.PR09GeneratedAreaOverride);
            Assert.Empty(f.Runtime.Diagnostics);

            var recreatedTarget = new FakeItemTarget(Pr09, true);
            PrayerRuntimeApplyResult reapplied = f.Port.Acquire(
                f.Owner,
                recreatedTarget,
                Pr09,
                Tuning(45f, 0.4f, 1.5f, false));
            Assert.True(reapplied.Published);

            Assert.True(Reuse(f.Port, f.Controller, area));
            Assert.Equal(45f, area.Damage);
            Assert.Equal(0.4f, area.TimeBetweenTicks);
            Assert.Equal(1.5f, area.LoopSeconds);
            Assert.False(area.Unavoidable);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(NativeDamage, area.Damage);
            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Equal(NativeLoop, area.LoopSeconds);
            Assert.Equal(NativeUnavoidable, area.Unavoidable);
        }

        [Fact]
        public void LostPrayerTargetAtAcquireRestoresLiveOwnersAndReportsPendingWithoutReplacingOverride()
        {
            Fixture f = CreateFixture();
            FakePR09GeneratedArea area = f.Runtime.InstallPR09GeneratedArea();
            f.Port.Acquire(f.Owner, f.Target, Pr09, Tuning(30f, 0.25f, 1.25f, false));
            Assert.True(Reuse(f.Port, f.Controller, area));
            f.Target.Alive = false;

            PrayerRuntimeApplyResult lost = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr09,
                Tuning(45f, 0.4f, 1.5f, false));

            Assert.True(lost.RuntimePending);
            Assert.False(lost.Published);
            Assert.False(lost.Rejected);
            Assert.Null(f.Port.PR09GeneratedAreaOverride);
            Assert.Equal(0, f.Port.PR09GeneratedAreaOwnerCount);
            Assert.Equal(NativeDamage, area.Damage);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains(Pr09, diagnostic);
            Assert.Contains("could not be kept active", diagnostic);
            Assert.Contains("patched Prayer target is destroyed or replaced", diagnostic);
        }

        [Fact]
        public void ApplierApplyAndRevertDriveOnlyThePR09GeneratedAreaBindingWithoutOwningTheStormRoute()
        {
            var runtime = new FakePrayerRuntimeHost();
            var items = new FakeItemPatchHost();
            items.AddTarget(Pr09, isPrayer: true);
            var port = new PrayerRuntimeStatePort(runtime);
            runtime.InstallPR09Controller(2f, 2f, 10, 1f, 20);
            InventoryItemData data = ReadBack(Serialize(new InventoryItemData(Pr09)
            {
                runtimeTuning = Tuning(30f, 0.25f, 1.25f, false),
            }));
            var applier = new ItemPatchApplier(data, items, port);
            FakePR09GeneratedArea area = runtime.InstallPR09GeneratedArea();

            Assert.True(applier.Apply());
            Assert.NotNull(port.PR09GeneratedAreaOverride);
            Assert.Equal(30f, port.PR09GeneratedAreaOverride!.Damage);
            Assert.False(port.HasPR09StormOverride);
            Assert.Equal(0, runtime.PR09AreaReadCount);
            Assert.Empty(runtime.RouteCalls);

            Assert.True(Reuse(port, runtime.PR09Controller, area));
            Assert.Equal(30f, area.Damage);
            Assert.Equal(0.25f, area.TimeBetweenTicks);
            Assert.Equal(1.25f, area.LoopSeconds);
            Assert.False(area.Unavoidable);

            Assert.True(applier.Revert());
            Assert.Null(port.PR09GeneratedAreaOverride);
            Assert.False(port.HasPR09StormOverride);
            Assert.Equal(NativeDamage, area.Damage);
            Assert.Equal(NativeTick, area.TimeBetweenTicks);
            Assert.Equal(NativeLoop, area.LoopSeconds);
            Assert.Equal(NativeUnavoidable, area.Unavoidable);
            Assert.Equal(1, runtime.PR09AreaReadCount);
            Assert.Single(runtime.PR09AreaRestoreMasks);
            Assert.Empty(runtime.Diagnostics);

            Assert.True(applier.Apply());
            Assert.NotNull(port.PR09GeneratedAreaOverride);
            Assert.True(applier.Revert());
            Assert.Null(port.PR09GeneratedAreaOverride);
            Assert.Empty(runtime.Diagnostics);
        }

        private static bool Reuse(PrayerRuntimeStatePort port, object controller, object area)
        {
            bool scope = port.TryBeginPR09GeneratedAreaSpawn(controller);
            try
            {
                return port.SynchronizePR09GeneratedAreaOnReuse(area);
            }
            finally
            {
                if (scope)
                    port.EndPR09GeneratedAreaSpawn();
            }
        }

        private static Fixture CreateFixture()
        {
            var runtime = new FakePrayerRuntimeHost();
            FakePR09StormController controller = runtime.InstallPR09Controller(2f, 2f, 10, 1f, 20);
            var target = new FakeItemTarget(Pr09, true);
            var port = new PrayerRuntimeStatePort(runtime);
            return new Fixture
            {
                Owner = new object(),
                Target = target,
                Runtime = runtime,
                Controller = controller,
                Port = port,
            };
        }

        private static PrayerRuntimeTuning Tuning(
            float? damage = null,
            float? timeBetweenTicks = null,
            float? loopSeconds = null,
            bool? unavoidable = null)
        {
            return new PrayerRuntimeTuning
            {
                pr09 = new PR09PrayerRuntimeTuning
                {
                    damage = damage,
                    timeBetweenTicks = timeBetweenTicks,
                    loopSeconds = loopSeconds,
                    unavoidable = unavoidable,
                },
            };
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
            internal FakePR09StormController Controller { get; set; } = null!;
            internal PrayerRuntimeStatePort Port { get; set; } = null!;
        }
    }
}
