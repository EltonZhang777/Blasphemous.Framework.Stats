using Blasphemous.Framework.Stats.Patches.PenitentReachPatches;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.PenitentStats;
using Blasphemous.Framework.Stats.StatsPatching.PenitentReach;
using Gameplay.GameControllers.Entities;
using Gameplay.GameControllers.Penitent.Attack;
using System;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Exercises the reach coordinator through its narrow host port: ownership, conflicts,
    /// legacy overlap, release/idempotence, unavailable targets, and the Harmony seam.
    /// </summary>
    public sealed class PenitentReachTests
    {
        [Fact]
        public void LegacyPatchWithoutOwnedClaimLeavesNativePathNeutralAndNeverCallsHost()
        {
            var host = new FakePenitentReachHost
            {
                CurrentTarget = new FakePenitentTarget("penitent", 0.1f),
            };
            PatchSession session = PenitentReachTestHelpers.CreateSession(host);
            PenitentStatsPatch legacyOnly = PenitentReachTestHelpers.CreateOwnedPatch("legacy-only", null);

            session.Register(legacyOnly);
            session.SetActive(legacyOnly, true);

            Assert.Equal(0, host.TotalCalls);
            Assert.Empty(PenitentReachTestHelpers.Diagnostics(session));
            Assert.False(session.Reach.TryGetFieldStatus(PenitentReachField.CriticalChance, out _));

            int rolls = 0;
            bool handled = PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach,
                new object(),
                () =>
                {
                    rolls++;
                    return 0f;
                },
                out float effective,
                out bool criticalHit);

            Assert.False(handled);
            Assert.False(criticalHit);
            Assert.Equal(0f, effective);
            Assert.Equal(0, rolls);
            Assert.Equal(0, host.TotalCalls);
        }

        [Fact]
        public void ActiveOwnedValueOverridesTheConsumerWithoutWritingNativeState()
        {
            var target = new FakePenitentTarget("penitent", 0.1f);
            var host = new FakePenitentReachHost { CurrentTarget = target };
            PatchSession session = PenitentReachTestHelpers.CreateSession(host);
            PenitentStatsPatch patch = PenitentReachTestHelpers.CreateOwnedPatch("owned-a", 0.75f);
            session.Register(patch);

            session.SetActive(patch, true);

            Assert.Equal(1, host.ReadNativeCalls);
            Assert.Equal(0.1f, target.NativeCriticalChance);
            PenitentReachDiagnostic applied = Assert.Single(PenitentReachTestHelpers.Diagnostics(session));
            Assert.Equal(PenitentReachOutcome.Applied, applied.Outcome);
            Assert.Equal("owned-a", applied.Patch);
            Assert.Equal("CriticalChance", applied.Field);
            Assert.Equal("owned-a", applied.CurrentOwner);
            Assert.Equal(0.75f, applied.EffectiveValue);
            Assert.True(applied.PendingNativeBoundary);
            Assert.Equal("gameplay-consumer", applied.Capability);

            Assert.True(session.Reach.TryGetFieldStatus(PenitentReachField.CriticalChance, out PenitentReachFieldStatus status));
            Assert.Equal("owned-a", status.CurrentOwner);
            Assert.Equal(0.75f, status.EffectiveValue);
            Assert.True(status.PendingNativeBoundary);
            Assert.True(status.HasLiveRelationship);
            Assert.Equal(0.1f, status.CapturedNativeBaseline);

            int diagnosticsBeforeReconcile = PenitentReachTestHelpers.Diagnostics(session).Count;
            session.ReconcilePenitentReach();
            Assert.Equal(diagnosticsBeforeReconcile, PenitentReachTestHelpers.Diagnostics(session).Count);
            Assert.Equal(1, host.ReadNativeCalls);

            Assert.True(PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach, new object(), () => 0.5f, out float effective, out bool hit));
            Assert.Equal(0.75f, effective);
            Assert.True(hit);
            Assert.Equal(2, host.ReadNativeCalls);
            Assert.Equal(0.1f, target.NativeCriticalChance);
            Assert.Equal(2, host.ReadAttributes.Count);
            Assert.DoesNotContain(host.ReadAttributes, attribute => attribute != EntityStats.StatsTypes.CriticalChance);

            PenitentReachDiagnostic bound = PenitentReachTestHelpers.Diagnostics(session).Last();
            Assert.Equal(PenitentReachOutcome.Applied, bound.Outcome);
            Assert.False(bound.PendingNativeBoundary);
            Assert.Equal(0.75f, bound.EffectiveValue);
            Assert.True(session.Reach.TryGetFieldStatus(PenitentReachField.CriticalChance, out status));
            Assert.False(status.PendingNativeBoundary);

            // A maintained setting change is picked up by the next native evaluation.
            patch.statsPatches[0].owned.attributes.criticalChance = 0.95f;
            session.ReconcilePenitentReach();
            PenitentReachDiagnostic changed = PenitentReachTestHelpers.Diagnostics(session).Last();
            Assert.Equal(PenitentReachOutcome.Applied, changed.Outcome);
            Assert.True(changed.PendingNativeBoundary);
            Assert.Equal("owned-value-changed", changed.Decision);
            Assert.Equal(0.95f, changed.EffectiveValue);
            Assert.Equal(2, host.ReadNativeCalls);

            Assert.True(PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach, new object(), () => 0.95f, out effective, out hit));
            Assert.True(hit);
            Assert.True(PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach, new object(), () => 0.9501f, out effective, out hit));
            Assert.Equal(0.95f, effective);
            Assert.False(hit);
            Assert.Equal(0.1f, target.NativeCriticalChance);

            // Removing the last owner returns to native with an explicit clean release.
            session.SetActive(patch, false);
            PenitentReachDiagnostic released = PenitentReachTestHelpers.Diagnostics(session).Last();
            Assert.Equal(PenitentReachOutcome.Released, released.Outcome);
            Assert.False(released.Ambiguous);
            Assert.False(released.RestorationPending);
            Assert.False(released.PatchActive);
            Assert.Null(released.CurrentOwner);
            Assert.Equal(0.1f, released.EffectiveValue);

            Assert.False(session.Reach.TryGetFieldStatus(PenitentReachField.CriticalChance, out _));
            int diagnosticsAfterRelease = PenitentReachTestHelpers.Diagnostics(session).Count;
            int hostCallsAfterRelease = host.TotalCalls;
            session.SetActive(patch, false);
            session.ReconcilePenitentReach();
            Assert.Equal(diagnosticsAfterRelease, PenitentReachTestHelpers.Diagnostics(session).Count);
            Assert.Equal(hostCallsAfterRelease, host.TotalCalls);

            int rolls = 0;
            Assert.False(PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach,
                new object(),
                () =>
                {
                    rolls++;
                    return 0f;
                },
                out effective,
                out hit));
            Assert.Equal(0, rolls);
            Assert.Equal(hostCallsAfterRelease, host.TotalCalls);
            Assert.Equal(0.1f, target.NativeCriticalChance);
        }

        [Fact]
        public void FirstRegisteredActivePatchWinsPerFieldAndReportsBothNamesWithoutBlockingOtherFields()
        {
            var target = new FakePenitentTarget("penitent", 0.1f);
            var host = new FakePenitentReachHost { CurrentTarget = target };
            PatchSession session = PenitentReachTestHelpers.CreateSession(host);
            PenitentStatsPatch first = PenitentReachTestHelpers.CreateOwnedPatch("owner-a", 0.2f);
            PenitentStatsPatch second = PenitentReachTestHelpers.CreateOwnedPatch("later-b", 0.8f);
            second.statsPatches[0].entityStats.strength.baseValue = 33f;
            session.Register(first);
            session.Register(second);

            // Registration order, not activation order, decides ownership.
            session.SetActive(second, true);
            Assert.True(PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach, new object(), () => 0.5f, out float effective, out _));
            Assert.Equal(0.8f, effective);

            session.SetActive(first, true);
            Assert.True(PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach, new object(), () => 0.5f, out effective, out bool hit));
            Assert.Equal(0.2f, effective);
            Assert.False(hit);
            Assert.Equal(33f, second.statsPatches[0].entityStats.strength.baseValue);
            Assert.Equal(0.2f, first.statsPatches[0].owned.attributes.criticalChance);

            PenitentReachDiagnostic conflict = Assert.Single(
                PenitentReachTestHelpers.Diagnostics(session).Where(d => d.Outcome == PenitentReachOutcome.RejectedConflict));
            Assert.Equal("later-b", conflict.Patch);
            Assert.Equal("owner-a", conflict.OtherPatch);
            Assert.Equal("CriticalChance", conflict.Field);
            Assert.Equal("owner-a", conflict.CurrentOwner);
            Assert.Equal(0.2f, conflict.EffectiveValue);
            Assert.Equal("conflict-rejected-for-field-only", conflict.Decision);
            Assert.Contains("owner-a", conflict.ToMessage());
            Assert.Contains("later-b", conflict.ToMessage());
            Assert.Contains("field=CriticalChance", conflict.ToMessage());
            Assert.Contains(host.Diagnostics, message =>
                message.Contains("owner-a") && message.Contains("later-b") && message.Contains("CriticalChance"));

            PenitentReachDiagnostic transfer = Assert.Single(
                PenitentReachTestHelpers.Diagnostics(session).Where(d => d.Outcome == PenitentReachOutcome.OwnershipTransferred));
            Assert.Equal("later-b", transfer.Patch);
            Assert.Equal("owner-a", transfer.OtherPatch);
            Assert.Equal(0.2f, transfer.EffectiveValue);
            Assert.False(transfer.Ambiguous);
            Assert.False(transfer.RestorationPending);
            Assert.False(transfer.PatchActive);

            int conflictCount = PenitentReachTestHelpers.Diagnostics(session)
                .Count(d => d.Outcome == PenitentReachOutcome.RejectedConflict);
            session.ReconcilePenitentReach();
            session.ReconcilePenitentReach();
            Assert.Equal(conflictCount, PenitentReachTestHelpers.Diagnostics(session)
                .Count(d => d.Outcome == PenitentReachOutcome.RejectedConflict));
            Assert.Equal(0.1f, target.NativeCriticalChance);

            // The conflicting patch is still eligible after the first owner releases.
            session.SetActive(first, false);
            Assert.True(PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach, new object(), () => 0.5f, out effective, out hit));
            Assert.Equal(0.8f, effective);
            Assert.True(hit);
            Assert.True(session.Reach.TryGetFieldStatus(PenitentReachField.CriticalChance, out PenitentReachFieldStatus status));
            Assert.Equal("later-b", status.CurrentOwner);
            Assert.Equal(33f, second.statsPatches[0].entityStats.strength.baseValue);
            Assert.Equal(0.1f, target.NativeCriticalChance);
        }

        [Theory]
        [InlineData(float.NaN)]
        [InlineData(float.PositiveInfinity)]
        [InlineData(float.NegativeInfinity)]
        public void NonFiniteOwnedValueIsDiagnosedAndCannotBlockAnotherPatch(float nonFinite)
        {
            var target = new FakePenitentTarget("penitent", 0.1f);
            var host = new FakePenitentReachHost { CurrentTarget = target };
            PatchSession session = PenitentReachTestHelpers.CreateSession(host);
            PenitentStatsPatch invalid = PenitentReachTestHelpers.CreateOwnedPatch("invalid", nonFinite);
            PenitentStatsPatch valid = PenitentReachTestHelpers.CreateOwnedPatch("valid", 0.5f);
            session.Register(invalid);
            session.Register(valid);

            session.SetActive(invalid, true);
            Assert.Equal(0, host.TotalCalls);
            Assert.Equal(0, host.ReadNativeCalls);
            Assert.False(session.Reach.TryGetFieldStatus(PenitentReachField.CriticalChance, out _));
            PenitentReachDiagnostic rejected = Assert.Single(PenitentReachTestHelpers.Diagnostics(session));
            Assert.Equal(PenitentReachOutcome.InvalidValue, rejected.Outcome);
            Assert.Equal("invalid", rejected.Patch);
            Assert.Equal("CriticalChance", rejected.Field);
            Assert.Null(rejected.CurrentOwner);
            Assert.Null(rejected.EffectiveValue);

            session.SetActive(valid, true);
            Assert.Equal(1, host.ReadNativeCalls);
            Assert.True(PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach, new object(), () => 0.25f, out float effective, out bool hit));
            Assert.Equal(0.5f, effective);
            Assert.True(hit);
            Assert.Equal(2, host.ReadNativeCalls);
            Assert.Single(PenitentReachTestHelpers.Diagnostics(session),
                d => d.Outcome == PenitentReachOutcome.InvalidValue);
            Assert.Equal(0.1f, target.NativeCriticalChance);
        }

        [Theory]
        [InlineData(-0.5f)]
        [InlineData(0f)]
        [InlineData(1.75f)]
        [InlineData(3.4e38f)]
        public void FiniteOwnedValueIsUsedAsSpecifiedWithoutBalanceClamping(float owned)
        {
            var host = new FakePenitentReachHost
            {
                CurrentTarget = new FakePenitentTarget("penitent", 0.1f),
            };
            PatchSession session = PenitentReachTestHelpers.CreateSession(host);
            PenitentStatsPatch patch = PenitentReachTestHelpers.CreateOwnedPatch("finite", owned);
            session.Register(patch);
            session.SetActive(patch, true);

            Assert.True(PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach, new object(), () => 0f, out float effective, out bool hit));
            Assert.Equal(owned, effective);
            Assert.Equal(0f <= owned, hit);
            Assert.Equal(0.1f, host.CurrentTarget!.NativeCriticalChance);
        }

        [Fact]
        public void LegacyWriteBeforeClaimIsAuthorityForNativeAndReleasesCleanly()
        {
            var target = new FakePenitentTarget("penitent", 0.25f);
            var host = new FakePenitentReachHost { CurrentTarget = target };
            PatchSession session = PenitentReachTestHelpers.CreateSession(host);
            PenitentStatsPatch patch = PenitentReachTestHelpers.CreateOwnedPatch("owned", 0.9f);
            session.Register(patch);

            session.SetActive(patch, true);
            Assert.True(PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach, new object(), () => 0.5f, out float effective, out bool hit));
            Assert.Equal(0.9f, effective);
            Assert.True(hit);
            Assert.Equal(0.25f, target.NativeCriticalChance);

            session.SetActive(patch, false);

            PenitentReachDiagnostic released = PenitentReachTestHelpers.Diagnostics(session).Last();
            Assert.Equal(PenitentReachOutcome.Released, released.Outcome);
            Assert.False(released.Ambiguous);
            Assert.False(released.RestorationPending);
            Assert.Equal(0.25f, released.EffectiveValue);
            Assert.Equal(0.25f, target.NativeCriticalChance);
            Assert.False(session.Reach.TryGetFieldStatus(PenitentReachField.CriticalChance, out _));
        }

        [Fact]
        public void LegacyWriteAfterOwnedLayerIsObservedAndReleasedAmbiguouslyWithoutRestoringOverIt()
        {
            var target = new FakePenitentTarget("penitent", 0.1f);
            var host = new FakePenitentReachHost { CurrentTarget = target };
            PatchSession session = PenitentReachTestHelpers.CreateSession(host);
            PenitentStatsPatch patch = PenitentReachTestHelpers.CreateOwnedPatch("owned", 0.9f);
            session.Register(patch);
            session.SetActive(patch, true);

            Assert.True(PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach, new object(), () => 0.5f, out float effective, out _));
            Assert.Equal(0.9f, effective);

            // Simulates the existing legacy pass writing the native attribute before the reach pass.
            target.NativeCriticalChance = 0.25f;
            session.ReconcilePenitentReach();

            Assert.True(PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach, new object(), () => 0.8f, out effective, out bool hit));
            Assert.Equal(0.9f, effective);
            Assert.True(hit);
            Assert.Equal(0.25f, target.NativeCriticalChance);
            Assert.True(session.Reach.TryGetFieldStatus(PenitentReachField.CriticalChance, out PenitentReachFieldStatus status));
            Assert.True(status.NativeDriftObserved);
            Assert.Equal(0.1f, status.CapturedNativeBaseline);
            Assert.Equal(0.25f, status.LastObservedNativeValue);
            Assert.False(status.PendingNativeBoundary);

            session.SetActive(patch, false);
            PenitentReachDiagnostic released = PenitentReachTestHelpers.Diagnostics(session).Last();
            Assert.Equal(PenitentReachOutcome.ReleasedWithAmbiguity, released.Outcome);
            Assert.True(released.Ambiguous);
            Assert.True(released.RestorationPending);
            Assert.Equal(0.25f, released.EffectiveValue);
            Assert.Equal(0.25f, target.NativeCriticalChance);
        }

        [Fact]
        public void NativeDriftAfterLastObservationMakesReleaseAmbiguousAndNeverWritesNativeState()
        {
            var target = new FakePenitentTarget("penitent", 0.1f);
            var host = new FakePenitentReachHost { CurrentTarget = target };
            PatchSession session = PenitentReachTestHelpers.CreateSession(host);
            PenitentStatsPatch patch = PenitentReachTestHelpers.CreateOwnedPatch("owned", 0.9f);
            session.Register(patch);
            session.SetActive(patch, true);
            Assert.True(PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach, new object(), () => 0.5f, out _, out _));

            target.NativeCriticalChance = 0.25f;
            session.SetActive(patch, false);

            PenitentReachDiagnostic released = PenitentReachTestHelpers.Diagnostics(session).Last();
            Assert.Equal(PenitentReachOutcome.ReleasedWithAmbiguity, released.Outcome);
            Assert.True(released.Ambiguous);
            Assert.True(released.RestorationPending);
            Assert.Equal(0.25f, released.EffectiveValue);
            Assert.Equal(0.25f, target.NativeCriticalChance);
            Assert.Contains("ambiguous=True", released.ToMessage());
            Assert.Contains("restorationPending=True", released.ToMessage());
            Assert.False(session.Reach.TryGetFieldStatus(PenitentReachField.CriticalChance, out _));

            int hostCalls = host.TotalCalls;
            int diagnostics = PenitentReachTestHelpers.Diagnostics(session).Count;
            session.SetActive(patch, false);
            session.ReconcilePenitentReach();
            int rolls = 0;
            Assert.False(PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach,
                new object(),
                () =>
                {
                    rolls++;
                    return 0f;
                },
                out _,
                out _));
            Assert.Equal(hostCalls, host.TotalCalls);
            Assert.Equal(diagnostics, PenitentReachTestHelpers.Diagnostics(session).Count);
            Assert.Equal(0, rolls);
            Assert.Equal(0.25f, target.NativeCriticalChance);
        }

        [Fact]
        public void DestroyedTargetEndsTheStaleRelationshipAndRebindsToTheReplacement()
        {
            var original = new FakePenitentTarget("original", 0.1f);
            var replacement = new FakePenitentTarget("replacement", 0.3f);
            var host = new FakePenitentReachHost { CurrentTarget = original };
            PatchSession session = PenitentReachTestHelpers.CreateSession(host);
            PenitentStatsPatch patch = PenitentReachTestHelpers.CreateOwnedPatch("owned", 0.6f);
            session.Register(patch);
            session.SetActive(patch, true);

            Assert.True(PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach, new object(), () => 0.5f, out float effective, out _));
            Assert.Equal(0.6f, effective);

            original.Alive = false;
            host.CurrentTarget = replacement;
            Assert.True(PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach, new object(), () => 0.5f, out effective, out bool hit));
            Assert.Equal(0.6f, effective);
            Assert.True(hit);
            Assert.Equal(0.3f, replacement.NativeCriticalChance);
            Assert.Equal(0.1f, original.NativeCriticalChance);

            PenitentReachDiagnostic stale = Assert.Single(
                PenitentReachTestHelpers.Diagnostics(session),
                d => d.Outcome == PenitentReachOutcome.StaleTarget);
            Assert.Equal("owned", stale.Patch);
            Assert.Equal("CriticalChance", stale.Field);
            Assert.True(stale.Ambiguous);
            Assert.True(stale.RestorationPending);
            Assert.Equal(0.6f, stale.EffectiveValue);

            Assert.True(session.Reach.TryGetFieldStatus(PenitentReachField.CriticalChance, out PenitentReachFieldStatus status));
            Assert.True(status.HasLiveRelationship);
            Assert.Equal(0.3f, status.CapturedNativeBaseline);
            Assert.Equal(0.3f, status.LastObservedNativeValue);
            Assert.False(status.NativeDriftObserved);
            Assert.False(status.PendingNativeBoundary);

            session.SetActive(patch, false);
            PenitentReachDiagnostic released = PenitentReachTestHelpers.Diagnostics(session).Last();
            Assert.Equal(PenitentReachOutcome.Released, released.Outcome);
            Assert.False(released.Ambiguous);
            Assert.False(released.RestorationPending);
            Assert.Equal(0.3f, released.EffectiveValue);
            Assert.Equal(0.3f, replacement.NativeCriticalChance);
            Assert.Equal(0.1f, original.NativeCriticalChance);
        }

        [Fact]
        public void UnavailableConsumerTargetIsUnverifiedThenRecoversWithoutTouchingNativeState()
        {
            var target = new FakePenitentTarget("penitent", 0.1f);
            var host = new FakePenitentReachHost { CurrentTarget = target, ConsumerTargetResolver = _ => null };
            PatchSession session = PenitentReachTestHelpers.CreateSession(host);
            PenitentStatsPatch patch = PenitentReachTestHelpers.CreateOwnedPatch("owned", 0.6f);
            session.Register(patch);
            session.SetActive(patch, true);

            int rolls = 0;
            Assert.False(PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach,
                new object(),
                () =>
                {
                    rolls++;
                    return 0f;
                },
                out float effective,
                out bool hit));
            Assert.Equal(0f, effective);
            Assert.False(hit);
            Assert.Equal(0, rolls);
            Assert.Equal(1, host.ReadNativeCalls);
            Assert.Equal(0.1f, target.NativeCriticalChance);

            Assert.True(session.Reach.TryGetFieldStatus(PenitentReachField.CriticalChance, out PenitentReachFieldStatus status));
            Assert.True(status.PendingNativeBoundary);
            Assert.False(status.HasLiveRelationship);
            Assert.Equal("unverified-target-unavailable", status.Decision);
            Assert.Contains(PenitentReachTestHelpers.Diagnostics(session),
                d => d.Outcome == PenitentReachOutcome.Unverified && d.PendingNativeBoundary && d.Patch == "owned");

            host.CurrentTarget = target;
            host.UseConsumerTarget(target);
            Assert.True(PenitentCriticalChanceConsumer.TryEvaluate(
                session.Reach, new object(), () => 0.5f, out effective, out hit));
            Assert.Equal(0.6f, effective);
            Assert.True(hit);
            Assert.Equal(0.1f, target.NativeCriticalChance);
            Assert.True(session.Reach.TryGetFieldStatus(PenitentReachField.CriticalChance, out status));
            Assert.False(status.PendingNativeBoundary);
            Assert.True(status.HasLiveRelationship);
            Assert.Equal(0.1f, status.CapturedNativeBaseline);
            Assert.DoesNotContain(host.ReadAttributes, attribute => attribute != EntityStats.StatsTypes.CriticalChance);

            session.SetActive(patch, false);
            PenitentReachDiagnostic released = PenitentReachTestHelpers.Diagnostics(session).Last();
            Assert.Equal(PenitentReachOutcome.Released, released.Outcome);
            Assert.False(released.Ambiguous);
            Assert.Equal(0.1f, released.EffectiveValue);
        }

        [Fact]
        public void HarmonyPrefixTargetsRealCriticalCheckAndIsNeutralWithoutActiveOwnedOwner()
        {
            MethodInfo native = typeof(PenitentAttack).GetMethod(
                "CheckCriticalHit", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
            Assert.NotNull(native);
            Assert.Equal(typeof(bool), native.ReturnType);
            Assert.Empty(native.GetParameters());
            Assert.NotNull(typeof(PenitentAttack_CheckCriticalHit_PenitentReach_Patch).GetMethod(
                "Prefix", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic));

            Func<PenitentReachCoordinator> previousCoordinator = PenitentReachRuntime.CoordinatorProvider;
            Func<float> previousRoll = PenitentReachRuntime.CriticalChanceRoll;
            try
            {
                var target = new FakePenitentTarget("penitent", 0.1f);
                var host = new FakePenitentReachHost { CurrentTarget = target };
                PatchSession session = PenitentReachTestHelpers.CreateSession(host);
                PenitentStatsPatch patch = PenitentReachTestHelpers.CreateOwnedPatch("harmony-owned", 0.75f);
                session.Register(patch);
                PenitentReachRuntime.CoordinatorProvider = () => session.Reach;

                int rolls = 0;
                PenitentReachRuntime.CriticalChanceRoll = () =>
                {
                    rolls++;
                    return 0f;
                };
                bool result = false;
                bool runOriginal = PenitentAttack_CheckCriticalHit_PenitentReach_Patch.Prefix(null!, ref result);
                Assert.True(runOriginal);
                Assert.False(result);
                Assert.Equal(0, rolls);
                Assert.Equal(0, host.TotalCalls);

                session.SetActive(patch, true);
                Assert.Equal(1, host.ReadNativeCalls);
                result = false;
                runOriginal = PenitentAttack_CheckCriticalHit_PenitentReach_Patch.Prefix(null!, ref result);
                Assert.False(runOriginal);
                Assert.True(result);
                Assert.Equal(1, rolls);

                PenitentReachRuntime.CriticalChanceRoll = () => 0.75f;
                result = false;
                runOriginal = PenitentAttack_CheckCriticalHit_PenitentReach_Patch.Prefix(null!, ref result);
                Assert.False(runOriginal);
                Assert.True(result);

                PenitentReachRuntime.CriticalChanceRoll = () => 0.7501f;
                result = true;
                runOriginal = PenitentAttack_CheckCriticalHit_PenitentReach_Patch.Prefix(null!, ref result);
                Assert.False(runOriginal);
                Assert.False(result);
                Assert.Equal(0.1f, target.NativeCriticalChance);

                session.SetActive(patch, false);
                int rollsAtRelease = rolls;
                result = false;
                runOriginal = PenitentAttack_CheckCriticalHit_PenitentReach_Patch.Prefix(null!, ref result);
                Assert.True(runOriginal);
                Assert.False(result);
                Assert.Equal(rollsAtRelease, rolls);
                Assert.Equal(0.1f, target.NativeCriticalChance);
            }
            finally
            {
                PenitentReachRuntime.CoordinatorProvider = previousCoordinator;
                PenitentReachRuntime.CriticalChanceRoll = previousRoll;
            }
        }
    }
}
