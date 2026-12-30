# RelicEffect restoration scenario runbook (TestMod A)

## Status and evidence boundary

**Scenario code, fake-host tests, and this runbook are present; no real-game
run was performed for #132.** Writing and testing this slice did not launch the
game, load BepInEx or the TestMod plugin, deploy a profile, read or edit a save,
invoke a console command in the game, or observe gameplay. The real-game steps
below are instructions for a later, authorized session, not a report of results.

The scenario is an explicit, opt-in part of **TestMod A only**. It is not
production gameplay, a launch default, a save migration, or an automatic grant.
Every evidence record states:

- `classification`: `test-only-relic-effect-verification-not-gameplay-pass`
- `gameplayEffectVerified`: `false`
- `claimScope`: `readable-live-state-only-no-gameplay-pass`
- `playerObservationRequired`: `true`

`match: true` means only that the readable values collected by this command
agree with the expectation for that step. It never means a player saw the
expected trap, mud, or poison behavior, and it never replaces a recorded real
session. `match` is a lower-case JSON boolean; the console summary formats it
as `true` or `false`.

The scenario reuses the existing production public Relic patch path. It adds no
production Harmony hook, save field, asset, production default, Relic grant, or
equip operation. It does not generalize to non-Relics or change the existing
`relic` subcommand.

## What the five scenarios cover

| Scenario id | Relic to own and equip | DTO operation | Live state read |
| --- | --- | --- | --- |
| `reliceffect-cherub-trap` | `RE05` | `effectDeletions`: delete the native enabled `CherubRelicEffect`; revert recreates that exact subclass | Single active `CheckTrap` target under `Penitent`, its `AvoidTrapDamage`, and Relic component identities |
| `reliceffect-dirtynail-mud` | `RE01` | `effectAdditions`: add a managed `DirtyNailRelicEffect`; revert removes it | Every live `MudAreaEffect`: target identity, `IsDisabled`, and `unafectedByRelic`; you must supply the claimable, pre-disabled, and exempt-enabled roles below |
| `reliceffect-silverlung-poison` | `RE01` | `effectAdditions`: add a managed `SilverLungRelicEffect`; revert removes it | Every live `PoisonAreaEffect`: target identity and `IsDisabled`; you must supply the claimable and pre-disabled roles below |
| `reliceffect-dirtynail-component` | `RE03` | `effectDeletions`: delete the native enabled `DirtyNailRelicEffect`; revert recreates that exact subclass | Only the Relic's components and unrelated components. **No mud area is read, claimed, enabled, or disabled by this scenario.** |
| `reliceffect-silverlung-component` | `RE07` | `effectDeletions`: delete the native enabled `SilverLungRelicEffect`; revert recreates that exact subclass | Only the Relic's components and unrelated components. **No poison area is read, claimed, enabled, or disabled by this scenario.** |

The area scenarios deliberately use `RE01` as a TestMod-only carrier for a
JSON-added managed component. This is an inventory DTO experiment, not a claim
that DirtyNail or SilverLung is normally installed on `RE01`. The native
`RE03`/`RE07` delete scenarios are separate on purpose: deleting a vanilla
consequence does not make its areas patch-owned, so those two scenarios make no
area-behavior claim. Use the `-mud` and `-poison` scenarios for the area-behavior
acceptance items.

### Exact component and value checks

- Each delete scenario starts with exactly one enabled RelicEffect component of
  the selected subclass and no other RelicEffect component on the target Relic.
  While active, that component must be absent after the exact lifecycle delete.
  Revert must produce a **new instance** of the same exact subclass, enabled,
  not the old instance id reused by a fake.
- Each add scenario starts with no RelicEffect component. While active it must
  show a new enabled instance of the exact subclass; after revert the added
  component must be gone and the baseline instance set restored.
- "Value" here is what this slice can read: the full subclass type name,
  Unity instance id, enabled state, and the trap/area values above. The
  production RelicEffect value adapters for these subclasses carry no
  additional serialized fields to compare.
- Every observation also lists non-RelicEffect `MonoBehaviour` components. Their
  type, instance id, and enabled state must stay unchanged. The existing
  external Items host type is `Blasphemous.Framework.Items.ModItemEffectSystem`.
  If present, it is recorded in `otherComponents`, counted in
  `externalItemsHostsPresent`, and checked by `externalItemsHostsUnchanged`.
  It is never selected for deletion, disabling, replacement, or modification.
  The scenario does not install an external Items mod; a host absent from the
  profile is simply absent from the observation, not simulated.

