using System;
using System.Collections.Generic;
using System.Text;

namespace Blasphemous.Framework.Stats.TestMod.RelicVerification;

/// <summary>
/// Game-independent boundary for the #130 FaithPlatform field probe. The test-only adapter reads
/// live components and edits only the staged rule list of a manual RelicMechanicsPatch; it never
/// writes a FaithPlatform field itself. This session builds evidence from observations returned by
/// that adapter and reports gameplayEffectVerified=false until a player actually observes the game.
/// </summary>
internal interface IRelicFieldVerificationIO
{
    RelicFieldRegistration ReadRegistration();

    RelicFieldObservation Observe();

    RelicFieldOperationResult Apply(IList<RelicFieldRuleSpec> rules);

    RelicFieldOperationResult Revert();
}

internal sealed class RelicFieldOperationResult
{
    internal bool Succeeded;
    internal string Error = string.Empty;

    internal static RelicFieldOperationResult Ok()
    {
        return new RelicFieldOperationResult { Succeeded = true };
    }

    internal static RelicFieldOperationResult Failed(string error)
    {
        return new RelicFieldOperationResult { Succeeded = false, Error = error ?? string.Empty };
    }
}

internal sealed class RelicFieldRegistration
{
    internal bool Attempted;
    internal bool CallReturned;
    internal string Error = string.Empty;
}

internal sealed class RelicFieldInstanceIdentity
{
    internal string Scene = string.Empty;
    internal string Path = string.Empty;
    internal string Occurrence = string.Empty;
    internal string ComponentType = string.Empty;

    internal string Key
    {
        get { return Scene + "|" + Path + "|" + Occurrence + "|" + ComponentType; }
    }
}

internal sealed class RelicFieldLiveInstance
{
    internal RelicFieldInstanceIdentity Identity = new RelicFieldInstanceIdentity();
    internal bool ValuesRead;
    internal bool? FirstPlatform;
    internal float? ActivationDelay;
    internal float? DeactivationDelay;
    internal bool ActiveInHierarchy;
    internal bool ComponentEnabled;
    internal bool Showing;
    internal bool HasRenderer;
    internal bool RendererEnabled;
    internal bool RendererVisible;
    internal bool HasCollision;
    internal bool CollisionEnabled;

    /// <summary>
    /// Conservative visibility gate: an object that is inactive, not showing, not rendered as
    /// visible, or without an enabled collider is never an eligible reveal/collision target.
    /// </summary>
    internal bool Eligible
    {
        get
        {
            return ValuesRead && RelicFieldVerificationCatalog.ParseOccurrence(Identity.Occurrence) >= 0
                && FirstPlatform.HasValue && ActivationDelay.HasValue
                && DeactivationDelay.HasValue && ActiveInHierarchy && ComponentEnabled && Showing
                && RendererEnabled && RendererVisible && HasCollision && CollisionEnabled;
        }
    }

    internal string ExcludedReason
    {
        get
        {
            if (!ValuesRead || !FirstPlatform.HasValue || !ActivationDelay.HasValue || !DeactivationDelay.HasValue)
                return "fields-unreadable";
            if (RelicFieldVerificationCatalog.ParseOccurrence(Identity.Occurrence) < 0)
                return "ambiguous-or-invalid-identity";
            if (!ActiveInHierarchy) return "gameobject-inactive";
            if (!ComponentEnabled) return "component-disabled";
            if (!Showing) return "not-showing";
            if (!HasRenderer) return "no-sprite-renderer";
            if (!RendererEnabled) return "renderer-disabled";
            if (!RendererVisible) return "renderer-not-visible";
            if (!HasCollision) return "no-collider";
            if (!CollisionEnabled) return "collider-disabled";
            return string.Empty;
        }
    }
}

internal sealed class RelicFieldObservation
{
    internal List<RelicFieldLiveInstance> Instances = new List<RelicFieldLiveInstance>();
    internal bool InventoryReady;
    internal bool Owned;
    internal bool Equipped;
    internal int ItemFlagCount;
    internal bool FlagsRead;
    internal bool RevealFlag;
    internal string Error = string.Empty;
}

internal sealed class RelicFieldInstanceSelectorSpec
{
    internal string Scene = string.Empty;
    internal string Path = string.Empty;
    internal string ComponentType = string.Empty;
    internal int Occurrence;
}

internal sealed class RelicFieldRuleSpec
{
    internal string Family = RelicFieldVerificationCatalog.Family;
    internal string Field = string.Empty;
    internal bool? BoolValue;
    internal float? FloatValue;
    internal RelicFieldInstanceSelectorSpec? Instance;
}

internal static class RelicFieldVerificationCatalog
{
    internal const string Marker = "[StatsRelicField]";
    internal const string Schema = "stats-relicfield-verification/1";
    internal const string PatchName = "StatsRelicFieldVerification";
    internal const string Family = "FaithPlatform";
    internal const string ComponentType = "Tools.Level.Actionables.FaithPlatform";
    internal const string RelicId = "RE01";
    internal const string RevealFlagName = "REVEAL_FAITH_PLATFORMS";
    internal const string FieldFirstPlatform = "firstPlatform";
    internal const string FieldActivationDelay = "activationDelay";
    internal const string FieldDeactivationDelay = "deactivationDelay";
    internal const string Classification = "test-only-visible-target-observation-not-gameplay-pass";
    internal const string ClaimScope = "authored-field-values-and-live-component-state-only";
    internal const string Note = "TestMod only. Rules are staged in an inactive manual RelicMechanicsPatch named " + PatchName
        + ". The operator must run the existing public 'statspatch activate " + PatchName + "' to apply family default and loaded-instance exception, then observe reveal/collision in game."
        + " Deactivate with 'statspatch deactivate " + PatchName + "' before 'statstest relicfield revert' clears the rules."
        + " Hidden/invisible components are excluded as targets. This harness records read state only; gameplayEffectVerified remains false.";

    internal static readonly string[] SupportedFields =
    {
        FieldFirstPlatform, FieldActivationDelay, FieldDeactivationDelay
    };

