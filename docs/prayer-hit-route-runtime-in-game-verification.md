# PR07/PR09 Prayer hit-route runtime state: in-game verification (PENDING)

**Status: PENDING. No live-game observation has been recorded for ticket #160.** The automated
fake-host and unit tests prove typed publication, capture-before-write, transient PR07 shot and PR09
frame scopes, isolation from another reader, deferred release/restoration, idempotency, pending
diagnostics, legacy route defaults, and the PR09 pool-size reach diagnostic. They do not load Unity,
execute Harmony, run the real coroutines, or observe screen-freeze/storm timing in the game. A green
`dotnet test` run and a Release build are not in-game evidence and must not be reported as such.

## What only the live game can establish

Static facts from the decompiled game source (read-only evidence, not an executed run):

- `PenitentMultishotEffect.OnApplyEffect` normally runs its own three-shot coroutine. The mod's
  PR07 prefix instead runs the PR07 route through `PrayerUse.multishotPrayer`
  (`BossInstantProjectileAttack`). The port's `slowTimeDuration`, `shotSound`, `_hitStrength`, and
  `_hit` writes occur only inside the synchronous `Shoot` call and are restored in `finally`.
  `BossInstantProjectileAttack.DamageArea` reads `slowTimeDuration` and calls
  `Core.Logic.ScreenFreeze.Freeze(0.1f, slowTimeDuration, 0f, slowTimeCurve)` when a damageable is
  hit. The freeze coroutine receives the duration by value, so restoring the controller field after
  `Shoot` returns should not shorten a freeze already started.
- `PenitentDivineLightEffect.OnApplyEffect` normally summons areas through
  `PrayerUse.divineLightPrayer` (`BossAreaSummonAttack`). The mod's PR09 prefix starts two
  `CustomHitLightningStormCoroutine` instances. Each frame's `seconds`, `offset`, `totalAreas`,
  `distanceBetweenAreas`, and `hitData` projection is written only inside `TryBeginPR09StormFrame`
  / `EndPR09StormFrame`, with restoration before the frame yields. `seconds` controls how long each
  storm keeps spawning; `offset` and `distanceBetweenAreas` control placement/spacing. The parent
  `damageMultiplier` is not read by the custom path and is not written.
- `BossAreaSummonAttack.OnStart` creates its pool from `poolSize` before any cast scope. The custom
  route never writes `poolSize`; a derived value that differs from the live pool is diagnosed as a
  reach gap rather than globally written.

The live checks below must confirm Harmony discovery, the real `PrayerUse` controller bindings,
observable PR07 slow-time and PR09 storm timing during the active Prayer, restoration after the
cast and after deactivate/revert, no lingering override for another consumer, and the actual
`poolSize` diagnostic without mutation.

## Prerequisites and local probe patches

1. Build and deploy this worktree's Release package by the repository's normal deployment path,
   enable `ModLog`, and launch the game from a save that owns PR07 (Lorquiana) and PR09 (Taranto to
   My Sister), with a convenient enemy/area for casting and a visible screen-freeze/lightning
   effect. Do not use a modified game assembly for the Release check.
2. Create **local-only, uncommitted** probe patches registered by a local test mod through
   `provider.RegisterStatsPatch`, or temporarily add entries to
   `resources/data/Stats Framework/test_patch_prayer.json` in a Debug developer build and rebuild.
   Never commit a probe and never ship it as a default-on patch. There is no hot reload: stop the
   game between variants, or register separate probes and activate only one at a time. PR07 and PR09
   conflict with ordinary active item patches for the same Prayer; activate the route probe alone.
3. Keep the native baseline values recorded before activating any probe (from the export/runtime
   observer): `multishotPrayer.slowTimeDuration`, `shotSound`, `_hitStrength`, `_hit`;
   `divineLightPrayer.seconds`, `offset`, `totalAreas`, `distanceBetweenAreas`, `poolSize`, and
   `damageMultiplier`. Use `statspatch list` to confirm registration,
   `statspatch activate <probe-name>` to apply while a level is loaded, and
   `statspatch deactivate <probe-name>` to revert. The snippets below are procedures, not recorded
   results.

