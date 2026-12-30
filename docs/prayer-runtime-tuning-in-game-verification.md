# Prayer runtime tuning (PR04, PR05, PR08, PR15, PR101, PR201, PR202, PR203, PR03 beam areas, PR07 multishot, PR09 storm areas, PR12 delay decay and PR14 projectiles): in-game verification (PENDING)

**Status: PENDING. No live-game observation has been recorded for any Prayer runtime-tuning
slice (PR04, PR05 cherub-system/child, PR08 shield-system/child, PR15 toxic-cloud, PR101 guardian, PR203 trap-loop, PR201 gates or generated-portal numerics, PR202, the PR03 generated beam-area inputs, the PR07 multishot controller inputs, the PR09 generated storm-area inputs, the PR12 delay-decay coefficient, or the PR14 generated-projectile inputs).** PR07 live scoped evidence, PR09 live storm-area evidence and PR14 live projectile evidence are deferred to #175. The automated fake-host, pure-gate and synthetic-IL tests prove the
typed sections, validation, owned capture or boolean publication, generated-owner identity capture, deferred application, dirty restoration, isolation, recreation and pending
diagnostics. For PR203 they also pin the native-equivalent trap damage, phase-wait and pulse-count arithmetic, including the native positive-duration-addition pulse condition. For PR03 they pin the generated beam-area input binding and Release/fake-host behavior. For PR09 they pin typed storm-area input binding, raw-area-damage precedence, validation and Release/fake-host behavior. For PR07 they pin typed validation, scoped capture/write/restore, tuning-only native-hit preservation and later-shot spread policy through fake-host/unit tests. For PR14 they pin typed generated-projectile input validation, publication without eager writes, scoped reference-identity capture, deferred next-use behavior and dirty restoration. They do not load Unity, run a Harmony patch, or observe any native PR04, PR05, PR08, PR15, PR101, PR201, PR202, PR203, PR03 beam-area, PR07 multishot, PR09 storm-area or PR14 projectile branch. A green `dotnet test` run is not in-game evidence and must
 not be reported as such, and no runtime claim here extends beyond behavior actually observed on the cherub systems and children in PR05 checks below, the shield instances in PR08 checks below, the toxic-cloud effects and generated clouds in PR15 checks below, the guardian instances in PR101 checks below, the portal/placement owners in PR201 checks below, the trap owners in PR203 checks below, or the PR03/PR09 generated beam/storm areas and placement/capture checks below, or the scoped PR14 generated projectiles in the checks below. PR03 raw damage and explicit `hitData` precedence are covered in
