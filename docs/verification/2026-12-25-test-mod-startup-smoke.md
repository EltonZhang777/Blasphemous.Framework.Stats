# Test Mod startup smoke verification (2026-12-25)

## Result

**The scoped startup check passed.** On 2026-12-25, one Release launch of Blasphemous 1 against the configured developer profile loaded and registered both Stats Framework and its new test mod. The captured log contains the test mod's `STARTUP_READY` marker and the framework's mechanics-switch startup line, and the helper classified the session as started, ready, and mod-loaded.

The check was deliberately limited to that startup observation. It did not play the game, load a save, run a console command, or verify a Stats Patch or any gameplay/API outcome. Graceful shutdown was not confirmed: the ordinary-stop request did not complete while the process was running, no force stop was used, and the process later exited on its own. There was exactly one launch attempt.

The profile was returned to its baseline file set and content hashes. Only the probe was added and the old main DLL replaced; only the new probe was removed and the old main DLL restored. Residual runtime log, cache, and timestamp changes are recorded below.

## Local gates and artifacts

The working tree was based on `dev` commit `bc68b9c990aa86074a2ab7991b1cfadeae7c0915` with the test-mod change present and uncommitted. The host used Windows and .NET SDK 10.0.401.

The solution gates were run before the game launch:

- `dotnet restore Blasphemous.Framework.Stats.sln` completed successfully.
- The initial `dotnet build Blasphemous.Framework.Stats.sln -c Release` compiled all three projects and succeeded with 0 errors and 2 warnings in existing files outside the new project: `CS0419` at `Blasphemous.Framework.Stats/StatsPatching/EntitiesStats/SubComponents/AttributeValues.cs(36,101)` and `xUnit2017` at `Blasphemous.Framework.Stats.Tests/ItemPatchLifecycleScenarioTests.cs(57,13)`. The test project emitted no warning. The final verification invocation restored the up-to-date projects, rebuilt incrementally, and reported `0 Warning(s)` and `0 Error(s)` because the compiler outputs were already current.
- `dotnet test Blasphemous.Framework.Stats.sln -c Release --no-build` passed 112 of 112 tests, with 0 failed and 0 skipped. No new xUnit test was added for the probe; these are the existing tests.
- Both formatting checks, `dotnet format whitespace Blasphemous.Framework.Stats.sln --verify-no-changes` and `dotnet format style Blasphemous.Framework.Stats.sln --verify-no-changes`, passed. `scripts/check-crlf.ps1` passed for all tracked C# files, and the five new C# and MSBuild text files were separately checked as CRLF-terminated UTF-8 without a BOM.

The main archive remained the six-entry production package:

| Archive | Bytes | SHA-256 | Contents |
| --- | ---: | --- | --- |
| `publish/StatsFramework.zip` | 69119 | `6A2D2A2990ABD756818C5053F36A1D3086760B2C6CFDB1A9BB5BFA5F853EFECD` | `plugins/StatsFramework.dll` (87552 bytes), `plugins/Blasphemous.NewbieEltonLibs.dll` (65536), and the four `data/Stats Framework/test_patch_{enemy,items,penitent,prayer}.json` files (555, 2281, 283, 10525) |

The new archive is `Blasphemous.Framework.Stats.TestMod/publish/Blasphemous.Framework.Stats.TestMod.zip`: 69065 bytes, SHA-256 `349BECCD396681D2A2AB3D21C4F117A085FD7F918756E1CF57F1E485AB5514A6`. It contains exactly three entries:

| Entry | Bytes | SHA-256 |
| --- | ---: | --- |
| `plugins/Blasphemous.Framework.Stats.TestMod.dll` | 6144 | `B7CB5CCD1F84A657A06DFE838DFCDBB0EC24BF3DA47B6FF7FFD4F814FD6C5611` |
| `plugins/StatsFramework.dll` | 87552 | `7B44CA8769788F48F56709B5A154BA4D6F6CE57DB43CA32A2294501F7F4EA1B1` |
| `plugins/Blasphemous.NewbieEltonLibs.dll` | 65536 | `79F362EA4DD2402C99F06401CF80C800985E90E5EBA46F22BB709F27AE7C2761` |

