using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Blasphemous.Framework.Stats.StatsPatching.Beads;

/// <summary>
/// Pure bead policy and orchestration. It depends on no Unity type and mutates only through
/// <see cref="IBeadWorld"/>. A declaration is admitted atomically in memory before any physical call.
/// </summary>
internal sealed class BeadRuntime
{
    private readonly IBeadWorld _world;
    private readonly Dictionary<string, RuntimeDeclaration> _declarations =
        new Dictionary<string, RuntimeDeclaration>(StringComparer.Ordinal);
    private readonly List<string> _declarationOrder = new List<string>();
    private readonly Dictionary<string, string> _scopeOwners =
        new Dictionary<string, string>(StringComparer.Ordinal);
    private readonly List<BeadDiagnostic> _diagnostics = new List<BeadDiagnostic>();
    private readonly HashSet<string> _diagnosticKeys = new HashSet<string>(StringComparer.Ordinal);
    private readonly List<BeadReceipt> _receipts = new List<BeadReceipt>();
    private readonly HashSet<string> _receiptKeys = new HashSet<string>(StringComparer.Ordinal);
    private long _nextGeneration;
    private long _nextSequence;
    private long _observationSequence;

    internal BeadRuntime(IBeadWorld world)
    {
        if (world == null)
            throw new ArgumentNullException("world");
        _world = world;
    }

    /// <summary>
    /// Read-only dispatch hint for the session. It does not normalize ownership or mutate state.
    /// Canonical identity is still taken only from the observation returned during reconciliation.
    /// </summary>
    internal BeadTargetObservation InspectForClassification(string itemId)
    {
        try
        {
            return _world.ObserveTarget(itemId ?? string.Empty) ?? new BeadTargetObservation
            {
                Status = BeadTargetStatus.Missing,
                Message = "The world returned no target observation."
            };
        }
        catch (Exception exception)
        {
            return new BeadTargetObservation
            {
                Status = BeadTargetStatus.Missing,
                Message = exception.Message
            };
        }
    }

    /// <summary>
    /// Reconcile all declarations known to the session. Admission, conflict detection, and logical
    /// revocation are completed before this method asks the world to perform any physical operation.
    /// </summary>
    internal void Reconcile(IList<BeadDeclarationInput> inputs)
    {
        SynchronizeNativeCallFacts();
        ProcessCallbacks();

        List<NormalizedBeadDeclaration> normalizedInputs = new List<NormalizedBeadDeclaration>();
        HashSet<string> offered = new HashSet<string>(StringComparer.Ordinal);
        if (inputs != null)
        {
            foreach (BeadDeclarationInput input in inputs)
            {
                if (input == null || string.IsNullOrEmpty(input.DeclarationId))
                    continue;
                NormalizedBeadDeclaration normalized = BeadAuthoringNormalizer.Normalize(input);
                normalizedInputs.Add(normalized);
                offered.Add(normalized.DeclarationId);
            }
        }

        foreach (RuntimeDeclaration old in _declarations.Values)
        {
            if (!offered.Contains(old.DeclarationId))
            {
                // Registration removal is not a supported operation. If a caller nevertheless stops
                // offering a declaration, revoke it rather than silently retaining ownership.
                NormalizedBeadDeclaration absent = new NormalizedBeadDeclaration
                {
                    DeclarationId = old.DeclarationId,
                    SourcePatchName = old.SourcePatchName,
                    DeclaredItemId = old.DeclaredItemId,
                    Active = false
                };
                normalizedInputs.Add(absent);
            }
        }

        foreach (NormalizedBeadDeclaration normalized in normalizedInputs)
        {
            RuntimeDeclaration declaration;
            if (!_declarations.TryGetValue(normalized.DeclarationId, out declaration))
            {
                declaration = new RuntimeDeclaration
                {
                    DeclarationId = normalized.DeclarationId,
                    State = BeadLifecycleState.NotRequested
                };
                _declarations.Add(declaration.DeclarationId, declaration);
                _declarationOrder.Add(declaration.DeclarationId);
            }
            declaration.Normalized = normalized;
            declaration.SourcePatchName = normalized.SourcePatchName;
            declaration.DeclaredItemId = normalized.DeclaredItemId;
            declaration.RevocationRequested = false;
            declaration.NextAdmitted = false;
            declaration.NextDeferredConflict = false;
            declaration.NextAvailable = false;
            declaration.NextCanonicalId = null;
            declaration.NextTargetToken = null;
            declaration.NextOwnedScopes = new List<string>();
            declaration.TargetMessage = null;
            declaration.TargetNotBead = false;

            foreach (BeadNormalizationIssue issue in normalized.Issues)
            {
                AddDiagnostic(issue.Code, declaration.DeclarationId, declaration.CanonicalId, null, null,
                    "normalization", issue.Message);
            }
        }

        // Observe only declarations that could be admitted. This is read-only and happens before the
        // ownership decision, so the canonical id always comes from the live target.
        foreach (string id in _declarationOrder)
        {
            RuntimeDeclaration declaration = _declarations[id];
            if (!CanRequest(declaration))
                continue;
            try
            {
                BeadTargetObservation observation = _world.ObserveTarget(declaration.DeclaredItemId);
                if (observation != null && observation.Status == BeadTargetStatus.Bead
                    && !string.IsNullOrEmpty(observation.CanonicalId)
                    && !string.IsNullOrEmpty(observation.InstanceToken))
                {
                    declaration.NextAvailable = true;
                    declaration.NextCanonicalId = observation.CanonicalId;
                    declaration.NextTargetToken = observation.InstanceToken;
                    declaration.TargetMessage = observation.Message;
                }
                else
                {
                    declaration.TargetMessage = observation == null ? "The world returned no target observation."
                        : (observation.Message ?? "No live bead is available.");
                    declaration.TargetNotBead = observation != null && observation.Status == BeadTargetStatus.NonBead;
                    if (observation != null && observation.Status == BeadTargetStatus.Bead)
                    {
                        AddDiagnostic(BeadIssueCodes.InvalidWorldReceipt, id, declaration.CanonicalId, null, null,
                            "admission.observe", "A bead observation requires a canonical id and instance token.");
                    }
                }
            }
            catch (Exception exception)
            {
                declaration.TargetMessage = exception.Message;
                AddDiagnostic(BeadIssueCodes.WorldFailure, id, declaration.CanonicalId, null, null,
                    "admission.observe", exception.Message);
            }
        }

        // Build the next owner table atomically. Earlier active declarations keep priority. A losing
        // claim contributes no ownership at all, even if its other scopes are free.
        Dictionary<string, string> nextOwners = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string id in _declarationOrder)
        {
            RuntimeDeclaration declaration = _declarations[id];
            if (!CanRequest(declaration))
                continue;

            if (!declaration.NextAvailable)
            {
                if (declaration.OwnsClaims && declaration.OwnedScopes.Count > 0)
                {
                    if (declaration.TargetNotBead)
                    {
                        // The live target is now a different, unsupported family. Bead ownership cannot
                        // survive that identity change; old attachments remain cleanup obligations.
                        declaration.RevocationRequested = true;
                        AddDiagnostic(BeadIssueCodes.TargetNotBead, id, declaration.CanonicalId, null, null,
                            "admission", "The owned target is no longer a rosary bead; bead ownership was revoked.");
                        continue;
                    }
                    // An already admitted owner does not lose its claims merely because its target is
                    // temporarily unobservable. Its old cleanup obligations and ownership stay tracked.
                    bool retained = true;
                    foreach (string oldScope in declaration.OwnedScopes)
                    {
                        string owner;
                        if (nextOwners.TryGetValue(oldScope, out owner) && owner != id)
                            retained = false;
                    }
                    if (retained)
                    {
                        declaration.NextAdmitted = true;
                        declaration.NextCanonicalId = declaration.CanonicalId;
                        declaration.NextTargetToken = declaration.TargetToken;
                        foreach (string oldScope in declaration.OwnedScopes)
                        {
                            nextOwners[oldScope] = id;
                            declaration.NextOwnedScopes.Add(oldScope);
                        }
                    }
                    else
                    {
                        declaration.RevocationRequested = true;
                    }
                }
                AddDiagnostic(declaration.TargetNotBead ? BeadIssueCodes.TargetNotBead : BeadIssueCodes.TargetUnavailable,
                    id, declaration.CanonicalId, null, null, "admission",
                    declaration.NextAvailable ? "Retained existing ownership; target currently unavailable." : (declaration.TargetMessage ?? "No live bead is available."));
                continue;
            }

            // One live canonical bead has exactly one owner across every stat/rule it declares.
            // Individual rules still receive their own physical attachment records below.
            List<string> desiredScopes = new List<string> { ItemScope(declaration.NextCanonicalId) };

            bool conflict = false;
            foreach (string scope in desiredScopes)
            {
                string owner;
                if (nextOwners.TryGetValue(scope, out owner) && owner != id)
                {
                    conflict = true;
                    AddDiagnostic(BeadIssueCodes.OwnershipConflict, id, declaration.NextCanonicalId, scope, null,
                        "admission", "Scope is already owned by " + owner + "; this whole declaration is deferred.");
                }
            }

            if (conflict)
            {
                declaration.NextDeferredConflict = true;
                // Its previous claims are intentionally not retained: a declaration owns all its declared
                // scopes or none. Old physical work is revoked before new owners attach.
                if (declaration.OwnsClaims)
                    declaration.RevocationRequested = true;
                continue;
            }

            declaration.NextAdmitted = true;
            foreach (string scope in desiredScopes)
            {
                nextOwners[scope] = id;
                declaration.NextOwnedScopes.Add(scope);
            }
        }