### PR07 timing probe

```json
{
  "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.InventoryItemStatsPatch, StatsFramework",
  "name": "local_pr07_route_timing_probe",
  "activeType": "Manually",
  "statsPatches": [
    {
      "itemId": "PR07",
      "effectAdditions": [
        {
          "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers.PenitentMultishotEffectValues, StatsFramework",
          "beamsCount": 6,
          "delayBetweenHitsSeconds": 0.35,
          "slowTimeDuration": 1.5,
          "effectType": "OnUse",
          "abilityName": "",
          "limitTime": false,
          "effectTime": 0.0,
          "usePrayerDurationAddition": false,
          "triggerOnlyOnce": true,
          "onlyWhenUsingPrayer": false,
          "percentToExecute": 100,
          "pingTime": 0.4,
          "timeToWait": 3.0,
          "useWhenCastingPrayer": true,
          "conditions": [],
          "stoppingConditions": [],
          "activationFxSound": ""
        }
      ],
      "effectDeletions": [
        {
          "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers.PenitentMultishotEffectValues, StatsFramework",
          "pingTime": 0.4
        }
      ]
    }
  ]
}
```

This probe deliberately omits `hitData` so it also exercises the legacy active-without-hit-data
payload. `beamShootSound` is omitted, so the native `shotSound` must remain in effect. For a
comparison variant use `slowTimeDuration: 0` (freeze should disappear on hit) and/or
`delayBetweenHitsSeconds: 0.8` with a smaller `beamsCount` (shots visibly spaced further apart);
stop the game or use a separate probe name for each variant.

### PR09 timing and pool-reach probes

Timing probe (derived pool `max(20, 8 + 2 * 6) = 20`; confirm the live native `poolSize` is 20 so
this probe should not emit a pool diagnostic):

```json
{
  "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.InventoryItemStatsPatch, StatsFramework",
  "name": "local_pr09_route_timing_probe",
  "activeType": "Manually",
  "statsPatches": [
    {
      "itemId": "PR09",
      "effectAdditions": [
        {
          "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers.PenitentDivineLightEffectValues, StatsFramework",
          "totalPrayerDuration": 4.0,
          "initialXOffsetScale": 1.0,
          "totalLightningBoltsCount": 6,
          "distanceBetweenLightningBolts": 0.8,
          "effectType": "OnUse",
          "abilityName": "",
          "limitTime": false,
          "effectTime": 0.0,
          "usePrayerDurationAddition": false,
          "triggerOnlyOnce": true,
          "onlyWhenUsingPrayer": false,
          "percentToExecute": 100,
          "pingTime": 0.4,
          "timeToWait": 3.0,
          "useWhenCastingPrayer": true,
          "conditions": [],
          "stoppingConditions": [],
          "activationFxSound": ""
        }
      ],
      "effectDeletions": [
        {
          "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers.PenitentDivineLightEffectValues, StatsFramework",
          "totalPrayerDuration": 1.0
        }
      ]
    }
  ]
}
```

This timing probe also omits `hitData` to exercise the legacy active-without-hit-data PR09 route.
For the pool-reach variant register a second probe with
`totalLightningBoltsCount: 30` (derived `max(20, 8 + 2 * 30) = 68`), everything else the same, and
activate only that variant. Its derived size differs from the shipped live pool; the expected
evidence is the diagnostic and an unchanged controller/pool, not a resized pool.

## Checks

### R1. PR07 override changes slow-time during the active Prayer only

1. With no probe active, cast PR07 at a damageable target and record the observed hit-freeze
   duration and shot cadence (capture at a known frame rate or use a debugger breakpoint in the
   native freeze path), plus the baseline controller fields.
2. Activate `local_pr07_route_timing_probe` while in a level. Cast PR07. Confirm the shots are
   spaced by the probe delay/count and that a hit produces a visibly longer screen-freeze consistent
   with `slowTimeDuration = 1.5`, not the native duration.