## Console entry points

Run these in the disposable TestMod A session, not in a normal profile:

| Input | Effect |
| --- | --- |
| `statstest reliceffect` | Logs usage only. The console receives a bounded pointer; detailed usage is in the BepInEx log. |
| `statstest reliceffect help` or `statstest reliceffect <scenario> help` | Logs general or scenario-specific usage. No state is changed. |
| `statstest reliceffect <scenario> status` | Read-only live snapshot and evaluation. Does not apply, revert, seed, or inject anything. |
| `statstest reliceffect <scenario> observe` | Read-only live snapshot; use it around player observations and to resolve a next-frame pending status. |
| `statstest reliceffect <scenario> activate` | Checks every baseline gate, then applies this scenario's single DTO operation using the public `InventoryItemData.SetValueToAllTargets` path. |
| `statstest reliceffect <scenario> seed` | Test setup only, area-add scenarios only, inactive only: raw-writes one eligible enabled non-exempt area to disabled to supply a missing pre-disabled role. Read the warning below before using it. |
| `statstest reliceffect <scenario> conflict` | Active controlled scenarios only, once per cycle: raw-writes the opposite of the patched value to the controlled trap or first patch-owned area. This simulates a later write; it is not a third-party mod detector. |
| `statstest reliceffect <scenario> revert` | If active, calls the public `RevertValueToAllTargets` path and reads the result. If inactive, it is read-only and never calls the DTO again. |
| `statstest reliceffect <scenario> reset` | Active: revert and clear this scenario's history only after the revert call succeeds. Inactive: read-only recovery report. Reset never undoes a precondition seed. |

Only one scenario may be active at a time. Starting another scenario while one
is active is refused read-only with `OTHER_SCENARIO_ACTIVE`. Starting the active
scenario again is read-only. Unknown scenarios, actions, missing arguments, and
extra arguments are rejected with usage text. See
[the Relic ItemFlag harness runbook](testmod-relic-verification-harness.md) for
the sibling TestMod-A evidence conventions; this file is self-contained for the
RelicEffect scenario.

The full `[StatsRelicEffect] {...}` JSON line is written to the BepInEx log.
The console returns only a flattened summary capped at 240 characters. Keep the
raw BepInEx log, not a screenshot of the shortened console line, as structured
evidence.

## Safeguards and setup for a later authorized real session

1. **Isolate the run.** Use the approved Real-profile safeguards: a dedicated
   verification profile or a disposable, mirrored copy of the profile and save.
   Record the source and leave the original untouched. Deploy only the opt-in
   TestMod A verification build to that disposable profile. Do not deploy it to
   or edit the original profile, saves, assets, prefabs, or production defaults.
2. **Choose and record the evidence method in advance.** Use the approved
   in-game evidence/capture method for the real run. Keep real-session evidence
   separate from automated fake-host test output and from any earlier startup
   smoke record. A startup smoke does not establish any claim in this runbook.
3. **Prepare legitimate inventory state.** Via ordinary gameplay or an already
   approved public inventory setup, own and equip the Relic in the scenario's
   row. This scenario never grants or equips a Relic for you and never repairs a
   save. If the Relic is missing, unequipped, unreadable, or its baseline does
   not match, activation refuses instead of repairing it.
4. **Load a suitable scene and stand where the behavior can be observed.** The
   scenario evaluates the scene and targets that exist at that moment. Keep the
   Relic equipped and the relevant scene loaded through the whole cycle. Moving
   to another scene or letting targets unload can change the live set and must
   be reported as drift/mismatch, not edited away. A reload with the untouched
   mirror is cleaner than continuing after an unexplained mismatch.
5. **Record the baseline before activating.** Run `status` and `observe` and
   preserve their raw lines. Activation performs its own fresh baseline read and
   refuses before constructing any patch DTO if the gates do not pass.

The button/console interaction and exact approver, mirror location, build hash,
and capture tooling belong to the later authorized session. They are not
invented or claimed here.

## Acceptance gates and refusals

Every `ACTIVATE_REFUSED_*` is a safe non-pass with no DTO apply. Its evidence
still contains the actual live observation alongside the expected baseline.
Do not edit runtime state or save data just to force a gate.

