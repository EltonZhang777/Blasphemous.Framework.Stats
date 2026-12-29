# Prayer runtime tuning (PR04, PR08, PR101, PR201 and PR202): in-game verification (PENDING)

**Status: PENDING. No live-game observation has been recorded for any Prayer runtime-tuning
slice (PR04, PR08, PR101, PR201 or PR202).** The automated fake-host, pure-gate and synthetic-IL tests
prove the typed sections, validation, owned capture or boolean publication, generated-owner
identity capture, deferred application, dirty restoration, isolation, recreation and pending
diagnostics. They do not load Unity, run a Harmony patch, or observe any native PR04, PR08,
PR101, PR201 or PR202 branch. A green `dotnet test` run is not in-game evidence and must not be
reported as such, and no runtime claim here extends beyond behavior actually observed on the
shield instances in PR08 checks below or the guardian instances in PR101 checks below. Runtime
tuning for other Prayers is not implemented by this slice.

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

## PR08 generated shield-system inputs (ticket #163)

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
- The framework adds no per-shield `Strength` override. Both native shield children retain
  their Strength behavior in this slice; per-shield Strength tuning is deferred to #164.
- The production hooks are `PenitentShieldSystem_OnObjectReuse_PR08GeneratedOwner_Patch`
  (prefix before native `OnObjectReuse`, permitting all four inputs) and
  `PenitentShieldSystem_LateUpdate_PR08GeneratedOwner_Patch` (prefix before native
  `LateUpdate`, permitting `FollowSpeed` only). They call the port's generated-owner
  synchronization and never suppress the native method. With no active native-PR08 binding
  they perform no host read or write. Unit tests fake the host and call the port directly;
  they neither execute these Harmony prefixes nor create real shield systems in Unity.

The typed JSON section is owned only by native PR08. `radius` maps to `Radious`; the other
keys are `frequency`, `followSpeed`, and `deployTime`. Each is a nullable finite,
non-negative number. Omission or `null` keeps the captured native input; an explicit zero is
supplied. The framework intentionally adds no balance upper bound here. No tuning value is
written at activation: this section affects only native PR08-created generated owners
observed through the production hooks.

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
          "deployTime": 0.75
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
not exercised instead of inferring a live result from the unit tests.

### P1. Omitted section and individual omitted keys remain native

1. Activate a probe with no `runtimeTuning`, one with `pr08` absent, one with
   `pr08: {}` (or null members), and separately a partial probe such as `radius: 3.5` alone.
2. Cast PR08 under the same conditions and observe deployment, orbit radius, orbit frequency,
   follow responsiveness, and shield Strength relative to an unpatched baseline.
3. Confirm no runtime diagnostic is logged. For partial tuning, only the supplied input may
   differ; every omitted input keeps its captured native value. With no supplied input no
   binding is published and no generated owner is read or written.

### P2. Activation publishes only; values reach the next native deploy or frame read

1. Activate the full probe while PR08 is not currently casting, then cast PR08. The main
   thread must remain responsive and activation itself must not immediately mutate an
   existing generated shield. Observe the newly spawned native PR08 shield owner(s).
2. If an observer/debugger is available, inspect a captured `PenitentShieldSystem` before its
   first hooked read: its originals must remain intact, and after native `OnObjectReuse`
   reads it, the four inputs should be `3.5 / 1.4 / 9 / 0.75`. Otherwise record only visible
   differences in deployment time, orbit radius, orbit frequency, and follow response;
   Strength must remain vanilla.
3. Change only `followSpeed` in a later probe (after activation) and inspect/observe that the
   changed value reaches the live owner on the next native frame read. Changes to `radius`,
   `frequency`, or `deployTime` are expected from static source to wait for the next native
   deploy rather than rewriting an in-flight deployment. Record the actual observed timing
   and do not generalize beyond it.

### P3. Explicit zero and exact-original values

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
   Shield Strength and unrelated Prayer behavior must remain untouched throughout.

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
   created shield owners captured from their own pre-write originals. If an older shield
   owner is lost during the transition, record the pending diagnostic below rather than
   expecting restoration across the level boundary.
3. Activate two local PR08 probes; only the first active claimant may publish and the
   conflict is logged. Deactivate the winner, then confirm the remaining active probe can
   publish cleanly.

### P8. Wrong owner, unknown field, and invalid values are diagnosed without writes

Use locally modified probes, stopping the game between variants. Confirm the log names the
item and reason, no PR08 binding publishes, generated shields stay vanilla, and unrelated
generic changes on that entry still apply.

1. Mismatch: target `PR09` (or another native Prayer) with a `pr08` section. Expect
   `Rejecting Prayer runtime tuning on PR09 ... declares the PR08 shield-system radius,
   frequency, follow speed and deploy time tuning owned only by native Prayer PR08 ... native
   Prayer ids are never remapped.`
2. Non-Prayer: target an item such as `RB01` with the same section. Expect
   `... runtime tuning is valid only on a native Prayer.`
3. Unknown field: include `"shieldStrength": 18` or another untyped member inside `pr08`.
   Expect an `unsupported PR08 runtime tuning field(s)` diagnostic naming it and `never
   remapped`; it must not act as an alias, omission, or Strength override. Do not expect a
   per-shield Strength effect from #163; that tuning belongs to #164.
4. Invalid typed value: use a negative number such as `radius: -1` (and any nonfinite JSON
   value the reader accepts). Expect a diagnostic naming the PR08 state/field and a finite,
   non-negative requirement; no host read or write occurs.

### P9. Destroyed, replaced, or unreachable owner is runtime-pending

Do not manufacture this by editing save data. If a natural transition or debugger-aided
inspection during ordinary play can show a captured generated owner destroyed or unreachable
before release, deactivate or let the next relevant native hook observe it. Expect a
diagnostic naming `PR08`, `shield-system radius, frequency, follow speed and deploy time`,
the lost owner, and `runtime result is pending.` Any still-live owner must be restored to
its captured dirty inputs, while the overall release/result is reported as pending, never
as full restoration. The publication must be gone and future casts must not receive new
injections. If one lost owner occurs while another remains live or a replacement is later
captured, record the live owner's observed behavior and note that the earlier pending record
remains. If this cannot be observed in live play, record `PENDING`; fake-host tests cover
the branch only.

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
| P1-P9 observed PR08 shield behavior and any deviations | PENDING |
| A1-A9 observed PR101 guardian behavior and any deviations | PENDING |
| Screenshots/video or debugger notes | PENDING |
| Verdict per row (pass / fail / not exercised) | PENDING |

Only after the live rows are actually run may this document's status change from `PENDING` to a
dated, attributed result.
