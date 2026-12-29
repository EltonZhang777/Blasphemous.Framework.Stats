using Blasphemous.Framework.Stats.ItemExtensions;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Framework.Inventory;
using System;
using System.Collections.Generic;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Registration, metadata acceptance and host handoff for concrete external prayer-use
    /// effects. These tests use the plain-data Items runtime fake and do not run the game.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class PrayerUseEffectTests : IDisposable
    {
        private readonly FakeVanillaItemEffectRuntime _runtime = new();
        private readonly List<string> _diagnostics = new();

        public PrayerUseEffectTests()
        {
            VanillaItemEffectRegistry.InstallForTests(_runtime, _diagnostics.Add);
        }

        public void Dispose()
        {
            VanillaItemEffectRegistry.ResetForTests();
        }

        [Fact]
        public void ValidOnPrayerUseRegistersRetainsAndMountsTheFirstInstanceOnACanonicalPrayer()
        {
            var author = new RecordingPrayerUseEffect { EffectTimeValue = 2.75f };
            int factoryCalls = 0;

            Register("PR01", () =>
            {
                factoryCalls++;
                return author;
            });

            Assert.Equal(1, factoryCalls);
            Assert.Empty(_diagnostics);
            Assert.Empty(_runtime.Hosts);
            Assert.Empty(author.Lifecycle);
            Assert.Equal(1, author.EffectTimeReads);
            Assert.Equal(1, author.UsePrayerDurationModifierReads);

            FakeVanillaItem item = _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.Same(item, host.Target);
            Assert.Same(author, host.Effect);
            Assert.True(host.Initialized);
            Assert.Equal(1, factoryCalls);
            // One read each for Stats' registration validation, then one each for the Items host mapping.
            Assert.Equal(2, author.EffectTimeReads);
            Assert.Equal(2, author.UsePrayerDurationModifierReads);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(host));
            Assert.Empty(_diagnostics);
        }

        [Theory]
        [InlineData("RB01", "RosaryBead")]
        [InlineData("HE01", "SwordHeart")]
        [InlineData("RE01", "Relic")]
        public void OnPrayerUseRejectsEveryNonPrayerFamilyBeforeTheFactoryWithAnActionableDiagnostic(
            string itemId,
            string familyName)
        {
            VanillaItemFamily family = (VanillaItemFamily)Enum.Parse(typeof(VanillaItemFamily), familyName);
            _runtime.InstallItem(itemId, family);
            var author = new RecordingPrayerUseEffect();
            int calls = 0;

            Register(itemId, () =>
            {
                calls++;
                return author;
            });

            Assert.Equal(0, calls);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("[Stats][VanillaItemEffect] Rejected:", diagnostic);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("itemId='" + itemId + "'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingPrayerUseEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='OnPrayerUse'", diagnostic);
            Assert.Contains("only vanilla Prayers", diagnostic);
            Assert.Contains("PR", diagnostic);
            Assert.Contains("factory was not called", diagnostic);
            Assert.Empty(_runtime.Hosts);
            Assert.DoesNotContain(_runtime.Events, entry => entry.StartsWith("runtime:", StringComparison.Ordinal));
            Assert.Empty(author.Lifecycle);
            Assert.Equal(0, author.EffectTimeReads);
            Assert.Equal(0, author.UsePrayerDurationModifierReads);
        }

        [Theory]
        [InlineData(1.401298E-45f, true)]
        [InlineData(0.0001f, false)]
        [InlineData(2.75f, true)]
        [InlineData(120.5f, false)]
        [InlineData(3.40282347E+38f, true)]
        public void PositiveFiniteEffectTimeAndEitherDurationModifierAreAcceptedIntoTheBaseline(
            float effectTime,
            bool usePrayerDurationModifier)
        {
            var author = new RecordingPrayerUseEffect
            {
                EffectTimeValue = effectTime,
                UsePrayerDurationModifierValue = usePrayerDurationModifier,
            };

            Register("PR123", () => author);

            Assert.Empty(_diagnostics);
            Assert.Equal(1, author.EffectTimeReads);
            Assert.Equal(1, author.UsePrayerDurationModifierReads);
            Assert.Empty(author.Lifecycle);
            _runtime.InstallItem("PR123", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            VanillaItemEffectMetadataBaseline baseline = host.Registration.MetadataBaseline;
            Assert.NotNull(baseline);
            Assert.True(baseline.IsValid);
            Assert.True(baseline.HasPrayerUseMetadata);
            Assert.Equal(VanillaItemEffectTrigger.OnPrayerUse, baseline.Trigger);
            Assert.Equal(
                VanillaItemEffectMetadataValidity.TriggerBase
                    | VanillaItemEffectMetadataValidity.EffectTime
                    | VanillaItemEffectMetadataValidity.UsePrayerDurationModifier,
                baseline.ValidityMask);
            Assert.Equal(effectTime, baseline.EffectTime);
            Assert.Equal(usePrayerDurationModifier, baseline.UsePrayerDurationModifier);
            // Stats retained its single validation read; the fake Items host rereads for its own mapping.
            Assert.Equal(2, author.EffectTimeReads);
            Assert.Equal(2, author.UsePrayerDurationModifierReads);
            Assert.Empty(_diagnostics);
        }

        [Theory]
        [InlineData(0f)]
        [InlineData(-0.0001f)]
        [InlineData(-1f)]
        [InlineData(float.MinValue)]
        [InlineData(float.NaN)]
        [InlineData(float.PositiveInfinity)]
        [InlineData(float.NegativeInfinity)]
        public void InvalidEffectTimeRejectsFailSoftAfterBothGettersAreReadOnceAndDoesNotReserveTheKey(float invalidEffectTime)
        {
            var rejected = new RecordingPrayerUseEffect { EffectTimeValue = invalidEffectTime };
            var accepted = new RecordingPrayerUseEffect { EffectTimeValue = 1.5f, UsePrayerDurationModifierValue = true };
            int calls = 0;

            Register<RecordingPrayerUseEffect>("PR01", () =>
            {
                calls++;
                return rejected;
            });

            Assert.Equal(1, calls);
            Assert.Equal(1, rejected.EffectTimeReads);
            Assert.Equal(1, rejected.UsePrayerDurationModifierReads);
            Assert.Empty(rejected.Lifecycle);
            Assert.Empty(_runtime.Hosts);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", diagnostic);
            Assert.Contains("itemId='PR01'", diagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingPrayerUseEffect).AssemblyQualifiedName + "'", diagnostic);
            Assert.Contains("trigger='OnPrayerUse'", diagnostic);
            Assert.Contains("EffectTime", diagnostic);
            Assert.Contains("finite", diagnostic);
            Assert.Contains("strictly greater than zero", diagnostic);
            Assert.Contains("factory result was discarded", diagnostic);

            Register("PR01", () =>
            {
                calls++;
                return accepted;
            });
            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(2, calls);
            Assert.Same(accepted, Assert.Single(_runtime.Hosts).Effect);
            Assert.Equal(new[] { "Initialize" }, accepted.Lifecycle);
            Assert.Equal(2, accepted.EffectTimeReads);
            Assert.Equal(2, accepted.UsePrayerDurationModifierReads);
        }

        [Fact]
        public void ThrowingEffectTimeGetterRejectsFailSoftWithDiagnosticAndDoesNotReserveTheKey()
        {
            var rejected = new RecordingPrayerUseEffect
            {
                EffectTimeFailure = new InvalidOperationException("author EffectTime getter boom"),
            };
            var accepted = new RecordingPrayerUseEffect { EffectTimeValue = 4f };
            int calls = 0;

            Register<RecordingPrayerUseEffect>("PR01", () =>
            {
                calls++;
                return rejected;
            });

            Assert.Equal(1, calls);
            Assert.Equal(1, rejected.EffectTimeReads);
            Assert.Equal(0, rejected.UsePrayerDurationModifierReads);
            Assert.Empty(rejected.Lifecycle);
            Assert.Empty(_runtime.Hosts);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("trigger='OnPrayerUse'", diagnostic);
            Assert.Contains("EffectTime", diagnostic);
            Assert.Contains("InvalidOperationException", diagnostic);
            Assert.Contains("author EffectTime getter boom", diagnostic);
            Assert.Contains("factory result was discarded", diagnostic);

            Register("PR01", () =>
            {
                calls++;
                return accepted;
            });
            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(2, calls);
            Assert.Same(accepted, Assert.Single(_runtime.Hosts).Effect);
            Assert.Equal(new[] { "Initialize" }, accepted.Lifecycle);
        }

        [Fact]
        public void ThrowingDurationModifierGetterRejectsFailSoftWithDiagnosticAndDoesNotReserveTheKey()
        {
            var rejected = new RecordingPrayerUseEffect
            {
                EffectTimeValue = 3f,
                UsePrayerDurationModifierFailure = new ArgumentException("author duration modifier getter boom"),
            };
            var accepted = new RecordingPrayerUseEffect { EffectTimeValue = 4f };
            int calls = 0;

            Register<RecordingPrayerUseEffect>("PR01", () =>
            {
                calls++;
                return rejected;
            });

            Assert.Equal(1, calls);
            Assert.Equal(1, rejected.EffectTimeReads);
            Assert.Equal(1, rejected.UsePrayerDurationModifierReads);
            Assert.Empty(rejected.Lifecycle);
            Assert.Empty(_runtime.Hosts);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("trigger='OnPrayerUse'", diagnostic);
            Assert.Contains("UsePrayerDurationModifier", diagnostic);
            Assert.Contains("ArgumentException", diagnostic);
            Assert.Contains("author duration modifier getter boom", diagnostic);
            Assert.Contains("factory result was discarded", diagnostic);

            Register("PR01", () =>
            {
                calls++;
                return accepted;
            });
            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(2, calls);
            Assert.Same(accepted, Assert.Single(_runtime.Hosts).Effect);
            Assert.Equal(new[] { "Initialize" }, accepted.Lifecycle);
        }

        [Fact]
        public void DifferentPrayerUseDeclarationsAreAdditiveWithIndependentBaselinesAndHosts()
        {
            var first = new RecordingPrayerUseEffect { EffectTimeValue = 1.25f, UsePrayerDurationModifierValue = true };
            var second = new SecondRecordingPrayerUseEffect { EffectTimeValue = 3.5f, UsePrayerDurationModifierValue = false };

            Register("PR01", () => first);
            Register("PR01", () => second);
            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Empty(_diagnostics);
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost firstHost = Assert.Single(_runtime.Hosts, host => ReferenceEquals(host.Effect, first));
            FakeVanillaItemEffectHost secondHost = Assert.Single(_runtime.Hosts, host => ReferenceEquals(host.Effect, second));
            Assert.NotSame(firstHost, secondHost);
            Assert.NotSame(firstHost.Registration, secondHost.Registration);
            Assert.Equal(typeof(RecordingPrayerUseEffect), firstHost.Registration.DeclaredType);
            Assert.Equal(typeof(SecondRecordingPrayerUseEffect), secondHost.Registration.DeclaredType);
            Assert.Equal(1.25f, firstHost.Registration.MetadataBaseline.EffectTime);
            Assert.True(firstHost.Registration.MetadataBaseline.UsePrayerDurationModifier);
            Assert.Equal(3.5f, secondHost.Registration.MetadataBaseline.EffectTime);
            Assert.False(secondHost.Registration.MetadataBaseline.UsePrayerDurationModifier);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            Assert.Equal(new[] { "Initialize" }, second.Lifecycle);
            Assert.Equal(2, first.EffectTimeReads);
            Assert.Equal(2, first.UsePrayerDurationModifierReads);
            Assert.Equal(2, second.EffectTimeReads);
            Assert.Equal(2, second.UsePrayerDurationModifierReads);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(firstHost));
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(secondHost));
        }

        [Fact]
        public void DuplicatePrayerUseRegistrationIsRejectedBeforeTheSecondFactoryWithItsActualTrigger()
        {
            var first = new RecordingPrayerUseEffect();
            var second = new RecordingPrayerUseEffect();
            int firstCalls = 0;
            int secondCalls = 0;

            Register("PR01", () =>
            {
                firstCalls++;
                return first;
            });
            Register("PR01", () =>
            {
                secondCalls++;
                return second;
            });

            Assert.Equal(1, firstCalls);
            Assert.Equal(0, secondCalls);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("trigger='OnPrayerUse'", diagnostic);
            Assert.Contains("duplicate registration", diagnostic);
            Assert.Contains("factory was not called", diagnostic);
            Assert.Equal(0, second.EffectTimeReads);
            Assert.Equal(0, second.UsePrayerDurationModifierReads);
        }

        [Theory]
        [InlineData(1.25f, true)]
        [InlineData(4.75f, false)]
        public void HostMappingConfiguresOnUseWithValidatedDurationAndForwardsTheModifierFlag(
            float effectTime,
            bool usePrayerDurationModifier)
        {
            var author = new RecordingPrayerUseEffect
            {
                EffectTimeValue = effectTime,
                UsePrayerDurationModifierValue = usePrayerDurationModifier,
            };

            Register("PR01", () => author);
            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            ObjectEffectValues? mapped = host.PrayerUseConfiguration;
            Assert.NotNull(mapped);
            Assert.Equal(ObjectEffect.EffectType.OnUse, mapped!.effectType);
            Assert.True(mapped.limitTime);
            Assert.Equal(effectTime, mapped.effectTime);
            Assert.True(mapped.onlyWhenUsingPrayer);
            Assert.True(mapped.useWhenCastingPrayer);
            Assert.Equal(usePrayerDurationModifier, mapped.usePrayerDurationAddition);
            Assert.Equal(ObjectEffect.EffectType.OnUse, host.EffectType);
            Assert.True(host.LimitTime);
            Assert.Equal(effectTime, host.EffectTime);
            // Deterministic getters return the same values to Stats validation and to the host's reread.
            Assert.Equal(2, author.EffectTimeReads);
            Assert.Equal(2, author.UsePrayerDurationModifierReads);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(host));
            Assert.True(TrackedEffectHostRegistry<FakeItemComponent>.IsTracked(host));
        }

        [Fact]
        public void StatsValidatesOnceAndItemsRereadsDifferentValuesOnlyForItsOwnHostMapping()
        {
            var author = new RecordingPrayerUseEffect
            {
                EffectTimeValue = 1.5f,
                UsePrayerDurationModifierValue = false,
                SecondEffectTimeValue = 6.25f,
                SecondUsePrayerDurationModifierValue = true,
            };

            Register("PR01", () => author);

            Assert.Empty(_diagnostics);
            Assert.Equal(1, author.EffectTimeReads);
            Assert.Equal(1, author.UsePrayerDurationModifierReads);
            Assert.Empty(author.Lifecycle);

            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Empty(_diagnostics);
            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            VanillaItemEffectMetadataBaseline baseline = host.Registration.MetadataBaseline;
            Assert.Equal(1.5f, baseline.EffectTime);
            Assert.False(baseline.UsePrayerDurationModifier);
            Assert.Equal(2, author.EffectTimeReads);
            Assert.Equal(2, author.UsePrayerDurationModifierReads);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);

            // The pinned Items base maps its own second read; Stats' accepted baseline is unchanged.
            ObjectEffectValues mapped = host.PrayerUseConfiguration!;
            Assert.Equal(ObjectEffect.EffectType.OnUse, mapped.effectType);
            Assert.True(mapped.limitTime);
            Assert.Equal(6.25f, mapped.effectTime);
            Assert.True(mapped.onlyWhenUsingPrayer);
            Assert.True(mapped.useWhenCastingPrayer);
            Assert.True(mapped.usePrayerDurationAddition);
            Assert.Equal(ObjectEffect.EffectType.OnUse, host.EffectType);
            Assert.True(host.LimitTime);
            Assert.Equal(6.25f, host.EffectTime);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ItemsHostRereadFailureRetiresTheNewHostWithoutAuthorInitialize(bool effectTimeFails)
        {
            var author = new RecordingPrayerUseEffect
            {
                EffectTimeValue = 2.5f,
                UsePrayerDurationModifierValue = true,
                SecondEffectTimeValue = effectTimeFails ? null : 5.5f,
                SecondUsePrayerDurationModifierValue = effectTimeFails ? (bool?)null : false,
                SecondEffectTimeFailure = effectTimeFails
                    ? new InvalidOperationException("Items mapping EffectTime reread boom")
                    : null,
                SecondUsePrayerDurationModifierFailure = effectTimeFails
                    ? null
                    : new ArgumentException("Items mapping modifier reread boom"),
            };

            Register("PR01", () => author);

            Assert.Empty(_diagnostics);
            Assert.Equal(1, author.EffectTimeReads);
            Assert.Equal(1, author.UsePrayerDurationModifierReads);

            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            // Registration remains accepted; only this host's Items SetEffect failed and was retired.
            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            Assert.False(host.Initialized);
            Assert.Empty(host.Operations);
            Assert.Empty(author.Lifecycle);
            Assert.Equal(2, author.EffectTimeReads);
            Assert.Equal(effectTimeFails ? 1 : 2, author.UsePrayerDurationModifierReads);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsPendingDestruction(host));
            Assert.True(TrackedEffectHostRegistry<FakeItemComponent>.IsPendingDestruction(host));
            Assert.DoesNotContain("items-host:Initialize:PR01", _runtime.Events);
            Assert.Contains("items-host:SetEffectThrew:PR01", _runtime.Events);
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("trigger='OnPrayerUse'", diagnostic);
            Assert.Contains(effectTimeFails ? "InvalidOperationException" : "ArgumentException", diagnostic);
            Assert.Contains(
                effectTimeFails ? "Items mapping EffectTime reread boom" : "Items mapping modifier reread boom",
                diagnostic);
            Assert.Contains("host was retired", diagnostic);

            // Partial mapping follows Items' assignment order and occurs before author Initialize.
            ObjectEffectValues mapped = host.PrayerUseConfiguration!;
            Assert.Equal(ObjectEffect.EffectType.OnUse, mapped.effectType);
            Assert.True(mapped.limitTime);
            Assert.Equal(ObjectEffect.EffectType.OnUse, host.EffectType);
            Assert.True(host.LimitTime);
            if (effectTimeFails)
            {
                Assert.Equal(0f, host.EffectTime);
                // Items never reached these assignments, so the plain-data fields remain unset.
                Assert.Null(mapped.effectTime);
                Assert.Null(mapped.onlyWhenUsingPrayer);
                Assert.Null(mapped.usePrayerDurationAddition);
                Assert.Null(mapped.useWhenCastingPrayer);
            }
            else
            {
                Assert.Equal(5.5f, host.EffectTime);
                Assert.Equal(5.5f, mapped.effectTime);
                Assert.True(mapped.onlyWhenUsingPrayer);
                Assert.Null(mapped.usePrayerDurationAddition);
                Assert.Null(mapped.useWhenCastingPrayer);
            }
        }

        [Fact]
        public void ItemsHostAuthorInitializeFailureRetiresTheNewHostAfterItemsMapping()
        {
            var author = new RecordingPrayerUseEffect
            {
                EffectTimeValue = 3.25f,
                UsePrayerDurationModifierValue = true,
                InitializeFailure = new InvalidOperationException("author Initialize boom after Items mapping"),
            };

            Register("PR01", () => author);
            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            FakeVanillaItemEffectHost host = Assert.Single(_runtime.Hosts);
            // Items' SetEffect had fully configured the host and invoked author Initialize before throwing.
            Assert.True(host.Initialized);
            Assert.Equal(new[] { "Initialize" }, host.Operations);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.Equal(2, author.EffectTimeReads);
            Assert.Equal(2, author.UsePrayerDurationModifierReads);
            ObjectEffectValues mapped = host.PrayerUseConfiguration!;
            Assert.Equal(ObjectEffect.EffectType.OnUse, mapped.effectType);
            Assert.True(mapped.limitTime);
            Assert.Equal(3.25f, mapped.effectTime);
            Assert.True(mapped.onlyWhenUsingPrayer);
            Assert.True(mapped.useWhenCastingPrayer);
            Assert.True(mapped.usePrayerDurationAddition);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsPendingDestruction(host));
            Assert.True(TrackedEffectHostRegistry<FakeItemComponent>.IsPendingDestruction(host));
            string diagnostic = Assert.Single(_diagnostics);
            Assert.Contains("trigger='OnPrayerUse'", diagnostic);
            Assert.Contains("InvalidOperationException", diagnostic);
            Assert.Contains("author Initialize boom after Items mapping", diagnostic);
            Assert.Contains("host was retired", diagnostic);
        }

        [Fact]
        public void LaterMatchingPrayerInstanceUsesAFreshFactoryCallAndReproducesTheRetainedBaseline()
        {
            var first = new RecordingPrayerUseEffect { EffectTimeValue = 3.25f, UsePrayerDurationModifierValue = true };
            var second = new RecordingPrayerUseEffect { EffectTimeValue = 3.25f, UsePrayerDurationModifierValue = true };
            int calls = 0;
            Register<RecordingPrayerUseEffect>("PR01", () =>
            {
                calls++;
                return calls == 1 ? first : second;
            });
            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            FakeVanillaItemEffectHost original = Assert.Single(_runtime.Hosts);
            VanillaItemEffectMetadataBaseline baseline = original.Registration.MetadataBaseline;
            Assert.Same(first, original.Effect);
            Assert.Equal(new[] { "Initialize" }, first.Lifecycle);
            original.DestroyByUnity();
            Assert.Equal(new[] { "Initialize", "Dispose" }, first.Lifecycle);

            FakeVanillaItem rebuiltTarget = _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Empty(_diagnostics);
            Assert.Equal(2, calls);
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost remounted = _runtime.Hosts[1];
            Assert.NotSame(original, remounted);
            Assert.NotSame(first, remounted.Effect);
            Assert.Same(second, remounted.Effect);
            Assert.Same(rebuiltTarget, remounted.Target);
            Assert.Same(original.Registration, remounted.Registration);
            Assert.Same(baseline, remounted.Registration.MetadataBaseline);
            Assert.Equal(3.25f, baseline.EffectTime);
            Assert.True(baseline.UsePrayerDurationModifier);
            Assert.Equal(new[] { "Initialize" }, second.Lifecycle);
            Assert.Equal(new[] { "Initialize", "Dispose" }, first.Lifecycle);
            Assert.Equal(2, first.EffectTimeReads);
            Assert.Equal(2, first.UsePrayerDurationModifierReads);
            Assert.Equal(2, second.EffectTimeReads);
            Assert.Equal(2, second.UsePrayerDurationModifierReads);
            Assert.Equal(3.25f, remounted.PrayerUseConfiguration!.effectTime);
            Assert.True(remounted.PrayerUseConfiguration.usePrayerDurationAddition);
        }

        [Fact]
        public void RemountMetadataMismatchRejectsOnlyThatMountAndKeepsTheAcceptedRegistrationForRebuilds()
        {
            var first = new RecordingPrayerUseEffect { EffectTimeValue = 2.5f, UsePrayerDurationModifierValue = true };
            var wrongTime = new RecordingPrayerUseEffect { EffectTimeValue = 3f, UsePrayerDurationModifierValue = true };
            var wrongFlag = new RecordingPrayerUseEffect { EffectTimeValue = 2.5f, UsePrayerDurationModifierValue = false };
            var invalidTime = new RecordingPrayerUseEffect { EffectTimeValue = float.NaN, UsePrayerDurationModifierValue = true };
            var throwingTime = new RecordingPrayerUseEffect
            {
                EffectTimeFailure = new InvalidOperationException("later EffectTime getter boom"),
            };
            var acceptedLater = new RecordingPrayerUseEffect { EffectTimeValue = 2.5f, UsePrayerDurationModifierValue = true };
            RecordingPrayerUseEffect[] attempts = [first, wrongTime, wrongFlag, invalidTime, throwingTime, acceptedLater];
            int calls = 0;
            Register<RecordingPrayerUseEffect>("PR01", () => attempts[calls++]);
            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            FakeVanillaItemEffectHost original = Assert.Single(_runtime.Hosts);
            VanillaItemEffectMetadataBaseline baseline = original.Registration.MetadataBaseline;
            original.DestroyByUnity();

            // Each rejected rebuild is diagnosed independently and leaves the accepted metadata untouched.
            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            Assert.Equal(2, calls);
            Assert.Single(_runtime.Hosts);
            Assert.Equal(1, wrongTime.EffectTimeReads);
            Assert.Equal(1, wrongTime.UsePrayerDurationModifierReads);
            Assert.Empty(wrongTime.Lifecycle);
            string timeDiagnostic = Assert.Single(_diagnostics);
            Assert.Contains("owner='mod.author'", timeDiagnostic);
            Assert.Contains("itemId='PR01'", timeDiagnostic);
            Assert.Contains("declaredType='" + typeof(RecordingPrayerUseEffect).AssemblyQualifiedName + "'", timeDiagnostic);
            Assert.Contains("trigger='OnPrayerUse'", timeDiagnostic);
            Assert.Contains("did not reproduce the accepted baseline", timeDiagnostic);
            Assert.Contains("EffectTime expected '2.5'", timeDiagnostic);
            Assert.Contains("got '3'", timeDiagnostic);
            Assert.Same(baseline, original.Registration.MetadataBaseline);

            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            Assert.Equal(3, calls);
            Assert.Single(_runtime.Hosts);
            Assert.Equal(1, wrongFlag.EffectTimeReads);
            Assert.Equal(1, wrongFlag.UsePrayerDurationModifierReads);
            Assert.Empty(wrongFlag.Lifecycle);
            string flagDiagnostic = _diagnostics[1];
            Assert.Contains("did not reproduce the accepted baseline", flagDiagnostic);
            Assert.Contains("UsePrayerDurationModifier expected 'True'", flagDiagnostic);
            Assert.Contains("got 'False'", flagDiagnostic);

            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            Assert.Equal(4, calls);
            Assert.Single(_runtime.Hosts);
            Assert.Equal(1, invalidTime.EffectTimeReads);
            Assert.Equal(1, invalidTime.UsePrayerDurationModifierReads);
            Assert.Empty(invalidTime.Lifecycle);
            string invalidDiagnostic = _diagnostics[2];
            Assert.Contains("EffectTime", invalidDiagnostic);
            Assert.Contains("finite", invalidDiagnostic);
            Assert.Contains("strictly greater than zero", invalidDiagnostic);
            Assert.Contains("NaN", invalidDiagnostic);

            _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            Assert.Equal(5, calls);
            Assert.Single(_runtime.Hosts);
            Assert.Equal(1, throwingTime.EffectTimeReads);
            Assert.Equal(0, throwingTime.UsePrayerDurationModifierReads);
            Assert.Empty(throwingTime.Lifecycle);
            string getterDiagnostic = _diagnostics[3];
            Assert.Contains("EffectTime", getterDiagnostic);
            Assert.Contains("InvalidOperationException", getterDiagnostic);
            Assert.Contains("later EffectTime getter boom", getterDiagnostic);
            Assert.Equal(2.5f, baseline.EffectTime);
            Assert.True(baseline.UsePrayerDurationModifier);

            FakeVanillaItem recoveredTarget = _runtime.InstallItem("PR01", VanillaItemFamily.Prayer);
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();

            Assert.Equal(6, calls);
            Assert.Equal(2, _runtime.Hosts.Count);
            FakeVanillaItemEffectHost recovered = _runtime.Hosts[1];
            Assert.Same(acceptedLater, recovered.Effect);
            Assert.Same(recoveredTarget, recovered.Target);
            Assert.Same(original.Registration, recovered.Registration);
            Assert.Same(baseline, recovered.Registration.MetadataBaseline);
            Assert.Equal(2, acceptedLater.EffectTimeReads);
            Assert.Equal(2, acceptedLater.UsePrayerDurationModifierReads);
            Assert.Equal(new[] { "Initialize" }, acceptedLater.Lifecycle);
            Assert.Equal(2.5f, recovered.PrayerUseConfiguration!.effectTime);
            Assert.True(recovered.PrayerUseConfiguration.usePrayerDurationAddition);
            Assert.Equal(4, _diagnostics.Count);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ProductionAdapterReadsTheRealProtectedGetterOverridesOnceThroughTheBoundItemsBridge(bool expectedFlag)
        {
            IVanillaItemEffectRuntimeHost adapter = new ItemsExtensionAdapter();
            var author = new RecordingPrayerUseEffect { EffectTimeValue = 1.75f, UsePrayerDurationModifierValue = expectedFlag };

            bool read = adapter.TryReadPrayerUseMetadata(
                author, out float effectTime, out bool usePrayerDurationModifier, out string diagnostic);

            Assert.True(read, diagnostic);
            Assert.Null(diagnostic);
            Assert.Equal(1.75f, effectTime);
            Assert.Equal(expectedFlag, usePrayerDurationModifier);
            Assert.Equal(1, author.EffectTimeReads);
            Assert.Equal(1, author.UsePrayerDurationModifierReads);
            Assert.Empty(author.Lifecycle);
        }

        [Fact]
        public void ProductionAdapterContainsThrowingProtectedGettersAndIdentifiesTheProperty()
        {
            IVanillaItemEffectRuntimeHost adapter = new ItemsExtensionAdapter();
            var timeFailure = new RecordingPrayerUseEffect
            {
                EffectTimeFailure = new InvalidOperationException("production EffectTime getter boom"),
            };
            var flagFailure = new RecordingPrayerUseEffect
            {
                EffectTimeValue = 2f,
                UsePrayerDurationModifierFailure = new ArgumentException("production flag getter boom"),
            };

            Assert.False(adapter.TryReadPrayerUseMetadata(
                timeFailure, out float time, out bool flag, out string timeDiagnostic));
            Assert.Equal(0f, time);
            Assert.False(flag);
            Assert.Equal(1, timeFailure.EffectTimeReads);
            Assert.Equal(0, timeFailure.UsePrayerDurationModifierReads);
            Assert.Contains("EffectTime", timeDiagnostic);
            Assert.Contains("InvalidOperationException", timeDiagnostic);
            Assert.Contains("production EffectTime getter boom", timeDiagnostic);
            Assert.Empty(timeFailure.Lifecycle);

            Assert.False(adapter.TryReadPrayerUseMetadata(
                flagFailure, out time, out flag, out string flagDiagnostic));
            Assert.Equal(0f, time);
            Assert.False(flag);
            Assert.Equal(1, flagFailure.EffectTimeReads);
            Assert.Equal(1, flagFailure.UsePrayerDurationModifierReads);
            Assert.Contains("UsePrayerDurationModifier", flagDiagnostic);
            Assert.Contains("ArgumentException", flagDiagnostic);
            Assert.Contains("production flag getter boom", flagDiagnostic);
            Assert.Empty(flagFailure.Lifecycle);
        }

        [Fact]
        public void ProductionAdapterRejectsNonPrayerObjectsWithoutTouchingAuthorLifecycle()
        {
            IVanillaItemEffectRuntimeHost adapter = new ItemsExtensionAdapter();
            var equip = new RecordingEquipEffect();

            Assert.False(adapter.TryReadPrayerUseMetadata(equip, out float time, out bool flag, out string diagnostic));

            Assert.Equal(0f, time);
            Assert.False(flag);
            Assert.Contains("ModItemEffectOnPrayerUse", diagnostic);
            Assert.Empty(equip.Lifecycle);
        }

        private static void Register<TEffect>(string itemId, Func<TEffect> factory)
        {
            VanillaItemEffectRegistry.Current.RegisterForOwner("mod.author", itemId, factory);
        }
    }
}