| Scenario | Baseline requirements checked before any apply |
| --- | --- |
| Cherub delete | Inventory available; Relic owned, equipped, and readable with target/scene identity; exactly one enabled `CherubRelicEffect` and no other RelicEffect; exactly one active `CheckTrap` under `Penitent` with identity; `AvoidTrapDamage` readable and `true`. |
| DirtyNail mud add | Inventory/Relic checks; no existing RelicEffect component; every loaded mud area readable with kind and identity and active; at least one enabled non-exempt area to be patch-owned, at least one disabled non-exempt area already present, and at least one enabled exempt area. |
| SilverLung poison add | Inventory/Relic checks; no existing RelicEffect component; every loaded poison area readable with kind and identity and active; at least one enabled area to be patch-owned and at least one already disabled area. Poison areas have no exempt role. |
| DirtyNail / SilverLung native delete | Inventory/Relic checks; exactly one enabled component of the selected native subclass and no other RelicEffect. No area or trap requirement applies to these two scenarios. |

Relevant refusal codes include `ACTIVATE_REFUSED_NOT_OWNED`,
`ACTIVATE_REFUSED_NOT_EQUIPPED`, `ACTIVATE_REFUSED_RELIC_UNREADABLE`,
`ACTIVATE_REFUSED_INVENTORY_UNAVAILABLE`,
`ACTIVATE_REFUSED_RELIC_EFFECT_BASELINE_MISMATCH`,
`ACTIVATE_REFUSED_NO_TRAP_TARGET`,
`ACTIVATE_REFUSED_AMBIGUOUS_TRAP_TARGET`,
`ACTIVATE_REFUSED_TRAP_BASELINE_NOT_PROTECTED`,
`ACTIVATE_REFUSED_NO_CLAIMABLE_ENABLED_AREA`,
`ACTIVATE_REFUSED_NO_PRE_DISABLED_AREA`, and for mud
`ACTIVATE_REFUSED_NO_EXEMPT_ENABLED_MUD_AREA`, plus the identity, inactive
target, kind, readability, and observation-error codes in the actual record.

### About `seed`: setup, not evidence of pre-existing game state

The shipped game data documented for this work has no pre-disabled mud area, so
a real scene may satisfy the mud pre-disabled gate only after deliberate setup.
For the test-only scenario, `seed` supplies that precondition:

- It is allowed only for `reliceffect-dirtynail-mud` and
  `reliceffect-silverlung-poison`, only while that scenario is inactive, and
  only once per scenario per TestMod plugin session. A second call reports
  `SEED_ALREADY_SEEDED`.
- It needs at least two enabled non-exempt areas of the right kind. It picks
  the last eligible one, records its identity and prior state, calls the raw
  `MudAreaEffect.EnableEffect(false)` or `PoisonAreaEffect.EnableEffect(false)`,
  and then reads it back. The writer is `TestModA-raw-write-simulation-not-third-party-mod`.
- A successful seeded state is recorded as `preconditionSeed` with
  `isGameplayVerification: false`. It is **not** a demonstration that the shipped
  game already had a disabled area, and it is not evidence about another mod.
- **A seed persists across revert, reset, and repeated scenario cycles for the
  whole plugin session.** It is intentionally not undone automatically. Use a
  disposable profile/save or restart the disposable session from its untouched
  mirror to discard it. Never run it against the original profile.
- `SEED_WRITE_FAILED` records no seed and may be retried. `SEED_WRITE_NOT_OBSERVED`
  records an attempted write that was not observed disabled and is not repeated
  automatically. Inspect before continuing. `SEED_APPLIED_PREREQUISITES_INCOMPLETE`
  means the raw write happened but the full baseline still does not match; do
  not activate until the reported mismatch is understood.

If a genuinely pre-disabled area is already supplied by the authorized session,
skip `seed` and preserve that existing state as baseline evidence. The unseeded
run is the cleaner evidence of preservation; a seeded run must be labelled as
such in any report.

## Operation flow

Use the same scenario id in every command. Wait for a stable frame between
commands; the scenario reads at command time, not every Unity frame.

