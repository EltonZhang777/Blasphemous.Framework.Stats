using Blasphemous.CheatConsole;
using Blasphemous.Framework.Stats.TestMod.Effects;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.Framework.Stats.TestMod.RelicVerification;
using Blasphemous.Framework.Stats.TestMod.Verification;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using Blasphemous.ModdingAPI;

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

    internal TestMod()
        : base(ModInfo.ModId, ModInfo.ModName, ModInfo.ModAuthor, ModInfo.ModVersion)
    {
        RelicHarness = new RelicVerificationSession(new UnityRelicVerificationIO(), ModInfo.ModId);
        RelicBellInvalidCarrier = RelicBellScenarioCatalog.CreateInvalidCarrierPatch();
        RelicBellHarness = new RelicBellVerificationSession(
            new UnityRelicBellVerificationIO(), ModInfo.ModId, RelicBellInvalidCarrier);
    }

    protected override void OnInitialize()
    {
        HostEvents.Record("ModInitialized", string.Empty, string.Empty);
    }

    protected override void OnRegisterServices(ModServiceProvider provider)
    {
        provider.RegisterCommand(new Commands.TestModCommand(this));
        Registrations = TestModRegistrations.Register(provider, this, ProbeJournal.Shared);
        JsonPatch.Register(provider, this);
        // Public registration only; activation stays manual and external. The invalid carrier starts
        // with no rules and is armed only by an explicit statstest relicbell arm-invalid command.
        provider.RegisterStatsPatch(RelicBellScenarioCatalog.CreateValidPatch());
        provider.RegisterStatsPatch(RelicBellInvalidCarrier);
        RelicBellPatchRegistrationCallReturned = true;
        RelicBellHarness.RegistrationCallReturned = true;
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