3. At a breakpoint immediately after the synchronous `Shoot` returns (inside the route's `finally`
   / before `EndPR07MultishotShot` restores), verify the scope saw the effective value. At the next
   `WaitForSeconds`/between-shot point, inspect `multishotPrayer.slowTimeDuration`, `shotSound`,
   `_hitStrength`, and `_hit`: they must equal the recorded native originals, not the override or
   modded hit. Repeat for at least the first two shots.
4. Record the observed timings/fields in the evidence table below. A `slowTimeDuration: 0` variant
   must show no hit-freeze while still firing the configured shots.

### R2. PR07 deactivate/revert restores and stops future shots safely

1. Activate the timing probe and cast PR07. Deactivate it in a level, both (a) after the cast has
   completed and (b) via a scripted/debugger-timed console command while the coroutine is between
   shots. If console break is impossible during the cast, record that limitation and use a local
   debug harness breakpoint to invoke deactivation between shots; do not claim this branch observed
   without evidence.
2. In case (b), confirm the pending wait finishes or aborts without firing another overridden shot,
   and that no further projectile appears after release. Inspect all four controller fields after
   the coroutine has stopped: they must equal native originals, and the native PR07 cast
   (probe inactive) must behave as before on the next cast.
3. Activate/deactivate the probe three times without restarting. Confirm the same native values
   each time, no accumulating override, and no error diagnostic; one clean timing change per
   activation is sufficient evidence of idempotent repeats.

### R3. PR09 override changes storm timing/placement during the active Prayer only

1. With no probe active, cast PR09 at a target and record the native storm duration/spread and the
   baseline controller fields. The native storm duration is the baseline's `seconds` value.
2. Activate `local_pr09_route_timing_probe` and cast PR09. Confirm visibly longer storm spawning
   (around the configured four seconds rather than the native baseline) and the configured spacing/
   count behavior, with no missing/null-hit exception even though `hitData` was omitted.
3. At a breakpoint immediately after `TryBeginPR09StormFrame` (before `EndPR09StormFrame`) verify
   the frame-local effective values are the probe's; at the next frame boundary after
   `EndPR09StormFrame` inspect `divineLightPrayer.seconds`, `offset`, `totalAreas`, and
   `distanceBetweenAreas`: they must equal the native originals. Confirm the parent
   `damageMultiplier` never received the legacy global `SetDamageStrength(1)` write.
4. Record observed duration/spread/fields. A variant with `seconds` shorter than native (for
   example `0.2`) must shorten the active spawning window.

### R4. PR09 deactivate/revert restores and stops future frames safely

1. Activate the timing probe and cast PR09. Deactivate it in a level, both (a) after the storm has
   finished and (b) during an active storm via a scripted/debugger-timed console command. If (b)
   cannot be scheduled through the console, record that limitation and use a local harness
   breakpoint; do not mark the branch observed without evidence.
2. In case (b), confirm the current frame's native read/spawn completes before restoration and that
   subsequent storm frames stop (no new bolts after the release is observed). Inspect the four
   controller fields after the coroutine yields/stops: they must equal native originals. A native
   PR09 cast with the probe inactive must behave as before.
3. Activate/deactivate the probe three times without restarting. Confirm native fields each time,
   no error diagnostic, and no accumulated override. Record the outcome.

### R5. Another consumer sees the original shared controller value while overrides are active

1. During the active PR07 probe cast, at a breakpoint between two shots (after restoration, before
   the next `TryBeginPR07MultishotShot`), read `multishotPrayer.slowTimeDuration`, `shotSound`,
   `_hitStrength`, and `_hit` from an independent observer or a concurrently evaluated unrelated
   attack query. They must be the native values, not the active Prayer's override or modded hit.
   Cast an unrelated attack/Prayer while the probe is active and confirm it is unaffected.
2. During the active PR09 probe cast, at a frame boundary after `EndPR09StormFrame` and before the
   next `TryBeginPR09StormFrame`, read `divineLightPrayer`'s four timing/placement fields from an
   independent observer. They must be native originals while the storm is still active. Trigger an
   unrelated attack/Prayer and confirm it is unaffected. Also confirm an active PR07 probe does not
   change PR09's controller fields and vice versa.