1. **Baseline.** `status` and `observe` while the Relic is owned and equipped.
   Confirm `match: true`, baseline roles and identities, and that the scene is
   the one you intend to observe. For the area scenarios, decide whether the
   existing pre-disabled area is real or whether the explicitly labelled
   setup-only `seed` is required. Record any seed line verbatim.
2. **Activate.** Run `activate`. A gated refusal is read-only; stop and record
   it. A successful call records operation and a readback. Expected main
   status is `APPLIED_PATCH_OBSERVED`.
3. **Resolve a pending frame if reported.** `APPLIED_OBSERVATION_PENDING_NEXT_FRAME`
   means the old deleted component instance is still visible during its pending
   destruction, so the final applied state has not yet been asserted. Wait at
   least one Unity frame and run `observe` (or `status`). The expected settled
   result is `ACTIVE_PATCH_OBSERVED` or `ACTIVE_EXPECTED_OBSERVED`. Do not count
   the pending line as final proof.
4. **Observe while active.** Record a read-only `observe`, raw expected/observed
   values, and separately the player-visible gameplay observation table below.
   For added-component revert, a removed component can likewise remain visible
   as pending destruction until the next frame.
5. **Optional later-write conflict.** Only if this run is testing conflict, run
   `conflict` once while active and settled. Then `observe`. The record is
   `CONFLICT_LATER_WRITE_OBSERVED` when the later value was read back; a state
   mismatch is reported explicitly rather than accepted. Do not use `conflict`
   if the goal is independent third-party attribution; see the external-writer
   section below.
6. **Revert.** Run `revert`. A normal run expects `REVERTED_BASELINE_RESTORED`.
   A run with a recorded later write expects
   `REVERTED_CONFLICT_VALUE_PRESERVED` for that controlled target instead of a
   blind return to baseline. If `REVERTED_OBSERVATION_PENDING_NEXT_FRAME` is
   returned for a removed added component, wait at least one frame and run
   `observe` again; the settled result must confirm restoration or the
   conflict-preserving expectation. Keep the raw production BepInEx log as
   well; the scenario cannot read its own log.
7. **Separate observations and close the session.** Record each gameplay
   observation with its command/evidence identity and time. Use `reset` for
   explicit cleanup if needed. A successful active reset reverts through the
   DTO, clears this scenario's history, and uses the `RESET_*` status family.
   On a disposable profile, end with a normal restart/reload from the untouched
   mirror; do not save over the original.

### Idempotence, failure, and retry

- Repeating `activate` on the active scenario is read-only, not a second apply.
  Repeating `status` or `observe` never writes. Repeating `seed` never writes
  again after it is recorded. Repeating `conflict` returns the recorded conflict
  and does not write again.
- Inactive `revert` or `reset` never calls production revert again. Their
  `ALREADY_BASELINE`, `ALREADY_REVERTED_BASELINE_RESTORED`,
  `ALREADY_REVERTED_CONFLICT_VALUE_PRESERVED`, or mismatch/refusal statuses
  describe what is read now, not an operation on an unowned state.
- `APPLY_CALL_FAILED` and `APPLY_CALL_FAILED_PATCH_OBSERVED` report a thrown
  apply call honestly. The second status means the post-call readback did match;
  do not turn a call failure into an unqualified success. Read `operationError`
  and the actual observation. Use the active scenario's revert/reset path to
  release any DTO the scenario still owns.
- `REVERT_CALL_FAILED`, `REVERT_CALL_FAILED_BASELINE_OBSERVED`,
  `REVERT_CALL_FAILED_CONFLICT_VALUE_OBSERVED`, and the matching `RESET_*`
  failure statuses keep the scenario active and owning its DTO/history so the
  revert or reset may be retried. A call failure with a matching readback is
  still a call failure, not silently swallowed.
- `APPLIED_PATCH_MISMATCH`, `ACTIVE_MISMATCH`, `ACTIVE_PATCH_MISMATCH`,
  `REVERTED_RESTORATION_MISMATCH`, `RESTORATION_MISMATCH`,
  `INACTIVE_RESTORED_STATE_MISMATCH`, and `INACTIVE_BASELINE_MISMATCH` are
  non-passes. Their `observed`, `expected`, and `verification` values identify
  the mismatch. The scenario does not repair a bad restoration by overwriting a
  later writer.
