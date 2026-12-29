using System;
using System.Globalization;
using System.Text;

namespace Blasphemous.Framework.Stats.TestMod.RelicVerification;

/// <summary>
/// Game-independent boundary of the Relic verification scenario. The Unity adapter reads live
/// Relics and engine flags and requests the framework's public in-place override methods; this
/// session decides when a change may be requested and builds the structured evidence line.
/// </summary>
internal interface IRelicVerificationIO
{
    RelicVerificationObservation Observe();

    RelicVerificationOperationResult ApplyOverride();

    RelicVerificationOperationResult RevertOverride();
}

internal sealed class RelicVerificationOperationResult
{
    internal bool Succeeded;
    internal string Error = string.Empty;

    internal static RelicVerificationOperationResult Ok()
    {
        return new RelicVerificationOperationResult { Succeeded = true };
    }

    internal static RelicVerificationOperationResult Failed(string error)
    {
        return new RelicVerificationOperationResult { Succeeded = false, Error = error ?? string.Empty };
    }
}

/// <summary>
/// One read-only observation of the scenario target: ownership and equip state, the ItemFlag data
/// snapshot taken through a fresh <c>InventoryItemData</c>, and the two engine flag values.
/// </summary>
internal sealed class RelicVerificationObservation
{
    internal bool InventoryReady;
    internal bool Owned;
    internal bool Equipped;
    internal int ItemFlagCount;
    internal string FlagName = string.Empty;
    internal bool FlagsRead;
    internal bool RevealFlag;
    internal bool TestFlag;
    internal string Error = string.Empty;

    internal bool Matches(RelicVerificationObservation? expected)
    {
        if (expected == null) return false;
        return InventoryReady == expected.InventoryReady
            && Owned == expected.Owned
            && Equipped == expected.Equipped
            && ItemFlagCount == expected.ItemFlagCount
            && string.Equals(FlagName ?? string.Empty, expected.FlagName ?? string.Empty, StringComparison.Ordinal)
            && FlagsRead == expected.FlagsRead
            && RevealFlag == expected.RevealFlag
            && TestFlag == expected.TestFlag
            && string.Equals(Error ?? string.Empty, expected.Error ?? string.Empty, StringComparison.Ordinal);
    }
}

internal sealed class RelicVerificationOutcome
{
    internal string Action = string.Empty;
    internal string Status = string.Empty;
    internal bool Match;
    internal string EvidenceLine = string.Empty;
    internal string ConsoleLine = string.Empty;
}

/// <summary>
/// Static Relic ItemFlag reference data reported by the harness. Values come from verified static
/// docs (docs/engineering/values/relics.md); nothing here is a runtime or gameplay observation.
/// </summary>
internal static class RelicVerificationCatalog
{
    internal const string Schema = "stats-relic-verification/1";
    internal const string Marker = "[StatsRelic]";
    internal const string ScenarioId = "relic_itemflag_reveal_faith";
    internal const string RelicId = "RE01";
    internal const string BaselineFlagName = "REVEAL_FAITH_PLATFORMS";
    internal const string TestFlagName = "TESTMOD_RELIC_VERIFY_REVEAL_FAITH";
    internal const string ConsumerId = "FaithPlatform";
    internal const string ConsumerSource = "Tools/Level/Actionables/FaithPlatform.cs";
    internal const string WritePath = "InventoryItemData.effectOverrides/ItemFlag-in-place";
    internal const string ClaimScope = "data-and-engine-flag-state-only";
    internal const string DataSource = "verified-static-docs:docs/engineering/values/relics.md";

