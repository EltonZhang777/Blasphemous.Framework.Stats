using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Blasphemous.Framework.Stats.StatsPatching.Beads;

/// <summary>
/// Stable diagnostic codes reported by the bead runtime. These are observations, not debug-only text.
/// </summary>
public static class BeadIssueCodes
{
    /// <summary>The declaration has no usable identity.</summary>
    public const string InvalidDeclaration = "BEAD_INVALID_DECLARATION";
    /// <summary>The declaration uses an inventory member that the bead write path does not implement.</summary>
    public const string UnsupportedField = "BEAD_UNSUPPORTED_FIELD";
    /// <summary>The declaration uses an effect shape or rule family that is not implemented.</summary>
    public const string UnsupportedRule = "BEAD_UNSUPPORTED_RULE";
    /// <summary>The declaration uses an effect type other than unconditional OnEquip.</summary>
    public const string UnsupportedEffectType = "BEAD_UNSUPPORTED_EFFECT_TYPE";
    /// <summary>The declaration supplies conditions or stopping conditions.</summary>
    public const string UnsupportedConditions = "BEAD_UNSUPPORTED_CONDITIONS";
    /// <summary>The declaration supplies a non-Bonus mode, timing, probability, hit, or sound behavior.</summary>
    public const string UnsupportedBehavior = "BEAD_UNSUPPORTED_BEHAVIOR";
    /// <summary>The declaration supplies a stat value source other than a literal value.</summary>
    public const string UnsupportedValueSource = "BEAD_UNSUPPORTED_VALUE_SOURCE";
    /// <summary>A declared enum value is not a defined native member.</summary>
    public const string InvalidEnum = "BEAD_INVALID_ENUM";
    /// <summary>A declared number is NaN or infinite.</summary>
    public const string NonFiniteNumber = "BEAD_NON_FINITE_NUMBER";
    /// <summary>No live bead can be observed for the declared inventory id.</summary>
    public const string TargetUnavailable = "BEAD_TARGET_UNAVAILABLE";
    /// <summary>The live target is not a registered rosary bead.</summary>
    public const string TargetNotBead = "BEAD_TARGET_NOT_BEAD";
    /// <summary>Another active declaration already owns a claimed scope.</summary>
    public const string OwnershipConflict = "BEAD_OWNERSHIP_CONFLICT";
    /// <summary>A direct facade command targeted an entry that was not registered by a patch.</summary>
    public const string UnregisteredRequest = "BEAD_UNREGISTERED_REQUEST";
    /// <summary>A direct apply command was rejected because no declaring patch is active.</summary>
    public const string InactiveRequest = "BEAD_INACTIVE_REQUEST";
    /// <summary>The world failed to attach an owned contribution.</summary>
    public const string AttachFailed = "BEAD_ATTACH_FAILED";
    /// <summary>The world attached only part of an owned contribution or returned a malformed handle; cleanup remains owed.</summary>
    public const string PartiallyAttached = "BEAD_PARTIALLY_ATTACHED";
    /// <summary>An owned attachment disappeared or was lost outside runtime cleanup; residual activity remains a failed cleanup obligation.</summary>
    public const string AttachmentLost = "BEAD_ATTACHMENT_LOST";
    /// <summary>Logical revocation is complete but physical cleanup is not confirmed.</summary>
    public const string CleanupPending = "BEAD_CLEANUP_PENDING";
    /// <summary>The world reported that cleanup failed; the obligation is retained.</summary>
    public const string CleanupFailed = "BEAD_CLEANUP_FAILED";
    /// <summary>A callback or receipt did not identify a live cleanup obligation of this runtime.</summary>
    public const string StaleReceipt = "BEAD_STALE_RECEIPT";
    /// <summary>The world returned a malformed receipt for a runtime request.</summary>
    public const string InvalidWorldReceipt = "BEAD_INVALID_WORLD_RECEIPT";
    /// <summary>The world threw while observing or executing a request.</summary>
    public const string WorldFailure = "BEAD_WORLD_FAILURE";
}

