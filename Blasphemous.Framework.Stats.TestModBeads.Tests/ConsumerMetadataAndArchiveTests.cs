using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Xml.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.TestModBeads.Tests;

/// <summary>
/// Offline build-artifact and metadata checks only. Loading an assembly in this test process is not
/// a game observation and can never establish a gameplay acceptance PASS.
/// </summary>
public class ConsumerMetadataAndArchiveTests
{
    // Paths come from MSBuild-resolved, overridable BeadAcceptance* properties baked into assembly
    // metadata at build time. Environment variables with the BEAD_ACCEPTANCE_* names can override
    // them at test-run time without assuming a fixed bin/Release or publish location.
    private static readonly string Root = ResolvePath("BeadAcceptance.RepositoryRoot", "BEAD_ACCEPTANCE_REPOSITORY_ROOT", FindRepositoryRoot);
    private static readonly string ConsumerDirectory = ResolvePath("BeadAcceptance.ConsumerDirectory", "BEAD_ACCEPTANCE_CONSUMER_DIRECTORY",
        () => Path.Combine(Root, "Blasphemous.Framework.Stats.TestModBeads"));
    private static readonly string ConsumerAssemblyPath = ResolvePath("BeadAcceptance.ConsumerAssemblyPath", "BEAD_ACCEPTANCE_CONSUMER_ASSEMBLY_PATH",
        () => Path.Combine(ConsumerDirectory, "bin", "Release", "Blasphemous.Framework.Stats.TestModBeads.dll"));
    private static readonly string ConsumerZipPath = ResolvePath("BeadAcceptance.ConsumerArchivePath", "BEAD_ACCEPTANCE_CONSUMER_ARCHIVE_PATH",
        () => Path.Combine(ConsumerDirectory, "publish", "Blasphemous.Framework.Stats.TestModBeads.zip"));
    private static readonly string ProductionDirectory = ResolvePath("BeadAcceptance.ProductionDirectory", "BEAD_ACCEPTANCE_PRODUCTION_DIRECTORY",
        () => Path.Combine(Root, "Blasphemous.Framework.Stats"));
    private static readonly string ProductionAssemblyPath = ResolvePath("BeadAcceptance.ProductionAssemblyPath", "BEAD_ACCEPTANCE_PRODUCTION_ASSEMBLY_PATH",
        () => Path.Combine(ProductionDirectory, "bin", "Release", "StatsFramework.dll"));
    private static readonly string ProductionZipPath = ResolvePath("BeadAcceptance.ProductionArchivePath", "BEAD_ACCEPTANCE_PRODUCTION_ARCHIVE_PATH",
        () => Path.Combine(Root, "publish", "StatsFramework.zip"));
    private static readonly string NewbieLibraryPath = Path.Combine(
        Path.GetDirectoryName(ConsumerAssemblyPath) ?? ConsumerDirectory, "Blasphemous.NewbieEltonLibs.dll");

    private static Assembly LoadConsumer()
    {
        Assert.True(File.Exists(ConsumerAssemblyPath), "The resolved consumer assembly must exist: " + ConsumerAssemblyPath);
        return Assembly.LoadFrom(ConsumerAssemblyPath);
    }