    internal static bool IsSupported(string field)
    {
        return string.Equals(field, FieldFirstPlatform, StringComparison.Ordinal)
            || string.Equals(field, FieldActivationDelay, StringComparison.Ordinal)
            || string.Equals(field, FieldDeactivationDelay, StringComparison.Ordinal);
    }

    internal static bool IsDelay(string field)
    {
        return string.Equals(field, FieldActivationDelay, StringComparison.Ordinal)
            || string.Equals(field, FieldDeactivationDelay, StringComparison.Ordinal);
    }

    internal static bool? DefaultBool(string field) => false;

    // Discriminating probe values for the exported vanilla data: activationDelay is authored 0,
    // deactivationDelay is authored 3, so the family value 1 and exception value 2 are both
    // different from each other and from the vanilla target/witness baselines.
    internal static float? DefaultFloat(string field) => IsDelay(field) ? 1f : (float?)null;

    internal static bool ExceptionBool(string field) => true;

    internal static float ExceptionFloat(string field) => 2.0f;

    internal static string BuildCatalogLine()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("[statstest] relicfield catalog (test-only, gameplayEffectVerified=false): ");
        sb.Append("fields firstPlatform (family default false, exception true); activationDelay and deactivationDelay (family default 1 second, exception 2 seconds). ");
        sb.Append("Scope=FaithPlatform family default plus one explicit loaded-instance exception; only visible showing components with enabled visible renderer and enabled collider may be targets. ");
        sb.Append("Lifecycle=apply stages rules only; player runs statspatch activate/deactivate; observe records live fields/showing/collider; revert clears rules only after baseline is observed.");
        return sb.ToString();
    }

    internal static string ExpectedBehavior(string field)
    {
        if (string.Equals(field, FieldFirstPlatform, StringComparison.Ordinal))
        {
            return "Fields only: family default false demotes visible first-platform witnesses; the explicit loaded-instance exception promotes the selected visible non-first target to firstPlatform=true. Gameplay to observe after activation: with REVEAL_FAITH_PLATFORMS active, a firstPlatform=true platform is shown immediately by OnFlagChanged and Hide(delay) returns early, so TriggerExit does not hide it; the demoted witness no longer has those first-platform behaviours. Field writes do not retroactively call Show/Hide, so cause a normal reveal/hide or trigger cycle and observe showing and collider/standability.";
        }
        if (string.Equals(field, FieldActivationDelay, StringComparison.Ordinal))
        {
            return "Fields only: family default 1 second writes all matching loaded platforms; the selected visible non-first exception receives 2 seconds. Gameplay to observe after activation: triggering Show on the exception delays ShowAction (showing/collider) by about 2 seconds, while a visible non-first family-default witness delays by about 1 second; vanilla activationDelay is 0. Flag-clear HideAction remains immediate and unchanged.";
        }
        return "Fields only: family default 1 second writes all matching loaded platforms; the selected visible non-first exception receives 2 seconds. Gameplay to observe after activation: TriggerExit/normal chained Hide on the exception delays HideAction (showing off/collider disabled) by about 2 seconds, while a visible non-first family-default witness delays by about 1 second; exported vanilla deactivationDelay is 3. firstPlatform=true ignores Hide, so only non-first instances are targets/witnesses.";
    }

    internal static string PlayerSteps(string field)
    {
        if (string.Equals(field, FieldFirstPlatform, StringComparison.Ordinal))
        {
            return "After statspatch activate and STAGED_PATCHED_* evidence, normally toggle REVEAL_FAITH_PLATFORMS (for example unequip/equip RE01 by ordinary input), step onto/off the selected exception target and a demoted witness, and record which platform auto-shows, which hides on exit, and whether its collider can be stood on. Then statspatch deactivate, repeat the same movement, and record whether vanilla behaviour returns. Do not edit flags, save data, or platform state.";
        }
        if (string.Equals(field, FieldActivationDelay, StringComparison.Ordinal))
        {
            return "After statspatch activate and STAGED_PATCHED_* evidence, trigger normal Show through PenitentFeet entry on the exception target and on a family-default non-first witness (and any normal chain). Record wall-clock delay until the sprite appears and its collider becomes standable; expected roughly 2 seconds for exception and 1 second for witness, versus immediate vanilla. Then statspatch deactivate, repeat, and record whether immediate reveal/collision returns.";
        }
        return "After statspatch activate and STAGED_PATCHED_* evidence, leave a visible non-first exception target and a family-default non-first witness through normal movement (or the normal platform chain). Record wall-clock delay until each disappears and its collider stops supporting the Penitent; expected roughly 2 seconds for exception and 1 second for witness, versus vanilla 3 seconds. Then statspatch deactivate, repeat, and record whether the vanilla delay returns.";
    }

    internal static List<RelicFieldRuleSpec> BuildRules(string field, RelicFieldLiveInstance target)
    {
        RelicFieldRuleSpec family = new RelicFieldRuleSpec { Field = field };
        RelicFieldRuleSpec exception = new RelicFieldRuleSpec { Field = field };
        if (string.Equals(field, FieldFirstPlatform, StringComparison.Ordinal))
        {
            family.BoolValue = DefaultBool(field);
            exception.BoolValue = ExceptionBool(field);
        }
        else
        {
            family.FloatValue = DefaultFloat(field);
            exception.FloatValue = ExceptionFloat(field);
        }
        exception.Instance = new RelicFieldInstanceSelectorSpec
        {
            Scene = target.Identity.Scene,
            Path = target.Identity.Path,
            ComponentType = target.Identity.ComponentType,
            Occurrence = ParseOccurrence(target.Identity.Occurrence)
        };
        return new List<RelicFieldRuleSpec> { family, exception };
    }

    internal static int ParseOccurrence(string text)
    {
        int value;
        return int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out value)
            ? value : -1;
    }
}

internal sealed class RelicFieldVerificationOutcome
{
    internal string Action = string.Empty;
    internal string Status = string.Empty;
    internal bool Success;
    internal bool Match;
    internal string EvidenceLine = string.Empty;
    internal string ConsoleLine = string.Empty;
}

