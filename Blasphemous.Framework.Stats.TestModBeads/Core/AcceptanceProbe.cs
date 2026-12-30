using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.TestModBeads.Core;

/// <summary>Lifecycle phases of the opt-in acceptance adapter.</summary>
internal enum AcceptancePhase
{
    Idle,
    Preparing,
    Prepared,
    Applying,
    ActiveObserved,
    ApplyFailed,
    ApplyIncomplete,
    CleanupPending,
    Cleaned,
    CleanupIncomplete,
    CleanupFailedEvidence,
    PrepareIncomplete,
    PrepareFailed
}

/// <summary>Pure direct-native observation data; no Unity or game types are involved.</summary>
internal sealed class NativeProbe
{
    internal bool Available;
    internal bool Owned;
    internal bool Equipped;
    internal int TotalComponents;
    internal int ActiveComponents;
    internal float StrengthFinal;
    internal string Reason = string.Empty;
}

/// <summary>Pure projection of one authored runtime rule.</summary>
internal sealed class ProbeRule
{
    internal string RuleKind = string.Empty;
    internal bool EffectTypeSpecified;
    internal string? EffectType;
    internal bool UseHitAsBaseValueSpecified;
    internal bool UseHitAsBaseValue;
    internal bool EffectModeSpecified;
    internal string? EffectMode;
    internal int EffectModeValue;
    internal bool StatTypeSpecified;
    internal string? StatType;
    internal bool ValueTypeSpecified;
    internal string? ValueType;
    internal bool ValueSpecified;
    internal float Value;
    internal bool MultiplierSpecified;
    internal float Multiplier;
}

/// <summary>Pure projection of one runtime ownership record.</summary>
internal sealed class ProbeOwnership
{
    internal string Scope = string.Empty;
    internal string OwnerDeclarationId = string.Empty;
    internal string CanonicalItemId = string.Empty;
}

/// <summary>Pure projection of one runtime attachment fact.</summary>
internal sealed class ProbeAttachment
{
    internal string Scope = string.Empty;
    internal string State = string.Empty;
    internal bool Present;
    internal bool ContributionActive;
}

/// <summary>Pure projection of the selected declaration from a public read-only snapshot.</summary>
internal sealed class ProbeDeclaration
{
    internal string DeclarationId = string.Empty;
    internal bool DeclaredActive;
    internal string CanonicalItemId = string.Empty;
    internal string State = string.Empty;
    internal IList<string> OwnedScopes = new List<string>();
    internal IList<ProbeRule> Rules = new List<ProbeRule>();
    internal IList<ProbeAttachment> Attachments = new List<ProbeAttachment>();
}

/// <summary>Pure observation made only from public read-only runtime data.</summary>
internal sealed class ProbeObservation
{
    internal ProbeDeclaration? Declaration;
    internal IList<ProbeOwnership> Ownership = new List<ProbeOwnership>();
}

/// <summary>Pure scene/save baseline context.</summary>
internal sealed class ProbeContext
{
    internal bool SceneLoaded;
    internal string Scene = string.Empty;
    internal int SceneEpoch;
    internal int SaveEpoch;
    internal int PreparedSceneEpoch;
    internal int PreparedSaveEpoch;
    internal string PreparedScene = string.Empty;
}

/// <summary>Result of a pure command phase gate.</summary>
internal sealed class ProbeGate
{
    internal bool Allowed { get; private set; }
    internal string Code { get; private set; }
    internal string Reason { get; private set; }

    private ProbeGate(bool allowed, string code, string reason)
    {
        Allowed = allowed;
        Code = code;
        Reason = reason;
    }

    internal static ProbeGate Allow()
    {
        return new ProbeGate(true, string.Empty, string.Empty);
    }

    internal static ProbeGate Deny(string code, string reason)
    {
        return new ProbeGate(false, code, reason);
    }
}

