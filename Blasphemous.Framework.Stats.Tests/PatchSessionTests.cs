using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.PenitentStats;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using System.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers the session the item patch lifecycle is built on: the live registration set, the
    /// per-pass snapshot, session-owned activation state, and applied state that survives a pass.
    /// </summary>
    public sealed class PatchSessionTests
    {
        [Fact]
        public void RegisterKeepsRegistrationOrderAndIgnoresDuplicates()
        {
            var session = new PatchSession();

            Assert.True(session.Register(new FakePatch { name = "first" }));
            Assert.True(session.Register(new FakePatch { name = "second" }));
            Assert.False(session.Register(new FakePatch { name = "first" }));
            Assert.False(session.Register(null));

            Assert.Equal(2, session.RegistrationCount);
            Assert.Equal(new[] { "first", "second" }, session.Registrations.Select(x => x.name));
        }

        [Fact]
        public void SnapshotDoesNotIncludePatchesRegisteredAfterItWasTaken()
        {
            var session = new PatchSession();
            session.Register(new FakePatch { name = "first" });

            BaseStatsPatch[] snapshot = session.CreateSnapshot();
            session.Register(new FakePatch { name = "second" });

            Assert.Single(snapshot);
            Assert.Equal(2, session.CreateSnapshot().Length);
        }

        [Fact]
        public void UnconditionalPatchActivatesAndOnFlagLeavesNoDecision()
        {
            Assert.True(new PenitentStatsPatch { activeType = BaseStatsPatch.ActiveType.Unconditional }.EvaluateActive());
            Assert.Null(new PenitentStatsPatch { activeType = BaseStatsPatch.ActiveType.Manually }.EvaluateActive());
        }

        [Fact]
        public void RefreshActivationAppliesThePatchDecision()
        {
            var session = new PatchSession();
            var patch = new FakePatch { name = "decided", ActivationResult = true };
            session.Register(patch);

            Assert.False(session.IsActive(patch));

            session.RefreshActivation(patch);

            Assert.True(session.IsActive(patch));
        }

        [Fact]
        public void ManualPatchKeepsItsStateAcrossAPass()
        {
            var session = new PatchSession();
            var patch = new FakePatch { name = "manual", activeType = BaseStatsPatch.ActiveType.Manually };
            session.Register(patch);

            session.RefreshActivation(patch);
            Assert.False(session.IsActive(patch));

            session.SetActive(patch, true);
            session.RefreshActivation(patch);

            Assert.True(session.IsActive(patch));
        }

        [Fact]
        public void ActivationAndAppliedStateAreIndependentPerPatch()
        {
            var session = new PatchSession();
            var active = new FakePatch { name = "active", ActivationResult = true };
            var inactive = new FakePatch { name = "inactive", ActivationResult = false };
            session.Register(active);
            session.Register(inactive);

            session.RefreshActivation(active);
            session.RefreshActivation(inactive);
            session.MarkApplied(active, true);

            Assert.True(session.IsActive(active));
            Assert.False(session.IsActive(inactive));
            Assert.True(session.IsApplied(active));
            Assert.False(session.IsApplied(inactive));
        }

        [Fact]
        public void AppliedStateSurvivesConsecutivePassBoundaries()
        {
            var session = new PatchSession();
            var patch = new FakePatch { name = "applied", ActivationResult = true };
            session.Register(patch);

            // First pass applies, the next pass refreshes activation but must still see the applied state
            session.MarkApplied(patch, true);
            session.RefreshActivation(patch);
            session.RefreshActivation(patch);

            Assert.True(session.IsApplied(patch));

            // A revert clears it, so the following pass applies again instead of reverting twice
            session.MarkApplied(patch, false);
            Assert.False(session.IsApplied(patch));
        }

        [Fact]
        public void DeletingTheActivationFieldLeavesNoRuntimeStateInSerializedPatches()
        {
            Assert.Null(typeof(BaseStatsPatch).GetField("isActive"));

            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
            var patch = new PenitentStatsPatch
            {
                name = "serialized",
                activeType = BaseStatsPatch.ActiveType.Manually,
            };

            string json = JsonConvert.SerializeObject(patch, Formatting.None, settings);

            Assert.DoesNotContain("isActive", json);
            Assert.Contains("\"activeType\":\"Manually\"", json);
        }

        private sealed class FakePatch : BaseStatsPatch
        {
            internal bool? ActivationResult;

            public override bool? EvaluateActive() => ActivationResult;
        }
    }
}