    internal static string BuildConsumerJson()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        RelicVerificationJson.AppendString(sb, ref first, "id", ConsumerId);
        RelicVerificationJson.AppendString(sb, ref first, "source", ConsumerSource);
        RelicVerificationJson.AppendString(sb, ref first, "flag", BaselineFlagName);
        sb.Append('}');
        return sb.ToString();
    }

    internal static string BuildLine(string owner)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(Marker).Append(' ');
        sb.Append('{');
        bool first = true;
        RelicVerificationJson.AppendString(sb, ref first, "schema", Schema);
        RelicVerificationJson.AppendString(sb, ref first, "owner", owner ?? string.Empty);
        RelicVerificationJson.AppendString(sb, ref first, "action", "catalog");
        RelicVerificationJson.AppendString(sb, ref first, "status", "STATIC_REFERENCE_DATA_ONLY");
        RelicVerificationJson.AppendString(sb, ref first, "claimScope", ClaimScope);
        RelicVerificationJson.AppendBool(sb, ref first, "gameplayEffectVerified", false);
        RelicVerificationJson.AppendString(sb, ref first, "dataSource", DataSource);
        RelicVerificationJson.AppendRaw(sb, ref first, "relics", BuildRelicsJson());
        sb.Append('}');
        return sb.ToString();
    }

    private static string BuildRelicsJson()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('[');
        sb.Append(BuildRow(
            "RE01",
            BaselineFlagName,
            ConsumerId,
            "gameplay-consumer-documented",
            "gameplay-flag-consumer",
            "exclusive-activate-observe-revert-scenario",
            "Only Relic ItemFlag with a documented gameplay consumer (FaithPlatform listens for REVEAL_FAITH_PLATFORMS). The scenario exercises in-place ItemFlag data and engine flag values only; platform collision and gameplay are not exercised or claimed."));
        sb.Append(',');
        sb.Append(BuildRow(
            "RE02",
            "INCORRUPT_HAND_BELL",
            "none-found",
            "no-consumer-found",
            "engine-state-only-no-consumer",
            "reported-only-no-mutation",
            "No consumer was found for INCORRUPT_HAND_BELL (GAP-REL-02): engine-state-only flag data. IncorruptHandBell behavior is driven by its own component fields, not this flag. Not mutated; no gameplay effect is exercised or claimed."));
        sb.Append(',');
        sb.Append(BuildRow(
            "RE03",
            string.Empty,
            "none",
            "empty-name-no-op",
            "empty-name-inert-data",
            "reported-only-no-mutation",
            "Empty flagName (\"\"): EventManager.SetFlag returns early for an empty id; the ItemFlag still reports applied without creating or changing a flag. Inert data; not mutated; no gameplay effect is exercised or claimed."));
        sb.Append(',');
        sb.Append(BuildRow(
            "RE07",
            string.Empty,
            "none",
            "empty-name-no-op",
            "empty-name-inert-data",
            "reported-only-no-mutation",
            "Empty flagName (\"\"): EventManager.SetFlag returns early for an empty id; the ItemFlag still reports applied without creating or changing a flag. Inert data; not mutated; no gameplay effect is exercised or claimed."));
        sb.Append(']');
        return sb.ToString();
    }

    private static string BuildRow(
        string relicId,
        string serializedFlagName,
        string consumer,
        string consumerStatus,
        string classification,
        string harnessHandling,
        string note)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        RelicVerificationJson.AppendString(sb, ref first, "relicId", relicId);
        RelicVerificationJson.AppendString(sb, ref first, "serializedFlagName", serializedFlagName);
        RelicVerificationJson.AppendString(sb, ref first, "consumer", consumer);
        RelicVerificationJson.AppendString(sb, ref first, "consumerStatus", consumerStatus);
        RelicVerificationJson.AppendString(sb, ref first, "classification", classification);
        RelicVerificationJson.AppendString(sb, ref first, "harnessHandling", harnessHandling);
        RelicVerificationJson.AppendBool(sb, ref first, "gameplayEffectVerified", false);
        RelicVerificationJson.AppendString(sb, ref first, "note", note);
        sb.Append('}');
        return sb.ToString();
    }
}

/// <summary>
/// Deterministic state machine for the explicit activate, observe, revert and reset commands.
/// It never writes to the game directly: all live reads and mutations go through
/// <see cref="IRelicVerificationIO"/>, and every outcome carries one single-line JSON evidence
/// record prefixed by <see cref="RelicVerificationCatalog.Marker"/>.
/// </summary>
internal sealed class RelicVerificationSession
{
    private readonly IRelicVerificationIO _io;
    private readonly string _owner;
    private RelicVerificationObservation? _baseline;
    private RelicVerificationObservation? _patched;
    private RelicVerificationObservation? _reverted;
    private bool _active;

