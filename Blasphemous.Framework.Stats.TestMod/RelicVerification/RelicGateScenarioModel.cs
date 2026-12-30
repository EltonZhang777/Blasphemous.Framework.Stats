using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;

namespace Blasphemous.Framework.Stats.TestMod.RelicVerification;

/// <summary>
/// Test-only evidence and protocol constants for the REL #129 verification scenario.
/// This model never changes game state and never upgrades a player report into a gameplay pass.
/// </summary>
internal static class RelicGateScenarioProtocol
{
    internal const string Classification = "test-only-relic-gate-scenario-evidence-not-gameplay-pass";
    internal const string RuleStateActor = "operator-reported-after-statspatch-list-unverified-by-testmod";
    internal const string InventoryEvidenceKind = "in-memory-persistent-projection-not-disk-save";
    internal const string RegistrationEvidence = "request-returned-acceptance-not-readable-by-testmod";
}

internal sealed class RelicGateScenarioTarget
{
    internal string GateId { get; }
    internal string SceneId { get; }
    internal string GameObjectName { get; }
    internal string Consumer { get; }
    internal string ItemId { get; }
    internal string Action { get; }
    internal string RequiredRule { get; }

    internal RelicGateScenarioTarget(
        string gateId,
        string sceneId,
        string gameObjectName,
        string consumer,
        string itemId,
        string action,
        string requiredRule)
    {
        GateId = gateId;
        SceneId = sceneId;
        GameObjectName = gameObjectName;
        Consumer = consumer;
        ItemId = itemId;
        Action = action;
        RequiredRule = requiredRule;
    }

    internal string PatchName
    {
        get { return "rel129_gate_" + GateId.Replace('.', '_').ToLowerInvariant() + "_true"; }
    }

    internal string ConsumerIdentity
    {
        get { return GameObjectName + "/" + Consumer; }
    }
}

internal static class RelicGateScenarioCatalog
{
    internal const string TileAffected = "tileable.affectedByRelic";
    internal const string TileRadiusDefault = "tileable.radius.default";
    internal const string TileRadiusInstance = "tileable.radius.instance";
    internal const string TileEquipped = "tileable.relicEquipped";

    internal const string PatchAffected = "rel129_tile_affected_relic_false";
    internal const string PatchRadiusDefault = "rel129_tile_radius_default_24";
    internal const string PatchEquipped = "rel129_tile_relic_equipped_runtime_true";
    internal const string DynamicRadiusPrefix = "rel129_tile_radius_instance_";

    internal const float RadiusDefaultOverride = 24f;
    internal const float RadiusInstanceOverride = 5.5f;
    internal const string RelicId = "RE10";

    private static readonly RelicGateScenarioTarget[] GateTargets =
    {
        new RelicGateScenarioTarget(
            "RE04.LeftPuzzleCheck", "D01Z05S21", "LeftPuzzleCheck",
            "FSM/Puzzle Check/Is RE04 equipped?", "RE04", "ItemIsEquiped", "RE04"),
        new RelicGateScenarioTarget(
            "RE04.RightPuzzleCheck", "D01Z05S21", "RightPuzzleCheck",
            "FSM/Puzzle Check/Is RE04 equipped?", "RE04", "ItemIsEquiped", "RE04"),
        new RelicGateScenarioTarget(
            "RE03.Redento.D01Z03S06", "D01Z03S06", "Redento",
            "FSM/Penitent has RE03?", "RE03", "ItemIsOwned", "RE03"),
        new RelicGateScenarioTarget(
            "RE03.Redento.D03Z01S03", "D03Z01S03", "Redento",
            "FSM/Penitent has RE03?", "RE03", "ItemIsOwned", "RE03"),
        new RelicGateScenarioTarget(
            "RE03.Redento.D04BZ02S01", "D04BZ02S01", "Redento",
            "FSM/Penitent has RE03?", "RE03", "ItemIsOwned", "RE03"),
        new RelicGateScenarioTarget(
            "RE03.Redento.D04Z01S04", "D04Z01S04", "Redento",
            "FSM/Penitent has RE03?", "RE03", "ItemIsOwned", "RE03"),
        new RelicGateScenarioTarget(
            "RE03.Redento.D04Z02S20", "D04Z02S20", "Redento",
            "FSM/Penitent has RE03?", "RE03", "ItemIsOwned", "RE03"),
        new RelicGateScenarioTarget(
            "RE03.Redento.D17Z01S04", "D17Z01S04", "Redento",
            "FSM/Penitent has RE03?", "RE03", "ItemIsOwned", "RE03")
    };

    internal static readonly string[] TileScenarios =
    {
        TileAffected, TileRadiusDefault, TileRadiusInstance, TileEquipped
    };

