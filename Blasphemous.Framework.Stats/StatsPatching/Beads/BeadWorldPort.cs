using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.StatsPatching.Beads;

/// <summary>
/// The single game-facing port beneath the bead runtime. Implementations observe live targets,
/// execute already-decided attach/cleanup requests, and return actual or scripted receipts. Ownership,
/// admission, conditions, probabilities, and cleanup order belong to the runtime, not this port.
/// </summary>
internal interface IBeadWorld
{
    /// <summary>Observe the live target identified by author spelling. The returned id is canonical.</summary>
    BeadTargetObservation ObserveTarget(string requestedId);

    /// <summary>
    /// Execute one attach request for an owned rule. The world must not decide ownership. It must
    /// return a receipt carrying a handle whenever it created any physical resource, including after
    /// a partial native failure. A thrown exception promises that no resource was created.
    /// </summary>
    BeadAttachReceipt AttachStat(BeadStatAttachmentRequest request);

    /// <summary>Request synchronous logical removal and physical cleanup of one owned handle.</summary>
    BeadCleanupReceipt Cleanup(BeadAttachmentHandle handle);

    /// <summary>Observe whether an earlier cleanup request has completed, without requesting it again.</summary>
    BeadCleanupReceipt ObserveCleanup(BeadAttachmentHandle handle);

    /// <summary>Observe the physical attachment and native contribution state.</summary>
    BeadPhysicalObservation ObserveAttachment(BeadAttachmentHandle handle);

    /// <summary>Drain late world callbacks since the last reconciliation.</summary>
    IList<BeadWorldCallback> DrainCallbacks();

    /// <summary>
    /// Drain external native equip/unequip facts reported since the last read. The production world
    /// fills this from its Harmony call-site adapter; tests supply mechanical facts directly.
    /// </summary>
    IList<BeadNativeCallFact> DrainNativeCallFacts();
}

internal enum BeadTargetStatus
{
    Missing = 0,
    NonBead = 1,
    Bead = 2
}

internal sealed class BeadTargetObservation
{
    internal BeadTargetStatus Status;
    internal string CanonicalId;
    internal string InstanceToken;
    internal bool IsEquipped;
    internal string Message;
    /// <summary>
    /// The bundled inventory helper classified the requested id as a bead. A missing live instance
    /// still has this hint, which lets the session route it to the runtime as unavailable rather than
    /// sending it through the legacy mutation path.
    /// </summary>
    internal bool ClassifiedAsBead;
}

internal sealed class BeadStatAttachmentRequest
{
    internal string DeclarationId;
    internal long Generation;
    internal string CanonicalItemId;
    internal string TargetToken;
    internal string Scope;
    internal string RuleKey;
    internal NormalizedBeadStatRule Rule;
}

internal enum BeadAttachStatus
{
    Failed = 0,
    PendingActivation = 1,
    Effective = 2,
    Partial = 3
}

internal sealed class BeadAttachReceipt
{
    internal BeadAttachStatus Status;
    /// <summary>Present whenever any physical resource was created, including partial attachment.</summary>
    internal BeadAttachmentHandle Handle;
    internal string Message;
}

internal sealed class BeadAttachmentHandle
{
    internal string DeclarationId;
    internal long Generation;
    internal string Token;
    internal string CanonicalItemId;
    internal string TargetToken;
    internal string Scope;
    internal string RuleKey;
}

internal enum BeadCleanupStatus
{
    Cleaned = 0,
    Pending = 1,
    Failed = 2
}

internal sealed class BeadCleanupReceipt
{
    internal string DeclarationId;
    internal long Generation;
    internal string Token;
    internal BeadCleanupStatus Status;
    internal string Message;
}

internal sealed class BeadWorldCallback
{
    internal string DeclarationId;
    internal long Generation;
    internal string Token;
    internal BeadCleanupStatus Status;
    internal string Message;
}

internal sealed class BeadPhysicalObservation
{
    internal bool Present;
    internal bool ContributionActive;
    internal string Message;
}
