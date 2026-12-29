# TestMod Relic verification harness

## Status and evidence boundary

**Harness code and automated tests are present; real-game execution is not.** Ticket #128 adds an explicit Relic scenario to the separate opt-in `Blasphemous.Framework.Stats.TestMod` plugin. No game launch, BepInEx plugin load, profile deployment, save operation, console-command invocation, gameplay observation, or Computer Use session was performed while producing this slice. The harness is therefore implemented and statically tested, not a player-performed in-game result. Tickets #129-#132 own real-game evidence.

The Release build compiles the plugin and its verification archive. Automated xUnit tests exercise the game-independent session with a fake I/O boundary, JSON escaping and evidence fields, scenario gates, duplicate/no-op behaviour, failure and retry paths, and reset recovery. Compiled-IL checks assert that the live adapter uses the public in-place ItemFlag path and read-only flag queries, and that the console handler reaches the harness actions. Existing archive tests assert that TestMod remains outside the production package. These checks do not instantiate the BepInEx plugin, invoke the real console command handler, execute Unity lifecycle messages, observe a live `ItemFlag`, or prove `EventManager` or save behaviour.

## Scenario and expected observations

The one live scenario is `relic_itemflag_reveal_faith`, targeting Relic `RE01` and its single vanilla `ItemFlag` component. It is the only catalogued Relic ItemFlag with a documented gameplay consumer, `FaithPlatform` in `Tools/Level/Actionables/FaithPlatform.cs`, which listens for `REVEAL_FAITH_PLATFORMS`. The source facts are owned by [relics.md](../engineering/values/relics.md).

The adapter builds one in-memory `InventoryItemData` for `RE01`. It does not register that DTO as a production patch or write a JSON patch file. Its sole `effectOverrides` entry pairs an exact `ItemFlagValues` match condition (`flagName = REVEAL_FAITH_PLATFORMS`) with an exact `ItemFlagValues` write (`flagName = TESTMOD_RELIC_VERIFY_REVEAL_FAITH`). It requests the change through `SetValueToAllTargets` and restoration through `RevertValueToAllTargets`. These are the public entry points to the existing Relic-only in-place override and ItemFlag lifecycle: the framework applier selects the live component by condition, captures the changed field, and handles the Relic un-equip/equip hooks around the write and restore. TestMod never calls `Core.Events.SetFlag`, never grants or equips the Relic, and never edits a production default, prefab, original game asset, save file, or framework registry.

Every observation reads public state only: inventory ownership and equip queries, a fresh `InventoryItemData.GetValueFrom(liveRelic)` snapshot for the ItemFlag count and name, and `Core.Events.GetFlag` for the two flag names. The fresh probe keeps the patch DTO's captured vanilla state separate from observation.

| Observation | `flagName` | `revealFlag` (`REVEAL_FAITH_PLATFORMS`) | `testFlag` (`TESTMOD_RELIC_VERIFY_REVEAL_FAITH`) |
| --- | --- | --- | --- |
| Required baseline | `REVEAL_FAITH_PLATFORMS` | `true` | `false` |
| Expected after in-place patch | `TESTMOD_RELIC_VERIFY_REVEAL_FAITH` | `false` | `true` |
| Expected after restoration | `REVEAL_FAITH_PLATFORMS` | `true` | `false` |

All expected runtime observations also require `inventoryReady=true`, `owned=true`, `equipped=true`, `itemFlagCount=1`, `flagsRead=true`, and an empty `error`. These are expected values derived from the documented data and lifecycle, not measurements from a game run. In particular, the harness has not observed that the hooks, flag changes, timing, or restoration actually occur in an installed game.

The claim scope is `data-and-engine-flag-state-only`; `gameplayEffectVerified` is always `false`. A matching observation says only that the sampled Relic data and engine flag values equal the phase expectations. It does not verify that a platform exists, changes collision, is revealed to the player, or persists across a level or save. Any gameplay judgment is separate player-performed evidence.

### Static reference rows

`statstest relic catalog` emits a `[StatsRelic]` record with `action=catalog`, `status=STATIC_REFERENCE_DATA_ONLY`, `gameplayEffectVerified=false`, and four Relic rows. It performs no mutation and does not select a Relic.

