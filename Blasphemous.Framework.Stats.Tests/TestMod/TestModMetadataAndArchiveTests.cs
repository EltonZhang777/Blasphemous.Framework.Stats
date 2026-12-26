using Blasphemous.Framework.Items;
using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.TestMod.Effects;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.NewbieEltonLibs.Serialization;
using Framework.Inventory;
using Gameplay.GameControllers.Entities;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using System.Xml.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests.TestMod;

public class TestModMetadataAndArchiveTests
{
    private static readonly Assembly TestModAssembly = typeof(EffectProbe).Assembly;

    [Fact]
    public void Assembly_RemainsOptInNet35PluginNotXunitOrProduction()
    {
        Assert.Equal("Blasphemous.Framework.Stats.TestMod", TestModAssembly.GetName().Name);
        Assert.Equal("v2.0.50727", TestModAssembly.ImageRuntimeVersion);
        Assert.DoesNotContain(TestModAssembly.GetReferencedAssemblies(), name => name.Name.StartsWith("xunit", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(TestModAssembly.GetReferencedAssemblies(), name => name.Name.StartsWith("Microsoft.NET.Test.Sdk", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(TestModAssembly.GetCustomAttributesData(), attribute => attribute.AttributeType.Name == "InternalsVisibleToAttribute");

        Type main = TestModAssembly.GetType("Blasphemous.Framework.Stats.TestMod.Main", false)!;
        Assert.NotNull(main);
        Assert.True(main.IsNotPublic);
        Assert.True(main.IsSealed);
        Assert.Equal("BaseUnityPlugin", main.BaseType!.Name);
        CustomAttributeData plugin = main.GetCustomAttributesData()
            .Single(attribute => attribute.AttributeType.Name == "BepInPlugin");
        Assert.Equal("Blasphemous.Framework.Stats.TestMod", plugin.ConstructorArguments[0].Value);
        Assert.Equal("Stats Framework Test Mod", plugin.ConstructorArguments[1].Value);
        Assert.Equal("0.1.0", plugin.ConstructorArguments[2].Value);
        CustomAttributeData dependency = main.GetCustomAttributesData()
            .Single(attribute => attribute.AttributeType.Name == "BepInDependency");
        Assert.Equal("Blasphemous.ModdingAPI", dependency.ConstructorArguments[0].Value);
        Assert.Equal("3.0.1", dependency.ConstructorArguments[1].Value);
        Type mod = TestModAssembly.GetType("Blasphemous.Framework.Stats.TestMod.TestMod", false)!;
        Assert.NotNull(mod);
        Assert.True(mod.IsNotPublic);
        Assert.True(mod.IsSealed);
        Assert.Equal("BlasMod", mod.BaseType!.Name);
        Assert.Equal(mod.Assembly, typeof(EffectProbe).Assembly);
    }

    [Fact]
    public void PublicSurface_ExportsOnlySharedProbingHelpers()
    {
        Type[] exported = TestModAssembly.GetExportedTypes().OrderBy(type => type.Name).ToArray();
        Assert.NotEmpty(exported);
        Assert.All(exported, type => Assert.Equal("Blasphemous.Framework.Stats.TestMod.Probing", type.Namespace));
        Assert.Equal(new[]
        {
            "EffectProbe", "ProbeEvent", "ProbeInspector", "ProbeInstanceSnapshot", "ProbeJournal",
            "ProbeLedger", "ProbeLifecycleSummary", "ProbeStages"
        }, exported.Select(type => type.Name).ToArray());
        Assert.DoesNotContain(exported, type => typeof(ModItemEffect).IsAssignableFrom(type));
        MethodInfo[] ledgerMethods = typeof(ProbeLedger).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        Assert.Equal(new[] { "ReadEvents", "ReadInstances" }, ledgerMethods.Select(method => method.Name).OrderBy(name => name).ToArray());
        Assert.Empty(typeof(ProbeInspector).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly));
        Assert.All(typeof(ProbeInspector).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly),
            method => Assert.Equal(typeof(ProbeInspector), method.DeclaringType));
    }

    [Fact]
    public void ConcreteEffects_UseOnlyPublicItemsBasesAndCoverAllTriggers()
    {
        Type[] testModTypes = TestModAssembly.GetTypes();
        Assert.DoesNotContain(testModTypes, type => type.GetCustomAttributesData().Any(attribute => attribute.AttributeType.Name == "InternalsVisibleToAttribute"));
        Type[] concrete = testModTypes.Where(type => type.IsClass && !type.IsAbstract && typeof(ModItemEffect).IsAssignableFrom(type)).ToArray();
        Type[] publicBases =
        {
            typeof(ModItemEffectOnEquip), typeof(ModItemEffectOnAbility),
            typeof(ModItemEffectOnPrayerUse), typeof(ModItemEffectOnAcquire)
        };
        Assert.All(publicBases, baseType =>
        {
            Assert.True(baseType.IsPublic);
            Assert.Equal("ItemFramework", baseType.Assembly.GetName().Name);
        });
        Assert.Equal(13, concrete.Length);
        Assert.All(concrete, type =>
        {
            Assert.True(type.IsNotPublic);
            Assert.True(type.IsSealed);
            Assert.Contains(type.BaseType!, publicBases);
            Assert.Equal(typeof(ModItemEffect), type.BaseType!.BaseType);
            Assert.Equal("ItemFramework", type.BaseType!.Assembly.GetName().Name);
            Assert.Equal("Blasphemous.Framework.Stats.TestMod.Effects", type.Namespace);
            Assert.DoesNotContain(type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly), method => method.DeclaringType == type);
        });

        Assert.Equal(new[]
        {
            "EquipHE01Effect", "EquipPR01Effect", "EquipRB01Effect", "EquipRE01Effect"
        }, concrete.Where(type => type.BaseType == typeof(ModItemEffectOnEquip) && !type.Name.StartsWith("Reject", StringComparison.Ordinal))
            .Select(type => type.Name).OrderBy(name => name).ToArray());
        Assert.Equal(new[] { "AbilityHealingPositiveRB01Effect", "AbilityHealingZeroRB01Effect" },
            concrete.Where(type => type.BaseType == typeof(ModItemEffectOnAbility)).Select(type => type.Name).OrderBy(name => name).ToArray());
        Assert.Equal(new[] { "PrayerUsePR01ModifiedEffect", "PrayerUsePR01UnmodifiedEffect" },
            concrete.Where(type => type.BaseType == typeof(ModItemEffectOnPrayerUse) && !type.Name.StartsWith("Reject", StringComparison.Ordinal))
                .Select(type => type.Name).OrderBy(name => name).ToArray());
        Assert.Equal(new[] { "AcquireRB01OnceEffect", "AcquireRB01PersistentEffect" },
            concrete.Where(type => type.BaseType == typeof(ModItemEffectOnAcquire)).Select(type => type.Name).OrderBy(name => name).ToArray());
        Assert.Equal(new[] { "RejectAbstractShapeEffect", "RejectLowercaseEquipEffect", "RejectPrayerOnBeadEffect" },
            concrete.Where(type => type.Name.StartsWith("Reject", StringComparison.Ordinal)).Select(type => type.Name).OrderBy(name => name).ToArray());
    }

    [Theory]
    [InlineData("EquipRB01Effect", null, null)]
    [InlineData("EquipPR01Effect", null, null)]
    [InlineData("EquipHE01Effect", null, null)]
    [InlineData("EquipRE01Effect", null, null)]
    [InlineData("AbilityHealingZeroRB01Effect", "Healing", 0f)]
    [InlineData("AbilityHealingPositiveRB01Effect", "Healing", 4f)]
    [InlineData("PrayerUsePR01ModifiedEffect", null, 3f)]
    [InlineData("PrayerUsePR01UnmodifiedEffect", null, 2f)]
    public void AbilityAndPrayerConcreteMetadata_IsExplicitInCompiledOverrides(string className, string? expectedAbilityName, float? expectedEffectTime)
    {
        Type type = TestModAssembly.GetType("Blasphemous.Framework.Stats.TestMod.Effects." + className)!;
        if (expectedAbilityName != null)
        {
            Assert.Equal(expectedAbilityName, ReadConstantGetter(type, "AbilityName"));
        }
        if (expectedEffectTime.HasValue)
        {
            Assert.Equal(expectedEffectTime.Value, Assert.IsType<float>(ReadConstantGetter(type, "EffectTime")));
        }
    }

    [Theory]
    [InlineData("PrayerUsePR01ModifiedEffect", true)]
    [InlineData("PrayerUsePR01UnmodifiedEffect", false)]
    public void PrayerUseDurationChoice_IsExplicitInCompiledOverride(string className, bool expected)
    {
        Type type = TestModAssembly.GetType("Blasphemous.Framework.Stats.TestMod.Effects." + className)!;
        Assert.Equal(expected, Convert.ToBoolean(ReadConstantGetter(type, "UsePrayerDurationModifier")));
    }

    [Theory]
    [InlineData("AcquireRB01OnceEffect", true)]
    [InlineData("AcquireRB01PersistentEffect", false)]
    public void AcquireMode_IsExplicitInCompiledOverride(string className, bool expected)
    {
        Type type = TestModAssembly.GetType("Blasphemous.Framework.Stats.TestMod.Effects." + className)!;
        Assert.Equal(expected, Convert.ToBoolean(ReadConstantGetter(type, "ActivateOnce")));
    }

    [Fact]
    public void EmbeddedJsonPatch_ParsesAsRb01NormalDamageReductionReplacement()
    {
        const string resourceName = "Blasphemous.Framework.Stats.TestMod.Verification.testmod_a_rb01_patch.json";
        Assert.Equal(new[] { resourceName }, TestModAssembly.GetManifestResourceNames().Where(name => name.Contains("testmod_a_rb01_patch")).ToArray());
        using Stream stream = TestModAssembly.GetManifestResourceStream(resourceName)!;
        Assert.NotNull(stream);
        using StreamReader reader = new StreamReader(stream, Encoding.UTF8, true);
        string json = reader.ReadToEnd();
        Assert.Contains("\"name\": \"testmod_a_rb01_patch\"", json);
        Assert.Contains("\"activeType\": \"Manually\"", json);
        Assert.Contains("\"itemId\": \"RB01\"", json);
        Assert.DoesNotContain("\"itemId\": \"RB06\"", json);
        InventoryItemStatsPatch patch = JsonConvert.DeserializeObject<InventoryItemStatsPatch>(
            json, JsonSerializerSettingsFactory.CreateStatsPatchSettings())!;
        Assert.Equal("testmod_a_rb01_patch", patch.name);
        Assert.Equal(BaseStatsPatch.ActiveType.Manually, patch.activeType);
        InventoryItemData item = Assert.Single(patch.statsPatches);
        Assert.Equal("RB01", item.itemId);
        ObjectEffect_StatValues addition = Assert.IsType<ObjectEffect_StatValues>(Assert.Single(item.effectAdditions));
        Assert.Equal(ObjectEffect.EffectType.OnEquip, addition.effectType);
        Assert.Equal(ObjectEffect_Stat.EffectMode.Bonus, addition.effectMode);
        Assert.Equal(EntityStats.StatsTypes.NormalDmgReduction, addition.statType);
        Assert.Equal(EntityStats.StatsTypes.NormalDmgReduction, addition.statValueType);
        Assert.Equal(ObjectEffect_Stat.ValueType.Value, addition.valueType);
        Assert.Equal(0.25f, addition.value);
        Assert.Equal(1f, addition.multiplier);
        Assert.False(addition.useHitAsBaseValue);
        ObjectEffect_StatValues deletion = Assert.IsType<ObjectEffect_StatValues>(Assert.Single(item.effectDeletions));
        Assert.Equal(ObjectEffect_Stat.EffectMode.Bonus, deletion.effectMode);
        Assert.Equal(EntityStats.StatsTypes.NormalDmgReduction, deletion.statType);
        Assert.Equal(0.1f, deletion.value);
        Assert.Equal(1f, deletion.multiplier);
        Assert.DoesNotContain(json.Replace("\r\n", "\n").Split('\n'), line => line.EndsWith(" ", StringComparison.Ordinal) || line.EndsWith("\t", StringComparison.Ordinal));
        Assembly production = typeof(Blasphemous.Framework.Stats.ItemExtensions.VanillaItemEffectExtensions).Assembly;
        Assert.DoesNotContain(production.GetManifestResourceNames(), name => name.IndexOf("testmod", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    [Fact]
    public void ProjectFile_KeepsNet35OptInPackagingWithPublicItemsCompileReferenceOnly()
    {
        XDocument project = XDocument.Load(Path.Combine(FindRepoRoot(),
            "Blasphemous.Framework.Stats.TestMod", "Blasphemous.Framework.Stats.TestMod.csproj"));
        XNamespace ns = project.Root!.Name.Namespace;
        string Property(string name) => project.Descendants(ns + name).Single().Value;
        Assert.Equal("net35", Property("TargetFramework"));
        Assert.Equal("false", Property("IsPackable"));
        Assert.Equal("false", Property("GeneratePackageOnBuild"));
        Assert.Equal("false", Property("GenerateDocumentationFile"));
        Assert.Equal("Blasphemous.Framework.Stats.TestMod", Property("TargetName"));
        XElement items = project.Descendants(ns + "PackageReference")
            .Single(element => (string?)element.Attribute("Include") == "Blasphemous.Framework.Items");
        Assert.Equal("0.2.0", (string?)items.Attribute("Version"));
        Assert.Equal("all", (string?)items.Attribute("PrivateAssets"));
        Assert.Equal("runtime", (string?)items.Attribute("ExcludeAssets"));
        Assert.DoesNotContain(project.Descendants(ns + "PackageReference"), element => ((string?)element.Attribute("Include"))?.StartsWith("xunit", StringComparison.OrdinalIgnoreCase) == true);
    }

    [Fact]
    public void VerificationArchive_HasExactOptInLayoutAndSameBuildAssembliesWithoutItems()
    {
        string root = FindRepoRoot();
        string productionZip = Path.Combine(root, "publish", "StatsFramework.zip");
        string verificationZip = Path.Combine(root, "Blasphemous.Framework.Stats.TestMod", "publish", "Blasphemous.Framework.Stats.TestMod.zip");
        string statsBuilt = Path.Combine(root, "Blasphemous.Framework.Stats", "bin", "Release", "StatsFramework.dll");
        string testModBuilt = Path.Combine(root, "Blasphemous.Framework.Stats.TestMod", "bin", "Release", "Blasphemous.Framework.Stats.TestMod.dll");
        string resolvedNewbie = Path.Combine(root, "Blasphemous.Framework.Stats.TestMod", "bin", "Release", "Blasphemous.NewbieEltonLibs.dll");

        Assert.True(File.Exists(statsBuilt), "Release StatsFramework.dll is required for archive parity.");
        Assert.True(File.Exists(testModBuilt), "Release TestMod A assembly is required for archive parity.");
        Assert.True(File.Exists(resolvedNewbie), "Resolved NewbieEltonLibs runtime assembly copied to Release output is required for archive parity.");
        Dictionary<string, byte[]> verification = ReadZip(verificationZip);
        Assert.Equal(new[]
        {
            "plugins/Blasphemous.Framework.Stats.TestMod.dll", "plugins/Blasphemous.NewbieEltonLibs.dll", "plugins/StatsFramework.dll"
        }, verification.Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray());
        Assert.All(verification.Values, bytes => Assert.NotEmpty(bytes));
        Assert.Equal(File.ReadAllBytes(testModBuilt), verification["plugins/Blasphemous.Framework.Stats.TestMod.dll"]);
        Assert.Equal(File.ReadAllBytes(statsBuilt), verification["plugins/StatsFramework.dll"]);
        Assert.Equal(File.ReadAllBytes(resolvedNewbie), verification["plugins/Blasphemous.NewbieEltonLibs.dll"]);
        Assert.DoesNotContain(verification.Keys, name => name.IndexOf("Items", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("GameLibs", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("ModdingAPI", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("CheatConsole", StringComparison.OrdinalIgnoreCase) >= 0
            || name.StartsWith("data/", StringComparison.OrdinalIgnoreCase));

        Dictionary<string, byte[]> production = ReadZip(productionZip);
        Assert.Equal(new[]
        {
            "data/Stats Framework/test_patch_enemy.json", "data/Stats Framework/test_patch_items.json",
            "data/Stats Framework/test_patch_penitent.json", "data/Stats Framework/test_patch_prayer.json",
            "plugins/Blasphemous.NewbieEltonLibs.dll", "plugins/StatsFramework.dll"
        }, production.Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray());
        Assert.All(production.Values, bytes => Assert.NotEmpty(bytes));
        Assert.Equal(verification["plugins/StatsFramework.dll"], production["plugins/StatsFramework.dll"]);
        Assert.Equal(verification["plugins/Blasphemous.NewbieEltonLibs.dll"], production["plugins/Blasphemous.NewbieEltonLibs.dll"]);
        Assert.DoesNotContain(production.Keys, name => name.IndexOf("TestMod", StringComparison.OrdinalIgnoreCase) >= 0);
        string statsText = Encoding.UTF8.GetString(production["plugins/StatsFramework.dll"]);
        Assert.DoesNotContain("Blasphemous.Framework.Stats.TestMod", statsText);
        Assert.DoesNotContain("Stats.TestMod", statsText);
    }

    private static object? ReadConstantGetter(Type type, string propertyName)
    {
        PropertyInfo property = type.GetProperty(propertyName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)!;
        Assert.NotNull(property);
        MethodInfo getter = property.GetMethod!;
        Assert.Equal(type, getter.DeclaringType);
        byte[] il = getter.GetMethodBody()!.GetILAsByteArray()!;
        int offset = 0;
        while (il[offset] == OpCodes.Nop.Value) offset++;
        int token;
        if (il[offset] == 0xFE)
        {
            short value = BitConverter.ToInt16(il, offset + 1);
            OpCode opCode = MultiByteOpCodes.Single(code => code.Value == value);
            token = BitConverter.ToInt32(il, offset + 2);
            if (opCode == OpCodes.Ldstr) return getter.Module.ResolveString(token);
            throw new InvalidOperationException("Unexpected two-byte opcode in constant getter: " + opCode);
        }
        byte single = il[offset];
        if (single == 0x72) return getter.Module.ResolveString(BitConverter.ToInt32(il, offset + 1));
        if (single == 0x22) return BitConverter.ToSingle(il, offset + 1);
        if (single == 0x23) return BitConverter.ToDouble(il, offset + 1);
        if (single >= 0x16 && single <= 0x1E) return single - 0x16;
        if (single == 0x15) return -1;
        if (single == 0x1F) return (int)(sbyte)il[offset + 1];
        if (single == 0x20) return BitConverter.ToInt32(il, offset + 1);
        throw new InvalidOperationException("Unexpected opcode in constant getter: " + il[offset].ToString("X2"));
    }

    private static readonly OpCode[] MultiByteOpCodes = new[]
    {
        OpCodes.Ldstr
    };

    private static Dictionary<string, byte[]> ReadZip(string path)
    {
        Assert.True(File.Exists(path), "Expected generated archive at " + path);
        Dictionary<string, byte[]> entries = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        using FileStream file = File.OpenRead(path);
        using ZipArchive archive = new ZipArchive(file, ZipArchiveMode.Read);
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            Assert.DoesNotContain("\\", entry.FullName);
            Assert.True(entry.Length > 0, "Unexpected directory or empty entry " + entry.FullName);
            using Stream input = entry.Open();
            using MemoryStream output = new MemoryStream();
            input.CopyTo(output);
            Assert.Equal(entry.Length, output.Length);
            Assert.False(entries.ContainsKey(entry.FullName), "Duplicate zip entry " + entry.FullName);
            entries.Add(entry.FullName, output.ToArray());
        }
        return entries;
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Blasphemous.Framework.Stats.sln")))
            {
                return directory.FullName;
            }
            directory = directory.Parent;
        }
        throw new InvalidOperationException("Could not find repository root from " + AppContext.BaseDirectory);
    }
}
