# Typed Values adapter and accessor consolidation

Adding an effect value type used to mean copying an object-dispatch block into every Values
class: an `object` overload that tests `is <target>`, calls the typed method on a hit and
delegates to `base` otherwise, plus a null validation at the top of both typed methods. The
pattern appeared 52 times across 26 Values files. Nothing marked it as optional, so it kept
being copied, and the copies had already drifted: both fallback branches logged "Error getting
value", and a null target threw while formatting the warning that was supposed to handle it.
The accessor contract was also split across `IAccessible_Class`, `IAccessible_Struct` and
`IAccessible_Polymorphic`, whose members were written `public abstract`.

Status: accepted

## Decision

- `ValuesAdapter<TTarget>` is the unconstrained adapter root. It owns the non-virtual typed
  entry pair (`GetValueFrom(TTarget)` / `SetValueTo(TTarget)`), the single null and type check,
  the shared mismatch warning and the object overloads. Subclasses implement only
  `protected abstract Read(TTarget)` / `Write(TTarget)`.
- `ObjectEffectValues<TTarget> : ObjectEffectValues` and
  `ObjectEffect_StatValues<TTarget> : ObjectEffect_StatValues` re-declare the typed entry and
  hooks for their own target type. Their object dispatch falls back exactly one level, so a
  stat target reaches the stat hooks, then the effect hooks, then the adapter warning.
- The non-generic `ObjectEffectValues` and `ObjectEffect_StatValues` remain the JSON `$type`
  targets and the owners of the effect and stat fields. Existing patch files therefore keep
  deserializing unchanged.
- The three dispatch points are deliberate. Each tier must resolve the next more specific
  target type at runtime while the non-generic parent keeps its JSON identity. A single
  non-generic dispatcher would need runtime casts at every tier; making the non-generic
  classes generic would change every `$type` value. Three implementations and six methods
  cover the whole hierarchy without a class-lattice or per-class overrides.
- A third-level Values class must call its stat parent through an explicit cast to
  `ObjectEffect_Stat`. Without the cast, `base.Read(obj)` binds to the stat hook and either
  fails to compile or recurses.
- `IValueAccessor<in T>` replaces the three legacy interfaces. Its members are ordinary
  `GetValueFrom(T)` / `SetValueTo(T)` members. The interface is contravariant, so an accessor
  for a base type can be used where a derived target is expected, and a Values class derived
  from an effect tier satisfies the interface without declaring it. The two generic tiers
  implement `IValueAccessor<TTarget>` for their own target so that a contravariant interface
  call reaches the derived typed hook instead of the root effect hook.
- `HitValues` becomes a plain class. It keeps `GetValueFrom(Hit)` and `SetValueTo(ref Hit)`,
  because the ref setter is the reason it never fit the class-target interface. Its call sites
  are unchanged.
- `PrayerAlliedCherubEffectValues` and `IncorruptHandBellValues` lose their interface
  declaration here and are deleted by the item patch lifecycle work (ticket #49), together
  with every reference to them; see `docs/migration-0.1.0.md`.
- `StatsPatchRegister`'s LINQ-shadowing `OfType<T>` and `SelectActive<T>` wrappers are deleted;
  call sites use `System.Linq` directly.

## Considered Options

- Keep the three interfaces and add the adapter: rejected. The point is one accessor contract;
  keeping the old types would preserve the two-family learning cost and the stale `public
  abstract` spelling.
- A single non-generic adapter with runtime type checks: rejected. Subclasses would lose the
  typed hooks, and every tier would repeat the cast ladder that the generic tiers now own.
- Make `ObjectEffectValues` and `ObjectEffect_StatValues` themselves generic: rejected. Their
  non-generic names are serialized `$type` values in existing patch files; renaming them breaks
  every shipped patch.
- Reflection-based dispatch in the root: rejected. It trades compile-time safety and ordinary
  virtual dispatch for a slower, harder-to-debug path with no contract benefit.
- A compatibility shim forwarding the old interfaces to `IValueAccessor`: rejected. There are
  no known external implementers, and the spec explicitly accepts the public breaking change.
- Leave the null validation in each Values class: rejected. It is the duplication the change
  removes; the entry point now validates once for both typed and object calls.

## Consequences

- A null target now warns and skips instead of throwing a `NullReferenceException`. A typed
  call that previously returned silently on null now emits the same warning. The write-side
  mismatch warning now says it was a write, not a read.
- Public fields, JSON field names and read/write semantics are unchanged for every migrated
  class; the non-generic `$type` targets still resolve.
- The removed interfaces are a breaking public API change. The assembly version stays at
  0.1.0; a release bump remains a manual maintainer action.
- The JSON contract is pinned by a round-trip test over every Values type through
  `CreateStatsPatchSettings()`, a checked-in field manifest
  (`docs/values-adapter-field-manifest.json`) and an invariant test against object-parameter
  accessors. The in-game export comparison is documented in
  `docs/values-adapter-in-game-verification.md`.
- `IValueAccessor<T>` is now the contract for the remaining data classes (`AttributeValues`,
  `EnemyData`, `PenitentData`, `InventoryItemData` and their components). `AGENTS.md` was
  corrected to name it.
