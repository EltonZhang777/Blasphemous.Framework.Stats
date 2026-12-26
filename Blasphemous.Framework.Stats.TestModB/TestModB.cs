using Blasphemous.CheatConsole;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.Framework.Stats.TestModB.Commands;
using Blasphemous.Framework.Stats.TestModB.Effects;
using Blasphemous.ModdingAPI;

namespace Blasphemous.Framework.Stats.TestModB;

internal sealed class TestModB : BlasMod
{
    internal TestModBRegistrationReport Registrations { get; private set; } =
        new TestModBRegistrationReport(new AdditiveRegistrationRecord[0], null);

    internal TestModB()
        : base(ModInfo.ModId, ModInfo.ModName, ModInfo.ModAuthor, ModInfo.ModVersion)
    {
    }

    protected override void OnInitialize()
    {
        ModLog.Info("[StatsBHost] event=ModInitialized owner=\"" + Id
            + "\" dependencyA=\"" + ModInfo.DependencyAModId
            + "\" dependencyAVersion=\"" + ModInfo.DependencyAVersion
            + "\" identity=\"external-test-consumer-B\" declaredLoadOrder=\"after-TestMod-A-plugin\""
            + " classification=\"host-initialize-marker-only\"", this);
    }

    protected override void OnRegisterServices(ModServiceProvider provider)
    {
        provider.RegisterCommand(new TestModBCommand(this));
        Registrations = TestModBRegistrations.Register(provider, this, ProbeJournal.Shared);
        ModLog.Info("[StatsBRegistration] event=Summary owner=\"" + Id
            + "\" additiveCandidateCalls=" + Registrations.Additive.Count
            + " conflictClaimCalls=" + (Registrations.Conflict == null ? 0 : 1)
            + " classification=registration-call-signals-only-not-acceptance-proof", this);
    }
}