/// <summary>
/// Pure probe, baseline, runtime-shape, and write-obligation decisions shared by the adapter and
/// offline tests. The adapter maps public observation types into these data objects; it does not
/// reimplement the comparisons or phase gates.
/// </summary>
internal static class ProbeRules
{
    internal const string BeadId = "RB06";
    internal const float StrengthDelta = 12.5f;
    internal const float FloatTolerance = 0.01f;
    internal const string BeadScope = "bead:RB06";
    internal const string UnconditionalOnEquipStatRuleKind = "UnconditionalOnEquipStat";

    internal static bool FloatMatches(float observed, float expected)
    {
        return Math.Abs(observed - expected) <= FloatTolerance;
    }

    internal static bool MatchesBaseline(NativeProbe? observed, NativeProbe? baseline)
    {
        return observed != null && baseline != null && observed.Available && baseline.Available
            && observed.Owned && observed.Equipped && baseline.Owned && baseline.Equipped
            && observed.TotalComponents == baseline.TotalComponents
            && observed.ActiveComponents == baseline.ActiveComponents
            && FloatMatches(observed.StrengthFinal, baseline.StrengthFinal);
    }

    internal static bool MatchesActiveNative(NativeProbe? observed, NativeProbe? baseline)
    {
        if (observed == null || baseline == null || !observed.Available || !baseline.Available) return false;
        return observed.Owned && observed.Equipped && baseline.Owned && baseline.Equipped
            && observed.ActiveComponents == baseline.ActiveComponents + 1
            && observed.TotalComponents == baseline.TotalComponents + 1
            && FloatMatches(observed.StrengthFinal, baseline.StrengthFinal + StrengthDelta);
    }

    internal static bool IsBaselineCurrent(ProbeContext? context)
    {
        return context != null && context.SceneLoaded
            && !string.IsNullOrEmpty(context.PreparedScene)
            && string.Equals(context.Scene, context.PreparedScene, StringComparison.Ordinal)
            && context.SceneEpoch == context.PreparedSceneEpoch
            && context.SaveEpoch == context.PreparedSaveEpoch;
    }

    /// <summary>
    /// Pure final guard for a matched active observation. Lifecycle currency is rechecked at the
    /// same decision point as the public runtime shape and direct native facts.
    /// </summary>
    internal static bool CanMatchActive(ProbeContext? context, ProbeObservation? observation, NativeProbe? native, NativeProbe? baseline)
    {
        return IsBaselineCurrent(context) && ActiveRuntimeIssue(observation) == null && MatchesActiveNative(native, baseline);
    }

    /// <summary>
    /// Pure final guard for matched cleanup. An invalidated lifecycle context, public runtime
    /// residue, or a direct native difference can never become a matched cleanup fact.
    /// </summary>
    internal static bool CanMatchCleanup(ProbeContext? context, ProbeObservation? observation, NativeProbe? native, NativeProbe? baseline)
    {
        return IsBaselineCurrent(context) && CleanupRuntimeIssue(observation) == null && MatchesBaseline(native, baseline);
    }

    internal static bool IsOwnedBy(ProbeObservation? observation)
    {
        if (observation == null || observation.Declaration == null || observation.Ownership == null) return false;
        ProbeDeclaration declaration = observation.Declaration;
        int matches = 0;
        foreach (ProbeOwnership ownership in observation.Ownership)
        {
            if (ownership == null || !string.Equals(ownership.Scope, BeadScope, StringComparison.Ordinal)) continue;
            matches++;
            if (matches != 1) return false;
            if (!string.Equals(ownership.OwnerDeclarationId, declaration.DeclarationId, StringComparison.Ordinal)
                || !string.Equals(ownership.CanonicalItemId, BeadId, StringComparison.Ordinal))
                return false;
        }
        return matches == 1;
    }

