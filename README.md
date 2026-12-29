# Stats Framework

Stats Framework is a framework mod for **Blasphemous 1** that lets other mods read and write vanilla game data. Mods register JSON-defined stat patches for the Penitent One, enemies, and inventory items (Prayers, Rosary Beads, Sword Hearts, and Relics), including item effects and hit values; the framework applies the active patches when a game level loads. It does not add items, enemies, or other content by itself. Blasphemous 2 is not supported.

Numeric architecture and the framework's rewrite reach are documented in the [values engineering documentation](docs/engineering/values/README.md).

External mods can also attach their own C# item effects to shipped vanilla items through the public registration and Items 0.2.0 author contract. See the [external item-effect author guide](docs/guides/external-item-effects.md) for registration, supported triggers and IDs, metadata, lifecycle, composition, JSON boundaries, diagnostics, and a complete minimal example.

## In-game verification test mods

The solution also builds two independent, opt-in verification consumers for Blasphemous 1. They are test-only projects in separate `net35` assemblies, not part of the production framework or its archive:

- **TestMod A** (`Blasphemous.Framework.Stats.TestMod`) is the expanded external-effect harness. It uses the public Stats registration API and public Items effect bases to compose concrete equip, ability, prayer-use and acquire probes, and provides reusable public read-only probe helpers. Its `statstest` command exposes test-only observation checks. See the [TestMod A harness record](docs/verification/2026-12-26-testmod-a-external-effect-harness.md).
- **TestMod B** (`Blasphemous.Framework.Stats.TestModB`) is a second independently identified plugin and assembly. It references A only for public read-only probes and load order, registers its own concrete effects on shared items including RB01 and PR01, and deliberately attempts a competing once-only RB01 acquisition claim to exercise external diagnostic and coexistence observation. Its `statstestb` command exposes structured probe checks. See the [TestMod B coexistence record](docs/verification/2026-12-26-testmod-b-coexistence-harness.md).

The expanded harnesses and their author-facing public APIs are implemented with automated metadata, pure-evaluator and archive checks. **Player-run runtime verification for them remains pending; no gameplay pass is claimed.** The historical [2026-12-25 startup smoke record](docs/verification/2026-12-25-test-mod-startup-smoke.md) observed only the original empty startup-only probe and is not evidence for the expanded harnesses. The [TestMod A/B player-run plan](docs/verification/2026-12-26-testmod-a-b-player-run-plan.md) lists planned observations, and [ADR 0007](docs/adr/0007-in-game-verification-test-mod.md) records the decision and safeguards. The opt-in packages are intended for controlled verification, not normal installation of gameplay modifications.

A Release build leaves the production archive `publish/StatsFramework.zip` unchanged in content contract: exactly six entries, with no verification mod. It writes `Blasphemous.Framework.Stats.TestMod/publish/Blasphemous.Framework.Stats.TestMod.zip` for A with exactly three DLLs (A, the same-build framework, and bundled `Blasphemous.NewbieEltonLibs`). It writes the joint `Blasphemous.Framework.Stats.TestModB/publish/Blasphemous.Framework.Stats.TestModB.zip` for B with exactly four DLLs (A, B, the same-build framework, and bundled `Blasphemous.NewbieEltonLibs`). Neither verification archive bundles Items, debug patch JSON, `data/`, or separately installed host dependencies. Use only the profile and verification scope you explicitly authorize.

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

- Windows (the project targets .NET Framework 3.5 and the tests target .NET Framework 4.8).
- .NET SDK. The project is tested with **10.0.401**.
- NuGet access to `https://nuget.bepinex.dev/v3/index.json`, already configured in [`Blasphemous.Framework.Stats/NuGet.Config`](Blasphemous.Framework.Stats/NuGet.Config).
- No game installation is needed to compile or test; game assemblies come from the `Blasphemous.GameLibs` package.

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

### Mechanics patches

Three Harmony patches change vanilla mechanics globally. All three are on by default, and all are read once at startup, so **changing a switch takes effect only after a restart, on the next launch**; the configuration is not hot-reloaded, and an edit does not take effect on the next level load.

