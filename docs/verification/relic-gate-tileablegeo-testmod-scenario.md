# REL #129 TestMod A scenario: named Relic gates and TileableGeo

## Status and authority boundary

This runbook describes a **test-only evidence protocol** implemented in TestMod A. It is not a
gameplay pass. The implementation work and its automated tests used fake I/O and did not start the
game, deploy a mod, select a profile, manipulate a save, or operate runtime configuration. A real
result may be recorded only by an authorized operator in an approved real-game session using an
approved disposable or mirrored save on the Real profile.

Every structured line produced by this scenario has

```
classification=test-only-relic-gate-scenario-evidence-not-gameplay-pass
gameplayEffectVerified=false
```

The command records read-only game observations and the operator's explicit player observation. It
never upgrades either into `gameplayEffectVerified=true`, never marks an acceptance item as passed,
and never changes a production default, prefab, original asset, profile, save, or runtime setting.
TestMod A does not equip, unequip, grant, remove, save, load, teleport, show, hide, or write a
TileableGeo component in this scenario. The operator performs all gameplay setup, patch activation,
movement, and restoration.

The evidence line identifies the scenario or gate, phase, expected rule state, **operator-reported**
rule state, scene, consumer, expected result, reported result, source of the report, and read-only
state. Rejected commands and diagnostic notes also carry the classification and
`gameplayEffectVerified=false`.

## Scope

Named PlayMaker gates:

| Gate id | Scene | Consumer | Real baseline setup | Test patch |
| --- | --- | --- | --- | --- |
| `RE04.LeftPuzzleCheck` | `D01Z05S21` | `LeftPuzzleCheck/FSM/Puzzle Check/Is RE04 equipped?` | RE04 not equipped in any real slot | `rel129_gate_re04_leftpuzzlecheck_true` |
| `RE04.RightPuzzleCheck` | `D01Z05S21` | `RightPuzzleCheck/FSM/Puzzle Check/Is RE04 equipped?` | RE04 not equipped in any real slot | `rel129_gate_re04_rightpuzzlecheck_true` |
| `RE03.Redento.D01Z03S06` | `D01Z03S06` | `Redento/FSM/Penitent has RE03?` | RE03 not in the real owned-Relic list | `rel129_gate_re03_redento_d01z03s06_true` |
| `RE03.Redento.D03Z01S03` | `D03Z01S03` | `Redento/FSM/Penitent has RE03?` | RE03 not owned | `rel129_gate_re03_redento_d03z01s03_true` |
| `RE03.Redento.D04BZ02S01` | `D04BZ02S01` | `Redento/FSM/Penitent has RE03?` | RE03 not owned | `rel129_gate_re03_redento_d04bz02s01_true` |
| `RE03.Redento.D04Z01S04` | `D04Z01S04` | `Redento/FSM/Penitent has RE03?` | RE03 not owned | `rel129_gate_re03_redento_d04z01s04_true` |
| `RE03.Redento.D04Z02S20` | `D04Z02S20` | `Redento/FSM/Penitent has RE03?` | RE03 not owned | `rel129_gate_re03_redento_d04z02s20_true` |
| `RE03.Redento.D17Z01S04` | `D17Z01S04` | `Redento/FSM/Penitent has RE03?` | RE03 not owned | `rel129_gate_re03_redento_d17z01s04_true` |

The four TileableGeo scenarios are `tileable.affectedByRelic`,
`tileable.radius.default` (family-wide authored `relicEffectiveRadius`),
`tileable.radius.instance` (one loaded authored occurrence), and
`tileable.relicEquipped` (runtime-only effective equip input consumed by the distance gate).

The scenario does not test unrelated callers, other Relic families, bells, or TestMod B. Existing
production tests cover those boundaries. This runbook supplies evidence for the named consumers
only.

## Prerequisites for a future authorized session

1. Use only a real-game session authorized for Real-profile verification and its approved
   disposable or mirrored save. Do not use a primary save. The harness never copies, edits,
   replaces, or saves a profile.
2. Have the authorized operator deploy TestMod A (and the dependency versions required by the
   ordinary build) using the normal deployment process. This repository change does not deploy it.
