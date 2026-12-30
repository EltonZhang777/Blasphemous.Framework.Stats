using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;

namespace Blasphemous.Framework.Stats.TestMod.RelicVerification;

/// <summary>
/// Deterministic, test-only evidence protocol for the named Relic gates and TileableGeo fields.
/// It records reads and explicit player reports, registers ordinary RelicMechanicsPatch objects,
/// and never equips, grants, saves, teleports, mutates components, or activates a patch itself.
/// </summary>
internal sealed class RelicGateScenario
{
    private const string Prefix = "[StatsCheck] scenario=relicgate";
    private static readonly string[] Phases = { "baseline", "patched", "reverted" };
    private static readonly string[] Outcomes = { "blocked", "passed" };
    private static readonly string[] TileOutcomes = { "hidden", "shown" };
    private static readonly string[] RuleStates = { "rule-inactive", "rule-active" };

    private readonly IRelicGateScenarioGameIO _io;
    private readonly Func<RelicMechanicsPatch, string?> _registerPatch;
    private readonly string _owner;
    private readonly Dictionary<string, GateProgress> _gates = new Dictionary<string, GateProgress>(StringComparer.Ordinal);
    private readonly Dictionary<string, TileProgress> _tiles = new Dictionary<string, TileProgress>(StringComparer.Ordinal);
    private readonly List<string> _registrationRequests = new List<string>();
    private readonly HashSet<string> _registrationReturned = new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _registrationErrors = new Dictionary<string, string>(StringComparer.Ordinal);
    private bool _staticRegistrationAttempted;
    private int _instanceSequence;
    private TileSelection? _selectedTile;

    internal RelicGateScenario(
        IRelicGateScenarioGameIO io,
        Func<RelicMechanicsPatch, string?> registerPatch,
        string owner)
    {
        _io = io ?? throw new ArgumentNullException(nameof(io));
        _registerPatch = registerPatch ?? throw new ArgumentNullException(nameof(registerPatch));
        _owner = owner ?? string.Empty;
    }

    internal IList<string> RegistrationRequests
    {
        get { return _registrationRequests.AsReadOnly(); }
    }

    internal IDictionary<string, string> RegistrationErrors
    {
        get { return _registrationErrors; }
    }

    internal string? SelectedTileIdentity
    {
        get { return _selectedTile == null ? null : _selectedTile.Identity; }
    }

    /// <summary>
    /// Requests the fixed test-only patches exactly once. Returning from
    /// ModServiceProvider.RegisterStatsPatch is the strongest observation available to TestMod;
    /// acceptance and activation remain operator-visible through statspatch list.
    /// </summary>
    internal void RegisterStaticPatches()
    {
        if (_staticRegistrationAttempted) return;
        _staticRegistrationAttempted = true;
        foreach (RelicGateScenarioTarget target in RelicGateScenarioCatalog.Gates)
        {
            RequestRegistration(RelicGatePatchFactory.Gate(target));
        }
        RequestRegistration(RelicGatePatchFactory.TileAffected());
        RequestRegistration(RelicGatePatchFactory.TileRadiusDefault());
        RequestRegistration(RelicGatePatchFactory.TileEquipped());
    }

    private string? RequestRegistration(RelicMechanicsPatch patch)
    {
        string name = patch.name;
        _registrationRequests.Add(name);
        try
        {
            string? error = _registerPatch(patch);
            if (string.IsNullOrEmpty(error))
            {
                _registrationReturned.Add(name);
                _registrationErrors.Remove(name);
                return null;
            }
            _registrationErrors[name] = error!;
            return error;
        }
        catch (Exception ex)
        {
            string error = ex.GetType().Name + ": " + ex.Message;
            _registrationErrors[name] = error;
            return error;
        }
    }

    private string RegistrationToken(string patchName)
    {
        string error;
        if (_registrationErrors.TryGetValue(patchName, out error))
        {
            return "request-failed:" + RelicGateScenarioText.Clean(error);
        }
        return _registrationReturned.Contains(patchName)
            ? RelicGateScenarioProtocol.RegistrationEvidence
            : "not-requested";
    }

    private RelicGateScenarioResult Reject(string action, string reason, string detail)
    {
        string facts = "reason=" + reason + " detail=\"" + RelicGateScenarioText.Clean(detail) + "\"";
        return Make(action, "REJECTED", facts, "rejected reason=" + reason, false);
    }

    internal RelicGateScenarioResult RejectCommand(string detail)
    {
        return Reject("command", "INVALID_ARGUMENTS", detail);
    }

    private RelicGateScenarioResult Make(
        string action,
        string status,
        string facts,
        string console,
        bool accepted,
        IEnumerable<string>? details = null)
    {
        string evidence = Prefix + " action=" + action + " status=" + status
            + " owner=\"" + RelicGateScenarioText.Clean(_owner) + "\" " + facts
            + " classification=" + RelicGateScenarioProtocol.Classification
            + " gameplayEffectVerified=false";
        List<string> lines = new List<string> { evidence };
        if (details != null) lines.AddRange(details);
        string consoleLine = "[relicgate] " + action + ": " + status + " " + console
            + " | gameplayEffectVerified=false";
        return new RelicGateScenarioResult(status, lines.ToArray(), consoleLine, accepted);
    }

    private static string DetailLine(string facts)
    {
        return Prefix + " action=detail " + facts
            + " classification=" + RelicGateScenarioProtocol.Classification
            + " gameplayEffectVerified=false";
    }

    internal RelicGateScenarioResult List()
    {
        List<string> details = new List<string>();
        int index = 0;
        foreach (RelicGateScenarioTarget target in RelicGateScenarioCatalog.Gates)
        {
            details.Add(DetailLine(
                "kind=gate index=" + index.ToString(CultureInfo.InvariantCulture)
                + " gateId=" + target.GateId + " scene=" + target.SceneId
                + " consumer=\"" + target.ConsumerIdentity + "\" item=" + target.ItemId
                + " actionKind=" + target.Action + " patch=" + target.PatchName
                + " registration=" + RegistrationToken(target.PatchName)
                + " expectedVanillaOutcome=" + (target.RequiredRule == "RE04" ? "blocked-without-equipped-RE04" : "blocked-without-owned-RE03")
                + " forcedOutcome=passed"));
            index++;
        }
        foreach (string scenario in RelicGateScenarioCatalog.TileScenarios)
        {
            string patchName = scenario == RelicGateScenarioCatalog.TileRadiusInstance
                ? RelicGateScenarioCatalog.DynamicRadiusPrefix + "NN (requested on baseline)"
                : PatchNameForTileScenario(scenario);
            details.Add(DetailLine(
                "kind=tileableScenario index=" + index.ToString(CultureInfo.InvariantCulture)
                + " scenario=" + scenario + " patch=" + patchName
                + " registration=" + (scenario == RelicGateScenarioCatalog.TileRadiusInstance
                    ? "requested-on-baseline"
                    : RegistrationToken(patchName))
                + " family=" + RelicFieldIds.TileableGeo));
            index++;
        }
        string facts = "gateCount=8 tileableScenarioCount=4 ruleActivationState=operator-managed-not-read-by-testmod"
            + " registrationEvidence=" + RelicGateScenarioProtocol.RegistrationEvidence;
        return Make("list", "OK", facts, "8 gates, 4 tileable scenarios; full catalog in BepInEx log", true, details);
    }

