using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;
using Blasphemous.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Feasibility spike for the values-adapter contract tests. It answers whether the
    /// net48 test host can load the game types referenced by a Values class, whether the
    /// mod log is callable outside the game, and whether a Values instance survives the
    /// real stats-patch serializer settings.
    /// </summary>
    public sealed class ValuesRoundTripSpikeTests
    {
        private static readonly JsonSerializerSettings Settings =
            JsonSerializerSettingsFactory.CreateStatsPatchSettings();

        [Fact]
        public void BeadValuesRoundTripsThroughTheStatsPatchSerializer()
        {
            BloodPenitenceBeadEffectValues original = new();
            FillPublicFields(original);

            string json = JsonConvert.SerializeObject(original, Settings);

            ObjectEffectValues roundTripped =
                JsonConvert.DeserializeObject<ObjectEffectValues>(json, Settings)!;

            Assert.IsType<BloodPenitenceBeadEffectValues>(roundTripped);
            AssertFieldByField(original, roundTripped);
        }

        [Fact]
        public void ModLogIsCallableOutsideTheGame()
        {
            ModLog.Info("values-adapter spike: mod log is callable from the net48 test host");
        }

        private static void FillPublicFields(object instance)
        {
            int index = 0;
            foreach (FieldInfo field in PublicInstanceFields(instance.GetType()))
            {
                field.SetValue(instance, Sentinel(field.FieldType, index++));
            }
        }

        private static object? Sentinel(Type type, int index)
        {
            Type? nullableType = Nullable.GetUnderlyingType(type);
            Type effectiveType = nullableType ?? type;

            if (effectiveType == typeof(string))
                return $"sentinel-{index}";
            if (effectiveType == typeof(bool))
                return true;
            if (effectiveType == typeof(float))
                return 1.25f + index;
            if (effectiveType == typeof(int))
                return 7 + index;
            if (effectiveType.IsEnum)
                return Enum.GetValues(effectiveType).GetValue(0);
            if (typeof(IList).IsAssignableFrom(type))
                return Activator.CreateInstance(type);

            throw new InvalidOperationException(
                $"The spike needs a sentinel for `{type}` on a public field.");
        }

        private static void AssertFieldByField(object expected, object actual)
        {
            foreach (FieldInfo field in PublicInstanceFields(expected.GetType()))
            {
                Assert.Equal(
                    ToComparableJson(field.GetValue(expected)),
                    ToComparableJson(field.GetValue(actual)));
            }
        }

        private static string ToComparableJson(object? value)
        {
            if (value == null)
                return "null";

            return JToken.FromObject(value, JsonSerializer.Create(Settings)).ToString(Formatting.None);
        }

        private static IEnumerable<FieldInfo> PublicInstanceFields(Type type)
        {
            for (Type? current = type; current != null; current = current.BaseType)
            {
                foreach (FieldInfo field in current.GetFields(
                    BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    yield return field;
                }
            }
        }
    }
}
