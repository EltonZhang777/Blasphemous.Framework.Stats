using BepInEx;

namespace Blasphemous.Framework.Stats.TestModB;

[BepInPlugin(ModInfo.ModId, ModInfo.ModName, ModInfo.ModVersion)]
[BepInDependency("Blasphemous.ModdingAPI", "3.0.1")]
[BepInDependency(ModInfo.DependencyAModId, ModInfo.DependencyAVersion)]
internal sealed class Main : BaseUnityPlugin
{
    private TestModB? _mod;

    private void Start()
    {
        _mod = new TestModB();
        Logger.LogInfo($"[{ModInfo.ModId}] STARTUP_READY");
    }
}
