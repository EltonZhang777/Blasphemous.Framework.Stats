using Blasphemous.ModdingAPI;
using System;

namespace Blasphemous.Framework.Stats.ItemExtensions
{
    /// <summary>
    /// Public author registration for C# equip, ability, prayer-use and acquire effects on shipped
    /// vanilla inventory items.
    /// </summary>
    public static class VanillaItemEffectExtensions
    {
        /// <summary>
        /// Registers a concrete external <c>ModItemEffectOnEquip</c>,
        /// <c>ModItemEffectOnAbility</c>, <c>ModItemEffectOnPrayerUse</c> or
        /// <c>ModItemEffectOnAcquire</c> for one exact vanilla item. Call this only from startup on
        /// the main thread while the service provider is active. The owner is
        /// <see cref="ModServiceProvider.RegisteringMod"/>'s ID; an accepted registration lasts for
        /// the process and there is intentionally no update, removal, unregistration or hot reload.
        /// </summary>
        /// <typeparam name="TEffect">
        /// The author's concrete, closed effect class. It must derive from exactly one verified
        /// Items trigger base. All four triggers <c>ModItemEffectOnEquip</c>,
        /// <c>ModItemEffectOnAbility</c>, <c>ModItemEffectOnPrayerUse</c> and
        /// <c>ModItemEffectOnAcquire</c> are enabled. A prayer-use effect is accepted only on a
        /// canonical PR item ID.
        /// </typeparam>
        /// <param name="provider">The Stats service provider supplied to the registering mod.</param>
        /// <param name="itemId">
        /// The exact canonical ID of a shipped vanilla item: uppercase RB, PR, HE or RE family
        /// prefix followed by two or three ASCII digits. RB is Rosary Bead, PR is Prayer, HE is
        /// Sword Heart and RE is Relic. No trimming, case conversion or nearest-item fallback is applied.
        /// </param>
        /// <param name="factory">
        /// Creates the author effect on the main thread at registration, after validation and
        /// duplicate checks. Keep it to lightweight configuration. The returned first instance
        /// is retained unattached until the first inventory creation mounts it. A fresh instance
        /// is requested for each later inventory recreation targeting the registration.
        /// <para>
        /// For a prayer-use effect, Stats reads the first instance's protected <c>EffectTime</c> and
        /// <c>UsePrayerDurationModifier</c> once each during registration validation. For an ability
        /// effect, Stats reads the protected <c>AbilityName</c> and <c>EffectTime</c> once each on the
        /// main thread for validation; the name must be non-null, non-whitespace and need not
        /// currently exist, and the duration must be finite and non-negative (zero means the
        /// ability's own duration, a positive value adds a timed effect). When an accepted prayer-use
        /// or ability host is mounted, the pinned Items base rereads its applicable getters for its
        /// own <c>OnUse</c> or <c>SetSystemProperties</c> mapping; that additional read belongs to
        /// Items and is not part of the baseline Stats validates and retains. A fresh instance must
        /// reproduce the accepted trigger, validity mask and applicable metadata before mounting.
        /// </para>
        /// <para>
        /// For an acquire effect, Stats reads the protected <c>ActivateOnce</c> property once from
        /// that first instance and retains the accepted trigger, validity and <c>ActivateOnce</c> as
        /// a baseline. Fresh acquire instances must reproduce that accepted baseline or only that
        /// mount is rejected.
        /// </para>
        /// </param>
        /// <remarks>
        /// Validation is fail-soft: a rejection is diagnosed with the owner, item ID, declared
        /// type, trigger when known, and reason; it never throws an author validation or factory
        /// exception and never attaches a rejected result. A duplicate is identified by owner,
        /// exact item ID and declared <see cref="Type"/> including assembly identity, and is
        /// rejected before the factory. An invalid factory result, including an acquire instance
        /// whose <c>ActivateOnce</c> getter throws, is rejected and reserves nothing.
        /// <para>
        /// The first registration that passes all validation with <c>ActivateOnce=true</c>
        /// atomically claims the exact item ID for the process lifetime across all mods. Later
        /// <c>ActivateOnce=true</c> registrations for that ID are rejected with a naming conflict
        /// and the existing claimant; invalid, rejected and duplicate attempts do not consume or
        /// share the slot, and a claimant's slot is never released by a later failure.
        /// <c>ActivateOnce=false</c> acquire effects, different item IDs and equip effects remain
        /// additive.
        /// </para>
        /// <para>
        /// Different declarations, mods and items are additive and each accepted registration
        /// receives its own runtime host, except for the once-only acquire conflict described above.
        /// Stats never invokes the author's lifecycle methods. It hands the author instance to the
        /// Items host through <c>SetEffect</c>, and the Items host invokes the author lifecycle,
        /// including resolving the named ability and running any timed effect, the prayer-use
        /// instance's <c>OnUse</c> configuration and any reread it performs, or the acquire
        /// <c>OnInitialization</c> / <c>OnAdquisition</c> path. With the pinned Items 0.2.0 host, a
        /// true acquire effect uses <c>OnAdquisition</c> and the shared item acquisition flag whose
        /// persistence comes from the live item's <c>preserveInNewGamePlus</c>; an already recorded
        /// flag suppresses author <c>ApplyEffect</c>, and Stats creates no second once-only flag or
        /// replay. A false acquire effect uses <c>OnInitialization</c> and follows live item
        /// ownership apply/remove independently of that flag.
        /// </para>
        /// <para>
        /// This entry point requires the compatible optional Items 0.2.0 contract at runtime,
        /// otherwise the factory is not called.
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
