# TestMod A FaithPlatform / ObjectEffect verification runbook

## Boundary: this is a future-run runbook, not a real-game pass

This slice adds a **test-only** scenario to the opt-in `Blasphemous.Framework.Stats.TestMod`
(TestMod A) plugin. No game was launched, no profile was deployed, no save or runtime configuration
was changed, and no console command was executed in a game while preparing this document. The
Release build and xUnit tests exercise pure models with fake I/O only. They do not instantiate
BepInEx, invoke Unity lifecycle methods, run the production reconciler, or prove that any item,
platform, flag, ability, sound, or timing behaves in-game.

Every emitted live record and console status carries `gameplayEffectVerified=false`. The field
marker classification is `test-only-visible-target-observation-not-gameplay-pass`; the effect
marker classification is `test-only-relic-objecteffect-observation-not-gameplay-pass`. A
`match=true` means only that the fields and read state sampled by that command equal that record's
expected phase. It is **not** a gameplay result. Only a later, player-authorized session can record
actual observation evidence, and its failures and inconclusive steps must be kept as such.

Existing `statstest relic ...` behaviour is unchanged. The two additional command families are
`statstest relicfield ...` and `statstest relicobjecteffect ...`. Neither grants, equips, or unequips
`RE01`; neither writes a save, asset, production default, JSON patch file, or framework registry.
Perform inventory input yourself, using normal game controls. Use a disposable/mirrored profile
and save for any future authorized run and preserve the raw BepInEx log.

Do not interleave the two harnesses: finish or reset one on the baseline before using the other.
`relicfield` is driven by the existing public manual-patch commands. `relicobjecteffect` uses the public
in-memory `InventoryItemData.effectOverrides` DTO path and does **not** use `statspatch`.

## FaithPlatform authored fields (`statstest relicfield`)

The catalog has exactly three fields for the `FaithPlatform` family of `RE01`:
`firstPlatform`, `activationDelay`, and `deactivationDelay`. Their source consumer is
`FaithPlatform`: a true `REVEAL_FAITH_PLATFORMS` flag calls `ShowAction` on a platform whose
`firstPlatform` is true; deactivation calls `HideAction` only when that instance is showing.
Hide requests are delayed only on non-first platforms. The probe values are:

| Field | Family default (no instance) | Explicit loaded-instance exception | Discriminating visible target / witness requirements |
| --- | --- | --- | --- |
| `firstPlatform` | `false` | `true` | Target must be visible and baseline `false`; a second visible target must be baseline `true` so the family default demotes the witness while the exception promotes only the target. |
| `activationDelay` | `1.0` s | `2.0` s | Target must be a visible non-first platform (`firstPlatform=false`) whose baseline is not already `2.0`; a second visible non-first platform whose baseline differs from `1.0` is the family-default witness. |
| `deactivationDelay` | `1.0` s | `2.0` s | Same requirements as `activationDelay`, applied to `deactivationDelay`. |

These are test recipes, not recommended production values. The family rule is written for every
loaded observed `FaithPlatform`; the exception replaces it for one authored identity only. Unloaded
scenes are never modified. Authored values are captured from live components by production and are
restored when the manual patch is deactivated.

**Visibility gate.** Only an instance with readable authored values, a resolvable non-negative
occurrence, active GameObject hierarchy, enabled component, `showing=true`, enabled renderer with
`isVisible=true`, and an enabled collider is eligible as target or witness. Inactive, hidden,
disabled, unrendered, collider-less, or ambiguous components are reported in diagnostics with an
`excludedReason` and are never indexed as eligible targets. Indexes refer only to the eligible
list. If nothing visible is available, wait until normal play reveals a suitable platform and retry;
no rule was staged by the refused attempt. The identity is a TestMod-local, read-only copy of the
production heuristic (normalized scene without `_LOGIC`, exact root-to-leaf name path, deterministic
component ordering); it cannot read production internals. A production "manual patch activation"
message is not by itself proof the target matched: the patched observation must show both the
family-default change and the exception change.

### Field command flow

Run these only in a later authorized disposable session:

1. `statstest relicfield catalog` and `statstest relicfield status` / `observe`: read-only catalog,
   registration result and live baseline. Retain each `[StatsRelicField]` JSON line from the BepInEx
   log. Registration is attempted once at service registration; its void public call only records
   that it returned, not that the host accepted it. A reported registration error or unreturned call
   makes `apply` refuse. The log invocation itself is not proof of acceptance.
