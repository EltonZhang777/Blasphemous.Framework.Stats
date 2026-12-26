# Authoring C# item effects for vanilla items

This guide is for authors of external Blasphemous 1 mods who want to attach their own C# `ModItemEffect` to a shipped vanilla inventory item. Stats Framework owns the public registration entry point and the attachment boundary; your class owns the effect behavior, and the compatible Items runtime owns the effect's lifecycle. The registration API and its static checks are implemented, but this guide is not evidence that an effect has been observed in a running game. Player-visible behavior remains a runtime-verification question.

This is a separate authoring surface from JSON Stats Patches. A JSON item patch describes supported mapped writes and additions to existing game data. A C# external item effect supplies a concrete effect class whose callbacks can implement new behavior. Use this guide for the latter and the [mod patch lifecycle](../engineering/values/mod-patch-lifecycle.md) for JSON mechanics.

## Prerequisites and references

- Target a `net35` mod assembly and reference a compatible built `StatsFramework.dll` and `Blasphemous.Framework.Items` 0.2.0. The pinned Items assembly is optional to Stats at load time and is required when an external effect is actually registered or hosted. A missing or incompatible Items contract disables this C# surface and logs a diagnostic; the rest of Stats and its JSON support are independent.
- Reference `Blasphemous.ModdingAPI` 3.0.1 for `BlasMod` and `ModServiceProvider`; it brings `BepInEx.Core` 5.4.21 for the BepInEx plugin attributes. `Blasphemous.GameLibs` 4.0.67 supplies the game reference assemblies, not BepInEx. This repository builds those dependencies from its pinned package versions.
- Treat Items as compile-only input (`PrivateAssets="all"` and `ExcludeAssets="runtime"`). Ship your own mod DLL; do not copy Stats Framework, Items, ModdingAPI, or game assemblies into your archive as if they were yours. A player needs Stats Framework and a compatible Items 0.2.0 runtime installed separately. The test-mod archives in this repository are opt-in verification packages, not dependencies you should bundle or require.
- Declare the BepInEx dependencies your plugin actually uses. Because the example directly derives an Items effect base, it declares `[BepInDependency("Blasphemous.Framework.Items", "0.2.0")]` in addition to ModdingAPI 3.0.1 and Stats Framework 0.1.0. These attributes declare load-order and minimum-version edges; Stats itself does not require Items at load time. Do not require either verification test mod in a production mod.

## A complete minimal example

The following plugin uses only public interfaces. It defines its own concrete `ModItemEffectOnEquip` for the vanilla Rosary Bead `RB01`, registers it from its own `BlasMod` startup provider, and leaves all behavior to the Items host. Its callbacks only write log messages so that the wiring is visible; it does not change any game stat or claim a gameplay effect.

```csharp
using BepInEx;
using Blasphemous.Framework.Items;
using Blasphemous.Framework.Stats.ItemExtensions;
using Blasphemous.ModdingAPI;

namespace MyFirstItemEffect
{
    [BepInPlugin(ModId, ModName, ModVersion)]
    [BepInDependency("Blasphemous.ModdingAPI", "3.0.1")]
    [BepInDependency("Blasphemous.Framework.Stats", "0.1.0")]
    [BepInDependency("Blasphemous.Framework.Items", "0.2.0")]
    internal sealed class Main : BaseUnityPlugin
    {
        private const string ModId = "my.first.item.effect";
        private const string ModName = "My First Item Effect";
        private const string ModVersion = "0.1.0";

        private MyMod _mod;

        private void Start()
        {
            _mod = new MyMod();
        }
    }

    internal sealed class MyMod : BlasMod
    {
        internal MyMod()
            : base("my.first.item.effect", "My First Item Effect", "Your Name", "0.1.0")
        {
        }

        protected override void OnRegisterServices(ModServiceProvider provider)
        {
            provider.RegisterVanillaItemEffect<MyFirstBeadEffect>(
                "RB01",
                () => new MyFirstBeadEffect());
        }
    }

    internal sealed class MyFirstBeadEffect : ModItemEffectOnEquip
    {
        protected override void Initialize()
        {
            ModLog.Info("[MyFirstItemEffect] RB01 effect initialized.");
        }

        protected override void ApplyEffect()
        {
            ModLog.Info("[MyFirstItemEffect] RB01 effect applied.");
        }

        protected override void RemoveEffect()
        {
            ModLog.Info("[MyFirstItemEffect] RB01 effect removed.");
        }

        protected override void Update()
        {
        }

        protected override void Dispose()
        {
            ModLog.Info("[MyFirstItemEffect] RB01 effect disposed.");
        }
    }
}
```

