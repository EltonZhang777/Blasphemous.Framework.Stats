# Item patch application lifecycle

Item patch application used to live inside `InventoryItemData`: applying a patch reread the object into the same JSON object, reverting wrote a hard-coded inheritance setting, and prayer hit parameters lived in mutable statics shared by every patch. That made the applied state indistinguishable from configuration, made revert lossy for 125 of 207 vanilla prefabs, and left no boundary that could be tested without launching the game. We are moving the lifecycle behind `ItemPatchApplier` (`Apply` / `Revert` / `IsApplied`) and `PatchSession`, making `EffectTypeRegistry` the single type source, and resolving a per-pass `PrayerHitSpec`.

Status: accepted

## Considered Options

- Keep apply/revert on `InventoryItemData`: rejected because the DTO is also the JSON schema, so every runtime field and every reread leaks into configuration and export.
- Settle prayer `EffectTime` after each Apply/Revert: rejected because a later patch in the same pass can restore a vanilla value after an explicit `prayerDuration` was written; the existing pass-level settle must stay.
- Create a session per level load: rejected because `isApplied` and the applied target must survive consecutive passes in the same level to prevent duplicate `AddComponent` calls; a live registry with a per-pass snapshot is used instead.
- Capture every serialized field generically for revert: rejected as too risky for Unity object references and out of this group's scope; the group restores the enumerated acceptance fields and documents the hidden-inspector-field gap.
- Let multiple active patches stack on one item: rejected because effect-level merge semantics are undefined and revert order becomes unprovable; the first active patch in registration order wins, later ones are diagnosed and retried on the next pass.

## Consequences

- The JSON schema and field names do not change; `PrayerHitSpec` is a runtime aggregate, not a second configuration surface.
- `Apply` and `Revert` no longer rewrite the JSON DTO. `exportjson` remains the only writer.
- Revert restores the captured vanilla `carryonstart` and `preserveInNewGamePlus` instead of `false` / `true`, and only touches the fields the JSON actually wrote.
- `isActive` becomes session-owned runtime state; the serializable base keeps only the activation configuration (`activeType` / `activeFlag`).
- Deactivating a patch triggers an item patch pass immediately when a game scene is loaded; otherwise it waits for the next level load. There is no JSON hot reload or unregister API.
- A host port is added inside the applier so xUnit can exercise apply/revert/idempotence with fakes; it does not prove Unity `AddComponent` / `Destroy` timing, which still needs an in-game check.
- Deleting the unused members and the two `NotImplementedException` types is a breaking change for the public 0.1.0 surface; downstream JSON using those `$type` values fails at deserialization instead of at apply. The removals and the migration path are listed in `docs/migration-0.1.0.md`.
