using Blasphemous.Framework.Stats.Patches;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Runtime.Serialization;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers PR14's authored raw orb damage and its shared Battle-Standard raw-input precedence.
    /// Values persistence is exercised on the effect's own native <c>DamageAmount</c>; hit-data
    /// precedence is evaluated through the production final-damage arithmetic. These are
    /// automated contract tests, not in-game evidence; altered projectile timing remains pending.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class PR14RawOrbValuesTests
    {
        private const float GameStrength = 1f;

        [Fact]
        public void RawOrbDamageRoundTripsThroughValuesJsonAndOmitsWhenNull()
        {
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
            var values = new PenitentCrawlerOrbsEffectValues { rawDamage = 37 };
            JObject json = JObject.Parse(JsonConvert.SerializeObject(values, settings));
            Assert.Equal(37, json.Value<int>("rawDamage"));
            Assert.True(json["hitData"] == null || json["hitData"]!.Type == JTokenType.Null);

            var readBack = JsonConvert.DeserializeObject<PenitentCrawlerOrbsEffectValues>(
                json.ToString(),
                settings)!;
            Assert.Equal(37, readBack.rawDamage);
            Assert.Null(readBack.hitData);

            var omittedJson = JObject.Parse(JsonConvert.SerializeObject(
                new PenitentCrawlerOrbsEffectValues(),
                settings));
            Assert.Null(omittedJson["rawDamage"]);
            var omittedRead = JsonConvert.DeserializeObject<PenitentCrawlerOrbsEffectValues>(
                omittedJson.ToString(),
                settings)!;
            Assert.Null(omittedRead.rawDamage);
        }

        [Fact]
        public void WriterPersistsRawOrbDamageOnANewlyAddedEffect()
        {
            var added = (PenitentCrawlerOrbsEffect)FormatterServices.GetUninitializedObject(
                typeof(PenitentCrawlerOrbsEffect));
            var values = new PenitentCrawlerOrbsEffectValues { rawDamage = 37 };

            values.SetValueTo(added);

            Assert.Equal(37, added.DamageAmount);
        }

        [Fact]
        public void ReadCapturesNativeOrbDamageAndWriterRestoresItOnARecreatedEffect()
        {
            var vanilla = (PenitentCrawlerOrbsEffect)FormatterServices.GetUninitializedObject(
                typeof(PenitentCrawlerOrbsEffect));
            vanilla.DamageAmount = 18;
            var snapshot = new PenitentCrawlerOrbsEffectValues();

            snapshot.GetValueFrom(vanilla);

            Assert.Equal(18, snapshot.rawDamage);
            Assert.Equal(18f, snapshot.hitData.basePrayerDamage);
            Assert.Equal(1f, snapshot.hitData.prayerBonusEfficiency);

            var recreated = (PenitentCrawlerOrbsEffect)FormatterServices.GetUninitializedObject(
                typeof(PenitentCrawlerOrbsEffect));
            snapshot.SetValueTo(recreated);

            Assert.Equal(18, recreated.DamageAmount);
        }

        [Fact]
        public void ExplicitZeroRawOrbDamageIsWrittenAndOmittedRawDamageLeavesNativeUntouched()
        {
            var zeroTarget = (PenitentCrawlerOrbsEffect)FormatterServices.GetUninitializedObject(
                typeof(PenitentCrawlerOrbsEffect));
            zeroTarget.DamageAmount = 18;
            new PenitentCrawlerOrbsEffectValues { rawDamage = 0 }.SetValueTo(zeroTarget);
            Assert.Equal(0, zeroTarget.DamageAmount);

            var untouched = (PenitentCrawlerOrbsEffect)FormatterServices.GetUninitializedObject(
                typeof(PenitentCrawlerOrbsEffect));
            untouched.DamageAmount = 18;
            new PenitentCrawlerOrbsEffectValues
            {
                hitData = new HitPatchData { basePrayerDamage = 99f, prayerBonusEfficiency = 1f },
            }.SetValueTo(untouched);
            Assert.Equal(18, untouched.DamageAmount);
        }

        [Fact]
        public void RawOrbDamagePersistsEvenWhenExplicitHitDataWinsTheOutcome()
        {
            var target = (PenitentCrawlerOrbsEffect)FormatterServices.GetUninitializedObject(
                typeof(PenitentCrawlerOrbsEffect));
            var values = new PenitentCrawlerOrbsEffectValues
            {
                rawDamage = 37,
                hitData = new HitPatchData { basePrayerDamage = 99f, prayerBonusEfficiency = 1f },
            };

            values.SetValueTo(target);

            Assert.Equal(37, target.DamageAmount);
        }

        [Fact]
        public void RawOnlyOrbDamageDrivesNativeEquivalentPrayerStrengthScaling()
        {
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentCrawlerOrbsEffectValues { rawDamage = 18 },
            });

            Assert.True(spec.PR14.IsActive());
            Assert.Equal(18f, spec.PR14.basePrayerDamage);
            Assert.Equal(1f, spec.PR14.prayerBonusEfficiency);
            Assert.Equal(45f, spec.PR14.ResolveFinalDamage(GameStrength, 2.5f));
            Assert.Equal(36f, spec.PR14.ResolveFinalDamage(GameStrength, 2f));
        }

        [Fact]
        public void RawOnlyZeroOrbDamageIsAnExplicitScaledZero()
        {
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentCrawlerOrbsEffectValues { rawDamage = 0 },
            });

            Assert.True(spec.PR14.IsActive());
            Assert.Equal(0f, spec.PR14.basePrayerDamage);
            float? finalDamage = spec.PR14.ResolveFinalDamage(GameStrength, 2.5f);
            Assert.True(finalDamage.HasValue);
            Assert.Equal(0f, finalDamage.GetValueOrDefault(-1f));
        }

        [Fact]
        public void ExplicitHitDataDamageWinsOverRawOrbDamage()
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
                    },
                },
            });

            Assert.Equal(70f, spec.PR14.basePrayerDamage);
            Assert.Equal(1f, spec.PR14.prayerBonusEfficiency);
            Assert.Equal(210f, spec.PR14.ResolveFinalDamage(GameStrength, 3f));
        }

        [Fact]
        public void ExplicitHitDataMultiplierWinsOverRawOrbDamage()
        {
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[]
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

            // Explicit hit data keeps its established meaning:
            // 70 * (1 + 0.5 * (3 - 1)) = 140, not raw 100 * 3.
            Assert.Equal(70f, spec.PR14.basePrayerDamage);
            Assert.Equal(0.5f, spec.PR14.prayerBonusEfficiency);
            Assert.Equal(140f, spec.PR14.ResolveFinalDamage(GameStrength, 3f));
        }

        [Fact]
        public void ExplicitHitDataMultiplierWithoutDamageMasksRawOrbDamage()
        {
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentCrawlerOrbsEffectValues
                {
                    rawDamage = 100,
                    hitData = new HitPatchData { prayerBonusEfficiency = 0.5f },
                },
            });

            Assert.Null(spec.PR14.basePrayerDamage);
            Assert.Equal(0.5f, spec.PR14.prayerBonusEfficiency);
            Assert.Null(spec.PR14.ResolveFinalDamage(GameStrength, 3f));
        }

        [Fact]
        public void ExplicitZeroHitDataDamageWinsOverRawOrbDamage()
        {
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentCrawlerOrbsEffectValues
                {
                    rawDamage = 100,
                    hitData = new HitPatchData
                    {
                        basePrayerDamage = 0f,
                        prayerBonusEfficiency = 1f,
                    },
                },
            });

            Assert.Equal(0f, spec.PR14.basePrayerDamage);
            float? finalDamage = spec.PR14.ResolveFinalDamage(GameStrength, 2.5f);
            Assert.True(finalDamage.HasValue);
            Assert.Equal(0f, finalDamage.GetValueOrDefault(-1f));
        }

        [Fact]
        public void AbsentDamageInputsKeepTheLegacyActiveRouteWithoutAFinalDamageOverride()
        {
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentCrawlerOrbsEffectValues(),
            });

            Assert.True(spec.PR14.IsActive());
            Assert.Null(spec.PR14.basePrayerDamage);
            Assert.Null(spec.PR14.ResolveFinalDamage(GameStrength, 2.5f));
            Assert.Equal(1f, spec.PR14.prayerBonusEfficiency);
        }
    }
}
