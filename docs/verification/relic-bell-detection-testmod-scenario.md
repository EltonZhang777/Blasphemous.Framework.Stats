# TestMod A RE02 bell detection and rule scenario

This is the runbook for the explicit TestMod A scenario covering issue #131:
`relicbell` checks IncorruptHandBell (`RE02`) `interactionDistance` and exercises
the live inputs to the existing manual `RelicMechanicsPatch` bell rules. It is a
separate command family from `statstest relic`; that RE01 ItemFlag harness and
its evidence schema are unchanged.

## Status and evidence boundary

The local implementation, deterministic tests, and this runbook exist. **No
game session, Unity runtime, Harmony patch application, profile, or save was
executed or modified while preparing them.** Real-game verification of #131
remains pending an approved disposable or mirrored profile session.

Every dynamic evidence line emitted by `statstest relicbell` has:

- `schema`: `stats-relic-bell-verification/1`
- `classification`: `test-only-relic-bell-not-gameplay-pass`
- `claimScope`: `test-only-in-memory-dto-and-read-only-game-state`
- `gameplayEffectVerified=false`, `ruleActivationVerified=false`,
  `ruleDeactivationVerified=false`, `rulePlanReadbackByHarness=false`,
  `diagnosticReadbackByHarness=false`, and
  `harnessControlsRuleActivation=false`.

These are deliberately not promoted to a gameplay pass by a successful command.
The command results establish only the deterministic harness invariants and
record the game fields actually read at that instant. Timing, warning onset,
detection range, effective computation output, and presentation/audio behavior
must be observed and recorded by the player. Static targets in `catalog` are not
readbacks from an active production plan.

## Scope and safety

- Only TestMod A and `RE02` are involved. No production source, public production
  API, Harmony hook, game asset, default value, save, or runtime configuration is
  changed by the scenario.
- At TestMod registration the mod calls the existing public
  `ModServiceProvider.RegisterStatsPatch` for two **manual** patches:
  `testmod_a_re02_bell_rules` (one valid rule) and
  `testmod_a_re02_bell_invalid` (a carrier that starts with no rules). Neither
  auto-activates. The harness does not call `statspatch`, grant a Relic, or equip
  a Relic.
- The distance mutation is an ordinary typed
  `InventoryItemData("RE02")` override: `effectOverrides` contains
  `IncorruptHandBellValues { interactionDistance = baseline }` as its match and
  `IncorruptHandBellValues { interactionDistance = target }` as its values.
  `SetValueToAllTargets` applies it and `RevertValueToAllTargets` restores the
  captured value. The public inventory APIs are used for ownership/equipment
  queries and a fresh snapshot; nothing writes the inventory or Relic flags.
- Live fields are point-in-time reads through `TraverseUtils`. No read or write
  touches glow, halo colors, audio playback, FMOD, debug caches, timers, or the
  secret list. The only game writes are the public typed distance apply/revert
  and replacing one TestMod-owned in-memory invalid carrier rule.
- Registration is attempted during mod startup and the call-return fact is
  exposed. Whether registration actually succeeded, and the active state,
  ownership, plan binding, and diagnostics, remain operator-observed through the
  existing production console and raw log.

## Scenario targets

### Public typed distance target

| Phase | Snapshot `interactionDistance` | Live bell `interactionDistance` | Path |
| --- | --- | --- | --- |
| Baseline | 50 | 50 | Fresh `InventoryItemData("RE02").GetValueFrom(relic)` and live observation |
| Patched | 20 | 20 | Public `effectOverrides` + `SetValueToAllTargets` |
| Reverted | 50 | 50 | Public `RevertValueToAllTargets` |

`apply` refuses before writing unless the inventory API is available, `RE02` is
owned and equipped, the snapshot and live fields are readable, exactly one
snapshot bell value and one valid live bell exist, both distances read the
vanilla baseline 50, and the live scene name was read. The adapter refuses a new
apply while it still retains a DTO from an earlier call that was not proven
reverted. A failed apply still leaves the session active for an explicit
`revert`; a failed revert retains both the DTO and active state for a retry.
The harness never grants or equips anything to make a gate pass.

