using Blasphemous.Framework.Stats.Patches;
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
    /// Covers PR03's raw beam damage Values input. The writer persists it to the effect's own
    /// native <c>DamageAmount</c> field on newly added and recreated components; a supplied
    /// <c>hitData</c> remains the hit-route outcome layer and does not by itself rewrite the
    /// native field.
    /// </summary>
    public sealed class PR03RawBeamValuesTests
    {
        [Fact]
        public void RawBeamDamageRoundTripsThroughValuesJsonAndOmitsWhenNull()
        {
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
            var values = new PenitentLightBeamEffectValues { rawDamage = 77 };
            JObject json = JObject.Parse(JsonConvert.SerializeObject(values, settings));
            Assert.Equal(77, json.Value<int>("rawDamage"));

            var readBack = JsonConvert.DeserializeObject<PenitentLightBeamEffectValues>(
                json.ToString(),
                settings)!;
            Assert.Equal(77, readBack.rawDamage);
            Assert.Null(readBack.hitData);

            var omitted = new PenitentLightBeamEffectValues();
            JObject omittedJson = JObject.Parse(JsonConvert.SerializeObject(omitted, settings));
            Assert.Null(omittedJson["rawDamage"]);
            var omittedRead = JsonConvert.DeserializeObject<PenitentLightBeamEffectValues>(
                omittedJson.ToString(),
                settings)!;
            Assert.Null(omittedRead.rawDamage);
        }

        [Fact]
        public void WriterPersistsRawBeamDamageOnANewlyAddedComponent()
        {
            var added = (PenitentLightBeamEffect)FormatterServices.GetUninitializedObject(
                typeof(PenitentLightBeamEffect));
            var values = new PenitentLightBeamEffectValues { rawDamage = 77 };

            values.SetValueTo(added);

            Assert.Equal(77, added.DamageAmount);
        }

        [Fact]
        public void ReadCapturesNativeDamageAndWriterRestoresItOnARecreatedComponent()
        {
            var vanilla = (PenitentLightBeamEffect)FormatterServices.GetUninitializedObject(
                typeof(PenitentLightBeamEffect));
            vanilla.DamageAmount = 55;
            var snapshot = new PenitentLightBeamEffectValues();

            snapshot.GetValueFrom(vanilla);

            Assert.Equal(55, snapshot.rawDamage);
            Assert.Equal(55f, snapshot.hitData.basePrayerDamage);
            Assert.Equal(1f, snapshot.hitData.prayerBonusEfficiency);
            Assert.Equal(PenitentLightBeamEffectValues.VanillaCastingColor, snapshot.penitentColorWhileCasting);

            var recreated = (PenitentLightBeamEffect)FormatterServices.GetUninitializedObject(
                typeof(PenitentLightBeamEffect));
            Assert.Equal(0, recreated.DamageAmount);

            snapshot.SetValueTo(recreated);

            Assert.Equal(55, recreated.DamageAmount);
        }

        [Fact]
        public void ExplicitZeroRawBeamDamageIsWritten()
        {
            var added = (PenitentLightBeamEffect)FormatterServices.GetUninitializedObject(
                typeof(PenitentLightBeamEffect));
            added.DamageAmount = 55;
            var values = new PenitentLightBeamEffectValues { rawDamage = 0 };

            values.SetValueTo(added);

            Assert.Equal(0, added.DamageAmount);
        }

        [Fact]
        public void OmittedRawBeamDamageLeavesTheNativeFieldUntouched()
        {
            var target = (PenitentLightBeamEffect)FormatterServices.GetUninitializedObject(
                typeof(PenitentLightBeamEffect));
            target.DamageAmount = 55;
            var values = new PenitentLightBeamEffectValues
            {
                hitData = new HitPatchData { basePrayerDamage = 99f, prayerBonusEfficiency = 1f },
            };

            values.SetValueTo(target);

            Assert.Equal(55, target.DamageAmount);
            Assert.Null(values.rawDamage);
        }

        [Fact]
        public void RawInputIsPersistedEvenWhenHitDataOverridesTheOutcome()
        {
            var target = (PenitentLightBeamEffect)FormatterServices.GetUninitializedObject(
                typeof(PenitentLightBeamEffect));
            var values = new PenitentLightBeamEffectValues
            {
                rawDamage = 77,
                hitData = new HitPatchData { basePrayerDamage = 99f, prayerBonusEfficiency = 1f },
            };

            values.SetValueTo(target);

            Assert.Equal(77, target.DamageAmount);
        }
    }
}
