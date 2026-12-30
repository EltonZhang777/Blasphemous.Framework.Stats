using BepInEx;

namespace Blasphemous.Framework.Stats.TestModBeads;

[BepInPlugin(ModInfo.ModId, ModInfo.ModName, ModInfo.ModVersion)]
[BepInDependency("Blasphemous.ModdingAPI", "3.0.1")]
internal sealed class Main : BaseUnityPlugin
{
    private BeadAcceptanceMod? _mod;

    private void Start()
    {
        _mod = new BeadAcceptanceMod();
        Logger.LogInfo($"[{ModInfo.ModId}] STARTUP_READY opt-in acceptance consumer; startup is not gameplay evidence");
    }
}