| Relic | Serialized `flagName` | Catalog classification | Harness handling |
| --- | --- | --- | --- |
| `RE01` | `REVEAL_FAITH_PLATFORMS` | `gameplay-consumer-documented`, `gameplay-flag-consumer` | Referenced by the exclusive live scenario above. |
| `RE02` | `INCORRUPT_HAND_BELL` | `no-consumer-found`, `engine-state-only-no-consumer` | Reported only. The inspected sources found no consumer of this flag (`GAP-REL-02`); `IncorruptHandBell` is driven by its own component fields. The flag is engine-state-only data, not a proven gameplay control. |
| `RE03` | empty string | `empty-name-no-op`, `empty-name-inert-data` | Reported only. `EventManager.SetFlag` returns early for an empty id; the ItemFlag still reports applied without creating or changing a flag. |
| `RE07` | empty string | `empty-name-no-op`, `empty-name-inert-data` | Reported only, for the same empty-name reason as `RE03`. |

The RE02/RE03/RE07 rows are static reference data only. They are not mutated by the live scenario and do not establish, exercise, or claim a gameplay effect.

## Console entry points

The existing test-only CheatConsole command is `statstest`. The Relic actions are:

| Command | Effect |
| --- | --- |
| `statstest relic status` | Read-only harness state and live observation. Inactive baseline is `INACTIVE_BASELINE_OBSERVED`; active expected state is `ACTIVE_EXPECTED_OBSERVED`. |
| `statstest relic catalog` | Emit the static RE01/RE02/RE03/RE07 reference record described above. No live observation or mutation. |
| `statstest relic activate` | Gate on the required live baseline, then request the in-memory override and observe the result. Success is `APPLIED_PATCH_OBSERVED` with `match=true`. |
| `statstest relic observe` | Read-only phase observation. Inactive baseline is `BASELINE_OBSERVED`; active expected state is `ACTIVE_PATCH_OBSERVED`. |
| `statstest relic revert` | If active, request `RevertValueToAllTargets`, observe restoration, and compare with the captured baseline. Success is `REVERTED_BASELINE_RESTORED` with `match=true`. |
| `statstest relic reset` | Clear harness recovery state: revert first when active, emit evidence, then clear captured history only when the revert call reported success. Inactive baseline is `RESET_ALREADY_BASELINE`; successful active reset is `RESET_REVERTED_BASELINE_RESTORED`. |

`statstest help` lists `relic <status|catalog|activate|observe|revert|reset>`. `statstest relic` without an action prints this usage and the catalog record. An unknown action writes a usage diagnostic and does not mutate anything. The console shows a short status line; the full JSON record is written through `ModLog.Info` to the BepInEx log. An expected short console line is:

```text
[statstest] relic activate: status=APPLIED_PATCH_OBSERVED scenario=relic_itemflag_reveal_faith relic=RE01 claim=data-and-engine-flag-state-only evidence=[StatsRelic] JSON in BepInEx log
```

### Activation gates and refusals

Activation observes before writing. It refuses, emits `gameplayEffectVerified=false`, reports no patched or reverted snapshot, and requests no live change when any of these hold, in this order:

| Refusal status | Condition |
| --- | --- |
| `ACTIVATE_REFUSED_INVENTORY_UNAVAILABLE` | The live `Core.InventoryManager` is unavailable. |
| `ACTIVATE_REFUSED_OBSERVATION_ERROR` | Observation reported any error after inventory was available. |
| `ACTIVATE_REFUSED_NOT_OWNED` | `RE01` is not owned. |
| `ACTIVATE_REFUSED_NOT_EQUIPPED` | `RE01` is not equipped. |
| `ACTIVATE_REFUSED_ITEMFLAG_COUNT` | The fresh snapshot does not contain exactly one live ItemFlag. |
| `ACTIVATE_REFUSED_FLAGS_UNREADABLE` | The engine flags could not be read. |
| `ACTIVATE_REFUSED_FLAGNAME_NOT_BASELINE` | The live ItemFlag name is not `REVEAL_FAITH_PLATFORMS`. |
| `ACTIVATE_REFUSED_REVEAL_FLAG_NOT_SET` | `REVEAL_FAITH_PLATFORMS` is not true. |
| `ACTIVATE_REFUSED_TEST_FLAG_ALREADY_SET` | The test flag is already true. |

A refusal records the actual live observation and the expected baseline with `match=false`; it is a safe non-pass, not a successful activation. The harness will not acquire, equip, or repair a save for the player. Select a disposable mirrored save that already has `RE01` owned and equipped with the baseline flag state, or restore the disposable save copy. Do not edit flags, save data, prefabs, production defaults, or original game assets to satisfy a gate.

### Idempotence, failures, and retry