Keep the effect class's lifecycle callbacks lightweight. In a real effect, put your own implementation in those protected overrides; it runs when the Items host calls it, not when registration is requested. The logs above are only an author-facing illustration and are not emitted by Stats.

## Register during startup, with your own provider

Call `RegisterVanillaItemEffect<TEffect>` on the `ModServiceProvider` passed to your own `BlasMod.OnRegisterServices`. That startup call is the only registration point. The owner is derived from that provider's `RegisteringMod.Id`, not from an argument and not from the type's namespace. Passing another mod's provider attributes the registration to that other mod. There is no separate ModdingAPI "active" state that Stats tests. The actual provider and startup checks are a non-null provider, an accessible non-null `RegisteringMod` with a readable non-blank `Id`, the captured Unity main thread, and an open registration window; failed checks or invalid arguments are diagnosed without throwing to your startup code.

Call from your own `OnRegisterServices` in that startup window, before the first inventory creation pass closes registration. There is no update, replacement, removal, unregistration, deactivation, or hot-reload operation. Off-main-thread and late calls are rejected. An accepted registration lasts for the rest of the process, across ordinary level transitions and game reloads.

`RegisterVanillaItemEffect<TEffect>` returns `void`. A normal return is not an acceptance receipt, and Stats emits no "accepted owner" log. Failure is fail-soft: Stats reports a rejection diagnostic instead of throwing author validation or factory exceptions to your startup code, and a rejected instance is never attached. Presence, absence, or wording of diagnostics in your external BepInEx log is the available observation of acceptance or rejection; do not design gameplay logic around it.

`TEffect` is your declared concrete class. It must be a non-abstract, closed (non-generic-open) class deriving from one of the four enabled public Items bases below. A derived class may be `internal sealed`; it does not need to be public, and a matching factory result must be non-null and assignable to the declared type. Generic type arguments and modifiers that do not produce a concrete verified trigger are invalid. Stats does not search for a nearby base or convert an effect to another trigger.

## Supported triggers and vanilla item IDs

Extend the public Items base for the trigger you want. These are the four accepted families of author class:

| Your public Items base | Stats trigger | Allowed shipped item families | Additional author metadata |
| --- | --- | --- | --- |
| `ModItemEffectOnEquip` | `OnEquip` | Rosary Beads, Prayers, Sword Hearts, Relics | None |
| `ModItemEffectOnAbility` | `OnAbility` | Rosary Beads, Prayers, Sword Hearts, Relics | `AbilityName`, `EffectTime` |
| `ModItemEffectOnPrayerUse` | `OnPrayerUse` | Prayers only | `EffectTime`, `UsePrayerDurationModifier` |
| `ModItemEffectOnAcquire` | `OnAcquire` | Rosary Beads, Prayers, Sword Hearts, Relics | `ActivateOnce` |

The item ID is an exact string, not a display name. It must consist of an uppercase family prefix followed by two or three ASCII digits:

| Prefix | Shipped vanilla family | Examples |
| --- | --- | --- |
| `RB` | Rosary Bead | `RB01`, `RB02` |
| `PR` | Prayer | `PR01`, `PR12` |
| `HE` | Sword Heart | `HE01`, `HE02` |
| `RE` | Relic | `RE01`, `RE03` |

No trimming, case conversion, localization lookup, prefix matching, or nearest-item fallback is applied. `rb01`, ` RB01`, `RB1`, and `RB001` are not aliases for `RB01`. Shape and family validation does not prove that the item exists in the shipped data or is live. A well-formed registration can still fail to mount when no exact live vanilla target is found. `OnPrayerUse` is rejected on a non-Prayer even if its ID is otherwise valid. This API targets shipped vanilla items; it is not an API for attaching effects to custom Items items.

## Factory and metadata validation

`factory` is a main-thread `Func<TEffect>` used to create fresh author instances. It runs synchronously during registration after preliminary validation and duplicate checks, so keep it lightweight configuration and do not assume the effect is already attached or that Apply can run there. The first valid result is validated, establishes the accepted metadata baseline, and is retained unattached. A factory exception, a null result, a wrong runtime type, an invalid lifecycle shape, or unreadable metadata produces a diagnostic and reserves nothing. Stats catches these failures rather than throwing them out of the public call.

