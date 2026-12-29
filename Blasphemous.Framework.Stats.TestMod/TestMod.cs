using Blasphemous.CheatConsole;
using Blasphemous.Framework.Stats.TestMod.Effects;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.Framework.Stats.TestMod.RelicVerification;
using Blasphemous.Framework.Stats.TestMod.Verification;
using Blasphemous.ModdingAPI;

namespace Blasphemous.Framework.Stats.TestMod;

internal sealed class TestMod : BlasMod
{
    internal HostTrace HostEvents { get; } = new HostTrace();
    internal TestModRegistrationReport Registrations { get; private set; } =
        new TestModRegistrationReport(new AcceptedRegistration[0], new DiagnosticRegistration[0]);
    internal TestModJsonPatch JsonPatch { get; } = new TestModJsonPatch();
    internal RelicVerificationSession RelicHarness { get; }

    internal TestMod()
        : base(ModInfo.ModId, ModInfo.ModName, ModInfo.ModAuthor, ModInfo.ModVersion)
    {
        RelicHarness = new RelicVerificationSession(new UnityRelicVerificationIO(), ModInfo.ModId);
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