2. Choose a field and a zero-based **eligible** index. `statstest relicfield apply firstPlatform 0`
   (or `activationDelay` / `deactivationDelay`) stages the two rules only. Expected status is
   `RULES_STAGED_AWAITING_STATSPATCH_ACTIVATE`. Refusals include unsupported field, registration,
   inventory/ownership/equip/flag gates, no visible target, out-of-range index, invalid target
   baseline, and no discriminating witness. A refusal requests no change. You may inspect indices
   with `observe` and retry after correcting the game state or choosing another index.
3. Explicitly run `statspatch activate StatsRelicFieldVerification`. Check `statstest relicfield
   observe`; expected success is `STAGED_PATCHED_ALL_VALUES_OBSERVED` or, when excluded non-visible
   instances are present, `STAGED_PATCHED_VISIBLE_VALUES_OBSERVED_NONVISIBLE_MISMATCH`. The latter
   says visible values match while non-visible values differ; those non-visible objects are not
   gameplay targets and are not a pass for them. Record any actual mismatch and stop; do not coerce
   values. Do not call `apply` again while staged; it does not rewrite rules.
4. While the patched fields are active, perform the player steps below. The harness merely reads
   component values/visibility and flags at command time. Movement, reveal, collision and elapsed
   time are player observations, not values the harness measures.
5. First run `statspatch deactivate StatsRelicFieldVerification`, then `statstest relicfield
   observe`; require the baseline-valued status. `statstest relicfield revert` clears only the
   harness's staged rules; it is deliberately refused while live values are not the captured
   baseline (`REVERT_REFUSED_LIVE_VALUES_NOT_BASELINE_RUN_DEACTIVATE_FIRST`). After deactivation,
   successful revert is `REVERTED_BASELINE_RESTORED`. Confirm `observe` reports the baseline again.
   `reset` clears history/recovery state only under the same baseline guard. If a call failed,
   retained state permits retry; inspect `operationError`, `mismatches`, baseline/patched/reverted
   snapshots, and do not save or hand-edit assets to force a pass. On restart or lost session,
   discard the disposable copy and restart from the untouched mirror.

### Player-observed field expectations

Use a visible platform as the target and another suitable visible platform as the witness. Observe
only normal visibility and normal collision/standing behaviour; do not walk onto hidden or
invisible geometry as a test target.

- **`firstPlatform`:** baseline target is non-first (`false`) and witness is first (`true`). With the
  patch active the target is promoted to `first=true`; it starts revealed and ignores delayed hide
  requests. The witness is demoted by the family default and can hide after deactivation. Toggle
  the real reveal condition through normal player progress only if the disposable session already
  permits it; never set flags with the harness. On deactivation/revert both original roles return.
  If you cannot safely obtain that state transition, record the field as not gameplay-observed.
- **`activationDelay`:** baseline delays are normally `0`; a target with exception `2` should reveal
  about two seconds after entering its trigger, while a non-first witness with family default `1`
  should reveal after about one second. The first platform ignores delayed hide and is not used as
  the delay target. Compare against the exported baseline, not just against the other probe.
- **`deactivationDelay`:** after the platform is revealed and the Penitent leaves its trigger, the
  exception target should stay for about two seconds before hiding; the family-default witness
  should hide after about one second. `firstPlatform=true` ignores `Hide` entirely. On manual
  deactivation the captured authored values return; re-observe ordinary reveal/hide timing and
  collision in the same session if feasible.

Timing is approximate human observation and can depend on frame rate and trigger traversal.
The evidence records the actual sampled state and configured values, not a stopwatch result.

### Field evidence

Each `[StatsRelicField]` line is JSON following
`stats-relicfield-verification/1`. The short `[statstest] relicfield ...` console line names the
status, explicitly says `gameplayEffectVerified=false`, and points to the full BepInEx log line.
Important fields are: `owner`, `action`, `status`, `classification`, `claimScope`,
`gameplayEffectVerified=false`, `playerObservationRequired=true`, `writePath`, `patchName`,
`registration` (`attempted`, `callReturned`, `error`, `meaning`), `family`, `relicId`, `match`,
`rules` (family and exception scopes/values/instance identity), `expectedBehavior`, `playerSteps`,
`expected`, `actual`, `baseline`, `patched`, `reverted`, `mismatches`, `operationError`, and `note`.
Observations include inventory readiness/ownership/equip, ItemFlag count, flag readability and
reveal flag, plus every discovered platform's identity, nullable authored values, visibility
inputs, eligibility and exclusion reason. Null is distinct from zero/false. Unknown request syntax
produces a usage diagnostic with `gameplayEffectVerified=false` and mutates nothing.

