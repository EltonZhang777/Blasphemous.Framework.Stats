# Prayer effect residue reconciliation: in-game verification (PENDING)

**Status: PENDING. No live game run or Unity observation has been recorded for this slice.** The
Release build compiles the production `UnityPrayerRuntimeHost`, and automated fake-lifecycle tests
pass. Those tests execute fake Prayers, a fake Penitent state and a fake item host; they do not
prove Harmony/lib resolution, Unity object lifetime, native `OnRemoveEffect` behavior, real
`RawBonus` object identity, or observable cleanup in the game. A green `dotnet test` run is not
in-game evidence and must not be reported as such.

## Static source facts and scope

Read-only inspection of the decompiled game source (`Assembly-CSharp`, outside this repository)
gives the following expectations, not observed results:

- `ObjectEffect.OnDestroy` calls only `OnDispose`; it does not call `OnRemoveEffect`. Native timed
  expiry and native unequip/RemoveEffect run the inverse cleanup. `ObjectEffect_Stat` in `Bonus`
  mode adds one `RawBonus` instance and removes that exact instance. In `Current` mode it changes
  `VariableAttribute.Current` directly; consumed healing and rewards are not reverted here.
- `HeavyAttackPrayerEffect.OnApplyEffect` sets `IsHeavyAttackPrayerEquipped`, saves the previous
  `CurrentLevel`, sets level 2 and adds its Strength `RawBonus`. Its inverse removes the raw bonus,
  clears the flag and restores the saved level. The PR10 prefab uses `RawBonus(0, 2.5)`.
- `ItemTemporalEffect` sets its listed flags and saves previous attack level/colour. Relevant
  observable fields include `Penitent.obtainsFervour`, `Penitent.Status.Invulnerable`,
  `Penitent.GuiltDrop`, `Penitent.AllowEquipSwords`, `PenitentAttack.CurrentLevel` and
  `PenitentSword.AttackColor`.

The ticket's live claim is limited to a supported native Prayer effect on a live Prayer target:
framework-owned destruction/revert of a recorded exact `RawBonus`, PR10 flag/level, or listed
temporal state. Shared `Invulnerable`, heavy flag/level and temporal claims are restored only when
the port's sibling/guardian checks establish isolation; the live observations below cannot prove
absence of every other non-Prayer writer of those shared fields. Unsupported subtypes (including
PR05), unestablished state, other bespoke effects, and consumed resource mutations are expected to
remain diagnostic/runtime-pending or outside reconciliation, not to acquire guessed cleanup.

## Prerequisites and local-only probe patches

1. Deploy this worktree's Release package by the repository's normal deployment path. Enable
   `ModLog` and use a controlled save with PR07 (Lorquiana) owned and enough Fervour to cast it.
   PR07's native effects are bespoke/projectile effects, not a native raw-stat or temporal flag
   probe, so the added entries below are distinguishable. Do not combine the two probe variants.
2. Create a **local-only, uncommitted** probe registered by a local test mod through
   `provider.RegisterStatsPatch`, or temporarily add it to the local debug resource
   `resources/data/Stats Framework/test_patch_prayer.json` in a developer build. Never commit or
   ship the probe and never enable it by default. There is no hot reload: stop the game between
   variants and keep only one probe active at a time.
3. Use the normal `statspatch list`, `statspatch activate <name>` and
   `statspatch deactivate <name>` commands in a level. Record the full diagnostics/log lines and
   the observation method (debugger watch, breakpoint, or visible gameplay evidence). If no
   debugger is available, record that limitation and treat direct field/RawBonus inspection as
   not performed rather than substituting UI impressions for exact values.

Probe A adds the PR10 heavy behavior and an independent mapped stat effect to PR07. Both are
timed `OnUse` effects with a 30-second native lifetime, so there is ample time to deactivate the
patch before native expiry. The added components wait for the next cast.