        // Apply logical ownership changes before touching any physical state.
        foreach (string id in _declarationOrder)
        {
            RuntimeDeclaration declaration = _declarations[id];
            List<string> oldScopes = new List<string>(declaration.OwnedScopes);
            List<string> newScopes = declaration.NextAdmitted ? declaration.NextOwnedScopes : new List<string>();
            bool sameScopes = SetEquals(oldScopes, newScopes);
            bool sameCanonical = declaration.CanonicalId == null || declaration.NextCanonicalId == null
                || declaration.CanonicalId == declaration.NextCanonicalId;
            if (!sameScopes || !sameCanonical)
            {
                if (oldScopes.Count > 0 || declaration.OwnsClaims)
                {
                    ReleaseLogicalOwnership(declaration);
                    declaration.RevocationRequested = true;
                }
                declaration.OwnsClaims = newScopes.Count > 0;
                declaration.OwnedScopes = new List<string>(newScopes);
                // A later inactive/rejected/unavailable pass has no new observation. Keep the last
                // canonical identity so reports still identify the bead whose ownership or cleanup
                // was revoked; only a live bead observation may replace it.
                declaration.CanonicalId = declaration.NextCanonicalId ?? declaration.CanonicalId;
            }
            else
            {
                declaration.OwnsClaims = newScopes.Count > 0;
                declaration.OwnedScopes = new List<string>(newScopes);
            }

            if (declaration.NextCanonicalId != null)
                declaration.CanonicalId = declaration.NextCanonicalId;

            if (declaration.OwnsClaims && declaration.NextAvailable)
            {
                if (declaration.TargetToken != declaration.NextTargetToken)
                {
                    foreach (AttachmentRecord record in declaration.Attachments)
                    {
                        if (IsLiveOwned(record) && record.TargetToken != declaration.NextTargetToken)
                            MarkRevoke(record);
                    }
                    declaration.TargetToken = declaration.NextTargetToken;
                }
                MarkChangedRulesForReplacement(declaration);
            }
        }

        _scopeOwners.Clear();
        foreach (KeyValuePair<string, string> pair in nextOwners)
            _scopeOwners[pair.Key] = pair.Value;

        // Physical phase: cleanup first, then attach/reconcile still-owned rules. No rejected or
        // deferred declaration reaches these calls.
        foreach (string id in _declarationOrder)
            CleanupRevokedRecords(_declarations[id]);

        foreach (string id in _declarationOrder)
        {
            RuntimeDeclaration declaration = _declarations[id];
            if (declaration.OwnsClaims && declaration.NextAvailable)
                ReconcileOwnedAttachments(declaration);
            else
                ObserveLiveOwnedAttachments(declaration);
        }