## Shared ObjectEffect fields (`statstest relicobjecteffect`)

`RE01`'s single vanilla `ItemFlag` derives from `ObjectEffect` and is the only Relic ItemFlag with a
documented gameplay consumer (`REVEAL_FAITH_PLATFORMS` driving `FaithPlatform`). All probe recipes
target that real, existing component on `RE01`; TestMod does not grant or equip it and does not
cover other Relics or empty-flag/inert RE03/RE07 effects. One recipe is active at a time and only
one of its fields is deliberately varied per recipe, sometimes with companion fields needed to
reach the relevant branch.

### Effect command flow

1. Start with `RE01` already owned and equipped by normal player means, `REVEAL_FAITH_PLATFORMS`
   true, `TESTMOD_RELIC_VERIFY_REVEAL_FAITH` false, and exactly one live ItemFlag. Run `statstest
   relicobjecteffect catalog`, `status`, and `observe`. Catalog explains all recipes and their caveats.
   Status is read-only. `apply` refuses inventory/ownership/equip/count/flag gates, a non-vanilla
   live baseline, or an already-active other recipe. A gate mismatch is a non-pass: restore the
   disposable save copy; do not edit flags or saves. The `recipeAssumedBaseline` in catalog is a
   source/documented recipe assumption, with `recipeAssumedBaselineIsLiveRead=false`, not a live
   measurement; `apply` compares the actual live DTO to it and refuses differences.
2. Run `statstest relicobjecteffect apply <scenarioId>` using an ID from the table below. This builds a
   fresh in-memory `InventoryItemData(RE01)` and requests `SetValueToAllTargets` through public
   `effectOverrides`. Its match is the exact baseline `ItemFlagValues` (`flagName` only); its write
   contains only the non-null recipe fields. Production captures originals and, for an equipped
   Relic ItemFlag, disables the component with old values, writes new values in place, then enables
   it with new values. There is no JSON patch, no archive edit, no auto-equip. Expected matching
   status is `PATCH_APPLIED_DTO_OBSERVED_MATCH`; an active matching observation is
   `ACTIVE_PATCH_DTO_OBSERVED_MATCH`. A failed call is reported with any available post-failure
   actual state and `operationError`; a retry is permitted. Repeated `apply` while active observes,
   and never reapplies; the same active scenario reports `ALREADY_ACTIVE_PATCH_OBSERVED_NO_REAPPLY`,
   another reports `ALREADY_ACTIVE_OTHER_SCENARIO_RUN_REVERT_FIRST`.
3. Perform the recipe's player steps while the recipe is active. Do not run `statstest relic`
   `activate` concurrently. The standard harness observation reads a fresh DTO snapshot, the live
   `ItemFlag`'s `IsApplied`, both engine flags, and the live `PrayerDurationAddition.Final` for the
   prayer-duration recipe. It does not simulate elapsed time, attacks, health changes, prayers, or
   audio.
4. Run `statstest relicobjecteffect revert`. It requests public `RevertValueToAllTargets`, which restores
   the captured effect values and runs the old-equip/new-restore lifecycle. Success is
   `REVERTED_BASELINE_RESTORED` only if readiness/ownership/equip/count/readability, the complete
   DTO state, live `IsApplied`, and the reveal/test flags all match the captured baseline. A report
   of call success with live drift is `REVERT_BASELINE_MISMATCH`, not restoration. A failed revert
   keeps ownership for retry. `reset` reverts first while active and clears history only after a
   successful restoration; read-only `observe` can check the final baseline. A crash or restart
   loses the in-memory DTO; do not try to repair it by editing data; restore the disposable mirror.

### Runtime-effective field recipe matrix

The rows are implementation probes, not claims of a passed game test. `actual`, DTO snapshots, and
flags demonstrate only sampled state. A row is gameplay evidence only if the separately recorded
player observation actually shows its discriminating effect and later baseline restoration.

