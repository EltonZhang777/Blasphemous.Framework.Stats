# TestMod A external-effect harness implementation record (2026-12-26)

## Status and evidence boundary

**Implementation and automated checks are present; player-run runtime verification has not been attempted.** No game launch, profile deployment, save operation, or gameplay observation was performed for this record. The commands and xUnit results below establish compiled metadata, pure probe-helper behaviour, embedded test data parsing, a successful Release build, and generated archive contents only. They are not BepInEx loading, ModdingAPI lifecycle, Items hosting, real ability or prayer timing, scene/reload behaviour, or a gameplay pass.

The [2026-12-25 startup smoke record](2026-12-25-test-mod-startup-smoke.md) remains historical evidence for the earlier empty probe. It is not evidence for the expanded harness. Runtime authorization for the scenarios below remains a separate player decision.

## Delivered test consumer and reusable helpers

`Blasphemous.Framework.Stats.TestMod` remains the separate opt-in `net35` BepInEx plugin with ModdingAPI identity `Blasphemous.Framework.Stats.TestMod`, display name `Stats Framework Test Mod`, author `NewbieElton`, version `0.1.0`, and its own archive. It is neither a production Stats assembly nor an xUnit project.

During `OnRegisterServices`, TestMod A calls only the public Stats `RegisterVanillaItemEffect<TEffect>` extension and supplies self-authored classes derived only from the public Items 0.2.0 effect bases:

| Trigger | Concrete test effects | Target(s) |
| --- | --- | --- |
| OnEquip | `EquipRB01Effect`, `EquipPR01Effect`, `EquipHE01Effect`, `EquipRE01Effect` | RB01, PR01, HE01, RE01 |
| OnAbility | `AbilityHealingZeroRB01Effect`, `AbilityHealingPositiveRB01Effect` | RB01; ability name `Healing`, EffectTime `0` and `4` |
| OnPrayerUse | `PrayerUsePR01ModifiedEffect`, `PrayerUsePR01UnmodifiedEffect` | PR01; EffectTime `3` with prayer-duration modifier enabled, `2` with it disabled |
| OnAcquire | `AcquireRB01OnceEffect`, `AcquireRB01PersistentEffect` | RB01; ActivateOnce `true` and `false` |

Three additional concrete sentinel classes are intentionally never accepted. Startup also exercises four expected public-API rejections: a non-canonical lowercase item ID, `OnPrayerUse` on a non-Prayer, an abstract declared effect type with a concrete factory result, and a duplicate owner/item/declared-type registration. Stats owns rejection diagnostics; its public call is `void` and emits no accepted-owner log, so the command reports the public return/factory signals and external Stats warning visibility without claiming acceptance proof. Only a hosted probe lifecycle provides runtime observation.

Each accepted effect composes `EffectProbe`. The reusable public surface is `EffectProbe`, `ProbeEvent`, `ProbeInstanceSnapshot`, `ProbeLedger`, `ProbeJournal.Shared`, `ProbeInspector`, `ProbeLifecycleSummary`, and `ProbeStages`. Instrumentation emits per-instance factory/Initialize/ApplyEffect/RemoveEffect/Dispose observations and bounded Update milestones (first Update, then 60 and powers of four), with monotonic instance IDs and Apply-to-Remove timing. It records only the author effect's own calls. It never reads or mutates Stats/Items registries, inventory, flags, or saves. `ProbeInspector` only reads detached ledger snapshots; its `DisposeThenFresh` predicate requires an ordered observed Dispose followed by an Initialize on a different probe instance ID. That is an author-callback ordering signal, not evidence of what the host did. TestMod B is not part of this A project; it is now a separate harness that can reference these public helpers, as recorded in the [TestMod B coexistence record](2026-12-26-testmod-b-coexistence-harness.md).

`statstest` is the test-only console entry point. `status`, `probes`, `events`, `registrations`, `scenarios`, `check`, `prepare`, and the test-only inventory helpers inspect signals or request public inventory preparation. Checks are explicitly labelled test-only probe signals, not gameplay passes. Ability and prayer checks require actual ApplyEffect markers for both variants; presence or initialization alone is reported separately. Equip checks require ordered ApplyEffect, RemoveEffect and re-ApplyEffect markers; premount counts only the four accepted registered OnEquip targets; scene and save checks report only timestamp/presence/counter signals and leave transition, ordering and causation unproven; JSON checks compare only selected external-host counters relative to a captured baseline. For once acquisition, only `Core.Events.GetFlag` is read: the shared `RB01_EFFECT` flag is written and read by the Items/game host, never by TestMod. The harness never calls `SetFlag`, accesses Stats/Items internals, fabricates a host instance, or persists a Stats effect itself.

