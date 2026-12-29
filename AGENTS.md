## 构建与验证

```bash
dotnet build Blasphemous.Framework.Stats.sln -c Release
dotnet test Blasphemous.Framework.Stats.sln -c Release
```

- 编译警告几乎全是 `CS1591`（公共成员缺 XML 注释，`GenerateDocumentationFile=True` 所致），属预期，可忽略。
- Tests cover compiled metadata only, not in-game behaviour. Runtime verification still requires launching the game and checking `ModLog` and the CheatConsole commands.
- Packaging follows [ADR 0002](docs/adr/0002-template-baseline-migration.md). A normal build intentionally emits a `.nupkg` beside the assembly; the release workflow disables that implicit pack and packs explicitly into `publish/nuget`. Deployment is opt-in and has no hard-coded game path: `dotnet build Blasphemous.Framework.Stats.sln -c Release -p:DeployToGame=true -p:DevFolder="<game>/Modding"`.
- Language policy: the spec, the tickets, and every new or materially rewritten project document are written in English; untouched Chinese documents keep their language (see ADR 0002).

## 领域词汇（Glossary）

领域术语的定义、边界和避免使用的同义词以根目录 `CONTEXT.md` 为单一事实源。处理 Stats Patch、Traverse Utils、AutoModCommand、Loadout、Item ID 前缀、Effect 或 Hit，或编写相关 issue/spec/test 文档前，先读取 `CONTEXT.md`。

## 编码约定

- **For new code, access private members through `TraverseUtils.GetValue` / `TraverseUtils.SetValue`.** Use `SetValueIfNotNull` for nullable writes and `ValidationUtils.Validate` when validation is required. Do not add raw-reflection access. When editing a path that already calls Harmony `Traverse.Create` directly, follow that local pattern and leave unrelated refactoring out of the change.
- **JSON polymorphism.** An effect's `$type` must name a registered Values type exactly; an unregistered type is skipped, not mapped to a base script. When adding JSON apply or export support for an effect type, register its script type/Values type pair in `EffectTypeRegistry`. Serializer settings, the `$type` shape, and the full contract are owned by [Effect type mapping and JSON polymorphism](docs/engineering/values/mod-patch-lifecycle.md#effect-type-mapping-and-json-polymorphism).
- **Inventory IDs.** Resolve them through the bundled `Blasphemous.NewbieEltonLibs` helper `InventoryManagerExtensions`; `itemId` must carry the correct uppercase family prefix and match a live runtime object. The prefix families and lookup boundaries are owned by [Target selection and DTO fields](docs/engineering/values/equipment-and-inventory.md#target-selection-and-dto-fields).
- **公共 API 写 XML 注释**（`<inheritdoc/>` 也行）；新公共类型缺注释会新增 CS1591 警告。
- **代码标记**：只转发基类、留给未来字段的子组件标 `// PLACEHOLDER:`；空体但字段继承自基类的映射类标 `// SERIALIZATION ANCHOR:`。两者都是 JSON 的 `$type` 锚点，不可合并进泛型基类、不可删除；定义见 `docs/agents/code-markers.md`。
- **`#if DEBUG` 块**：仅 DEBUG 下存在（测试 patch 加载、导出命令、详尽日志）。别把 DEBUG 代码放进 Release 路径。
- **`net35` 限制**：语言特性（record、集合表达式、target-typed new）编译器允许，但运行时只能用 net35 存在的 BCL API；涉及 Unity/游戏内部 API 时按游戏版本（Unity 2017.4）查文档。

## 已知坑（改代码前先看）

- **Inventory effects are replaced by default; only Relics have a narrow in-place override.** `effectDeletions` destroys and `effectAdditions` creates separate components. Relic targets additionally accept exact-typed `effectOverrides` that pair a registered match condition with nullable writes, capture only changed mapped fields, and restore them on revert; that is not a default lifecycle for Prayers, Beads, or other families. Destroyed components can remain pending until the end of the frame, so override selection must ignore them. Read [Apply and revert boundaries](docs/engineering/values/mod-patch-lifecycle.md#apply-and-revert-boundaries) and [Relic-only in-place overrides](docs/engineering/values/relics.md#relic-only-in-place-overrides) before changing effect add/delete/override or revert behaviour.
- **敌人 patch 只对当前场景存活的敌人生效**（`Entity.LivingEntities` + `FindObjectsOfType<Enemy>`）。新场景加载会重新 PatchAllStats。
- **Read the prayer hit flow before changing its patches.** Some take over the original `OnApplyEffect` flow; another rewrites the hit produced by `CreateHit`. Understand the matching vanilla coroutine, call chain, and activation gate or prayer casting can break. Routes, aggregation, and boundaries are owned by [Prayer hit reprocessing and aggregation](docs/engineering/values/mod-patch-lifecycle.md#prayer-hit-reprocessing-and-aggregation).
- **PR03 tint material.** It is initialized on the first game scene load, when `StatsFramework.OnLevelLoaded` calls `PenitentLightBeamEffect_OnApplyEffect_Hit_Patch.GetTintMaterial()`. Do not move that call earlier.
- **伤害计算在 `HitPatchController`**：`CalculateFinalDamageWithBonuses(base, multiplier, damageBonuses…)` = `(base + Σ bonus×系数) × multiplier`；祷告伤害乘 `CalculatePrayerDamageMultiplier(prayerBonusEfficiency)`。`HitPatchData.FinalDamage` 是现成的组合公式。
- `PatchItemStats` 里 loadout 保存/重穿的代码被**注释掉**（曾经为了安全替换装备），别误以为 patch 会脱装备。
- 攻击速度解除上限的 WIP 已从编译树删除（原文件整体被注释）；放弃原因、待确认的冗余点和未实现部分见 `docs/wip/attack-speed-uncap.md`，不要再按旧文件恢复后再提交。

## Git 工作流

- 开发在 `dev` 分支；`main` 通过 PR 合入。
- **commit / push / PR 前必须先征求用户批准**（用户硬性要求，禁止自行 commit）。
- commit message 一律**全英文**（subject + body），格式遵循 conventional commits（`feat:`/`fix:`/`refactor:` 等，仓库历史即如此）。

## Agent skills

### Issue tracker

Issues and specs live as GitHub issues; use the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Default five labels: needs-triage / needs-info / ready-for-agent / ready-for-human / wontfix. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context：领域词汇存于根 `CONTEXT.md`；ADR 存于 `docs/adr/`（已纳入 git 跟踪）。See `docs/agents/domain.md`。

### Engineering docs

Before tracing or changing gameplay-driving numbers, effect/hit routing, or Stats Framework patch reach, read the [numeric architecture and Stats Framework values documentation](docs/engineering/values/README.md).
