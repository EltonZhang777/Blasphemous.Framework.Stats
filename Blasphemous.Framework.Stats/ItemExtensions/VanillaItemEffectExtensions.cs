using Blasphemous.ModdingAPI;
using System;

namespace Blasphemous.Framework.Stats.ItemExtensions
{
    /// <summary>
    /// Public author registration for C# equip, ability, prayer-use and acquire effects on shipped
    /// vanilla inventory items. This is an author-facing registration surface, not a JSON Stats
    /// Patch serializer or an effect-behavior API.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The external author guide is <c>docs/guides/external-item-effects.md</c>. Author effects are
    /// attached to shipped vanilla items only. Stats owns registration and the attachment boundary,
    /// the compatible Items 0.2.0 runtime owns the effect lifecycle, and the author class owns the
    /// effect behavior.
    /// </para>
    /// <para>
    /// The registration and static checks are implemented, but they do not establish player-visible
    /// behavior. The repository's scoped verification records describe implementation and
    /// static/pure automated evidence; runtime observations remain planned or pending.
    /// </para>
    /// </remarks>
    public static class VanillaItemEffectExtensions
    {
        /// <summary>
        /// Registers a concrete external <c>ModItemEffectOnEquip</c>,
        /// <c>ModItemEffectOnAbility</c>, <c>ModItemEffectOnPrayerUse</c> or
        /// <c>ModItemEffectOnAcquire</c> for one exact shipped vanilla item. Call this only during
        /// startup on the Unity main thread while the Stats registration window is open. The owner
        /// ID comes from <see cref="ModServiceProvider.RegisteringMod"/>; an accepted registration
        /// lasts for the process and has no update, removal, unregistration or hot reload.
        /// </summary>
        /// <typeparam name="TEffect">
        /// The author's concrete, closed effect class. It must derive from exactly one verified
        /// Items 0.2.0 trigger base: <c>ModItemEffectOnEquip</c>,
        /// <c>ModItemEffectOnAbility</c>, <c>ModItemEffectOnPrayerUse</c> or
        /// <c>ModItemEffectOnAcquire</c>. Equip, ability and acquire accept Rosary Beads, Prayers,
        /// Sword Hearts and Relics; prayer use accepts only Prayers. Custom Items items are not
        /// supported by this registration surface.
        /// </typeparam>
        /// <param name="provider">
        /// The provider supplied to the registering mod's own <c>OnRegisterServices</c>. Passing
        /// another mod's provider attributes the registration to that other mod. Stats checks a
        /// non-null provider, an accessible non-null <c>RegisteringMod</c> with a readable
        /// non-blank <c>Id</c>, the captured Unity main thread, and an open startup registration
        /// window. There is no separate service-provider active/inactive state check. Failed checks
        /// or invalid arguments are diagnosed and rejected without throwing to startup code.
        /// </param>
        /// <param name="itemId">
        /// An exact, case-sensitive shipped item ID: an uppercase family prefix followed by two or
        /// three ASCII digits. RB is a Rosary Bead, PR a Prayer, HE a Sword Heart and RE a Relic.
        /// No trimming, aliasing or localization lookup is performed. Shape validation does not
        /// prove that a matching vanilla item is live. A prayer-use registration requires PR.
        /// </param>
        /// <param name="factory">
        /// <para>
        /// Creates fresh author instances on the Unity main thread. Registration invokes it
        /// synchronously after preliminary validation and duplicate checks to validate the returned
        /// instance and establish the metadata baseline. Keep it to lightweight configuration.
        /// Exceptions, a null result, a wrong runtime type, an invalid lifecycle shape and unreadable
        /// metadata are diagnosed and reserve nothing. Stats catches those failures rather than
        /// throwing them from the public call.
        /// </para>
        /// <para>
        /// The first valid result is retained unattached and consumed by the first actual mount
        /// attempt, even if that attempt fails later. An accepted registration guarantees neither
        /// that every later inventory pass invokes the factory nor that every mount succeeds. A
        /// Stats host exists only after the exact live target resolves, compatible Items mounts the
        /// effect, and its provenance is recorded for that accepted registration. Each host belongs
        /// to one registration and mount. Stats never adopts, shares or replaces an unexpected
        /// existing untracked Items host. A later failure diagnoses only that attempt without
        /// unregistering the effect, replacing its baseline or releasing its once-only claim.
        /// </para>
        /// <para>For later attempts, the retained host binding and factory behavior is:</para>
        /// <list type="bullet">
        /// <item><description>
        /// If an active host already exists for the exact target, Stats reuses it directly.
        /// Repeated equip/unequip handling that leaves the host active, ordinary scene transitions
        /// and save replay do not trigger a factory call, another <c>Initialize</c>, or an
        /// attachment reapply from Stats. Any author callbacks scheduled by Items/game still belong
        /// to that runtime.
        /// </description></item>
        /// <item><description>
        /// If mounting a target failed, Stats records that target as failed and permanently skips
        /// it for that registration on later passes. It never retries that target or reuses its
        /// failed, rejected, claimed, delivered or disposed instance. This includes a newly created
        /// host quarantined as pending destruction during failed tracking or hand-over.
        /// </description></item>
        /// <item><description>
        /// A later eligible mount with no active host needs a fresh factory instance that reproduces
        /// the accepted baseline when validated again. This applies when the target is genuinely
        /// rebuilt as a distinct object. A successfully mounted host receives no pending-destruction
        /// notification, and a same-object fresh remount after a successful mount is not promised.
        /// </description></item>
        /// </list>
        /// <para>
        /// Stats uses pending-destruction quarantine in production only for a newly created host
        /// whose tracking or hand-over failed during that mount attempt. Its target is recorded as
        /// failed and permanently skipped, so the quarantine never leads to a fresh remount of that
        /// target.
        /// A narrow defensive guard remains if a successfully mounted Unity host is actually destroyed
        /// outside Stats while the exact target is still live: a later eligible creation pass may
        /// detect the destroyed host, prune its binding and mount a fresh instance validated against
        /// the accepted baseline. Neither Items nor the game promises this flow, and it is not a
        /// supported teardown/remount contract; do not design around it.
        /// </para>
        /// <para>
        /// Return a new object for every such fresh call. Returning a cached, shared, pooled,
        /// already-delivered or disposed instance for another mount is rejected. A later factory or
        /// baseline mismatch records only that mount target as failed and never restores or retries
        /// its instance. These rules do not guarantee that Items or the game tears down a successful
        /// host or rebuilds a target during play; the destroyed-host check is defensive only.
        /// </para>
        /// </param>
        /// <remarks>
        /// <para>
        /// <b>Metadata and validation.</b> The first valid instance establishes the accepted
        /// metadata baseline. Stats reads only the getters applicable to the trigger, once for that
        /// validation: equip has none; ability reads <c>AbilityName</c> (non-null, non-whitespace)
        /// and <c>EffectTime</c> (finite, non-negative); prayer use reads <c>EffectTime</c> (finite
        /// and strictly greater than zero) and the boolean <c>UsePrayerDurationModifier</c>; acquire
        /// reads the boolean <c>ActivateOnce</c>. Ability name lookup belongs to the runtime; a zero
        /// ability duration describes the ability's own duration only and a positive duration adds
        /// a timed effect. Prayer use requires PR. Acquisition <c>true</c> requests the shared
        /// once-only path and <c>false</c> an independent persistent acquire effect.
        /// </para>
        /// <para>
        /// Stats validation calls getters on the Unity main thread. On mount, pinned Items 0.2.0
        /// independently rereads the applicable metadata in <c>SetSystemProperties</c>: ability reads
        /// <c>AbilityName</c> then <c>EffectTime</c>; prayer use reads <c>EffectTime</c> then
        /// <c>UsePrayerDurationModifier</c>; acquire reads <c>ActivateOnce</c> to select its effect
        /// mode. Equip has no such getters. Those Items reads configure the host and belong to
        /// Items, not to the baseline Stats validated. Keep every metadata getter cheap,
        /// side-effect-free and stable, not one-shot or stateful. A throwing getter invalidates
        /// that instance with a diagnostic instead of escaping to startup code.
        /// </para>
        /// <para>
        /// <b>Lifecycle belongs to Items.</b> Stats never invokes <c>Initialize</c>,
        /// <c>ApplyEffect</c>, <c>RemoveEffect</c>, <c>Update</c> or <c>Dispose</c> for the author,
        /// and writes no item stats, inventory fields or save flags for this C# effect. After a
        /// successful target resolve and mount, Stats provisions the registration's Items host on
        /// the vanilla item's <c>GameObject</c> and hands over the author instance through Items'
        /// attachment path. Pinned Items <c>SetEffect</c> rereads metadata, calls
        /// <c>SetSystemProperties</c>, sets <c>InventoryObject</c> and invokes <c>Initialize</c>.
        /// <c>Initialize</c> is host attachment, not evidence of equip, use or acquisition.
        /// <c>ApplyEffect</c> and <c>RemoveEffect</c> follow the Items/game trigger rules; the same
        /// retained host can produce repeated callbacks on re-equip without a new instance.
        /// <c>Update</c>, when called by Items, is per-frame and should stay small. <c>Dispose</c>,
        /// when forwarded by the Items host's disposal, is for releasing instance-owned resources.
        /// It is not an unregister API or a remount hook. A later genuinely rebuilt target requires
        /// a fresh instance; destroyed-host handling is only the defensive guard above, and
        /// pending-destruction quarantine never remounts a failed target.
        /// </para>
        /// <para>
        /// The pinned integration attempts attachment during inventory creation before the target's
        /// natural <c>BaseInventoryObject.Add</c> path delivers ordinary inventory messages. An
        /// active retained host and instance survive ordinary scene transitions and save replay
        /// while the live target remains. Stats does not persist arbitrary author fields, and any
        /// fresh instance handed to a later eligible mount must be newly created: keep durable state
        /// only at persistence points the Items/game runtime actually supports. Do not rely on a
        /// same-object retry after a failed mount or on a promised teardown/remount cycle for a
        /// successful host. Exact callback timing beyond this contract depends on player actions and
        /// game behavior.
        /// </para>
        /// <para>
        /// <b>Composition and once-only claims.</b> A duplicate is the same registering owner ID,
        /// exact item ID and declared <c>TEffect</c> including assembly identity; it is rejected
        /// before its factory runs. Distinct declared types may coexist at the registration
        /// boundary, even for the same item and owner, subject to successful attachment and the
        /// once-only rule. Different mods, items and applicable triggers compose under the same
        /// boundary. Multiple successfully mounted registrations each use their own host; ordinary
        /// game effects are not deleted or disabled merely by external registration. This is
        /// lifecycle and ownership isolation, not a guarantee of behavioral compatibility:
        /// distinct author effects and game systems can accumulate on a value, duplicate or
        /// override one another, or interfere in a shared gameplay flow. Authors must test their
        /// particular combination. An unsupported unrelated untracked Items host is diagnosed as a
        /// conflict and never adopted or shared.
        /// </para>
        /// <para>
        /// The first registration for an exact item with <c>ActivateOnce=true</c> that passes every
        /// validation and can commit atomically becomes that item's sole external once-only
        /// claimant for the process lifetime, across owners and declared types. The claim is never
        /// released by a later target or mount failure. A later competing registration is rejected
        /// with the existing claimant's owner and declared type. Stats invokes the later factory to
        /// read acquisition metadata before diagnosing that conflict; the returned instance is
        /// discarded, never initialized and never attached. Invalid, failed, duplicate or rejected
        /// attempts reserve nothing. The rule covers external C# registrations only; it does not
        /// remove a vanilla, JSON-managed or unrelated effect. With pinned Items, <c>true</c>
        /// selects the shared once-only acquisition flag owned by Items/game, including its
        /// <c>preserveInNewGamePlus</c> behavior: an already-recorded flag suppresses the author
        /// <c>ApplyEffect</c> path. Stats creates no second flag and does not replay Apply.
        /// <c>false</c> uses the independent persistent acquisition path. These are Items/game
        /// rules, not gameplay observations made by Stats.
        /// </para>
        /// <para>
        /// <b>JSON boundary.</b> The author class is not a registered JSON type and is not emitted
        /// in <c>InventoryItemData.vanillaEffects</c>; it cannot be named by JSON
        /// <c>effectAdditions</c> or <c>effectDeletions</c>. Stats marks an Items host it provisioned
        /// as a tracked external host. Export detects that provenance, logs a skip diagnostic and
        /// omits the host from <c>vanillaEffects</c>; it is never serialized as a JSON effect. This
        /// export skip is distinct from refusal: snapshot reads refuse with a diagnostic and return
        /// no snapshot, while destructive or mutating JSON operations refuse with a diagnostic and
        /// leave the host intact instead of disabling, destroying, recreating or writing through
        /// it. JSON patches can
        /// still change supported vanilla fields and their own tracked additions or deletions on
        /// the same item. Reverting a patch restores only patch-owned changes; it does not dispose,
        /// undo or serialize an author effect. Author-made changes are not JSON-owned. These guards
        /// do not claim ownership of unrelated third-party components Stats did not provision.
        /// </para>
        /// <para>
        /// Prayer duration is one shared runtime interaction for a Prayer touched by an active
        /// applied JSON item patch. An explicit active <c>prayerDuration</c> from JSON takes
        /// precedence and is reasserted during settlement. Otherwise Stats recomputes duration from
        /// live, non-pending <c>ObjectEffect</c> components configured for timed <c>OnUse</c>,
        /// mirroring game initialization. A tracked external prayer-use host participates in that
        /// live recomputation only while it is active and Items has configured it
        /// <c>OnUse</c>/<c>LimitTime</c>, contributing its live <c>EffectTime</c> when finite,
        /// positive and above the running maximum. Destroyed and pending-destruction components and
        /// components without the qualifying configuration do not contribute. This is a live timing
        /// interaction, not serialization: omission from JSON export does not make an otherwise
        /// qualifying active host invisible to recomputation. JSON Prayer Hit
        /// aggregation (<c>PrayerHitSpec</c>) uses applied JSON effect additions, not external
        /// author hosts. Participation claims no observed cast time or damage outcome.
        /// </para>
        /// <para>
        /// <b>Diagnostics and evidence.</b> Registration-time validation failures and later target,
        /// metadata or mount failures share the diagnostic pattern
        /// <c>[Stats][VanillaItemEffect] Rejected: ...</c> in the BepInEx log. Distinguish them by
        /// the fields and <c>reason</c>, not by a different prefix. Diagnostics can identify owner,
        /// item ID, declared type, trigger when known, and a reason such as invalid shape, metadata
        /// failure, duplicate, once-only conflict, missing target, unavailable Items runtime,
        /// factory failure, metadata mismatch, failed mount orchestration or provenance failure.
        /// The method returns no structured result. A void return, absent callback, missing log
        /// line or factory side effect proves neither acceptance nor gameplay behavior. Scoped
        /// automated checks establish only implementation and static/pure contract evidence.
        /// </para>
        /// </remarks>
        public static void RegisterVanillaItemEffect<TEffect>(
            this ModServiceProvider provider,
            string itemId,
            Func<TEffect> factory)
        {
            VanillaItemEffectRegistry.Current.Register(provider, itemId, factory);
        }
    }
}
