using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Pure PR04 gate arithmetic: no published override means no supplied coefficient, while a
    /// published zero is a real supplied override.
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
    }
}
