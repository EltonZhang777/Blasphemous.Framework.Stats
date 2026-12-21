# Evidence and scope

This page is the single owner of the method rules for the numeric documentation set: what is included and excluded, how deeply a surface is documented, what evidence counts, how the original and mod baselines are identified, how discovery and sampling are recorded, and what the evidence labels mean. Normalized row fields, stable identifiers, reach states, coverage statuses, gap categories, and required gap fields are defined in [coverage-and-gaps.md](coverage-and-gaps.md). Shared current-mod mechanics are defined in [mod-patch-lifecycle.md](mod-patch-lifecycle.md).

## Original-game scope: what is included

Include every numeric value stored in code, serialized assets, balance charts, configuration, or a derived rule when it writes to or drives gameplay logic or a gameplay outcome. The scope is the whole of Blasphemous 1 v4.0.67, not only the part the current mod models. Included numeric surfaces are:

- player attributes and resources, upgrades, recovery, damage, movement and platform control, progression, costs, rewards, and player-side economy;
- shared damage and mitigation rules, resistances, statuses, and attack, hit, invulnerability, stun, cooldown, hitstop, and other timing values;
- enemy and Boss data, importers, attacks, projectiles, phases, scripted numeric behavior, and actor-specific rules;
- level generation and loading, encounters, spawning, environment hazards, global difficulty, New Game Plus, Boss Rush, DLC, and other mode modifiers;
- inventory assets, identifiers used for lookup, equip/use/unequip and effect machinery, stats, conditional effects, stacks, costs, durations, and bespoke behavior;
- effects, FSM timers, thresholds, probabilities, costs, rewards, coefficients, percentages, and multipliers when they matter to play.

A value used by both presentation and gameplay is included. The test is whether the number changes what the game does to the player or another actor, not which component serializes it.

## Exclusions and boundary decisions

Excluded categories, with the reason for each:

- **Pure read-only UI display** — it presents state but does not drive a gameplay outcome. A value that feeds both UI and gameplay remains included through its gameplay use.
- **Sound and audio with no gameplay effect** — presentation only. An audio identifier, and timing that only affects playback, is excluded; a timer or probability that changes gameplay is included even when it also triggers sound.
- **Purely cosmetic animation** — presentation only. Animation events or animator parameters that gate damage, invulnerability, movement, or other gameplay are included at the gameplay-driving value, not as an animation inventory.
- **Debug-only and editor-only behavior** — not part of the played game. Examples inspected during foundation discovery: `[Button]` editor methods on balance-chart assets that rebuild serialized lists are not runtime callers. A tool is still a discovery lead for where runtime data comes from.
- **Identifiers** — names, human-readable labels, enum members, flags, and GUIDs are not numeric balance values. An identifier is recorded only as the lookup key, target name, or semantic domain needed to explain an included value; for example, item IDs map prefabs to runtime instances, and enum members name effect modes whose numeric fields are included.
- **Pure state-name transitions with no numeric control** — skipped, because they carry no numeric surface. FSM timing and threshold values are included, and so is a state change whose guard or result is numeric.

Applied boundary decisions:

- A prefab field is included when runtime code reads it for gameplay, even if some columns of the same chart or asset are unused by inspected importers. Such unused fields are recorded as gaps or explicit exclusions, not silently dropped.
- A serialized value that is only a default overwritten during initialization is still documented as part of the source-to-runtime chain when it explains the effective value; the effective runtime owner is identified separately.
- Absence of an extra script is not evidence of absence of behavior. Behavior is attributed to the consumer that actually reads the value.
- The external numeric outcome (for example a rendering-only particle lifetime) is excluded when no inspected gameplay consumer reads it.

## Depth and no-full-transcription rule

Depth means the complete discoverable structure of each included surface: data source, runtime object, load or initialize path, consumers, necessary formulas and thresholds, meaningful coefficients and condition variants, and representative concrete values with context. A domain page must let a reader follow a value from its source through its runtime owner and use to the current mod rewrite path or to a named gap.

The set is not a transcription project. Do not copy the entire balance dataset, every prefab row, every numeric literal, or complete extracted assets. Choose representative values that explain the surface and, where relevant, show variation across cases or modes. Counts and schemas may be reported as derived findings when they carry the coverage claim. Raw scans, complete exports, query logs, binaries, and author sampling notes belong outside the repository.

