using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Framework.Inventory;
using Framework.Managers;
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Blasphemous.Framework.Stats.StatsPatching.Beads;

/// <summary>
/// The production Unity adapter for <see cref="IBeadWorld"/>. It only observes game objects and
/// executes runtime requests. It never decides ownership or cleanup policy.
/// </summary>
/// <remarks>
/// Offline tests stop at the <see cref="IBeadWorld"/> boundary and never instantiate this class's
/// Unity participants. The bundled inventory helper, native inventory-effect hooks, component field
/// assignment, and Unity's delayed Object.Destroy semantics are exercised only in the real game by
/// the acceptance-consumer ticket.
/// </remarks>
internal sealed class UnityBeadWorld : IBeadWorld
{
    internal static UnityBeadWorld Instance { get; } = new();

    private readonly object _handlesLock = new object();
    private readonly Dictionary<string, WorldAttachment> _handles =
        new Dictionary<string, WorldAttachment>(StringComparer.Ordinal);
    private readonly object _factsLock = new object();
    private readonly Queue<BeadNativeCallFact> _nativeFacts = new Queue<BeadNativeCallFact>();

    public BeadTargetObservation ObserveTarget(string requestedId)
    {
        if (string.IsNullOrEmpty(requestedId) || requestedId.Trim().Length == 0)
            return Missing("The inventory id is empty.", false);
        try
        {
            InventoryManager inventory = Core.InventoryManager;
            if (inventory == null)
                return Missing("The game inventory manager is unavailable.", false);

            // The bundled helper owns trimming, family case, and known-id semantics. Do not maintain a
            // competing prefix/case table here: an unsupported spelling such as a lowercase prefix is
            // simply not resolved by the game's helper family.
            if (!inventory.TryGetItemTypeFromId(requestedId, out InventoryManager.ItemType itemType)
                || itemType != InventoryManager.ItemType.Bead)
            {
                return new BeadTargetObservation
                {
                    Status = BeadTargetStatus.NonBead,
                    Message = "The bundled inventory helper does not classify this id as a bead.",
                    ClassifiedAsBead = false
                };
            }

            BaseInventoryObject target = inventory.GetInventoryItemFromId(requestedId);
            RosaryBead bead = target as RosaryBead;
            if (bead == null)
                return Missing("The bundled bead family has no live rosary bead instance for this id.", true);
            if (string.IsNullOrEmpty(target.id))
                return Missing("The live rosary bead has no canonical id.", true);

            // Canonical identity is read from the live object, never reconstructed from requestedId.
            return new BeadTargetObservation
            {
                Status = BeadTargetStatus.Bead,
                CanonicalId = target.id,
                InstanceToken = bead.GetInstanceID().ToString(CultureInfo.InvariantCulture),
                IsEquipped = bead.IsEquiped,
                ClassifiedAsBead = true
            };
        }
        catch (Exception exception)
        {
            // A helper failure for a bead-family id still routes through the runtime as unavailable;
            // helper failures for unknown spellings remain missing and are not guessed into a family.
            return Missing(exception.Message, IsKnownBeadSpellingByHelper(requestedId));
        }
    }