- `CONFLICT_WRITE_FAILED` records no conflict and may be retried.
  `CONFLICT_WRITE_NOT_OBSERVED` is not stored as a successful observed later
  write and is not auto-repeated. `CONFLICT_REFUSED_*` statuses perform no raw
  write. In particular, conflict is refused when the scenario is inactive, for
  component-only scenarios, when the patch readback is pending, or when the
  current state already disagrees with the clean patched state. Resolve the
  reported state first; do not use conflict injection to mask drift.

`patched` is the last readback the harness observed while the patch was active;
`reverted` is a readback after it stopped; `baseline` is the captured starting
snapshot used by the owned history. `expected` and `observed` belong to the
current command. Fields not read in that command/session are JSON `null`, not
assumed values. A failed apply/revert call can leave `operationError` non-empty
even when a readback is present; report both.

## Expected values by phase

These are expectations implemented for the future run and checked by fake-host
tests. They are derived from the production patch and the read-only game code;
they are **not observations from a real session**.

### Cherub trap (`RE05`, delete the native component)

| Phase | Component | `CheckTrap.AvoidTrapDamage` | Expected player-visible behavior to record separately |
| --- | --- | --- | --- |
| Baseline | One enabled `CherubRelicEffect` | `true` | Entering an abyss-tagged trap does not apply its abyss death consequence. |
| Active after settled readback | No `CherubRelicEffect` | `false` | The same abyss-tagged trap is expected to apply its death consequence as in an unprotected state. |
| Reverted, no conflict | New enabled `CherubRelicEffect` instance, not the baseline id | `true` | Protection is expected to return. |
| Reverted after a later write to `AvoidTrapDamage=true` | New enabled component of the exact subclass | Later value `true` preserved | The later value remains in effect; report that result, not "restored baseline behavior". |

`AvoidTrapDamage` is not general trap immunity. In the read-only game source,
`CheckTrap` uses it only to gate the abyss-tag death branch; spike/other trap
branches have their own death paths. Choose and name an actual abyss-tagged
trap for this observation. Do not record "walked near spikes and lived" as
evidence for this flag. Record what actually happened in the authorized run:
whether the abyss consequence occurred, what was visible, whether the player
died/respawned, and any save/checkpoint effect. None is predicted as already
observed here.

### DirtyNail mud (`RE01`, add managed `DirtyNailRelicEffect`)

Each loaded mud area gets a role from its actual baseline flags. Only an area
that is baseline `unafectedByRelic=false` and `IsDisabled=false` is
`patch-owned`.

| Baseline role | `IsDisabled` at baseline | While active | After normal revert | After later-write conflict |
| --- | --- | --- | --- | --- |
| Patch-owned enabled non-exempt | `false` | `true` | `false` again | If chosen for conflict: raw later write sets `false`; that `false` is preserved through revert and the production diagnostic is expected. Other owned areas restore `false`. |
| Pre-disabled non-exempt | `true` | `true`, not written or claimed | `true`; original disabled state kept | Unchanged by scenario conflict, which targets a patch-owned area. |
| Exempt, enabled (`unafectedByRelic=true`) | `false` | `false`, not written or claimed | `false`, not written or claimed | Unchanged by scenario conflict. |
| Exempt, disabled | `true` | `true`, never written | `true`, never written | Unchanged by scenario conflict. |

While active, the Relic carries a new enabled `DirtyNailRelicEffect`; normal
revert removes it and must leave no RelicEffect component. The expected player
observation, to be recorded rather than assumed, is in the movement behavior of
an actual named mud area: enabled mud normally applies its movement penalties,
whereas disabled mud does not. Expect penalty at baseline in the patch-owned
and exempt-enabled areas; no penalty in the already disabled area. While active,
expect the patch-owned area's penalty to be suppressed, the pre-disabled area to
stay without penalty, and the exempt-enabled area to keep its normal penalty.
After normal revert, expect the patch-owned penalty to return while the
pre-disabled area stays without penalty and the exempt-enabled area remains
unaffected. After a conflict on a patch-owned area, expect that area's raw
later `IsDisabled=false` to mean the game consequence is present again even
while the patch is still active, and preserved after revert. The scenario
records the flags and identities; only the player can record the felt
walk/dash/movement difference. Do not infer one from `match`.

### SilverLung poison (`RE01`, add managed `SilverLungRelicEffect`)