internal sealed class RelicFieldVerificationSession
{
    private readonly IRelicFieldVerificationIO _io;
    private readonly string _owner;
    private bool _staged;
    private string _field = string.Empty;
    private int _requestedIndex = -1;
    private string _targetKey = string.Empty;
    private RelicFieldObservation? _baseline;
    private RelicFieldObservation? _expectedPatched;
    private RelicFieldObservation? _patchedObserved;
    private RelicFieldObservation? _reverted;
    private RelicFieldRegistration _lastRegistration = new RelicFieldRegistration();
    private List<RelicFieldRuleSpec> _rules = new List<RelicFieldRuleSpec>();

    internal RelicFieldVerificationSession(IRelicFieldVerificationIO io, string owner)
    {
        _io = io ?? throw new ArgumentNullException("io");
        _owner = owner ?? string.Empty;
    }

    internal bool IsStaged { get { return _staged; } }

    internal RelicFieldVerificationOutcome Status()
    {
        RelicFieldObservation current = SafeObserve();
        return BuildOutcome("status", "STATUS_READ_ONLY", true, current, current, "Read-only observation; no rules were changed.");
    }

    internal RelicFieldVerificationOutcome Observe()
    {
        RelicFieldObservation current = SafeObserve();
        if (!_staged)
        {
            bool verified = _reverted != null && current.Error.Length == 0 && FieldsEqual(current, _reverted);
            string status = _reverted == null ? "IDLE_OBSERVED_NO_ACTIVE_SCENARIO" : (verified ? "IDLE_BASELINE_OBSERVED" : "IDLE_BASELINE_MISMATCH");
            return BuildOutcome("observe", status, true, current, _reverted, "No staged rules; current fields were compared with the last reverted observation only.");
        }
        string stagedStatus = ClassifyStaged(current, out bool match);
        if (match) _patchedObserved = current;
        return BuildOutcome("observe", stagedStatus, true, current, _expectedPatched, "Player must still observe reveal/collision and timing in game; gameplayEffectVerified=false.");
    }

    internal RelicFieldVerificationOutcome Apply(string field, int targetIndex)
    {
        _lastRegistration = new RelicFieldRegistration();
        if (_staged)
        {
            RelicFieldObservation existing = SafeObserve();
            bool same = string.Equals(field, _field, StringComparison.Ordinal) && targetIndex == _requestedIndex;
            string existingStatus = ClassifyStaged(existing, out bool existingMatch);
            if (existingMatch) _patchedObserved = existing;
            return BuildOutcome("apply", same ? "ALREADY_STAGED_OBSERVED_NO_REAPPLY" : "ALREADY_STAGED_OTHER_PARAMETERS_RUN_REVERT_FIRST",
                same, existing, _expectedPatched, "Rules were not changed. " + existingStatus);
        }
        if (!RelicFieldVerificationCatalog.IsSupported(field))
        {
            return BuildOutcome("apply", "APPLY_REFUSED_UNSUPPORTED_FIELD", false, null, null,
                "Field must be exactly one of: firstPlatform, activationDelay, deactivationDelay.");
        }
        RelicFieldRegistration registration = SafeRegistration();
        _lastRegistration = registration;
        if (!registration.Attempted || (!registration.CallReturned && registration.Error.Length == 0))
        {
            return BuildOutcome("apply", "APPLY_REFUSED_PATCH_NOT_REGISTERED", false, null, null,
                "The manual patch registration was not attempted. Registration is test-only and must return before staging.");
        }
        if (!registration.CallReturned || registration.Error.Length != 0)
        {
            return BuildOutcome("apply", "APPLY_REFUSED_PATCH_REGISTRATION_ERROR", false, null, null,
                "Patch registration error: " + registration.Error + ". A returned call is not proof the host accepted the patch.");
        }
        RelicFieldObservation baseline = SafeObserve();
        string? refusal = GateBaseline(baseline);
        if (refusal != null)
        {
            return BuildOutcome("apply", refusal, false, baseline, null, RefusalNote(refusal));
        }
        List<RelicFieldLiveInstance> eligible = EligibleInstances(baseline);
        if (eligible.Count == 0)
        {
            return BuildOutcome("apply", "APPLY_REFUSED_NO_VISIBLE_ELIGIBLE_TARGET", false, baseline, null,
                "No active, enabled, showing FaithPlatform with enabled visible renderer and enabled collider was found. Hidden/invisible objects are not targets; see excluded diagnostics.");
        }
        if (targetIndex < 0 || targetIndex >= eligible.Count)
        {
            return BuildOutcome("apply", "APPLY_REFUSED_TARGET_INDEX_OUT_OF_RANGE", false, baseline, null,
                "Requested eligible visible target index " + targetIndex + " is outside 0.." + (eligible.Count - 1)
                + ". Indexes refer only to the eligible list, never to all loaded FaithPlatform components.");
        }
        RelicFieldLiveInstance target = eligible[targetIndex];
        if (RelicFieldVerificationCatalog.IsDelay(field) && target.FirstPlatform == true)
        {
            return BuildOutcome("apply", "APPLY_REFUSED_TARGET_FIRST_PLATFORM_REQUIRED", false, baseline, null,
                "activationDelay/deactivationDelay recipes must target a visible non-first platform (vanilla firstPlatform=false): Hide only delays non-first platforms. Choose another eligible index.");
        }
        if (string.Equals(field, RelicFieldVerificationCatalog.FieldFirstPlatform, StringComparison.Ordinal) && target.FirstPlatform != false)
        {
            return BuildOutcome("apply", "APPLY_REFUSED_FIRST_PLATFORM_TARGET_NOT_NON_FIRST", false, baseline, null,
                "The firstPlatform recipe must target a visible non-first platform (baseline firstPlatform=false) so the family default false -> exception true change is observable. Choose another eligible index; no rules were staged.");
        }
        if (RelicFieldVerificationCatalog.IsDelay(field))
        {
            float? targetBaseline = string.Equals(field, RelicFieldVerificationCatalog.FieldActivationDelay, StringComparison.Ordinal)
                ? target.ActivationDelay : target.DeactivationDelay;
            if (!targetBaseline.HasValue || ProbeVerificationJson.FloatEquals(targetBaseline.Value, RelicFieldVerificationCatalog.ExceptionFloat(field)))
            {
                return BuildOutcome("apply", "APPLY_REFUSED_TARGET_BASELINE_EQUALS_EXCEPTION_VALUE", false, baseline, null,
                    "The selected target's baseline already equals the discriminating exception probe value 2 seconds, so writing the exception could not be observed as a change. Choose another eligible non-first index; no rules were staged.");
            }
        }
        bool hasComparison = false;
        foreach (RelicFieldLiveInstance candidate in eligible)
        {
            if (ReferenceEquals(candidate, target)) continue;
            if (RelicFieldVerificationCatalog.IsDelay(field) && candidate.FirstPlatform == true) continue;
            if (string.Equals(field, RelicFieldVerificationCatalog.FieldFirstPlatform, StringComparison.Ordinal) && candidate.FirstPlatform != true) continue;
            if (RelicFieldVerificationCatalog.IsDelay(field))
            {
                float? witnessBaseline = string.Equals(field, RelicFieldVerificationCatalog.FieldActivationDelay, StringComparison.Ordinal)
                    ? candidate.ActivationDelay : candidate.DeactivationDelay;
                if (!witnessBaseline.HasValue || ProbeVerificationJson.FloatEquals(witnessBaseline.Value, RelicFieldVerificationCatalog.DefaultFloat(field)!.Value)) continue;
            }
            hasComparison = true;
            break;
        }
        if (!hasComparison)
        {
            return BuildOutcome("apply", "APPLY_REFUSED_NO_COMPARISON_TARGET", false, baseline, null,
                string.Equals(field, RelicFieldVerificationCatalog.FieldFirstPlatform, StringComparison.Ordinal)
                    ? "A second eligible visible FaithPlatform with baseline firstPlatform=true is required as a family-default witness: the family false default demotes it while the exception promotes the target. No non-discriminating substitute is accepted; no rules were staged."
                    : "A second eligible visible non-first FaithPlatform whose baseline delay differs from the family default 1 second is required as a family-default witness. No non-discriminating substitute is accepted; no rules were staged.");
        }
        List<RelicFieldRuleSpec> rules = RelicFieldVerificationCatalog.BuildRules(field, target);
        RelicFieldOperationResult applied = SafeApply(rules);
        if (!applied.Succeeded)
        {
            return BuildOutcome("apply", "APPLY_CALL_FAILED", false, baseline, null, "Staging rules failed: " + applied.Error);
        }
        RelicFieldObservation expected = BuildExpected(baseline, field, target.Identity.Key);
        _baseline = baseline;
        _expectedPatched = expected;
        _patchedObserved = null;
        _reverted = null;
        _field = field;
        _requestedIndex = targetIndex;
        _targetKey = target.Identity.Key;
        _rules = new List<RelicFieldRuleSpec>(rules);
        _staged = true;
        RelicFieldObservation post = SafeObserve();
        bool stillBaseline = post.Error.Length == 0 && FieldsEqual(post, baseline);
        string status;
        bool postMatch;
        if (stillBaseline)
        {
            status = "RULES_STAGED_AWAITING_STATSPATCH_ACTIVATE";
            postMatch = true;
        }
        else
        {
            string classified = ClassifyStaged(post, out bool patchedMatch);
            if (patchedMatch)
            {
                _patchedObserved = post;
                status = "RULES_STAGED_EFFECTIVE_VALUES_ALREADY_OBSERVED";
                postMatch = true;
            }
            else
            {
                status = "RULES_STAGED_WITH_UNEXPECTED_LIVE_VALUES";
                postMatch = false;
            }
            status += "; " + classified;
        }
        return BuildOutcome("apply", status, postMatch, post, expected,
            "Rules staged only. Run 'statspatch activate " + RelicFieldVerificationCatalog.PatchName
            + "' through the existing public command, then observe gameplay and fields. Target was eligible visible instance #" + targetIndex + ".");
    }