| Key | Default | Effect when on | Effect when off |
| --- | --- | --- | --- |
| `uncapMaxValue` | `true` | Every attribute's effective maximum is `float.MaxValue`, so configured values above the vanilla caps take effect. | The vanilla `MaxValue` getter runs unchanged, so the vanilla cap applies. |
| `applyEnemyDamageReduction` | `true` | Enemy damage reduction is applied to incoming damage; vanilla ignores a non-zero reduction value. | The vanilla `EnemyDamageArea.TakeDamageAmount` path runs unchanged, so enemy damage reduction stays ignored. |
| `disableFallDeathProtection` | `true` | The vanilla prolonged-fall forced death is suppressed: a Harmony prefix skips only the lethal `FreeFallSensor.KillPlayer()` method body. | The vanilla `FreeFallSensor.KillPlayer()` path runs unchanged, restoring the forced death and its protection. |

The configuration file is `Modding/config/Stats Framework.cfg`. On first launch the framework writes all three keys to the file, and it does not overwrite the file when the game exits, so a hand edit survives.

For the two combat patches, the default is on because vanilla caps many attributes at unreasonably low values such as 999 or 9999, and vanilla enemies ignore a non-zero damage reduction; leaving the patches off would hide the framework's own effect behind a limit a mod author has to discover first. A default-on global change needs a documented off switch, which is what these two keys are. [ADR-0003](docs/adr/0003-mechanics-patches-default-on.md) records the decision and keeps the two reasons separate: the cap is a data limit that hides values, while the damage-reduction patch replaces a vanilla path that silently ignores a configured field.

`disableFallDeathProtection` has its own recorded rationale, separate from the combat-patch reasons above. Its default-on setting reflects a recorded value judgment: an infinite fall is judged to be escapable by exiting to the main menu, which is judged to achieve the same exit-and-save-progress outcome, so the fall-death protection is not considered absolutely necessary. This is a value judgment, not a verified claim about save behavior; save behavior was not investigated. [ADR-0006](docs/adr/0006-fall-death-protection-switch.md) records this decision and its accepted consequence, while ADR-0003 keeps only the dated scope pointer to it.

Suppression skips only the lethal method body. The sensor still resets and accumulates falling time and disables itself at its threshold exactly as vanilla does; current life is not zeroed, `KillInstanteneously()` is not called, the `PlatformCharacterController` stays enabled, and vertical camera following is not turned off. Other death paths such as spike and abyss trap deaths, ordinary landing damage, the serialized fall thresholds (5 seconds and -20), and the other Mechanics Patches are unchanged. While suppression is active, a fall can continue indefinitely; this switch adds no recovery or rescue mechanism for an infinite fall. The startup log reports the effective value of each switch as configuration evidence only, and neither the log nor the automated unit tests proves that the in-game death outcome changes.

## Build, test, and deploy

### Build

```bash
dotnet build Blasphemous.Framework.Stats.sln -c Release
```

The build writes `Blasphemous.Framework.Stats/bin/Release/StatsFramework.dll` and produces the installable package through the root [`PackageMod.targets`](PackageMod.targets): a staged tree at `publish/StatsFramework/` and the archive `publish/StatsFramework.zip` with exactly six entries. A default build never touches a game installation.

### Deploy (opt-in)

Deployment copies the whole package into an existing game folder:

```bash
dotnet build Blasphemous.Framework.Stats.sln -c Release -p:DeployToGame=true -p:DevFolder="D:\Games\Blasphemous\Modding"
```

`DeployToGame` defaults to `false`, and the destination is never hard-coded. A missing or nonexistent `DevFolder` copies nothing and does not fail the build.

### Tests

```bash
dotnet test Blasphemous.Framework.Stats.sln -c Release
```

[`Blasphemous.Framework.Stats.Tests`](Blasphemous.Framework.Stats.Tests) targets .NET Framework 4.8 and references the mod project, so running the tests needs the .NET Framework 4.8 runtime. The suite asserts the assembly identity and the generated `ModInfo` metadata; it does not replace in-game verification, which still means launching the game, checking `BepInEx/LogOutput.log`, and running `statspatch list`.

## Contributing

- Report bugs and request features in [GitHub Issues](https://github.com/EltonZhang777/Blasphemous.Framework.Stats/issues).
- Read [`AGENTS.md`](AGENTS.md) before changing code. It records coding rules, commit conventions, verification requirements, and pointers to repository documentation. [`CONTEXT.md`](CONTEXT.md) gives the short project overview.
- Use focused commits with English [Conventional Commits](https://www.conventionalcommits.org/) messages.
- Open a pull request that describes the change and the manual verification you performed.

## License

No license file is included in this repository. Contact the maintainer before redistributing the code or binaries.