3. Prepare the real inventory through normal gameplay or the approved mirror. The harness only
   reads it. For RE04 gates RE04 must really be off all three slots. For RE03 gates RE03 must not
   be in the real owned-Relic list; merely unequipping it is insufficient. Tileable scenarios need
   real RE10 equipped or unequipped as specified below. Never use TestMod's old inventory-mutating
   preparation commands for this scenario.
4. Load the target scene and keep all unrelated Relic patches inactive. Use only the named
   `rel129_...` patch for the current phase. Check `statspatch list` before starting. For a lesson
   or dialogue target, use a fresh approved mirror/reload when the previous real observation has
   already changed progression state.
5. Confirm the harness's registration boundary. When TestMod A registers services it requests its
   eleven fixed patches. `statstest relicgate list` logs them. Registration in the framework's
   void `RegisterStatsPatch` API cannot be acknowledged by TestMod, so evidence says
   `registrationEvidence=request-returned-acceptance-not-readable-by-testmod`. Also run
   `statspatch list`: the exact named patch must appear before it is activated. A returned call is
   not proof that the patch was accepted. A rejected harness command that names a registration
   failure is not evidence of a patched result.
6. `statspatch activate <name>` and `statspatch deactivate <name>` are operator actions. Follow
   their console output about immediate activation or deferred application. Confirm the intended
   patch with `statspatch list active` or `statspatch list inactive`. The harness cannot read
   `PatchSession` activation state. Its `rule-inactive` / `rule-active` argument is therefore an
   operator attestation, logged as `operator-reported-...-unverified-by-testmod`; it is not an
   instrumented rule-activation read.

Every record reports the owned list (`realInventoryRelicOwned`), the three slots
(`realInventoryRelicSlots`), real RE03/RE04/RE10 ownership and equip checks, and hard equality of
the inventory in-memory persistent projection against baseline. `inventoryEvidenceKind` explicitly
says `in-memory-persistent-projection-not-disk-save`: this is the game's pure projection method,
not a disk read and not proof about save-file bytes. The real inventory predicates, owned list,
slots, and projection are hard invariants. A difference rejects the phase without recording it.
Event flags are recorded sorted in memory. Flag differences are allowed as diagnostics because
real door/dialogue progression and player movement may legitimately change them.

## Output and retry semantics

Instantiate one TestMod A process for one evidence run. Full structured lines go to the BepInEx
log; the console receives a bounded summary. Preserve the full log before using `reset`.

* `BASELINE_RECORDED`, `PATCHED_RECORDED`, or `EVIDENCE_COMPLETE_NOT_GAMEPLAY_PASS` means this
  test-only record was accepted. A final line with `comparison=EXPECTED_SEQUENCE_REPORTED` means
  only that the three operator reports matched the expected sequence. It still ends in
  `gameplayEffectVerified=false` and `NOT_GAMEPLAY_PASS`.
* `EVIDENCE_COMPLETE_WITH_MISMATCH_NOT_GAMEPLAY_PASS` and
  `comparison=REPORTED_SEQUENCE_MISMATCH` mean at least one real player report differed. Keep it
  as a mismatch; do not overwrite it or call it a pass. Reset or a fresh process is required for a
  new attempt.
* `status=REJECTED reason=...` is never recorded and does not advance the phase state machine.
  Correct setup, read availability, registration, or activation and retry the same phase.
  Fixed-patch registration is attempted once at service registration and is not retried inside
  that process; a fixed-patch registration failure requires a fresh authorized session and
  inspection of the framework registration log.
* `statstest relicgate status` prints local protocol state. `statstest relicgate reset` clears
  only local evidence for all gates and TileableGeo scenarios and clears target selection. It does
  not unregister patches, deactivate rules, change inventory, or erase the ModLog. Because reset
  clears every local scenario, preserve prior evidence first. A new `tileable.radius.instance`
  baseline requests a new numbered patch; registered names are not reclaimed.
* `tileable.radius.instance` requests its patch when its baseline is accepted. The baseline
  evidence prints the exact name, for example `rel129_tile_radius_instance_01`. Confirm that name
  in `statspatch list` before activating it. A baseline rejected for registration failure records
  no progress; retry can request the same number.

Common syntax:

```
statstest relicgate list
statstest relicgate status
statstest relicgate reset
statstest relicgate gate <exact-gate-id> <baseline|patched|reverted> <blocked|passed> <rule-inactive|rule-active>
statstest relicgate tileable scan
statstest relicgate tileable select <index>
statstest relicgate tileable <scenario> <baseline|patched|reverted> <hidden|shown> <rule-inactive|rule-active>
statspatch list
statspatch list active
statspatch list inactive
statspatch activate <name>
statspatch deactivate <name>
```