    internal RelicGateScenarioResult Status()
    {
        List<string> details = new List<string>();
        int gateBaselines = 0;
        int gatePatched = 0;
        int gateComplete = 0;
        foreach (RelicGateScenarioTarget target in RelicGateScenarioCatalog.Gates)
        {
            GateProgress? progress;
            _gates.TryGetValue(target.GateId, out progress);
            string phaseState = progress == null
                ? "NOT_STARTED"
                : progress.Reverted != null
                    ? "COMPLETE_NOT_GAMEPLAY_PASS comparison=" + (GateComparison(progress) ? "EXPECTED_SEQUENCE_REPORTED" : "REPORTED_SEQUENCE_MISMATCH")
                    : progress.Patched != null ? "PATCHED_RECORDED_PENDING_REVERTED" : "BASELINE_RECORDED_PENDING_PATCHED";
            if (progress != null && progress.Baseline != null) gateBaselines++;
            if (progress != null && progress.Patched != null) gatePatched++;
            if (progress != null && progress.Reverted != null) gateComplete++;
            string reports = progress == null
                ? "baselineReported=none patchedReported=none revertedReported=none"
                : "baselineReported=" + (progress.Baseline == null ? "none" : progress.Baseline.ReportedOutcome)
                    + " patchedReported=" + (progress.Patched == null ? "none" : progress.Patched.ReportedOutcome)
                    + " revertedReported=" + (progress.Reverted == null ? "none" : progress.Reverted.ReportedOutcome);
            details.Add(DetailLine(
                "kind=gateStatus gateId=" + target.GateId + " state=" + phaseState
                + " patch=" + target.PatchName + " " + reports
                + " gameplayEffectVerified=false"));
        }
        int tileBaselines = 0;
        int tilePatched = 0;
        int tileComplete = 0;
        foreach (string scenario in RelicGateScenarioCatalog.TileScenarios)
        {
            TileProgress? progress;
            _tiles.TryGetValue(scenario, out progress);
            string phaseState = progress == null
                ? "NOT_STARTED"
                : progress.Reverted != null
                    ? "COMPLETE_NOT_GAMEPLAY_PASS comparison=" + (TileComparison(progress) ? "EXPECTED_SEQUENCE_REPORTED" : "REPORTED_SEQUENCE_MISMATCH")
                    : progress.Patched != null ? "PATCHED_RECORDED_PENDING_REVERTED" : "BASELINE_RECORDED_PENDING_PATCHED";
            if (progress != null && progress.Baseline != null) tileBaselines++;
            if (progress != null && progress.Patched != null) tilePatched++;
            if (progress != null && progress.Reverted != null) tileComplete++;
            string reports = progress == null
                ? "baselineReported=none patchedReported=none revertedReported=none"
                : "baselineReported=" + (progress.Baseline == null ? "none" : progress.Baseline.ReportedOutcome)
                    + " patchedReported=" + (progress.Patched == null ? "none" : progress.Patched.ReportedOutcome)
                    + " revertedReported=" + (progress.Reverted == null ? "none" : progress.Reverted.ReportedOutcome);
            details.Add(DetailLine(
                "kind=tileableStatus scenario=" + scenario + " state=" + phaseState
                + " patch=" + (progress == null || string.IsNullOrEmpty(progress.PatchName) ? "not-selected" : progress.PatchName)
                + " " + reports + " gameplayEffectVerified=false"));
        }
        string selection = _selectedTile == null
            ? "selectedTile=none"
            : "selectedTile=\"" + RelicGateScenarioText.Clean(_selectedTile.Identity) + "\"";
        string facts = "gateBaselines=" + gateBaselines.ToString(CultureInfo.InvariantCulture)
            + " gatePatched=" + gatePatched.ToString(CultureInfo.InvariantCulture)
            + " gateComplete=" + gateComplete.ToString(CultureInfo.InvariantCulture)
            + " gateTotal=8 tileBaselines=" + tileBaselines.ToString(CultureInfo.InvariantCulture)
            + " tilePatched=" + tilePatched.ToString(CultureInfo.InvariantCulture)
            + " tileComplete=" + tileComplete.ToString(CultureInfo.InvariantCulture)
            + " tileTotal=4 " + selection + " " + TileRegistrationSummary();
        return Make(
            "status",
            "REPORTED",
            facts,
            "gates " + gateComplete + "/8 complete, tileables " + tileComplete + "/4 complete; evidence only, not gameplay pass",
            true,
            details);
    }

    private string TileRegistrationSummary()
    {
        return "fixedTileRegistrations=" + string.Join(",", new[]
        {
            RelicGateScenarioCatalog.PatchAffected + ":" + RegistrationStateForSummary(RelicGateScenarioCatalog.PatchAffected),
            RelicGateScenarioCatalog.PatchRadiusDefault + ":" + RegistrationStateForSummary(RelicGateScenarioCatalog.PatchRadiusDefault),
            RelicGateScenarioCatalog.PatchEquipped + ":" + RegistrationStateForSummary(RelicGateScenarioCatalog.PatchEquipped)
        }.ToArray()) + " instanceRegistrationRequests=" + _instanceSequence.ToString(CultureInfo.InvariantCulture);
    }

    private string RegistrationStateForSummary(string name)
    {
        string error;
        if (_registrationErrors.TryGetValue(name, out error)) return "request-failed";
        return _registrationReturned.Contains(name) ? "request-returned-unconfirmed" : "not-requested";
    }

    internal RelicGateScenarioResult Reset()
    {
        int gates = _gates.Count;
        int tiles = _tiles.Count;
        _gates.Clear();
        _tiles.Clear();
        _selectedTile = null;
        return Make(
            "reset",
            "RESET",
            "clearedGateProgress=" + gates.ToString(CultureInfo.InvariantCulture)
                + " clearedTileProgress=" + tiles.ToString(CultureInfo.InvariantCulture)
                + " patchRegistrationRetained=true ruleActivationRetained=true statspatchChanges=none inventoryWrites=none",
            "cleared local evidence only; registered patches and real rule activation were not changed",
            true);
    }

    private static string NormalizeToken(string? value)
    {
        return (value ?? string.Empty).Trim().ToLowerInvariant();
    }

    private static bool Contains(string[] values, string token)
    {
        return Array.IndexOf(values, token) >= 0;
    }

    private static string PatchNameForTileScenario(string scenario)
    {
        switch (scenario)
        {
            case RelicGateScenarioCatalog.TileAffected: return RelicGateScenarioCatalog.PatchAffected;
            case RelicGateScenarioCatalog.TileRadiusDefault: return RelicGateScenarioCatalog.PatchRadiusDefault;
            case RelicGateScenarioCatalog.TileEquipped: return RelicGateScenarioCatalog.PatchEquipped;
            default: return string.Empty;
        }
    }

