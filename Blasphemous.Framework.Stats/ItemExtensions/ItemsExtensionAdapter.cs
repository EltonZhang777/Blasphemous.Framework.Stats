using Blasphemous.Framework.Items;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Framework.Inventory;
using Framework.Managers;
using System;
using System.Reflection;
using UnityEngine;

namespace Blasphemous.Framework.Stats.ItemExtensions
{
    /// <summary>
    /// The only production surface with compile-time knowledge of the public Items authoring types.
    /// The boundary activates this adapter only after its reflection-only contract checks succeed.
    /// Registration and author factories belong to the Stats registry; this adapter resolves
    /// exact live vanilla components, provisions their Items host, and reads the one approved
    /// protected acquisition metadata getter without mutating author state.
    /// </summary>
    internal sealed class ItemsExtensionAdapter : IVanillaItemEffectRuntimeHost
    {
        private static readonly Type[] Triggers =
        [
            typeof(ModItemEffectOnEquip),
            typeof(ModItemEffectOnAbility),
            typeof(ModItemEffectOnPrayerUse),
            typeof(ModItemEffectOnAcquire),
        ];

        private readonly Type _hostType;
        private readonly MethodInfo _setEffect;
        private readonly MethodInfo _activateOnceGetter;

        internal ItemsExtensionAdapter()
        {
            // The boundary has already verified the pinned assembly and this internal host shape.
            // These are the only reflective handles used to provision the bridge-owned component.
            Assembly itemsAssembly = typeof(ModItemEffect).Assembly;
            _hostType = itemsAssembly.GetType(ItemsContractInspector.ItemsTypeNamespace + ".ModItemEffectSystem", false);
            _setEffect = _hostType == null
                ? null
                : _hostType.GetMethod(
                    "SetEffect",
                    BindingFlags.Public | BindingFlags.Instance,
                    null,
                    new[] { typeof(ModItemEffect) },
                    null);
            PropertyInfo activateOnce = typeof(ModItemEffectOnAcquire).GetProperty(
                "ActivateOnce",
                BindingFlags.Instance | BindingFlags.NonPublic);
            _activateOnceGetter = activateOnce == null ? null : activateOnce.GetGetMethod(true);
        }

        public Type EffectBaseType
        {
            get { return typeof(ModItemEffect); }
        }

        public Type[] TriggerBaseTypes
        {
            get { return (Type[])Triggers.Clone(); }
        }

        /// <inheritdoc/>
        public bool TryReadVanillaItemAcquireMetadata(
            object effect,
            out bool activateOnce,
            out string diagnostic)
        {
            activateOnce = false;
            try
            {
                ModItemEffectOnAcquire acquireEffect = effect as ModItemEffectOnAcquire;
                if (acquireEffect == null)
                {
                    diagnostic = "The metadata reader requires a ModItemEffectOnAcquire instance.";
                    return false;
                }

                if (_activateOnceGetter == null)
                {
                    diagnostic = "The verified protected ModItemEffectOnAcquire.ActivateOnce getter could not be located.";
                    return false;
                }

                object value = _activateOnceGetter.Invoke(acquireEffect, null);
                if (!(value is bool))
                {
                    diagnostic = "The protected ModItemEffectOnAcquire.ActivateOnce getter did not return a boolean.";
                    return false;
                }

                activateOnce = (bool)value;
                diagnostic = null;
                return true;
            }
            catch (Exception ex)
            {
                Exception failure = ex is TargetInvocationException && ex.InnerException != null
                    ? ex.InnerException
                    : ex;
                diagnostic = "reading protected ModItemEffectOnAcquire.ActivateOnce failed ("
                    + failure.GetType().Name + ": " + failure.Message + ").";
                return false;
            }
        }

        /// <inheritdoc/>
        public object ResolveVanillaItem(string itemId, VanillaItemFamily family, out string diagnostic)
        {
            try
            {
                InventoryManager inventory = Core.InventoryManager;
                if (inventory == null)
                {
                    diagnostic = "The live game inventory manager is unavailable.";
                    return null;
                }

                BaseInventoryObject item;
                switch (family)
                {
                    case VanillaItemFamily.RosaryBead:
                        item = inventory.GetRosaryBead(itemId);
                        break;
                    case VanillaItemFamily.Prayer:
                        item = inventory.GetPrayer(itemId);
                        break;
                    case VanillaItemFamily.SwordHeart:
                        item = inventory.GetSword(itemId);
                        break;
                    case VanillaItemFamily.Relic:
                        item = inventory.GetRelic(itemId);
                        break;
                    default:
                        diagnostic = "The requested inventory family is not a supported vanilla equippable family.";
                        return null;
                }

                if (item == null)
                {
                    diagnostic = "No live vanilla " + family + " item was found with the exact ID '" + itemId + "'.";
                    return null;
                }

                if (!IsExactFamily(item, family)
                    || !string.Equals(item.id, itemId, StringComparison.Ordinal)
                    || item.gameObject == null)
                {
                    diagnostic = "The inventory entry for '" + itemId + "' is not the exact live vanilla "
                        + family + " component requested.";
                    return null;
                }

                diagnostic = null;
                return item;
            }
            catch (Exception ex)
            {
                diagnostic = "Resolving the exact live vanilla " + family + " item '" + itemId
                    + "' failed (" + ex.GetType().Name + ": " + ex.Message + ").";
                return null;
            }
        }