```json
{
  "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.InventoryItemStatsPatch, StatsFramework",
  "name": "local_prayer_residue_a",
  "activeType": "Manually",
  "statsPatches": [
    {
      "itemId": "PR07",
      "effectAdditions": [
        {
          "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers.HeavyAttackPrayerEffectValues, StatsFramework",
          "effectType": "OnUse",
          "limitTime": true,
          "effectTime": 30.0,
          "usePrayerDurationAddition": false,
          "triggerOnlyOnce": true,
          "onlyWhenUsingPrayer": false,
          "statType": "Strength",
          "effectMode": "Bonus",
          "valueType": "Value",
          "value": 0.0,
          "multiplier": 2.5
        },
        {
          "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.ObjectEffect_StatValues, StatsFramework",
          "effectType": "OnUse",
          "limitTime": true,
          "effectTime": 30.0,
          "usePrayerDurationAddition": false,
          "triggerOnlyOnce": true,
          "onlyWhenUsingPrayer": false,
          "statType": "AttackSpeed",
          "effectMode": "Bonus",
          "valueType": "Value",
          "value": 5.0,
          "multiplier": 1.0
        }
      ]
    }
  ]
}
```

Probe B is a separate, optional temporal check with no heavy or stat addition and no
`Invulnerable` entry. It uses the nonshared temporal fields so there is no sibling or guardian
ambiguity. Replace Probe A with this document (same local-only rules), restart, then activate.

```json
{
  "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.InventoryItemStatsPatch, StatsFramework",
  "name": "local_prayer_residue_b",
  "activeType": "Manually",
  "statsPatches": [
    {
      "itemId": "PR07",
      "effectAdditions": [
        {
          "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.ItemTemporalEffectValues, StatsFramework",
          "effectType": "OnUse",
          "limitTime": true,
          "effectTime": 30.0,
          "usePrayerDurationAddition": false,
          "triggerOnlyOnce": true,
          "onlyWhenUsingPrayer": false,
          "temporalEffects": [
            "StopFervourRecolection",
            "Level2Attack",
            "RedAttack",
            "StopGuiltDrop",
            "DisableUnEquipSword"
          ]
        }
      ]
    }
  ]
}
```

These documents are procedures, not evidence of registration, serialization success or live
behavior. An unrecognized enum/type or a diagnostic in the log is a failed probe setup; record it
rather than editing the expected observation to match it.

## Checks

Record baseline values before any probe is active. Useful exact observations are `Strength.Final`
and `AttackSpeed.Final`, the `Strength`/`AttackSpeed` raw-bonus lists from `GetRawBonus()`, the
private `bonus` reference of each added supported component, `PenitentAttack.IsHeavyAttackPrayerEquipped`,
`CurrentLevel`, `AttackColor`, `Penitent.obtainsFervour`, `GuiltDrop`, `AllowEquipSwords` and
`Status.Invulnerable`. Do not cast PR10 itself while Probe A is active unless specifically
recording the shared-state pending case; PR10 is the zero-patch native comparison.

### R1. Zero-patch behavior stays original

1. With the mod loaded but no probe active, inspect the PR07 component list and record the
   baseline PR07 cast behavior. Activate/deactivate an unrelated empty probe if needed to observe
   the item pass; confirm PR07 gains no added Heavy/Stat/Temporal component and its original
   effects still cast, hit and expire normally.
2. Cast PR10 as its native vanilla self. Record heavy flag true, level 2, Strength raw-bonus list
   containing PR10's own `RawBonus(0, 2.5)`, and the visible heavy attack. Let the native timer
   expire (without framework revert): flag false, level and raw-bonus list back to their
   pre-cast values once. No mod diagnostic or residue write should be attributed to the zero-patch
   pass. This establishes the native comparison for R2–R4.

### R2. Probe A applies PR10 heavy state and the mapped stat