There are no `data/` or `test_patch_*.json` entries and no separately installed BepInEx or host-framework DLLs. The probe DLL reports assembly version 0.1.0.0; its compiled startup method contains the single marker format string for `STARTUP_READY`.

## Deployment and observed startup

The configured developer profile already contained many other mods. Before deployment, `Modding/plugins/StatsFramework.dll` was an installed 87552-byte build with SHA-256 `4F5E51A0EE8B6EBA9CF16D382999F9AECA9AD8AB741F3FD564914580C2BE0D74`, `Modding/plugins/Blasphemous.NewbieEltonLibs.dll` already matched the archive's `79F362…7C2761`, and the probe DLL was absent. The installed framework version string was also `0.1.0`, so matching version text alone did not identify the tested build; the deployment hash did.

The modding helper copies every file in an artifact and does not skip identical hashes. To apply the agreed hash gate, the two hash-different plugins were extracted from the audited archive into a temporary `deploy-artifact/plugins/` directory, and their extracted hashes were checked against their ZIP entries. A dry run then planned exactly two writes. The helper session was `6aa4e3552754416595b7e07dd15ec0b5`; it recorded:

```text
Planned files: 2
  - plugins/Blasphemous.Framework.Stats.TestMod.dll
  - plugins/StatsFramework.dll
Deployment state: deployed
Launch state: launched
Process ID: 24192
Startup state: mod_loaded
Ready state: ready
Mod-loaded state: loaded
```

The two planned writes are the actual difference between the audit archive and the filtered deployment input; the identically hashed bundled library was not rewritten. Both the helper's backup of the replaced framework DLL and an independent pre-run backup had the original `4F5E51…0D74` hash, verified by reading the backups back.

The authoritative evidence is the final helper snapshot, not the live log sampled while the process was running. The BepInEx snapshot is 40825 bytes, SHA-256 `B95B69D2FD652AE4692A65CE5FC1A1A4A0E9D812B33A9DE0E69816B511ED761C`. Its relevant lines are:

```text
26: [Info   :   BepInEx] Loading [Stats Framework 0.1.0]
27: [Info   :   BepInEx] Loading [Stats Framework Test Mod 0.1.0]
30: [Message:   BepInEx] Chainloader startup complete
...
48: [Message:Mod Loader] Registering mod: Blasphemous.Framework.Stats (0.1.0)
49: [Message:Mod Loader] Registering mod: Blasphemous.Framework.Stats.TestMod (0.1.0)
50: [Info   :Stats Framework Test Mod] [Blasphemous.Framework.Stats.TestMod] STARTUP_READY
...
78: [Message:Stats Framework] Mechanics patches: uncapMaxValue=True, applyEnemyDamageReduction=True, disableFallDeathProtection=True
```

Lines were skipped with `...` where they contain unrelated loader or game output. The framework's own registration and mechanics line come from the hash-gated rebuilt DLL; the distinctive fully qualified marker comes from the new probe after `new TestMod()` registers its `BlasMod`. Another installed mod also emits a generic `STARTUP_READY` line with its own prefix; the prefix above is what identifies this probe. The helper's `logs --snapshot` analysis reported `Evidence source: Test session snapshot`, `Snapshot status: complete`, `Startup state: mod_loaded`, `Ready state: ready`, and `Mod-loaded state: loaded`.

### Stop and capture

The helper's first snapshot request with ordinary-stop approval returned `Snapshot state: pending` and reported that normal stop failed, with no logs captured at that point. No force stop was approved or attempted. The launched process subsequently exited by itself; a later snapshot invocation noted that it exited while awaiting the force-stop decision. The helper was then called with `--force-stop-decision decline`, declining permission to force-stop rather than terminating any process. Because the process had already exited, that capture was complete:

