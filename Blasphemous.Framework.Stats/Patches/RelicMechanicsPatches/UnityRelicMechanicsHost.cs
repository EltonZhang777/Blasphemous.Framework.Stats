using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using Framework.Managers;
using HutongGames.PlayMaker;
using System.Collections.Generic;
using Tools.Playmaker2;
using Tools.Playmaker2.Condition;
using Tools.Items;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Blasphemous.Framework.Stats.Patches.RelicMechanicsPatches;

/// <summary>
/// Production read-only mechanics host. It discovers live PlayMaker condition actions and describes
/// them as plain observations for the pure core. It never invokes an FSM action, changes a
/// condition's fields, or writes inventory, save, UI, or camera state.
/// </summary>
internal sealed class UnityRelicMechanicsHost : IRelicMechanicsHost, IRelicBellMechanicsHost
{
    internal static UnityRelicMechanicsHost Instance { get; } = new UnityRelicMechanicsHost();

    private UnityRelicMechanicsHost()
    {
    }

    public IEnumerable<RelicGateLiveTarget> FindLiveGateTargets()
    {
        var targets = new List<RelicGateLiveTarget>();
        string sceneName = ReadSceneName();
        PlayMakerFSM[] fsms = UnityEngine.Object.FindObjectsOfType<PlayMakerFSM>();

        foreach (PlayMakerFSM fsm in fsms)
        {
            if (fsm == null || fsm.Fsm == null)
                continue;

            FsmState[] states = fsm.FsmStates;
            if (states == null)
                continue;

            foreach (FsmState state in states)
            {
                if (state == null)
                    continue;

                FsmStateAction[] actions = state.Actions;
                if (actions == null)
                    continue;

                foreach (FsmStateAction action in actions)
                {
                    InventoryBase inventory = action as InventoryBase;
                    if (inventory == null)
                        continue;

                    RelicGateActionKind kind;
                    if (action is ItemIsEquiped)
                        kind = RelicGateActionKind.ItemIsEquiped;
                    else if (action is ItemIsOwned)
                        kind = RelicGateActionKind.ItemIsOwned;
                    else
                        continue;

                    ItemIsEquiped equipAction = action as ItemIsEquiped;
                    ItemIsOwned ownedAction = action as ItemIsOwned;
                    string expectedRelicId = equipAction != null ? "RE04" : ownedAction != null ? "RE03" : string.Empty;

                    RelicGateObservation observation = CreateObservation(
                        kind,
                        action,
                        sceneName,
                        ReadConfiguredItemId(inventory),
                        ReadConfiguredItemType(inventory));

                    // Only the declared RE04/RE03 sites are binding candidates. The resolver still
                    // verifies every identity field before associating this handle with a gate.
                    if (!string.Equals(observation.ItemId, expectedRelicId, System.StringComparison.Ordinal)
                        || !RelicGateCatalog.TryMatch(observation, out RelicGateDefinition _))
                    {
                        continue;
                    }

                    targets.Add(new RelicGateLiveTarget(action, observation));
                }
            }
        }

        return targets;
    }

    /// <summary>
    /// Enumerates all bell components belonging to loaded scenes, including inactive objects and
    /// components on prefab instances. Assets without a valid scene are excluded. The components are
    /// never modified; their timing and intensity fields remain owned by the game's own update flow.
    /// </summary>
    public IEnumerable<RelicBellLiveTarget> FindLiveBellTargets()
    {
        var targets = new List<RelicBellLiveTarget>();
        IncorruptHandBell[] bells = Resources.FindObjectsOfTypeAll<IncorruptHandBell>();
        foreach (IncorruptHandBell bell in bells)
        {
            if (bell == null || bell.gameObject == null || !bell.gameObject.scene.IsValid())
                continue;

            targets.Add(new RelicBellLiveTarget(bell, RelicBellIds.IncorruptHandBell));
        }

        return targets;
    }

    /// <summary>
    /// Builds the observation for a Harmony invocation from the action identity and the actual call
    /// arguments. The native Relic subtype and item value must match the named gate.
    /// </summary>
    internal static RelicGateObservation CreateInvocationObservation(
        RelicGateActionKind kind,
        InventoryBase action,
        string itemId,
        InventoryManager.ItemType itemType)
    {
        return CreateObservation(
            kind,
            action,
            ReadSceneName(),
            itemId ?? string.Empty,
            itemType == InventoryManager.ItemType.Relic);
    }

    private static RelicGateObservation CreateObservation(
        RelicGateActionKind kind,
        FsmStateAction action,
        string sceneName,
        string itemId,
        bool isRelic)
    {
        return new RelicGateObservation
        {
            Action = kind,
            SceneName = sceneName,
            GameObjectName = ReadGameObjectName(action),
            FsmName = ReadFsmName(action),
            StateName = ReadStateName(action),
            ItemId = itemId ?? string.Empty,
            IsRelic = isRelic,
        };
    }

    private static string ReadSceneName()
    {
        return SceneManager.GetActiveScene().name ?? string.Empty;
    }

    private static string ReadGameObjectName(FsmStateAction action)
    {
        if (action == null)
            return string.Empty;

        if (action.Owner != null)
            return action.Owner.name ?? string.Empty;

        return action.Fsm != null && action.Fsm.GameObject != null
            ? action.Fsm.GameObject.name ?? string.Empty
            : string.Empty;
    }

    private static string ReadFsmName(FsmStateAction action)
    {
        return action != null && action.Fsm != null && action.Fsm.Name != null
            ? action.Fsm.Name
            : string.Empty;
    }

    private static string ReadStateName(FsmStateAction action)
    {
        return action != null && action.State != null && action.State.Name != null
            ? action.State.Name
            : string.Empty;
    }

    private static string ReadConfiguredItemId(InventoryBase inventory)
    {
        return inventory.objectId != null && inventory.objectId.Value != null
            ? inventory.objectId.Value
            : string.Empty;
    }

    private static bool ReadConfiguredItemType(InventoryBase inventory)
    {
        return inventory.itemType != null
            && inventory.itemType.Value == (int)InventoryManager.ItemType.Relic;
    }
}