    internal static IList<RelicGateScenarioTarget> Gates
    {
        get { return Array.AsReadOnly(GateTargets); }
    }

    internal static bool TryFindGate(string gateId, out RelicGateScenarioTarget? target)
    {
        target = null;
        foreach (RelicGateScenarioTarget candidate in GateTargets)
        {
            if (string.Equals(candidate.GateId, gateId, StringComparison.Ordinal))
            {
                target = candidate;
                return true;
            }
        }
        return false;
    }

    internal static bool IsTileScenario(string scenario)
    {
        return Array.IndexOf(TileScenarios, scenario) >= 0;
    }

    internal static string FormatFloat(float value)
    {
        return value.ToString("R", CultureInfo.InvariantCulture);
    }
}

internal static class RelicGatePatchFactory
{
    private static RelicMechanicsPatch Manual(string name)
    {
        return new RelicMechanicsPatch
        {
            name = name,
            activeType = BaseStatsPatch.ActiveType.Manually,
            activeFlag = string.Empty,
            gateRules = new List<RelicGateRule>(),
            bellRules = new List<RelicBellRule>(),
            fieldRules = new List<RelicFieldRule>()
        };
    }

    internal static RelicMechanicsPatch Gate(RelicGateScenarioTarget target)
    {
        RelicMechanicsPatch patch = Manual(target.PatchName);
        patch.gateRules.Add(new RelicGateRule { gate = target.GateId, forceResult = true });
        return patch;
    }

    internal static RelicMechanicsPatch TileAffected()
    {
        RelicMechanicsPatch patch = Manual(RelicGateScenarioCatalog.PatchAffected);
        patch.fieldRules.Add(new RelicFieldRule
        {
            family = RelicFieldIds.TileableGeo,
            field = RelicFieldIds.AffectedByRelic,
            boolValue = false
        });
        return patch;
    }

    internal static RelicMechanicsPatch TileRadiusDefault()
    {
        RelicMechanicsPatch patch = Manual(RelicGateScenarioCatalog.PatchRadiusDefault);
        patch.fieldRules.Add(new RelicFieldRule
        {
            family = RelicFieldIds.TileableGeo,
            field = RelicFieldIds.RelicEffectiveRadius,
            floatValue = RelicGateScenarioCatalog.RadiusDefaultOverride
        });
        return patch;
    }

    internal static RelicMechanicsPatch TileRadiusInstance(string name, RelicInstanceSelector selector)
    {
        if (selector == null) throw new ArgumentNullException(nameof(selector));
        RelicMechanicsPatch patch = Manual(name);
        patch.fieldRules.Add(new RelicFieldRule
        {
            family = RelicFieldIds.TileableGeo,
            field = RelicFieldIds.RelicEffectiveRadius,
            floatValue = RelicGateScenarioCatalog.RadiusInstanceOverride,
            instance = new RelicInstanceSelector
            {
                scene = selector.scene,
                path = selector.path,
                componentType = selector.componentType,
                occurrence = selector.occurrence
            }
        });
        return patch;
    }

    internal static RelicMechanicsPatch TileEquipped()
    {
        RelicMechanicsPatch patch = Manual(RelicGateScenarioCatalog.PatchEquipped);
        patch.fieldRules.Add(new RelicFieldRule
        {
            family = RelicFieldIds.TileableGeo,
            field = RelicFieldIds.RelicEquipped,
            boolValue = true
        });
        return patch;
    }
}

internal sealed class RelicGateSceneRead
{
    internal bool Available { get; set; }
    internal string SceneId { get; set; } = string.Empty;
    internal string Error { get; set; } = string.Empty;
}

internal sealed class RelicGateInventoryRead
{
    internal bool Available { get; set; }
    internal string Error { get; set; } = string.Empty;
    internal string[] OwnedRelics { get; set; } = new string[0];
    internal string[] RelicSlots { get; set; } = new string[0];
    internal string PersistentProjection { get; set; } = string.Empty;
    internal bool Re03Owned { get; set; }
    internal bool Re03Equipped { get; set; }
    internal bool Re04Owned { get; set; }
    internal bool Re04Equipped { get; set; }
    internal bool Re10Owned { get; set; }
    internal bool Re10Equipped { get; set; }
    internal string[] EventFlags { get; set; } = new string[0];
    internal bool EventFlagsAvailable { get; set; }
    internal string EventFlagsError { get; set; } = string.Empty;
}

internal sealed class RelicGateTileableRead
{
    internal bool Available { get; set; }
    internal string Error { get; set; } = string.Empty;
    internal RelicGateTileableEntry[] Entries { get; set; } = new RelicGateTileableEntry[0];
}

