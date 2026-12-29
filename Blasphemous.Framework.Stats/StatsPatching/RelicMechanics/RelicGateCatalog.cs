using System;

namespace Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;

/// <summary>
/// The two vanilla PlayMaker condition actions that contain the supported Relic gates.
/// </summary>
internal enum RelicGateActionKind
{
    ItemIsEquiped,
    ItemIsOwned,
}

/// <summary>
/// A plain-data description of a Relic condition call site. Production adapters fill it from the
/// PlayMaker action and its invocation; tests fill it without Unity or game objects.
/// </summary>
internal sealed class RelicGateObservation
{
    internal RelicGateActionKind Action { get; set; }
    internal string SceneName { get; set; } = string.Empty;
    internal string GameObjectName { get; set; } = string.Empty;
    internal string FsmName { get; set; } = string.Empty;
    internal string StateName { get; set; } = string.Empty;
    internal string ItemId { get; set; } = string.Empty;
    internal bool IsRelic { get; set; }
}

/// <summary>
/// One supported named gate and the exact vanilla identity that distinguishes it from unrelated
/// inventory conditions.
/// </summary>
internal sealed class RelicGateDefinition
{
    internal RelicGateDefinition(
        string id,
        RelicGateActionKind action,
        string sceneId,
        string gameObjectName,
        string fsmName,
        string stateName,
        string itemId)
    {
        Id = id;
        Action = action;
        SceneId = sceneId;
        GameObjectName = gameObjectName;
        FsmName = fsmName;
        StateName = stateName;
        ItemId = itemId;
    }

    internal string Id { get; }
    internal RelicGateActionKind Action { get; }
    internal string SceneId { get; }
    internal string GameObjectName { get; }
    internal string FsmName { get; }
    internal string StateName { get; }
    internal string ItemId { get; }
}

/// <summary>
/// Pure catalogue and matcher for the eight supported Relic gameplay gates. Matching is exact on the
/// action kind, scene, GameObject, FSM, state, Relic parameter, and Relic item branch.
/// </summary>
internal static class RelicGateCatalog
{
    private const string Re04Scene = "D01Z05S21";
    private const string Re04State = "Is RE04 equipped?";
    private const string Re04Fsm = "Puzzle Check";
    private const string Re03State = "Penitent has RE03?";
    private const string Re03Fsm = "FSM";

    internal static readonly RelicGateDefinition[] All =
    [
        new RelicGateDefinition(
            RelicGateIds.Re04LeftPuzzleCheck,
            RelicGateActionKind.ItemIsEquiped,
            Re04Scene,
            "LeftPuzzleCheck",
            Re04Fsm,
            Re04State,
            "RE04"),
        new RelicGateDefinition(
            RelicGateIds.Re04RightPuzzleCheck,
            RelicGateActionKind.ItemIsEquiped,
            Re04Scene,
            "RightPuzzleCheck",
            Re04Fsm,
            Re04State,
            "RE04"),
        CreateRedento(RelicGateIds.Re03RedentoD01Z03S06, "D01Z03S06"),
        CreateRedento(RelicGateIds.Re03RedentoD03Z01S03, "D03Z01S03"),
        CreateRedento(RelicGateIds.Re03RedentoD04BZ02S01, "D04BZ02S01"),
        CreateRedento(RelicGateIds.Re03RedentoD04Z01S04, "D04Z01S04"),
        CreateRedento(RelicGateIds.Re03RedentoD04Z02S20, "D04Z02S20"),
        CreateRedento(RelicGateIds.Re03RedentoD17Z01S04, "D17Z01S04"),
    ];

    internal static bool TryFind(string id, out RelicGateDefinition definition)
    {
        foreach (RelicGateDefinition candidate in All)
        {
            if (string.Equals(candidate.Id, id, StringComparison.Ordinal))
            {
                definition = candidate;
                return true;
            }
        }

        definition = null;
        return false;
    }

    internal static bool TryMatch(RelicGateObservation observation, out RelicGateDefinition definition)
    {
        if (observation == null || !observation.IsRelic)
        {
            definition = null;
            return false;
        }

        string sceneId = NormalizeSceneId(observation.SceneName);
        foreach (RelicGateDefinition candidate in All)
        {
            if (candidate.Action == observation.Action
                && IsExact(candidate.SceneId, sceneId)
                && IsExact(candidate.GameObjectName, observation.GameObjectName)
                && IsExact(candidate.FsmName, observation.FsmName)
                && IsExact(candidate.StateName, observation.StateName)
                && IsExact(candidate.ItemId, observation.ItemId))
            {
                definition = candidate;
                return true;
            }
        }

        definition = null;
        return false;
    }

    private static RelicGateDefinition CreateRedento(string id, string sceneId)
    {
        return new RelicGateDefinition(
            id,
            RelicGateActionKind.ItemIsOwned,
            sceneId,
            "Redento",
            Re03Fsm,
            Re03State,
            "RE03");
    }

    private static string NormalizeSceneId(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName))
            return string.Empty;

        const string logicSuffix = "_LOGIC";
        return sceneName.EndsWith(logicSuffix, StringComparison.OrdinalIgnoreCase)
            ? sceneName.Substring(0, sceneName.Length - logicSuffix.Length)
            : sceneName;
    }

    private static bool IsExact(string expected, string actual)
    {
        return string.Equals(expected, actual, StringComparison.Ordinal);
    }
}