    internal static string? ActiveRuntimeIssue(ProbeObservation? observation)
    {
        if (observation == null || observation.Declaration == null) return "ACTIVE_DECLARATION_MISSING";
        ProbeDeclaration declaration = observation.Declaration;
        if (!declaration.DeclaredActive) return "ACTIVE_DECLARED_INACTIVE";
        if (!string.Equals(declaration.CanonicalItemId, BeadId, StringComparison.Ordinal)) return "ACTIVE_CANONICAL_ID_MISMATCH";
        if (declaration.OwnedScopes == null || declaration.OwnedScopes.Count != 1
            || !string.Equals(declaration.OwnedScopes[0], BeadScope, StringComparison.Ordinal)) return "ACTIVE_SCOPE_NOT_OWNED";
        if (!IsOwnedBy(observation)) return "ACTIVE_PUBLIC_OWNERSHIP_MISMATCH";
        int activeAttachments = 0;
        if (declaration.Attachments == null) return "ACTIVE_ATTACHMENT_COUNT_MISMATCH";
        foreach (ProbeAttachment attachment in declaration.Attachments)
        {
            if (attachment == null || !string.Equals(attachment.Scope, BeadScope, StringComparison.Ordinal))
                return "ACTIVE_ATTACHMENT_SCOPE_MISMATCH";
            if (string.Equals(attachment.State, "Effective", StringComparison.Ordinal))
            {
                if (!attachment.Present || !attachment.ContributionActive) return "ACTIVE_ATTACHMENT_FLAGS_MISMATCH";
                activeAttachments++;
            }
            else if (string.Equals(attachment.State, "Cleaned", StringComparison.Ordinal))
            {
                if (attachment.Present || attachment.ContributionActive) return "ACTIVE_HISTORICAL_ATTACHMENT_STILL_PRESENT";
            }
            else
            {
                return "ACTIVE_ATTACHMENT_STATE_MISMATCH";
            }
        }
        if (activeAttachments != 1) return "ACTIVE_ATTACHMENT_COUNT_MISMATCH";
        if (declaration.Rules == null || declaration.Rules.Count != 1) return "ACTIVE_RUNTIME_RULE_COUNT_MISMATCH";
        ProbeRule rule = declaration.Rules[0];
        if (rule == null) return "ACTIVE_RUNTIME_RULE_COUNT_MISMATCH";
        if (!string.Equals(rule.RuleKind, UnconditionalOnEquipStatRuleKind, StringComparison.Ordinal)) return "ACTIVE_RUNTIME_RULE_KIND_MISMATCH";
        if (!rule.EffectTypeSpecified || !string.Equals(rule.EffectType, "OnEquip", StringComparison.Ordinal)) return "ACTIVE_RUNTIME_EFFECT_TYPE_MISMATCH";
        if (!rule.UseHitAsBaseValueSpecified || rule.UseHitAsBaseValue) return "ACTIVE_RUNTIME_HIT_BASE_MISMATCH";
        if (!rule.EffectModeSpecified || !string.Equals(rule.EffectMode, "Bonus", StringComparison.Ordinal) || rule.EffectModeValue != 0) return "ACTIVE_RUNTIME_MODE_MISMATCH";
        if (!rule.StatTypeSpecified || !string.Equals(rule.StatType, "Strength", StringComparison.Ordinal)) return "ACTIVE_RUNTIME_STAT_MISMATCH";
        if (!rule.ValueTypeSpecified || !string.Equals(rule.ValueType, "Value", StringComparison.Ordinal)) return "ACTIVE_RUNTIME_VALUE_SOURCE_MISMATCH";
        if (!rule.ValueSpecified || !FloatMatches(rule.Value, StrengthDelta)) return "ACTIVE_RUNTIME_VALUE_MISMATCH";
        if (!rule.MultiplierSpecified || !FloatMatches(rule.Multiplier, 1f)) return "ACTIVE_RUNTIME_MULTIPLIER_MISMATCH";
        return null;
    }

