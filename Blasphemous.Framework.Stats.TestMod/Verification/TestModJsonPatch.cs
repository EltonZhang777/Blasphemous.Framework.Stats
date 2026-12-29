using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.ModdingAPI;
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
    private readonly Func<string, InventoryItemStatsPatch> _loadMaterialized;

    internal TestModJsonPatch()
        : this(LoadMaterializedPatch)
    {
    }

    internal TestModJsonPatch(Func<string, InventoryItemStatsPatch> loadMaterialized)
    {
        _loadMaterialized = loadMaterialized ?? throw new ArgumentNullException(nameof(loadMaterialized));
    }

    /// <summary>True only when the public void registration call returned without throwing; this is not an acceptance claim.</summary>
    internal bool RegistrationCallReturned { get; private set; }
    internal string? FailureReason { get; private set; }
    internal string? MaterializedPath { get; private set; }

    internal void Register(ModServiceProvider provider, BlasMod mod)
    {
        Register(
            mod.FileHandler.ContentFolder,
            patch => provider.RegisterStatsPatch(patch),
            line => ModLog.Info(line, mod),
            line => ModLog.Warn(line, mod));
    }

    internal void Register(
        string contentFolder,
        Action<InventoryItemStatsPatch> registerPatch,
        Action<string> logInfo,
        Action<string> logWarning)
    {
        RegistrationCallReturned = false;
        FailureReason = null;
        MaterializedPath = null;
        try
        {
            if (contentFolder == null) throw new ArgumentNullException(nameof(contentFolder));
            if (registerPatch == null) throw new ArgumentNullException(nameof(registerPatch));
            if (logInfo == null) throw new ArgumentNullException(nameof(logInfo));
            if (logWarning == null) throw new ArgumentNullException(nameof(logWarning));
            string json = ReadEmbeddedJson();
            Directory.CreateDirectory(contentFolder);
            MaterializedPath = Path.Combine(contentFolder, FileName);
            File.WriteAllText(MaterializedPath, json, new UTF8Encoding(false));
            InventoryItemStatsPatch patch = _loadMaterialized(MaterializedPath);
            if (patch == null || patch.name != PatchName)
            {
                throw new InvalidOperationException("The loaded JSON patch did not have the expected name '" + PatchName + "'.");
            }
            registerPatch(patch);
            RegistrationCallReturned = true;
            logInfo(
                "[StatsCheck] scenario=jsonpatch action=startup-registration status=PREPARED patch=\""
                + PatchName + "\" materialized=\"" + MaterializedPath
                + "\" registrationCallReturned=true acceptanceProof=unavailable-from-public-void-api classification=test-only-patch-not-gameplay-pass");
        }
        catch (Exception ex)
        {
            FailureReason = ex.GetType().Name + ": " + ex.Message;
            logWarning(
                "[StatsCheck] scenario=jsonpatch action=startup-registration status=PENDING patch=\""
                + PatchName + "\" reason=\"" + FailureReason.Replace("\"", "'") + "\"");
        }
    }

    internal static InventoryItemStatsPatch LoadMaterializedPatch(string materializedPath)
    {
        if (materializedPath == null) throw new ArgumentNullException(nameof(materializedPath));
        JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
        string json = File.ReadAllText(materializedPath, Encoding.UTF8);
        return JsonConvert.DeserializeObject<InventoryItemStatsPatch>(json, settings)!;
    }

    private static string ReadEmbeddedJson()
    {
        using (Stream stream = typeof(TestModJsonPatch).Assembly.GetManifestResourceStream(ResourceName))
        {
            if (stream == null)
            {
                throw new InvalidOperationException("Embedded JSON resource '" + ResourceName + "' was not found.");
            }
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8, true))
            {
                return reader.ReadToEnd();
            }
        }
    }
}