    internal RelicGateScenarioResult RecordGate(
        string gateId,
        string phaseValue,
        string reportedValue,
        string ruleStateValue)
    {
        const string action = "gate";
        RelicGateScenarioTarget? target;
        if (!RelicGateScenarioCatalog.TryFindGate(gateId ?? string.Empty, out target) || target == null)
        {
            return Reject(action, "UNKNOWN_GATE", "gateId must be one of the eight exact catalog identifiers; run relicgate list");
        }
        string phase = NormalizeToken(phaseValue);
        string reported = NormalizeToken(reportedValue);
        string ruleState = NormalizeToken(ruleStateValue);
        if (!Contains(Phases, phase)) return Reject(action, "UNKNOWN_PHASE", "phase must be baseline, patched, or reverted");
        if (!Contains(Outcomes, reported)) return Reject(action, "UNKNOWN_OUTCOME", "reported outcome must be blocked or passed");
        if (!Contains(RuleStates, ruleState)) return Reject(action, "UNKNOWN_RULE_STATE", "rule state must be rule-inactive or rule-active");
        string expectedRuleState = phase == "patched" ? "rule-active" : "rule-inactive";
        if (ruleState != expectedRuleState)
        {
            return Reject(action, "RULE_STATE_PHASE_MISMATCH", "expected " + expectedRuleState + " for " + phase);
        }

        GateProgress? progress;
        _gates.TryGetValue(target.GateId, out progress);
        if (phase == "baseline" && progress != null && progress.Baseline != null)
        {
            return Reject(action, "BASELINE_ALREADY_RECORDED", "use relicgate reset before starting a new evidence sequence");
        }
        if (phase == "patched" && (progress == null || progress.Baseline == null))
        {
            return Reject(action, "BASELINE_REQUIRED", "record baseline before patched");
        }
        if (phase == "patched" && progress!.Patched != null)
        {
            return Reject(action, "PATCHED_ALREADY_RECORDED", "record reverted or reset before repeating patched");
        }
        if (phase == "reverted" && (progress == null || progress.Baseline == null))
        {
            return Reject(action, "BASELINE_REQUIRED", "record baseline before reverted");
        }
        if (phase == "reverted" && progress!.Patched == null)
        {
            return Reject(action, "PATCHED_REQUIRED", "record patched before reverted");
        }
        if (phase == "reverted" && progress!.Reverted != null)
        {
            return Reject(action, "REVERTED_ALREADY_RECORDED", "use relicgate reset before starting a new evidence sequence");
        }
        if (phase == "baseline" && !_registrationReturned.Contains(target!.PatchName))
        {
            return Reject(action, "PATCH_REGISTRATION_UNAVAILABLE", RegistrationToken(target.PatchName));
        }

        RelicGateSceneRead scene = _io.ReadActiveScene();
        if (!scene.Available) return Reject(action, "SCENE_UNAVAILABLE", scene.Error);
        if (!string.Equals(scene.SceneId, target!.SceneId, StringComparison.Ordinal))
        {
            return Reject(action, "WRONG_SCENE", "expected " + target.SceneId + " but active scene is " + scene.SceneId);
        }
        RelicGateInventoryRead inventory = _io.ReadInventoryAndFlags();
        if (!inventory.Available) return Reject(action, "INVENTORY_UNAVAILABLE", inventory.Error);
        if (phase == "baseline")
        {
            bool precondition = target!.RequiredRule == "RE04" ? !inventory.Re04Equipped : !inventory.Re03Owned;
            if (!precondition)
            {
                string needed = target.RequiredRule == "RE04"
                    ? "RE04 must not be equipped in a real slot"
                    : "RE03 must not be owned in the real owned-Relic list";
                return Reject(action, "BASELINE_PRECONDITION_UNMET", needed + "; TestMod never changes inventory");
            }
            progress = new GateProgress(target);
            _gates[target.GateId] = progress;
        }
        else
        {
            if (!InventoryEqual(progress!.Baseline!.Inventory!, inventory))
            {
                return Reject(
                    action,
                    "INVENTORY_INVARIANT_CHANGED",
                    "owned list, slots, real Relic checks, or in-memory persistent projection differs from baseline; phase not recorded");
            }
        }

        string expected = phase == "patched" ? "passed" : "blocked";
        bool matches = string.Equals(reported, expected, StringComparison.Ordinal);
        string[] flagDiffs = phase == "baseline"
            ? new string[0]
            : FlagDiffs(
                progress!.Baseline!.Inventory!.EventFlags,
                progress.Baseline.Inventory.EventFlagsAvailable,
                inventory.EventFlags,
                inventory.EventFlagsAvailable);
        GatePhaseEvidence evidence = new GatePhaseEvidence
        {
            Phase = phase,
            ReportedOutcome = reported,
            ExpectedOutcome = expected,
            RuleState = ruleState,
            Inventory = CloneInventory(inventory),
            EventFlagDiffs = flagDiffs
        };
        if (phase == "baseline") progress!.Baseline = evidence;
        else if (phase == "patched") progress!.Patched = evidence;
        else progress!.Reverted = evidence;

        bool expectedRuleActive = phase == "patched";
        string facts = GateEvidenceFacts(target!, evidence, expectedRuleActive);
        string status;
        if (phase == "baseline") status = "BASELINE_RECORDED";
        else if (phase == "patched") status = "PATCHED_RECORDED";
        else
        {
            bool comparison = GateComparison(progress!);
            status = comparison
                ? "EVIDENCE_COMPLETE_NOT_GAMEPLAY_PASS"
                : "EVIDENCE_COMPLETE_WITH_MISMATCH_NOT_GAMEPLAY_PASS";
            facts += " comparison=" + (comparison ? "EXPECTED_SEQUENCE_REPORTED" : "REPORTED_SEQUENCE_MISMATCH")
                + " evidenceComplete=true gameplayEffectVerified=false";
        }
        string console = "gate=" + target!.GateId + " phase=" + phase + " scene=" + scene.SceneId
            + " expected=" + expected + " observed=" + reported
            + " matches=" + RelicGateScenarioText.Bool(matches)
            + " ruleActivation=operator-reported-" + (expectedRuleActive ? "active" : "inactive") + "-unverified"
            + " inventoryReadOnly=true";
        return Make(action, status, facts, console, true);
    }

    private string GateEvidenceFacts(RelicGateScenarioTarget target, GatePhaseEvidence evidence, bool expectedRuleActive)
    {
        bool baseline = evidence.Phase == "baseline";
        RelicGateInventoryRead inventory = evidence.Inventory!;
        bool matches = evidence.ReportedOutcome == evidence.ExpectedOutcome;
        StringBuilder facts = new StringBuilder();
        facts.Append("gateId=").Append(target.GateId)
            .Append(" phase=").Append(evidence.Phase)
            .Append(" patch=").Append(target.PatchName)
            .Append(" expectedRuleActive=").Append(RelicGateScenarioText.Bool(expectedRuleActive))
            .Append(" ruleActivationState=operator-reported-").Append(expectedRuleActive ? "active" : "inactive").Append("-unverified-by-testmod")
            .Append(" ruleActivationReportedBy=").Append(RelicGateScenarioProtocol.RuleStateActor)
            .Append(" ruleActivationOperatorToken=").Append(evidence.RuleState)
            .Append(" ruleActivationEvidenceSource=operator-attestation-not-read-from-PatchSession")
            .Append(" scene=").Append(target.SceneId)
            .Append(" expectedScene=").Append(target.SceneId)
            .Append(" activeSceneVerified=true")
            .Append(" consumer=\"").Append(target.ConsumerIdentity).Append("\"")
            .Append(" actionKind=").Append(target.Action)
            .Append(" item=").Append(target.ItemId)
            .Append(" expectedResult=").Append(evidence.ExpectedOutcome)
            .Append(" reportedOutcome=").Append(evidence.ReportedOutcome)
            .Append(" observedResult=").Append(evidence.ReportedOutcome)
            .Append(" observedSource=player-observation-not-instrumentation")
            .Append(" matchesExpected=").Append(RelicGateScenarioText.Bool(matches));
        AppendInventoryFacts(facts, inventory, baseline);
        facts.Append(" eventFlagDiffCount=").Append(evidence.EventFlagDiffs.Length.ToString(CultureInfo.InvariantCulture))
            .Append(" eventFlagDiffDiagnostics=").Append(RelicGateScenarioText.List(evidence.EventFlagDiffs))
            .Append(" eventFlagDiffInterpretation=diagnostic-only-gameplay-progression-may-change-flags")
            .Append(" registrationEvidence=").Append(RegistrationToken(target.PatchName))
            .Append(" testModInventoryWrites=none testModSaveWrites=none");
        if (!baseline)
        {
            facts.Append(" inventoryInvariant=UNCHANGED ownedListUnchanged=true relicSlotsUnchanged=true")
                .Append(" persistentProjectionUnchanged=true realRelicFlagsUnchanged=true");
        }
        else
        {
            facts.Append(" baselineInventoryProjectionRecorded=true");
        }
        return facts.ToString();
    }

