using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Relics;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Blasphemous.Framework.Stats.TestMod.RelicVerification;

/// <summary>
/// Static, test-only RE02 scenario definitions and the plain-data contract shared with the
/// deterministic harness tests. Nothing in this type reads or mutates Unity state.
/// </summary>
internal static class RelicBellScenarioCatalog
{
    internal const string Marker = "[StatsRelicBell] ";
    internal const string Schema = "stats-relic-bell-verification/1";
    internal const string ScenarioId = "re02_incorrupt_hand_bell_detection_and_rules";
    internal const string RelicId = "RE02";
    internal const string Classification = "test-only-relic-bell-not-gameplay-pass";
    internal const string ClaimScope = "test-only-in-memory-dto-and-read-only-game-state";
    internal const string ValidPatchName = "testmod_a_re02_bell_rules";
    internal const string InvalidPatchName = "testmod_a_re02_bell_invalid";

    internal const float VanillaDistance = 50f;
    internal const float OverrideDistance = 20f;
    internal const float DetectionInterval = 0.75f;
    internal const float InitialWarningDelay = 1.25f;
    internal const int IntensityLevels = 3;

    private static readonly string[] InvalidModes = new string[] { "interval", "warning", "levels", "mapping", "empty" };

    internal static RelicMechanicsPatch CreateValidPatch()
    {
        return new RelicMechanicsPatch
        {
            name = ValidPatchName,
            activeType = BaseStatsPatch.ActiveType.Manually,
            activeFlag = string.Empty,
            bellRules = new List<RelicBellRule>
            {
                new RelicBellRule
                {
                    bell = RelicBellIds.IncorruptHandBell,
                    detectionInterval = DetectionInterval,
                    initialWarningDelay = InitialWarningDelay,
                    intensityLevels = IntensityLevels,
                    distanceToLevel = new List<RelicBellIntensityBand>
                    {
                        new RelicBellIntensityBand { upperNormalizedDistance = 0.25f, level = 3 },
                        new RelicBellIntensityBand { upperNormalizedDistance = 0.75f, level = 2 },
                        new RelicBellIntensityBand { upperNormalizedDistance = 1f, level = 1 },
                    },
                },
            },
        };
    }

    internal static RelicMechanicsPatch CreateInvalidCarrierPatch()
    {
        // The carrier is registered once and starts with no rule so it cannot affect any pass until
        // the operator explicitly arms one invalid mode for a reproduction.
        return new RelicMechanicsPatch
        {
            name = InvalidPatchName,
            activeType = BaseStatsPatch.ActiveType.Manually,
            activeFlag = string.Empty,
            bellRules = new List<RelicBellRule>(),
        };
    }

    internal static string[] GetInvalidModes()
    {
        return (string[])InvalidModes.Clone();
    }

    internal static bool TryBuildInvalidRule(string domain, out RelicBellRule rule)
    {
        string normalized = (domain ?? string.Empty).Trim().ToLowerInvariant();
        switch (normalized)
        {
            case "interval":
                rule = new RelicBellRule { bell = RelicBellIds.IncorruptHandBell, detectionInterval = 0.049f };
                return true;
            case "warning":
                rule = new RelicBellRule { bell = RelicBellIds.IncorruptHandBell, initialWarningDelay = -0.01f };
                return true;
            case "levels":
                rule = new RelicBellRule { bell = RelicBellIds.IncorruptHandBell, intensityLevels = 6 };
                return true;
            case "mapping":
                rule = new RelicBellRule
                {
                    bell = RelicBellIds.IncorruptHandBell,
                    intensityLevels = 3,
                    distanceToLevel = new List<RelicBellIntensityBand>
                    {
                        new RelicBellIntensityBand { upperNormalizedDistance = 0.5f, level = 3 },
                        new RelicBellIntensityBand { upperNormalizedDistance = 0.9f, level = 2 },
                    },
                };
                return true;
            case "empty":
                rule = new RelicBellRule { bell = RelicBellIds.IncorruptHandBell };
                return true;
            default:
                rule = null!;
                return false;
        }
    }

    internal static bool TryBuildInvalidDiagnostic(string domain, out string diagnostic)
    {
        string normalized = (domain ?? string.Empty).Trim().ToLowerInvariant();
        string reason;
        switch (normalized)
        {
            case "interval":
                reason = "detectionInterval (expected finite seconds from 0.05 through 60 inclusive)";
                break;
            case "warning":
                reason = "initialWarningDelay (expected finite seconds from 0 through 60 inclusive)";
                break;
            case "levels":
                reason = "intensityLevels (expected an integer from 1 through 5 inclusive)";
                break;
            case "mapping":
                reason = "distanceToLevel (the final upperNormalizedDistance must be exactly 1)";
                break;
            case "empty":
                reason = "rule with no authored bell field";
                break;
            default:
                diagnostic = string.Empty;
                return false;
        }

        diagnostic = "Relic mechanics patch `" + InvalidPatchName + "` bell rule `" + RelicBellIds.IncorruptHandBell
            + "` at index 0 has invalid " + reason + "; skipping the rule";
        return true;
    }
}