- A second `activate` while active does not call the framework apply again. It observes and reports `ALREADY_ACTIVE_PATCH_OBSERVED` (or `ALREADY_ACTIVE_PATCH_MISMATCH`) without resetting the captured baseline. Read-only `status`/`observe` and duplicate activation put the current live observation in `actual`; they do not rewrite the captured `baseline`, `patched`, or `reverted` phase snapshots. A drift therefore preserves the original phase evidence while setting `match=false` and a mismatch status.
- `revert` while inactive does not call `RevertValueToAllTargets`. It reports `ALREADY_BASELINE` or `INACTIVE_LIVE_STATE_MISMATCH` and `revert` can be repeated safely.
- A live mismatch is explicit: `*_MISMATCH` status and `match=false`; it is never converted into success. An apply or revert exception/failed result is reported in `operationError` and in a `*_CALL_FAILED*` status. A revert call that reports failure leaves the session active so `revert` or `reset` can retry through the retained patch DTO. A revert call that reports success releases the session's ownership even if the observed live state still differs; that mismatch is an unsuccessful restoration, not a pass.
- `reset` while active first performs the same revert path. If the revert call reports failure, `reset` reports `RESET_REVERT_CALL_FAILED` or `RESET_REVERT_CALL_FAILED_BASELINE_OBSERVED`, retains captured history and active state, and clears nothing. Retry `revert` or `reset`. If the revert call reports success, reset clears captured history and reports `RESET_REVERTED_BASELINE_RESTORED` or `RESET_REVERTED_BASELINE_MISMATCH`. `reset` again without a new activation reports `RESET_ALREADY_BASELINE` and does not call revert again.
- A captured baseline is the live observation at successful activation, or the first observation while inactive. The expected baseline is the documented table above. Restoration is compared with the captured baseline. A mismatch against either must be investigated and recorded as a failed or inconclusive run, not as baseline restoration.

## Structured evidence capture

Every `status`, `observe`, `activate`, `revert`, or `reset` outcome logs one `ModLog.Info` line beginning with the literal marker `[StatsRelic] ` followed by one JSON object. `catalog` logs one `[StatsRelic]` object with `action=catalog` and the `relics` array instead of the live outcome shape. The short `[statstest] relic ...` console line carries the same action and status and points to the full BepInEx record; it is not a substitute for capturing the JSON log. Capture the raw BepInEx log, or filter it for lines containing `[StatsRelic] `. No harness record is a gameplay pass.

Live outcome fields, in emitted order:

| Field | Meaning |
| --- | --- |
| `schema` | `stats-relic-verification/1`. |
| `owner` | TestMod identity, `Blasphemous.Framework.Stats.TestMod`. |
| `scenario` | `relic_itemflag_reveal_faith`. |
| `action`, `status` | Command action and the explicit status in the tables above. |
| `relicId` | `RE01`. |
| `consumer` | `{ "id": "FaithPlatform", "source": "Tools/Level/Actionables/FaithPlatform.cs", "flag": "REVEAL_FAITH_PLATFORMS" }`. |
| `overrideFlagName` | `TESTMOD_RELIC_VERIFY_REVEAL_FAITH`. |
| `writePath` | `InventoryItemData.effectOverrides/ItemFlag-in-place`. |
| `claimScope`, `gameplayEffectVerified` | `data-and-engine-flag-state-only` and always `false`. |
| `match` | Whether `actual` matches `expected` in every observation field, including `error`. It is not a gameplay result. |
| `expected`, `actual` | Phase expectation and the live observation taken by this command. |
| `baseline`, `patched`, `reverted` | Captured phase observations, or `null` when that snapshot has not been recorded or has been cleared by successful reset. |
| `operationError` | Empty string when the apply/revert operation reported no failure; otherwise its failure text. |
| `note` | Human-readable explanation of the action, including no-op, refusal, restore, or retry semantics. |

An observation object has `inventoryReady`, `owned`, `equipped`, `itemFlagCount`, `flagName`, `flagsRead`, `revealFlag`, `testFlag`, and `error`. The harness emits one record per command, not per frame. Other infrastructure may add its own log lines; do not attribute unrelated ModLog output to this scenario. Preserve the raw log together with the game/build version, the fact that this was an opt-in TestMod profile, the disposable profile/save identity, and the exact command sequence when later recording a real run.

## Disposable profile and save runbook

The steps below are guidance for a later player-authorized run. They were not executed for #128.

