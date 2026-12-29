using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Pins the JSON contract of the Values hierarchy: every concrete Values type round-trips
    /// through the real stats-patch serializer settings, the checked-in field manifest matches
    /// the assembly, and no Values type reintroduces an object-parameter accessor.
    /// </summary>
    public sealed class ValuesContractTests
    {
        private static readonly JsonSerializerSettings Settings =
            JsonSerializerSettingsFactory.CreateStatsPatchSettings();

        public static IEnumerable<object[]> ValuesTypeNames()
        {
            return ValuesTypes().Select(type => new object[] { type.FullName! });
        }

        [Theory]
        [MemberData(nameof(ValuesTypeNames))]
        public void ValuesTypeRoundTripsThroughTheStatsPatchSerializer(string typeName)
        {
            Type type = typeof(ObjectEffectValues).Assembly.GetType(typeName, throwOnError: true)!;
            object original = Activator.CreateInstance(type)!;
            FillPublicFields(original);

            string json = JsonConvert.SerializeObject(original, Settings);
            object roundTripped = JsonConvert.DeserializeObject(json, type, Settings)!;

            Assert.Equal(type, roundTripped.GetType());
            AssertFieldByField(original, roundTripped);
        }

        [Fact]
        public void NonGenericJsonTargetStillResolves()
        {
            string qualifiedName =
                "Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.ObjectEffectValues, StatsFramework";
            string json = $"{{\"$type\":\"{qualifiedName}\"}}";

            ObjectEffectValues values =
                JsonConvert.DeserializeObject<ObjectEffectValues>(json, Settings)!;

            Assert.Equal(typeof(ObjectEffectValues), values.GetType());
        }

        [Fact]
        public void FieldManifestMatchesTheAssembly()
        {
            string path = ManifestPath();
            string expected = BuildManifestJson();

            if (Environment.GetEnvironmentVariable("UPDATE_VALUES_MANIFEST") == "1")
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, expected);
            }

            Assert.Equal(Normalize(expected), Normalize(File.ReadAllText(path)));
        }

        [Fact]
        public void NoValuesTypeDeclaresAnObjectAccessor()
        {
            MethodInfo[] objectAccessors = typeof(ObjectEffectValues).Assembly
                .GetTypes()
                .Where(IsValuesType)
                .SelectMany(type => type.GetMethods(
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                .Where(method => (method.Name == "GetValueFrom" || method.Name == "SetValueTo")
                    && method.GetParameters().Length == 1
                    && method.GetParameters()[0].ParameterType == typeof(object))
                .ToArray();

            Assert.True(
                objectAccessors.Length == 0,
                "Object-parameter accessors must live only in the three adapter types, but found: " +
                string.Join(", ", objectAccessors.Select(method => $"{method.DeclaringType!.FullName}.{method.Name}")));
        }

        private static IEnumerable<Type> ValuesTypes()
        {
            return typeof(ObjectEffectValues).Assembly
                .GetTypes()
                .Where(IsValuesType)
                .OrderBy(type => type.FullName, StringComparer.Ordinal);
        }

        private static bool IsValuesType(Type type)
        {
            return type.IsClass
                && !type.IsAbstract
                && type.Name.EndsWith("Values", StringComparison.Ordinal)
                && type.Namespace?.StartsWith("Blasphemous.Framework.Stats", StringComparison.Ordinal) == true;
        }

        private static void FillPublicFields(object instance)
        {
            FillPublicFields(instance, depth: 0);
        }

        private static void FillPublicFields(object instance, int depth)
        {
            int index = 0;
            foreach (FieldInfo field in PublicInstanceFields(instance.GetType()))
            {
                field.SetValue(instance, Sentinel(field.FieldType, index++, depth));
            }
        }

        private static object? Sentinel(Type type, int index, int depth)
        {
            Type effectiveType = Nullable.GetUnderlyingType(type) ?? type;

            if (effectiveType == typeof(string))
                return $"sentinel-{index}";
            if (effectiveType == typeof(bool))
                return true;
            if (effectiveType == typeof(float))
                return 1.25f + index;
            if (effectiveType == typeof(int))
                return 7 + index;
            if (effectiveType == typeof(long))
                return 11L + index;
            if (effectiveType == typeof(double))
                return 2.5d + index;
            if (effectiveType.IsEnum)
                return Enum.GetValues(effectiveType).GetValue(0);
            if (effectiveType.IsArray)
                return Array.CreateInstance(effectiveType.GetElementType()!, 0);
            if (typeof(IList).IsAssignableFrom(effectiveType))
                return Activator.CreateInstance(effectiveType);
            if (typeof(UnityEngine.Object).IsAssignableFrom(effectiveType))
                return null;

            if (effectiveType.IsValueType)
                return Activator.CreateInstance(effectiveType);

            if (depth >= 2)
                return null;

            ConstructorInfo? constructor = effectiveType.GetConstructor(Type.EmptyTypes);
            if (constructor == null)
                return null;

            try
            {
                object nested = constructor.Invoke(null);
                FillPublicFields(nested, depth + 1);
                return nested;
            }
            catch
            {
                // Some game-side inspector types need a Unity runtime in their constructor. Their
                // fields stay null; the round trip still checks the field shape and name.
                return null;
            }
        }

        private static void AssertFieldByField(object expected, object actual)
        {
            FieldInfo[] fields = PublicInstanceFields(expected.GetType()).ToArray();

            // RelicEffectValues payloads intentionally have zero fields; their exact type is the
            // whole contract. Other Values types are pinned by their field-by-field comparison.
            foreach (FieldInfo field in fields)
            {
                Assert.Equal(
                    ToComparableJson(field.GetValue(expected)),
                    ToComparableJson(field.GetValue(actual)));
            }
        }

        private static string ToComparableJson(object? value)
        {
            return value == null
                ? "null"
                : JsonConvert.SerializeObject(value, Settings);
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

        private static string BuildManifestJson()
        {
            IContractResolver resolver = Settings.ContractResolver ?? new DefaultContractResolver();
            var manifest = ValuesTypes().Select(type => new
            {
                type = type.FullName,
                fields = PublicInstanceFields(type).Select(field =>
                {
                    JsonProperty? property = (resolver.ResolveContract(type) as JsonObjectContract)
                        ?.Properties
                        .FirstOrDefault(candidate => candidate.UnderlyingName == field.Name);
                    return new
                    {
                        name = field.Name,
                        type = TypeDisplayName(field.FieldType),
                        jsonName = property?.PropertyName
                    };
                }).ToArray()
            }).ToArray();

            return JsonConvert.SerializeObject(manifest, Formatting.Indented) + "\n";
        }

        private static string TypeDisplayName(Type type)
        {
            Type? nullableType = Nullable.GetUnderlyingType(type);
            if (nullableType != null)
                return TypeDisplayName(nullableType) + "?";

            if (type.IsArray)
                return TypeDisplayName(type.GetElementType()!) + "[]";

            if (!type.IsGenericType)
                return type.FullName ?? type.Name;

            string name = type.GetGenericTypeDefinition().FullName ?? type.Name;
            int arity = name.IndexOf('`');
            if (arity >= 0)
                name = name.Substring(0, arity);

            return $"{name}<{string.Join(", ", type.GetGenericArguments().Select(TypeDisplayName))}>";
        }

        private static string ManifestPath()
        {
            DirectoryInfo? directory = new(AppContext.BaseDirectory);
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Blasphemous.Framework.Stats.sln")))
            {
                directory = directory.Parent;
            }

            if (directory == null)
                throw new InvalidOperationException("Could not locate the repository root from the test output directory.");

            return Path.Combine(directory.FullName, "docs", "values-adapter-field-manifest.json");
        }

        private static string Normalize(string json)
        {
            return json.Replace("\r\n", "\n").TrimEnd();
        }
    }
}