| Baseline role | `IsDisabled` at baseline | While active | After normal revert | After later-write conflict |
| --- | --- | --- | --- | --- |
| Patch-owned: enabled non-exempt | `false` | `true` | `false` again | If chosen for conflict: raw later write sets `false`; that `false` is preserved through revert and the production diagnostic is expected. Other owned areas restore `false`. |
| Pre-disabled | `true` | `true`, not written or claimed | `true`; original disabled state kept | Unchanged by scenario conflict, which targets a patch-owned area. |

While active, the Relic carries a new enabled `SilverLungRelicEffect`; normal
revert removes it and must leave no RelicEffect component. Poison areas have no
mud-style exempt flag. Expected player observation, to be recorded separately
for an actual named poison area: enabled poison normally applies its toxic
consequence to the player; disabled poison does not. Expect toxic damage at
baseline in an enabled area and none in the pre-disabled area. While active,
expect no toxic damage from a patch-owned area while the pre-disabled area stays
non-damaging. After normal revert, expect toxic damage to return in the
patch-owned area while the pre-disabled area stays without damage. After a
conflict on a patch-owned area, expect the raw later `IsDisabled=false` to make
toxicity present again even while active, and preserved after revert. Record
the actual damage/health/visible effect; the scenario never fills in this
column.

### Native DirtyNail and SilverLung component-only scenarios

Use `reliceffect-dirtynail-component` for native DirtyNail and
`reliceffect-silverlung-component` for native SilverLung. On `RE03` / `RE07` the baseline has exactly
one enabled native subclass. The active phase removes it through the public
delete path; revert adds back a new enabled instance of the **same exact
subclass**, never a generic `RelicEffect` or another Relic's subclass. The
evidence still reports other Relic components and external Items hosts as
unchanged. These scenarios do not seed, claim, read, or change mud/poison areas,
do not inject a conflict, and must not be cited as area-gameplay evidence. Any
gameplay consequence of native deletion is outside this slice.

## Later external writes and conflict diagnostics

### What the built-in simulation establishes

The `conflict` action is a controlled TestMod A **raw write of the opposite
value to the same live field**:

- Cherub: active production value `AvoidTrapDamage=false`; raw later write
  `CheckTrap.AvoidTrapDamage=true`.
- DirtyNail area: active production value `IsDisabled=true` on the first live
  patch-owned area; raw later write calls `EnableEffect(true)`, yielding
  `IsDisabled=false`.
- SilverLung area: analogous raw `PoisonAreaEffect.EnableEffect(true)`, yielding
  `IsDisabled=false` on the chosen patch-owned area.

The observation records the target kind, target name, Unity instance id, scene,
hierarchy path, Relic id, effect name, field name, raw API, patched value, value
written, actual observed later value, and two honesty flags:
`diagnosticObservedByScenario: false` and
`externalWriterAttributionVerified: false`. The writer label is
`TestModA-scenario-later-write-not-external-mod`. The raw write is a
same-process simulation performed by this scenario. It is **not** a third-party
mod, not evidence about another mod's behavior, and not a player-performed
external change.

On revert, the production patch compares its last written value with what is
live. The scenario's expected values let the selected target keep the later
value instead of returning to baseline: Cherub `AvoidTrapDamage=true`; area
`IsDisabled=false`. The production diagnostic is written to the BepInEx log by
the existing error reporting path. The scenario can verify the runtime value it
reads back and can include an **expected** diagnostic string, but it cannot
read the BepInEx log. `verification.conflictValuePreserved: true` and
`diagnosticObservedByScenario: false` must be reported together: value
preservation is a readback; the diagnostic still needs the raw real log.
For Cherub production describes the later value as "preserved where possible";
if a target vanished or the readback disagrees, report the mismatch, not a
preservation pass.

Expected production diagnostic text at revert, after a recorded raw later
write:

```text
Conflict restoring a deleted Cherub on Relic `RE05`: AvoidTrapDamage changed from `False` to `True` after this patch's write; the later value is preserved where possible instead of being overwritten.
```

```text
Conflict while stopping the Relic area consequence on Relic `RE01`: DirtyNailRelicEffect changed mud area `<area.ToString() result>` IsDisabled from `True` to `False` after this patch's write; the later value is preserved instead of being overwritten.
```

