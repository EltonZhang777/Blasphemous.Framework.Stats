# Prayer runtime tuning (PR04, PR201 and PR202): in-game verification (PENDING)

**Status: PENDING. No live-game observation has been recorded for any Prayer runtime-tuning
slice (PR04, PR201 or PR202).** The automated fake-host, pure-gate and synthetic-IL tests prove
the typed sections, validation, owned capture or boolean publication, scoped read, isolation,
restoration, recreation and pending diagnostics. They do not load Unity, run a Harmony patch, or
observe any native PR04, PR201 or PR202 branch. A green `dotnet test` run is not in-game evidence
and must not be reported as such.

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
| Screenshots/video or debugger notes | PENDING |
| Verdict per row (pass / fail / not exercised) | PENDING |

Only after the live rows are actually run may this document's status change from `PENDING` to a
dated, attributed result.