/// <summary>
/// Stable semantic receipt codes. Receipt kinds and codes describe observed lifecycle transitions;
/// none is a gameplay acceptance verdict.
/// </summary>
public static class BeadReceiptCodes
{
    /// <summary>The world completed attachment and reported its contribution active.</summary>
    public const string AttachEffective = "BEAD_ATTACH_EFFECTIVE";
    /// <summary>The component was attached and waits for the native equip call site.</summary>
    public const string AttachPendingActivation = "BEAD_ATTACH_PENDING_ACTIVATION";
    /// <summary>The world confirmed that the owned contribution and attachment are gone.</summary>
    public const string Cleaned = "BEAD_CLEANED";
}

/// <summary>Logical and physical lifecycle of one normalized declaration.</summary>
public enum BeadLifecycleState
{
    /// <summary>No active admitted request exists for the declaration.</summary>
    NotRequested,
    /// <summary>Normalization or validation rejected the declaration before admission.</summary>
    Rejected,
    /// <summary>A valid declaration lost a claim and waits for a later reconciliation.</summary>
    Deferred,
    /// <summary>The declaration is valid but no live bead is available for admission.</summary>
    Unavailable,
    /// <summary>The declaration owns its scopes but no contribution is physically attached.</summary>
    OwnedNotAttached,
    /// <summary>The native component is attached but its OnEquip contribution is not active.</summary>
    AttachedPendingActivation,
    /// <summary>The world reported the owned contribution attached and active.</summary>
    Effective,
    /// <summary>Some physical work succeeded and its cleanup obligation is retained.</summary>
    PartiallyEffective,
    /// <summary>
    /// An owned attachment was observed missing and inactive outside runtime cleanup. This is not
    /// completion: the loss is diagnosed separately and a still-owned rule may be attached anew.
    /// A missing object whose contribution remains active is tracked as <see cref="CleanupFailed"/>.
    /// </summary>
    AttachmentLost,
    /// <summary>Logical ownership is revoked; physical cleanup is not yet confirmed.</summary>
    RevokePendingCleanup,
    /// <summary>All owned contributions were confirmed removed.</summary>
    Cleaned,
    /// <summary>Cleanup was attempted and failed; the obligation remains tracked.</summary>
    CleanupFailed
}

/// <summary>Semantic receipt kinds. None of these is a gameplay acceptance verdict.</summary>
public enum BeadReceiptKind
{
    /// <summary>The owned contribution was attached and observed active.</summary>
    AttachEffective,
    /// <summary>The component was attached and waits for the native equip call site.</summary>
    AttachPendingActivation,
    /// <summary>Attachment only partially succeeded and cleanup remains owed.</summary>
    AttachPartiallyEffective,
    /// <summary>No attachment was made.</summary>
    AttachFailed,
    /// <summary>Cleanup was requested but physical completion is still pending.</summary>
    CleanupPending,
    /// <summary>The world confirmed that the owned contribution and attachment are gone.</summary>
    Cleaned,
    /// <summary>Cleanup failed and remains owed.</summary>
    CleanupFailed,
    /// <summary>A stale callback was rejected without changing lifecycle state.</summary>
    StaleIgnored,
    /// <summary>An attachment disappeared outside runtime cleanup; residual contribution loss also reports a failed cleanup.</summary>
    AttachmentLost
}