An accepted registration is not a promise that every inventory recreation requests a new instance or that every mount succeeds. Stats creates and records a host only when it resolves the exact live vanilla target, a compatible Items runtime mounts the effect, and Stats records that host's provenance for the accepted registration. Only then does that registration have its own host. Each host belongs to one accepted registration and one mount; Stats never adopts, shares, or replaces an unexpected existing untracked Items host. A later missing target, factory or metadata failure, failed host attachment, or provenance rejection diagnoses that attempt without unregistering the effect, discarding its accepted baseline, or releasing a once-only claim.

The retained first instance is consumed by the first actual mount attempt, even if that attempt fails later. After that, the pinned integration distinguishes these cases:

- **An active host already exists for the exact target.** Stats reuses that host and binding directly. Repeated equip/unequip handling that leaves the host active, ordinary scene transitions, and save replay do not trigger another factory call, `Initialize`, or attachment reapply from Stats. The Items/game runtime still owns any author callbacks it schedules on that retained host.
- **A mount attempt for that target already failed.** Stats records the target as failed and permanently skips it for that registration on later passes. It does not retry that target or reuse the failed, rejected, or delivered instance.
- **A later eligible mount has no active host for its target.** A genuinely rebuilt target is a new object and requires a fresh factory instance that reproduces the accepted baseline. Stats does not promise a same-object remount after a successfully mounted host. The only pending-destruction notification Stats sends in production applies to a newly created host whose tracking or hand-over failed during that mount attempt; the target is then recorded as failed and permanently skipped, never retried with a fresh instance. A narrow defensive guard remains if a successfully mounted Unity host is actually destroyed outside Stats while the exact target is still live: a later eligible creation pass may detect that destroyed state, prune the old binding, and mount a fresh instance validated against the accepted baseline. Neither Items nor the game promises that flow, a successfully mounted host receives no pending-destruction notification, and authors must not design around a supported teardown/remount cycle.

For every such fresh mount, return a new object from the factory and reproduce the accepted baseline when validated again. Returning a cached, shared, disposed, or already delivered instance cannot validly serve that target or another registration or mount and is rejected. These rules describe the attachment boundary; they do not guarantee that a particular Items/game flow will tear down a successful host or rebuild its target during play. The destroyed-host check above is defensive only.

The first valid instance establishes the accepted metadata baseline. Stats reads only the metadata applicable to the trigger, once per validation:

- **Equip** has no additional getters. It is the simplest trigger for a first effect.
- **Ability** requires a non-null, non-whitespace `AbilityName` and a finite, non-negative `EffectTime`. Stats reads both getters once for validation and does not require the named ability to exist at registration. A duration of zero means the ability's own duration only; a positive duration describes a timed effect added to it. On mount, the pinned Items `ModItemEffectOnAbility.SetSystemProperties` rereads both getters to configure its effect. Resolving and running the named ability belongs to the Items/game runtime.
- **Prayer use** requires a finite `EffectTime` strictly greater than zero and a boolean `UsePrayerDurationModifier`. A zero, negative, NaN, or infinite duration is invalid. The boolean describes whether that duration uses the prayer-duration modifier. Stats reads both getters once for validation. On mount, the pinned Items `ModItemEffectOnPrayerUse.SetSystemProperties` rereads both getters for its own configuration.
- **Acquire** requires a boolean `ActivateOnce`. `true` requests the shared once-only acquisition path described below; `false` requests an independent persistent acquire effect. Stats reads the getter once for validation. On mount, the pinned Items `ModItemEffectOnAcquire.SetSystemProperties` rereads `ActivateOnce` to select the Items acquisition mode.

Metadata getters are author code called on the main thread during validation. The Items rereads happen during host attachment and belong to Items, not to the baseline Stats validates and retains. Equip has no such additional getters. Keep all metadata getters cheap, side-effect-free, and stable, not one-shot stateful operations. Throw from a getter and the instance is diagnosed as invalid rather than crashing registration.

Every later factory result is checked again before it can be handed to Items. Its concrete trigger, base, applicability, and readable metadata must reproduce the accepted trigger, validity, and metadata baseline (including the ability name, effect-time value, duration-modifier choice, or acquisition choice as applicable). A mismatch rejects and diagnoses that mount, records its target as failed, and never reuses that instance. It does not rewrite the accepted baseline or unregister the effect; only a later eligible target for the registration can use another fresh instance. The author instance belongs to one mount only.

## Lifecycle and timing belong to Items

Stats never calls your `Initialize`, `ApplyEffect`, `RemoveEffect`, `Update`, or `Dispose` methods, and it does not write item stats, inventory fields, or save flags for your C# effect. After acceptance and target resolution, Stats provisions an Items host on the vanilla item's `GameObject` and hands your instance to that host through Items' own effect attachment path. The compatible Items runtime invokes its attachment configuration, then the author callbacks according to its item lifecycle. In the pinned Items 0.2.0 host, `SetEffect` rereads the applicable author metadata, calls `SetSystemProperties`, sets `InventoryObject`, and invokes `Initialize`:

- `Initialize` is the host's initialization callback when the effect is attached to a newly created item host. Do not assume it means the item is currently equipped, used, or acquired.
- `ApplyEffect` and `RemoveEffect` follow the Items/game rules for that trigger: equip activation and removal, ability availability and use, prayer use, or the selected acquisition path. Re-equipping or reusing the same host can produce repeated Apply/Remove callbacks on the same instance; it does not necessarily create a new instance.
- `Update`, when the Items host calls it, is per-frame. Keep it small; do not use it as a mount or registration callback.
- `Dispose` is the author teardown callback forwarded by the Items host's disposal. It is the place to release resources your instance owns. It is not an unregister API or a promise of a later remount: pending-destruction quarantine applies only to a newly created host whose tracking or hand-over failed, permanently fails that target, and successful hosts receive no such notification. A later genuinely rebuilt target requires a fresh factory instance; destroyed-host handling is only the defensive guard described above.

On the pinned inventory integration, Stats attempts the mount during inventory creation, before the target's natural `BaseInventoryObject.Add` path delivers ordinary inventory messages. `Initialize` therefore means host attachment, not that the player has equipped, used, or acquired the item. A retained host and instance survive ordinary scene transitions and save replay while the target remains live; new instances are requested only on the eligible later mounts described above. The callbacks otherwise run on the Items/game schedule while the host exists. Their exact timing depends on player actions and game scene/inventory behavior; this document does not turn the API into evidence of any particular timing or balance outcome.

### Acquisition: once-only versus persistent