## Evidence baseline: original game

**Attribution and recorded date.** The original baseline is the user's manual verification that the decompiled `Assembly-CSharp` source and exported Unity project read for this effort come from **Blasphemous 1 v4.0.67**. The recorded date of this manual-verification attribution and scope confirmation is **2026-12-16 (Asia/Shanghai)**, when the user in this batch approved root #74 and confirmed that attribution and its scope. This is the recorded date of the user's manual-verification attribution; it is not a claim that the physical manual inspection was performed on that day, and it is not a machine verification. No earlier independent verification timestamp is recorded or asserted, and no earlier date, tag, hash, or checksum is invented. This is human attestation, not a machine-extracted version tag, build hash, or executable checksum; the inspected game trees carry no verified commit/tag identity, recorded as unknown.

**Scope of the attribution.** The attributed source scope is the decompiled `Assembly-CSharp` source and the exported Unity project read for this effort; behavior evidence may also use the necessary `Assembly-CSharp-firstpass` types in the inspected full tree where gameplay depends on them. Exported Unity data remains presence/schema/topology evidence only. The original version is v4.0.67 and is fixed as stated below.

**Source scope and evidence modes.**

| Source | What it proves | What it does not prove |
| --- | --- | --- |
| Decompiled `Assembly-CSharp` C# | Game behavior: runtime ownership, initialization, consumers, formulas, thresholds, importer behavior. | That the installed binary on a particular machine has the same identity; that is the user's manual attestation plus static evidence only. |
| Decompiled `Assembly-CSharp-firstpass` C#, where needed | Behavior implemented in firstpass types that gameplay depends on, including `CreativeSpore.SmartColliders.PlatformCharacterController` and firstpass `CSVReader` parsing. | Behavior of unrelated third-party libraries, or that a lightweight tree lacking firstpass can answer these questions. |
| Exported Unity project assets, prefabs, charts, serialized fields, references, GUIDs | Data presence, serialized values, schema, component topology, and which asset a chart points to. | Behavior by itself; generated `.cs` files in the Unity export are not behavioral authority and are never cited as proof of behavior. |
| Current repository source at the recorded commit | Current Stats Framework mechanics, reach, conditions, and limits. | Original-game behavior, or that an external dependency's internals live in this repository. |
| Existing guides, ADRs, comments, issue text | Discovery leads and decision history. | Current behavior when they disagree with source; contradictions are recorded as gaps or documentation debt. |

**Static evidence limitation.** Static source can prove code behavior without a live run. It cannot prove an unexercised runtime path, the identity of a user's installed game binary, that an unstated game patch applies, or what actually happened in a play session. No game launch, build, or runtime test is evidence for this documentation; do not write as if runtime observation occurred.

**Fixed original version.** v4.0.67 is fixed. Updates to the original game do not trigger review of these pages. Only a change of the fixed baseline by an explicit scope decision would reopen original-game claims.

## Mod-side baseline, covered symbols, and soft review

**Repository commit.** Current-mod claims were verified against repository commit `ab8df67c41d0d04044e04afc2e31b109868b8965`. Documentation-only edits made after that commit are not part of the cited baseline; the baseline identifies the mod source the claims were checked against.

**Covered mod symbols.** The foundation checked these symbols directly; each page records the subset its claims rely on:

- Entry, configuration, and patch orchestration: `StatsFramework.OnInitialize`, `OnRegisterServices`, `OnLevelLoaded`; `Config.uncapMaxValue`, `Config.applyEnemyDamageReduction`; `PatchController.PatchAllStats`, `PatchPenitentStats`, `PatchEnemyStats`, `PatchItemStats`.
- Patch model and session: `BaseStatsPatch` (`name`, `parentModId`, `activeType`, `activeFlag`, `ActiveType`, `EvaluateActive`); `StatsPatchRegister.RegisterStatsPatch`; `PatchSession` (`Current`, `Register`, `CreateSnapshot`, `IsActive`, `IsApplied`, `MarkApplied`, `RefreshActivation`, `Activate`, `Deactivate`, `RunItemPass`, `ResolveItemOwners`, `ResolvePrayerSpec`, `RefreshPrayerEffectTimes`).
- Entity DTOs and writers: `PenitentStatsPatch`, `PenitentData`, `EnemyStatsPatch`, `EnemyData`; `EntityStatsValues_Penitent`, `EntityStatsValues_Enemy`, `AttributeValues`, `PlatformCharacterControllerValues_Penitent`, `PlatformCharacterControllerValues_Enemy`.
- Inventory item lifecycle: `InventoryItemStatsPatch`, `InventoryItemData` (`GetValueFrom`, `GetValueFromFirstTarget`, `SetValueTo`, `SetValueToAllTargets`, `RevertValueTo`, `RevertValueToAllTargets`, `TryGetTargets`, `CreateJsonInstanceFromScriptType`); `ItemPatchApplier` (`Apply`, `Revert`, `IsApplied`, `CaptureVanillaState`, `WriteInheritanceSettings`, `WritePrayerValues`, `DeleteVanillaEffects`, `AddEffects`, `RestoreDeletedEffects`, `RemoveAddedEffects`, `Reset`); `UnityItemPatchHost`; `IItemPatchHost`; `EffectDestructionTracker`.
- Effect model and mapping: `EffectTypeRegistry` (`_scriptTypeToJsonType`, `_jsonTypeToScriptType`, `TryResolveJsonType`, `TryResolveScriptType`, `CreateJsonValuesInstance`, `Matches`); `ObjectEffectValues`, generic adapter tiers and `ObjectEffect_StatValues`, `ObjectEffect_ChangeItemValues`, `BaseInventoryObjectValues`, `HitValues`; concrete family values classes for Prayers, Beads, Sword Hearts, Relics, `ItemGhostTrailValues`, `ItemFlagValues`, `ItemTemporalEffectValues`; `ValuesAdapter<TTarget>`.
- Hits and Harmony routes: `PrayerHitSpec` (`Resolve`, `Apply`, `CreateEntry`, properties `PR03`, `PR07`, `PR09`, `PR12`, `PR14`, and presentation properties); `HitPatchData` (`FinalDamage`, `CreateHit`, `CreateHit(Hit)`, `CopyNonNullValuesTo`); `HitPatchController`; `ModHitExtensions`; the five prayer Harmony classes and `CloisteredGemProjectileAttack_FixDamageStackBug_Patch`; `VariableAttribute_MaxValue_UncapMaxValue_Patch`; `EnemyDamageArea_TakeDamageAmount_ApplyDamageReductionToEnemy_Patch`.
- Commands touching state: `StatsPatchCommand` (`list`, `activate`, `deactivate`, DEBUG export subcommands) and `PenitentStatsCommand` (DEBUG export/import).

Tests, project files, and package metadata were inspected only to locate behavior and stale claims; test assertions are not original-game evidence and are not a substitute for current source. Existing current-mod prose that still names an `isActive` field on `BaseStatsPatch`, an old aggregate `PrayerHitPatches.cs`, a metadata-only test suite, or a third fall-death switch is documentation debt/conflict, not evidence (see the gap register in [coverage-and-gaps.md](coverage-and-gaps.md)).

**Soft-review policy.** Mod-side changes use soft review, not an automatic gate. When relevant source changes, affected claims are marked **not yet revalidated** and the earlier commit context remains visible in the page's baseline block. No CI job, automatic drift checker, or mandatory same-PR synchronization is required. A reviewer reopens the cited current source manually. Original-game baseline identity is fixed and does not create an update-review trigger.

## Evidence labels used across pages

These labels are cross-cutting evidence terms; adjacent pages use them with these meanings.

- **First-hand fact** — a material claim supported by inspected decompiled C# (behavior) or inspected exported Unity data (presence/schema/topology only), with the source path and stable symbol/field named. A verified claim names its source and evidence type.
- **Inference or assumption** — a conclusion derived from stated first-hand support rather than read directly in one place. The support is named. An inference is never presented as an observed runtime fact.
- **Unconfirmed lead** — a plausible relationship or value not yet established. The page states what was inspected, what first-hand evidence could settle it, and keeps it open. A seed suggestion from a ticket is an unconfirmed lead until reopened in source.
- **Inspection limit** — a bounded source was missing, a loader was not exercised, a column had no inspected reader, a dependency's internals were not inspected, or analysis stopped at a stated boundary. An inspection limit is recorded as a gap, not promoted to a fact that the path exists or that it is impossible.
- **Conflicting evidence** — two inspected sources disagree within their stated scopes/snapshots. Preserve both, cite both, and do not silently prefer one. Current source decides actual mod behavior; ADR/guide text remains recorded as documentation debt or docs-ahead-of-code.
- **Docs-ahead-of-code / pending verification** — a planned or decided capability appears in decision/guide text but no implementation path was found in the recorded source. It is not an implemented capability and its reach is not counted as built-in.
- **Unknown / not yet covered** — a category or surface has not been investigated by a domain slice. It is never described as Verified or Complete with gaps, and its absence from the initial rows is not evidence that it has no numeric values.