        /// <inheritdoc/>
        public object MountVanillaItemEffect(
            object vanillaItem,
            VanillaItemEffectRegistration registration,
            object effect,
            out string diagnostic)
        {
            try
            {
                BaseInventoryObject item = vanillaItem as BaseInventoryObject;
                if (item == null)
                {
                    diagnostic = "The resolved target is not a live Blasphemous inventory component.";
                    return null;
                }

                if (registration == null
                    || (registration.Trigger != VanillaItemEffectTrigger.OnEquip
                        && registration.Trigger != VanillaItemEffectTrigger.OnAcquire))
                {
                    diagnostic = "Only an accepted OnEquip or OnAcquire registration can be handed to an Items host.";
                    return null;
                }

                if (!string.Equals(item.id, registration.ItemId, StringComparison.Ordinal)
                    || !IsExactFamily(item, registration.Family))
                {
                    diagnostic = "The target no longer matches the registration's exact item ID and vanilla family.";
                    return null;
                }

                ModItemEffect authorEffect = effect as ModItemEffect;
                if (authorEffect == null || !registration.DeclaredType.IsInstanceOfType(authorEffect))
                {
                    diagnostic = "The factory instance is not assignable to the declared Items ModItemEffect type.";
                    return null;
                }

                GameObject targetObject = item.gameObject;
                if (targetObject == null)
                {
                    diagnostic = "The live inventory component has no GameObject on which to mount its own host.";
                    return null;
                }

                if (_hostType == null || _setEffect == null)
                {
                    diagnostic = "The verified internal Items host could not be located for mounting.";
                    return null;
                }

                // Every accepted registration owns a new host. Tracked siblings, including one
                // awaiting deferred Unity destruction after a failed hand-over, must not block an
                // additive registration. Only an untracked existing Items host is a real conflict:
                // it is never adopted, reused, or shared.
                ObjectEffect[] existing = targetObject.GetComponents<ObjectEffect>();
                for (int index = 0; index < existing.Length; index++)
                {
                    ObjectEffect component = existing[index];
                    if (component == null || !_hostType.IsInstanceOfType(component))
                    {
                        continue;
                    }

                    if (ConflictsWithExistingItemsHost(
                        TrackedEffectHostRegistry<ObjectEffect>.IsTracked(component)))
                    {
                        diagnostic = "The target already carries an untracked Items host (for example a custom Items item); refusing to adopt or share it.";
                        return null;
                    }
                }

                ObjectEffect host;
                try
                {
                    host = targetObject.AddComponent(_hostType) as ObjectEffect;
                }
                catch (Exception ex)
                {
                    diagnostic = "Unity could not add the internal Items host to the live item ("
                        + ex.GetType().Name + ": " + ex.Message + ").";
                    return null;
                }

                if (host == null || !_hostType.IsInstanceOfType(host))
                {
                    if (host != null)
                    {
                        UnityEngine.Object.Destroy(host);
                    }

                    diagnostic = "Unity returned a component other than the verified internal Items host.";
                    return null;
                }

                // Quarantine the bridge-owned host from JSON before author Initialize can run.
                TrackedEffectHostRegistry<ObjectEffect>.Track(host);
                if (!TrackedEffectHostRegistry<ObjectEffect>.IsTracked(host))
                {
                    RetireFailedHost(host);
                    diagnostic = "The new Items host could not be registered in the tracked provenance boundary.";
                    return null;
                }

                try
                {
                    // This is the sole hand-over: Items' own SetEffect assigns metadata and calls
                    // the author's Initialize. Stats never invokes an author lifecycle callback.
                    _setEffect.Invoke(host, new object[] { authorEffect });
                }
                catch (Exception ex)
                {
                    Exception failure = ex is TargetInvocationException && ex.InnerException != null
                        ? ex.InnerException
                        : ex;
                    RetireFailedHost(host);
                    diagnostic = "The internal Items host rejected SetEffect/author initialization ("
                        + failure.GetType().Name + ": " + failure.Message + "); the host was retired.";
                    return null;
                }

                diagnostic = null;
                return host;
            }
            catch (Exception ex)
            {
                diagnostic = "Mounting the Items host on the vanilla item failed ("
                    + ex.GetType().Name + ": " + ex.Message + ").";
                return null;
            }
        }

        /// <summary>
        /// A newly created Stats-owned Items host is exclusively added with AddComponent. A live
        /// tracked sibling (active or pending deferred destruction) is therefore not a conflict;
        /// an existing untracked Items host is. The runtime-host fake uses this same decision.
        /// </summary>
        internal static bool ConflictsWithExistingItemsHost(bool isTracked)
        {
            return !isTracked;
        }

        private static bool IsExactFamily(BaseInventoryObject item, VanillaItemFamily family)
        {
            switch (family)
            {
                case VanillaItemFamily.RosaryBead:
                    return item is RosaryBead;
                case VanillaItemFamily.Prayer:
                    return item is Prayer;
                case VanillaItemFamily.SwordHeart:
                    return item is Sword;
                case VanillaItemFamily.Relic:
                    return item is Relic;
                default:
                    return false;
            }
        }

        private static void RetireFailedHost(ObjectEffect host)
        {
            try
            {
                TrackedEffectHostRegistry<ObjectEffect>.NotifyPendingDestruction(host);
                UnityEngine.Object.Destroy(host);
            }
            catch
            {
                // A cleanup failure must not turn a failed optional mount into a startup failure.
                // A still-live pending host remains quarantined by the provenance registry.
            }
        }
    }
}