    internal RelicFieldVerificationOutcome Revert()
    {
        return RevertOrReset("revert", false);
    }

    internal RelicFieldVerificationOutcome Reset()
    {
        return RevertOrReset("reset", true);
    }

    private RelicFieldVerificationOutcome RevertOrReset(string action, bool clearHistory)
    {
        if (!_staged)
        {
            RelicFieldObservation idle = SafeObserve();
            bool idleMatch = idle.Error.Length == 0 && (_reverted == null || FieldsEqual(idle, _reverted));
            RelicFieldObservation? priorBaseline = _baseline;
            RelicFieldObservation? priorExpected = _expectedPatched;
            RelicFieldObservation? priorPatched = _patchedObserved;
            RelicFieldObservation? priorReverted = _reverted;
            string status;
            if (clearHistory)
            {
                _baseline = null; _expectedPatched = null; _patchedObserved = null; _reverted = null;
                _field = string.Empty; _targetKey = string.Empty; _requestedIndex = -1;
                _lastRegistration = new RelicFieldRegistration();
                _rules = new List<RelicFieldRuleSpec>();
                status = _reverted == null && priorReverted == null ? "RESET_IDLE_HISTORY_CLEARED" : (idleMatch ? "RESET_IDLE_HISTORY_CLEARED_BASELINE_OBSERVED" : "RESET_IDLE_HISTORY_CLEARED_BASELINE_MISMATCH");
            }
            else
            {
                status = "ALREADY_IDLE_NO_STAGED_RULES";
            }
            RelicFieldVerificationOutcome idleOutcome = BuildOutcome(action, status, true, idle, priorExpected, "No staged rules exist; the patch rule list was not touched.");
            if (clearHistory)
            {
                // Reset evidence reports what was read before history was cleared.
                idleOutcome.EvidenceLine = BuildEvidence(_owner, action, status, priorBaseline, priorPatched, idle, priorExpected, idle, idleMatch, string.Empty,
                    clearHistory ? "Harness history was cleared after this observation." : string.Empty);
            }
            return idleOutcome;
        }
        string prefix = clearHistory ? "RESET" : "REVERT";
        RelicFieldObservation current = SafeObserve();
        if (current.Error.Length != 0)
        {
            return BuildOutcome(action, prefix + "_OBSERVATION_ERROR", false, current, _expectedPatched, current.Error);
        }
        if (!FieldsEqual(current, _baseline!))
        {
            bool effective = ExpectedMatchesObservable(current, _baseline!, _expectedPatched!, _targetKey);
            if (effective) _patchedObserved = current;
            return BuildOutcome(action, prefix + "_REFUSED_LIVE_VALUES_NOT_BASELINE_RUN_DEACTIVATE_FIRST", false, current, _expectedPatched,
                "Live authored field values do not match the captured baseline. Rules were not cleared. Run 'statspatch deactivate "
                + RelicFieldVerificationCatalog.PatchName + "' first, then retry " + action + ".");
        }
        RelicFieldOperationResult cleared = SafeRevert();
        if (!cleared.Succeeded)
        {
            return BuildOutcome(action, prefix + "_CALL_FAILED", false, current, _expectedPatched, "Clearing staged rules failed: " + cleared.Error);
        }
        RelicFieldObservation post = SafeObserve();
        bool restored = post.Error.Length == 0 && FieldsEqual(post, _baseline!);
        if (!restored)
        {
            return BuildOutcome(action, prefix + "_RULES_CLEARED_BASELINE_MISMATCH", false, post, _baseline,
                "Staged rules were cleared, but the live authored fields no longer match the captured baseline. Keep the patch deactivated and inspect the mismatch diagnostics.");
        }
        if (clearHistory)
        {
            RelicFieldObservation? historyBaseline = _baseline;
            RelicFieldObservation? historyPatched = _patchedObserved;
            RelicFieldObservation? historyExpected = _expectedPatched;
            _baseline = null; _expectedPatched = null; _patchedObserved = null; _reverted = null;
            _field = string.Empty; _targetKey = string.Empty; _requestedIndex = -1;
            _lastRegistration = new RelicFieldRegistration();
            _staged = false;
            RelicFieldVerificationOutcome resetOutcome = BuildOutcome(action, "RESET_REVERTED_BASELINE_RESTORED_HISTORY_CLEARED", true, post, historyBaseline,
                "Rules cleared and baseline restored before history was cleared. Gameplay observation is still the player's responsibility.",
                historyBaseline, historyPatched, historyBaseline);
            _rules = new List<RelicFieldRuleSpec>();
            return resetOutcome;
        }
        _reverted = post;
        _staged = false;
        return BuildOutcome(action, "REVERTED_BASELINE_RESTORED", true, post, _baseline,
            "Staged rules cleared and authored fields match the captured baseline. Player must confirm platforms/collision returned to the true baseline in game.");
    }

