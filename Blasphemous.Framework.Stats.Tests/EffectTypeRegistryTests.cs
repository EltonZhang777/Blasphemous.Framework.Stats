using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
using Framework.Inventory;
using Gameplay.GameControllers.Entities;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers the single effect-type source: the script/JSON maps, the reflection factories and the
    /// effect-match evaluator. The tests use plain data and never instantiate a Unity component.
    /// </summary>
    public sealed class EffectTypeRegistryTests
    {
        [Fact]
        public void EveryRegisteredTypeResolvesInBothDirections()
        {
            Assert.NotEmpty(EffectTypeRegistry.ScriptTypeToJsonType);

            foreach (var registration in EffectTypeRegistry.ScriptTypeToJsonType)
            {
                Assert.True(
                    EffectTypeRegistry.TryResolveJsonType(registration.Key, out Type jsonType, out string jsonDiagnostic),
                    jsonDiagnostic);
                Assert.Equal(registration.Value, jsonType);

                Assert.True(
                    EffectTypeRegistry.TryResolveScriptType(registration.Value, out Type scriptType, out string scriptDiagnostic),
                    scriptDiagnostic);
                Assert.Equal(registration.Key, scriptType);
            }
        }

        [Fact]
        public void ReverseMapIsBuiltOnce()
        {
            // A per-access rebuild would hand out a different dictionary instance on every read
            Assert.Same(EffectTypeRegistry.JsonTypeToScriptType, EffectTypeRegistry.JsonTypeToScriptType);
            Assert.Equal(EffectTypeRegistry.ScriptTypeToJsonType.Count, EffectTypeRegistry.JsonTypeToScriptType.Count);
        }

        [Fact]
        public void EveryRegisteredTypeRoundTripsThroughTheStatsPatchSerializer()
        {
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();

            foreach (var registration in EffectTypeRegistry.ScriptTypeToJsonType)
            {
                object? values = EffectTypeRegistry.CreateJsonValuesInstance(registration.Key, out string diagnostic);
                Assert.True(values != null, diagnostic);
                Assert.Equal(registration.Value, values!.GetType());

                string json = JsonConvert.SerializeObject(values, Formatting.None, settings);
                Assert.Contains("$type", json);

                object? roundTripped = JsonConvert.DeserializeObject(json, settings);
                Assert.Equal(values.GetType(), roundTripped?.GetType());
            }
        }

        [Fact]
        public void RepresentativeTypesRoundTripTheirFields()
        {
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();

            var effect = new ObjectEffectValues
            {
                effectType = ObjectEffect.EffectType.OnUse,
                abilityName = "test_ability",
                limitTime = true,
                effectTime = 1.5f,
            };
            string effectJson = JsonConvert.SerializeObject(effect, Formatting.None, settings);
            var effectRoundTripped = Assert.IsType<ObjectEffectValues>(JsonConvert.DeserializeObject(effectJson, settings));
            Assert.Equal(effect.effectType, effectRoundTripped.effectType);
            Assert.Equal(effect.abilityName, effectRoundTripped.abilityName);
            Assert.Equal(effect.limitTime, effectRoundTripped.limitTime);
            Assert.Equal(effect.effectTime, effectRoundTripped.effectTime);

            var flag = new ItemFlagValues { flagName = "test_flag", limitTime = false };
            string flagJson = JsonConvert.SerializeObject(flag, Formatting.None, settings);
            var flagRoundTripped = Assert.IsType<ItemFlagValues>(JsonConvert.DeserializeObject(flagJson, settings));
            Assert.Equal(flag.flagName, flagRoundTripped.flagName);
            Assert.Equal(flag.limitTime, flagRoundTripped.limitTime);
        }

        [Fact]
        public void AlliedCherubIsRegisteredAsAnExactScriptToValuesPair()
        {
            Assert.Equal(
                typeof(PrayerAlliedCherubEffectValues),
                EffectTypeRegistry.ScriptTypeToJsonType[typeof(PrayerAlliedCherubEffect)]);
            Assert.Equal(
                typeof(PrayerAlliedCherubEffect),
                EffectTypeRegistry.JsonTypeToScriptType[typeof(PrayerAlliedCherubEffectValues)]);

            // The shared stat type still names the plain stat script, not the cherub subclass.
            Assert.Equal(
                typeof(ObjectEffect_Stat),
                EffectTypeRegistry.JsonTypeToScriptType[typeof(ObjectEffect_StatValues)]);

            Assert.True(
                EffectTypeRegistry.TryResolveJsonType(typeof(PrayerAlliedCherubEffect), out Type jsonType, out string jsonDiagnostic),
                jsonDiagnostic);
            Assert.Equal(typeof(PrayerAlliedCherubEffectValues), jsonType);

            Assert.True(
                EffectTypeRegistry.TryResolveScriptType(typeof(PrayerAlliedCherubEffectValues), out Type scriptType, out string scriptDiagnostic),
                scriptDiagnostic);
            Assert.Equal(typeof(PrayerAlliedCherubEffect), scriptType);

            object createdValues = EffectTypeRegistry.CreateJsonValuesInstance(typeof(PrayerAlliedCherubEffect), out string createDiagnostic);
            Assert.Null(createDiagnostic);
            Assert.IsType<PrayerAlliedCherubEffectValues>(createdValues);

            object readValues = EffectTypeRegistry.CreateReadValuesInstance(typeof(PrayerAlliedCherubEffect), out string readDiagnostic);
            Assert.Null(readDiagnostic);
            Assert.IsType<PrayerAlliedCherubEffectValues>(readValues);
        }

        [Fact]
        public void AlliedCherubValuesSerializeWithTheExactJsonTypeAndInheritedFields()
        {
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
            PrayerAlliedCherubEffectValues expected = CreateAlliedCherubValues();

            string json = JsonConvert.SerializeObject(expected, Formatting.None, settings);
            JObject payload = JObject.Parse(json);
            Assert.Equal(
                $"{typeof(PrayerAlliedCherubEffectValues).FullName}, {typeof(PrayerAlliedCherubEffectValues).Assembly.GetName().Name}",
                payload["$type"]?.Value<string>());

            ObjectEffectValues roundTripped = JsonConvert.DeserializeObject<ObjectEffectValues>(json, settings)!;
            AssertAlliedCherubValues(expected, roundTripped);
        }

        [Fact]
        public void AlliedCherubValuesDoNotMatchThePlainStatBaseType()
        {
            var cherub = new PrayerAlliedCherubEffectValues { value = 2f, multiplier = 1.5f };
            var plain = new ObjectEffect_StatValues { value = 2f, multiplier = 1.5f };

            Assert.True(EffectTypeRegistry.Matches(cherub, new PrayerAlliedCherubEffectValues { value = 2f }));
            Assert.False(EffectTypeRegistry.Matches(cherub, new ObjectEffect_StatValues { value = 2f }));
            Assert.False(EffectTypeRegistry.Matches(plain, new PrayerAlliedCherubEffectValues { value = 2f }));
        }

        [Fact]
        public void UnregisteredSubclassOfAlliedCherubValuesFailsInsteadOfUsingTheRegisteredBase()
        {
            Assert.False(
                EffectTypeRegistry.TryResolveScriptType(typeof(DerivedAlliedCherubValues), out Type scriptType, out string diagnostic));

            Assert.Null(scriptType);
            Assert.Contains(typeof(DerivedAlliedCherubValues).FullName, diagnostic);
            Assert.Contains(typeof(PrayerAlliedCherubEffectValues).FullName, diagnostic);

            Assert.Null(EffectTypeRegistry.CreateScriptInstance<object>(typeof(DerivedAlliedCherubValues), out string factoryDiagnostic));
            Assert.Equal(diagnostic, factoryDiagnostic);
        }

        [Fact]
        public void MisspelledAlliedCherubJsonTypeFailsToDeserializeInsteadOfUsingABaseType()
        {
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
            const string misspelled =
                "Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers.PrayerAlliedCherubEffectValuess, StatsFramework";
            string json = $"{{\"$type\":\"{misspelled}\",\"value\":1.5}}";

            JsonSerializationException exception = Assert.Throws<JsonSerializationException>(
                () => JsonConvert.DeserializeObject<ObjectEffectValues>(json, settings));

            Assert.Contains("PrayerAlliedCherubEffectValuess", exception.Message);
        }

        [Fact]
        public void ScriptTypeWithoutAnExactMappingUsesTheNearestMappedBaseType()
        {
            Assert.True(
                EffectTypeRegistry.TryResolveJsonType(typeof(DerivedObjectEffect), out Type jsonType, out string diagnostic),
                diagnostic);
            Assert.Equal(typeof(ObjectEffectValues), jsonType);
        }

        [Fact]
        public void JsonTypeWithoutAnExactMappingFailsInsteadOfUsingABaseType()
        {
            // ItemFlagValues is registered, but the derived type is not: a JSON $type must match exactly
            Assert.False(
                EffectTypeRegistry.TryResolveScriptType(typeof(DerivedItemFlagValues), out Type scriptType, out string diagnostic));

            Assert.Null(scriptType);
            Assert.Contains(typeof(DerivedItemFlagValues).FullName, diagnostic);

            // The diagnostic names the expected type set instead of degrading to a base effect
            Assert.Contains(typeof(ItemFlagValues).FullName, diagnostic);

            Assert.Null(EffectTypeRegistry.CreateScriptInstance<object>(typeof(DerivedItemFlagValues), out string factoryDiagnostic));
            Assert.Equal(diagnostic, factoryDiagnostic);
        }

        [Fact]
        public void UnmappedScriptTypeProducesADiagnosticNamingTheType()
        {
            Assert.False(EffectTypeRegistry.TryResolveJsonType(typeof(UnmappedType), out Type jsonType, out string diagnostic));
            Assert.Null(jsonType);
            Assert.Contains(typeof(UnmappedType).FullName, diagnostic);

            Assert.Null(EffectTypeRegistry.CreateJsonValuesInstance(typeof(UnmappedType), out string factoryDiagnostic));
            Assert.Equal(diagnostic, factoryDiagnostic);
        }

        [Fact]
        public void UnmappedJsonTypeProducesADiagnosticNamingTheType()
        {
            Assert.False(EffectTypeRegistry.TryResolveScriptType(typeof(UnmappedType), out Type scriptType, out string diagnostic));
            Assert.Null(scriptType);
            Assert.Contains(typeof(UnmappedType).FullName, diagnostic);
        }

        [Fact]
        public void NullTypeIsReportedRatherThanThrown()
        {
            Assert.False(EffectTypeRegistry.TryResolveJsonType(null, out _, out string diagnostic));
            Assert.False(string.IsNullOrEmpty(diagnostic));
        }

        [Fact]
        public void MatchesRequiresTheSameActualType()
        {
            ObjectEffectValues target = new ObjectEffectValues { effectTime = 2f };
            ObjectEffectValues condition = new ItemFlagValues { effectTime = 2f };

            Assert.False(EffectTypeRegistry.Matches(target, condition));
        }

        [Fact]
        public void MatchesComparesEveryNonNullConditionField()
        {
            ObjectEffectValues target = new ObjectEffectValues { effectTime = 2f, limitTime = true };

            Assert.True(EffectTypeRegistry.Matches(target, new ObjectEffectValues { effectTime = 2f }));
            Assert.True(EffectTypeRegistry.Matches(target, new ObjectEffectValues { effectTime = 2f, limitTime = true }));
            Assert.False(EffectTypeRegistry.Matches(target, new ObjectEffectValues { effectTime = 3f }));
            Assert.False(EffectTypeRegistry.Matches(target, new ObjectEffectValues { limitTime = false }));

            // A condition that constrains no field matches nothing
            Assert.False(EffectTypeRegistry.Matches(target, new ObjectEffectValues()));
        }

        [Fact]
        public void MatchesRejectsNullInputs()
        {
            Assert.False(EffectTypeRegistry.Matches(null, new ObjectEffectValues()));
            Assert.False(EffectTypeRegistry.Matches(new ObjectEffectValues(), null));
        }

        private sealed class DerivedObjectEffect : ObjectEffect
        {
        }

        private sealed class DerivedItemFlagValues : ItemFlagValues
        {
        }

        private sealed class DerivedAlliedCherubValues : PrayerAlliedCherubEffectValues
        {
        }

        private sealed class UnmappedType
        {
        }

        private static PrayerAlliedCherubEffectValues CreateAlliedCherubValues()
        {
            return new PrayerAlliedCherubEffectValues
            {
                effectType = ObjectEffect.EffectType.OnUse,
                abilityName = "allied-cherub",
                limitTime = true,
                effectTime = 15f,
                usePrayerDurationAddition = true,
                triggerOnlyOnce = true,
                onlyWhenUsingPrayer = true,
                percentToExecute = 100,
                pingTime = 0.5f,
                timeToWait = 3f,
                useWhenCastingPrayer = true,
                conditions = [],
                stoppingConditions = [],
                activationFxSound = "allied-cherub-fx",
                useHitAsBaseValue = true,
                effectMode = ObjectEffect_Stat.EffectMode.Bonus,
                statType = EntityStats.StatsTypes.AttackSpeed,
                valueType = ObjectEffect_Stat.ValueType.Value,
                statValueType = EntityStats.StatsTypes.AttackSpeed,
                value = 2.5f,
                multiplier = 1.75f,
            };
        }

        private static void AssertAlliedCherubValues(PrayerAlliedCherubEffectValues expected, ObjectEffectValues actual)
        {
            var values = Assert.IsType<PrayerAlliedCherubEffectValues>(actual);

            Assert.Equal(expected.effectType, values.effectType);
            Assert.Equal(expected.abilityName, values.abilityName);
            Assert.Equal(expected.limitTime, values.limitTime);
            Assert.Equal(expected.effectTime, values.effectTime);
            Assert.Equal(expected.usePrayerDurationAddition, values.usePrayerDurationAddition);
            Assert.Equal(expected.triggerOnlyOnce, values.triggerOnlyOnce);
            Assert.Equal(expected.onlyWhenUsingPrayer, values.onlyWhenUsingPrayer);
            Assert.Equal(expected.percentToExecute, values.percentToExecute);
            Assert.Equal(expected.pingTime, values.pingTime);
            Assert.Equal(expected.timeToWait, values.timeToWait);
            Assert.Equal(expected.useWhenCastingPrayer, values.useWhenCastingPrayer);
            Assert.NotNull(values.conditions);
            Assert.Empty(values.conditions);
            Assert.NotNull(values.stoppingConditions);
            Assert.Empty(values.stoppingConditions);
            Assert.Equal(expected.activationFxSound, values.activationFxSound);
            Assert.Equal(expected.useHitAsBaseValue, values.useHitAsBaseValue);
            Assert.Equal(expected.effectMode, values.effectMode);
            Assert.Equal(expected.statType, values.statType);
            Assert.Equal(expected.valueType, values.valueType);
            Assert.Equal(expected.statValueType, values.statValueType);
            Assert.Equal(expected.value, values.value);
            Assert.Equal(expected.multiplier, values.multiplier);
        }
    }
}
