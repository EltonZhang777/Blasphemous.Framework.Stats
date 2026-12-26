global using BlasAttribute = Framework.FrameworkCore.Attributes.Logic.Attribute;
global using UObject = UnityEngine.Object;
using Blasphemous.CheatConsole;
using Blasphemous.Framework.Stats.Commands;
using Blasphemous.Framework.Stats.ItemExtensions;
using Blasphemous.Framework.Stats.Patches;
using Blasphemous.Framework.Stats.Patches.ItemPatches;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.EnemyStats;
using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.PenitentStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.ModdingAPI;
using Blasphemous.ModdingAPI.Helpers;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using System.IO;

namespace Blasphemous.Framework.Stats;

/// <summary>
/// Mod that allows other mods to read and write vanilla stats.
/// </summary>
public class StatsFramework : BlasMod
{
    internal static Config Config { get; set; }
    internal string StatsFolder => FileHandler.ModdingFolder + @"stats/";

    /// <summary>
    /// Whether the mechanics patch that lifts <c>VariableAttribute.MaxValue</c> runs.
    /// Resolves to <c>true</c> when the configuration has not been loaded yet, so the prefix is safe before load.
    /// </summary>
    internal static bool UncapMaxValueEnabled => Config?.uncapMaxValue ?? true;

    /// <summary>
    /// Whether the mechanics patch that applies enemy damage reduction runs.
    /// Resolves to <c>true</c> when the configuration has not been loaded yet, so the prefix is safe before load.
    /// </summary>
    internal static bool ApplyEnemyDamageReductionEnabled => Config?.applyEnemyDamageReduction ?? true;

    /// <summary>
    /// Whether the mechanics patch that suppresses the vanilla prolonged-fall forced death runs.
    /// Resolves to <c>true</c> when the configuration has not been loaded yet, so the prefix is safe before load.
    /// </summary>
    internal static bool DisableFallDeathProtectionEnabled => Config?.disableFallDeathProtection ?? true;

    internal delegate void StandardEvent();
    internal event StandardEvent OnLateUpdateEvent;

    private static bool _firstLevelLoadedFlag = false;

    internal StatsFramework()
        : base(ModInfo.MOD_ID, ModInfo.MOD_NAME, ModInfo.MOD_AUTHOR, ModInfo.MOD_VERSION)
    {
        // Main.Start constructs Stats on Unity's main thread, before any mod registers services.
        VanillaItemEffectMainThread.CaptureCurrentThread();
    }

    /// <inheritdoc/>
    protected override void OnInitialize()
    {
        //LocalizationHandler.RegisterDefaultLanguage("en");
        Config = ConfigHandler.Load<Config>();

        // Save once after loading so a missing or empty file is materialized with all three switches at their defaults.
        // There is deliberately no save on exit: the configuration is read once at startup, and saving at exit
        // would overwrite a hand-edited file with the values this session loaded.
        ConfigHandler.Save(Config);

        ModLog.Info($"Mechanics patches: {nameof(Config.uncapMaxValue)}={UncapMaxValueEnabled}, {nameof(Config.applyEnemyDamageReduction)}={ApplyEnemyDamageReductionEnabled}, {nameof(Config.disableFallDeathProtection)}={DisableFallDeathProtectionEnabled}");

        if (!Directory.Exists(StatsFolder))
        {
            Directory.CreateDirectory(StatsFolder);
        }
    }

    /// <inheritdoc/>
    protected override void OnRegisterServices(ModServiceProvider provider)
    {
        provider.RegisterCommand(new PenitentStatsCommand());
        provider.RegisterCommand(new StatsPatchCommand());

        JsonSerializerSettings jsonSerializerSettings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
#if DEBUG
        provider.RegisterStatsPatch(FileHandler.LoadDataAsJson<PenitentStatsPatch>("test_patch_penitent.json", jsonSerializerSettings));
        provider.RegisterStatsPatch(FileHandler.LoadDataAsJson<EnemyStatsPatch>("test_patch_enemy.json", jsonSerializerSettings));
        provider.RegisterStatsPatch(FileHandler.LoadDataAsJson<InventoryItemStatsPatch>("test_patch_items.json", jsonSerializerSettings));
        provider.RegisterStatsPatch(FileHandler.LoadDataAsJson<InventoryItemStatsPatch>("test_patch_prayer.json", jsonSerializerSettings));
#endif
    }

    /// <inheritdoc/>
    protected override void OnLateUpdate()
    {
        OnLateUpdateEvent?.Invoke();
    }

    /// <inheritdoc/>
    protected override void OnLevelLoaded(string oldLevel, string newLevel)
    {
        if (SceneHelper.GameSceneLoaded)
        {
            if (!_firstLevelLoadedFlag)
            {
                _firstLevelLoadedFlag = true;

                // Do initialization work when a game scene is loaded for the first time
                PenitentLightBeamEffect_OnApplyEffect_Hit_Patch.GetTintMaterial();
            }

            PatchController.PatchAllStats();
        }
    }
}
