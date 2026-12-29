using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.NewbieEltonLibs.Serialization;
using Framework.Inventory;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// The in-place override pair is JSON configuration: both sides must name registered values
    /// types exactly, and a round trip must preserve the concrete types and every mapped value.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class RelicEffectOverrideJsonTests
    {
        [Fact]
        public void AnItemFlagOverridePairRoundTripsAsExactRegisteredTypes()
        {
            var data = new InventoryItemData("RE01")
            {
                effectOverrides =
                [
                    new ObjectEffectOverrideValues
                    {
                        match = new ItemFlagValues { flagName = "REVEAL_FAITH_PLATFORMS" },
                        values = new ItemFlagValues
                        {
                            flagName = "MOD_REVEAL",
                            effectTime = 12.5f,
                            limitTime = true,
                        },
                    },
                ],
            };

            string before = Serialize(data);
            JObject root = JObject.Parse(before);
            JArray overrides = Assert.IsType<JArray>(root["effectOverrides"]);
            JObject entry = Assert.IsType<JObject>(overrides[0]);
            JObject matchJson = Assert.IsType<JObject>(entry["match"]);
            JObject valuesJson = Assert.IsType<JObject>(entry["values"]);

            Assert.StartsWith(typeof(ItemFlagValues).FullName, (string?)matchJson["$type"]);
            Assert.StartsWith(typeof(ItemFlagValues).FullName, (string?)valuesJson["$type"]);
            Assert.Equal("REVEAL_FAITH_PLATFORMS", (string?)matchJson["flagName"]);
            Assert.Equal("MOD_REVEAL", (string?)valuesJson["flagName"]);

            InventoryItemData readBack = JsonConvert.DeserializeObject<InventoryItemData>(
                before,
                JsonSerializerSettingsFactory.CreateStatsPatchSettings())!;
            ObjectEffectOverrideValues readEntry = Assert.Single(readBack.effectOverrides);
            ItemFlagValues match = Assert.IsType<ItemFlagValues>(readEntry.match);
            ItemFlagValues values = Assert.IsType<ItemFlagValues>(readEntry.values);
            Assert.Equal("REVEAL_FAITH_PLATFORMS", match.flagName);
            Assert.Equal("MOD_REVEAL", values.flagName);
            Assert.Equal(12.5f, values.effectTime);
            Assert.True(values.limitTime);

            Assert.Equal(before, Serialize(readBack));
            Assert.Equal(before, Serialize(data));
        }

        [Fact]
        public void ASharedObjectEffectOverridePairRoundTripsAsExactObjectEffectValues()
        {
            var data = new InventoryItemData("RE01")
            {
                effectOverrides =
                [
                    new ObjectEffectOverrideValues
                    {
                        match = new ObjectEffectValues
                        {
                            effectType = ObjectEffect.EffectType.OnHitEnemy,
                            percentToExecute = 50,
                        },
                        values = new ObjectEffectValues
                        {
                            effectType = ObjectEffect.EffectType.OnHitEnemy,
                            limitTime = true,
                            effectTime = 4.25f,
                            activationFxSound = "MOD_SOUND",
                        },
                    },
                ],
            };

            string before = Serialize(data);
            InventoryItemData readBack = JsonConvert.DeserializeObject<InventoryItemData>(
                before,
                JsonSerializerSettingsFactory.CreateStatsPatchSettings())!;

            ObjectEffectOverrideValues readEntry = Assert.Single(readBack.effectOverrides);
            ObjectEffectValues match = Assert.IsType<ObjectEffectValues>(readEntry.match);
            ObjectEffectValues values = Assert.IsType<ObjectEffectValues>(readEntry.values);
            Assert.Equal(ObjectEffect.EffectType.OnHitEnemy, match.effectType);
            Assert.Equal(50, match.percentToExecute);
            Assert.True(values.limitTime);
            Assert.Equal(4.25f, values.effectTime);
            Assert.Equal("MOD_SOUND", values.activationFxSound);
            Assert.Equal(before, Serialize(readBack));
            Assert.Equal(before, Serialize(data));
        }

        [Fact]
        public void TheRegistryResolvesOnlyRegisteredValuesTypesForOverrides()
        {
            Assert.True(EffectTypeRegistry.TryResolveScriptType(typeof(ItemFlagValues), out System.Type itemFlagScript, out _));
            Assert.Equal(typeof(ItemFlag), itemFlagScript);
            Assert.True(EffectTypeRegistry.TryResolveScriptType(typeof(ObjectEffectValues), out System.Type effectScript, out _));
            Assert.Equal(typeof(ObjectEffect), effectScript);
            Assert.True(EffectTypeRegistry.TryResolveJsonType(typeof(ItemFlag), out System.Type itemFlagJson, out _));
            Assert.Equal(typeof(ItemFlagValues), itemFlagJson);

            Assert.False(EffectTypeRegistry.TryResolveScriptType(
                typeof(UnregisteredItemFlagValues), out _, out string itemFlagDiagnostic));
            Assert.Contains("No script type is registered", itemFlagDiagnostic);
            Assert.False(EffectTypeRegistry.TryResolveScriptType(
                typeof(UnregisteredObjectEffectValues), out _, out string effectDiagnostic));
            Assert.Contains("No script type is registered", effectDiagnostic);
        }

        private static string Serialize(InventoryItemData data)
        {
            return JsonConvert.SerializeObject(data, Formatting.None, JsonSerializerSettingsFactory.CreateStatsPatchSettings());
        }

        private sealed class UnregisteredItemFlagValues : ItemFlagValues
        {
        }

        private sealed class UnregisteredObjectEffectValues : ObjectEffectValues
        {
        }
    }
}
