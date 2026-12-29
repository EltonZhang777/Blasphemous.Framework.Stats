# Migrating to the 0.1.0 item patch surface

This note covers the breaking changes introduced by the item patch application
lifecycle work (ADR 0004) and the typed values adapter (ADR 0005). Behaviour and
JSON field names are unchanged by those changes; the removals below, together with
the later restoration of `PrayerAlliedCherubEffectValues` noted on its bullet, are the
whole migration surface.

## Public types and members that are gone

- `BaseStatsPatch.UpdateActive()`: activation is session-owned runtime state now. The
  serializable patch keeps `activeType` and `activeFlag` and decides its own state through
  `EvaluateActive()`; activate and deactivate a patch in game with the `statspatch activate`
  and `statspatch deactivate` console commands. There is no public API for driving the session
  from code, because the session is an implementation detail of the framework.
- `IAccessible_Class<T>`, `IAccessible_Struct<T>` and `IAccessible_Polymorphic`: replaced by
  the single `IValueAccessor<T>` (`GetValueFrom(T)` / `SetValueTo(T)`). A Values class that
  implemented one of the old interfaces needs the new one, or no declaration at all when it
  derives from a tier that already satisfies it.
- `HitPatchController.AnyActiveModificationOf<T>()` and `PatchController.Hits`: hit parameters
  are resolved into the per-pass `PrayerHitSpec` instead of being read from static state.
- `IncorruptHandBellValues`: deleted. It only ever threw `NotImplementedException` and was
  absent from the type registry.
- `PrayerAlliedCherubEffectValues`: was deleted for the same reason in 0.1.0. It is restored
  as the exact PR05 Values type, deriving from `ObjectEffect_StatValues` and registered in the
  type registry; a `$type` naming it is valid again.

The unused `InventoryItemData` members (the reverse view, the `ObjectEffects` view, the
`ItemType` view and both `CreateScriptInstanceFromJsonType` overloads) were internal and are
deleted without a compatibility shim.

## JSON files

No field was renamed, added or removed. Two things can still make an existing file fail:

1. A `$type` that names a deleted type (`...IncorruptHandBellValues, StatsFramework`). Remove
   that entry, or re-export the item with `statspatch exportjson` after removing it and copy
   the regenerated value.
2. A `$type` that names any type the registry does not map. It used to be silently replaced by
   the nearest mapped base type; it now fails at load with a diagnostic that names the type and
   lists the registered JSON types. Fix the `$type`, or re-export the item.

Any other unmapped `$type` produces the same load-time diagnostic. An unregistered type is an
authoring error, not something the framework guesses around.

`...PrayerAlliedCherubEffectValues, StatsFramework` is no longer in the deleted-type list:
it is the registered exact Values type for PR05 and is valid in a patch. A misspelled or
unregistered name such as `...PrayerAlliedCherubEffectValuess, StatsFramework` still fails
and is never mapped to `ObjectEffect_StatValues`.

## What did not change

- `name`, `activeType`, `activeFlag`, the three patch kinds, the effect field names, and the
  order in which the framework applies effect additions and deletions.
- `isActive` was never serialized, so removing it from the patch base does not affect a file.

## Reverting restores the serialized fields, not the whole inspector

A vanilla effect that a patch deletes is recreated from the mapped Values snapshot the export
path produced (for PR05, `PrayerAlliedCherubEffectValues`), and a field the snapshot does not
carry is not restored. Unity object
references, animation curves, layer masks and other inspector-only state on the original component
can therefore differ after a revert, even though every field reachable through the serialized
values is back. The area-attack prayer keeps its dedicated per-type capture; a general capture of
every hidden field is out of scope because it cannot be done safely for Unity references.

The in-game checklist in `docs/item-patch-in-game-checklist.md` lists the observable checks,
including which parts of the effect list to compare by hand.