The rule-state argument must be `rule-inactive` for baseline and reverted and `rule-active` for
patched. The harness rejects a mismatch. The outcome argument is the operator's current
observation, not automatically set from expected behavior.

## Named RE04 and RE03 gate procedure

Repeat independently for each of the eight exact ids in the table. Activate only that gate's named
patch for the patched phase and deactivate it before recording reverted.

1. Load the gate's scene with the real prerequisite absent as specified in the table. Confirm all
   `rel129_gate_...` patches are inactive using `statspatch list inactive`. Perform the real
   interaction or attempt the real door/dialogue action and observe the vanilla blocked result.
   Do not change real inventory. Record:

   ```
   statstest relicgate gate <gate-id> baseline blocked rule-inactive
   ```

   The accepted baseline records scene match, consumer identity, item/action, real owned list,
   slots, inventory projection, and event flags. RE04 patches force only
   `ItemIsEquiped("RE04")` at the two named check sites. RE03 patches force only
   `ItemIsOwned("RE03")` at the six named Redento sites. They do not grant or equip anything.
2. Keep the real prerequisite absent. Activate the one patch printed as `patch=` in baseline
   evidence with `statspatch activate <patch-name>`. Follow deferred-activation output if any;
   confirm it is listed active before observing. Perform the same real interaction. Record only
   what the player actually observes: a successful advanced door/check outcome or successful
   Redento dialogue/flow is `passed`. A refusal or unchanged blocked outcome is `blocked`.

   ```
   statstest relicgate gate <gate-id> patched passed rule-active
   ```

   Substitute `blocked` if that is genuinely observed. The protocol stores the report either way;
   a mismatch is not converted into a pass. A changed inventory rejects instead. Event-flag
   changes caused by the real interaction are listed as `eventFlagDiffDiagnostics` and do not fail
   the inventory invariant.
3. Deactivate that same patch with `statspatch deactivate <patch-name>`. Follow its output and
   confirm the name is inactive. Where progression permits, observe the vanilla blocked outcome
   again on a restored or fresh approved disposable state; otherwise record only what the actual
   restored state lets the player observe and treat limitations in the report as limitations. Do
   not manufacture restoration by editing flags or inventory.

   ```
   statstest relicgate gate <gate-id> reverted blocked rule-inactive
   ```

An accepted final gate line contains `expectedResult`, `reportedOutcome`, `observedResult`,
`observedSource=player-observation-not-instrumentation`, scene, consumer, rule activation
attestation, the real inventory snapshot, and `comparison=EXPECTED_SEQUENCE_REPORTED` only when
the player reported blocked, passed, blocked for that gate. The final status is still
`COMPLETE_NOT_GAMEPLAY_PASS`. Record limitations such as dialogue already consumed after a real
successful observation in the campaign report; do not claim an unobserved reverted interaction.

## TileableGeo discovery and field checks

Run this procedure only while every `rel129_...` patch is inactive. Load the authored scene and
stand in it as the real player. `statstest relicgate tileable scan` reads active-scene runtime
`TileableGeo` components only, prints observed authored fields, current enum state, and 2D
player-to-component distance, and logs one candidate per index. Its ordering is deterministic by
plain identity; paths are runtime discoveries, not shipping claims. Clones are excluded. Scan
does not prove asset identity or a save location. Then select an index:

```
statstest relicgate tileable scan
statstest relicgate tileable select <index>
```

Selection is locked after the first accepted tileable phase. Reset or a fresh process is needed
to choose another target. Selection and reads never write the component. Refresh the scan in a
new process if the scene or component set changes.

The player must wait for the target to settle. Report `shown` only when it is visibly shown and
`hidden` only when it is visibly hidden. Read `currentState` is recorded as a diagnostic; a
transitional or different state sets `stateAgreesWithReport=false` and the final
`stateReportConsistency` is diagnostic. It never turns into an automatic gameplay pass. The
runtime-only effective equip input has no public getter and is never written to the component:
evidence says `observedFocusRuntimeRelicEquipped=unavailable-never-written-to-component-or-publicly-readable`.
Expected runtime equip is derived from the real inventory except for the explicitly active
runtime-only exception, which is operator-attested and remains unreadable.