        foreach (string id in _declarationOrder)
            FinalizeLifecycle(_declarations[id]);
    }

    private static bool CanRequest(RuntimeDeclaration declaration)
    {
        return declaration.Normalized != null
            && declaration.Normalized.Active
            && declaration.Normalized.IsValid
            && declaration.Normalized.Rules.Count > 0
            && !declaration.FacadeRevoked;
    }

    private static string ItemScope(string canonicalItemId)
    {
        return "bead:" + (canonicalItemId ?? string.Empty);
    }

    private void MarkChangedRulesForReplacement(RuntimeDeclaration declaration)
    {
        Dictionary<string, string> desired = DesiredRuleSignatures(declaration);
        foreach (AttachmentRecord record in declaration.Attachments)
        {
            if (!IsLiveOwned(record))
                continue;
            string signature;
            if (record.TargetToken != declaration.NextTargetToken
                || record.CanonicalItemId != declaration.NextCanonicalId
                || !desired.TryGetValue(record.RuleKey, out signature)
                || signature != record.RuleSignature)
            {
                MarkRevoke(record);
            }
        }
    }

    private static Dictionary<string, string> DesiredRuleSignatures(RuntimeDeclaration declaration)
    {
        Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int index = 0; index < declaration.Normalized.Rules.Count; index++)
            result["stat:" + index.ToString(CultureInfo.InvariantCulture)] = declaration.Normalized.Rules[index].Signature();
        return result;
    }

    private void ReconcileOwnedAttachments(RuntimeDeclaration declaration)
    {
        ObserveLiveOwnedAttachments(declaration);
        for (int index = 0; index < declaration.Normalized.Rules.Count; index++)
        {
            NormalizedBeadStatRule rule = declaration.Normalized.Rules[index];
            string ruleKey = "stat:" + index.ToString(CultureInfo.InvariantCulture);
            string signature = rule.Signature();
            AttachmentRecord existing = null;
            foreach (AttachmentRecord candidate in declaration.Attachments)
            {
                if (IsLiveOwned(candidate)
                    && candidate.RuleKey == ruleKey
                    && candidate.RuleSignature == signature
                    && candidate.TargetToken == declaration.NextTargetToken
                    && candidate.CanonicalItemId == declaration.NextCanonicalId)
                    existing = candidate;
            }
            if (existing != null)
                continue;
            string scope = ItemScope(declaration.NextCanonicalId);
            if (HasOutstandingCleanupForScope(scope))
            {
                // Never stack a replacement contribution on top of a generation whose physical
                // removal is still owed, even when a different declaration now owns the scope or the
                // target instance changed. The later reconciliation attaches after cleanup confirms.
                continue;
            }

            long generation = ++_nextGeneration;
            BeadStatAttachmentRequest request = new BeadStatAttachmentRequest
            {
                DeclarationId = declaration.DeclarationId,
                Generation = generation,
                CanonicalItemId = declaration.NextCanonicalId,
                TargetToken = declaration.NextTargetToken,
                Scope = scope,
                RuleKey = ruleKey,
                Rule = rule
            };

            BeadAttachReceipt receipt;
            try
            {
                receipt = _world.AttachStat(request);
            }
            catch (Exception exception)
            {
                AddDiagnostic(BeadIssueCodes.WorldFailure, declaration.DeclarationId, declaration.CanonicalId,
                    request.Scope, generation, "attach", exception.Message);
                AddReceipt(BeadReceiptKind.AttachFailed, BeadIssueCodes.AttachFailed, declaration, request.Scope,
                    generation, "attach", "Attach threw: " + exception.Message, generation.ToString(CultureInfo.InvariantCulture));
                AddDiagnostic(BeadIssueCodes.AttachFailed, declaration.DeclarationId, declaration.CanonicalId,
                    request.Scope, generation, "attach", "Attach threw before a receipt could be observed.");
                continue;
            }

            if (receipt == null)
            {
                AddDiagnostic(BeadIssueCodes.InvalidWorldReceipt, declaration.DeclarationId, declaration.CanonicalId,
                    request.Scope, generation, "attach", "The world returned no attach receipt.");
                AddDiagnostic(BeadIssueCodes.AttachFailed, declaration.DeclarationId, declaration.CanonicalId,
                    request.Scope, generation, "attach", "No attach receipt was observed.");
                AddReceipt(BeadReceiptKind.AttachFailed, BeadIssueCodes.AttachFailed, declaration, request.Scope,
                    generation, "attach", "No attach receipt was observed.", generation.ToString(CultureInfo.InvariantCulture));
                continue;
            }

            BeadAttachmentHandle handle = receipt.Handle;
            bool handleValid = HandleMatches(handle, request);
            if (!handleValid)
            {
                AddDiagnostic(BeadIssueCodes.InvalidWorldReceipt, declaration.DeclarationId, declaration.CanonicalId,
                    request.Scope, generation, "attach", "The attach receipt did not echo the request identity or token.");
                if (handle == null || string.IsNullOrEmpty(handle.Token))
                {
                    AddDiagnostic(BeadIssueCodes.AttachFailed, declaration.DeclarationId, declaration.CanonicalId,
                        request.Scope, generation, "attach", receipt.Message ?? "The attach failed without a physical handle.");
                    AddReceipt(BeadReceiptKind.AttachFailed, BeadIssueCodes.AttachFailed, declaration, request.Scope,
                        generation, "attach", receipt.Message ?? "Attach failed.", generation.ToString(CultureInfo.InvariantCulture));
                    continue;
                }
                // A handle proves that some physical resource may exist. Never discard that cleanup
                // obligation just because the receipt was malformed.
                handle = HandleFromRequest(request, handle.Token);
                AttachmentRecord malformed = NewRecord(handle, request.CanonicalItemId, request.TargetToken, request.RuleKey, signature);
                malformed.State = BeadLifecycleState.PartiallyEffective;
                malformed.Present = true;
                declaration.Attachments.Add(malformed);
                MarkRevoke(malformed);
                AddDiagnostic(BeadIssueCodes.PartiallyAttached, declaration.DeclarationId, declaration.CanonicalId,
                    request.Scope, generation, "attach", "A malformed receipt supplied a handle; cleanup remains owed.");
                AddReceipt(BeadReceiptKind.AttachPartiallyEffective, BeadIssueCodes.PartiallyAttached, declaration,
                    request.Scope, generation, "attach", receipt.Message ?? "Malformed partial receipt.", generation.ToString(CultureInfo.InvariantCulture));
                continue;
            }

            if (receipt.Status == BeadAttachStatus.Failed)
            {
                AddDiagnostic(BeadIssueCodes.AttachFailed, declaration.DeclarationId, declaration.CanonicalId,
                    request.Scope, generation, "attach", receipt.Message ?? "Attach failed.");
                AddReceipt(BeadReceiptKind.AttachFailed, BeadIssueCodes.AttachFailed, declaration, request.Scope,
                    generation, "attach", receipt.Message ?? "Attach failed.", generation.ToString(CultureInfo.InvariantCulture));
                if (handle != null)
                {
                    // The world said failed but still returned a handle; retain its cleanup duty.
                    AttachmentRecord failedWithHandle = NewRecord(handle, request.CanonicalItemId, request.TargetToken, request.RuleKey, signature);
                    failedWithHandle.State = BeadLifecycleState.PartiallyEffective;
                    failedWithHandle.Present = true;
                    declaration.Attachments.Add(failedWithHandle);
                    MarkRevoke(failedWithHandle);
                }
                continue;
            }

            if (receipt.Status != BeadAttachStatus.PendingActivation
                && receipt.Status != BeadAttachStatus.Effective
                && receipt.Status != BeadAttachStatus.Partial)
            {
                AddDiagnostic(BeadIssueCodes.InvalidWorldReceipt, declaration.DeclarationId, declaration.CanonicalId,
                    request.Scope, generation, "attach", "The attach receipt carried an unknown status.");
                if (handle != null)
                {
                    AttachmentRecord unknown = NewRecord(handle, request.CanonicalItemId, request.TargetToken, request.RuleKey, signature);
                    unknown.State = BeadLifecycleState.PartiallyEffective;
                    unknown.Present = true;
                    declaration.Attachments.Add(unknown);
                    MarkRevoke(unknown);
                }
                continue;
            }

            AttachmentRecord record = NewRecord(handle, request.CanonicalItemId, request.TargetToken, request.RuleKey, signature);
            record.Present = true;
            record.ContributionActive = receipt.Status == BeadAttachStatus.Effective;
            record.State = receipt.Status == BeadAttachStatus.Effective ? BeadLifecycleState.Effective
                : receipt.Status == BeadAttachStatus.Partial ? BeadLifecycleState.PartiallyEffective
                : BeadLifecycleState.AttachedPendingActivation;
            declaration.Attachments.Add(record);

            if (receipt.Status == BeadAttachStatus.Effective)
            {
                AddReceipt(BeadReceiptKind.AttachEffective, BeadReceiptCodes.AttachEffective, declaration, request.Scope,
                    generation, "attach", receipt.Message ?? "Attached and observed effective.", generation.ToString(CultureInfo.InvariantCulture));
            }
            else if (receipt.Status == BeadAttachStatus.Partial)
            {
                AddDiagnostic(BeadIssueCodes.PartiallyAttached, declaration.DeclarationId, declaration.CanonicalId,
                    request.Scope, generation, "attach", receipt.Message ?? "Partially attached; cleanup is owed.");
                AddReceipt(BeadReceiptKind.AttachPartiallyEffective, BeadIssueCodes.PartiallyAttached, declaration,
                    request.Scope, generation, "attach", receipt.Message ?? "Partially attached.", generation.ToString(CultureInfo.InvariantCulture));
            }
            else
            {
                AddReceipt(BeadReceiptKind.AttachPendingActivation, BeadReceiptCodes.AttachPendingActivation, declaration,
                    request.Scope, generation, "attach", receipt.Message ?? "Attached; native activation is pending.", generation.ToString(CultureInfo.InvariantCulture));
            }
        }

        // A partial native result may report that a usable contribution is already active. Refresh it
        // immediately, but never infer cleanup completion or native activation from request success.
        foreach (AttachmentRecord record in declaration.Attachments)
        {
            if (IsLiveOwned(record) && record.State == BeadLifecycleState.PartiallyEffective)
                ObserveOwnedAttachment(declaration, record, record.RuleKey);
        }
    }

    private static BeadAttachmentHandle HandleFromRequest(BeadStatAttachmentRequest request, string token)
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

    private static bool HandleMatches(BeadAttachmentHandle handle, BeadStatAttachmentRequest request)
    {
        return handle != null
            && !string.IsNullOrEmpty(handle.Token)
            && handle.DeclarationId == request.DeclarationId
            && handle.Generation == request.Generation
            && handle.CanonicalItemId == request.CanonicalItemId
            && handle.TargetToken == request.TargetToken
            && handle.Scope == request.Scope
            && handle.RuleKey == request.RuleKey;
    }

    private static AttachmentRecord NewRecord(BeadAttachmentHandle handle, string canonicalId, string targetToken,
        string ruleKey, string ruleSignature)
    {
        return new AttachmentRecord
        {
            Handle = handle,
            Generation = handle.Generation,
            Token = handle.Token,
            CanonicalItemId = canonicalId,
            TargetToken = targetToken,
            RuleKey = ruleKey,
            RuleSignature = ruleSignature,
            Scope = handle.Scope,
            State = BeadLifecycleState.NotRequested
        };
    }

    private void ObserveLiveOwnedAttachments(RuntimeDeclaration declaration)
    {
        foreach (AttachmentRecord record in declaration.Attachments)
        {
            if (IsLiveOwned(record))
                ObserveOwnedAttachment(declaration, record, record.RuleKey);
        }
    }

    private bool HasOutstandingCleanupForScope(string scope)
    {
        foreach (RuntimeDeclaration declaration in _declarations.Values)
        {
            foreach (AttachmentRecord record in declaration.Attachments)
            {
                if (record.Scope == scope
                    && (record.State == BeadLifecycleState.RevokePendingCleanup
                        || record.State == BeadLifecycleState.CleanupFailed))
                    return true;
            }
        }
        return false;
    }

    private void ObserveOwnedAttachment(RuntimeDeclaration declaration, AttachmentRecord record, string ruleKey)
    {
        BeadPhysicalObservation observation;
        try
        {
            observation = _world.ObserveAttachment(record.Handle);
        }
        catch (Exception exception)
        {
            AddDiagnostic(BeadIssueCodes.WorldFailure, declaration.DeclarationId, declaration.CanonicalId,
                record.Scope, record.Generation, "observe.attachment", exception.Message);
            return;
        }
        if (observation == null)
        {
            AddDiagnostic(BeadIssueCodes.InvalidWorldReceipt, declaration.DeclarationId, declaration.CanonicalId,
                record.Scope, record.Generation, "observe.attachment", "The world returned no physical observation.");
            return;
        }
        if (!observation.Present)
        {
            record.Present = false;
            record.ContributionActive = observation.ContributionActive;
            if (observation.ContributionActive)
            {
                // The object vanished outside runtime cleanup. A possible native residual is never
                // treated as complete cleanup: retain the handle as a failed cleanup obligation and
                // block any replacement on this scope while the world retries removal.
                record.State = BeadLifecycleState.CleanupFailed;
                record.CleanupRequested = false;
                string message = observation.Message ?? "The owned attachment disappeared while its contribution remained active.";
                AddDiagnostic(BeadIssueCodes.AttachmentLost, declaration.DeclarationId, declaration.CanonicalId,
                    record.Scope, record.Generation, "observe.attachment", message);
                AddDiagnostic(BeadIssueCodes.CleanupFailed, declaration.DeclarationId, declaration.CanonicalId,
                    record.Scope, record.Generation, "observe.attachment", message);
                AddReceipt(BeadReceiptKind.AttachmentLost, BeadIssueCodes.AttachmentLost, declaration, record.Scope,
                    record.Generation, "observe.attachment", message,
                    record.Generation.ToString(CultureInfo.InvariantCulture));
                return;
            }
            record.State = BeadLifecycleState.AttachmentLost;
            AddDiagnostic(BeadIssueCodes.AttachmentLost, declaration.DeclarationId, declaration.CanonicalId,
                record.Scope, record.Generation, "observe.attachment",
                observation.Message ?? "The owned attachment disappeared outside runtime cleanup.");
            AddReceipt(BeadReceiptKind.AttachmentLost, BeadIssueCodes.AttachmentLost, declaration, record.Scope,
                record.Generation, "observe.attachment", observation.Message ?? "Owned attachment lost.",
                record.Generation.ToString(CultureInfo.InvariantCulture));
            return;
        }

        BeadLifecycleState previous = record.State;
        record.Present = true;
        record.ContributionActive = observation.ContributionActive;
        if (observation.ContributionActive)
        {
            record.State = BeadLifecycleState.Effective;
            if (previous == BeadLifecycleState.PartiallyEffective)
            {
                AddReceipt(BeadReceiptKind.AttachEffective, BeadReceiptCodes.AttachEffective, declaration, record.Scope,
                    record.Generation, "observe.attachment", observation.Message ?? "Partial attachment became active.",
                    record.Generation.ToString(CultureInfo.InvariantCulture));
            }
        }
        else if (record.State == BeadLifecycleState.Effective)
        {
            record.State = BeadLifecycleState.AttachedPendingActivation;
        }
    }

    private void CleanupRevokedRecords(RuntimeDeclaration declaration)
    {
        foreach (AttachmentRecord record in declaration.Attachments)
        {
            if (record.State == BeadLifecycleState.RevokePendingCleanup && !record.CleanupRequested)
            {
                record.CleanupRequested = true;
                BeadCleanupReceipt receipt;
                try
                {
                    receipt = _world.Cleanup(record.Handle);
                }
                catch (Exception exception)
                {
                    ApplyCleanupWorldFailure(declaration, record, "cleanup", exception.Message);
                    continue;
                }
                ApplyCleanupReceipt(declaration, record, receipt, "cleanup", true);
            }
            else if (record.State == BeadLifecycleState.RevokePendingCleanup)
            {
                BeadCleanupReceipt receipt;
                try
                {
                    receipt = _world.ObserveCleanup(record.Handle);
                }
                catch (Exception exception)
                {
                    ApplyCleanupWorldFailure(declaration, record, "cleanup.observe", exception.Message);
                    continue;
                }
                ApplyCleanupReceipt(declaration, record, receipt, "cleanup.observe", false);
            }
            else if (record.State == BeadLifecycleState.CleanupFailed)
            {
                record.CleanupRequested = true;
                BeadCleanupReceipt receipt;
                try
                {
                    receipt = _world.Cleanup(record.Handle);
                }
                catch (Exception exception)
                {
                    ApplyCleanupWorldFailure(declaration, record, "cleanup.retry", exception.Message);
                    continue;
                }
                ApplyCleanupReceipt(declaration, record, receipt, "cleanup.retry", true);
            }
        }
    }

    private void ApplyCleanupWorldFailure(RuntimeDeclaration declaration, AttachmentRecord record, string phase, string message)
    {
        AddDiagnostic(BeadIssueCodes.WorldFailure, declaration.DeclarationId, declaration.CanonicalId,
            record.Scope, record.Generation, phase, message);
        record.State = BeadLifecycleState.CleanupFailed;
        AddDiagnostic(BeadIssueCodes.CleanupFailed, declaration.DeclarationId, declaration.CanonicalId,
            record.Scope, record.Generation, phase, message);
        AddReceipt(BeadReceiptKind.CleanupFailed, BeadIssueCodes.CleanupFailed, declaration, record.Scope,
            record.Generation, phase, message, record.Generation.ToString(CultureInfo.InvariantCulture));
    }

    private bool CleanupIdentityMatches(AttachmentRecord record, string declarationId, long generation, string token)
    {
        return record != null
            && record.Handle != null
            && record.Handle.Generation == generation
            && record.Handle.Token == token
            && record.Handle.DeclarationId == declarationId;
    }

    private void ApplyCleanupReceipt(RuntimeDeclaration declaration, AttachmentRecord record,
        BeadCleanupReceipt receipt, string phase, bool requestedNow)
    {
        if (receipt == null || !CleanupIdentityMatches(record, receipt.DeclarationId, receipt.Generation, receipt.Token))
        {
            AddDiagnostic(BeadIssueCodes.InvalidWorldReceipt, declaration.DeclarationId, declaration.CanonicalId,
                record.Scope, record.Generation, phase, "The cleanup receipt did not match the owned handle and generation.");
            if (requestedNow || record.State == BeadLifecycleState.CleanupFailed)
            {
                record.State = BeadLifecycleState.CleanupFailed;
                AddDiagnostic(BeadIssueCodes.CleanupFailed, declaration.DeclarationId, declaration.CanonicalId,
                    record.Scope, record.Generation, phase, "Cleanup not confirmed because the receipt was invalid.");
                AddReceipt(BeadReceiptKind.CleanupFailed, BeadIssueCodes.CleanupFailed, declaration, record.Scope,
                    record.Generation, phase, "Invalid cleanup receipt.", record.Generation.ToString(CultureInfo.InvariantCulture));
            }
            return;
        }

        if (receipt.Status == BeadCleanupStatus.Cleaned)
        {
            record.State = BeadLifecycleState.Cleaned;
            record.CleanupRequested = true;
            record.Present = false;
            record.ContributionActive = false;
            AddReceipt(BeadReceiptKind.Cleaned, BeadReceiptCodes.Cleaned, declaration, record.Scope,
                record.Generation, phase, receipt.Message ?? "Owned contribution and attachment confirmed removed.",
                record.Generation.ToString(CultureInfo.InvariantCulture));
        }
        else if (receipt.Status == BeadCleanupStatus.Pending)
        {
            record.State = BeadLifecycleState.RevokePendingCleanup;
            record.CleanupRequested = true;
            AddDiagnostic(BeadIssueCodes.CleanupPending, declaration.DeclarationId, declaration.CanonicalId,
                record.Scope, record.Generation, phase, receipt.Message ?? "Cleanup is pending physical confirmation.");
            AddReceipt(BeadReceiptKind.CleanupPending, BeadIssueCodes.CleanupPending, declaration, record.Scope,
                record.Generation, phase, receipt.Message ?? "Cleanup pending.", record.Generation.ToString(CultureInfo.InvariantCulture));
        }
        else
        {
            record.State = BeadLifecycleState.CleanupFailed;
            record.CleanupRequested = true;
            AddDiagnostic(BeadIssueCodes.CleanupFailed, declaration.DeclarationId, declaration.CanonicalId,
                record.Scope, record.Generation, phase, receipt.Message ?? "Cleanup failed; obligation retained.");
            AddReceipt(BeadReceiptKind.CleanupFailed, BeadIssueCodes.CleanupFailed, declaration, record.Scope,
                record.Generation, phase, receipt.Message ?? "Cleanup failed.", record.Generation.ToString(CultureInfo.InvariantCulture));
        }
    }

    /// <summary>
    /// Fold external native equip/unequip facts into the public observation without scheduling a
    /// recovery pass. These are physical observations only: a natural unequip of an owned rule makes
    /// it inactive/pending activation, and never invents attach or cleanup receipts.
    /// </summary>
    private void SynchronizeNativeCallFacts()
    {
        IList<BeadNativeCallFact> facts;
        try
        {
            facts = _world.DrainNativeCallFacts();
        }
        catch (Exception exception)
        {
            AddDiagnostic(BeadIssueCodes.WorldFailure, null, null, null, null, "native.callback", exception.Message);
            return;
        }
        if (facts == null)
            return;

        foreach (BeadNativeCallFact fact in facts)
        {
            if (fact == null || string.IsNullOrEmpty(fact.Token))
                continue;
            AttachmentRecord matched = null;
            RuntimeDeclaration matchedDeclaration = null;
            foreach (string id in _declarationOrder)
            {
                RuntimeDeclaration candidate = _declarations[id];
                foreach (AttachmentRecord record in candidate.Attachments)
                {
                    if (string.Equals(record.Token, fact.Token, StringComparison.Ordinal))
                    {
                        matched = record;
                        matchedDeclaration = candidate;
                        break;
                    }
                }
                if (matched != null)
                    break;
            }
            if (matched == null || matched.State == BeadLifecycleState.Cleaned)
                continue;

            matched.Present = true;
            matched.ContributionActive = fact.ContributionActive;
            if (!IsLiveOwned(matched))
                continue;
            if (fact.ContributionActive)
            {
                matched.State = BeadLifecycleState.Effective;
            }
            else
            {
                // The game itself removed an owned native contribution. It stayed attached and is
                // now waiting for another external equip; the runtime must not claim it cleaned.
                matched.State = BeadLifecycleState.AttachedPendingActivation;
            }
            // Keep the declaration aggregate truthful when Observation consumes a native fact
            // without a reconciliation pass (for example a game-driven natural unequip).
            FinalizeLifecycle(matchedDeclaration);
        }
    }

    /// <summary>
    /// Resolve already-requested cleanup whose world receipt was still pending. This is a read-only
    /// confirmation path: it never calls Cleanup, retries a failed request, attaches, or schedules
    /// work. The next reconciliation remains responsible for every new request or retry.
    /// </summary>
    private void SynchronizeRequestedCleanupObservations()
    {
        foreach (string id in _declarationOrder)
        {
            RuntimeDeclaration declaration = _declarations[id];
            bool observed = false;
            foreach (AttachmentRecord record in declaration.Attachments)
            {
                if (record.State != BeadLifecycleState.RevokePendingCleanup
                    || !record.CleanupRequested
                    || record.Handle == null)
                {
                    continue;
                }

                observed = true;
                BeadCleanupReceipt receipt;
                try
                {
                    receipt = _world.ObserveCleanup(record.Handle);
                }
                catch (Exception exception)
                {
                    ApplyCleanupWorldFailure(declaration, record, "cleanup.observe", exception.Message);
                    continue;
                }
                ApplyCleanupReceipt(declaration, record, receipt, "cleanup.observe", false);
            }
            if (observed)
                FinalizeLifecycle(declaration);
        }
    }

    private void ProcessCallbacks()
    {
        IList<BeadWorldCallback> callbacks;
        try
        {
            callbacks = _world.DrainCallbacks();
        }
        catch (Exception exception)
        {
            AddDiagnostic(BeadIssueCodes.WorldFailure, null, null, null, null, "callbacks", exception.Message);
            return;
        }
        if (callbacks == null)
            return;

        foreach (BeadWorldCallback callback in callbacks)
        {
            if (callback == null)
                continue;
            RuntimeDeclaration declaration;
            AttachmentRecord matched = null;
            if (!string.IsNullOrEmpty(callback.DeclarationId)
                && _declarations.TryGetValue(callback.DeclarationId, out declaration))
            {
                foreach (AttachmentRecord record in declaration.Attachments)
                {
                    if (CleanupIdentityMatches(record, callback.DeclarationId, callback.Generation, callback.Token))
                        matched = record;
                }
            }
            else
            {
                declaration = null;
            }

            bool validStatus = callback.Status == BeadCleanupStatus.Cleaned || callback.Status == BeadCleanupStatus.Failed;
            if (matched == null || !validStatus
                || (matched.State != BeadLifecycleState.RevokePendingCleanup && matched.State != BeadLifecycleState.CleanupFailed))
            {
                AddDiagnostic(BeadIssueCodes.StaleReceipt, callback.DeclarationId, declaration == null ? null : declaration.CanonicalId,
                    matched == null ? null : matched.Scope, callback.Generation, "callbacks",
                    callback.Message ?? "A callback did not identify an outstanding cleanup obligation.");
                AddReceipt(BeadReceiptKind.StaleIgnored, BeadIssueCodes.StaleReceipt, declaration, matched == null ? null : matched.Scope,
                    callback.Generation, "callbacks", callback.Message ?? "Stale or invalid callback ignored.",
                    callback.Generation.ToString(CultureInfo.InvariantCulture) + ":" + (callback.Token ?? string.Empty));
                continue;
            }

            BeadCleanupReceipt asReceipt = new BeadCleanupReceipt
            {
                DeclarationId = callback.DeclarationId,
                Generation = callback.Generation,
                Token = callback.Token,
                Status = callback.Status,
                Message = callback.Message
            };
            ApplyCleanupReceipt(declaration, matched, asReceipt, "callbacks", false);
        }
    }

    private static bool IsLiveOwned(AttachmentRecord record)
    {
        return record.State == BeadLifecycleState.Effective
            || record.State == BeadLifecycleState.AttachedPendingActivation
            || record.State == BeadLifecycleState.PartiallyEffective;
    }

    private static void MarkRevoke(AttachmentRecord record)
    {
        if (!IsLiveOwned(record))
            return;
        record.State = BeadLifecycleState.RevokePendingCleanup;
        record.CleanupRequested = false;
    }

    private void ReleaseLogicalOwnership(RuntimeDeclaration declaration)
    {
        declaration.OwnsClaims = false;
        declaration.OwnedScopes.Clear();
        foreach (AttachmentRecord record in declaration.Attachments)
            MarkRevoke(record);
    }

    private void FinalizeLifecycle(RuntimeDeclaration declaration)
    {
        bool cleanupFailed = false;
        bool cleanupPending = false;
        bool hasCleanedHistory = false;
        int effective = 0;
        int pendingActivation = 0;
        int partial = 0;
        foreach (AttachmentRecord record in declaration.Attachments)
        {
            if (record.State == BeadLifecycleState.CleanupFailed)
                cleanupFailed = true;
            else if (record.State == BeadLifecycleState.RevokePendingCleanup)
                cleanupPending = true;
            else if (record.State == BeadLifecycleState.Cleaned)
                hasCleanedHistory = true;
            else if (record.State == BeadLifecycleState.Effective)
                effective++;
            else if (record.State == BeadLifecycleState.AttachedPendingActivation)
                pendingActivation++;
            else if (record.State == BeadLifecycleState.PartiallyEffective)
                partial++;
        }

        if (cleanupFailed)
            declaration.State = BeadLifecycleState.CleanupFailed;
        else if (cleanupPending)
            declaration.State = BeadLifecycleState.RevokePendingCleanup;
        else if (!declaration.Normalized.Active || declaration.FacadeRevoked)
            declaration.State = hasCleanedHistory ? BeadLifecycleState.Cleaned : BeadLifecycleState.NotRequested;
        else if (!declaration.Normalized.IsValid)
            declaration.State = BeadLifecycleState.Rejected;
        else if (declaration.Normalized.Rules.Count == 0)
            declaration.State = BeadLifecycleState.NotRequested;
        else if (declaration.OwnsClaims)
        {
            int accounted = effective + pendingActivation + partial;
            if (accounted == 0)
                declaration.State = BeadLifecycleState.OwnedNotAttached;
            else if (partial > 0 || (effective > 0 && pendingActivation > 0)
                || accounted < declaration.Normalized.Rules.Count)
                declaration.State = BeadLifecycleState.PartiallyEffective;
            else if (pendingActivation > 0)
                declaration.State = BeadLifecycleState.AttachedPendingActivation;
            else
                declaration.State = BeadLifecycleState.Effective;
        }
        else if (declaration.NextDeferredConflict)
            declaration.State = BeadLifecycleState.Deferred;
        else if (!declaration.NextAvailable)
            declaration.State = BeadLifecycleState.Unavailable;
        else if (declaration.RevocationRequested || hasCleanedHistory)
            declaration.State = BeadLifecycleState.Cleaned;
        else
            declaration.State = BeadLifecycleState.NotRequested;
    }

    /// <summary>
    /// Facade revert: logical ownership is removed immediately. Physical cleanup is requested only
    /// when <paramref name="cleanupAllowed"/> reports a loaded-game safe boundary; otherwise cleanup
    /// stays an explicit pending obligation with truthful diagnostics and no world calls.
    /// </summary>
    internal void RequestRevoke(IEnumerable<string> declarationIds, bool cleanupAllowed)
    {
        if (cleanupAllowed)
        {
            SynchronizeNativeCallFacts();
            ProcessCallbacks();
        }
        HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in declarationIds)
        {
            if (id == null || !seen.Add(id))
                continue;
            RuntimeDeclaration declaration;
            if (!_declarations.TryGetValue(id, out declaration))
                continue;
            // A facade revert is an explicit per-entry revocation command. Keep it effective
            // across ordinary active-pass reconciliation until an explicit apply or activation
            // requests the entry again.
            declaration.FacadeRevoked = true;
            bool owned = declaration.OwnsClaims;
            List<AttachmentRecord> revoked = new List<AttachmentRecord>();
            if (owned)
            {
                foreach (AttachmentRecord record in declaration.Attachments)
                {
                    if (IsLiveOwned(record))
                        revoked.Add(record);
                }
                foreach (string scope in declaration.OwnedScopes)
                {
                    string owner;
                    if (_scopeOwners.TryGetValue(scope, out owner) && owner == id)
                        _scopeOwners.Remove(scope);
                }
                ReleaseLogicalOwnership(declaration);
                declaration.RevocationRequested = true;
            }
            if (cleanupAllowed)
            {
                CleanupRevokedRecords(declaration);
            }
            else
            {
                RecordDeferredCleanup(declaration, revoked, "facade.revert",
                    "Facade revert revoked logical ownership immediately; physical cleanup is deferred until a loaded-game safe boundary.");
            }
            FinalizeLifecycle(declaration);
        }
    }

    private void RecordDeferredCleanup(RuntimeDeclaration declaration, List<AttachmentRecord> revoked,
        string phase, string message)
    {
        foreach (AttachmentRecord record in revoked)
        {
            // No world call is made here. The diagnostic and receipt record the immediate logical
            // decision and the still-unconfirmed physical obligation; they never assert cleanup.
            AddDiagnostic(BeadIssueCodes.CleanupPending, declaration.DeclarationId, declaration.CanonicalId,
                record.Scope, record.Generation, phase, message);
            AddReceipt(BeadReceiptKind.CleanupPending, BeadIssueCodes.CleanupPending, declaration, record.Scope,
                record.Generation, phase, message, record.Generation.ToString(CultureInfo.InvariantCulture));
        }
    }

    /// <summary>
    /// Explicit facade apply/activation request: allow reconciliation to claim this declaration
    /// again after a previous facade revert. Ownership is still decided by the normal owner table.
    /// </summary>
    internal bool ClearFacadeRevocation(IEnumerable<string> declarationIds)
    {
        bool changed = false;
        foreach (string id in declarationIds)
        {
            RuntimeDeclaration declaration;
            if (id != null && _declarations.TryGetValue(id, out declaration) && declaration.FacadeRevoked)
            {
                declaration.FacadeRevoked = false;
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>
    /// Session deactivation while no game scene is loaded: revoke logical ownership and decisions
    /// immediately, but defer every world call (including cleanup requests) to the next safe pass.
    /// </summary>
    internal void RevokeDeclaredInactive(IEnumerable<string> declarationIds)
    {
        HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in declarationIds)
        {
            if (id == null || !seen.Add(id))
                continue;
            RuntimeDeclaration declaration;
            if (!_declarations.TryGetValue(id, out declaration))
                continue;
            if (declaration.Normalized != null)
                declaration.Normalized.Active = false;
            List<AttachmentRecord> revoked = new List<AttachmentRecord>();
            if (declaration.OwnsClaims)
            {
                foreach (AttachmentRecord record in declaration.Attachments)
                {
                    if (IsLiveOwned(record))
                        revoked.Add(record);
                }
                foreach (string scope in declaration.OwnedScopes)
                {
                    string owner;
                    if (_scopeOwners.TryGetValue(scope, out owner) && owner == id)
                        _scopeOwners.Remove(scope);
                }
                ReleaseLogicalOwnership(declaration);
                declaration.RevocationRequested = true;
                RecordDeferredCleanup(declaration, revoked, "deactivation",
                    "Logical ownership revoked immediately; physical cleanup is deferred to the next safe game boundary.");
            }
            FinalizeLifecycle(declaration);
        }
    }

    internal bool IsDeclaredActive(string declarationId)
    {
        RuntimeDeclaration declaration;
        return _declarations.TryGetValue(declarationId, out declaration) && declaration.Normalized.Active;
    }

    internal bool HasLiveOwnershipOrObligation(IEnumerable<string> declarationIds)
    {
        foreach (string id in declarationIds)
        {
            RuntimeDeclaration declaration;
            if (!_declarations.TryGetValue(id, out declaration))
                continue;
            if (declaration.OwnsClaims)
                return true;
            foreach (AttachmentRecord record in declaration.Attachments)
            {
                if (record.State == BeadLifecycleState.RevokePendingCleanup || record.State == BeadLifecycleState.CleanupFailed)
                    return true;
            }
        }
        return false;
    }

    internal void ReportFacadeRejected(string operation, string declaredItemId, string code, string message)
    {
        AddDiagnostic(code, null, declaredItemId, null, null, "facade." + operation, message);
    }

    private static bool SetEquals(List<string> left, List<string> right)
    {
        if (left.Count != right.Count)
            return false;
        foreach (string item in left)
        {
            if (!right.Contains(item))
                return false;
        }
        return true;
    }

    private void AddDiagnostic(string code, string declarationId, string canonicalId, string scope,
        long? generation, string phase, string message)
    {
        string key = string.Join("|", new[]
        {
            code ?? string.Empty, declarationId ?? string.Empty, canonicalId ?? string.Empty,
            scope ?? string.Empty, generation.HasValue ? generation.Value.ToString(CultureInfo.InvariantCulture) : "-",
            phase ?? string.Empty, message ?? string.Empty
        });
        if (!_diagnosticKeys.Add(key))
            return;
        _diagnostics.Add(new BeadDiagnostic(++_nextSequence, code, declarationId, canonicalId, scope,
            generation, phase, message));
    }

    private void AddReceipt(BeadReceiptKind kind, string code, RuntimeDeclaration declaration, string scope,
        long? generation, string phase, string message, string detail)
    {
        string declarationId = declaration == null ? null : declaration.DeclarationId;
        string key = string.Join("|", new[]
        {
            kind.ToString(), code ?? string.Empty, declarationId ?? string.Empty, scope ?? string.Empty,
            generation.HasValue ? generation.Value.ToString(CultureInfo.InvariantCulture) : "-",
            detail ?? string.Empty
        });
        if (!_receiptKeys.Add(key))
            return;
        _receipts.Add(new BeadReceipt(++_nextSequence, kind, code, declarationId,
            declaration == null ? null : declaration.CanonicalId, scope, generation, phase, message));
    }

    /// <summary>Capture a deep-enough immutable snapshot; no internal list or mutable record escapes.</summary>
    internal BeadRuntimeObservation Observation
    {
        get
        {
            SynchronizeNativeCallFacts();
            SynchronizeRequestedCleanupObservations();
            List<BeadDeclarationObservation> declarations = new List<BeadDeclarationObservation>();
            foreach (string id in _declarationOrder)
            {
                RuntimeDeclaration declaration = _declarations[id];
                List<string> scopes = new List<string>(declaration.OwnedScopes);
                scopes.Sort(StringComparer.Ordinal);
                List<BeadStatRuleObservation> rules = new List<BeadStatRuleObservation>();
                if (declaration.Normalized != null)
                {
                    foreach (NormalizedBeadStatRule rule in declaration.Normalized.Rules)
                        rules.Add(rule.ToObservation());
                }
                List<BeadAttachmentObservation> attachments = new List<BeadAttachmentObservation>();
                foreach (AttachmentRecord record in declaration.Attachments)
                {
                    attachments.Add(new BeadAttachmentObservation(
                        record.Token, record.Generation, record.Scope, record.RuleKey, record.TargetToken,
                        record.State, record.Present, record.ContributionActive));
                }
                declarations.Add(new BeadDeclarationObservation(
                    declaration.DeclarationId, declaration.SourcePatchName, declaration.DeclaredItemId,
                    declaration.CanonicalId, declaration.Normalized != null && declaration.Normalized.Active,
                    declaration.State, scopes, rules, attachments));
            }

            List<BeadOwnershipObservation> ownership = new List<BeadOwnershipObservation>();
            List<string> ownerScopes = new List<string>(_scopeOwners.Keys);
            ownerScopes.Sort(StringComparer.Ordinal);
            foreach (string scope in ownerScopes)
            {
                string ownerId = _scopeOwners[scope];
                RuntimeDeclaration owner = _declarations[ownerId];
                ownership.Add(new BeadOwnershipObservation(scope, ownerId, owner.CanonicalId));
            }

            return new BeadRuntimeObservation(++_observationSequence,
                declarations, ownership, new List<BeadDiagnostic>(_diagnostics), new List<BeadReceipt>(_receipts));
        }
    }

    private sealed class RuntimeDeclaration
    {
        internal string DeclarationId;
        internal string SourcePatchName;
        internal string DeclaredItemId;
        internal NormalizedBeadDeclaration Normalized;
        internal string CanonicalId;
        internal string TargetToken;
        internal string TargetMessage;
        internal bool TargetNotBead;
        internal bool NextAvailable;
        internal bool NextDeferredConflict;
        internal bool NextAdmitted;
        internal string NextCanonicalId;
        internal string NextTargetToken;
        internal bool FacadeRevoked;
        internal List<string> NextOwnedScopes = new List<string>();
        internal bool OwnsClaims;
        internal bool RevocationRequested;
        internal List<string> OwnedScopes = new List<string>();
        internal List<AttachmentRecord> Attachments = new List<AttachmentRecord>();
        internal BeadLifecycleState State;
    }

    private sealed class AttachmentRecord
    {
        internal BeadAttachmentHandle Handle;
        internal string Token;
        internal long Generation;
        internal string CanonicalItemId;
        internal string TargetToken;
        internal string Scope;
        internal string RuleKey;
        internal string RuleSignature;
        internal BeadLifecycleState State;
        internal bool CleanupRequested;
        internal bool Present;
        internal bool ContributionActive;
    }
}
