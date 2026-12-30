# Prayer hit-route runtime state (PR07/PR09 controller scopes and PR03/PR07 beam, PR09 storm-area and PR14 orb raw inputs): in-game verification (PENDING)

**Status: PENDING for #160, #170, #171, #172 and #174. No live-game observation has been recorded for these
tickets; #171's live scoped evidence, #172's live storm-area evidence and PR14's live orb evidence are deferred to #175.** The automated fake-host and unit tests
prove typed publication, capture-before-write, transient PR07 shot and PR09 frame scopes, isolation
from another reader, deferred release/restoration, idempotency, pending diagnostics, legacy route
defaults, and the PR09 pool-size reach diagnostic. For #170 they also pin PR03 raw beam damage,
explicit `hitData` precedence, and neither-input legacy behavior at the arithmetic/spec layer. For
#171 they pin the same precedence for PR07, Values persistence of PR07 raw beam damage, and scoped
PR07 geometry, parryability, slow-time and vertical-spread inputs including tuning-only native-hit
preservation. For #172 they pin PR09's typed generated-area inputs, raw `runtimeTuning.pr09.damage` precedence, explicit `hitData` masking (including zero and multiplier-only), neither-input fallback, generated-owner scope/isolation/capture/restore and lost-owner diagnostics at the spec/fake-host layer; they also execute the production PR09 hit-construction helpers with real `Hit` objects and explicit stat inputs, proving that a masked raw area write does not leak into the built hit. For #174 they pin PR14 raw orb damage persistence, raw-only scaling and explicit `hitData` precedence for both native directions, and the absence of a takeover when PR14 has no damage inputs; generated projectile tuning is recorded separately in [prayer-runtime-tuning-in-game-verification.md](prayer-runtime-tuning-in-game-verification.md#pr14-generated-projectile-inputs-ticket-174). They do not load Unity, execute Harmony, run the real
coroutines, or observe screen-freeze/storm timing, PR09 generated-area timing, PR03/PR09 beam/storm hits or PR14 orb hits in the game. A green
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
- PR09 storm areas are generated `BossSpawnedAreaAttack` objects. Untuned, the exported area prefab
  has `DamageAmount: 20`, `timeBetweenTicks: 0.12`, `loopSeconds: 0.5`, and `unavoidable: true`,
  and the native route scales the hit by PSM. `runtimeTuning.pr09` supplies only nullable typed
  `damage`, `timeBetweenTicks`, `loopSeconds`, and `unavoidable` for these areas; the dead effect
  fields `beansCount`, `randMaxX`, `randMaxY`, and `DamageAmount` are neither read nor written.
  Effective area inputs are applied only at native `OnObjectReuse` inside a PR09 generated-area
  scope (native `InstantiateArea` or the custom spawn path's synchronous `ReuseObject`), captured
  per live owner before writing, updated at that owner's next reuse, and restored dirty on release.
- PR09 raw damage is the published `runtimeTuning.pr09.damage` input, applied by the port to
  `spec.PR09` in `SyncHitRoutes` through the shared precedence rule. With raw `damage` and no
  Values `hitData`, `FinalDamage = damage × PSM`. An explicit non-null `hitData`, including
  explicit zero or multiplier-only content, masks raw. With neither raw `damage` nor explicit
  `hitData`, `FinalDamage` is null; the actual custom hit path calls
  `CreatePR09GeneratedAreaHit`/`CreateHitWithFallback`, which uses the generated-owner ledger's
  captured original `DamageAmount` (20 for a fresh area) at strength 1, unscaled. Even when raw
  `damage` is set, its generated-area input also writes the effective native area `DamageAmount`
  (30); the hit override is the final raw-only `damage × PSM`. If explicit efficiency-only or
  `finalMultiplier`-only `hitData` masks that raw tuning input, the native area still carries 30,
  but the actual built hit uses the captured original 20 at strength 1, unscaled, never the
  intermediate `vanillaHit`'s 30. Explicit `hitValues.damageAmount` and non-null `FinalDamage`
  retain precedence over the fallback.

The live checks below must confirm Harmony discovery, the real `PrayerUse` and generated-area
bindings, observable PR07 slow-time and PR09 storm timing during the active Prayer, observable
PR09 generated-area damage/tick/loop/unavoidability and raw hit precedence, restoration after the
cast and after deactivate/revert, no lingering override for another consumer, and the actual
`poolSize` diagnostic without mutation. Coroutine timing and Harmony ordering remain unobserved
until these live checks run.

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

## PR03 raw beam damage and explicit hitData precedence (ticket #170)

### Static evidence and scope

Static facts from the decompiled game source and exported prefabs (read-only evidence, not an
executed run):

- Native `PenitentLightBeamEffect` serializes `DamageAmount: 55`. Its `OnApplyEffect` spawns the
  `BossSpawnedAreaAttack` beam area with damage strength `PrayerStrengthMultiplier` (PSM) and
  sets the area damage to 55, so the native PR03 hit is `55 × PSM`. The area prefab
  `Assets/Prefab/PenitentVerticalBeam.prefab` carries its own `DamageAmount: 40` plus
  `timeBetweenTicks: 0.28`, `loopSeconds: 1`, `unavoidable: 1`, and `RangeGroundDetection: 8`.
  The native PR03 spawn replaces the prefab's 40 with 55; the shadowed 40 is not a second raw
  damage input.
- `PenitentLightBeamEffectValues` now exposes nullable `rawDamage` (`int?`). `Read` captures
  native `DamageAmount` into it; `Write` calls the base effect writer and, when `rawDamage` is
  non-null, persists it to the component's own `DamageAmount`. Explicit `rawDamage: 0` writes 0,
  an omitted/null value leaves native `DamageAmount` untouched, and `hitData` alone does not
  rewrite the component. Persistence applies to a newly added or recreated component through the
  normal Values writer; the shadowed area-prefab field is never written.
- The shared precedence contract is `PrayerRawInputPrecedence.ApplyRawPrayerDamage`. In the PR03
  hit spec, after `hitData.CopyNonNullValuesTo(PR03)`: if raw `rawDamage` is non-null and
  `hitData` is null, the contract sets `basePrayerDamage = rawDamage` and pins
  `prayerBonusEfficiency = 1`, giving `FinalDamage = rawDamage × PSM`. Any explicit non-null
  `hitData` object masks raw input, including explicit zero `basePrayerDamage: 0` and hitData
  carrying only efficiency/multiplier fields; an explicit hitData or omitted raw input leaves the
  entry's seeded efficiency and meaning untouched. If neither raw nor `hitData` supplies an
  effective input, `FinalDamage` stays null and `CreateHit(originalHit)` keeps the fresh prefab's
  40 at strength 1, unscaled. PR09 also uses the shared contract in this build: `SyncHitRoutes` calls it with the published typed `runtimeTuning.pr09.damage` and the explicit Values `hitData` mask; raw-only pins efficiency to 1 and gives `damage × PSM`, while explicit `hitData` (including zero or multiplier-only) masks raw and leaves the existing fallback handling unchanged. This #170 document records PR03's contract: its three-argument
  effective raw-only form pins efficiency to 1 and gives `rawDamage × PSM` (raw 40 at PSM 2.5
  gives 100); explicit hitData or omitted raw leaves PR03's seeded efficiency and all fallbacks
  unchanged. PR14 also calls the three-argument helper after composing from its native `weaponHit`, giving undamped `rawDamage × PSM` for effective raw-only input; its raw/hitData precedence is checked in its route below. Since #173 the shared precedence also supports a four-argument route-efficiency
  overload and PR12 calls it with its native seeded `0.5`, so PR12 raw-only gives
  `Amount × (1 + 0.5 × (PSM − 1))` (raw 210 gives 315 at PSM 2 and 420 at PSM 3; raw zero is
  effective). PR03's efficiency-1 contract and tests are unchanged, and the PR03 probe below
  does not change PR12's independent route-efficiency contract or its PENDING #175 live evidence.
  PR07's own raw beam route uses the shared preserving-efficiency overload as recorded below; PR03's probe does not change PR07, PR09, PR12 or PR14's independent raw-input behavior.
- The PR03 prefix also opens a transient beam-spawn scope for generated-area runtime tuning. That
  scope is owned by [prayer-runtime-tuning-in-game-verification.md](prayer-runtime-tuning-in-game-verification.md#pr03-generated-beam-area-inputs-ticket-170)
  and is separate from this damage-precedence check.

Unit tests evaluate the production arithmetic with an explicit Prayer strength because the game
stat singletons are not usable under the test host; they do not load Unity or execute the PR03
Harmony prefix, the real `CreateHit`, or the game's hit-acceptance path. Live rows below must
confirm the actual hit amount/hit application and component persistence in a real cast.

### Local PR03 raw-damage probes

Use the same Release deployment, `ModLog`, local-only uncommitted probe, and no-hot-reload rules
as the PR07/PR09 checks above. Keep a save where PR03 (Debla of the Lights) is owned and can be
equipped, and record the live PSM (from an observer/console or debugger reading the real
`PrayerStrengthMultiplier.Final`) and the native effect's `DamageAmount: 55` before activating.

Example raw-only probe document:

```json
{
  "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.InventoryItemStatsPatch, StatsFramework",
  "name": "local_pr03_raw_beam_damage_probe",
  "activeType": "Manually",
  "statsPatches": [
    {
      "itemId": "PR03",
      "effectAdditions": [
        {
          "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers.PenitentLightBeamEffectValues, StatsFramework",
          "rawDamage": 80,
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
          "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers.PenitentLightBeamEffectValues, StatsFramework",
          "pingTime": 0.4
        }
      ]
    }
  ]
}
```

This raw-only probe supplies `rawDamage: 80` and omits `hitData`. Register, activate, and
deactivate with `statspatch activate local_pr03_raw_beam_damage_probe` and
`statspatch deactivate local_pr03_raw_beam_damage_probe` in a level. Create separate local probe
variants (different names, activated one at a time; never commit or ship a probe):

| Variant | Fields on the PR03 Values addition | Expected hit damage (static arithmetic) |
| --- | --- | --- |
| Raw only | `rawDamage: 80`, `hitData` omitted | `80 × PSM`; the new/recreated component persists `DamageAmount: 80` |
| Raw zero | `rawDamage: 0`, `hitData` omitted | `0`; component persists `DamageAmount: 0` |
| Explicit hitData damage | `rawDamage: 80`, `hitData: { "basePrayerDamage": 50 }` | `50 × PSM`; component still persists `rawDamage: 80` |
| Explicit hitData zero | `rawDamage: 80`, `hitData: { "basePrayerDamage": 0 }` | `0`; component still persists `rawDamage: 80` |
| hitData multiplier | `rawDamage: 80`, `hitData: { "basePrayerDamage": 50, "prayerBonusEfficiency": 0.5 }` | `50 × (1 + 0.5 × (PSM − 1))` (for example PSM 3 → 100) |
| hitData masks raw without damage | `rawDamage: 80`, `hitData: { "prayerBonusEfficiency": 0.5 }` | `FinalDamage` null → legacy fresh-prefab 40 unscaled |
| Neither input | rawDamage omitted/null and `hitData` omitted | `FinalDamage` null → legacy fresh-prefab 40 unscaled |

Expected values in the table are formulas from the code and automated tests, not observed live
results. Measure at the right boundary: a debugger breakpoint on the hit created for the spawned
area (before target defenses/status processing) or a controlled damage observation where target
reduction does not change between variants. Record downstream reduction separately; do not report
the raw hit formula as final health loss if reduction or resistance was active.

### R8. Raw-only PR03 damage scales with PSM and persists through the Values writer

1. With no probe active, cast PR03 and record the native hit damage before target defenses. At
   the available observation point confirm the component's `DamageAmount` is 55 and the hit is
   `55 × PSM` (for example PSM 2 → 110). If the only observation is target health loss, record the
   target/reduction context and do not claim an exact pre-reduction formula.
2. Activate `local_pr03_raw_beam_damage_probe` and cast PR03. Inspect the newly added/recreated
   `PenitentLightBeamEffect` after apply: its native `DamageAmount` must be 80, persisted by
   `Write`. Inspect the hit created for the spawned beam area: it must be `80 × PSM` (for example
   PSM 2 → 160; PSM 2.5 → 200), not `55 × PSM` and not the shadowed area-prefab value 40.
3. Activate the raw-zero variant and cast PR03: the persisted component `DamageAmount` must be 0
   and the resulting hit damage 0, not an omission fallback to 40. Record PSM, component value,
   hit value/health observation, exact probe variant, and any limitations. If the live hit cannot
   be isolated from target reduction, record that as a limitation rather than inferring the raw
   hit from health loss alone.

### R9. Explicit hitData wins over raw damage, including zero and multiplier overrides

1. Activate the explicit hitData damage variant (`rawDamage: 80`, `hitData.basePrayerDamage: 50`)
   and cast PR03. Confirm the component still persists `rawDamage` as `DamageAmount: 80` (the
   Values writer persists raw independently), while the beam hit is `50 × PSM`, not `80 × PSM`.
   Compare against the native and raw-only runs at the same PSM.
2. Activate the explicit hitData zero variant (`rawDamage: 80`, `hitData.basePrayerDamage: 0`)
   and cast PR03. Confirm the component still persists 80 while the hit damage is 0; explicit
   zero is not treated as omission and does not let raw input leak through.
3. Activate the hitData multiplier variant (`rawDamage: 80`, `hitData.basePrayerDamage: 50`,
   `hitData.prayerBonusEfficiency: 0.5`) and cast PR03 at the recorded PSM. Confirm the hit follows
   `50 × (1 + 0.5 × (PSM − 1))` (for example PSM 3 → 100), not `80 × PSM`; hitData's multiplier
   and damage are both honored.
4. Activate the hitData-only multiplier/efficiency variant (no `basePrayerDamage`, rawDamage 80)
   and cast PR03. Static precedence says any explicit `hitData` masks raw, so `FinalDamage` is
   null and the legacy fresh-prefab 40 at strength 1 (unscaled) survives. Confirm the observed hit
   is 40 regardless of PSM; if live observation contradicts this, record the mismatch and the
   exact observed value instead of overriding it with static expectation.

### R10. Neither-input legacy result remains exactly unchanged

1. Activate a probe whose PR03 Values addition omits both `rawDamage` and `hitData` (the effect
   addition otherwise behaves as the active legacy route). Cast PR03 and inspect the hit built
   from the fresh `PenitentVerticalBeam.prefab`: it must remain 40 at strength 1, unscaled by
   PSM, matching the previous active-route legacy behavior rather than native `55 × PSM`.
2. Confirm this legacy result is not a new raw-input fallback: an existing native component with
   rawDamage omitted and hitData omitted/null must keep its native `DamageAmount` (55) unchanged
   by the Values writer, while the active route's hit remains the legacy 40. Do not describe this
   as a repair of the legacy fallback.
3. While the PR03 raw-only probe is active, cast PR07, PR09, PR12 and PR14 and confirm their
   existing route behavior and hit values are unchanged: the PR03 Values addition and binding
   target only PR03, and no raw input leaks into the other four routes. PR09's own raw/area
   inputs require a separate `runtimeTuning.pr09` publication and are not supplied by this probe.
   PR07's raw-beam input, PR12's route-efficiency raw precedence (seeded `0.5`) and PR14's
   native-`weaponHit`-baseline raw precedence are likewise independent; check and report each
   under its own section and rows. Their own live observations remain PENDING for #175 and are
   not evidence for #170.

### R11. Deactivate/revert restores native PR03 damage and repeated lifecycle stays clean

1. With the raw-only probe active and its added/recreated component observed, deactivate the
   probe in a level (`statspatch deactivate local_pr03_raw_beam_damage_probe`). Confirm the
   framework-added component is destroyed or the native component is restored from capture so
   the effect's `DamageAmount` is again the native 55 and no `rawDamage: 80` persists. Inspect
   `ModLog` for errors and record the observed component state.
2. Cast PR03 again with no probe active: the native hit must be `55 × PSM` at the same recorded
   PSM, with no lingering 80, 50, or legacy 40 override. Repeat activate/deactivate three times
   without restarting; each active period applies the supplied input once and each release
   returns to native behavior with no accumulation or duplicate diagnostic.
3. With the raw-only probe active, change level or reload and cast PR03 on the recreated Prayer
   target: confirm the active patch re-establishes on the recreated target, captures/reads its own
   current values, and persists rawDamage normally. If a target/load transition leaves a
   runtime-pending diagnostic, record it exactly rather than claiming restoration across the
   transition. Activate two conflicting PR03 probes and confirm the first active claimant wins
   with a conflict diagnostic; deactivating the winner lets the remaining claimant publish on a
   subsequent pass.

## PR07 raw beam damage and scoped multishot inputs (ticket #171)

### Static evidence and scope

PR07's `PenitentMultishotEffect` owns the native `DamageAmount: 90` and sets the
attack's strength and hit to use it. Its `BossInstantProjectileAttack` prefab
(`Assets/Resources/core/Penitent.prefab`, `PrayerUse.multishotPrayer`) carries the
shadowed default `damage: 50`; that field is not an independent raw-input target and
is not written by `rawDamage`. The same controller supplies `areaWidth: 2`,
`maxRange: 15`, `slowTimeDuration: 0.3`, `canBeParried: false`, `shotSound`, and private
`_hitStrength` and `_hit`. The native hit formula is
`damage × (1 + efficiency × (PSM − 1))`; the legacy PR07 Values seed is efficiency
`0.35`. The coroutine fires three beams `0.15 s` apart and applies a native
`Random.Range` vertical offset to later shots only.

- `PenitentMultishotEffectValues` now exposes nullable `rawDamage` (`int?`), persisted
  beside its existing `beamsCount`, `delayBetweenHitsSeconds`, `slowTimeDuration`,
  `beamShootSound` and `hitData`. `Read` captures the effect's own native `DamageAmount`
  into `rawDamage`; `Write` calls the base effect writer and persists non-null
  `rawDamage` to that component through `TraverseUtils.SetValueIfNotNull`. Explicit
  `rawDamage: 0` writes zero, omission/null leaves the component's value untouched
  even with `hitData`, and persistence applies to newly added or recreated effects.
- PR07 reuses the shared `PrayerRawInputPrecedence.IsRawInputEffective` decision through
  `ApplyRawPrayerDamagePreservingEfficiency`, which runs after
  `hitData.CopyNonNullValuesTo(PR07)`. Raw-only input (`rawDamage` supplied, `hitData`
  null) sets `basePrayerDamage` to raw while retaining the route's native seeded
  efficiency `0.35`, so the effective hit is
  `rawDamage × (1 + 0.35 × (PSM − 1))` through the native-equivalent formula (raw 90
  at PSM 2 → 121.5, not 180). It does not use PR03's efficiency-pinning helper. Any
  explicit non-null `hitData` wins, including its damage, multiplier/efficiency and
  explicit zero; raw never leaks past it. If neither input supplies an effective damage, the current
  legacy active-route fallback remains: strength pinned to `1` and the fresh
  attack-component's damage used unscaled by `PrayerStrengthMultiplier`, not a new
  repair of that fallback. Shot count, inter-shot delay and `hitData` retain their
  existing meanings.
- Typed `runtimeTuning.pr07` carries five optional native attack inputs:
  `areaWidth`, `maxRange`, `slowTimeDuration`, `canBeParried` (nullable bool) and
  `verticalSpread` (symmetric magnitude for the later-shot offset). Numeric inputs
  must be finite and non-negative; explicit zero is supplied and `canBeParried:
  false` is supplied. Omitted members leave native values. Unknown fields, the
  shadowed attack-prefab `damage`, and Values-owned shot-count/delay/sound fields are
  rejected with sorted diagnostics; wrong-Prayer/non-Prayer ownership is diagnosed
  without remapping IDs or writing. `slowTimeDuration` from runtime tuning wins over
  the Values field in a combined publication. The shared scoped controller binding
  captures and restores all seven fields above before any write. Tuning-only
  publication (`PreserveNativeHit`) leaves `_hitStrength` and `_hit` untouched; the
  native hit rebuild/legacy strength pin applies only when an active Values route is
  present.
- The coroutine's first shot is unchanged. Later shots sample the existing native
  `Random.Range` over `[-verticalSpread, verticalSpread]` (default magnitude `1`;
  explicit zero removes only that offset). `beamsCount` and
  `delayBetweenHitsSeconds` still drive shot cadence, and no targeting policy,
  projectile, first-shot displacement or replacement random distribution is added.
  Deactivation between shots stops at the next `TryBeginPR07MultishotShot`; an open
  synchronous `Shoot` finishes before deferred restoration. Lost/destroyed controllers
  remain runtime-pending diagnostics, not successful restoration.

Automated precedence, persistence, capture/isolation/restoration, next-use, deferred
release, idempotence and lost-owner branches are pinned by fake-host/unit tests only;
they do not load Unity or execute the PR07 coroutine/prefix. Typed-input live probes
and the observed controller/restoration checks are in
[prayer-runtime-tuning-in-game-verification.md](prayer-runtime-tuning-in-game-verification.md)
under `PR07 multishot controller inputs (ticket #171, live evidence deferred to #175)`.
All live evidence, including observed random spread and timing, is deferred
to #175 and remains `PENDING`.

### Local PR07 raw-damage probes

Use the same Release deployment, `ModLog`, local-only uncommitted probe and
no-hot-reload rules as R8-R11. Keep a save with PR07 (Lorquiana) owned, a damageable
target, and the live PSM recorded from an observer/debugger reading the real
`PrayerStrengthMultiplier.Final`. Copy the PR07 timing probe above to a separate name
`local_pr07_raw_beam_damage_probe`, retain its PR07 effect addition, omit `hitData`,
set `rawDamage: 120`, `beamsCount: 3`, `delayBetweenHitsSeconds: 0.15`, and keep the
remaining Values fields (for example `slowTimeDuration: 0.3`). Activate it with
`statspatch activate local_pr07_raw_beam_damage_probe` and deactivate with
`statspatch deactivate local_pr07_raw_beam_damage_probe`. Create separate local
probes for the explicit `hitData`/raw-zero variants and the neither-input variant,
activating only one at a time.

### R12. Raw-only PR07 damage uses the native-equivalent seeded efficiency and persists through the Values writer

1. With no probe active, cast PR07 and record the native hit baseline: the effect's
   native `DamageAmount` is 90, each of three beam hits follows
   `90 × (1 + 0.35 × (PSM − 1))` (for example at PSM 2, 121.5), and later-shot
   vertical offsets span the native range. Record only first-hand observed values and
   target/enemy context; do not infer exact damage from health loss alone when target
   defenses/reduction are unknown.
2. Activate the raw-only probe and cast PR07. Inspect the newly added/recreated
   `PenitentMultishotEffect` after apply: its `DamageAmount` must be the persisted 120
   (not 90, and not the attack prefab's shadowed 50). Inspect the hit created for each
   beam: it must equal `120 × (1 + 0.35 × (PSM − 1))` (for example PSM 2 → 162;
   PSM 2.5 → 183), retaining the native PR07 efficiency rather than pinning it to 1
   (`120 × PSM`, which would give 240 or 300), not the native `90` result and not the
   prefab default `50`. Confirm the first shot is
   unmodified and the existing three-shot cadence/random vertical offsets remain in
   the native flow.
3. Use a raw-zero variant (`rawDamage: 0`, no `hitData`): the persisted component value
   and the effective hit must be 0, distinct from omitted raw falling back to legacy
   behavior. Record PSM, component value, hit value/observation and probe variant.

### R13. Explicit PR07 hitData wins over raw, including zero and multiplier overrides

1. Activate `rawDamage: 120` with explicit `hitData.basePrayerDamage: 50`. Confirm the
   component still persists `DamageAmount: 120` (raw is persisted independently by
   Values), while each effective hit follows hitData's `basePrayerDamage` and the
   seeded or explicitly supplied efficiency/multipliers, not raw-only
   `120 × (1 + 0.35 × (PSM − 1))`. With omitted hitData efficiency, `basePrayerDamage:
   50` retains the route seed `0.35` and yields `50 × (1 + 0.35 × (PSM − 1))`.
   Compare at the same recorded PSM.
2. Activate `rawDamage: 120` with `hitData.basePrayerDamage: 0`. Confirm the component
   still persists 120 while the effective hit damage is 0; explicit zero is not
   omission and does not allow raw to leak through.
3. Activate `rawDamage: 120`, `hitData.basePrayerDamage: 50`,
   `hitData.prayerBonusEfficiency: 0.5`. At the recorded PSM, confirm
   the effective hit follows `50 × (1 + 0.5 × (PSM − 1))` (for example PSM 3 → 100),
   neither the raw-only `120 × (1 + 0.35 × (PSM − 1))` nor `120 × PSM`; record both
   hitData fields as honored.
4. Activate `rawDamage: 120` with hitData supplying only a multiplier/efficiency and no
   `basePrayerDamage`. Static precedence says any explicit hitData masks raw, so
   `FinalDamage` is null and the existing legacy fresh attack-component result at
   strength 1 remains. Record the observed value without assuming a repaired formula.

### R14. Neither PR07 raw nor hitData preserves the legacy unscaled result

1. Activate a PR07 Values addition that omits both `rawDamage` and `hitData` (the
   existing timing probe without its cadence changes is sufficient) and cast PR07.
   Inspect the effective attack scope and created hit: strength is pinned to `1` and
   the hit uses the fresh attack component's own damage unscaled by PSM, exactly the
   pre-#171 active-route fallback. Note that the fresh attack prefab default is 50,
   while an earlier native/other write to the live attack may leave a different
   starting component damage (the static corpus also records native writes of 90);
   record the actual component value observed before/inside the scope and do not treat
   `50` as a new enforced fallback or claim a damage-formula repair. If the prior
   active-route behavior cannot be compared in the same build/session, record that
   limitation explicitly.
2. With raw omitted and `hitData` omitted/null, confirm the Values writer leaves an
   existing native effect's `DamageAmount` unchanged (90), while the active route's
   hit still uses the legacy unchanged behavior above. Do not describe this as native
   `90 × (1 + 0.35 × (PSM − 1))`.
3. While the PR07 raw probe is active, cast PR03 (with its own probes inactive),
   PR09, PR12 and PR14 and confirm no PR07 raw value leaks between Prayers or routes.
   The PR03 rows above and existing route checks remain the authority for those IDs.

### R15. Deactivate/revert and repeated lifecycle restore PR07

1. With the raw-only probe active and its added/recreated effect inspected, deactivate
   it in a level. Confirm the framework-added component is removed or the native
   component is restored from capture so the effect again reports native
   `DamageAmount: 90`, with no persisted `rawDamage: 120`, and the next PR07 cast uses
   native damage/hit behavior at the recorded PSM. Record `ModLog` and component state.
2. With the raw probe active and combined with typed `runtimeTuning.pr07`, perform the
   M1-M4 observations in the runtime-tuning document: geometry, parryability, slow
   time and vertical spread effective only inside native shot scopes; `PreserveNativeHit`
   only for tuning-only; combined raw values reach the hit while origins restore between
   shots. Deferred release during a shot and lost-owner diagnostics are `PENDING` until
   observed under #175; do not mark them live from fake-host tests.
3. Repeat activate/deactivate three times without restarting: confirm no accumulation,
   no duplicate error diagnostic, and the same native component/controller values each
   time. Change level or reload while active and cast PR07 on the recreated target;
   record normal re-establishment/capture or any runtime-pending diagnostic exactly.
   Activate two conflicting PR07 probes and confirm the first active claimant wins
   with a conflict diagnostic; after deactivating the winner, the remaining claimant
   publishes on a later pass.

## PR09 raw storm-area damage and explicit hitData precedence (ticket #172)

### Static evidence and scope

Static evidence from the decompiled source/export and the automated spec/fake-host tests:

- `runtimeTuning.pr09` accepts only optional `damage` (`float?`),
  `timeBetweenTicks` (`float?`), `loopSeconds` (`float?`), and `unavoidable` (`bool?`).
  Numeric values must be finite and non-negative; explicit zero or `false` is supplied,
  `null`/omitted keeps the captured native area input. Unknown fields (including the dead effect
  fields `beansCount`, `randMaxX`, `randMaxY`, `DamageAmount`, and `poolSize`), wrong-Prayer
  sections, and non-Prayer targets are rejected with diagnostics and never remapped. The dead
  effect component fields are never read or written for this reach.
- The generated area is a `BossSpawnedAreaAttack` owned by the native PR09 storm. Its exported
  prefab is `PenitentTarantoDivineLight.prefab` with native `DamageAmount: 20`,
  `timeBetweenTicks: 0.12`, `loopSeconds: 0.5`, and `unavoidable: true`. Effective inputs are
  applied at the generated area's native `OnObjectReuse` only inside a PR09 owned spawn scope
  (custom `InstantiateLightningBoltWithCustomHit` around synchronous `PoolManager.ReuseObject`,
  or the native private `BossAreaSummonAttack.InstantiateArea` step while the controller is the
  live bound PR09 controller). Capture-before-write, next-reuse update without recapture, dirty
  restoration and lost-owner pending behavior are recorded in the PR09 runtime-tuning section.
- `PenitentDivineLightEffectValues.Read` still seeds `hitData.basePrayerDamage` from
  `SpawnedAreaAttackDamage` (0 in the exported Penitent prefab). `PenitentDivineLightEffectValues`
  carries the storm fields and explicit `hitData`, while `PR09ExplicitHitData` preserves whether
  a non-null Values `hitData` object was supplied even when it contains only multiplier/efficiency
  fields. The port calls `PrayerRawInputPrecedence.ApplyRawPrayerDamage(spec.PR09, damage,
  PR09ExplicitHitData)` in `SyncHitRoutes` only when an active generated-area binding publishes
  `damage`; the resulting spec is the storm `HitData`.
- Raw-only `damage` sets `basePrayerDamage = damage` and pins `prayerBonusEfficiency = 1`, giving
  `FinalDamage = damage × PSM`; supplied `damage: 0` gives 0. Any explicit non-null `hitData`
  masks raw, including explicit `basePrayerDamage: 0` and `hitData` containing only
  efficiency/multiplier fields.
- A `damage` value supplied in `runtimeTuning.pr09` still writes the generated area's native
  `DamageAmount` (30 in the probes) even when explicit `hitData` masks raw in the hit calculation.
  The custom path's `component.CreateHit()` therefore produces an intermediate `vanillaHit` with
  damage 30 at strength 1. After that, `ModHitExtensions.CreatePR09GeneratedAreaHit` resolves the
  baseline through `PrayerRuntimeStatePort.ResolvePR09GeneratedAreaHitFallbackDamage`: while the
  generated owner remains in the ledger bound to the published PR09 area binding, it returns the
  `entry.Original.Damage` captured before any tuning write (20 for a fresh prefab area). It does
  not return the tuned current field or mutate/remove the entry; without such a bound entry the
  caller's native fallback is unchanged.
- `HitPatchData.CreateHitWithFallback` runs the actual hit assignment with that baseline. It skips
  untouched optional `hitValues`, uses an explicit `hitValues.damageAmount` when supplied, assigns
  the captured fallback when `FinalDamage` is null and no explicit `hitValues.damageAmount` was
  supplied, then assigns a non-null `FinalDamage` last. With neither raw `damage` nor explicit
  `hitData`, `FinalDamage` is null and the built hit is the captured fresh-area 20 at strength 1
  unscaled, rather than native `20 × PSM`. With raw `damage: 30` masked by efficiency-only or
  `finalMultiplier`-only `hitData`, `FinalDamage` is null and the built hit is also 20 at strength 1
  unscaled (for example at PSM 3), never the leaked 30 in the intermediate `vanillaHit`, even though
  the native generated area still carries tuning `DamageAmount: 30`. Explicit zero damage resolves
  `FinalDamage = 0`; explicit raw or explicit base damage resolves their stated `FinalDamage` and
  overrides the fallback.
- The storm controller's four captured fields remain the separate PR09 Values projection; the
  generated-area owner inputs are not written into the dead effect or the shared storm controller.
  `poolSize` is never written or resized; a count-derived mismatch is only diagnosed as not
  meeting runtime-effective reach.

### Local PR09 raw/area probes

Use the same Release deployment, `ModLog`, save owning PR09, local-only uncommitted probes, and
no-hot-reload rules as the PR09 timing probes above. Keep the native controller and generated-area
baselines (`seconds`, `offset`, `totalAreas`, `distanceBetweenAreas`, `poolSize`, and the area
prefab's `20 / 0.12 / 0.5 / true`) recorded before activation. Extend separate PR09 Values
probes with an independent `runtimeTuning` block; activate only one probe at a time:

```json
"runtimeTuning": {
  "pr09": {
    "damage": 30
  }
}
```

Create variants (each in a separate local probe, never committed or shipped):

| Variant | PR09 inputs | Expected hit damage (static arithmetic) |
| --- | --- | --- |
| Raw only | `runtimeTuning.pr09.damage: 30`, no Values `hitData` | `30 × PSM`; generated area native `DamageAmount` becomes 30 |
| Raw zero | `runtimeTuning.pr09.damage: 0`, no Values `hitData` | `0`; generated area `DamageAmount` becomes 0 |
| Explicit hitData damage | `damage: 30`, `hitData: { "basePrayerDamage": 70, "prayerBonusEfficiency": 0.5 }` | `70 × (1 + 0.5 × (PSM − 1))` (for example PSM 3 → 140); raw masked |
| Explicit hitData zero | `damage: 30`, `hitData: { "basePrayerDamage": 0 }` | `0`; raw masked |
| hitData multiplier-only | `damage: 30`, `hitData: { "prayerBonusEfficiency": 0.5 }` (or only `finalMultiplier`) | `FinalDamage` null → captured original fresh-area 20 at strength 1 unscaled is the built hit; native area `DamageAmount` remains 30 |
| Only non-damage area inputs | omit `damage`, set `timeBetweenTicks`/`loopSeconds`/`unavoidable`; omit `hitData` | `FinalDamage` null → captured original fresh-area 20 unscaled is the built hit; other supplied area inputs still apply |
| Neither input | omit `damage` and omit `hitData` | `FinalDamage` null → captured original fresh-area 20 unscaled is the built hit, matching the prior active-route legacy fallback rather than native `20 × PSM` |

Measure at the hit boundary created for the generated area before target defenses/status
processing, or record a controlled target reduction and keep it constant. The table is static
arithmetic plus automated fake-host evidence, not observed live results. Coroutine timing,
Harmony ordering, and real native/custom spawn differences remain PENDING.

### R12. Raw-only PR09 damage reaches the generated-area hit and scales with PSM

1. With no probe active, cast PR09 and record the native generated-area hit before target
   defenses at the recorded live PSM (expected native `20 × PSM`) and the controller's four
   baselines. Confirm the dead `PenitentDivineLightEffect` fields remain at their serialized
   values (`beansCount: 4`, `randMaxX: 10`, `randMaxY: 5`, `DamageAmount: 30`).
2. Activate a raw-only PR09 probe (`runtimeTuning.pr09.damage: 30`) and cast PR09. Confirm the
   generated `BossSpawnedAreaAttack` receives native `DamageAmount: 30` inside the PR09 scope,
   and the hit built by the custom path is `30 × PSM` (for example PSM 2.5 → 75), not native
   `20 × PSM`, not `30` unscaled, and not the dead effect's 30 as a persistent write.
3. Repeat with `damage: 0` and confirm explicit zero is accepted and the hit is 0, without
   omission fallback to 20. Record PSM, observed hit value, area field, exact probe JSON and any
   target-reduction limitation.

### R13. Explicit PR09 hitData masks raw including zero and multiplier-only

1. With `runtimeTuning.pr09.damage: 30` and explicit Values
   `hitData: { "basePrayerDamage": 70, "prayerBonusEfficiency": 0.5 }`, cast PR09 at the recorded
   PSM. Confirm the hit follows `70 × (1 + 0.5 × (PSM − 1))` (for example PSM 3 → 140), not
   `30 × PSM`; confirm the generated area's native `DamageAmount` still reflects the supplied
   generated-area `damage` input, proving the hit mask did not suppress the native area input.
2. With explicit `hitData.basePrayerDamage: 0` and `damage: 30`, confirm the hit is 0 and raw
   does not leak through. With explicit multiplier-only `hitData` (for example
   `prayerBonusEfficiency: 0.5` or only `finalMultiplier`, with no `basePrayerDamage`) and
   `damage: 30`, confirm `FinalDamage` is null and the built hit is the captured fresh-area
   original 20 at strength 1 unscaled, not the intermediate `vanillaHit`'s tuned 30 even at a PSM
   other than 1. The native area's `DamageAmount` may still read 30; record the area field and
   actual hit separately. Do not infer a live multiplier result from static source if
   instrumentation cannot observe it.
3. Compare against the raw-only and neither-input runs at the same PSM and recorded target
   conditions. If a live observation contradicts the static expectation, record the observed
   value and mismatch instead of rewriting the expectation.

### R14. Neither PR09 input keeps the legacy unscaled fresh-area result

1. Activate a PR09 Values probe omitting both `runtimeTuning.pr09.damage` and Values `hitData`
   (the effect addition still activates the route). Cast PR09 and confirm the generated fresh
   area hit remains 20 at strength 1 unscaled by PSM, matching the prior active-route fallback
   rather than native `20 × PSM`.
2. Add only non-damage typed area inputs (`timeBetweenTicks`, `loopSeconds`, `unavoidable`) and
   omit `damage` and `hitData`. Confirm those area fields are effective on the generated area
   while the hit still remains the legacy 20 unscaled. Deactivate and confirm native behavior
   resumes.

### R15. Deactivate/revert restores PR09 native areas and repeated lifecycle is clean

1. With raw/area PR09 tuning active and a generated area observed, deactivate the probe in a
   level. Inspect a still-live owner for dirty-only restoration of its captured native inputs
   (`DamageAmount` back to 20 and each changed tick/loop/unavoidability input back to its captured
   original), and confirm the publication is gone so later reuse does not reinject values. Do not
   claim restoration for an owner you cannot observe; record it as not exercised/PENDING.
2. Cast PR09 with no probe active: confirm native `20 × PSM` returns and no lingering raw hit,
   `damage`, tick, loop or unavoidability override appears. Repeat activate/deactivate three
   times and confirm the input is applied once per active period with no accumulation or
   duplicate diagnostic. Change level or reload while active and confirm a recreated target/area
   is captured afresh or reported runtime-pending if the old owner is unreachable.

### R16. Scope isolation, validation and lost-owner pending boundaries

1. With valid PR09 runtime tuning active, cast PR03 and trigger ordinary boss attacks that use
   `BossSpawnedAreaAttack`. Confirm their native behavior and area fields are unchanged, no host
   read/write is attributed to them, and PR09's controller/custom spawn and native instantiate
   scopes do not cross a coroutine yield. With PR03 beam tuning active, cast PR09 and confirm the
   same isolation in the other direction.
2. Inspect `ModLog` for a `pr09` section on another Prayer (for example PR03), on a non-Prayer
   item, and with unknown fields including `poolSize`, `beansCount`, `randMaxX`, `randMaxY`, or
   `DamageAmount`. Expect diagnostics naming PR09 ownership, `runtime tuning is valid only on a
   native Prayer`, or `unsupported PR09 runtime tuning field(s)` as applicable; no alias or
   remapping, no host write, and unchanged generated areas. Use negative/non-finite values for
   `damage`, `timeBetweenTicks`, or `loopSeconds` and expect the finite/non-negative diagnostic.
3. With PR09 count increased so the derived pool differs (for example 30), confirm the existing
   reach diagnostic appears and `poolSize`/the live pool are unchanged. If a naturally lost
   generated area can be observed at release, record the diagnostic naming `PR09`, the storm-area
   state, and `runtime result is pending.`; live owners must still restore while the result is
   pending. Do not manufacture loss by editing save data; record PENDING if unobservable.

## PR14 raw orb damage and explicit hitData precedence (ticket #174) {#pr14-raw-orb-damage-and-explicit-hitdata-precedence-ticket-174}

### Static evidence and scope

Static facts from the decompiled game source and exported prefabs (read-only evidence, not an
executed run):

- Native `PenitentCrawlerOrbsEffect` serializes `DamageAmount: 18`, which drives both right and
  left projectile paths, so native PR14 damage is `18 × PSM` when the spell fires normally. The
  generated `CrawlerBullet_Base` prefab has its own shadowed `damage: 28`, which is not a second
  raw source. The attack prefab's `projectileSpeed: 16` and structural `poolSize: 2` are not raw
  orb damage inputs.
- `PenitentCrawlerOrbsEffectValues` exposes nullable `rawDamage` (`int?`) beside `hitData`. `Read`
  captures native `DamageAmount` into `rawDamage` and seeds `hitData.basePrayerDamage` with that
  native value and `prayerBonusEfficiency: 1`. `Write` calls the base effect writer and, when
  `rawDamage` is non-null, persists it to the component's own `DamageAmount`. Explicit
  `rawDamage: 0` writes 0; omitted/null leaves native `DamageAmount` untouched; `hitData` alone
  does not rewrite the component. This applies to a newly added or recreated component through
  the normal Values writer, and the shadowed prefab damage is never written.
- In the PR14 `PrayerHitSpec.Apply` branch, `hitData.CopyNonNullValuesTo(PR14)` runs first, then
  shared `PrayerRawInputPrecedence.ApplyRawPrayerDamage` uses `pr14.rawDamage`. Raw-only
  (`rawDamage` non-null, `hitData` null/omitted) sets `basePrayerDamage = rawDamage` and pins
  efficiency to 1, giving `FinalDamage = rawDamage × PSM` with no legacy damping. Any explicit
  `hitData` object masks raw, including explicit zero damage and hitData carrying only
  efficiency or multiplier fields. With neither damage input, `FinalDamage` stays null.
- `PenitentCrawlerOrbsEffect_OnApplyEffect_Hit_Patch` returns to the native body when PR14 is
  inactive **or** when the applied entry lacks supplied base damage/efficiency; it opens only a
  transient generated-projectile spawn scope and does not take over. Thus no-damage-input PR14
  preserves native vanilla `18 × PSM` on both directions rather than inheriting PR03's legacy
  unscaled result. With supplied damage it creates the native-equivalent custom hit once per
  spawned right/left orb (through `PR14OrbHitComposition.CreateEffectiveHit(projectileWeapon, spec.PR14)` and `CreateCustomHit`), so raw-only scaling and
  explicit hitData precedence reach both spawn directions. The effective-hit factory reads the orb's freshly created native `weaponHit`, applies non-null `hitData.hitValues`, and then applies `FinalDamage`; it therefore preserves native unavoidability (including the effective `runtimeTuning.pr14.unavoidable` input) unless explicit `hitData.hitValues.unavoidable` overrides it, without changing raw/hitData damage precedence. Raw persistence in Values is
  independent of whether explicit hitData wins the calculated custom hit.
- This ticket adds no outcome override, no damage-type/status change, no target reduction
  bypass, and no new projectile type/targeting rule/spawn pattern. Runtime projectile inputs are
  separate scoped tuning documented in the runtime-tuning verification page; the shared spawn
  scope opened here contains those inputs but does not change the raw-damage formula. A change
  applies to the calculation/spawn when the effect runs; it does not retroactively rewrite an
  already-fired projectile's hit or movement, and live timing stays unobserved.

Automated tests evaluate production arithmetic with explicit Prayer strength and fake hosts;
they do not load Unity or execute the real PR14 prefix against game objects. `PR14EffectiveHitTests` invokes the production composition with a real `Hit` baseline stored in the native `weaponHit` field and a resolved-damage overload; the fake runtime covers the spawned orb's effective unavoidability, and contract IL checks require the patch to call this baseline factory rather than no-original `CreateHit()`. These remain automated checks, not live hit acceptance evidence. Live rows below
must confirm actual orb damage before target defenses and component persistence in a real cast.

### Local PR14 raw-orb probes

Use the same Release deployment, `ModLog`, local-only uncommitted probe and no-hot-reload rules as
the PR03 probes above. Keep a save where PR14 (Verdiales of the Forsaken Hamlet) is owned and
equippable. Record live PSM from the real `PrayerStrengthMultiplier.Final` and native
`DamageAmount: 18` before activating. Create separate local probe variants, activated one at a
time and never committed or shipped. A raw-only Values addition on item `PR14` uses the same
object-effect fields as the PR03 example above with this concrete type and no `hitData` property:

```json
{
  "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers.PenitentCrawlerOrbsEffectValues, StatsFramework",
  "rawDamage": 80,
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
```

Register/activate/deactivate with `statspatch register`, `statspatch activate <probe>` and
`statspatch deactivate <probe>` using a unique local name. These are instructions for a future
first-hand run, not executed steps.

| Variant | Fields on the PR14 Values addition | Expected hit damage per orb (static arithmetic) |
| --- | --- | --- |
| Raw only | `rawDamage: 80`, `hitData` omitted | `80 × PSM` on both right and left directions; new/recreated component persists `DamageAmount: 80` |
| Raw zero | `rawDamage: 0`, `hitData` omitted | `0` on both directions; component persists `DamageAmount: 0` |
| Explicit hitData damage | `rawDamage: 80`, `hitData: { "basePrayerDamage": 50 }` | `50 × PSM`; component still persists `rawDamage: 80` |
| Explicit hitData zero | `rawDamage: 80`, `hitData: { "basePrayerDamage": 0 }` | `0`; component still persists `rawDamage: 80`; raw does not leak |
| hitData multiplier | `rawDamage: 80`, `hitData: { "basePrayerDamage": 50, "prayerBonusEfficiency": 0.5 }` | `50 × (1 + 0.5 × (PSM − 1))` (for example PSM 3 → 100) |
| hitData masks raw without base damage | `rawDamage: 80`, `hitData: { "prayerBonusEfficiency": 0.5 }` | `FinalDamage` null → native vanilla fallback `18 × PSM`, not `80 × PSM` and not a legacy custom-route result |
| Neither input | `rawDamage` omitted/null and `hitData` omitted | `FinalDamage` null → native vanilla `18 × PSM` exactly on both directions |

Formula values are static expectations, not observations. Observe each spawned right/left orb's
created hit before target defenses/status processing, or use a controlled target whose reduction
and resistance stay constant and record them separately. Do not report raw hit arithmetic as
final health loss when reduction was active. Timing between the two projectiles and collision
timing are not asserted by this table.

### R12. Raw-only PR14 orb damage persists and scales on both directions

1. With no probe active, cast PR14 and record the native hit damage of right and left orbs before
   target defenses, plus PSM and both native component values. Expected: each component
   `DamageAmount` is 18 and each direction's hit is `18 × PSM` (for example PSM 2 → 36). Record an
   observation limitation if only health loss is visible.
2. Activate the raw-only probe and cast PR14. Confirm the newly added/recreated effect persists
   `DamageAmount: 80` through Values `Write`, and inspect both orb directions: each hit must be
   `80 × PSM` (PSM 2 → 160; PSM 2.5 → 200), not `18 × PSM` and not shadowed prefab 28. Record any
   direction-specific deviation exactly.
3. Activate raw zero and cast: the component persists 0 and both orbital hits are 0, not native
   18. Record PSM, both component/hit observations, probe variant and any observation limits.

### R13. Explicit PR14 hitData wins over raw orb damage, including zero and multiplier

1. Activate the explicit hitData damage variant and cast PR14. Confirm the component still
   persists `rawDamage: 80` while both orb hits are `50 × PSM`, not `80 × PSM`, at the same PSM.
2. Activate explicit hitData zero and cast: the component still persists 80 while each hit is 0;
   explicit zero does not fall back to raw or native damage.
3. Activate the hitData multiplier variant and cast: each hit follows
   `50 × (1 + 0.5 × (PSM − 1))` (PSM 3 → 100), not `80 × PSM`, confirming supplied damage and
   multiplier both win.
4. Activate a hitData-only efficiency/multiplier variant with rawDamage 80 and no
   `hitData.basePrayerDamage`, then cast. Raw is masked because an explicit hitData object is
   present and no base damage is supplied; the route must take its native vanilla path and both
   hits must remain `18 × PSM`, not raw-scaled 80. Record the exact live values if different.

### R14. Neither-input PR14 preserves native vanilla exactly

1. Activate an otherwise active PR14 Values addition omitting both `rawDamage` and `hitData`;
   cast PR14 and inspect both orbs. Each must be native `18 × PSM`, with the same PSM dependence
   as an unpatched cast. It must not use PR03's legacy 40-at-strength-1 style fallback or produce
   zero damage because of a missing custom damage field.
2. Confirm Values `Write` did not rewrite an existing/native component's `DamageAmount` (18) when
   rawDamage was omitted. Compare the hit and component with R12's raw-only and explicit-hitData
   runs. Keep PR14 active while casting another configured Prayer only as an isolation check; do
   not attribute that Prayer's hit to PR14 raw damage.

### R15. Deactivate/revert restores native PR14 behavior and repeated lifecycle stays clean

1. With raw-only active and its new/recreated component observed as `DamageAmount: 80`,
   deactivate the probe in a level. Confirm the framework-added component is removed or the
   native one restored from capture so `rawDamage: 80` no longer persists. Cast again with no
   probe active: both orb directions return to `18 × PSM` at the same recorded PSM, not 80.
2. Repeat activate/cast/deactivate three times without restarting. Each active period applies
   once, each release restores native behavior and no raw value accumulates; record duplicate or
   error diagnostics from `ModLog`.
3. With raw-only active, change level or reload and cast on the recreated Prayer target; confirm
   the patch reads/persists raw normally on that target. Record any runtime-pending transition
   exactly instead of claiming restoration across it. Start two conflicting PR14 probes and
   confirm first active claimant wins with a conflict diagnostic; after its deactivation the
   other can publish on a later pass. Do not expect an already-fired orb's hit to be rewritten by
   activating/deactivating runtime projectile tuning; next-spawn behavior and lost-owner
   diagnostics are verified separately in the runtime-tuning document.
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
| R8 | PR03 raw-only `rawDamage` persists on the new/recreated component and the beam hit is `rawDamage × PSM`; raw zero yields 0 | **PENDING** — not run |
| R9 | Explicit PR03 `hitData` masks raw: damage/multiplier follow hitData, explicit zero yields 0, hitData-only-without-damage keeps legacy 40 | **PENDING** — not run |
| R10 | PR03 with neither raw nor hitData keeps the legacy active-route result 40 unscaled; other Prayer hit routes unchanged | **PENDING** — not run |
| R11 | PR03 deactivate/revert removes rawDamage and restores native `55 × PSM`; repeated apply/revert and recreated target behave cleanly | **PENDING** — not run |
| R12 (PR07) | PR07 raw-only `rawDamage` persists on the new/recreated effect and effective beam hit is `rawDamage × (1 + 0.35 × (PSM − 1))` (raw 90 at PSM 2 → 121.5); raw zero yields 0 | **PENDING** — not run |
| R13 (PR07) | Explicit PR07 `hitData` masks raw: damage/multiplier follow hitData, explicit zero yields 0, hitData-only-without-damage keeps legacy unscaled fallback | **PENDING** — not run |
| R14 (PR07) | PR07 with neither raw nor hitData keeps the legacy unscaled fresh attack-component result; other Prayer hit routes unchanged | **PENDING** — not run |
| R15 (PR07) | PR07 deactivate/revert removes rawDamage and restores native damage; scoped typed geometry/parry/slow-time/spread observed with restore; next-use/idempotence/recreation/conflict clean | **PENDING** — not run |
| M1-M4 (#171/#175) | PR07 typed controller geometry, slow time, parryability, vertical spread, tuning-only native-hit preservation, Values composition, restoration, validation and lost owner in live play (runtime-tuning document) | **PENDING** — not run |
| R12 (PR09) | PR09 raw-only `runtimeTuning.pr09.damage` writes generated-area native `DamageAmount` and hit is `damage × PSM`; raw zero yields 0; dead effect fields untouched | **PENDING** — not run |
| R13 (PR09) | Explicit PR09 Values `hitData` masks raw: damage/multiplier follow hitData, explicit zero yields 0, multiplier-only actual built hit is captured fresh-area 20 unscaled (never the tuned raw 30); native area input still reflects tuning | **PENDING** — not run |
| R14 (PR09) | PR09 omitting raw damage and hitData keeps fresh-area 20 unscaled; non-damage area inputs still apply without turning into raw hit damage | **PENDING** — not run |
| R15 (PR09) | PR09 deactivate/revert dirty-restores live generated-area inputs and resumes native `20 × PSM`; repeated cycles and recreated target behave cleanly | **PENDING** — not run |
| R16 (PR09) | PR09 scopes isolate PR03/boss/other consumers and do not cross yields; validation/pool diagnostics behave; lost owners restore live owners and report pending | **PENDING** — not run |
| R12 (PR14) | PR14 raw-only persists on new/recreated effect and both orb directions hit `rawDamage × PSM`; raw zero persists and hits 0 | **PENDING** — not run |
| R13 (PR14) | Explicit PR14 hitData masks raw: damage/multiplier follow hitData for both directions, explicit zero hits 0, multiplier-only without base damage keeps native fallback | **PENDING** — not run |
| R14 (PR14) | PR14 with neither raw nor hitData keeps native vanilla `18 × PSM` on both directions; omitted raw does not rewrite native component | **PENDING** — not run |
| R15 (PR14) | PR14 deactivate/revert removes stored raw and restores native `18 × PSM`; repeated lifecycle, recreated target and conflicts behave cleanly | **PENDING** — not run |

## Automated evidence boundary (recorded separately from the live table)

The Release test run recorded in the ticket report covers
`Blasphemous.Framework.Stats.Tests/PrayerHitRouteRuntimeTests.cs` (fake-host publication, isolation,
capture/restore, scopes, release/defer, idempotency, lost-controller pending diagnostics, legacy
defaults, and derived-pool escalation), together with existing Prayer runtime-tuning, hit-spec,
lifecycle, and provenance tests. For ticket #170, the Release run also covers
`Blasphemous.Framework.Stats.Tests/PrayerRawInputPrecedenceTests.cs` (raw-only scaling, explicit
`hitData` damage/multiplier/zero precedence, neither-input legacy behavior, and shared-contract
use on later-slice efficiencies), `PR03RawBeamValuesTests.cs` (rawDamage round-trip, persistence
on new/recreated components, zero and omitted behavior), and `PR03GeneratedOwnerBindingTests.cs`
(generated beam-area inputs and lifecycle). For ticket #171, the Release run also covers
`Blasphemous.Framework.Stats.Tests/PR07RawBeamAndAttackInputsTests.cs` (21 facts: PR07 rawDamage
Values round-trip/persistence/zero/omission, raw-only native-equivalent formula retaining seeded
efficiency 0.35, explicit hitData damage/multiplier/zero precedence, neither-input legacy behavior,
typed nullable/false/zero validation and unknown/wrong-owner diagnostics, scoped capture/write/
restore, tuning-only native-hit preservation, composition, route/tuning owner pairing and release,
foreign-session and direct-route isolation that preserves the paired contribution, deferred
reapply updates, next-use/deferred release/idempotence, conflicts and lost-controller pending),
the updated `PreservingEfficiencyAppliesRawOnlyUnderTheSamePrecedenceDecision` fact in
`PrayerRawInputPrecedenceTests.cs`, and the updated unknown-section test in
`PrayerRuntimeTuningTests.cs`. For ticket #172, the Release run also covers
`Blasphemous.Framework.Stats.Tests/PR09RawStormAreaInputsTests.cs` (storm Values round-trip and
nullable omission, typed runtime tuning validation/ownership/unknown fields, raw-only precedence,
explicit `hitData` including zero/multiplier-only, native area input writes, legacy neither-input
behavior, partial `hitValues` (no `attackingEntity`) applying explicit `damageAmount: 12` ahead of the fallback, and actual `Hit` construction through the production `CreatePR09GeneratedAreaHit` /
`CreateHitWithFallback` helpers with real `Hit` objects and explicit PSM/base damage inputs:
raw-only 30 at PSM 2.5 → 75; explicit base 70/efficiency 0.5 at PSM 3 → 140; explicit zero → 0;
efficiency-only and `finalMultiplier`-only at PSM 3 → captured 20, never the tuned area 30;
next-use idempotence without recapture and dirty area restoration → native 20) and
`PR09GeneratedAreaOwnerBindingTests.cs` (publication without immediate write,
scoped capture-before-write, next-reuse update without recapture, multiple identity-keyed areas,
PR03/boss isolation, dirty restoration, conflicts, recreation and lost-owner pending diagnostics).
The actual-hit checks instantiate the real `Hit` type
and call the production hit-data/hit-extension helpers with explicit stat inputs; they do not execute
Unity, Harmony, the coroutine, or the game's live stat singletons.
For ticket #174, the Release run also covers `PR14RawOrbValuesTests.cs` (rawDamage JSON round-trip, write/capture/restore on new or recreated effects, raw-only scaling on both native directions, explicit hitData damage/multiplier/zero precedence, and exact neither-input native fallback) and the fake-host generated-projectile coverage listed in the runtime-tuning verification document. Those results are automated evidence only. No live game run or deployment was performed for ticket #160, #170, #171, #172 or #174; #171 live scoped evidence, #172 PR09 raw storm/generated-area evidence and #174 live orb evidence are deferred to #175, and all R1–R16, PR14 and M1-M4 rows remain PENDING.