At baseline the harness snapshots all loaded runtime candidates. At patched it verifies every
candidate against the expected authored fields for that patch, including that non-selected
instances keep baseline values. At reverted it verifies every candidate equals its baseline
value. A field mismatch, candidate-set change, missing selected occurrence, wrong active scene,
or unavailable distance/read rejects without advancing. Inventory/projection equality is
required in every phase. Tileable evidence says `testModComponentWrites=none`; all component
field changes seen in evidence come from the ordinary registered patch, applied by production.

### 1. Authored `affectedByRelic`

Use real RE10 equipped in a real slot. Start with a hidden target and stand strictly inside its
baseline authored radius. The harness checks the strict distance/radius relation.

1. Baseline: observe target shown. Record
   `statstest relicgate tileable tileable.affectedByRelic baseline shown rule-inactive`.
2. Move back outside the authored radius while the patch is inactive and wait until the target is
   hidden. Activate `rel129_tile_affected_relic_false`; confirm it is active. Move strictly back
   inside the authored radius while RE10 remains really equipped. Production's authored family
   `affectedByRelic` is now read as `false`, so distance/equip checks do not run and the target
   should stay hidden even inside the radius. Observe hidden and record
   `statstest relicgate tileable tileable.affectedByRelic patched hidden rule-active`.
3. Deactivate the patch, confirm inactive, retreat outside and wait for hidden if necessary, then
   approach inside again. Observe shown and record
   `statstest relicgate tileable tileable.affectedByRelic reverted shown rule-inactive`.

Patched evidence must show expected/observed `affectedByRelic=false` and radius still equal to
its baseline value. Reverted evidence must show every field restored to baseline.

### 2. Family-default `relicEffectiveRadius`

Use real RE10 equipped and a hidden target whose baseline authored radius is below 24. Choose a
feasible player position with distance strictly greater than the baseline radius and strictly
less than 24. The baseline record rejects unless all three values satisfy that relation.

1. Baseline at that position: target is outside vanilla radius and hidden. Record
   `statstest relicgate tileable tileable.radius.default baseline hidden rule-inactive`.
2. Activate `rel129_tile_radius_default_24`; confirm active. Stay at that position while RE10
   remains really equipped. The family default now reads 24 for every loaded TileableGeo
   candidate, so the target appears. Observe shown and record
   `statstest relicgate tileable tileable.radius.default patched shown rule-active`.
3. Deactivate, confirm inactive, remain in the same distance interval, wait and observe hidden.
   Record
   `statstest relicgate tileable tileable.radius.default reverted hidden rule-inactive`.

Patched evidence must show all candidates at radius 24; reverted evidence must show every
candidate back at its baseline radius. A player who moves outside 24 gets a setup rejection;
move back to the required interval and retry patched.

### 3. Loaded-instance exception `relicEffectiveRadius`

Use real RE10 equipped and a hidden target with baseline authored radius above 5.5. Pick a
feasible position with distance strictly greater than 5.5 and strictly less than that baseline
radius.

1. Baseline at that position: the target is inside vanilla radius and visible. Record
   `statstest relicgate tileable tileable.radius.instance baseline shown rule-inactive`. This
   registration-as-baseline step requests the selector-bound patch and prints its numbered name
   and exact scene/path/component type/occurrence in the evidence. Confirm the name appears in
   `statspatch list`.
2. Activate that printed `rel129_tile_radius_instance_NN`; confirm active. Stay at the same
   position. Only the selected loaded occurrence reads 5.5; every other candidate keeps its
   baseline radius and authored affected flag. The player is now outside 5.5 and the target
   hides. Observe hidden and record the scenario as `patched hidden rule-active` with that exact
   patch name shown in evidence.
3. Deactivate, confirm inactive, stay in the interval and wait for the target to show again.
   Record `reverted shown rule-inactive`. All fields and non-selected instances must equal
   baseline.

If a non-selected instance also changed, patched evidence names the mismatch and rejects. The
next accepted baseline after reset uses a new number because registered patches are not
unregistered.

### 4. Runtime-only `relicEquipped` and distance