The target is a typed interaction-distance change, not merely a new field value:
with the patched value, the player must check in the real game that the warning
stops triggering for a wall between 20 and 50 game units away while a wall
inside 20 still triggers it. After revert, the original behavior at those
distances must be checked again. The distance-only `match` flag is a harness
consistency result (readiness plus the recorded snapshot/live distance checks);
it is not detection-range verification.

### Manual rule target

The valid patch has `activeType=Manually`, bell `RE02`, and these authored inputs:

| Input | Vanilla | Authored target |
| --- | --- | --- |
| `detectionInterval` | 3 s | 0.75 s |
| `initialWarningDelay` | 3 s | 1.25 s |
| `intensityLevels` | 5 | 3 |
| `distanceToLevel` | none | `0.25 -> 3`, `0.75 -> 2`, `1.0 -> 1` |

The production rule plan is the contract under test; the harness never reads it.
The operator controls activation and deactivation only through the existing
console commands `statspatch activate testmod_a_re02_bell_rules` and
`statspatch deactivate testmod_a_re02_bell_rules`. `statspatch list` can show the
loaded names and active `yes`/`no` state, but not the bound plan or rule owner.

With the rule active and distance still at the vanilla 50, the expected effective
computation for a wall at distance `d` is `p = d / 50`:

| Game distance while baseline distance is 50 | Normalized progress | Authored effective level | What the player checks |
| --- | --- | --- | --- |
| `0 <= d < 12.5` | `p < 0.25` | 3 | Warning after about 1.25 s; scan feedback repeats about every 0.75 s; observe three-level feedback and the actual halo/audio result |
| `12.5 <= d < 37.5` | `0.25 <= p < 0.75` | 2 | Mapping boundary at 12.5 and the middle band's behavior |
| `37.5 <= d < 50` | `0.75 <= p < 1` | 1 | Mapping boundary at 37.5 and the low band's behavior |
| `d >= 50` | `p >= 1` | No authored band: production reports a fallback and returns the vanilla `ceil(5 - 5*p)` candidate for that query only | Capture the diagnostic and check that returning inside a band still maps to an authored level |

The framework helpers feed the game's real calculations; the game still assigns
its own `audioIntensity`, halo fields, and FMOD parameter. The framework does not
write those fields. An out-of-band result can be the vanilla candidate 0 at
exactly 50 or negative beyond 50; the game's existing halo bounds check and audio
parameter behavior must be observed rather than inferred from a harness field.
Production deduplicates identical fallback text until its next binding
reconcile, so "reported" means the raw log shows the message, not a guaranteed
message for every frame.

The live point-in-time fields recorded alongside a target are
`audioIntensityReadback`, `haloDurationReadback`, `updateLapseReadback`,
`initialWarningDelayCounterReadback`, `secretsCountReadback`, and
`closestTargetPresentReadback`. They are debug/game reads for correlation. A
single timer or cache value cannot establish cadence, delay, or effective level,
and the cache values are not gameplay acceptance.

### Invalid authored domains

`arm-invalid <mode>` replaces only the TestMod invalid carrier's in-memory
`bellRules` with one deliberately malformed rule. It does not activate the
carrier. The valid patch is untouched. The expected production resolver
diagnostics are:

| Mode | Authored defect | Expected diagnostic body |
| --- | --- | --- |
| `interval` | `detectionInterval=0.049` | `Relic mechanics patch \`testmod_a_re02_bell_invalid\` bell rule \`RE02\` at index 0 has invalid detectionInterval (expected finite seconds from 0.05 through 60 inclusive); skipping the rule` |
| `warning` | `initialWarningDelay=-0.01` | `... has invalid initialWarningDelay (expected finite seconds from 0 through 60 inclusive); skipping the rule` |
| `levels` | `intensityLevels=6` | `... has invalid intensityLevels (expected an integer from 1 through 5 inclusive); skipping the rule` |
| `mapping` | two bands ending at `0.9` | `... has invalid distanceToLevel (the final upperNormalizedDistance must be exactly 1); skipping the rule` |
| `empty` | bell id only, no authored value | `... has invalid rule with no authored bell field; skipping the rule` |

