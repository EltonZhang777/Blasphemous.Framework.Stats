using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats;

/// <summary>
/// The single owner of Prayer runtime state that lives outside item components.
/// </summary>
/// <remarks>
/// The port publishes active overrides per native Prayer id and captures owned live state before
/// its first write. PR04 publishes only its equipped-sword Life-drain coefficient; the native
/// Harmony adapter enters a transient read scope that writes the override into the native field
/// for the synchronous native formula and restores the captured original before returning.
/// Revert removes the published override before restoring the field, so subsequent reads are
/// behavior-neutral. If a target or controller is destroyed, replaced, or unreachable the port
/// reports a runtime-pending diagnostic instead of claiming an exact restoration.
/// </remarks>
internal sealed class PrayerRuntimeStatePort
{
    private readonly IPrayerRuntimeHost _host;
    private readonly Dictionary<string, Binding> _bindings =
        new Dictionary<string, Binding>(StringComparer.Ordinal);
    private readonly Stack<Binding> _readScopes = new Stack<Binding>();
    private readonly List<string> _pendingRestorations = new List<string>();

    /// <summary>
    /// The port owned by the running mod.
    /// </summary>
    internal static PrayerRuntimeStatePort Instance { get; } =
        new PrayerRuntimeStatePort(UnityPrayerRuntimeHost.Instance);

    internal PrayerRuntimeStatePort(IPrayerRuntimeHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <summary>
    /// Number of lost-owner or unreachable-owner restorations left runtime-pending.
    /// </summary>
    internal int PendingRestorationCount => _pendingRestorations.Count;

    /// <summary>
    /// Whether any runtime restoration could not be verified and stays pending.
    /// </summary>
    internal bool HasPendingRestoration => _pendingRestorations.Count > 0;

    /// <summary>
    /// The Prayer identities and states whose restoration is still runtime-pending.
    /// </summary>
    internal IEnumerable<string> PendingRestorations => _pendingRestorations;

    /// <summary>
    /// The currently published PR04 equipped-sword Life-drain override, or <c>null</c> when no
    /// active PR04 patch owns one.
    /// </summary>
    internal float? PR04EquippedSwordLifeDrainOverride
    {
        get
        {
            return _bindings.TryGetValue(PrayerRuntimeGates.PR04Id, out Binding binding)
                ? binding.PR04EquippedSwordLifeDrainOverride
                : null;
        }
    }

    /// <summary>
    /// Queries the active PR04 override through the pure gate.
    /// </summary>
    internal bool TryGetPR04EquippedSwordLifeDrain(out float coefficient)
    {
        coefficient = 0f;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR04Id, out Binding binding))
            return false;