    internal static string? BaselineRuntimeIssue(ProbeObservation? observation)
    {
        if (observation == null || observation.Declaration == null) return "BASELINE_DECLARATION_MISSING";
        ProbeDeclaration declaration = observation.Declaration;
        if (declaration.OwnedScopes != null && declaration.OwnedScopes.Count != 0) return "BASELINE_RUNTIME_OWNERSHIP_PRESENT";
        if (IsOwnedBy(observation)) return "BASELINE_RUNTIME_OWNERSHIP_PRESENT";
        if (observation.Ownership != null)
        {
            foreach (ProbeOwnership ownership in observation.Ownership)
                if (ownership != null && string.Equals(ownership.Scope, BeadScope, StringComparison.Ordinal))
                    return BeadIssueCodeNames.OwnershipConflict;
        }
        if (declaration.Attachments == null) return null;
        foreach (ProbeAttachment attachment in declaration.Attachments)
        {
            if (attachment == null) return "BASELINE_RUNTIME_ATTACHMENT_PRESENT";
            if (attachment.Present || attachment.ContributionActive) return "BASELINE_RUNTIME_ATTACHMENT_PRESENT";
            if (string.Equals(declaration.State, "Cleaned", StringComparison.Ordinal)
                && !string.Equals(attachment.State, "Cleaned", StringComparison.Ordinal))
                return "BASELINE_RUNTIME_ATTACHMENT_NOT_CLEANED";
        }
        return null;
    }

    internal static string? CleanupRuntimeIssue(ProbeObservation? observation)
    {
        if (observation == null || observation.Declaration == null) return "CLEANUP_DECLARATION_MISSING";
        ProbeDeclaration declaration = observation.Declaration;
        if (declaration.OwnedScopes != null && declaration.OwnedScopes.Count != 0) return "CLEANUP_RUNTIME_SCOPE_STILL_OWNED";
        if (observation.Ownership != null)
        {
            foreach (ProbeOwnership ownership in observation.Ownership)
            {
                if (ownership == null || !string.Equals(ownership.Scope, BeadScope, StringComparison.Ordinal)) continue;
                if (string.Equals(ownership.OwnerDeclarationId, declaration.DeclarationId, StringComparison.Ordinal)
                    && string.Equals(ownership.CanonicalItemId, BeadId, StringComparison.Ordinal))
                    return "CLEANUP_RUNTIME_OWNERSHIP_STILL_REPORTED";
                return "CLEANUP_RUNTIME_OWNERSHIP_CONFLICT";
            }
        }
        if (declaration.Attachments == null) return null;
        foreach (ProbeAttachment attachment in declaration.Attachments)
        {
            if (attachment == null) return "CLEANUP_RUNTIME_PHYSICAL_RESIDUAL";
            if (attachment.Present || attachment.ContributionActive) return "CLEANUP_RUNTIME_PHYSICAL_RESIDUAL";
            if (!string.Equals(attachment.State, "Cleaned", StringComparison.Ordinal)) return "CLEANUP_RUNTIME_ATTACHMENT_NOT_CLEANED";
        }
        return null;
    }

    internal static ProbeGate PrepareGate(AcceptancePhase phase, bool writeObligationPending)
    {
        if (writeObligationPending)
            return ProbeGate.Deny("CLEANUP_REQUIRED_BEFORE_REPREPARE", "An issued write or unconfirmed cleanup obligation must be discharged by explicit cleanup first; the current evidence and any failure are retained.");
        if (phase == AcceptancePhase.Idle || phase == AcceptancePhase.Prepared) return ProbeGate.Allow();
        if (phase == AcceptancePhase.PrepareIncomplete || phase == AcceptancePhase.PrepareFailed
            || phase == AcceptancePhase.ApplyIncomplete || phase == AcceptancePhase.ApplyFailed
            || phase == AcceptancePhase.CleanupIncomplete || phase == AcceptancePhase.CleanupFailedEvidence)
            return ProbeGate.Deny("CLEANUP_REQUIRED_BEFORE_REPREPARE", "A prior incomplete or failed observation requires explicit cleanup and fresh evidence; failure and evidence metadata are never cleared by preparation.");
        return ProbeGate.Deny("FRESH_SELECT_REQUIRED", "Preparation is allowed only in idle or prepared state. Select a fresh scenario to start new evidence; a completed, invalidated, or failed observation cannot be reused.");
    }