    private RelicFieldObservation BuildExpected(RelicFieldObservation baseline, string field, string targetKey)
    {
        RelicFieldObservation expected = new RelicFieldObservation
        {
            InventoryReady = baseline.InventoryReady,
            Owned = baseline.Owned,
            Equipped = baseline.Equipped,
            ItemFlagCount = baseline.ItemFlagCount,
            FlagsRead = baseline.FlagsRead,
            RevealFlag = baseline.RevealFlag,
            Error = baseline.Error
        };
        foreach (RelicFieldLiveInstance source in baseline.Instances)
        {
            RelicFieldLiveInstance copy = CloneLive(source);
            bool isTarget = string.Equals(source.Identity.Key, targetKey, StringComparison.Ordinal);
            if (string.Equals(field, RelicFieldVerificationCatalog.FieldFirstPlatform, StringComparison.Ordinal))
            {
                copy.FirstPlatform = isTarget ? RelicFieldVerificationCatalog.ExceptionBool(field) : RelicFieldVerificationCatalog.DefaultBool(field);
            }
            else if (string.Equals(field, RelicFieldVerificationCatalog.FieldActivationDelay, StringComparison.Ordinal))
            {
                copy.ActivationDelay = isTarget ? RelicFieldVerificationCatalog.ExceptionFloat(field) : RelicFieldVerificationCatalog.DefaultFloat(field);
            }
            else
            {
                copy.DeactivationDelay = isTarget ? RelicFieldVerificationCatalog.ExceptionFloat(field) : RelicFieldVerificationCatalog.DefaultFloat(field);
            }
            expected.Instances.Add(copy);
        }
        return expected;
    }

    private string ClassifyStaged(RelicFieldObservation current, out bool match)
    {
        if (current.Error.Length != 0)
        {
            match = false;
            return "STAGED_OBSERVATION_ERROR";
        }
        RelicFieldObservation expected = _expectedPatched!;
        RelicFieldObservation baseline = _baseline!;
        bool expectedAll = FieldsEqual(current, expected);
        bool expectedObservable = ExpectedMatchesObservable(current, baseline, expected, _targetKey);
        bool baselineAll = FieldsEqual(current, baseline);
        match = expectedAll || expectedObservable;
        if (expectedAll) return "STAGED_PATCHED_ALL_VALUES_OBSERVED";
        if (expectedObservable) return "STAGED_PATCHED_VISIBLE_VALUES_OBSERVED_NONVISIBLE_MISMATCH";
        if (baselineAll) return "STAGED_BASELINE_VALUES_OBSERVED_AWAITING_ACTIVATION";
        return "STAGED_UNEXPECTED_VALUES_OBSERVED";
    }

    private static bool ExpectedMatchesObservable(RelicFieldObservation current, RelicFieldObservation baseline, RelicFieldObservation expected, string targetKey)
    {
        if (current.Error.Length != 0) return false;
        foreach (RelicFieldLiveInstance original in baseline.Instances)
        {
            if (!original.Eligible && !string.Equals(original.Identity.Key, targetKey, StringComparison.Ordinal)) continue;
            RelicFieldLiveInstance? actual = Find(current, original.Identity.Key);
            RelicFieldLiveInstance? wanted = Find(expected, original.Identity.Key);
            if (actual == null || wanted == null || !SameFieldValues(actual, wanted)) return false;
        }
        return true;
    }

    private static bool FieldsEqual(RelicFieldObservation left, RelicFieldObservation right)
    {
        if (left.Error.Length != 0 || right.Error.Length != 0) return false;
        if (left.Instances.Count != right.Instances.Count) return false;
        foreach (RelicFieldLiveInstance item in right.Instances)
        {
            RelicFieldLiveInstance? other = Find(left, item.Identity.Key);
            if (other == null || !SameFieldValues(other, item)) return false;
        }
        return true;
    }