3. Record observer values and unrelated-cast observations; if the only evidence is an in-game
   frame capture rather than field inspection, state that explicitly rather than claiming an
   in-engine read.

### R6. Legacy active-without-hit-data results and zero/omitted inputs remain

1. The timing probes above omit `hitData`; confirm both PR07 and PR09 casts complete, produce the
   same kind of hits as the existing active-route legacy behavior with this build's inputs, and log
   no new exception. Do not treat this check as a damage-formula repair or claim a new raw damage
   value; the automated suite pins the existing spec defaults and hit construction separately.
2. For PR07, also activate a variant with `slowTimeDuration: 0` and `beamShootSound: ""` and
   confirm explicit zero/empty inputs are projected inside the scope (no freeze; empty shot sound)
   while omitted inputs in the timing probe leave the native values. For PR09, confirm omitting a
   field leaves native behavior for it and a supplied non-null timing changes only the scoped
   frames. Restore the native baseline after each variant.

### R7. PR09 derived pool-size mismatch is diagnosed, not globally written

1. Activate the `totalLightningBoltsCount: 30` pool variant alone (expected derived size 68).
2. Inspect `ModLog` on activation and cast. Expect a diagnostic naming `PR09`, derived value `68`,
   and the live native `poolSize` (record the actual value, expected 20 from the shipped pool), and
   stating that the derived size is not applied at runtime, does not meet runtime-effective reach,
   and is escalated instead of written globally. No pending-restoration claim should appear for
   this condition.
3. Inspect `divineLightPrayer.poolSize` and the actual active pool objects before and after the
   cast: the controller field must remain native and the pool must not be resized or added to. The
   storm's other supplied timing values may be active within scopes, and all four must restore
   after the cast/deactivate. Deactivate and confirm no repeat diagnostic storm on a later pass
   for the same unchanged derived/native pair (the port reports once per distinct derived value).
4. Record exact diagnostic text/evidence and native pool observations.

## Evidence table (all PENDING)

No row below has been executed. Replace `PENDING` only with dated, first-hand observations from a
real game run, including build identity, save/equipment, exact probe JSON, commands, relevant
`ModLog` lines, controller values, and capture/breakpoint evidence. Automated test names are not
substitutes for this table.

| Check | Required live observation | Status / observed evidence |
| --- | --- | --- |
| R1 | PR07 active slow-time/cadence changes visibly; fields effective inside `Shoot` scope; originals between shots | **PENDING** — not run |
| R2 | PR07 deactivate after cast and between shots restores originals, stops future shots; repeated apply/revert idempotent | **PENDING** — not run |
| R3 | PR09 active storm duration/spacing changes; fields effective inside frame; originals after frame; parent multiplier not written | **PENDING** — not run |
| R4 | PR09 deactivate after storm and during active storm restores originals, stops future frames; repeated apply/revert idempotent | **PENDING** — not run |
| R5 | Independent observer reads native controller values between shots/frames while PR07/PR09 probes active; unrelated attacks/Prayers unchanged | **PENDING** — not run |
| R6 | Omitted-`hitData` PR07/PR09 legacy casts complete without new damage authoring; explicit zero/omitted inputs scoped as specified | **PENDING** — not run |
| R7 | PR09 count 30 derived-pool diagnostic on activation/cast; `poolSize` and pool unchanged; no global write | **PENDING** — not run |

## Automated evidence boundary (recorded separately from the live table)

The Release test run recorded in the ticket report covers
`Blasphemous.Framework.Stats.Tests/PrayerHitRouteRuntimeTests.cs` (fake-host publication, isolation,
capture/restore, scopes, release/defer, idempotency, lost-controller pending diagnostics, legacy
defaults, and derived-pool escalation), together with existing Prayer runtime-tuning, hit-spec,
lifecycle, and provenance tests. Those results are automated evidence only. No live game run or
deployment was performed for ticket #160, so all R1–R7 rows remain PENDING.
