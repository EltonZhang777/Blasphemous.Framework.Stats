using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.ItemExtensions
{
    /// <summary>
    /// One accepted startup registration. The immutable identity fields are public only inside
    /// Stats so either runtime implementation can mount through the boundary; they are not a
    /// public mod API. The factory and retained instance never leave the Stats registry.
    /// </summary>
    internal sealed class VanillaItemEffectRegistration
    {
        private readonly object _sync = new object();
        private readonly Func<object> _createEffect;
        private readonly List<object> _deliveredInstances = new List<object>();
        private readonly List<object> _claimedAdditionalInstances = new List<object>();
        private object _firstInstance;
        private bool _hasPendingFirstInstance;
        private object _lastAttemptedTarget;

        internal VanillaItemEffectRegistration(
            string owner,
            string itemId,
            VanillaItemFamily family,
            Type declaredType,
            VanillaItemEffectTrigger trigger,
            VanillaItemEffectMetadata baseline,
            VanillaItemEffectMetadataBaseline metadataBaseline,
            Func<object> createEffect,
            object firstInstance)
        {
            Owner = owner;
            ItemId = itemId;
            Family = family;
            DeclaredType = declaredType;
            Trigger = trigger;
            Baseline = baseline;
            MetadataBaseline = metadataBaseline;
            _createEffect = createEffect;
            _firstInstance = firstInstance;
            _hasPendingFirstInstance = true;
        }

        internal string Owner { get; private set; }

        internal string ItemId { get; private set; }

        internal VanillaItemFamily Family { get; private set; }

        internal Type DeclaredType { get; private set; }

        internal VanillaItemEffectTrigger Trigger { get; private set; }

        internal VanillaItemEffectMetadata Baseline { get; private set; }

        /// <summary>
        /// Immutable accepted metadata snapshot. A later fresh instance must reproduce it before
        /// this registration hands that instance to another host.
        /// </summary>
        internal VanillaItemEffectMetadataBaseline MetadataBaseline { get; private set; }

        internal bool HasPendingFirstInstance
        {
            get
            {
                lock (_sync)
                {
                    return _hasPendingFirstInstance;
                }
            }
        }

        internal object TakeFirstInstance()
        {
            lock (_sync)
            {
                if (!_hasPendingFirstInstance)
                {
                    return null;
                }

                _hasPendingFirstInstance = false;
                object instance = _firstInstance;
                _firstInstance = null;
                RecordDeliveredInstanceLocked(instance);
                return instance;
            }
        }

        internal object CreateAdditionalInstance()
        {
            return _createEffect();
        }

        /// <summary>
        /// Atomically records a non-null instance returned by a later factory call before any of
        /// its metadata is read. Every returned reference is therefore claimed exactly once:
        /// delivered, invalid, mismatched, throwing or still-being-validated instances cannot be
        /// returned by the factory again and get a second read on another mount attempt.
        /// </summary>
        internal bool TryClaimAdditionalInstance(object instance, out bool alreadyDelivered)
        {
            alreadyDelivered = false;
            if (instance == null)
            {
                return true;
            }

            lock (_sync)
            {
                if (WasDeliveredInstanceLocked(instance))
                {
                    alreadyDelivered = true;
                    return false;
                }

                if (WasClaimedAdditionalInstanceLocked(instance))
                {
                    return false;
                }

                _claimedAdditionalInstances.Add(instance);
                return true;
            }
        }

        /// <summary>
        /// Records an instance at the point it is handed to the runtime and rejects any earlier
        /// delivered instance by reference identity. Destroyed/disposed effects are still the same
        /// recorded object and therefore can never be mounted again.
        /// </summary>
        internal bool TryRecordDeliveredInstance(object instance)
        {
            lock (_sync)
            {
                if (WasDeliveredInstanceLocked(instance))
                {
                    return false;
                }

                RecordDeliveredInstanceLocked(instance);
                return true;
            }
        }

        internal bool WasAttemptedOn(object target)
        {
            lock (_sync)
            {
                return ReferenceEquals(_lastAttemptedTarget, target);
            }
        }

        internal void RecordAttempt(object target)
        {
            lock (_sync)
            {
                _lastAttemptedTarget = target;
            }
        }

        private bool WasDeliveredInstanceLocked(object instance)
        {
            for (int index = 0; index < _deliveredInstances.Count; index++)
            {
                if (ReferenceEquals(_deliveredInstances[index], instance))
                {
                    return true;
                }
            }

            return false;
        }

        private bool WasClaimedAdditionalInstanceLocked(object instance)
        {
            for (int index = 0; index < _claimedAdditionalInstances.Count; index++)
            {
                if (ReferenceEquals(_claimedAdditionalInstances[index], instance))
                {
                    return true;
                }
            }

            return false;
        }

        private void RecordDeliveredInstanceLocked(object instance)
        {
            if (instance != null)
            {
                _deliveredInstances.Add(instance);
            }
        }
    }
}
