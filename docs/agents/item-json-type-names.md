# Item JSON `$type` names

Item patches are polymorphic. Every effect value object in an exported or hand-written JSON file carries a `$type`
entry that holds the full CLR type name followed by the assembly name, for example
`"$type": "Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Beads.GuiltPenitenceBeadEffectValues, StatsFramework"`.
The framework resolves that string with `TypeNameHandling.Objects`, so the embedded namespace is part of the data.

## The export format is not a stable contract at 0.x

While the framework is on a 0.x version, type names and namespaces may change between releases without a compatibility
shim. There is no binder, alias table, or fallback that maps an old `$type` to a renamed type. A file whose `$type`
values name a type that no longer exists at that path fails to deserialize; the framework logs the failure and the
patch does not load.

Treat exported JSON as a snapshot of one build, not as a format you can carry across upgrades unexamined.

### 0.x change: bead effect values moved to `Beads`

The seven bead effect value types below used to declare the sword-heart namespace
`...ItemStats.SubComponents.SwordHearts` even though their files live in `...SubComponents.Beads`. They now declare
`...ItemStats.SubComponents.Beads`, which matches their folder:

- `BloodPenitenceBeadEffectValues`
- `CloisteredGemBeadEffectValues`
- `FamiliarSpawnEffectValues`
- `HardLandingBeadEffectValues`
- `IncreaseSpeedBeadEffectValues`
- `QuickAreaTransformBeadEffectValues`
- `QuickHealingBeadEffectValues`

Only the namespace changed. No type name, field, or JSON property changed except the `$type` string itself. JSON
produced before this change embeds the old `SwordHearts` path and therefore no longer resolves.

## Migration path: re-export

There is no automatic converter. Use one of these two paths and keep the result:

1. **Re-export from live game data (preferred).** Run a DEBUG build of the corrected framework, open the item whose
   values you want, and run `statspatch exportallinventoryitems` (or `statspatch exportjson <patchName>` for one
   patch). The new file carries the corrected `$type` values and is the file to keep.
2. **Correct the strings by hand.** Edit the seven `$type` values listed above so they name `...SubComponents.Beads`,
   then load the file in a DEBUG build and confirm the patch deserializes without a type-resolution error.

Both paths end at the same place: a file written by the corrected build. Do not keep the pre-change file as the source
of truth, because the next namespace change will break it again.

## What not to do

Do not add a compatibility binder, `$type` alias, or namespace fallback to work around this. The old namespace was
misleading, the repository has no in-tree JSON fixture that depends on it, and a permanent alias would keep a wrong
name alive.