    private static void AppendInventoryFacts(StringBuilder facts, RelicGateInventoryRead inventory, bool baseline)
    {
        facts.Append(" inventoryEvidenceKind=").Append(RelicGateScenarioProtocol.InventoryEvidenceKind)
            .Append(" realInventoryRelicOwned=").Append(RelicGateScenarioText.List(inventory.OwnedRelics))
            .Append(" realInventoryRelicSlots=").Append(RelicGateScenarioText.List(inventory.RelicSlots))
            .Append(" realRE03Owned=").Append(RelicGateScenarioText.Bool(inventory.Re03Owned))
            .Append(" realRE03Equipped=").Append(RelicGateScenarioText.Bool(inventory.Re03Equipped))
            .Append(" realRE04Owned=").Append(RelicGateScenarioText.Bool(inventory.Re04Owned))
            .Append(" realRE04Equipped=").Append(RelicGateScenarioText.Bool(inventory.Re04Equipped))
            .Append(" realRE10Owned=").Append(RelicGateScenarioText.Bool(inventory.Re10Owned))
            .Append(" realRE10Equipped=").Append(RelicGateScenarioText.Bool(inventory.Re10Equipped))
            .Append(" eventFlagsProjectionAvailable=").Append(RelicGateScenarioText.Bool(inventory.EventFlagsAvailable));
        if (!inventory.EventFlagsAvailable && !string.IsNullOrEmpty(inventory.EventFlagsError))
        {
            facts.Append(" eventFlagsProjectionError=\"").Append(RelicGateScenarioText.Clean(inventory.EventFlagsError)).Append("\"");
        }
    }

    private static bool GateComparison(GateProgress progress)
    {
        return progress.Baseline != null && progress.Patched != null && progress.Reverted != null
            && progress.Baseline.ReportedOutcome == progress.Baseline.ExpectedOutcome
            && progress.Patched.ReportedOutcome == progress.Patched.ExpectedOutcome
            && progress.Reverted.ReportedOutcome == progress.Reverted.ExpectedOutcome;
    }

    private static bool TileComparison(TileProgress progress)
    {
        return progress.Baseline != null && progress.Patched != null && progress.Reverted != null
            && progress.Baseline.ReportedOutcome == progress.Baseline.ExpectedOutcome
            && progress.Patched.ReportedOutcome == progress.Patched.ExpectedOutcome
            && progress.Reverted.ReportedOutcome == progress.Reverted.ExpectedOutcome;
    }

    private static RelicGateInventoryRead CloneInventory(RelicGateInventoryRead source)
    {
        return new RelicGateInventoryRead
        {
            Available = source.Available,
            Error = source.Error,
            OwnedRelics = (source.OwnedRelics ?? new string[0]).ToArray(),
            RelicSlots = (source.RelicSlots ?? new string[0]).ToArray(),
            PersistentProjection = source.PersistentProjection ?? string.Empty,
            Re03Owned = source.Re03Owned,
            Re03Equipped = source.Re03Equipped,
            Re04Owned = source.Re04Owned,
            Re04Equipped = source.Re04Equipped,
            Re10Owned = source.Re10Owned,
            Re10Equipped = source.Re10Equipped,
            EventFlags = (source.EventFlags ?? new string[0]).ToArray(),
            EventFlagsAvailable = source.EventFlagsAvailable,
            EventFlagsError = source.EventFlagsError
        };
    }

    private static bool InventoryEqual(RelicGateInventoryRead left, RelicGateInventoryRead right)
    {
        if (left.Available != right.Available) return false;
        if (!left.Available) return false;
        return StringArraysEqual(left.OwnedRelics, right.OwnedRelics)
            && StringArraysEqual(left.RelicSlots, right.RelicSlots)
            && string.Equals(left.PersistentProjection ?? string.Empty, right.PersistentProjection ?? string.Empty, StringComparison.Ordinal)
            && left.Re03Owned == right.Re03Owned
            && left.Re03Equipped == right.Re03Equipped
            && left.Re04Owned == right.Re04Owned
            && left.Re04Equipped == right.Re04Equipped
            && left.Re10Owned == right.Re10Owned
            && left.Re10Equipped == right.Re10Equipped;
    }

    private static bool StringArraysEqual(string[]? left, string[]? right)
    {
        left = left ?? new string[0];
        right = right ?? new string[0];
        if (left.Length != right.Length) return false;
        for (int index = 0; index < left.Length; index++)
        {
            if (!string.Equals(left[index], right[index], StringComparison.Ordinal)) return false;
        }
        return true;
    }

    private static string[] FlagDiffs(string[]? baseline, bool baselineAvailable, string[]? current, bool currentAvailable)
    {
        if (baselineAvailable != currentAvailable)
        {
            return new[] { "flags-availability:" + RelicGateScenarioText.Bool(baselineAvailable) + "->" + RelicGateScenarioText.Bool(currentAvailable) };
        }
        if (!baselineAvailable) return new string[0];
        Dictionary<string, string> before = FlagsToMap(baseline);
        Dictionary<string, string> after = FlagsToMap(current);
        SortedDictionary<string, bool> keys = new SortedDictionary<string, bool>(StringComparer.Ordinal);
        foreach (string key in before.Keys) keys[key] = true;
        foreach (string key in after.Keys) keys[key] = true;
        List<string> diffs = new List<string>();
        foreach (string key in keys.Keys)
        {
            string oldValue;
            string newValue;
            bool hadOld = before.TryGetValue(key, out oldValue);
            bool hasNew = after.TryGetValue(key, out newValue);
            if (!hadOld || !hasNew || !string.Equals(oldValue, newValue, StringComparison.Ordinal))
            {
                diffs.Add(key + ":" + (hadOld ? oldValue : "<absent>") + "->" + (hasNew ? newValue : "<absent>"));
            }
        }
        return diffs.ToArray();
    }

    private static Dictionary<string, string> FlagsToMap(string[]? entries)
    {
        Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
        if (entries == null) return map;
        foreach (string entry in entries)
        {
            int separator = entry.LastIndexOf('=');
            if (separator <= 0) continue;
            map[entry.Substring(0, separator)] = entry.Substring(separator + 1);
        }
        return map;
    }

    internal RelicGateScenarioResult ScanTileables()
    {
        const string action = "tileable-scan";
        RelicGateSceneRead scene = _io.ReadActiveScene();
        if (!scene.Available) return Reject(action, "SCENE_UNAVAILABLE", scene.Error);
        RelicGateTileableRead read = _io.ReadTileables();
        if (!read.Available) return Reject(action, "TILEABLE_READ_UNAVAILABLE", read.Error);
        List<RelicGateTileableEntry> entries = SortTileables(read.Entries);
        if (entries.Count == 0)
        {
            return Reject(action, "NO_LOADED_TILEABLE_GEO", "load an authored scene containing TileableGeo before scanning");
        }
        List<string> details = new List<string>();
        for (int index = 0; index < entries.Count; index++)
        {
            RelicGateTileableEntry entry = entries[index];
            details.Add(DetailLine(
                "kind=tileableCandidate index=" + index.ToString(CultureInfo.InvariantCulture)
                + " scene=" + entry.SceneId + " path=\"" + RelicGateScenarioText.Clean(entry.HierarchyPath) + "\""
                + " componentType=" + entry.ComponentType
                + " occurrence=" + entry.Occurrence.ToString(CultureInfo.InvariantCulture)
                + " identity=\"" + RelicGateScenarioText.Clean(entry.Identity) + "\""
                + " observedAffectedByRelic=" + RelicGateScenarioText.Bool(entry.AffectedByRelic)
                + " observedRelicEffectiveRadius=" + RelicGateScenarioCatalog.FormatFloat(entry.RelicEffectiveRadius)
                + " currentState=" + RelicGateScenarioText.Clean(entry.CurrentState)
                + " distance=" + (entry.DistanceAvailable ? RelicGateScenarioCatalog.FormatFloat(entry.Distance) : "unavailable")));
        }
        string facts = "activeScene=" + scene.SceneId
            + " candidates=" + entries.Count.ToString(CultureInfo.InvariantCulture)
            + " fieldReadMode=read-only-public-component-fields runtimeRelicEquipped=unavailable-not-readable-by-public-api"
            + " authoredClassification=runtime-loaded-candidates-not-save-or-asset-proof";
        return Make(
            action,
            "READ",
            facts,
            entries.Count + " runtime TileableGeo candidates in " + scene.SceneId + "; complete list in BepInEx log",
            true,
            details);
    }