The full expected line uses the carrier name and starts with
`Relic mechanics patch \`testmod_a_re02_bell_invalid\``. These strings are static
expectations derived from the production diagnostic contract, not diagnostics
read by TestMod. To reproduce, the operator arms a mode, activates the carrier
with the external production command, and captures the raw log. The resolver is
also documented and unit-tested to reject an inactive malformed rule. The
harness's `invalid-observe` only confirms that the carrier was armed and that
the live/snapshot distances remain at the vanilla 50 if applicable; it does not
read the log or prove rejection. `clear-invalid` disarms the carrier in memory;
it cannot unregister it or deactivate it.

## Commands and state

All commands are in-game console subcommands of the existing TestMod A command:

| Command | Effect |
| --- | --- |
| `statstest relicbell help` | Usage text only; no evidence mutation or marker JSON |
| `statstest relicbell catalog` | Static scenario targets, expected diagnostics, required player observations, and known public API gaps; no game read or mutation |
| `statstest relicbell status` | Read-only observation and current distance/rule phase status. Does not capture a baseline |
| `statstest relicbell observe` | Same read-only observation with the `observe` action label and phase-specific value checks |
| `statstest relicbell apply` | Gates on the baseline observation, captures baseline, applies the public DTO to 20, reads back both distances |
| `statstest relicbell revert` | Reverts the retained DTO, observes restoration to the captured baseline, and clears active state only on call success |
| `statstest relicbell reset` | Disarms the invalid carrier first; if a distance override is active, retries revert; clears distance/rule history after a successful or already-baseline reset. Never deactivates a production rules patch |
| `statstest relicbell rules-baseline` | Records the pre-activation observation; both distances must be 50 |
| `statstest relicbell rules-active` | Records an operator-reported post-activation observation; requires a stored, valid baseline and current distances at 50 |
| `statstest relicbell rules-reverted` | Records an operator-reported post-deactivation observation; requires stored, valid baseline and active observations and current distances at 50 |
| `statstest relicbell arm-invalid <interval\|warning\|levels\|mapping\|empty>` | Replaces the invalid carrier with the chosen malformed rule and records its expected diagnostic; does not activate it |
| `statstest relicbell invalid-observe` | Requires an armed invalid rule and reports current distances unchanged at 50; never proves a log diagnostic |
| `statstest relicbell clear-invalid` | Empties the invalid carrier's rule list in memory; does not deactivate or unregister the patch |

Action commands emit `[StatsRelicBell] ` followed by one JSON object. The raw
BepInEx signal carries the full evidence line; the bounded console line is a
pointer/summary containing the marker and test-only classification. `help` is
short usage and `catalog` is static reference output. Unknown actions do not
mutate state and return a bounded error summary.

Each dynamic evidence object includes `action`, `status`, `match`,
`matchMeaning`, `expected`, `actual`, `operationError`, and `note`, plus the
honesty flags above. `expected.phase` and `operatorReportedPhase=true` identify
rule and diagnostic phases that the harness did not drive. The current
distance-phase records appear in `distanceBaseline`, `distancePatched`, and
`distanceReverted`; operator-reported rule phases in `rulesBaseline`,
`rulesPatched`, and `rulesReverted`; and the armed-rule observation in
`invalidRuleObserved`. `expected.ruleExpectation` and
`expected.expectedDiagnostic` are target text, not measured production state.

The observation object contains `inventoryReady`, `owned`, `equipped`,
`snapshotCaptured`, `bellValueCount`, `snapshotDistance`, `scene`,
`liveBellCount`, `liveFieldsRead`, `liveFieldsError`, `liveInteractionDistance`,
the optional readback fields listed above, and `error`. A failed optional field
read is represented as unreadable/null rather than fabricated.

