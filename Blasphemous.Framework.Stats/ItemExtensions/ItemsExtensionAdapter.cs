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
    /// Registration and author factories belong to the Stats registry; this adapter only resolves
    /// exact live vanilla components, provisions their Items host, and reads the protected
    /// author metadata getters read-only for registry validation.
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

        private static readonly MethodInfo AbilityNameGetter = FindProtectedGetter(
            typeof(ModItemEffectOnAbility), "AbilityName");
        private static readonly MethodInfo AbilityEffectTimeGetter = FindProtectedGetter(
            typeof(ModItemEffectOnAbility), "EffectTime");

        private readonly Type _hostType;
        private readonly MethodInfo _setEffect;
        private readonly MethodInfo _activateOnceGetter;
        private readonly PropertyInfo _prayerUseEffectTime;
        private readonly PropertyInfo _prayerUseDurationModifier;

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

            // These are the only author-reflection handles in the bridge: the two protected,
            // read-only metadata getters whose shape was verified by ItemsContractInspector.
            // TryRead uses each once for Stats validation only. Items separately rereads both
            // in its own prayer-use SetSystemProperties when SetEffect configures the host.
            _prayerUseEffectTime = GetProtectedReadOnlyGetter(typeof(ModItemEffectOnPrayerUse), "EffectTime");
            _prayerUseDurationModifier = GetProtectedReadOnlyGetter(
                typeof(ModItemEffectOnPrayerUse),
                "UsePrayerDurationModifier");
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
        public VanillaItemEffectHostState InspectVanillaItemEffectHost(object host, out string diagnostic)
        {
            if (host == null)
            {
                diagnostic = "the runtime returned no host reference to inspect.";
                return VanillaItemEffectHostState.Unknown;
            }

            ObjectEffect effectHost = host as ObjectEffect;
            if (ReferenceEquals(effectHost, null))
            {
                diagnostic = "the host reference is not an Items ObjectEffect provisioned through this runtime.";
                return VanillaItemEffectHostState.Unknown;
            }

            if (effectHost == null)
            {
                diagnostic = null;
                return VanillaItemEffectHostState.Destroyed;
            }

            if (TrackedEffectHostRegistry<ObjectEffect>.IsPendingDestruction(effectHost))
            {
                diagnostic = null;
                return VanillaItemEffectHostState.PendingDestruction;
            }

            if (TrackedEffectHostRegistry<ObjectEffect>.IsTracked(effectHost))
            {
                diagnostic = null;
                return VanillaItemEffectHostState.Active;
            }

            diagnostic = "the host is no longer tracked as an Items effect provisioned through this runtime.";
            return VanillaItemEffectHostState.Unknown;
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
        public bool TryReadPrayerUseMetadata(
            object effect,
            out float effectTime,
            out bool usePrayerDurationModifier,
            out string diagnostic)
        {
            effectTime = 0f;
            usePrayerDurationModifier = false;
            ModItemEffectOnPrayerUse prayerUse = effect as ModItemEffectOnPrayerUse;
            if (prayerUse == null)
            {
                diagnostic = "prayer-use metadata can be read only from an Items ModItemEffectOnPrayerUse instance.";
                return false;
            }

            if (_prayerUseEffectTime == null || _prayerUseDurationModifier == null)
            {
                diagnostic = "the verified protected Items prayer-use metadata getters could not be located.";
                return false;
            }

            object rawEffectTime;
            try
            {
                rawEffectTime = _prayerUseEffectTime.GetValue(prayerUse, null);
            }
            catch (Exception ex)
            {
                diagnostic = "reading protected Items metadata getter 'EffectTime' threw "
                    + DescribeException(UnwrapGetterFailure(ex)) + ".";
                return false;
            }

            if (!(rawEffectTime is float))
            {
                diagnostic = "protected Items metadata getter 'EffectTime' did not return a System.Single value.";
                return false;
            }

            object rawDurationModifier;
            try
            {
                rawDurationModifier = _prayerUseDurationModifier.GetValue(prayerUse, null);
            }
            catch (Exception ex)
            {
                diagnostic = "reading protected Items metadata getter 'UsePrayerDurationModifier' threw "
                    + DescribeException(UnwrapGetterFailure(ex)) + ".";
                return false;
            }

            if (!(rawDurationModifier is bool))
            {
                diagnostic = "protected Items metadata getter 'UsePrayerDurationModifier' did not return a System.Boolean value.";
                return false;
            }

            effectTime = (float)rawEffectTime;
            usePrayerDurationModifier = (bool)rawDurationModifier;
            diagnostic = null;
            return true;
        }

        /// <inheritdoc/>
        public bool TryReadAbilityMetadata(
            object effect,
            out string abilityName,
            out float effectTime,
            out string diagnostic)
        {
            return TryReadAbilityMetadataCore(effect, out abilityName, out effectTime, out diagnostic);
        }

        /// <summary>
        /// Reads only the two protected getters validated by the Items contract inspector. The
        /// fake runtime reuses this pure getter bridge so its author fixtures exercise the same
        /// virtual override dispatch; no other author member is reflected or invoked here.
        /// </summary>
        internal static bool TryReadAbilityMetadataCore(
            object effect,
            out string abilityName,
            out float effectTime,
            out string diagnostic)
        {
            abilityName = null;
            effectTime = 0f;
            ModItemEffectOnAbility authorEffect = effect as ModItemEffectOnAbility;
            if (authorEffect == null)
            {
                diagnostic = "The instance is not assignable to the verified protected ModItemEffectOnAbility authoring base.";
                return false;
            }

            if (AbilityNameGetter == null || AbilityEffectTimeGetter == null)
            {
                diagnostic = "The verified protected AbilityName or EffectTime getter could not be located on ModItemEffectOnAbility.";
                return false;
            }

            try
            {
                object rawName = AbilityNameGetter.Invoke(authorEffect, null);
                if (rawName != null && !(rawName is string))
                {
                    diagnostic = "The protected metadata getter 'AbilityName' did not return a System.String value.";
                    return false;
                }

                abilityName = (string)rawName;
            }
            catch (Exception ex)
            {
                diagnostic = "The protected metadata getter 'AbilityName' threw " + DescribeGetterFailure(ex) + ".";
                return false;
            }

            try
            {
                object rawTime = AbilityEffectTimeGetter.Invoke(authorEffect, null);
                if (!(rawTime is float))
                {
                    diagnostic = "The protected metadata getter 'EffectTime' did not return a System.Single value.";
                    return false;
                }

                effectTime = (float)rawTime;
            }
            catch (Exception ex)
            {
                diagnostic = "The protected metadata getter 'EffectTime' threw " + DescribeGetterFailure(ex) + ".";
                return false;
            }

            diagnostic = null;
            return true;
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
                        && registration.Trigger != VanillaItemEffectTrigger.OnAbility
                        && registration.Trigger != VanillaItemEffectTrigger.OnPrayerUse
                        && registration.Trigger != VanillaItemEffectTrigger.OnAcquire))
                {
                    diagnostic = "Only an accepted OnEquip, OnAbility, OnPrayerUse or OnAcquire registration can be handed to an Items host.";
                    return null;
                }

                if (registration.Trigger == VanillaItemEffectTrigger.OnPrayerUse
                    && registration.Family != VanillaItemFamily.Prayer)
                {
                    diagnostic = "An accepted OnPrayerUse registration is valid only for vanilla Prayers; its target is not a Prayer.";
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
                    // This is the sole hand-over: Items' own SetEffect runs SetSystemProperties
                    // (which rereads the protected prayer-use getters for its mapping) and then
                    // calls the author's Initialize. Stats never invokes an author lifecycle callback.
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

        private static PropertyInfo GetProtectedReadOnlyGetter(Type declaringType, string propertyName)
        {
            PropertyInfo property = declaringType.GetProperty(
                propertyName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (property == null
                || property.PropertyType == typeof(void)
                || property.GetIndexParameters().Length != 0)
            {
                return null;
            }

            MethodInfo getter = property.GetGetMethod(true);
            return getter != null && getter.IsFamily && !getter.IsStatic ? property : null;
        }

        private static Exception UnwrapGetterFailure(Exception ex)
        {
            return ex is TargetInvocationException && ex.InnerException != null
                ? ex.InnerException
                : ex;
        }

        private static string DescribeException(Exception ex)
        {
            return ex.GetType().Name + ": " + ex.Message;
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

        private static MethodInfo FindProtectedGetter(Type triggerBase, string propertyName)
        {
            PropertyInfo property = triggerBase.GetProperty(
                propertyName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return property == null ? null : property.GetGetMethod(true);
        }

        private static string DescribeGetterFailure(Exception ex)
        {
            Exception failure = ex is TargetInvocationException && ex.InnerException != null
                ? ex.InnerException
                : ex;
            return failure.GetType().Name + ": " + failure.Message;
        }
    }
}
