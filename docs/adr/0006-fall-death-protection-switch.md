# Fall-death protection becomes a mechanics switch

The framework adds a third Mechanics Patch, `disableFallDeathProtection`, to `Blasphemous.Framework.Stats.Config`. The switch is a `[JsonProperty]` `bool` defaulting to `true`. When it is `true`, the framework suppresses the vanilla "falling for too long" forced death implemented by `FreeFallSensor`: a Harmony prefix on `FreeFallSensor.KillPlayer()` lets the vanilla `FixedUpdate` continue to accumulate falling time and disable the sensor, but returns `false` before the lethal method runs, so life is not zeroed, `KillInstanteneously()` is not called, the `PlatformCharacterController` stays enabled, and vertical camera following is unchanged. When the switch is `false`, the prefix returns `true` and the vanilla method runs unchanged. The switch is read once at startup, so an edit takes effect on the next launch. This extends the default-on policy of [ADR 0003](0003-mechanics-patches-default-on.md) to a third switch with its own rationale: the team judged that a player stuck in an infinite fall can exit to the main menu, achieving the same exit-and-save-progress outcome, so the protection is not considered indispensable. The accepted consequence is that, while suppression is active, a fall can continue indefinitely; this change adds no recovery mechanism.

Status: accepted

## Consequences

- New installs suppress the vanilla fall-death protection by default. An existing config that predates the key also resolves to `true`, because the field initializer supplies the value when the key is absent; the startup save then writes the key into the file. A malformed or unreadable non-empty config keeps the existing load-failure behaviour.
- Only `FreeFallSensor`'s kill path is suppressed. Immediate deaths from contact with `CheckTrap` abyss or spike hazards, ordinary landing damage, and the other Mechanics Patches are unchanged.
- Setting `disableFallDeathProtection` to `false` restores the complete vanilla path: life is zeroed, `KillInstanteneously()` runs, the controller is disabled, and the camera stops following vertically.
- The switch joins the two existing keys in `Modding/config/Stats Framework.cfg`, follows the same startup-only read, and is not hot-reloadable.
- The README and the Mechanics Patch glossary entry must document the third key, its default, the effect of turning it off, and the restart requirement.