## Approved-session operation flow

Do this only in a disposable or mirrored profile with the approved safeguards
and only with the explicitly authorized TestMod build/archive. Record the full
40-character build commit, artifact/profile identity, scene, and raw BepInEx log.
Do not use a production profile or the production archive. The steps below are
instructions for a future authorized session; they were not run here.

### 1. Capture baseline and the distance phase

1. Obtain `RE02` and equip it through normal game progress or the approved
   verification setup, in the scene used for detection observation. TestMod
   never does this for you.
2. Run `statstest relicbell catalog`, then `statstest relicbell observe`. Record
   the raw baseline observation: ownership/equipment/readiness must be usable and
   snapshot and live distance should read 50. Do not proceed to `apply` if any
   gate is refused; fix the approved setup, not the evidence.
3. In the real scene, observe and record the baseline warning/detection range,
   cadence, warning delay, effective feedback, and glow/audio behavior. In
   particular record a wall beyond 20 but inside 50 and a wall inside 20.
4. Run `statstest relicbell apply`. Record the raw patched observation and check
   both distance reads changed from 50 to 20. Repeat the real range observation:
   the wall beyond 20 but inside 50 must no longer trigger warning, while the
   wall inside 20 still must. This is the detection-range consequence; the
   harness command alone does not establish it.
5. Run `statstest relicbell revert`. Record the raw reverted observation and
   check both reads returned to 50. Recheck the original range behavior. If
   revert reports a failure, keep the active override, record the error, and
   retry `revert` before doing anything else that depends on baseline.

### 2. Exercise the active bell rules

1. Keep `RE02` equipped and distance at the vanilla 50. Run
   `statstest relicbell rules-baseline` and save the raw observation.
2. Run the external production command
   `statspatch activate testmod_a_re02_bell_rules`. Capture the console/raw log
   and operator confirmation of activation. The harness did not run this step.
3. Run `statstest relicbell rules-active`. It records the observation and labels
   the phase operator-reported; status ending in
   `OBSERVED_ACTIVATION_UNVERIFIED` is intentional and is not a pass claim.
4. In the real game verify the active behavior while moving a wall through the
   ranges in the mapping table: warning starts after roughly 1.25 s rather than
   3 s; scan feedback repeats roughly every 0.75 s; feedback uses the authored
   three-level mapping at the stated distance thresholds. At each band, record
   the harness readbacks **and** what you see and hear. Repeat observations so a
   timer coincidence is not mistaken for cadence. Save any raw production
   diagnostics.
5. With the rule still active, sample `d >= 50` (for example at 50 and beyond).
   Capture the raw BepInEx diagnostic containing
   `outside the supported domain 1..3` and `using vanilla result`. Check that the
   game does not crash or leave the bound rule stuck, that return inside a band
   restores the authored effective level, and record the actual glow/audio
   indices or feedback, including whether halo fields remain unchanged at the
   fallback candidate. The required evidence is the real game's consumed and
   propagated values, not only `audioIntensityReadback`.
6. Run the external production command
   `statspatch deactivate testmod_a_re02_bell_rules`. Capture that confirmation,
   then run `statstest relicbell rules-reverted`. Status ending in
   `OBSERVED_DEACTIVATION_UNVERIFIED` is operator-reported. Recheck the real
   behavior: approximately 3 s cadence, 3 s warning delay, and the vanilla
   five-level computation. Production intentionally does not reset already
   elapsed timers, emitted warnings, or pseudo-visual debug caches on
   deactivation; wait for natural game updates and record what actually changes.

### 3. Reproduce invalid-domain rejection and clean up

For at least the modes named by the approved test plan, and preferably all five:

1. Run `statstest relicbell arm-invalid interval` (or `warning`, `levels`,
   `mapping`, `empty`), then record the raw command evidence. It shows
   `INVALID_RULES_ARMED_NOT_ACTIVATED` and the static expected diagnostic.