1. Activate `local_prayer_residue_a`, confirm the PR07 item patch is applied, then cast PR07.
   Confirm exactly one added `HeavyAttackPrayerEffect` and one added `ObjectEffect_Stat` are live
   on PR07 and both report applied with their native 30-second timers running.
2. Observe `IsHeavyAttackPrayerEquipped == true`, `CurrentLevel == 2`, one added exact Strength
   `RawBonus` reference for `(0, 2.5)`, property-derived Strength damage as heavy, and one added
   exact AttackSpeed `RawBonus` reference for `(5, 1)`. `AttackSpeed.Final` should reflect the
   mapped additive bonus. Record values and exact component/reference identities; do not yet let
   30 seconds expire.

### R3. Framework revert before native expiry cleans the recorded contribution once

1. With both probe effects still active and before their native timers expire, run
   `statspatch deactivate local_prayer_residue_a` while in the level. The normal revert destroys
   the two JSON-added effects without native unequip. Confirm both components are destroyed and
   the item patch is no longer applied.
2. Immediately observe `IsHeavyAttackPrayerEquipped == false`, `CurrentLevel` equal to the
   pre-cast recorded level (normally 1), the added exact Strength `RawBonus` reference absent and
   the added exact AttackSpeed `RawBonus` reference absent. `Strength.Final`, `AttackSpeed.Final`
   and the raw-bonus lists must equal the pre-trigger baseline, not a value below it. Record actual
   numbers. Vanilla PR07 gameplay/effects remain available.
3. If a debugger permits, set breakpoints on
   `UnityPrayerRuntimeHost.TryRestorePrayerEffectContributionPart` (or watch its writes) and record
   one restore attempt per recorded part, with the exact RawBonus removed by reference and the
   heavy flag/level restored to the values saved at application. No diagnostic saying runtime
   pending should be logged for this clean path. If breakpoints are not available, record the
   observable baseline equality and that internal single-write evidence was not directly watched.

### R4. Repeated deactivate and a second cast are idempotent

1. Run `statspatch deactivate local_prayer_residue_a` repeatedly; reactivate and force another
   item pass while the cast is idle if needed. Confirm no error diagnostic, no second subtraction
   from `Strength.Final`/`AttackSpeed.Final`, no duplicated raw bonus and no lingering added
   component.
2. Reactivate Probe A, cast PR07 a second time and let the native OnUse behavior replace/reapply
   the existing timed effects normally. Deactivate before expiry again: the same baseline must
   return once, with only the currently recorded raw-bonus references removed. Repeat a third
   cycle with a level reload only after recording the in-level cycle. No pending entry is expected
   from the clean cycles.

### R5. Native timed expiry followed by revert is not a second cleanup

1. Restart cleanly, activate Probe A, cast PR07, and observe the heavy flag/level and both raw
   bonuses as in R2. Do not deactivate yet. Leave the game in the level for the full 30-second
   native timers (or a longer observed interval until both added effects have expired natively).
2. Record that heavy flag is false, attack level and both raw-bonus lists have returned to
   pre-cast values, and the added components are no longer applied. This cleanup belongs to the
   native timer, not the framework.
3. Now run `statspatch deactivate local_prayer_residue_a`. The framework destroys/reverts its
   added handles, but there must be no second subtraction or restoration: Strength/AttackSpeed
   finals and raw-bonus lists remain exactly at baseline, and there is no runtime-pending
   diagnostic for these effects. If breakpoints are available, record that no restore write runs
   for the already-expired contribution. Deactivate again: no further change.

### R6. Normal native removal and replacement leave only the current contribution

1. With Probe A active, cast PR07 and let the effects apply. Cast PR07 again while the timed
   effects are still active; native OnUse calls native removal/replacement. Observe the previous
   exact raw-bonus references disappear and replacement references appear, with one heavy
   flag/level contribution and the baseline-plus-one-bonus values, not doubled bonuses.