        return PrayerRuntimeGates.TryResolvePR04EquippedSwordDrain(
            binding.PR04EquippedSwordLifeDrainOverride,
            out coefficient);
    }

    /// <summary>
    /// Validates, captures and publishes the runtime tuning requested by an applied item patch.
    /// Repeating the same owner, live target and value is idempotent. A recreated target resets
    /// stale ownership and captures the new target rather than restoring the old one.
    /// </summary>
    internal PrayerRuntimeApplyResult Acquire(
        object owner,
        object target,
        string configuredItemId,
        PrayerRuntimeTuning tuning)
    {
        if (owner == null)
            throw new ArgumentNullException(nameof(owner));
        if (target == null)
            throw new ArgumentNullException(nameof(target));
        if (tuning == null)
            return PrayerRuntimeApplyResult.None;

        string nativeId = _host.GetNativePrayerId(target);
        if (string.IsNullOrEmpty(nativeId))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on inventory item `{configuredItemId}`: " +
                "runtime tuning is valid only on a native Prayer.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.HasUnrecognizedMembers)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: unsupported runtime tuning " +
                $"section(s) `{tuning.DescribeUnrecognizedMembers()}`; only typed " +
                "Prayer-owned sections are accepted and unknown sections are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr04 != null
            && !string.Equals(nativeId, PrayerRuntimeGates.PR04Id, StringComparison.Ordinal))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: it declares the PR04 " +
                $"{PrayerRuntimeGates.PR04DrainState} tuning owned only by native Prayer " +
                $"`{PrayerRuntimeGates.PR04Id}`; native Prayer ids are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr04 != null && tuning.pr04.HasUnrecognizedMembers)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: unsupported PR04 runtime " +
                $"tuning field(s) `{tuning.pr04.DescribeUnrecognizedMembers()}`; only typed " +
                "PR04-owned fields are accepted and unknown fields are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr04 == null
            || !tuning.pr04.equippedSwordLifeDrainCoefficient.HasValue)
        {
            return PrayerRuntimeApplyResult.None;
        }

        float coefficient = tuning.pr04.equippedSwordLifeDrainCoefficient.Value;
        if (!PrayerRuntimeGates.IsValidPR04EquippedSwordDrain(coefficient))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                $"{PrayerRuntimeGates.PR04DrainState} " +
                $"`{PrayerRuntimeGates.FormatCoefficient(coefficient)}` " +
                "must be a finite, non-negative number.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (_bindings.TryGetValue(nativeId, out Binding existing))
        {
            if (!ReferenceEquals(existing.Owner, owner))
            {
                Reject(
                    $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                    $"{PrayerRuntimeGates.PR04DrainState} is already owned by another active patch; " +
                    "the existing override stays published.");
                return PrayerRuntimeApplyResult.RejectedResult;
            }

            if (ReferenceEquals(existing.ItemTarget, target))
            {
                if (!_host.IsTargetAlive(target))
                {
                    ForgetForRecreatedTarget(existing);
                    string lostDiagnostic =
                        $"Prayer runtime state for `{nativeId}` ({PrayerRuntimeGates.PR04DrainState}) " +
                        "could not be kept active: the patched Prayer target is destroyed or " +
                        "replaced; runtime result is pending.";
                    RecordPending(nativeId, lostDiagnostic);
                    return PrayerRuntimeApplyResult.RuntimePendingResult;
                }

                if (existing.PR04EquippedSwordLifeDrainOverride == coefficient)
                    return PrayerRuntimeApplyResult.AlreadyAppliedResult;

                existing.PR04EquippedSwordLifeDrainOverride = coefficient;
                return PrayerRuntimeApplyResult.PublishedResult;
            }

            ForgetForRecreatedTarget(existing);
        }

        if (!_host.IsTargetAlive(target))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: the Prayer target is " +
                "destroyed or unreachable.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        object controller = _host.ResolveEquippedSwordController();
        if (controller == null || !_host.IsControllerAlive(controller))
        {
            RecordPending(
                nativeId,
                $"Prayer runtime state for `{nativeId}` ({PrayerRuntimeGates.PR04DrainState}) " +
                "is runtime-pending: the live equipped-sword controller is destroyed, replaced, " +
                "or unreachable before its original value could be captured.");
            return PrayerRuntimeApplyResult.RuntimePendingResult;
        }

        float original = _host.ReadEquippedSwordLifeDrain(controller);
        _bindings[nativeId] = new Binding(
            owner,
            nativeId,
            target,
            controller,
            original,
            coefficient);
        return PrayerRuntimeApplyResult.PublishedResult;
    }

    /// <summary>
    /// Removes this owner's stale ownership when its item target was recreated. The old target
    /// is not restored; the new apply captures the new target. A lost previous controller is
    /// diagnosed rather than treated as restored.
    /// </summary>
    internal void ForgetForRecreatedTarget(object owner)
    {
        Binding binding = FindByOwner(owner);
        if (binding == null)
            return;

        ForgetForRecreatedTarget(binding);
    }

    /// <summary>
    /// Stops publishing this owner's override, then restores the captured live field on the
    /// native main thread. A destroyed, replaced, or unreachable target or controller produces a
    /// concrete runtime-pending diagnostic instead of a fabricated restoration.
    /// </summary>
    internal PrayerRuntimeReleaseResult Release(object owner, bool targetReachable = true)
    {
        Binding binding = FindByOwner(owner);
        if (binding == null)
            return PrayerRuntimeReleaseResult.NotHeldResult;

        // Remove the published override before touching the field: future reads must stop
        // through the gate first, even if the native field still holds a transient value.
        _bindings.Remove(binding.NativePrayerId);
        binding.ScopeDepth = 0;

        bool targetLive = targetReachable && _host.IsTargetAlive(binding.ItemTarget);
        bool controllerLive = _host.IsControllerAlive(binding.Controller);
        if (!controllerLive)
        {
            string diagnostic =
                $"Prayer runtime state for `{binding.NativePrayerId}` " +
                $"({PrayerRuntimeGates.PR04DrainState}) could not be restored: the live " +
                "equipped-sword controller is destroyed, replaced, or unreachable; " +
                "runtime result is pending.";
            RecordPending(binding.NativePrayerId, diagnostic);
            return PrayerRuntimeReleaseResult.PendingResult(diagnostic);
        }

        _host.WriteEquippedSwordLifeDrain(
            binding.Controller,
            binding.OriginalPR04EquippedSwordLifeDrain);

        if (!targetLive)
        {
            string diagnostic =
                $"Prayer runtime state for `{binding.NativePrayerId}` " +
                $"({PrayerRuntimeGates.PR04DrainState}) could not be fully restored: the " +
                "patched Prayer target is destroyed or replaced; the live field was restored " +
                "to " +
                PrayerRuntimeGates.FormatCoefficient(
                    binding.OriginalPR04EquippedSwordLifeDrain) +
                ", but runtime result is pending.";
            RecordPending(binding.NativePrayerId, diagnostic);
            return PrayerRuntimeReleaseResult.PendingResult(diagnostic);
        }

        return PrayerRuntimeReleaseResult.RestoredResult;
    }

    /// <summary>
    /// Begins a transient PR04 equipped-sword native read. Returns <c>true</c> when the original
    /// native field was temporarily overridden for this synchronous native branch; the caller
    /// must pair a successful call with <see cref="EndPR04EquippedSwordDrainRead"/>.
    /// </summary>
    internal bool TryBeginPR04EquippedSwordDrainRead()
    {
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR04Id, out Binding binding))
            return false;
        if (!PrayerRuntimeGates.TryResolvePR04EquippedSwordDrain(
                binding.PR04EquippedSwordLifeDrainOverride,
                out float coefficient))
        {
            return false;
        }

        bool targetLive = _host.IsTargetAlive(binding.ItemTarget);
        bool controllerLive = _host.IsControllerAlive(binding.Controller);
        if (!targetLive || !controllerLive)
        {
            _bindings.Remove(binding.NativePrayerId);
            binding.ScopeDepth = 0;
            string reason = !targetLive
                ? "the patched Prayer target is destroyed or replaced"
                : "the live equipped-sword controller is destroyed, replaced, or unreachable";
            RecordPending(
                binding.NativePrayerId,
                $"Prayer runtime state for `{binding.NativePrayerId}` " +
                $"({PrayerRuntimeGates.PR04DrainState}) could not be applied: {reason}; " +
                "runtime result is pending.");
            return false;
        }

        if (binding.ScopeDepth == 0)
        {
            _host.WriteEquippedSwordLifeDrain(binding.Controller, coefficient);
        }
        binding.ScopeDepth++;
        _readScopes.Push(binding);
        return true;
    }

    /// <summary>
    /// Ends the transient PR04 equipped-sword native read and restores the captured original
    /// field before any other consumer can observe the override.
    /// </summary>
    internal void EndPR04EquippedSwordDrainRead()
    {
        if (_readScopes.Count == 0)
            return;

        Binding binding = _readScopes.Pop();
        if (binding.ScopeDepth > 0)
            binding.ScopeDepth--;
        if (binding.ScopeDepth > 0)
            return;

        if (!_bindings.TryGetValue(binding.NativePrayerId, out Binding current)
            || !ReferenceEquals(current, binding))
        {
            // Release already removed the override and restored the field.
            return;
        }

        if (!_host.IsControllerAlive(binding.Controller))
        {
            _bindings.Remove(binding.NativePrayerId);
            RecordPending(
                binding.NativePrayerId,
                $"Prayer runtime state for `{binding.NativePrayerId}` " +
                $"({PrayerRuntimeGates.PR04DrainState}) could not be restored after the " +
                "native read: the live equipped-sword controller is destroyed, replaced, or " +
                "unreachable; runtime result is pending.");
            return;
        }

        _host.WriteEquippedSwordLifeDrain(
            binding.Controller,
            binding.OriginalPR04EquippedSwordLifeDrain);
    }

    private void ForgetForRecreatedTarget(Binding binding)
    {
        _bindings.Remove(binding.NativePrayerId);
        bool hadOpenReadScope = binding.ScopeDepth > 0;
        binding.ScopeDepth = 0;

        if (hadOpenReadScope && _host.IsControllerAlive(binding.Controller))
        {
            _host.WriteEquippedSwordLifeDrain(
                binding.Controller,
                binding.OriginalPR04EquippedSwordLifeDrain);
        }

        if (!_host.IsControllerAlive(binding.Controller))
        {
            RecordPending(
                binding.NativePrayerId,
                $"Prayer runtime state for `{binding.NativePrayerId}` " +
                $"({PrayerRuntimeGates.PR04DrainState}) could not be carried to a recreated " +
                "Prayer target: the previous equipped-sword controller is destroyed, replaced, " +
                "or unreachable; runtime result is pending.");
        }
    }

    private Binding FindByOwner(object owner)
    {
        if (owner == null)
            return null;

        foreach (KeyValuePair<string, Binding> pair in _bindings)
        {
            if (ReferenceEquals(pair.Value.Owner, owner))
                return pair.Value;
        }
        return null;
    }

    private void Reject(string diagnostic)
    {
        _host.ReportDiagnostic(diagnostic);
    }

    private void RecordPending(string prayerId, string diagnostic)
    {
        _pendingRestorations.Add($"{prayerId}: {PrayerRuntimeGates.PR04DrainState}");
        _host.ReportDiagnostic(diagnostic);
    }

    private sealed class Binding
    {
        internal Binding(
            object owner,
            string nativePrayerId,
            object itemTarget,
            object controller,
            float originalPR04EquippedSwordLifeDrain,
            float pr04EquippedSwordLifeDrainOverride)
        {
            Owner = owner;
            NativePrayerId = nativePrayerId;
            ItemTarget = itemTarget;
            Controller = controller;
            OriginalPR04EquippedSwordLifeDrain = originalPR04EquippedSwordLifeDrain;
            PR04EquippedSwordLifeDrainOverride = pr04EquippedSwordLifeDrainOverride;
        }

        internal object Owner { get; }
        internal string NativePrayerId { get; }
        internal object ItemTarget { get; }
        internal object Controller { get; }
        internal float OriginalPR04EquippedSwordLifeDrain { get; }
        internal float PR04EquippedSwordLifeDrainOverride { get; set; }
        internal int ScopeDepth { get; set; }
    }
}

