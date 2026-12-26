using Blasphemous.Framework.Stats.ItemExtensions;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    [Collection("VanillaItemEffectRegistry")]
    public sealed class ExternalEffectLifecycleTests : IDisposable
    {
        private readonly FakeVanillaItemEffectRuntime _runtime = new FakeVanillaItemEffectRuntime();
        private readonly List<string> _diagnostics = new List<string>();

        public ExternalEffectLifecycleTests()
        {
            VanillaItemEffectRegistry.InstallForTests(_runtime, _diagnostics.Add, "Simulated unavailable runtime.");
        }

        public void Dispose()
        {
            VanillaItemEffectRegistry.ResetForTests();
        }

        [Fact]
        public void RecreatingInventoryDisposesAnEquipAuthorOnceAndMountsAFreshDerivedFactoryInstance()
        {
            var first = new RecordingEquipEffect();
            var second = new DerivedRecordingEquipEffect();
            int factoryCalls = 0;
            Provider("mod.equip.lifecycle").Register<RecordingEquipEffect>("RB01", () =>
            {
                factoryCalls++;
                return factoryCalls == 1 ? first : second;
            });

            FakeVanillaItem original = _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();
            FakeVanillaItemEffectHost firstHost = Assert.Single(_runtime.Hosts);
            firstHost.EquipByItemsHost();
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, first.Lifecycle);
            Assert.True(firstHost.Applied);
            Assert.True(firstHost.AuthorApplied);

            VanillaItemEffectMetadataBaseline baseline = firstHost.Registration.MetadataBaseline;
            Assert.True(baseline.IsValid);
            Assert.Equal(VanillaItemEffectTrigger.OnEquip, baseline.Trigger);
            Assert.Equal(VanillaItemEffectMetadataValidity.TriggerBase, baseline.ValidityMask);
            Assert.Null(baseline.AbilityName);
            Assert.Equal(0f, baseline.EffectTime);
            Assert.False(baseline.UsePrayerDurationModifier);
            Assert.False(baseline.ActivateOnce);

            FakeVanillaItem recreated = _runtime.RecreateItem("RB01", VanillaItemFamily.RosaryBead);
            Assert.NotSame(original, recreated);
            Assert.True(firstHost.Destroyed);
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Dispose" }, first.Lifecycle);
            Assert.Equal(1, factoryCalls);
            Assert.Empty(second.Lifecycle);
            firstHost.DestroyByUnity();
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Dispose" }, first.Lifecycle);

            MountInventory();
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost replacement = _runtime.Hosts[1];
            Assert.NotSame(firstHost, replacement);
            Assert.NotSame(firstHost.Target, replacement.Target);
            Assert.Same(recreated, replacement.Target);
            Assert.Same(second, replacement.Effect);
            Assert.Equal(typeof(DerivedRecordingEquipEffect), replacement.Effect.GetType());
            Assert.Equal(2, factoryCalls);
            Assert.True(replacement.Initialized);
            Assert.Equal(new[] { "Initialize" }, second.Lifecycle);
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Dispose" }, first.Lifecycle);
            Assert.Same(firstHost.Registration, replacement.Registration);
            Assert.Same(baseline, replacement.Registration.MetadataBaseline);
            Assert.Empty(_diagnostics);
        }

        [Fact]
        public void RecreatingInventoryDisposesAnAbilityAuthorOnceAndValidatesItsCompleteFreshBaseline()
        {
            var first = new RecordingAbilityEffect { ConfiguredAbilityName = "Tirso", ConfiguredEffectTime = 4.25f };
            var second = new DerivedRecordingAbilityEffect { ConfiguredAbilityName = "Tirso", ConfiguredEffectTime = 4.25f };
            int factoryCalls = 0;
            Provider("mod.ability.lifecycle").Register<RecordingAbilityEffect>("RE01", () =>
            {
                factoryCalls++;
                return factoryCalls == 1 ? first : second;
            });

            _runtime.InstallItem("RE01", VanillaItemFamily.Relic);
            MountInventory();
            FakeVanillaItemEffectHost firstHost = Assert.Single(_runtime.Hosts);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);

            VanillaItemEffectMetadataBaseline baseline = firstHost.Registration.MetadataBaseline;
            Assert.True(baseline.IsValid);
            Assert.Equal(VanillaItemEffectTrigger.OnAbility, baseline.Trigger);
            Assert.Equal(
                VanillaItemEffectMetadataValidity.TriggerBase
                    | VanillaItemEffectMetadataValidity.AbilityName
                    | VanillaItemEffectMetadataValidity.EffectTime,
                baseline.ValidityMask);
            Assert.Equal("Tirso", baseline.AbilityName);
            Assert.Equal(4.25f, baseline.EffectTime);
            Assert.False(baseline.UsePrayerDurationModifier);
            Assert.False(baseline.ActivateOnce);

            _runtime.RecreateItem("RE01", VanillaItemFamily.Relic);
            Assert.Equal(new[] { "Initialize", "Dispose" }, first.Lifecycle);
            Assert.True(firstHost.Destroyed);
            Assert.Equal(1, factoryCalls);
            Assert.Empty(second.Lifecycle);

            MountInventory();
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost replacement = _runtime.Hosts[1];
            Assert.NotSame(firstHost, replacement);
            Assert.NotSame(firstHost.Effect, replacement.Effect);
            Assert.Equal(typeof(DerivedRecordingAbilityEffect), replacement.Effect.GetType());
            Assert.Equal(2, factoryCalls);
            Assert.Equal(new[] { "Initialize" }, second.Lifecycle);
            Assert.Equal("Tirso", replacement.MappedAbilityName);
            Assert.Equal(4.25f, replacement.MappedEffectTime);
            Assert.Same(baseline, replacement.Registration.MetadataBaseline);
            Assert.Empty(_diagnostics);
        }

        [Fact]
        public void RecreatingInventoryDisposesAPrayerUseAuthorOnceAndValidatesItsCompleteFreshBaseline()
        {
            var first = new RecordingPrayerUseEffect
            {
                EffectTimeValue = 1.75f,
                UsePrayerDurationModifierValue = true,
            };
            var second = new DerivedRecordingPrayerUseEffect
            {
                EffectTimeValue = 1.75f,
                UsePrayerDurationModifierValue = true,
            };
            int factoryCalls = 0;
            Provider("mod.prayer.lifecycle").Register<RecordingPrayerUseEffect>("PR01", () =>
            {
                factoryCalls++;
                return factoryCalls == 1 ? first : second;
            });

            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            MountInventory();
            FakeVanillaItemEffectHost firstHost = Assert.Single(_runtime.Hosts);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);

            VanillaItemEffectMetadataBaseline baseline = firstHost.Registration.MetadataBaseline;
            Assert.True(baseline.IsValid);
            Assert.Equal(VanillaItemEffectTrigger.OnPrayerUse, baseline.Trigger);
            Assert.Equal(
                VanillaItemEffectMetadataValidity.TriggerBase
                    | VanillaItemEffectMetadataValidity.EffectTime
                    | VanillaItemEffectMetadataValidity.UsePrayerDurationModifier,
                baseline.ValidityMask);
            Assert.Null(baseline.AbilityName);
            Assert.Equal(1.75f, baseline.EffectTime);
            Assert.True(baseline.UsePrayerDurationModifier);
            Assert.False(baseline.ActivateOnce);

            _runtime.RecreateItem("PR01", VanillaItemFamily.Prayer);
            Assert.Equal(new[] { "Initialize", "Dispose" }, first.Lifecycle);
            Assert.True(firstHost.Destroyed);
            Assert.Equal(1, factoryCalls);
            Assert.Empty(second.Lifecycle);

            MountInventory();
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost replacement = _runtime.Hosts[1];
            Assert.NotSame(firstHost, replacement);
            Assert.NotSame(firstHost.Effect, replacement.Effect);
            Assert.Equal(typeof(DerivedRecordingPrayerUseEffect), replacement.Effect.GetType());
            Assert.Equal(2, factoryCalls);
            Assert.Equal(new[] { "Initialize" }, second.Lifecycle);
            Assert.Same(baseline, replacement.Registration.MetadataBaseline);
            Assert.Empty(_diagnostics);
        }

        [Fact]
        public void RecreatingInventoryDisposesAnAcquireAuthorOnceAndLeavesTheOnceOnlyFlagWithGamePersistence()
        {
            var first = new RecordingAcquireEffect(true);
            var second = new DerivedRecordingAcquireEffect();
            int factoryCalls = 0;
            Provider("mod.acquire.lifecycle").Register<RecordingAcquireEffect>("RB01", () =>
            {
                factoryCalls++;
                return factoryCalls == 1 ? (RecordingAcquireEffect)first : second;
            });

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();
            FakeVanillaItemEffectHost firstHost = Assert.Single(_runtime.Hosts);
            firstHost.AcquireByItemsHost();
            Assert.True(firstHost.Applied);
            Assert.True(firstHost.AuthorApplied);
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, first.Lifecycle);
            Assert.True(_runtime.GetGameFlag("RB01_EFFECT"));
            Assert.Equal(1, _runtime.GameFlagWrites);

            VanillaItemEffectMetadataBaseline baseline = firstHost.Registration.MetadataBaseline;
            Assert.True(baseline.IsValid);
            Assert.Equal(VanillaItemEffectTrigger.OnAcquire, baseline.Trigger);
            Assert.Equal(
                VanillaItemEffectMetadataValidity.TriggerBase
                    | VanillaItemEffectMetadataValidity.ActivateOnce,
                baseline.ValidityMask);
            Assert.Null(baseline.AbilityName);
            Assert.Equal(0f, baseline.EffectTime);
            Assert.False(baseline.UsePrayerDurationModifier);
            Assert.True(baseline.ActivateOnce);

            _runtime.RecreateItem("RB01", VanillaItemFamily.RosaryBead);
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Dispose" }, first.Lifecycle);
            Assert.True(firstHost.Destroyed);
            Assert.Equal(1, factoryCalls);
            Assert.Empty(second.Lifecycle);
            Assert.True(_runtime.GetGameFlag("RB01_EFFECT"));

            MountInventory();
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost replacement = _runtime.Hosts[1];
            Assert.NotSame(firstHost, replacement);
            Assert.Equal(typeof(DerivedRecordingAcquireEffect), replacement.Effect.GetType());
            Assert.Equal(2, factoryCalls);
            Assert.Equal(new[] { "Initialize" }, second.Lifecycle);
            Assert.Equal(9, replacement.ItemsEffectType);
            Assert.Same(baseline, replacement.Registration.MetadataBaseline);
            Assert.True(_runtime.GetGameFlag("RB01_EFFECT"));

            replacement.AcquireByItemsHost();
            Assert.True(replacement.Applied);
            Assert.False(replacement.AuthorApplied);
            Assert.Equal(new[] { "Initialize" }, second.Lifecycle);
            Assert.Equal(1, _runtime.GameFlagWrites);
            Assert.True(_runtime.GetGameFlag("RB01_EFFECT"));
            Assert.Empty(_diagnostics);
        }

        [Fact]
        public void AFreshAcquireWithADifferentOnceOnlyFlagIsRejectedWithoutReplacingTheRegistration()
        {
            var first = new RecordingAcquireEffect(true);
            var mismatched = new RecordingAcquireEffect(false);
            var recovered = new RecordingAcquireEffect(true);
            int factoryCalls = 0;
            Provider("mod.acquire.rebuild").Register<RecordingAcquireEffect>("RB01", () =>
            {
                factoryCalls++;
                return factoryCalls == 1 ? first : factoryCalls == 2 ? mismatched : recovered;
            });

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();
            FakeVanillaItemEffectHost firstHost = Assert.Single(_runtime.Hosts);

            _runtime.RecreateItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();
            Assert.Single(_runtime.Hosts);
            Assert.Equal(2, factoryCalls);
            string rejected = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.acquire.rebuild'", rejected);
            Assert.Contains("itemId='RB01'", rejected);
            Assert.Contains("declaredType='Blasphemous.Framework.Stats.Tests.RecordingAcquireEffect,", rejected);
            Assert.Contains("trigger='OnAcquire'", rejected);
            Assert.Contains("ActivateOnce=True", rejected);
            Assert.Contains("ActivateOnce=False", rejected);
            Assert.Empty(mismatched.Lifecycle);
            Assert.True(firstHost.Destroyed);

            _runtime.RecreateItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost replacement = _runtime.Hosts[1];
            Assert.Same(recovered, replacement.Effect);
            Assert.NotSame(firstHost, replacement);
            Assert.Equal(3, factoryCalls);
            Assert.Equal(new[] { "Initialize" }, recovered.Lifecycle);
            Assert.Empty(mismatched.Lifecycle);
            Assert.Same(firstHost.Registration, replacement.Registration);
            Assert.Single(_diagnostics);
        }

        [Theory]
        [InlineData("OnEquip")]
        [InlineData("OnAbility")]
        [InlineData("OnPrayerUse")]
        [InlineData("OnAcquire")]
        public void FailedFirstHandoffIsContainedAndConsumedWhileALaterRebuiltTargetGetsAFreshFactoryInstance(string trigger)
        {
            const string owner = "mod.failed-first.lifecycle";
            string itemId;
            VanillaItemFamily family;
            int factoryCalls = 0;
            object firstAuthor;
            object secondAuthor;
            Action<object, string[]> lifecycle;
            switch (trigger)
            {
                case "OnEquip":
                    itemId = "RB01";
                    family = VanillaItemFamily.RosaryBead;
                    var failingEquip = new RecordingEquipEffect { ThrowOnInitialize = true };
                    var recoveredEquip = new RecordingEquipEffect();
                    Provider(owner).Register<RecordingEquipEffect>(itemId, () =>
                    {
                        factoryCalls++;
                        return factoryCalls == 1 ? failingEquip : recoveredEquip;
                    });
                    firstAuthor = failingEquip;
                    secondAuthor = recoveredEquip;
                    lifecycle = (author, expected) => Assert.Equal(expected, ((RecordingEquipEffect)author).Lifecycle);
                    break;
                case "OnAbility":
                    itemId = "RE01";
                    family = VanillaItemFamily.Relic;
                    var failingAbility = new FailingInitializeAbilityEffect();
                    var recoveredAbility = new RecordingAbilityEffect();
                    Provider(owner).Register<RecordingAbilityEffect>(itemId, () =>
                    {
                        factoryCalls++;
                        return factoryCalls == 1 ? (RecordingAbilityEffect)failingAbility : recoveredAbility;
                    });
                    firstAuthor = failingAbility;
                    secondAuthor = recoveredAbility;
                    lifecycle = (author, expected) => Assert.Equal(expected, ((RecordingAbilityEffect)author).Lifecycle);
                    break;
                case "OnPrayerUse":
                    itemId = "PR01";
                    family = VanillaItemFamily.Prayer;
                    var failingPrayer = new RecordingPrayerUseEffect
                    {
                        InitializeFailure = new InvalidOperationException("Simulated prayer author initialize failure."),
                    };
                    var recoveredPrayer = new RecordingPrayerUseEffect();
                    Provider(owner).Register<RecordingPrayerUseEffect>(itemId, () =>
                    {
                        factoryCalls++;
                        return factoryCalls == 1 ? failingPrayer : recoveredPrayer;
                    });
                    firstAuthor = failingPrayer;
                    secondAuthor = recoveredPrayer;
                    lifecycle = (author, expected) => Assert.Equal(expected, ((RecordingPrayerUseEffect)author).Lifecycle);
                    break;
                case "OnAcquire":
                    itemId = "RB01";
                    family = VanillaItemFamily.RosaryBead;
                    var failingAcquire = new RecordingAcquireEffect(true) { ThrowOnInitialize = true };
                    var recoveredAcquire = new DerivedRecordingAcquireEffect();
                    Provider(owner).Register<RecordingAcquireEffect>(itemId, () =>
                    {
                        factoryCalls++;
                        return factoryCalls == 1 ? (RecordingAcquireEffect)failingAcquire : recoveredAcquire;
                    });
                    firstAuthor = failingAcquire;
                    secondAuthor = recoveredAcquire;
                    lifecycle = (author, expected) => Assert.Equal(expected, ((RecordingAcquireEffect)author).Lifecycle);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(trigger));
            }

            Assert.Equal(1, factoryCalls);
            lifecycle(firstAuthor, new string[0]);
            _runtime.InstallItem(itemId, family);
            MountInventory();
            Assert.Single(_runtime.Hosts);
            FakeVanillaItemEffectHost failed = _runtime.Hosts[0];
            Assert.True(failed.Initialized);
            Assert.Same(firstAuthor, failed.Effect);
            Assert.False(failed.Destroyed);
            Assert.True(
                TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsPendingDestruction(failed));
            lifecycle(firstAuthor, new[] { "Initialize" });
            string rejected = Assert.Single(_diagnostics);
            Assert.Contains("owner='" + owner + "'", rejected);
            Assert.Contains("itemId='" + itemId + "'", rejected);
            Assert.Contains("declaredType='Blasphemous.Framework.Stats.Tests.Recording", rejected);
            Assert.Contains("trigger='" + trigger + "'", rejected);

            MountInventory();
            Assert.Equal(1, factoryCalls);
            Assert.Single(_runtime.Hosts);
            Assert.Same(failed, _runtime.Hosts[0]);
            lifecycle(firstAuthor, new[] { "Initialize" });
            lifecycle(secondAuthor, new string[0]);
            Assert.Single(_diagnostics);

            _runtime.RecreateItem(itemId, family);
            Assert.True(failed.Destroyed);
            lifecycle(firstAuthor, new[] { "Initialize", "Dispose" });
            failed.DestroyByUnity();
            lifecycle(firstAuthor, new[] { "Initialize", "Dispose" });
            Assert.Equal(1, factoryCalls);
            Assert.Single(_diagnostics);

            MountInventory();
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost recovered = _runtime.Hosts[1];
            Assert.NotSame(failed, recovered);
            Assert.NotSame(failed.Target, recovered.Target);
            Assert.NotSame(firstAuthor, recovered.Effect);
            Assert.Same(secondAuthor, recovered.Effect);
            Assert.True(recovered.Initialized);
            Assert.Equal(2, factoryCalls);
            lifecycle(firstAuthor, new[] { "Initialize", "Dispose" });
            lifecycle(secondAuthor, new[] { "Initialize" });
            Assert.Same(failed.Registration, recovered.Registration);
            Assert.Single(_diagnostics);
        }

        [Fact]
        public void SceneTransitionAndSaveReplayPreserveAllFourHostsWhileOnlyNaturalItemsMessagesDriveAuthors()
        {
            var equip = new RecordingEquipEffect();
            var ability = new RecordingAbilityEffect { ConfiguredAbilityName = "TestAbility" };
            var prayer = new RecordingPrayerUseEffect();
            var acquire = new RecordingAcquireEffect(true);
            int equipFactories = 0;
            int abilityFactories = 0;
            int prayerFactories = 0;
            int acquireFactories = 0;
            Provider("mod.lifecycle.preserved").Register<RecordingEquipEffect>("RB01", () =>
            {
                equipFactories++;
                return equip;
            });
            Provider("mod.lifecycle.preserved").Register<RecordingAbilityEffect>("RE01", () =>
            {
                abilityFactories++;
                return ability;
            });
            Provider("mod.lifecycle.preserved").Register<RecordingPrayerUseEffect>("PR01", () =>
            {
                prayerFactories++;
                return prayer;
            });
            Provider("mod.lifecycle.preserved").Register<RecordingAcquireEffect>("RB02", () =>
            {
                acquireFactories++;
                return acquire;
            });
            _runtime.InstallAbility("TestAbility");
            FakeVanillaItem equipItem = _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            FakeVanillaItem abilityItem = _runtime.InstallItem("RE01", VanillaItemFamily.Relic);
            FakeVanillaItem prayerItem = _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            FakeVanillaItem acquireItem = _runtime.InstallItem("RB02", VanillaItemFamily.RosaryBead);

            MountInventory();
            Assert.Equal(4, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost[] originalHosts = _runtime.Hosts.ToArray();
            FakeVanillaItemEffectHost equipHost = HostForEffect(equip);
            FakeVanillaItemEffectHost abilityHost = HostForEffect(ability);
            FakeVanillaItemEffectHost prayerHost = HostForEffect(prayer);
            FakeVanillaItemEffectHost acquireHost = HostForEffect(acquire);
            Assert.Same(equipItem, equipHost.Target);
            Assert.Same(abilityItem, abilityHost.Target);
            Assert.Same(prayerItem, prayerHost.Target);
            Assert.Same(acquireItem, acquireHost.Target);
            Assert.Equal(new[] { "Initialize" }, equip.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, ability.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, prayer.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, acquire.Lifecycle);
            Assert.Equal(4, equipFactories + abilityFactories + prayerFactories + acquireFactories);

            _runtime.TransitionSceneKeepingInventory();
            MountInventory();
            AssertSameHosts(originalHosts);
            Assert.Equal(1, equipFactories);
            Assert.Equal(1, abilityFactories);
            Assert.Equal(1, prayerFactories);
            Assert.Equal(1, acquireFactories);
            Assert.Equal(new[] { "Initialize" }, equip.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, ability.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, prayer.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, acquire.Lifecycle);

            equipHost.EquipByItemsHost();
            abilityHost.EquipByItemsHost();
            prayerHost.EquipByItemsHost();
            acquireHost.AcquireByItemsHost();
            string[] equippedLifecycle = equip.Lifecycle.ToArray();
            string[] abilityEquippedLifecycle = ability.Lifecycle.ToArray();
            string[] prayerEquippedLifecycle = prayer.Lifecycle.ToArray();
            string[] acquiredLifecycle = acquire.Lifecycle.ToArray();
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, equippedLifecycle);
            Assert.Equal(new[] { "Initialize" }, abilityEquippedLifecycle);
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, prayerEquippedLifecycle);
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, acquiredLifecycle);

            _runtime.ReplaySaveKeepingInventory();
            AssertSameHosts(originalHosts);
            Assert.Equal(equippedLifecycle, equip.Lifecycle.ToArray());
            Assert.Equal(abilityEquippedLifecycle, ability.Lifecycle.ToArray());
            Assert.Equal(prayerEquippedLifecycle, prayer.Lifecycle.ToArray());
            Assert.Equal(acquiredLifecycle, acquire.Lifecycle.ToArray());
            Assert.Equal(4, equipFactories + abilityFactories + prayerFactories + acquireFactories);

            MountInventory();
            AssertSameHosts(originalHosts);
            Assert.Equal(equippedLifecycle, equip.Lifecycle.ToArray());
            Assert.Equal(abilityEquippedLifecycle, ability.Lifecycle.ToArray());
            Assert.Equal(prayerEquippedLifecycle, prayer.Lifecycle.ToArray());
            Assert.Equal(acquiredLifecycle, acquire.Lifecycle.ToArray());
            Assert.Equal(4, equipFactories + abilityFactories + prayerFactories + acquireFactories);

            equipHost.UpdateByItemsHost();
            abilityHost.UpdateByItemsHost();
            prayerHost.UpdateByItemsHost();
            acquireHost.UpdateByItemsHost();
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Update" }, equip.Lifecycle);
            Assert.Contains("Update", ability.Lifecycle);
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Update" }, prayer.Lifecycle);
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Update" }, acquire.Lifecycle);
            AssertSameHosts(originalHosts);
            Assert.Equal(1, equipFactories);
            Assert.Equal(1, abilityFactories);
            Assert.Equal(1, prayerFactories);
            Assert.Equal(1, acquireFactories);
            Assert.Equal(1, _runtime.GameFlagWrites);
            Assert.True(_runtime.GetGameFlag("RB02_EFFECT"));
            Assert.Empty(_diagnostics);
        }

        [Fact]
        public void PendingAndDestroyedHostsArePrunedWhileTheRegistrationRemountsFreshInstancesOnTheSameLiveObject()
        {
            var first = new RecordingEquipEffect();
            var second = new RecordingEquipEffect();
            var third = new DerivedRecordingEquipEffect();
            int factoryCalls = 0;
            Provider("mod.provenance.lifecycle").Register<RecordingEquipEffect>("RB01", () =>
            {
                factoryCalls++;
                return factoryCalls == 1 ? first : factoryCalls == 2 ? second : (RecordingEquipEffect)third;
            });
            FakeVanillaItem liveItem = _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();
            FakeVanillaItemEffectHost pending = Assert.Single(_runtime.Hosts);
            Assert.Same(first, pending.Effect);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);

            _runtime.NotifyHostPendingDestruction(pending);
            Assert.False(pending.Destroyed);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsPendingDestruction(pending));
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);

            MountInventory();
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost replacement = _runtime.Hosts[1];
            Assert.NotSame(pending, replacement);
            Assert.Same(liveItem, replacement.Target);
            Assert.Same(second, replacement.Effect);
            Assert.Equal(2, factoryCalls);
            Assert.Equal(new[] { "Initialize" }, second.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsPendingDestruction(pending));
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(replacement));

            pending.DestroyByUnity();
            Assert.True(pending.Destroyed);
            Assert.Equal(new[] { "Initialize", "Dispose" }, first.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, second.Lifecycle);
            pending.DestroyByUnity();
            Assert.Equal(new[] { "Initialize", "Dispose" }, first.Lifecycle);

            replacement.DestroyByUnity();
            Assert.True(replacement.Destroyed);
            Assert.Equal(new[] { "Initialize", "Dispose" }, second.Lifecycle);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsPendingDestruction(replacement));
            replacement.DestroyByUnity();
            Assert.Equal(new[] { "Initialize", "Dispose" }, second.Lifecycle);

            MountInventory();
            Assert.Equal(3, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost afterDestroy = _runtime.Hosts[2];
            Assert.NotSame(pending, afterDestroy);
            Assert.NotSame(replacement, afterDestroy);
            Assert.Same(liveItem, afterDestroy.Target);
            Assert.Same(third, afterDestroy.Effect);
            Assert.Equal(typeof(DerivedRecordingEquipEffect), afterDestroy.Effect.GetType());
            Assert.Equal(3, factoryCalls);
            Assert.Equal(new[] { "Initialize" }, third.Lifecycle);
            Assert.Same(pending.Registration, afterDestroy.Registration);
            Assert.Empty(_diagnostics);
        }

        [Fact]
        public void OneAuthorInstanceCannotBeTheRetainedFirstInstanceOfTwoAcceptedRegistrations()
        {
            var shared = new RecordingEquipEffect();
            Provider("mod.first.owner").Register<RecordingEquipEffect>("RB01", () => shared);
            Provider("mod.second.owner").Register<RecordingEquipEffect>("PR01", () => shared);

            string rejected = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.second.owner'", rejected);
            Assert.Contains("itemId='PR01'", rejected);
            Assert.Contains("owner='mod.first.owner'", rejected);
            Assert.Contains("itemId='RB01'", rejected);
            Assert.Empty(shared.Lifecycle);
            Assert.Empty(_runtime.Hosts);

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();
            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Same(shared, host.Effect);
            Assert.Equal("mod.first.owner", host.Registration.Owner);
            Assert.Equal(new[] { "Initialize" }, shared.Lifecycle);
            Assert.Single(_diagnostics);
        }

        [Fact]
        public void RemountCannotReuseAnAuthorInstanceOwnedByAnotherAcceptedRegistrationAndTheRegistrationRecovers()
        {
            var ownedElsewhere = new RecordingEquipEffect();
            var secondFirst = new RecordingEquipEffect();
            var recovered = new RecordingEquipEffect();
            int secondFactories = 0;
            Provider("mod.first.owner").Register<RecordingEquipEffect>("RB01", () => ownedElsewhere);
            Provider("mod.second.owner").Register<RecordingEquipEffect>("PR01", () =>
            {
                secondFactories++;
                return secondFactories == 1 ? secondFirst : secondFactories == 2 ? ownedElsewhere : recovered;
            });

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            MountInventory();
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost original = HostForEffect(secondFirst);
            Assert.Same(secondFirst, original.Effect);
            Assert.Equal(new[] { "Initialize" }, secondFirst.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, ownedElsewhere.Lifecycle);
            Assert.Single(_runtime.Hosts, host => ReferenceEquals(host.Effect, ownedElsewhere));

            _runtime.RecreateItem("PR01", VanillaItemFamily.Prayer);
            MountInventory();
            Assert.Equal(2, _runtime.Hosts.Count);
            Assert.Equal(2, secondFactories);
            string rejected = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.second.owner'", rejected);
            Assert.Contains("itemId='PR01'", rejected);
            Assert.Contains("owner='mod.first.owner'", rejected);
            Assert.Contains("itemId='RB01'", rejected);
            Assert.Equal(new[] { "Initialize" }, ownedElsewhere.Lifecycle);
            Assert.Equal(new[] { "Initialize", "Dispose" }, secondFirst.Lifecycle);
            Assert.True(original.Destroyed);

            _runtime.RecreateItem("PR01", VanillaItemFamily.Prayer);
            MountInventory();
            Assert.Equal(3, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost replacement = HostForEffect(recovered);
            Assert.Same(recovered, replacement.Effect);
            Assert.NotSame(original, replacement);
            Assert.Equal(3, secondFactories);
            Assert.Equal(new[] { "Initialize" }, recovered.Lifecycle);
            Assert.Same(original.Registration, replacement.Registration);
            Assert.Equal("mod.second.owner", replacement.Registration.Owner);
            Assert.Equal(new[] { "Initialize" }, ownedElsewhere.Lifecycle);
            Assert.Single(_diagnostics);
        }

        [Fact]
        public void RuntimeCannotReturnAnotherRegistrationsLiveHostAndOnlyThatRemountIsRejected()
        {
            var firstOwnerAuthor = new RecordingEquipEffect();
            var secondFirst = new RecordingEquipEffect();
            var refusedAuthor = new RecordingEquipEffect();
            var recovered = new RecordingEquipEffect();
            int secondFactories = 0;
            Provider("mod.first.host.owner").Register<RecordingEquipEffect>("RB01", () => firstOwnerAuthor);
            Provider("mod.second.host.owner").Register<RecordingEquipEffect>("PR01", () =>
            {
                secondFactories++;
                return secondFactories == 1
                    ? secondFirst
                    : secondFactories == 2 ? refusedAuthor : recovered;
            });
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);

            MountInventory();
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost firstHost = HostForEffect(firstOwnerAuthor);
            FakeVanillaItemEffectHost secondOriginal = HostForEffect(secondFirst);
            Assert.Equal(new[] { "Initialize" }, firstOwnerAuthor.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, secondFirst.Lifecycle);

            _runtime.RecreateItem("PR01", VanillaItemFamily.Prayer);
            Assert.True(secondOriginal.Destroyed);
            Assert.Equal(new[] { "Initialize", "Dispose" }, secondFirst.Lifecycle);
            Assert.False(firstHost.Destroyed);
            _runtime.ReturnExistingHostOnNextMount = firstHost;

            MountInventory();
            Assert.Equal(2, secondFactories);
            Assert.Equal(2, _runtime.Hosts.Count);
            Assert.Contains(_runtime.Events, entry => entry == "runtime:MountReturnedExistingHost:RB01");
            string rejected = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.second.host.owner'", rejected);
            Assert.Contains("itemId='PR01'", rejected);
            Assert.Contains("owner='mod.first.host.owner'", rejected);
            Assert.Contains("itemId='RB01'", rejected);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(firstHost));
            Assert.Same(firstHost, HostForEffect(firstOwnerAuthor));
            Assert.Equal(new[] { "Initialize" }, firstOwnerAuthor.Lifecycle);
            Assert.Equal(new[] { "Initialize", "Dispose" }, secondFirst.Lifecycle);
            Assert.Empty(refusedAuthor.Lifecycle);
            Assert.Equal(2, _runtime.Hosts.Count);

            _runtime.RecreateItem("PR01", VanillaItemFamily.Prayer);
            MountInventory();
            Assert.Equal(3, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost replacement = HostForEffect(recovered);
            Assert.NotSame(firstHost, replacement);
            Assert.NotSame(secondOriginal, replacement);
            Assert.NotSame(firstOwnerAuthor, replacement.Effect);
            Assert.Equal(typeof(RecordingEquipEffect), replacement.Effect.GetType());
            Assert.Equal(3, secondFactories);
            Assert.Equal(new[] { "Initialize" }, recovered.Lifecycle);
            Assert.Same(secondOriginal.Registration, replacement.Registration);
            Assert.Equal("mod.second.host.owner", replacement.Registration.Owner);
            Assert.Same(firstHost, HostForEffect(firstOwnerAuthor));
            Assert.Equal(new[] { "Initialize" }, firstOwnerAuthor.Lifecycle);
            Assert.Empty(refusedAuthor.Lifecycle);
            Assert.Single(_diagnostics);
        }

        [Fact]
        public void RuntimeCannotResurrectItsOwnPendingHostAndALaterRebuiltTargetGetsAFreshAuthor()
        {
            var first = new RecordingEquipEffect();
            var refusedAuthor = new RecordingEquipEffect();
            var recovered = new RecordingEquipEffect();
            int factoryCalls = 0;
            Provider("mod.retired.host.owner").Register<RecordingEquipEffect>("RB01", () =>
            {
                factoryCalls++;
                return factoryCalls == 1 ? first : factoryCalls == 2 ? refusedAuthor : recovered;
            });
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            MountInventory();
            FakeVanillaItemEffectHost original = Assert.Single(_runtime.Hosts);
            Assert.Same(first, original.Effect);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);

            _runtime.NotifyHostPendingDestruction(original);
            _runtime.ReturnExistingHostOnNextMount = original;
            MountInventory();
            Assert.Equal(2, factoryCalls);
            Assert.Single(_runtime.Hosts);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsPendingDestruction(original));
            Assert.False(original.Destroyed);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            Assert.Empty(refusedAuthor.Lifecycle);
            Assert.Contains(_runtime.Events, entry => entry == "runtime:MountReturnedExistingHost:RB01");
            string rejected = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.retired.host.owner'", rejected);
            Assert.Contains("itemId='RB01'", rejected);

            MountInventory();
            Assert.Equal(2, factoryCalls);
            Assert.Single(_runtime.Hosts);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            Assert.Empty(refusedAuthor.Lifecycle);
            Assert.Single(_diagnostics);

            _runtime.RecreateItem("RB01", VanillaItemFamily.RosaryBead);
            Assert.True(original.Destroyed);
            Assert.Equal(new[] { "Initialize", "Dispose" }, first.Lifecycle);
            original.DestroyByUnity();
            Assert.Equal(new[] { "Initialize", "Dispose" }, first.Lifecycle);
            MountInventory();
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost replacement = Assert.Single(_runtime.Hosts, host => !host.Destroyed);
            Assert.NotSame(original, replacement);
            Assert.NotSame(original.Target, replacement.Target);
            Assert.NotSame(original.Effect, replacement.Effect);
            Assert.Same(recovered, replacement.Effect);
            Assert.Equal(3, factoryCalls);
            Assert.Equal(new[] { "Initialize" }, recovered.Lifecycle);
            Assert.Empty(refusedAuthor.Lifecycle);
            Assert.Equal(new[] { "Initialize", "Dispose" }, first.Lifecycle);
            Assert.Same(original.Registration, replacement.Registration);
            Assert.Single(_diagnostics);
        }

        [Theory]
        [InlineData("Equip")]
        [InlineData("Ability")]
        [InlineData("PrayerUse")]
        [InlineData("Acquire")]
        public void LateRegistrationOfAnyTriggerIsRejectedAndNeverDeferredToARebuild(string kind)
        {
            const string owner = "mod.late.lifecycle";
            int lateFactoryCalls = 0;
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            string trigger;
            string itemId;
            Type declaredType;
            VanillaItemFamily family;
            switch (kind)
            {
                case "Equip":
                    trigger = "OnEquip";
                    itemId = "RB01";
                    declaredType = typeof(RecordingEquipEffect);
                    family = VanillaItemFamily.RosaryBead;
                    Provider(owner).Register<RecordingEquipEffect>(itemId, () =>
                    {
                        lateFactoryCalls++;
                        return new RecordingEquipEffect();
                    });
                    break;
                case "Ability":
                    trigger = "OnAbility";
                    itemId = "RE01";
                    declaredType = typeof(RecordingAbilityEffect);
                    family = VanillaItemFamily.Relic;
                    Provider(owner).Register<RecordingAbilityEffect>(itemId, () =>
                    {
                        lateFactoryCalls++;
                        return new RecordingAbilityEffect();
                    });
                    break;
                case "PrayerUse":
                    trigger = "OnPrayerUse";
                    itemId = "PR01";
                    declaredType = typeof(RecordingPrayerUseEffect);
                    family = VanillaItemFamily.Prayer;
                    Provider(owner).Register<RecordingPrayerUseEffect>(itemId, () =>
                    {
                        lateFactoryCalls++;
                        return new RecordingPrayerUseEffect();
                    });
                    break;
                case "Acquire":
                    trigger = "OnAcquire";
                    itemId = "RB01";
                    declaredType = typeof(RecordingAcquireEffect);
                    family = VanillaItemFamily.RosaryBead;
                    Provider(owner).Register<RecordingAcquireEffect>(itemId, () =>
                    {
                        lateFactoryCalls++;
                        return new RecordingAcquireEffect(true);
                    });
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind));
            }

            Assert.Equal(0, lateFactoryCalls);
            string rejected = Assert.Single(_diagnostics);
            Assert.Contains("owner='" + owner + "'", rejected);
            Assert.Contains("itemId='" + itemId + "'", rejected);
            Assert.Contains("declaredType='" + declaredType.FullName + ",", rejected);
            Assert.Contains("trigger='" + trigger + "'", rejected);
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            _runtime.InstallItem(itemId, family);
            MountInventory();
            Assert.Empty(_runtime.Hosts);
            Assert.Equal(0, lateFactoryCalls);
            Assert.Single(_diagnostics);

            _runtime.RecreateItem(itemId, family);
            MountInventory();
            Assert.Empty(_runtime.Hosts);
            Assert.Equal(0, lateFactoryCalls);
            Assert.Single(_diagnostics);
        }

        private void MountInventory()
        {
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
        }

        private FakeVanillaItemEffectHost HostForEffect(object effect)
        {
            foreach (FakeVanillaItemEffectHost host in _runtime.Hosts)
            {
                if (ReferenceEquals(host.Effect, effect))
                {
                    return host;
                }
            }

            throw new InvalidOperationException("No fake Items host holds the expected author fixture.");
        }

        private void AssertSameHosts(FakeVanillaItemEffectHost[] expected)
        {
            Assert.Equal(expected.Length, _runtime.Hosts.Count);
            for (int index = 0; index < expected.Length; index++)
            {
                Assert.Same(expected[index], _runtime.Hosts[index]);
            }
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

    public sealed class FailingInitializeAbilityEffect : RecordingAbilityEffect
    {
        protected override void Initialize()
        {
            base.Initialize();
            throw new InvalidOperationException("Simulated ability author initialize failure.");
        }
    }

    public sealed class DerivedRecordingAcquireEffect : RecordingAcquireEffect
    {
        public DerivedRecordingAcquireEffect() : base(true)
        {
        }
    }
}
