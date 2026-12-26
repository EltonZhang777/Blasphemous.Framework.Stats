using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using System;
using System.IO;
using System.Text;

namespace Blasphemous.Framework.Stats.TestMod.Verification;

internal sealed class TestModJsonPatch
{
    internal const string PatchName = "testmod_a_rb01_patch";
    internal const string FileName = PatchName + ".json";
    private const string ResourceName = "Blasphemous.Framework.Stats.TestMod.Verification.testmod_a_rb01_patch.json";

    /// <summary>True only when the public void registration call returned without throwing; this is not an acceptance claim.</summary>
    internal bool RegistrationCallReturned { get; private set; }
    internal string? FailureReason { get; private set; }
    internal string? MaterializedPath { get; private set; }

    internal void Register(ModServiceProvider provider, BlasMod mod)
    {
        try
        {
            string json;
            using (Stream stream = typeof(TestModJsonPatch).Assembly.GetManifestResourceStream(ResourceName))
            {
                if (stream == null)
                {
                    throw new InvalidOperationException("Embedded JSON resource '" + ResourceName + "' was not found.");
                }
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8, true))
                {
                    json = reader.ReadToEnd();
                }
            }
            Directory.CreateDirectory(mod.FileHandler.ContentFolder);
            MaterializedPath = Path.Combine(mod.FileHandler.ContentFolder, FileName);
            File.WriteAllText(MaterializedPath, json, new UTF8Encoding(false));
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
            InventoryItemStatsPatch patch = mod.FileHandler.LoadDataAsJson<InventoryItemStatsPatch>(FileName, settings);
            if (patch == null || patch.name != PatchName)
            {
                throw new InvalidOperationException("The loaded JSON patch did not have the expected name '" + PatchName + "'.");
            }
            provider.RegisterStatsPatch(patch);
            RegistrationCallReturned = true;
            ModLog.Info(
                "[StatsCheck] scenario=jsonpatch action=startup-registration status=PREPARED patch=\""
                + PatchName + "\" materialized=\"" + MaterializedPath
                + "\" registrationCallReturned=true acceptanceProof=unavailable-from-public-void-api classification=test-only-patch-not-gameplay-pass", mod);
        }
        catch (Exception ex)
        {
            FailureReason = ex.GetType().Name + ": " + ex.Message;
            ModLog.Warn(
                "[StatsCheck] scenario=jsonpatch action=startup-registration status=PENDING patch=\""
                + PatchName + "\" reason=\"" + FailureReason.Replace("\"", "'") + "\"", mod);
        }
    }
}