    internal RelicVerificationSession(IRelicVerificationIO io, string owner)
    {
        _io = io ?? throw new ArgumentNullException("io");
        _owner = owner ?? string.Empty;
    }

    internal bool IsActive
    {
        get { return _active; }
    }

    internal static RelicVerificationObservation ExpectedBaseline()
    {
        return new RelicVerificationObservation
        {
            InventoryReady = true,
            Owned = true,
            Equipped = true,
            ItemFlagCount = 1,
            FlagName = RelicVerificationCatalog.BaselineFlagName,
            FlagsRead = true,
            RevealFlag = true,
            TestFlag = false,
            Error = string.Empty
        };
    }

    internal static RelicVerificationObservation ExpectedPatched()
    {
        return new RelicVerificationObservation
        {
            InventoryReady = true,
            Owned = true,
            Equipped = true,
            ItemFlagCount = 1,
            FlagName = RelicVerificationCatalog.TestFlagName,
            FlagsRead = true,
            RevealFlag = false,
            TestFlag = true,
            Error = string.Empty
        };
    }

    internal RelicVerificationOutcome Activate()
    {
        if (_active)
        {
            RelicVerificationObservation current = SafeObserve();
            bool activeMatch = current.Matches(ExpectedPatched());
            string activeStatus = activeMatch ? "ALREADY_ACTIVE_PATCH_OBSERVED" : "ALREADY_ACTIVE_PATCH_MISMATCH";
            return BuildOutcome("activate", activeStatus, _baseline, _patched, _reverted,
                ExpectedPatched(), current, activeMatch, string.Empty,
                "No override was applied again; the already-active scenario was observed only.");
        }

        RelicVerificationObservation baseline = SafeObserve();
        string? refusal = ActivationRefusal(baseline);
        if (refusal != null)
        {
            return BuildOutcome("activate", refusal, baseline, null, null,
                ExpectedBaseline(), baseline, false, string.Empty,
                "Activation refused before any game change; no override was applied.");
        }

        _baseline = baseline;
        RelicVerificationOperationResult apply = SafeApply();
        _active = true;
        RelicVerificationObservation patched = SafeObserve();
        _patched = patched;
        _reverted = null;
        bool patchedMatch = patched.Matches(ExpectedPatched());
        string appliedStatus;
        if (!apply.Succeeded)
        {
            appliedStatus = patchedMatch ? "APPLIED_CALL_FAILED_PATCH_OBSERVED" : "APPLIED_CALL_FAILED";
        }
        else
        {
            appliedStatus = patchedMatch ? "APPLIED_PATCH_OBSERVED" : "APPLIED_PATCH_MISMATCH";
        }
        return BuildOutcome("activate", appliedStatus, _baseline, patched, null,
            ExpectedPatched(), patched, patchedMatch, apply.Error,
            "In-place override requested through InventoryItemData.SetValueToAllTargets; ItemFlag data and engine flag values are observed, gameplay effect is not.");
    }

    internal RelicVerificationOutcome Observe()
    {
        return ReadOnlyObservation("observe");
    }

    internal RelicVerificationOutcome Status()
    {
        return ReadOnlyObservation("status");
    }