2. Run the external
   `statspatch activate testmod_a_re02_bell_invalid`, then play/observe enough
   for the production resolver pass. Copy the raw warning from the log and compare
   it with the expected body. The rule must be rejected; the malformed rule must
   not become the effective computation input or rewrite glow/audio/debug state.
   Record actual game glow/audio values or observed behavior, not just the
   command's unchanged-distance check.
3. Run `statstest relicbell invalid-observe` and retain the raw observation.
   Then run the external
   `statspatch deactivate testmod_a_re02_bell_invalid` and record confirmation.
4. Run `statstest relicbell clear-invalid`. The carrier remains registered with
   an empty rule list; no production API can unregister it. If a failed
   activation leaves ambiguity, verify from `statspatch list` that the carrier is
   inactive rather than assuming the harness reset it.

Finish with `statstest relicbell revert` if a distance override is still active,
then `statstest relicbell reset`, then `statstest relicbell observe`. Use
`statspatch list` to confirm both TestMod rules patches show inactive. Preserve
all raw per-phase lines and diagnostics for the evidence bundle. End only in the
approved disposable/mirrored profile; never copy any of this runtime state into
a production save or profile.

## Interpretation of result statuses

Distance results:

- Inactive read-only observations are `INACTIVE_BASELINE_DISTANCE_OBSERVED` /
  `BASELINE_DISTANCE_OBSERVED` when both reads are 50 and gate-ready, with
  `..._MISMATCH` variants otherwise.
- Active read-only observations are `ACTIVE_DISTANCE_OBSERVED` /
  `DISTANCE_PATCHED_OBSERVED` when both reads are 20 and gate-ready, otherwise
  `..._MISMATCH`.
- `apply` gate refusals begin `APPLY_REFUSED_` (observation error, inventory
  unavailable, not owned, not equipped, snapshot unavailable, bell value count,
  live bell count, live fields unreadable, distance unreadable, or distance not
  baseline). An already-active apply is refused as `ALREADY_ACTIVE_...`.
- Apply reports `DISTANCE_OVERRIDE_TARGET_OBSERVED` on a successful call with
  the target observed, or a `_MISMATCH`/`_CALL_FAILED` variant otherwise. Revert
  reports `REVERTED_BASELINE_RESTORED`, or a mismatch/failed variant; reset
  statuses are prefixed `RESET_`. A `match=true` on these lines only means the
  deterministic distance invariant held. Never relabel a fallback, mismatch, or
  call failure as verified gameplay.

Rule results:

- `RULES_BASELINE_OBSERVED` requires only a gate-ready baseline at 50; otherwise
  `RULES_BASELINE_DISTANCE_MISMATCH`.
- `rules-active` reports `RULES_ACTIVE_WITHOUT_BASELINE_OBSERVATION`,
  `RULES_ACTIVE_BASELINE_OBSERVATION_MISMATCH`,
  `RULES_ACTIVE_DISTANCE_MISMATCH`, or
  `RULES_ACTIVE_OBSERVED_ACTIVATION_UNVERIFIED`. Only the last status is the
  intended operator-reported checkpoint, and its `match=true` still proves only
  that the recorded baseline and current distances satisfied 50; it is never an
  activation or timing proof.
- `rules-reverted` similarly separates missing pair, invalid baseline, invalid
  active snapshot, and current-distance mismatch from the intended
  `RULES_REVERTED_OBSERVED_DEACTIVATION_UNVERIFIED`. A previously mismatched
  recorded phase cannot be made true by a later good readback.
