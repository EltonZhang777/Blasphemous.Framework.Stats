namespace Blasphemous.Framework.Stats.ItemExtensions
{
    /// <summary>The four shipped vanilla inventory families eligible for an external effect.</summary>
    internal enum VanillaItemFamily
    {
        RosaryBead,
        Prayer,
        SwordHeart,
        Relic,
    }

    /// <summary>The public Items trigger bases recognized by the authoring contract.</summary>
    internal enum VanillaItemEffectTrigger
    {
        OnEquip,
        OnAbility,
        OnPrayerUse,
        OnAcquire,
    }

    /// <summary>Runtime-owned lifecycle state of a host previously returned through the boundary.</summary>
    internal enum VanillaItemEffectHostState
    {
        Unknown,
        Active,
        PendingDestruction,
        Destroyed,
    }

    /// <summary>
    /// The single Stats-owned seam between author registration and the optional Items/Unity runtime.
    /// Production implements it by resolving live game inventory objects and handing an internal
    /// Items host only to SetEffect. Tests implement it with plain data; core Stats never calls an
    /// author's Initialize, ApplyEffect, Update, RemoveEffect or Dispose on either implementation.
    /// </summary>
    internal interface IVanillaItemEffectRuntimeHost : IItemExtensionAdapter
    {
        /// <summary>Returns the exact live vanilla object for the ID and family, or null with a diagnostic.</summary>
        object ResolveVanillaItem(string itemId, VanillaItemFamily family, out string diagnostic);

        /// <summary>
        /// Lets the runtime provision its own host on the exact target and hand over the author
        /// effect through that host's supported mechanism. Returns the mounted host, or null with a diagnostic.
        /// </summary>
        object MountVanillaItemEffect(
            object vanillaItem,
            VanillaItemEffectRegistration registration,
            object effect,
            out string diagnostic);

        /// <summary>
        /// Reports lifecycle provenance owned by the runtime without invoking author callbacks.
        /// Stats uses this only to prune its own mount associations and never destroys or disposes
        /// a host through this query.
        /// </summary>
        VanillaItemEffectHostState InspectVanillaItemEffectHost(object host, out string diagnostic);

        /// <summary>
        /// Reads only the protected ModItemEffectOnAcquire.ActivateOnce metadata getter from an
        /// already-created author instance. Production uses the approved read-only reflective
        /// getter; the test runtime reads its author fixture probe. Never mutates the instance.
        /// </summary>
        bool TryReadVanillaItemAcquireMetadata(
            object effect,
            out bool activateOnce,
            out string diagnostic);

        /// <summary>
        /// Performs one Stats validation read of each of the author's protected EffectTime and
        /// UsePrayerDurationModifier getters for a prayer-use instance. This is not the only read
        /// a mounted instance can receive: when handing it to Items, the pinned prayer-use base
        /// separately rereads both getters for its own SetSystemProperties configuration. Returns
        /// false with a diagnostic when a getter throws or cannot be read. Numeric and trigger/
        /// family validation belong to the registry.
        /// </summary>
        bool TryReadPrayerUseMetadata(
            object effect,
            out float effectTime,
            out bool usePrayerDurationModifier,
            out string diagnostic);

        /// <summary>
        /// Reads the author's protected <c>AbilityName</c> and <c>EffectTime</c> metadata getters
        /// once, read-only and without side effects, for an instance already classified as
        /// <c>ModItemEffectOnAbility</c>. Returns false with a diagnostic when a getter is
        /// unavailable or throws; raw values are returned for the registry to validate.
        /// </summary>
        bool TryReadAbilityMetadata(
            object effect,
            out string abilityName,
            out float effectTime,
            out string diagnostic);
    }
}