    internal RelicVerificationOutcome Revert()
    {
        if (!_active)
        {
            RelicVerificationObservation live = SafeObserve();
            bool baselineMatch = live.Matches(ExpectedBaseline());
            string inactiveStatus = baselineMatch ? "ALREADY_BASELINE" : "INACTIVE_LIVE_STATE_MISMATCH";
            return BuildOutcome("revert", inactiveStatus, _baseline ?? live, _patched, _reverted,
                ExpectedBaseline(), live, baselineMatch, string.Empty,
                "No override is active in this harness; RevertValueToAllTargets was not called.");
        }

        RelicVerificationOperationResult result = SafeRevert();
        RelicVerificationObservation reverted = SafeObserve();
        RelicVerificationObservation expectedBaseline = _baseline ?? ExpectedBaseline();
        bool restored = reverted.Matches(expectedBaseline);
        _reverted = reverted;
        if (result.Succeeded) _active = false;
        string status;
        if (!result.Succeeded)
        {
            status = restored ? "REVERT_CALL_FAILED_BASELINE_OBSERVED" : "REVERT_CALL_FAILED";
        }
        else
        {
            status = restored ? "REVERTED_BASELINE_RESTORED" : "REVERTED_BASELINE_MISMATCH";
        }
        return BuildOutcome("revert", status, _baseline, _patched, reverted,
            expectedBaseline, reverted, restored, result.Error,
            "Revert requested through InventoryItemData.RevertValueToAllTargets; expected values are the captured baseline observations.");
    }

    internal RelicVerificationOutcome Reset()
    {
        if (_active)
        {
            RelicVerificationOperationResult result = SafeRevert();
            RelicVerificationObservation reverted = SafeObserve();
            RelicVerificationObservation expectedBaseline = _baseline ?? ExpectedBaseline();
            bool restored = reverted.Matches(expectedBaseline);
            _reverted = reverted;
            string status;
            if (!result.Succeeded)
            {
                status = restored ? "RESET_REVERT_CALL_FAILED_BASELINE_OBSERVED" : "RESET_REVERT_CALL_FAILED";
            }
            else
            {
                status = restored ? "RESET_REVERTED_BASELINE_RESTORED" : "RESET_REVERTED_BASELINE_MISMATCH";
            }
            // A reported revert failure can leave the override applied. Keep the session active and
            // its history intact so "revert" or "reset" can retry through the retained patch DTO.
            // Once the revert call reports success, the applier has released its captured state even
            // if the live observation still differs from the baseline.
            if (result.Succeeded) _active = false;
            RelicVerificationOutcome outcome = BuildOutcome("reset", status, _baseline, _patched, reverted,
                expectedBaseline, reverted, restored, result.Error,
                result.Succeeded
                    ? "Reset requested a revert of the active in-place override, then cleared harness history."
                    : "Reset did not clear harness history because the revert call reported failure; harness state is retained so revert can be retried.");
            if (result.Succeeded) ClearHistory();
            return outcome;
        }

        RelicVerificationObservation live = SafeObserve();
        bool baselineMatch = live.Matches(ExpectedBaseline());
        string inactiveStatus = baselineMatch ? "RESET_ALREADY_BASELINE" : "RESET_INACTIVE_LIVE_STATE_MISMATCH";
        RelicVerificationOutcome inactiveOutcome = BuildOutcome("reset", inactiveStatus, live, null, null,
            ExpectedBaseline(), live, baselineMatch, string.Empty,
            "No override is active in this harness; reset only cleared harness history and confirmed the live baseline observation.");
        ClearHistory();
        return inactiveOutcome;
    }

    private RelicVerificationOutcome ReadOnlyObservation(string action)
    {
        RelicVerificationObservation current = SafeObserve();
        if (_active)
        {
            bool patchedMatch = current.Matches(ExpectedPatched());
            string activeStatus;
            if (action == "status")
            {
                activeStatus = patchedMatch ? "ACTIVE_EXPECTED_OBSERVED" : "ACTIVE_MISMATCH";
            }
            else
            {
                activeStatus = patchedMatch ? "ACTIVE_PATCH_OBSERVED" : "ACTIVE_PATCH_MISMATCH";
            }
            return BuildOutcome(action, activeStatus, _baseline, _patched, _reverted,
                ExpectedPatched(), current, patchedMatch, string.Empty,
                "Read-only observation; no game change was requested.");
        }

        if (_baseline == null) _baseline = current;
        bool baselineMatch = current.Matches(ExpectedBaseline());
        string inactiveStatus;
        if (action == "status")
        {
            inactiveStatus = baselineMatch ? "INACTIVE_BASELINE_OBSERVED" : "INACTIVE_MISMATCH";
        }
        else
        {
            inactiveStatus = baselineMatch ? "BASELINE_OBSERVED" : "BASELINE_MISMATCH";
        }
        return BuildOutcome(action, inactiveStatus, _baseline, _patched, _reverted,
            ExpectedBaseline(), current, baselineMatch, string.Empty,
            "Read-only observation; no game change was requested.");
    }

