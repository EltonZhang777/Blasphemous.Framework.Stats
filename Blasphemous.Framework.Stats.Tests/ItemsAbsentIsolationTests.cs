using System;
using System.IO;
using System.Reflection;
using System.Threading;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    public sealed class ItemsAbsentIsolationTests
    {
        [Fact]
        public void CoreTypesAndTheJsonPatchPathWorkInAnApplicationBaseWithoutItems()
        {
            RunIsolatedScenario(installIncompatibleItems: false);
        }

        [Fact]
        public void CoreTypesAndTheJsonPatchPathWorkWithAnIncompatibleItemsIdentityInstalled()
        {
            RunIsolatedScenario(installIncompatibleItems: true);
        }

        private static void RunIsolatedScenario(bool installIncompatibleItems)
        {
            string testOutput = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string temporaryRoot = Path.Combine(Path.GetTempPath(), "StatsFramework-isolated-" + Guid.NewGuid().ToString("N"));
            string applicationBase = Path.Combine(temporaryRoot, "app");
            Directory.CreateDirectory(applicationBase);
            AppDomain? domain = null;

            try
            {
                CopyRuntimeWithoutItems(testOutput, applicationBase);
                Assert.False(File.Exists(Path.Combine(applicationBase, "ItemFramework.dll")));
                if (installIncompatibleItems)
                {
                    string incompatiblePath = Path.Combine(applicationBase, "ItemFramework.dll");
                    FakeItemsContract.SaveIncompatibleIdentityOnDisk(incompatiblePath);
                    Assert.Equal(new Version(0, 1, 0, 0), AssemblyName.GetAssemblyName(incompatiblePath).Version);
                }

                var setup = new AppDomainSetup { ApplicationBase = applicationBase };
                string hostConfiguration = AppDomain.CurrentDomain.SetupInformation.ConfigurationFile;
                if (!string.IsNullOrEmpty(hostConfiguration) && File.Exists(hostConfiguration))
                {
                    string isolatedConfiguration = Path.Combine(applicationBase, "IsolatedCoreProbe.config");
                    File.Copy(hostConfiguration, isolatedConfiguration);
                    setup.ConfigurationFile = isolatedConfiguration;
                }

                domain = AppDomain.CreateDomain(
                    installIncompatibleItems ? "StatsFrameworkWithIncompatibleItems" : "StatsFrameworkWithoutItems",
                    null,
                    setup);
                var probe = (IsolatedCoreProbe)domain.CreateInstanceAndUnwrap(
                    typeof(IsolatedCoreProbe).Assembly.FullName ?? string.Empty,
                    typeof(IsolatedCoreProbe).FullName ?? string.Empty);

                Assert.Equal(
                    "PASS",
                    installIncompatibleItems ? probe.RunWithIncompatibleItemsAssembly() : probe.RunWithoutItemsAssembly());
            }
            finally
            {
                if (domain != null)
                {
                    AppDomain.Unload(domain);
                }

                DeleteTemporaryDirectory(temporaryRoot);
            }
        }

        private static void CopyRuntimeWithoutItems(string source, string destination)
        {
            string prefix = source + Path.DirectorySeparatorChar;
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                if (string.Equals(Path.GetFileName(file), "ItemFramework.dll", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("Runtime file is outside the test output directory: " + file);
                }

                string target = Path.Combine(destination, file.Substring(prefix.Length));
                Directory.CreateDirectory(Path.GetDirectoryName(target) ?? destination);
                File.Copy(file, target, false);
            }
        }

        private static void DeleteTemporaryDirectory(string path)
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                try
                {
                    if (Directory.Exists(path))
                    {
                        Directory.Delete(path, true);
                    }

                    return;
                }
                catch (IOException) when (attempt < 19)
                {
                    Thread.Sleep(100);
                }
                catch (UnauthorizedAccessException) when (attempt < 19)
                {
                    Thread.Sleep(100);
                }
            }
        }
    }
}
