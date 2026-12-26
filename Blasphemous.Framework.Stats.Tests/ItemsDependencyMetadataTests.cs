using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using Blasphemous.Framework.Stats.ItemExtensions;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Checks the compile-time Items dependency and the actual production package output.
    /// These checks describe the shipped artifact, not a game or load-order result.
    /// </summary>
    public sealed class ItemsDependencyMetadataTests
    {
        private static readonly string[] ExpectedProductionEntries =
        [
            "data/Stats Framework/test_patch_enemy.json",
            "data/Stats Framework/test_patch_items.json",
            "data/Stats Framework/test_patch_penitent.json",
            "data/Stats Framework/test_patch_prayer.json",
            "plugins/Blasphemous.NewbieEltonLibs.dll",
            "plugins/StatsFramework.dll",
        ];

        [Fact]
        public void StatsCompilesAgainstThePinnedItemsContract()
        {
            AssemblyName reference = typeof(StatsFramework).Assembly
                .GetReferencedAssemblies()
                .SingleOrDefault(candidate => candidate.Name == "ItemFramework");

            Assert.NotNull(reference);
            Assert.Equal(new Version(0, 2, 0, 0), reference.Version);
            Assert.True(string.IsNullOrEmpty(reference.CultureName));
            Assert.Empty(reference.GetPublicKeyToken() ?? []);
        }

        [Fact]
        public void ProductionArchiveKeepsItsLayoutAndBundlesNoItemsOrVerificationAssemblies()
        {
            string repositoryRoot = FindRepositoryRoot();
            string archivePath = Path.Combine(repositoryRoot, "publish", "StatsFramework.zip");

            Assert.True(File.Exists(archivePath), $"The production archive was not produced at {archivePath}.");

            using ZipArchive archive = ZipFile.OpenRead(archivePath);
            string[] actualEntries = archive.Entries
                .Select(entry => entry.FullName.Replace('\\', '/'))
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();

            Assert.Equal(ExpectedProductionEntries, actualEntries);
            Assert.DoesNotContain(actualEntries, name =>
                name.IndexOf("ItemFramework", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Blasphemous.Framework.Items", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("TestMod", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf(".Tests", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        [Fact]
        public void StagedProductionTreeMatchesTheArchiveLayout()
        {
            string repositoryRoot = FindRepositoryRoot();
            string stagedRoot = Path.Combine(repositoryRoot, "publish", "StatsFramework");

            Assert.True(Directory.Exists(stagedRoot), $"The staged production tree was not produced at {stagedRoot}.");

            string[] actualEntries = Directory.GetFiles(stagedRoot, "*", SearchOption.AllDirectories)
                .Select(path => path.Substring(stagedRoot.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .Replace('\\', '/'))
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();

            Assert.Equal(ExpectedProductionEntries, actualEntries);
        }

        [Fact]
        public void TheExtensionNamespaceExportsOnlyTheVanillaRegistrationExtension()
        {
            Assembly production = typeof(StatsFramework).Assembly;
            Type[] surfaces = production.GetTypes()
                .Where(type => type.Namespace == "Blasphemous.Framework.Stats.ItemExtensions")
                .ToArray();

            Assert.NotEmpty(surfaces);
            Assert.Equal(
                new[] { typeof(VanillaItemEffectExtensions) },
                production.GetExportedTypes()
                    .Where(type => type.Namespace == "Blasphemous.Framework.Stats.ItemExtensions")
                    .ToArray());
            Assert.All(surfaces.Where(type => type != typeof(VanillaItemEffectExtensions)), type =>
            {
                Assert.False(type.IsPublic, type.FullName);
                Assert.False(type.IsNestedPublic, type.FullName);
            });
        }

        private static string FindRepositoryRoot()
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

            throw new DirectoryNotFoundException("Could not locate the Stats repository root from the test output directory.");
        }
    }
}