    private static string? ActivationRefusal(RelicVerificationObservation observation)
    {
        if (!observation.InventoryReady) return "ACTIVATE_REFUSED_INVENTORY_UNAVAILABLE";
        if (!string.IsNullOrEmpty(observation.Error)) return "ACTIVATE_REFUSED_OBSERVATION_ERROR";
        if (!observation.Owned) return "ACTIVATE_REFUSED_NOT_OWNED";
        if (!observation.Equipped) return "ACTIVATE_REFUSED_NOT_EQUIPPED";
        if (observation.ItemFlagCount != 1) return "ACTIVATE_REFUSED_ITEMFLAG_COUNT";
        if (!observation.FlagsRead) return "ACTIVATE_REFUSED_FLAGS_UNREADABLE";
        if (!string.Equals(observation.FlagName ?? string.Empty, RelicVerificationCatalog.BaselineFlagName, StringComparison.Ordinal))
            return "ACTIVATE_REFUSED_FLAGNAME_NOT_BASELINE";
        if (!observation.RevealFlag) return "ACTIVATE_REFUSED_REVEAL_FLAG_NOT_SET";
        if (observation.TestFlag) return "ACTIVATE_REFUSED_TEST_FLAG_ALREADY_SET";
        return null;
    }

    private RelicVerificationObservation SafeObserve()
    {
        try
        {
            RelicVerificationObservation? observation = _io.Observe();
            if (observation == null) return new RelicVerificationObservation { Error = "MissingObservation" };
            return observation;
        }
        catch (Exception ex)
        {
            return new RelicVerificationObservation { Error = Describe(ex) };
        }
    }

    private RelicVerificationOperationResult SafeApply()
    {
        try
        {
            return _io.ApplyOverride() ?? RelicVerificationOperationResult.Failed("MissingApplyResult");
        }
        catch (Exception ex)
        {
            return RelicVerificationOperationResult.Failed(Describe(ex));
        }
    }

    private RelicVerificationOperationResult SafeRevert()
    {
        try
        {
            return _io.RevertOverride() ?? RelicVerificationOperationResult.Failed("MissingRevertResult");
        }
        catch (Exception ex)
        {
            return RelicVerificationOperationResult.Failed(Describe(ex));
        }
    }

    private static string Describe(Exception ex)
    {
        return ex.GetType().Name + ":" + (ex.Message ?? string.Empty);
    }

    private void ClearHistory()
    {
        _baseline = null;
        _patched = null;
        _reverted = null;
        _active = false;
    }

    private RelicVerificationOutcome BuildOutcome(
        string action,
        string status,
        RelicVerificationObservation? baseline,
        RelicVerificationObservation? patched,
        RelicVerificationObservation? reverted,
        RelicVerificationObservation expected,
        RelicVerificationObservation actual,
        bool match,
        string operationError,
        string note)
    {
        string evidenceLine = RelicVerificationJson.BuildEvidenceLine(
            _owner, action, status, baseline, patched, reverted, expected, actual, match, operationError, note);
        string consoleLine = "[statstest] relic " + action + ": status=" + status
            + " scenario=" + RelicVerificationCatalog.ScenarioId
            + " relic=" + RelicVerificationCatalog.RelicId
            + " claim=" + RelicVerificationCatalog.ClaimScope
            + " evidence=" + RelicVerificationCatalog.Marker + " JSON in BepInEx log";
        return new RelicVerificationOutcome
        {
            Action = action,
            Status = status,
            Match = match,
            EvidenceLine = evidenceLine,
            ConsoleLine = consoleLine
        };
    }
}

