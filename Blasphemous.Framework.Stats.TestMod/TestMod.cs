using Blasphemous.CheatConsole;
using Blasphemous.Framework.Stats.TestMod.Effects;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.Framework.Stats.TestMod.RelicVerification;
using Blasphemous.Framework.Stats.TestMod.Verification;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using Blasphemous.ModdingAPI;
using System;

namespace Blasphemous.Framework.Stats.TestMod;

internal sealed class TestMod : BlasMod
{
    internal HostTrace HostEvents { get; } = new HostTrace();
    internal TestModRegistrationReport Registrations { get; private set; } =
        new TestModRegistrationReport(new AcceptedRegistration[0], new DiagnosticRegistration[0]);
    internal TestModJsonPatch JsonPatch { get; } = new TestModJsonPatch();
    internal RelicVerificationSession RelicHarness { get; }
    internal RelicMechanicsPatch RelicBellInvalidCarrier { get; }
    internal RelicBellVerificationSession RelicBellHarness { get; }
    internal bool RelicBellPatchRegistrationCallReturned { get; private set; }
    internal RelicGateScenario RelicGateHarness { get; }
    private ModServiceProvider? _statsPatchProvider;
    internal UnityRelicFieldVerificationIO RelicFieldIO { get; }
    internal RelicFieldVerificationSession RelicFieldHarness { get; }
    internal RelicEffectVerificationSession RelicEffectHarness { get; }

    internal TestMod()
        : base(ModInfo.ModId, ModInfo.ModName, ModInfo.ModAuthor, ModInfo.ModVersion)
    {
        RelicHarness = new RelicVerificationSession(new UnityRelicVerificationIO(), ModInfo.ModId);
        RelicBellInvalidCarrier = RelicBellScenarioCatalog.CreateInvalidCarrierPatch();
        RelicBellHarness = new RelicBellVerificationSession(
            new UnityRelicBellVerificationIO(), ModInfo.ModId, RelicBellInvalidCarrier);
        RelicGateHarness = new RelicGateScenario(new UnityRelicGateScenarioIO(), RequestRelicGatePatch, ModInfo.ModId);
        RelicFieldIO = new UnityRelicFieldVerificationIO();
        RelicFieldHarness = new RelicFieldVerificationSession(RelicFieldIO, ModInfo.ModId);
        RelicEffectHarness = new RelicEffectVerificationSession(new UnityRelicEffectVerificationIO(), ModInfo.ModId);
    }

    protected override void OnInitialize()
    {
        HostEvents.Record("ModInitialized", string.Empty, string.Empty);
    }

    protected override void OnRegisterServices(ModServiceProvider provider)
    {
        _statsPatchProvider = provider;
        provider.RegisterCommand(new Commands.TestModCommand(this));
        RelicGateHarness.RegisterStaticPatches();
        RelicFieldIO.Register(provider);
        Registrations = TestModRegistrations.Register(provider, this, ProbeJournal.Shared);
        JsonPatch.Register(provider, this);
        // Public registration only; activation stays manual and external. The invalid carrier starts
        // with no rules and is armed only by an explicit statstest relicbell arm-invalid command.
        provider.RegisterStatsPatch(RelicBellScenarioCatalog.CreateValidPatch());
        provider.RegisterStatsPatch(RelicBellInvalidCarrier);
        RelicBellPatchRegistrationCallReturned = true;
        RelicBellHarness.RegistrationCallReturned = true;
    }

    private string? RequestRelicGatePatch(RelicMechanicsPatch patch)
    {
        ModServiceProvider? provider = _statsPatchProvider;
        if (provider == null) return "ModServiceProvider-unavailable-outside-OnRegisterServices";
        try
        {
            provider.RegisterStatsPatch(patch);
            return null;
        }
        catch (Exception ex)
        {
            return ex.GetType().Name + ":" + (ex.Message ?? string.Empty);
        }
    }

    protected override void OnDispose()
    {
        HostEvents.Record("ModDispose", string.Empty, string.Empty);
    }

    protected override void OnLevelLoaded(string oldLevel, string newLevel)
    {
        HostEvents.Record("LevelLoaded", oldLevel, newLevel);
    }

    protected override void OnNewGame()
    {
        HostEvents.Record("NewGame", string.Empty, string.Empty);
    }

    protected override void OnLoadGame()
    {
        HostEvents.Record("LoadGame", string.Empty, string.Empty);
    }

    protected override void OnExitGame()
    {
        HostEvents.Record("ExitGame", string.Empty, string.Empty);
    }
}