    internal RelicGateScenarioResult SelectTileable(string indexValue)
    {
        const string action = "tileable-select";
        if (_tiles.Count > 0)
        {
            return Reject(action, "SELECTION_LOCKED", "tileable evidence exists; run relicgate reset before selecting another target");
        }
        int index;
        if (!int.TryParse(indexValue, NumberStyles.None, CultureInfo.InvariantCulture, out index) || index < 0)
        {
            return Reject(action, "INVALID_INDEX", "index must be a non-negative decimal integer printed by tileable scan");
        }
        RelicGateSceneRead scene = _io.ReadActiveScene();
        if (!scene.Available) return Reject(action, "SCENE_UNAVAILABLE", scene.Error);
        RelicGateTileableRead read = _io.ReadTileables();
        if (!read.Available) return Reject(action, "TILEABLE_READ_UNAVAILABLE", read.Error);
        List<RelicGateTileableEntry> entries = SortTileables(read.Entries);
        string duplicateError = DuplicateIdentityError(entries);
        if (!string.IsNullOrEmpty(duplicateError)) return Reject(action, "AMBIGUOUS_TILEABLE_IDENTITY", duplicateError);
        if (index >= entries.Count) return Reject(action, "INDEX_OUT_OF_RANGE", "scan reported " + entries.Count + " candidates");
        RelicGateTileableEntry selected = entries[index];
        if (!string.Equals(selected.SceneId, scene.SceneId, StringComparison.Ordinal))
        {
            return Reject(action, "TILEABLE_SCENE_MISMATCH", "selected component scene differs from active scene");
        }
        _selectedTile = new TileSelection
        {
            SceneId = selected.SceneId,
            HierarchyPath = selected.HierarchyPath,
            ComponentType = selected.ComponentType,
            Occurrence = selected.Occurrence,
            Identity = selected.Identity
        };
        string facts = "activeScene=" + scene.SceneId
            + " selectedIndex=" + index.ToString(CultureInfo.InvariantCulture)
            + " selectedIdentity=\"" + RelicGateScenarioText.Clean(_selectedTile.Identity) + "\""
            + " selectedOccurrence=" + selected.Occurrence.ToString(CultureInfo.InvariantCulture)
            + " selectedAuthoredAffectedByRelic=" + RelicGateScenarioText.Bool(selected.AffectedByRelic)
            + " selectedAuthoredRelicEffectiveRadius=" + RelicGateScenarioCatalog.FormatFloat(selected.RelicEffectiveRadius)
            + " runtimeRelicEquipped=unavailable-not-readable-by-public-api"
            + " realInventoryChanges=none realComponentWrites=none";
        return Make(
            action,
            "SELECTED",
            facts,
            "selected index " + index + " occurrence " + selected.Occurrence + " in " + selected.SceneId + "; scan details in BepInEx log",
            true);
    }

    private static List<RelicGateTileableEntry> SortTileables(RelicGateTileableEntry[]? entries)
    {
        List<RelicGateTileableEntry> result = (entries ?? new RelicGateTileableEntry[0])
            .Where(entry => entry != null).ToList();
        result.Sort((left, right) => string.CompareOrdinal(left.Identity, right.Identity));
        return result;
    }

    private static string DuplicateIdentityError(List<RelicGateTileableEntry> entries)
    {
        for (int index = 1; index < entries.Count; index++)
        {
            if (string.Equals(entries[index - 1].Identity, entries[index].Identity, StringComparison.Ordinal))
            {
                return "duplicate identity " + entries[index].Identity;
            }
        }
        return string.Empty;
    }

    private static Dictionary<string, RelicGateTileableEntry> CloneTileMap(IEnumerable<RelicGateTileableEntry> entries)
    {
        Dictionary<string, RelicGateTileableEntry> map = new Dictionary<string, RelicGateTileableEntry>(StringComparer.Ordinal);
        foreach (RelicGateTileableEntry entry in entries)
        {
            map[entry.Identity] = CloneTile(entry);
        }
        return map;
    }

    private static RelicGateTileableEntry CloneTile(RelicGateTileableEntry entry)
    {
        return new RelicGateTileableEntry
        {
            SceneId = entry.SceneId,
            HierarchyPath = entry.HierarchyPath,
            ComponentType = entry.ComponentType,
            Occurrence = entry.Occurrence,
            AffectedByRelic = entry.AffectedByRelic,
            RelicEffectiveRadius = entry.RelicEffectiveRadius,
            CurrentState = entry.CurrentState,
            DistanceAvailable = entry.DistanceAvailable,
            Distance = entry.Distance,
            DistanceError = entry.DistanceError
        };
    }