| Scenario ID / field | Live override probe | What a player must actually observe before counting it |
| --- | --- | --- |
| `flag-name` / `flagName` | `TESTMOD_RELIC_VERIFY_REVEAL_FAITH` | Apply hides already revealed platforms and swaps the two flags as a positive control; revert reveals them again and standing/collision returns. |
| `effect-type` / `effectType` | `OnHitEnemy` (`2`) | After normal unequip/equip platforms remain hidden; a real enemy hit triggers reveal. Revert restores OnEquip persistence. |
| `ability-name` / `abilityName` | `OnAbilityCast` + `RangeAttack` (`11`) | After re-equip use the range ability: reveal only during active ability use, hide when it ends. Requires the save to possess the ability; inability to perform it is inconclusive. |
| `limit-time` / `limitTime` | `true`, `effectTime=2.0` | On normal re-equip reveal is temporary and hides by itself after roughly two seconds; revert gives persistent baseline reveal. |
| `effect-time` / `effectTime` | `limitTime=true`, `effectTime=4.0` | Reveal persists for about four seconds rather than two or indefinitely, then hides; revert restores persistence. |
| `prayer-duration-addition` / `usePrayerDurationAddition` | `limitTime=true`, `effectTime=1.0`, `usePrayerDurationAddition=true` | Evidence records live `Final`; reveal should last about `1 + Final` seconds. If recorded `Final` is zero this is non-discriminating/inconclusive, not a pass. Harness never changes prayer stats. |
| `trigger-only-once` / `triggerOnlyOnce` | `limitTime=true`, `effectTime=1.5`, `triggerOnlyOnce=false` | Despite a 1.5 s limit, platforms stay revealed beyond two seconds because the time-based branch reloads the 0.4 s ping and re-applies; revert restores ordinary baseline. Persistence is the discriminator, not an exact duration. |
| `only-when-using-prayer` / `onlyWhenUsingPrayer` | `effectType=OnHitEnemy`, `onlyWhenUsingPrayer=true` | Re-equip leaves hidden; a hit without casting does not reveal; a hit landed during a damaging prayer reveals and persists after that cast because limit/stopping are defaults. Save/enemy/timing dependent; missed timing is inconclusive. |
| `percent-to-execute` / `percentToExecute` | `effectType=OnHitEnemy`, `percentToExecute=0` | **Probabilistic, never count a no-reveal run as deterministic proof.** Unity integer roll at value 0 still succeeds about 1% of hits. Record hit count and whether reveal occurred; only an observed reveal proves positive execution. No always-fail deterministic recipe exists in the documented 0..100 range. |
| `ping-time` / `pingTime` | `effectType=OnUpdate` (`4`), `pingTime=1.0`, activation sound `event:/SFX/UI/EquipItem` | With audio audible, repeated chimes about once per second while active; revert returns to silent baseline. Both periodic application and audible playback are player-dependent. |
| `time-to-wait` / `timeToWait` | `effectType=OnceOnTimer` (`6`), `timeToWait=2.0` | Re-equip leaves platforms hidden, then reveal after about two seconds; vanilla is three seconds and revert is immediate OnEquip. Time the delayed apply after it actually occurs; reverting earlier is an unobserved delayed reveal, not a pass. |
| `use-when-casting-prayer` / `useWhenCastingPrayer` | `limitTime=true`, `effectTime=4.0`, `useWhenCastingPrayer=false` | Re-equip reveals; countdown pauses during active prayer cast, so reveal lasts roughly four seconds plus overlap actually spent casting. Prayer availability/timing is player-dependent; non-discriminating timing is inconclusive. |
| `conditions` / `conditions` | `[{type:0 WhenLifeUnderPercent, value:95}]` | Start above 95% health. Re-equip leaves hidden; after damage takes health to **at or below 95%** (comparison is inclusive `<=`), a health-change event applies and reveals. Revert restores unconditional reveal. Harness only reads health; player must arrange and report it. |
| `stopping-conditions` / `stoppingConditions` | `limitTime=true`, `effectTime=15.0`, `stoppingConditions=[{type:0,value:95}]` | Start above 95%. Re-equip reveals with a 15 s safety countdown; damage to at or below 95% makes the next Update remove early, hiding well before 15 s. If the timer expires first or health already meets threshold, inconclusive. |
| `activation-fx-sound` / `activationFxSound` | `event:/SFX/UI/EquipItem` with otherwise baseline OnEquip | On normal re-equip the flag still applies and one extra activation sound is audible; revert makes it absent. Sound ID is an existing game event string, but its presence in the player's audio bank and audibility are not auto-verified. Other sounds can mask it. |