Formal coverage statuses (**Verified**, **Complete with gaps**, **Blocked**, **Out of scope**) and the four mod reach states (**Current built-in support**, **Partial with conditions**, **Extension point only**, **No current path found**) are defined once in [coverage-and-gaps.md](coverage-and-gaps.md#coverage-statuses-and-their-meanings); evidence labels above qualify the support behind any row status or reach state.

## Systematic discovery and sampling

Discovery is performed together across four entry kinds, never from a single directory listing:

1. decompiled source classes and fields (the behavior owners, defaults, formulas, and serialized fields);
2. exported Unity assets, prefabs, and charts (data presence, schema, concrete values, component topology);
3. importers and loaders that convert stored data into runtime objects (for example chart importers, inventory loading, asset references);
4. runtime consumers and the current mod rewrite path for the same bounded surface.

The foundation's first pass enumerated the decompiled class tree and the exported `Assets/Resources/` families; located key owner/loader/importer/consumer classes by name; listed the exported inventory prefab names by family; read chart tables and headers; and traced the selected seed surfaces to runtime code. It recorded normalized findings and stabilised row/gap identifiers in [coverage-and-gaps.md](coverage-and-gaps.md). It did not claim to enumerate every field of every class or every prefab; at that first pass, uninvestigated categories were named in the inventory's coverage boundary section and treated as unknown/Blocked for their owning slice. The delivered slices now record their bounded scope and named residuals in the inventory rows and gap register in [coverage-and-gaps.md](coverage-and-gaps.md#coverage-boundary).

**Sampling by value family and variants.** To search for misses, sample each value family and its important variants or modes rather than only a directory listing: family-level presence and counts, representative concrete instances across modes, boundary/importer variants, and the mod rewrite link for the sampled surface. The author's per-ticket sampling record is kept outside the repository (not committed). For #75 it records source identity, date, inspected value families and instances, omissions/boundaries, and how misses were handled. Raw scans, query logs, and exports are likewise not committed.

**Handling a discovered miss (by impact).**

- If a discovered miss affects a core source → runtime owner → consumer or mod rewrite link of a bounded surface, that slice is **Blocked** until the miss is resolved or a research/scope ticket is opened. It must not ship as Complete with gaps.
- If a discovered miss is a non-core residual (for example an unreferenced column or a peripheral variant) and the core promise for that bounded surface still holds, it becomes a named gap with impact and required fields.
- If it reveals a rule boundary, it becomes an explicit scope exclusion or confirmed limitation with rationale.
- Coverage is systematic best effort, not a mathematical proof of totality. Sampling results never imply completeness beyond the sampled and inspected surfaces.

**Coverage method.** Every recorded row is bounded, uses a stable row ID, names its owning page and section, gives its evidence state and reopenable citations, gives current-mod reach plus conditions, names any gap IDs, and records an exclusion rationale where relevant. Slices add rows for their domain; the central inventory links rather than duplicates explanations. A row's coverage status is assessed only against inspected evidence for its bounded surface. An uninvestigated category stays unknown/not yet covered regardless of what other rows show.

## Baseline and review for this page

Repository evidence baseline: `ab8df67c41d0d04044e04afc2e31b109868b8965`. Original-game baseline: the user's manual verification attests v4.0.67, recorded with attribution/confirmation date 2026-12-16 (Asia/Shanghai) and scope as stated above; no earlier independent manual-inspection timestamp, machine tag, or hash is asserted. Covered mod symbols for this page: the baseline and soft-review rules apply document-set-wide; no additional mod behavior is claimed here.

Soft review: mod changes do not automatically invalidate the baseline reference, but affected claims become **not yet revalidated** until a reviewer reopens the changed source; retain the earlier commit context.
