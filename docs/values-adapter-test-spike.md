# Values adapter test-host spike

Date: 2026-12-12. Scope: implementation of #35, the feasibility spike for the values-adapter
contract tests in #32.

## Question

Can the existing net48 xUnit project exercise the framework's real serialization contract for a
Values class without launching the game? Three points had to hold before the full contract test
was planned:

1. the test host loads the game assembly types referenced by Values fields;
2. the mod log is callable outside the game;
3. a Values instance survives a round trip through the real stats-patch serializer settings.

## Result

All three hold in the current test host.

- **Game types load.** The test project references the `net35` Mod project, and the net48 test
  host loads the game types those Values fields reference, including `ObjectEffect`,
  `ObjectEffect_Stat`, `ObjectEffect.EffectType`, `ObjectEffect.Condition`, and the `Tools.Items`
  effect types. `BloodPenitenceBeadEffectValues` can be constructed and reflected over without a
  Unity runtime.
- **`ModLog` is callable.** `ModLog.Info(...)` runs outside the game and does not throw, so a
  dispatch test can assert that the shared mismatch warning is emitted.
- **The real serializer settings round-trip a Values instance.**
  `JsonSerializerSettingsFactory.CreateStatsPatchSettings()` is the settings factory used by
  `StatsFramework.OnRegisterServices`. A `BloodPenitenceBeadEffectValues` instance with every
  public field filled serializes to JSON, deserializes back as `ObjectEffectValues`, resolves to
  the same concrete type through `TypeNameHandling`, and keeps every public field equal.

The spike lives in
`Blasphemous.Framework.Stats.Tests/ValuesRoundTripSpikeTests.cs`. It fills public instance fields
with type-specific sentinels, serializes, deserializes, and compares each field through the same
serializer settings.

## Consequence for #46

The full contract test can use the non-degraded variant: reflect over every Values type, fill its
public fields, round-trip through `CreateStatsPatchSettings()`, and compare field by field. A
checked-in field manifest remains the drift record. No plain-object fallback is needed.

## Reproduction

```powershell
dotnet test Blasphemous.Framework.Stats.sln -c Release
```

Passing on 2026-12-12: 3 tests passed, 0 failed.