    [Fact]
    public void ConsumerAssembly_IsIndependentOptInNet35Plugin()
    {
        Assembly assembly = LoadConsumer();
        AssemblyName name = assembly.GetName();
        Assert.Equal("Blasphemous.Framework.Stats.TestModBeads", name.Name);
        Assert.Equal(new Version(0, 1, 0, 0), name.Version);
        Assert.Equal("v2.0.50727", assembly.ImageRuntimeVersion);
        Assert.Equal("0.1.0", assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion?.Split('+')[0]);
        Assert.Empty(assembly.GetCustomAttributesData().Where(attribute => attribute.AttributeType.Name == "InternalsVisibleToAttribute"));

        string[] references = assembly.GetReferencedAssemblies().Select(reference => reference.Name ?? string.Empty).ToArray();
        Assert.Contains("StatsFramework", references);
        Assert.DoesNotContain(references, reference => reference.StartsWith("xunit", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(references, reference => reference.StartsWith("Microsoft.NET.Test.Sdk", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(references, reference => string.Equals(reference, "Blasphemous.Framework.Stats.TestMod", StringComparison.Ordinal));
        Assert.DoesNotContain(references, reference => reference.IndexOf("TestModBeads.Tests", StringComparison.Ordinal) >= 0);
    }

    [Fact]
    public void ConsumerPlugin_HasOwnIdentityAndDependency_NotReusedTestModIdentity()
    {
        Assembly assembly = LoadConsumer();
        Type main = assembly.GetType("Blasphemous.Framework.Stats.TestModBeads.Main", false)!;
        Assert.NotNull(main);
        Assert.True(main.IsNotPublic);
        Assert.True(main.IsSealed);
        Assert.Equal("BaseUnityPlugin", main.BaseType!.Name);
        CustomAttributeData plugin = main.GetCustomAttributesData().Single(attribute => attribute.AttributeType.Name == "BepInPlugin");
        Assert.Equal("Blasphemous.Framework.Stats.TestModBeads", plugin.ConstructorArguments[0].Value);
        Assert.Equal("Stats Framework Bead Acceptance Consumer", plugin.ConstructorArguments[1].Value);
        Assert.Equal("0.1.0", plugin.ConstructorArguments[2].Value);
        CustomAttributeData dependency = main.GetCustomAttributesData().Single(attribute => attribute.AttributeType.Name == "BepInDependency");
        Assert.Equal("Blasphemous.ModdingAPI", dependency.ConstructorArguments[0].Value);
        Assert.Equal("3.0.1", dependency.ConstructorArguments[1].Value);

        Type mod = assembly.GetType("Blasphemous.Framework.Stats.TestModBeads.BeadAcceptanceMod", false)!;
        Assert.NotNull(mod);
        Assert.True(mod.IsNotPublic);
        Assert.True(mod.IsSealed);
        Assert.Equal("BlasMod", mod.BaseType!.Name);
        Assert.Equal(assembly, mod.Assembly);

        Type command = assembly.GetType("Blasphemous.Framework.Stats.TestModBeads.Commands.BeadAcceptanceCommand", false)!;
        Assert.NotNull(command);
        Assert.True(command.IsNotPublic);
        Assert.Equal("AutoModCommand", command.BaseType!.Name);
    }

    [Fact]
    public void ConsumerPublicSurface_IsOnlyPureEvidenceAndVerdictLogic()
    {
        Assembly assembly = LoadConsumer();
        Type[] exported = assembly.GetExportedTypes().OrderBy(type => type.Name, StringComparer.Ordinal).ToArray();
        Assert.NotEmpty(exported);
        Assert.All(exported, type => Assert.Equal("Blasphemous.Framework.Stats.TestModBeads.Core", type.Namespace));
        Assert.Equal(new[]
        {
            "AcceptanceEvidence", "AcceptanceVerdict", "AcceptanceVerdictPolicy", "CheckStatus", "EvidenceReport", "EvidenceText", "FactCheck", "ObservationOrigin", "VerdictDecision"
        }, exported.Select(type => type.Name).ToArray());
        Assert.DoesNotContain(exported, type => type.BaseType?.FullName?.StartsWith("UnityEngine.", StringComparison.Ordinal) == true);
        // The linked pure sources also compile into this test assembly without any game or plugin reference.
        string[] pureTestReferences = typeof(Blasphemous.Framework.Stats.TestModBeads.Core.AcceptanceVerdictPolicy).Assembly
            .GetReferencedAssemblies().Select(reference => reference.Name ?? string.Empty).ToArray();
        Assert.DoesNotContain(pureTestReferences, reference => reference.IndexOf("StatsFramework", StringComparison.OrdinalIgnoreCase) >= 0
            || reference.IndexOf("UnityEngine", StringComparison.OrdinalIgnoreCase) >= 0
            || reference.IndexOf("BepInEx", StringComparison.OrdinalIgnoreCase) >= 0
            || reference.IndexOf("ModdingAPI", StringComparison.OrdinalIgnoreCase) >= 0
            || reference.IndexOf("NewbieEltonLibs", StringComparison.OrdinalIgnoreCase) >= 0
            || reference.IndexOf("Assembly-CSharp", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    [Fact]
    public void ConsumerProject_IsStandaloneNet35OptInPackagingWithOnlyProductionProjectReference()
    {
        string projectPath = Path.Combine(ConsumerDirectory, "Blasphemous.Framework.Stats.TestModBeads.csproj");
        XDocument project = XDocument.Load(projectPath);
        string Property(string name) => project.Descendants().Single(element => element.Name.LocalName == name).Value;
        Assert.Equal("net35", Property("TargetFramework"));
        Assert.Equal("0.1.0", Property("Version"));
        Assert.Equal("Blasphemous.Framework.Stats.TestModBeads", Property("TargetName"));
        Assert.Equal("Blasphemous.Framework.Stats.TestModBeads", Property("AssemblyName"));
        Assert.Equal("false", Property("IsPackable"));
        Assert.Equal("false", Property("GeneratePackageOnBuild"));
        Assert.Equal("false", Property("GenerateDocumentationFile"));
        Assert.Contains("$(AssemblyName).zip", Property("PackageFile"));
        XElement[] packages = project.Descendants().Where(element => element.Name.LocalName == "PackageReference").ToArray();
        Assert.DoesNotContain(packages, element => ((string?)element.Attribute("Include"))?.StartsWith("xunit", StringComparison.OrdinalIgnoreCase) == true);
        Assert.DoesNotContain(packages, element => (string?)element.Attribute("Include") == "Blasphemous.Framework.Items");
        Assert.Equal(new[]
        {
            "Blasphemous.GameLibs",
            "Blasphemous.ModdingAPI",
            "Blasphemous.NewbieEltonLibs",
            "Microsoft.NETFramework.ReferenceAssemblies.net35"
        }, packages.Select(element => (string?)element.Attribute("Include")).OrderBy(name => name, StringComparer.Ordinal).ToArray());
        Assert.DoesNotContain(project.ToString(), "Blasphemous.Framework.Stats.TestMod.csproj", StringComparison.OrdinalIgnoreCase);

        XDocument props = XDocument.Load(Path.Combine(ConsumerDirectory, "TargetProjectReference.props"));
        string targetPath = props.Descendants().Single(element => element.Name.LocalName == "TargetProjectPath").Value;
        Assert.Equal(@"..\Blasphemous.Framework.Stats\Blasphemous.Framework.Stats.csproj", targetPath);
        XElement reference = props.Descendants().Single(element => element.Name.LocalName == "ProjectReference");
        Assert.Equal("$(TargetProjectPath)", (string?)reference.Attribute("Include"));
        Assert.DoesNotContain(props.Descendants().Where(element => element.Name.LocalName == "ProjectReference"),
            element => ((string?)element.Attribute("Include"))?.Contains("TestMod") == true);
    }

    [Fact]
    public void ConsumerArchive_HasOwnLayoutAndOnlyItsOwnVerificationAssemblies()
    {
        string consumerBuilt = ConsumerAssemblyPath;
        string statsBuilt = ProductionAssemblyPath;
        string newbieBuilt = NewbieLibraryPath;
        Assert.True(File.Exists(consumerBuilt), "Resolved consumer assembly is required for archive parity: " + consumerBuilt);
        Assert.True(File.Exists(statsBuilt), "Resolved StatsFramework assembly is required for archive parity: " + statsBuilt);
        Assert.True(File.Exists(newbieBuilt), "Resolved NewbieEltonLibs copy is required for archive parity.");

        Dictionary<string, byte[]> archive = ReadZip(ConsumerZipPath);
        Assert.Equal(new[]
        {
            "plugins/Blasphemous.Framework.Stats.TestModBeads.dll",
            "plugins/Blasphemous.NewbieEltonLibs.dll",
            "plugins/StatsFramework.dll"
        }, archive.Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray());
        Assert.All(archive.Values, bytes => Assert.NotEmpty(bytes));
        Assert.Equal(File.ReadAllBytes(consumerBuilt), archive["plugins/Blasphemous.Framework.Stats.TestModBeads.dll"]);
        Assert.Equal(File.ReadAllBytes(statsBuilt), archive["plugins/StatsFramework.dll"]);
        Assert.Equal(File.ReadAllBytes(newbieBuilt), archive["plugins/Blasphemous.NewbieEltonLibs.dll"]);
        Assert.DoesNotContain(archive.Keys, name => name.StartsWith("data/", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(archive.Keys, name => name.IndexOf("Items", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("GameLibs", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("ModdingAPI", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("CheatConsole", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("xunit", StringComparison.OrdinalIgnoreCase) >= 0);

        byte[] ownBytes = archive["plugins/Blasphemous.Framework.Stats.TestModBeads.dll"];
        string ownAscii = Encoding.ASCII.GetString(ownBytes);
        Assert.True(ownAscii.IndexOf("Blasphemous.Framework.Stats.TestModBeads", StringComparison.Ordinal) >= 0);
        string ownUnicode = Encoding.Unicode.GetString(ownBytes);
        Assert.True(ownUnicode.IndexOf("beadaccept177", StringComparison.Ordinal) >= 0);
        Assert.True(ownUnicode.IndexOf("bead-unconditional-rb06-strength-rewrite", StringComparison.Ordinal) >= 0);
        Assert.True(ownAscii.IndexOf("Blasphemous.Framework.Stats.TestMod.", StringComparison.Ordinal) < 0,
            "The consumer archive must not contain the REL TestMod A/B identity prefix.");
    }

    [Fact]
    public void ProductionArchive_RemainsTheExactExistingPayloadAndExcludesConsumer()
    {
        Dictionary<string, byte[]> production = ReadZip(ProductionZipPath);
        Assert.Equal(new[]
        {
            "data/Stats Framework/test_patch_enemy.json",
            "data/Stats Framework/test_patch_items.json",
            "data/Stats Framework/test_patch_penitent.json",
            "data/Stats Framework/test_patch_prayer.json",
            "plugins/Blasphemous.NewbieEltonLibs.dll",
            "plugins/StatsFramework.dll"
        }, production.Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray());
        Assert.All(production.Values, bytes => Assert.NotEmpty(bytes));
        string lowerNames = string.Join("|", production.Keys).ToLowerInvariant();
        Assert.DoesNotContain("testmod", lowerNames);
        Assert.DoesNotContain("beadaccept", lowerNames);
        Assert.DoesNotContain("acceptance", lowerNames);
        Assert.DoesNotContain("xunit", lowerNames);
        string statsText = Encoding.ASCII.GetString(production["plugins/StatsFramework.dll"]);
        Assert.True(statsText.IndexOf("Blasphemous.Framework.Stats.TestModBeads", StringComparison.Ordinal) < 0);
        Assert.True(statsText.IndexOf("bead-acceptance-rb06-strength-rewrite-177", StringComparison.Ordinal) < 0);
        Assert.True(statsText.IndexOf("beadaccept177", StringComparison.Ordinal) < 0);
        Assert.True(statsText.IndexOf("BeadAcceptanceRuntime", StringComparison.Ordinal) < 0);

        Dictionary<string, byte[]> consumer = ReadZip(ConsumerZipPath);
        byte[] consumerAssembly = consumer["plugins/Blasphemous.Framework.Stats.TestModBeads.dll"];
        Assert.DoesNotContain(production.Values, bytes => bytes.SequenceEqual(consumerAssembly));
        Assert.Equal(production["plugins/StatsFramework.dll"], File.ReadAllBytes(ProductionAssemblyPath));
    }

    [Fact]
    public void ProductionAssembly_DoesNotReferenceOrContainConsumerCommandsOrRuntime()
    {
        Assert.True(File.Exists(ProductionAssemblyPath), "The resolved production assembly must exist: " + ProductionAssemblyPath);
        Assembly production = Assembly.LoadFrom(ProductionAssemblyPath);
        string[] references = production.GetReferencedAssemblies().Select(reference => reference.Name ?? string.Empty).ToArray();
        Assert.DoesNotContain(references, reference => reference.IndexOf("TestModBeads", StringComparison.OrdinalIgnoreCase) >= 0);
        Assert.DoesNotContain(references, reference => reference.IndexOf("xunit", StringComparison.OrdinalIgnoreCase) >= 0);
        Assert.Empty(production.GetCustomAttributesData().Where(attribute => attribute.AttributeType.Name == "InternalsVisibleToAttribute"
            && attribute.ConstructorArguments.Any(argument => argument.Value?.ToString()?.IndexOf("TestModBeads", StringComparison.OrdinalIgnoreCase) >= 0)));
        byte[] bytes = File.ReadAllBytes(ProductionAssemblyPath);
        string text = Encoding.ASCII.GetString(bytes);
        Assert.True(text.IndexOf("Blasphemous.Framework.Stats.TestModBeads", StringComparison.Ordinal) < 0);
        Assert.True(text.IndexOf("beadaccept177", StringComparison.Ordinal) < 0);
        Assert.True(text.IndexOf("bead-acceptance-rb06-strength-rewrite-177", StringComparison.Ordinal) < 0);
        Assert.True(text.IndexOf("BeadAcceptanceMod", StringComparison.Ordinal) < 0);
    }

    [Fact]
    public void SharedProjectsAndSolution_AreNotModifiedToIncludeConsumerOrTestProject()
    {
        string solution = File.ReadAllText(Path.Combine(Root, "Blasphemous.Framework.Stats.sln"));
        Assert.DoesNotContain("TestModBeads", solution, StringComparison.OrdinalIgnoreCase);
        string productionProject = File.ReadAllText(Path.Combine(ProductionDirectory, "Blasphemous.Framework.Stats.csproj"));
        Assert.DoesNotContain("TestModBeads", productionProject, StringComparison.OrdinalIgnoreCase);
        string productionSource = string.Join("\n", Directory.EnumerateFiles(ProductionDirectory, "*.cs", SearchOption.AllDirectories)
            .Where(path => !IsBuildOutput(path))
            .Select(File.ReadAllText));
        Assert.DoesNotContain("TestModBeads", productionSource, StringComparison.Ordinal);
        Assert.DoesNotContain("beadaccept177", productionSource, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("BeadAcceptanceRuntime", productionSource, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(ProductionDirectory, "TargetProjectReference.props")));
    }

    private static bool IsBuildOutput(string path)
    {
        string[] segments = path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return segments.Any(segment => string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
            || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase));
    }

    private static Dictionary<string, byte[]> ReadZip(string path)
    {
        Assert.True(File.Exists(path), "The resolved archive must exist: " + path);
        Dictionary<string, byte[]> entries = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        using ZipArchive archive = ZipFile.OpenRead(path);
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name)) continue;
            using Stream input = entry.Open();
            using MemoryStream output = new MemoryStream();
            input.CopyTo(output);
            entries.Add(entry.FullName.Replace('\\', '/'), output.ToArray());
        }
        return entries;
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Blasphemous.Framework.Stats.sln")))
                return directory.FullName;
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate the repository root from " + AppContext.BaseDirectory);
    }

    private static string ResolvePath(string metadataKey, string environmentName, Func<string> fallback)
    {
        string? environment = Environment.GetEnvironmentVariable(environmentName);
        if (!string.IsNullOrWhiteSpace(environment)) return Path.GetFullPath(environment);
        AssemblyMetadataAttribute? metadata = typeof(ConsumerMetadataAndArchiveTests).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => string.Equals(attribute.Key, metadataKey, StringComparison.Ordinal));
        if (metadata != null && !string.IsNullOrWhiteSpace(metadata.Value)) return Path.GetFullPath(metadata.Value);
        return Path.GetFullPath(fallback());
    }
}