Use a state where real RE10 is **not equipped in any slot** (owning it is allowed). Start with a
hidden target and stand strictly inside its baseline authored radius; the harness checks
`distance < baseline radius`.

1. Baseline with RE10 really unequipped: observe hidden. Record
   `statstest relicgate tileable tileable.relicEquipped baseline hidden rule-inactive`.
2. Activate `rel129_tile_relic_equipped_runtime_true`; confirm active. Keep real RE10
   unequipped. Inside authored radius, the runtime-only effective equip input is forced true for
   this consumer, so the target appears. Observe shown. As an additional required player check of
   distance while the same patch stays active, move strictly outside the authored radius and
   observe the target hide; return strictly inside and observe it shown again. Only then record
   the patched phase as

   ```
   statstest relicgate tileable tileable.relicEquipped patched shown rule-active
   ```

   The structured line records the inside-radius shown report and the read authored fields,
   distance, real inventory, and `expectedFocusRuntimeRelicEquipped=true-runtime-override-unreadable-by-public-api`.
   The outside-radius observation is an explicit player observation step, not an extra
   instrumented record. Do not claim the harness read or wrote the runtime-only value.
3. Deactivate, confirm inactive, stand inside authored radius again with RE10 still really
   unequipped. The target hides. Record
   `statstest relicgate tileable tileable.relicEquipped reverted hidden rule-inactive`.

Across all phases the real owned list and three slots must remain equal to baseline. Authored
`affectedByRelic` and `relicEffectiveRadius` remain at baseline even while the runtime-only
exception makes the target visible; the harness checks every loaded candidate's authored fields.
This scenario is precisely why the exception cannot be presented as an authored component
change or as a `gameplayEffectVerified=true` result.

## What a real campaign report may claim

With full BepInEx lines for all eight gates and four TileableGeo scenarios, the authorized
operator may report that the named local scenarios were exercised in the real game and quote
their player observations, read fields, inventory invariant outcomes, diagnostic flag changes,
and any mismatches or rejected attempts. Each accepted completion still says
`NOT_GAMEPLAY_PASS` and `gameplayEffectVerified=false`; formal acceptance belongs to the review
process and must independently examine the real evidence and its limitations.

Do not omit:

* Rule activation was operator-attested after `statspatch list`, not read by TestMod.
* Text registration was a returned request, not a framework acknowledgement; operator checked
  `statspatch list`.
* Runtime-only equip was never read or written by TestMod; its outcome is player-observed and the
  patched scenario's outside-radius/return checks are manual player steps.
* Inventory equality used read-only predicates and the game's pure in-memory persistent
  projection. It did not compare disk save bytes. The harness issued no save/load mutation.
* Event flags were diagnostics only; a gate's real success can change them. The player's actual
  observation and recorded event differences must be retained.
* `currentState` is a diagnostic snapshot that may be transitional. Only settled player reports
  drive expected/observed comparison, and even agreement is not an automated gameplay pass.
* Reverted observations require the actual restored game state. A consumed dialogue or progressed
  puzzle that cannot be replayed on the approved disposable state must be reported as a limitation
  rather than fabricated or reset through forbidden manipulation.

## Local automated verification and known gaps

From the repository root:

```
dotnet build Blasphemous.Framework.Stats.sln -c Release --nologo
dotnet test Blasphemous.Framework.Stats.sln -c Release --nologo --no-build
```

`Blasphemous.Framework.Stats.Tests/TestMod/RelicGateScenarioTests.cs` links the same pure protocol
model into the xUnit assembly and uses a fake `IRelicGateScenarioGameIO`. It covers the eight
identities, manual patch DTO authors, registration request/idempotence/failure boundaries,
dispatcher arguments, marked evidence fields, strict baseline/patched/reverted state, rejection
and retry without advancing, real inventory hard invariants, diagnostic event flags, all four
TileableGeo expectations, family-wide versus loaded-instance field checks, runtime-only evidence
labels, reset, and dynamic registration naming. These tests execute no plugin lifecycle, Unity
component, live `ModServiceProvider`, stats patch pass, scene, inventory service, or save.

The live Unity read-only adapter compiles against the existing references but has not been run by
the implementation worker. Remaining real-session work is the operator campaign above. No new
production public API or Harmony hook was added. A future requirement to instrument activation
state or the runtime-only effective equip value would need a separately authorized production
read API; this scenario deliberately does not guess either value.
