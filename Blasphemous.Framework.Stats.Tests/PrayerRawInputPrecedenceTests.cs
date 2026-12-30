using Blasphemous.Framework.Stats.Patches;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using System;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers the shared raw Prayer-damage precedence contract. The existing three-argument
    /// overload tests pin efficiency to 1 for undamped `damage × PSM`, including direct helper
    /// calls on lower-seeded entries; explicit hit data masks raw input, and omitted raw input
    /// leaves legacy fallbacks unchanged. The route-efficiency overload is covered separately
    /// with its retained native seed (PR12's `0.5`), raw zero and explicit-hitData masking.
    /// The tests evaluate the production final-damage arithmetic with the Prayer strength
    /// multiplier supplied explicitly, because the game stat singletons are reference-only
    /// under the unit-test host.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class PrayerRawInputPrecedenceTests
    {
        private const float GameStrength = 1f;

        [Fact]
        public void RawOnlyBeamDamageDrivesNativeEquivalentPrayerStrengthScaling()
        {
            PenitentLightBeamEffectValues values = new() { rawDamage = 40 };
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[] { values });

            Assert.True(spec.PR03.IsActive());
            Assert.Equal(40f, spec.PR03.basePrayerDamage);
            Assert.Equal(1f, spec.PR03.prayerBonusEfficiency);
            Assert.Equal(100f, spec.PR03.ResolveFinalDamage(GameStrength, 2.5f));
        }

        [Fact]
        public void RawOnlyZeroBeamDamageIsAnExplicitScaledZero()
        {
            PenitentLightBeamEffectValues values = new() { rawDamage = 0 };
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[] { values });

            Assert.True(spec.PR03.IsActive());
            Assert.Equal(0f, spec.PR03.basePrayerDamage);
            float? finalDamage = spec.PR03.ResolveFinalDamage(GameStrength, 2.5f);
            Assert.True(finalDamage.HasValue);
            Assert.Equal(0f, finalDamage.GetValueOrDefault(-1f));
        }

        [Fact]
        public void ExplicitHitDataDamageWinsOverRawInput()
        {
            PenitentLightBeamEffectValues values = new()
            {
                rawDamage = 100,
                hitData = new HitPatchData
                {
                    basePrayerDamage = 70f,
                    prayerBonusEfficiency = 1f,
                },
            };
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[] { values });

            Assert.Equal(70f, spec.PR03.basePrayerDamage);
            Assert.Equal(1f, spec.PR03.prayerBonusEfficiency);
            Assert.Equal(210f, spec.PR03.ResolveFinalDamage(GameStrength, 3f));
        }

        [Fact]
        public void ExplicitHitDataMultiplierOverrideWinsOverRawInput()
        {
            PenitentLightBeamEffectValues values = new()
            {
                rawDamage = 100,
                hitData = new HitPatchData
                {
                    basePrayerDamage = 70f,
                    prayerBonusEfficiency = 0.5f,
                },
            };
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[] { values });

            // The explicit hit data keeps its established meaning: 70 * (1 + 0.5 * (3 - 1)).
            // Raw-only would have been 100 * 3 and raw with that efficiency 200.
            Assert.Equal(70f, spec.PR03.basePrayerDamage);
            Assert.Equal(0.5f, spec.PR03.prayerBonusEfficiency);
            Assert.Equal(140f, spec.PR03.ResolveFinalDamage(GameStrength, 3f));
        }

        [Fact]
        public void ExplicitHitDataMultiplierWithoutDamageStillMasksRawInput()
        {
            PenitentLightBeamEffectValues values = new()
            {
                rawDamage = 100,
                hitData = new HitPatchData { prayerBonusEfficiency = 0.5f },
            };
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[] { values });

            // Existing hit-data meaning with no supplied damage is a null final damage, so the
            // legacy route keeps the fresh prefab hit (40) instead of taking the raw input.
            Assert.Null(spec.PR03.basePrayerDamage);
            Assert.Equal(0.5f, spec.PR03.prayerBonusEfficiency);
            Assert.Null(spec.PR03.ResolveFinalDamage(GameStrength, 3f));
        }

        [Fact]
        public void ExplicitZeroHitDataDamageWinsOverRawInput()
        {
            PenitentLightBeamEffectValues values = new()
            {
                rawDamage = 100,
                hitData = new HitPatchData
                {
                    basePrayerDamage = 0f,
                    prayerBonusEfficiency = 1f,
                },
            };
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[] { values });

            Assert.Equal(0f, spec.PR03.basePrayerDamage);
            float? finalDamage = spec.PR03.ResolveFinalDamage(GameStrength, 2.5f);
            Assert.True(finalDamage.HasValue);
            Assert.Equal(0f, finalDamage.GetValueOrDefault(-1f));
        }

        [Fact]
        public void PreservingEfficiencyAppliesRawOnlyUnderTheSamePrecedenceDecision()
        {
            HitPatchData rawOnly = SeedEntry(0.35f);
            Assert.True(PrayerRawInputPrecedence.ApplyRawPrayerDamagePreservingEfficiency(
                rawOnly,
                90f,
                null));
            Assert.Equal(90f, rawOnly.basePrayerDamage);
            Assert.Equal(0.35f, rawOnly.prayerBonusEfficiency);
            // PR07 native-equivalent formula: 90 * (1 + 0.35 * (2 - 1)) = 121.5, not 90 * 2.
            Assert.Equal(121.5f, rawOnly.ResolveFinalDamage(GameStrength, 2f).GetValueOrDefault(float.NaN), 3);

            HitPatchData omitted = SeedEntry(0.35f);
            Assert.False(PrayerRawInputPrecedence.ApplyRawPrayerDamagePreservingEfficiency(
                omitted,
                null,
                null));
            Assert.Null(omitted.basePrayerDamage);
            Assert.Equal(0.35f, omitted.prayerBonusEfficiency);

            var explicitHitData = new HitPatchData { basePrayerDamage = 70f, prayerBonusEfficiency = 0.5f };
            HitPatchData masked = SeedEntry(0.35f);
            Assert.False(PrayerRawInputPrecedence.ApplyRawPrayerDamagePreservingEfficiency(
                masked,
                90f,
                explicitHitData));
            Assert.Null(masked.basePrayerDamage);
            Assert.Equal(0.35f, masked.prayerBonusEfficiency);

            // PR03's existing shared helper and behavior remain undamped: 40 * 2.5 = 100.
            HitPatchData pr03 = SeedEntry(1f);
            Assert.True(PrayerRawInputPrecedence.ApplyRawPrayerDamage(pr03, 40f, null));
            Assert.Equal(1f, pr03.prayerBonusEfficiency);
            Assert.Equal(100f, pr03.ResolveFinalDamage(GameStrength, 2.5f).GetValueOrDefault(float.NaN), 3);

            Assert.Throws<ArgumentNullException>(() =>
                PrayerRawInputPrecedence.ApplyRawPrayerDamagePreservingEfficiency(null!, 90f, null));
        }

        [Fact]
        public void NeitherInputLegacyActiveRouteKeepsUnscaledFreshPrefabDamage()
        {
            PenitentLightBeamEffectValues values = new() { penitentColorWhileCasting = "#112233FF" };
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[] { values });

            Assert.True(spec.PR03.IsActive());
            Assert.Null(spec.PR03.basePrayerDamage);
            Assert.Null(spec.PR03.ResolveFinalDamage(GameStrength, 2.5f));
            Assert.Equal(1f, spec.PR03.prayerBonusEfficiency);

            // The legacy route only overwrites the spawned hit when FinalDamage has a value.
            // With neither input that value stays null, so the fresh area prefab damage (40)
            // remains unscaled: 40 rather than raw/prefab * 2.5 = 100 or 110.
            const float freshPrefabDamage = 40f;
            float? legacyFinalDamage = spec.PR03.ResolveFinalDamage(GameStrength, 2.5f);
            float resultingDamage = legacyFinalDamage.HasValue
                ? legacyFinalDamage.Value
                : freshPrefabDamage;
            Assert.Equal(40f, resultingDamage);
        }

        [Fact]
        public void SharedContractDrivesUndampedScalingOnLaterHitRoutes()
        {
            HitPatchData pr07 = SeedEntry(0.35f);
            HitPatchData pr09 = SeedEntry(1f);
            HitPatchData pr12 = SeedEntry(0.5f);
            HitPatchData pr14 = SeedEntry(1f);

            Assert.True(PrayerRawInputPrecedence.ApplyRawPrayerDamage(pr07, 90f, null));
            Assert.True(PrayerRawInputPrecedence.ApplyRawPrayerDamage(pr09, 20f, null));
            Assert.True(PrayerRawInputPrecedence.ApplyRawPrayerDamage(pr12, 210f, null));
            Assert.True(PrayerRawInputPrecedence.ApplyRawPrayerDamage(pr14, 18f, null));

            // These assertions pin the existing three-argument helper's undamped raw × PSM
            // contract even on lower-seeded entries. They are not the integrated PR12 route:
            // since #173 PR12 uses the four-argument route-efficiency overload with 0.5, covered
            // below; PR07/PR09/PR14 remain unwired.
            Assert.Equal(180f, pr07.ResolveFinalDamage(GameStrength, 2f));
            Assert.Equal(40f, pr09.ResolveFinalDamage(GameStrength, 2f));
            Assert.Equal(420f, pr12.ResolveFinalDamage(GameStrength, 2f));
            Assert.Equal(36f, pr14.ResolveFinalDamage(GameStrength, 2f));
            Assert.Equal(1f, pr07.prayerBonusEfficiency);
            Assert.Equal(1f, pr09.prayerBonusEfficiency);
            Assert.Equal(1f, pr12.prayerBonusEfficiency);
            Assert.Equal(1f, pr14.prayerBonusEfficiency);
        }

        [Fact]
        public void SharedContractLeavesOmittedRawAndExplicitHitDataEntriesUnchanged()
        {
            HitPatchData omitted = SeedEntry(0.35f);
            Assert.False(PrayerRawInputPrecedence.IsRawInputEffective(null, null));
            Assert.False(PrayerRawInputPrecedence.ApplyRawPrayerDamage(omitted, null, null));
            Assert.Null(omitted.basePrayerDamage);
            Assert.Equal(0.35f, omitted.prayerBonusEfficiency);
            Assert.Null(omitted.ResolveFinalDamage(GameStrength, 2f));

            HitPatchData explicitHitData = SeedEntry(0.35f);
            var hitData = new HitPatchData { basePrayerDamage = 12f };
            Assert.False(PrayerRawInputPrecedence.IsRawInputEffective(90f, hitData));
            Assert.False(PrayerRawInputPrecedence.ApplyRawPrayerDamage(explicitHitData, 90f, hitData));
            Assert.Null(explicitHitData.basePrayerDamage);
            Assert.Equal(0.35f, explicitHitData.prayerBonusEfficiency);
            Assert.Equal(12f, hitData.basePrayerDamage);
            Assert.Null(explicitHitData.ResolveFinalDamage(GameStrength, 2f));

            Assert.Throws<ArgumentNullException>(
                () => PrayerRawInputPrecedence.ApplyRawPrayerDamage(null!, 10f, null));
        }

        [Theory]
        [InlineData(2f, 80f)]
        [InlineData(1.5f, 60f)]
        [InlineData(1f, 40f)]
        public void SharedContractKeepsExplicitHitDataMeaningAcrossPrayerStrength(
            float prayerStrengthMultiplier,
            float expectedFromHitData)
        {
            // Raw-only would always be raw(100) * PSM. Explicit hitData must keep its own meaning.
            HitPatchData entry = SeedEntry(1f);
            var hitData = new HitPatchData
            {
                basePrayerDamage = 40f,
                prayerBonusEfficiency = 1f,
            };
            Assert.False(PrayerRawInputPrecedence.ApplyRawPrayerDamage(entry, 100f, hitData));

            HitPatchData effective = SeedEntry(1f);
            hitData.CopyNonNullValuesTo(effective);
            Assert.False(PrayerRawInputPrecedence.ApplyRawPrayerDamage(effective, 100f, hitData));

            Assert.Equal(expectedFromHitData, effective.ResolveFinalDamage(GameStrength, prayerStrengthMultiplier));
        }

        [Fact]
        public void RouteEfficiencyOverloadKeepsRawOnlyNativeEfficiencyAndExplicitMasking()
        {
            HitPatchData rawOnly = SeedEntry(0.5f);
            Assert.True(PrayerRawInputPrecedence.ApplyRawPrayerDamage(rawOnly, 210f, null, 0.5f));
            Assert.Equal(210f, rawOnly.basePrayerDamage);
            Assert.Equal(0.5f, rawOnly.prayerBonusEfficiency);
            Assert.Equal(315f, rawOnly.ResolveFinalDamage(GameStrength, 2f));
            Assert.Equal(420f, rawOnly.ResolveFinalDamage(GameStrength, 3f));

            HitPatchData rawZero = SeedEntry(0.5f);
            Assert.True(PrayerRawInputPrecedence.ApplyRawPrayerDamage(rawZero, 0f, null, 0.5f));
            Assert.Equal(0f, rawZero.basePrayerDamage);
            Assert.Equal(0.5f, rawZero.prayerBonusEfficiency);
            float? zeroFinalDamage = rawZero.ResolveFinalDamage(GameStrength, 3f);
            Assert.True(zeroFinalDamage.HasValue);
            Assert.Equal(0f, zeroFinalDamage.GetValueOrDefault(-1f));

            HitPatchData invalidRaw = SeedEntry(0.5f);
            Assert.False(PrayerRawInputPrecedence.ApplyRawPrayerDamage(invalidRaw, null, null, 0.5f));
            Assert.Null(invalidRaw.basePrayerDamage);
            Assert.Equal(0.5f, invalidRaw.prayerBonusEfficiency);
            Assert.Null(invalidRaw.ResolveFinalDamage(GameStrength, 2f));

            HitPatchData explicitEntry = SeedEntry(0.5f);
            var explicitHitData = new HitPatchData { prayerBonusEfficiency = 0.75f };
            Assert.False(PrayerRawInputPrecedence.ApplyRawPrayerDamage(explicitEntry, 210f, explicitHitData, 0.5f));
            Assert.Null(explicitEntry.basePrayerDamage);
            Assert.Equal(0.5f, explicitEntry.prayerBonusEfficiency);
            Assert.Equal(0.75f, explicitHitData.prayerBonusEfficiency);
            Assert.Null(explicitEntry.ResolveFinalDamage(GameStrength, 3f));

            Assert.Throws<ArgumentNullException>(
                () => PrayerRawInputPrecedence.ApplyRawPrayerDamage(null!, 10f, null, 0.5f));
        }

        private static HitPatchData SeedEntry(float prayerBonusEfficiency)
        {
            return new HitPatchData
            {
                baseDamage = 0f,
                attackDamageMultiplier = 0f,
                prayerBonusEfficiency = prayerBonusEfficiency,
            };
        }
    }
}
