# Stats Framework

Stats Framework is a framework mod for **Blasphemous 1** that lets other mods read and write vanilla game data. Mods register JSON-defined stat patches for the Penitent One, enemies, and inventory items (Prayers, Rosary Beads, Sword Hearts, and Relics), including item effects and hit values; the framework applies the active patches when a game level loads. It does not add items, enemies, or other content by itself. Blasphemous 2 is not supported.

## Getting the code

Clone the repository and enter it:

```bash
git clone https://github.com/EltonZhang777/Blasphemous.Framework.Stats.git
cd Blasphemous.Framework.Stats
```

The checkout has no submodules and needs no extra bootstrap step. The build produces the installable package at `publish/StatsFramework.zip`; see [Build, test, and deploy](#build-test-and-deploy).

## Prerequisites

### Runtime

Install these before launching the game:

| Component | Minimum version | Notes |
| --- | --- | --- |
| [BepInEx](https://github.com/BepInEx/BepInEx) | 5.4.x (BepInEx 5) | Mod loader |
| [Blasphemous.ModdingAPI](https://github.com/EltonZhang777/Blasphemous.ModdingAPI) | 3.0.1 | Mod lifecycle and service provider |
| Blasphemous.Framework.UI | 0.2.0 | Provides `UIFramework.dll` |
| [Blasphemous.Framework.Levels](https://github.com/EltonZhang777/Blasphemous.Framework.Levels) | 0.1.4 | Provides `LevelFramework.dll`; required by `Blasphemous.NewbieEltonLibs` |
| Blasphemous.CheatConsole | 1.1.0 | Provides `CheatConsole.dll` and the `ModCommand` base class used by this mod's commands |

> [!IMPORTANT]
> `Blasphemous.ModdingAPI`, `Blasphemous.Framework.UI`, `Blasphemous.Framework.Levels`, and `Blasphemous.CheatConsole` are separate mods and are **not** included in `StatsFramework.zip`. [`Main.cs`](Blasphemous.Framework.Stats/Main.cs) declares a `BepInDependency` entry for each; if one is missing, BepInEx refuses to load StatsFramework at startup and reports the missing dependency.

`Blasphemous.NewbieEltonLibs` 0.4.0 is bundled in the package as `plugins/Blasphemous.NewbieEltonLibs.dll`. Do not replace it with another version.

### Build

- Windows (the project targets .NET Framework 3.5 and deploys through a Windows path).
- .NET SDK. The project is tested with **10.0.401**.
- NuGet access to `https://nuget.bepinex.dev/v3/index.json`, already configured in [`Blasphemous.Framework.Stats/NuGet.Config`](Blasphemous.Framework.Stats/NuGet.Config).
- No game installation is needed to compile; game assemblies come from the `Blasphemous.GameLibs` package.

Check the SDK:

```bash
dotnet --version
```

The SDK restores `Microsoft.NETFramework.ReferenceAssemblies.net35` automatically, so a separate .NET Framework 3.5 targeting pack is not required.

## Install and run

1. Install BepInEx 5 for Blasphemous 1.
2. Install `Blasphemous.ModdingAPI`, `Blasphemous.Framework.UI`, `Blasphemous.Framework.Levels`, and `Blasphemous.CheatConsole` into `<game>/Modding/plugins/`. After this step the folder should contain at least:

   ```text
   Modding/plugins/
     UIFramework.dll
     LevelFramework.dll
     CheatConsole.dll
     ModdingAPI.dll
   ```

3. Build the package (see [Build, test, and deploy](#build-test-and-deploy)) or use a package provided by the maintainer.
4. Extract the **contents** of `StatsFramework.zip` into `<game>/Modding/`. Do not extract it into the game root; the zip root already contains `plugins/` and `data/`.
5. Start the game and check `BepInEx/LogOutput.log` for `StatsFramework` load errors. The first launch creates `Modding/stats/`.

The installed files should look like this:

```text
Modding/
  plugins/
    StatsFramework.dll
    Blasphemous.NewbieEltonLibs.dll
  data/
    Stats Framework/
      test_patch_penitent.json
      test_patch_enemy.json
      test_patch_items.json
      test_patch_prayer.json
```

The four `test_patch_*.json` files are loaded automatically by DEBUG builds and also serve as format examples.

## Usage

### Register a patch

From another mod's `OnRegisterServices`, register a patch through the extension method:

```csharp
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.ModdingAPI;

protected override void OnRegisterServices(ModServiceProvider provider)
{
    provider.RegisterStatsPatch(myPatch);
}
```

`myPatch` is a `BaseStatsPatch` subclass. The framework applies all active patches when a game level loads. The JSON files under [`resources/data/Stats Framework/`](resources/data/Stats%20Framework) show the patch format.

### Console commands

The commands require `Blasphemous.CheatConsole`.

| Command | Description |
| --- | --- |
| `statspatch list [active\|inactive]` | List loaded patches, optionally filtered by state. |
| `statspatch activate <patchName>` | Activate a patch whose `activeType` is `Manually`. |
| `statspatch deactivate <patchName>` | Deactivate a manually toggled patch. |
| `statspatch exportjson <patchName>` | Export one patch to JSON (debug builds only). |
| `statspatch exportallinventoryitems` | Export all inventory item values to JSON (debug builds only). |
| `penitentstats exportjson` | Export the Penitent One's stats to `penitent_data.json` (debug builds only). |
| `penitentstats importjson` | Import the Penitent One's stats from `penitent_data.json` (debug builds only). |

## Build, test, and deploy

### Build

```bash
dotnet build Blasphemous.Framework.Stats.sln -c Debug
```

The build writes `Blasphemous.Framework.Stats/bin/Debug/StatsFramework.dll` and packages `publish/StatsFramework.zip`.

The `Development` target in [`Blasphemous.Framework.Stats/Blasphemous.Framework.Stats.csproj`](Blasphemous.Framework.Stats/Blasphemous.Framework.Stats.csproj) also copies the DLL and resources to a hard-coded Steam path and rebuilds the zip. If your game is not at `C:\Program Files (x86)\Steam\steamapps\common\Blasphemous\`, change `<DevFolder>` in that file before building, or the post-build copy will write to the wrong place.

### Tests

There is no automated test suite. Verify a build by installing it, launching the game, checking `BepInEx/LogOutput.log`, and running `statspatch list`. See [`AGENTS.md`](AGENTS.md) for the manual verification notes.

## Contributing

- Report bugs and request features in [GitHub Issues](https://github.com/EltonZhang777/Blasphemous.Framework.Stats/issues).
- Read [`AGENTS.md`](AGENTS.md) before changing code. It documents the architecture, coding rules, commit conventions, and verification requirements. [`CONTEXT.md`](CONTEXT.md) gives the short project overview.
- Use focused commits with English [Conventional Commits](https://www.conventionalcommits.org/) messages.
- Open a pull request that describes the change and the manual verification you performed.

## License

No license file is included in this repository. Contact the maintainer before redistributing the code or binaries.
