using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;
using Blasphemous.NewbieEltonLibs.Serialization;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Framework.Inventory;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Runtime.Serialization;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Pins the typed HE201 power-slash JSON contract: the power-slash-specific fields round-trip
    /// alongside the inherited base effect fields, and an unregistered color name fails at load time.
    /// </summary>
    public sealed class PowerSlashesContractTests
    {
        private static readonly JsonSerializerSettings Settings =
            JsonSerializerSettingsFactory.CreateStatsPatchSettings();

        [Theory]
        [InlineData(PowerSlashColor.Blue, "Blue")]
        [InlineData(PowerSlashColor.Red, "Red")]
        public void EveryRegisteredSlashColorRoundTrips(PowerSlashColor slashColor, string expectedName)
        {
            var original = new PowerSlashesSwordHeartEffectValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                slashColor = slashColor,
                attackLevel = 2,
            };

            string json = JsonConvert.SerializeObject(original, Formatting.None, Settings);
            JObject document = JObject.Parse(json);

            Assert.Equal(expectedName, document["slashColor"]!.Value<string>());
            Assert.Equal(2, document["attackLevel"]!.Value<int>());
            Assert.Equal(typeof(PowerSlashesSwordHeartEffectValues).FullName + ", StatsFramework", document["$type"]!.Value<string>());

            var roundTripped = Assert.IsType<PowerSlashesSwordHeartEffectValues>(
                JsonConvert.DeserializeObject(json, Settings));
            Assert.Equal(slashColor, roundTripped.slashColor);
            Assert.Equal(2, roundTripped.attackLevel);
            Assert.Equal(ObjectEffect.EffectType.OnEquip, roundTripped.effectType);
        }

        [Fact]
        public void ContractCarriesSlashFieldsAlongsideBaseEffectFields()
        {
            var original = new PowerSlashesSwordHeartEffectValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                abilityName = "power-slash-test",
                limitTime = false,
                effectTime = 1.5f,
                slashColor = PowerSlashColor.Red,
                attackLevel = 1,
            };

            string json = JsonConvert.SerializeObject(original, Formatting.None, Settings);
            var roundTripped = Assert.IsType<PowerSlashesSwordHeartEffectValues>(
                JsonConvert.DeserializeObject(json, Settings));

            Assert.Equal(original.abilityName, roundTripped.abilityName);
            Assert.Equal(original.limitTime, roundTripped.limitTime);
            Assert.Equal(original.effectTime, roundTripped.effectTime);
            Assert.Equal(original.slashColor, roundTripped.slashColor);
            Assert.Equal(original.attackLevel, roundTripped.attackLevel);
        }

        [Fact]
        public void UnregisteredSlashColorNameFailsDeserialization()
        {
            string qualifiedName = typeof(PowerSlashesSwordHeartEffectValues).FullName + ", StatsFramework";
            string json = $"{{\"$type\":\"{qualifiedName}\",\"slashColor\":\"Green\"}}";

            JsonSerializationException exception = Assert.Throws<JsonSerializationException>(
                () => JsonConvert.DeserializeObject(json, Settings));

            Assert.Contains("Green", exception.Message);
        }

        [Fact]
        public void RegisteredPowerSlashTypeKeepsItsExactJsonAndScriptMapping()
        {
            Assert.True(
                EffectTypeRegistry.TryResolveScriptType(
                    typeof(PowerSlashesSwordHeartEffectValues),
                    out Type scriptType,
                    out string diagnostic),
                diagnostic);
            Assert.Equal(typeof(PowerSlashesSwordHeartEffect), scriptType);

            Assert.True(
                EffectTypeRegistry.TryResolveJsonType(
                    typeof(PowerSlashesSwordHeartEffect),
                    out Type jsonType,
                    out diagnostic),
                diagnostic);
            Assert.Equal(typeof(PowerSlashesSwordHeartEffectValues), jsonType);
        }

        [Theory]
        [InlineData(PowerSlashColor.Blue)]
        [InlineData(PowerSlashColor.Red)]
        public void TypedValuesReadAndWriteTheNativeSlashColor(PowerSlashColor color)
        {
            var native = (PowerSlashesSwordHeartEffect)FormatterServices
                .GetUninitializedObject(typeof(PowerSlashesSwordHeartEffect));
            var written = new PowerSlashesSwordHeartEffectValues
            {
                slashColor = color,
                attackLevel = 2,
            };

            written.SetValueTo(native);
            var read = new PowerSlashesSwordHeartEffectValues();
            read.GetValueFrom(native);

            Assert.Equal(color, read.slashColor);
            Assert.Null(read.attackLevel);
            Assert.Equal(
                (int)color,
                (int)TraverseUtils.GetValue<PowerSlashesSwordHeartEffect.SlashColors>(
                    native, "slashColor", TraverseUtils.TraverseAccessType.Field));
        }

        [Fact]
        public void OmittedSlashColorWritesTheRegisteredHe201DefaultRedAndRoundTrips()
        {
            var native = (PowerSlashesSwordHeartEffect)FormatterServices
                .GetUninitializedObject(typeof(PowerSlashesSwordHeartEffect));
            new PowerSlashesSwordHeartEffectValues { slashColor = PowerSlashColor.Blue }.SetValueTo(native);

            new PowerSlashesSwordHeartEffectValues { attackLevel = 1 }.SetValueTo(native);

            var read = new PowerSlashesSwordHeartEffectValues();
            read.GetValueFrom(native);
            Assert.Equal(PowerSlashColor.Red, read.slashColor);
            Assert.Null(read.attackLevel);
            Assert.Equal(
                (int)PowerSlashColor.Red,
                (int)TraverseUtils.GetValue<PowerSlashesSwordHeartEffect.SlashColors>(
                    native, "slashColor", TraverseUtils.TraverseAccessType.Field));
        }

        [Fact]
        public void OmittedFieldsStayWildcardsWhileTheEffectiveDefaultsAreRegistered()
        {
            var values = new PowerSlashesSwordHeartEffectValues();

            Assert.Null(values.slashColor);
            Assert.Null(values.attackLevel);
            Assert.Equal(PowerSlashColor.Red, values.EffectiveSlashColor);
            Assert.Equal(2, values.EffectiveAttackLevel);

            // A deletion with only base conditions and omitted power-slash fields stays a wildcard,
            // not an accidental Blue/Red or level-2 equality condition.
            var deletion = new PowerSlashesSwordHeartEffectValues { abilityName = "HE201" };
            Assert.True(EffectTypeRegistry.Matches(
                new PowerSlashesSwordHeartEffectValues
                {
                    abilityName = "HE201",
                    slashColor = PowerSlashColor.Blue,
                },
                deletion));
            Assert.False(EffectTypeRegistry.Matches(
                new PowerSlashesSwordHeartEffectValues
                {
                    abilityName = "HE201",
                    slashColor = PowerSlashColor.Blue,
                },
                new PowerSlashesSwordHeartEffectValues
                {
                    abilityName = "HE201",
                    slashColor = PowerSlashColor.Red,
                }));
        }

        [Theory]
        [InlineData(0, null)]
        [InlineData(3, null)]
        [InlineData(null, 99)]
        public void InvalidPowerSlashValuesAreDiagnosed(int? attackLevel, int? slashColor)
        {
            var values = new PowerSlashesSwordHeartEffectValues
            {
                attackLevel = attackLevel,
                slashColor = slashColor.HasValue ? (PowerSlashColor)slashColor.Value : (PowerSlashColor?)null,
            };

            Assert.False(values.TryValidate(out string diagnostic));
            Assert.NotNull(diagnostic);
            Assert.Contains(attackLevel.HasValue ? "attackLevel" : "slashColor", diagnostic);
        }
    }
}