2. Optionally unequip/equip or otherwise let native `RemoveEffect` run where the game permits;
   confirm native cleanup removes the current contribution. Then deactivate the probe. Only a
   contribution still recorded for the current application may be cleaned; previously natively
   replaced/cleaned references must not be touched again. Final values equal baseline once and
   the log has no pending diagnostic for this clean path.

### R7. Temporal state after framework-owned revert (Probe B)

1. Restart cleanly with Probe A removed and Probe B present. Activate `local_prayer_residue_b`,
   cast PR07 and confirm the added `ItemTemporalEffect` is applied. Observe
   `obtainsFervour == false`, `CurrentLevel == 2`, `AttackColor == Red`, `GuiltDrop == false`,
   `AllowEquipSwords == false`; `Status.Invulnerable` must not be changed by Probe B. Record the
   actual previous attack level/colour saved by the component and current Fervour value.
2. Before 30 seconds, deactivate the probe. Confirm the component is destroyed and the listed
   fields return to the values recorded at application: `obtainsFervour == true`, previous attack
   level/colour, `GuiltDrop == true`, `AllowEquipSwords == true`. No shared Invulnerable write is
   expected. Fervour already collected remains collected and other completed gameplay is not
   reversed. Repeat deactivate and reactivate/cast/deactivate once: same baseline, no duplicate
   restore or pending diagnostic. Optional: repeat with native 30-second expiry first, then
   deactivate, as in R5, and record no second restore.

### R8. Pending/unsupported cases are diagnosed, not guessed

This check is optional for the ticket's positive live claim but must be run before claiming any
pending/unsupported live behavior. Activate a local variant adding a supported effect while an
active sibling Prayer claims the same shared field (for example PR10's native heavy state while a
probe heavy on PR07 is reverted). Record the exact sibling/part message from `ModLog`, confirm the
shared flag/level stayed at its actively claimed value, the independent exact raw bonus was still
removed, and pending status was reported. For an unsupported subtype such as a
`PrayerAlliedCherubEffectValues` addition, record the concrete runtime-pending diagnostic and
absence of guessed writes; do not claim cherub cleanup. Do not include consumed PR04 heals, kill
rewards or destroyed objects in cleanup claims.

## Evidence table

Every result below is **PENDING**. Fill rows only with an actual local run at a recorded build
and save; attach log excerpts and exact observed numbers/identities. Do not replace a row with
unit-test results.

| Check | Required live observation | Status | Evidence / limitations |
| --- | --- | --- | --- |
| R1 zero-patch original | PR07 untouched; native PR10 heavy applies/expires with original behavior | PENDING | No live run recorded |
| R2 Probe A apply | Heavy flag true, level 2, exact Strength and AttackSpeed raw bonuses present | PENDING | No live run recorded |
| R3 framework revert | Added effects destroyed before expiry; flag/level and both exact bonuses back to baseline once; clean diagnostic state | PENDING | No live run recorded; no direct Unity single-write observation |
| R4 idempotence | Repeated deactivate/second cast no double subtraction or duplicate cleanup | PENDING | No live run recorded |
| R5 expiry then revert | Native timers restore baseline; later framework revert changes nothing further | PENDING | No live run recorded |
| R6 normal removal/replacement | Native replacement removes prior exact refs; later revert leaves baseline and no stale cleanup | PENDING | No live run recorded |
| R7 temporal revert | Fervour, level, colour, guilt drop and sword equip flags return to recorded originals; no Invulnerable change | PENDING | No live run recorded |
| R8 pending/unsupported | Concrete diagnostic, shared state not guessed, independent contribution still cleaned | PENDING | No live run recorded; optional beyond positive claim |

## Outcome and claim boundary

Pending. No statement here claims observed game cleanup, a timing, or absence of all other game
writers. Automated evidence and the exact fake-lifecycle coverage are in
[values/prayers.md](engineering/values/prayers.md#prayer-effect-residue-reconciliation).
Update this document only from recorded live observations; if any observation disagrees with
the static expectation, record the diagnostic and leave the claim pending or narrowed.
