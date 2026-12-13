# Code markers

Two one-line comment markers record why a subcomponent carries no item-specific
fields of its own. They exist because "no fields yet" and "no fields by design"
look identical in source, and treating them the same way has broken the JSON
format before: both kinds of type are `$type` anchors in exported patches.

Use exactly these forms, with the marker on the line above the type's
documentation comment (or above the type when it has none):

```csharp
// PLACEHOLDER: <what the type forwards today>; reserved for <what it will hold>.
```

```csharp
// SERIALIZATION ANCHOR: <why the empty body is correct>; not WIP.
```

## Placeholder

A **placeholder** is a subcomponent that currently only forwards to its base
class and is expected to grow item-specific fields later. It exists so the
vanilla effect or stat already has a JSON type to deserialize into; when the
corresponding game field is identified, fields are added here and the
`Read`/`Write` overrides stop being pass-throughs.

A placeholder is unfinished work by design, and that is acceptable: it lets a
patch target the item before its interesting fields are modelled. It is not a
promise that the fields will arrive in a given version.

Marked placeholders:

- `Blasphemous.Framework.Stats/StatsPatching/ItemStats/SubComponents/Prayers/PrayerShieldEffectValues.cs` — `PrayerShieldEffectValues` (PR08)
- `Blasphemous.Framework.Stats/StatsPatching/ItemStats/SubComponents/Prayers/PrayerMiriamValues.cs` — `PrayerMiriamValues` (PR201)
- `Blasphemous.Framework.Stats/StatsPatching/ItemStats/SubComponents/Prayers/ToxicCloudEffectValues.cs` — `ToxicCloudEffectValues` (PR15)
- `Blasphemous.Framework.Stats/StatsPatching/ItemStats/SubComponents/Prayers/PR203ElmFireLoopEffectValues.cs` — `PR203ElmFireLoopEffectValues` (PR203)
- `Blasphemous.Framework.Stats/StatsPatching/ItemStats/SubComponents/Prayers/PrayerGhostGuardianValues.cs` — `PrayerGhostGuardianValues` (PR101)
- `Blasphemous.Framework.Stats/StatsPatching/ItemStats/SubComponents/Prayers/ZambraTearsHarvestEffectValues.cs` — `ZambraTearsHarvestEffectValues` (PR16)

## Serialization anchor

A **serialization anchor** is a mapped subcomponent with an empty body whose
fields are inherited from the `ObjectEffectValues` hierarchy. It is complete for
its current purpose: it reuses whatever the base class serializes, so it needs no
members of its own.

An anchor is not WIP. It needs no follow-up work, and the absence of a body is
the intended final state unless the item gains a field the base does not cover.

Marked anchors:

- `Blasphemous.Framework.Stats/StatsPatching/ItemStats/SubComponents/Beads/BidirectionalParryBeadEffectValues.cs` — `BidirectionalParryBeadEffectValues`
- `Blasphemous.Framework.Stats/StatsPatching/ItemStats/SubComponents/Beads/GuiltPenitenceBeadEffectValues.cs` — `GuiltPenitenceBeadEffectValues`
- `Blasphemous.Framework.Stats/StatsPatching/ItemStats/SubComponents/Prayers/HeavyAttackPrayerEffectValues.cs` — `HeavyAttackPrayerEffectValues` (PR10)
- `Blasphemous.Framework.Stats/StatsPatching/ItemStats/SubComponents/Prayers/PenitentTeleportToPriedieuValues.cs` — `PenitentTeleportToPriedieuValues`
- `Blasphemous.Framework.Stats/StatsPatching/ItemStats/SubComponents/SwordHearts/PowerSlashesSwordHeartEffectValues.cs` — `PowerSlashesSwordHeartEffectValues`

## Rules

Both markers appear in `InventoryItemData.scriptTypeToJsonType`, which is what
makes them `$type` anchors in exported patches:

- Do not merge a forwarding class into a generic base. The merged type would
  disappear from the map and every patch that names it would stop resolving.
- Do not delete an anchor. Same reason: its `$type` value would vanish from
  exported JSON, and re-importing an older export would fail to bind.
- Do not replace a marker with a bare `// WIP` comment. `WIP` does not say
  whether the type is unfinished (placeholder) or finished (anchor).
- Adding a marker to a type that already has fields is wrong: a class with fields
  of its own is neither a placeholder nor an anchor.

Other `// WIP` comments elsewhere in the repository refer to unrelated work and
are not covered by this convention.
