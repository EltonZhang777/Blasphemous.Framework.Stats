using Blasphemous.Framework.Stats.ItemExtensions;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using System;
using System.Collections.Generic;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Acquire registration and once-only slot rules exercised through the internal owner-taking
    /// registration seam and the plain-data Items runtime fake. No Unity component, real mod
    /// provider, Items host instance, save flag or player-visible behavior is exercised here.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class VanillaItemAcquireEffectTests : IDisposable
    {
        private readonly FakeVanillaItemEffectRuntime _runtime = new();
        private readonly List<string> _diagnostics = new();

        public VanillaItemAcquireEffectTests()
        {
            VanillaItemEffectRegistry.InstallForTests(_runtime, _diagnostics.Add);
        }

        public void Dispose()
        {
            VanillaItemEffectRegistry.ResetForTests();
        }

        [Theory]
        [InlineData("RB01", "RosaryBead", true)]
        [InlineData("RB01", "RosaryBead", false)]
        [InlineData("PR01", "Prayer", true)]
        [InlineData("PR01", "Prayer", false)]
        [InlineData("HE01", "SwordHeart", true)]
        [InlineData("HE01", "SwordHeart", false)]
        [InlineData("RE01", "Relic", true)]
        [InlineData("RE01", "Relic", false)]
        public void AcquireEffectRegistersAndMountsAcrossAllFamiliesWithBothActivateOnceValues(
            string itemId,
            string familyName,
            bool activateOnce)
        {
            VanillaItemFamily family = (VanillaItemFamily)Enum.Parse(typeof(VanillaItemFamily), familyName);
            var first = new RecordingAcquireEffect(activateOnce);
            int factoryCalls = 0;

            Provider("mod.acquire").Register<RecordingAcquireEffect>(itemId, () =>
            {
                factoryCalls++;
                return first;
            });

            Assert.Empty(_diagnostics);
            Assert.Equal(1, factoryCalls);
            Assert.Equal(1, first.ActivateOnceReads);
            Assert.Empty(first.Lifecycle);
            Assert.Empty(_runtime.Hosts);

            FakeVanillaItem target = _runtime.InstallItem(itemId, family);
            MountInventory();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Equal(1, factoryCalls);
            Assert.Same(target, host.Target);
            Assert.Same(first, host.Effect);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            Assert.Equal(activateOnce ? 9 : 3, host.ItemsEffectType);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(host));

            if (activateOnce)
            {
                host.AcquireByItemsHost();
                host.AcquireByItemsHost();
                Assert.True(host.Applied);
                Assert.True(host.AuthorApplied);
                Assert.Equal(new[] { "Initialize", "ApplyEffect" }, first.Lifecycle);
                Assert.True(_runtime.GetGameFlag(itemId + "_EFFECT"));
                Assert.Equal(1, _runtime.GameFlagWrites);
                Assert.DoesNotContain("AddOwnership", host.Operations);
            }
            else
            {
                host.AddOwnershipByItemsHost();
                host.AddOwnershipByItemsHost();
                Assert.True(host.Applied);
                Assert.True(host.AuthorApplied);
                host.RemoveOwnershipByItemsHost();
                host.RemoveOwnershipByItemsHost();
                Assert.False(host.Applied);
                Assert.False(host.AuthorApplied);
                host.AddOwnershipByItemsHost();
                Assert.Equal(
                    new[] { "Initialize", "ApplyEffect", "ApplyEffect", "RemoveEffect", "ApplyEffect" },
                    first.Lifecycle);
                Assert.True(host.Applied);
                Assert.True(host.AuthorApplied);
                Assert.Equal(0, _runtime.GameFlagWrites);
                Assert.False(_runtime.GetGameFlag(itemId + "_EFFECT"));
            }

            Assert.Single(_runtime.Hosts);
            Assert.Equal(1, factoryCalls);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void AcceptedAcquireBaselineRetainsTriggerValidityMaskAndActivateOnce(bool activateOnce)
        {
            var first = new RecordingAcquireEffect(activateOnce);
            Provider("mod.acquire").Register<RecordingAcquireEffect>("RB01", () => first);

            Assert.Empty(_diagnostics);
            Assert.Equal(1, first.ActivateOnceReads);
            Assert.Empty(first.Lifecycle);

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            VanillaItemEffectMetadata baseline = host.Registration.Baseline;
            Assert.NotNull(baseline);
            Assert.Equal(VanillaItemEffectTrigger.OnAcquire, baseline.Trigger);
            Assert.Equal(VanillaItemValidityMask.AllEquippable, baseline.ValidityMask);
            Assert.True(baseline.ActivateOnce.HasValue);
            Assert.Equal(activateOnce, baseline.ActivateOnce.GetValueOrDefault());
        }

        [Fact]
        public void FirstFullyValidatedOnceOnlyRegistrationClaimsSlotAndLaterCrossModClaimNamesClaimant()
        {
            var first = new RecordingAcquireEffect(true);
            Provider("mod.first").Register<RecordingAcquireEffect>("RB01", () => first);

            Assert.Empty(_diagnostics);
            Assert.Equal(1, first.ActivateOnceReads);
            Assert.Empty(_runtime.Hosts);

            var rejected = new RecordingAcquireEffect(true);
            int rejectedFactoryCalls = 0;
            Provider("mod.second").Register<RecordingAcquireEffect>("RB01", () =>
            {
                rejectedFactoryCalls++;
                return rejected;
            });

            Assert.Equal(1, rejectedFactoryCalls);
            Assert.Equal(1, rejected.ActivateOnceReads);
            Assert.Empty(rejected.Lifecycle);
            Assert.Empty(_runtime.Hosts);
            Assert.Equal(0, _runtime.GameFlagWrites);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("[Stats][VanillaItemEffect] Rejected", diagnostic);
            Assert.Contains("owner='mod.second'", diagnostic);
            Assert.Contains("itemId='RB01'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingAcquireEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='OnAcquire'", diagnostic);
            Assert.Contains("once-only acquire conflict", diagnostic);
            Assert.Contains(
                "existing claimant owner='mod.first', declaredType='" + typeof(RecordingAcquireEffect).AssemblyQualifiedName + "'",
                diagnostic);

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Same(first, host.Effect);
            Assert.Equal("mod.first", host.Registration.Owner);
            Assert.True(host.Registration.Baseline.ActivateOnce.GetValueOrDefault());
            Assert.True(host.OnceOnlyAcquire);
            host.AcquireByItemsHost();
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, first.Lifecycle);
            Assert.Empty(rejected.Lifecycle);
            Assert.True(_runtime.GetGameFlag("RB01_EFFECT"));
            Assert.Equal(1, _runtime.GameFlagWrites);
        }

        [Fact]
        public void SameModSecondOnceOnlyDeclarationConflictsButRetryOfThatTypeWithFalseIsAccepted()
        {
            var claimant = new RecordingAcquireEffect(true);
            Provider("mod.author").Register<RecordingAcquireEffect>("RB01", () => claimant);
            Assert.Empty(_diagnostics);

            var conflicting = new SecondRecordingAcquireEffect(true);
            Provider("mod.author").Register<SecondRecordingAcquireEffect>("RB01", () => conflicting);

            Assert.Empty(conflicting.Lifecycle);
            Assert.Equal(1, conflicting.ActivateOnceReads);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("declaredType='" + typeof(SecondRecordingAcquireEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='OnAcquire'", diagnostic);
            Assert.Contains("once-only acquire conflict", diagnostic);
            Assert.Contains(
                "existing claimant owner='mod.author', declaredType='" + typeof(RecordingAcquireEffect).AssemblyQualifiedName + "'",
                diagnostic);

            _diagnostics.Clear();
            var persistent = new SecondRecordingAcquireEffect(false);
            Provider("mod.author").Register<SecondRecordingAcquireEffect>("RB01", () => persistent);
            Assert.Empty(_diagnostics);
            Assert.Equal(1, persistent.ActivateOnceReads);
            Assert.Empty(persistent.Lifecycle);

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();

            Assert.Equal(2, _runtime.Hosts.Count);
            Assert.Contains(_runtime.Hosts, host => ReferenceEquals(host.Effect, claimant));
            Assert.Contains(_runtime.Hosts, host => ReferenceEquals(host.Effect, persistent));
            Assert.True(_runtime.Hosts.Find(host => ReferenceEquals(host.Effect, claimant))!.OnceOnlyAcquire);
            Assert.True(_runtime.Hosts.Find(host => ReferenceEquals(host.Effect, persistent))!.PersistentAcquire);
        }

        [Fact]
        public void InvalidAcquireFactoryAndMetadataAttemptsDoNotReserveTheSlot()
        {
            int throwingFactoryCalls = 0;
            Provider("mod.invalid").Register<RecordingAcquireEffect>("RB01", () =>
            {
                throwingFactoryCalls++;
                throw new InvalidOperationException("Simulated acquire factory failure.");
            });
            Assert.Equal(1, throwingFactoryCalls);

            var badMetadata = new RecordingAcquireEffect(true)
            {
                ActivateOnceFailure = new InvalidOperationException("Simulated ActivateOnce getter failure."),
            };
            int metadataFactoryCalls = 0;
            Provider("mod.invalid").Register<RecordingAcquireEffect>("RB01", () =>
            {
                metadataFactoryCalls++;
                return badMetadata;
            });

            Assert.Equal(1, metadataFactoryCalls);
            Assert.Equal(1, badMetadata.ActivateOnceReads);
            Assert.Empty(badMetadata.Lifecycle);
            Assert.Equal(2, _diagnostics.Count);
            Assert.Contains("owner='mod.invalid'", _diagnostics[0]);
            Assert.Contains("trigger='OnAcquire'", _diagnostics[0]);
            Assert.Contains("author factory threw InvalidOperationException: Simulated acquire factory failure.", _diagnostics[0]);
            Assert.Contains("owner='mod.invalid'", _diagnostics[1]);
            Assert.Contains("itemId='RB01'", _diagnostics[1]);
            Assert.Contains("declaredType='" + typeof(RecordingAcquireEffect).AssemblyQualifiedName + "'", _diagnostics[1]);
            Assert.Contains("trigger='OnAcquire'", _diagnostics[1]);
            Assert.Contains("metadata validation failed", _diagnostics[1]);
            Assert.Contains("ActivateOnce", _diagnostics[1]);
            Assert.Contains("reading protected ModItemEffectOnAcquire.ActivateOnce failed", _diagnostics[1]);
            Assert.Contains("InvalidOperationException: Simulated ActivateOnce getter failure.", _diagnostics[1]);
            Assert.Empty(_runtime.Hosts);
            Assert.Equal(0, _runtime.GameFlagWrites);

            _diagnostics.Clear();
            var accepted = new RecordingAcquireEffect(true);
            Provider("mod.first").Register<RecordingAcquireEffect>("RB01", () => accepted);

            Assert.Empty(_diagnostics);
            Assert.Equal(1, accepted.ActivateOnceReads);
            Assert.Empty(accepted.Lifecycle);
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Same(accepted, host.Effect);
            Assert.True(host.OnceOnlyAcquire);
            host.AcquireByItemsHost();
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, accepted.Lifecycle);
            Assert.Empty(badMetadata.Lifecycle);
        }

        [Fact]
        public void DuplicateAttemptCannotInvokeItsWouldBeOnceFactoryOrClaimTheSlot()
        {
            bool returnOnceInstance = false;
            int factoryCalls = 0;
            Provider("mod.a").Register<RecordingAcquireEffect>("RB01", () =>
            {
                factoryCalls++;
                return new RecordingAcquireEffect(returnOnceInstance);
            });
            Assert.Empty(_diagnostics);
            Assert.Equal(1, factoryCalls);

            returnOnceInstance = true;
            Provider("mod.a").Register<RecordingAcquireEffect>("RB01", () =>
            {
                factoryCalls++;
                return new RecordingAcquireEffect(true);
            });

            Assert.Equal(1, factoryCalls);
            string duplicate = Assert.Single(_diagnostics);
            Assert.Contains("declaredType='" + typeof(RecordingAcquireEffect).AssemblyQualifiedName + "'", duplicate);
            Assert.Contains("trigger='OnAcquire'", duplicate);
            Assert.Contains("duplicate registration", duplicate);
            Assert.Contains("the factory was not called", duplicate);
            Assert.Empty(_runtime.Hosts);
            Assert.Equal(0, _runtime.GameFlagWrites);

            _diagnostics.Clear();
            var claimant = new RecordingAcquireEffect(true);
            Provider("mod.b").Register<RecordingAcquireEffect>("RB01", () => claimant);

            Assert.Empty(_diagnostics);
            Assert.Equal(1, claimant.ActivateOnceReads);
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();
            Assert.Equal(2, _runtime.Hosts.Count);
            Assert.Contains(_runtime.Hosts, host => ReferenceEquals(host.Effect, claimant) && host.OnceOnlyAcquire);
            Assert.Contains(_runtime.Hosts, host => host.Effect != claimant && host.PersistentAcquire);
        }

        [Fact]
        public void PersistentAcquireAndEquipStayAdditiveWithAnAcceptedOnceOnlyClaimant()
        {
            var once = new RecordingAcquireEffect(true);
            var persistentA = new SecondRecordingAcquireEffect(false);
            var persistentB = new SecondRecordingAcquireEffect(false);
            var equip = new RecordingEquipEffect();

            Provider("mod.a").Register<RecordingAcquireEffect>("RB01", () => once);
            Provider("mod.a").Register<SecondRecordingAcquireEffect>("RB01", () => persistentA);
            Provider("mod.b").Register<SecondRecordingAcquireEffect>("RB01", () => persistentB);
            Provider("mod.c").Register<RecordingEquipEffect>("RB01", () => equip);

            Assert.Empty(_diagnostics);
            Assert.Equal(1, once.ActivateOnceReads);
            Assert.Equal(1, persistentA.ActivateOnceReads);
            Assert.Equal(1, persistentB.ActivateOnceReads);
            Assert.Empty(_runtime.Hosts);

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();

            Assert.Equal(4, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost onceHost = _runtime.Hosts.Find(host => ReferenceEquals(host.Effect, once))!;
            FakeVanillaItemEffectHost persistentAHost = _runtime.Hosts.Find(host => ReferenceEquals(host.Effect, persistentA))!;
            FakeVanillaItemEffectHost persistentBHost = _runtime.Hosts.Find(host => ReferenceEquals(host.Effect, persistentB))!;
            FakeVanillaItemEffectHost equipHost = _runtime.Hosts.Find(host => ReferenceEquals(host.Effect, equip))!;
            Assert.NotNull(onceHost);
            Assert.NotNull(persistentAHost);
            Assert.NotNull(persistentBHost);
            Assert.NotNull(equipHost);
            Assert.True(onceHost.OnceOnlyAcquire);
            Assert.True(persistentAHost.PersistentAcquire);
            Assert.True(persistentBHost.PersistentAcquire);
            Assert.Equal(0, equipHost.ItemsEffectType);

            onceHost.AcquireByItemsHost();
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, once.Lifecycle);
            Assert.True(_runtime.GetGameFlag("RB01_EFFECT"));
            Assert.Equal(1, _runtime.GameFlagWrites);

            persistentAHost.AddOwnershipByItemsHost();
            persistentAHost.AddOwnershipByItemsHost();
            persistentAHost.RemoveOwnershipByItemsHost();
            persistentAHost.AddOwnershipByItemsHost();
            Assert.Equal(
                new[] { "Initialize", "ApplyEffect", "ApplyEffect", "RemoveEffect", "ApplyEffect" },
                persistentA.Lifecycle);
            Assert.True(persistentAHost.Applied);
            Assert.True(persistentAHost.AuthorApplied);

            persistentBHost.AddOwnershipByItemsHost();
            persistentBHost.RemoveOwnershipByItemsHost();
            persistentBHost.AddOwnershipByItemsHost();
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "RemoveEffect", "ApplyEffect" }, persistentB.Lifecycle);

            equipHost.EquipByItemsHost();
            equipHost.UpdateByItemsHost();
            equipHost.UnequipByItemsHost();
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Update", "RemoveEffect" }, equip.Lifecycle);

            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, once.Lifecycle);
            Assert.True(_runtime.GetGameFlag("RB01_EFFECT"));
            Assert.Equal(1, _runtime.GameFlagWrites);
            Assert.Equal(4, _runtime.Hosts.Count);
        }

        [Fact]
        public void DifferentItemIdsReserveIndependentlyAndUseIndependentSharedFlags()
        {
            var firstBead = new RecordingAcquireEffect(true);
            var firstPrayer = new RecordingAcquireEffect(true);
            var secondBead = new RecordingAcquireEffect(true);

            Provider("mod.first").Register<RecordingAcquireEffect>("RB01", () => firstBead);
            Provider("mod.first").Register<RecordingAcquireEffect>("PR01", () => firstPrayer);
            Provider("mod.second").Register<RecordingAcquireEffect>("RB02", () => secondBead);

            Assert.Empty(_diagnostics);
            Assert.Equal(1, firstBead.ActivateOnceReads);
            Assert.Equal(1, firstPrayer.ActivateOnceReads);
            Assert.Equal(1, secondBead.ActivateOnceReads);
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            _runtime.InstallItem("RB02", VanillaItemFamily.RosaryBead);
            MountInventory();

            Assert.Equal(3, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost beadHost = _runtime.Hosts.Find(host => ReferenceEquals(host.Effect, firstBead))!;
            FakeVanillaItemEffectHost prayerHost = _runtime.Hosts.Find(host => ReferenceEquals(host.Effect, firstPrayer))!;
            FakeVanillaItemEffectHost secondBeadHost = _runtime.Hosts.Find(host => ReferenceEquals(host.Effect, secondBead))!;
            Assert.True(beadHost.OnceOnlyAcquire);
            Assert.True(prayerHost.OnceOnlyAcquire);
            Assert.True(secondBeadHost.OnceOnlyAcquire);

            beadHost.AcquireByItemsHost();
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, firstBead.Lifecycle);
            Assert.True(_runtime.GetGameFlag("RB01_EFFECT"));
            Assert.False(_runtime.GetGameFlag("PR01_EFFECT"));
            Assert.False(_runtime.GetGameFlag("RB02_EFFECT"));
            Assert.Equal(new[] { "Initialize" }, firstPrayer.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, secondBead.Lifecycle);

            prayerHost.AcquireByItemsHost();
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, firstPrayer.Lifecycle);
            Assert.True(_runtime.GetGameFlag("PR01_EFFECT"));
            Assert.False(_runtime.GetGameFlag("RB02_EFFECT"));
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, firstBead.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, secondBead.Lifecycle);

            secondBeadHost.AcquireByItemsHost();
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, secondBead.Lifecycle);
            Assert.True(_runtime.GetGameFlag("RB02_EFFECT"));
            Assert.Equal(3, _runtime.GameFlagWrites);
        }

        [Fact]
        public void RecordedOnceOnlyFlagSkipsAuthorApplyButStillMarksHostAppliedAndDrivesUpdate()
        {
            _runtime.SetGameFlag("RB01_EFFECT", true, true);
            int writesBefore = _runtime.GameFlagWrites;
            var author = new RecordingAcquireEffect(true);
            Provider("mod.first").Register<RecordingAcquireEffect>("RB01", () => author);

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.True(host.OnceOnlyAcquire);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            host.AcquireByItemsHost();
            host.AcquireByItemsHost();

            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.True(host.Applied);
            Assert.False(host.AuthorApplied);
            Assert.True(_runtime.GetGameFlag("RB01_EFFECT"));
            Assert.True(_runtime.IsGameFlagPreservedInNewGamePlus("RB01_EFFECT"));
            Assert.Equal(writesBefore, _runtime.GameFlagWrites);

            host.UpdateByItemsHost();
            Assert.Equal(new[] { "Initialize", "Update" }, author.Lifecycle);
            Assert.True(host.Applied);
            Assert.False(host.AuthorApplied);
            Assert.Empty(_diagnostics);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void OnceOnlyAcquireFlagUsesTargetPreserveInNewGamePlusAndIsSharedAcrossHostRebuilds(bool preserveInNewGamePlus)
        {
            var first = new RecordingAcquireEffect(true);
            var second = new RecordingAcquireEffect(true);
            int factoryCalls = 0;
            Provider("mod.first").Register<RecordingAcquireEffect>("RB01", () =>
            {
                factoryCalls++;
                return factoryCalls == 1 ? first : second;
            });
            Assert.Empty(_diagnostics);

            FakeVanillaItem firstTarget = _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            firstTarget.PreserveInNewGamePlus = preserveInNewGamePlus;
            MountInventory();

            FakeVanillaItemEffectHost firstHost = Assert.Single(_runtime.Hosts);
            Assert.True(firstHost.OnceOnlyAcquire);
            firstHost.AcquireByItemsHost();
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, first.Lifecycle);
            Assert.True(_runtime.GetGameFlag("RB01_EFFECT"));
            Assert.Equal(preserveInNewGamePlus, _runtime.IsGameFlagPreservedInNewGamePlus("RB01_EFFECT"));
            Assert.Equal(1, _runtime.GameFlagWrites);

            firstHost.DestroyByUnity();
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Dispose" }, first.Lifecycle);
            _runtime.BeginNewGamePlus();
            Assert.Equal(preserveInNewGamePlus, _runtime.GetGameFlag("RB01_EFFECT"));

            FakeVanillaItem replacementTarget = _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            replacementTarget.PreserveInNewGamePlus = preserveInNewGamePlus;
            MountInventory();

            Assert.Equal(2, _runtime.Hosts.Count);
            Assert.Equal(2, factoryCalls);
            FakeVanillaItemEffectHost replacementHost = _runtime.Hosts[1];
            Assert.Same(replacementTarget, replacementHost.Target);
            Assert.Same(second, replacementHost.Effect);
            Assert.True(replacementHost.OnceOnlyAcquire);
            Assert.Equal(new[] { "Initialize" }, second.Lifecycle);
            Assert.Same(firstHost.Registration, replacementHost.Registration);

            replacementHost.AcquireByItemsHost();

            if (preserveInNewGamePlus)
            {
                Assert.Equal(new[] { "Initialize" }, second.Lifecycle);
                Assert.True(_runtime.GetGameFlag("RB01_EFFECT"));
                Assert.Equal(1, _runtime.GameFlagWrites);
            }
            else
            {
                Assert.Equal(new[] { "Initialize", "ApplyEffect" }, second.Lifecycle);
                Assert.True(_runtime.GetGameFlag("RB01_EFFECT"));
                Assert.False(_runtime.IsGameFlagPreservedInNewGamePlus("RB01_EFFECT"));
                Assert.Equal(2, _runtime.GameFlagWrites);
            }

            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Dispose" }, first.Lifecycle);
            Assert.Empty(_diagnostics);
        }

        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public void LaterFreshAcquireMustReproduceAcceptedBaselineAndMismatchRejectsOnlyThatMount(
            bool acceptedActivateOnce,
            bool mismatchedActivateOnce)
        {
            var first = new RecordingAcquireEffect(acceptedActivateOnce);
            var mismatched = new RecordingAcquireEffect(mismatchedActivateOnce);
            var recovered = new RecordingAcquireEffect(acceptedActivateOnce);
            int factoryCalls = 0;
            Provider("mod.first").Register<RecordingAcquireEffect>("RB01", () =>
            {
                factoryCalls++;
                if (factoryCalls == 1)
                {
                    return first;
                }

                return factoryCalls == 2 ? mismatched : recovered;
            });
            Assert.Empty(_diagnostics);

            var competitorInstances = new List<RecordingAcquireEffect>();
            Provider("mod.second").Register<RecordingAcquireEffect>("RB01", () =>
            {
                var instance = new RecordingAcquireEffect(true);
                competitorInstances.Add(instance);
                return instance;
            });
            if (acceptedActivateOnce)
            {
                var rejectedOnce = Assert.Single(competitorInstances);
                Assert.Equal(1, rejectedOnce.ActivateOnceReads);
                Assert.Empty(rejectedOnce.Lifecycle);
                string conflict = Assert.Single(_diagnostics);
                Assert.Contains("once-only acquire conflict", conflict);
                Assert.Contains("existing claimant owner='mod.first'", conflict);
            }
            else
            {
                Assert.Empty(_diagnostics);
                var claimant = Assert.Single(competitorInstances);
                Assert.Equal(1, claimant.ActivateOnceReads);
            }

            _diagnostics.Clear();
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();
            FakeVanillaItemEffectHost original = _runtime.Hosts.Find(host => ReferenceEquals(host.Effect, first))!;
            Assert.NotNull(original);
            Assert.Same(first, original.Effect);
            if (acceptedActivateOnce)
            {
                Assert.Single(_runtime.Hosts);
            }
            else
            {
                Assert.Equal(2, _runtime.Hosts.Count);
                var firstCompetitor = Assert.Single(competitorInstances);
                FakeVanillaItemEffectHost competitorHost = _runtime.Hosts.Find(
                    host => ReferenceEquals(host.Effect, firstCompetitor))!;
                Assert.NotNull(competitorHost);
                Assert.True(competitorHost.OnceOnlyAcquire);
                competitorHost.DestroyByUnity();
            }

            original.DestroyByUnity();

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();

            Assert.Equal(2, factoryCalls);
            Assert.Equal(1, mismatched.ActivateOnceReads);
            Assert.Empty(mismatched.Lifecycle);
            Assert.Equal(0, _runtime.GameFlagWrites);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.first'", diagnostic);
            Assert.Contains("itemId='RB01'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingAcquireEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='OnAcquire'", diagnostic);
            Assert.Contains("did not reproduce the accepted metadata baseline", diagnostic);
            Assert.Contains("trigger='OnAcquire', validity='AllEquippable', ActivateOnce=" + acceptedActivateOnce, diagnostic);
            Assert.Contains("trigger='OnAcquire', validity='AllEquippable', ActivateOnce=" + mismatchedActivateOnce, diagnostic);
            Assert.Contains("only this mount was rejected", diagnostic);
            if (acceptedActivateOnce)
            {
                var rejectedOnce = Assert.Single(competitorInstances);
                Assert.Equal(1, rejectedOnce.ActivateOnceReads);
                Assert.Empty(rejectedOnce.Lifecycle);
                FakeVanillaItemEffectHost stillOriginal = Assert.Single(_runtime.Hosts);
                Assert.Same(original, stillOriginal);
            }
            else
            {
                Assert.Equal(2, competitorInstances.Count);
                // The two retired hosts remain in the fake's history; only the new competitor host was added.
                Assert.Equal(3, _runtime.Hosts.Count);
                Assert.Contains(_runtime.Hosts, host => ReferenceEquals(host, original));
                Assert.Contains(_runtime.Hosts, host => ReferenceEquals(host.Effect, competitorInstances[1]));
                Assert.Equal(new[] { "Initialize" }, competitorInstances[1].Lifecycle);
                Assert.Equal(new[] { "Initialize", "Dispose" }, competitorInstances[0].Lifecycle);
            }

            _diagnostics.Clear();
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();

            Assert.Equal(3, factoryCalls);
            Assert.Empty(_diagnostics);
            if (acceptedActivateOnce)
            {
                var rejectedOnce = Assert.Single(competitorInstances);
                Assert.Equal(1, rejectedOnce.ActivateOnceReads);
                Assert.Empty(rejectedOnce.Lifecycle);
                Assert.Equal(2, _runtime.Hosts.Count);
                Assert.Same(recovered, _runtime.Hosts[1].Effect);
                Assert.True(_runtime.Hosts[1].Initialized);
            }
            else
            {
                Assert.Equal(3, competitorInstances.Count);
                Assert.Equal(5, _runtime.Hosts.Count);
                FakeVanillaItemEffectHost recoveredHost = Assert.Single(
                    _runtime.Hosts.FindAll(host => ReferenceEquals(host.Effect, recovered)));
                FakeVanillaItemEffectHost thirdCompetitorHost = Assert.Single(
                    _runtime.Hosts.FindAll(host => ReferenceEquals(host.Effect, competitorInstances[2])));
                Assert.True(recoveredHost.Initialized);
                Assert.True(thirdCompetitorHost.Initialized);
                Assert.True(thirdCompetitorHost.OnceOnlyAcquire);
                Assert.Equal(new[] { "Initialize" }, competitorInstances[1].Lifecycle);
                Assert.Equal(new[] { "Initialize" }, competitorInstances[2].Lifecycle);
            }

            Assert.Equal(new[] { "Initialize" }, recovered.Lifecycle);
            Assert.Empty(mismatched.Lifecycle);
        }

        [Fact]
        public void FreshInstanceMetadataGetterExceptionRejectsOnlyThatMountAndKeepsClaim()
        {
            var first = new RecordingAcquireEffect(true);
            var throwing = new RecordingAcquireEffect(true)
            {
                ActivateOnceFailure = new InvalidOperationException("Simulated remount metadata getter failure."),
            };
            var recovered = new RecordingAcquireEffect(true);
            int factoryCalls = 0;
            Provider("mod.first").Register<RecordingAcquireEffect>("RB01", () =>
            {
                factoryCalls++;
                if (factoryCalls == 1)
                {
                    return first;
                }

                return factoryCalls == 2 ? throwing : recovered;
            });
            Assert.Empty(_diagnostics);

            var competitor = new RecordingAcquireEffect(true);
            int competitorCalls = 0;
            Provider("mod.second").Register<RecordingAcquireEffect>("RB01", () =>
            {
                competitorCalls++;
                return competitor;
            });
            Assert.Equal(1, competitorCalls);
            Assert.Equal(1, competitor.ActivateOnceReads);
            Assert.Empty(competitor.Lifecycle);
            string conflict = Assert.Single(_diagnostics);
            Assert.Contains("once-only acquire conflict", conflict);
            Assert.Contains("existing claimant owner='mod.first'", conflict);

            _diagnostics.Clear();
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();
            Assert.Single(_runtime.Hosts).DestroyByUnity();

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();

            Assert.Equal(2, factoryCalls);
            Assert.Equal(1, throwing.ActivateOnceReads);
            Assert.Empty(throwing.Lifecycle);
            Assert.Single(_runtime.Hosts);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.first'", diagnostic);
            Assert.Contains("trigger='OnAcquire'", diagnostic);
            Assert.Contains("factory result for a new inventory instance was discarded", diagnostic);
            Assert.Contains("metadata validation failed", diagnostic);
            Assert.Contains("Simulated remount metadata getter failure.", diagnostic);

            _diagnostics.Clear();
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();
            Assert.Equal(3, factoryCalls);
            Assert.Empty(_diagnostics);
            Assert.Equal(2, _runtime.Hosts.Count);
            Assert.Same(recovered, _runtime.Hosts[1].Effect);
            Assert.Equal(new[] { "Initialize" }, recovered.Lifecycle);
            Assert.Empty(throwing.Lifecycle);
            Assert.Empty(competitor.Lifecycle);
        }

        [Fact]
        public void FailedFirstHandoffConsumesClaimantInstanceButKeepsReservationAndLaterFreshMount()
        {
            var first = new RecordingAcquireEffect(true) { ThrowOnInitialize = true };
            var recovered = new RecordingAcquireEffect(true);
            int factoryCalls = 0;
            Provider("mod.first").Register<RecordingAcquireEffect>("RB01", () =>
            {
                factoryCalls++;
                return factoryCalls == 1 ? first : recovered;
            });
            Assert.Empty(_diagnostics);
            Assert.Equal(1, first.ActivateOnceReads);

            var competitor = new RecordingAcquireEffect(true);
            int competitorCalls = 0;
            Provider("mod.second").Register<RecordingAcquireEffect>("RB01", () =>
            {
                competitorCalls++;
                return competitor;
            });
            Assert.Equal(1, competitorCalls);
            Assert.Equal(1, competitor.ActivateOnceReads);
            Assert.Empty(competitor.Lifecycle);
            string conflict = Assert.Single(_diagnostics);
            Assert.Contains("once-only acquire conflict", conflict);
            Assert.Contains("existing claimant owner='mod.first'", conflict);

            _diagnostics.Clear();
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();

            Assert.Equal(1, factoryCalls);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            Assert.Single(_runtime.Hosts);
            Assert.Equal(0, _runtime.GameFlagWrites);
            string failedMount = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.first'", failedMount);
            Assert.Contains("trigger='OnAcquire'", failedMount);
            Assert.Contains("Simulated acquire author Initialize exception.", failedMount);
            Assert.Contains("the host was retired", failedMount);

            _diagnostics.Clear();
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();

            Assert.Equal(2, factoryCalls);
            Assert.Empty(_diagnostics);
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost replacement = _runtime.Hosts[1];
            Assert.Same(recovered, replacement.Effect);
            Assert.NotSame(first, replacement.Effect);
            Assert.True(replacement.Initialized);
            Assert.True(replacement.OnceOnlyAcquire);
            Assert.Equal(new[] { "Initialize" }, recovered.Lifecycle);
            replacement.AcquireByItemsHost();
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, recovered.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            Assert.Empty(competitor.Lifecycle);
            Assert.True(_runtime.GetGameFlag("RB01_EFFECT"));
            Assert.Equal(1, _runtime.GameFlagWrites);
        }

        [Fact]
        public void ReservationCommitsAtomicallyAfterValidationWhenFactoryReentersRegistration()
        {
            var outer = new RecordingAcquireEffect(true);
            var inner = new SecondRecordingAcquireEffect(true);
            int innerFactoryCalls = 0;
            Provider("mod.outer").Register<RecordingAcquireEffect>("RB01", () =>
            {
                Provider("mod.inner").Register<SecondRecordingAcquireEffect>("RB01", () =>
                {
                    innerFactoryCalls++;
                    return inner;
                });
                return outer;
            });

            Assert.Equal(1, innerFactoryCalls);
            Assert.Equal(1, outer.ActivateOnceReads);
            Assert.Equal(1, inner.ActivateOnceReads);
            Assert.Empty(outer.Lifecycle);
            Assert.Empty(inner.Lifecycle);
            Assert.Empty(_runtime.Hosts);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.outer'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingAcquireEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='OnAcquire'", diagnostic);
            Assert.Contains("once-only acquire conflict", diagnostic);
            Assert.Contains(
                "existing claimant owner='mod.inner', declaredType='" + typeof(SecondRecordingAcquireEffect).AssemblyQualifiedName + "'",
                diagnostic);

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Same(inner, host.Effect);
            Assert.Equal("mod.inner", host.Registration.Owner);
            host.AcquireByItemsHost();
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, inner.Lifecycle);
            Assert.Empty(outer.Lifecycle);
        }

        [Fact]
        public void ProductionMetadataReaderReadsOnlyProtectedGetterAndContainsOverrideExceptionsWithoutUnity()
        {
            var diagnostics = new List<string>();
            var boundary = new ItemExtensionBoundary(diagnostics.Add);
            IVanillaItemEffectRuntimeHost runtime = Assert.IsAssignableFrom<IVanillaItemEffectRuntimeHost>(boundary.Adapter);

            var persistent = new RecordingAcquireEffect(false);
            Assert.True(runtime.TryReadVanillaItemAcquireMetadata(persistent, out bool persistentValue, out string persistentDiagnostic));
            Assert.False(persistentValue);
            Assert.Null(persistentDiagnostic);
            Assert.Equal(1, persistent.ActivateOnceReads);
            Assert.Empty(persistent.Lifecycle);

            var once = new RecordingAcquireEffect(true);
            Assert.True(runtime.TryReadVanillaItemAcquireMetadata(once, out bool onceValue, out string onceDiagnostic));
            Assert.True(onceValue);
            Assert.Null(onceDiagnostic);
            Assert.Equal(1, once.ActivateOnceReads);
            Assert.Empty(once.Lifecycle);

            var throwing = new RecordingAcquireEffect(true)
            {
                ActivateOnceFailure = new InvalidOperationException("Simulated production getter failure."),
            };
            Assert.False(runtime.TryReadVanillaItemAcquireMetadata(throwing, out bool throwingValue, out string throwingDiagnostic));
            Assert.False(throwingValue);
            Assert.Equal(1, throwing.ActivateOnceReads);
            Assert.Empty(throwing.Lifecycle);
            Assert.Contains("reading protected ModItemEffectOnAcquire.ActivateOnce failed", throwingDiagnostic);
            Assert.Contains("InvalidOperationException: Simulated production getter failure.", throwingDiagnostic);

            Assert.False(runtime.TryReadVanillaItemAcquireMetadata(new object(), out bool wrongValue, out string wrongDiagnostic));
            Assert.False(wrongValue);
            Assert.Contains("ModItemEffectOnAcquire", wrongDiagnostic);
            Assert.Empty(diagnostics);
        }

        private void MountInventory()
        {
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
        }

        private static TestOwner Provider(string owner)
        {
            return new TestOwner(owner);
        }

        private sealed class TestOwner
        {
            private readonly string _id;

            public TestOwner(string id)
            {
                _id = id;
            }

            public void Register<TEffect>(string itemId, Func<TEffect> factory)
            {
                VanillaItemEffectRegistry.Current.RegisterForOwner(_id, itemId, factory);
            }
        }
    }
}