```text
Conflict while stopping the Relic area consequence on Relic `RE01`: SilverLungRelicEffect changed poison area `<area.ToString() result>` IsDisabled from `True` to `False` after this patch's write; the later value is preserved instead of being overwritten.
```

The real area placeholder is the target's actual `ToString()` text, which is
also what `conflictWrite.target` records; do not copy the angle-bracket
placeholder as if it were an observed log. The actual log is authoritative. If
production changes the wording, match on the real message and recorded values,
not on this template being fabricated. Preserve other production diagnostic
lines emitted at the actual operation; the template above names the conflict
diagnostic expected when the patch stops.

### Reproducing a truly independent external later write

If the future authorized real session can involve an actual second writer (a
player action, an existing debug function, or another installed mod's normal
behavior), use it instead of, or as a separately labelled follow-up to, the raw
simulation:

1. Run baseline and `activate` normally. Do not call `conflict`. Record the
   settled active `observe`.
2. Have the independent writer change **the same controlled live value** while
   the patch remains active. For Cherub the only detectable numerical change is
   `AvoidTrapDamage true`; for an area it is raw `IsDisabled=false` on a
   patch-owned area. Note exactly what the writer was, which target it touched,
   when, and through what interface. Merely entering a trap, walking on mud, or
   leaving an area normally is not proof of a write to these fields.
3. Run `observe` before reverting if possible. If no conflict has yet been
   recorded and the controlled target now differs from the clean expected
   active value, the scenario records a read-only drift:
   `ACTIVE_DRIFT_LATER_VALUE_OBSERVED`, writer
   `live-state-drift-observed-by-scenario-not-injected`, injection
   `observed-drift`, write API recorded as unrecorded external/player write
   observed only. This is observation of a differing value, not attribution or
   proof of which code wrote it. If the write happened and is read only during
   revert, production may diagnose it directly; use the production log.
4. Revert and read back. The expectation is the later value is preserved (for
   Cherub, where possible), with the production error diagnostic in the raw
   BepInEx log. Report the actual absence/presence and text of that log line. A
   successful readback alone does not prove the diagnostic was emitted. The
   scenario's `diagnosticObservedByScenario` remains `false` even for real
   drift.

Limits to state honestly in the session report:

- These controlled fields are booleans. There are only two values, so a later
  external write to the opposite state also numerically equals baseline. The
  scenario and production distinguish it by observation order and the actual
  production diagnostic; the DTO does not store history on disk. A raw value
  alone does not identify the writer.
- If a writer changes a value and another actor changes it back before the
  scenario or production reads it, no differing value is observable. A write
  that happens to equal the currently expected value is not a detectable
  conflict. Do not claim detection of invisible intermediate writes.
- If an external writer changes the **component set itself** (for example an
  external `ModItemEffect` component is added, removed, disabled, or swapped),
  that is not the trap/area conflict path. The scenario never modifies such a
  component and will report a component mismatch if an observed baseline
  component changes; it does not synthesize or "repair" that external change.
  For a dedicated external-component test, record the other mod's own steps and
  raw logs separately, and treat the scenario's snapshot as read-only evidence
  only. No such third-party session was performed or automated here.
- No real third-party writer or player write was run for this slice. The
  built-in raw simulation covers the same-field later-write mechanism and is
  labelled as TestMod A simulation; it does not close the independent-writer
  attribution gap. If the future session cannot safely produce a real one,
  record that as a gap rather than upgrading the simulation's label.

## Evidence fields and what counts as a pass

Every command emits one `[StatsRelicEffect]` JSON record. Its main fields:

