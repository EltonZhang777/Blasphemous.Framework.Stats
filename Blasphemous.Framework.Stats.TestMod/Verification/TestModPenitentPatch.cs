using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.PenitentStats;
using Blasphemous.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using System;
using System.IO;
using System.Text;

namespace Blasphemous.Framework.Stats.TestMod.Verification;

internal sealed class TestModPenitentPatch
{
    internal const string PatchName = "testmod_penitent_owned_critical";
    private const string ResourceName = "Blasphemous.Framework.Stats.TestMod.Verification.testmod_penitent_owned_critical.json";

    /// <summary>True only when the public void registration call returned without throwing; this is not an acceptance claim.</summary>
    internal bool RegistrationCallReturned { get; private set; }
    internal string? FailureReason { get; private set; }

    internal void Register(ModServiceProvider provider, BlasMod mod)
    {
        Register(
            patch => provider.RegisterStatsPatch(patch),
            line => ModLog.Info(line, mod),
            line => ModLog.Warn(line, mod));
    }

    internal void Register(
        Action<PenitentStatsPatch> registerPatch,
        Action<string> logInfo,
        Action<string> logWarning)
    {
        RegistrationCallReturned = false;
        FailureReason = null;
        try
        {
            if (registerPatch == null) throw new ArgumentNullException(nameof(registerPatch));
            if (logInfo == null) throw new ArgumentNullException(nameof(logInfo));
            if (logWarning == null) throw new ArgumentNullException(nameof(logWarning));

            PenitentStatsPatch patch = LoadEmbeddedPatch();
            if (patch == null || patch.name != PatchName)
            {
                throw new InvalidOperationException("The loaded JSON patch did not have the expected name '" + PatchName + "'.");
            }

            registerPatch(patch);
            RegistrationCallReturned = true;
            logInfo(
                "[StatsCheck] scenario=penitent-owned-critical action=startup-registration status=PREPARED patch=\""
                + PatchName + "\" registrationCallReturned=true classification=test-only-manual-penitent-patch-not-gameplay-pass");
        }
        catch (Exception ex)
        {
            FailureReason = ex.GetType().Name + ": " + ex.Message;
            logWarning(
                "[StatsCheck] scenario=penitent-owned-critical action=startup-registration status=PENDING patch=\""
                + PatchName + "\" reason=\"" + FailureReason.Replace("\"", "'") + "\"");
        }
    }

    internal static PenitentStatsPatch LoadEmbeddedPatch()
    {
        string json = ReadEmbeddedJson();
        JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
        PenitentStatsPatch? patch = JsonConvert.DeserializeObject<PenitentStatsPatch>(json, settings);
        if (patch == null)
        {
            throw new InvalidOperationException("Embedded JSON resource '" + ResourceName + "' deserialized to null.");
        }

        return patch;
    }

    private static string ReadEmbeddedJson()
    {
        using (Stream stream = typeof(TestModPenitentPatch).Assembly.GetManifestResourceStream(ResourceName))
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