    internal RelicGateScenarioResult RecordTileable(
        string scenario,
        string phaseValue,
        string reportedValue,
        string ruleStateValue)
    {
        const string action = "tileable";
        if (!RelicGateScenarioCatalog.IsTileScenario(scenario))
        {
            return Reject(action, "UNKNOWN_SCENARIO", "scenario must be one of tileable.affectedByRelic, tileable.radius.default, tileable.radius.instance, tileable.relicEquipped");
        }
        string phase = NormalizeToken(phaseValue);
        string reported = NormalizeToken(reportedValue);
        string ruleState = NormalizeToken(ruleStateValue);
        if (!Contains(Phases, phase)) return Reject(action, "UNKNOWN_PHASE", "phase must be baseline, patched, or reverted");
        if (!Contains(TileOutcomes, reported)) return Reject(action, "UNKNOWN_OUTCOME", "reported geometry must be hidden or shown");
        if (!Contains(RuleStates, ruleState)) return Reject(action, "UNKNOWN_RULE_STATE", "rule state must be rule-inactive or rule-active");
        string expectedRuleState = phase == "patched" ? "rule-active" : "rule-inactive";
        if (ruleState != expectedRuleState)
        {
            return Reject(action, "RULE_STATE_PHASE_MISMATCH", "expected " + expectedRuleState + " for " + phase);
        }
        if (_selectedTile == null) return Reject(action, "TILEABLE_TARGET_REQUIRED", "run tileable scan then tileable select before recording");

        TileProgress? progress;
        _tiles.TryGetValue(scenario, out progress);
        if (phase == "baseline" && progress != null && progress.Baseline != null)
        {
            return Reject(action, "BASELINE_ALREADY_RECORDED", "use relicgate reset before starting a new evidence sequence");
        }
        if (phase == "patched" && (progress == null || progress.Baseline == null))
        {
            return Reject(action, "BASELINE_REQUIRED", "record baseline before patched");
        }
        if (phase == "patched" && progress!.Patched != null)
        {
            return Reject(action, "PATCHED_ALREADY_RECORDED", "record reverted or reset before repeating patched");
        }
        if (phase == "reverted" && (progress == null || progress.Baseline == null))
        {
            return Reject(action, "BASELINE_REQUIRED", "record baseline before reverted");
        }
        if (phase == "reverted" && progress!.Patched == null)
        {
            return Reject(action, "PATCHED_REQUIRED", "record patched before reverted");
        }
        if (phase == "reverted" && progress!.Reverted != null)
        {
            return Reject(action, "REVERTED_ALREADY_RECORDED", "use relicgate reset before starting a new evidence sequence");
        }

        RelicGateSceneRead scene = _io.ReadActiveScene();
        if (!scene.Available) return Reject(action, "SCENE_UNAVAILABLE", scene.Error);
        if (!string.Equals(scene.SceneId, _selectedTile.SceneId, StringComparison.Ordinal))
        {
            return Reject(action, "WRONG_SCENE", "selected target belongs to " + _selectedTile.SceneId + " but active scene is " + scene.SceneId);
        }
        RelicGateInventoryRead inventory = _io.ReadInventoryAndFlags();
        if (!inventory.Available) return Reject(action, "INVENTORY_UNAVAILABLE", inventory.Error);
        RelicGateTileableRead read = _io.ReadTileables();
        if (!read.Available) return Reject(action, "TILEABLE_READ_UNAVAILABLE", read.Error);
        List<RelicGateTileableEntry> entries = SortTileables(read.Entries);
        string duplicateError = DuplicateIdentityError(entries);
        if (!string.IsNullOrEmpty(duplicateError)) return Reject(action, "AMBIGUOUS_TILEABLE_IDENTITY", duplicateError);
        Dictionary<string, RelicGateTileableEntry> current = CloneTileMap(entries);
        RelicGateTileableEntry? focus;
        if (!current.TryGetValue(_selectedTile.Identity, out focus) || focus == null)
        {
            return Reject(action, "SELECTED_TILEABLE_NOT_FOUND", "selected runtime occurrence is absent from the loaded candidate set");
        }

        if (phase == "baseline")
        {
            string? baselineSetupError = ValidateTileSetup(scenario, phase, focus, focus.RelicEffectiveRadius, inventory);
            if (baselineSetupError != null)
            {
                return Reject(action, "TILEABLE_SETUP_PRECONDITION_UNMET", baselineSetupError);
            }
            progress = new TileProgress(scenario, _selectedTile.SceneId, _selectedTile.Identity!);
            if (scenario == RelicGateScenarioCatalog.TileRadiusInstance)
            {
                int ordinal = _instanceSequence + 1;
                string patchName = RelicGateScenarioCatalog.DynamicRadiusPrefix + ordinal.ToString("D2", CultureInfo.InvariantCulture);
                string? error = RequestRegistration(RelicGatePatchFactory.TileRadiusInstance(patchName, new RelicInstanceSelector
                {
                    scene = _selectedTile.SceneId,
                    path = _selectedTile.HierarchyPath,
                    componentType = _selectedTile.ComponentType,
                    occurrence = _selectedTile.Occurrence
                }));
                if (!string.IsNullOrEmpty(error))
                {
                    return Reject(action, "PATCH_REGISTRATION_UNAVAILABLE", error!);
                }
                _instanceSequence = ordinal;
                progress.PatchName = patchName;
            }
            else
            {
                progress.PatchName = PatchNameForTileScenario(scenario);
                if (!_registrationReturned.Contains(progress.PatchName))
                {
                    return Reject(action, "PATCH_REGISTRATION_UNAVAILABLE", RegistrationToken(progress.PatchName));
                }
            }
        }
        else
        {
            if (!InventoryEqual(progress!.Baseline!.Inventory!, inventory))
            {
                return Reject(
                    action,
                    "INVENTORY_INVARIANT_CHANGED",
                    "owned list, slots, real Relic checks, or in-memory persistent projection differs from baseline; phase not recorded");
            }
            string fieldError = ValidateTileFields(scenario, phase, focus, current, progress);
            if (!string.IsNullOrEmpty(fieldError))
            {
                return Reject(action, "TILEABLE_FIELDS_NOT_AS_EXPECTED", fieldError);
            }
        }

        float baselineRadius = progress!.BaselineFocus != null
            ? progress.BaselineFocus.RelicEffectiveRadius
            : focus.RelicEffectiveRadius;
        string? setupError = phase == "baseline"
            ? null
            : ValidateTileSetup(scenario, phase, focus, baselineRadius, inventory);
        if (setupError != null)
        {
            return Reject(action, "TILEABLE_SETUP_PRECONDITION_UNMET", setupError);
        }
        string expected = ExpectedTileOutcome(scenario, phase);
        string state = NormalizeState(focus.CurrentState);
        bool stateAgrees = (reported == "shown" && state == "SHOWN") || (reported == "hidden" && state == "HIDDEN");
        string[] flagDiffs = phase == "baseline"
            ? new string[0]
            : FlagDiffs(
                progress.Baseline!.Inventory!.EventFlags,
                progress.Baseline.Inventory.EventFlagsAvailable,
                inventory.EventFlags,
                inventory.EventFlagsAvailable);
        string runtimeExpectation = ExpectedRuntimeEquipped(scenario, phase, inventory);
        TilePhaseEvidence evidence = new TilePhaseEvidence
        {
            Phase = phase,
            ReportedOutcome = reported,
            ExpectedOutcome = expected,
            RuleState = ruleState,
            Inventory = CloneInventory(inventory),
            EventFlagDiffs = flagDiffs,
            Distance = focus.Distance,
            CurrentState = state,
            StateAgreesWithReport = stateAgrees,
            ExpectedFocusAffected = ExpectedAffected(scenario, phase, progress.BaselineFocus ?? focus),
            ExpectedFocusRadius = ExpectedRadius(scenario, phase, true, progress.BaselineFocus ?? focus),
            ObservedFocusAffected = focus.AffectedByRelic,
            ObservedFocusRadius = focus.RelicEffectiveRadius,
            ExpectedRuntimeEquipped = runtimeExpectation
        };
        if (phase == "baseline")
        {
            _tiles[scenario] = progress;
            progress.Baseline = evidence;
            progress.BaselineFocus = CloneTile(focus);
            progress.BaselineTiles = CloneTileMap(entries);
        }
        else if (phase == "patched") progress.Patched = evidence;
        else progress.Reverted = evidence;

        bool expectedRuleActive = phase == "patched";
        bool matches = reported == expected;
        string facts = TileEvidenceFacts(progress, evidence, expectedRuleActive, scenario);
        string status;
        if (phase == "baseline") status = "BASELINE_RECORDED";
        else if (phase == "patched") status = "PATCHED_RECORDED";
        else
        {
            bool comparison = TileComparison(progress);
            status = comparison
                ? "EVIDENCE_COMPLETE_NOT_GAMEPLAY_PASS"
                : "EVIDENCE_COMPLETE_WITH_MISMATCH_NOT_GAMEPLAY_PASS";
            facts += " comparison=" + (comparison ? "EXPECTED_SEQUENCE_REPORTED" : "REPORTED_SEQUENCE_MISMATCH")
                + " stateReportConsistency=" + (AllTileStatesAgree(progress) ? "ALL_PHASES" : "NOT_ALL_PHASES_DIAGNOSTIC")
                + " evidenceComplete=true gameplayEffectVerified=false";
        }
        string console = "scenario=" + scenario + " phase=" + phase + " expected=" + expected + " observed=" + reported
            + " matches=" + RelicGateScenarioText.Bool(matches)
            + " state=" + state + " stateAgrees=" + RelicGateScenarioText.Bool(stateAgrees)
            + " ruleActivation=operator-reported-" + (expectedRuleActive ? "active" : "inactive") + "-unverified";
        return Make(action, status, facts, console, true);
    }