/// <summary>Immutable normalized observation of one unconditional OnEquip stat rule.</summary>
public sealed class BeadStatRuleObservation
{
    internal BeadStatRuleObservation(
        bool effectTypeSpecified, string effectType,
        bool useHitAsBaseValueSpecified, bool useHitAsBaseValue,
        bool effectModeSpecified, string effectMode, int effectModeValue,
        bool statTypeSpecified, string statType, int statTypeValue,
        bool valueTypeSpecified, string valueType,
        bool statValueTypeSpecified, string statValueType,
        bool valueSpecified, float value,
        bool multiplierSpecified, float multiplier)
    {
        EffectTypeSpecified = effectTypeSpecified;
        EffectType = effectType;
        UseHitAsBaseValueSpecified = useHitAsBaseValueSpecified;
        UseHitAsBaseValue = useHitAsBaseValue;
        EffectModeSpecified = effectModeSpecified;
        EffectMode = effectMode;
        EffectModeValue = effectModeValue;
        StatTypeSpecified = statTypeSpecified;
        StatType = statType;
        StatTypeValue = statTypeValue;
        ValueTypeSpecified = valueTypeSpecified;
        ValueType = valueType;
        StatValueTypeSpecified = statValueTypeSpecified;
        StatValueType = statValueType;
        ValueSpecified = valueSpecified;
        Value = value;
        MultiplierSpecified = multiplierSpecified;
        Multiplier = multiplier;
    }

    /// <summary>The only rule kind implemented by this revision.</summary>
    public string RuleKind => "UnconditionalOnEquipStat";
    /// <summary>Whether the author explicitly wrote effectType.</summary>
    public bool EffectTypeSpecified { get; }
    /// <summary>The normalized effect type name, or null when omitted.</summary>
    public string EffectType { get; }
    /// <summary>Whether the author explicitly wrote useHitAsBaseValue.</summary>
    public bool UseHitAsBaseValueSpecified { get; }
    /// <summary>The normalized hit-base flag; native default false when omitted.</summary>
    public bool UseHitAsBaseValue { get; }
    /// <summary>Whether the author explicitly wrote effectMode.</summary>
    public bool EffectModeSpecified { get; }
    /// <summary>The normalized mode name, or null when omitted.</summary>
    public string EffectMode { get; }
    /// <summary>The checked integer mode value; native default Bonus (0) when omitted.</summary>
    public int EffectModeValue { get; }
    /// <summary>Whether the author explicitly wrote statType.</summary>
    public bool StatTypeSpecified { get; }
    /// <summary>The normalized stat type name, or null when omitted.</summary>
    public string StatType { get; }
    /// <summary>The checked integer stat type value; native default AttackSpeed (0) when omitted.</summary>
    public int StatTypeValue { get; }
    /// <summary>Whether the author explicitly wrote valueType.</summary>
    public bool ValueTypeSpecified { get; }
    /// <summary>The normalized value source name, or null when omitted.</summary>
    public string ValueType { get; }
    /// <summary>Whether the author explicitly wrote statValueType.</summary>
    public bool StatValueTypeSpecified { get; }
    /// <summary>The normalized auxiliary stat name, or null when omitted.</summary>
    public string StatValueType { get; }
    /// <summary>Whether the author explicitly wrote value.</summary>
    public bool ValueSpecified { get; }
    /// <summary>The declared finite value; native default 0 when omitted.</summary>
    public float Value { get; }
    /// <summary>Whether the author explicitly wrote multiplier.</summary>
    public bool MultiplierSpecified { get; }
    /// <summary>The declared finite multiplier; native default 1 when omitted.</summary>
    public float Multiplier { get; }
}

/// <summary>Immutable observation of one physical attachment and its cleanup state.</summary>
public sealed class BeadAttachmentObservation
{
    internal BeadAttachmentObservation(
        string token, long generation, string scope, string ruleKey,
        string targetToken, BeadLifecycleState state, bool present, bool contributionActive)
    {
        Token = token;
        Generation = generation;
        Scope = scope;
        RuleKey = ruleKey;
        TargetToken = targetToken;
        State = state;
        Present = present;
        ContributionActive = contributionActive;
    }

    /// <summary>Opaque world handle token.</summary>
    public string Token { get; }
    /// <summary>Runtime-owned generation of this attachment.</summary>
    public long Generation { get; }
    /// <summary>The whole-item owned scope <c>bead:&lt;canonicalId&gt;</c> this attachment serves.</summary>
    public string Scope { get; }
    /// <summary>The runtime rule identity within the declaration.</summary>
    public string RuleKey { get; }
    /// <summary>The observed target instance token at attachment time.</summary>
    public string TargetToken { get; }
    /// <summary>The truthful physical state reported last for this generation.</summary>
    public BeadLifecycleState State { get; }
    /// <summary>Whether the world last observed the native object as present.</summary>
    public bool Present { get; }
    /// <summary>Whether the world last observed the native contribution as active.</summary>
    public bool ContributionActive { get; }
}