    private static bool IsKnownBeadSpellingByHelper(string requestedId)
    {
        try
        {
            InventoryManager inventory = Core.InventoryManager;
            return inventory != null
                && inventory.TryGetItemTypeFromId(requestedId, out InventoryManager.ItemType itemType)
                && itemType == InventoryManager.ItemType.Bead;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static BeadTargetObservation Missing(string message, bool classifiedAsBead)
    {
        return new BeadTargetObservation
        {
            Status = BeadTargetStatus.Missing,
            Message = message,
            ClassifiedAsBead = classifiedAsBead
        };
    }

    public BeadAttachReceipt AttachStat(BeadStatAttachmentRequest request)
    {
        if (request == null || request.Rule == null)
            return new BeadAttachReceipt { Status = BeadAttachStatus.Failed, Message = "No normalized stat rule was supplied." };

        WorldAttachment attachment = null;
        try
        {
            BeadTargetObservation target = ObserveTarget(request.CanonicalItemId);
            if (target.Status != BeadTargetStatus.Bead || target.InstanceToken != request.TargetToken)
                return new BeadAttachReceipt { Status = BeadAttachStatus.Failed, Message = "The owned live target instance is no longer available." };

            BaseInventoryObject live = Core.InventoryManager.GetInventoryItemFromId(request.CanonicalItemId);
            RosaryBead bead = live as RosaryBead;
            if (bead == null)
                return new BeadAttachReceipt { Status = BeadAttachStatus.Failed, Message = "The canonical live rosary bead was not found." };

            // A fresh native component has native defaults. Only explicitly present normalized fields
            // are written through the existing Values adapter; no clamping or formula is introduced.
            ObjectEffect_Stat component = bead.gameObject.AddComponent<ObjectEffect_Stat>();
            if (component == null)
                return new BeadAttachReceipt { Status = BeadAttachStatus.Failed, Message = "Unity did not create the stat effect component." };

            string token = request.Generation.ToString(CultureInfo.InvariantCulture) + ":" + component.GetInstanceID().ToString(CultureInfo.InvariantCulture);
            attachment = new WorldAttachment(token, component);
            lock (_handlesLock)
                _handles[token] = attachment;
            TrackedEffectHostRegistry<ObjectEffect>.Track(component);
            ApplyNormalizedRule(component, request.Rule);

            BeadAttachmentHandle handle = new BeadAttachmentHandle
            {
                DeclarationId = request.DeclarationId,
                Generation = request.Generation,
                Token = token,
                CanonicalItemId = request.CanonicalItemId,
                TargetToken = request.TargetToken,
                Scope = request.Scope,
                RuleKey = request.RuleKey
            };
            if (!bead.IsEquiped)
            {
                return new BeadAttachReceipt
                {
                    Status = BeadAttachStatus.PendingActivation,
                    Handle = handle,
                    Message = "Component attached without contribution; the native Equip call site has not activated it."
                };
            }

            // The bead is already equipped when the runtime attaches. Invoke the public native
            // inventory-effect entry point only on this new component. The call is our own: the gate
            // suppresses the Harmony postfix for its duration. If it throws, no native evidence proves
            // whether a contribution was partially added and the evidence stays uncertain.
            attachment.Evidence.BeginAttachEquip();
            BeadNativeCallSiteAdapter.Equip(component);
            if (attachment.Evidence.CompleteAttachEquip(component.IsApplied))
            {
                return new BeadAttachReceipt
                {
                    Status = BeadAttachStatus.Effective,
                    Handle = handle,
                    Message = "New component attached and its native Equip call reported IsApplied."
                };
            }
            return new BeadAttachReceipt
            {
                Status = BeadAttachStatus.PendingActivation,
                Handle = handle,
                Message = "Component attached; the completed native Equip call reported no active contribution."
            };
        }
        catch (Exception exception)
        {
            if (attachment != null)
            {
                // Once created, a real component is a physical obligation. An exception before or
                // during its own Equip call must not be mistaken for a clean failed attach.
                return new BeadAttachReceipt
                {
                    Status = BeadAttachStatus.Partial,
                    Handle = HandleFor(request, attachment.Token),
                    Message = "Attach threw after component creation: " + exception.Message
                };
            }
            return new BeadAttachReceipt
            {
                Status = BeadAttachStatus.Failed,
                Message = "Attach failed before creating a component: " + exception.Message
            };
        }
    }

    private static BeadAttachmentHandle HandleFor(BeadStatAttachmentRequest request, string token)
    {
        return new BeadAttachmentHandle
        {
            DeclarationId = request.DeclarationId,
            Generation = request.Generation,
            Token = token,
            CanonicalItemId = request.CanonicalItemId,
            TargetToken = request.TargetToken,
            Scope = request.Scope,
            RuleKey = request.RuleKey
        };
    }

    private static void ApplyNormalizedRule(ObjectEffect_Stat component, NormalizedBeadStatRule rule)
    {
        ObjectEffect_StatValues values = new ObjectEffect_StatValues
        {
            // The new native component already defaults to OnEquip, but setting it explicitly makes
            // this only supported rule shape independent of any future native zero-value change.
            effectType = ObjectEffect.EffectType.OnEquip
        };
        if (rule.UseHitAsBaseValueSpecified)
            values.useHitAsBaseValue = rule.UseHitAsBaseValue;
        if (rule.EffectModeSpecified)
            values.effectMode = (ObjectEffect_Stat.EffectMode)rule.EffectMode;
        if (rule.StatTypeSpecified)
            values.statType = (Gameplay.GameControllers.Entities.EntityStats.StatsTypes)rule.StatType;
        if (rule.ValueTypeSpecified)
            values.valueType = (ObjectEffect_Stat.ValueType)rule.ValueType;
        if (rule.StatValueTypeSpecified)
            values.statValueType = (Gameplay.GameControllers.Entities.EntityStats.StatsTypes)rule.StatValueType;
        if (rule.ValueSpecified)
            values.value = rule.Value;
        if (rule.MultiplierSpecified)
            values.multiplier = rule.Multiplier;
        values.SetValueTo(component);
    }

    public BeadCleanupReceipt Cleanup(BeadAttachmentHandle handle)
    {
        WorldAttachment attachment = FindAttachment(handle);
        if (attachment == null)
            return FailedCleanup(handle, "The handle was not issued by this world.");
        ObjectEffect_Stat component = attachment.Component;
        if (component == null)
        {
            return attachment.Evidence.ContributionConfirmedInactive
                ? Cleaned(handle, "Unity reports the component already destroyed and its native contribution was confirmed inactive.")
                : FailedCleanup(handle, "The component disappeared before removal of its native contribution could be confirmed.");
        }

        try
        {
            // A component removed by the game's own unequip path can be observed inactive after it
            // was confirmed active. That is native evidence of removal. An attach exception without
            // any confirmed-active observation remains uncertain and cannot be inferred away here.
            attachment.Evidence.ObserveApplied(component.IsApplied);
            if (component.IsApplied)
            {
                // OnUnEquip synchronously removes the owned contribution. The later Unity Destroy
                // is only scheduled and is never reported as completed cleanup. This call is our own
                // and is suppressed from the external-fact adapter by the same gate.
                BeadNativeCallSiteAdapter.Unequip(component);
                attachment.Evidence.ObserveApplied(component.IsApplied);
                if (component.IsApplied)
                    return FailedCleanup(handle, "The native OnUnEquip call left IsApplied=true.");
            }
            if (!attachment.Evidence.ContributionConfirmedInactive)
            {
                return FailedCleanup(handle, "The native contribution was never confirmed active/removed after an earlier attach exception; cleanup cannot infer removal.");
            }

            TrackedEffectHostRegistry<ObjectEffect>.NotifyPendingDestruction(component);
            EffectDestructionTracker.MarkForDestruction(component);
            UnityEngine.Object.Destroy(component);
            if (component == null)
                return Cleaned(handle, "The component was physically destroyed.");
            return new BeadCleanupReceipt
            {
                DeclarationId = handle.DeclarationId,
                Generation = handle.Generation,
                Token = handle.Token,
                Status = BeadCleanupStatus.Pending,
                Message = "Contribution confirmed inactive; Unity destruction is pending physical confirmation."
            };
        }
        catch (Exception exception)
        {
            return FailedCleanup(handle, exception.Message);
        }
    }

    public BeadCleanupReceipt ObserveCleanup(BeadAttachmentHandle handle)
    {
        WorldAttachment attachment = FindAttachment(handle);
        if (attachment == null)
            return FailedCleanup(handle, "The handle was not issued by this world.");
        ObjectEffect_Stat component = attachment.Component;
        if (component == null)
        {
            return attachment.Evidence.ContributionConfirmedInactive
                ? Cleaned(handle, "Unity reports the pending component has now been destroyed and its native contribution was confirmed inactive.")
                : FailedCleanup(handle, "The pending component disappeared without confirmation that its native contribution was removed.");
        }

        attachment.Evidence.ObserveApplied(component.IsApplied);
        if (!attachment.Evidence.ContributionConfirmedInactive)
            return FailedCleanup(handle, "The tracked component exists but its native contribution was never confirmed removed.");
        if (component.IsApplied)
            return FailedCleanup(handle, "The pending component is still contributing.");
        return new BeadCleanupReceipt
        {
            DeclarationId = handle.DeclarationId,
            Generation = handle.Generation,
            Token = handle.Token,
            Status = BeadCleanupStatus.Pending,
            Message = "Unity has not yet destroyed the component."
        };
    }

    public BeadPhysicalObservation ObserveAttachment(BeadAttachmentHandle handle)
    {
        WorldAttachment attachment = FindAttachment(handle);
        if (attachment == null)
            return new BeadPhysicalObservation { Present = false, Message = "No handle issued by this world." };
        ObjectEffect_Stat component = attachment.Component;
        if (component == null)
        {
            if (attachment.Evidence.ContributionConfirmedInactive)
                return new BeadPhysicalObservation { Present = false, ContributionActive = false, Message = "The tracked component is gone and its contribution was confirmed inactive." };
            return new BeadPhysicalObservation
            {
                Present = false,
                ContributionActive = true,
                Message = "The tracked component disappeared without confirmed removal of its native contribution."
            };
        }

        bool applied = component.IsApplied;
        // Active-to-inactive is observed native evidence for a previously confirmed active effect;
        // inactive after an uncertain attach still does not prove removal.
        attachment.Evidence.ObserveApplied(applied);
        return new BeadPhysicalObservation
        {
            Present = true,
            ContributionActive = applied
        };
    }

    public IList<BeadWorldCallback> DrainCallbacks()
    {
        // Destruction is polled through ObserveCleanup. There are no late cleanup callbacks.
        return new List<BeadWorldCallback>();
    }

    public IList<BeadNativeCallFact> DrainNativeCallFacts()
    {
        lock (_factsLock)
        {
            List<BeadNativeCallFact> drained = new List<BeadNativeCallFact>(_nativeFacts);
            _nativeFacts.Clear();
            return drained;
        }
    }

    /// <summary>
    /// Records an external native equip/unequip call forwarded by the thin Harmony call-site patch.
    /// Calls already gated as the world's own are also rejected here defensively. Only a component
    /// currently tracked by this world produces a fact; untracked games calls are ignored.
    /// </summary>
    internal void RecordExternalNativeCall(object instance, BeadNativeCallKind kind)
    {
        if (BeadNativeCallGate.IsSuppressed)
            return;
        ObjectEffect_Stat component = instance as ObjectEffect_Stat;
        if (component == null)
            return;
        WorldAttachment matched = null;
        lock (_handlesLock)
        {
            foreach (WorldAttachment candidate in _handles.Values)
            {
                if (ReferenceEquals(candidate.Component, component))
                {
                    matched = candidate;
                    break;
                }
            }
        }
        if (matched == null)
            return;

        bool applied = component.IsApplied;
        matched.Evidence.ObserveApplied(applied);
        lock (_factsLock)
        {
            _nativeFacts.Enqueue(new BeadNativeCallFact
            {
                Token = matched.Token,
                Kind = kind,
                ContributionActive = applied
            });
        }
    }

    private WorldAttachment FindAttachment(BeadAttachmentHandle handle)
    {
        if (handle == null || string.IsNullOrEmpty(handle.Token))
            return null;
        lock (_handlesLock)
        {
            WorldAttachment attachment;
            return _handles.TryGetValue(handle.Token, out attachment) ? attachment : null;
        }
    }

    private static BeadCleanupReceipt Cleaned(BeadAttachmentHandle handle, string message)
    {
        return new BeadCleanupReceipt
        {
            DeclarationId = handle == null ? null : handle.DeclarationId,
            Generation = handle == null ? 0 : handle.Generation,
            Token = handle == null ? null : handle.Token,
            Status = BeadCleanupStatus.Cleaned,
            Message = message
        };
    }

    private static BeadCleanupReceipt FailedCleanup(BeadAttachmentHandle handle, string message)
    {
        return new BeadCleanupReceipt
        {
            DeclarationId = handle == null ? null : handle.DeclarationId,
            Generation = handle == null ? 0 : handle.Generation,
            Token = handle == null ? null : handle.Token,
            Status = BeadCleanupStatus.Failed,
            Message = message
        };
    }

    private sealed class WorldAttachment
    {
        internal WorldAttachment(string token, ObjectEffect_Stat component)
        {
            Token = token;
            Component = component;
        }

        internal string Token { get; }
        internal ObjectEffect_Stat Component { get; }
        internal BeadAttachmentEvidence Evidence { get; } = new BeadAttachmentEvidence();
    }
}

/// <summary>
/// Thin direct call-site adapter for the public native inventory-effect entry points. It performs no
/// policy and owns no reflection: the world calls it only after deciding to attach or clean up, and
/// the gate suppresses its own calls from being reported back as external game facts.
/// </summary>
internal static class BeadNativeCallSiteAdapter
{
    internal static void Equip(ObjectEffect_Stat component)
    {
        BeadNativeCallGate.RunOwnCall(component.OnEquipInventoryObject);
    }

    internal static void Unequip(ObjectEffect_Stat component)
    {
        BeadNativeCallGate.RunOwnCall(component.OnUnEquipInventoryObject);
    }
}
