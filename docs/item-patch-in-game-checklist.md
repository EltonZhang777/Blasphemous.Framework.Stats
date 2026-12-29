# Item patch in-game checklist

xUnit proves the registry, session, applier and prayer hit spec wiring through the fake host. It
cannot prove Unity component lifecycle, Harmony takeover, or what the player sees. Run this list
in game after a Release build, with `ModLog` open.

## 1. Prayer parameters reach the game

1. Load an item patch that adds `PenitentMultishotEffectValues` with `beamsCount: 4` for PR07 and
   cast the prayer. Count the beams: four, not the vanilla three.
2. Add `PenitentAreaAttackValues` for PR12 and cast: the area attack hits what the JSON describes.
3. Add `PenitentDivineLightEffectValues` with `totalPrayerDuration` and `totalLightningBoltsCount`
   for PR09 and cast: the storm lasts the configured time and spawns the configured bolt count.
   A value above the vanilla pool size must not throw or drop bolts.
4. Add `PenitentLightBeamEffectValues` with `penitentColorWhileCasting` for PR03 and cast: the
   casting tint is the configured colour, and it is still applied on the next cast.
5. Add `PenitentCrawlerOrbsEffectValues` for PR14 and cast: the orbs hit for the configured damage.
6. Add explicit `prayerType` and a non-negative `decipherMax` to a live Prayer patch, with the
   patch active and then in its exported JSON: the live `Prayer` fields and the export show the
   configured values. Omit or null either field in another patch: the native values stay unchanged.
   Deactivate or revert: both fields return to the values captured before the first Apply.
7. Put a numeric undefined `prayerType` (for example `999`) or a negative `decipherMax` in a
   hand-authored patch with a valid sibling field: `ModLog` diagnoses the invalid field and item,
   the invalid field is not written, and the valid sibling still applies. Deactivate: the valid
   field is restored and the invalid one was never part of the restore.
8. Give a save nonzero native decipher progress before activating a `decipherMax` patch. Apply and
   deactivate/revert: `CurrentDecipher` and the persisted progress do not change, and the framework
   does not itself call `AddDecipher`. A normal game-driven `AddDecipher` call stays native and
   clamps to the currently active cap; after deactivation the restored native cap is used again.
   With `decipherMax` above zero, check that the inventory's `PlayerDecipher` display reflects the
   active cap without resetting progress; resetting the cap restores the native display.
9. With HE01 equipped for its native +5 `PrayerDurationAddition`, compare a cast before the patch,
   while an explicit `prayerDuration` is active, and after deactivation. For example, PR01's
   exported 10 s base should run with the native +5 (about 15 s); an explicit 7 s base should run
   as 7 s base + native 5 s (about 12 s), not 7 s or 17 s; deactivation should return to the
   native base + 5 s. The addition must remain present and additive across every pass. Without an
   explicit value, a qualifying tracked external timed host's base duration should participate
   in the derived base while its state remains owned by that host. Exact in-game timing remains
   for manual verification; unit tests pin only the base/addition arithmetic and fake-host calls.

## 2. Deactivation restores the item

1. Activate the item patch, then run `statspatch deactivate <name>` while in a level. The command
   reports that the pass ran immediately.
2. Check `carryonstart` / `preserveInNewGamePlus` on the inventory object: they are back to the
   values they had before the patch, not hard-coded `false` / `true`.
3. Check the prayer's fervour cost: back to the vanilla value.
4. Check the prayer's `EffectTime`: back to the vanilla value, and an explicit `prayerDuration`
   from another active patch still wins. Its `prayerType` and `decipherMax` are back to captured
   native values when supplied, while omitted fields were never changed.
5. Check the effect list in the inspector: the vanilla effects the patch deleted are present again,
   and the mod-added effects are gone. Fields the serialized snapshot does not carry (animation
   curves, Unity object references, layer masks) may differ from the shipped prefab; that gap is
   expected and documented in `docs/migration-0.1.0.md`.
6. Confirm no mod-created MonoBehaviour remains on the inventory object. The component list should
   look like a vanilla item.

## 3. Idempotence

1. Activate, deactivate, activate again without leaving the level: the item ends up patched once,
   with one mod effect and one set of values. Hits do not stack or double.
2. Trigger a few level loads with the patch active: no second copy of the mod component appears and
   the hit numbers stay stable.
3. Reload a save with the patch active: the item is patched once, not twice.

## 4. Diagnostics

1. Register two active patches that both target the same item: the log names the item and both
   patches, and only the first in registration order applies. Deactivate the first and reload: the
   second applies on the next pass.
2. Put an unregistered `$type` in a patch file: the load fails with a diagnostic that names the type
   and lists the registered JSON types. The item is not patched with a base-type fallback.
3. Put a `$type` that names a deleted type (`IncorruptHandBellValues`): the load reports the
   same kind of failure. Remove the entry or re-export the item. A misspelled PR05 type such
   as `PrayerAlliedCherubEffectValuess` must also fail instead of falling back to
   `ObjectEffect_StatValues`.

## 5. Unchanged behaviour

Smoke-check that these still work, because this work must not move them: the damage formulas
(bonus and multiplier), `ModHitExtensions` custom hit injection, loadout save and re-equip, and the
mechanics switches (`MechanicsPatches`, including the still-disabled attack speed uncap).
