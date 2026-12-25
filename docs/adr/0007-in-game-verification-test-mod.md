# Separate in-game verification test mod

The xUnit project can inspect compiled metadata and run behavioural tests without the game, but it cannot show that a built Stats Framework plugin actually loads under BepInEx and registers with ModdingAPI. A sibling project already uses a small, independently packaged test mod as an in-game startup probe; its merged CustomBackgrounds PR #40 follows that pattern with an otherwise empty `net35` mod. This repository adopts the same pattern rather than adding verification hooks to the framework's runtime code. The scope is deliberately a startup smoke check, not a gameplay test suite.

Status: accepted

## Decision

- **Separate identity.** The new project is `Blasphemous.Framework.Stats.TestMod`, producing an assembly and verification archive of the same name. Its plugin and ModdingAPI identities are `Blasphemous.Framework.Stats.TestMod`, its display name is `Stats Framework Test Mod`, its author is `NewbieElton`, and its version is `0.1.0`. The assembly targets `net35` and declares its BepInEx dependency on `Blasphemous.ModdingAPI` 3.0.1.
- **Empty startup probe.** `Main` is a `BaseUnityPlugin`. At startup it creates one `TestMod : BlasMod`, whose constructor passes the shared `ModInfo` identity to ModdingAPI, and then writes `[Blasphemous.Framework.Stats.TestMod] STARTUP_READY`. It has no commands, configuration, patch registration, or gameplay code and does not call Stats Framework APIs. The `0.1.0` version and author metadata follow the existing mod identity rather than introducing a second release scheme.
- **Same-build verification archive.** The test project references the framework through [`TargetProjectReference.props`](../../Blasphemous.Framework.Stats.TestMod/TargetProjectReference.props). Its post-build packaging copies the probe assembly, the referenced framework assembly produced by that build, and the resolved `Blasphemous.NewbieEltonLibs` runtime dependency into a unique ignored staging directory, then writes `Blasphemous.Framework.Stats.TestMod/publish/Blasphemous.Framework.Stats.TestMod.zip`. The archive contains exactly those three DLLs under `plugins/`. It excludes the framework's four DEBUG `test_patch_*.json` data files and separately installed host dependencies. The project is not packable as a NuGet package.
- **Additive to the solution.** The two existing projects and the new test project are in the solution, so the normal Release build produces both archives. The test project reads the framework as a project reference; the framework neither references nor packages the probe. `publish/StatsFramework.zip` and its six-entry layout remain unchanged.

## Runtime verification safeguards

The following boundaries were agreed before any write to the developer's game profile:

- **Authorised scope.** Runtime checking consists of one launch attempt on the selected developer profile and the simplest startup observation. It does not attempt to play, load a save, invoke console commands, or verify balance, patch effects, or save integrity.
- **Deploy only what differs.** The probe is added only when absent. An installed Stats Framework DLL or bundled library is overwritten only when its SHA-256 differs from the built artifact. The older installed framework DLL may not be reproducible from the repository, so it is copied to a backup and read back for hash verification before replacement. The same read-back applies to other candidate restore files. An unexpected deployment state stops the attempt.
- **Keep rollback narrow and hash-gated.** Cleanup restores an overwritten file only while its current hash still equals the hash that was deployed. A newly added probe is removed only when it still equals the deployed probe's original hash. Files from other mods are reported, never rolled back.
- **Protect framework-owned user data.** Existing files under Stats-owned `config/` and `stats/` are restored from their backups only if their content was rewritten. A timestamp-only change is reported without rewriting the file. Files newly created in Stats-owned runtime directories are retained and reported.
- **Stop and evidence rules.** Ordinary stop may be approved for the run; a force stop requires a separate decision. There is no automatic retry after a timeout, failed ordinary stop, environment problem, or ambiguous startup result. Pre-run logs are copied aside before launch. Runtime log and cache changes are retained as evidence rather than restored.

## Consequences

- Maintainers get an in-game signal with a distinctive marker while the production archive stays free of verification code. A passing unit-test suite and a successful ZIP audit still do not substitute for the startup probe.
- A successful probe only establishes the observed loading, registration, and initialisation evidence. It is not evidence that individual gameplay APIs, patches, or save behaviour are correct; those require separate, scoped checks.
- The verification archive always contains an empty probe and the framework build it was made against. Installing that archive in a real profile is an opt-in verification action, not part of a default build or deployment.
- Local runtime backups, pre-run logs, and captured evidence are run artifacts outside version control. The decision and actual results are recorded in the [2026-12-25 startup smoke verification](../verification/2026-12-25-test-mod-startup-smoke.md).
