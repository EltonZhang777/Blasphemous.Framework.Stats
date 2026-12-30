using Blasphemous.Framework.Stats.Patches;
using Blasphemous.Framework.Stats.Patches.ItemPatches;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Gameplay.GameControllers.Enemies.BellGhost;
using Gameplay.GameControllers.Entities;
using HarmonyLib;
using System.Runtime.Serialization;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Exercises the production PR14 hit composition against the just-created native weapon hit.
    /// The native baseline is represented by a real <see cref="Hit"/> stored in the native
    /// <c>weaponHit</c> field; no Unity scene or native method execution is claimed here.
    /// </summary>
    public sealed class PR14EffectiveHitTests
    {
        private const string Pr14 = "PR14";
        private const float GameStrength = 1f;

        [Fact]
        public void RawOnlyEffectiveHitPreservesNativeUnavoidableAndAppliesScaledDamage()
        {
            PrayerHitSpec spec = ResolveRawOnly(18);
            ProjectileWeapon weapon = NativeWeapon(new Hit
            {
                Unnavoidable = true,
                Unparriable = true,
                DamageAmount = 18f,
                Force = 7f,
            });
            float? finalDamage = spec.PR14.ResolveFinalDamage(GameStrength, 2.5f);
            Assert.Equal(45f, finalDamage);

            Hit effective = PR14OrbHitComposition.CreateEffectiveHit(weapon, spec.PR14, finalDamage);

            Assert.True(effective.Unnavoidable);
            Assert.True(effective.Unparriable);
            Assert.Equal(7f, effective.Force);
            Assert.Equal(45f, effective.DamageAmount);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void RawOnlyEffectiveHitUsesTunedUnavoidabilityFromTheSpawnedPr14Orb(bool unavoidable)
        {
            var runtime = new FakePrayerRuntimeHost();
            var target = new FakeItemTarget(Pr14, isPrayer: true);
            var port = new PrayerRuntimeStatePort(runtime);
            FakePR14Projectile orb = runtime.InstallPR14Projectile();
            Assert.True(orb.Unavoidable);
            Assert.True(port.Acquire(
                new object(),
                target,
                Pr14,
                new PrayerRuntimeTuning
                {
                    pr14 = new PR14PrayerRuntimeTuning { unavoidable = unavoidable },
                }).Published);

            port.BeginPR14ProjectileSpawn();
            try
            {
                Assert.True(port.SynchronizePR14ProjectileOnReuse(orb));
                orb.ResetNativeVelocity(16f);
                Assert.True(port.SynchronizePR14ProjectileSpeedOnInit(orb));
            }
            finally
            {
                port.EndPR14ProjectileSpawn();
            }

            Assert.Equal(unavoidable, orb.Unavoidable);
            PrayerHitSpec spec = ResolveRawOnly(18);
            // Native OnObjectReuse builds weaponHit from the effective weapon input after the prefix.
            ProjectileWeapon weapon = NativeWeapon(new Hit
            {
                Unnavoidable = orb.Unavoidable,
                Unparriable = true,
                DamageAmount = 18f,
            });

            Hit effective = PR14OrbHitComposition.CreateEffectiveHit(
                weapon,
                spec.PR14,
                spec.PR14.ResolveFinalDamage(GameStrength, 2.5f));

            Assert.Equal(unavoidable, effective.Unnavoidable);
            Assert.True(effective.Unparriable);
            Assert.Equal(45f, effective.DamageAmount);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ExplicitHitDataUnavoidabilityOverridesTheNativeBaselineAndKeepsExplicitDamage(
            bool explicitUnavoidable)
        {
            bool nativeBaseline = !explicitUnavoidable;
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentCrawlerOrbsEffectValues
                {
                    rawDamage = 100,
                    hitData = new HitPatchData
                    {
                        basePrayerDamage = 70f,
                        prayerBonusEfficiency = 1f,
                        hitValues = new HitValues { unavoidable = explicitUnavoidable },
                    },
                },
            });
            ProjectileWeapon weapon = NativeWeapon(new Hit
            {
                Unnavoidable = nativeBaseline,
                Unparriable = true,
                DamageAmount = 18f,
            });

            Hit effective = PR14OrbHitComposition.CreateEffectiveHit(
                weapon,
                spec.PR14,
                spec.PR14.ResolveFinalDamage(GameStrength, 2.5f));

            Assert.Equal(explicitUnavoidable, effective.Unnavoidable);
            Assert.True(effective.Unparriable);
            Assert.Equal(175f, effective.DamageAmount);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ExplicitHitDataWithoutUnavoidabilityRetainsTheNativeBaseline(bool nativeBaseline)
        {
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentCrawlerOrbsEffectValues
                {
                    rawDamage = 100,
                    hitData = new HitPatchData
                    {
                        basePrayerDamage = 70f,
                        prayerBonusEfficiency = 1f,
                        hitValues = new HitValues(),
                    },
                },
            });
            ProjectileWeapon weapon = NativeWeapon(new Hit
            {
                Unnavoidable = nativeBaseline,
                DamageAmount = 18f,
            });

            Hit effective = PR14OrbHitComposition.CreateEffectiveHit(
                weapon,
                spec.PR14,
                spec.PR14.ResolveFinalDamage(GameStrength, 2.5f));

            Assert.Equal(nativeBaseline, effective.Unnavoidable);
            Assert.Equal(175f, effective.DamageAmount);
        }

        [Fact]
        public void ExplicitHitDataMultiplierAndZeroRetainTheirDamagePrecedenceOnTheNativeHit()
        {
            PrayerHitSpec multiplierSpec = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentCrawlerOrbsEffectValues
                {
                    rawDamage = 100,
                    hitData = new HitPatchData
                    {
                        basePrayerDamage = 70f,
                        prayerBonusEfficiency = 0.5f,
                    },
                },
            });
            Hit multiplierHit = PR14OrbHitComposition.CreateEffectiveHit(
                NativeWeapon(new Hit { Unnavoidable = true, DamageAmount = 18f }),
                multiplierSpec.PR14,
                multiplierSpec.PR14.ResolveFinalDamage(GameStrength, 3f));
            Assert.True(multiplierHit.Unnavoidable);
            Assert.Equal(140f, multiplierHit.DamageAmount);

            PrayerHitSpec zeroSpec = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentCrawlerOrbsEffectValues
                {
                    rawDamage = 100,
                    hitData = new HitPatchData
                    {
                        basePrayerDamage = 0f,
                        prayerBonusEfficiency = 1f,
                        hitValues = new HitValues { unavoidable = false },
                    },
                },
            });
            Hit zeroHit = PR14OrbHitComposition.CreateEffectiveHit(
                NativeWeapon(new Hit { Unnavoidable = true, DamageAmount = 18f }),
                zeroSpec.PR14,
                zeroSpec.PR14.ResolveFinalDamage(GameStrength, 2.5f));
            Assert.False(zeroHit.Unnavoidable);
            Assert.Equal(0f, zeroHit.DamageAmount);
        }

        private static PrayerHitSpec ResolveRawOnly(int rawDamage)
        {
            return PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentCrawlerOrbsEffectValues { rawDamage = rawDamage },
            });
        }

        private static ProjectileWeapon NativeWeapon(Hit nativeWeaponHit)
        {
            var weapon = (ProjectileWeapon)FormatterServices.GetUninitializedObject(typeof(ProjectileWeapon));
            Traverse.Create(weapon).Field("weaponHit").SetValue(nativeWeaponHit);
            return weapon;
        }
    }
}
