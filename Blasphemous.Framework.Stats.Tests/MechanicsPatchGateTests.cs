using Blasphemous.Framework.Stats.Patches.MechanicsPatches;
using Newtonsoft.Json;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Checks the mechanics patch switches at the Harmony prefix entry points for the max-value and fall-death
    /// patches and at the switch helpers all three prefixes call. The static configuration is restored after
    /// every case so the cases do not leak into each other.
    /// </summary>
    /// <remarks>
    /// The max-value prefix is fully exercisable here because it only touches its <c>__result</c> reference.
    /// The enemy prefix is only exercisable on its switch-off path: with the switch on it reaches
    /// <c>if (!____enemyEntity)</c>, and <c>UnityEngine.Object</c>'s implicit bool conversion needs a Unity native
    /// object that this test host cannot create (<c>Enemy</c> is abstract and the host has no Unity runtime).
    /// The switch-on path of that patch therefore stays covered by the manual in-game check, not by this test.
    /// The fall-death prefix has no parameters and only reads the switch, so both of its outcomes are exercisable here.
    /// </remarks>
    public sealed class MechanicsPatchGateTests
    {
        private const float Sentinel = 42f;

        [Fact]
        public void UncapPrefixUncapsWhenConfigurationIsMissing()
        {
            Config? previousConfig = StatsFramework.Config;
            float result = Sentinel;
            try
            {
                StatsFramework.Config = null!;

                bool runOriginal = VariableAttribute_MaxValue_UncapMaxValue_Patch.Prefix(ref result);

                Assert.False(runOriginal);
                Assert.Equal(float.MaxValue, result);
            }
            finally
            {
                StatsFramework.Config = previousConfig!;
            }
        }

        [Fact]
        public void UncapPrefixUncapsWhenSwitchIsOn()
        {
            Config? previousConfig = StatsFramework.Config;
            float result = Sentinel;
            try
            {
                StatsFramework.Config = new Config { uncapMaxValue = true };

                bool runOriginal = VariableAttribute_MaxValue_UncapMaxValue_Patch.Prefix(ref result);

                Assert.False(runOriginal);
                Assert.Equal(float.MaxValue, result);
            }
            finally
            {
                StatsFramework.Config = previousConfig!;
            }
        }

        [Fact]
        public void UncapPrefixLeavesGetterResultWhenSwitchIsOff()
        {
            Config? previousConfig = StatsFramework.Config;
            float result = Sentinel;
            try
            {
                StatsFramework.Config = new Config { uncapMaxValue = false };

                bool runOriginal = VariableAttribute_MaxValue_UncapMaxValue_Patch.Prefix(ref result);

                Assert.True(runOriginal);
                Assert.Equal(Sentinel, result);
            }
            finally
            {
                StatsFramework.Config = previousConfig!;
            }
        }

        [Fact]
        public void EnemyPrefixSkipsPatchWhenSwitchIsOff()
        {
            Config? previousConfig = StatsFramework.Config;
            try
            {
                StatsFramework.Config = new Config { applyEnemyDamageReduction = false };

                // Returning true before any Unity access is the whole contract of the switch-off path.
                bool runOriginal = EnemyDamageArea_TakeDamageAmount_ApplyDamageReductionToEnemy_Patch.Prefix(default, default);

                Assert.True(runOriginal);
            }
            finally
            {
                StatsFramework.Config = previousConfig!;
            }
        }

        [Fact]
        public void BothSwitchesResolveToTrueWhenConfigurationIsMissing()
        {
            Config? previousConfig = StatsFramework.Config;
            try
            {
                StatsFramework.Config = null!;

                Assert.True(StatsFramework.UncapMaxValueEnabled);
                Assert.True(StatsFramework.ApplyEnemyDamageReductionEnabled);
            }
            finally
            {
                StatsFramework.Config = previousConfig!;
            }
        }

        [Fact]
        public void BothSwitchesFollowTheConfiguration()
        {
            Config? previousConfig = StatsFramework.Config;
            try
            {
                StatsFramework.Config = new Config { uncapMaxValue = false, applyEnemyDamageReduction = false };

                Assert.False(StatsFramework.UncapMaxValueEnabled);
                Assert.False(StatsFramework.ApplyEnemyDamageReductionEnabled);
            }
            finally
            {
                StatsFramework.Config = previousConfig!;
            }
        }

        [Fact]
        public void EmptyConfigurationDeserializesBothSwitchesToTrue()
        {
            Config config = JsonConvert.DeserializeObject<Config>("{}")!;

            Assert.NotNull(config);
            Assert.True(config.uncapMaxValue);
            Assert.True(config.applyEnemyDamageReduction);
        }

        [Fact]
        public void FallDeathSwitchResolvesToTrueWhenConfigurationIsMissing()
        {
            Config? previousConfig = StatsFramework.Config;
            try
            {
                StatsFramework.Config = null!;

                Assert.True(StatsFramework.DisableFallDeathProtectionEnabled);
            }
            finally
            {
                StatsFramework.Config = previousConfig!;
            }
        }

        [Fact]
        public void FallDeathPrefixSkipsOriginalWhenConfigurationIsMissing()
        {
            Config? previousConfig = StatsFramework.Config;
            try
            {
                StatsFramework.Config = null!;

                bool runOriginal = FreeFallSensor_KillPlayer_DisableFallDeathProtection_Patch.Prefix();

                Assert.False(runOriginal);
            }
            finally
            {
                StatsFramework.Config = previousConfig!;
            }
        }

        [Fact]
        public void FallDeathPrefixSkipsOriginalWhenSwitchIsOn()
        {
            Config? previousConfig = StatsFramework.Config;
            try
            {
                StatsFramework.Config = new Config { disableFallDeathProtection = true };

                Assert.True(StatsFramework.DisableFallDeathProtectionEnabled);
                bool runOriginal = FreeFallSensor_KillPlayer_DisableFallDeathProtection_Patch.Prefix();

                Assert.False(runOriginal);
            }
            finally
            {
                StatsFramework.Config = previousConfig!;
            }
        }

        [Fact]
        public void FallDeathPrefixRunsOriginalWhenSwitchIsOff()
        {
            Config? previousConfig = StatsFramework.Config;
            try
            {
                StatsFramework.Config = new Config { disableFallDeathProtection = false };

                Assert.False(StatsFramework.DisableFallDeathProtectionEnabled);
                bool runOriginal = FreeFallSensor_KillPlayer_DisableFallDeathProtection_Patch.Prefix();

                Assert.True(runOriginal);
            }
            finally
            {
                StatsFramework.Config = previousConfig!;
            }
        }

        [Fact]
        public void FallDeathSwitchDefaultsToTrueWhenDeserializingEmptyConfiguration()
        {
            Config config = JsonConvert.DeserializeObject<Config>("{}")!;

            Assert.NotNull(config);
            Assert.True(config.disableFallDeathProtection);
        }

        [Fact]
        public void FallDeathSwitchDefaultsToTrueWhenDeserializingLegacyConfiguration()
        {
            Config config = JsonConvert.DeserializeObject<Config>("{\"uncapMaxValue\":false,\"applyEnemyDamageReduction\":false}")!;

            Assert.NotNull(config);
            Assert.False(config.uncapMaxValue);
            Assert.False(config.applyEnemyDamageReduction);
            Assert.True(config.disableFallDeathProtection);
        }
    }
}