    private static string NormalizeState(string? state)
    {
        return string.IsNullOrEmpty(state) ? "UNAVAILABLE" : state!.Trim().ToUpperInvariant();
    }

    private static bool ExpectedAffected(string scenario, string phase, RelicGateTileableEntry baselineFocus)
    {
        if (phase == "patched" && scenario == RelicGateScenarioCatalog.TileAffected) return false;
        return baselineFocus.AffectedByRelic;
    }

    private static float ExpectedRadius(string scenario, string phase, bool focus, RelicGateTileableEntry baselineFocus)
    {
        if (phase == "patched" && scenario == RelicGateScenarioCatalog.TileRadiusDefault)
        {
            return RelicGateScenarioCatalog.RadiusDefaultOverride;
        }
        if (phase == "patched" && scenario == RelicGateScenarioCatalog.TileRadiusInstance && focus)
        {
            return RelicGateScenarioCatalog.RadiusInstanceOverride;
        }
        return baselineFocus.RelicEffectiveRadius;
    }

    private static string ExpectedRuntimeEquipped(string scenario, string phase, RelicGateInventoryRead inventory)
    {
        if (scenario == RelicGateScenarioCatalog.TileEquipped && phase == "patched") return "true-runtime-override-unreadable-by-public-api";
        return (inventory.Re10Equipped ? "true" : "false") + "-runtime-read-through-inventory-only";
    }

    private static string ValidateTileFields(
        string scenario,
        string phase,
        RelicGateTileableEntry focus,
        Dictionary<string, RelicGateTileableEntry> current,
        TileProgress progress)
    {
        if (current.Count != progress.BaselineTiles!.Count)
        {
            return "loaded TileableGeo candidate count changed from " + progress.BaselineTiles.Count + " to " + current.Count;
        }
        foreach (KeyValuePair<string, RelicGateTileableEntry> pair in progress.BaselineTiles)
        {
            RelicGateTileableEntry actual;
            if (!current.TryGetValue(pair.Key, out actual))
            {
                return "baseline candidate missing: " + pair.Key;
            }
            bool isFocus = string.Equals(pair.Key, progress.TargetIdentity, StringComparison.Ordinal);
            bool expectedAffected = ExpectedAffected(scenario, phase, pair.Value);
            float expectedRadius = ExpectedRadius(scenario, phase, isFocus, pair.Value);
            if (actual.AffectedByRelic != expectedAffected)
            {
                return pair.Key + " affectedByRelic expected " + RelicGateScenarioText.Bool(expectedAffected)
                    + " but read " + RelicGateScenarioText.Bool(actual.AffectedByRelic);
            }
            if (actual.RelicEffectiveRadius != expectedRadius)
            {
                return pair.Key + " relicEffectiveRadius expected " + RelicGateScenarioCatalog.FormatFloat(expectedRadius)
                    + " but read " + RelicGateScenarioCatalog.FormatFloat(actual.RelicEffectiveRadius);
            }
        }
        if (!current.ContainsKey(focus.Identity)) return "focus candidate missing";
        return string.Empty;
    }

    private static string? ValidateTileSetup(
        string scenario,
        string phase,
        RelicGateTileableEntry focus,
        float baselineRadius,
        RelicGateInventoryRead inventory)
    {
        if (!focus.DistanceAvailable)
        {
            return "distance unavailable: " + (string.IsNullOrEmpty(focus.DistanceError) ? "Penitent or target transform unavailable" : focus.DistanceError);
        }
        float distance = focus.Distance;
        if (scenario == RelicGateScenarioCatalog.TileAffected)
        {
            if (phase == "baseline" && !focus.AffectedByRelic) return "baseline target must be authored affectedByRelic=true";
            if (!inventory.Re10Equipped) return "RE10 must be really equipped in a slot for the affectedByRelic scenario";
            if (!(distance < baselineRadius))
            {
                return "player distance " + RelicGateScenarioCatalog.FormatFloat(distance)
                    + " must be strictly inside baseline radius " + RelicGateScenarioCatalog.FormatFloat(baselineRadius);
            }
            return null;
        }
        if (scenario == RelicGateScenarioCatalog.TileRadiusDefault)
        {
            if (phase == "baseline" && !focus.AffectedByRelic) return "baseline target must be authored affectedByRelic=true";
            if (!inventory.Re10Equipped) return "RE10 must be really equipped in a slot for the radius-default scenario";
            if (!(baselineRadius < RelicGateScenarioCatalog.RadiusDefaultOverride))
            {
                return "baseline radius " + RelicGateScenarioCatalog.FormatFloat(baselineRadius)
                    + " must be below the intended 24 override";
            }
            if (!(distance > baselineRadius))
            {
                return "player distance " + RelicGateScenarioCatalog.FormatFloat(distance)
                    + " must be strictly outside baseline radius " + RelicGateScenarioCatalog.FormatFloat(baselineRadius);
            }
            if (!(distance < RelicGateScenarioCatalog.RadiusDefaultOverride))
            {
                return "player distance " + RelicGateScenarioCatalog.FormatFloat(distance)
                    + " must be strictly inside 24 so the patched family default can show the target";
            }
            return null;
        }
        if (scenario == RelicGateScenarioCatalog.TileRadiusInstance)
        {
            if (phase == "baseline" && !focus.AffectedByRelic) return "baseline target must be authored affectedByRelic=true";
            if (!inventory.Re10Equipped) return "RE10 must be really equipped in a slot for the radius-instance scenario";
            if (!(baselineRadius > RelicGateScenarioCatalog.RadiusInstanceOverride))
            {
                return "baseline radius " + RelicGateScenarioCatalog.FormatFloat(baselineRadius)
                    + " must be greater than the 5.5 exception for the selected target";
            }
            if (!(distance > RelicGateScenarioCatalog.RadiusInstanceOverride))
            {
                return "player distance " + RelicGateScenarioCatalog.FormatFloat(distance)
                    + " must be strictly outside the 5.5 exception";
            }
            if (!(distance < baselineRadius))
            {
                return "player distance " + RelicGateScenarioCatalog.FormatFloat(distance)
                    + " must be strictly inside baseline radius " + RelicGateScenarioCatalog.FormatFloat(baselineRadius);
            }
            return null;
        }
        if (inventory.Re10Equipped)
        {
            return "RE10 must be really unequipped in every slot for the runtime-equipped override scenario";
        }
        if (phase == "baseline" && !focus.AffectedByRelic) return "baseline target must be authored affectedByRelic=true";
        if (!(distance < baselineRadius))
        {
            return "player distance " + RelicGateScenarioCatalog.FormatFloat(distance)
                + " must be strictly inside authored radius " + RelicGateScenarioCatalog.FormatFloat(baselineRadius)
                + " so the runtime-only equipped input is decisive";
        }
        return null;
    }

    private static string ExpectedTileOutcome(string scenario, string phase)
    {
        bool patched = phase == "patched";
        switch (scenario)
        {
            case RelicGateScenarioCatalog.TileAffected: return patched ? "hidden" : "shown";
            case RelicGateScenarioCatalog.TileRadiusDefault: return patched ? "shown" : "hidden";
            case RelicGateScenarioCatalog.TileRadiusInstance: return patched ? "hidden" : "shown";
            default: return patched ? "shown" : "hidden";
        }
    }

    private static bool AllTileStatesAgree(TileProgress progress)
    {
        return progress.Baseline != null && progress.Patched != null && progress.Reverted != null
            && progress.Baseline.StateAgreesWithReport && progress.Patched.StateAgreesWithReport && progress.Reverted.StateAgreesWithReport;
    }

