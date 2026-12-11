using BepInEx;
using Blasphemous.ModdingAPI;

namespace Blasphemous.Framework.Stats;

[BepInPlugin(ModInfo.MOD_ID, ModInfo.MOD_NAME, ModInfo.MOD_VERSION)]
[BepInDependency("Blasphemous.ModdingAPI", "3.0.1")]
[BepInDependency("Blasphemous.Framework.UI", "0.2.0")]
[BepInDependency("Blasphemous.Framework.Levels", "0.1.4")]
[BepInDependency("Blasphemous.CheatConsole", "1.1.0")]

internal class Main : BaseUnityPlugin
{
    public static StatsFramework StatsFramework { get; private set; }

    private void Start()
    {
        StatsFramework = new StatsFramework();
    }
}