```text
Snapshot state: complete
Snapshot process state: exited
Snapshot sources:
  bepinex: copied (40825 bytes)
  unity: copied (49603 bytes)
```

The manifest records the snapshot capture at `2026-12-25T13:14:56.623816+00:00`, with `stop_decision=not_requested` and `stop_result=not_requested`. No automatic retry, second launch, or force termination occurred. A clean process exit was observed, but a successful graceful-stop command was not.

## Unrelated diagnostics in the captured logs

The captures are not warning- or error-free, and no attempt was made to fix other mods or the game. The BepInEx snapshot has nine lines beginning with `[Warning` and two beginning with `[Error`; a Console line also embeds a separate `[WARNING]` label. The Unity stdout snapshot is a separate overlapping capture and adds raw stdout diagnostics. The observed categories were:

- HarmonyX could not find `UnityEngine.Application.isBatchMode` for an `AccessTools.Property` lookup.
- ModdingAPI reported the missing `Rewired_Windows_Lib.resources` satellite assembly for `en-US` and `en`.
- Level Framework Extended reported a `JsonReaderException` while loading `Modding/levels/Editor Mode/D03Z01S02.json`: `Unexpected end of content while loading JObject. Path 'additions', line 1, position 16.`
- Level Framework reported `There is no creator to handle background-roofts-spritesheet-1 objects`.
- Unity reported missing localization terms `Map/D23` and `Map/D23_Z01`, input-block messages around main-menu startup, a missing FMOD Studio Listener, a non-dynamic font BestFit warning, and unsupported `Hidden/VideoDecodeOSX` shader passes.
- The console reported that the `Submit` action does not exist.

None of those diagnostics is attributed by its source label to Stats Framework or the test mod. They are reported as captured, not diagnosed or dismissed as harmless. The log does show the game reaching the `MainMenu` level and loading it through ModdingAPI; that is still not evidence of gameplay testing.

## Restoration and retained changes

After the process had exited and the snapshot was complete, the helper cleaned session `6aa4e3552754416595b7e07dd15ec0b5` with explicit approval to remove unchanged new files. Its output was `Clean state: cleaned`, `Restored files: 1`, `Removed new files: 1`, `Retained new files: 0`: it restored `plugins/StatsFramework.dll` and removed `plugins/Blasphemous.Framework.Stats.TestMod.dll`. The manifest recorded cleanup at `2026-12-25T13:22:23.640555+00:00`.

An independent post-cleanup comparison against the pre-run baseline found 535 files under `Modding/` before and 535 after, with every path matching in length and SHA-256. The plugin outcomes were:

| File under `Modding/` | Before launch | After cleanup |
| --- | --- | --- |
| `plugins/Blasphemous.Framework.Stats.TestMod.dll` | absent | absent; the unchanged newly added file was removed |
| `plugins/StatsFramework.dll` | 87552 bytes, `4F5E51A0EE8B6EBA9CF16D382999F9AECA9AD8AB741F3FD564914580C2BE0D74` | restored to the same 87552 bytes and SHA-256 |
| `plugins/Blasphemous.NewbieEltonLibs.dll` | 65536 bytes, `79F362EA4DD2402C99F06401CF80C800985E90E5EBA46F22BB709F27AE7C2761` | unchanged; it was not overwritten by deployment or cleanup |

The Stats-owned data files retained their baseline content:

| File under `Modding/` | Baseline SHA-256 | Final SHA-256 | Timestamp outcome |
| --- | --- | --- | --- |
| `config/Stats Framework.cfg` | `16D880788276612547D87F4676399DC244601F17140C470D9697440E660CDD56` | same | mtime changed from `2026-12-25T12:08:28.5060883Z` to `2026-12-25T13:13:39.8005062Z`; reported only, not rewritten |
| `stats/penitent.json` | `B51E2F49E19486A413127B66BF6ABB67B258B35FC83FDE7476F1432DD4B80F09` | same | unchanged at `2025-04-12T07:17:52.5041336Z` |