internal static class RelicVerificationJson
{
    internal static string Quote(string? value)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('"');
        if (value != null)
        {
            for (int index = 0; index < value.Length; index++)
            {
                char current = value[index];
                switch (current)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (current < 0x20 || current == '\u2028' || current == '\u2029')
                        {
                            sb.Append("\\u").Append(((int)current).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(current);
                        }
                        break;
                }
            }
        }
        sb.Append('"');
        return sb.ToString();
    }

    internal static void AppendString(StringBuilder sb, ref bool first, string name, string? value)
    {
        if (!first) sb.Append(',');
        first = false;
        sb.Append(Quote(name)).Append(':').Append(Quote(value));
    }

    internal static void AppendBool(StringBuilder sb, ref bool first, string name, bool value)
    {
        if (!first) sb.Append(',');
        first = false;
        sb.Append(Quote(name)).Append(':').Append(value ? "true" : "false");
    }

    internal static void AppendInt(StringBuilder sb, ref bool first, string name, int value)
    {
        if (!first) sb.Append(',');
        first = false;
        sb.Append(Quote(name)).Append(':').Append(value.ToString(CultureInfo.InvariantCulture));
    }

    internal static void AppendRaw(StringBuilder sb, ref bool first, string name, string rawJson)
    {
        if (!first) sb.Append(',');
        first = false;
        sb.Append(Quote(name)).Append(':').Append(rawJson);
    }

    internal static string ObservationJson(RelicVerificationObservation? observation)
    {
        if (observation == null) return "null";
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        AppendBool(sb, ref first, "inventoryReady", observation.InventoryReady);
        AppendBool(sb, ref first, "owned", observation.Owned);
        AppendBool(sb, ref first, "equipped", observation.Equipped);
        AppendInt(sb, ref first, "itemFlagCount", observation.ItemFlagCount);
        AppendString(sb, ref first, "flagName", observation.FlagName ?? string.Empty);
        AppendBool(sb, ref first, "flagsRead", observation.FlagsRead);
        AppendBool(sb, ref first, "revealFlag", observation.RevealFlag);
        AppendBool(sb, ref first, "testFlag", observation.TestFlag);
        AppendString(sb, ref first, "error", observation.Error ?? string.Empty);
        sb.Append('}');
        return sb.ToString();
    }

    internal static string BuildEvidenceLine(
        string owner,
        string action,
        string status,
        RelicVerificationObservation? baseline,
        RelicVerificationObservation? patched,
        RelicVerificationObservation? reverted,
        RelicVerificationObservation expected,
        RelicVerificationObservation actual,
        bool match,
        string operationError,
        string note)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(RelicVerificationCatalog.Marker).Append(' ');
        sb.Append('{');
        bool first = true;
        AppendString(sb, ref first, "schema", RelicVerificationCatalog.Schema);
        AppendString(sb, ref first, "owner", owner ?? string.Empty);
        AppendString(sb, ref first, "scenario", RelicVerificationCatalog.ScenarioId);
        AppendString(sb, ref first, "action", action);
        AppendString(sb, ref first, "status", status);
        AppendString(sb, ref first, "relicId", RelicVerificationCatalog.RelicId);
        AppendRaw(sb, ref first, "consumer", RelicVerificationCatalog.BuildConsumerJson());
        AppendString(sb, ref first, "overrideFlagName", RelicVerificationCatalog.TestFlagName);
        AppendString(sb, ref first, "writePath", RelicVerificationCatalog.WritePath);
        AppendString(sb, ref first, "claimScope", RelicVerificationCatalog.ClaimScope);
        AppendBool(sb, ref first, "gameplayEffectVerified", false);
        AppendBool(sb, ref first, "match", match);
        AppendRaw(sb, ref first, "expected", ObservationJson(expected));
        AppendRaw(sb, ref first, "actual", ObservationJson(actual));
        AppendRaw(sb, ref first, "baseline", ObservationJson(baseline));
        AppendRaw(sb, ref first, "patched", ObservationJson(patched));
        AppendRaw(sb, ref first, "reverted", ObservationJson(reverted));
        AppendString(sb, ref first, "operationError", operationError ?? string.Empty);
        AppendString(sb, ref first, "note", note ?? string.Empty);
        sb.Append('}');
        return sb.ToString();
    }
}
