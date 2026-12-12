using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.NewbieEltonLibs.Serialization;
using Framework.Inventory;
using Newtonsoft.Json;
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

        private sealed class UnmappedType
        {
        }
    }
}