/// <summary>
/// One typed RE02 distance override. Only the public Relic override DTO is produced: the exact
/// <see cref="IncorruptHandBellValues"/> type with only <c>interactionDistance</c> set on each side.
/// </summary>
internal static class RelicBellOverrideDtoFactory
{
    internal static InventoryItemData CreateDistanceOverride(float baselineDistance, float targetDistance)
    {
        if (float.IsNaN(baselineDistance) || float.IsInfinity(baselineDistance) || baselineDistance <= 0f)
            throw new ArgumentOutOfRangeException("baselineDistance");
        if (float.IsNaN(targetDistance) || float.IsInfinity(targetDistance) || targetDistance <= 0f)
            throw new ArgumentOutOfRangeException("targetDistance");

        return new InventoryItemData(RelicBellScenarioCatalog.RelicId)
        {
            effectOverrides = new List<ObjectEffectOverrideValues>
            {
                new ObjectEffectOverrideValues
                {
                    match = new IncorruptHandBellValues { interactionDistance = baselineDistance },
                    values = new IncorruptHandBellValues { interactionDistance = targetDistance },
                },
            },
        };
    }
}

/// <summary>
/// A point-in-time read-only observation. Every nullable field is null when it was not read (or was
/// unavailable); dynamic fields are stored game state only and are not gameplay acceptance.
/// </summary>
internal sealed class RelicBellObservation
{
    internal bool InventoryReady = false;
    internal bool Owned = false;
    internal bool Equipped = false;
    internal bool SnapshotCaptured = false;
    internal int BellValueCount = 0;
    internal float? SnapshotDistance = null;
    internal int LiveBellCount = 0;
    internal string SceneName = string.Empty;
    internal bool LiveFieldsRead = false;
    internal string LiveFieldsError = string.Empty;
    internal float? LiveDistance = null;
    internal int? AudioIntensity = null;
    internal float? HaloDurationReadback = null;
    internal float? UpdateLapse = null;
    internal float? InitialWarningDelayCounter = null;
    internal int? SecretsCount = null;
    internal bool? ClosestTargetPresent = null;
    internal string Error = string.Empty;

    /// <summary>
    /// True only when the deterministic typed-distance invariant for the expected phase holds.
    /// Timers and intensity readbacks are deliberately excluded because they depend on player position
    /// and game frame timing.
    /// </summary>
    internal bool MatchesDistance(float expectedDistance)
    {
        if (!InventoryReady || !Owned || !Equipped) return false;
        if (!string.IsNullOrEmpty(Error) || !string.IsNullOrEmpty(LiveFieldsError)) return false;
        if (!SnapshotCaptured || BellValueCount != 1 || LiveBellCount != 1 || !LiveFieldsRead) return false;
        if (!SnapshotDistance.HasValue || !LiveDistance.HasValue) return false;
        return SnapshotDistance.Value == expectedDistance && LiveDistance.Value == expectedDistance;
    }
}

/// <summary>
/// The deterministic target for one command outcome. Rule activation is never represented as
/// harness-verified; operator-driven phases are labelled as such.
/// </summary>
internal sealed class RelicBellExpectation
{
    internal string Phase = string.Empty;
    internal float? InteractionDistance;
    internal string RuleExpectation = string.Empty;
    internal bool OperatorReportedPhase;
    internal string ExpectedDiagnostic = string.Empty;
}

internal static class RelicBellJson
{
    internal static void AppendNumber(StringBuilder sb, ref bool first, string name, float? value)
    {
        if (!first) sb.Append(',');
        first = false;
        sb.Append(RelicVerificationJson.Quote(name)).Append(':');
        if (!value.HasValue || float.IsNaN(value.Value) || float.IsInfinity(value.Value))
            sb.Append("null");
        else
            sb.Append(value.Value.ToString("R", CultureInfo.InvariantCulture));
    }

    internal static void AppendInt(StringBuilder sb, ref bool first, string name, int? value)
    {
        if (!first) sb.Append(',');
        first = false;
        sb.Append(RelicVerificationJson.Quote(name)).Append(':');
        if (!value.HasValue)
            sb.Append("null");
        else
            sb.Append(value.Value.ToString(CultureInfo.InvariantCulture));
    }