    private string TileEvidenceFacts(TileProgress progress, TilePhaseEvidence evidence, bool expectedRuleActive, string scenario)
    {
        bool baseline = evidence.Phase == "baseline";
        RelicGateInventoryRead inventory = evidence.Inventory!;
        bool matches = evidence.ReportedOutcome == evidence.ExpectedOutcome;
        RelicGateTileableEntry baselineFocus = progress.BaselineFocus!;
        string targetIdentity = progress.TargetIdentity ?? string.Empty;
        StringBuilder facts = new StringBuilder();
        facts.Append("scenario=").Append(scenario)
            .Append(" phase=").Append(evidence.Phase)
            .Append(" patch=").Append(progress.PatchName)
            .Append(" targetIdentity=\"").Append(RelicGateScenarioText.Clean(targetIdentity)).Append("\"")
            .Append(" expectedRuleActive=").Append(RelicGateScenarioText.Bool(expectedRuleActive))
            .Append(" ruleActivationState=operator-reported-").Append(expectedRuleActive ? "active" : "inactive").Append("-unverified-by-testmod")
            .Append(" ruleActivationReportedBy=").Append(RelicGateScenarioProtocol.RuleStateActor)
            .Append(" ruleActivationOperatorToken=").Append(evidence.RuleState)
            .Append(" ruleActivationEvidenceSource=operator-attestation-not-read-from-PatchSession")
            .Append(" scene=").Append(progress.SceneId)
            .Append(" expectedScene=").Append(progress.SceneId)
            .Append(" activeSceneVerified=true")
            .Append(" consumer=\"Tools.Level.Actionables.TileableGeo\"")
            .Append(" expectedResult=").Append(evidence.ExpectedOutcome)
            .Append(" reportedOutcome=").Append(evidence.ReportedOutcome)
            .Append(" observedResult=").Append(evidence.ReportedOutcome)
            .Append(" observedSource=player-observation-not-instrumentation")
            .Append(" matchesExpected=").Append(RelicGateScenarioText.Bool(matches))
            .Append(" expectedFocusAffectedByRelic=").Append(RelicGateScenarioText.Bool(evidence.ExpectedFocusAffected))
            .Append(" observedFocusAffectedByRelic=").Append(RelicGateScenarioText.Bool(evidence.ObservedFocusAffected))
            .Append(" expectedFocusRelicEffectiveRadius=").Append(RelicGateScenarioCatalog.FormatFloat(evidence.ExpectedFocusRadius))
            .Append(" observedFocusRelicEffectiveRadius=").Append(RelicGateScenarioCatalog.FormatFloat(evidence.ObservedFocusRadius))
            .Append(" baselineFocusAffectedByRelic=").Append(RelicGateScenarioText.Bool(baselineFocus.AffectedByRelic))
            .Append(" baselineFocusRelicEffectiveRadius=").Append(RelicGateScenarioCatalog.FormatFloat(baselineFocus.RelicEffectiveRadius))
            .Append(" expectedFocusRuntimeRelicEquipped=").Append(evidence.ExpectedRuntimeEquipped)
            .Append(" observedFocusRuntimeRelicEquipped=unavailable-never-written-to-component-or-publicly-readable")
            .Append(" observedDistance=").Append(RelicGateScenarioCatalog.FormatFloat(evidence.Distance))
            .Append(" currentState=").Append(evidence.CurrentState)
            .Append(" stateAgreesWithReport=").Append(RelicGateScenarioText.Bool(evidence.StateAgreesWithReport))
            .Append(" setupPreconditions=passed");
        if (!baseline)
        {
            facts.Append(" authoredFieldCheck=all-").Append(progress.BaselineTiles!.Count.ToString(CultureInfo.InvariantCulture))
                .Append("-loaded-runtime-candidates-match-expected-values");
            if (scenario == RelicGateScenarioCatalog.TileRadiusInstance && evidence.Phase == "patched")
            {
                facts.Append(" nonSelectedInstancesMatchBaseline=true");
            }
        }
        AppendInventoryFacts(facts, inventory, baseline);
        facts.Append(" eventFlagDiffCount=").Append(evidence.EventFlagDiffs.Length.ToString(CultureInfo.InvariantCulture))
            .Append(" eventFlagDiffDiagnostics=").Append(RelicGateScenarioText.List(evidence.EventFlagDiffs))
            .Append(" eventFlagDiffInterpretation=diagnostic-only-player-movement-may-change-flags")
            .Append(" registrationEvidence=").Append(RegistrationToken(progress.PatchName!))
            .Append(" testModInventoryWrites=none testModSaveWrites=none testModComponentWrites=none");
        if (!baseline)
        {
            facts.Append(" inventoryInvariant=UNCHANGED ownedListUnchanged=true relicSlotsUnchanged=true")
                .Append(" persistentProjectionUnchanged=true realRelicFlagsUnchanged=true");
        }
        else
        {
            facts.Append(" baselineInventoryProjectionRecorded=true baselineAuthoredCandidatesRecorded=true");
        }
        return facts.ToString();
    }

    private sealed class GateProgress
    {
        internal GateProgress(RelicGateScenarioTarget target)
        {
            Target = target;
        }

        internal RelicGateScenarioTarget Target { get; }
        internal GatePhaseEvidence? Baseline { get; set; }
        internal GatePhaseEvidence? Patched { get; set; }
        internal GatePhaseEvidence? Reverted { get; set; }
    }

    private sealed class GatePhaseEvidence
    {
        internal string Phase { get; set; } = string.Empty;
        internal string ReportedOutcome { get; set; } = string.Empty;
        internal string ExpectedOutcome { get; set; } = string.Empty;
        internal string RuleState { get; set; } = string.Empty;
        internal RelicGateInventoryRead? Inventory { get; set; }
        internal string[] EventFlagDiffs { get; set; } = new string[0];
    }

    private sealed class TileSelection
    {
        internal string SceneId { get; set; } = string.Empty;
        internal string HierarchyPath { get; set; } = string.Empty;
        internal string ComponentType { get; set; } = string.Empty;
        internal int Occurrence { get; set; }
        internal string Identity { get; set; } = string.Empty;
    }

    private sealed class TileProgress
    {
        internal TileProgress(string scenario, string sceneId, string targetIdentity)
        {
            Scenario = scenario;
            TargetIdentity = targetIdentity;
            SceneId = sceneId;
        }

        internal string Scenario { get; }
        internal string TargetIdentity { get; }
        internal string SceneId { get; }
        internal string PatchName { get; set; } = string.Empty;
        internal TilePhaseEvidence? Baseline { get; set; }
        internal TilePhaseEvidence? Patched { get; set; }
        internal TilePhaseEvidence? Reverted { get; set; }
        internal RelicGateTileableEntry? BaselineFocus { get; set; }
        internal Dictionary<string, RelicGateTileableEntry>? BaselineTiles { get; set; }
    }

    private sealed class TilePhaseEvidence
    {
        internal string Phase { get; set; } = string.Empty;
        internal string ReportedOutcome { get; set; } = string.Empty;
        internal string ExpectedOutcome { get; set; } = string.Empty;
        internal string RuleState { get; set; } = string.Empty;
        internal RelicGateInventoryRead? Inventory { get; set; }
        internal string[] EventFlagDiffs { get; set; } = new string[0];
        internal float Distance { get; set; }
        internal string CurrentState { get; set; } = string.Empty;
        internal bool StateAgreesWithReport { get; set; }
        internal bool ExpectedFocusAffected { get; set; }
        internal float ExpectedFocusRadius { get; set; }
        internal bool ObservedFocusAffected { get; set; }
        internal float ObservedFocusRadius { get; set; }
        internal string ExpectedRuntimeEquipped { get; set; } = string.Empty;
    }
}
