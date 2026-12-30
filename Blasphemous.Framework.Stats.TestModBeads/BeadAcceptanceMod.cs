using Blasphemous.Framework.Stats.TestModBeads.Commands;
using Blasphemous.Framework.Stats.TestModBeads.Runtime;
using Blasphemous.CheatConsole;
using Blasphemous.ModdingAPI;

namespace Blasphemous.Framework.Stats.TestModBeads;

internal sealed class BeadAcceptanceMod : BlasMod
{
    private readonly BeadAcceptanceRuntime _runtime;

    internal BeadAcceptanceMod()
        : base(ModInfo.ModId, ModInfo.ModName, ModInfo.ModAuthor, ModInfo.ModVersion)
    {
        _runtime = new BeadAcceptanceRuntime(this);
    }

    protected override void OnRegisterServices(ModServiceProvider provider)
    {
        provider.RegisterCommand(new BeadAcceptanceCommand(_runtime, line => ModLog.Info(line, this)));
        _runtime.Register(provider);
    }

    protected override void OnLateUpdate()
    {
        _runtime.OnLateUpdate();
    }

    protected override void OnLevelLoaded(string oldLevel, string newLevel)
    {
        _runtime.OnLevelLoaded(oldLevel, newLevel);
    }

    protected override void OnNewGame()
    {
        _runtime.OnNewGame();
    }

    protected override void OnLoadGame()
    {
        _runtime.OnLoadGame();
    }

    protected override void OnExitGame()
    {
        _runtime.OnExitGame();
    }

    protected override void OnDispose()
    {
        _runtime.OnDispose();
    }
}
