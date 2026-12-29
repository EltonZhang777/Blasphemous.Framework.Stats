using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Pure gate arithmetic for PR04, PR201 and PR202: no published override preserves vanilla,
    /// supplied values are meaningful, and the PR201/PR202 predicates never decide unrelated
    /// native guards.
    /// </summary>
    public sealed class PrayerRuntimeGatesTests
    {
        [Fact]
        public void AbsentOverrideDoesNotSupplyACoefficient()
        {
            Assert.False(PrayerRuntimeGates.TryResolvePR04EquippedSwordDrain(null, out float coefficient));
            Assert.Equal(0f, coefficient);
        }

        [Fact]
        public void ExplicitZeroOverrideIsSupplied()
        {
            Assert.True(PrayerRuntimeGates.TryResolvePR04EquippedSwordDrain(0f, out float coefficient));
            Assert.Equal(0f, coefficient);
        }

        [Theory]
        [InlineData(0.25f)]
        [InlineData(1f)]
        [InlineData(12.5f)]
        public void PositiveOverrideIsSuppliedWithoutABalanceUpperBound(float value)
        {
            Assert.True(PrayerRuntimeGates.IsValidPR04EquippedSwordDrain(value));
            Assert.True(PrayerRuntimeGates.TryResolvePR04EquippedSwordDrain(value, out float coefficient));
            Assert.Equal(value, coefficient);
        }

        [Fact]
        public void ZeroAndNegativeValuesFollowTheFiniteNonNegativeInvariant()
        {
            Assert.True(PrayerRuntimeGates.IsValidPR04EquippedSwordDrain(0f));
            Assert.False(PrayerRuntimeGates.IsValidPR04EquippedSwordDrain(-0.001f));
            Assert.False(PrayerRuntimeGates.IsValidPR04EquippedSwordDrain(float.NaN));
            Assert.False(PrayerRuntimeGates.IsValidPR04EquippedSwordDrain(float.PositiveInfinity));
            Assert.False(PrayerRuntimeGates.IsValidPR04EquippedSwordDrain(float.NegativeInfinity));
        }

        [Theory]
        [InlineData(true, null, true)]
        [InlineData(true, true, true)]
        [InlineData(true, false, false)]
        [InlineData(false, null, false)]
        [InlineData(false, true, false)]
        [InlineData(false, false, false)]
        public void PR202EquippedOperandIsOmittedOrTrueForVanillaAndFalseOnlyWhenDisabled(
            bool nativeEquipped,
            bool? publishedOverride,
            bool expectedEquipped)
        {
            Assert.Equal(
                expectedEquipped,
                PrayerRuntimeGates.ResolvePR202EquippedForGrab(nativeEquipped, publishedOverride));
        }

        [Theory]
        [InlineData(true, true, null, true)]
        [InlineData(true, true, true, true)]
        [InlineData(true, true, false, false)]
        [InlineData(true, false, null, false)]
        [InlineData(true, false, true, false)]
        [InlineData(true, false, false, false)]
        [InlineData(false, true, null, false)]
        [InlineData(false, true, true, false)]
        [InlineData(false, true, false, false)]
        public void PR202GrabSuppressionNeedsNativeEquippedCastingAndAPublishedOverrideOtherThanFalse(
            bool nativeEquipped,
            bool nativeUsingAbility,
            bool? publishedOverride,
            bool expectedSuppression)
        {
            Assert.Equal(
                expectedSuppression,
                PrayerRuntimeGates.ShouldSuppressPR202Grab(
                    nativeEquipped,
                    nativeUsingAbility,
                    publishedOverride));
        }

        [Fact]
        public void PR202GateLeavesNativeOverlapAndInvulnerabilityGuardsAuthoritative()
        {
            bool?[] overrides = { null, true, false };
            foreach (bool nativeEquipped in new[] { false, true })
            {
                foreach (bool nativeUsingAbility in new[] { false, true })
                {
                    foreach (bool? publishedOverride in overrides)
                    {
                        bool suppressed = PrayerRuntimeGates.ShouldSuppressPR202Grab(
                            nativeEquipped,
                            nativeUsingAbility,
                            publishedOverride);
                        Assert.Equal(
                            nativeEquipped && nativeUsingAbility && publishedOverride != false,
                            suppressed);

                        // Native branch: overlap && !Invulnerable && !suppressed-grab-clause.
                        Assert.False(NativeGrabSucceeds(
                            overlap: false,
                            invulnerable: false,
                            nativeEquipped,
                            nativeUsingAbility,
                            publishedOverride));
                        Assert.False(NativeGrabSucceeds(
                            overlap: true,
                            invulnerable: true,
                            nativeEquipped,
                            nativeUsingAbility,
                            publishedOverride));
                        Assert.Equal(
                            !suppressed,
                            NativeGrabSucceeds(
                                overlap: true,
                                invulnerable: false,
                                nativeEquipped,
                                nativeUsingAbility,
                                publishedOverride));
                    }
                }
            }
        }

        [Theory]
        [InlineData(true, null, true)]
        [InlineData(true, true, true)]
        [InlineData(true, false, true)]
        [InlineData(false, null, false)]
        [InlineData(false, true, false)]
        [InlineData(false, false, true)]
        public void PR201EquippedOperandIsOmittedOrTrueForVanillaAndTreatedAsEquippedWhenDisabled(
            bool nativeEquipped,
            bool? publishedOverride,
            bool expectedEquipped)
        {
            Assert.Equal(
                expectedEquipped,
                PrayerRuntimeGates.ResolvePR201EquippedForUnequipCheck(nativeEquipped, publishedOverride));
        }

        [Theory]
        [InlineData(true, null, false)]
        [InlineData(true, true, false)]
        [InlineData(true, false, false)]
        [InlineData(false, null, true)]
        [InlineData(false, true, true)]
        [InlineData(false, false, false)]
        public void PR201UnequipDisposalFollowsNativeEquippedForOmissionAndTrueAndOnlyFalseSuppressesIt(
            bool nativeEquipped,
            bool? publishedOverride,
            bool expectedDisposal)
        {
            Assert.Equal(
                expectedDisposal,
                PrayerRuntimeGates.ShouldDisposePR201PortalOnUnequipCheck(nativeEquipped, publishedOverride));
        }

        private static bool NativeGrabSucceeds(
            bool overlap,
            bool invulnerable,
            bool nativeEquipped,
            bool nativeUsingAbility,
            bool? publishedOverride)
        {
            return overlap
                && !invulnerable
                && !PrayerRuntimeGates.ShouldSuppressPR202Grab(
                    nativeEquipped,
                    nativeUsingAbility,
                    publishedOverride);
        }
    }
}