internal sealed class RelicGateTileableEntry
{
    internal string SceneId { get; set; } = string.Empty;
    internal string HierarchyPath { get; set; } = string.Empty;
    internal string ComponentType { get; set; } = string.Empty;
    internal int Occurrence { get; set; }
    internal bool AffectedByRelic { get; set; }
    internal float RelicEffectiveRadius { get; set; }
    internal string CurrentState { get; set; } = string.Empty;
    internal bool DistanceAvailable { get; set; }
    internal float Distance { get; set; }
    internal string DistanceError { get; set; } = string.Empty;

    internal string Identity
    {
        get
        {
            return SceneId + "|" + HierarchyPath + "|" + ComponentType + "|"
                + Occurrence.ToString(CultureInfo.InvariantCulture);
        }
    }
}

internal interface IRelicGateScenarioGameIO
{
    RelicGateSceneRead ReadActiveScene();
    RelicGateInventoryRead ReadInventoryAndFlags();
    RelicGateTileableRead ReadTileables();
}

internal sealed class RelicGateScenarioResult
{
    internal string StatusCode { get; }
    internal string[] EvidenceLines { get; }
    internal string ConsoleLine { get; }
    internal bool Accepted { get; }

    internal RelicGateScenarioResult(
        string statusCode,
        string[] evidenceLines,
        string consoleLine,
        bool accepted)
    {
        StatusCode = statusCode;
        EvidenceLines = evidenceLines;
        ConsoleLine = consoleLine;
        Accepted = accepted;
    }
}

internal static class RelicGateScenarioText
{
    internal static string Clean(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return value!.Replace("\r", " ").Replace("\n", " ").Replace("\"", "'");
    }

    internal static string List(IEnumerable<string>? values)
    {
        if (values == null) return "unavailable";
        return "[" + string.Join(",", values.Select(Clean).ToArray()) + "]";
    }

    internal static string Bool(bool value)
    {
        return value ? "true" : "false";
    }
}

/// <summary>
/// Pure command-argument adapter shared by the CheatConsole partial command and deterministic tests.
/// It only dispatches to evidence operations; it never calls a Unity or game API directly.
/// </summary>
internal static class RelicGateCommandDispatcher
{
    internal static RelicGateScenarioResult Execute(string[]? parameters, RelicGateScenario scenario)
    {
        if (scenario == null) throw new ArgumentNullException(nameof(scenario));
        if (parameters == null || parameters.Length < 2)
        {
            return scenario.RejectCommand("use relicgate list|status|reset|gate|tileable; complete syntax is in statstest help and the runbook");
        }
        string action = (parameters[1] ?? string.Empty).ToLowerInvariant();
        switch (action)
        {
            case "list":
                return parameters.Length == 2 ? scenario.List() : scenario.RejectCommand("list takes no arguments");
            case "status":
                return parameters.Length == 2 ? scenario.Status() : scenario.RejectCommand("status takes no arguments");
            case "reset":
                return parameters.Length == 2 ? scenario.Reset() : scenario.RejectCommand("reset takes no arguments");
            case "gate":
                return parameters.Length == 6
                    ? scenario.RecordGate(parameters[2], parameters[3], parameters[4], parameters[5])
                    : scenario.RejectCommand("gate requires: gate <exact-gate-id> <baseline|patched|reverted> <blocked|passed> <rule-inactive|rule-active>");
            case "tileable":
                return DispatchTileable(parameters, scenario);
            default:
                return scenario.RejectCommand("unknown relicgate action '" + action + "'");
        }
    }

    private static RelicGateScenarioResult DispatchTileable(string[] parameters, RelicGateScenario scenario)
    {
        if (parameters.Length < 3)
        {
            return scenario.RejectCommand("tileable requires scan, select <index>, or <scenario> <phase> <hidden|shown> <rule-state>");
        }
        string verb = (parameters[2] ?? string.Empty).ToLowerInvariant();
        if (verb == "scan")
        {
            return parameters.Length == 3 ? scenario.ScanTileables() : scenario.RejectCommand("tileable scan takes no arguments");
        }
        if (verb == "select")
        {
            return parameters.Length == 4 ? scenario.SelectTileable(parameters[3]) : scenario.RejectCommand("tileable select requires one index from tileable scan");
        }
        if (parameters.Length != 6)
        {
            return scenario.RejectCommand("tileable record requires: tileable <scenario> <baseline|patched|reverted> <hidden|shown> <rule-inactive|rule-active>");
        }
        return scenario.RecordTileable(parameters[2], parameters[3], parameters[4], parameters[5]);
    }
}
