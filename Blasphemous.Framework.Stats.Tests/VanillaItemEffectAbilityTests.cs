using Blasphemous.Framework.Stats.ItemExtensions;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using System;
using System.Collections.Generic;
using System.Threading;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Drives the Stats-owned ability registration slice through the plain-data runtime host.
    /// Author getter overrides are real managed code; Items host configuration and trigger
    /// behavior are models, not Unity or game execution. No gameplay result is claimed here.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class VanillaItemEffectAbilityTests : IDisposable
    {
        private readonly FakeVanillaItemEffectRuntime _runtime = new();
        private readonly List<string> _diagnostics = new();

        public VanillaItemEffectAbilityTests()
        {
            VanillaItemEffectRegistry.InstallForTests(_runtime, _diagnostics.Add);
        }

        public void Dispose()
        {
            VanillaItemEffectRegistry.ResetForTests();
        }

        [Theory]
        [InlineData("RB01", "RosaryBead")]
        [InlineData("PR01", "Prayer")]
        [InlineData("HE01", "SwordHeart")]
        [InlineData("RE01", "Relic")]
        public void AbilityEffectRegistersAndMountsOnEveryEquippableFamily(
            string itemId,
            string familyName)
        {
            var family = (VanillaItemFamily)Enum.Parse(typeof(VanillaItemFamily), familyName);
            var author = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = "TestAbility",
                ConfiguredEffectTime = 0f,
            };
            int calls = 0;

            Provider("mod.author").Register<RecordingAbilityEffect>(itemId, () =>
            {
                calls++;
                return author;
            });

            Assert.Empty(_diagnostics);
            Assert.Equal(1, calls);
            Assert.Equal(1, author.AbilityNameReads);
            Assert.Equal(1, author.EffectTimeReads);

            _runtime.InstallItem(itemId, family);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Same(author, host.Effect);
            Assert.True(host.Initialized);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.Equal(1, calls);
            // Items maps the author's current getters while mounting: one more AbilityName
            // read and two more EffectTime reads than Stats' single registration validation.
            Assert.Equal(2, author.AbilityNameReads);
            Assert.Equal(3, author.EffectTimeReads);
            Assert.Empty(_diagnostics);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(host));
            Assert.Equal("OnAbilityCast", host.HostEffectType);
            Assert.Equal("TestAbility", host.MappedAbilityName);
            Assert.Equal(0f, host.MappedEffectTime);
            Assert.False(host.MappedLimitTime);
            Assert.True(host.MappedTriggerOnlyOnce);
            Assert.True(host.MappedUseWhenCastingPrayer);
            Assert.False(host.MappedUsePrayerDurationAddition);

            VanillaItemEffectMetadataBaseline baseline = host.Registration.MetadataBaseline;
            Assert.Equal(VanillaItemEffectTrigger.OnAbility, baseline.Trigger);
            Assert.Equal(
                VanillaItemEffectMetadataValidity.TriggerBase
                    | VanillaItemEffectMetadataValidity.AbilityName
                    | VanillaItemEffectMetadataValidity.EffectTime,
                baseline.ValidityMask);
            Assert.Equal("TestAbility", baseline.AbilityName);
            Assert.Equal(0f, baseline.EffectTime);
        }

        [Fact]
        public void ZeroDurationAbilityFollowsOnAbilityCastBehaviorAndRemovesAtCastEnd()
        {
            var author = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = "FocusedStrike",
                ConfiguredEffectTime = 0f,
            };
            int calls = 0;
            Provider("mod.author").Register<RecordingAbilityEffect>("PR01", () =>
            {
                calls++;
                return author;
            });

            Assert.Empty(_diagnostics);
            Assert.Equal(1, calls);
            Assert.Equal(1, author.AbilityNameReads);
            Assert.Equal(1, author.EffectTimeReads);

            FakeAbility ability = _runtime.InstallAbility("FocusedStrike");
            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Same(author, host.Effect);
            Assert.Equal("OnAbilityCast", host.HostEffectType);
            Assert.Equal("FocusedStrike", host.MappedAbilityName);
            Assert.Equal(0f, host.MappedEffectTime);
            Assert.False(host.MappedLimitTime);
            Assert.True(host.MappedTriggerOnlyOnce);
            Assert.True(host.MappedUseWhenCastingPrayer);
            Assert.False(host.MappedUsePrayerDurationAddition);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.Equal(1, calls);
            Assert.Equal(2, author.AbilityNameReads);
            Assert.Equal(3, author.EffectTimeReads);

            host.EquipByItemsHost();
            Assert.True(host.Applied);
            Assert.Same(ability, host.ResolvedAbility);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);

            host.UpdateByItemsHost(0.25f);
            Assert.Equal(new[] { "Initialize", "Update" }, author.Lifecycle);
            Assert.Equal(0f, host.RemainingEffectTime);
            Assert.False(host.AbilityBeingCasted);
            Assert.False(host.AbilityWasCasted);

            ability.IsUsingAbility = true;
            host.UpdateByItemsHost(0.25f);
            Assert.Equal(new[] { "Initialize", "Update", "ApplyEffect", "Update" }, author.Lifecycle);
            Assert.True(host.AbilityBeingCasted);
            Assert.True(host.AbilityWasCasted);
            Assert.Equal(0f, host.RemainingEffectTime);

            host.UpdateByItemsHost(0.25f);
            Assert.Equal(
                new[] { "Initialize", "Update", "ApplyEffect", "Update", "Update" },
                author.Lifecycle);
            Assert.True(host.Applied);

            ability.IsUsingAbility = false;
            host.UpdateByItemsHost(0.25f);
            Assert.Equal(
                new[] { "Initialize", "Update", "ApplyEffect", "Update", "Update", "RemoveEffect", "Update" },
                author.Lifecycle);
            Assert.True(host.Applied);
            Assert.False(host.AbilityBeingCasted);
            Assert.True(host.AbilityWasCasted);
            Assert.Equal(0f, host.RemainingEffectTime);

            host.UpdateByItemsHost(0.25f);
            Assert.Equal(
                new[] { "Initialize", "Update", "ApplyEffect", "Update", "Update", "RemoveEffect", "Update", "Update" },
                author.Lifecycle);

            ability.IsUsingAbility = true;
            host.UpdateByItemsHost(0.25f);
            Assert.Equal(
                new[] { "Initialize", "Update", "ApplyEffect", "Update", "Update", "RemoveEffect", "Update", "Update", "ApplyEffect", "Update" },
                author.Lifecycle);
            Assert.True(host.Applied);
            Assert.True(host.AbilityBeingCasted);

            ability.IsUsingAbility = false;
            host.UpdateByItemsHost(0.25f);
            Assert.Equal(
                new[] { "Initialize", "Update", "ApplyEffect", "Update", "Update", "RemoveEffect", "Update", "Update", "ApplyEffect", "Update", "RemoveEffect", "Update" },
                author.Lifecycle);

            host.UnequipByItemsHost();
            Assert.False(host.Applied);
            Assert.False(host.AbilityBeingCasted);
            Assert.False(host.AbilityWasCasted);
            Assert.Equal(0f, host.RemainingEffectTime);
            Assert.Equal(
                new[] { "Initialize", "Update", "ApplyEffect", "Update", "Update", "RemoveEffect", "Update", "Update", "ApplyEffect", "Update", "RemoveEffect", "Update", "RemoveEffect" },
                author.Lifecycle);

            host.DestroyByUnity();
            Assert.True(host.Destroyed);
            Assert.Equal(
                new[] { "Initialize", "Update", "ApplyEffect", "Update", "Update", "RemoveEffect", "Update", "Update", "ApplyEffect", "Update", "RemoveEffect", "Update", "RemoveEffect", "Dispose" },
                author.Lifecycle);
            Assert.Equal(1, calls);
            Assert.Equal(2, author.AbilityNameReads);
            Assert.Equal(3, author.EffectTimeReads);
            Assert.Empty(_diagnostics);
        }

        [Fact]
        public void PositiveEffectTimeArmsTheItemsTimerAndRearmsOnAnotherCast()
        {
            const float Duration = 2.0f;
            var author = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = "FocusedStrike",
                ConfiguredEffectTime = Duration,
            };
            int calls = 0;
            Provider("mod.author").Register<RecordingAbilityEffect>("PR01", () =>
            {
                calls++;
                return author;
            });

            Assert.Empty(_diagnostics);
            Assert.Equal(1, calls);
            Assert.Equal(1, author.AbilityNameReads);
            Assert.Equal(1, author.EffectTimeReads);

            FakeAbility ability = _runtime.InstallAbility("FocusedStrike");
            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Same(author, host.Effect);
            Assert.Equal("OnAbilityCast", host.HostEffectType);
            Assert.Equal("FocusedStrike", host.MappedAbilityName);
            Assert.Equal(Duration, host.MappedEffectTime);
            Assert.True(host.MappedLimitTime);
            Assert.True(host.MappedTriggerOnlyOnce);
            Assert.True(host.MappedUseWhenCastingPrayer);
            Assert.False(host.MappedUsePrayerDurationAddition);
            Assert.Equal(0f, host.RemainingEffectTime);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);

            host.EquipByItemsHost();
            Assert.True(host.Applied);
            Assert.Same(ability, host.ResolvedAbility);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.Equal(0f, host.RemainingEffectTime);

            ability.IsUsingAbility = true;
            host.UpdateByItemsHost(0.5f);
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Update" }, author.Lifecycle);
            Assert.Equal(1.5f, host.RemainingEffectTime);
            Assert.True(host.Applied);

            host.UpdateByItemsHost(0.75f);
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Update", "Update" }, author.Lifecycle);
            Assert.Equal(0.75f, host.RemainingEffectTime);
            Assert.True(host.Applied);
            Assert.True(host.AbilityBeingCasted);

            ability.IsUsingAbility = false;
            host.UpdateByItemsHost(0.25f);
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Update", "Update", "Update" }, author.Lifecycle);
            Assert.Equal(0.5f, host.RemainingEffectTime);
            Assert.True(host.Applied);
            Assert.False(host.AbilityBeingCasted);
            Assert.True(host.AbilityWasCasted);

            host.UpdateByItemsHost(0.25f);
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Update", "Update", "Update", "Update" }, author.Lifecycle);
            Assert.Equal(0.25f, host.RemainingEffectTime);
            Assert.True(host.Applied);

            host.UpdateByItemsHost(0.25f);
            Assert.Equal(
                new[] { "Initialize", "ApplyEffect", "Update", "Update", "Update", "Update", "Update", "RemoveEffect" },
                author.Lifecycle);
            Assert.Equal(0f, host.RemainingEffectTime);
            Assert.True(host.Applied);
            Assert.False(host.AbilityBeingCasted);
            Assert.True(host.AbilityWasCasted);

            host.UpdateByItemsHost(0.25f);
            Assert.Equal(
                new[] { "Initialize", "ApplyEffect", "Update", "Update", "Update", "Update", "Update", "RemoveEffect", "Update" },
                author.Lifecycle);
            Assert.Equal(0f, host.RemainingEffectTime);
            Assert.True(host.Applied);

            ability.IsUsingAbility = true;
            host.UpdateByItemsHost(0.5f);
            Assert.Equal(
                new[] { "Initialize", "ApplyEffect", "Update", "Update", "Update", "Update", "Update", "RemoveEffect", "Update", "ApplyEffect", "Update" },
                author.Lifecycle);
            Assert.Equal(1.5f, host.RemainingEffectTime);
            Assert.True(host.AbilityBeingCasted);
            Assert.True(host.Applied);

            Assert.Equal(1, calls);
            Assert.Equal(2, author.AbilityNameReads);
            Assert.Equal(3, author.EffectTimeReads);
            Assert.Empty(_diagnostics);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData(" \t\r\n")]
        [InlineData("\u00A0")]
        [InlineData("\u2003\u2003")]
        public void NullEmptyOrWhitespaceAbilityNamesAreRejectedFailSoft(string? authoredName)
        {
            var author = new RecordingAbilityEffect { ConfiguredAbilityName = authoredName };
            int calls = 0;

            Provider("mod.author").Register<RecordingAbilityEffect>("RB01", () =>
            {
                calls++;
                return author;
            });

            Assert.Equal(1, calls);
            Assert.Equal(1, author.AbilityNameReads);
            Assert.Equal(1, author.EffectTimeReads);
            Assert.Empty(author.Lifecycle);
            string diagnostic = Assert.Single(_diagnostics);
            AssertAbilityDiagnostic(
                diagnostic,
                "mod.author",
                "RB01",
                authoredName == null
                    ? "AbilityName metadata was null"
                    : "AbilityName metadata was empty or whitespace");

            _runtime.InstallItem("RB01", VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(1, calls);
            Assert.Equal(1, author.AbilityNameReads);
            Assert.Equal(1, author.EffectTimeReads);
            Assert.Empty(author.Lifecycle);
            Assert.Empty(_runtime.Hosts);
            Assert.Single(_diagnostics);
        }

        [Theory]
        [InlineData(-1f, "negative")]
        [InlineData(-0.001f, "negative")]
        [InlineData(float.MinValue, "negative")]
        [InlineData(float.NaN, "NaN")]
        [InlineData(float.PositiveInfinity, "PositiveInfinity")]
        [InlineData(float.NegativeInfinity, "NegativeInfinity")]
        public void NegativeNonFiniteAndInfiniteAbilityDurationsAreRejectedFailSoft(
            float authoredTime,
            string reasonKind)
        {
            var author = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = "FocusedStrike",
                ConfiguredEffectTime = authoredTime,
            };
            int calls = 0;

            Provider("mod.author").Register<RecordingAbilityEffect>("PR01", () =>
            {
                calls++;
                return author;
            });

            Assert.Equal(1, calls);
            Assert.Equal(1, author.AbilityNameReads);
            Assert.Equal(1, author.EffectTimeReads);
            Assert.Empty(author.Lifecycle);
            string diagnostic = Assert.Single(_diagnostics);
            AssertAbilityDiagnostic(
                diagnostic,
                "mod.author",
                "PR01",
                "EffectTime metadata was " + reasonKind);

            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(1, calls);
            Assert.Equal(1, author.AbilityNameReads);
            Assert.Equal(1, author.EffectTimeReads);
            Assert.Empty(author.Lifecycle);
            Assert.Empty(_runtime.Hosts);
            Assert.Single(_diagnostics);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void MetadataGetterExceptionsAreRejectedFailSoftWithoutLeakingTheReflectionWrapper(bool nameGetterThrows)
        {
            var author = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = "FocusedStrike",
                ConfiguredEffectTime = 1.5f,
            };
            string expectedGetter = nameGetterThrows ? "AbilityName" : "EffectTime";
            string expectedException = nameGetterThrows ? "InvalidOperationException" : "ArgumentException";
            string expectedMessage = nameGetterThrows
                ? "Simulated AbilityName getter failure"
                : "Simulated EffectTime getter failure";
            if (nameGetterThrows)
            {
                author.AbilityNameException = new InvalidOperationException(expectedMessage);
            }
            else
            {
                author.EffectTimeException = new ArgumentException(expectedMessage);
            }

            int calls = 0;
            Provider("mod.author").Register<RecordingAbilityEffect>("RB01", () =>
            {
                calls++;
                return author;
            });

            Assert.Equal(1, calls);
            Assert.Equal(1, author.AbilityNameReads);
            Assert.Equal(nameGetterThrows ? 0 : 1, author.EffectTimeReads);
            Assert.Empty(author.Lifecycle);
            string diagnostic = Assert.Single(_diagnostics);
            AssertAbilityDiagnostic(diagnostic, "mod.author", "RB01", "getter");
            Assert.Contains(expectedGetter, diagnostic);
            Assert.Contains(expectedException, diagnostic);
            Assert.Contains(expectedMessage, diagnostic);
            Assert.DoesNotContain(nameof(System.Reflection.TargetInvocationException), diagnostic);

            // A failed attempt releases its pending key: the same author can register a valid
            // instance for the same owner, item and declared type after fixing configuration.
            author.AbilityNameException = null;
            author.EffectTimeException = null;
            Provider("mod.author").Register<RecordingAbilityEffect>("RB01", () =>
            {
                calls++;
                return author;
            });

            Assert.Equal(2, calls);
            Assert.Equal(2, author.AbilityNameReads);
            Assert.Equal(nameGetterThrows ? 1 : 2, author.EffectTimeReads);
            Assert.Equal("FocusedStrike", author.ConfiguredAbilityName);
            Assert.Single(_diagnostics);
        }

        [Fact]
        public void UnknownAbilityNameIsAcceptedMappedAndRetainedButNeverTriggersWithoutAnItemsAbility()
        {
            const string UnknownName = "AbilityThatNoRuntimeAbilityProvides";
            var author = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = UnknownName,
                ConfiguredEffectTime = 0.5f,
            };
            int calls = 0;
            Provider("mod.author").Register<RecordingAbilityEffect>("RE01", () =>
            {
                calls++;
                return author;
            });

            Assert.Empty(_diagnostics);
            Assert.Equal(1, calls);
            Assert.Equal(1, author.AbilityNameReads);
            Assert.Equal(1, author.EffectTimeReads);
            Assert.Null(_runtime.ResolveAbility(UnknownName));

            _runtime.InstallItem("RE01", VanillaItemFamily.Relic);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Same(author, host.Effect);
            Assert.Equal("OnAbilityCast", host.HostEffectType);
            Assert.Equal(UnknownName, host.MappedAbilityName);
            Assert.Equal(0.5f, host.MappedEffectTime);
            Assert.True(host.MappedLimitTime);
            Assert.True(host.Initialized);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(host));
            Assert.Equal(UnknownName, host.Registration.MetadataBaseline.AbilityName);
            Assert.Equal(0.5f, host.Registration.MetadataBaseline.EffectTime);

            host.EquipByItemsHost();
            Assert.True(host.Applied);
            Assert.Null(host.ResolvedAbility);
            host.UpdateByItemsHost(0.25f);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.Equal(0f, host.RemainingEffectTime);
            Assert.False(host.AbilityBeingCasted);
            Assert.False(host.AbilityWasCasted);
            Assert.Equal(1, calls);
            Assert.Equal(2, author.AbilityNameReads);
            Assert.Equal(3, author.EffectTimeReads);
            Assert.Empty(_diagnostics);
        }

        [Fact]
        public void CurrentlyUnavailableNameIsAcceptedVerbatimAndResolvesWhenInstalledLaterWithoutAnotherMetadataRead()
        {
            const string AuthoredName = "  Future Focus\t";
            const float Duration = 0.25f;
            var author = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AuthoredName,
                ConfiguredEffectTime = Duration,
            };
            int calls = 0;
            Provider("mod.author").Register<RecordingAbilityEffect>("HE01", () =>
            {
                calls++;
                return author;
            });

            Assert.Empty(_diagnostics);
            Assert.Equal(1, calls);
            Assert.Equal(1, author.AbilityNameReads);
            Assert.Equal(1, author.EffectTimeReads);
            Assert.Null(_runtime.ResolveAbility(AuthoredName));

            _runtime.InstallItem("HE01", VanillaItemFamily.SwordHeart);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Equal("OnAbilityCast", host.HostEffectType);
            Assert.Equal(AuthoredName, host.MappedAbilityName);
            Assert.Equal(Duration, host.MappedEffectTime);
            Assert.True(host.MappedLimitTime);
            Assert.Equal(AuthoredName, host.Registration.MetadataBaseline.AbilityName);
            Assert.Equal(Duration, host.Registration.MetadataBaseline.EffectTime);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);

            // Availability is a runtime question. Installing the exact authored component name
            // later lets Items resolve it without re-reading either author getter.
            FakeAbility ability = _runtime.InstallAbility(AuthoredName);
            host.EquipByItemsHost();
            Assert.Same(ability, host.ResolvedAbility);
            Assert.True(host.Applied);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);

            ability.IsUsingAbility = true;
            host.UpdateByItemsHost(Duration);
            Assert.Equal(new[] { "Initialize", "ApplyEffect", "Update", "RemoveEffect" }, author.Lifecycle);
            Assert.Equal(0f, host.RemainingEffectTime);
            Assert.True(host.Applied);
            Assert.Equal(1, calls);
            Assert.Equal(2, author.AbilityNameReads);
            Assert.Equal(3, author.EffectTimeReads);
            Assert.Empty(_diagnostics);
        }

        [Fact]
        public void AbilityMetadataIsNotReadWhenTheFactoryFailsOrTheRegistrationIsDuplicate()
        {
            const string Owner = "mod.author";
            const string ItemId = "RB01";
            var accepted = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = "FocusedStrike",
                ConfiguredEffectTime = 0.75f,
            };
            var duplicateCandidate = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = "FocusedStrike",
                ConfiguredEffectTime = 0.75f,
            };
            int calls = 0;
            int duplicateFactoryCalls = 0;
            TestOwner provider = Provider(Owner);

            provider.Register<RecordingAbilityEffect>(ItemId, () =>
            {
                calls++;
                throw new InvalidOperationException("ability factory boom");
            });
            Assert.Single(_diagnostics);
            AssertAbilityDiagnostic(_diagnostics[0], Owner, ItemId, "factory threw");
            Assert.Contains(nameof(InvalidOperationException), _diagnostics[0]);
            Assert.Contains("ability factory boom", _diagnostics[0]);
            Assert.Equal(1, calls);

            RecordingAbilityEffect? nullResult = null;
            provider.Register<RecordingAbilityEffect>(ItemId, () =>
            {
                calls++;
                return nullResult!;
            });
            Assert.Equal(2, _diagnostics.Count);
            AssertAbilityDiagnostic(_diagnostics[1], Owner, ItemId, "factory returned null");
            Assert.Equal(2, calls);

            provider.Register<RecordingAbilityEffect>(ItemId, () =>
            {
                calls++;
                return accepted;
            });
            Assert.Equal(3, calls);
            Assert.Equal(1, accepted.AbilityNameReads);
            Assert.Equal(1, accepted.EffectTimeReads);
            Assert.Equal(2, _diagnostics.Count);

            provider.Register<RecordingAbilityEffect>(ItemId, () =>
            {
                duplicateFactoryCalls++;
                return duplicateCandidate;
            });
            Assert.Equal(3, calls);
            Assert.Equal(0, duplicateFactoryCalls);
            Assert.Equal(0, duplicateCandidate.AbilityNameReads);
            Assert.Equal(0, duplicateCandidate.EffectTimeReads);
            Assert.Equal(3, _diagnostics.Count);
            AssertAbilityDiagnostic(_diagnostics[2], Owner, ItemId, "duplicate registration");

            _runtime.InstallItem(ItemId, VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Same(accepted, host.Effect);
            Assert.Equal("OnAbilityCast", host.HostEffectType);
            Assert.Equal("FocusedStrike", host.MappedAbilityName);
            Assert.Equal(0.75f, host.MappedEffectTime);
            Assert.Equal(new[] { "Initialize" }, accepted.Lifecycle);
            Assert.Equal(3, calls);
            Assert.Equal(2, accepted.AbilityNameReads);
            Assert.Equal(3, accepted.EffectTimeReads);
            Assert.Equal(0, duplicateCandidate.AbilityNameReads);
            Assert.Equal(0, duplicateCandidate.EffectTimeReads);
            Assert.Equal(3, _diagnostics.Count);
        }

        [Fact]
        public void AbilityMetadataIsNotReadOffMainThreadOrWhenTheItemsRuntimeIsUnavailable()
        {
            const string Owner = "mod.author";
            const string ItemId = "PR01";
            var offMainAuthor = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = "FocusedStrike",
                ConfiguredEffectTime = 0.75f,
            };
            var unavailableAuthor = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = "FocusedStrike",
                ConfiguredEffectTime = 0.75f,
            };
            int offMainCalls = 0;
            Exception? workerFailure = null;
            var worker = new Thread(() =>
            {
                try
                {
                    Provider(Owner).Register<RecordingAbilityEffect>(ItemId, () =>
                    {
                        Interlocked.Increment(ref offMainCalls);
                        return offMainAuthor;
                    });
                }
                catch (Exception ex)
                {
                    workerFailure = ex;
                }
            });
            worker.IsBackground = true;
            worker.Start();
            Assert.True(worker.Join(TimeSpan.FromSeconds(10)), "The non-main ability registration worker did not finish.");

            Assert.Null(workerFailure);
            Assert.Equal(0, offMainCalls);
            Assert.Equal(0, offMainAuthor.AbilityNameReads);
            Assert.Equal(0, offMainAuthor.EffectTimeReads);
            Assert.Empty(offMainAuthor.Lifecycle);
            Assert.Single(_diagnostics);
            AssertAbilityDiagnostic(_diagnostics[0], Owner, ItemId, "main thread");

            VanillaItemEffectRegistry.InstallForTests(
                null,
                _diagnostics.Add,
                "Simulated Items unavailable for ability effects.");
            int unavailableCalls = 0;
            Provider(Owner).Register<RecordingAbilityEffect>(ItemId, () =>
            {
                unavailableCalls++;
                return unavailableAuthor;
            });

            Assert.Equal(0, unavailableCalls);
            Assert.Equal(0, unavailableAuthor.AbilityNameReads);
            Assert.Equal(0, unavailableAuthor.EffectTimeReads);
            Assert.Empty(unavailableAuthor.Lifecycle);
            Assert.Equal(2, _diagnostics.Count);
            AssertAbilityDiagnostic(
                _diagnostics[1],
                Owner,
                ItemId,
                "Simulated Items unavailable for ability effects",
                "<unresolved>");
            Assert.Empty(_runtime.Hosts);
            Assert.Empty(_runtime.Events);
        }

        [Fact]
        public void FullMatchingFreshAbilityInstanceReproducesRecordedBaselineAndFirstMountNeverRecallsFactory()
        {
            const string Owner = "mod.author";
            const string ItemId = "RB01";
            const string AbilityName = "FocusedStrike";
            const float EffectTime = 1.5f;
            var first = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = EffectTime,
            };
            var fresh = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = EffectTime,
            };
            int calls = 0;
            Provider(Owner).Register<RecordingAbilityEffect>(ItemId, () =>
            {
                calls++;
                return calls == 1 ? first : fresh;
            });

            Assert.Empty(_diagnostics);
            Assert.Equal(1, calls);
            Assert.Equal(1, first.AbilityNameReads);
            Assert.Equal(1, first.EffectTimeReads);
            Assert.Equal(0, fresh.AbilityNameReads);
            Assert.Equal(0, fresh.EffectTimeReads);
            Assert.Empty(_runtime.Hosts);
            Assert.Empty(first.Lifecycle);
            Assert.Empty(fresh.Lifecycle);

            _runtime.InstallAbility(AbilityName);
            FakeVanillaItem firstTarget = _runtime.InstallItem(ItemId, VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost firstHost = Assert.Single(_runtime.Hosts);
            Assert.Same(first, firstHost.Effect);
            Assert.Same(firstTarget, firstHost.Target);
            Assert.True(firstHost.Initialized);
            Assert.Equal(1, calls);
            Assert.Equal(2, first.AbilityNameReads);
            Assert.Equal(3, first.EffectTimeReads);
            Assert.Equal(0, fresh.AbilityNameReads);
            Assert.Equal(0, fresh.EffectTimeReads);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            Assert.Empty(fresh.Lifecycle);
            Assert.Empty(_diagnostics);

            VanillaItemEffectMetadataBaseline baseline = firstHost.Registration.MetadataBaseline;
            Assert.Equal(VanillaItemEffectTrigger.OnAbility, baseline.Trigger);
            Assert.Equal(
                VanillaItemEffectMetadataValidity.TriggerBase
                    | VanillaItemEffectMetadataValidity.AbilityName
                    | VanillaItemEffectMetadataValidity.EffectTime,
                baseline.ValidityMask);
            Assert.Equal(AbilityName, baseline.AbilityName);
            Assert.Equal(EffectTime, baseline.EffectTime);
            Assert.Equal(AbilityName, firstHost.MappedAbilityName);
            Assert.Equal(EffectTime, firstHost.MappedEffectTime);
            Assert.True(firstHost.MappedLimitTime);

            // The registration owns an immutable snapshot. Later author mutations neither change
            // the accepted baseline nor what was mapped once into the already-mounted host.
            first.ConfiguredAbilityName = "ChangedAfterRegistration";
            first.ConfiguredEffectTime = 99f;
            Assert.Equal(AbilityName, baseline.AbilityName);
            Assert.Equal(EffectTime, baseline.EffectTime);
            Assert.Equal(AbilityName, firstHost.MappedAbilityName);
            Assert.Equal(EffectTime, firstHost.MappedEffectTime);
            Assert.Equal(2, first.AbilityNameReads);
            Assert.Equal(3, first.EffectTimeReads);

            FakeVanillaItem secondTarget = _runtime.InstallItem(ItemId, VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(2, calls);
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost secondHost = _runtime.Hosts[1];
            Assert.NotSame(firstHost, secondHost);
            Assert.NotSame(firstTarget, secondTarget);
            Assert.Same(secondTarget, secondHost.Target);
            Assert.Same(fresh, secondHost.Effect);
            Assert.True(secondHost.Initialized);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(secondHost));
            Assert.Same(baseline, secondHost.Registration.MetadataBaseline);
            Assert.Equal(AbilityName, secondHost.Registration.MetadataBaseline.AbilityName);
            Assert.Equal(EffectTime, secondHost.Registration.MetadataBaseline.EffectTime);
            Assert.Equal("OnAbilityCast", secondHost.HostEffectType);
            Assert.Equal(AbilityName, secondHost.MappedAbilityName);
            Assert.Equal(EffectTime, secondHost.MappedEffectTime);
            Assert.True(secondHost.MappedTriggerOnlyOnce);
            Assert.True(secondHost.MappedLimitTime);
            Assert.Equal(2, first.AbilityNameReads);
            Assert.Equal(3, first.EffectTimeReads);
            Assert.Equal(2, fresh.AbilityNameReads);
            Assert.Equal(3, fresh.EffectTimeReads);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, fresh.Lifecycle);
            Assert.Empty(_diagnostics);
        }

        [Fact]
        public void MismatchedFreshMetadataRejectsOnlyThatMountAndRegistrationSurvivesForAMatchingFreshInstance()
        {
            const string Owner = "mod.author";
            const string ItemId = "RB01";
            const string AbilityName = "FocusedStrike";
            const float EffectTime = 1.5f;
            var first = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = EffectTime,
            };
            var wrongName = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = "OtherStrike",
                ConfiguredEffectTime = EffectTime,
            };
            var wrongCase = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = "focusedStrike",
                ConfiguredEffectTime = EffectTime,
            };
            var wrongTime = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = 2f,
            };
            var matching = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = EffectTime,
            };
            RecordingAbilityEffect[] authors = { first, wrongName, wrongCase, wrongTime, matching };
            int calls = 0;
            Provider(Owner).Register<RecordingAbilityEffect>(ItemId, () => authors[calls++]);

            _runtime.InstallAbility(AbilityName);
            _runtime.InstallItem(ItemId, VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost originalHost = Assert.Single(_runtime.Hosts);
            Assert.Same(first, originalHost.Effect);
            Assert.True(originalHost.Initialized);
            Assert.Equal(1, calls);
            Assert.Equal(2, first.AbilityNameReads);
            Assert.Equal(3, first.EffectTimeReads);
            Assert.Empty(_diagnostics);
            VanillaItemEffectMetadataBaseline baseline = originalHost.Registration.MetadataBaseline;
            Assert.Equal(AbilityName, baseline.AbilityName);
            Assert.Equal(EffectTime, baseline.EffectTime);
            Assert.Equal(
                VanillaItemEffectMetadataValidity.TriggerBase
                    | VanillaItemEffectMetadataValidity.AbilityName
                    | VanillaItemEffectMetadataValidity.EffectTime,
                baseline.ValidityMask);

            _runtime.InstallItem(ItemId, VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(2, calls);
            Assert.Single(_runtime.Hosts);
            Assert.Same(first, originalHost.Effect);
            Assert.Equal(2, first.AbilityNameReads);
            Assert.Equal(3, first.EffectTimeReads);
            Assert.Equal(1, wrongName.AbilityNameReads);
            Assert.Equal(1, wrongName.EffectTimeReads);
            Assert.Empty(wrongName.Lifecycle);
            string wrongNameDiagnostic = Assert.Single(_diagnostics);
            AssertAbilityDiagnostic(wrongNameDiagnostic, Owner, ItemId, "baseline");
            Assert.Contains("AbilityName", wrongNameDiagnostic);
            Assert.Contains(AbilityName, wrongNameDiagnostic);
            Assert.Contains("OtherStrike", wrongNameDiagnostic);
            Assert.DoesNotContain("EffectTime", wrongNameDiagnostic);

            _runtime.InstallItem(ItemId, VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(3, calls);
            Assert.Single(_runtime.Hosts);
            Assert.Equal(2, _diagnostics.Count);
            Assert.Equal(1, wrongName.AbilityNameReads);
            Assert.Equal(1, wrongName.EffectTimeReads);
            Assert.Equal(1, wrongCase.AbilityNameReads);
            Assert.Equal(1, wrongCase.EffectTimeReads);
            Assert.Empty(wrongCase.Lifecycle);
            AssertAbilityDiagnostic(_diagnostics[1], Owner, ItemId, "baseline");
            Assert.Contains("AbilityName", _diagnostics[1]);
            Assert.Contains(AbilityName, _diagnostics[1]);
            Assert.Contains("focusedStrike", _diagnostics[1]);
            Assert.DoesNotContain("EffectTime", _diagnostics[1]);

            _runtime.InstallItem(ItemId, VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(4, calls);
            Assert.Single(_runtime.Hosts);
            Assert.Equal(3, _diagnostics.Count);
            Assert.Equal(1, wrongTime.AbilityNameReads);
            Assert.Equal(1, wrongTime.EffectTimeReads);
            Assert.Empty(wrongTime.Lifecycle);
            AssertAbilityDiagnostic(_diagnostics[2], Owner, ItemId, "baseline");
            Assert.Contains("EffectTime", _diagnostics[2]);
            Assert.DoesNotContain("AbilityName", _diagnostics[2]);

            Assert.Same(baseline, originalHost.Registration.MetadataBaseline);
            Assert.Equal(AbilityName, baseline.AbilityName);
            Assert.Equal(EffectTime, baseline.EffectTime);
            Assert.Equal(2, first.AbilityNameReads);
            Assert.Equal(3, first.EffectTimeReads);
            Assert.Equal(0, matching.AbilityNameReads);
            Assert.Equal(0, matching.EffectTimeReads);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);

            FakeVanillaItem recoveredTarget = _runtime.InstallItem(ItemId, VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(5, calls);
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost recoveredHost = _runtime.Hosts[1];
            Assert.Same(recoveredTarget, recoveredHost.Target);
            Assert.Same(matching, recoveredHost.Effect);
            Assert.True(recoveredHost.Initialized);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(recoveredHost));
            Assert.Same(baseline, recoveredHost.Registration.MetadataBaseline);
            Assert.Equal(AbilityName, recoveredHost.Registration.MetadataBaseline.AbilityName);
            Assert.Equal(EffectTime, recoveredHost.Registration.MetadataBaseline.EffectTime);
            Assert.Equal("OnAbilityCast", recoveredHost.HostEffectType);
            Assert.Equal(AbilityName, recoveredHost.MappedAbilityName);
            Assert.Equal(EffectTime, recoveredHost.MappedEffectTime);
            Assert.True(recoveredHost.MappedLimitTime);
            Assert.Equal(new[] { "Initialize" }, matching.Lifecycle);
            Assert.Equal(2, matching.AbilityNameReads);
            Assert.Equal(3, matching.EffectTimeReads);
            Assert.Equal(3, _diagnostics.Count);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            Assert.Equal(originalHost.MappedAbilityName, recoveredHost.MappedAbilityName);
            Assert.Equal(originalHost.MappedEffectTime, recoveredHost.MappedEffectTime);
        }

        [Fact]
        public void LaterFreshInstancesWithInvalidMetadataOrGetterFailuresAreRejectedWhileRegistrationSurvives()
        {
            const string Owner = "mod.author";
            const string ItemId = "PR01";
            const string AbilityName = "FocusedStrike";
            const float EffectTime = 1.5f;
            var first = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = EffectTime,
            };
            var invalidNegative = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = -0.5f,
            };
            var throwingName = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = EffectTime,
                AbilityNameException = new InvalidOperationException("Simulated later name failure"),
            };
            var throwingTime = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = EffectTime,
                EffectTimeException = new ArgumentException("Simulated later time failure"),
            };
            var matching = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = EffectTime,
            };
            RecordingAbilityEffect[] authors = { first, invalidNegative, throwingName, throwingTime, matching };
            int calls = 0;
            Provider(Owner).Register<RecordingAbilityEffect>(ItemId, () => authors[calls++]);

            _runtime.InstallAbility(AbilityName);
            FakeVanillaItem firstTarget = _runtime.InstallItem(ItemId, VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost originalHost = Assert.Single(_runtime.Hosts);
            Assert.Same(first, originalHost.Effect);
            Assert.Same(firstTarget, originalHost.Target);
            Assert.True(originalHost.Initialized);
            Assert.Equal(1, calls);
            Assert.Equal(2, first.AbilityNameReads);
            Assert.Equal(3, first.EffectTimeReads);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            Assert.Empty(_diagnostics);
            VanillaItemEffectMetadataBaseline baseline = originalHost.Registration.MetadataBaseline;

            _runtime.InstallItem(ItemId, VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(2, calls);
            Assert.Single(_runtime.Hosts);
            Assert.Single(_diagnostics);
            Assert.Equal(1, invalidNegative.AbilityNameReads);
            Assert.Equal(1, invalidNegative.EffectTimeReads);
            Assert.Empty(invalidNegative.Lifecycle);
            AssertAbilityDiagnostic(_diagnostics[0], Owner, ItemId, "EffectTime metadata was negative");

            _runtime.InstallItem(ItemId, VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(3, calls);
            Assert.Single(_runtime.Hosts);
            Assert.Equal(2, _diagnostics.Count);
            Assert.Equal(1, throwingName.AbilityNameReads);
            Assert.Equal(0, throwingName.EffectTimeReads);
            Assert.Empty(throwingName.Lifecycle);
            AssertAbilityDiagnostic(_diagnostics[1], Owner, ItemId, "getter");
            Assert.Contains("AbilityName", _diagnostics[1]);
            Assert.Contains(nameof(InvalidOperationException), _diagnostics[1]);
            Assert.Contains("Simulated later name failure", _diagnostics[1]);
            Assert.DoesNotContain(nameof(System.Reflection.TargetInvocationException), _diagnostics[1]);

            _runtime.InstallItem(ItemId, VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(4, calls);
            Assert.Single(_runtime.Hosts);
            Assert.Equal(3, _diagnostics.Count);
            Assert.Equal(1, throwingTime.AbilityNameReads);
            Assert.Equal(1, throwingTime.EffectTimeReads);
            Assert.Empty(throwingTime.Lifecycle);
            AssertAbilityDiagnostic(_diagnostics[2], Owner, ItemId, "getter");
            Assert.Contains("EffectTime", _diagnostics[2]);
            Assert.Contains(nameof(ArgumentException), _diagnostics[2]);
            Assert.Contains("Simulated later time failure", _diagnostics[2]);
            Assert.DoesNotContain(nameof(System.Reflection.TargetInvocationException), _diagnostics[2]);

            Assert.Same(baseline, originalHost.Registration.MetadataBaseline);
            Assert.Equal(AbilityName, baseline.AbilityName);
            Assert.Equal(EffectTime, baseline.EffectTime);
            Assert.Equal(2, first.AbilityNameReads);
            Assert.Equal(3, first.EffectTimeReads);
            Assert.Equal(0, matching.AbilityNameReads);
            Assert.Equal(0, matching.EffectTimeReads);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);

            FakeVanillaItem recoveredTarget = _runtime.InstallItem(ItemId, VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(5, calls);
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost recoveredHost = _runtime.Hosts[1];
            Assert.Same(recoveredTarget, recoveredHost.Target);
            Assert.Same(matching, recoveredHost.Effect);
            Assert.True(recoveredHost.Initialized);
            Assert.False(recoveredHost.Applied);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(recoveredHost));
            Assert.Same(baseline, recoveredHost.Registration.MetadataBaseline);
            Assert.Equal("OnAbilityCast", recoveredHost.HostEffectType);
            Assert.Equal(AbilityName, recoveredHost.MappedAbilityName);
            Assert.Equal(EffectTime, recoveredHost.MappedEffectTime);
            Assert.True(recoveredHost.MappedLimitTime);
            Assert.Equal(2, matching.AbilityNameReads);
            Assert.Equal(3, matching.EffectTimeReads);
            Assert.Equal(new[] { "Initialize" }, matching.Lifecycle);
            Assert.Equal(3, _diagnostics.Count);
        }

        [Fact]
        public void FirstAbilityMountMapsCurrentAuthorGetterValuesInsteadOfAcceptedBaseline()
        {
            const string RegisteredName = "RegisteredAbility";
            const string RuntimeOverrideName = "RuntimeOverrideAbility";
            const float RegisteredTime = 0.75f;
            const float RuntimeOverrideTime = 2.25f;
            var author = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = RegisteredName,
                ConfiguredEffectTime = RegisteredTime,
            };
            int calls = 0;
            Provider("mod.author").Register<RecordingAbilityEffect>("RE01", () =>
            {
                calls++;
                return author;
            });

            Assert.Empty(_diagnostics);
            Assert.Equal(1, calls);
            Assert.Equal(1, author.AbilityNameReads);
            Assert.Equal(1, author.EffectTimeReads);
            int validatedNameReads = author.AbilityNameReads;
            int validatedTimeReads = author.EffectTimeReads;

            // Stats accepted the original getter values at registration. Items' SetEffect runs
            // later, during mounting, and reads the author's current getters again.
            author.ConfiguredAbilityName = RuntimeOverrideName;
            author.ConfiguredEffectTime = RuntimeOverrideTime;
            _runtime.InstallAbility(RegisteredName);
            FakeAbility overrideAbility = _runtime.InstallAbility(RuntimeOverrideName);
            _runtime.InstallItem("RE01", VanillaItemFamily.Relic);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Same(author, host.Effect);
            Assert.True(host.Initialized);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.Empty(_diagnostics);
            Assert.Equal(1, calls);
            Assert.Equal(validatedNameReads + 1, author.AbilityNameReads);
            Assert.Equal(validatedTimeReads + 2, author.EffectTimeReads);
            Assert.Equal("OnAbilityCast", host.HostEffectType);
            Assert.Equal(RuntimeOverrideName, host.MappedAbilityName);
            Assert.Equal(RuntimeOverrideTime, host.MappedEffectTime);
            Assert.True(host.MappedLimitTime);
            Assert.True(host.MappedTriggerOnlyOnce);
            Assert.True(host.MappedUseWhenCastingPrayer);
            Assert.False(host.MappedUsePrayerDurationAddition);

            VanillaItemEffectMetadataBaseline baseline = host.Registration.MetadataBaseline;
            Assert.Equal(RegisteredName, baseline.AbilityName);
            Assert.Equal(RegisteredTime, baseline.EffectTime);
            Assert.Equal(
                VanillaItemEffectMetadataValidity.TriggerBase
                    | VanillaItemEffectMetadataValidity.AbilityName
                    | VanillaItemEffectMetadataValidity.EffectTime,
                baseline.ValidityMask);

            host.EquipByItemsHost();
            Assert.True(host.Applied);
            Assert.Same(overrideAbility, host.ResolvedAbility);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.Equal(validatedNameReads + 1, author.AbilityNameReads);
            Assert.Equal(validatedTimeReads + 2, author.EffectTimeReads);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ItemsSetEffectGetterFailureDuringFirstMountIsContainedAndAFreshInstanceCanMountLater(bool nameGetterThrows)
        {
            const string Owner = "mod.author";
            const string ItemId = "RB01";
            const string AbilityName = "FocusedStrike";
            const float EffectTime = 1.5f;
            string failureMessage = nameGetterThrows
                ? "Simulated Items AbilityName mapping failure"
                : "Simulated Items EffectTime mapping failure";
            var first = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = EffectTime,
            };
            var fresh = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = EffectTime,
            };
            int calls = 0;
            Provider(Owner).Register<RecordingAbilityEffect>(ItemId, () =>
            {
                calls++;
                return calls == 1 ? first : fresh;
            });
            Assert.Empty(_diagnostics);
            Assert.Equal(1, calls);
            Assert.Equal(1, first.AbilityNameReads);
            Assert.Equal(1, first.EffectTimeReads);
            int validatedNameReads = first.AbilityNameReads;
            int validatedTimeReads = first.EffectTimeReads;
            VanillaItemEffectMetadataBaseline baseline = null!;

            if (nameGetterThrows)
            {
                first.AbilityNameException = new InvalidOperationException(failureMessage);
            }
            else
            {
                first.EffectTimeException = new InvalidOperationException(failureMessage);
            }

            _runtime.InstallAbility(AbilityName);
            _runtime.InstallItem(ItemId, VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost failed = Assert.Single(_runtime.Hosts);
            Assert.Same(first, failed.Effect);
            Assert.False(failed.Initialized);
            Assert.False(failed.Destroyed);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsPendingDestruction(failed));
            Assert.Empty(first.Lifecycle);
            Assert.Equal(1, calls);
            Assert.True(first.AbilityNameReads > validatedNameReads);
            if (!nameGetterThrows)
            {
                Assert.True(first.EffectTimeReads > validatedTimeReads);
            }

            string diagnostic = Assert.Single(_diagnostics);
            AssertAbilityDiagnostic(diagnostic, Owner, ItemId, "SetEffect");
            Assert.Contains(nameof(InvalidOperationException), diagnostic);
            Assert.Contains(failureMessage, diagnostic);
            baseline = failed.Registration.MetadataBaseline;
            Assert.Equal(AbilityName, baseline.AbilityName);
            Assert.Equal(EffectTime, baseline.EffectTime);

            // The authored getter is healthy again, but the failed first instance was already
            // handed to Items and is never mounted again. The immutable registration can still
            // build a mount on another inventory instance from a fresh factory result.
            first.AbilityNameException = null;
            first.EffectTimeException = null;
            int readsAfterFailure = first.AbilityNameReads;
            int timeReadsAfterFailure = first.EffectTimeReads;
            FakeVanillaItem recoveredTarget = _runtime.InstallItem(ItemId, VanillaItemFamily.RosaryBead);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(2, calls);
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost recovered = _runtime.Hosts[1];
            Assert.Same(recoveredTarget, recovered.Target);
            Assert.Same(fresh, recovered.Effect);
            Assert.True(recovered.Initialized);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(recovered));
            Assert.False(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsPendingDestruction(recovered));
            Assert.Equal(AbilityName, recovered.MappedAbilityName);
            Assert.Equal(EffectTime, recovered.MappedEffectTime);
            Assert.True(recovered.MappedLimitTime);
            Assert.Equal(new[] { "Initialize" }, fresh.Lifecycle);
            Assert.Equal(2, fresh.AbilityNameReads);
            Assert.Equal(3, fresh.EffectTimeReads);
            Assert.Equal(readsAfterFailure, first.AbilityNameReads);
            Assert.Equal(timeReadsAfterFailure, first.EffectTimeReads);
            Assert.Empty(first.Lifecycle);
            Assert.Same(baseline, recovered.Registration.MetadataBaseline);
            Assert.Single(_diagnostics);
        }

        [Theory]
        [InlineData("invalid-duration")]
        [InlineData("mismatch-name")]
        [InlineData("name-getter-throws")]
        [InlineData("time-getter-throws")]
        public void RejectedFreshInstanceCannotBeReusedAfterItsGettersWouldPass(string rejectionKind)
        {
            const string Owner = "mod.author";
            const string ItemId = "HE01";
            const string AbilityName = "FocusedStrike";
            const float EffectTime = 1.5f;
            var first = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = EffectTime,
            };
            var rejected = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = EffectTime,
            };
            var fresh = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = EffectTime,
            };
            string initialReason = rejectionKind switch
            {
                "invalid-duration" => "negative",
                "mismatch-name" => "baseline",
                _ => "getter",
            };
            if (rejectionKind == "invalid-duration")
            {
                rejected.ConfiguredEffectTime = -0.5f;
            }
            else if (rejectionKind == "mismatch-name")
            {
                rejected.ConfiguredAbilityName = "OtherStrike";
            }
            else if (rejectionKind == "name-getter-throws")
            {
                rejected.AbilityNameException = new InvalidOperationException("Simulated rejected fresh name getter failure");
            }
            else
            {
                rejected.EffectTimeException = new ArgumentException("Simulated rejected fresh time getter failure");
            }

            int calls = 0;
            Provider(Owner).Register<RecordingAbilityEffect>(ItemId, () =>
            {
                calls++;
                if (calls == 1)
                {
                    return first;
                }

                return calls <= 3 ? rejected : fresh;
            });

            _runtime.InstallAbility(AbilityName);
            _runtime.InstallItem(ItemId, VanillaItemFamily.SwordHeart);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost originalHost = Assert.Single(_runtime.Hosts);
            Assert.Same(first, originalHost.Effect);
            Assert.True(originalHost.Initialized);
            Assert.Equal(1, calls);
            Assert.Empty(_diagnostics);
            VanillaItemEffectMetadataBaseline baseline = originalHost.Registration.MetadataBaseline;
            Assert.Equal(AbilityName, baseline.AbilityName);
            Assert.Equal(EffectTime, baseline.EffectTime);

            // The first later factory result is read for validation and rejected. It is not
            // handed to Items, but it has already been claimed by this registration.
            _runtime.InstallItem(ItemId, VanillaItemFamily.SwordHeart);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(2, calls);
            Assert.Single(_runtime.Hosts);
            Assert.Empty(rejected.Lifecycle);
            Assert.True(rejected.AbilityNameReads >= 1);
            Assert.True(rejected.EffectTimeReads >= 0);
            string rejectedDiagnostic = Assert.Single(_diagnostics);
            AssertAbilityDiagnostic(rejectedDiagnostic, Owner, ItemId, initialReason);
            int rejectedNameReads = rejected.AbilityNameReads;
            int rejectedTimeReads = rejected.EffectTimeReads;

            // Repairing the rejected object's getters must not make it eligible on a later
            // mount target. The same reference is refused before any metadata is touched again.
            if (rejectionKind == "invalid-duration")
            {
                rejected.ConfiguredEffectTime = EffectTime;
            }
            else if (rejectionKind == "mismatch-name")
            {
                rejected.ConfiguredAbilityName = AbilityName;
            }
            else
            {
                rejected.AbilityNameException = null;
                rejected.EffectTimeException = null;
            }

            _runtime.InstallItem(ItemId, VanillaItemFamily.SwordHeart);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(3, calls);
            Assert.Single(_runtime.Hosts);
            Assert.Same(originalHost, _runtime.Hosts[0]);
            Assert.Empty(rejected.Lifecycle);
            Assert.Equal(rejectedNameReads, rejected.AbilityNameReads);
            Assert.Equal(rejectedTimeReads, rejected.EffectTimeReads);
            Assert.Equal(2, _diagnostics.Count);
            AssertAbilityDiagnostic(_diagnostics[1], Owner, ItemId, "already claimed");

            VanillaItemEffectMetadataBaseline originalBaseline = originalHost.Registration.MetadataBaseline;
            Assert.Same(baseline, originalBaseline);
            Assert.Equal(AbilityName, originalBaseline.AbilityName);
            Assert.Equal(EffectTime, originalBaseline.EffectTime);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);

            FakeVanillaItem recoveredTarget = _runtime.InstallItem(ItemId, VanillaItemFamily.SwordHeart);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(4, calls);
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost recoveredHost = _runtime.Hosts[1];
            Assert.Same(recoveredTarget, recoveredHost.Target);
            Assert.Same(fresh, recoveredHost.Effect);
            Assert.True(recoveredHost.Initialized);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(recoveredHost));
            Assert.Equal("OnAbilityCast", recoveredHost.HostEffectType);
            Assert.Equal(AbilityName, recoveredHost.MappedAbilityName);
            Assert.Equal(EffectTime, recoveredHost.MappedEffectTime);
            Assert.True(recoveredHost.MappedLimitTime);
            Assert.Equal(new[] { "Initialize" }, fresh.Lifecycle);
            Assert.Equal(2, fresh.AbilityNameReads);
            Assert.Equal(3, fresh.EffectTimeReads);
            Assert.Equal(rejectedNameReads, rejected.AbilityNameReads);
            Assert.Equal(rejectedTimeReads, rejected.EffectTimeReads);
            Assert.Empty(rejected.Lifecycle);
            Assert.Same(baseline, recoveredHost.Registration.MetadataBaseline);
            Assert.Equal(2, _diagnostics.Count);
        }

        [Fact]
        public void PreviouslyDeliveredOrDisposedInstancesAreRejectedBeforeRereadingMetadata()
        {
            const string Owner = "mod.author";
            const string ItemId = "HE01";
            const string AbilityName = "FocusedStrike";
            const float EffectTime = 1.5f;
            var first = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = EffectTime,
            };
            var fresh = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = EffectTime,
            };
            int calls = 0;
            Provider(Owner).Register<RecordingAbilityEffect>(ItemId, () =>
            {
                calls++;
                return calls <= 2 ? first : fresh;
            });

            Assert.Equal(1, calls);
            Assert.Equal(1, first.AbilityNameReads);
            Assert.Equal(1, first.EffectTimeReads);
            Assert.Equal(0, fresh.AbilityNameReads);
            Assert.Equal(0, fresh.EffectTimeReads);
            Assert.Empty(_diagnostics);

            _runtime.InstallAbility(AbilityName);
            _runtime.InstallItem(ItemId, VanillaItemFamily.SwordHeart);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost originalHost = Assert.Single(_runtime.Hosts);
            Assert.Same(first, originalHost.Effect);
            Assert.True(originalHost.Initialized);
            Assert.Equal(1, calls);
            Assert.Equal(2, first.AbilityNameReads);
            Assert.Equal(3, first.EffectTimeReads);
            Assert.Equal(0, fresh.AbilityNameReads);
            Assert.Equal(0, fresh.EffectTimeReads);
            Assert.Empty(_diagnostics);
            VanillaItemEffectMetadataBaseline baseline = originalHost.Registration.MetadataBaseline;

            // Mutating the already-delivered first author makes an accidental re-read observable.
            // Its prior delivery must be caught by reference before either getter is touched again.
            first.ConfiguredAbilityName = "MutatedDeliveredAuthor";
            first.ConfiguredEffectTime = 99f;
            _runtime.InstallItem(ItemId, VanillaItemFamily.SwordHeart);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(2, calls);
            Assert.Single(_runtime.Hosts);
            Assert.Equal(2, first.AbilityNameReads);
            Assert.Equal(3, first.EffectTimeReads);
            Assert.Equal(0, fresh.AbilityNameReads);
            Assert.Equal(0, fresh.EffectTimeReads);
            string reusedDiagnostic = Assert.Single(_diagnostics);
            AssertAbilityDiagnostic(reusedDiagnostic, Owner, ItemId, "already delivered");
            Assert.Equal(AbilityName, originalHost.MappedAbilityName);
            Assert.Equal(EffectTime, originalHost.MappedEffectTime);
            Assert.Equal(AbilityName, baseline.AbilityName);
            Assert.Equal(EffectTime, baseline.EffectTime);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);

            FakeVanillaItem replacementTarget = _runtime.InstallItem(ItemId, VanillaItemFamily.SwordHeart);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(3, calls);
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost replacementHost = _runtime.Hosts[1];
            Assert.Same(replacementTarget, replacementHost.Target);
            Assert.Same(fresh, replacementHost.Effect);
            Assert.True(replacementHost.Initialized);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(replacementHost));
            Assert.Same(baseline, replacementHost.Registration.MetadataBaseline);
            Assert.Equal("OnAbilityCast", replacementHost.HostEffectType);
            Assert.Equal(AbilityName, replacementHost.MappedAbilityName);
            Assert.Equal(EffectTime, replacementHost.MappedEffectTime);
            Assert.True(replacementHost.MappedLimitTime);
            Assert.Equal(2, first.AbilityNameReads);
            Assert.Equal(3, first.EffectTimeReads);
            Assert.Equal(2, fresh.AbilityNameReads);
            Assert.Equal(3, fresh.EffectTimeReads);
            Assert.Equal(new[] { "Initialize" }, fresh.Lifecycle);
            Assert.Single(_diagnostics);

            originalHost.DestroyByUnity();
            replacementHost.DestroyByUnity();
            Assert.True(originalHost.Destroyed);
            Assert.True(replacementHost.Destroyed);
            Assert.Equal(new[] { "Initialize", "Dispose" }, first.Lifecycle);
            Assert.Equal(new[] { "Initialize", "Dispose" }, fresh.Lifecycle);

            // Even after the author was disposed, handing back that same reference is not a fresh
            // instance and is rejected before any metadata getter runs.
            _runtime.InstallItem(ItemId, VanillaItemFamily.SwordHeart);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(4, calls);
            Assert.Equal(2, _runtime.Hosts.Count);
            Assert.Equal(2, _diagnostics.Count);
            Assert.Equal(2, first.AbilityNameReads);
            Assert.Equal(3, first.EffectTimeReads);
            Assert.Equal(2, fresh.AbilityNameReads);
            Assert.Equal(3, fresh.EffectTimeReads);
            Assert.Equal(new[] { "Initialize", "Dispose" }, first.Lifecycle);
            Assert.Equal(new[] { "Initialize", "Dispose" }, fresh.Lifecycle);
            AssertAbilityDiagnostic(_diagnostics[1], Owner, ItemId, "already delivered");
            Assert.Same(baseline, originalHost.Registration.MetadataBaseline);
            Assert.Equal(AbilityName, baseline.AbilityName);
            Assert.Equal(EffectTime, baseline.EffectTime);
        }

        [Fact]
        public void LaterAbilityFactoryAndMetadataReadsRequireTheCapturedMainThreadAndSurviveAWorkerRejection()
        {
            const string Owner = "mod.author";
            const string ItemId = "RE01";
            const string AbilityName = "MainThreadAbility";
            const float EffectTime = 1.5f;
            var first = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = EffectTime,
            };
            var fresh = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = AbilityName,
                ConfiguredEffectTime = EffectTime,
            };
            int calls = 0;
            Provider(Owner).Register<RecordingAbilityEffect>(ItemId, () =>
            {
                calls++;
                return calls == 1 ? first : fresh;
            });

            Assert.Equal(1, calls);
            Assert.Equal(1, first.AbilityNameReads);
            Assert.Equal(1, first.EffectTimeReads);
            Assert.Equal(0, fresh.AbilityNameReads);
            Assert.Equal(0, fresh.EffectTimeReads);
            Assert.Empty(_diagnostics);

            _runtime.InstallAbility(AbilityName);
            FakeVanillaItem firstTarget = _runtime.InstallItem(ItemId, VanillaItemFamily.Relic);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost originalHost = Assert.Single(_runtime.Hosts);
            Assert.Same(first, originalHost.Effect);
            Assert.Same(firstTarget, originalHost.Target);
            Assert.True(originalHost.Initialized);
            Assert.Equal(1, calls);
            Assert.Equal(2, first.AbilityNameReads);
            Assert.Equal(3, first.EffectTimeReads);
            Assert.Empty(_diagnostics);
            VanillaItemEffectMetadataBaseline baseline = originalHost.Registration.MetadataBaseline;

            _runtime.InstallItem(ItemId, VanillaItemFamily.Relic);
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
            Assert.True(worker.Join(TimeSpan.FromSeconds(10)), "The worker did not finish ending inventory creation.");

            Assert.Null(workerFailure);
            Assert.Equal(1, calls);
            Assert.Single(_runtime.Hosts);
            Assert.Same(first, originalHost.Effect);
            Assert.Equal(2, first.AbilityNameReads);
            Assert.Equal(3, first.EffectTimeReads);
            Assert.Equal(0, fresh.AbilityNameReads);
            Assert.Equal(0, fresh.EffectTimeReads);
            Assert.Empty(fresh.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            string workerDiagnostic = Assert.Single(_diagnostics);
            AssertAbilityDiagnostic(workerDiagnostic, Owner, ItemId, "main thread");

            FakeVanillaItem recoveredTarget = _runtime.InstallItem(ItemId, VanillaItemFamily.Relic);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(2, calls);
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost recoveredHost = _runtime.Hosts[1];
            Assert.Same(recoveredTarget, recoveredHost.Target);
            Assert.Same(fresh, recoveredHost.Effect);
            Assert.True(recoveredHost.Initialized);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(recoveredHost));
            Assert.Same(baseline, recoveredHost.Registration.MetadataBaseline);
            Assert.Equal(AbilityName, recoveredHost.Registration.MetadataBaseline.AbilityName);
            Assert.Equal(EffectTime, recoveredHost.Registration.MetadataBaseline.EffectTime);
            Assert.Equal("OnAbilityCast", recoveredHost.HostEffectType);
            Assert.Equal(AbilityName, recoveredHost.MappedAbilityName);
            Assert.Equal(EffectTime, recoveredHost.MappedEffectTime);
            Assert.True(recoveredHost.MappedLimitTime);
            Assert.Equal(2, first.AbilityNameReads);
            Assert.Equal(3, first.EffectTimeReads);
            Assert.Equal(2, fresh.AbilityNameReads);
            Assert.Equal(3, fresh.EffectTimeReads);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, fresh.Lifecycle);
            Assert.Single(_diagnostics);
        }

        [Fact]
        public void ProductionItemsAdapterReadsOnlyTheProtectedAbilityMetadataGettersAndUnwrapsGetterExceptions()
        {
            var boundaryDiagnostics = new List<string>();
            var boundary = new ItemExtensionBoundary(boundaryDiagnostics.Add);
            IItemExtensionAdapter adapter = boundary.Adapter;
            Assert.NotNull(adapter);
            var runtime = (IVanillaItemEffectRuntimeHost)adapter;
            Assert.Empty(boundaryDiagnostics);

            var valid = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = "ProductionBridgeAbility",
                ConfiguredEffectTime = 1.25f,
            };
            Assert.True(runtime.TryReadAbilityMetadata(
                valid, out string readName, out float readTime, out string readDiagnostic));
            Assert.Null(readDiagnostic);
            Assert.Equal("ProductionBridgeAbility", readName);
            Assert.Equal(1.25f, readTime);
            Assert.True(valid.AbilityNameReads >= 1);
            Assert.True(valid.EffectTimeReads >= 1);
            Assert.Empty(valid.Lifecycle);

            // The adapter exposes authored values verbatim. Validation belongs to registration,
            // so null/NaN reach it unchanged rather than being normalized or silently accepted here.
            var rawInvalid = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = null,
                ConfiguredEffectTime = float.NaN,
            };
            Assert.True(runtime.TryReadAbilityMetadata(
                rawInvalid, out string rawName, out float rawTime, out string rawDiagnostic));
            Assert.Null(rawDiagnostic);
            Assert.Null(rawName);
            Assert.True(float.IsNaN(rawTime));
            Assert.True(rawInvalid.AbilityNameReads >= 1);
            Assert.True(rawInvalid.EffectTimeReads >= 1);
            Assert.Empty(rawInvalid.Lifecycle);

            var nameFailure = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = "ProductionBridgeAbility",
                ConfiguredEffectTime = 1.25f,
                AbilityNameException = new InvalidOperationException("Production bridge name failure"),
            };
            Assert.False(runtime.TryReadAbilityMetadata(
                nameFailure, out _, out _, out string nameFailureDiagnostic));
            Assert.NotNull(nameFailureDiagnostic);
            Assert.Contains("AbilityName", nameFailureDiagnostic);
            Assert.Contains(nameof(InvalidOperationException), nameFailureDiagnostic);
            Assert.Contains("Production bridge name failure", nameFailureDiagnostic);
            Assert.DoesNotContain(nameof(System.Reflection.TargetInvocationException), nameFailureDiagnostic);
            Assert.True(nameFailure.AbilityNameReads >= 1);
            Assert.Empty(nameFailure.Lifecycle);

            var timeFailure = new RecordingAbilityEffect
            {
                ConfiguredAbilityName = "ProductionBridgeAbility",
                ConfiguredEffectTime = 1.25f,
                EffectTimeException = new ArgumentException("Production bridge time failure"),
            };
            Assert.False(runtime.TryReadAbilityMetadata(
                timeFailure, out _, out _, out string timeFailureDiagnostic));
            Assert.NotNull(timeFailureDiagnostic);
            Assert.Contains("EffectTime", timeFailureDiagnostic);
            Assert.Contains(nameof(ArgumentException), timeFailureDiagnostic);
            Assert.Contains("Production bridge time failure", timeFailureDiagnostic);
            Assert.DoesNotContain(nameof(System.Reflection.TargetInvocationException), timeFailureDiagnostic);
            Assert.True(timeFailure.EffectTimeReads >= 1);
            Assert.Empty(timeFailure.Lifecycle);

            Assert.False(runtime.TryReadAbilityMetadata(new object(), out _, out _, out string foreignDiagnostic));
            Assert.NotNull(foreignDiagnostic);
            Assert.Contains("not assignable", foreignDiagnostic, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("ModItemEffectOnAbility", foreignDiagnostic);
            Assert.Empty(boundaryDiagnostics);
        }

        private static void AssertAbilityDiagnostic(
            string diagnostic,
            string owner,
            string itemId,
            string reasonFragment,
            string trigger = "OnAbility")
        {
            Assert.False(string.IsNullOrEmpty(diagnostic));
            Assert.Contains("[Stats][VanillaItemEffect] Rejected:", diagnostic, StringComparison.Ordinal);
            Assert.Contains("owner='" + owner + "'", diagnostic, StringComparison.Ordinal);
            Assert.Contains("itemId='" + itemId + "'", diagnostic, StringComparison.Ordinal);
            Assert.Contains(
                "declaredType='" + typeof(RecordingAbilityEffect).AssemblyQualifiedName + "'",
                diagnostic,
                StringComparison.Ordinal);
            Assert.Contains("trigger='" + trigger + "'", diagnostic, StringComparison.Ordinal);
            Assert.Contains("reason=", diagnostic, StringComparison.Ordinal);
            Assert.Contains(reasonFragment, diagnostic, StringComparison.OrdinalIgnoreCase);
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
