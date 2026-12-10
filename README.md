# Stats Framework

Stats Framework 是一个 Blasphemous（《渎神》）的 ModdingAPI 框架 Mod。它让其他 mod 通过 JSON 配置读写游戏内数据：忏悔者属性、敌人属性，以及背包物品（祷告 / 念珠 / 圣剑之心 / 遗物）的 effects 与 hit 数值。框架本身不添加游戏内容。

## 前置依赖

| 依赖 | 最低版本 | 说明 |
|---|---|---|
| [BepInEx](https://github.com/BepInEx/BepInEx) | 5.4.x（BepInEx 5） | Mod 加载器；需先按 Blasphemous ModdingAPI 的说明安装 |
| Blasphemous.ModdingAPI | 3.0.1 | Mod 加载与插件生命周期（本 mod 编译时引用 3.0.1） |
| Blasphemous.Framework.UI | 0.2.0 | UI 框架，提供 `UIFramework.dll` |
| Blasphemous.Framework.Levels | 0.1.4 | 关卡框架，提供 `LevelFramework.dll`；由 `Blasphemous.NewbieEltonLibs` 引用 |
| Blasphemous.CheatConsole | 1.1.0 | 控制台 Mod，提供 `CheatConsole.dll`；`statspatch` / `penitentstats` 命令依赖其 `ModCommand` 与命令注册扩展 |

`Blasphemous.NewbieEltonLibs`（0.4.0）已随发布包一同提供（`plugins/Blasphemous.NewbieEltonLibs.dll`），不需要单独安装，也不要再用其他版本覆盖它。

> `Blasphemous.Framework.Levels` 与 `Blasphemous.CheatConsole` 都是独立的 Mod，不会被本仓库的发布包打包。缺少其中任意一个，`StatsFramework.dll` 都会在加载或注册命令时因找不到程序集而失败。

## 安装

1. 安装 BepInEx 5（5.4.x）与 Blasphemous.ModdingAPI，确认游戏可以正常加载其他 ModdingAPI mod。
2. 安装前置框架/控制台 Mod，确认 `<游戏目录>/Modding/plugins/` 下至少有：
   - `UIFramework.dll`（`Blasphemous.Framework.UI`）
   - `LevelFramework.dll`（`Blasphemous.Framework.Levels`）
   - `CheatConsole.dll`（`Blasphemous.CheatConsole`）
3. 获取 `StatsFramework.zip`（发布包或本地构建产物 `publish/StatsFramework.zip`），将 zip **内容**解压到 `<游戏目录>/Modding/`。解压后目录结构应为：

   ```
   Modding/
     plugins/
       StatsFramework.dll
       Blasphemous.NewbieEltonLibs.dll
     data/
       Stats Framework/
         test_patch_penitent.json
         test_patch_enemy.json
         test_patch_items.json
         test_patch_prayer.json
   ```

   zip 的根层就是 `plugins/` 与 `data/`，因此目标是 `Modding/`，不是游戏根目录。

4. 启动游戏，确认 BepInEx 日志中没有 `StatsFramework` 的加载错误。首次启动会创建 `Modding/stats/` 目录。

## 使用

其他 mod 在 `OnRegisterServices` 中调用 `provider.RegisterStatsPatch(...)` 注册 patch；本框架在每次进入游戏场景时应用已激活的 patch。

控制台命令（需要 CheatConsole）：

- `statspatch list [active|inactive]` — 列出已加载的 patch
- `statspatch activate <patchName>` / `statspatch deactivate <patchName>` — 手动启用/停用 `activeType=Manually` 的 patch
- `penitentstats exportjson` / `penitentstats importjson` — 忏悔者属性导出/导入（仅 DEBUG 构建）

`data/Stats Framework/` 下的 `test_patch_*.json` 是 DEBUG 构建自动加载的示例 patch，也可作为 JSON 格式范本。

## 从源码构建

```bash
dotnet build Blasphemous.Framework.Stats.sln -c Debug
```

需要 .NET SDK 与配置好的 `nuget.bepinex.dev` 源（见 `Blasphemous.Framework.Stats/NuGet.Config`）。构建后 `Blasphemous.Framework.Stats/bin/Debug/` 下会生成 `StatsFramework.dll`；csproj 的 `Development` target 还会把产物复制到本机 Steam 的 `Modding/` 目录并打包 `publish/StatsFramework.zip`（路径为硬编码，换机器需修改）。