/// <summary>Immutable observation of one authored inventory declaration.</summary>
public sealed class BeadDeclarationObservation
{
    internal BeadDeclarationObservation(
        string declarationId, string sourcePatchName, string declaredItemId,
        string canonicalItemId, bool declaredActive, BeadLifecycleState state,
        IEnumerable<string> ownedScopes, IEnumerable<BeadStatRuleObservation> rules,
        IEnumerable<BeadAttachmentObservation> attachments)
    {
        DeclarationId = declarationId;
        SourcePatchName = sourcePatchName;
        DeclaredItemId = declaredItemId;
        CanonicalItemId = canonicalItemId;
        DeclaredActive = declaredActive;
        State = state;
        OwnedScopes = new ReadOnlyCollection<string>(new List<string>(ownedScopes));
        Rules = new ReadOnlyCollection<BeadStatRuleObservation>(new List<BeadStatRuleObservation>(rules));
        Attachments = new ReadOnlyCollection<BeadAttachmentObservation>(new List<BeadAttachmentObservation>(attachments));
    }

    /// <summary>Stable runtime declaration identity.</summary>
    public string DeclarationId { get; }
    /// <summary>Name of the registered stats patch that supplied the entry.</summary>
    public string SourcePatchName { get; }
    /// <summary>The id spelling supplied by the author.</summary>
    public string DeclaredItemId { get; }
    /// <summary>The last observed canonical live id, or null when no target was ever resolved.</summary>
    public string CanonicalItemId { get; }
    /// <summary>Whether the declaring patch is currently active in the session.</summary>
    public bool DeclaredActive { get; }
    /// <summary>The current logical and physical lifecycle state.</summary>
    public BeadLifecycleState State { get; }
    /// <summary>The whole-item bead scope this declaration logically owns now, or empty when none.</summary>
    public IList<string> OwnedScopes { get; }
    /// <summary>The normalized rules accepted by this revision.</summary>
    public IList<BeadStatRuleObservation> Rules { get; }
    /// <summary>All attachment generations still tracked, including pending cleanup.</summary>
    public IList<BeadAttachmentObservation> Attachments { get; }
}

/// <summary>Immutable observation of a currently owned target scope.</summary>
public sealed class BeadOwnershipObservation
{
    internal BeadOwnershipObservation(string scope, string ownerDeclarationId, string canonicalItemId)
    {
        Scope = scope;
        OwnerDeclarationId = ownerDeclarationId;
        CanonicalItemId = canonicalItemId;
    }
    /// <summary>The one ownership scope of a canonical live bead target, <c>bead:&lt;canonicalId&gt;</c>.</summary>
    public string Scope { get; }
    /// <summary>The declaration that owns the scope.</summary>
    public string OwnerDeclarationId { get; }
    /// <summary>The canonical live bead identity that owns the scope.</summary>
    public string CanonicalItemId { get; }
}

/// <summary>A diagnostic tied to a declaration, scope, generation, and phase where applicable.</summary>
public sealed class BeadDiagnostic
{
    internal BeadDiagnostic(long sequence, string code, string declarationId, string canonicalItemId,
        string scope, long? generation, string phase, string message)
    {
        Sequence = sequence;
        Code = code;
        DeclarationId = declarationId;
        CanonicalItemId = canonicalItemId;
        Scope = scope;
        Generation = generation;
        Phase = phase;
        Message = message;
    }
    /// <summary>Monotonic observation sequence.</summary>
    public long Sequence { get; }
    /// <summary>Stable issue code from <see cref="BeadIssueCodes"/>.</summary>
    public string Code { get; }
    /// <summary>The affected declaration, or null for a facade request.</summary>
    public string DeclarationId { get; }
    /// <summary>The canonical bead identity where known.</summary>
    public string CanonicalItemId { get; }
    /// <summary>The claimed or physical scope where known.</summary>
    public string Scope { get; }
    /// <summary>The attachment generation where known.</summary>
    public long? Generation { get; }
    /// <summary>The lifecycle phase that produced the diagnostic.</summary>
    public string Phase { get; }
    /// <summary>Human-readable bounded diagnostic detail.</summary>
    public string Message { get; }
}

    /// <summary>An observed attach or cleanup transition. It is not a gameplay PASS.</summary>