    internal static void AppendNullableBool(StringBuilder sb, ref bool first, string name, bool? value)
    {
        if (!first) sb.Append(',');
        first = false;
        sb.Append(RelicVerificationJson.Quote(name)).Append(':');
        sb.Append(!value.HasValue ? "null" : value.Value ? "true" : "false");
    }

    internal static string BuildObservationJson(RelicBellObservation? observation)
    {
        if (observation == null) return "null";
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        RelicVerificationJson.AppendBool(sb, ref first, "inventoryReady", observation.InventoryReady);
        RelicVerificationJson.AppendBool(sb, ref first, "owned", observation.Owned);
        RelicVerificationJson.AppendBool(sb, ref first, "equipped", observation.Equipped);
        RelicVerificationJson.AppendBool(sb, ref first, "snapshotCaptured", observation.SnapshotCaptured);
        RelicVerificationJson.AppendInt(sb, ref first, "bellValueCount", observation.BellValueCount);
        AppendNumber(sb, ref first, "snapshotDistance", observation.SnapshotDistance);
        RelicVerificationJson.AppendString(sb, ref first, "scene", observation.SceneName ?? string.Empty);
        RelicVerificationJson.AppendInt(sb, ref first, "liveBellCount", observation.LiveBellCount);
        RelicVerificationJson.AppendBool(sb, ref first, "liveFieldsRead", observation.LiveFieldsRead);
        RelicVerificationJson.AppendString(sb, ref first, "liveFieldsError", observation.LiveFieldsError ?? string.Empty);
        AppendNumber(sb, ref first, "liveInteractionDistance", observation.LiveDistance);
        AppendInt(sb, ref first, "audioIntensityReadback", observation.AudioIntensity);
        AppendNumber(sb, ref first, "haloDurationReadback", observation.HaloDurationReadback);
        AppendNumber(sb, ref first, "updateLapseReadback", observation.UpdateLapse);
        AppendNumber(sb, ref first, "initialWarningDelayCounterReadback", observation.InitialWarningDelayCounter);
        AppendInt(sb, ref first, "secretsCountReadback", observation.SecretsCount);
        AppendNullableBool(sb, ref first, "closestTargetPresentReadback", observation.ClosestTargetPresent);
        RelicVerificationJson.AppendString(sb, ref first, "error", observation.Error ?? string.Empty);
        sb.Append('}');
        return sb.ToString();
    }