No additional file was created in Stats-owned directories, so there was no newly created Stats runtime file to retain. The baseline copies of both Stats-owned files were verified by hash but were not used to overwrite anything.

Seven other files outside Stats ownership had timestamp-only changes; all kept their baseline content hash and length and were left untouched:

| File under `Modding/` | Old mtime (UTC) | New mtime (UTC) |
| --- | --- | --- |
| `config/Cheat Console Extended.cfg` | `2026-12-25T12:08:31.7227955Z` | `2026-12-25T13:13:44.8277210Z` |
| `config/Damage Numbers Reborn.cfg` | `2026-12-25T12:08:28.4513627Z` | `2026-12-25T13:13:39.7485490Z` |
| `config/Debug Mod.cfg` | `2026-12-25T12:08:28.4538843Z` | `2026-12-25T13:13:39.7527233Z` |
| `keybindings/Cheat Console.txt` | `2026-12-25T12:08:26.4291996Z` | `2026-12-25T13:13:37.9262417Z` |
| `keybindings/Debug Mod.txt` | `2026-12-25T12:08:28.4528834Z` | `2026-12-25T13:13:39.7505609Z` |
| `keybindings/Editor Mode.txt` | `2026-12-25T12:08:28.4984566Z` | `2026-12-25T13:13:39.7950009Z` |
| `keybindings/Newbie Elton Libraries Test Mod.txt` | `2026-12-25T12:08:28.5101890Z` | `2026-12-25T13:13:39.8026189Z` |

No other mod's file content changed. The runtime logs and BepInEx caches below were intentionally retained as changed evidence, with the old logs copied aside before launch:

| Runtime file | Baseline bytes and SHA-256 | Final bytes and SHA-256 |
| --- | --- | --- |
| `BepInEx/LogOutput.log` | 42478, `6F2BBB33924E57F3E729C644531E07F4E0714C0FFC5F8E8613BB084FD5486629` | 40825, `B95B69D2FD652AE4692A65CE5FC1A1A4A0E9D812B33A9DE0E69816B511ED761C` |
| `BepInEx/cache/chainloader_typeloader.dat` | 5131, `4D5ED124886F6A10A839BDA61AEC9D6B564DDD5475CFDEEE3AE0DCF1170DC578` | 5131, `E83407D12AC953FA9C5DC9A4F56904C84C8D55EE82D3EF75B5622B489A978F18` |
| `BepInEx/cache/harmony_interop_cache.dat` | 9387, `821B2DDEB6AE16FC5D476A5DB2C18F450F92F1A9E050D3EFF99A65AE22D80B86` | 9381, `8482B2D20A24F15DD7E52DCBA0B310E8C48E12C1E30770A026C46DC013E3FF86` |
| Unity `output_log.txt` outside the profile | 51254, `087CCDC86FBB4580236A878CABE92350D3DF3A3B93341973A3A596FEA6255DAE` | 49603, `D317E1DE5A1C1746CB75EA700905058922C280724585AFB57B1B08A74E9EEDAA` |

The final live BepInEx and Unity logs have the same respective hashes as the captured snapshot copies. The run artifacts remained local to the test host: baseline inventory, read-back backup copies, pre-run log copies, helper outputs, and the filtered deployment input were kept under `%TEMP%\stats-testmod-smoke-bc68b9c-20261225\`; the authoritative helper copies were under `%TEMP%\blasphemous-modding-test\sessions\6aa4e3552754416595b7e07dd15ec0b5\snapshots\` as `bepinex.log` and `unity.log`. These are diagnostic run artifacts, not repository deliverables.

## Bound on the conclusion

This record supports one conclusion: the new probe and the freshly built Stats Framework can load and be registered in the tested Blasphemous profile, with the captured startup markers. It does not establish gameplay behaviour, any individual Stats API or patch, save-file safety, absence of unrelated mod conflicts, or a successful graceful stop. Those were outside the confirmed scope and remain unverified by this run.
