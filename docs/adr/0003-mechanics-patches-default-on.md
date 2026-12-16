# Mechanics patches default to enabled

The framework ships two Harmony patches that change vanilla mechanics globally: one lifts the per-attribute `MaxValue` cap, and one makes enemies respect non-zero damage reduction. Both default to enabled because vanilla caps many attributes at unreasonably low values (for example 999 or 9999) and ignores enemy damage reduction, which blocks mod authors from testing values outside the vanilla range. The trade-off is that every player gets altered combat unless they disable the patches in `Modding/config/Stats Framework.cfg`; opt-in was rejected because a mod author would have to discover an invisible cap before seeing the feature work, while opt-out is one visible setting. The switches are read once at startup, so changing them requires a restart; disabling `uncapMaxValue` restores the vanilla `MaxValue` getter, and disabling `applyEnemyDamageReduction` restores the vanilla `TakeDamageAmount` path.

Status: accepted

## Consequences

- Combat behaviour changes for every player by default. The README documents the two keys, their defaults, and the restart requirement, and the configuration file exposes them on first launch.
- The two patches keep separate switches and separate reasons: the cap is a data limit that hides values, while the damage-reduction patch replaces a vanilla path that silently ignores a configured field.
- The setting is not hot-reloadable; switching it off takes effect on the next launch, not on the next level load.

> Scope note (2026-12-16): [ADR 0006](0006-fall-death-protection-switch.md) adds a third Mechanics Patch switch, `disableFallDeathProtection`, under the same default-on policy but with its own rationale. The decision and rationale above remain the record for the two combat patches described here.
