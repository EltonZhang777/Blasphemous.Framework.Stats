using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using System;
using System.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Exercises the Prayer runtime-state port against the fake host: publication, PR04 gate
    /// isolation, capture and restoration, ownership conflicts, recreation, and lost owners.
    /// </summary>
    public sealed class PrayerRuntimeStatePortTests
    {
        private const string Pr04 = "PR04";

        [Fact]
        public void AbsentOverrideIsBehaviorNeutral()
        {
            Fixture f = CreateFixture();

            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.False(f.Port.TryGetPR04EquippedSwordLifeDrain(out _));
            Assert.False(f.Port.TryBeginPR04EquippedSwordDrainRead());
            f.Port.EndPR04EquippedSwordDrainRead();

            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Empty(f.Runtime.Calls);
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.False(f.Port.HasPendingRestoration);
        }

        [Fact]
        public void AcquireCapturesOriginalBeforeFirstWriteAndReadScopeRestoresIt()
        {
            Fixture f = CreateFixture();

            PrayerRuntimeApplyResult result = f.Port.Acquire(f.Owner, f.Target, Pr04, Tuning(0.5f));

            Assert.True(result.Published);
            Assert.False(result.Rejected);
            Assert.False(result.RuntimePending);
            Assert.False(result.AlreadyApplied);
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Equal(0.5f, f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.True(f.Port.TryGetPR04EquippedSwordLifeDrain(out float published));
            Assert.Equal(0.5f, published);
            Assert.Equal(1, f.Runtime.ReadCount);
            Assert.Equal(new[] { "read-drain:0.25" }, f.Runtime.Calls);

            Assert.True(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.Equal(0.5f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Equal(5000f, 100f * f.Controller.LifeDrainedByPrayerUse * 100f);

            f.Port.EndPR04EquippedSwordDrainRead();

            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Equal(2500f, 100f * f.Controller.LifeDrainedByPrayerUse * 100f);
            Assert.Equal(
                new[] { "read-drain:0.25", "write-drain:0.5", "write-drain:0.25" },
                f.Runtime.Calls);
            Assert.Equal(0.5f, f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.True(f.Port.TryGetPR04EquippedSwordLifeDrain(out published));
            Assert.Equal(0.5f, published);
        }

        [Fact]
        public void ExplicitZeroIsPublishedAndDistinctFromOmission()
        {
            Fixture active = CreateFixture();
            PrayerRuntimeApplyResult result = active.Port.Acquire(active.Owner, active.Target, Pr04, Tuning(0f));

            Assert.True(result.Published);
            Assert.True(active.Port.PR04EquippedSwordLifeDrainOverride.HasValue);
            Assert.Equal(0f, active.Port.PR04EquippedSwordLifeDrainOverride ?? -1f);
            Assert.True(active.Port.TryGetPR04EquippedSwordLifeDrain(out float coefficient));
            Assert.Equal(0f, coefficient);
            Assert.True(active.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.Equal(0f, active.Controller.LifeDrainedByPrayerUse);
            Assert.Equal(0f, 100f * active.Controller.LifeDrainedByPrayerUse * 100f);
            active.Port.EndPR04EquippedSwordDrainRead();
            Assert.Equal(0.25f, active.Controller.LifeDrainedByPrayerUse);

            Fixture omitted = CreateFixture();
            PrayerRuntimeApplyResult noOverride =
                omitted.Port.Acquire(omitted.Owner, omitted.Target, Pr04, Tuning(null));

            Assert.False(noOverride.Published);
            Assert.False(noOverride.Rejected);
            Assert.False(noOverride.RuntimePending);
            Assert.False(noOverride.AlreadyApplied);
            Assert.Null(omitted.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.False(omitted.Port.TryGetPR04EquippedSwordLifeDrain(out _));
            Assert.False(omitted.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.Equal(0.25f, omitted.Controller.LifeDrainedByPrayerUse);
            Assert.Empty(omitted.Runtime.Calls);
        }

        [Fact]
        public void NonPrayerAndMismatchedPrayerAreRejectedWithConcreteDiagnostics()
        {
            Fixture otherPrayer = CreateFixture(nativeId: "PR12");
            PrayerRuntimeApplyResult mismatch =
                otherPrayer.Port.Acquire(otherPrayer.Owner, otherPrayer.Target, "PR12", Tuning(0.5f));

            Assert.True(mismatch.Rejected);
            Assert.False(mismatch.Published);
            Assert.Null(otherPrayer.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Empty(otherPrayer.Runtime.Calls);
            string mismatchDiagnostic = Assert.Single(otherPrayer.Runtime.Diagnostics);
            Assert.Contains("PR12", mismatchDiagnostic);
            Assert.Contains("PR04", mismatchDiagnostic);
            Assert.Contains("equipped-sword Life-drain coefficient", mismatchDiagnostic);
            Assert.Contains("never remapped", mismatchDiagnostic);

            Fixture nonPrayer = CreateFixture(isPrayer: false);
            PrayerRuntimeApplyResult rejected =
                nonPrayer.Port.Acquire(nonPrayer.Owner, nonPrayer.Target, Pr04, Tuning(0.5f));

            Assert.True(rejected.Rejected);
            Assert.Null(nonPrayer.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Empty(nonPrayer.Runtime.Calls);
            string nonPrayerDiagnostic = Assert.Single(nonPrayer.Runtime.Diagnostics);
            Assert.Contains(Pr04, nonPrayerDiagnostic);
            Assert.Contains("valid only on a native Prayer", nonPrayerDiagnostic);
        }

        [Fact]
        public void InvalidCoefficientsAreRejectedWithoutPublishingOrWriting()
        {
            foreach (float invalid in new[] { -0.001f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                Fixture f = CreateFixture();
                PrayerRuntimeApplyResult result = f.Port.Acquire(f.Owner, f.Target, Pr04, Tuning(invalid));

                Assert.True(result.Rejected);
                Assert.False(result.Published);
                Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
                Assert.False(f.Port.HasPendingRestoration);
                Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
                Assert.Empty(f.Runtime.Calls);
                string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                Assert.Contains("equipped-sword Life-drain coefficient", diagnostic);
                Assert.Contains("must be a finite, non-negative number", diagnostic);
                Assert.False(f.Port.TryBeginPR04EquippedSwordDrainRead());
            }
        }

        [Fact]
        public void RepeatedAcquireAndReleaseAreIdempotentAndRestoreTheCapturedOriginal()
        {
            Fixture f = CreateFixture();
            PrayerRuntimeApplyResult first = f.Port.Acquire(f.Owner, f.Target, Pr04, Tuning(0.5f));
            PrayerRuntimeApplyResult repeated = f.Port.Acquire(f.Owner, f.Target, Pr04, Tuning(0.5f));

            Assert.True(first.Published);
            Assert.True(repeated.Published);
            Assert.True(repeated.AlreadyApplied);
            Assert.Equal(1, f.Runtime.ReadCount);
            Assert.Equal(new[] { "read-drain:0.25" }, f.Runtime.Calls);
            Assert.Empty(f.Runtime.Diagnostics);

            PrayerRuntimeApplyResult updated = f.Port.Acquire(f.Owner, f.Target, Pr04, Tuning(0.75f));

            Assert.True(updated.Published);
            Assert.False(updated.AlreadyApplied);
            Assert.Equal(1, f.Runtime.ReadCount);
            Assert.Equal(new[] { "read-drain:0.25" }, f.Runtime.Calls);
            Assert.Equal(0.75f, f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.True(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.Equal(0.75f, f.Controller.LifeDrainedByPrayerUse);
            f.Port.EndPR04EquippedSwordDrainRead();
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.HadBinding);
            Assert.True(released.Restored);
            Assert.False(released.RuntimePending);
            Assert.Null(released.Diagnostic);
            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            int callCount = f.Runtime.Calls.Count;

            PrayerRuntimeReleaseResult again = f.Port.Release(f.Owner);

            Assert.False(again.HadBinding);
            Assert.True(again.Restored);
            Assert.False(again.RuntimePending);
            Assert.Equal(callCount, f.Runtime.Calls.Count);
            Assert.False(f.Port.TryBeginPR04EquippedSwordDrainRead());

            PrayerRuntimeApplyResult reapplied = f.Port.Acquire(f.Owner, f.Target, Pr04, Tuning(0.4f));

            Assert.True(reapplied.Published);
            Assert.Equal(2, f.Runtime.ReadCount);
            Assert.Equal("read-drain:0.25", f.Runtime.Calls.Last());
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void ConflictingOwnerCannotReplaceThePublishedOverride()
        {
            Fixture f = CreateFixture();
            f.Port.Acquire(f.Owner, f.Target, Pr04, Tuning(0.5f));
            var otherOwner = new object();

            PrayerRuntimeApplyResult conflict =
                f.Port.Acquire(otherOwner, f.Target, Pr04, Tuning(0.9f));

            Assert.True(conflict.Rejected);
            Assert.Equal(0.5f, f.Port.PR04EquippedSwordLifeDrainOverride);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR04", diagnostic);
            Assert.Contains("already owned by another active patch", diagnostic);
            Assert.True(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.Equal(0.5f, f.Controller.LifeDrainedByPrayerUse);
            f.Port.EndPR04EquippedSwordDrainRead();
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);

            PrayerRuntimeReleaseResult losingRelease = f.Port.Release(otherOwner);

            Assert.False(losingRelease.HadBinding);
            Assert.Equal(0.5f, f.Port.PR04EquippedSwordLifeDrainOverride);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
        }

        [Fact]
        public void ReleaseDuringAnOpenReadScopeStopsTheOverrideAndRestoresOnce()
        {
            Fixture f = CreateFixture();
            f.Port.Acquire(f.Owner, f.Target, Pr04, Tuning(0.5f));
            Assert.True(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.Equal(0.5f, f.Controller.LifeDrainedByPrayerUse);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.Restored);
            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            f.Port.EndPR04EquippedSwordDrainRead();

            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Equal(
                new[] { "read-drain:0.25", "write-drain:0.5", "write-drain:0.25" },
                f.Runtime.Calls);
            Assert.False(f.Port.TryBeginPR04EquippedSwordDrainRead());
        }

        [Fact]
        public void RecreatedTargetResetsStaleOwnershipAndCapturesTheNewTarget()
        {
            Fixture f = CreateFixture();
            f.Port.Acquire(f.Owner, f.Target, Pr04, Tuning(0.5f));

            f.Items.RemoveTarget(Pr04);
            FakeItemTarget recreated = f.Items.AddTarget(Pr04, isPrayer: true);
            f.Controller.LifeDrainedByPrayerUse = 0.4f;

            f.Port.ForgetForRecreatedTarget(f.Owner);

            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.False(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.False(f.Port.HasPendingRestoration);
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.Equal(0.4f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Equal(new[] { "read-drain:0.25" }, f.Runtime.Calls);

            PrayerRuntimeApplyResult applied = f.Port.Acquire(f.Owner, recreated, Pr04, Tuning(0.75f));

            Assert.True(applied.Published);
            Assert.Equal(2, f.Runtime.ReadCount);
            Assert.Equal("read-drain:0.4", f.Runtime.Calls.Last());
            Assert.Equal(0.75f, f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.True(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.Equal(0.75f, f.Controller.LifeDrainedByPrayerUse);
            f.Port.EndPR04EquippedSwordDrainRead();
            Assert.Equal(0.4f, f.Controller.LifeDrainedByPrayerUse);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(0.4f, f.Controller.LifeDrainedByPrayerUse);
        }

        [Fact]
        public void MissingControllerBeforeCaptureIsRuntimePending()
        {
            Fixture f = CreateFixture(installController: false);

            PrayerRuntimeApplyResult result = f.Port.Acquire(f.Owner, f.Target, Pr04, Tuning(0.5f));

            Assert.True(result.RuntimePending);
            Assert.False(result.Published);
            Assert.False(result.Rejected);
            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.True(f.Port.HasPendingRestoration);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Calls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR04", diagnostic);
            Assert.Contains("equipped-sword Life-drain coefficient", diagnostic);
            Assert.Contains("runtime-pending", diagnostic);
            Assert.False(f.Port.Release(f.Owner).HadBinding);
        }

        [Fact]
        public void LostTargetOnReleaseRestoresTheLiveFieldButReportsRuntimePending()
        {
            Fixture f = CreateFixture();
            f.Port.Acquire(f.Owner, f.Target, Pr04, Tuning(0.5f));
            f.Items.RemoveTarget(Pr04);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner, targetReachable: false);

            Assert.True(released.HadBinding);
            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Same(diagnostic, released.Diagnostic);
            Assert.Contains("PR04", diagnostic);
            Assert.Contains("equipped-sword Life-drain coefficient", diagnostic);
            Assert.Contains("target is destroyed or replaced", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);
            Assert.False(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.Equal(1, f.Runtime.Calls.Count(call => call.StartsWith("write-drain:")));
        }

        [Fact]
        public void ReacquiringAfterTargetWasLostReportsRuntimePendingAndStopsPublishing()
        {
            Fixture f = CreateFixture();
            Assert.True(f.Port.Acquire(f.Owner, f.Target, Pr04, Tuning(0.5f)).Published);
            f.Items.RemoveTarget(Pr04);

            PrayerRuntimeApplyResult result =
                f.Port.Acquire(f.Owner, f.Target, Pr04, Tuning(0.5f));

            Assert.True(result.RuntimePending);
            Assert.False(result.Published);
            Assert.False(result.Rejected);
            Assert.False(result.AlreadyApplied);
            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.False(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Equal(new[] { "read-drain:0.25" }, f.Runtime.Calls);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR04", diagnostic);
            Assert.Contains("equipped-sword Life-drain coefficient", diagnostic);
            Assert.Contains("target is destroyed", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.False(released.HadBinding);
            Assert.Equal(1, f.Runtime.Calls.Count);
        }

        [Fact]
        public void FirstAcquireOnAnAlreadyLostTargetIsRejectedWithTheNativePrayerName()
        {
            Fixture f = CreateFixture();
            f.Items.RemoveTarget(Pr04);

            PrayerRuntimeApplyResult result =
                f.Port.Acquire(f.Owner, f.Target, Pr04, Tuning(0.5f));

            Assert.True(result.Rejected);
            Assert.False(result.RuntimePending);
            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.False(f.Port.HasPendingRestoration);
            Assert.Empty(f.Runtime.Calls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR04", diagnostic);
            Assert.Contains("target is destroyed or unreachable", diagnostic);
        }

        [Fact]
        public void ReplacedControllerOnReleaseReportsRuntimePendingWithoutWritingEitherController()
        {
            Fixture f = CreateFixture();
            FakeSwordController originalController = f.Controller;
            f.Port.Acquire(f.Owner, f.Target, Pr04, Tuning(0.5f));
            FakeSwordController replacement = f.Runtime.InstallSwordController(0.4f);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.HadBinding);
            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(0.25f, originalController.LifeDrainedByPrayerUse);
            Assert.Equal(0.4f, replacement.LifeDrainedByPrayerUse);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Same(diagnostic, released.Diagnostic);
            Assert.Contains("PR04", diagnostic);
            Assert.Contains("equipped-sword Life-drain coefficient", diagnostic);
            Assert.Contains("controller is destroyed, replaced, or unreachable", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);
            Assert.Equal(new[] { "read-drain:0.25" }, f.Runtime.Calls);
            Assert.False(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.False(f.Port.Release(f.Owner).HadBinding);
        }

        [Fact]
        public void LostControllerDuringNativeReadRemovesTheOverrideAndReportsRuntimePending()
        {
            Fixture f = CreateFixture();
            f.Port.Acquire(f.Owner, f.Target, Pr04, Tuning(0.5f));
            Assert.True(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.Equal(0.5f, f.Controller.LifeDrainedByPrayerUse);

            f.Runtime.DestroySwordController();
            f.Port.EndPR04EquippedSwordDrainRead();

            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(0.5f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR04", diagnostic);
            Assert.Contains("equipped-sword Life-drain coefficient", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);
            Assert.False(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.False(f.Port.Release(f.Owner).HadBinding);
        }

        [Fact]
        public void LostTargetBeforeNativeReadRemovesTheOverrideWithoutWriting()
        {
            Fixture f = CreateFixture();
            f.Port.Acquire(f.Owner, f.Target, Pr04, Tuning(0.5f));
            f.Items.RemoveTarget(Pr04);

            Assert.False(f.Port.TryBeginPR04EquippedSwordDrainRead());

            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR04", diagnostic);
            Assert.Contains("equipped-sword Life-drain coefficient", diagnostic);
            Assert.Contains("target is destroyed or replaced", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);
            Assert.Equal(new[] { "read-drain:0.25" }, f.Runtime.Calls);
            f.Port.EndPR04EquippedSwordDrainRead();
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
        }

        [Fact]
        public void LostOldControllerAcrossRecreationIsPendingWhileTheNewTargetIsPublished()
        {
            Fixture f = CreateFixture();
            FakeSwordController oldController = f.Controller;
            f.Port.Acquire(f.Owner, f.Target, Pr04, Tuning(0.5f));
            f.Items.RemoveTarget(Pr04);
            FakeItemTarget recreated = f.Items.AddTarget(Pr04, isPrayer: true);
            FakeSwordController newController = f.Runtime.InstallSwordController(0.4f);

            f.Port.ForgetForRecreatedTarget(f.Owner);

            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string lostDiagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR04", lostDiagnostic);
            Assert.Contains("equipped-sword Life-drain coefficient", lostDiagnostic);
            Assert.Contains("recreated Prayer target", lostDiagnostic);
            Assert.Contains("runtime result is pending", lostDiagnostic);
            Assert.Equal(0.25f, oldController.LifeDrainedByPrayerUse);
            Assert.Equal(0.4f, newController.LifeDrainedByPrayerUse);

            PrayerRuntimeApplyResult applied = f.Port.Acquire(f.Owner, recreated, Pr04, Tuning(0.75f));

            Assert.True(applied.Published);
            Assert.Equal(0.75f, f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.True(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.Equal(0.75f, newController.LifeDrainedByPrayerUse);
            Assert.Equal(0.25f, oldController.LifeDrainedByPrayerUse);
            f.Port.EndPR04EquippedSwordDrainRead();
            Assert.Equal(0.4f, newController.LifeDrainedByPrayerUse);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(0.4f, newController.LifeDrainedByPrayerUse);
            Assert.Equal(1, f.Port.PendingRestorationCount);
        }

        private static Fixture CreateFixture(bool installController = true, string nativeId = Pr04, bool isPrayer = true)
        {
            var items = new FakeItemPatchHost();
            FakeItemTarget target = items.AddTarget(nativeId, isPrayer);
            var runtime = new FakePrayerRuntimeHost();
            FakeSwordController controller = installController
                ? runtime.InstallSwordController(0.25f)
                : null!;
            return new Fixture
            {
                Items = items,
                Target = target,
                Runtime = runtime,
                Controller = controller,
                Port = new PrayerRuntimeStatePort(runtime),
            };
        }

        private static PrayerRuntimeTuning Tuning(float? coefficient)
        {
            return new PrayerRuntimeTuning
            {
                pr04 = new PR04PrayerRuntimeTuning
                {
                    equippedSwordLifeDrainCoefficient = coefficient,
                },
            };
        }

        private sealed class Fixture
        {
            internal object Owner { get; } = new object();
            internal FakeItemPatchHost Items { get; set; } = null!;
            internal FakeItemTarget Target { get; set; } = null!;
            internal FakePrayerRuntimeHost Runtime { get; set; } = null!;
            internal FakeSwordController Controller { get; set; } = null!;
            internal PrayerRuntimeStatePort Port { get; set; } = null!;
        }
    }
}
