namespace Blasphemous.Framework.Stats.ItemExtensions
{
    /// <summary>The four shipped equipable inventory families eligible for an equip effect.</summary>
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
    }
}
