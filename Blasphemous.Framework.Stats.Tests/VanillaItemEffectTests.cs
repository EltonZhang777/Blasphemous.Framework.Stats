using Blasphemous.Framework.Items;
using Blasphemous.Framework.Stats.ItemExtensions;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.ModdingAPI;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Drives Stats-owned registration against a plain-data runtime host. ModdingAPI constructs
    /// its real provider only inside the game's mod loader, so positive cases enter through the
    /// internal owner-taking entry used by the thin public extension; the null-provider case
    /// invokes the public extension itself. These tests prove validation, factory gating and
    /// orchestration only. They do not instantiate Unity components, apply Harmony patches or
    /// run Items' host implementation.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class VanillaItemEffectTests : IDisposable
    {
        private readonly FakeVanillaItemEffectRuntime _runtime = new();
        private readonly List<string> _diagnostics = new();

        public VanillaItemEffectTests()
        {
            VanillaItemEffectRegistry.InstallForTests(_runtime, _diagnostics.Add);
        }

        public void Dispose()
        {
            VanillaItemEffectRegistry.ResetForTests();
        }

        [Fact]
        public void RegistrationRetainsExactlyOneUnattachedInstanceAndFirstMountUsesIt()
        {
            int factoryCalls = 0;
            var first = new RecordingEquipEffect();
            Func<RecordingEquipEffect> factory = () =>
            {
                factoryCalls++;
                return first;
            };

            Provider("mod.author").Register("RB01", factory);

            Assert.Equal(1, factoryCalls);
            Assert.Empty(_diagnostics);
            Assert.Empty(_runtime.Hosts);
            Assert.Empty(first.Lifecycle);

            FakeVanillaItem item = _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            Assert.Empty(_runtime.Hosts);
            Assert.Empty(first.Lifecycle);

            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Equal(1, factoryCalls);
            Assert.Same(item, host.Target);
            Assert.Same(first, host.Effect);
            Assert.True(host.Initialized);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(host));

            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Single(_runtime.Hosts);
            Assert.Equal(1, factoryCalls);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
        }

        [Fact]
        public void CreationPassMountsBeforeANaturalAddMessageEvenForTheCarryOnStartShape()
        {
            Provider("mod.author").Register<RecordingEquipEffect>(
                "RB01",
                () => new RecordingEquipEffect());
            FakeVanillaItem immediate = _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);

            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            // Mirrors a BaseInventoryObject.Add call during the creation pass: the Stats prefix
            // has an opportunity to attach before the original method sends its natural message.
            VanillaItemEffectRegistry.Current.MountBeforeNaturalAdd(immediate);
            _runtime.Events.Add("natural:OnAddInventoryObject:RB01");
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Same(immediate, host.Target);
            Assert.True(host.Initialized);
            Assert.Equal(new[] { "Initialize" }, ((RecordingEquipEffect)host.Effect).Lifecycle);
            int live = _runtime.Events.IndexOf("live-created:RB01");
            int initialized = _runtime.Events.IndexOf("items-host:Initialize:RB01");
            int addMessage = _runtime.Events.IndexOf("natural:OnAddInventoryObject:RB01");
            Assert.True(live >= 0 && live < initialized && initialized < addMessage);
        }

        [Fact]
        public void PostfixMountCompletesBeforeLaterNaturalEquipMessagesAndDriveOnlyTheFakeItemsHost()
        {
            var author = new RecordingEquipEffect();
            Provider("mod.author").Register<RecordingEquipEffect>("PR01", () => author);
            FakeVanillaItem item = _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);

            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.True(host.Initialized);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);

            host.EquipByItemsHost();

            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, author.Lifecycle);
            int initialized = _runtime.Events.IndexOf("items-host:Initialize:PR01");
            int equipMessage = _runtime.Events.IndexOf("natural:OnEquipInventoryObject:PR01");
            Assert.True(initialized >= 0 && initialized < equipMessage);
            Assert.Same(item, host.Target);
        }

        [Fact]
        public void MountingOutsideACreationPassIsNeverLazyAttachedOrRetried()
        {
            Provider("mod.author").Register<RecordingEquipEffect>(
                "RB01",
                () => new RecordingEquipEffect());
            FakeVanillaItem item = _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);

            VanillaItemEffectRegistry.Current.MountBeforeNaturalAdd(item);
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Empty(_runtime.Hosts);
            Assert.Equal(new[] { "live-created:RB01" }, _runtime.Events);
        }

        [Fact]
        public void RepeatedEquipUnequipUpdateAndDestroyReuseOneHostAndOneAuthorInstance()
        {
            var author = new RecordingEquipEffect();
            int factoryCalls = 0;
            Provider("mod.author").Register<RecordingEquipEffect>(
                "RB01",
                () =>
                {
                    factoryCalls++;
                    return author;
                });
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);

            host.EquipByItemsHost();
            host.EquipByItemsHost();
            host.UpdateByItemsHost();
            host.EquipByItemsHost();
            host.UnequipByItemsHost();
            host.UnequipByItemsHost();
            host.UpdateByItemsHost();
            host.EquipByItemsHost();
            host.UpdateByItemsHost();
            host.DestroyByUnity();
            host.EquipByItemsHost();
            host.UnequipByItemsHost();
            host.UpdateByItemsHost();
            host.DestroyByUnity();

            Assert.Equal(
                new[]
                {
                    "Initialize", "ApplyEffect", "Update", "RemoveEffect", "ApplyEffect", "Update", "Dispose",
                },
                author.Lifecycle);
            Assert.Equal(
                new[]
                {
                    "Initialize", "Equip", "Equip", "Update", "Equip", "Unequip", "Unequip", "Update", "Equip", "Update",
                    "Destroy", "EquipAfterDestroy", "UnequipAfterDestroy", "UpdateAfterDestroy",
                },
                host.Operations);
            Assert.Single(_runtime.Hosts);
            Assert.Same(author, host.Effect);
            Assert.Equal(1, factoryCalls);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsPendingDestruction(host));
        }

        [Fact]
        public void RebuiltInventoryObjectGetsItsOwnTrackedHostAndFreshFactoryInstanceWhileOldHostDisposesIndependently()
        {
            var instances = new List<RecordingEquipEffect>();
            Provider("mod.author").Register<RecordingEquipEffect>(
                "RB01",
                () =>
                {
                    var instance = new RecordingEquipEffect();
                    instances.Add(instance);
                    return instance;
                });

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            FakeVanillaItemEffectHost oldHost = Assert.Single(_runtime.Hosts);
            oldHost.EquipByItemsHost();

            FakeVanillaItem rebuilt = _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(2, instances.Count);
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost newHost = _runtime.Hosts[1];
            Assert.NotSame(oldHost, newHost);
            Assert.Same(rebuilt, newHost.Target);
            Assert.NotSame(oldHost.Effect, newHost.Effect);
            Assert.Same(instances[0], oldHost.Effect);
            Assert.Same(instances[1], newHost.Effect);
            Assert.Same(oldHost.Registration, newHost.Registration);
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, instances[0].Lifecycle);
            Assert.Equal(new[] { "Initialize" }, instances[1].Lifecycle);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(newHost));

            newHost.EquipByItemsHost();
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, instances[0].Lifecycle);
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, instances[1].Lifecycle);

            oldHost.DestroyByUnity();
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Dispose" }, instances[0].Lifecycle);
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, instances[1].Lifecycle);
            Assert.False(newHost.Destroyed);
        }

        [Theory]
        [InlineData("RB01", "RosaryBead")]
        [InlineData("PR01", "Prayer")]
        [InlineData("HE01", "SwordHeart")]
        [InlineData("RE01", "Relic")]
        public void EverySupportedVanillaFamilyMountsAndDrivesAnExternalEquipAuthor(string itemId, string familyName)
        {
            VanillaItemFamily family = (VanillaItemFamily)Enum.Parse(typeof(VanillaItemFamily), familyName);
            var author = new RecordingEquipEffect();
            Provider("mod.author").Register<RecordingEquipEffect>(itemId, () => author);
            _runtime.InstallItem(itemId, family);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Same(author, host.Effect);
            Assert.Equal(family, host.Target.Family);
            host.EquipByItemsHost();
            host.UpdateByItemsHost();
            host.UnequipByItemsHost();
            host.DestroyByUnity();

            Assert.Equal(
                new[] { "Initialize", "ApplyEffect", "Update", "RemoveEffect", "Dispose" },
                author.Lifecycle);
            Assert.Empty(_diagnostics);
        }

        [Theory]
        [InlineData("RB01")]
        [InlineData("RB999")]
        [InlineData("PR01")]
        [InlineData("PR123")]
        [InlineData("HE01")]
        [InlineData("HE123")]
        [InlineData("RE01")]
        [InlineData("RE123")]
        public void CanonicalTwoOrThreeDigitVanillaIdsAreAcceptedWithoutTrimmingOrCaseConversion(string itemId)
        {
            int calls = 0;
            Provider("mod.author").Register<RecordingEquipEffect>(
                itemId,
                () =>
                {
                    calls++;
                    return new RecordingEquipEffect();
                });

            Assert.Equal(1, calls);
            Assert.Empty(_diagnostics);
            Assert.Empty(_runtime.Hosts);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("rb01")]
        [InlineData("Rb01")]
        [InlineData(" RB01")]
        [InlineData("RB01 ")]
        [InlineData("RB01\n")]
        [InlineData("RB1")]
        [InlineData("RB0001")]
        [InlineData("RB0A")]
        [InlineData("RB-01")]
        [InlineData("RB01extra")]
        [InlineData("CO01")]
        [InlineData("QI01")]
        [InlineData("XX01")]
        [InlineData("RB٠١")]
        public void NonCanonicalOrUnsupportedFamilyIdsAreRejectedBeforeTheFactory(string itemId)
        {
            int calls = 0;
            Func<RecordingEquipEffect> factory = () =>
            {
                calls++;
                return new RecordingEquipEffect();
            };

            Provider("mod.author").Register(itemId!, factory);

            Assert.Equal(0, calls);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingEquipEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='OnEquip'", diagnostic);
            Assert.Contains("canonical vanilla item ID", diagnostic);
            Assert.Empty(_runtime.Hosts);
        }

        [Fact]
        public void ANullProviderIsRejectedFailSoftBeforeTheFactory()
        {
            int calls = 0;
            Func<RecordingEquipEffect> factory = () =>
            {
                calls++;
                return new RecordingEquipEffect();
            };

            VanillaItemEffectExtensions.RegisterVanillaItemEffect<RecordingEquipEffect>(null!, "RB01", factory);

            Assert.Equal(0, calls);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("provider", diagnostic);
            Assert.Contains("itemId='RB01'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingEquipEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='OnEquip'", diagnostic);
            Assert.Contains("reason=", diagnostic);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("\t\r\n")]
        public void AMissingOrWhitespaceOwnerIdIsRejectedFailSoftBeforeTheFactory(string? owner)
        {
            int calls = 0;
            Func<RecordingEquipEffect> factory = () =>
            {
                calls++;
                return new RecordingEquipEffect();
            };

            Provider(owner!).Register("RB01", factory);

            Assert.Equal(0, calls);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner", diagnostic);
            Assert.Contains("itemId='RB01'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingEquipEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("reason=", diagnostic);
        }

        [Fact]
        public void ANullFactoryIsRejectedFailSoftWithoutMounting()
        {
            Func<RecordingEquipEffect>? factory = null;

            Provider("mod.author").Register("RB01", factory!);

            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("itemId='RB01'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingEquipEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("factory", diagnostic);
            Assert.Empty(_runtime.Hosts);
            Assert.Empty(_runtime.Events);
        }

        [Fact]
        public void AnAbstractEffectBaseIsRejectedBeforeTheFactory()
        {
            AssertDeclaredShapeRejected<ModItemEffect>("abstract");
            AssertDeclaredShapeRejected<ModItemEffectOnEquip>("abstract");
        }

        [Fact]
        public void NonClassAndUnrelatedDeclaredTypesAreRejectedBeforeTheFactory()
        {
            AssertDeclaredShapeRejected<int>("class");
            AssertDeclaredShapeRejected<IDisposable>("class");
            AssertDeclaredShapeRejected<object>("does not derive");
            AssertDeclaredShapeRejected<string>("does not derive");
        }

        [Fact]
        public void OpenGenericDeclaredTypeIsRejectedByTheShapeGuardWhileAClosedConstructedTypeIsAccepted()
        {
            Assert.False(
                VanillaItemEffectRegistry.TryValidateDeclaredShape(typeof(GenericEquipEffect<>), out string reason));
            Assert.Contains("open generic", reason);

            var author = new GenericEquipEffect<int>();
            int calls = 0;
            Provider("mod.author").Register<GenericEquipEffect<int>>(
                "RE01",
                () =>
                {
                    calls++;
                    return author;
                });
            _runtime.InstallItem("RE01", VanillaItemFamily.Relic);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(1, calls);
            Assert.Empty(_diagnostics);
            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Same(author, host.Effect);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
        }

        [Fact]
        public void OnAbilityAndOnPrayerUseAreRecognizedButNotEnabledAndNeverCallTheFactory()
        {
            AssertUnsupportedTrigger<OtherAbilityEffect>("OnAbility");
            AssertUnsupportedTrigger<OtherPrayerEffect>("OnPrayerUse");
        }

        private void AssertDeclaredShapeRejected<TEffect>(string expectedReasonFragment)
        {
            int calls = 0;
            Func<TEffect> factory = () =>
            {
                calls++;
                return default!;
            };

            Provider("mod.author").Register("RB01", factory);

            Assert.Equal(0, calls);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("itemId='RB01'", diagnostic);
            Assert.Contains("declaredType='" + typeof(TEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains(expectedReasonFragment, diagnostic);
            Assert.Empty(_runtime.Hosts);
            Assert.Empty(_runtime.Events);
            _diagnostics.Clear();
        }

        private void AssertUnsupportedTrigger<TEffect>(string triggerName)
            where TEffect : ModItemEffect, new()
        {
            int calls = 0;
            Provider("mod.author").Register<TEffect>(
                "RB01",
                () =>
                {
                    calls++;
                    return new TEffect();
                });

            Assert.Equal(0, calls);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("itemId='RB01'", diagnostic);
            Assert.Contains("declaredType='" + typeof(TEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='" + triggerName + "'", diagnostic);
            Assert.Contains("not enabled; enabled triggers are OnEquip and OnAcquire", diagnostic);
            Assert.Empty(_runtime.Hosts);
            Assert.Empty(_runtime.Events);
            _diagnostics.Clear();
        }

        [Fact]
        public void FactoryMayReturnADerivedRuntimeSubtypeAssignableToTheDeclaredEffect()
        {
            var author = new DerivedRecordingEquipEffect();
            int calls = 0;
            Provider("mod.author").Register<RecordingEquipEffect>(
                "RB01",
                () =>
                {
                    calls++;
                    return author;
                });
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Same(author, host.Effect);
            Assert.Equal(typeof(DerivedRecordingEquipEffect), host.Effect.GetType());
            Assert.Equal(1, calls);
            Assert.Empty(_diagnostics);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
        }

        [Fact]
        public void DuplicateOwnerItemAndDeclaredTypeIsRejectedBeforeTheSecondFactory()
        {
            int calls = 0;
            var first = new RecordingEquipEffect();
            Func<RecordingEquipEffect> factory = () =>
            {
                calls++;
                return first;
            };
            TestOwner provider = Provider("mod.author");

            provider.Register("RB01", factory);
            provider.Register("RB01", factory);

            Assert.Equal(1, calls);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("itemId='RB01'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingEquipEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='OnEquip'", diagnostic);
            Assert.Contains("duplicate", diagnostic);
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            Assert.Single(_runtime.Hosts);
            Assert.Equal(1, calls);
        }

        [Fact]
        public void DuplicateIdentityIncludesAssemblyIdentityEvenWhenTheTypeFullNameMatches()
        {
            Type firstAssemblyType = EmitDerivedEquip("VanillaEffectFixtureOne");
            Type secondAssemblyType = EmitDerivedEquip("VanillaEffectFixtureTwo");
            Assert.Equal(firstAssemblyType.FullName, secondAssemblyType.FullName);
            Assert.NotEqual(firstAssemblyType.Assembly, secondAssemblyType.Assembly);
            TestOwner provider = Provider("mod.author");

            RegisterRuntimeType(provider, firstAssemblyType, "RB01");
            RegisterRuntimeType(provider, secondAssemblyType, "RB01");

            Assert.Empty(_diagnostics);
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            Assert.Equal(2, _runtime.Hosts.Count);
            Assert.Equal(firstAssemblyType, _runtime.Hosts[0].Effect.GetType());
            Assert.Equal(secondAssemblyType, _runtime.Hosts[1].Effect.GetType());
            Assert.Equal(new[] { "Initialize" }, ((RecordingEquipEffect)_runtime.Hosts[0].Effect).Lifecycle);
            Assert.Equal(new[] { "Initialize" }, ((RecordingEquipEffect)_runtime.Hosts[1].Effect).Lifecycle);

            RegisterRuntimeType(provider, firstAssemblyType, "RB01");

            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("duplicate", diagnostic);
            Assert.Contains(firstAssemblyType.AssemblyQualifiedName!, diagnostic);
            Assert.Equal(2, _runtime.Hosts.Count);
        }

        [Fact]
        public void DifferentDeclaredTypesOwnersAndItemsAreAdditiveWithOneSeparateHostPerRegistration()
        {
            var a = new RecordingEquipEffect();
            var b = new SecondRecordingEquipEffect();
            var c = new RecordingEquipEffect();
            var d = new RecordingEquipEffect();
            int callsA = 0, callsB = 0, callsC = 0, callsD = 0;
            TestOwner firstOwner = Provider("mod.first");
            TestOwner secondOwner = Provider("mod.second");
            firstOwner.Register<RecordingEquipEffect>("RB01", () => { callsA++; return a; });
            firstOwner.Register<SecondRecordingEquipEffect>("RB01", () => { callsB++; return b; });
            firstOwner.Register<RecordingEquipEffect>("PR01", () => { callsC++; return c; });
            secondOwner.Register<RecordingEquipEffect>("RB01", () => { callsD++; return d; });
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);

            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Empty(_diagnostics);
            Assert.Equal(4, _runtime.Hosts.Count);
            Assert.Equal(new[] { 1, 1, 1, 1 }, new[] { callsA, callsB, callsC, callsD });
            var hosts = new HashSet<FakeVanillaItemEffectHost>();
            foreach (FakeVanillaItemEffectHost registeredHost in _runtime.Hosts)
            {
                Assert.True(hosts.Add(registeredHost));
                Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(registeredHost));
                Assert.Equal(new[] { "Initialize" }, ((RecordingEquipEffect)registeredHost.Effect).Lifecycle);
            }

            FakeVanillaItemEffectHost hostA = Assert.Single(_runtime.Hosts, host => ReferenceEquals(host.Effect, a));
            FakeVanillaItemEffectHost hostB = Assert.Single(_runtime.Hosts, host => ReferenceEquals(host.Effect, b));
            FakeVanillaItemEffectHost hostC = Assert.Single(_runtime.Hosts, host => ReferenceEquals(host.Effect, c));
            FakeVanillaItemEffectHost hostD = Assert.Single(_runtime.Hosts, host => ReferenceEquals(host.Effect, d));
            Assert.Equal(VanillaItemFamily.RosaryBead, hostA.Target.Family);
            Assert.Equal(VanillaItemFamily.RosaryBead, hostB.Target.Family);
            Assert.Equal(VanillaItemFamily.Prayer, hostC.Target.Family);
            Assert.Equal(VanillaItemFamily.RosaryBead, hostD.Target.Family);
            Assert.Equal("mod.first", hostA.Registration.Owner);
            Assert.Equal("mod.first", hostB.Registration.Owner);
            Assert.Equal("mod.first", hostC.Registration.Owner);
            Assert.Equal("mod.second", hostD.Registration.Owner);

            hostB.EquipByItemsHost();
            hostA.UpdateByItemsHost();
            Assert.Equal(new[] { "Initialize" }, a.Lifecycle);
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, b.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, c.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, d.Lifecycle);

            hostA.EquipByItemsHost();
            hostA.UpdateByItemsHost();
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Update" }, a.Lifecycle);
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, b.Lifecycle);

            hostC.EquipByItemsHost();
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, c.Lifecycle);
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Update" }, a.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, d.Lifecycle);
        }

        [Fact]
        public void AThrowingFactoryIsContainedDiscardedAndDoesNotReserveTheRegistrationKey()
        {
            int calls = 0;
            Func<RecordingEquipEffect> throwing = () =>
            {
                calls++;
                throw new InvalidOperationException("author factory boom");
            };
            TestOwner provider = Provider("mod.author");

            provider.Register("RB01", throwing);

            Assert.Equal(1, calls);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("itemId='RB01'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingEquipEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='OnEquip'", diagnostic);
            Assert.Contains("InvalidOperationException", diagnostic);
            Assert.Contains("author factory boom", diagnostic);
            Assert.Empty(_runtime.Hosts);
            Assert.Empty(_runtime.Events);

            var accepted = new RecordingEquipEffect();
            Func<RecordingEquipEffect> valid = () =>
            {
                calls++;
                return accepted;
            };
            provider.Register("RB01", valid);
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(2, calls);
            Assert.Single(_diagnostics);
            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Same(accepted, host.Effect);
            Assert.Equal(new[] { "Initialize" }, accepted.Lifecycle);
        }

        [Fact]
        public void ANullFactoryResultIsDiscardedAndDoesNotReserveTheRegistrationKey()
        {
            int calls = 0;
            RecordingEquipEffect? result = null;
            Func<RecordingEquipEffect> nullFactory = () =>
            {
                calls++;
                return result!;
            };
            TestOwner provider = Provider("mod.author");

            provider.Register("RB01", nullFactory);

            Assert.Equal(1, calls);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("itemId='RB01'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingEquipEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='OnEquip'", diagnostic);
            Assert.Contains("null", diagnostic);
            Assert.Empty(_runtime.Hosts);

            var accepted = new RecordingEquipEffect();
            result = accepted;
            provider.Register("RB01", nullFactory);
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(2, calls);
            Assert.Single(_diagnostics);
            Assert.Same(accepted, Assert.Single(_runtime.Hosts).Effect);
        }

        [Fact]
        public void RegistrationIsStartupOnlyAndLateCallsAreRejectedWithoutCallingTheFactory()
        {
            int calls = 0;
            TestOwner provider = Provider("mod.author");
            provider.Register<RecordingEquipEffect>(
                "RB01",
                () => { calls++; return new RecordingEquipEffect(); });
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();

            provider.Register<SecondRecordingEquipEffect>(
                "PR01",
                () => { calls++; return new SecondRecordingEquipEffect(); });
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            provider.Register<GenericEquipEffect<int>>(
                "RE01",
                () => { calls++; return new GenericEquipEffect<int>(); });

            Assert.Equal(1, calls);
            Assert.Equal(2, _diagnostics.Count);
            foreach (string diagnostic in _diagnostics)
            {
                Assert.Contains("owner='mod.author'", diagnostic);
                Assert.Contains("closed", diagnostic);
            }

            Assert.Contains("itemId='PR01'", _diagnostics[0]);
            Assert.Contains("declaredType='" + typeof(SecondRecordingEquipEffect).AssemblyQualifiedName + "'", _diagnostics[0]);
            Assert.Contains("trigger='OnEquip'", _diagnostics[0]);
            Assert.Contains("itemId='RE01'", _diagnostics[1]);
            Assert.Contains("declaredType='" + typeof(GenericEquipEffect<int>).AssemblyQualifiedName + "'", _diagnostics[1]);
            Assert.Contains("trigger='OnEquip'", _diagnostics[1]);
            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Equal("RB01", host.Target.Id);
        }

        [Fact]
        public void UnavailableRuntimeRejectsValidRegistrationWithoutCallingTheFactory()
        {
            InstallUnavailable("Simulated Items unavailable for this profile.");
            int calls = 0;
            Func<RecordingEquipEffect> factory = () =>
            {
                calls++;
                return new RecordingEquipEffect();
            };

            Provider("mod.author").Register("RB01", factory);

            Assert.Equal(0, calls);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("itemId='RB01'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingEquipEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("Simulated Items unavailable", diagnostic);
            Assert.Empty(_runtime.Hosts);
            Assert.Empty(_runtime.Events);
        }

        [Fact]
        public void MissingLiveItemKeepsTheFirstInstanceRetainedUntilTheFirstSuccessfulMount()
        {
            var first = new RecordingEquipEffect();
            int calls = 0;
            TestOwner provider = Provider("mod.author");
            provider.Register<RecordingEquipEffect>(
                "RB99",
                () =>
                {
                    calls++;
                    return first;
                });
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(1, calls);
            Assert.Empty(_runtime.Hosts);
            Assert.Empty(first.Lifecycle);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("itemId='RB99'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingEquipEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='OnEquip'", diagnostic);
            Assert.Contains("No live item RB99", diagnostic);

            _runtime.InstallItem("RB99", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(1, calls);
            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Same(first, host.Effect);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            Assert.Single(_diagnostics);
        }

        [Fact]
        public void ResolutionExceptionIsContainedAndLeavesTheRetainedInstanceUninitializedForANewPass()
        {
            var first = new RecordingEquipEffect();
            int calls = 0;
            Provider("mod.author").Register<RecordingEquipEffect>(
                "PR99",
                () =>
                {
                    calls++;
                    return first;
                });
            _runtime.FailResolutionFor("PR99");
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(1, calls);
            Assert.Empty(_runtime.Hosts);
            Assert.Empty(first.Lifecycle);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("InvalidOperationException", diagnostic);
            Assert.Contains("Simulated inventory lookup failure", diagnostic);
            Assert.Contains("trigger='OnEquip'", diagnostic);

            _runtime.StopFailingResolutionFor("PR99");
            _runtime.InstallItem("PR99", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(1, calls);
            Assert.Same(first, Assert.Single(_runtime.Hosts).Effect);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
        }

        [Fact]
        public void FailedMountConsumesTheFirstInstanceAndDoesNotRetryTheSameTargetOnALaterPass()
        {
            var first = new RecordingEquipEffect();
            var second = new RecordingEquipEffect();
            var created = new List<RecordingEquipEffect> { first, second };
            int calls = 0;
            Provider("mod.author").Register<RecordingEquipEffect>(
                "HE01",
                () => created[calls++]);
            _runtime.InstallItem("HE01", VanillaItemFamily.SwordHeart);
            _runtime.MountDiagnostic = "Simulated Items refused SetEffect.";
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(1, calls);
            Assert.Empty(_runtime.Hosts);
            Assert.Empty(first.Lifecycle);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("itemId='HE01'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingEquipEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='OnEquip'", diagnostic);
            Assert.Contains("Simulated Items refused SetEffect", diagnostic);

            _runtime.MountDiagnostic = null;
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(1, calls);
            Assert.Empty(_runtime.Hosts);
            Assert.Empty(first.Lifecycle);
            Assert.Single(_diagnostics);

            _runtime.InstallItem("HE01", VanillaItemFamily.SwordHeart);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(2, calls);
            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Same(second, host.Effect);
            Assert.Empty(first.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, second.Lifecycle);
            Assert.Single(_diagnostics);
        }

        [Fact]
        public void MountExceptionIsContainedAndANewInventoryTargetCanUseAFreshInstance()
        {
            var first = new RecordingEquipEffect();
            var second = new RecordingEquipEffect();
            int calls = 0;
            Provider("mod.author").Register<RecordingEquipEffect>(
                "RE01",
                () => ++calls == 1 ? first : second);
            _runtime.InstallItem("RE01", VanillaItemFamily.Relic);
            _runtime.MountThrows = true;
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Empty(_runtime.Hosts);
            Assert.Empty(first.Lifecycle);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("InvalidOperationException", diagnostic);
            Assert.Contains("Simulated Items AddComponent/SetEffect exception", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingEquipEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='OnEquip'", diagnostic);

            _runtime.MountThrows = false;
            _runtime.InstallItem("RE01", VanillaItemFamily.Relic);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(2, calls);
            Assert.Same(second, Assert.Single(_runtime.Hosts).Effect);
            Assert.Empty(first.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, second.Lifecycle);
        }

        [Fact]
        public void InitializeExceptionFromTheItemsHandoffIsContainedConsumesTheInstanceAndAllowsANewTarget()
        {
            var first = new RecordingEquipEffect { ThrowOnInitialize = true };
            var second = new RecordingEquipEffect();
            int calls = 0;
            Provider("mod.author").Register<RecordingEquipEffect>(
                "RB01",
                () => ++calls == 1 ? first : second);
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost failed = Assert.Single(_runtime.Hosts);
            Assert.Same(first, failed.Effect);
            Assert.True(failed.Initialized);
            Assert.False(failed.Destroyed);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsPendingDestruction(failed));
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("itemId='RB01'", diagnostic);
            Assert.Contains("trigger='OnEquip'", diagnostic);
            Assert.Contains("InvalidOperationException", diagnostic);
            Assert.Contains("Simulated author Initialize exception", diagnostic);

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(2, calls);
            Assert.Equal(2, _runtime.Hosts.Count);
            Assert.Same(failed, _runtime.Hosts[0]);
            Assert.Same(second, _runtime.Hosts[1].Effect);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, second.Lifecycle);
            Assert.Single(_diagnostics);
        }

        [Fact]
        public void FailedTrackedPendingSiblingDoesNotBlockAnAdditiveRegistrationOnTheSameTarget()
        {
            var failing = new RecordingEquipEffect { ThrowOnInitialize = true };
            var healthy = new SecondRecordingEquipEffect();
            int failingCalls = 0;
            int healthyCalls = 0;
            TestOwner provider = Provider("mod.author");
            provider.Register<RecordingEquipEffect>("RB01", () =>
            {
                failingCalls++;
                return failing;
            });
            provider.Register<SecondRecordingEquipEffect>("RB01", () =>
            {
                healthyCalls++;
                return healthy;
            });
            FakeVanillaItem target = _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);

            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(1, failingCalls);
            Assert.Equal(1, healthyCalls);
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost failed = _runtime.Hosts[0];
            FakeVanillaItemEffectHost additive = _runtime.Hosts[1];
            Assert.NotSame(failed, additive);
            Assert.Same(target, failed.Target);
            Assert.Same(target, additive.Target);
            Assert.Same(failing, failed.Effect);
            Assert.Same(healthy, additive.Effect);
            Assert.True(failed.Initialized);
            Assert.False(failed.Destroyed);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsPendingDestruction(failed));
            Assert.Equal(new[] { "Initialize" }, failing.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, healthy.Lifecycle);
            Assert.True(additive.Initialized);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(additive));
            Assert.False(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsPendingDestruction(additive));

            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("itemId='RB01'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingEquipEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='OnEquip'", diagnostic);
            Assert.Contains("InvalidOperationException", diagnostic);
            Assert.Contains("Simulated author Initialize exception", diagnostic);
            Assert.Contains("host was retired", diagnostic);

            additive.EquipByItemsHost();
            additive.UpdateByItemsHost();
            additive.UnequipByItemsHost();
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Update", "RemoveEffect" }, healthy.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, failing.Lifecycle);
        }

        [Fact]
        public void LaterFactoryReturningTheAlreadyDeliveredFirstInstanceIsRejectedFailSoft()
        {
            var first = new RecordingEquipEffect();
            var fresh = new RecordingEquipEffect();
            int calls = 0;
            Provider("mod.author").Register<RecordingEquipEffect>("RB01", () =>
            {
                calls++;
                if (calls == 1)
                {
                    return first;
                }

                if (calls == 2)
                {
                    return first;
                }

                return fresh;
            });
            FakeVanillaItem originalTarget = _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            FakeVanillaItemEffectHost original = Assert.Single(_runtime.Hosts);
            Assert.Same(originalTarget, original.Target);
            Assert.Same(first, original.Effect);
            original.EquipByItemsHost();
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, first.Lifecycle);

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(2, calls);
            Assert.Same(original, Assert.Single(_runtime.Hosts));
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, first.Lifecycle);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("itemId='RB01'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingEquipEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='OnEquip'", diagnostic);
            Assert.Contains("already delivered", diagnostic);
            Assert.Contains("fresh instance", diagnostic);
            Assert.Contains("never reused", diagnostic);

            FakeVanillaItem recoveredTarget = _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(3, calls);
            Assert.Equal(2, _runtime.Hosts.Count);
            Assert.Same(original, _runtime.Hosts[0]);
            Assert.Same(fresh, _runtime.Hosts[1].Effect);
            Assert.Same(recoveredTarget, _runtime.Hosts[1].Target);
            Assert.Equal(new[] { "Initialize", "ApplyEffect" }, first.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, fresh.Lifecycle);
            Assert.Single(_diagnostics);
        }

        [Fact]
        public void LaterFactoryCannotReuseTheFirstOrAnyOtherEarlierDeliveredAndDisposedInstance()
        {
            var first = new RecordingEquipEffect();
            var second = new RecordingEquipEffect();
            var third = new RecordingEquipEffect();
            int calls = 0;
            Provider("mod.author").Register<RecordingEquipEffect>("RB01", () =>
            {
                calls++;
                if (calls == 1 || calls == 3)
                {
                    return first;
                }

                if (calls == 2 || calls == 4)
                {
                    return second;
                }

                return third;
            });
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            FakeVanillaItemEffectHost firstHost = Assert.Single(_runtime.Hosts);
            Assert.Same(first, firstHost.Effect);

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            Assert.Equal(2, calls);
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost secondHost = _runtime.Hosts[1];
            Assert.Same(second, secondHost.Effect);
            firstHost.DestroyByUnity();
            secondHost.DestroyByUnity();
            Assert.Equal(new[] { "Initialize", "Dispose" }, first.Lifecycle);
            Assert.Equal(new[] { "Initialize", "Dispose" }, second.Lifecycle);

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            Assert.Equal(3, calls);
            Assert.Equal(2, _runtime.Hosts.Count);
            Assert.Equal(new[] { "Initialize", "Dispose" }, first.Lifecycle);
            string firstReuseDiagnostic = Assert.Single(_diagnostics);
            Assert.Contains("already delivered", firstReuseDiagnostic);

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            Assert.Equal(4, calls);
            Assert.Equal(2, _runtime.Hosts.Count);
            Assert.Equal(new[] { "Initialize", "Dispose" }, second.Lifecycle);
            Assert.Equal(2, _diagnostics.Count);

            FakeVanillaItem freshTarget = _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(5, calls);
            Assert.Equal(3, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost freshHost = _runtime.Hosts[2];
            Assert.Same(third, freshHost.Effect);
            Assert.Same(freshTarget, freshHost.Target);
            Assert.True(freshHost.Initialized);
            Assert.Equal(new[] { "Initialize" }, third.Lifecycle);
            Assert.Equal(new[] { "Initialize", "Dispose" }, first.Lifecycle);
            Assert.Equal(new[] { "Initialize", "Dispose" }, second.Lifecycle);
            Assert.Equal(2, _diagnostics.Count);
            foreach (string diagnostic in _diagnostics)
            {
                Assert.Contains("owner='mod.author'", diagnostic);
                Assert.Contains("itemId='RB01'", diagnostic);
                Assert.Contains("declaredType='" + typeof(RecordingEquipEffect).AssemblyQualifiedName + "'", diagnostic);
                Assert.Contains("trigger='OnEquip'", diagnostic);
                Assert.Contains("already delivered", diagnostic);
                Assert.Contains("fresh instance", diagnostic);
                Assert.Contains("disposed instances are never reused", diagnostic);
            }
        }

        [Fact]
        public void ExistingUntrackedItemsHostStillBlocksThatMountAndIsNeverAdopted()
        {
            var author = new RecordingEquipEffect();
            int calls = 0;
            Provider("mod.author").Register<RecordingEquipEffect>("RB01", () =>
            {
                calls++;
                return author;
            });
            FakeVanillaItem target = _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            FakeVanillaItemEffectHost existing = _runtime.InstallUntrackedExistingItemsHost(target);

            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(1, calls);
            Assert.Same(existing, Assert.Single(_runtime.Hosts));
            Assert.False(existing.Initialized);
            Assert.False(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(existing));
            Assert.Empty(author.Lifecycle);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("itemId='RB01'", diagnostic);
            Assert.Contains("trigger='OnEquip'", diagnostic);
            Assert.Contains("untracked existing Items host", diagnostic);
        }

        [Fact]
        public void RegistrationOnANonMainThreadIsRejectedBeforeTheFactoryAndIsNotQueued()
        {
            int calls = 0;
            Exception? workerFailure = null;
            var worker = new Thread(() =>
            {
                try
                {
                    Provider("mod.author").Register<RecordingEquipEffect>("RB01", () =>
                    {
                        Interlocked.Increment(ref calls);
                        return new RecordingEquipEffect();
                    });
                }
                catch (Exception ex)
                {
                    workerFailure = ex;
                }
            });
            worker.IsBackground = true;
            worker.Start();
            Assert.True(worker.Join(TimeSpan.FromSeconds(10)), "The non-main registration worker did not finish.");

            Assert.Null(workerFailure);
            Assert.Equal(0, calls);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("itemId='RB01'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingEquipEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='OnEquip'", diagnostic);
            Assert.Contains("captured Unity main thread", diagnostic);

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            Assert.Equal(0, calls);
            Assert.Empty(_runtime.Hosts);
            Assert.Equal(new[] { "live-created:RB01" }, _runtime.Events);
            Assert.Single(_diagnostics);
        }

        [Fact]
        public void ClosingTheRegistrationWindowInsideTheFactoryDiscardsThatAttemptWithoutQueueingIt()
        {
            var discarded = new RecordingEquipEffect();
            int calls = 0;
            Provider("mod.author").Register<RecordingEquipEffect>("RB01", () =>
            {
                calls++;
                // Controlled race: the first creation pass begins while registration is inside
                // the author factory, before the registry's final commit under its lock.
                VanillaItemEffectRegistry.Current.BeginInventoryCreation();
                return discarded;
            });

            Assert.Equal(1, calls);
            Assert.Empty(discarded.Lifecycle);
            Assert.Empty(_runtime.Hosts);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("itemId='RB01'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingEquipEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='OnEquip'", diagnostic);
            Assert.Contains("registration window closed while the factory was running", diagnostic);
            Assert.Contains("not registered or queued", diagnostic);

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            Assert.Equal(1, calls);
            Assert.Empty(_runtime.Hosts);
            Assert.Empty(discarded.Lifecycle);
            Assert.Equal(new[] { "live-created:RB01" }, _runtime.Events);
            Assert.Single(_diagnostics);
        }

        [Fact]
        public void AFactoryForALaterInventoryInstanceIsAlsoRefusedOffTheCapturedMainThread()
        {
            var first = new RecordingEquipEffect();
            var fresh = new RecordingEquipEffect();
            int calls = 0;
            Provider("mod.author").Register<RecordingEquipEffect>("RB01", () =>
            {
                calls++;
                return calls == 1 ? first : fresh;
            });
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            Assert.Equal(1, calls);
            Assert.Same(first, Assert.Single(_runtime.Hosts).Effect);

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            Exception? workerFailure = null;
            var worker = new Thread(() =>
            {
                try
                {
                    VanillaItemEffectRegistry.Current.EndInventoryCreation();
                }
                catch (Exception ex)
                {
                    workerFailure = ex;
                }
            });
            worker.IsBackground = true;
            worker.Start();
            Assert.True(worker.Join(TimeSpan.FromSeconds(10)), "The non-main mount worker did not finish.");

            Assert.Null(workerFailure);
            Assert.Equal(1, calls);
            Assert.Same(first, Assert.Single(_runtime.Hosts).Effect);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            Assert.Empty(fresh.Lifecycle);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("itemId='RB01'", diagnostic);
            Assert.Contains("trigger='OnEquip'", diagnostic);
            Assert.Contains("not on the captured Unity main thread", diagnostic);

            FakeVanillaItem recoveredTarget = _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            Assert.Equal(2, calls);
            Assert.Equal(2, _runtime.Hosts.Count);
            Assert.Same(fresh, _runtime.Hosts[1].Effect);
            Assert.Same(recoveredTarget, _runtime.Hosts[1].Target);
            Assert.Equal(new[] { "Initialize" }, fresh.Lifecycle);
            Assert.Single(_diagnostics);
        }

        [Fact]
        public void ProductionMainThreadCaptureRecordsTheStartingThread()
        {
            int callingThread = Thread.CurrentThread.ManagedThreadId;

            VanillaItemEffectMainThread.CaptureCurrentThread();

            Assert.Equal(callingThread, VanillaItemEffectMainThread.CurrentThreadId);
            VanillaItemEffectMainThread.CaptureCurrentThread();
            Assert.Equal(callingThread, VanillaItemEffectMainThread.CurrentThreadId);
        }

        [Fact]
        public void LaterFreshFactoryFailuresDiscardOnlyThatMountAndKeepTheAcceptedRegistrationForFutureRebuilds()
        {
            var first = new RecordingEquipEffect();
            var third = new RecordingEquipEffect();
            int calls = 0;
            Provider("mod.author").Register<RecordingEquipEffect>("RB01", () =>
            {
                calls++;
                if (calls == 1)
                {
                    return first;
                }

                if (calls == 2)
                {
                    throw new InvalidOperationException("Simulated later configuration failure.");
                }

                if (calls == 3)
                {
                    return null!;
                }

                return third;
            });

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            Assert.Equal(1, calls);
            FakeVanillaItemEffectHost original = Assert.Single(_runtime.Hosts);
            Assert.Same(first, original.Effect);

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            Assert.Equal(2, calls);
            Assert.Single(_runtime.Hosts);
            Assert.Same(first, original.Effect);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            Assert.Equal(3, calls);
            Assert.Single(_runtime.Hosts);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);

            FakeVanillaItem recoveredTarget = _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            Assert.Equal(4, calls);
            Assert.Equal(2, _runtime.Hosts.Count);
            Assert.Same(third, _runtime.Hosts[1].Effect);
            Assert.Same(recoveredTarget, _runtime.Hosts[1].Target);
            Assert.Equal(new[] { "Initialize" }, third.Lifecycle);
            Assert.Equal(
                new[] { "Initialize", "ApplyEffect", "Update", "RemoveEffect", "Dispose" },
                RunHostLifecycle(third, _runtime.Hosts[1]));
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);

            Assert.Equal(2, _diagnostics.Count);
            Assert.Contains("later configuration failure", _diagnostics[0]);
            Assert.Contains("null", _diagnostics[1]);
            foreach (string diagnostic in _diagnostics)
            {
                Assert.Contains("owner='mod.author'", diagnostic);
                Assert.Contains("itemId='RB01'", diagnostic);
                Assert.Contains("declaredType='" + typeof(RecordingEquipEffect).AssemblyQualifiedName + "'", diagnostic);
                Assert.Contains("trigger='OnEquip'", diagnostic);
            }
        }

        private static string[] RunHostLifecycle(RecordingEquipEffect author, FakeVanillaItemEffectHost host)
        {
            host.EquipByItemsHost();
            host.UpdateByItemsHost();
            host.UnequipByItemsHost();
            host.DestroyByUnity();
            return author.Lifecycle.ToArray();
        }

        [Fact]
        public void FaultyDiagnosticSinkCannotEscapeRegistrationValidationOrMountFailures()
        {
            InstallForTests(_runtime, _ => throw new InvalidOperationException("Simulated diagnostic sink failure."));
            TestOwner provider = Provider("mod.author");
            int calls = 0;
            Func<RecordingEquipEffect> factory = () =>
            {
                calls++;
                return new RecordingEquipEffect();
            };

            provider.Register("not-an-id", factory);
            provider.Register("RB01", factory);
            provider.Register("RB01", factory);
            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            _runtime.MountDiagnostic = "Simulated mount failure with a throwing sink.";
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(1, calls);
            Assert.Empty(_runtime.Hosts);
        }

        [Fact]
        public void DefensiveInstanceGuardRejectsNullForeignAndWrongTriggerObjects()
        {
            Assert.False(VanillaItemEffectRegistry.TryValidateEffectInstance(
                _runtime, typeof(RecordingEquipEffect), null, out string nullReason));
            Assert.Contains("null", nullReason);

            Assert.False(VanillaItemEffectRegistry.TryValidateEffectInstance(
                _runtime, typeof(RecordingEquipEffect), new object(), out string foreignReason));
            Assert.Contains("not assignable", foreignReason);

            Assert.False(VanillaItemEffectRegistry.TryValidateEffectInstance(
                _runtime, typeof(ModItemEffect), new OtherAbilityEffect(), out string triggerReason));
            Assert.Contains("OnAbility", triggerReason);
            Assert.Contains("not enabled; enabled triggers are OnEquip and OnAcquire", triggerReason);

            Assert.True(VanillaItemEffectRegistry.TryValidateEffectInstance(
                _runtime, typeof(RecordingEquipEffect), new DerivedRecordingEquipEffect(), out string acceptedReason),
                acceptedReason);
            Assert.Null(acceptedReason);
        }

        [Fact]
        public void TheBoundProductionAdapterProvidesTheRuntimeBoundaryWithoutInvokingUnityCode()
        {
            var diagnostics = new List<string>();
            var boundary = new ItemExtensionBoundary(diagnostics.Add);

            Assert.IsAssignableFrom<IVanillaItemEffectRuntimeHost>(boundary.Adapter);
            Assert.True(boundary.IsAvailable);
            Assert.Empty(diagnostics);
        }

        private void InstallUnavailable(string reason)
        {
            VanillaItemEffectRegistry.InstallForTests(null, _diagnostics.Add, reason);
        }

        private static void InstallForTests(FakeVanillaItemEffectRuntime? runtime, Action<string> sink)
        {
            VanillaItemEffectRegistry.InstallForTests(runtime, sink, "Simulated unavailable runtime.");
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

        private static Type EmitDerivedEquip(string assemblyName)
        {
            AssemblyBuilder assembly = AppDomain.CurrentDomain.DefineDynamicAssembly(
                new AssemblyName(assemblyName),
                AssemblyBuilderAccess.Run);
            ModuleBuilder module = assembly.DefineDynamicModule(assemblyName + ".Module");
            TypeBuilder builder = module.DefineType(
                "Shared.AssemblyScopedEquipEffect",
                TypeAttributes.Public | TypeAttributes.Class,
                typeof(RecordingEquipEffect));
            builder.DefineDefaultConstructor(MethodAttributes.Public);
            return builder.CreateType()!;
        }

        private static void RegisterRuntimeType(TestOwner provider, Type declaredType, string itemId)
        {
            MethodInfo register = typeof(VanillaItemEffectTests)
                .GetMethod(nameof(RegisterRuntimeTypeCore), BindingFlags.Static | BindingFlags.NonPublic)!
                .MakeGenericMethod(declaredType);
            try
            {
                register.Invoke(null, new object[] { provider, itemId });
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                throw new InvalidOperationException("Registration unexpectedly threw.", ex.InnerException);
            }
        }

        private static void RegisterRuntimeTypeCore<TEffect>(TestOwner provider, string itemId)
            where TEffect : new()
        {
            provider.Register<TEffect>(itemId, () => new TEffect());
        }
    }
}