    private static bool SameFieldValues(RelicFieldLiveInstance a, RelicFieldLiveInstance b)
    {
        if (!a.ValuesRead || !b.ValuesRead || a.FirstPlatform != b.FirstPlatform) return false;
        if (!NullableFloatEqual(a.ActivationDelay, b.ActivationDelay)) return false;
        return NullableFloatEqual(a.DeactivationDelay, b.DeactivationDelay);
    }

    private static bool NullableFloatEqual(float? a, float? b)
    {
        if (!a.HasValue || !b.HasValue) return a.HasValue == b.HasValue;
        return ProbeVerificationJson.FloatEquals(a.Value, b.Value);
    }

    private static RelicFieldLiveInstance? Find(RelicFieldObservation observation, string key)
    {
        foreach (RelicFieldLiveInstance instance in observation.Instances)
        {
            if (string.Equals(instance.Identity.Key, key, StringComparison.Ordinal)) return instance;
        }
        return null;
    }

    private static RelicFieldLiveInstance CloneLive(RelicFieldLiveInstance source)
    {
        return new RelicFieldLiveInstance
        {
            Identity = source.Identity,
            ValuesRead = source.ValuesRead,
            FirstPlatform = source.FirstPlatform,
            ActivationDelay = source.ActivationDelay,
            DeactivationDelay = source.DeactivationDelay,
            ActiveInHierarchy = source.ActiveInHierarchy,
            ComponentEnabled = source.ComponentEnabled,
            Showing = source.Showing,
            HasRenderer = source.HasRenderer,
            RendererEnabled = source.RendererEnabled,
            RendererVisible = source.RendererVisible,
            HasCollision = source.HasCollision,
            CollisionEnabled = source.CollisionEnabled
        };
    }

    internal static List<RelicFieldLiveInstance> EligibleInstances(RelicFieldObservation observation)
    {
        List<RelicFieldLiveInstance> result = new List<RelicFieldLiveInstance>();
        foreach (RelicFieldLiveInstance instance in observation.Instances)
        {
            if (instance.Eligible) result.Add(instance);
        }
        result.Sort((a, b) => string.CompareOrdinal(a.Identity.Key, b.Identity.Key));
        return result;
    }

    private static string? GateBaseline(RelicFieldObservation baseline)
    {
        if (baseline.Error.Length != 0) return "APPLY_REFUSED_OBSERVATION_ERROR";
        if (!baseline.InventoryReady) return "APPLY_REFUSED_INVENTORY_UNAVAILABLE";
        if (!baseline.Owned) return "APPLY_REFUSED_NOT_OWNED";
        if (!baseline.Equipped) return "APPLY_REFUSED_NOT_EQUIPPED";
        if (!baseline.FlagsRead) return "APPLY_REFUSED_FLAGS_UNREADABLE";
        if (!baseline.RevealFlag) return "APPLY_REFUSED_REVEAL_FLAG_NOT_SET";
        return null;
    }

    private static string RefusalNote(string status)
    {
        switch (status)
        {
            case "APPLY_REFUSED_OBSERVATION_ERROR": return "Observation failed; no rules were staged.";
            case "APPLY_REFUSED_INVENTORY_UNAVAILABLE": return "Core.InventoryManager was not readable; no rules were staged.";
            case "APPLY_REFUSED_NOT_OWNED": return "RE01 is not owned. TestMod does not grant or alter inventory; no rules were staged.";
            case "APPLY_REFUSED_NOT_EQUIPPED": return "RE01 is not equipped. TestMod does not equip Relics; no rules were staged.";
            case "APPLY_REFUSED_FLAGS_UNREADABLE": return "Engine flags were not readable; no rules were staged.";
            case "APPLY_REFUSED_REVEAL_FLAG_NOT_SET": return "REVEAL_FAITH_PLATFORMS is not set. Equip RE01 in the normal game first so visible platforms are in the revealed state; no rules were staged.";
            default: return string.Empty;
        }
    }

    private RelicFieldRegistration SafeRegistration()
    {
        try { return _io.ReadRegistration() ?? new RelicFieldRegistration { Error = "RegistrationSnapshotNull" }; }
        catch (Exception ex) { return new RelicFieldRegistration { Attempted = true, CallReturned = false, Error = ex.GetType().Name + ":" + (ex.Message ?? string.Empty) }; }
    }

    private RelicFieldObservation SafeObserve()
    {
        try
        {
            RelicFieldObservation observation = _io.Observe() ?? new RelicFieldObservation { Error = "ObservationNull" };
            if (observation.Instances == null) observation.Instances = new List<RelicFieldLiveInstance>();
            return observation;
        }
        catch (Exception ex)
        {
            return new RelicFieldObservation { Error = ex.GetType().Name + ":" + (ex.Message ?? string.Empty) };
        }
    }

    private RelicFieldOperationResult SafeApply(IList<RelicFieldRuleSpec> rules)
    {
        try { return _io.Apply(rules) ?? RelicFieldOperationResult.Failed("ApplyResultNull"); }
        catch (Exception ex) { return RelicFieldOperationResult.Failed(ex.GetType().Name + ":" + (ex.Message ?? string.Empty)); }
    }

    private RelicFieldOperationResult SafeRevert()
    {
        try { return _io.Revert() ?? RelicFieldOperationResult.Failed("RevertResultNull"); }
        catch (Exception ex) { return RelicFieldOperationResult.Failed(ex.GetType().Name + ":" + (ex.Message ?? string.Empty)); }
    }

    private RelicFieldVerificationOutcome BuildOutcome(string action, string status, bool success, RelicFieldObservation? actual,
        RelicFieldObservation? expected, string note, RelicFieldObservation? baselineOverride = null,
        RelicFieldObservation? patchedOverride = null, RelicFieldObservation? expectedOverride = null)
    {
        RelicFieldObservation? baseline = baselineOverride ?? _baseline;
        RelicFieldObservation? patched = patchedOverride ?? _patchedObserved;
        RelicFieldObservation? wanted = expectedOverride ?? expected;
        bool match = actual != null && wanted != null && actual.Error.Length == 0 && FieldsEqual(actual, wanted);
        string evidence = BuildEvidence(_owner, action, status, baseline, patched, _reverted, wanted, actual, match, string.Empty, note);
        string console = "[statstest] relicfield " + action + ": status=" + status + " gameplayEffectVerified=false evidence=" + RelicFieldVerificationCatalog.Marker + " JSON in BepInEx log";
        return new RelicFieldVerificationOutcome { Action = action, Status = status, Success = success, Match = match, EvidenceLine = evidence, ConsoleLine = console };
    }

