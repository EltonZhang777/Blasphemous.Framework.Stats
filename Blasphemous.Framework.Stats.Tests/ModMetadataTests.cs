using System;
using System.IO;
using System.Reflection;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Checks the external identity of the Stats Framework mod assembly: the assembly
    /// name, the loaded file name, and the metadata baked into the generated ModInfo type.
    /// </summary>
    public sealed class ModMetadataTests
    {
        [Fact]
        public void ModMetadataMatchesAssemblyIdentity()
        {
            Assembly assembly = typeof(Blasphemous.Framework.Stats.StatsFramework).Assembly;

            Assert.Equal("StatsFramework", assembly.GetName().Name);
            Assert.Equal("StatsFramework.dll", Path.GetFileName(assembly.Location));

            Assert.Equal("Blasphemous.Framework.Stats", ModInfo.MOD_ID);
            Assert.Equal("Stats Framework", ModInfo.MOD_NAME);
            Assert.Equal("NewbieElton", ModInfo.MOD_AUTHOR);
            Assert.True(Version.TryParse(ModInfo.MOD_VERSION, out _), "MOD_VERSION must be a parseable version.");
        }
    }
}
