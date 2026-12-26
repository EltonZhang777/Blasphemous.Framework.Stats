using Blasphemous.ModdingAPI;
using System;

namespace Blasphemous.Framework.Stats.ItemExtensions
{
    /// <summary>
    /// Public author registration for C# equip effects on shipped vanilla inventory items.
    /// </summary>
    public static class VanillaItemEffectExtensions
    {
        /// <summary>
        /// Registers a concrete external <c>ModItemEffectOnEquip</c> for one exact vanilla item.
        /// Call this only from startup while the service provider is active. The owner is
        /// <see cref="ModServiceProvider.RegisteringMod"/>'s ID; the registration lasts for the
        /// process and there is intentionally no update, removal, unregistration or hot reload.
        /// </summary>
        /// <typeparam name="TEffect">
        /// The author's concrete, closed effect class. It must derive from exactly one verified
        /// Items trigger base; only <c>ModItemEffectOnEquip</c> is enabled.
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
        /// </param>
        /// <remarks>
        /// Validation is fail-soft: a rejection is diagnosed with the owner, item ID, declared
        /// type, trigger when known, and reason; it never throws an author validation or factory
        /// exception and never attaches a rejected result. A duplicate is identified by owner,
        /// exact item ID and declared <see cref="Type"/> including assembly identity, and is
        /// rejected before the factory. Different declarations, mods and items are additive and
        /// each accepted registration receives its own runtime host. Stats never invokes the
        /// author's lifecycle methods; the Items host does. This entry point requires the
        /// compatible optional Items 0.2.0 contract at runtime, otherwise the factory is not called.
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