1. **Isolate the run.** Use a dedicated verification profile or a disposable copy of a profile and save. Record the source and keep the untouched original available for restoration. Deploy only the opt-in TestMod verification archive to that profile, never the production archive or a shared profile, and retain the raw BepInEx log separately from the disposable save. Do not edit original game assets or production default configuration.
2. **Start from baseline.** Load the mirrored save with `RE01` already owned and equipped and its normal flag state present. Confirm the opt-in plugin loaded in BepInEx before trusting any command output. Run `statstest relic catalog`, then `statstest relic status` and `statstest relic observe`. The baseline claims require `INACTIVE_BASELINE_OBSERVED` and `BASELINE_OBSERVED` with `match=true`. If not, stop without saving, inspect the log, and restore or choose another disposable save; do not force the gate.
3. **Activate explicitly.** Run `statstest relic activate`. Record the console status and full JSON. Only `APPLIED_PATCH_OBSERVED` with `match=true`, plus `baseline` equal to the earlier baseline and `patched`/`actual` equal to the documented patched observation, supports the claim that this run observed the data/flag transition. Any refusal, `*_MISMATCH`, or `*_CALL_FAILED*` is a non-pass; preserve it.
4. **Observe without writing.** Run `statstest relic observe`; the expected active status is `ACTIVE_PATCH_OBSERVED` with `match=true`. Optionally run `activate` again to check idempotence: expect `ALREADY_ACTIVE_PATCH_OBSERVED` and no second apply claim. Do not save while the override is active. If judging visible platform behaviour, do it only in a separately scoped player-observed gameplay step and record it as separate evidence, not as a result established by `match=true`.
5. **Restore explicitly.** Run `statstest relic revert`; require `REVERTED_BASELINE_RESTORED` with `match=true`, and inspect that `reverted` and `actual` match the captured baseline (including the original name, `revealFlag=true`, and `testFlag=false`). Run `statstest relic observe`; expect `BASELINE_OBSERVED` with `match=true`. Run `revert` once more to check idempotence: expect `ALREADY_BASELINE`, which does not call the framework revert again. A repeat cycle is optional; if performed, activate, observe, revert, and observe again, then end on a verified baseline.
6. **Close the disposable run.** Retain the raw log and command record as evidence. Discard the disposable save or restore it from its untouched mirror. Do not treat a run as real-game evidence until the actual log, command statuses, observed result, build, and profile/save scope are recorded in the owning verification ticket.

### Reset and recovery when interrupted

- **Same live session, override active.** Run `statstest relic reset` and inspect its evidence. A restored baseline yields `RESET_REVERTED_BASELINE_RESTORED` plus a cleared history on the next observation. If `reset` reports `RESET_REVERT_CALL_FAILED` or `RESET_REVERT_CALL_FAILED_BASELINE_OBSERVED`, it retained active state and history. Retry `revert` or `reset`; do not start a new activation to repair it. `status`/`observe` are read-only and can be repeated.
- **Revert reports success but the live state differs.** The record is `REVERTED_BASELINE_MISMATCH` or `RESET_REVERTED_BASELINE_MISMATCH`, with `match=false`. The harness applier has reported release, but the live state is not baseline. Stop, do not save, preserve the log, and restore the disposable save copy or restart from it. Do not hand-edit flags or save data.
- **Crash, game restart, plugin reload, or lost session.** In-memory ownership and the patch DTO belong to the live plugin session. After a restart a new session starts inactive and cannot prove that an older override is still applied. If the baseline observation is wrong, `activate` refuses, and inactive `revert`/`reset` intentionally do not call the framework revert because the new session owns no patch. Do not save, do not attempt manual flag edits, and discard the disposable save or restore it from its mirror before launching again. Reloading or restarting with the untouched mirror clears the disposable runtime experiment; if a mismatch ever survives that restore, stop and investigate without modifying original assets or production defaults.

## Evidence layers

| Layer | What it can establish | What it does not establish |
| --- | --- | --- |
| Startup smoke | In a recorded launch, the plugin loaded and reached the observed startup marker with the recorded profile state. The historical [2026-12-25 startup smoke record](2026-12-25-test-mod-startup-smoke.md) belongs to the earlier empty probe. | This Relic scenario, an ItemFlag change, restoration, or gameplay. No startup smoke was run for #128. |
| Automated tests | The deterministic session logic, gates, refusal/no-op/retry/reset behaviour, JSON evidence shape, compiled adapter/command call wiring, and archive boundaries under xUnit and the Release build. | Real plugin loading, live hooks/events, engine flag timing or persistence, gameplay, or a player-performed result. |
| Player-performed in-game evidence | Only what a recorded human-run session on an identified disposable profile/save actually observed through console statuses, the raw BepInEx log, and any separately recorded gameplay observation. Requires the explicit activate/observe/revert/observe sequence and an honest result, including failures. | Anything beyond the recorded commands, observations, build, and profile/save scope. None is recorded for this harness by #128; tickets #129-#132 own that work. |
| Computer Use evidence | A tool-driven observation of the real running game and its visible UI/console with attributable screenshots or recordings, timestamps, build, and profile/save identity. It can supplement a player-performed session as a capture method. | It is not an automated test and not evidence of unobserved gameplay. A screenshot of a short console status alone does not supply the JSON log, and a test fake or synthetic screenshot is not Computer Use evidence. No Computer Use session was run for #128. |
