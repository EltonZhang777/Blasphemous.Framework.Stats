using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using System.Collections.Generic;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Fake-host lifecycle coverage for the two native Prayer-ID gates. Neither gate captures or
    /// writes live game state, so the fake host proves publication, isolation and release only;
    /// the native Harmony call-site rewrites remain pending in-game evidence.
    /// </summary>
    public sealed class PrayerGateRuntimeStateTests
    {
        private const string Pr201 = "PR201";
        private const string Pr202 = "PR202";

        [Fact]
        public void AbsentBindingsAndEmptyGateSectionsAreBehaviorNeutral()
        {
            GateFixture f = CreateFixture(Pr201, Pr202);
            var owner = new object();

            Assert.Null(f.Port.PR201UnequipPortalDisposalOverride);
            Assert.Null(f.Port.PR202GrabSuppressionOverride);
            Assert.True(f.Port.ResolvePR202EquippedForGrab(true));
            Assert.False(f.Port.ResolvePR202EquippedForGrab(false));
            Assert.True(f.Port.ResolvePR201EquippedForUnequipCheck(true));
            Assert.False(f.Port.ResolvePR201EquippedForUnequipCheck(false));

            Assert.Equal(
                PrayerRuntimeApplyResult.None,
                f.Port.Acquire(owner, f.Targets[Pr201], Pr201, TuningPR201(null)));
            Assert.Equal(
                PrayerRuntimeApplyResult.None,
                f.Port.Acquire(owner, f.Targets[Pr202], Pr202, TuningPR202(null)));
            Assert.Equal(
                PrayerRuntimeApplyResult.None,
                f.Port.Acquire(owner, f.Targets[Pr201], Pr201, new PrayerRuntimeTuning()));

            Assert.Null(f.Port.PR201UnequipPortalDisposalOverride);
            Assert.Null(f.Port.PR202GrabSuppressionOverride);
            Assert.True(f.Port.ResolvePR202EquippedForGrab(true));
            Assert.True(f.Port.ResolvePR201EquippedForUnequipCheck(true));
            Assert.Empty(f.Runtime.Calls);
            Assert.Equal(0, f.Runtime.ReadCount);
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.Equal(0, f.Port.PendingRestorationCount);
        }

        [Fact]
        public void PR202TrueAndFalseRoundTripThroughThePortWithoutReadingOrWritingTheSwordController()
        {
            GateFixture f = CreateFixture(Pr202);
            var owner = new object();
            FakeItemTarget target = f.Targets[Pr202];

            PrayerRuntimeApplyResult disabled = f.Port.Acquire(owner, target, Pr202, TuningPR202(false));
            Assert.True(disabled.Published);
            Assert.False(disabled.Rejected);
            Assert.False(disabled.AlreadyApplied);
            Assert.False(f.Port.PR202GrabSuppressionOverride ?? true);
            Assert.False(f.Port.ResolvePR202EquippedForGrab(true));
            Assert.False(f.Port.ResolvePR202EquippedForGrab(false));

            PrayerRuntimeApplyResult repeated = f.Port.Acquire(owner, target, Pr202, TuningPR202(false));
            Assert.True(repeated.Published);
            Assert.True(repeated.AlreadyApplied);
            Assert.False(f.Port.PR202GrabSuppressionOverride ?? true);

            PrayerRuntimeApplyResult enabled = f.Port.Acquire(owner, target, Pr202, TuningPR202(true));
            Assert.True(enabled.Published);
            Assert.False(enabled.AlreadyApplied);
            Assert.True(f.Port.PR202GrabSuppressionOverride ?? false);
            Assert.True(f.Port.ResolvePR202EquippedForGrab(true));
            Assert.False(f.Port.ResolvePR202EquippedForGrab(false));

            PrayerRuntimeReleaseResult released = f.Port.Release(owner);
            Assert.True(released.HadBinding);
            Assert.True(released.Restored);
            Assert.False(released.RuntimePending);
            Assert.Null(f.Port.PR202GrabSuppressionOverride);
            Assert.True(f.Port.ResolvePR202EquippedForGrab(true));
            Assert.False(f.Port.ResolvePR202EquippedForGrab(false));

            PrayerRuntimeReleaseResult repeatedRelease = f.Port.Release(owner);
            Assert.False(repeatedRelease.HadBinding);
            Assert.False(repeatedRelease.RuntimePending);
            Assert.Empty(f.Runtime.Calls);
            Assert.Equal(0, f.Runtime.ReadCount);
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
        }

        [Fact]
        public void PR201AndPR202OverridesAreIsolatedByNativePrayerIdAndReleaseRestoresOnlyTheirOwnGate()
        {
            GateFixture f = CreateFixture(Pr201, Pr202);
            var pr201Owner = new object();
            var pr202Owner = new object();

            Assert.True(f.Port.Acquire(
                pr201Owner,
                f.Targets[Pr201],
                Pr201,
                TuningPR201(false)).Published);
            Assert.True(f.Port.Acquire(
                pr202Owner,
                f.Targets[Pr202],
                Pr202,
                TuningPR202(true)).Published);

            Assert.False(f.Port.PR201UnequipPortalDisposalOverride ?? true);
            Assert.True(f.Port.PR202GrabSuppressionOverride ?? false);
            Assert.True(f.Port.ResolvePR201EquippedForUnequipCheck(false));
            Assert.True(f.Port.ResolvePR201EquippedForUnequipCheck(true));
            Assert.True(f.Port.ResolvePR202EquippedForGrab(true));
            Assert.False(f.Port.ResolvePR202EquippedForGrab(false));

            PrayerRuntimeReleaseResult released201 = f.Port.Release(pr201Owner);
            Assert.True(released201.Restored);
            Assert.Null(f.Port.PR201UnequipPortalDisposalOverride);
            Assert.True(f.Port.PR202GrabSuppressionOverride ?? false);
            Assert.False(f.Port.ResolvePR201EquippedForUnequipCheck(false));
            Assert.True(f.Port.ResolvePR201EquippedForUnequipCheck(true));
            Assert.True(f.Port.ResolvePR202EquippedForGrab(true));

            PrayerRuntimeReleaseResult released202 = f.Port.Release(pr202Owner);
            Assert.True(released202.Restored);
            Assert.Null(f.Port.PR202GrabSuppressionOverride);
            Assert.False(f.Port.ResolvePR202EquippedForGrab(false));
            Assert.True(f.Port.ResolvePR202EquippedForGrab(true));
            Assert.Empty(f.Runtime.Calls);
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.Equal(0, f.Port.PendingRestorationCount);
        }

        [Fact]
        public void ConflictingOwnerCannotReplaceAPublishedGateAndReleaseByTheLoserIsInert()
        {
            GateFixture f = CreateFixture(Pr202);
            var winner = new object();
            var loser = new object();
            FakeItemTarget target = f.Targets[Pr202];

            Assert.True(f.Port.Acquire(winner, target, Pr202, TuningPR202(false)).Published);
            PrayerRuntimeApplyResult conflict = f.Port.Acquire(loser, target, Pr202, TuningPR202(true));

            Assert.True(conflict.Rejected);
            Assert.False(conflict.Published);
            Assert.False(f.Port.PR202GrabSuppressionOverride ?? true);
            Assert.False(f.Port.ResolvePR202EquippedForGrab(true));
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains(Pr202, diagnostic);
            Assert.Contains(PrayerRuntimeGates.PR202GrabSuppressionState, diagnostic);
            Assert.Contains("already owned by another active patch", diagnostic);
            Assert.Contains("existing override stays published", diagnostic);

            PrayerRuntimeReleaseResult loserRelease = f.Port.Release(loser);
            Assert.Equal(PrayerRuntimeReleaseResult.NotHeldResult, loserRelease);
            Assert.False(f.Port.PR202GrabSuppressionOverride ?? true);
            Assert.Single(f.Runtime.Diagnostics);

            Assert.True(f.Port.Release(winner).Restored);
            Assert.Null(f.Port.PR202GrabSuppressionOverride);
            Assert.True(f.Port.ResolvePR202EquippedForGrab(true));
            Assert.Single(f.Runtime.Diagnostics);
            Assert.Empty(f.Runtime.Calls);
        }

        [Fact]
        public void WrongPrayerAndNonPrayerTargetsAreRejectedForBothGateSectionsWithoutPublishing()
        {
            GateFixture f = CreateFixture(Pr201, Pr202);
            var owner = new object();

            PrayerRuntimeApplyResult wrong202 = f.Port.Acquire(
                owner,
                f.Targets[Pr201],
                Pr201,
                TuningPR202(false));
            Assert.True(wrong202.Rejected);
            Assert.Null(f.Port.PR202GrabSuppressionOverride);

            PrayerRuntimeApplyResult wrong201 = f.Port.Acquire(
                owner,
                f.Targets[Pr202],
                Pr202,
                TuningPR201(false));
            Assert.True(wrong201.Rejected);
            Assert.Null(f.Port.PR201UnequipPortalDisposalOverride);

            Assert.Equal(2, f.Runtime.Diagnostics.Count);
            Assert.Contains(Pr201, f.Runtime.Diagnostics[0]);
            Assert.Contains("PR202", f.Runtime.Diagnostics[0]);
            Assert.Contains(PrayerRuntimeGates.PR202GrabSuppressionState, f.Runtime.Diagnostics[0]);
            Assert.Contains("owned only by native Prayer `PR202`", f.Runtime.Diagnostics[0]);
            Assert.Contains("native Prayer ids are never remapped", f.Runtime.Diagnostics[0]);
            Assert.Contains(Pr202, f.Runtime.Diagnostics[1]);
            Assert.Contains("PR201", f.Runtime.Diagnostics[1]);
            Assert.Contains(PrayerRuntimeGates.PR201UnequipDisposalState, f.Runtime.Diagnostics[1]);
            Assert.Contains("owned only by native Prayer `PR201`", f.Runtime.Diagnostics[1]);
            Assert.Contains("native Prayer ids are never remapped", f.Runtime.Diagnostics[1]);

            var nonPrayerItems = new FakeItemPatchHost();
            FakeItemTarget nonPrayer = nonPrayerItems.AddTarget("RB01");
            var nonPrayerRuntime = new FakePrayerRuntimeHost();
            var nonPrayerPort = new PrayerRuntimeStatePort(nonPrayerRuntime);
            var otherOwner = new object();

            Assert.True(nonPrayerPort.Acquire(
                otherOwner,
                nonPrayer,
                "RB01",
                TuningPR201(true)).Rejected);
            Assert.True(nonPrayerPort.Acquire(
                otherOwner,
                nonPrayer,
                "RB01",
                TuningPR202(true)).Rejected);

            Assert.Null(nonPrayerPort.PR201UnequipPortalDisposalOverride);
            Assert.Null(nonPrayerPort.PR202GrabSuppressionOverride);
            Assert.Equal(2, nonPrayerRuntime.Diagnostics.Count);
            Assert.All(nonPrayerRuntime.Diagnostics, diagnostic =>
            {
                Assert.Contains("RB01", diagnostic);
                Assert.Contains("valid only on a native Prayer", diagnostic);
            });
            Assert.Empty(f.Runtime.Calls);
            Assert.Empty(nonPrayerRuntime.Calls);
        }

        [Fact]
        public void GateReleaseAfterTargetLossDropsTheOverrideWithoutPendingRestoration()
        {
            GateFixture f = CreateFixture(Pr201, Pr202);
            var pr201Owner = new object();
            var pr202Owner = new object();
            Assert.True(f.Port.Acquire(
                pr201Owner,
                f.Targets[Pr201],
                Pr201,
                TuningPR201(false)).Published);
            Assert.True(f.Port.Acquire(
                pr202Owner,
                f.Targets[Pr202],
                Pr202,
                TuningPR202(false)).Published);

            f.Items.RemoveTarget(Pr201);
            f.Items.RemoveTarget(Pr202);

            PrayerRuntimeReleaseResult released201 = f.Port.Release(pr201Owner);
            PrayerRuntimeReleaseResult released202 = f.Port.Release(pr202Owner);
            Assert.True(released201.Restored);
            Assert.True(released202.Restored);
            Assert.False(released201.RuntimePending);
            Assert.False(released202.RuntimePending);
            Assert.Null(f.Port.PR201UnequipPortalDisposalOverride);
            Assert.Null(f.Port.PR202GrabSuppressionOverride);
            Assert.False(f.Port.ResolvePR201EquippedForUnequipCheck(false));
            Assert.True(f.Port.ResolvePR201EquippedForUnequipCheck(true));
            Assert.True(f.Port.ResolvePR202EquippedForGrab(true));
            Assert.False(f.Port.ResolvePR202EquippedForGrab(false));
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.False(f.Port.HasPendingRestoration);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void FirstGateAcquireOnAnAlreadyLostPrayerTargetIsRejected()
        {
            GateFixture f = CreateFixture(Pr201, Pr202);
            f.Items.RemoveTarget(Pr202);
            f.Items.RemoveTarget(Pr201);
            var owner = new object();

            PrayerRuntimeApplyResult result202 = f.Port.Acquire(
                owner,
                f.Targets[Pr202],
                Pr202,
                TuningPR202(false));
            PrayerRuntimeApplyResult result201 = f.Port.Acquire(
                owner,
                f.Targets[Pr201],
                Pr201,
                TuningPR201(false));

            Assert.True(result202.Rejected);
            Assert.True(result201.Rejected);
            Assert.Null(f.Port.PR202GrabSuppressionOverride);
            Assert.Null(f.Port.PR201UnequipPortalDisposalOverride);
            Assert.Equal(2, f.Runtime.Diagnostics.Count);
            Assert.Contains("PR202", f.Runtime.Diagnostics[0]);
            Assert.Contains("target is destroyed or unreachable", f.Runtime.Diagnostics[0]);
            Assert.Contains("PR201", f.Runtime.Diagnostics[1]);
            Assert.Contains("target is destroyed or unreachable", f.Runtime.Diagnostics[1]);
        }

        [Fact]
        public void ReacquiringAGateOnALostTargetDropsStaleOwnershipAndIsRejected()
        {
            GateFixture f = CreateFixture(Pr201, Pr202);
            var pr201Owner = new object();
            var pr202Owner = new object();
            Assert.True(f.Port.Acquire(
                pr201Owner,
                f.Targets[Pr201],
                Pr201,
                TuningPR201(false)).Published);
            Assert.True(f.Port.Acquire(
                pr202Owner,
                f.Targets[Pr202],
                Pr202,
                TuningPR202(false)).Published);

            f.Items.RemoveTarget(Pr201);
            f.Items.RemoveTarget(Pr202);
            PrayerRuntimeApplyResult result201 = f.Port.Acquire(
                pr201Owner,
                f.Targets[Pr201],
                Pr201,
                TuningPR201(true));
            PrayerRuntimeApplyResult result202 = f.Port.Acquire(
                pr202Owner,
                f.Targets[Pr202],
                Pr202,
                TuningPR202(true));

            Assert.True(result201.Rejected);
            Assert.True(result202.Rejected);
            Assert.Null(f.Port.PR201UnequipPortalDisposalOverride);
            Assert.Null(f.Port.PR202GrabSuppressionOverride);
            Assert.Equal(2, f.Runtime.Diagnostics.Count);
            Assert.Contains("PR201", f.Runtime.Diagnostics[0]);
            Assert.Contains("target is destroyed or unreachable", f.Runtime.Diagnostics[0]);
            Assert.Contains("PR202", f.Runtime.Diagnostics[1]);
            Assert.Contains("target is destroyed or unreachable", f.Runtime.Diagnostics[1]);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Calls);
        }

        [Fact]
        public void RecreatedGateTargetDropsOldOwnershipAndPublishesForTheNewReference()
        {
            GateFixture f = CreateFixture(Pr201, Pr202);
            var pr201Owner = new object();
            var pr202Owner = new object();
            Assert.True(f.Port.Acquire(
                pr201Owner,
                f.Targets[Pr201],
                Pr201,
                TuningPR201(false)).Published);
            Assert.True(f.Port.Acquire(
                pr202Owner,
                f.Targets[Pr202],
                Pr202,
                TuningPR202(false)).Published);

            f.Items.RemoveTarget(Pr201);
            f.Items.RemoveTarget(Pr202);
            f.Targets[Pr201] = f.Items.AddTarget(Pr201, isPrayer: true);
            f.Targets[Pr202] = f.Items.AddTarget(Pr202, isPrayer: true);
            PrayerRuntimeApplyResult result201 = f.Port.Acquire(
                pr201Owner,
                f.Targets[Pr201],
                Pr201,
                TuningPR201(true));
            PrayerRuntimeApplyResult result202 = f.Port.Acquire(
                pr202Owner,
                f.Targets[Pr202],
                Pr202,
                TuningPR202(true));

            Assert.True(result201.Published);
            Assert.False(result201.AlreadyApplied);
            Assert.True(result202.Published);
            Assert.False(result202.AlreadyApplied);
            Assert.True(f.Port.PR201UnequipPortalDisposalOverride ?? false);
            Assert.True(f.Port.PR202GrabSuppressionOverride ?? false);
            Assert.True(f.Port.ResolvePR201EquippedForUnequipCheck(true));
            Assert.False(f.Port.ResolvePR201EquippedForUnequipCheck(false));
            Assert.True(f.Port.ResolvePR202EquippedForGrab(true));
            Assert.False(f.Port.ResolvePR202EquippedForGrab(false));
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Calls);

            Assert.True(f.Port.Release(pr201Owner).Restored);
            Assert.True(f.Port.Release(pr202Owner).Restored);
            Assert.Null(f.Port.PR201UnequipPortalDisposalOverride);
            Assert.Null(f.Port.PR202GrabSuppressionOverride);
        }

        private static GateFixture CreateFixture(params string[] prayerIds)
        {
            var items = new FakeItemPatchHost();
            var targets = new Dictionary<string, FakeItemTarget>();
            foreach (string prayerId in prayerIds)
                targets[prayerId] = items.AddTarget(prayerId, isPrayer: true);
            var runtime = new FakePrayerRuntimeHost();
            FakeSwordController controller = runtime.InstallSwordController(0.25f);
            return new GateFixture
            {
                Items = items,
                Targets = targets,
                Runtime = runtime,
                Controller = controller,
                Port = new PrayerRuntimeStatePort(runtime),
            };
        }

        private static PrayerRuntimeTuning TuningPR201(bool? enabled)
        {
            return new PrayerRuntimeTuning
            {
                pr201 = new PR201PrayerRuntimeTuning
                {
                    unequipPortalDisposalEnabled = enabled,
                },
            };
        }

        private static PrayerRuntimeTuning TuningPR202(bool? enabled)
        {
            return new PrayerRuntimeTuning
            {
                pr202 = new PR202PrayerRuntimeTuning
                {
                    grabSuppressionEnabled = enabled,
                },
            };
        }

        private sealed class GateFixture
        {
            internal FakeItemPatchHost Items { get; set; } = null!;
            internal Dictionary<string, FakeItemTarget> Targets { get; set; } = null!;
            internal FakePrayerRuntimeHost Runtime { get; set; } = null!;
            internal FakeSwordController Controller { get; set; } = null!;
            internal PrayerRuntimeStatePort Port { get; set; } = null!;
        }
    }
}
