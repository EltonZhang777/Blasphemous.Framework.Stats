# Enemies and Bosses

This page owns the enemy and Boss slice of the numeric architecture: how ordinary enemies and Bosses acquire gameplay-driving values from balance charts, how importers write those values into instantiated actors, which attacks, projectiles, phases, and scripted behaviours read or bypass them, and how far the current Stats Framework can rewrite the resulting live values. It is a retrieval and engineering map, not a balance guide.

Which chart a game mode selects, how levels and spawn points create actors, and when the level-loaded event runs belong to [world-encounters-and-modes.md](world-encounters-and-modes.md). Shared damage, mitigation, status, and timing rules belong to [combat-and-timing.md](combat-and-timing.md). Registration, activation, scene passes, item ownership, Mechanics Patch switches, and restoration boundaries belong to [mod-patch-lifecycle.md](mod-patch-lifecycle.md). This page links those owners instead of restating their explanations. The normalized rows, gap register, reach states, and coverage statuses are in [coverage-and-gaps.md](coverage-and-gaps.md).

**Coverage status of this owner.** The central [inventory](coverage-and-gaps.md#inventory--initial-systematically-discovered-rows) marks seven rows on this page **Blocked**: `VAL-ENB-IMP-03`, `VAL-ENB-BOSS-03`, `VAL-ENB-ATK-01`, `VAL-ENB-ATK-02`, `VAL-ENB-PHASE-01`, `VAL-ENB-PHASE-02`, and `VAL-ENB-MODE-01`. Their chart/importer mechanisms, sampled values, and named actor paths remain verified facts for those bounded cases. **Blocked** means a complete per-attack/per-actor attack, projectile, phase/FSM/timer, instantiate-route, or mode-branch inventory (or an explicit scope decision narrowing it) is still open under `GAP-ENB-03`, `GAP-ENB-04`, `GAP-ENB-07`, and `GAP-WLD-NGP-01`; reading all 14 importer mappings does not complete their downstream attack coverage. All other rows on this page retain the Complete with gaps or Verified status assigned in the inventory.

## Evidence basis, ownership, and baseline

**Baseline.** Version attribution, fixed-version treatment, and mod-side soft-review rules are shared and owned by [evidence-and-scope.md](evidence-and-scope.md#evidence-baseline-original-game) and [its mod-side baseline](evidence-and-scope.md#mod-side-baseline-covered-symbols-and-soft-review).

**Evidence modes for this page.** Behavior evidence is decompiled C#. A firstpass type (`CSVReader`) is used where gameplay depends on it, as permitted by the evidence owner. Exported Unity data supplies asset presence, serialized values, references, and component topology only; generated export `.cs` files are not behavioral authority.
- **Covered mod symbols for this page.** `EnemyData` (`GetValueFrom`, `SetValueTo`, `TryGetTargets`, `SetValueToAllTargets`, `GetValueFromFirstTarget`), `EnemyStatsPatch`, `EntityStatsValues_Enemy`, `AttributeValues` (`GetValueFrom`, `SetValueTo`, `SetUpgrades`), `PlatformCharacterControllerValues_Enemy`, `PatchController.PatchAllStats`/`PatchEnemyStats`, `PatchSession.CreateSnapshot`/`RefreshActivation`/`IsActive`, `StatsFramework.OnLevelLoaded`, `Config.uncapMaxValue`, `StatsFramework.UncapMaxValueEnabled`, `VariableAttribute_MaxValue_UncapMaxValue_Patch`, and `EnemyDamageArea_TakeDamageAmount_ApplyDamageReductionToEnemy_Patch` (named only to point at the shared enemy-damage rule owned by [combat-and-timing.md](combat-and-timing.md#incoming-damage-on-an-enemy)). Shared registration/activation/session behavior is summarized only as a pointer to [mod-patch-lifecycle.md](mod-patch-lifecycle.md).
- **Static evidence only.** No game launch, build, runtime test, or deployment was performed for this slice. Static source shows code paths; it does not prove an unexercised runtime behavior or the identity of an installed binary.
- **Sampling, not totality.** Counts, prefab comparisons, and serialized examples below are normalized derived findings from the author's external `issue-80-sampling.md` record (#80, sampling date 2026-12-16). Raw scans, extracts, and that record stay outside the repository. Reopen the named source files and representative assets; the sampled lists are not a claim that every enemy attack, Boss behaviour, or prefab instance was enumerated.

## Enemy balance charts

### Assets, serialized schema, and the read point

The exported project contains two enemy chart assets under `Assets/Resources/enemies balance charts/` and two paired text tables:

| Asset (`Assets/Resources/enemies balance charts/`) | `BalanceChart` TextAsset it references | Serialized `EnemiesBalanceItems` |
| --- | --- | --- |
| `EnemiesBalanceChartNewGame.asset` | `EnemiesBalanceChartNewGame.txt` | 55 `EnemyBalanceItem` entries |
| `EnemiesBalanceChartNewGamePlus.asset` | `EnemiesBalanceChartNewGame+.txt` | 55 `EnemyBalanceItem` entries |

The asset's `BalanceChart` reference resolves to the paired text file's GUID; the file name of the New Game Plus table keeps the abbreviation `NewGame+` while the asset is named `NewGamePlus`. The schema is `Framework.EditorScripts.EnemiesBalance.EnemiesBalanceChart` in `Assembly-CSharp/Framework/EditorScripts/EnemiesBalance/EnemiesBalanceChart.cs`:

- serialized `TextAsset BalanceChart`;
- serialized `List<EnemyBalanceItem> EnemiesBalanceItems`, where `EnemyBalanceItem` in `Assembly-CSharp/Framework/EditorScripts/EnemiesBalance/EnemyBalanceItem.cs` declares `string Id`, `string Name`, `float LifeBase`, `float Strength`, `float ContactDamage`, and `int PurgePoints`.

`EnemiesBalanceChart.LoadBalanceChart` and `ClearChart` are `[Button]` editor methods (the same editor-only boundary as `EXC-01` in [coverage-and-gaps.md](coverage-and-gaps.md#boundary-exclusions-not-counted-as-included-rows)). `LoadBalanceChart` reads `CSVReader.Read(BalanceChart)` and passes the result to `ApplyStatsBalance`, which copies exactly these six headers into the list: `Id`, `Name`, `Life Base`, `Strength`, `Contact Damage`, `Purge Points`. No runtime caller of either button was found. At runtime, `LevelInitializer.SetEnemyStats` (`Assembly-CSharp/Tools/Level/Layout/LevelInitializer.cs`, called from `Awake`) reads `Core.GameModeManager.GetCurrentEnemiesBalanceChart().EnemiesBalanceItems` and builds an `EnemyStatsImporter` from that serialized list. **The enemy importer therefore reads the asset's serialized list, not the `.txt` file.** Editing only the `.txt` in this export does not change the list the enemy importer receives; proof that the editor rebuild path ran would be needed first. (The Boss chart path below is different: its getter re-reads its TextAsset.)

The serialized list confirms the source choice. In `EnemiesBalanceChartNewGamePlus.asset`, `EN02` (Acolyte) has `LifeBase: 220`, `Strength: 35`, `ContactDamage: 15`, `PurgePoints: 18`, which are the New Game Plus table's `Life Base`, `Strength`, `Contact Damage`, and `Purge Points` values, not the adjacent `Def. Life Base: 60`, `Def. Strength: 16`, `Def. C. Damage: 6`, or `Def. Purge. Pts: 15` values. The New Game asset's list also has 55 entries and matches the New Game table's six columns.

### Schema and representative values

Only the six `EnemyBalanceItem` fields survive the editor read. Their runtime uses are owned by the importer section below; at schema level they are the complete enemy chart input to `EnemyStatsImporter`.

Representative `EnemiesBalanceItems` values (the first four numeric fields are shown as Life Base / Strength / Contact Damage / Purge Points; NG = New Game table, NG+ = New Game Plus table). Values are serialized asset/table excerpts, not a full chart:

| Id | Name | NG | NG+ |
| --- | --- | --- | --- |
| `EN01` | NewFlagellant | 100 / 10 / 10 / 10 | 240 / 22 / 15 / 12 |
| `EN02` | Acolyte | 60 / 16 / 6 / 15 | 220 / 35 / 15 / 18 |
| `EN21` | Firethrower | 60 / 50 / 15 / 50 | 240 / 75 / 20 / 60 |
| `EN33` | Runner | 34 / 25 / 15 / 20 | 153 / 55 / 25 / 24 |
| `EV14` | Chime Ringer | 34 / 10 / 10 / 25 | 136 / 22 / 22 / 30 |
| `EV20` | GoldenCorpse | 99999 / 15 / 15 / 10 | 399996 / 33 / 33 / 12 |
| `EN202` | HomingTurret | 700 / 75 / 50 / 300 | 900 / 90 / 20 / 360 |
| `EN203` | Drowned Corpse | 99999 / 60 / 60 / 0 | 99999 / 75 / 75 / 0 |

The New Game Plus values are not a single multiplier. For example, `EN02` moves from 60/16 to 220/35 life/strength, while `EN202`'s contact damage falls from 50 to 20 and `EN203`'s contact damage rises from 60 to 75; `EV20` life is multiplied by four in the table. Treat the tables as separate per-row data, not as evidence of a formula. (The mode-to-chart selection rule — that a mode selects which of these two assets is used — is owned by [world-encounters-and-modes.md](world-encounters-and-modes.md#chart-selection-matrix).)

### The extra New Game Plus columns and annotation cells

The New Game Plus enemy table has **20 columns** while the New Game table has **6**. Its first 10 columns are `Id`, `Name`, `Def. Life Base`, `Life Base`, `Def. Strength`, `Strength`, `Def. C. Damage`, `Contact Damage`, `Def. Purge. Pts`, `Purge Points`; the remaining 10 are `Changed`, `Golpes Normal lvl min`, `Golpes Normal lvl max`, `Golpes NG+ lvl max`, `% HP por golpe  nivel min`, `% HP por golpe  nivel max `, `% HP por golpe  nivel NG+`, followed by three columns whose header is empty. (The double space in two `% HP ...` headers is present in the export.)

None of those 14 extra cells is a field of `EnemyBalanceItem`; `ApplyStatsBalance` never references them, and the `.txt` is not read on the enemy runtime path. They are not consumed by inspected enemy code. Their contents include quoted comma-decimal text such as `"6,8"` under `Golpes Normal lvl min`, and the empty-header cells hold hidden note pairs such as `HP MIN` / `88`, `HP MAX` / `250`, `STR MIN` / `10`, `NG+ HP MULT EARLY` / `4`, or `PURGE MULT` / `1,2` in individual rows. They are designer notes/calibration data in the table, not parsed numeric attributes. `GAP-ENB-01` records the consumer evidence and residual scope.

### Chart IDs, names, and prefab identities

`Id` is the lookup key; `Name` is display text. The implementation's method name is nevertheless `EnemyStatsImporter.GetBalanceItemByName` even though it compares `enemy.Id` (trimmed and lowercased) against `EnemyBalanceItem.Id` (trimmed and lowercased), not the `Name`. Three prefix/identity facts follow from the exported `Assets/Prefab/*.prefab` files:

- A prefab scan found 67 prefabs serializing an `EN`/`EV` `Id`, covering all 55 enemy-chart IDs. Some IDs map to several prefabs: `EN01` is on `Flagellant.prefab` (LifeBase 50) and `NewFlagellant.prefab` (LifeBase 100); `EN11` is on `RangedWallEnemy_L.prefab`, `RangedWallEnemy_R.prefab`, `WallEnemy_L.prefab`, and `WallEnemy_R.prefab`; `EV27` is on `ChainedAngel.prefab` and `ChainedAngel_processionerVariation.prefab`; `EN09` is on `HeadThrower.prefab` and `HeadThrower_Exploding.prefab`; `EN28` is on `UndergroundCaveSwimmer.prefab` and `UndergroundSwimmer.prefab`; `EV15` is on `WallEnemySnow_L.prefab`/`_R.prefab`. The importer matches the Id, so more than one prefab can receive the same row.
- Names and IDs disagree in the export: `ChimeRinger.prefab` carries `Id EV13` while `EV14` (`Name` "Chime Ringer") is carried by `CauldronNun.prefab`; the chart's `EN11` `Name` is "RangedWallEnemy" while prefabs named `WallEnemy_L/R` also carry `EN11`; `EN203` is named "Drowned Corpse" while its prefab is `DrownedCorpse.prefab`.
- Three prefab IDs appear in `Assets/Prefab` but in no enemy chart: `EN34` (Legionary), `EN35` (Perpetua), and `EV09` (`CollectibleCherubCaptor.prefab`). `EN34` and `EN35` are rows in the Boss charts, not the enemy charts. Do not infer chart membership from the `EN`/`EV` prefix.

These are bounded checks of `Assets/Prefab/*.prefab`; scene-instance overrides and prefabs outside that directory were not individually enumerated.

## Enemy importer and normal enemies

### Callers and lifetime

`LevelInitializer.Awake` builds an `EnemyStatsImporter` from `Core.GameModeManager.GetCurrentEnemiesBalanceChart().EnemiesBalanceItems` when the list is non-empty (`Assembly-CSharp/Tools/Level/Layout/LevelInitializer.cs`, private `SetEnemyStats`); the loading order is owned by [world-encounters-and-modes.md §Loading sequence and consumers](world-encounters-and-modes.md#loading-sequence-and-consumers). The actor-side call sites inspected are `EnemySpawnPoint.CreateEnemy` and `ReekSpawner.InstanceReek`, both of which pass the spawned `Enemy` to that level importer. Placement, wave, reactivation, and respawn rules are owned by [world-encounters-and-modes.md §Immediate and arena spawns](world-encounters-and-modes.md#immediate-and-arena-spawns) and [§Scripted waves and reactivation rules](world-encounters-and-modes.md#scripted-waves-and-reactivation-rules); this page owns only the import mapping and its `Enemy.Id` lookup. An enemy created without an importer call keeps its prefab values.

### Actor-owned and irregular instantiation routes

The following actor-owned paths were inspected and do not call `LevelInitializer.EnemyStatsImporter.SetEnemyStats` themselves:

- `BossEnemySpawn.Spawn` (`Assembly-CSharp/Gameplay/GameControllers/Bosses/CommonAttacks/BossEnemySpawn.cs`, an `EnemyAttack`) instantiates its serialized `enemyToSpawn`. The class has no `EnemyStatsImporter` call, so those spawned enemies keep prefab values unless another component or import path is present. Its capacity and delay fields belong to the world page.
- `AmanecidasFightSpawner.SpawnBoss` (`Assembly-CSharp/AmanecidasFightSpawner.cs`, called from its `LevelManager.OnLevelLoaded` handler) and `PerpetuaFightSpawner.LoadPerpetua` (`Assembly-CSharp/Gameplay/GameControllers/Bosses/EcclesiaBros/Perpetua/PerpetuaFightSpawner.cs`, called from `Start`) instantiate their prefabs without calling the level importer. Actor prefabs that carry a Boss importer component (for example `Amanecida.prefab` BS101, `Snake.prefab` BS202, `Perpetua.prefab` EN35) rely on that component's Unity `Start`.

This is the "chart import is attached to specific spawn callers, not global" boundary. Whether a Boss instantiated inside a `LevelManager.OnLevelLoaded` handler is visible to the Stats Framework's own `OnLevelLoaded` pass in the same event dispatch depends on callback ordering, which is not established here (`StatsFramework.OnLevelLoaded` is one subscriber; the spawner's handler is another). `GAP-ENB-07` records the uninspected actor-owned instantiation routes.

### `EnemyStatsImporter.SetEnemyStats`

`Assembly-CSharp/Framework/EditorScripts/EnemiesBalance/EnemyStatsImporter.cs` is `sealed` and plain C#. Its constructor stores the `List<EnemyBalanceItem>`. `SetEnemyStats(Enemy enemy)` does the following, in order:

1. The guard is `if (!enemy || enemy.Id.IsNullOrWhitespace())`, but its warning body reads `enemy.gameObject.name`; a null `enemy` therefore fails inside the guard instead of returning safely. Only an empty/whitespace `Id` on a non-null `enemy` is handled by the warning-and-return path (`GAP-ENB-08`).
2. `GetBalanceItemByName(enemy.Id)` trims and lowercases both sides and returns the first case-insensitive match. No match logs a warning and returns; no prefab value is rewritten.
3. `enemy.Stats.Strength = new Strength(balanceItem.Strength, enemy.Stats.StrengthUpgrade, 1f)`.
4. `enemy.Stats.Life = new Life(balanceItem.LifeBase, enemy.Stats.LifeUpgrade, enemy.Stats.LifeMaximun, 1f)`.
5. `enemy.purgePointsWhenDead = (float)balanceItem.PurgePoints`.
6. Finds the first `EnemyAttack` with `enemy.GetComponentInChildren<EnemyAttack>()`; if it exists, sets `ContactDamageAmount = balanceItem.ContactDamage`.

It does **not** write any other attack, projectile, cooldown, phase, or controller field. `StrengthUpgrade`, `LifeUpgrade`, and `LifeMaximun` come from the currently instantiated actor; the chart supplies the new base values. The enemy constructor in `Entity.Awake` (`Assembly-CSharp/Gameplay/GameControllers/Entities/Entity.cs`) calls `Stats.Initialize()` before the spawner calls the importer; the import replaces the relevant `Strength`/`Life` objects after that initialization.

### Defense and reduction acquisition

Defense and the six element reductions do not come from either balance chart. For an enemy or Boss, `Entity.Awake` calls `EntityStats.Initialize()` (`Assembly-CSharp/Gameplay/GameControllers/Entities/Entity.cs`; `Assembly-CSharp/Gameplay/GameControllers/Entities/EntityStats.cs`, lines 182–217). `Initialize` constructs `Defense = new Defense(DefenseBase, DefenseUpgrade, 1f)` and each `*DmgReduction` attribute from the serialized `*Base`/`*Upgrade` fields (`EntityStats.cs`: `DefenseBase` and `DefenseUpgrade = 1f` at lines 514–518; Fire/Toxic/Magic/Lightning reductions with base 0 and upgrade 0.25, Contact/Normal with base 0 and upgrade 0.4 at lines 654–698). The arithmetic that consumes `Defense.Final` and an element reduction (`GetReducedDamage`, the Defense subtraction, rounding, and the enemy incoming path) is owned by [combat-and-timing.md §Defense and element reductions](combat-and-timing.md#defense-and-element-reductions) and [§Incoming damage on an enemy](combat-and-timing.md#incoming-damage-on-an-enemy); this subsection owns only where the attributes come from.

`EnemyStatsImporter.SetEnemyStats` writes only Strength, Life, purge points, and the first `EnemyAttack.ContactDamageAmount`; it does not write `Stats.Defense` or any reduction. `BossBalanceImporter` base `OnStart` and all 14 subclass `ApplyLoadedStats` bodies likewise write no Defense or reduction, and no enemy or Boss chart has a Defense or reduction column. Before a Stats Patch (or other code) changes them, these attributes therefore come from the actor's serialized `EntityStats` fields on the prefab/instance (`EntityStats.Initialize`), not from a chart or importer.

Representative serialized values: `Assets/Prefab/Acolyte.prefab` and `Assets/Prefab/Isidora.prefab` each serialize `DefenseBase: 0`, `DefenseUpgrade: 1`, all six reduction bases `0`, upgrades `0.25` for Fire/Toxic/Magic/Lightning, and upgrades `0.4` for Contact/Normal. Those are base-prefab examples, not an instance-by-instance census (`GAP-ENB-05`).

### Prefab `LifeMaximun` is the original-game clamp — and the mechanics switch interacts with it

`Life` is a `VariableAttribute` (`Assembly-CSharp/Framework/FrameworkCore/Attributes/Life.cs`; the shared `Current`/`CurrentMax` computation and clamp model are owned by [penitent-and-progression.md](penitent-and-progression.md#attribute-model-computation-upgrades-and-clamps)). `EnemyStatsImporter` passes `enemy.Stats.LifeMaximun` (the prefab/instance value) as the `maxValue` argument to the `Life` constructor, so a chart `Life Base` above the actor's serialized `LifeMaximun` is clamped when life is read. The prefab's `LifeMaximun` is **not** replaced by the chart for a normal enemy. The practical outcome is a derived value, not a value stored in `EnemyBalanceItem`.

The original-game clamp cases found by comparing every chart `Life Base` with the base prefab's serialized `LifeMaximun` (same Id) are:

| Chart/mode | Id and prefab | `Life Base` | Prefab `LifeMaximun` | Derived `Current` cap |
| --- | --- | --- | --- | --- |
| NG | `EN202` `HomingTurret.prefab` | 700 | 500 | 500 |
| NG | `EN203` `DrownedCorpse.prefab` | 99999 | 500 | 500 |
| NG+ | `EN16` `ShooterProcessioner.prefab` | 1000 | 999 | 999 |
| NG+ | `EV14` `CauldronNun.prefab` | 136 | 100 | 100 |
| NG+ | `EV20` `GoldenCorpse.prefab` | 399996 | 99999 | 99999 |
| NG+ | `EV23` `ShooterProcessioner_AngelVariation.prefab` | 1100 | 999 | 999 |
| NG+ | `EV26` `Isabel.prefab` | 1000 | 999 | 999 |
| NG+ | `EN202` `HomingTurret.prefab` | 900 | 500 | 500 |
| NG+ | `EN203` `DrownedCorpse.prefab` | 99999 | 500 | 500 |

For example, `EN203` has `LifeMaximun: 500` in `DrownedCorpse.prefab`; after `new Life(99999, 20, 500, 1f)` the stored `_maxValue` is 500 and a read of `Current` is clamped to `CurrentMax = 500` in unmodified game code. The actual instance could carry a scene override to `LifeMaximun`; the table compares serialized base prefabs only. The source formula is the behavior evidence; the table is a bounded asset comparison.

**Current-mod interaction.** While the shared `uncapMaxValue` Mechanics Patch is on, the `VariableAttribute.MaxValue` ceiling above is bypassed, so the prefab `LifeMaximun` no longer caps the imported enemy life. With the patch off, the original getter and clamp run. The switch's startup/default behavior and getter override are owned by [mod-patch-lifecycle.md](mod-patch-lifecycle.md#mechanics-patch-switches-are-startup-only-and-default-on) and [penitent-and-progression.md](penitent-and-progression.md#attribute-model-computation-upgrades-and-clamps). This is a global attribute rule, not an `EnemyStatsPatch` field.

## Normal-enemy attack and prefab value paths

A normal enemy receives only the six importer writes above. Its attacks are separate `EnemyAttack` subclasses or components whose damage code reads `Stats.Strength.Final`, prefab fields, or other actor-specific inputs. The following are representative inspected paths, not an exhaustive enumeration (`GAP-ENB-03`).

| Path | Inspected behavior | Evidence and consequence |
| --- | --- | --- |
| Contact hit (`EnemyAttack.OnStart`) | `EnemyAttack.OnStart` builds `ContactHit` from its serialized contact fields; `ContactDamage` (`Assembly-CSharp/Gameplay/GameControllers/Entities/ContactDamage.cs`) is an optional trait that routes an overlap to `ContactAttack`. The `Hit` payload shape and incoming damage path are owned by [combat-and-timing.md §Hit payload and data sources](combat-and-timing.md#hit-payload-and-data-sources) and [§Incoming damage on an enemy](combat-and-timing.md#incoming-damage-on-an-enemy); only the chart interaction is recorded here. | `Assembly-CSharp/Gameplay/GameControllers/Enemies/Framework/Attack/EnemyAttack.cs`. The chart importer changes only `ContactDamageAmount`; `ContactAttackForce`, `ContactDamageType`, `HitSoundByContact`, and the other serialized `Attack` fields remain prefab values. `ContactDamageAmount` defaults to `10f`. |
| Melee hit reads `Strength.Final` at attack time | `AcolyteAttack.CurrentWeaponAttack` builds a `Hit` with `DamageAmount = this._acolyte.Stats.Strength.Final`, `DamageType = damageType`, `HitSoundId = this.HitSound`, `Force = this.Force`, then calls `CurrentEnemyWeapon.Attack(weapondHit)`. | `Assembly-CSharp/Gameplay/GameControllers/Enemies/Acolyte/AcolyteAttack.cs` (lines near 49–64). No heavy/parry/critical multiplier stage is present in this inspected class. The chart's `Strength` reaches this hit because the formula reads `Strength.Final`; the inherited `Attack`/`EnemyAttack` `HitSound` and `Force` fields are not chart fields. `BellGhostAttack`, `NewFlagellantAttack`, `NunAttack`, and other sampled attack classes have the same shape (see the scan note below). |
| `Strength.Final` multiplied by a prefab factor | `MeninaGroundWave.GetHit` computes `DamageAmount = this.WeaponOwner.Stats.Strength.Final * this.damageAmountFactor`; `damageAmountFactor` declares a default `0.5f`, while `Assets/Prefab/MeninaGroundWave.prefab` and `MeninaDemakeGroundWave.prefab` serialize `0.25` and `CrossCrawlerQuake.prefab` serializes `0.5`. | `Assembly-CSharp/Gameplay/GameControllers/Enemies/Menina/Attack/MeninaGroundWave.cs`. `damageAmountFactor` is not a chart column; the prefab value multiplies the imported `Strength`. The Menina sample shows a prefab-specific factor, not a universal formula. |
| Projectiles rebuilt from `Strength.Final` | `HomingTurretAttack.SetupProjectile` calls `projectileWeapon.SetDamage((int)base.EntityOwner.Stats.Strength.Final)`; `ShooterProcessionerBehaviour.OnStart` calls `ProjectileAttack.SetProjectileWeaponDamage((int)Strength.Final)`; `JarThrowerAnimator.ThrowJar` calls `JarAttack.SetProjectileWeaponDamage((int)Strength.Final)` before shooting. | `Assembly-CSharp/Gameplay/GameControllers/Enemies/HomingTurret/Attack/HomingTurretAttack.cs`, `.../Processioner/AI/ShooterProcessionerBehaviour.cs`, `.../JarThrower/Animator/JarThrowerAnimator.cs`. The imported Strength flows into these attacks only because these methods read it; the cast to `int` truncates. Projectile speed and other fields are outside this path. |
| Contact damage rebuilt from `Strength.Final` | `BellGhostAttack` and `PontiffHuskMeleeAttack`/`PontiffHuskRangedAttack` call `base.SetContactDamage(...Stats.Strength.Final)` (the BellGhost attack uses its `_bellGhost` owner; the PontiffHusk attacks use `_PontiffHuskMelee`/`_PontiffHuskRanged`); `RunnerBehaviour` does the same for its attack. `EnemyAttack.SetContactDamage` uses `(contactDamage > 0f) ? contactDamage : 0f`. | `Assembly-CSharp/Gameplay/GameControllers/Enemies/BellGhost/Attack/BellGhostAttack.cs`, `.../PontiffHusk/Attack/PontiffHuskMeleeAttack.cs`, `.../Runner/AI/RunnerBehaviour.cs`. A chart `Contact Damage` import may be overwritten later by such an actor rule; the opposite order would also matter at runtime, which is not exercised here. |

**Sampled `Strength.Final` scan.** A text search of the decompiled enemy tree found `Strength.Final` uses in many `Gameplay/GameControllers/Enemies/...` attack and behaviour files (for example `FlagellantAttack.cs`, `BishopAttack.cs`, `FirethrowerAttack.cs`, `FlyingPortraitAttack.cs`, `JumperAttack.cs`, `WaxCrawlerAttack.cs`, `WheelCarrierAttack.cs`, `WallEnemyAttack.cs`, `ShieldMaidenAttack.cs`, `ViciousDasherAttack.cs`, `AcolyteAttack.cs`, `BellGhostAttack.cs`). This supports the existence of a shared read pattern; it is a search result, not proof that every attack class in the tree uses it, and it does not replace the per-class reads required for a complete attack inventory (`GAP-ENB-03`).

**Other attack inputs that are not chart columns.** The `EnemyAttack` base class declares `Force` (default `2f`, range 1–20), `ContactAttackForce`, `ContactDamageType`, `HitSoundByContact`, and `AttackGroundDisplacement = 5f`; all are serialized fields outside `EnemyBalanceItem`. The `Attack` base (`Assembly-CSharp/Gameplay/GameControllers/Entities/Attack.cs`) declares `attack1Damage`/`attack2Damage`/`attack3Damage` and other serialized fields. Projectile and `Weapon` attack components have their own prefab fields; the importer has no write to them. A chart Strength change reaches these paths only where the attack actually reads `Strength.Final` at construction/use time; a prefab field that cached another value does not follow `Strength` by itself.

## Boss balance charts

Four Boss chart assets are loaded by `GameModeManager.Initialize` and selected per mode; the selection and fallback rules are owned by [world-encounters-and-modes.md §Chart selection matrix](world-encounters-and-modes.md#chart-selection-matrix). The data assets and tables are:

| Asset (`Assets/Resources/bosses balance charts/`) | Paired table | Id rows | Columns |
| --- | --- | --- | --- |
| `BossesBalanceChartNewGame.asset` | `BossBalanceChartNewGame.txt` | 16 | 14 |
| `BossesBalanceChartNewGamePlus.asset` | `BossBalanceChartNewGame+.txt` | 16 | 22 (including 2 empty-header columns) |
| `BossesBalanceChartBossRushNormal.asset` | `BossBalanceChartBossRushNormal.txt` | 16 | 14 |
| `BossesBalanceChartBossRushHard.asset` | `BossBalanceChartBossRushHard.txt` | 16 | 22 (including 2 empty-header columns) |

`Framework.EditorScripts.BossesBalance.BossesBalanceChart` (`Assembly-CSharp/Framework/EditorScripts/BossesBalance/BossesBalanceChart.cs`) serializes `TextAsset BalanceChart`, private `List<Dictionary<string, object>> bossesBalance`, and private `List<string> LoadedBosses`. Unlike the enemy chart, its public `BossesBalance` getter is `CSVReader.Read(this.BalanceChart)` on **every access**. `BossBalanceImporter.LoadStats` calls that getter in `Start`, so the paired `.txt` is live CSV input for Boss importers. `[Button] LoadBalanceChart` (which rebuilds the private cache and `LoadedBosses` from `Name`) is editor-only; the runtime getter does not read that cache. The serialized `LoadedBosses` name list is editor/display data, not the lookup key.

The 14-column schema is `Id`, `Name`, `Life Base`, `Strength`, `Light Attack`, `Medium Attack`, `Heavy Attack`, `Critical Attack`, `L.A. Cooldown`, `M.A. Cooldown`, `H.A. Cooldown`, `Vulnerable Lapse`, `Contact Damage`, `Purge Points`. The 22-column New Game Plus and Boss Rush Hard tables insert two empty-header columns after `Purge Points` and then add `Golpes Normal lvl min`, `Golpes Normal lvl max`, `Golpes NG+ lvl max`, `% HP por golpe nivel min`, `% HP por golpe nivel max`, `% HP por golpe nivel NG+`. Those six columns have no inspected reader; `BossBalanceImporter.LoadStats` looks up `Id` only and the subclasses read named attack, cooldown, contact, purge, life, and strength columns. The 22-column files also contain **nine trailing rows whose first cell is empty** (three empty lines, one `Extra data` row, and five multiplier notes). `CSVReader.Read` skips any row whose first split field is `string.Empty`, so `BossesBalance` returns 16 Id-bearing rows from each of these files (26 physical lines including the header and annotations, 16 parsed rows). The annotations include `Extra data`, `Boss HP NG+ Multiplier`, `"2,4"`, `Boss LightAttack NG+ Multiplier`, `"2,6"`, `Boss MediumAttack NG+ Multiplier`, `"3,1"`, `Boss HeavyAttack NG+ Multiplier`, `"3,4"`, and `Purge NG+ Multiplier`, `"1,2"`. They are table notes, not parsed Boss stats.

All four tables carry the same 16 ids: `BS01`, `BS03`, `BS04`, `BS05`, `BS06`, `BS07`, `BS12`, `BS13`, `BS14`, `BS16`, `BS17`, `EN34`, `EN35`, `BS101`, `BS201`, `BS202`. The `EN34`/`EN35` rows are Boss-chart rows for Legionary and Perpetua; the prefix is not a reliable family indicator. Some Boss prefabs use those Ids (`Legionary.prefab` EN34, `Perpetua.prefab` EN35); the remaining Boss actors are scene-serialized objects with their Ids in the scene. The exported base prefabs for `Amanecida.prefab` (`BS101`), `Snake.prefab` (`BS202`), and `Isidora.prefab` (`BS201`) serialize `Id`, `LifeBase`, `LifeMaximun`, and `StrengthBase` values; those prefab numbers can differ from the charts and are not the final values where an importer is attached.

**Representative Boss rows** (NG → NG+; Boss Rush Normal tracks NG and Boss Rush Hard tracks NG+, except that `Purge Points` is zeroed in the Boss Rush tables):

| Id / Name | NG: Life / Strength / L / M / H / C / Contact / Purge | NG+: Life / Strength / L / M / H / C / Contact / Purge |
| --- | --- | --- |
| `BS01` Ten Piedad | 1200 / 25 / 25 / 25 / 35 / 0 / 0 / 625 | 3480 / 35 / 35 / 43 / 59 / 0 / 0 / 750 |
| `BS05` Melquíades, The exhumed ArchBishop | 1500 / 40 / 0 / 0 / 0 / 0 / 0 / 5500 | 2900 / 75 / 0 / 0 / 0 / 0 / 0 / 6600 |
| `BS16` Crisanta of the Wrapped Agony | 2900 / 20 / 15 / 25 / 45 / 65 / 10 / 18000 | 3560 / 20 / 34 / 43 / 73 / 85 / 20 / 21600 |
| `EN34` Legionary | 470 / 60 / 15 / 15 / 30 / 40 / 20 / 500 | 1400 / 80 / 35 / 50 / 70 / 75 / 25 / 600 |
| `EN35` Perpetva | 420 / 15 / 15 / 0 / 25 / 0 / 10 / 300 | 1200 / 30 / 35 / 0 / 43 / 0 / 15 / 360 |
| `BS101` Amanecidas | 5000 / 10 / 0 / 0 / 0 / 0 / 0 / 0 | 7500 / 10 / 0 / 0 / 0 / 0 / 0 / 0 |
| `BS202` Sierpes | 10000 / 60 / 0 / 0 / 0 / 0 / 0 / 0 | 18000 / 60 / 0 / 0 / 0 / 0 / 0 / 0 |

Two other values are easy to misread: only `BS05` has a non-zero `M.A. Cooldown` in the inspected charts (10 in NG/Normal, 7 in NG+/Hard), and `L.A. Cooldown`, `H.A. Cooldown`, and `Vulnerable Lapse` are `0` in every row of all four tables. A zero is still a serialized value; the absence of a reader, not the zero, is why it is not an established gameplay input here.

### `CSVReader` parsing limits (firstpass authority)

`Assembly-CSharp-firstpass/CSVReader.cs` (firstpass) is the CSV reader both `EnemiesBalanceChart.ApplyStatsBalance` (editor path) and `BossesBalanceChart.BossesBalance` (runtime path) use. Its inspected behavior is:

- `Read` splits lines with `LINE_SPLIT_RE` (`\r\n|\n\r|\n|\r`) and skips lines whose first field is exactly empty. The header is the first split line; each row is mapped only up to `min(header.Length, row.Length)` fields.
- Fields are split with a quote-aware comma regular expression, then each field is trimmed of leading/trailing `"` (`TRIM_CHARS`) and has `\` removed. There is no general CSV unescape for embedded quotes.
- Each field is first tried with `int.TryParse`, then `float.TryParse`, otherwise left as a `string`. Both use the current culture; quoted comma-decimal strings such as `"6,8"` or `"2,4"` are parsed as numbers only in a compatible culture. The parsing happens on every `Read`.
- Duplicate or empty header names overwrite earlier dictionary entries; the empty-header columns described above therefore are not addressable keys in the returned dictionary. Rows with missing or short columns cannot supply absent keys.
- There is no schema check in `CSVReader`; consumers index headers directly (`["Id"]`, `["Life Base"]`, and so on). A missing header would surface as a lookup exception in the caller rather than a clean fallback.

This is why parser questions need firstpass authority: a general-purpose CSV reader from the main assembly is not the behavior here. None of the inspected readers reads a bracketed/quoted numeric column as a Boss stat; the parser's quirks matter for the table shape and for any future consumer.

## Boss importer family

### Base lifecycle and writes

`BossBalanceImporter` (`Assembly-CSharp/Framework/EditorScripts/BossesBalance/BossBalanceImporter.cs`) is an abstract `MonoBehaviour` requiring an `Enemy` component. Its lifecycle is:

1. `Awake` caches `bossEnemy = GetComponent<Enemy>()`.
2. `Start` calls `LoadStats()`, then the abstract `ApplyLoadedStats()`, then `OnStart()`.
3. `LoadStats()` gets `Core.GameModeManager.GetCurrentBossesBalanceChart().BossesBalance` and selects the first dictionary whose `["Id"]` equals `bossEnemy.Id` (`Equals`, not trim/lowercase). If no row matches, `bossLoadedStats` stays null; later base calls index it (static inference: the base class has no fallback branch).
4. Base `OnStart()` calls `SetLifeStat()`, `SetStrengthStat()`, and `SetPurgePoints()` in that order. `SetLifeStat` creates `new Life(float.Parse(Life Base), bossEnemy.Stats.LifeUpgrade, float.Parse(Life Base), 1f)` — both the base value and the max value are the chart `Life Base` (not the prefab `LifeMaximun`); `SetStrengthStat` creates `new Strength(float.Parse(Strength), bossEnemy.Stats.StrengthUpgrade, 1f)`; `SetPurgePoints` assigns the int `Purge Points` to `purgePointsWhenDead`.
5. `ApplyLoadedStats()` runs before those base writes in the same `Start`; subclasses override it to write attacks, contact areas, cooldown configs, or derived life.

The protected getters `GetLifeBase`, `GetLightAttackDamage`, `GetMediumAttackDamage`, `GetHeavyAttackDamage`, `GetCriticalAttackDamage`, `GetContactDamage`, and `GetPurgePoints` parse the named chart columns. They are helpers, not a universal mapping. The base class also declares string constants for `L.A. Cooldown`, `M.A. Cooldown`, `H.A. Cooldown`, and `Vulnerable Lapse`, plus `LIGHT_ATTACK`, `MEDIUM_ATTACK`, `HEAVY_ATTACK`, `CRITICAL_ATTACK`, `CONTACT_DAMAGE`, and `PURGE_POINTS`; only some are read by subclasses. `ApplyLoadedStats` is called **before** the base `OnStart`, so a future subclass that reads `bossEnemy.Stats.Life.Base` during `ApplyLoadedStats` would see the pre-base-write `Life` object rather than the chart value. No existing subclass does so: `CrisantaBalanceImporter.SetLifeStat` uses the parsed chart `Life Base` multiplied by its Redux factor, and `PontiffGiantBalanceImporter` derives the sword's life with `GetLifeBase`; none of the 14 subclasses reads the old live `Life` there. This ordering is therefore a contract caveat, not an observed bug.

The base writes are applied to the live Boss `Enemy` object. They do not write chart assets or prefab definitions. Chart lookup is exact by `Id`; a Boss actor with an unlisted Id has no row and no prefab fallback in the base path.

### Per-Boss mappings

Fourteen concrete `BossBalanceImporter` subclasses were found by a full source scan (`grep` for `: BossBalanceImporter`): `PietyBalanceImporter` (top-level `Assembly-CSharp/PietyBalanceImporter.cs`), and `AmanecidasBalanceImporter`, `BejeweledSaintBalanceImporter`, `BlindBabyBalanceImporter`, `BurnfaceBalanceImporter`, `CrisantaBalanceImporter`, `EsdrasBalanceImporter`, `LegionaryBalanceImporter`, `PerpetuaBalanceImporter`, `ElderBrotherBalanceImporter`, `PontiffGiantBalanceImporter`, `PontiffOldmanBalanceImporter`, `QuirceBalanceImporter`, and `TresAngustiasBalanceImporter` under `Assembly-CSharp/Gameplay/GameControllers/Bosses/...`. The table lists the `ApplyLoadedStats` work **beyond** the base Life/Strength/purge writes; every column named is a Boss chart column and every target is a live actor/component field.

| Importer (class file under `Assembly-CSharp/.../Bosses/` unless noted) | Columns and targets in `ApplyLoadedStats` | Notes from the inspected code |
| --- | --- | --- |
| `PietyBalanceImporter` (`Assembly-CSharp/PietyBalanceImporter.cs`) | Medium → `PietyBoss.PietyBehaviour.StompAttack.DamageAmount` and `...ClawAttack.DamageAmount`; Heavy → `...SmashAttack.DamageAmount`; Light → `PietyRootsManager.RootDamage`, `PietySpitAttack.SpitDamage` (found in children), and `PietyBushManager.BushDamage` (found scene-wide, cast to int). | Each target has a null guard; missing component skips that write. |
| `AmanecidasBalanceImporter` (`BejeweledSaint/`) | Empty `ApplyLoadedStats`. | Base Life/Strength/purge only. The exported `Amanecida.prefab` (`BS101`) and `Snake.prefab` (`BS202`) reference this script by GUID; `Snake` uses the shared `Boss` import path despite the different actor class. |
| `BejeweledSaintBalanceImporter` (`BejeweledSaint/`) | `M.A. Cooldown` → `cooldown` of each `attacksConfig` entry whose `atk.ToString() == "HANDS_LINE"`. | `BejeweledSaintBehaviour.BejewelledAttackConfig.currentTimer` is reset from `cooldown` (`ResetCooldown`); `CanBeUsed()` checks `currentTimer <= 0f`; the config list itself is prefab/serialized. Other attack columns are not read by this subclass. |
| `BlindBabyBalanceImporter` (`BlindBaby/`) | Heavy → `FallingProjectile`; Light → `BoomerangProjectile`; Medium → `BouncingProjectile` (each through `IProjectileAttack.SetProjectileWeaponDamage`); Contact Damage → `Damage` of every `SimpleDamageArea` in `bossEnemy.transform.parent` children (not just the enemy's own children). | Null projectile skips; the serialized `FallingProjectile`/`BoomerangProjectile`/`BouncingProjectile` references choose the targets. |
| `BurnfaceBalanceImporter` (`BurntFace/`) | Heavy → each `BeamAttacks` `IDirectAttack.SetDamage`; Medium → each `HomingBallAttacks` `IProjectileAttack.SetProjectileWeaponDamage`; Light → every `BasicTurret` found by `FindObjectsOfType<BasicTurret>()`. | Turrets are discovered scene-wide; the serialized `HomingBallAttacks`/`BeamAttacks` arrays are the other target lists. |
| `CrisantaBalanceImporter` (`Crisanta/`) | Overrides `SetLifeStat`: Life = chart `Life Base` × (1.5 if `Crisanta.IsCrisantaRedux`, else 1), used as both base and max. Heavy → `ShockWaveAttack.SpawnedAreaAttackDamage`, `MeleeHeavyAttack.SetDamage`, `SlashDash.SetDamage`; Medium → `InstaLightningAttack.SpawnedAreaAttackDamage`, `MeleeLightAttack.SetDamage`; Critical → `DiagonalSlashDash.SetDamage`; Light → `ProjectileAttack.SetProjectileWeaponDamage`; Contact Damage → every `EnemyAttack` in children `ContactDamageAmount`. | `Crisanta.IsCrisantaRedux` is a serialized `Crisanta` field (`Crisanta.cs`); the exported scenes `D06Z01S25_LOGIC.unity` and `D22Z01S19_LOGIC.unity` serialize `IsCrisantaRedux: 1`. `GetLifeBase` is not used by this override. |
| `EsdrasBalanceImporter` (`EcclesiaBros/Esdras/`) | Light → `MeleeLightAttack.SetDamage` and the first `BossStraightProjectileAttack` in children `SetProjectileWeaponDamage`; Critical → `MeleeHeavyAttack.SetDamage`; Heavy → `MeleeSingleSpinAttack.SetDamage`, `LightningAttack.SpawnedAreaAttackDamage`, `LightningInstaAttack.SpawnedAreaAttackDamage`; Medium → `SpinDashAttack.SetDamage`. | Null checks for the two lightning areas and the projectile lookup. |
| `LegionaryBalanceImporter` (`EcclesiaBros/Esdras/`) | Heavy → `LightningSummonAttack.SpawnedAreaAttackDamage`; Medium → `MeleeHeavyAttack.SetDamage`; Light → `MeleeSingleSpinAttack.SetDamage`. | Null-guarded summon. |
| `PerpetuaBalanceImporter` (`EcclesiaBros/Perpetua/`) | Light → `DashAttack.SetDamage`; Heavy → `SummonAttack.SetSpawnsDamage` and `ProjectileAttack.SetDamage`. | Medium and Critical columns are not read here. |
| `ElderBrotherBalanceImporter` (`ElderBrother/`) | Light → first `BossJumpAttack` in children `SetDamage`; Medium → `CorpsesSummonAttack.SpawnedAreaAttackDamage` and `MaceSummonAttack.SpawnedAreaAttackDamage`; Contact Damage → every `EnemyAttack` in children `ContactDamageAmount`. | Null-guarded summon attacks. |
| `PontiffGiantBalanceImporter` (`PontiffGiant/`) | Critical → `Beam` `ISpawnerAttack.SetSpawnsDamage`; Light → `LightningAttackInstant` spawner, `ToxicProjectile` projectile, and `SwordMeleeAttack` direct attack at `(int)(GetLightAttackDamage * SwordDamagePercentage)`; Medium → `MagicBullets` projectile and `MagicShockwave` spawner; Heavy → `MachinegunShooter` projectile; `PontiffSword` life = `(int)(GetLifeBase * SwordHealthPercentage)` as a new `Life(life, LifeUpgrade, life, 1f)`. | Serialized public floats `SwordHealthPercentage = 0.19f` and `SwordDamagePercentage = 0.5f` (`DetailedInfoBox` describes their use); `GetLifeBase`/light are parsed ints before multiplication/truncation. |
| `PontiffOldmanBalanceImporter` (`PontiffOldman/`) | Heavy → `MachinegunShooter` projectile; Light → `LightningAttack` and `LightningAttackInstant` spawners; Critical → `MagicProjectile` projectile; Medium → `ToxicProjectile` projectile. | Null-guarded objects. |
| `QuirceBalanceImporter` (`Quirce/`) | Heavy → `InstantProjectile` direct and `FireDash` spawner and `MeleeDash` direct; Light → `InstantProjectile` spawner and `MovingInstantProjectile` direct; Critical → `FireDash` direct; Medium → `Plunge` direct and spawner, `SplineThrow` projectile, `AreaSummon` spawner, `MultiTeleportPlunge` direct and spawner, `LandingAreaSummon` spawner. | One serialized `GameObject` can receive both an `IDirectAttack` and an `ISpawnerAttack` write in the same method (for example `InstantProjectile`, `FireDash`, `Plunge`, `MultiTeleportPlunge`); both component types are looked up independently. |
| `TresAngustiasBalanceImporter` (`TresAngustias/`) | Medium → private `maceAttackDamage`; Light → private `spearAttackDamage`; both are applied to `singleAnguishLance`, `singleAnguishMace`, and `singleAnguishShield` (`spearAttack.SetDamage(spearAttackDamage)` and `maceAttack.PathFollowingProjectileDamage = maceAttackDamage`); Heavy → first `BossAreaSummonAttack` in children `SpawnedAreaAttackDamage`; `ScrollSpeeds` entries with matching `GameMode` → `ScrollableModulesManager.speed`. | `ScrollSpeeds` is a serialized `List<LevelScrollSpeed>` (`GameMode`, `Speed`); the inspected `D03BZ01S01_LOGIC.unity` serializes `GameMode: 1, Speed: 0.5` and `GameMode: 2, Speed: 1` (`GAME_MODES` order: `MENU`, `NEW_GAME`, `NEW_GAME_PLUS`, `BOSS_RUSH`, `DEMAKE`). The scene-wide `FindObjectOfType<ScrollableModulesManager>()` is the target. `ScrollSpeeds` is a per-Boss mode selection, not a global chart rule. |

The summary of column use beyond the base writes is therefore uneven: `Light Attack` is read by 12 of the 14 subclasses, `Medium Attack` by 11, `Heavy Attack` by 11, `Critical Attack` by 5, `Contact Damage` by 3, and `M.A. Cooldown` by 1. `L.A. Cooldown`, `H.A. Cooldown`, and `Vulnerable Lapse` have no inspected subclass reader. `AmanecidasBalanceImporter` keeps only the base mapping and never reads an attack column. The source-level scan is complete for the subclass list and their `ApplyLoadedStats` bodies; the values written to any one instance still depend on which serialized component references are assigned in the scene (`GAP-ENB-03` covers the unenumerated instance-level attack inventory).

### Boss attacks outside the chart columns

Boss attack damage is not limited to the `ApplyLoadedStats` targets. Some attack classes derive a `Hit` from the owner's `Strength.Final`, with their own prefab multipliers:

- `Assembly-CSharp/Gameplay/GameControllers/Bosses/BejeweledSaint/Attack/BejeweledDivineBeam.cs` `OnStart` builds `_beamHit` with `DamageAmount = WeaponOwner.Stats.Strength.Final * 0.8f`.
- `Assembly-CSharp/Gameplay/GameControllers/Bosses/BejeweledSaint/Attack/BejeweledSaintArmAttack.cs` builds `DamageAmount = Owner.Stats.Strength.Final`; `BejeweledSmashHand.cs` builds `WeaponOwner.Stats.Strength.Final * 0.5f`.
- `Assembly-CSharp/Gameplay/GameControllers/Bosses/Isidora/HomingBonfireAttack.cs` `SetupProjectileWeapon` calls `projectileWeapon.SetDamage((int)base.EntityOwner.Stats.Strength.Final)`.
- `Assembly-CSharp/Gameplay/GameControllers/Bosses/Quirce/Attack/BossSplineFollowingProjectileAttack.cs` `OnStart` builds `_weaponHit` with `DamageAmount = base.EntityOwner.Stats.Strength.Final`; its `SetProjectileWeaponDamage(int damage)` assigns `PathFollowingProjectileDamage` only when `damage > 0`.

Read time is per class and per call site. `BejeweledDivineBeam` and `BejeweledSmashHand` are `Weapon` subclasses that cache the hit in `OnStart`; `BejeweledSaintArmAttack`, `BossSplineFollowingProjectileAttack`, and `HomingBonfireAttack` are `EnemyAttack` subclasses. `EnemyData.SetValueToAllTargets` re-invokes `OnStart` only on the first `EnemyAttack` in children, not on every attack component. A `Strength` write therefore reaches a per-call reader, but an attack that cached its hit at `OnStart` is not guaranteed to be refreshed by the mod pass. No universal attack mapping follows from the chart `Strength` column; full per-attack tracing is `GAP-ENB-03`.

### Derived scaling and mode-dependent actor fields

- **Quirce's attack configuration list.** `QuirceBehaviour.OnStart` calls `SetAttacksConfiguration`: when `Core.GameModeManager.IsCurrentMode(GameModeManager.GAME_MODES.NEW_GAME_PLUS)`, it replaces `attacksConfiguration` with `ngPlusAttacksConfiguration`; there is no numeric scaling factor. The lists contain `QuirceAttackConfig` entries with `attackType`, `preparationSeconds`, `multiAttackTimes`, and `waitingSecondsAfterAttack` (`QuirceBehaviour.cs`). In `D09Z01S03_LOGIC.unity`, for example, `attackType: 0` has preparation 1.5 and wait 2 in `attacksConfiguration` but 1 and 1.5 in `ngPlusAttacksConfiguration`; `attackType: 1` has `multiAttackTimes: 2` and wait 2 versus 4 and 0.5; `attackType: 6` has wait 2.3 versus 1.5. The lists are serialized on the scene object; they are not chart columns. This is a per-Boss mode selection, not evidence of a global NG+ multiplier.
- **Per-Boss phase thresholds and other scripted numbers** are actor-owned; see the next section.

### Actor-owned cooldowns and projectile cadence

Enemy and Boss attack cooldowns are actor fields outside the balance charts. Shared countdown semantics are owned by [combat-and-timing.md](combat-and-timing.md#cooldowns-and-ability-timers); these sampled field names, values, and consumers are actor-level facts:

- `QuirceBehaviour.AttackCoolDown = 2f` has no read found in its class by text search, so it is not established as an effective timer.
- `LesmesBehaviour.AttackCoolDown = 2f` is compared with `_currentAttackLapse` in its update.
- `JarThrowerBehaviour.AttackCooldown = 2f` feeds the `JarThrowerAttackState.CurrentAttackCoolDown` countdown.
- `LanceAngelBehaviour.AttackCooldown = 2f`, `WallEnemyBehaviour.AttackCooldown = 2f`, and `WheelCarrierBehaviour.AttackCoolDown = 2f` are per-behaviour fields.
- `HomingTurretAttackState.currentCooldown` is derived from its `AttackCooldown`; `Isidora` passes an `attackCooldown` argument through `HomingBonfireBehaviour.SetupAttack`.
- `ProjectileWeapon._hitCooldown = 0.1f` is a projectile hit cadence, not an ability cooldown.
- `BejeweledSaintBalanceImporter.SetHandLineAttackCooldown` parses the Boss chart column `"M.A. Cooldown"` into a `BejeweledSaintBehaviour` attack config `cooldown` (mapping and inspected chart values are in the Boss table and chart notes above). Other Boss chart cooldown constants and column uses remain under `GAP-ENB-01`.

## Phase and scripted numeric behavior

There is no single phase system; at least two independent layers are visible.

### `BossFightManager` phase intervals

`Assembly-CSharp/Gameplay/GameControllers/Bosses/BossFight/BossFightManager.cs` serializes `Enemy Boss` and `BossPhase[] Phases`. `BossPhase` (`Assembly-CSharp/Gameplay/GameControllers/Bosses/BossPhase.cs`) has a string `Id` and a `Vector2 PhaseInterval` (`[MinMaxSlider(0f, 100f)]`). `GetCurrentPhase` computes `currentBossLife = Boss.CurrentLife / Boss.Stats.Life.Base * 100f` (or 100 when the Boss GameObject is inactive) and returns the first phase whose interval contains that percentage inclusively (`x <= currentBossLife <= y`). `SetCurrentActivePhase` is called at `StartBossFight`, `Init`, and every `OnDamaged`; it marks the matching phase `IsActive` and sets `CurrentBossPhaseId`. `Boss.CurrentLife` is `Entity.CurrentLife` → `Stats.Life.Current` (`Entity.cs`). Consumers include `BejeweledSaintBehaviour.GetCurrentPhase`, which maps `CurrentBossPhaseId` `"state1"`/`"state2"`/`"state3"` to its Phase1/Phase2/Phase3 and, for state2/state3, sets `HoldersManager.holdersToFall` to 4/5 (the `BejeweledSaintHolder` logic is its own owner); `BossFightAudio.SetBossTrackState` receives the same normalized life for music (presentation, not a gameplay value here).

Serialized examples read from exported scenes (not a complete phase census):

| Scene with `BossFightManager` | Boss Id in the scene | Serialized `Phases` intervals (% of `Life.Base`) |
| --- | --- | --- |
| `Assets/#Design/#CVSTODIA/D01 - Feudal District/D01Z04 - BuriedChurch/D01Z04S18 - Buried Church/D01Z04S18_LOGIC.unity` | `BS01` | `state1` 75–100, `state2` 30–75, `state3` 0–30 |
| `.../D02 - Convent District/D02Z03 - Convent/D02Z03S20 - Convent/D02Z03S20_LOGIC.unity` | `BS03` | 75–100, 50–74, 25–49, 0–24 |
| `.../D04 - Prima Church District/D04Z02 - Archcathedral/D04Z02S22 - Archcathedral/D04Z02S22_LOGIC.unity` | `BS05` | 75–100, 30–75, 0–30 |
| `.../D20 - Maze of the Sleepers/D20Z02 - Sea Cave/D20Z02S08 - Sea Cave/D20Z02S08_LOGIC.unity` | `BS202` | one interval `{x: 0, y: 0}` |

The last row is a serialized 0–0 interval, not a verified live phase rule: it would match only at exactly 0% of `Life.Base`. Other inspected scenes with `PhaseInterval` also exist (`D01BZ08S01` with `BS201`, for example, shows `{x:0, y:0}`); the four rows are representative and do not claim that every Boss has meaningful serialized phases. The ratio has `Life.Current` as its numerator and `Life.Base` as its denominator; a change to either one moves the computed percentage (the `EnemyStatsPatch` life write can change both, see reach below), while the serialized interval itself remains a constant.

### Per-Boss phase scripts

Separate scripts implement their own phases with ratios of life:

- `CrisantaBehaviour.CheckNextPhase` (`Assembly-CSharp/Gameplay/GameControllers/Bosses/Crisanta/CrisantaBehaviour.cs`), called from its `Damage()` override, computes `GetHealthPercentage() = CurrentLife / Stats.Life.Base` and changes FIRST → SECOND below 0.6, SECOND → LAST below 0.3. The threshold is strict `<`; a runtime value exactly at 0.6 stays in FIRST. The transitions are on the class's `CrisantaPhases` list (serialized), not the Boss chart.
- `BurntFaceBehaviour.CheckNextPhase` and `WickerWurmBehaviour.CheckNextPhase` run from their `Damage()` overrides and use the same `CurrentLife / Stats.Life.Base` ratio: FIRST → SECOND below 0.75, SECOND → LAST below 0.5. `BurntFaceBehaviour` also enqueues a `RELEASE_SECOND_HAND` attack on entering LAST. The per-actor phases are separate from the `BossFightManager` intervals above.
- `AmanecidasBehaviour` uses life ratios for attack selection: `(int)(Amanecidas.CurrentLife * 3f / Amanecidas.Stats.Life.Final)` decides whether a pillar attack pair is removed/kept (lines near 645–656), and three branches compare `Amanecidas.CurrentLife > Amanecidas.Stats.Life.Final / 2f` to select different attack parameters/repetition counts (for example lines near 2176, 2278, and 2497). These use `Life.Final`, not `Life.Base`. `Amanecidas` exposes `CurrentLife` through its stats; the property is in `Amanecidas.cs` / `Entity.cs`.
- `BejeweledSaintBehaviour` derives its `Phase1/2/3` from `BossFightManager.CurrentBossPhaseId` as described above; the phase-to-`holdersToFall` count is the numeric consequence at the boundary.
- Other Bosses and enemies use further state machines, cooldown fields, animation-event attack windows, and serialized arrays (for example `QuirceBehaviour` attack config lists and `TresAngustiasBalanceImporter.ScrollSpeeds`). They are not exhaustively enumerated here. Shared countdown semantics are owned by [combat-and-timing.md](combat-and-timing.md#cooldowns-and-ability-timers); sampled actor cooldown fields and values are collected under [Actor-owned cooldowns and projectile cadence](#actor-owned-cooldowns-and-projectile-cadence).

These examples show that the phase denominator differs (`Life.Base` for `BossFightManager` and several behaviours, `Life.Final` for Amanecidas), and that no single threshold or phase count applies to all Bosses.

## Columns without an inspected consumer, parser limits, and evidence limits

- **Boss with chart row but no importer found:** `BS201` Isidora has `Id: BS201` in `Isidora.prefab` and in the exported scenes `D01BZ08S01_LOGIC.unity` and `D22Z01S18_LOGIC.unity`; a GUID search over all exported `.prefab`/`.unity` files found no reference to any of the 14 `BossBalanceImporter` subclass scripts in those assets. The only reader of `BossesBalanceChart` found in C# is `BossBalanceImporter.LoadStats`. This is negative reach evidence only: Isidora's chart row is not proven unused (a different path may read the table), but no consumer was found in inspected source and assets. `GAP-ENB-02`.
- **Chart membership does not imply a consumer:** a chart row does not imply an importer, and an importer does not imply a matching row in a custom chart. `GAP-ENB-01`.
- **Prefab/scene overrides:** comparisons use base `.prefab` serialized values and named scene excerpts; scene-level overrides and all prefab instances were not individually enumerated. The `LifeMaximun` clamp examples are derived from the source formula and base prefab files, not a runtime measurement. `GAP-ENB-05`.

## Current-mod reach: Enemy Stats Patch

The shared patch model is defined by [mod-patch-lifecycle.md](mod-patch-lifecycle.md): `EnemyStatsPatch` derives from `BaseStatsPatch` and carries `List<EnemyData> statsPatches`; `EnemyData` has required `entityId`, `entityStats`, `platformCharacterController`, nullable `tearsDrop`, and nullable `contactDamage`. Its runtime state is held by `PatchSession`, not by serialized fields. The domain-specific reach is below.

### What `EnemyStatsPatch` can write on live enemies

`EnemyData.SetValueTo` (`Blasphemous.Framework.Stats/StatsPatching/EntitiesStats/EnemyStats/EnemyData.cs`) and its subcomponents write non-null JSON fields only:

| Value family / field | Write path on the live target | Conditions and limits |
| --- | --- | --- |
| `entityStats.life` | `EntityStatsValues_Enemy.life` → `AttributeValues.SetValueTo(stats.Life)` (resets `Bonus` to 0, writes non-null `baseValue`→`Base`, `initialValue`→`_initialValue`, `upgradeIncrement`→`_upgradeValue`, and if `upgradeCount` is non-null runs `ResetUpgrades()` then `Upgrade()` that many times). Read-only `bonusValue`/`finalValue` are not assigned. | Fields outside `AttributeValues` (including the serialized `LifeMaximun` ceiling) have no DTO field. `EnemyData.SetValueToAllTargets` subsequently calls `stats.Life.SetToCurrentMax()`, so `Life.Current` becomes the computed max after the write; with `uncapMaxValue` on, that max ignores the prefab `LifeMaximun` ceiling. |
| `entityStats.strength` | `AttributeValues.SetValueTo(stats.Strength)`. | The same `AttributeValues` semantics; non-null fields only. `Strength.Final` consumers see the new value on later attack construction, subject to each attack's read time (see the sampled attack paths above). |
| `entityStats.defense` | `AttributeValues.SetValueTo(stats.Defense)`. | Incoming enemy damage subtracts `Defense.Final` in `Entity.Damage`; the shared formula is owned by [combat-and-timing.md](combat-and-timing.md#incoming-damage-on-an-enemy). |
| `entityStats.physicalDamageReduction`, `contactDamageReduction`, `magicDamageReduction`, `lightningDamageReduction`, `fireDamageReduction`, `toxicDamageReduction` | Each `AttributeValues.SetValueTo` on `Stats.NormalDmgReduction`, `ContactDmgReduction`, `MagicDmgReduction`, `LightningDmgReduction`, `FireDmgReduction`, `ToxicDmgReduction`. | For enemy incoming damage these reductions take effect only through the `applyEnemyDamageReduction` Mechanics Patch path; the switch and formula are owned by [mod-patch-lifecycle.md](mod-patch-lifecycle.md#mechanics-patch-switches-are-startup-only-and-default-on) and [combat-and-timing.md](combat-and-timing.md#incoming-damage-on-an-enemy). The DTO write itself does not change the damage path. |
| `platformCharacterController` | Seven nullable properties: `walkingAcceleration`→`WalkingAcc`, `walkingDrag`→`WalkingDrag`, `maxWalkingSpeed`→`MaxWalkingSpeed`, `airborneAcceleration`→`AirborneAcc`, `jumpingSpeed`→`JumpingSpeed`, `jumpingAcceleration`→`JumpingAcc`, `jumpingAccelerationTime`→`JumpingAccTime`. | The target is a `PlatformCharacterController` on the **same GameObject** (`EnemyData.GetPcc` calls `enemy.gameObject.GetComponent<PlatformCharacterController>()`); absent component = no controller writes. `TraverseUtils.SetValueIfNotNull` skips absent JSON fields. This writes the controller, not `Stats.Speed`; movement consumers/overrides are owned by [penitent-and-progression.md](penitent-and-progression.md#movement-and-platform-control) and [world-encounters-and-modes.md](world-encounters-and-modes.md). No range or state validation is performed by the DTO. |
| `tearsDrop` | `obj.purgePointsWhenDead = tearsDrop.Value` when non-null. | `purgePointsWhenDead` is a `float` on `Enemy` (default `10f`); the game's death/reward code consumes it. No chart field is involved. |
| `contactDamage` | The first `EnemyAttack` in children (`GetComponentInChildren<EnemyAttack>()`) has `ContactDamageAmount = contactDamage.Value` when non-null. | Only that one `EnemyAttack`'s `ContactDamageAmount` is written; other `EnemyAttack` instances, `ContactAttackForce`, `ContactDamageType`, `Force`, and all subclass attack damage fields are not reached. After the writes, `SetValueToAllTargets` re-invokes `EnemyAttack.OnStart` through `Traverse.Create(enemyAttack).Method("OnStart").GetValue(new object[] { })` to rebuild `ContactHit`; the call has no null guard in the inspected code (`GAP-ENB-06`). |

The `EnemyData` **write order** in `SetValueToAllTargets` is: `SetValueTo(enemy)` for each target (stats → controller → purge points → contact damage), then `enemy.Stats.Life.SetToCurrentMax()`, then the `EnemyAttack.OnStart` re-invocation. `TryGetTargets()` (`UObject.FindObjectsOfType<Enemy>().Where(x => x.Id == entityId).ToList()`) finds all loaded, active `Enemy` objects with that exact string `Id` (C# string equality); it does not filter by Boss/normal subclass. `EnemyData.GetValueFrom` / `GetValueFromFirstTarget` read the same fields back in the same shape for export and do not themselves apply changes.

### Activation, scene pass, and reinitialization

Shared registration, activation refresh, snapshot iteration, and pass timing are owned by [mod-patch-lifecycle.md §Scene-driven passes](mod-patch-lifecycle.md#scene-driven-passes) and [§Activation](mod-patch-lifecycle.md#activation). The enemy-specific gate is in `PatchController.PatchEnemyStats`: it visits an `EnemyData` entry only when its `entityId` is in the distinct `Id` values of `Entity.LivingEntities`. `EnemyData.TryGetTargets()` then matches loaded `Enemy` objects with `x.Id == entityId` via `FindObjectsOfType<Enemy>()` (exact `Id`, no Boss/normal filter). `Entity.Awake` adds an actor to the static `LivingEntities` list and `Entity.OnDestroy` removes it; the list is not cleared on death, so it is an awake/not-destroyed set rather than a health check.

Consequences specific to this family (the shared rules are links, not restated here):

- **Pass-time only.** A matching enemy present at a game-scene pass is written; one spawned later is not retroactively written until a later pass. The shared trigger and toggle timing are owned by [mod-patch-lifecycle.md §Scene-driven passes](mod-patch-lifecycle.md#scene-driven-passes) and [§Activation](mod-patch-lifecycle.md#activation).
- **New scene, new objects.** A new scene creates new `Enemy` instances from prefab values and an active entry is applied again at its next pass; the process-lifetime registration state is owned by [§`PatchSession` is process-level](mod-patch-lifecycle.md#patchsession-is-process-level).
- **Reinitialization is write-time, not a re-import.** After the writes, `SetValueToAllTargets` does `Life.SetToCurrentMax()` and re-invokes the first `EnemyAttack.OnStart` via Traverse (so `ContactHit` is rebuilt and `Life.Current` becomes the computed max). The mod does not call `EnemyStatsImporter.SetEnemyStats`, rebuild chart lists, or re-run `BossBalanceImporter.ApplyLoadedStats`/`OnStart`. A matching enemy without an `EnemyAttack` has no null guard at that call (`GAP-ENB-06`).
- **No rollback.** Writes remain on living enemies after a patch is deactivated or removed; the shared restoration boundary is [mod-patch-lifecycle.md §Incomplete restoration — what can and cannot be undone](mod-patch-lifecycle.md) (GitHub slug: `incomplete-restoration--what-can-and-cannot-be-undone`) and `GAP-MOD-03`.
- **Prayer routes are not Boss reach.** Current Prayer hit code uses `BossAreaSummonAttack`/`BossInstantProjectileAttack`/`BossStraightProjectileAttack` on the Penitent's own prayer attacks (`Core.Logic.Penitent` / prayer-use objects), not on a Boss actor. Shared routes are owned by [mod-patch-lifecycle.md §Prayer hit reprocessing and aggregation](mod-patch-lifecycle.md#prayer-hit-reprocessing-and-aggregation); the class-name overlap is not enemy/Boss reach.

### What is not rewritten, and extension points

**No inspected path at this commit** reaches the following through a Stats Patch, Harmony patch, or config switch: enemy/Boss chart assets and tables (`BalanceChart`, `EnemiesBalanceItems`, `LoadedBosses`, `BossesBalance`), `EnemyStatsImporter` or `BossBalanceImporter` fields/selection, per-Boss attack damage fields (`IDirectAttack.SetDamage`, `IProjectileAttack.SetProjectileWeaponDamage`, `ISpawnerAttack.SetSpawnsDamage`, and the concrete fields they set), `BossAreaSummonAttack.SpawnedAreaAttackDamage`, `SimpleDamageArea.Damage`, `EnemyAttack` fields other than the first `ContactDamageAmount`, `Crisanta.IsCrisantaRedux` scaling, `PontiffGiantBalanceImporter.SwordHealthPercentage`/`SwordDamagePercentage`, `BejeweledSaint` `M.A. Cooldown` config, `TresAngustias.ScrollSpeeds`, `QuirceBehaviour` attack configuration lists, `BossFightManager`/`BossPhase` intervals, per-Boss phase thresholds or timers, `StuntTime`/hit-stun fields, and enemy cooldown fields. These are negative reach statements bounded by the inspected fields and owners, not claims of impossibility. Coverage: `VAL-ENB-REACH-01`/`VAL-ENB-REACH-02` in [coverage-and-gaps.md](coverage-and-gaps.md#enemies-and-bosses); related shared limits are `GAP-CMB-04`, `GAP-MOD-03`, and `GAP-MOD-04`.

The only data-level extension seam is the public Stats Patch registration/DTO surface itself: another mod can register an `EnemyStatsPatch` data entry over the same writable fields (the DTO lists and writer components are public). Adding reach to a new field requires a code change in this repository (a new DTO field/writer or a Harmony route), not a JSON-only extension. No hook at `EnemyStatsImporter.SetEnemyStats`, `BossBalanceImporter.Start`, or the spawn/level pass was found.

## Gaps and limits

Gap categories, required fields, and status definitions are owned by [coverage-and-gaps.md](coverage-and-gaps.md#gap-categories-and-required-fields) and [coverage-and-gaps.md §Coverage statuses and their meanings](coverage-and-gaps.md#coverage-statuses-and-their-meanings). This page's named gaps are linked below to their entries in [coverage-and-gaps.md §Initial gap register](coverage-and-gaps.md#initial-gap-register).

[GAP-ENB-01](coverage-and-gaps.md#initial-gap-register), [GAP-ENB-02](coverage-and-gaps.md#initial-gap-register), [GAP-ENB-03](coverage-and-gaps.md#initial-gap-register), [GAP-ENB-04](coverage-and-gaps.md#initial-gap-register), [GAP-ENB-05](coverage-and-gaps.md#initial-gap-register), [GAP-ENB-06](coverage-and-gaps.md#initial-gap-register), [GAP-ENB-07](coverage-and-gaps.md#initial-gap-register), [GAP-ENB-08](coverage-and-gaps.md#initial-gap-register).

Related shared gaps referenced, not redefined here: `GAP-CMB-01`/`GAP-CMB-03` (attack and cooldown enumeration gaps recorded by combat), `GAP-CMB-04` (no current path to status/timing fields), `GAP-MOD-03` (incomplete restoration), `GAP-MOD-04` (no hot reload/unregister), `GAP-WLD-01` (asset/PlayMaker residual), and `GAP-WLD-NGP-01` (per-Boss mode fields; the representative Quirce and Tres Angustias values are documented here).

## Static review

Static-only review: the source and asset checks summarized on this page were not validated by a game launch, runtime test, or deployment.