| Field | Meaning |
| --- | --- |
| `schema`, `owner`, `scenario`, `action`, `status`, `phase`, `match` | Record format `stats-relic-effect-scenario/1`, owning plugin id, selected scenario/action, observed outcome status, expectation phase, and comparison result for that command. |
| `classification`, `gameplayEffectVerified`, `claimScope`, `playerObservationRequired` | Fixed honesty fields described at the top. Never rewrite them to claim a gameplay pass. |
| `relicId`, `effectType`, `writePath` | Scenario Relic id, exact RelicEffect subclass full name, and whether the DTO uses deletions or additions. |
| `session` | Which scenario is active, which scenario owns history, whether a conflict was recorded, and whether a seed is recorded for this session. |
| `expected`, `observed`, `baseline`, `patched`, `reverted` | Expected vs actually read live state and the session's readbacks; `null` where not read. |
| Relic identity and `relicEffects` / `otherComponents` | Relic target, scene, hierarchy path, Unity instance id; exact RelicEffect subclass type, instance id, enabled state; non-RelicEffect components kept unchanged. |
| `trap` | For Cherub: count, readability, target, instance id, scene, path, active-in-hierarchy, and actual `avoidTrapDamage`. Null/absent for scoped-out scenarios. |
| `areas`, `areasTracked`, `requirements` | For area scenarios: each target name, instance id, scene, hierarchy path, kind (`mud`/`poison`), role (`patch-owned`, `pre-disabled`, `exempt-enabled`, `exempt-disabled`), observed or expected `isDisabled` and `isExempt`; actual baseline counts and required minima. Not read by component-only scenarios. |
| `verification` | Component lifecycle, type matching, recreated/added instance checks, unrelated and external Items host checks, conflict value readback flags, expected production diagnostic, and `diagnosticObservedByScenario: false`. |
| `preconditionSeed` | Null unless this command carries the seed record: writer/purpose, raw API, target identity, prior/written/observed values, exempt flag, persistence, `isGameplayVerification: false`. |
| `conflictWrite` | Null unless a conflict was recorded or retained as history: simulated writer, target identity, field, raw API, patched/written/observed values, expected production diagnostic, diagnostic and attribution flags. |
| `operationError`, `note` | Thrown operation text (if any) and a human-readable explanation of this status, including refusal, pending, retry, drift, or preservation semantics. |

A defensible local/real-session report for a scenario keeps the baseline,
activate, settled active readback, optional conflict, revert, and settled
post-revert records with the raw log. It separately states player-observed
behavior per phase, whether the Relic is genuinely owned/equipped on a
disposable profile, whether any pre-disabled area was seeded (and that the seed
persists), whether conflict was raw TestMod simulation or a real independent
writer, the actual production diagnostic seen, and every mismatch/refusal.

Do not call a run a pass when `match` is false, a pending status is the last
record, a call failed despite a matching readback, a conflict state disagreed,
the production diagnostic is unverified in the real log, or player gameplay was
not actually observed. Automated tests using fake hosts prove only model and
command behavior on plain-data fakes; they do not execute Unity, BepInEx, a
real RelicEffect lifecycle, a real patch host, or in-game behavior.

## Known gaps at the end of this local slice

- **No real-game execution or evidence.** No game launch, plugin load, profile
  deployment, save operation, console invocation, gameplay observation, or
  Computer Use capture was performed. Every real-session result, including
  acceptance item 6's approved Real-profile/save evidence, remains for a later
  authorized run.
- **No runtime proof of Unity lifecycle timing in the scenario itself.** The
  production lifecycle implementation already exists in the base; this slice
  models and tests the scenario with fakes. Real destroy/add timing, the
  one-frame pending readback, actual diagnostics, and gameplay consequences
  need the authorized session. Wait for settled readback and preserve the log.
- **No shipped pre-disabled mud was found for the baseline.** The read-only data
  review reports enabled mud areas only (with some exempt areas). The raw
  `seed` action is explicit TestMod setup for that missing precondition, not
  evidence of a pre-existing disabled mud state. A real-preservation claim for
  mud requires a genuinely disabled area supplied by the authorized session,
  or must be qualified as seeded setup plus preservation of the seeded state.
- **Diagnostic emission is not machine-checked by the scenario.** The
  production call site and exact template exist and were reviewed read-only;
  the scenario records the expected text and the actual readback, while
  `diagnosticObservedByScenario` stays `false`. A human or capture method must
  preserve and inspect the real BepInEx error log at revert/stop.
- **Independent writer attribution is not established.** Raw TestMod conflict
  and observed drift simulate/detect a differing live value, respectively;
  neither identifies another mod as the writer. No third-party writer was
  installed or exercised. External component changes are outside the controlled
  conflict path.
- **Other non-goals remain out of scope.** No save/assets/defaults changes, no
  Relic auto-grant/equip, no new production public API or Harmony hook, no
  external Items-mod behavior verification beyond read-only preservation of its
  host component, and no gameplay-effect automation. If a later run demands a
  capability beyond the existing public `InventoryItemData` path and readable
  live state, stop at that boundary and report the needed production API rather
  than widening this test-only scenario.
