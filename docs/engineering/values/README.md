# Blasphemous numeric architecture and Stats Framework reach

This directory is the single entry to the English engineering documentation set for gameplay-driving numbers in **Blasphemous 1 v4.0.67** and for the reach of the current **Stats Framework** over those numbers. It is a retrieval and engineering map, not a balance guide. Original-game data and current-mod behavior are kept separate: a value being documented never implies that the framework can rewrite it.

The set is entered from one navigation link in the existing [root README](../../../README.md). It is written for readers and reviewers working in the repository; it needs no website, search service, generated index, or running game.

## The 13 pages and their ownership

Each canonical fact has one owning page. Other pages link to that owner instead of restating it. Pages that do not exist yet are deliberately shown as plain text ownership entries, not links. Only delivered pages are hyperlinks: this entry, its three foundation companions, combat-and-timing.md, enemies-and-bosses.md, and world-encounters-and-modes.md.

| # | Page | Ownership |
| --- | --- | --- |
| 1 | [README.md](README.md) | This page. Sole entry, navigation map, reading routes, and document-set authority. It carries no full technical explanation and no live coverage register. |
| 2 | [evidence-and-scope.md](evidence-and-scope.md) | Inclusion and exclusion rules, evidence standard and evidence modes, original and mod baselines, systematic discovery and sampling method, coverage method, and cross-cutting evidence terms. |
| 3 | [coverage-and-gaps.md](coverage-and-gaps.md) | Normalized central inventory, mod mapping and reach index, stable row and gap identifiers, gap register, and coverage statuses. It summarizes and links; it does not retell domain explanations. |
| 4 | [mod-patch-lifecycle.md](mod-patch-lifecycle.md) | The single owner of shared current-mod mechanics: Stats Patch families and data flow, registration and activation, scene-driven passes, process-level `PatchSession`, item ownership and apply/revert, effect mapping and JSON polymorphism, prayer hit handling, Harmony patch families, and Mechanics Patch switches with their conditions and limits. |
| 5 | penitent-and-progression.md | The Penitent's gameplay-driving attributes and resources, movement and platform control, progression, upgrades, costs, rewards, and player-side economy. |
| 6 | [combat-and-timing.md](combat-and-timing.md) | Shared damage and mitigation rules, resistances, statuses, attack windows, hit and attack timing, hitstop, invulnerability, stun, cooldowns, and other cross-actor timing rules. |
| 7 | [enemies-and-bosses.md](enemies-and-bosses.md) | Enemy and Boss balance data, importers, attacks, projectiles, phases, scripted numeric behavior, and actor-specific rules. Mode selection of chart assets is owned by world-encounters-and-modes.md and linked from here. |
| 8 | [world-encounters-and-modes.md](world-encounters-and-modes.md) | Level generation and loading, encounters and spawning, environment hazards, global difficulty, New Game Plus, Boss Rush, DLC, and mode modifiers, including which balance chart a mode selects. |
| 9 | equipment-and-inventory.md | The inventory asset model and loading, IDs and item types, equip/use/unequip machinery, `ObjectEffect` and stat-effect mechanics, other inventory families, and shared inventory-side machinery. |
| 10 | prayers.md | Prayer assets, costs, cast duration, effect components, damage routes, and current-mod reach specific to Prayer values. Shared item lifecycle is owned by mod-patch-lifecycle.md. |
| 11 | sword-hearts.md | Sword Heart assets, stat and bespoke effects, conditional behavior, movement overrides, and current-mod reach for the family. |
| 12 | beads.md | Rosary Bead assets, activation modes, stat effects, stacks, bespoke effects, and current-mod reach for the family. |
| 13 | relics.md | Relic assets and effects, including non-generic mechanisms and current-mod reach. |

Domain pages numbered 5–13 are linked only when their files exist. At this stage [combat-and-timing.md](combat-and-timing.md) (6), [enemies-and-bosses.md](enemies-and-bosses.md) (7), and [world-encounters-and-modes.md](world-encounters-and-modes.md) (8) are linked; the six other domain pages remain plain-text owner entries, so page authors have an unambiguous target and readers do not meet dead links.

## Reading routes