- Invalid-phase lines are `INVALID_RULES_ARMED_NOT_ACTIVATED`,
  `INVALID_OBSERVE_WITHOUT_ARMED_RULE`,
  `INVALID_OBSERVE_DISTANCE_UNCHANGED_DIAGNOSTIC_OPERATOR_CHECK`,
  `INVALID_OBSERVE_DISTANCE_MISMATCH_DIAGNOSTIC_OPERATOR_CHECK`,
  `INVALID_RULES_CLEARED_IN_MEMORY`, or `UNKNOWN_INVALID_DOMAIN`. Arming and
  clearing intentionally report `match=false` because no positive invariant is
  claimed. `invalid-observe` reports `match=true` only for the
  `UNCHANGED_..._OPERATOR_CHECK` status, meaning an armed mode and unchanged
  distance were recorded. No invalid-phase status proves activation or a
  diagnostic.

Any `match=false`, refusal, mismatch, call failure, exception, or unreadable
field is evidence of that outcome and must be preserved, not retried away. A
failed revert must remain active and retained until an explicit successful retry
or reset. Histories record actual reads, including failed ones where specified.

## Public API gaps and what remains unverified

No production public API was added for this slice. These exact gaps prevent the
harness from claiming more:

1. There is no public production API for TestMod to activate, deactivate, or
   query a registered `RelicMechanicsPatch`. The existing `statspatch` console is
   operator-driven; the harness cannot verify that a patch is active, owns a
   claim, or is unbound.
2. No public API exposes `PatchSession` ownership, the bound live bell, or the
   immutable `RelicBellPlan`. The rule fields in JSON are static targets, not
   active-plan readback.
3. No public API subscribes to, samples, or traces the game's `Update` cadence,
   warning timing, or computed effective intensity each frame. Timer/counter
   fields are point-in-time reads and cannot prove the 0.75 s cadence, 1.25 s
   delay, or runtime mapping by themselves.
4. TestMod cannot read BepInEx log diagnostics. Invalid-domain rejection and
   out-of-range fallback/report strings must be captured from the raw log by the
   operator; `expectedDiagnostic` is not proof a diagnostic was emitted.
5. There is no harness hook to trigger or observe detection gameplay. Real wall
   distance thresholds, warning behavior, the effective computed intensity
   consumed by the game, and glow/audio behavior require a player in the game.
   The automated tests use plain sentinels to show the production pass itself
   never writes presentation/audio/debug fields; they do not execute Unity or
   prove the game's downstream handling.
6. The registry has no unregister API. `clear-invalid`/`reset` leave the empty
   carrier registered; the operator must deactivate it externally if activated.

Consequently this slice supports, but does not satisfy the real-game evidence
clause of #131. An approved session must still collect baseline/patched/reverted
evidence for both the typed distance and manual rules, raw invalid/fallback
diagnostics, and actual consumed gameplay values and presentation behavior.

## Local automated coverage

The new tests are `RelicBellHarnessTests` and `RelicBellRuleScenarioTests` under
`Blasphemous.Framework.Stats.Tests/TestMod`. They cover:

- the pure session state machine, honest flags/fields, command routing and
  bounded console output, catalog targets/steps/gaps, duplicate-apply refusal,
  all distance gates, exception capture, apply mismatch, failed apply/revert
  retention and retry, reset precedence and history behavior;
- operator-reported rules phases and ordering gates, all five invalid modes,
  unknown mode/no-armed-rule behavior, and the typed DTO factory's domain checks;
- the exact DTO's apply/revert through the production `ItemPatchApplier` against
  an in-memory fake item host, proving only the typed distance is changed while
  other captured values remain unaffected;
- the existing production bell resolver and plan, valid target inputs and band
  mapping, invalid rules rejected with exact diagnostics even when inactive,
  first-owner selection, missing live target, and fallback/report behavior with
  a plain sentinel proving the rule pass never writes glow, audio, halo, or debug
  state and keeps its binding for in-band queries.

The fakes do not instantiate the BepInEx plugin, load Unity, run Harmony
transpilers, or execute `UnityRelicBellVerificationIO`. Passing local tests is
not in-game validation. Build and test counts for this change are reported in
the implementation handoff; rerun the repository Release build/test after any
edit rather than treating this document as a test record.