With the pinned Items 0.2.0 host, `ActivateOnce=true` selects the shared once-only acquisition behavior. Items owns the shared item acquisition flag (for example, the game/Items record represented by the item's effect flag), including persistence through the live item's `preserveInNewGamePlus` setting. If that item's shared once flag is already recorded, the host suppresses the author `ApplyEffect` path; Stats creates no second once-only flag and does not replay Apply on the author's behalf. `ActivateOnce=false` selects the independent persistent acquisition behavior and does not depend on consuming that shared once flag. These are Items/game rules, not gameplay observations made by this guide.

Stats does not persist your object fields or arbitrary author state. Only state kept by the Items/game runtime has the persistence that runtime defines. If the game or Items actually presents a genuinely rebuilt eligible target, a fresh instance may be created; do not rely on object fields from an earlier instance surviving, and use only persistence points the host/game runtime actually supports. Do not expect save reload, a new game, or inventory recreation by itself to tear down a successful host and remount it for the same live object.

## Composition, duplicates, and once-only conflicts

Multiple external effects can be registered for the same vanilla item when Stats accepts them as distinct registrations. Stats provides ownership and lifecycle isolation at that boundary; it does not guarantee general behavior compatibility between arbitrary effects.

- A duplicate identity is the same registering owner (`ModdingAPI` mod ID), the same exact `itemId` string, and the same declared `TEffect` type including its assembly identity. A duplicate is diagnosed and rejected before its factory is called. Different assemblies' like-named classes are different declared types.
- Different declared types are additive at the registration boundary even on the same item and even within the same owner, subject to the once-only rule below and actual successful host attachment. Different mods, items, or triggers are additive in the same way. Each successfully mounted registration uses its own Stats-provisioned Items host; Stats never adopts, shares, or replaces an unrelated existing untracked Items host.
- The item's existing ordinary game effects are not deleted or disabled merely because a Stats external effect is registered. "Additive" here means adding distinct host lifecycle and author callback streams, not adding a numeric bonus or promising behavioral compatibility. Distinct effects can accumulate on the same value, one can be redundant or overwritten by another system, or they can interfere in a shared gameplay flow. Test the combination you ship. If the target already carries an unsupported untracked Items host, Stats diagnoses the mount conflict instead of sharing that host.

`ModItemEffectOnAcquire` with `ActivateOnce=true` adds one process-wide reservation rule. The first registration for an exact item ID that passes every validation and can commit atomically becomes that item's sole once-only external claimant for the process lifetime, across all mods and declared types. The claim belongs to that registration and is not released when a later mount or target fails or by any unregister operation.

Any later `ActivateOnce=true` registration for the same item ID is rejected as a conflict naming the existing claimant's owner and declared type. Stats invokes the later factory to read the acquisition metadata before it can diagnose the conflict; that returned instance is discarded, never initialized, and never attached. An invalid, failed, duplicate, or rejected earlier attempt reserves no slot and does not satisfy the claim. `ActivateOnce=false` acquire effects, equip/ability/prayer-use effects, and true effects on other item IDs remain additive at the registration boundary under the ordinary rules. The reservation is only for external C# acquire registrations; it does not silently delete a vanilla, JSON-managed, or otherwise unrelated effect from the item.

## Relationship to JSON Stats Patches

C# external effects and JSON Stats Patches are not serialized into one another. Your concrete effect class is not a registered JSON `$type`, is not exported in `InventoryItemData.vanillaEffects`, and cannot be named in `effectDeletions` or `effectAdditions`. Do not pass its class name to the JSON serializer. Stats does not expose a JSON or console operation to remove, disable, or re-register your C# effect.

A JSON item patch can still operate on the same live item's supported vanilla fields and its own tracked additions/deletions. Stats marks an Items host it provisioned for an external effect as tracked outside that JSON representation. Export detects that provenance, logs a skip diagnostic, and omits the host from `vanillaEffects`; it is never serialized as a JSON effect. This export skip is distinct from refusal: snapshot reads refuse a tracked host with a diagnostic and return no snapshot, and destructive or mutating JSON operations refuse it with a diagnostic and leave it intact rather than disabling, destroying, recreating, or writing through it as a JSON-managed component. Reverting a JSON patch restores only what that patch owns; it does not dispose or revert your author effect. Your effect's own changes are your responsibility and are outside JSON restoration. These guards do not claim ownership of arbitrary third-party components that Stats did not provision.

There is one shared runtime Prayer-duration interaction. When a JSON item pass touches a Prayer, an explicit `prayerDuration` supplied by an active applied JSON patch takes precedence and is reasserted during settlement. Otherwise Stats recomputes the Prayer's duration from the current live, applicable timed `OnUse` effects, mirroring the game's initialization calculation. A Stats-provisioned external `ModItemEffectOnPrayerUse` host participates only when it is active and Items has configured it as an `OnUse` effect with `LimitTime`; its live `EffectTime` contributes when finite and positive and above the running maximum. Destroyed and pending-destruction components are skipped, and components without the qualifying `OnUse`/timed configuration do not contribute. This is a live configuration interaction, not serialization: the host is omitted from JSON `vanillaEffects`, and JSON Prayer Hit aggregation uses applied JSON effect additions rather than the external author host. The [prayer duration rules](../engineering/values/mod-patch-lifecycle.md#prayer-cost-cast-duration-and-effecttime-settlement) and [prayer DTO rules](../engineering/values/prayers.md#prayer-dto-fields-and-targeting) own the JSON settlement details. Participation in this configuration path is not a claim that a particular cast time or damage value has been observed in play.

## Diagnostics, limits, and verification examples

In production, both registration-time validation failures and later target-resolution or mount failures are reported through the same Stats diagnostic pattern in the external BepInEx log: `[Stats][VanillaItemEffect] Rejected: ...`. Do not distinguish registration from later failures by the prefix; read the fields and `reason`, which can identify the owner, item ID, declared type, trigger when known, and a reason such as invalid shape, metadata failure, duplicate, process-lifetime once-only conflict, missing live target, Items runtime unavailable, factory failure, metadata mismatch, failed mount orchestration, or host provenance failure. These are log diagnostics, not structured return values. No callback, no visible change, or no warning line by itself is not proof of acceptance or gameplay behavior.

The repository's expanded [TestMod A harness record](../verification/2026-12-26-testmod-a-external-effect-harness.md) and independent [TestMod B coexistence record](../verification/2026-12-26-testmod-b-coexistence-harness.md) are opt-in verification examples of this author contract. They use the public registration and Items bases across equip, ability, prayer-use and acquire triggers, with shared read-only probes as an optional instrumentation pattern. B additionally makes a separate owner attempt a competing once-only RB01 claim and reports the expected diagnostic without presenting its own call return as proof. Their probe commands, public inspection helpers and archives are verification-only; you do not need to reference either test mod for an external effect.

Those records establish implementation and static/pure automated checks only. The [TestMod A/B player-run plan](../verification/2026-12-26-testmod-a-b-player-run-plan.md) lists planned runtime observations and remains pending. The historical [2026-12-25 startup smoke record](../verification/2026-12-25-test-mod-startup-smoke.md) covers only an earlier startup-only probe with no external effects. None of these records is a gameplay pass for this authoring surface. See [ADR 0007](../adr/0007-in-game-verification-test-mod.md) for the verification decision and its evidence boundaries.