    internal static ProbeGate SelectGate(AcceptancePhase phase, bool writeObligationPending)
    {
        if (writeObligationPending)
            return ProbeGate.Deny("CLEANUP_REQUIRED_BEFORE_SELECT", "An issued write or unconfirmed cleanup obligation blocks selection of fresh evidence; explicitly cleanup first.");
        return ProbeGate.Allow();
    }

    internal static ProbeGate ApplyGate(AcceptancePhase phase, bool writeObligationPending, bool baselineCaptured)
    {
        if (writeObligationPending)
            return ProbeGate.Deny("CLEANUP_REQUIRED_BEFORE_APPLY", "An issued write or unconfirmed cleanup obligation blocks another apply; explicitly cleanup first.");
        if (phase != AcceptancePhase.Prepared || !baselineCaptured)
            return ProbeGate.Deny("PREPARE_REQUIRED", "Apply requires a prepared phase with a captured native baseline and no outstanding write obligation.");
        return ProbeGate.Allow();
    }

    internal static ProbeGate ProfileGate(AcceptancePhase phase, bool writeObligationPending, bool applyIssued)
    {
        if (writeObligationPending || applyIssued || (phase != AcceptancePhase.Idle && phase != AcceptancePhase.Prepared))
            return ProbeGate.Deny("PROFILE_LOCKED", "Profile metadata cannot change once preparation or apply has issued a public write or a cleanup obligation exists; select fresh evidence after confirmed cleanup.");
        return ProbeGate.Allow();
    }

    internal static bool CanReleaseWriteObligation(bool runtimeCleaned, string? runtimeResidual, bool baselineIsValid, bool nativeRestored)
    {
        if (!runtimeCleaned || runtimeResidual != null) return false;
        return !baselineIsValid || nativeRestored;
    }

    internal static bool CanRetryCleanupWithBlocker(string? blockerCode)
    {
        return string.Equals(blockerCode, "CLEANUP_REQUIRES_LOADED_GAME_SCENE", StringComparison.Ordinal)
            || string.Equals(blockerCode, "PUBLIC_OBSERVATION_UNAVAILABLE", StringComparison.Ordinal);
    }

    internal static string? PrepareFailureCode(string? runtimeState)
    {
        switch (runtimeState)
        {
            case "Rejected": return BeadIssueCodeNames.InvalidDeclaration;
            case "PartiallyEffective": return BeadIssueCodeNames.PartiallyAttached;
            case "AttachmentLost": return BeadIssueCodeNames.AttachmentLost;
            case "CleanupFailed": return BeadIssueCodeNames.CleanupFailed;
            default: return null;
        }
    }
}

/// <summary>
/// Pure monotonic bookkeeping shared by the runtime adapter and offline tests. Phase, obligation,
/// write-issue lock, first failure, first non-success cleanup history, and prepared lifecycle
/// context have one source of truth here. Only <see cref="FreshSelect"/> clears failure/history
/// and prepared context.
/// </summary>
internal sealed class AcceptanceState
{
    internal AcceptancePhase Phase { get; private set; } = AcceptancePhase.Idle;
    internal bool WriteObligationPending { get; private set; }
    internal bool ApplyIssued { get; private set; }
    internal bool MetadataFrozen { get; private set; }
    internal string FailureCode { get; private set; } = string.Empty;
    internal string FailureReason { get; private set; } = string.Empty;
    internal string FirstCleanupNonPassCode { get; private set; } = string.Empty;
    internal string FirstCleanupNonPassReason { get; private set; } = string.Empty;
    internal string PreparedScene { get; private set; } = string.Empty;
    internal int PreparedSceneEpoch { get; private set; }
    internal int PreparedSaveEpoch { get; private set; }