/// <summary>
/// Result of acquiring Prayer runtime tuning for one item patch.
/// </summary>
internal readonly struct PrayerRuntimeApplyResult
{
    internal static readonly PrayerRuntimeApplyResult None =
        new PrayerRuntimeApplyResult(published: false, rejected: false, runtimePending: false, alreadyApplied: false);
    internal static readonly PrayerRuntimeApplyResult PublishedResult =
        new PrayerRuntimeApplyResult(published: true, rejected: false, runtimePending: false, alreadyApplied: false);
    internal static readonly PrayerRuntimeApplyResult AlreadyAppliedResult =
        new PrayerRuntimeApplyResult(published: true, rejected: false, runtimePending: false, alreadyApplied: true);
    internal static readonly PrayerRuntimeApplyResult RejectedResult =
        new PrayerRuntimeApplyResult(published: false, rejected: true, runtimePending: false, alreadyApplied: false);
    internal static readonly PrayerRuntimeApplyResult RuntimePendingResult =
        new PrayerRuntimeApplyResult(published: false, rejected: false, runtimePending: true, alreadyApplied: false);

    private PrayerRuntimeApplyResult(
        bool published,
        bool rejected,
        bool runtimePending,
        bool alreadyApplied)
    {
        Published = published;
        Rejected = rejected;
        RuntimePending = runtimePending;
        AlreadyApplied = alreadyApplied;
    }

    internal bool Published { get; }
    internal bool Rejected { get; }
    internal bool RuntimePending { get; }
    internal bool AlreadyApplied { get; }
}

/// <summary>
/// Result of releasing Prayer runtime state owned by one item patch.
/// </summary>
internal readonly struct PrayerRuntimeReleaseResult
{
    internal static readonly PrayerRuntimeReleaseResult NotHeldResult =
        new PrayerRuntimeReleaseResult(hadBinding: false, restored: true, runtimePending: false, diagnostic: null);
    internal static readonly PrayerRuntimeReleaseResult RestoredResult =
        new PrayerRuntimeReleaseResult(hadBinding: true, restored: true, runtimePending: false, diagnostic: null);

    private PrayerRuntimeReleaseResult(
        bool hadBinding,
        bool restored,
        bool runtimePending,
        string diagnostic)
    {
        HadBinding = hadBinding;
        Restored = restored;
        RuntimePending = runtimePending;
        Diagnostic = diagnostic;
    }

    internal static PrayerRuntimeReleaseResult PendingResult(string diagnostic)
    {
        return new PrayerRuntimeReleaseResult(
            hadBinding: true,
            restored: false,
            runtimePending: true,
            diagnostic: diagnostic);
    }

    internal bool HadBinding { get; }
    internal bool Restored { get; }
    internal bool RuntimePending { get; }
    internal string Diagnostic { get; }
}