- **Original data to gameplay outcome.** Start with the relevant domain page for the data source, runtime owner, load/initialize path, consumers, formula, and representative values. For an actor attribute, use penitent-and-progression.md or [enemies-and-bosses.md](enemies-and-bosses.md); for an attack or damage outcome, use [combat-and-timing.md](combat-and-timing.md) and then the actor's page; for an equipped item, use equipment-and-inventory.md and then its family page.
- **World, encounter, or mode question.** Start with [world-encounters-and-modes.md](world-encounters-and-modes.md) for the mode-to-chart selection, level loading/initialization, spawn flows, hazards, and mode-specific modifiers, then use [coverage-and-gaps.md](coverage-and-gaps.md) for reach and gaps.
- **Runtime owner and timing question.** Read [mod-patch-lifecycle.md](mod-patch-lifecycle.md) first for when the framework runs, which objects it can find, and what it can or cannot restore. Then read the domain page for how those values enter the mechanism.
- **Mod author: can Stats Framework change this value?** Look up the surface in [coverage-and-gaps.md](coverage-and-gaps.md) for its reach state, conditions, and gap identifiers. Follow the owning page for the value's source and consumer chain, and the shared lifecycle page for built-in mechanisms. A public type or an available `$type` mapping is not by itself proof of built-in reach.
- **New developer.** Read this page, then [evidence-and-scope.md](evidence-and-scope.md), then the domain page for the area. Use [coverage-and-gaps.md](coverage-and-gaps.md) as the audit index rather than reading all pages.
- **Evidence reviewer or maintainer.** Start with [evidence-and-scope.md](evidence-and-scope.md) for what the labels mean, reopen game-relative citations, and check the row, status, and gap in [coverage-and-gaps.md](coverage-and-gaps.md). Known limitations, unconfirmed items, conflicting evidence, and documentation debt live in its gap register.
- **Equipment-family reader.** For a Prayer, Sword Heart, Bead, or Relic question, begin with equipment-and-inventory.md for the common asset, equip, and effect machinery, then the family page. Cross-family statements stay on the common page.

## Document-set authority

- **One owner per canonical fact.** The owning page defines it; every other page links to that definition. Disagreement between pages is a defect, not an alternative explanation. [coverage-and-gaps.md](coverage-and-gaps.md) carries retrieval and status data plus links, never a second narrative of domain facts.
- **Method and evidence vocabulary.** [evidence-and-scope.md](evidence-and-scope.md) owns inclusion and exclusion rules, depth, baselines, sampling and coverage method, and cross-cutting evidence terms. [coverage-and-gaps.md](coverage-and-gaps.md) owns the normalized row schema, stable identifiers, reach-state and coverage-status definitions, gap categories, and required gap fields.
- **Shared current-mod mechanics.** [mod-patch-lifecycle.md](mod-patch-lifecycle.md) alone owns the mechanics that every domain page would otherwise repeat: patch families, JSON/DTO-to-runtime flow, registration, activation, scene-driven passes, session state, item ownership, apply/revert boundaries, effect mapping, prayer hit and cast-time reprocessing, Harmony patch families, mechanics switches, and their conditions and limits. Domain pages state only how their values enter those mechanisms and link here.
- **Original game versus current mod.** Original-game claims use first-hand decompiled C# for behavior and exported Unity data only for asset presence, serialization shape, references, and topology. Current-mod claims use repository source at the recorded commit. Existing guides, ADRs, comments, and issue summaries are leads, not behavior proof. ADRs remain the decision record; where they conflict with current source, the conflict is recorded in the gap register and the source defines actual behavior.
- **Glossary authority.** Existing Stats Framework terms keep the untouched Chinese [CONTEXT.md](../../../CONTEXT.md) as their authority; English pages link to it and may add a short gloss without creating a second authority. Original-game terms are defined by their owning domain page. No new glossary page is part of this set. Conflicts with established terms become documentation debt or gaps rather than silent redefinitions.
- **Language.** New or materially rewritten project text is English under [ADR 0002](../../adr/0002-template-baseline-migration.md). The existing Chinese `AGENTS.md`, `CONTEXT.md`, and untouched documents keep their language.
- **Boundary of this set.** These pages document; they do not modify Stats Framework code, game data, or runtime behavior. No automated documentation test, website, CI drift check, or game launch is required for acceptance. Acceptance is a static manual walk of entry links, ownership, citations, coverage honesty, and scope.

## Baseline and review for this entry page

Repository evidence baseline: `ab8df67c41d0d04044e04afc2e31b109868b8965`. Original-game baseline: the user's manual verification attributing the inspected decompiled source and Unity export to Blasphemous 1 v4.0.67, with the attribution/confirmation recorded on 2026-12-16 (Asia/Shanghai); no machine tag or hash is asserted. Attribution scope, limits, and the fixed-version/no-update-review rule are owned by [evidence-and-scope.md](evidence-and-scope.md).

Covered mod symbols for this page: none directly. This page only maps ownership and routes to the pages that cite symbols. Mod-side changes use soft review rather than an automatic gate: when relevant source changes, affected claims are marked not yet revalidated and the earlier commit context stays visible. See [evidence-and-scope.md](evidence-and-scope.md#mod-side-baseline-covered-symbols-and-soft-review).