For JSON Stats Patch verification, `TestModJsonPatch` requests registration of an embedded manual `InventoryItemStatsPatch` named `testmod_a_rb01_patch` targeting RB01 through the public `RegisterStatsPatch` extension. It materializes the test resource only in its own FileHandler content folder and does not alter a production resource or activate the patch. Its `RegistrationCallReturned` flag records only that the public void call returned; it is not proof of acceptance. The one item patch declares one deletion and one replacement addition. The deletion requests the vanilla `NormalDmgReduction` effect with effect mode `Bonus`, value `0.1` and multiplier `1.0`; the addition is an `OnEquip` `Bonus` `NormalDmgReduction` stat effect with value `0.25`, multiplier `1.0`, value type `Value` and `useHitAsBaseValue=false`, inheriting the other schema fields from the existing item-patch template. The repository's static game-data report records RB01 as having one `NormalDmgReduction` contribution of `(0.1, 1)` ([beads.md, line 115](../engineering/values/beads.md#L115)); [combat-and-timing.md, line 76](../engineering/values/combat-and-timing.md#L76) describes the reduction formula. Those source reports support choosing a meaningful replacement probe (illustratively ×0.9 before versus ×0.75 with a 0.25 reduction), but are not an observed runtime measurement and are not a balance claim. Model mapping is checked by deserialization and schema/resource inspection only; whether the patch actually matches the prefab instance's fields, applies, changes a stat, or restores/reverts the vanilla effect remains unverified until player-run game testing. Activation/reversion use the existing player-facing `statspatch` commands.

## Automated and static checks

Worktree branch `issue-97-expand-test-mod-external-effects`, base `d573060008a5625cceda274a5f2ba3dd0615e86c`; Windows, .NET SDK 10.0.401. Results are from the uncommitted working tree as tested.

- `dotnet test Blasphemous.Framework.Stats.sln -c Release --no-restore --nologo -v:minimal` — **394 passed, 0 failed, 0 skipped**, duration 2 s. This rebuilt Stats, TestMod A and both archives before running tests. The prior filtered run of the TestMod tests after the additions below passed **42/42**; the final full run includes those 42.
- `dotnet build Blasphemous.Framework.Stats.sln -c Release --no-restore --nologo -v:minimal` — succeeded, 0 warnings and 0 errors in the incremental final build. Compilation during the full test run reported only the pre-existing `xUnit2017` warning in `Blasphemous.Framework.Stats.Tests/ItemPatchLifecycleScenarioTests.cs(58,13)`; TestMod produced no warnings.
- `scripts/check-crlf.ps1` — all 140 tracked C# files use CRLF. The 19 changed/new C# files were separately normalized and byte-checked (UTF-8 without BOM, CRLF only, final CRLF). The new markdown record and test JSON are UTF-8 no BOM.
- `dotnet format whitespace Blasphemous.Framework.Stats.sln --verify-no-changes --no-restore` — exit 0 (workspace-loading warning only). The 19 changed/new files pass the focused `dotnet format style --verify-no-changes --no-restore --include ...` check, exit 0. No formatting command was allowed to edit files.
- `dotnet build Blasphemous.Framework.Stats.TestMod\Blasphemous.Framework.Stats.TestMod.csproj -c Release --no-restore --nologo -v:minimal -p:GenerateDocumentationFile=true` — 0 warnings, 0 errors; the generated XML contains documentation entries for the exported reusable helper types and members, including every public `EffectProbe`, `ProbeEvent`, `ProbeInstanceSnapshot`, `ProbeInspector`, `ProbeLedger`, `ProbeJournal`, `ProbeLifecycleSummary`, and `ProbeStages` member. This documentation build was a static audit only; the project keeps XML documentation output disabled.

The automated tests cover monotonic instance identity, factory/lifecycle/Apply/Remove event structure, bounded Update milestones, duration between Apply and Remove, repeated Apply/Remove on one ID, ordered Dispose then different-instance Initialize rebuild signals, a factory without Initialize or a same-ID re-Initialize not counting as fresh rebuild, detached read-only ledger snapshots, owner isolation, and pure summary inspection. Metadata tests check the opt-in project settings and assembly, BepInPlugin/BepInDependency/BlasMod identity, only shared probing helpers exported, no `InternalsVisibleTo`, compiled concrete base classes and trigger getter values. The embedded JSON is deserialized through the public Stats settings and asserted as a manual RB01 item patch with one `OnEquip` Bonus `NormalDmgReduction` addition (value `0.25`, multiplier `1.0`) and one matching deletion (value `0.1`, multiplier `1.0`), without trailing line whitespace; no test resource is present in production Stats. These are pure-model and static checks. They do not instantiate or execute the plugin, console command handlers, host markers, live registration calls, Items hosting, game stats, or game effect lifecycle.

### Final Release artifacts

SHA-256 below is SHA-256 of uncompressed bytes; archive hashes are of the final generated ZIP containers. DLL hashes are the built assemblies and the resolved bundled package dependency.

| Artifact | Bytes | SHA-256 |
| --- | ---: | --- |
| `publish/StatsFramework.zip` (production) | 90224 | `a1771358931768f1cb4a4ccaaeaa010d26e9cf3c8754363a0e3c443b533e18b4` |
| `Blasphemous.Framework.Stats.TestMod/publish/Blasphemous.Framework.Stats.TestMod.zip` | 120708 | `3521298854cc1fff8c364ce57a75952ef85a55356ba69e1747ee2b7788931cb9` |
| Built `Blasphemous.Framework.Stats/bin/Release/StatsFramework.dll` | 149504 | `5e7b0d713ba4899629d955e815853ce7ad9afd024b9677aa3510384659cc6707` |
| Built `Blasphemous.Framework.Stats.TestMod/bin/Release/Blasphemous.Framework.Stats.TestMod.dll` | 94720 | `04e957dd09e0c5e4294b12eaeea8ccf1406f8cdd894d2ef1ff48eea4af7fdc13` |
| Resolved bundled `Blasphemous.NewbieEltonLibs.dll` | 65536 | `79f362ea4dd2402c99f06401cf80c800985e90e5eba46f22bb709f27ae7c2761` |

