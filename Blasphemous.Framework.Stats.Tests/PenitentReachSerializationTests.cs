using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.PenitentStats;
using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.PenitentReach;
using Blasphemous.NewbieEltonLibs.Serialization;
using Gameplay.GameControllers.Entities;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Pins the public JSON shape of the first Penitent-owned reach leaf, its legacy compatibility,
    /// and the single registry entry that maps the JSON path to the native critical-chance input.
    /// </summary>
    public sealed class PenitentReachSerializationTests
    {
        private static readonly JsonSerializerSettings Settings =
            JsonSerializerSettingsFactory.CreateStatsPatchSettings();

        [Fact]
        public void OwnedCriticalChanceRoundTripsThroughThePatchSerializer()
        {
            var patch = new PenitentStatsPatch
            {
                name = "owned-critical",
                activeType = BaseStatsPatch.ActiveType.Manually,
                statsPatches =
                [
                    new PenitentData
                    {
                        owned = new PenitentOwnedValues
                        {
                            attributes = new PenitentOwnedAttributeValues { criticalChance = 0.425f },
                        },
                    },
                ],
            };

            string json = JsonConvert.SerializeObject(patch, Settings);
            JToken leaf = JObject.Parse(json).SelectToken("statsPatches[0].owned.attributes.criticalChance")!;
            Assert.Equal(JTokenType.Float, leaf.Type);
            Assert.Equal(0.425f, leaf.Value<float>());

            PenitentStatsPatch roundTripped = JsonConvert.DeserializeObject<PenitentStatsPatch>(json, Settings)!;
            Assert.Equal("owned-critical", roundTripped.name);
            Assert.Equal(BaseStatsPatch.ActiveType.Manually, roundTripped.activeType);
            Assert.Equal(0.425f, roundTripped.statsPatches[0].owned.attributes.criticalChance);
            Assert.Equal(json, JsonConvert.SerializeObject(roundTripped, Settings));
        }

        [Fact]
        public void LegacyPatchJsonDeserializesUnchangedAndItsNewOwnedLeafIsAbsent()
        {
            const string legacyJson =
                "{\"name\":\"legacy\",\"activeType\":\"Manually\",\"statsPatches\":[{" +
                "\"entityStats\":{\"strength\":{\"baseValue\":7.5,\"upgradeCount\":3}}}," +
                "{\"platformCharacterController\":{}}]}";

            PenitentStatsPatch patch = JsonConvert.DeserializeObject<PenitentStatsPatch>(legacyJson, Settings)!;

            Assert.Equal("legacy", patch.name);
            Assert.Equal(BaseStatsPatch.ActiveType.Manually, patch.activeType);
            Assert.Equal(2, patch.statsPatches.Count);
            Assert.Equal(7.5f, patch.statsPatches[0].entityStats.strength.baseValue);
            Assert.Equal(3, patch.statsPatches[0].entityStats.strength.upgradeCount);
            Assert.NotNull(patch.statsPatches[0].owned);
            Assert.NotNull(patch.statsPatches[0].owned.attributes);
            Assert.Null(patch.statsPatches[0].owned.attributes.criticalChance);
            Assert.Null(patch.statsPatches[1].owned.attributes.criticalChance);

            // Re-serializing keeps every legacy value and still writes no owned claim.
            string roundTrippedJson = JsonConvert.SerializeObject(patch, Settings);
            JToken roundTrippedOwned = JObject.Parse(roundTrippedJson)
                .SelectToken("statsPatches[0].owned.attributes.criticalChance")!;
            Assert.Equal(JTokenType.Null, roundTrippedOwned.Type);

            PenitentStatsPatch again = JsonConvert.DeserializeObject<PenitentStatsPatch>(roundTrippedJson, Settings)!;
            Assert.Equal(7.5f, again.statsPatches[0].entityStats.strength.baseValue);
            Assert.Null(again.statsPatches[0].owned.attributes.criticalChance);
        }

        [Theory]
        [InlineData("{}")]
        [InlineData("{\"owned\":null}")]
        [InlineData("{\"owned\":{\"attributes\":null}}")]
        [InlineData("{\"owned\":{\"attributes\":{}}}")]
        [InlineData("{\"owned\":{\"attributes\":{\"criticalChance\":null}}}")]
        public void OmittedOrNullOwnedLeavesCarryNoClaim(string dataJson)
        {
            string patchJson = "{\"name\":\"optional\",\"activeType\":\"Manually\",\"statsPatches\":[" + dataJson + "]}";

            PenitentStatsPatch patch = JsonConvert.DeserializeObject<PenitentStatsPatch>(patchJson, Settings)!;
            PenitentData data = patch.statsPatches.Single();
            PenitentOwnedValues owned = data.owned;
            float? configured = owned == null || owned.attributes == null
                ? null
                : owned.attributes.criticalChance;

            Assert.Null(configured);
            Assert.Null(PenitentReachFieldRegistry.Get(PenitentReachField.CriticalChance).ReadValue(owned!));
        }

        [Fact]
        public void RegistryMapsTheSingleOwnedLeafToTheCriticalChanceConsumer()
        {
            PenitentReachFieldDefinition definition =
                Assert.Single(PenitentReachFieldRegistry.All);

            Assert.Same(definition, PenitentReachFieldRegistry.Get(PenitentReachField.CriticalChance));
            Assert.Equal(PenitentReachField.CriticalChance, definition.Field);
            Assert.Equal("CriticalChance", definition.Id);
            Assert.Equal("owned.attributes.criticalChance", definition.JsonPath);
            Assert.Equal(EntityStats.StatsTypes.CriticalChance, definition.StatsType);
            Assert.Equal(PenitentReachOperationKind.MaintainedSetting, definition.OperationKind);
            Assert.Equal(PenitentReachCapability.GameplayConsumer, definition.Capability);
            Assert.Equal("gameplay-consumer", definition.CapabilityLabel);
            Assert.Contains("PenitentAttack.CheckCriticalHit", definition.NativeOwner);
            Assert.Equal(typeof(float?), typeof(PenitentOwnedAttributeValues).GetField("criticalChance")!.FieldType);

            Assert.True(PenitentReachFieldRegistry.TryGetByJsonPath(
                definition.JsonPath, out PenitentReachFieldDefinition byPath));
            Assert.Same(definition, byPath);
            Assert.False(PenitentReachFieldRegistry.TryGetByJsonPath("entityStats.criticalChance", out _));
            Assert.False(PenitentReachFieldRegistry.TryGetByJsonPath("owned.attributes.unknown", out _));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => PenitentReachFieldRegistry.Get((PenitentReachField)(-1)));

            Assert.Equal(
                Enum.GetValues(typeof(PenitentReachOperationKind)).Cast<PenitentReachOperationKind>(),
                new[]
                {
                    PenitentReachOperationKind.MaintainedSetting,
                    PenitentReachOperationKind.OneShotStateAssignment,
                    PenitentReachOperationKind.NativeEventRule,
                    PenitentReachOperationKind.BranchOverride,
                });
        }

        [Fact]
        public void RegistryJsonPathResolvesTheSerializedOwnedLeaf()
        {
            PenitentReachFieldDefinition definition =
                PenitentReachFieldRegistry.Get(PenitentReachField.CriticalChance);
            PenitentData data = PenitentReachTestHelpers.CreateData(0.375f);

            string json = JsonConvert.SerializeObject(data, Settings);

            Assert.Equal(0.375f, JObject.Parse(json).SelectToken(definition.JsonPath)!.Value<float>());
            Assert.Equal(0.375f, definition.ReadValue(data.owned));
            Assert.Null(definition.ReadValue(null!));
            Assert.Null(definition.ReadValue(new PenitentOwnedValues { attributes = null! }));
            Assert.Null(definition.ReadValue(new PenitentOwnedValues()));
        }
    }
}