    internal void FreshSelect(AcceptanceEvidence? evidence)
    {
        Phase = AcceptancePhase.Idle;
        WriteObligationPending = false;
        ApplyIssued = false;
        MetadataFrozen = false;
        FailureCode = string.Empty;
        FailureReason = string.Empty;
        FirstCleanupNonPassCode = string.Empty;
        FirstCleanupNonPassReason = string.Empty;
        PreparedScene = string.Empty;
        PreparedSceneEpoch = 0;
        PreparedSaveEpoch = 0;
        if (evidence != null)
        {
            evidence.FailureCode = string.Empty;
            evidence.FailureReason = string.Empty;
            evidence.FirstCleanupNonPassCode = string.Empty;
            evidence.FirstCleanupNonPassReason = string.Empty;
        }
    }

    internal void SetPhase(AcceptancePhase phase)
    {
        Phase = phase;
    }

    internal void SetWriteObligationPending(bool pending)
    {
        WriteObligationPending = pending;
    }

    internal void SetApplyIssued(bool issued)
    {
        ApplyIssued = issued;
    }

    internal void SetMetadataFrozen(bool frozen)
    {
        MetadataFrozen = frozen;
    }

    internal void CapturePreparedContext(string? scene, int sceneEpoch, int saveEpoch)
    {
        PreparedScene = EvidenceText.Sanitize(scene, 80);
        PreparedSceneEpoch = sceneEpoch;
        PreparedSaveEpoch = saveEpoch;
    }

    internal void IssueWrite(AcceptancePhase phase)
    {
        Phase = phase;
        WriteObligationPending = true;
        ApplyIssued = true;
    }

    internal void DischargeWriteObligation()
    {
        WriteObligationPending = false;
    }

    internal bool BeginCleanup()
    {
        if (!WriteObligationPending) return false;
        Phase = AcceptancePhase.CleanupPending;
        return true;
    }

    internal bool ConfirmCleanup()
    {
        if (!WriteObligationPending) return false;
        WriteObligationPending = false;
        Phase = AcceptancePhase.Cleaned;
        return true;
    }

    internal bool RecordFailure(AcceptanceEvidence? evidence, string? code, string? reason)
    {
        if (FailureCode.Length != 0) return false;
        FailureCode = EvidenceText.Sanitize(code, 80);
        FailureReason = EvidenceText.Sanitize(reason, 420);
        if (evidence != null)
        {
            evidence.FailureCode = FailureCode;
            evidence.FailureReason = FailureReason;
        }
        return true;
    }

    internal bool RecordCleanupNonPass(AcceptanceEvidence? evidence, string? code, string? reason)
    {
        if (FirstCleanupNonPassCode.Length != 0) return false;
        FirstCleanupNonPassCode = EvidenceText.Sanitize(code, 80);
        FirstCleanupNonPassReason = EvidenceText.Sanitize(reason, 420);
        if (evidence != null)
        {
            evidence.FirstCleanupNonPassCode = FirstCleanupNonPassCode;
            evidence.FirstCleanupNonPassReason = FirstCleanupNonPassReason;
        }
        return true;
    }

    internal bool RecordCleanupFailure(AcceptanceEvidence? evidence, string? code, string? reason)
    {
        RecordCleanupNonPass(evidence, code, reason);
        return RecordFailure(evidence, code, reason);
    }

    internal void SyncEvidence(AcceptanceEvidence? evidence)
    {
        if (evidence == null) return;
        evidence.FailureCode = FailureCode;
        evidence.FailureReason = FailureReason;
        evidence.FirstCleanupNonPassCode = FirstCleanupNonPassCode;
        evidence.FirstCleanupNonPassReason = FirstCleanupNonPassReason;
    }
}

/// <summary>Pure copies of stable production bead issue-code strings used by the adapter.</summary>
internal static class BeadIssueCodeNames
{
    internal const string InvalidDeclaration = "BEAD_INVALID_DECLARATION";
    internal const string PartiallyAttached = "BEAD_PARTIALLY_ATTACHED";
    internal const string AttachmentLost = "BEAD_ATTACHMENT_LOST";
    internal const string CleanupFailed = "BEAD_CLEANUP_FAILED";
    internal const string OwnershipConflict = "BEAD_OWNERSHIP_CONFLICT";
}