The production archive retains exactly four `data/Stats Framework/test_patch_{enemy,items,penitent,prayer}.json` entries and the two plugin DLLs (`plugins/StatsFramework.dll`, `plugins/Blasphemous.NewbieEltonLibs.dll`). Its Stats DLL equals the same-build built DLL; its content contains no TestMod string or assembly entry. Production source was not changed by this ticket.

The verification archive contains exactly three non-empty entries:

| TestMod A archive entry | Bytes | SHA-256 |
| --- | ---: | --- |
| `plugins/Blasphemous.Framework.Stats.TestMod.dll` | 94720 | `04e957dd09e0c5e4294b12eaeea8ccf1406f8cdd894d2ef1ff48eea4af7fdc13` |
| `plugins/StatsFramework.dll` | 149504 | `5e7b0d713ba4899629d955e815853ce7ad9afd024b9677aa3510384659cc6707` |
| `plugins/Blasphemous.NewbieEltonLibs.dll` | 65536 | `79f362ea4dd2402c99f06401cf80c800985e90e5eba46f22bb709f27ae7c2761` |

There is no Items DLL, game/host dependency, or `data/` entry in the TestMod A archive, and no Items DLL in its Release output. Items 0.2.0 is compile-only for A and is supplied separately by the verification profile.

## Runtime verification still pending

The following is the player-run observation script, not a result. `statstest scenarios` lists it in game console form; `statstest prepare <scenario>` and `statstest check <scenario>` give current state and exact next observations. Startup accepted/rejected diagnostics are external BepInEx log evidence. Probe signals can support an observation but cannot establish timing balance or game correctness by themselves.

| Scenario key | Required preparation and player-observed outcome | Current evidence |
| --- | --- | --- |
| `registrations` | Start only the authorized verification profile; inspect external log for absence of unexpected Stats warnings/actionable rejection text for the four deliberate probes, and hosted Initialize observations for accepted effects. | Compiled/static only; runtime pending. |
| `acquire` | Acquire RB01 once and then through another valid acquisition path; compare once versus persistent lifecycle probes and the game-owned `RB01_EFFECT` persistence. | Pure probe tests only; runtime pending. |
| `equip` | For each RB01/PR01/HE01/RE01, observe Apply while equipped, Remove on unequip, and host/instance preservation on re-equip. | Pure lifecycle tests only; runtime pending. |
| `ability` | With RB01's test ability effects available, compare EffectTime zero and positive hosts and observe actual ability use/availability. An absent owner/effect is not a pass. | Metadata/pure tests only; runtime pending. |
| `prayer` | Use PR01 with both test prayer effects mounted; observe cast/use timing and distinguish enabled from disabled prayer-author-duration modifier. | Metadata/pure tests only; runtime pending. |
| `premount` | Start from an already-owned and already-equipped save at the point before plugin initialization; confirm Item host mounting and Apply ordering after the host exists. | Static/prep instructions only; runtime pending. |
| `repeated` | Trigger repeated valid remove/apply cycles for the same item host; confirm same instance IDs and repeated Apply/Remove counts. | Pure probe reuse tests only; runtime pending. |
| `rebuild` | Let the Items/game host Dispose the item effect, then recreate it through the normal owning-item path; confirm old ID disposed and a fresh ID initialized/applied. | Pure probe rebuild tests only; runtime pending. |
| `scene` | Make an ordinary in-game scene transition while an effect is hosted; inspect host markers plus continuing same-instance Update/Apply observations and absence of unexpected Dispose. | Pure inspections only; runtime pending. |
| `reload` | Save with RB01 once/owned, reload the save; observe game-persisted once state, shared flag, and actual fresh/reused host identity from probes. | Static/prep instructions only; runtime pending. |
| `newgame` | After once was consumed in a save, start a new game with the test state and observe the game/Items rule for `RB01_EFFECT` versus the persistent effect; do not infer this from a flag write by A. | Static/prep instructions only; runtime pending. |
| `jsonpatch` | With an RB01 external host initialized, capture the baseline via `statstest prepare jsonpatch`, use existing `statspatch activate testmod_a_rb01_patch`, observe Stats' player-facing result and any real stat/behavior change, then `statspatch deactivate testmod_a_rb01_patch`; check whether the captured registered RB01 external probes still have their baseline IDs/InitializeCount and zero DisposeCount, and confirm restoration separately by player observation. | JSON deserialization/static archive tests only; runtime pending. |

No row above is a gameplay pass. A future player-authorized record must attach actual launch/log/console/observation evidence and state any scenario it could not exercise.