public sealed class BeadReceipt
{
    internal BeadReceipt(long sequence, BeadReceiptKind kind, string code, string declarationId,
        string canonicalItemId, string scope, long? generation, string phase, string message)
    {
        Sequence = sequence;
        Kind = kind;
        Code = code;
        DeclarationId = declarationId;
        CanonicalItemId = canonicalItemId;
        Scope = scope;
        Generation = generation;
        Phase = phase;
        Message = message;
    }
    /// <summary>Monotonic observation sequence.</summary>
    public long Sequence { get; }
    /// <summary>The semantic transition kind.</summary>
    public BeadReceiptKind Kind { get; }
    /// <summary>Stable code from <see cref="BeadReceiptCodes"/> or the corresponding <see cref="BeadIssueCodes"/> constant.</summary>
    public string Code { get; }
    /// <summary>The affected declaration.</summary>
    public string DeclarationId { get; }
    /// <summary>The canonical bead identity where known.</summary>
    public string CanonicalItemId { get; }
    /// <summary>The canonical bead scope served by this attachment, or null when not tied to a bead.</summary>
    public string Scope { get; }
    /// <summary>The attachment generation.</summary>
    public long? Generation { get; }
    /// <summary>The lifecycle phase that produced the receipt.</summary>
    public string Phase { get; }
    /// <summary>Human-readable bounded detail.</summary>
    public string Message { get; }
}

/// <summary>
/// An immutable, read-only snapshot of the bead runtime. Consumers may compare it with observed
/// gameplay, but a receipt in this snapshot never upgrades itself into a gameplay acceptance verdict.
/// </summary>
/// <remarks>
/// Capturing a snapshot never requests cleanup, retries a failed cleanup, or attaches anything. It
/// synchronizes already-observed native call facts and may poll the world for confirmation of a
/// cleanup that was already requested. Still-pending destruction remains pending, a failed check is
/// recorded as failed, and a confirmed cleanup appears at most once.
/// </remarks>
public sealed class BeadRuntimeObservation
{
    internal BeadRuntimeObservation(long sequence, IEnumerable<BeadDeclarationObservation> declarations,
        IEnumerable<BeadOwnershipObservation> ownership, IEnumerable<BeadDiagnostic> diagnostics,
        IEnumerable<BeadReceipt> receipts)
    {
        Sequence = sequence;
        Declarations = new ReadOnlyCollection<BeadDeclarationObservation>(new List<BeadDeclarationObservation>(declarations));
        Ownership = new ReadOnlyCollection<BeadOwnershipObservation>(new List<BeadOwnershipObservation>(ownership));
        Diagnostics = new ReadOnlyCollection<BeadDiagnostic>(new List<BeadDiagnostic>(diagnostics));
        Receipts = new ReadOnlyCollection<BeadReceipt>(new List<BeadReceipt>(receipts));
    }
    /// <summary>The runtime observation sequence at capture time.</summary>
    public long Sequence { get; }
    /// <summary>All normalized declarations known to the runtime, in reconciliation order.</summary>
    public IList<BeadDeclarationObservation> Declarations { get; }
    /// <summary>The current scope ownership table.</summary>
    public IList<BeadOwnershipObservation> Ownership { get; }
    /// <summary>Diagnostics accumulated by stable identity.</summary>
    public IList<BeadDiagnostic> Diagnostics { get; }
    /// <summary>Semantic receipts accumulated for real state transitions.</summary>
    public IList<BeadReceipt> Receipts { get; }
}