Source inspection confirms these branches exist in the game `ObjectEffect`/`ItemFlag` class and the
string/class names above. It cannot confirm the player's save has the required ability/prayer/enemy
setup, audible output, exact wall-clock timing, RNG outcome, or visible platform. Those require the
recorded real session and remain unverified here.

### Effect evidence

Each action writes a `[StatsRelicObjectEffect]` JSON line with schema
`stats-relic-object-effect-verification/1`, `owner`, `classification`, `claimScope`, `gameplayEffectVerified=false`,
`playerObservationRequired=true`, `relicId=RE01`, `scenarioId`, `field`, `matrixClaim`, `recipe`,
`expectedBehavior`, `playerSteps`, `caveats`, `writePath`, `match`, `expectedState`, `actual`,
`baseline`, `patched`, `reverted`, `operationError`, and `note`. Catalog emits the recipe list,
recipe-assumed baseline and a note that it is not a live read. The console prints a short
`[statstest] relicobjecteffect ...` line with `gameplayEffectVerified=false` and points to the full log.
A complete observation includes inventory readiness, ownership, equip, ItemFlag count, readable
complete DTO state, `isApplied`, flags (`reveal`, `test`), and the prayer-duration Final. A mismatch
must be preserved, not relabeled. Evidence matching is technical state matching only.

## Known gaps and boundaries

- **Not real-game verified.** Build, xUnit, source inspection and this runbook prove neither Unity
  execution nor actual reveal/collision/timing/trigger/condition/removal/audio. No such evidence is
  claimed by this slice.
- **Percent-to-execute is inherently probabilistic at the only discriminating documented extreme.**
  The harness exposes it honestly with caveats and cannot produce deterministic proof without a
  different production/test seam; no production API or RNG hook was added.
- **Player-dependent preconditions are not arranged by TestMod.** Ability/prayer availability, health
  threshold setup, enemy hits, cast overlap, game audio route/bank and audible output, and accurate
  elapsed-time observation may be unavailable or inconclusive. Preserve those as gaps or failed
  steps; the harness does not grant abilities, alter health, play sounds, spawn enemies or measure
  frames.
- **Field recipes prove only what a visible run demonstrates.** Hidden/inactive/unrendered/
  collider-less/ambiguous instances are excluded rather than treated as gameplay targets. Only
  already-loaded scenes can be overridden; unloaded/reloaded scene behavior is production's
  responsibility and cannot be established from a refused or staged command. No new public
  production API was needed for the three authored fields. If production activation never changes
  the sampled values, or a diagnostic reports an unloaded/missing/nonmatching selector, that is
  inconclusive/failure to investigate; the local identity heuristic is not an internal production
  receipt. A real run must not claim coverage for that field.
- **Effect scope is RE01's shared ItemFlag only.** No other Relic or user-defined effect is added,
  no inert RE03/RE07 empty flag or RE02 engine-state-only flag is upgraded to gameplay coverage.
  All 15 exposed shared effect DTO fields have a recipe, but audio-dependent rows and the
  probabilistic row cannot be deterministic passes, and the rest await player evidence. Direct
  runtime-only ObjectEffect state (remaining timer, internal cast/condition latches, component
  instances, RNG implementation) is not a public override field and is not separately overridden.
- **Public registration returns no acceptance token.** Field staging records only call
  returned/error; actual effective values and manual activation/deactivation output must be
  captured. No new Harmony hook or production public API was added to improve this visibility.

## Automated verification

Game-independent tests live under `Blasphemous.Framework.Stats.Tests/TestMod/` in new
`RelicFieldVerificationTests.cs` and `RelicEffectVerificationTests.cs`. Fake I/O simulates rule
application/restoration and DTO/flag transitions without instantiating plugins or Unity. They cover
full baseline→patched→reverted lifecycles, family default versus instance exception, visibility
exclusion and retry, ambiguity, invalid target/witness baselines, registration/inventory gates,
call failures and retries, live drift, reset guards, all 15 recipes, evidence/console markers and
`gameplayEffectVerified=false`, and command argument parsing. Passing tests are evidence of the
test-only model, never of a gameplay pass.