    internal static string BuildExpectationJson(RelicBellExpectation expectation)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        RelicVerificationJson.AppendString(sb, ref first, "phase", expectation.Phase ?? string.Empty);
        AppendNumber(sb, ref first, "interactionDistance", expectation.InteractionDistance);
        RelicVerificationJson.AppendString(sb, ref first, "ruleExpectation", expectation.RuleExpectation ?? string.Empty);
        RelicVerificationJson.AppendBool(sb, ref first, "operatorReportedPhase", expectation.OperatorReportedPhase);
        RelicVerificationJson.AppendString(sb, ref first, "expectedDiagnostic", expectation.ExpectedDiagnostic ?? string.Empty);
        sb.Append('}');
        return sb.ToString();
    }

    internal static string BuildDistanceTargetJson()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        RelicVerificationJson.AppendString(sb, ref first, "relicId", RelicBellScenarioCatalog.RelicId);
        RelicVerificationJson.AppendString(sb, ref first, "snapshotValuesType", typeof(IncorruptHandBellValues).FullName);
        RelicVerificationJson.AppendString(sb, ref first, "liveField", "interactionDistance");
        AppendNumber(sb, ref first, "vanillaDistance", RelicBellScenarioCatalog.VanillaDistance);
        AppendNumber(sb, ref first, "overrideDistance", RelicBellScenarioCatalog.OverrideDistance);
        RelicVerificationJson.AppendString(sb, ref first, "writePath", "InventoryItemData.effectOverrides + SetValueToAllTargets");
        RelicVerificationJson.AppendString(sb, ref first, "revertPath", "InventoryItemData.RevertValueToAllTargets");
        sb.Append('}');
        return sb.ToString();
    }

    internal static string BuildRuleTargetJson()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        RelicVerificationJson.AppendString(sb, ref first, "patchName", RelicBellScenarioCatalog.ValidPatchName);
        RelicVerificationJson.AppendString(sb, ref first, "externalActivationCommand", "statspatch activate " + RelicBellScenarioCatalog.ValidPatchName);
        RelicVerificationJson.AppendString(sb, ref first, "externalDeactivationCommand", "statspatch deactivate " + RelicBellScenarioCatalog.ValidPatchName);
        RelicVerificationJson.AppendString(sb, ref first, "bell", RelicBellIds.IncorruptHandBell);
        RelicVerificationJson.AppendRaw(sb, ref first, "authoredFields", BuildAuthoredRuleJson());
        RelicVerificationJson.AppendRaw(sb, ref first, "vanillaFallback", BuildVanillaRuleJson());
        RelicVerificationJson.AppendRaw(sb, ref first, "thresholdDistancesAtVanillaDistance50", "[12.5,37.5,50]");
        RelicVerificationJson.AppendString(sb, ref first, "outOfRangeBehavior",
            "The real game computes a candidate; no authored band falls back to the vanilla five-level ceil(5 - normalizedProgress*5) result for that query, reports once per query, and keeps the binding.");
        RelicVerificationJson.AppendString(sb, ref first, "outOfRangeDiagnosticFragment",
            "outside the supported domain 1..3");
        sb.Append('}');
        return sb.ToString();
    }

    private static string BuildAuthoredRuleJson()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        AppendNumber(sb, ref first, "detectionInterval", RelicBellScenarioCatalog.DetectionInterval);
        AppendNumber(sb, ref first, "initialWarningDelay", RelicBellScenarioCatalog.InitialWarningDelay);
        AppendInt(sb, ref first, "intensityLevels", RelicBellScenarioCatalog.IntensityLevels);
        RelicVerificationJson.AppendRaw(sb, ref first, "distanceToLevel",
            "[{\"upperNormalizedDistance\":0.25,\"level\":3},{\"upperNormalizedDistance\":0.75,\"level\":2},{\"upperNormalizedDistance\":1,\"level\":1}]");
        sb.Append('}');
        return sb.ToString();
    }

    private static string BuildVanillaRuleJson()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        AppendNumber(sb, ref first, "detectionInterval", 3f);
        AppendNumber(sb, ref first, "initialWarningDelay", 3f);
        AppendInt(sb, ref first, "intensityLevels", 5);
        sb.Append('}');
        return sb.ToString();
    }

    internal static string BuildStringArray(IEnumerable<string> values)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('[');
        bool first = true;
        foreach (string value in values)
        {
            if (!first) sb.Append(',');
            first = false;
            sb.Append(RelicVerificationJson.Quote(value));
        }
        sb.Append(']');
        return sb.ToString();
    }

    internal static string BuildExpectedDiagnosticsJson()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        foreach (string mode in RelicBellScenarioCatalog.GetInvalidModes())
        {
            RelicBellScenarioCatalog.TryBuildInvalidDiagnostic(mode, out string diagnostic);
            RelicVerificationJson.AppendString(sb, ref first, mode, diagnostic);
        }
        sb.Append('}');
        return sb.ToString();
    }

    internal static string BuildKnownGapsJson()
    {
        return BuildStringArray(new string[]
        {
            "No public production API lets TestMod activate or deactivate a registered RelicMechanicsPatch; the operator must use statspatch activate/deactivate and the harness cannot verify activation state.",
            "No public production API exposes PatchSession ownership or the immutable RelicBellPlan; rule values in evidence are static scenario targets, not readbacks from the active plan.",
            "No public production API subscribes to, samples, or traces the game's Update cadence or warning delay; updateLapse and warning counter fields are point-in-time readbacks and cannot prove timing behavior.",
            "TestMod cannot read BepInEx log diagnostics; invalid-domain and fallback diagnostics must be captured from the raw log by the operator.",
            "No production hook is added for TestMod to trigger or observe real detection gameplay programmatically; range behavior, warning, halo/audio feedback, and timing require an approved live player observation.",
            "The registry has no unregister API; the invalid carrier remains registered with bellRules cleared after clear-invalid or reset and must be deactivated externally if it was activated.",
        });
    }

    internal static string BuildPlayerObservationStepsJson()
    {
        return BuildStringArray(new string[]
        {
            "Run only in an approved disposable or mirrored profile with a captured build/profile identity; this command output is never gameplay proof by itself.",
            "Own and equip RE02 through normal game progress or the approved verification setup; the harness never grants or equips a Relic.",
            "Baseline: run statstest relicbell observe and confirm snapshotDistance and liveInteractionDistance both read the vanilla 50; record the raw observation.",
            "Distance phase: run statstest relicbell apply, then statstest relicbell observe and confirm both distance reads are 20. In game, a wall between 20 and 50 game units must no longer trigger warning while a wall inside 20 still does. Run statstest relicbell revert and observe both reads back at 50.",
            "Rules phase: keep RE02 equipped and distance at baseline 50. Run statstest relicbell rules-baseline, then externally run statspatch activate testmod_a_re02_bell_rules. Run statstest relicbell rules-active and record raw game behavior: warning starts after about 1.25 s and scan feedback repeats about every 0.75 s. At wall distances below 12.5, from 12.5 inclusive, from 37.5 inclusive, and at or beyond 50, record audioIntensityReadback/haloDurationReadback plus what the player actually sees and hears.",
            "Out-of-range fallback: with the valid rule active, stand at a wall distance producing normalized progress >= 1 (at least 50 with baseline distance); copy the raw BepInEx diagnostic mentioning outside the supported domain 1..3 and the vanilla result used for this query, and confirm the rule still works when returning inside the authored bands.",
            "Rules revert: externally run statspatch deactivate testmod_a_re02_bell_rules, run statstest relicbell rules-reverted, and record gameplay returning to the 3 s cadence, 3 s warning delay and five vanilla levels.",
            "Invalid domains: run statstest relicbell arm-invalid interval (or warning, levels, mapping, empty), externally run statspatch activate testmod_a_re02_bell_invalid, copy the raw warning diagnostic from the log, run statstest relicbell invalid-observe, then externally deactivate the invalid patch and run statstest relicbell clear-invalid.",
            "Finish with statstest relicbell revert if a distance override remains, then statstest relicbell reset. Confirm statspatch list shows both TestMod rules patches inactive before ending the approved session.",
        });
    }

    internal static string BuildCatalogLine(string owner, bool registrationCallReturned = false)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(RelicBellScenarioCatalog.Marker);
        sb.Append('{');
        bool first = true;
        RelicVerificationJson.AppendString(sb, ref first, "schema", RelicBellScenarioCatalog.Schema);
        RelicVerificationJson.AppendString(sb, ref first, "owner", owner ?? string.Empty);
        RelicVerificationJson.AppendString(sb, ref first, "scenario", RelicBellScenarioCatalog.ScenarioId);
        RelicVerificationJson.AppendString(sb, ref first, "relicId", RelicBellScenarioCatalog.RelicId);
        RelicVerificationJson.AppendString(sb, ref first, "action", "catalog");
        RelicVerificationJson.AppendString(sb, ref first, "status", "STATIC_REFERENCE_DATA_ONLY");
        RelicVerificationJson.AppendBool(sb, ref first, "registrationCallReturned", registrationCallReturned);
        RelicVerificationJson.AppendBool(sb, ref first, "registrationVerified", false);
        RelicVerificationJson.AppendString(sb, ref first, "classification", RelicBellScenarioCatalog.Classification);
        RelicVerificationJson.AppendString(sb, ref first, "claimScope", RelicBellScenarioCatalog.ClaimScope);
        RelicVerificationJson.AppendBool(sb, ref first, "gameplayEffectVerified", false);
        RelicVerificationJson.AppendBool(sb, ref first, "ruleActivationVerified", false);
        RelicVerificationJson.AppendBool(sb, ref first, "diagnosticReadbackByHarness", false);
        RelicVerificationJson.AppendString(sb, ref first, "validPatchName", RelicBellScenarioCatalog.ValidPatchName);
        RelicVerificationJson.AppendString(sb, ref first, "validPatchActiveType", "Manually");
        RelicVerificationJson.AppendString(sb, ref first, "invalidCarrierPatchName", RelicBellScenarioCatalog.InvalidPatchName);
        RelicVerificationJson.AppendString(sb, ref first, "invalidCarrierPatchActiveType", "Manually");
        RelicVerificationJson.AppendString(sb, ref first, "registrationPath", "TestMod startup calls public ModServiceProvider.RegisterStatsPatch(BaseStatsPatch); activation is external only");
        RelicVerificationJson.AppendRaw(sb, ref first, "distanceTarget", BuildDistanceTargetJson());
        RelicVerificationJson.AppendRaw(sb, ref first, "ruleTarget", BuildRuleTargetJson());
        RelicVerificationJson.AppendRaw(sb, ref first, "invalidRuleModes", BuildStringArray(RelicBellScenarioCatalog.GetInvalidModes()));
        RelicVerificationJson.AppendRaw(sb, ref first, "expectedDiagnostics", BuildExpectedDiagnosticsJson());
        RelicVerificationJson.AppendRaw(sb, ref first, "playerObservationSteps", BuildPlayerObservationStepsJson());
        RelicVerificationJson.AppendRaw(sb, ref first, "knownPublicApiGaps", BuildKnownGapsJson());
        sb.Append('}');
        return sb.ToString();
    }
}