[prayer-hit-route-runtime-in-game-verification.md](prayer-hit-route-runtime-in-game-verification.md#pr03-raw-beam-damage-and-explicit-hitdata-precedence-ticket-170). PR07 raw beam damage and explicit `hitData` precedence are covered in [prayer-hit-route-runtime-in-game-verification.md](prayer-hit-route-runtime-in-game-verification.md#pr07-raw-beam-damage-and-scoped-multishot-inputs-ticket-171). PR14 raw orb damage and explicit `hitData` precedence, including the exact native fallback when damage inputs are absent, are covered in [prayer-hit-route-runtime-in-game-verification.md](prayer-hit-route-runtime-in-game-verification.md#pr14-raw-orb-damage-and-explicit-hitdata-precedence-ticket-174). PR09 raw storm-area damage and explicit `hitData` precedence are covered in [prayer-hit-route-runtime-in-game-verification.md](prayer-hit-route-runtime-in-game-verification.md#pr09-raw-storm-area-damage-and-explicit-hitdata-precedence-ticket-172). Runtime tuning for other Prayers is not implemented by these slices. Implementation workers did not launch the game, deploy a profile, change a save, or change runtime configuration; all live rows remain PENDING for a future tester.

## What only the live game can establish for PR04

Static evidence from the decompiled game source (read outside this repository, not executable
evidence):

- `PenitentSword.OnHit` adds Life only inside
  `Core.InventoryManager.IsPrayerEquipped("PR04") && !WeaponOwner.Status.Dead`, by adding the
  result of `PercentageDrained(hit.DamageAmount)` to `WeaponOwner.Stats.Life.Current`.
- `PenitentSword.PercentageDrained(float damageAmountInflicted)` returns
  `damageAmountInflicted * PenitentAttack.LifeDrainedByPrayerUse * 100f`. It is a private method
  whose only caller in the decompiled source is `PenitentSword.OnHit`.
- `PenitentAttack.LifeDrainedByPrayerUse` is the serialized field read by that formula. No other
  consumer of the field was found in the decompiled source.
- The production adapter is `PenitentSword_PercentageDrained_Drain_Patch`, a Harmony prefix/postfix
  pair on `PercentageDrained`. Its prefix enters the transient PR04 read scope; its postfix leaves
  it and restores the captured original. Harmony itself is not executed by the unit tests.

The live checks below must confirm Harmony discovery, the actual PR04 equipped branch, the visible
Life change and the absence of a lingering override on the real `PenitentAttack`.

## Prerequisites and local probe patch

1. Build and deploy this worktree's Release package by the repository's normal deployment path,
   enable `ModLog`, and launch the game. Do not use a modified assembly for the Release check.
2. Create a **local-only, uncommitted** probe patch. It may be registered by a local test mod via
   `provider.RegisterStatsPatch`, or in a Debug developer build by temporarily adding the entry to
   `resources/data/Stats Framework/test_patch_prayer.json` and rebuilding. Never commit the probe
   and never ship it as a default-on patch. No hot reload exists: stop the game between coefficient
   variants, or register separate local patches for `0.5`, `0` and omitted runtime tuning and
   activate only one PR04 probe at a time (competing active claims for PR04 are intentionally
   diagnosed as conflicts, not stacked).

Example probe document (the runtime section is `runtimeTuning`, separate from `effectAdditions`):

```json
{
  "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.InventoryItemStatsPatch, StatsFramework",
  "name": "local_pr04_drain_probe",
  "activeType": "Manually",
  "statsPatches": [
    {
      "itemId": "PR04",
      "runtimeTuning": {
        "pr04": {
          "equippedSwordLifeDrainCoefficient": 0.5
        }
      }
    }
  ]
}
```

Use `statspatch list` to confirm the probe registered, `statspatch activate local_pr04_drain_probe`
to apply it, and `statspatch deactivate local_pr04_drain_probe` to revert it while in a level. Keep
a save where PR04 (Distressing Saeta) is owned and can be equipped. The snippets below are
procedures, not recorded results.

## Checks

### R1. Omitted runtime tuning preserves vanilla

1. Activate a probe with no `runtimeTuning` member (and separately one with `pr04` omitted or
   `equippedSwordLifeDrainCoefficient` omitted).
2. Equip PR04, hit an enemy with the sword, and record damage dealt, Life before/after and the
   vanilla `PenitentAttack.LifeDrainedByPrayerUse` value (observer/debugger if available).
3. Confirm no runtime diagnostic is logged and the Life change follows the vanilla formula. No
   override was published or written.

### R2. Positive override reaches only PR04's equipped-sword branch

1. Activate the `0.5` probe, equip PR04 and hit an enemy with the sword.
2. Record Life before/after and damage. The Life increase must follow
   `accepted hit damage * 0.5 * 100` (for example, a 100-damage accepted hit gives `+5000` Life
   before any clamp), replacing the vanilla coefficient rather than adding to it.
3. If an observer/debugger is available, inspect `LifeDrainedByPrayerUse` inside
   `PercentageDrained`: it is `0.5` for the synchronous formula. Outside that call (in `OnHit`
   return, idle, another prayer or another sword event) it is the captured original value. No
   lingering rewritten field is acceptable.
4. Confirm normal sword damage, hitstop and other sword behaviour are unchanged.

### R3. Other consumers and the native PR04 gate are unchanged

1. With the `0.5` probe active but a Prayer other than PR04 equipped, hit an enemy with the sword.
   Confirm sword damage is unchanged and no PR04 Life drain occurs; vanilla PR04 gate still owns
   whether the branch runs.
2. With PR04 equipped, confirm a transient scope ends after each formula call: a second hit uses
   the override once (no compounding), and idle/inspection never shows `0.5` stored as the live
   original.
3. The decompiled source shows no other reader of the field. If a debugger watch or instrumentation
   shows any other consumer, record it as a failure and do not claim isolation.

### R4. Explicit zero is a supplied override, distinct from omission

1. Restart with the probe coefficient set to `0` (numeric zero, not `null`, not omitted).
2. Activate, equip PR04 and hit an enemy: damage still happens, but PR04 adds zero Life from the
   sword hit. This is different from the omitted probe in R1, which keeps vanilla Life gain.
3. Deactivate and hit again: vanilla gain returns. Confirm no ordinary/omission diagnostic is
   logged for zero.

### R5. Generic attachment and Prayer Hit Spec remain unchanged

1. With the runtime-only `0.5` probe active, confirm PR04's vanilla effects and casting still
   behave normally and no mod-added `ObjectEffect` appears on the Prayer for runtime tuning.
2. Smoke-test the existing `test_patch_prayer` Values additions and cast the affected Prayers:
   configured Values still affect their normal effects. Automated lifecycle tests additionally
   prove the same patch's `effectAdditions` still attach and contribute to `PrayerSpec`, and that
   runtime tuning alone adds no component and activates no hit-spec entry.

### R6. Deactivate reverts, repeated apply/revert is idempotent

1. While the `0.5` probe is active in a level, run
   `statspatch deactivate local_pr04_drain_probe`. Hit with PR04 equipped: vanilla Life gain
   returns, and an observer sees the original field value. The captured original, not the override
   or a hard-coded default, must be present.
2. Activate again without leaving the level: the `0.5` result applies once and is not doubled.
   Deactivate again: vanilla returns. Repeat once more; no error diagnostic, duplicate write or
   stacked effect is observed.
3. Run several level loads/save reloads with the patch active: the coefficient still applies once
   and deactivation still restores the live original.

### R7. Recreated Prayer target captures the new original

1. With the probe active, change level, die/reload or otherwise let the inventory recreate PR04.
2. Observe a fresh apply on the next item pass (normal logs should show no rejection). The port
   must drop stale ownership and capture the recreated target's current field; it must not restore
   a value captured from the old target over the new one.
3. Hit with PR04 equipped: override applies once. Deactivate: the recreated target's captured
   original is restored. If the live controller was also replaced across the transition, the old
   owned state is runtime-pending; record the exact diagnostic rather than marking an exact
   restoration.

### R8. Rejections are diagnosed and do not block unrelated generic changes

Stop the game between variants and use a locally modified probe. Confirm the log names the Prayer
and reason, no override publishes, sword behaviour remains vanilla, and any generic item patch on
that same entry still applies its ordinary Values/inheritance changes.

1. Mismatch: target `PR09` with `runtimeTuning.pr04.equippedSwordLifeDrainCoefficient = 0.5`.
   Expect `Rejecting Prayer runtime tuning on PR09 ... declares the PR04 equipped-sword Life-drain
   coefficient ... owned only by native Prayer PR04 ... native Prayer ids are never remapped.`
   PR04 itself stays vanilla and PR09 is not remapped.
2. Non-Prayer: target a non-Prayer inventory item id such as `RB01` with the same runtime section.
   Expect `... runtime tuning is valid only on a native Prayer.`
3. Invalid value: `-0.25` (or a nonfinite value accepted by the JSON reader). Expect the diagnostic
   naming the coefficient and `must be a finite, non-negative number`; no field write or override.
4. Unknown section/field: add an unused top-level runtime section or an unused PR04 member. Expect
   the `unsupported ...` diagnostic naming it; it must not be silently treated as omission.

### R9. Lost target or controller is runtime-pending

This is naturally reachable only if a Prayer target or its equipped-sword controller is
destroyed/replaced while state is owned. Do not manufacture the condition by editing saved data.
If a debugger or a natural transition offers the case (controller destroyed/unreachable, or target
removed before the revert pass), deactivate or let the pass attempt release. Expect a diagnostic
naming `PR04`, `equipped-sword Life-drain coefficient` and `runtime result is pending.` The
published override must be gone. If the controller is still live its field is restored to the
captured original, but the overall result stays pending because the target was lost; if the
controller is gone/replaced no write to the stale controller is claimed as restored. Record
`PENDING` if this cannot be observed live; the fake-host tests cover the branches only.

## PR201 and PR202 gate adapters (ticket #162)

Static evidence from the decompiled game source (read outside this repository, not executable
evidence):

- `BlindBabyGrabManager.TryGrabPlayer` starts `GrabSuccessCoroutine` only when the overlap is
  non-empty, `Core.Logic.Penitent.Status.Invulnerable` is false, and
  `(!Core.InventoryManager.IsPrayerEquipped("PR202") || !Core.Logic.Penitent.PrayerCast.IsUsingAbility)`.
  `WickerWurmBehaviour` is the decompiled user of `BlindBabyGrabManager` and calls its grab
  attack. `IsPrayerEquipped("PR202")` appears at this one literal call site only.
- `PrayerMiriam.OnUpdate` calls `DisposePortal()` when `IsPrayerEquipped("PR201")` is false.
  `PrayerMiriam.OnRemoveEffect` also calls `DisposePortal()`, independently of the equip poll;
  `IsPrayerEquipped("PR201")` appears at the `OnUpdate` literal call site only.
- The production adapters are `BlindBabyGrabManager_TryGrabPlayer_GrabSuppression_Patch` and
  `PrayerMiriam_OnUpdate_UnequipPortalDisposal_Patch`. Each is a Harmony transpiler that rewrites
  only the `IsPrayerEquipped(string)` call immediately preceded by its exact literal
  `ldstr "PR202"` or `ldstr "PR201"` inside the patched method, routing that operand through the
  Prayer runtime-state port. Overlap, `Invulnerable`, `IsUsingAbility`, `OnRemoveEffect`, other
  `IsPrayerEquipped` calls and all other instructions remain native. Unit tests execute the
  transpilers on synthetic IL and inspect patch metadata; Harmony itself and Unity are not run.

### Local gate probes

Use the same deployment, `ModLog`, and no-hot-reload rules as the PR04 checks above. Create local,
uncommitted probes with the same `$type` and `activeType` as the PR04 example. Example PR202
probe:

```json
{
  "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.InventoryItemStatsPatch, StatsFramework",
  "name": "local_pr202_grab_probe",
  "activeType": "Manually",
  "statsPatches": [
    {
      "itemId": "PR202",
      "runtimeTuning": {
        "pr202": {
          "grabSuppressionEnabled": false
        }
      }
    }
  ]
}
```

Example PR201 probe: the same document with name `local_pr201_unequip_probe`, item id `PR201`,
and `"runtimeTuning": { "pr201": { "unequipPortalDisposalEnabled": false } }`. Use
`statspatch activate <name>` and `statspatch deactivate <name>` in a level. Separate omitted,
`true` and `false` variants into distinct local probes or stop the game between edits; competing
active claims for the same native Prayer are conflicts, not stacked overrides. Never commit a
probe or make it default-on.

### G1. Omitted and `true` preserve vanilla for both gates

1. **PR202:** Keep a save before the Blind Baby / WickerWurm boss encounter with PR202
   (PenitentTeleportToPriedieu) equipped. During a grab attack, overlap the grab while
   `PrayerCast.IsUsingAbility` is true and the Penitent is not Invulnerable. With no
   `runtimeTuning`, with `pr202` omitted, and with `pr202.grabSuppressionEnabled: true`, the
   native branch must suppress the grab exactly as vanilla (the boss plays its grab-fail
   outcome, not `GrabSuccessCoroutine`). Confirm no runtime diagnostic is logged.
2. **PR201:** Equip PR201 (Cantiña of the Blue Rose), cast it to create the portal, then unequip
   it while the portal is alive. With no `runtimeTuning`, with `pr201` omitted, and with
   `pr201.unequipPortalDisposalEnabled: true`, the portal must vanish on the next update as
   vanilla. Confirm no runtime diagnostic is logged.

### G2. PR202 `false` disables only PR202's contribution to grab suppression

1. Activate `local_pr202_grab_probe` (`grabSuppressionEnabled: false`). Equip PR202 and cast it
   during the WickerWurm grab overlap while the Penitent is not Invulnerable. The grab must no
   longer be suppressed: the native `GrabSuccessCoroutine` outcome occurs even though PR202 is
   equipped and `IsUsingAbility` is true.
2. With the same probe active, confirm the native guards still decide: no grab overlap still
   produces no grab; a grab while PR202 is not casting still succeeds as vanilla; a non-PR202
   source of `Status.Invulnerable` still makes the grab fail even while PR202 is equipped and
   casting; PR202's teleport animation/cast and unrelated enemies or grabs are unchanged.
3. `statspatch deactivate local_pr202_grab_probe` in the same encounter and repeat the
   equipped-casting overlap: vanilla grab suppression returns. Re-activate and confirm the
   false outcome applies once without stacking.

### G3. PR201 `false` suppresses only the unequip-time disposal path

1. Activate `local_pr201_unequip_probe` (`unequipPortalDisposalEnabled: false`). Equip PR201,
   cast it so the portal is active, then unequip PR201. The portal must remain alive (the
   `OnUpdate` unequip poll is suppressed).
2. Re-equip and cast PR201 again. Normal effect removal must still run: the previous portal is
   disposed by `OnRemoveEffect` and a fresh portal is created normally. While the override is
   active and PR201 remains equipped, the portal's ordinary lifetime/vanishing rules are
   unchanged.
3. While unequipped with the suppressed portal still alive, run
   `statspatch deactivate local_pr201_unequip_probe`. Vanilla disposal resumes: the next update
   disposes the still-live portal. Re-activate and repeat the unequip: the portal again stays.
   Activating a `true` probe matches vanilla disposal.

### G4. Per-ID isolation and inactive or conflicted probes

1. With PR202's `false` probe active, PR201's unequip behavior must still match vanilla
   (unequip disposes its portal). With PR201's `false` probe active, PR202's equipped-casting
   window must still suppress the WickerWurm grab. Neither probe publishes the other Prayer's
   override, and neither requires a PR04 section.
2. Register but do not activate a second probe claiming the same gate, then activate two
   claimants. Only the first active claimant's supplied boolean may decide the outcome; the
   conflicted or inactive probe must neither read nor publish a gate. Deactivating the first
   lets the next claimant publish if it is active. Check the log for the usual item-patch
   conflict diagnostic naming the skipped patch/item; no stacking is expected.

### G5. Wrong-owner and unknown gate fields are diagnosed without remapping

Using locally modified probes, stop the game between variants and confirm the log names the
Prayer and reason, no gate override publishes, and the native behavior remains vanilla:

1. Target `PR09` with a `pr202` section present (or target `PR09` with `pr201`): expect
   `Rejecting Prayer runtime tuning on PR09 ... declares the PR202 ... owned only by native Prayer PR202 ... native Prayer ids are never remapped.`
   (`PR201` is analogous). PR09 is not remapped and PR202/PR201 stays vanilla.
2. Target a non-Prayer item such as `RB01` with a gate section: expect
   `... runtime tuning is valid only on a native Prayer.`
3. Add an unknown PR201 or PR202 field such as `"disposeOnUnequip": false` or
   `"suppressGrab": false`: expect `unsupported PR201/PR202 runtime tuning field(s)` naming it
   and `never remapped`; it must not silently act as omission or as the typed field.
4. Runtime-only gate probes must add no `ObjectEffect` to the Prayer and must not disturb
   existing Values effect additions or cast behavior.

### G6. Restored/recreated target and absent data are behavior-neutral

1. Run several level loads/save reloads with a gate probe active. A recreated live Prayer target
   re-publishes the same supplied boolean on the next item pass; gameplay outcomes in G2/G3
   continue and deactivation still returns vanilla. Boolean gates own no captured controller
   field, so no pending-restoration diagnostic is expected unless the target itself is lost
   before a pass can release it; if a natural lost-target case occurs, record the exact log and
   treat the runtime result as pending rather than claiming restoration.
2. Without any relevant active gate probe (or with only a PR04 probe active), both native
   outcomes match vanilla and no PR201/PR202 override is published. Deactivating all probes
   returns both gates to vanilla.

## PR201 generated portal numeric inputs (ticket #167)

### Static evidence and scope

Static evidence from the decompiled game source (read outside this repository, not executable
evidence):

- `PrayerMiriam` owns the PR201 portal. `CalculateTargetPosition` starts from the Penitent
  position, adds `Vector3.up * vOffset`, and then adds `-hOffest` on the `Right` orientation or
  `+hOffest` on the other orientation. `InstantiatePortal` uses that position for a fresh
  `MiriamPortalPrayer` and for its reuse position update. `vOffset` and `hOffest` are the native
  field spellings; the typed JSON names are `verticalOffset` and `horizontalOffset`.
- `MiriamPortalPrayerAttack.CreateHit` builds the native hit with
  `DamageAmount = base.EntityOwner.Stats.Strength.Final * Core.Logic.Penitent.Stats.DamageMultiplier.Final * 0.5f`.
  It keeps `DamageArea.DamageElement.Normal`, `DamageArea.DamageType.OptionalStunt`,
  `DestroysProjectiles = true`, the attacking portal entity and the native hit sound. This slice
  adds no damage type, target selection, ID behavior or damage-type JSON field.
- `MiriamPortalPrayerBehaviour.CheckAndSpawnLandingVfx`, once its native landing condition is
  reached, calls `Pillar.SetDamageStrength(MiriamPortal.Stats.Strength.Final * Core.Logic.Penitent.Stats.DamageMultiplier.Final * 0.2f)`
  and then `Pillar.SummonAreas(position, direction, orientation)`. The native area coroutine
  snapshots `totalAreas` and `distanceBetweenAreas`, places the first point from `offset`, uses
  `seconds` as its duration and the animation curve to decide each spawn. The pool is created
  earlier from `poolSize`; this slice does not write `poolSize`, the curve, area prefabs,
  collision settings, `offset`, or the separate native `0.2f` area strength factor.
- The production placement adapter is a Harmony prefix/finalizer on
  `PrayerMiriam.CalculateTargetPosition`. Its prefix writes only supplied offsets through the
  runtime host and its finalizer restores the captured placement fields before returning, even
  when the native method throws. The gateway itself runs no Unity position calculation; tests
  use a fake host and model the native formula.
- The production generated-owner adapters are a prefix on
  `MiriamPortalPrayerAttack.CreateHit` (strength and factor publication) and a prefix on
  `MiriamPortalPrayerBehaviour.CheckAndSpawnLandingVfx` (strength, area count, duration and
  spacing publication). They never suppress the native methods. A transpiler on `CreateHit`
  replaces only the `ldc.r4 0.5` literal with the port's factor resolver. Harmony, Unity and the
  real native hit/area coroutine are not executed by the automated tests.

The typed JSON section is owned only by native PR201. `verticalOffset` and `horizontalOffset`
are nullable finite signed numbers; `portalBaseStrength`, `portalDamageFactor`,
`areaSummonDuration` and `areaSummonSpacing` are nullable finite non-negative numbers;
`areaSummonCount` is a nullable non-negative whole number. Omission or `null` keeps the captured
native input, and explicit zero is supplied. The portal strength write changes only that live
portal's `Stats.Strength` base; native `Final` calculation and the shared Penitent
`DamageMultiplier.Final` remain in the formula. No global `DamageMultiplier` or
`PrayerStrengthMultiplier` is written. Publication captures nothing until a native PR201
placement/hit/area read reaches a live target or generated portal. The port keeps one original
record per generated portal identity, so multiple live portals are independent. The existing
`unequipPortalDisposalEnabled` bool remains ticket #162's independent `OnUpdate` gate; these
numeric hooks do not modify `OnUpdate` or `OnRemoveEffect` disposal.

### Local PR201 probe

Use the same Release deployment, `ModLog`, local-only uncommitted probe, and no-hot-reload rules
as the PR04 checks above. Example probe document:

```json
{
  "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.InventoryItemStatsPatch, StatsFramework",
  "name": "local_pr201_portal_probe",
  "activeType": "Manually",
  "statsPatches": [
    {
      "itemId": "PR201",
      "runtimeTuning": {
        "pr201": {
          "verticalOffset": -1.5,
          "horizontalOffset": 3,
          "portalBaseStrength": 320,
          "portalDamageFactor": 0.75,
          "areaSummonCount": 18,
          "areaSummonDuration": 1.5,
          "areaSummonSpacing": 0.75
        }
      }
    }
  ]
}
```

Keep a save where PR201 (Cantiña of the Blue Rose) is owned and can be equipped. Register,
activate, and deactivate with `statspatch activate local_pr201_portal_probe` and
`statspatch deactivate local_pr201_portal_probe` in a level. Create separate local probes for
omitted, partial, zero, negative, nonfinite and wrong-type variants; competing active claims
for PR201 are diagnosed conflicts, not stacked overrides. Never commit or ship a probe. If a
field cannot be inspected or separated visually, record that row as not exercised rather than
inferring a live result from the automated tests.

### N1. Omitted, partial and explicit-zero inputs

1. Activate probes with no `runtimeTuning`, with `pr201` absent, with `pr201: {}` and with only
   `unequipPortalDisposalEnabled` present. Cast PR201 and observe the portal position, hit,
   landing areas and disposal: all must match the unpatched baseline. Confirm no PR201 numeric
   diagnostic is logged and no numeric host read or write is attributed to PR201.
2. Use a partial probe such as `portalBaseStrength: 320` alone. Confirm only the supplied input
   changes while placement offsets, damage factor, area count/duration/spacing and the #162
   disposal behavior remain native. Confirm the JSON round-trip keeps omitted members omitted.
3. Restart with explicit numeric zeros (for example `horizontalOffset: 0`,
   `portalDamageFactor: 0`, `areaSummonCount: 0`, `areaSummonDuration: 0`,
   `areaSummonSpacing: 0`). Confirm each is accepted as supplied rather than treated as
   omission. Observe and record the resulting placement/hit/area behavior; do not assume an
   unobserved game outcome from the port tests.

### N2. Placement offsets are transient and follow native facing

1. Activate a probe with distinct signed `verticalOffset` and `horizontalOffset` values. Cast
   PR201 facing right and then facing left. Under a debugger or equivalent observer, compare
   the spawned portal position with the native formula: the vertical component follows the
   supplied vertical offset and the horizontal component is `Penitent.x - suppliedHorizontalOffset`
   when facing right and `Penitent.x + suppliedHorizontalOffset` otherwise. Record actual
   coordinates rather than only the portal's visible location.
2. Inspect `PrayerMiriam.vOffset` and `PrayerMiriam.hOffest` immediately after
   `CalculateTargetPosition` returns (and during idle/another Prayer's cast). They must hold
   their captured originals, never the projected values. If a natural exception path is
   observable, confirm the finalizer still restores the originals before reporting the failure.
3. Deactivate the probe in the level and cast/reuse PR201 again. Confirm the original placement
   offsets return. Repeat activation/deactivation and confirm no drift or stacking.

### N3. Raw portal hit uses strength, the shared Penitent multiplier and the factor

1. With the example probe active, cast PR201 and let the portal attack an enemy. Using a raw
   hit/damage observer (or an equivalent debugger breakpoint before enemy defenses), confirm
   the portal hit's `DamageAmount` follows
   `effectivePortalStrengthFinal * Penitent.Stats.DamageMultiplier.Final * effectiveDamageFactor`.
   With native portal base `200` and omitted factor, the expected raw hit is
   `200 * Penitent.Stats.DamageMultiplier.Final * 0.5`. Record the observed portal Strength
   `Final`, Penitent multiplier and factor rather than inferring them from enemy health loss.
2. Repeat with `portalBaseStrength` alone and with `portalDamageFactor` alone. Confirm the
   supplied value replaces only its own term, omitted values stay native, and a zero factor
   produces a zero raw portal hit without suppressing the hit object. Inspect the hit's damage
   type/element and target: `OptionalStunt`, `Normal`, the attacking portal entity and native
   targeting must remain unchanged. No new damage type or damage-type JSON input is present.
3. During and after the hit, inspect `Penitent.Stats.DamageMultiplier.Final` and any
   `PrayerStrengthMultiplier` attribute. Neither may be rewritten by this slice. Other Prayer
   damage and ordinary sword/ability hits must retain their baseline values. Confirm a later
   native portal read uses the publication once, with no additive or repeated multiplier.

### N4. Area count, duration and spacing drive native area summoning

1. With the example probe active, cast PR201 and let the portal reach its native landing
   condition. Observe the summoned areas/landing effects over time. Compare the emitted count,
   total active time and spacing between successive points with the native probe baseline.
   Under static source, the native coroutine uses `totalAreas`, `seconds` and
   `distanceBetweenAreas` directly; record the observed values/timing and any deviation.
2. Repeat with each area input supplied alone and with explicit zero for count/duration/spacing.
   Confirm supplied values are not treated as omitted and cannot be inferred from the area VFX
   count alone if effects are pooled or visually overlap; mark a timing row not exercised when
   it cannot be isolated.
3. Confirm the native area strength formula still uses the portal's `Final` portal Strength and
   the shared Penitent multiplier multiplied by the native `0.2f` factor, while any supplied
   `portalDamageFactor` applies only to the direct portal hit. Confirm the animation curve,
   pool size, area prefab, collision settings and `offset` remain native. In-flight area timing
   after release is not assumed restored by this document; record it explicitly as PENDING
   until observed.

### N5. Multiple generated portals and other-Prayer isolation

1. If ordinary play can leave more than one live PR201-generated portal at once (for example
   across a natural target transition or separate prayer instances), identify each portal
   separately and confirm each receives the supplied inputs, captures its own baseline and
   restores independently. If normal play never exposes multiple live portals, record this row
   as not exercised and rely only on the automated fake-owner multiplicity evidence.
2. With the PR201 probe active, cast PR04, PR07, PR08, PR09, PR12, PR14, PR202 and other
   Prayers normally available in the save. Confirm their native behavior and existing runtime
   tuning are unchanged and that no PR201 diagnostic or generated-owner count is attributed to
   them. With only another Prayer's probe active, PR201 position, hit, area timing and disposal
   must match vanilla.

### N6. Capture/restore, release and idempotence

1. Activate the probe before casting PR201, then cast. Confirm publication itself did not write
   an already-existing generated portal eagerly; the supplied portal/area inputs reach the
   portal at its next native hit/area read, and placement offsets are visible only during the
   position calculation. Repeat apply with the same active probe: no duplicate write,
   diagnostic or compounded factor is observed.
2. With a live portal still active, run `statspatch deactivate local_pr201_portal_probe`.
   Inspect that the publication is gone and the captured dirty portal Strength base and area
   fields are restored where the live object is reachable. Strength/factor effects already
   consumed by an earlier hit or area spawn cannot be visually undone; do not claim that a past
   hit amount or in-flight area coroutine was reversed unless directly observed. Repeat
   activate/deactivate and confirm later native reads again use the supplied inputs once.
3. Change level/save reload with the probe active and then deactivate. Confirm newly created
   portals capture their own pre-write originals and a live-portal release never copies one
   portal's original onto another.

### N7. Lost owner, lost target and recreated ownership are runtime-pending

Do not manufacture this condition by editing saves or runtime configuration. If a natural
level transition, native portal disposal/replacement, or debugger-aided ordinary-play
observation shows a captured portal destroyed or unreachable, or a PR201 placement target lost
while offsets are being projected, trigger release or the next relevant native read. Expect a
diagnostic naming `PR201`, `portal placement offsets, base strength, damage factor and
area-summon inputs`, the lost owner/target, and `runtime result is pending.` The publication
must be gone, still-live owners must have their captured dirty inputs restored, and no write to
a destroyed/replaced owner may be claimed as restoration. If a recreated Prayer target appears,
record whether the old portal was disposed and whether the new portal captured its own
original; keep any earlier pending record visible. If this cannot be observed live, record
`PENDING`; automated fake-host tests cover only the branches.

### N8. Wrong owner, unknown field and structurally invalid values are diagnosed without writes

Use locally modified probes and stop the game between variants. Confirm the log names the item,
field and reason, no PR201 numeric publication occurs, native behavior remains vanilla, and
unrelated generic Values changes on that entry still apply.

1. Mismatch: target `PR09` (or another native Prayer) with a `pr201` numeric section. Expect
   `Rejecting Prayer runtime tuning on PR09 ... declares the PR201 portal placement offsets,
   base strength, damage factor and area-summon inputs ... owned only by native Prayer PR201
   ... native Prayer ids are never remapped.` PR201 itself remains vanilla.
2. Non-Prayer: target an item such as `RB01` with the same section. Expect
   `... runtime tuning is valid only on a native Prayer.`
3. Unknown field: add `"damageType": "Normal"` or another untyped member inside `pr201`.
   Expect an `unsupported PR201 runtime tuning field(s)` diagnostic naming it and `never
   remapped`; the framework must not expose, alias or accept a native damage-type field.
4. Invalid typed values: use a nonfinite offset or portal number, a negative
   `portalBaseStrength`/`portalDamageFactor`/`areaSummonDuration`/`areaSummonSpacing`, and a
   negative or non-whole `areaSummonCount` (as accepted by the reader). Expect the usual
   rejection diagnostic naming the field and its finite/non-negative/whole rule; no host read
   or write occurs. Confirm negative signed offsets are accepted as valid rather than rejected.

### N9. #162 disposal gate remains independent

1. With a numeric-only PR201 probe active (no `unequipPortalDisposalEnabled`), cast PR201 and
   unequip it. Vanilla `OnUpdate` disposal must still occur; numeric tuning does not suppress
   unequipping disposal. Normal recast removal and `OnRemoveEffect` disposal must remain native.
2. Run the G1/G3/G6 checks for #162 while numeric inputs are omitted and, separately, with the
   local bool probe. Its `false` outcome and per-ID isolation are owned by #162 and must be
   unchanged by these numeric hooks. Deactivate the numeric probe and confirm disposal and
   placement/hit/area behavior return to vanilla.

## PR08 generated shield-system inputs and shield-child Strength (tickets #163/#164)

### Static evidence and scope

Static evidence from the decompiled game source and exported prefab (read outside this
repository, not executable evidence):

- PR08's `PrayerShieldEffect` creates and removes shield instances through its shield Prayer's
  native `InstantiateShield` / `DisposeShield` path. The generated owners are
  `PenitentShieldSystem` instances outside the item's own effect components.
- `PenitentShieldSystem` declares the public inputs `Radious` (default `2`), `Frequency`
  (default `2` with inspector `[Range(0.1f, 5f)]`), `FollowSpeed` (default `3`), and
  `deployTime` (default `5`). The exported PR08 prefab carries its own serialized values.
  `OnObjectReuse` calls `DeployShields(deployTime)`, which configures the shield's
  `CircularMovingObjects` and starts deployment toward `Radious`; `LateUpdate` follows the
  player using `Time.deltaTime * FollowSpeed`. No other read of these four inputs was found.
- The system's `CircularMovingObjects.ObjectList` is the ordered native child list. Its two
  generated `PenitentShield` children each have their own public `Strength`; the exported
  PR08 prefab value is `18` for both. `PenitentShield.Attack(Hit)` reads that child's
  `Strength` into `weapondHit.DamageAmount = Strength * PrayerStrengthMultiplier.Final`.
  No other read of child `Strength` was found, so a new value cannot affect a hit that
  already read it.
- Ticket #163's four system inputs do not write child `Strength`. Ticket #164 adds only the
  ordered two-slot child override below: the port captures each observed live system and
  both original child references and strengths before any write, then each child's own
  non-omitted value is written only immediately before that still-captured live child's
  native `Attack` read. Release removes the publication first and restores each dirty,
  still-live originally captured child independently; it never writes a replacement or
  resurrects a destroyed/missing child. A missing or replaced managed child is diagnosed as
  runtime-pending while a live sibling can still receive or restore its own value. Multiple
  systems are isolated by system and child reference identity. System-only tuning neither
  writes nor diagnoses children.
- The production hooks are `PenitentShieldSystem_OnObjectReuse_PR08GeneratedOwner_Patch`
  (prefix before native `OnObjectReuse`, synchronizing only the four system inputs),
  `PenitentShieldSystem_LateUpdate_PR08GeneratedOwner_Patch` (prefix before native
  `LateUpdate`, synchronizing `FollowSpeed` only), and the #164
  `PenitentShield_Attack_PR08GeneratedOwner_Patch` (prefix before native
  `PenitentShield.Attack`, resolving the attacking child by identity to its captured system
  and slot and synchronizing only that slot's Strength). All are void, never suppress the
  native method, and do nothing without a published native-PR08 binding and applicable
  managed input. Unit tests fake the host and call the port directly; metadata checks only
  inspect the added hook's shape. Automated tests neither execute these Harmony prefixes
  nor create real shield systems in Unity. All live rows below remain `PENDING`.

The typed JSON section is owned only by native PR08. `radius` maps to `Radious`; the other
system keys are `frequency`, `followSpeed`, and `deployTime`, each a nullable finite,
non-negative number. `shieldStrength` is an optional ordered array of exactly two slots,
`[first, second]`, corresponding to the two children in native order. Each slot is a finite,
non-negative number or `null`; omitting the key or a null slot leaves that native child
untouched, and an explicit zero is a supplied value. Wrong shapes (scalar, string, object,
wrong length, or non-number slots), negative/non-finite slots, unknown fields and declarations
on another Prayer or non-Prayer produce concrete diagnostics and reject publication of the
whole section; unknown names are never aliased or remapped. The framework intentionally
adds no balance upper bound. No tuning value is written at activation: capture and
publication do not mutate an existing generated system or child. System inputs affect only
native reads on PR08-created generated owners observed through the production hooks; child
Strength affects only each captured live child's next native Attack read. An update waits
for that child's next hit and the previous effective value remains until then or until
release.

### Local PR08 probe

Use the same Release deployment, `ModLog`, local-only uncommitted probe, and no-hot-reload
rules as the PR04 checks above. Example probe document:

```json
{
  "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.InventoryItemStatsPatch, StatsFramework",
  "name": "local_pr08_shield_probe",
  "activeType": "Manually",
  "statsPatches": [
    {
      "itemId": "PR08",
      "runtimeTuning": {
        "pr08": {
          "radius": 3.5,
          "frequency": 1.4,
          "followSpeed": 9,
          "deployTime": 0.75,
          "shieldStrength": [24, 42]
        }
      }
    }
  ]
}
```

Keep a save where PR08 is owned and can be equipped. Register, activate, and deactivate with
`statspatch activate local_pr08_shield_probe` and
`statspatch deactivate local_pr08_shield_probe` in a level. Create separate local probes for
omitted, partial, zero, and invalid variants; competing active claims for PR08 are
diagnosed conflicts, not stacked inputs. Never commit or ship a probe. Visual observations
alone may not isolate every field; when instrumentation is unavailable, record that row as
not exercised instead of inferring a live result from the unit tests. In this full probe
the first native child is assigned `24` and the second `42`; adjust only the probe in a
separate restart or supported re-application, never by editing a save, prefab, or runtime
state directly.

### P1. Omitted section and individual omitted keys remain native

1. Activate a probe with no `runtimeTuning`, one with `pr08` absent, one with
   `pr08: {}` (or null members), and separately a partial probe such as `radius: 3.5` alone.
2. Cast PR08 under the same conditions and observe deployment, orbit radius, orbit frequency,
   follow responsiveness, and shield Strength relative to an unpatched baseline.
3. Confirm no runtime diagnostic is logged. For partial tuning, only the supplied input may
   differ; every omitted input keeps its captured native value, including each omitted or
   null shield-Strength slot. With no supplied input no binding is published and no generated
   owner is read or written.

### P2. Activation publishes only; values reach the next native deploy or frame read

1. Activate the full probe while PR08 is not currently casting, then cast PR08. The main
   thread must remain responsive and activation itself must not immediately mutate an
   existing generated shield. Observe the newly spawned native PR08 shield owner(s).
2. If an observer/debugger is available, inspect a captured `PenitentShieldSystem` before its
   first hooked read: its originals must remain intact, and after native `OnObjectReuse`
   reads it, the four inputs should be `3.5 / 1.4 / 9 / 0.75`. Otherwise record only visible
   differences in deployment time, orbit radius, orbit frequency, and follow response.
   If neither child has yet executed a native Attack, both captured Strengths must still be
   their original values and no eager Strength write should be visible. Confirm each child's
   own first Attack read through P11 below; do not expect Strength to change at deploy.
3. Change only `followSpeed` in a later probe (after activation) and inspect/observe that the
   changed value reaches the live owner on the next native frame read. Changes to `radius`,
   `frequency`, or `deployTime` are expected from static source to wait for the next native
   deploy rather than rewriting an in-flight deployment. Record the actual observed timing
   and do not generalize beyond it.

### P3. Explicit zero and exact-original system values

1. Restart with a local probe containing `deployTime: 0` or `followSpeed: 0` (numeric zero,
   not null or omitted). Activate and cast PR08. Observe what the shield actually does and
   compare with the omitted probe; confirm zero is accepted without an omission diagnostic.
2. In a separate probe, supply a value equal to the captured native input (for example the
   observed native radius) alongside one visibly different input. Confirm no behavior change
   is attributed to the equal input and deactivation restores the observed native baseline.

### P4. Multiple live owners remain independent by identity

1. Use gameplay that naturally leaves more than one live generated PR08 shield system at
   once (for example multiple casts/instances if the current game state permits them). If the
   game never presents simultaneous owners in normal play, record this row as not exercised
   and rely only on the automated fake-host evidence for multiplicity.
2. With the probe active and, if available, debugger/instrumentation identifying each
   instance separately, confirm each live owner shows the supplied inputs, each returns to
   its own captured original on release, and one owner's value is never copied onto another.
   Record whether pooled reuse is observable across casts; do not claim observed pooling if
   it could not be distinguished.

### P5. Deactivate restores still-reachable owners and stops future injection

1. With the full probe active and PR08 cast, confirm the override effects are present and
   trigger `statspatch deactivate local_pr08_shield_probe` while shield owner(s) still exist.
2. Using behavior and, where possible, field inspection, confirm the still-live owner's dirty
   captured inputs return to the native baseline (for follow speed this is expected on the
   next native frame path). Radius/frequency/deploy time may already have been consumed by
   the earlier deploy; do not claim a visible restoration you could not observe. Confirm the
   publication is removed and no further override is injected.
3. Cast PR08 again after deactivation: new native deploy/read behavior must match vanilla.
   Unrelated Prayer behavior must remain untouched throughout. For the full probe, use P15
   to observe child Strength: only dirty live captured children restore their own originals
   on release, and a child that never had a different effective Strength was not written.

### P6. Isolation across Prayers and the zero-patch path

1. Cast PR08 with no probe active and with only a non-PR08 runtime probe active: observe
   vanilla shield behavior and no PR08 diagnostic.
2. With the PR08 probe active, cast other Prayers that generate unrelated objects and use
   their normal effects. Confirm no diagnostic or generated-owner count associates those
   objects with PR08, and no behavior there changes. Generic Values patches on the same or
   other items must continue to work.

### P7. Revert/reapply idempotence and target recreation

1. Activate and deactivate the probe repeatedly without changing the level. Each active
   period behaves once as above; each release restores the live original once. No duplicate
   diagnostics, doubled values, or lingering override appears.
2. Change level or reload while active. The normal item pass re-establishes PR08 ownership
   on any recreated Prayer target; cast and confirm the supplied inputs again, with newly
   created shield owners and both child references/strengths captured from their own
   pre-write originals. If an older shield owner is lost during the transition, record the
   pending diagnostic below rather than expecting restoration across the level boundary.
3. Activate two local PR08 probes; only the first active claimant may publish and the
   conflict is logged. Deactivate the winner, then confirm the remaining active probe can
   publish cleanly.

### P8. Wrong owner, unknown field, and invalid values are diagnosed without writes

Use locally modified probes, stopping the game between variants. Confirm the log names the
item and reason, no PR08 binding publishes, generated shields stay vanilla, and unrelated
generic changes on that entry still apply.

1. Mismatch: target `PR09` (or another native Prayer) with a `pr08` section. Expect
   `Rejecting Prayer runtime tuning on PR09 ... declares the PR08 shield-system radius,
   frequency, follow speed and deploy time, and generated shield-child Strength values in
   native child order tuning owned only by native Prayer PR08 ... native Prayer ids are never
   remapped.` The same ownership rule covers a `pr08` section containing only `shieldStrength`.
2. Non-Prayer: target an item such as `RB01` with the same section. Expect
   `... runtime tuning is valid only on a native Prayer.`
3. Unknown field: include an untyped system member such as `strength: 18` inside `pr08` and
   keep all supported required inputs null or omitted. Expect an `unsupported PR08 runtime
   tuning field(s)` diagnostic naming it and `never remapped`; it must not act as an alias,
   omission, or Strength override. The #164 typed field and its own rejection matrix are P10.
4. Invalid typed value: use a negative number such as `radius: -1` (and any nonfinite JSON
   value the reader accepts). Expect a diagnostic naming the PR08 state/field and a finite,
   non-negative requirement; no host read or write occurs. Invalid `shieldStrength` slots
   are covered separately in P10.

### P9. Destroyed, replaced, or unreachable owner is runtime-pending

Do not manufacture this by editing save data. If a natural transition or debugger-aided
inspection during ordinary play can show a captured generated owner destroyed or unreachable
before release, deactivate or let the next relevant native hook observe it. Expect a
   diagnostic naming `PR08`, `shield-system radius, frequency, follow speed and deploy time,
   and generated shield-child Strength values in native child order`, the lost owner, and
   `runtime result is pending.` Any still-live owner must be restored to its captured dirty
   inputs, while the overall release/result is reported as pending, never as full restoration.
   The publication must be gone and future casts must not receive new injections. If one
   lost owner occurs while another remains live or a replacement is later captured, record
   the live owner's observed behavior and note that the earlier pending record remains. A
   lost individual child of a still-live managed system is P16. If this cannot be observed
   in live play, record `PENDING`; fake-host tests cover the branch only.

### P10. Typed shieldStrength shape, slots, ownership, and unknown fields

All #164 live rows P10-P17 are **PENDING**. Use a separate local-only uncommitted probe and a
clean restart (or supported non-hot-reload reload) for each variant. Confirm rejection logs
name the item and reason, no PR08 binding publishes, no generated shield child is written,
and unrelated generic patches on the same entry still behave normally. Do not paste a
changed document over a live binding or claim automatic reload.

1. Accepted shapes are an omitted key, `null`, and an array of exactly two numeric-or-null
   slots. Probe `[24,42]`, `[null,30]`, `[24,null]`, `[0,30]`, and `[null,null]` separately.
   Expect no shape rejection for any of these; their live effects are P11, P12, and P15.
2. Wrong shapes: probe scalar `18`, a string, an object such as
   `{"first":24,"second":42}`, one-element `[24]`, three-element `[24,42,30]`,
   non-number elements such as `["24",42]` or `[false,42]`, and an array in an object/string
   slot. Expect a diagnostic naming `PR08`, the state, `field shieldStrength`, and that it
   `must be a JSON array of exactly two slots [first,second] in native shield-child order;
   each slot must be a number or null`. No partial slot or the rest of the section publishes.
3. Invalid numeric slots: probe `[-1,42]`, `[24,-1]`, and non-finite literals only if the
   JSON reader accepts them. Expect a diagnostic naming `shieldStrength[0]` or
   `shieldStrength[1]`, the offending value, and `must be a finite, non-negative number`.
   Reject the whole publication even if the sibling slot and system inputs are valid.
   Explicit `0` must not produce this diagnostic; it is a supplied value handled in P12.
4. Wrong owner: put the same `pr08` section with `shieldStrength: [24,42]` on `PR09` (or
   another native Prayer). Expect the ownership diagnostic naming the PR08 shield-system
   and generated shield-child Strength state, `owned only by native Prayer PR08`, and
   `native Prayer ids are never remapped`. On a non-Prayer item expect `runtime tuning is
   valid only on a native Prayer`. Neither a wrong prayer nor a non-prayer may read or write
   generated shield children.
5. Unknown fields: inside a PR08 `pr08` section, separately probe `shieldStrengths: [24,30]`,
   `strength: 24`, `first: 24`, `second: 42`, and an unrelated name. Expect `unsupported
   PR08 runtime tuning field(s)` naming the supplied field(s) and `unknown fields are never
   remapped.` They must not act as aliases, omission, system inputs, or child Strength.

### P11. Each child receives its own Strength at its next native Attack

1. Record an unpatched PR08 baseline first: where an observer/debugger can identify native
   child index 0 and 1 and inspect the child plus the `Hit` passed to `Attack`, record each
   original `Strength` (exported prefab value `18`) and raw `DamageAmount`. Do not edit the
   prefab, save, or child field to create the baseline.
2. Restart with the full probe `[24,42]` active and cast PR08. Before either child attacks,
   inspect both captured children in `CircularMovingObjects.ObjectList` order. Both must
   still have their original Strength and no eager deploy-time write; the four system inputs
   follow P2 independently.
3. Trigger or wait for a native Attack from child 0 only. Immediately before/after that
   `Attack` reads Strength, child 0 should be `24` and its resulting raw `DamageAmount`
   should be `24 * PrayerStrengthMultiplier.Final`; child 1 must still be its original
   Strength because its own Attack has not occurred. A repeated child-0 hit keeps `24` and
   still does not write child 1.
4. Let child 1 execute its first Attack. It should become `42` immediately before its
   native read, with raw `DamageAmount = 42 * PrayerStrengthMultiplier.Final`; child 0 stays
   `24`. Repeat with a fresh cast and child 1 attacking first to confirm the second child is
   not dependent on the first child's hit.
5. Confirm the multiplier itself is unchanged from the baseline. If native child identity,
   entry/exit Strength, or raw `DamageAmount` cannot be isolated, record that row as not
   exercised/PENDING rather than inferring per-child delivery from on-screen damage alone.

### P12. Partial slots, explicit zero, and exact-original child values

1. With `[null,30]`, let each child attack repeatedly. Child 0 must remain at its own
   original Strength and never be written or restored as dirty; child 1 should receive `30`
   on its first Attack. Repeat with `[24,null]` to confirm the first slot is independent.
2. With `[0,30]`, confirm zero is accepted without a shape, negative-value, or omission
   diagnostic. On child 0's next Attack its Strength should be `0` and raw damage should be
   `0 * PrayerStrengthMultiplier.Final` (`0` for a finite multiplier); child 1 independently
   receives `30`. Confirm the pre-Attack value was not eagerly zeroed at deploy.
3. With `[18,30]` (or using the actually observed original Strength in slot 0), the first
   child already equals its original and must not be dirty or written; only child 1 receives
   `30` and restores to its original `18` on release. If a write/restore observer is
   unavailable, do not claim the no-write branch from equal values alone.
4. With `[null,null]` or `shieldStrength: null` and no other tuning, a binding with no
   effective input need not publish; both children remain native. With system inputs also
   supplied, P17's system-only child behavior applies.

### P13. Repeat, update, release, and reapply are idempotent; updates wait for next hits

1. With the full probe active and both children already at `[24,42]`, repeat their native
   Attacks and repeat the normal activation request for the same values. Values must stay
   per-child `24`/`42` with no doubling, cross-slot copying, or additional effective layer.
2. Only if an approved local-only harness exists that republishes changed
   `runtimeTuning.pr08.shieldStrength` through the normal apply/acquire path without release:
   after both children have hit, publish `[30,35]`. Child 0 must retain `24` until its own
   next Attack, then use `30`; child 1 must retain `42` until its own next Attack, then use
   `35`. Before hit, changing the desired input must not eagerly write either child. Do not
   use hot reload or direct field mutation to simulate this. If no such supported path can
   be exercised, record this update-timing row as not exercised/PENDING; automated fake-host
   tests cover it only.
3. Deactivate while the binding is active, then repeat deactivation. Observe one clean
   restore of each dirty live child to its own original, no duplicate pending diagnostic,
   and no subsequent Attack receiving an injected Strength. Activate again and cast anew:
   freshly generated systems and both children are captured from their new pre-write
   originals, then receive `24`/`42` again on their own next hits. A normal lifecycle
   revert/reapply may be used instead of the explicit command if it is the supported path.

### P14. Multiple generated shield systems keep identity and restore isolation

1. If ordinary play can naturally leave two or more generated PR08 `PenitentShieldSystem`
   instances alive together, activate the full probe and use an observer to record each
   system reference and its two ordered child references before their first hits. If normal
   play cannot present simultaneous owners, record multiplicity as not exercised/PENDING and
   rely only on the fake-host tests.
2. With multiple live systems, trigger child 0 in only the first system. Only that captured
   child should receive its slot value `24`; every child of the second system must keep its
   own original until that particular child's next Attack. Then let the second system's
   children hit and confirm each independently reaches `24`/`42`; neither system's values
   are copied by array position from the other.
3. Deactivate while both systems remain live. Each dirty captured child must restore to its
   own original independently; one lost system or child must not prevent the other system's
   live children from restoring (P16). The public JSON publishes one desired tuple to all
   active PR08 systems, so do not claim different configured tuples per live instance from
   this probe; distinct original/value isolation is covered by fake-host tests.

### P15. Deactivate/revert restores dirty live children and stops future injection

1. Start a fresh full-probe cast. Let only child 0 hit, verifying it reached `24` while
   child 1 is still at its original. Deactivate (or perform the normal lifecycle revert)
   while both children remain alive. Child 0 must return to its captured original on that
   child; child 1 was never changed, so it must not be written as dirty or restored as a
   different value. Trigger later Attacks from both: neither may receive the old override.
2. Repeat with both children hit, reaching `24` and `42`, then release while both are live.
   Restore each to its own original independently (the release performs restoration; it
   must not wait for a future Attack). Confirm the publication is absent and future casts
   with no probe behave like the unpatched baseline.
3. Reapply the probe and verify the new live system/child captures before writes, its next
   hit delivery, and restoration again. If field inspection or native write observation is
   unavailable, record only observable behavior and leave unverified restoration as PENDING.

### P16. Missing, destroyed, or replaced managed child: concrete pending, no resurrection

1. Use only natural gameplay transitions or debugger-aided observation; never edit a save,
   destroy/replace a child by artificial runtime mutation, or recreate one to force this
   row. With a valid supplied `shieldStrength` (the full probe), a managed child that is
   already absent at first capture, disappears or is replaced while active, or is found
   lost on release must produce the concrete pending diagnostic on the next eligible hit or
   on release. A report already made while active must not be duplicated as a second
   diagnostic on release, but the release result is still pending.
2. For a lost first slot expect a diagnostic naming `PR08`, the complete state
   `shield-system radius, frequency, follow speed and deploy time, and generated shield-child
   Strength values in native child order`, then `generated shield child 0 (first native
   child) is missing, destroyed, or replaced; its original Strength cannot be restored on
   that child, and no replacement is written or resurrected; runtime result is pending.`
   For the second slot expect the same with `child 1 (second native child)`. If both slots
   are lost, each concrete slot diagnostic is reported once.
3. The lost child is never written to the supplied Strength and never restored, revived,
   rebound by array position, or recreated. A replacement is a different reference: leave
   its naturally created Strength untouched; it must not receive `24`/`42` and must not be
   restored to the old child's original. Confirm live sibling child 1 still receives `42`
   at its next hit and returns to its own original on release when child 0 is lost (reverse
   for child 1 loss). The overall result stays pending, never a full-restore claim.
4. If no natural disappearance/replacement can be observed live, record P16 as `PENDING`.
   Fake-host tests exercise the missing/replaced branches but are not live evidence.

### P17. System-only tuning never manages children; no other PR08 system field is added

1. Activate a probe with only the four system inputs (no `shieldStrength`) and cast PR08.
   Even though the system inputs change at their native reads, both children's Strength
   must remain their own originals through repeated Attacks and through release; no child
   Strength write, restore, or missing-child diagnostic may occur. If a natural child loss
   happens under this system-only probe, it must not produce the P16 Strength diagnostic.
2. Repeat the wrong-owner and unknown-field checks for any proposed extra PR08 system member
   inside `pr08` (for example a damage or multiplier name). It is unsupported, diagnosed,
   and never remapped; `PrayerStrengthMultiplier`, the native Attack formula, and unrelated
   Prayers are not new PR08 system fields. This slice exposes only the four existing system
   inputs plus the typed two-slot `shieldStrength` above.

## PR101 generated guardian inputs (ticket #166)

### Static evidence and scope

Static evidence from the decompiled game source and exported prefab (read outside this
repository, not executable evidence):

- PR101 is Aubade of the Nameless Guardian. Its `PrayerGhostGuardian` effect calls
  `InstantiateGuardian()` on apply and `DisposeGuardian()` on remove. `InstantiateGuardian`
  creates `GhostGuardianInstantiation = Object.Instantiate(GhostGuardianPrefab, ...)` once per
  effect and, on a later cast, re-activates and repositions that same GameObject;
  `DisposeGuardian` sets the guardian behaviour's `VanishFlag`, which deactivates the
  guardian GameObject instead of destroying it. A recreated Prayer or effect therefore creates
  a new guardian instance, while an ordinary re-cast reuses the deactivated one.
- The exported `GuardianPrayer.prefab` serializes the guardian entity's `StrengthBase: 180`,
  the behaviour's `ActionCooldown: 0.7`, `AttackDistance: 2`, and follow-distance bounds
  (native defaults `2` and `5`). Read the live values before relying on them.
- `GuardianPrayerAttack.OnStart` calls `CreateHit()` once when the guardian starts:
  `guardianHit = new Hit { DamageAmount = EntityOwner.Stats.Strength.Final *
  Core.Logic.Penitent.Stats.DamageMultiplier.Final, AttackingEntity = EntityOwner.gameObject,
  DamageElement = DamageElement.Normal, DamageType = DamageType.Heavy,
  DestroysProjectiles = true, HitSoundId = HitSound }`. `CurrentWeaponAttack()` then passes
  that stored hit to `GuardianPrayerWeapon.Attack(guardianHit)`. `PrayerStrengthMultiplier` is
  not part of this formula. The shared Penitent `DamageMultiplier.Final` stays native-owned:
  this slice neither exposes it in JSON nor reads or writes it.
- `GuardianPrayerBehaviour.Update` advances `_currentActionCooldown` by `Time.deltaTime` and
  resets it when an attack or guard action runs; `ConsumeActionCooldown => _currentActionCooldown
  >= ActionCooldown` gates `OnAttack` and `OnShieldCast`. `GuardianPrayerAttackState.OnStateEnter`
  calls `ForwardMovement`, which reads `Behaviour.AttackDistance` and sends the result through
  the native `GetActionDirection` maximum-displacement clamp. `GuardianPrayerFollowState.LateUpdate`
  calls `FollowMaster` and `LookAtMaster`, reading `FollowSpeed` and
  `GetFollowSpeedFactor = Clamp01((GetMasterDistance - FollowDistance.x) /
  (FollowDistance.y - FollowDistance.x))`. The native factor divides by `max - min`, so a
  non-positive width is not a valid tuning result.
- The production hooks are `PrayerGhostGuardian_InstantiateGuardian_PR101GeneratedOwner_Patch`
  (postfix after native `InstantiateGuardian`, synchronizing all five inputs before the
  guardian's `Start`/`CreateHit`), `GuardianPrayerBehaviour_Update_PR101GeneratedOwner_Patch`
  (prefix before native `Update`, `actionCooldown` only),
  `GuardianPrayerFollowState_LateUpdate_PR101GeneratedOwner_Patch` (prefix before native
  `LateUpdate`, the two follow-distance inputs only),
  `GuardianPrayerAttackState_OnStateEnter_PR101GeneratedOwner_Patch` (prefix before native
  `OnStateEnter`, `attackDistance` only) and `GuardianPrayerAttack_OnStart_PR101GeneratedOwner_Patch`
  (prefix before native `OnStart`, base strength only). They call the port's generated-owner
  synchronization and never suppress the native method. With no active native-PR101 binding,
  or for a guardian not owned by the published PR101 target, they perform no host read, write,
  or diagnostic. Unit tests fake the host and call the port directly; they neither execute
  these Harmony hooks nor spawn a real guardian in Unity. The hooks add no attacks, targets,
  or projectiles; only the guardian's own native AI, animation, weapon and hit path emit them.

The typed JSON section is owned only by native PR101. The keys are `baseStrength`,
`actionCooldown`, `attackDistance`, `followDistanceMin` and `followDistanceMax`. Each is a
nullable finite, non-negative number. Omission or `null` keeps the captured native input; an
explicit zero is supplied and overrides the native value. The framework intentionally adds no
balance upper bound. The follow bounds must compose a strictly positive interval: when both
are supplied, `followDistanceMin` must be smaller than `followDistanceMax` or the section is
rejected at acquisition; a single supplied bound is allowed and composes with the captured
native counterpart; if the composed width is non-positive at synchronization, the follow
bounds remain at their captured originals and one diagnostic per captured instance is logged.
No tuning value is written at activation: this section affects only native PR101-created
guardians observed through the production hooks.

### Local PR101 probe

Use the same Release deployment, `ModLog`, local-only uncommitted probe, and no-hot-reload
rules as the PR04 and PR08 checks above. Example probe document:

```json
{
  "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.InventoryItemStatsPatch, StatsFramework",
  "name": "local_pr101_guardian_probe",
  "activeType": "Manually",
  "statsPatches": [
    {
      "itemId": "PR101",
      "runtimeTuning": {
        "pr101": {
          "baseStrength": 300,
          "actionCooldown": 1.5,
          "attackDistance": 4,
          "followDistanceMin": 3,
          "followDistanceMax": 7
        }
      }
    }
  ]
}
```

Keep a save where PR101 (Aubade of the Nameless Guardian) is owned and can be equipped.
Register, activate, and deactivate with `statspatch activate local_pr101_guardian_probe` and
`statspatch deactivate local_pr101_guardian_probe` in a level. Create separate local probes
for omitted, partial, zero, follow-width-collision, and invalid variants; competing active
claims for PR101 are diagnosed conflicts, not stacked inputs. Never commit or ship a probe.
Visual and damage observations alone may not isolate every field; when instrumentation is
unavailable, record that row as not exercised instead of inferring a live result from the
unit tests. Do not edit saves, profile, or runtime configuration to force a row.

### A1. Omitted section and individual omitted keys remain native

1. Activate a probe with no `runtimeTuning`, one with `pr101` absent, one with
   `pr101: {}` (or null members), and separately a partial probe such as
   `"baseStrength": 300` alone or `"followDistanceMin": 4` alone.
2. Cast PR101 under the same conditions and observe the guardian's damage, action cadence,
   attack approach distance, and follow spacing relative to an unpatched baseline. Also cast
   PR101 after a normal vanish/re-cast to observe whether the reused guardian stays on the
   same behavior. Confirm PR101's cast duration still includes HE01 `PrayerDurationAddition`
   (`+5`) exactly as before and is not changed by `pr101` tuning.
3. Confirm no runtime diagnostic is logged. For partial tuning, only the supplied input may
   differ; every omitted input keeps its captured native value. With no supplied input no
   binding is published and no guardian is read or written.

### A2. Activation publishes only; values reach the next native spawn or read

1. Activate the full probe while PR101 is not currently summoned, then cast PR101. The main
   thread must remain responsive and activation itself must not immediately mutate an
   existing guardian. Observe the newly spawned native guardian.
2. If an observer/debugger is available, inspect the spawned `GuardianPrayer` before its first
   hooked read: its captured originals must remain intact, and after the spawn hook runs the
   entity's base strength, `Behaviour.ActionCooldown`, `Behaviour.AttackDistance` and
   `Behaviour.FollowDistance` should read as `300 / 1.5 / 4 / 3, 7`. Otherwise record only
   visible differences in hit damage, attack cadence, attack lunge distance, and follow
   spacing. The guardian's hit is built once at its native `OnStart`; confirm the first hit
   reflects the tuned base strength times the game's current shared Penitent
   `DamageMultiplier.Final`, not `PrayerStrengthMultiplier`, and record the observed values.
3. Change only `actionCooldown` in a later probe (after activation while the guardian is
   already summoned) and observe it take effect on the guardian's next native `Update` timing.
   Changes to `baseStrength` reach the next native hit creation, not an already-created hit;
   changes to `attackDistance` reach the next native attack-state entry; follow-distance
   changes reach the next native follow-state update. Confirm the guardian does not start
   extra attacks, acquire extra targets, or emit extra projectiles from tuning alone.

### A3. Explicit zero and exact-original values

1. Restart with a local probe containing explicit zeros such as
   `"baseStrength": 0, "actionCooldown": 0, "attackDistance": 0` (numeric zero, not null or
   omitted). Activate and cast PR101. Observe what the guardian actually does (for example a
   zero-damage hit, rapid action gating, or no lunge movement) and compare with the omitted
   probe; confirm zero is accepted without an omission diagnostic. For a follow-bound zero,
   use a still-valid pair such as `"followDistanceMin": 0, "followDistanceMax": 6`.
2. In a separate probe, supply values equal to the captured native inputs (for example
   `"actionCooldown": 0.7, "baseStrength": 180`) alongside one visibly different input.
   Confirm no behavior change is attributed to the equal inputs and deactivation restores the
   observed native baseline.

### A4. Multiple live guardian instances remain independent by identity

1. Use gameplay that naturally leaves more than one live generated PR101 guardian at once if
   the current game state permits it (for example a recreated Prayer/effect producing a new
   guardian while an older one still exists). If the game never presents simultaneous live
   guardians in normal play, record this row as not exercised and rely only on the automated
   fake-host evidence for multiplicity.
2. With the probe active and, if available, debugger/instrumentation identifying each
   guardian instance separately, confirm each live guardian shows the supplied inputs, each
   returns to its own captured original on release, and one instance's values are never
   copied onto another. Record ordinary re-cast reuse of the same guardian separately from a
   second distinct instance; do not claim observed multiplicity if it could not be
   distinguished.

### A5. Deactivate restores still-reachable guardians and stops future injection

1. With the full probe active and a PR101 guardian summoned, confirm the override effects are
   present and trigger `statspatch deactivate local_pr101_guardian_probe` while the guardian
   still exists (it need not be active in the scene).
2. Using behavior and, where possible, field inspection, confirm the still-reachable
   guardian's dirty captured inputs return to the native baseline. Base strength and inputs
   already consumed earlier are not expected to rewrite an existing hit; do not claim a
   visible restoration you could not observe. Confirm the publication is removed and no
   further override is injected.
3. Cast PR101 again after deactivation: the native guardian spawn/read behavior must match
   vanilla, and its damage must again use the unmodified native base strength with the shared
   Penitent `DamageMultiplier.Final`. Unrelated Prayer behavior and PR101's duration must
   remain untouched throughout.

### A6. Isolation across Prayers and the zero-patch path

1. Cast PR101 with no probe active and with only a non-PR101 runtime probe active (for
   example a PR08 probe): observe vanilla guardian behavior and no PR101 diagnostic.
2. With the PR101 probe active, cast other Prayers that spawn unrelated objects and use their
   normal effects, and verify generic Values patches on the same or other items still work.
   Confirm no diagnostic or generated-owner association attaches those objects to PR101 and
   no behavior there changes. Observe also that a native change to the shared Penitent
   `DamageMultiplier` (from the game's own stats or another native source) still scales the
   guardian's next hit; the tuning never writes or bypasses that shared multiplier.

### A7. Revert/reapply idempotence and target recreation

1. Activate and deactivate the probe repeatedly without changing the level. Each active
   period behaves once as above; each release restores the live guardian's dirty inputs once.
   No duplicate diagnostics, doubled values, or lingering override appears.
2. Change level or reload while active. The normal item pass re-establishes PR101 ownership
   on any recreated Prayer target; cast and confirm the supplied inputs again, with newly
   created guardian instances captured from their own pre-write originals. If an older
   guardian is lost during the transition, record the pending diagnostic below rather than
   expecting restoration across the level boundary.
3. Activate two local PR101 probes; only the first active claimant may publish and the
   conflict is logged. Deactivate the winner, then confirm the remaining active probe can
   publish cleanly.

### A8. Wrong owner, unknown field, and invalid values are diagnosed without writes

Use locally modified probes, stopping the game between variants. Confirm the log names the
item and reason, no PR101 binding publishes, the guardian stays vanilla, and unrelated
generic changes on that entry still apply.

1. Mismatch: target `PR09` (or another native Prayer) with a `pr101` section. Expect
   `Rejecting Prayer runtime tuning on PR09 ... declares the PR101 guardian base strength,
   action cooldown, attack distance and follow-distance inputs tuning owned only by native
   Prayer PR101 ... native Prayer ids are never remapped.`
2. Non-Prayer: target an item such as `RB01` with the same section. Expect
   `... runtime tuning is valid only on a native Prayer.`
3. Unknown field: include `"damageMultiplier": 2`, `"prayerStrengthMultiplier": 3` or another
   untyped member inside `pr101`. Expect an `unsupported PR101 runtime tuning field(s)`
   diagnostic naming them and `never remapped`; they must not act as aliases, omission, or
   multiplier overrides.
4. Invalid typed value: use a negative number such as `actionCooldown: -1` (and any
   nonfinite JSON value the reader accepts) in each key. Expect a diagnostic naming the PR101
   state, the field, and a finite, non-negative requirement; no host read or write occurs.
5. Invalid follow width: use `"followDistanceMin": 5, "followDistanceMax": 2` (or equal
   values). Expect rejection naming both bounds and the requirement that the minimum be
   smaller than the maximum because the native factor divides by their difference; no write
   occurs. Separately, with a valid single bound that collides with the live native
   counterpart (for example a minimum above the native maximum `5`), expect the follow bounds
   to stay unchanged with one diagnostic per captured guardian and no repeat on later frames.

### A9. Destroyed, replaced, or unreachable guardian is runtime-pending

Do not manufacture this by editing save data. If a natural transition or debugger-aided
inspection during ordinary play can show a captured guardian destroyed or no longer owned by
the published PR101 Prayer before release, deactivate or let the next relevant native hook
observe it. Expect a diagnostic naming `PR101`, `guardian base strength, action cooldown,
attack distance and follow-distance inputs`, and `runtime result is pending.` Any still-live
guardian owned by the target must be restored to its captured dirty inputs, while the overall
release/result is reported as pending, never as full restoration. The publication must be
gone and future casts must not receive new injections. If one lost guardian occurs while
another remains live or a replacement is later captured, record the live guardian's observed
behavior and note that the earlier pending record remains. If this cannot be observed in live
play, record `PENDING`; fake-host tests cover the branch only.

## PR15 toxic-cloud runtime inputs (ticket #168) {#pr15-toxic-cloud-runtime-inputs-ticket-168}

### Static evidence and scope

Static evidence from the decompiled game source and exported PR15 prefab (read outside this
repository, not executable evidence):

- `ToxicCloudEffect` is the PR15 Prayer effect component. The native class default fields are
  `DamageAmount = 1f`, `InstantiateLapse = 2f`, and `OffsetInstantiationPosition = (0, 0)`; the
  exported PR15 prefab serializes `DamageAmount: 25`, `InstantiateLapse: 1`, and
  `OffsetInstantiationPosition: (0, 1)`. The generated cloud prefab has `EffectLapse: 0.5`.
- `OnApplyEffect` calls `InstantiateToxicCloud()` and resets `_currentLapse` to zero. While the
  effect remains applied, `OnUpdate` adds `Time.deltaTime` to `_currentLapse`; the native guard
  returns while `_currentLapse <= InstantiateLapse`, then spawns, resets the lapse, and repeats.
- Native spawn position is `Core.Logic.Penitent.transform.position +
  OffsetInstantiationPosition`. After pool reuse, the effect resolves its private
  `PoisonAreaEffect` property and assigns
  `PoisonAreaEffect.DamageAmount = Core.Logic.Penitent.Stats.PrayerStrengthMultiplier.Final *
  DamageAmount`. The framework does not write that cloud damage field, the multiplier, or the
  existing toxic-hit reduction/DOT path.
- `PoisonAreaEffect` inherits `AreaEffect.Update`: after the level-ready and populated guards,
  the native accumulator adds delta time and returns while `_currentEffectLapse < EffectLapse`;
  reaching the lapse resets the accumulator and runs the existing area/stay toxic-hit path.
- The four production hooks are always declared but behavior-neutral without an active, exact
  native PR15 owner:
  - `ToxicCloudEffect_OnApplyEffect_PR15ToxicCloudInputs_Patch`: prefix before
    `ToxicCloudEffect.OnApplyEffect`;
  - `ToxicCloudEffect_OnUpdate_PR15ToxicCloudInputs_Patch`: prefix before
    `ToxicCloudEffect.OnUpdate`;
  - `ToxicCloudEffect_InstantiateToxicCloud_PR15GeneratedOwner_Patch`: postfix after the private
    native spawn helper, capturing only the cloud returned to that same PR15 effect;
  - `AreaEffect_Update_PR15GeneratedCloudTickLapse_Patch`: prefix before private base
    `AreaEffect.Update`, synchronizing only an already tracked generated cloud's `EffectLapse`.
- The typed JSON section is owned only by native PR15. `effectDamage`,
  `instantiationInterval`, and `cloudTickLapse` are finite, non-negative nullable numbers;
  `spawnOffset.x` and `spawnOffset.y` are finite nullable numbers and either sign is valid.
  Omission or null keeps the captured native value; explicit zero is an override. Unknown
  fields, wrong-Prayer sections, non-Prayer targets, conflicts, dead owners, unresolved private
  properties, and structurally invalid handles are diagnosed; no Prayer ID remap, global timer,
  new toxic rule, default-on Mechanics Patch, or persistent generated-object write is added.

### Local PR15 probe for a future live run

The #168 implementation worker did **not** launch the game, deploy a profile, change a save, or
change runtime configuration. The following is the future manual probe shape only. Use the
same local-only, uncommitted probe, `ModLog`, Release artifact, no-hot-reload, and disposable
test-save rules as the PR04/PR08 checks above; never commit or ship a probe.

```json
{
  "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.InventoryItemStatsPatch, StatsFramework",
  "name": "local_pr15_toxic_cloud_probe",
  "activeType": "Manually",
  "statsPatches": [
    {
      "itemId": "PR15",
      "runtimeTuning": {
        "pr15": {
          "effectDamage": 40,
          "instantiationInterval": 0.75,
          "cloudTickLapse": 0.25,
          "spawnOffset": {
            "x": 0.5,
            "y": 1.5
          }
        }
      }
    }
  ]
}
```

Keep a save where PR15 is owned and can be equipped. Future live activation/deactivation can
use the existing manual probe commands in a level, but this worker did not run them. Create
separate local probes for omitted, partial, zero, wrong-owner, unknown-field, invalid-value,
conflict, and release variants. Visual observation alone cannot prove raw cloud damage or
private object identity; record those rows as not exercised unless read-only debugger
inspection, an existing damage log, target health deltas with native reduction accounted for,
or another non-save-modifying instrument supplies evidence.

### PR15-1. Omitted section and omitted keys remain native

With no `runtimeTuning`, with `pr15` absent, and with a PR15 section whose keys are all omitted,
cast PR15 and keep the effect applied. The expected native baseline is one immediate cloud,
later clouds only after the native interval condition, spawn offset `(0, 1)` from the Penitent,
cloud `EffectLapse` `0.5`, and cloud damage assignment `25 × PrayerStrengthMultiplier.Final`.
Record timing, placement, and any diagnostics as PENDING/pass/fail; do not infer host-read
isolation from visuals alone.

### PR15-2. Raw effect damage and Prayer-strength scaling drive only the next cloud

Activate a probe containing only `effectDamage`, for example `40`, at a known
`PrayerStrengthMultiplier.Final`. On the next native spawn, read-only inspection should show
the effect's raw `DamageAmount` as `40` and the newly spawned cloud's native assigned damage as
`40 × PrayerStrengthMultiplier.Final`. At a second known multiplier, the next spawn should use
the new product. Already live clouds are not retroactively rewritten by the damage override;
the native spawn assignment is the only cloud-damage write. Existing toxic-hit acceptance,
reduction, status, and periodic-damage rules must remain unchanged. If final enemy health loss
is observed instead of the assigned field, account for native `GetReducedDamage` and enemy
resistances; otherwise mark the exact formula row not exercised.

### PR15-3. Instantiation interval follows the native strict boundary

Set `instantiationInterval` to a distinctive positive value such as `2.5`. The immediate apply
spawn remains native. While applied, native accumulation must still use the strict
`_currentLapse <= InstantiateLapse` return: no second spawn occurs at or before the interval,
and the next spawn occurs after accumulated time exceeds it, followed by the native reset.
Changing the published interval affects the effect prefix before the next native update/read;
the existing native accumulator is not reset or globally controlled. Explicit zero is an active
override and is covered by fake-host tests; a future live zero probe should be treated as a
separate, potentially high-frequency spawn/pool-reuse observation and only run under the
tester's disposable-save rules.

### PR15-4. Spawn offset is partial, signed, and placement-only

Use `spawnOffset.x` with a negative value such as `-1.25` while omitting `y`; expect the native
formula to use the supplied x axis and retain the captured native y axis. Then test a supplied
`y`, zero axis, and positive/negative combinations. Placement remains exactly
`Penitent.transform.position + OffsetInstantiationPosition`; the framework does not move the
Penitent, raycast, alter cloud prefab data, or change spawn pooling. Omitted axes must return to
their captured originals after release.

### PR15-5. Generated-cloud tick lapse drives existing periodic timing

Set `cloudTickLapse` to a smaller positive value such as `0.25`. For a cloud generated by the
active PR15 effect, the tracked cloud prefix synchronizes `EffectLapse` before native
`AreaEffect.Update`; the existing native accumulator and strict
`_currentEffectLapse < EffectLapse` guard then determine the next toxic-hit check. Expect the
same toxic-hit and damage rules at the native cadence, not a new DOT, global tick, or cloud
damage write. Multiple live clouds must keep their own timing and originals. An omitted tick
lapse leaves the native `0.5` value, and release restores only dirty reachable cloud fields.

### PR15-6. Repeated spawns, pooled reuse, multiple clouds, and next-read behavior

Wait through several native spawn intervals and, if safe in the disposable test session, move
or recast to create multiple clouds. Native PR15 pooling may reuse an inactive cloud object; the
port's reference-identity ledger is expected to preserve one original and dirty state per live
object, support repeated pooled spawns and simultaneous clouds, and avoid adopting unrelated
world clouds. Changed damage applies to clouds spawned after the update, changed interval is
read before the next effect update/spawn decision, and changed tick lapse is read before the
next tracked cloud update. Without a debugger or object-reference log, pooled identity and
per-cloud ledger behavior remain fake-test evidence and the live row should be not exercised.

### PR15-7. Capture, deactivation, restore, idempotence, and isolation

With live PR15 clouds present, deactivate the probe through the existing manual command. The
publication is removed first; reachable live effect fields (`DamageAmount`,
`InstantiateLapse`, and `OffsetInstantiationPosition`) and tracked cloud `EffectLapse` dirty
values should restore to captured originals. The framework never wrote cloud
`DamageAmount`, so the native damage already assigned to an existing cloud is not a framework
restore field; later native spawns use restored effect inputs. Repeated deactivate/reactivate
must be idempotent, and unrelated prayers, environmental `PoisonAreaEffect` clouds, toxic
hits, and global timers must remain native. Record any ModLog pending diagnostic or deviation.

### PR15-8. Wrong owner, unknown fields, invalid values, and conflicts

Use separate local probes for: `pr15` declared on another Prayer such as `PR08`; a non-Prayer
item; unknown top-level or nested offset keys; negative or non-finite
`effectDamage`/`instantiationInterval`/`cloudTickLapse`; and a conflicting active PR15 patch.
Signed finite offset axes, including negative x/y, must remain valid. Invalid or wrong-owner
probes should be rejected with a diagnostic naming `PR15`,
`toxic-cloud effect damage, instantiation interval, spawn offset and generated cloud tick
lapse`, and the concrete reason; no override should publish or write. A conflicting second
owner must not replace the first active publication. Do not alter GitHub issues, labels,
comments, relationships, or PR state.

### PR15-9. Lost, pooled-away, replaced, or structurally invalid owners

Do not manufacture loss by editing a save. During ordinary future play, natural cloud expiry,
pool reuse, scene transition, destruction, or read-only debugger inspection may show a tracked
cloud/effect becoming unreachable or structurally invalid. The expected result is removal from
the live ledger where applicable, a `PR15` runtime-pending diagnostic, no guessed owner or
global unsafe write, and restoration of other still-live dirty owners. If loss cannot be
observed live, leave this row `PENDING`; fake-host tests cover dead clouds, dead effects,
recreated targets, unresolved private properties, invalid handles, and release pending
behavior only.

## PR05 generated cherub inputs (ticket #165)

### Static evidence and scope

Static evidence from the decompiled game source and exported prefabs (read outside this
repository, not executable evidence), plus the automated-only status of this slice:

- PR05 is the Allied Cherub Prayer. `PrayerAlliedCherubEffect.OnApplyEffect` instantiates the
  `cherubPrayer` (`AlliedCherubPrayer.InstantiateCherubs` reuses the `AlliedCherubSystem` prefab
  through the pool and subscribes `OnCherubsDepleted` to
  `Core.Logic.Penitent.PrayerCast.ForcePrayerEnd()`); `OnRemoveEffect` disposes the cherubs.
  Ticket #158's exact registry pair `PrayerAlliedCherubEffect` → `PrayerAlliedCherubEffectValues`
  (an empty serialization anchor for the inherited effect/stat fields) remains the only Values
  type accepted for PR05; `runtimeTuning.pr05` is a separate runtime-only section and never
  creates, replaces, or exports Values fields.
- The exported `Assets/Prefab/AlliedCherubSystem.prefab` serializes seven `AlliedCherubSlot`
  entries, `MinDistanceAttack: 10`, and `CheckEnemyLapse: 1`. `AlliedCherubSystem.Update`
  accumulates `currentCheckEnemyLapse += Time.deltaTime`; when the accumulated value exceeds
  `CheckEnemyLapse`, it resets the timer, scans enemies from the closest, and calls
  `LaunchCherubToEnemy` on one whose `DistanceToEnemy(enemy) < MinDistanceAttack` (together
  with native visibility and damageable checks); when no target is found it sets the timer to
  `CheckEnemyLapse * 0.9f`. The seven slot entries are structural content, not an authoring
  field. Targeting, enemy checks, attack selection, the native deployment coroutine, and the
  early `ForcePrayerEnd()` when all cherubs are depleted stay unchanged.
- Each cherub prefab serializes `cherubBaseDamage: 40`. `AlliedCherubBehaviour.Attack(Entity)`
  calls `SetAttackDamage()` and then switches to its attack state. `SetAttackDamage` calls
  `railgun.SetDamage(Mathf.RoundToInt(cherubBaseDamage))` and
  `railgun.SetDamageStrength(CalculateDamageStrength(Penitent.Stats.PrayerStrengthMultiplier.Final))`.
  The private `CalculateDamageStrength(float prayerStrMult)` returns
  `1f + 0.125f * (prayerStrMult - 1f)`. The `.125` Prayer-strength efficiency is an independent
  formula coefficient, and `PrayerStrengthMultiplier` remains the global Penitent attribute:
  this slice only passes through the native `prayerStrMult` argument to the formula and never
  reads, writes, or overrides the global attribute or any other Prayer formula.
- The production hooks are `AlliedCherubSystem_Update_PR05GeneratedOwner_Patch` (prefix before
  native `Update`, synchronizing `minDistanceAttack` and `checkEnemyLapse` on a live captured
  system owned by the published PR05 target), `AlliedCherubBehaviour_Attack_PR05GeneratedOwner_Patch`
  (prefix before native `Attack`, synchronizing only the attacking child's captured native slot
  base damage), and `AlliedCherubBehaviour_CalculateDamageStrength_PR05GeneratedOwner_Patch`
  (prefix on the private `CalculateDamageStrength(float)`; it supplies the native-equivalent
  result `1 + efficiency * (prayerStrMult - 1)` and skips the native body only while an active
  bound PR05 efficiency override applies to a live captured system, otherwise it returns true so
  the native `1 + 0.125 * (prayerStrMult - 1)` body runs). None of the hooks changes targeting,
  enemy checks, attack selection, slot layout, or early prayer termination, and none adds
  attacks or projectiles. Unit tests fake the host and call the port, or check patch metadata
  only; they neither execute these Harmony hooks nor load Unity or spawn a real cherub.
- The typed JSON section is owned only by native PR05. Its keys are `minDistanceAttack`,
  `checkEnemyLapse`, `prayerStrengthEfficiency` (each a nullable finite, non-negative number),
  and `cherubBaseDamage` (a JSON array of exactly seven number-or-null slots `[d0..d6]` in
  native `AlliedCherubSlot` order). Omission or `null` keeps the captured native input; an
  explicit zero is supplied and overrides the native value. The seven entries are structural
  and there is no `slotCount` or `cherubCount` authoring field; unknown fields, wrong owners,
  non-Prayer targets, wrong array shapes/lengths, invalid slots, and negative/non-finite numbers
  are rejected at acquisition with concrete diagnostics and no write. No tuning value is written
  at activation: the section affects only native PR05-created cherub systems and children
  observed through the production hooks. The port captures original system inputs and spawned
  child references/base damages before any write, restores only dirty captured live fields on
  deactivate/revert, and diagnoses lost systems/children as runtime-pending without writes or
  resurrection.

### Local PR05 probe

Use the same Release deployment, `ModLog`, local-only uncommitted probe, and no-hot-reload
rules as the PR04, PR08, and PR101 checks above. Example probe document:

```json
{
  "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.InventoryItemStatsPatch, StatsFramework",
  "name": "local_pr05_cherub_probe",
  "activeType": "Manually",
  "statsPatches": [
    {
      "itemId": "PR05",
      "runtimeTuning": {
        "pr05": {
          "minDistanceAttack": 16,
          "checkEnemyLapse": 0.4,
          "prayerStrengthEfficiency": 0.25,
          "cherubBaseDamage": [60, 40, null, 24, 40, 40, 72]
        }
      }
    }
  ]
}
```

Keep a save where PR05 is owned and can be equipped. Register, activate, and deactivate with
`statspatch activate local_pr05_cherub_probe` and `statspatch deactivate local_pr05_cherub_probe`
in a level with enemies. Create separate local probes for omitted, partial, explicit-zero,
null-slot, and invalid variants; competing active claims for PR05 are diagnosed conflicts, not
stacked inputs. Never commit or ship a probe. Do not edit saves, profile, or runtime configuration
to force a row. Visual and damage observations alone may not isolate every field; when
instrumentation is unavailable, record that row as not exercised instead of inferring a live
result from the unit tests. AI timing that is not actually observed remains `PENDING`.

### C1. Omitted section and individual omitted keys remain native

1. Activate a probe with no `runtimeTuning`, one with `pr05` absent, one with `pr05: {}` (or null
   members), and separately partial probes such as `"minDistanceAttack": 16` alone or
   `"cherubBaseDamage": [60, null, null, null, null, null, null]` alone.
2. Cast PR05 under the same conditions and compare with an unpatched baseline: cherub damage,
   attack distance, enemy-check cadence, and early cast termination when all cherubs are
   depleted. Confirm the cast duration still includes HE01 `PrayerDurationAddition` (`+5`) as
   before and is not changed by `pr05` tuning.
3. Confirm no runtime diagnostic is logged. For partial tuning, only the supplied input may
   differ; omitted keys/slots keep their native values, and the seven slot entries remain
   present.

### C2. Activation publishes without writing; shared inputs reach the next native Update

1. With PR05 already active and a cherub system deployed, activate a local probe with
   `"minDistanceAttack"` and `"checkEnemyLapse"` only. Expect no immediate change at activation
   itself; on the next native `AlliedCherubSystem.Update`, the live system's shared inputs take
   the override and the enemy-check cadence and attack distance reflect it.
2. Confirm the same shared values apply to the whole generated system (all cherubs), while
   neither per-child fields nor prefab assets are written.

### C3. Distinct per-child base damages apply in native slot order

1. Use a probe with distinct values for multiple slots, for example
   `"cherubBaseDamage": [12, 18, 24, 30, 36, 42, 48]` (and a partial variant).
2. Let each cherub launch at least once (or inspect with a debugger during ordinary play).
   Confirm each child's next `AlliedCherubBehaviour.Attack` uses its own native-slot base
   projectile damage, that distinct children do not share or shift one another's values, that
   omitted/null slots keep their native base damage, and that an explicit zero is honored.
   Slot order is the native `AlliedCherubSlot` order, not spawn or attack order.

### C4. Non-default Prayer-strength efficiency changes cherub damage only

1. With PR05 active, activate a probe with `"prayerStrengthEfficiency": 0.25` (or another
   non-default coefficient) and observe cherub projectile damage at a non-default Prayer-strength
   multiplier, alongside a baseline cast. Expect each shot at base damage `B` to use the
   native-rounded `B` and strength `1 + 0.25 * (PSM - 1)` rather than the native
   `1 + 0.125 * (PSM - 1)`.
2. Confirm the global `PrayerStrengthMultiplier` attribute and other Prayers' damage formulas
   are unchanged, and that with no efficiency override the native `.125` coefficient runs.
   When the global multiplier cannot be moved to a non-default value during ordinary play,
   record that observation as not exercised rather than inferred.

### C5. Shared attack distance and enemy-check timing are observed

1. With a distance override such as `minDistanceAttack: 16` (above the prefab's `10`) and a
   lapse override such as `checkEnemyLapse: 0.4`, observe which enemies the cherubs launch
   against (nearer than the overridden distance) and, if instrumentable, the cadence of enemy
   checks compared with baseline.
2. Confirm targeting rules, enemy-check visibility/damageable filters, attack selection,
   seven-slot structure, and `ForcePrayerEnd()` early termination from cherub depletion are
   unchanged. If the check timing or AI behavior cannot be observed live, record that row as
   `PENDING` instead of inferring it from automated tests.

### C6. Deactivate or revert restores still-live behavior and future casts

1. While PR05 is active and its cherub system is still live, deactivate the probe (with no
   competing claim). Expect dirty originally captured shared inputs and dirty originally
   captured live children to be restored to their captured values, the efficiency formula to
   stop applying, and no runtime-pending diagnostic if all targets were reachable.
2. Cast PR05 again after deactivation and confirm the new/reused cherub system and children
   behave natively. Also check a still-live system observed after deactivation reflects the
   restored values on its next native reads.

### C7. Wrong owner, unknown field, invalid values and shapes are diagnosed without writes

Use locally modified probes, stopping the game between variants. Confirm the log names the
item and reason, no PR05 binding publishes, generated objects stay native, and unrelated
generic changes on that entry still apply.

1. Mismatch: target another native Prayer (for example `PR09`) with a `pr05` section. Expect
   `Rejecting Prayer runtime tuning on PR09 ... declares the PR05 cherub-system attack distance
   and enemy-check interval, Prayer-strength efficiency, and generated cherub-child base
   projectile damage ... tuning owned only by native Prayer PR05 ... native Prayer ids are never
   remapped.`
2. Non-Prayer: target an item such as `RB01` with the same section. Expect
   `... runtime tuning is valid only on a native Prayer.`
3. Unknown field: include `"slotCount": 7`, `"prayerStrengthMultiplier": 3`, or another untyped
   member inside `pr05`. Expect an `unsupported PR05 runtime tuning field(s)` diagnostic naming
   them and `never remapped`; none may act as an alias, omission, or multiplier override.
4. Invalid typed value: use a negative number such as `checkEnemyLapse: -1` (and any non-finite
   value the reader accepts) in each scalar and in `cherubBaseDamage[i]`. Expect a diagnostic
   naming the PR05 state, the field (or `cherubBaseDamage[i]`), and a finite, non-negative
   requirement; no host read or write occurs.
5. Invalid array shape: use fewer or more than seven entries, a non-array value, or a non-number
   slot inside `cherubBaseDamage`. Expect rejection naming `cherubBaseDamage` and the exact
   seven-slot `[d0,d1,d2,d3,d4,d5,d6]` number-or-null requirement; no write occurs.

### C8. Destroyed, replaced, or unreachable cherub child or system is runtime-pending

Do not manufacture this by editing save data. If a natural transition or debugger-aided
inspection during ordinary play can show a captured cherub child or generated system missing,
destroyed, or replaced before release, deactivate or let the next relevant native hook observe
it. Expect a diagnostic naming `PR05`, the cherub state, and the missing child slot
(`generated cherub child i (native slot i)`) or the lost owner, with the runtime result marked
pending. A destroyed/replaced child is never written, rebound, revived, or resurrected, while
still-live dirty children restore; lost whole systems are removed from the ledger and reported
as pending. The publication must be gone and future casts must not receive new injections. If
this cannot be observed in live play, record `PENDING`; fake-host tests cover the branch only.


## PR203 trap-loop runtime inputs (ticket #169)

### Static evidence and scope

Static evidence from the decompiled game source and exported prefab (read outside this
repository, not executable evidence):

- `Tools/Items/PR203ElmFireLoopEffect.cs` declares the public fields `NumPulses` (initializer
  `3`), `WaitTimeToShowEachTrap` (`0.1f`), `LightningChargeLapse` (`0.05f`),
  `WaitTimeBetweenPulses` (`0.1f`), `WaitTimeToHideEachTrap` (`1f`), `BaseLightningDamage`
  (`40`), and `ElmFireLoop`. The exported PR203 prefab serializes its own values (`NumPulses: 3`,
  `WaitTimeToShowEachTrap: 0.1`, `LightningChargeLapse: 0.05`, `WaitTimeBetweenPulses: 1.2`,
  `WaitTimeToHideEachTrap: 0.1`, `BaseLightningDamage: 10`), so read the live component rather
  than the field initializers. The private readonly `numTraps = 7` and
  `effectTimeToPulsesRatio = 0.6f` are not serialized or exposed as tuning.
- `OnApplyEffect` reuses the pooled `ElmFireLoop` at the cast position, takes its
  `ElmFireTrapManager`, writes `(float)BaseLightningDamage * Core.Logic.Penitent.Stats.PrayerStrengthMultiplier.Final`
  through `RecursiveSetUpTrapDamage` (the manager applies that value to its seven traps and
  their lightning/proximity attacks), and starts `ElmFireLoopCoroutine`.
- The native coroutine (unchanged by the framework) calls
  `ShowElmFireTrapRecursively(..., WaitTimeToShowEachTrap, LightningChargeLapse, true)`, waits
  `WaitTimeToShowEachTrap * numTraps`, enables the traps, sets `realNumPulses = NumPulses`, reads
  `addition = PrayerDurationAddition.Final`, and only `if (addition > 0f)` adds
  `(int)(effectTimeToPulsesRatio * addition)`. For each pulse it sets the cycle cooldown to max,
  waits `LightningChargeLapse * numTraps`, and waits `WaitTimeBetweenPulses` only when
  `i < realNumPulses - 1`. After the loop it disables the traps, calls
  `HideElmFireTrapRecursively(..., WaitTimeToHideEachTrap)`, and waits
  `WaitTimeToHideEachTrap * numTraps`. The framework does not reproduce, replace, restart, or
  resume this coroutine and never writes `PrayerDurationAddition` or `PrayerStrengthMultiplier`.
- The production hook is `PR203ElmFireLoopEffect_OnApplyEffect_PR203TrapLoop_Patch`, a Harmony
  prefix on `PR203ElmFireLoopEffect.OnApplyEffect` that calls the port's generated-owner
  synchronization for `__instance`. It never suppresses the native method and performs no host
  read or write without an active native-PR203 binding. Unit tests fake the host and the loop
  arithmetic; they neither execute this Harmony prefix nor run Unity coroutines.

The typed JSON section `runtimeTuning.pr203` is owned only by native PR203. Keys are `numPulses`
and `baseLightningDamage` (non-negative integers) and `waitTimeToShowEachTrap`,
`lightningChargeLapse`, `waitTimeBetweenPulses`, `waitTimeToHideEachTrap`,
`effectTimeToPulsesRatio` (finite, non-negative numbers). Omission or null keeps the captured
native input; explicit zero is supplied. `numTraps`, `trapCount`, and any other unknown member
are rejected as unsupported fields; the fixed trap count is never authorable. The
reference-keyed owner ledger captures the live `PR203ElmFireLoopEffect` fields at its first
hooked `OnApplyEffect` before any write, applies only supplied differing fields in that prefix,
restores still-reachable dirty fields on deactivate/revert, and reports lost owners pending. The
pooled `ElmFireLoop`, `ElmFireTrapManager`, and seven traps are native gameplay objects; the
framework does not write the manager's own waits/damage fields and does not roll back trap
damage already written to live traps during a cast.

### Local PR203 probe

Use the same Release deployment, `ModLog`, local-only uncommitted probe, and no-hot-reload rules
as the PR04 checks above. Example probe document:

```json
{
  "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.InventoryItemStatsPatch, StatsFramework",
  "name": "local_pr203_trap_loop_probe",
  "activeType": "Manually",
  "statsPatches": [
    {
      "itemId": "PR203",
      "runtimeTuning": {
        "pr203": {
          "numPulses": 2,
          "waitTimeToShowEachTrap": 0.2,
          "lightningChargeLapse": 0.1,
          "waitTimeBetweenPulses": 0.5,
          "waitTimeToHideEachTrap": 0.3,
          "baseLightningDamage": 20,
          "effectTimeToPulsesRatio": 1.2
        }
      }
    }
  ]
}
```

Keep a save where PR203 is owned and can be equipped. Register, activate, and deactivate with
`statspatch activate local_pr203_trap_loop_probe` and
`statspatch deactivate local_pr203_trap_loop_probe` in a level. Create separate local probes for
omitted, partial, zero, and invalid variants; competing active claims for PR203 are diagnosed
conflicts, not stacked inputs. Never commit or ship a probe. Arithmetic expectations below are
derived from native source and fake-host tests, not observed in-game results.

Expected arithmetic with `PrayerStrengthMultiplier.Final = 2.5` (`HE01` +1.5 over base 1) and
`PrayerDurationAddition.Final = 5` (`HE01`): the native prefab baseline gives `10 × 2.5 = 25`
damage to each trap, `3 + (int)(0.6 × 5) = 6` pulses, show wait `0.1 × 7 = 0.7 s`, charge waits
`0.05 × 7 = 0.35 s` per pulse, between-pulse waits `1.2 s` for the five transitions, and hide
wait `0.7 s` (total loop wait 9.5 s). The example probe gives `20 × 2.5 = 50` damage to each
trap, `2 + (int)(1.2 × 5) = 8` pulses, show wait `1.4 s`, charge waits `0.7 s` per pulse,
between-pulse waits `0.5 s` for seven transitions, and hide wait `2.1 s` (total loop wait
12.6 s). These totals are formula expectations only; Unity coroutine timing is unobserved.

### T1. Omitted section, omitted keys, and exact-original values remain native

1. Activate a probe with no `runtimeTuning`, one with `pr203` absent, one with `pr203: {}` (or
   null members), and separately a partial probe such as `numPulses: 2` alone. Cast PR203 and
   compare trap damage, total loop duration, pulse count, and the visible show/charge/between/hide
   cadence with an unpatched baseline. Confirm no runtime diagnostic is logged.
2. For the partial probe, only the supplied input may differ; every omitted input keeps its
   captured native value. With no supplied input no binding is published and the live loop is
   not read or written.
3. Supply a value equal to the captured native input alongside one visibly different input in a
   separate probe; confirm no behavior change is attributed to the equal input and deactivation
   restores the observed baseline.

### T2. Activation publishes only; a cast applies the inputs before native reads

1. Activate the full probe while PR203 is not casting. Activation must not immediately mutate
   trap-loop state or restart a coroutine; the game must remain responsive.
2. Cast PR203 and observe trap lightning damage and loop cadence. The native damage write and
   coroutine must see the tuned inputs (`50` per trap and the 8-pulse schedule above under HE01
   and PSM 2.5). If instrumentation is available, inspect the live `PR203ElmFireLoopEffect`
   fields at the next hooked `OnApplyEffect`; otherwise record only observable damage and timing
   differences.
3. Recast PR203 under the same probe and confirm the cadence/damage stay the same, with no
   doubling, accumulation, or extra diagnostic.

### T3. Duration-driven pulses follow the native positive-addition formula only

1. With the full probe active and `PrayerDurationAddition.Final > 0` (for example HE01's +5),
   count the visible pulses over one cast and compare with the native baseline count under the
   same equipment (`3 + floor(0.6 × addition)` baseline versus
   `NumPulses + floor(ratio × addition)` tuned). Record the observed counts; if pulses overlap
   visually or cannot be counted reliably, record the row as not exercised rather than inferring
   a count.
2. Without a positive `PrayerDurationAddition` (no duration-addition source, or a negative value
   if reachable), confirm the coefficient contributes no pulses: the tuned count is `NumPulses`
   alone. Confirm the global duration attributes and the cast's own duration behavior are
   unchanged by this probe: HE01's `PrayerDurationAddition` +5 stays in effect and is neither
   cleared nor rewritten by the framework.
3. Change only `effectTimeToPulsesRatio` in a later probe and confirm the pulse count changes
   only through the same native formula while `NumPulses`, waits, damage, and global attributes
   stay as configured.

### T4. Explicit zero is accepted and observed natively

1. Restart with a local probe setting `numPulses: 0` (and, in separate probes, zero waits or
   `baseLightningDamage: 0`) as numeric zeros, not null/omitted. Activate and cast PR203.
2. Confirm zero is accepted without an omission diagnostic and observe what the native loop does:
   static source shows a zero pulse count skips the pulse loop body while the show and hide phases
   still run with their configured waits, and zero base damage writes zero damage to the traps.
3. Deactivate and confirm the native fields return to their captured originals; if a cast is
   still running, record the observed mid-cast behavior under T6.

### T5. Trap collection, multiple live owners, isolation, and idempotence

1. With the probe active, confirm all seven traps in the native collection receive the same
   scaled damage in a cast and the loop uses the fixed native trap count when multiplying waits;
   no JSON key or probe value may change the trap count.
2. If ordinary play or debugger-aided inspection presents more than one live
   `PR203ElmFireLoopEffect` owner at once (for example pooled/reused or duplicated instances),
   confirm each live owner receives only its own captured original/override and one owner's values
   are never copied onto another. If the game never presents simultaneous owners, record the row
   as not exercised and rely on the fake-host evidence for multiplicity.
3. With the PR203 probe active, cast other Prayers and use the game normally; confirm no
   diagnostic or changed behavior is attributed to unrelated effects, other prayers, or unpatched
   passes. Generic Values patches on the same or other items must keep working.
4. Activate and deactivate the probe repeatedly without changing level; each active period behaves
   once as above and each release restores live originals once, with no duplicate diagnostics or
   lingering values.

### T6. Deactivate/revert restores live owners, never replays, and does not roll back written damage

1. With the full probe active, cast PR203 and wait for the full loop. Trigger
   `statspatch deactivate local_pr203_trap_loop_probe` while the owner is still alive (outside a
   cast, or also during a cast if you want to record that case). Where inspection is available,
   confirm the live effect's dirty inputs return to the captured native values; confirm the
   publication is removed and future casts use native inputs.
2. Confirm an already-running native coroutine is never restarted or replayed by activation,
   deactivation, or recast of a probe: the framework only writes the captured fields in the
   `OnApplyEffect` prefix or restores them on release. If deactivation happens mid-cast, record
   whether later native phases of that in-flight coroutine show restored or tuned timing; Unity
   coroutine timing is not covered by automated tests.
3. Confirm trap damage already written to live traps during an earlier cast is not rolled back by
   deactivation; the next cast rewrites damage from the restored raw base (`10 × PSM`). Trap
   collection and manager state outside the seven effect inputs remain native.
4. Cast PR203 again after deactivation: damage (`25` under PSM 2.5 with HE01) and cadence (6
   pulses and baseline waits under HE01) must match vanilla. Unrelated Prayer behavior must remain
   untouched.

### T7. Wrong owner, unknown field, structurally unsafe input, and invalid values are diagnosed without writes

Use locally modified probes, stopping the game between variants. Confirm the log names the item
and reason, no PR203 binding publishes, the loop stays vanilla, and unrelated generic changes on
that entry still apply.

1. Mismatch: target `PR04` (or another native Prayer) with a `pr203` section. Expect
   `Rejecting Prayer runtime tuning on PR04 ... declares the PR203 trap-loop pulse count, show
   wait, charge lapse, between-pulse wait, hide wait, base lightning damage and pulse-growth
   coefficient tuning owned only by native Prayer PR203 ... native Prayer ids are never
   remapped.`
2. Non-Prayer: target an item such as `RB01` with the same section. Expect
   `... runtime tuning is valid only on a native Prayer.`
3. Unknown/structural field: include `"numTraps": 3`, `"trapCount": 12`, or another untyped member
   inside `pr203`. Expect an `unsupported PR203 runtime tuning field(s)` diagnostic naming it and
   `never remapped`; it must not act as an alias, omission, or trap-count override. The fixed
   native trap count remains 7.
4. Invalid typed value: use negative integers (`numPulses: -1`, `baseLightningDamage: -5`),
   negative floats or nonfinite values the reader accepts (for example
   `waitTimeToShowEachTrap: -0.001`). Expect diagnostics naming the PR203 state/field and the
   non-negative integer or finite non-negative number requirement; no host read or write occurs.

### T8. Lost/recreated owner, conflicts, and pending diagnostics

1. Activate two local PR203 probes; only the first active claimant may publish and the conflict is
   logged. Deactivate the winner and confirm the remaining active probe can publish cleanly.
2. Change level or reload while active. The normal item pass re-establishes PR203 ownership on
   any recreated Prayer target; cast and confirm the supplied inputs again, with newly created
   loop owners captured from their own pre-write originals. If an older loop owner is lost during
   the transition, record the pending diagnostic rather than expecting restoration across the
   level boundary.
3. Do not manufacture a lost owner by editing save data. If a natural transition or
   debugger-aided inspection during ordinary play can show a captured PR203 loop owner destroyed,
   replaced, or unreachable before release, deactivate or let the next hooked `OnApplyEffect`
   observe it. Expect a diagnostic naming `PR203`, `trap-loop pulse count, show wait, charge
   lapse, between-pulse wait, hide wait, base lightning damage and pulse-growth coefficient`, the
   lost owner, and `runtime result is pending.` Any still-live owner must be restored to its
   captured dirty inputs while the overall result is reported as pending, never as full
   restoration. If one owner is lost while another remains live, or a replacement is later
   captured, record the observed behavior and note that the earlier pending record remains. If
   this cannot be observed in live play, record `PENDING`; fake-host tests cover the branch only.

## PR03 generated beam-area inputs (ticket #170)

### Static evidence and scope

Static evidence from the decompiled game source and exported prefabs (read outside this
repository, not executable evidence):

- PR03's `PenitentLightBeamEffect` spawns a native `BossSpawnedAreaAttack` beam area. The
  effect's own `DamageAmount: 55` is applied through the native damage path and scales with
  `PrayerStrengthMultiplier` (PSM). The area prefab `Assets/Prefab/PenitentVerticalBeam.prefab`
  carries `DamageAmount: 40`, `timeBetweenTicks: 0.28`, `loopSeconds: 1`, `unavoidable: 1`, and
  `RangeGroundDetection: 8`. The native PR03 spawn replaces the prefab's 40 with the effect's
  55, so the shadowed area-prefab damage is not a raw-damage or tuning source.
- In `BossSpawnedAreaAttack`, native `OnObjectReuse` sets the first tick counter, calls
  `SetCustomTimes(preparationSeconds, loopSeconds)` (the loop duration is kept in the private
  actual-loop field), enters the preparation phase, and calls the ground-snap path when
  `snapToGround` is set; that path reads `RangeGroundDetection`. During the looping phase,
  `CheckTick` resets its counter from `timeBetweenTicks` and performs attacks. `CreateHit` takes
  damage from `DamageAmount * _hitStrength` and reads `unavoidable` when building the hit.
- `BossSpawnedAreaAttack` is shared with PR09 storms and boss attacks. The always-declared
  `BossSpawnedAreaAttack_OnObjectReuse_PR03GeneratedOwner_Patch` calls the port's PR03
  synchronization only while the PR03 hit patch has opened a transient beam-spawn scope and a
  `runtimeTuning.pr03` binding is published for native PR03. Outside that scope it performs no
  read, write, or diagnostic; unpatched PR09 storms, other Prayers, and boss attacks remain
  native. Unit tests fake the host and call the port directly; they do not execute Harmony or
  create real beam areas in Unity.

The typed JSON section is owned only by native PR03. It accepts only `timeBetweenTicks` (`float?`),
`loopSeconds` (`float?`), `unavoidable` (`bool?`), and `groundDetectionRange` (`float?`). Each
numeric input must be finite and non-negative; explicit zero or `false` is supplied, and omission
or `null` keeps the captured native input. The framework adds no balance upper bound. Unknown
fields (including `damageAmount` or `areaPrefabDamage`), wrong-Prayer declarations, and non-Prayer
declarations are rejected with diagnostics and never remapped. Activation publishes the typed
inputs only; it does not resolve or eagerly write generated owners. The first live native reuse
captures the area's original four inputs before writing, supplied changes wait for the next native
reuse of that same owner, and release restores only dirty captured inputs on still-reachable
owners. A destroyed, replaced, or unreachable owner is diagnosed as runtime-pending rather than
claimed restored.

### Local PR03 beam-area probe

Use the same Release deployment, `ModLog`, local-only uncommitted probe, and no-hot-reload rules
as the PR04 and PR08 checks above. Example probe document:

```json
{
  "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.InventoryItemStatsPatch, StatsFramework",
  "name": "local_pr03_beam_area_probe",
  "activeType": "Manually",
  "statsPatches": [
    {
      "itemId": "PR03",
      "runtimeTuning": {
        "pr03": {
          "timeBetweenTicks": 0.5,
          "loopSeconds": 2.0,
          "unavoidable": false,
          "groundDetectionRange": 3.0
        }
      }
    }
  ]
}
```

Keep a save where PR03 is owned and can be equipped, and record the live PSM and the native
area inputs before activating anything (from a debugger/instrumentation observer or the exported
prefab defaults above). Register, activate, and deactivate with
`statspatch activate local_pr03_beam_area_probe` and
`statspatch deactivate local_pr03_beam_area_probe` in a level. Create separate local probes for
each single-field variant, explicit zero, and invalid values: one full probe can show that inputs
change, but it cannot attribute tick cadence, loop duration, dodging, and vertical placement to
individual fields. Never commit or ship a probe. Visual observations alone may not isolate every
field; when instrumentation is unavailable, record that row as not exercised instead of
inferring a live result from the unit tests.

### P10. Activation publishes only; first PR03 cast captures and writes the generated area

1. Activate the full probe while PR03 is not casting. Confirm activation itself does not mutate
   an unrelated existing area and does not change PR03's item-component `DamageAmount` (still
   55) or the shadowed prefab's `DamageAmount` (still 40).
2. Cast PR03 and observe the generated `BossSpawnedAreaAttack`. If a debugger/instrumentation
   observer is available, inspect the area before its first hooked native `OnObjectReuse`:
   originals should still be `0.28 / 1 / true / 8`; after that native reuse reads them, the four
   inputs should be `0.5 / 2 / false / 3`. Otherwise record only visible changes and mark
   unobserved fields not exercised.
3. Confirm no runtime diagnostic is logged for valid fields and that no `PR09` storm area or
   other generated area is associated with PR03.

### P11. Tick interval and loop duration reach later native uses

1. Using separate single-field probes, set `timeBetweenTicks` to a clearly different value
   (for example `0.5` versus native `0.28`) and observe the interval between native damage
   applications on a stationary target. Record tick counts over a measured window rather than
   inferring frame timing from the unit tests.
2. Separately set `loopSeconds` to a clearly different value (for example `2.0` versus native
   `1.0`) and observe how long the active beam area keeps applying ticks. Keep the cast duration
   and target conditions unchanged; PR03's cast base and native `PrayerDurationAddition` behavior
   are outside this tuning section.
3. Change a supplied value while the probe is active and the same area remains live; the changed
   input is expected to reach that owner at its next native reuse, not eagerly at activation or
   mid-tick. Record the observed timing or mark it not exercised.

### P12. Unavoidability false can be distinguished from native true

1. With the native baseline, cast PR03 on a target and record whether dodging, dashing, or
   otherwise evading the vertical beam prevents the hit under the current game conditions.
2. Activate a single-field probe with `unavoidable: false` and repeat the same movement/evasion
   trial. Confirm whether avoidance behavior differs from the native baseline; explicit `false`
   must be accepted without an omission diagnostic.
3. If timing or another game state prevents distinguishing the two outcomes, record that row as
   not exercised and leave it `PENDING`; do not claim an avoidance result from fake-host evidence.

### P13. Ground-detection range changes beam placement near a ledge

1. With native `RangeGroundDetection` 8, cast PR03 at positions near a platform edge or a height
   difference where native ground snapping is visibly observable, and record the beam's vertical
   placement relative to the Penitent and the target surface.
2. Activate a single-field probe with `groundDetectionRange: 3` (or another clearly smaller
   finite non-negative value) and repeat at the same positions. Observe whether the beam's
   ground-snap placement changes relative to the native cast. Do not attribute target damage or
   cast timing differences to this input if placement is unchanged.
3. If placement cannot be isolated visually in live play, record the row as not exercised and
   `PENDING`; prefer explicit zero or equal-original checks in P14 only when the resulting
   behavior can be observed safely.

### P14. Explicit zero/false and equal-original inputs

1. Register a local probe with an explicit `loopSeconds: 0` or `groundDetectionRange: 0` (numeric
   zero, not null or omitted), and a separate one with `unavoidable: false`. Confirm the value is
   accepted without an omission diagnostic and record what the live area actually does; extreme
   zero behavior is not assumed from static source.
2. Separately supply a value equal to the captured native input (for example
   `timeBetweenTicks: 0.28`) alongside one visibly different input. Static port behavior writes
   only supplied inputs differing from captured originals, so the equal input must not be
   attributed any behavior change; confirm deactivation restores the observed native baseline for
   the changed input.

### P15. Deactivate/revert restores live areas and future casts stay native

1. With the full probe active and a beam area confirmed live, trigger
   `statspatch deactivate local_pr03_beam_area_probe` in a level. If the live owner is still
   reachable, inspect it: dirty captured inputs should return to the native originals
   (`0.28 / 1 / true / 8` unless the probe used a different baseline) and the publication must
   be gone so future native hooks stop injecting values. Do not claim visible restoration for a
   field or owner you could not observe; record the limitation.
2. Cast PR03 again after deactivation with no probe active: tick interval, loop duration,
   unavoidability, and ground-snap placement must match the native baseline. Confirm the
   item-component `DamageAmount` is still 55 and no PR03 beam-area diagnostic appears.
3. Activate/deactivate the probe repeatedly without restarting. Each active period behaves once
   as above and each release restores the live original once; record any duplicate diagnostic,
   doubled value, or lingering override as a failure. Change level or reload while active and
   confirm a recreated native PR03 target/area is captured from its own pre-write originals; a
   lost older area must be recorded as pending below rather than expected to restore across the
   level boundary. Activate two local PR03 runtime probes and confirm only the first active
   claimant publishes, with the conflict logged.

### P16. Ownership, unknown-field, invalid-value, and other-Prayer isolation

Use locally modified probes, stopping the game between variants. Confirm `ModLog` names the item
and reason, no PR03 binding publishes for rejected tuning, generated areas stay native, and
unrelated generic changes on that entry still apply.

1. Mismatch: target `PR09` (or another native Prayer) with a `pr03` section. Expect a diagnostic
   stating the PR03 beam-area tuning is owned only by native Prayer PR03 and that native Prayer
   ids are never remapped.
2. Non-Prayer: target an item such as `RB01` with the same section. Expect `runtime tuning is
   valid only on a native Prayer`.
3. Unknown field: include `"damageAmount": 99` or `"areaPrefabDamage": 99` inside `pr03`. Expect
   an `unsupported PR03 runtime tuning field(s)` diagnostic naming the field(s) and `never
   remapped`; it must not act as an alias, damage override, or omission.
4. Invalid typed value: use a negative number such as `timeBetweenTicks: -1`, `loopSeconds: -1`,
   or `groundDetectionRange: -1`, and any non-finite JSON value the reader accepts. Expect a
   diagnostic naming the PR03 beam-area state/field and a finite, non-negative requirement; no
   host read or write occurs.
5. With a valid PR03 probe active, cast PR09 and other Prayers and trigger ordinary boss attacks
   that use `BossSpawnedAreaAttack`. Confirm their native behavior and counts are unchanged, no
   area is associated with PR03 outside the PR03 beam-spawn scope, and no PR03 host read/write
   diagnostic appears for them.

### P17. Destroyed, replaced, or unreachable beam-area owner is runtime-pending

Do not manufacture this by editing save data. If a natural transition or debugger-aided
inspection during ordinary play can show a captured `BossSpawnedAreaAttack` destroyed or
unreachable before release, deactivate or let the next relevant native reuse observe it. Expect
a diagnostic naming `PR03`, `beam-area tick interval, loop duration, unavoidability and
ground-detection range`, the lost owner, and `runtime result is pending.` Any still-live owner
must be restored to its captured dirty inputs, while the overall release/result is reported as
pending, never as full restoration. The publication must be gone and future casts must not
receive new injections. If one lost owner occurs while another remains live or a replacement is
later captured, record the live owner's observed behavior and note that the earlier pending
record remains. If this cannot be observed in live play, record `PENDING`; fake-host tests cover
the branch only.

## PR12 raw radial inputs and delay decay (ticket #173; live evidence PENDING for #175)

**Status: PENDING.** No live-game observation was made for #173. Its Release build, Values
round-trip/read/write tests, fake-host lifecycle and precedence tests, and synthetic iterator tests
are automated evidence only. They do not prove a native PR12 cast, Unity coroutine scheduling,
damage to an actual enemy, or restoration in a running game.

The #173 worker implements the raw radial Values and coefficient; #175 owns scoped in-game evidence.
The following rows must be executed and recorded by that live pass (or another authorized tester):

- [ ] **PR12-L1 — Fresh addition and radial damage.** Add a fresh PR12 `PenitentAreaAttackValues`
  with distinct finite non-negative `attackRangeRadius`, `rawDamage`, `delayBetweenHitsSeconds`,
  `slowTimeDuration`, `force`, `unavoidable`, and a valid `damageType`; verify the live component
  reflects them, explicit zeros/false are distinguishable from omission, and an enemy inside the
  new radius but outside the original radius is damaged. Raw-only `rawDamage` should follow PR12's
  native seeded efficiency `0.5`: `Amount × (1 + 0.5 × (PSM − 1))`, so raw 210 is expected to give
  315 at PSM 2 and 420 at PSM 3, and raw zero an explicit final zero. Observe raw-only `rawDamage`
  and explicit `hitData` separately; confirm explicit `hitData`, including zero or an
  efficiency-only object, masks raw and keeps its efficiency or the seeded `0.5`. With neither an
  effective raw amount nor final hit data, retain the original hit; invalid raw must not drive it.
  Values for `DamageElement`, masks, references, sound and curves are not authored. These are
  expectations for the PENDING live check, not observations.
- [ ] **PR12-L2 — Delay progression and slow time.** With at least three accepted targets, compare
  default/omitted tuning against explicit positive and zero `runtimeTuning.pr12.delayDecayCoefficient`;
  observe the accepted-target wait progression and `slowTimeDuration` separately. Confirm the
  coefficient changes only this native coroutine's per-target wait decay and does not rewrite the
  global slow-time system or another Prayer's timing.
- [ ] **PR12-L3 — Restoration and consumed targets.** Deactivate/revert and confirm changed radial
  fields, captured native inspector inputs (including excluded `DamageElement`, mask/reference/sound/
  curve fields), and timing return to their captured/native behavior. Confirm a target already
  damaged in an earlier cast is not retroactively changed. If live timing/restoration cannot be
  observed, leave the row **PENDING** rather than inferring a pass from automated tests.
- [ ] **PR12-L4 — Validation.** Supply an undefined damage type and unsafe numeric inputs on a fresh
  addition; record the diagnostic, no write of the invalid field, and preservation of valid siblings.
  Recreated/reverted snapshots must retain captured native restoration.

## PR07 multishot controller inputs (ticket #171, live evidence deferred to #175)

### Static evidence and scope

`PenitentMultishotEffect.OnApplyEffect` reads `PrayerUse.multishotPrayer` (`BossInstantProjectileAttack`) in the Penitent prefab: `areaWidth: 2`, `maxRange: 15`, `slowTimeDuration: 0.3`, `canBeParried: false`, and a shadowed attack-prefab `damage: 50`. The effect's own native `DamageAmount` is 90 and its coroutine runs three shots 0.15 s apart with the native `Random.Range` vertical offset on later shots only. Typed `runtimeTuning.pr07` exposes only `areaWidth`, `maxRange`, `slowTimeDuration`, `canBeParried`, and `verticalSpread`; the shadowed default damage, shot count/delay, shot sound and hit data are not fields of this section. Numeric values must be finite and non-negative (zero explicit), `canBeParried` is nullable boolean (explicit `false` active), unknown fields and wrong-owner/non-Prayer declarations are diagnosed without writes. `verticalSpread` is a symmetric magnitude for the existing later-shot random offset; zero removes only that offset and never changes the first shot, shot count, inter-shot delay, native random distribution or projectile. The port captures `slowTimeDuration`, `shotSound`, `_hitStrength`, `_hit`, `areaWidth`, `maxRange`, and `canBeParried` before any write; supplied non-null tuning is written only inside each synchronous native `Shoot` scope and restored in `finally`. A tuning-only publication keeps native `_hitStrength` and `_hit`; with an active PR07 Values route the existing hit rebuild behavior applies. Raw beam damage is the separate `PenitentMultishotEffectValues.rawDamage` input covered in the hit-route document.

### Local PR07 probe for a future live run

Use the same Release deployment, `ModLog`, local-only uncommitted probe and no-hot-reload rules as the sections above. Keep a save with PR07 (Lorquiana) owned and a controlled enemy target. Record native observer values before activation: `multishotPrayer.areaWidth`, `maxRange`, `slowTimeDuration`, `canBeParried`, `shotSound`, `_hitStrength`, `_hit`; and the effect's `DamageAmount`. Example tuning-only document:

```json
{
  "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.InventoryItemStatsPatch, StatsFramework",
  "name": "local_pr07_multishot_tuning_probe",
  "activeType": "Manually",
  "statsPatches": [
    {
      "itemId": "PR07",
      "runtimeTuning": {
        "pr07": {
          "areaWidth": 3.5,
          "maxRange": 22.0,
          "slowTimeDuration": 1.25,
          "canBeParried": true,
          "verticalSpread": 2.0
        }
      }
    }
  ]
}
```

Register with `statspatch list`, activate with `statspatch activate local_pr07_multishot_tuning_probe` and deactivate with `statspatch deactivate local_pr07_multishot_tuning_probe` in a level. Use separate probe names for partial/explicit-zero or Values-composed variants and activate only one at a time. Formulas and expected values below are static/automated expectations, not observations.

### M1. Scoped geometry, parryability, slow time and spread

1. With the example tuning-only probe active, cast PR07 at the controlled target. Observe at a debugger breakpoint inside the synchronous `BossInstantProjectileAttack.Shoot` that `areaWidth` is 3.5, `maxRange` is 22, `slowTimeDuration` is 1.25, and `canBeParried` is true. Confirm native hit strength and `_hit` remain the original live values (tuning-only preserves them). Between shots and immediately after `Shoot`/after cast, confirm all observed controller fields again equal the recorded native originals, and another attack/consumer reads those originals between scopes. Observe the first shot position/direction offset is unchanged and record the later-shot vertical offsets; they should lie in the native random distribution over `[-2, 2]` and be centered symmetrically in magnitude. Do not claim observed randomness from automated tests alone.
2. Cast a `verticalSpread: 0` variant: later offsets should be zero while first shot, shot count, delay and native random source usage are not replaced. Cast a `verticalSpread` omitted or `1` variant to compare native later-shot range. If range/width/parry impact cannot be isolated in live play, record `PENDING` for that observable and do not infer it from smoke rendering alone.

### M2. Explicit zero, partial composition and Values compatibility

1. Use a partial variant (for example only `slowTimeDuration: 0` and `canBeParried: false`, all other keys omitted). Confirm zero/false reach the controller inside `Shoot` while omitted fields retain captured originals, and all fields restore outside. Do not mistake explicit zero for omission.
2. Combine `runtimeTuning.pr07` with a PR07 Values addition that supplies distinct `slowTimeDuration`, `beamsCount`, `delayBetweenHitsSeconds`, `beamShootSound`, `rawDamage` and/or `hitData`: at the same shot confirm tuning `slowTimeDuration` wins, tuning geometry/parry apply, Values shot count/delay/sound and damage/hit semantics remain compatible, and originals restore after each shot. A raw-only Values addition retains PR07's native seeded efficiency `0.35` and yields `rawDamage × (1 + 0.35 × (PSM − 1))` under native-equivalent `damage × (1 + efficiency × (PSM − 1))` (raw 90 at PSM 2 → 121.5, not 180); explicit `hitData` damage/multiplier/zero wins over raw; neither keeps the legacy unscaled fresh attack-component result. Live proof of those hit amounts belongs to R12-R15 in the hit-route document.

### M3. Deactivate/revert restoration and next-use behavior

1. Deactivate `local_pr07_multishot_tuning_probe` after a completed cast and cast PR07 again: controller fields must equal native originals before, inside a shot after restoration, and after cast, and the new cast follows vanilla behavior. Attempt deactivation during the delay between shots and (with debugger timing) while a shot's synchronous `Shoot` scope is open; the open shot finishes its native read before deferred restore, later shots stop at the next `TryBeginPR07MultishotShot`, and the controller is restored to originals once the scope ends. Record exact scope timing, because automated fake-host tests cannot prove live coroutine timing.
2. Repeat activate/deactivate at least three times without restarting and verify idempotence (second apply/release does not recapture projected values or accumulate). Confirm unrelated Prayers/attacks keep their native controllers. If no natural lost/destroyed controller is observable, record the lost-owner branch `PENDING`; fake-host tests cover the pending diagnostic only.

### M4. Validation and ownership diagnostics

Activate local-only rejected variants on PR07 and on another Prayer (for example `pr07` on PR09 or a non-Prayer), and unknown PR07 fields (for example `damage` from the shadowed attack prefab, `beamsCount` or `shotDelay`) or invalid negatives/NaN/infinity if JSON admits them. Expect diagnostics without remapping IDs and without host writes; the attack prefab's shadowed default damage is not an independent knob. Record exact `ModLog` diagnostics and confirm native controller fields remain unchanged.



## PR14 generated projectile inputs (ticket #174) {#pr14-generated-projectile-inputs-ticket-174}

### Static evidence and scope

Static evidence from the decompiled game source and exported prefabs (read outside this
repository, not executable evidence):

- PR14's native `PenitentCrawlerOrbsEffect` spawns right and left crawler projectiles through
  `BossStraightProjectileAttack.Shoot`. The exported attack uses `projectileSpeed: 16` and
  `poolSize: 2`; `Shoot` initializes the generated projectile with the attack's speed before
  applying hit strength/damage. The `CrawlerBullet_Base` prefab's `damage: 28` is shadowed by the
  effect's own damage path and is not an authorable raw or tuning source. Pool capacity is
  structural and not modeled.
- The generated `ProjectileWeapon`/`StraightProjectile` prefab carries `multiHit: true`,
  `numberOfHits: 3`, `timeToLive: 2`, `unavoidable: true`, and crawler `acceleration: (-8, 0)`.
  Native `ProjectileWeapon.OnObjectReuse` assigns the hit budget from `numberOfHits`, subscribes
  life-ended handling, resets TTL and calls `CreateHit`. The effective `unavoidable` value is written before that native call; when the PR14 hit route has damage inputs, its custom hit then starts from this freshly created native `weaponHit` through `PR14OrbHitComposition`, preserving the native unavoidability value unless explicit `hitData.hitValues.unavoidable` overrides it. Native initialization rewrites the
  projectile velocity from the attack's base speed on every use. Native `OnStart` subscribes the
  stay handler only when the prefab's initial `multiHit` is true, while `AttackArea_OnStay`
  performs its attack without rechecking that field.
- The three always-declared hooks are `ProjectileWeapon_OnObjectReuse_PR14GeneratedOwner_Patch`
  (prefix before native reuse), `StraightProjectile_Init_PR14GeneratedOwner_Patch` (postfix
  after native initialization) and `ProjectileWeapon_AttackArea_OnStay_PR14GeneratedOwner_Patch`
  (prefix on the stay handler). They act only while the PR14 hit patch has opened its transient
  spawn scope and a `runtimeTuning.pr14` binding is published for the native PR14 target.
  Outside that scope or without a publication they perform no read, write or diagnostic; other
  consumers of these shared native classes stay native. Unit tests fake the host and invoke the
  port/hooks' logic directly; they do not execute Harmony or create Unity projectiles.

The typed JSON section is owned only by native PR14 and accepts six independently nullable
inputs: `projectileSpeed` (`float?`), `multiHit` (`bool?`), `numberOfHits` (`int?`),
`timeToLive` (`float?`), `unavoidable` (`bool?`), and `acceleration` with nullable `x` and `y`
floats. Speed and lifetime require finite, non-negative values; hit count requires a
non-negative integer; acceleration axes require finite numbers and may be negative or zero. An
explicit zero or `false` is supplied, while omission or `null` keeps the captured native input.
No balance upper bound is imposed. Unknown fields (including `poolSize`, `damage` or
`basePrayerDamage`), unknown acceleration fields, wrong-Prayer declarations (for example on
PR09), non-Prayer declarations, invalid values and conflicting owners are rejected with concrete
diagnostics and never remapped. Activation publishes the checked inputs only: it resolves no
projectile and performs no native write. The generated-projectile binding is independent of
Values `rawDamage` persistence and hit-damage precedence, which are documented in the hit-route
verification page above.

### Local PR14 projectile probe

Use the same Release deployment, `ModLog`, local-only uncommitted probe and no-hot-reload rules
as the PR04/PR03 checks above. Example probe document:

```json
{
  "$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.InventoryItemStatsPatch, StatsFramework",
  "name": "local_pr14_projectile_probe",
  "activeType": "Manually",
  "statsPatches": [
    {
      "itemId": "PR14",
      "runtimeTuning": {
        "pr14": {
          "projectileSpeed": 8.0,
          "multiHit": false,
          "numberOfHits": 2,
          "timeToLive": 4.0,
          "unavoidable": false,
          "acceleration": { "x": -4.0, "y": 1.0 }
        }
      }
    }
  ]
}
```

Keep a save where PR14 (Verdiales of the Forsaken Hamlet) is owned and can be equipped. Record
the live PSM and native attack/projectile fields before activating anything, using debugger or
instrumentation observation where available. Register, activate and deactivate with
`statspatch activate local_pr14_projectile_probe` and
`statspatch deactivate local_pr14_projectile_probe` in a level. Create separate named local
probes for single-field variants, partial omission, explicit zero/false, invalid inputs and
conflicting owners; never commit or ship one. One full probe demonstrates combined behavior but
cannot attribute individual speed, acceleration, hit-budget, lifetime and unavoidability
effects. Record timing/collision limitations as not observed rather than inferring them from
unit tests; all projectile-timing observations remain `PENDING`.

### PR14-1. Omitted section, individual omitted keys, explicit zero/false and equal originals

1. Activate a PR14 probe whose `runtimeTuning.pr14` is omitted, null or `{}` and cast PR14.
   Activation and the cast must leave native projectiles as before: both directions use speed
   16, multi-hit behavior, hit count 3, lifetime 2, unavoidability true and acceleration
   `(-8, 0)`. Omit individual keys in separate partial probes and confirm each omitted native
   input is preserved while supplied siblings take effect.
2. Supply explicit numeric zero or boolean `false` where natively valid (for example speed 0,
   acceleration axes 0, `multiHit: false`, `unavoidable: false`) and confirm these are supplied
   values, distinct from omission. Supply values equal to captured natives and confirm no
   effective field changes or restore is needed. Numbers and booleans must keep their JSON
   types; malformed shapes are rejected without replacing native inputs.

### PR14-2. Activation publishes only; first PR14 spawn captures and applies both directions

1. Activate the full probe while PR14 is not casting. Confirm activation does not mutate an
   unrelated projectile already in the world, another Prayer, or the shared attack prefab
   defaults. No generated projectile should enter the ledger before PR14's hit route spawns one
   inside its transitively opened scope.
2. Cast PR14 and observe both right and left generated projectiles. With instrumentation, each
   orb should be captured by reference on its first native reuse and show its supplied effective
   inputs after the sync hooks; native-then-override ordering matters because initialization and
   reuse rewrite parts of the state. Visually confirm both directions differ from native as
   predicted by separate probes, and record any direction that cannot be isolated.
3. Cast again so multiple live/pooled orbs exist across successive casts. Each reference keeps
   its own original/applied state; changing or releasing the binding must not alias another
   orb's state. Record the number of distinct live owners observed and whether pooling reused a
   reference or produced another one.

### PR14-3. Speed and acceleration change movement only at native spawn/use

1. Use separate single-field probes for `projectileSpeed` (for example 8 versus native 16) and
   for `acceleration` (for example `x: -4`, or partial `y: 1` with omitted `x` retaining
   `-8`). With timing instrumentation, confirm supplied speed is visible in the newly
   initialized/reused projectile's velocity, and supplied acceleration components drive native
   movement on subsequent frames. Native initialization rewrites velocity on every use, so an
   override must be re-applied on the next use of the same pooled owner rather than only on its
   first capture.
2. Confirm right and left directions remain native PR14's directions and spawn count; no new
   projectile type, targeting rule, spawn pattern or direction behavior is authored. Observe a
   different Prayer that happens to use shared projectile classes (or an unrelated world
   projectile) and confirm it keeps its native speed/acceleration and is not diagnosed as a
   PR14 owner. Record measured path/timing only if actually observed; trajectory timing is
   unobserved until then and remains `PENDING`.

### PR14-4. Hit multiplicity and hit count reach later native uses

1. Using separate probes, change `multiHit` to false and `numberOfHits` to a clearly different
   non-negative value (for example 2 and then 1). At the next PR14 spawn/use, inspect the
   native weapon's hit budget/configuration before collisions and observe how many projectile
   hits are applied to a controlled target or target formation. With native multi-plus-three
   behavior, `multiHit: false` must suppress repeat attacks for that tracked orb; changing the
   count alone bounds how many hits the reused orb can deliver.
2. Record actual hit applications and timing, including whether a target is struck more than
   once. The stay suppression is intentionally narrow: it applies only to a tracked PR14 orb
   whose effective changed `multiHit` is false and whose captured dirty bit says the value
   differs from its native original. Confirm an unrelated projectile with native multi-hit is
   unaffected, an unchanged true input stays native, and releasing/reapplying restores native
   multi-hit behavior for subsequent uses. Do not claim a live count from inspection of only
   the serialized field.

### PR14-5. Lifetime and unavoidability are observable natively

1. Use separate `timeToLive` probes (shorter and longer than native 2, for example 4) and
   confirm at the next native reuse that the lifetime is reset from the effective value and
   the orb persists for the correspondingly longer interval before life-ended cleanup.
   Explicit zero is supplied; whether it creates an immediately expired/never-spawning orb
   must be recorded from live observation, not assumed from fake-host tests. Measure elapsed
   time or frame counts and report timing limitations.
2. Use `unavoidable: false` versus omission/true and observe the created hit or target reaction.
   Confirm the native unavoidability flag is read when the native hit is created and survives the PR14 custom-hit composition for raw-only or explicit-damage casts; explicit `hitData.hitValues.unavoidable` must win instead. The value can be
   distinguished from the native true value; if dodge behavior cannot be isolated, record only
   the directly observed hit flag or mark the behavioral row not exercised. Partial probes must
   not disturb omitted sibling inputs.

### PR14-6. Published changes wait for the next spawn/use; already-fired projectiles do not replay

1. Cast PR14 under a native or one-input probe, then while an orb is already flying activate,
   update or remove a different effective projectile input. Confirm the already-fired projectile
   does not have its hit result, hit budget or movement retroactively replayed by publication.
   The native reuse hooks run at spawn/reuse inside the route scope, not merely because a
   binding was acquired.
2. Observe the next PR14 cast/use, including reuse of the same pooled reference, and confirm
   the updated supplied inputs take effect there. Record which object reference was reused,
   whether the earlier in-flight orb reached native lifetime/cleanup, and any instrumentation
   showing the next-use boundary. Do not attribute behavior of an orb already in flight to a
   newly published override.

### PR14-7. Capture, deactivate/revert restore, repeated lifecycle and conflicts

1. With the full probe active and generated orbs observed as changed, deactivate it in a
   level. The publication is removed first; still-live owners must restore only their captured
   dirty originals (for example speed 16, multi-hit true, count 3, lifetime 2, unavoidability
   true and acceleration `(-8, 0)`), while unmodified/omitted values need no write. Cast again
   and confirm newly generated native PR14 orbs behave as before with no lingering override.
   Observe carefully whether restoration on a still-flying orb affects its current movement or
   cleanup; record the first-hand result, and do not claim already-applied damage was replayed
   or rolled back.
2. Repeat activate/cast/deactivate several times, including release followed by reacquire of
   identical inputs and then a changed input. Confirm apply is idempotent, no effective original
   is overwritten by a supplied value, updates still wait for next use, and no duplicate or
   accumulating diagnostics appear. With a probe active, change level/reload and cast on the
   recreated Prayer target; record re-capture behavior or an explicit pending transition rather
   than claiming restoration across loading. Activate two conflicting PR14 tuning probes and
   confirm the first active claimant owns the binding with a conflict diagnostic; after its
   deactivation the remaining claimant can publish on a later pass.

### PR14-8. Wrong owner, unknown fields and invalid values are diagnosed without writes

1. Register separate invalid local probes: PR14 tuning with an unknown top-level field (for
   example `poolSize` or `damage`), an unknown acceleration field, a wrong-Prayer owner such as
   `PR09`, and a non-Prayer item. Each must be rejected with a concrete diagnostic naming the
   ownership/field problem; no binding publishes, no native projectile fields are written and
   unrelated valid patches are not blocked or remapped.
2. Test negative or non-finite speed/lifetime (for example `-1`, NaN/Infinity if expressible),
   a negative or non-integer hit count (for example `-1`, `1.5`), and non-finite acceleration
   components. Reject the invalid declaration without partial publication or writes. Explicit
   zero speed/lifetime/count or zero/negative finite acceleration is valid per static gates;
   record the distinction between invalid input and a native zero-valued outcome. Never infer
   live behavior from the diagnostic alone; also confirm the native fields remain untouched.

### PR14-9. Lost owners are pending; structural fields stay out of reach

1. With at least two tracked PR14 orbs, let one be destroyed/unloaded/replaced or made
   unreachable before release, or let the next reuse observe that its captured owner is no
   longer alive. Expect a `PR14` diagnostic describing `projectile speed, hit multiplicity, hit
   count, lifetime, unavoidability and acceleration` and a pending runtime result; the lost
   reference is removed from the ledger, never written, revived, rebound or claimed restored.
   A still-live sibling must restore normally, while the overall release result remains
   pending because of the lost owner. Record exact `ModLog` text and live sibling behavior.
2. Confirm attack `poolSize: 2` and shadowed prefab damage 28 are never authored: no probe
   changes pool capacity or raw hit damage through `runtimeTuning.pr14`, no new projectile type
   or spawn pattern appears, and raw orb damage is verified only through the separate Values /
   hit-route probes. If the lost-owner branch cannot be induced in live play, leave PR14-9
   `PENDING` with the limitation; fake-host coverage does not upgrade it to live evidence.

### Automated boundary for #174

The Release run covers `PR14RawOrbValuesTests.cs`, `PR14GeneratedOwnerBindingTests.cs`, `PR14EffectiveHitTests.cs`, and hook metadata plus patch-IL checks in `PR14GeneratedOwnerContractTests.cs`. `PR14EffectiveHitTests` calls the production `PR14OrbHitComposition` with a real `Hit` baseline stored in the native `weaponHit` field and a resolved-damage overload, pinning raw-only native-unavoidable preservation, tuning `false`/`true` composition on the spawned fake orb, explicit hit-data unavoidability override, and explicit damage/multiplier/zero precedence. The IL contract requires the patch to call the baseline factory and not no-original `CreateHit()`.
The latter uses the fake runtime host to pin JSON round-trip/null omission and explicit
zero/false, invalid/wrong-owner/unknown diagnostics, no eager writes on acquire, both spawn
directions and multiple live owners, speed re-read/reapplication after native initialization,
hit-budget/lifetime/unavoidability/acceleration capture and write order, next-spawn/use defer,
narrow multi-hit suppression, dirty capture/restore, isolation, idempotence, conflict handling
and lost/destroyed owner diagnostics. These are automated checks only: they do not load Unity,
execute Harmony, measure projectile speed/flight/collision timing, or prove in-game behavior.
All PR14-1–PR14-9 live rows are `PENDING`; observed projectile timing is unobserved and remains
pending for a future tester.

## PR09 generated storm-area inputs (ticket #172)

### Static evidence and scope

Static evidence from the decompiled game source and exported prefabs (read outside this
repository, not executable evidence):

- PR09's generated storm areas are native `BossSpawnedAreaAttack` instances. The exported
  `Assets/Prefab/PenitentTarantoDivineLight.prefab` carries `DamageAmount: 20`,
  `timeBetweenTicks: 0.12`, `loopSeconds: 0.5`, and `unavoidable: 1`. The exported
  `PenitentDivineLightEffect` serializes `beansCount: 4`, `randMaxX: 10`, `randMaxY: 5`, and
  `DamageAmount: 30`; those are dead effect fields, not the generated area, and remain untouched.
  The shared `BossAreaSummonAttack.poolSize: 20` is never written.
- The custom PR09 path in `InstantiateLightningBoltWithCustomHit` opens the generated-area spawn
  scope only around synchronous `PoolManager.Instance.ReuseObject` in `try`/`finally`. The
  always-declared `BossAreaSummonAttack_InstantiateArea_PR09GeneratedOwner_Patch` opens the same
  scope around the native private `InstantiateArea` coroutine step with a prefix/finalizer pair
  only when its controller is the live bound PR09 controller and a PR09 area binding is
  published. No PR09 scope spans a yield. The always-declared
  `BossSpawnedAreaAttack_OnObjectReuse_PR09GeneratedOwner_Patch` calls
  `SynchronizePR09GeneratedAreaOnReuse` from the native `OnObjectReuse` prefix; it has an effect
  only inside a PR09 generated-area spawn scope with a published binding. With no binding or
  outside that scope it performs no read, write, or diagnostic, so PR03 beam areas, other
  Prayers, and boss attacks remain native.
- `runtimeTuning.pr09` accepts only optional `damage` (`float?`), `timeBetweenTicks` (`float?`),
  `loopSeconds` (`float?`), and `unavoidable` (`bool?`). `damage` maps to the generated area's
  native public `DamageAmount`, not the dead effect's `DamageAmount`; the other inputs map to
  the native fields of the same names. Each numeric input must be finite and non-negative;
  explicit zero or `false` is supplied, and omission or `null` keeps the captured native input.
  The framework adds no balance upper bound. Unknown fields (including `beansCount`, `randMaxX`,
  `randMaxY`, `DamageAmount`, or `poolSize`), wrong-Prayer declarations, and non-Prayer
  declarations are rejected with diagnostics and never remapped.
- Activation only publishes the typed inputs; it does not resolve or eagerly write generated
  owners. On the first reuse inside a PR09 scope, the port captures the area's original four
  inputs before writing only supplied inputs differing from those originals. The binding is
  keyed by generated-owner identity, so multiple live storm areas are independent; an override
  change reaches that owner at its next native reuse without recapturing the already-modified
  value. Release restores only dirty captured inputs on still-reachable owners. An owner that is
  destroyed, replaced, or unreachable is diagnosed as runtime-pending rather than claimed
  restored; still-live owners must restore while the overall result remains pending.
- Raw-area-damage precedence and the explicit `hitData` mask are described and exercised in
  [PR09 raw storm-area damage checks R12-R16](prayer-hit-route-runtime-in-game-verification.md#pr09-raw-storm-area-damage-and-explicit-hitdata-precedence-ticket-172).
  `damage` still writes the generated area's native input when explicit `hitData` masks raw in
  the hit calculation. The actual custom hit path calls `CreatePR09GeneratedAreaHit` after the
  vanilla component creates its hit: with no effective `FinalDamage`, it uses the generated-owner
  ledger's captured original area damage (fresh-area 20) as the baseline instead of the transiently
  tuned `vanillaHit` copy. Thus neither input keeps 20 at strength 1 unscaled, and explicit
  efficiency-only or `finalMultiplier`-only `hitData` also builds a 20 unscaled hit even while the
  native generated area still reads tuning `DamageAmount: 30`; masked raw damage does not leak
  through the actual hit construction. Explicit `hitValues.damageAmount` and non-null `FinalDamage`
  retain precedence over that fallback. Those hit results are PENDING here as well as in that
  document.

Unit tests fake the host and call the port directly; they do not execute Harmony or create real
storm areas in Unity. The exported prefab values and fake-host behavior are not live observations.

### Local PR09 storm-area probe

Use the same Release deployment, `ModLog`, save owning PR09, local-only uncommitted probe, and
no-hot-reload rules as the PR03 checks above. Extend a PR09 Values probe with this independent
`runtimeTuning` block (a `runtimeTuning`-only entry publishes this binding but does not by itself
activate the PR09 Values/hit route):

```json
"runtimeTuning": {
  "pr09": {
    "damage": 30,
    "timeBetweenTicks": 0.25,
    "loopSeconds": 1.25,
    "unavoidable": false
  }
}
```

Record the native controller baseline, native generated-area baseline (`20 / 0.12 / 0.5 / true`
above), live PSM, and serialized dead effect fields before activation. Register, activate, and
deactivate with `statspatch activate local_pr09_storm_area_probe` and
`statspatch deactivate local_pr09_storm_area_probe` in a level. Create separate local probes for
single-field variants, explicit zero/false, explicit `hitData`, and invalid values; never commit
or ship a probe. When instrumentation is unavailable, mark only the visibly observable effect
and record the rest as not exercised rather than inferring a live result from unit tests.

### P18. Activation publishes only; first PR09 cast captures and writes generated areas

1. Activate the probe while PR09 is not casting. Confirm activation itself does not mutate an
   unrelated existing area and does not change the dead `PenitentDivineLightEffect` fields
   (`4 / 10 / 5 / 30`) or native controller inputs when only `runtimeTuning.pr09` is supplied.
2. Cast PR09 and observe a generated `BossSpawnedAreaAttack`. If a debugger/instrumentation
   observer is available, inspect an area before its first hooked native `OnObjectReuse` and
   after that reuse reads it: supplied inputs should move to `30 / 0.25 / 1.25 / false` from
   captured `20 / 0.12 / 0.5 / true`. Confirm the dead effect fields remain unchanged.
3. Confirm no runtime diagnostic is logged for valid inputs and that PR03 beam areas or ordinary
   boss areas are not associated with this PR09 binding. If field-level observation is not
   possible, record only visible changes and leave unobserved fields not exercised.

### P19. Tick interval, loop duration and unavoidability reach generated-area uses

1. Using separate single-field probes, change `timeBetweenTicks` to a clearly different value
   (for example `0.25` versus native `0.12`) and observe native damage applications on a
   stationary target over a measured window; do not infer cadence from fake-host unit tests.
2. Separately set `loopSeconds` to a clearly different value (for example `1.25` versus native
   `0.5`) and observe how long the generated area keeps applying ticks, keeping cast and target
   conditions unchanged. Separately set `unavoidable: false` and repeat the same dodge/dash trial
   used for the native baseline; if timing or another game state prevents distinguishing dodge
   outcomes, record PENDING rather than claiming a result from static source.
3. Change a supplied input while the probe is active and the same area remains live; the changed
   input should reach that owner at its next native reuse, not eagerly mid-tick. Record observed
   timing or mark it not exercised.

### P20. Raw PR09 area damage, explicit hitData masking and legacy fallback

Follow R12–R14 in [the hit-route verification document](prayer-hit-route-runtime-in-game-verification.md#pr09-raw-storm-area-damage-and-explicit-hitdata-precedence-ticket-172):
raw-only `damage: 30` should write generated-area native `DamageAmount` and yield `30 × PSM`;
raw zero yields 0; explicit Values `hitData` (including zero or multiplier-only) masks raw;
neither raw nor `hitData` keeps the fresh area's 20 unscaled; and non-damage area inputs still
apply without turning into raw hit damage. In particular, with efficiency-only or
`finalMultiplier`-only `hitData` and raw `damage: 30`, distinguish the native area field (still 30)
from the actual built hit (captured original 20 at strength 1 unscaled, never 30). Record PSM,
observed hit values, and any mismatch; these rows have not been run live.

### P21. Explicit zero/false and equal-original inputs

1. Register a local probe with explicit `damage: 0`, `timeBetweenTicks: 0`, or `loopSeconds: 0`
   (numeric zero, not null/omitted), and a separate one with `unavoidable: false`. Confirm the
   value is accepted without an omission diagnostic and record what the live generated area
   actually does; extreme zero behavior is not assumed from static source.
2. Separately supply a value equal to the captured native input (for example
   `timeBetweenTicks: 0.12`) alongside one visibly different input. Static port behavior writes
   only supplied inputs differing from captured originals, so the equal input must not be
   attributed any behavior change; confirm deactivation restores the observed native baseline
   for the changed input.

### P22. Deactivate/revert restores PR09 storm areas and future casts stay native

1. With the probe active and a generated area confirmed live, trigger
   `statspatch deactivate local_pr09_storm_area_probe` in a level. If the live owner is still
   reachable, inspect it: changed captured inputs should return to their native originals and the
   publication must be gone so later reuse stops injecting values. Do not claim restoration for
   an owner or field you could not observe.
2. Cast PR09 again with no probe active: native `20 × PSM` returns and generated areas show no
   lingering raw, damage, tick, loop or unavoidability override. Activate/deactivate repeatedly
   without restarting; each period applies once and releases restore once. Record any duplicate
   diagnostic, doubled value, or lingering override as a failure.
3. Change level or reload while active and confirm a recreated target/area is captured from its
   own pre-write originals. A lost older owner must be recorded as pending below rather than
   expected to restore across the level boundary. Activate two local PR09 runtime probes and
   confirm only the first active claimant publishes, with a conflict diagnostic.

### P23. PR09 ownership, unknown/invalid values, pool diagnosis and other-consumer isolation

Use locally modified probes, stopping the game between variants. Confirm `ModLog` names the item
and reason, no PR09 binding publishes for rejected tuning, generated areas stay native, and
unrelated generic changes on that entry still apply.

1. Mismatch: target `PR03` (or another native Prayer) with a `pr09` section. Expect a diagnostic
   stating the PR09 generated storm-area tuning is owned only by native Prayer PR09 and that
   native Prayer ids are never remapped.
2. Non-Prayer: target an item such as `RB01` with the same section. Expect `runtime tuning is
   valid only on a native Prayer`.
3. Unknown field: include `"damageAmount": 99`, `"DamageAmount": 99`, `"poolSize": 30`,
   `"beansCount": 9`, `"randMaxX": 99`, or `"randMaxY": 99` inside `pr09`. Expect an
   `unsupported PR09 runtime tuning field(s)` diagnostic naming the sorted field(s) and `never
   remapped`; it must not act as an alias, dead-field override, or omission.
4. Invalid typed value: use a negative number such as `damage: -1`, `timeBetweenTicks: -1`, or
   `loopSeconds: -1`, and any non-finite value the reader accepts. Expect a diagnostic naming the
   PR09 generated storm-area state/field and a finite, non-negative requirement; no host read or
   write occurs.
5. With a valid PR09 runtime probe active, cast PR03 and other Prayers and trigger ordinary boss
   attacks that use `BossSpawnedAreaAttack`. Confirm their native behavior and fields are
   unchanged and no area is associated with PR09 outside the PR09 scopes. With valid PR03 beam
   tuning active, cast PR09 and confirm the same isolation in the other direction. Confirm no
   PR09 scope spans a coroutine yield in either path.
6. With a PR09 count increase that makes the existing derived pool differ (for example count 30
   against live `poolSize: 20`), confirm the existing reach diagnostic appears and neither
   `poolSize` nor the live pool is changed. The generated-area ledger never resizes the pool.

### P24. Destroyed, replaced, or unreachable PR09 storm-area owner is runtime-pending

Do not manufacture this by editing save data. If a natural transition or debugger-aided
inspection during ordinary play can show a captured `BossSpawnedAreaAttack` destroyed or
unreachable before release, deactivate or let the next relevant native reuse observe it. Expect
a diagnostic naming `PR09`, `generated storm-area damage, tick interval, loop duration and
unavoidability`, the lost owner, and `runtime result is pending.` Any still-live generated area
must be restored to its captured dirty inputs, while the overall release/result is reported as
pending, never as full restoration. The publication must be gone and future casts must not
receive new injections. If one lost owner occurs while another remains live or a replacement is
later captured, record the live owner's observed behavior and note that the earlier pending
record remains. If this cannot be observed in live play, record `PENDING`; fake-host tests cover
the branch only.

## Evidence record to fill when a player runs this

| Field | Value |
| --- | --- |
| Date / tester | PENDING |
| Game build / save | PENDING |
| Mod build (Release commit/artifact) | PENDING |
| Probe patch names and JSON | PENDING |
| ModLog path | PENDING |
| R1-R9 observed results and any deviations | PENDING |
| G1-G6 observed results and any deviations | PENDING |
| N1-N9 observed PR201 generated-portal numeric behavior and any deviations (#167) | PENDING |
| P1-P17 observed PR08 shield-system and child-Strength behavior and any deviations (#163/#164) | PENDING |
| A1-A9 observed PR101 guardian behavior and any deviations (#166) | PENDING |
| T1-T8 observed PR203 trap-loop behavior and any deviations (#169) | PENDING |
| P10-P17 observed PR03 beam-area capture, tick/loop/unavoidable/range behavior, restore, isolation, validation and pending-owner results | PENDING |
| M1-M4 observed PR07 multishot controller geometry, slow time, parryability, later-shot spread, capture/restore, tuning-only hit preservation, Values composition, validation and pending-owner results (#171/#175) | PENDING |
| PR14-1–PR14-9 observed generated-projectile inputs, both directions and multiple live owners, next-use timing, capture/restore, isolation, validation and lost-owner behavior (#174) | PENDING |
| P18-P24 observed PR09 generated storm-area capture, input behavior, raw/hitData precedence and masked-raw actual-hit fallback, restore, isolation, validation, pool diagnosis and pending-owner results (#172) | PENDING |
| PR15-1–PR15-9 observed toxic-cloud behavior and any deviations (#168) | PENDING |
| C1-C8 observed PR05 cherub-system attack distance/enemy-check timing, per-child base projectile damage, efficiency, restore and loss behavior and any deviations (#165) | PENDING |
| PR12-L1–PR12-L4 observed radial damage, delay/slow-time progression, restoration, consumed-target and validation behavior (#173/#175) | PENDING |
| Screenshots/video or debugger notes | PENDING |
| Verdict per row (pass / fail / not exercised) | PENDING |

Only after the live rows are actually run may this document's status change from `PENDING` to a
dated, attributed result. Automated #170 coverage is limited to the Release build and fake-host/unit tests described in the ticket report; P10-P17 remain PENDING, and no live game run or deployment was performed for #170. Automated #171 coverage is limited to the Release build and fake-host/unit tests; M1-M4, native randomness/timing, and scoped live evidence remain PENDING for #175, and no live game run or deployment was performed for #171. Automated #172 coverage is limited to the Release build and fake-host/unit tests described in the ticket report; P18-P24 remain PENDING for #175, and no live game run or deployment was performed for #172. Automated #173 coverage is limited to the Release build, fake-host/unit tests and synthetic enumerator described in that ticket's report; PR12-L1–PR12-L4 remain PENDING for #175, and no live game run or deployment was performed for #173. Automated #174 coverage is limited to the Release build and fake-host/unit and synthetic native-order tests described in that ticket report; PR14-1–PR14-9, including unobserved PR14 projectile timing, remain PENDING for #175, and no live game run or deployment was performed for #174.