    private string BuildEvidence(string owner, string action, string status, RelicFieldObservation? baseline, RelicFieldObservation? patched,
        RelicFieldObservation? reverted, RelicFieldObservation? expected, RelicFieldObservation? actual, bool match, string operationError, string note)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(RelicFieldVerificationCatalog.Marker).Append(" {");
        bool first = true;
        ProbeVerificationJson.AppendString(sb, ref first, "schema", RelicFieldVerificationCatalog.Schema);
        ProbeVerificationJson.AppendString(sb, ref first, "owner", owner);
        ProbeVerificationJson.AppendString(sb, ref first, "action", action);
        ProbeVerificationJson.AppendString(sb, ref first, "status", status);
        ProbeVerificationJson.AppendString(sb, ref first, "classification", RelicFieldVerificationCatalog.Classification);
        ProbeVerificationJson.AppendString(sb, ref first, "claimScope", RelicFieldVerificationCatalog.ClaimScope);
        ProbeVerificationJson.AppendBool(sb, ref first, "gameplayEffectVerified", false);
        ProbeVerificationJson.AppendBool(sb, ref first, "playerObservationRequired", true);
        ProbeVerificationJson.AppendString(sb, ref first, "writePath", "public RelicMechanicsPatch.fieldRules staged by TestMod; activated only by existing public statspatch command");
        ProbeVerificationJson.AppendString(sb, ref first, "patchName", RelicFieldVerificationCatalog.PatchName);
        ProbeVerificationJson.AppendRaw(sb, ref first, "registration", RegistrationJson(_lastRegistration));
        ProbeVerificationJson.AppendBool(sb, ref first, "match", match);
        ProbeVerificationJson.AppendRaw(sb, ref first, "family", FamilyJson("FaithPlatform", RelicFieldVerificationCatalog.ComponentType));
        ProbeVerificationJson.AppendRaw(sb, ref first, "rules", RulesJson(_rules));
        ProbeVerificationJson.AppendString(sb, ref first, "expectedBehavior", _field.Length == 0 ? string.Empty : RelicFieldVerificationCatalog.ExpectedBehavior(_field));
        ProbeVerificationJson.AppendString(sb, ref first, "playerSteps", _field.Length == 0 ? string.Empty : RelicFieldVerificationCatalog.PlayerSteps(_field));
        ProbeVerificationJson.AppendRaw(sb, ref first, "expected", ObservationJson(expected));
        ProbeVerificationJson.AppendRaw(sb, ref first, "actual", ObservationJson(actual));
        ProbeVerificationJson.AppendRaw(sb, ref first, "baseline", ObservationJson(baseline));
        ProbeVerificationJson.AppendRaw(sb, ref first, "patched", ObservationJson(patched));
        ProbeVerificationJson.AppendRaw(sb, ref first, "reverted", ObservationJson(reverted));
        ProbeVerificationJson.AppendRaw(sb, ref first, "mismatches", MismatchesJson(expected, actual));
        ProbeVerificationJson.AppendString(sb, ref first, "operationError", operationError);
        ProbeVerificationJson.AppendString(sb, ref first, "note", note);
        sb.Append('}');
        return sb.ToString();
    }

    private static string RulesJson(List<RelicFieldRuleSpec> rules)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('[');
        bool first = true;
        foreach (RelicFieldRuleSpec rule in rules)
        {
            if (!first) sb.Append(',');
            first = false;
            sb.Append('{');
            bool itemFirst = true;
            ProbeVerificationJson.AppendString(sb, ref itemFirst, "family", rule.Family);
            ProbeVerificationJson.AppendString(sb, ref itemFirst, "field", rule.Field);
            ProbeVerificationJson.AppendString(sb, ref itemFirst, "scope", rule.Instance == null ? "family-default" : "loaded-instance-exception");
            if (rule.BoolValue.HasValue) ProbeVerificationJson.AppendBool(sb, ref itemFirst, "boolValue", rule.BoolValue.Value);
            if (rule.FloatValue.HasValue) ProbeVerificationJson.AppendFloat(sb, ref itemFirst, "floatValue", rule.FloatValue.Value);
            if (rule.Instance != null)
            {
                string selector = "{\"scene\":" + ProbeVerificationJson.Quote(rule.Instance.Scene)
                    + ",\"path\":" + ProbeVerificationJson.Quote(rule.Instance.Path)
                    + ",\"componentType\":" + ProbeVerificationJson.Quote(rule.Instance.ComponentType)
                    + ",\"occurrence\":" + rule.Instance.Occurrence.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}";
                ProbeVerificationJson.AppendRaw(sb, ref itemFirst, "instance", selector);
            }
            sb.Append('}');
        }
        sb.Append(']');
        return sb.ToString();
    }

    private static string RegistrationJson(RelicFieldRegistration registration)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        ProbeVerificationJson.AppendBool(sb, ref first, "attempted", registration.Attempted);
        ProbeVerificationJson.AppendBool(sb, ref first, "callReturned", registration.CallReturned);
        ProbeVerificationJson.AppendString(sb, ref first, "error", registration.Error);
        ProbeVerificationJson.AppendString(sb, ref first, "meaning", "public RegisterStatsPatch returned; acceptance is not proven, activation is explicit via existing statspatch command");
        sb.Append('}');
        return sb.ToString();
    }

    private static string FamilyJson(string family, string componentType)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        ProbeVerificationJson.AppendString(sb, ref first, "family", family);
        ProbeVerificationJson.AppendString(sb, ref first, "componentType", componentType);
        ProbeVerificationJson.AppendRaw(sb, ref first, "supportedFields", "[\"firstPlatform\",\"activationDelay\",\"deactivationDelay\"]");
        sb.Append('}');
        return sb.ToString();
    }

    private static string MismatchesJson(RelicFieldObservation? expected, RelicFieldObservation? actual)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('[');
        bool first = true;
        if (expected != null && actual != null)
        {
            foreach (RelicFieldLiveInstance wanted in expected.Instances)
            {
                RelicFieldLiveInstance? got = Find(actual, wanted.Identity.Key);
                if (got != null && SameFieldValues(got, wanted)) continue;
                if (!first) sb.Append(',');
                first = false;
                sb.Append('{');
                bool itemFirst = true;
                ProbeVerificationJson.AppendRaw(sb, ref itemFirst, "instance", IdentityJson(wanted.Identity));
                ProbeVerificationJson.AppendString(sb, ref itemFirst, "expectedFirstPlatform", NullableBoolText(wanted.FirstPlatform));
                ProbeVerificationJson.AppendString(sb, ref itemFirst, "actualFirstPlatform", got == null ? "missing" : NullableBoolText(got.FirstPlatform));
                ProbeVerificationJson.AppendString(sb, ref itemFirst, "expectedActivationDelay", NullableBoolText(null, wanted.ActivationDelay));
                ProbeVerificationJson.AppendString(sb, ref itemFirst, "actualActivationDelay", got == null ? "missing" : NullableBoolText(null, got.ActivationDelay));
                ProbeVerificationJson.AppendString(sb, ref itemFirst, "expectedDeactivationDelay", NullableBoolText(null, wanted.DeactivationDelay));
                ProbeVerificationJson.AppendString(sb, ref itemFirst, "actualDeactivationDelay", got == null ? "missing" : NullableBoolText(null, got.DeactivationDelay));
                sb.Append('}');
            }
        }
        sb.Append(']');
        return sb.ToString();
    }

    private static string NullableBoolText(bool? value, float? unused = null)
    {
        if (unused.HasValue) return ProbeVerificationJson.FloatText(unused.Value);
        return value.HasValue ? (value.Value ? "true" : "false") : "null";
    }

    private static string NullableBoolText(float value)
    {
        return ProbeVerificationJson.FloatText(value);
    }

    private static string NullableBoolText(bool? value)
    {
        return value.HasValue ? (value.Value ? "true" : "false") : "null";
    }

    private static string IdentityJson(RelicFieldInstanceIdentity identity)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        ProbeVerificationJson.AppendString(sb, ref first, "scene", identity.Scene);
        ProbeVerificationJson.AppendString(sb, ref first, "path", identity.Path);
        ProbeVerificationJson.AppendString(sb, ref first, "occurrence", identity.Occurrence);
        ProbeVerificationJson.AppendString(sb, ref first, "componentType", identity.ComponentType);
        sb.Append('}');
        return sb.ToString();
    }

    private static string ObservationJson(RelicFieldObservation? observation)
    {
        if (observation == null) return "null";
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        ProbeVerificationJson.AppendBool(sb, ref first, "inventoryReady", observation.InventoryReady);
        ProbeVerificationJson.AppendBool(sb, ref first, "owned", observation.Owned);
        ProbeVerificationJson.AppendBool(sb, ref first, "equipped", observation.Equipped);
        ProbeVerificationJson.AppendInt(sb, ref first, "itemFlagCount", observation.ItemFlagCount);
        ProbeVerificationJson.AppendBool(sb, ref first, "flagsRead", observation.FlagsRead);
        ProbeVerificationJson.AppendBool(sb, ref first, "revealFlag", observation.RevealFlag);
        ProbeVerificationJson.AppendString(sb, ref first, "error", observation.Error);
        ProbeVerificationJson.AppendRaw(sb, ref first, "instances", InstancesJson(observation));
        sb.Append('}');
        return sb.ToString();
    }

    private static string InstancesJson(RelicFieldObservation observation)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('[');
        bool first = true;
        foreach (RelicFieldLiveInstance instance in RelicFieldVerificationSession.EligibleOrAllOrdered(observation))
        {
            if (!first) sb.Append(',');
            first = false;
            sb.Append('{');
            bool itemFirst = true;
            ProbeVerificationJson.AppendRaw(sb, ref itemFirst, "identity", IdentityJson(instance.Identity));
            ProbeVerificationJson.AppendString(sb, ref itemFirst, "firstPlatform", NullableBoolText(instance.FirstPlatform));
            ProbeVerificationJson.AppendString(sb, ref itemFirst, "activationDelay", ProbeVerificationJson.NullableFloat(instance.ActivationDelay));
            ProbeVerificationJson.AppendString(sb, ref itemFirst, "deactivationDelay", ProbeVerificationJson.NullableFloat(instance.DeactivationDelay));
            ProbeVerificationJson.AppendBool(sb, ref itemFirst, "activeInHierarchy", instance.ActiveInHierarchy);
            ProbeVerificationJson.AppendBool(sb, ref itemFirst, "componentEnabled", instance.ComponentEnabled);
            ProbeVerificationJson.AppendBool(sb, ref itemFirst, "showing", instance.Showing);
            ProbeVerificationJson.AppendBool(sb, ref itemFirst, "rendererEnabled", instance.RendererEnabled);
            ProbeVerificationJson.AppendBool(sb, ref itemFirst, "rendererVisible", instance.RendererVisible);
            ProbeVerificationJson.AppendBool(sb, ref itemFirst, "hasCollision", instance.HasCollision);
            ProbeVerificationJson.AppendBool(sb, ref itemFirst, "collisionEnabled", instance.CollisionEnabled);
            ProbeVerificationJson.AppendBool(sb, ref itemFirst, "eligible", instance.Eligible);
            ProbeVerificationJson.AppendString(sb, ref itemFirst, "excludedReason", instance.ExcludedReason);
            sb.Append('}');
        }
        sb.Append(']');
        return sb.ToString();
    }

    internal static List<RelicFieldLiveInstance> EligibleOrAllOrdered(RelicFieldObservation observation)
    {
        List<RelicFieldLiveInstance> all = new List<RelicFieldLiveInstance>(observation.Instances);
        all.Sort((a, b) => string.CompareOrdinal(a.Identity.Key, b.Identity.Key));
        return all;
    }
}
