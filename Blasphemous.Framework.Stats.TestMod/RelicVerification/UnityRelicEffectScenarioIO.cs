using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Relics;
using Framework.Inventory;
using Framework.Managers;
using Gameplay.GameControllers.Entities;
using Gameplay.GameControllers.Environment.AreaEffects;
using Gameplay.GameControllers.Penitent;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Blasphemous.Framework.Stats.TestMod.RelicVerification;

/// <summary>
/// TestMod A live-game adapter for the RelicEffect scenarios. Observation is read-only and uses
/// public Unity/game properties plus the public <see cref="InventoryItemData"/> snapshot API.
/// The only RelicEffect lifecycle mutation is the Relic-only public DTO applied through
/// <see cref="InventoryItemData.SetValueToAllTargets"/> and released through
/// <see cref="InventoryItemData.RevertValueToAllTargets"/>. Seed/conflict writes are explicit,
/// raw public area/trap writes that simulate an external precondition or later writer; they are
/// never attributed to a third-party mod and are never used as gameplay pass evidence.
/// </summary>
internal sealed class UnityRelicEffectScenarioIO : IRelicEffectScenarioIO
{
    internal static UnityRelicEffectScenarioIO Instance { get; } = new UnityRelicEffectScenarioIO();

    private InventoryItemData? _patch;

    internal UnityRelicEffectScenarioIO()
    {
    }

    public RelicEffectScenarioObservation Observe(RelicEffectScenarioDefinition definition)
    {
        RelicEffectScenarioObservation observation = new RelicEffectScenarioObservation();
        try
        {
            InventoryManager inventory = Core.InventoryManager;
            if (inventory == null)
            {
                observation.Error = "Core.InventoryManager-is-null";
                return observation;
            }
            observation.InventoryReady = true;
            observation.Owned = inventory.IsRelicOwned(definition.RelicId);
            observation.Equipped = inventory.IsRelicEquipped(definition.RelicId);
            BaseInventoryObject item = inventory.GetRelic(definition.RelicId);
            if (item == null)
            {
                observation.Error = "Relic-not-found:" + definition.RelicId;
                return observation;
            }
            Relic? relic = item as Relic;
            if (relic == null || relic.gameObject == null)
            {
                observation.Error = "Relic-target-not-readable:" + definition.RelicId;
                return observation;
            }

            observation.RelicRead = true;
            observation.RelicTarget = relic.ToString();
            observation.RelicPath = HierarchyPath(relic.transform);
            observation.RelicScene = relic.gameObject.scene.name;
            observation.RelicInstanceId = relic.GetInstanceID();
            observation.Scene = SceneManager.GetActiveScene().name;

            MonoBehaviour[] behaviours = relic.gameObject.GetComponents<MonoBehaviour>();
            for (int index = 0; index < behaviours.Length; index++)
            {
                MonoBehaviour behaviour = behaviours[index];
                if (behaviour == null) continue;
                Type behaviourType = behaviour.GetType();
                RelicEffectComponentObservation component = new RelicEffectComponentObservation
                {
                    Type = behaviourType.FullName ?? behaviourType.Name,
                    InstanceId = behaviour.GetInstanceID(),
                    Enabled = behaviour.enabled
                };
                if (behaviour is RelicEffect)
                    observation.RelicEffects.Add(component);
                else
                    observation.OtherComponents.Add(component);
            }
            SortComponents(observation.RelicEffects);
            SortComponents(observation.OtherComponents);

            if (definition.TracksTrap) ReadTrap(observation);
            if (definition.TracksAreas) ReadAreas(observation, definition.AreaKind);
            return observation;
        }
        catch (Exception ex)
        {
            observation.Error = ex.GetType().Name + ":" + (ex.Message ?? string.Empty);
            return observation;
        }
    }

    public RelicEffectScenarioOperationResult Apply(RelicEffectScenarioDefinition definition)
    {
        try
        {
            if (_patch != null)
            {
                // Defensive release of a DTO left by an earlier failed call. Activation is gated on
                // a matching baseline and the harness holds a live DTO while active, so this only
                // guards against a stale adapter instance.
                try { _patch.RevertValueToAllTargets(); }
                catch (Exception) { }
                _patch = null;
            }

            InventoryItemData patch = new InventoryItemData(definition.RelicId);
            IItemEffectValues values = CreateValues(definition);
            if (definition.Mutation == RelicEffectMutation.Add)
            {
                patch.effectAdditions = new List<IItemEffectValues> { values };
            }
            else
            {
                patch.effectDeletions = new List<IItemEffectValues> { values };
            }
            _patch = patch;
            patch.SetValueToAllTargets();
            return RelicEffectScenarioOperationResult.Ok();
        }
        catch (Exception ex)
        {
            return RelicEffectScenarioOperationResult.Failed(Describe(ex));
        }
    }

    public RelicEffectScenarioOperationResult Revert(RelicEffectScenarioDefinition definition)
    {
        if (_patch == null) return RelicEffectScenarioOperationResult.Failed("NoPatchDto");
        try
        {
            InventoryItemData patch = _patch;
            patch.RevertValueToAllTargets();
            _patch = null;
            return RelicEffectScenarioOperationResult.Ok();
        }
        catch (Exception ex)
        {
            return RelicEffectScenarioOperationResult.Failed(Describe(ex));
        }
    }

    public RelicEffectScenarioOperationResult SeedPreDisabled(
        RelicEffectScenarioDefinition definition,
        RelicEffectAreaObservation target)
    {
        try
        {
            if (definition.AreaKind == "mud")
            {
                MudAreaEffect[] areas = UnityEngine.Object.FindObjectsOfType<MudAreaEffect>();
                for (int index = 0; index < areas.Length; index++)
                {
                    MudAreaEffect area = areas[index];
                    if (area == null) continue;
                    if (!MatchesArea(area, area.ToString(), target)) continue;
                    area.EnableEffect(false);
                    return RelicEffectScenarioOperationResult.Ok();
                }
                return RelicEffectScenarioOperationResult.Failed("TargetMudAreaNotFound");
            }
            PoisonAreaEffect[] poisonAreas = UnityEngine.Object.FindObjectsOfType<PoisonAreaEffect>();
                for (int index = 0; index < poisonAreas.Length; index++)
                {
                    PoisonAreaEffect area = poisonAreas[index];
                    if (area == null) continue;
                    if (!MatchesArea(area, area.ToString(), target)) continue;
                    area.EnableEffect(false);
                return RelicEffectScenarioOperationResult.Ok();
            }
            return RelicEffectScenarioOperationResult.Failed("TargetPoisonAreaNotFound");
        }
        catch (Exception ex)
        {
            return RelicEffectScenarioOperationResult.Failed(Describe(ex));
        }
    }

    public RelicEffectScenarioOperationResult WriteTrapValue(bool value)
    {
        try
        {
            Penitent penitent = Core.Logic.Penitent;
            if (penitent == null) return RelicEffectScenarioOperationResult.Failed("Penitent-unavailable");
            CheckTrap[] traps = penitent.GetComponentsInChildren<CheckTrap>(true);
            if (traps.Length != 1) return RelicEffectScenarioOperationResult.Failed("Trap-target-count:" + traps.Length);
            CheckTrap trap = traps[0];
            if (trap == null) return RelicEffectScenarioOperationResult.Failed("Trap-target-null");
            trap.AvoidTrapDamage = value;
            return RelicEffectScenarioOperationResult.Ok();
        }
        catch (Exception ex)
        {
            return RelicEffectScenarioOperationResult.Failed(Describe(ex));
        }
    }

    public RelicEffectScenarioOperationResult WriteAreaValue(
        RelicEffectScenarioDefinition definition,
        RelicEffectAreaObservation target,
        bool isDisabled)
    {
        try
        {
            if (definition.AreaKind == "mud")
            {
                MudAreaEffect[] areas = UnityEngine.Object.FindObjectsOfType<MudAreaEffect>();
                for (int index = 0; index < areas.Length; index++)
                {
                    MudAreaEffect area = areas[index];
                    if (area == null) continue;
                    if (!MatchesArea(area, area.ToString(), target)) continue;
                    area.EnableEffect(!isDisabled);
                    return RelicEffectScenarioOperationResult.Ok();
                }
                return RelicEffectScenarioOperationResult.Failed("TargetMudAreaNotFound");
            }
            PoisonAreaEffect[] poisonAreas = UnityEngine.Object.FindObjectsOfType<PoisonAreaEffect>();
                for (int index = 0; index < poisonAreas.Length; index++)
                {
                    PoisonAreaEffect area = poisonAreas[index];
                    if (area == null) continue;
                    if (!MatchesArea(area, area.ToString(), target)) continue;
                    area.EnableEffect(!isDisabled);
                return RelicEffectScenarioOperationResult.Ok();
            }
            return RelicEffectScenarioOperationResult.Failed("TargetPoisonAreaNotFound");
        }
        catch (Exception ex)
        {
            return RelicEffectScenarioOperationResult.Failed(Describe(ex));
        }
    }

    private static IItemEffectValues CreateValues(RelicEffectScenarioDefinition definition)
    {
        if (definition.EffectTypeName == RelicEffectScenarioCatalog.CherubTypeName)
            return new CherubRelicEffectValues();
        if (definition.EffectTypeName == RelicEffectScenarioCatalog.DirtyNailTypeName)
            return new DirtyNailRelicEffectValues();
        if (definition.EffectTypeName == RelicEffectScenarioCatalog.SilverLungTypeName)
            return new SilverLungRelicEffectValues();
        throw new InvalidOperationException("Unsupported RelicEffectValues type: " + definition.EffectTypeName);
    }

    private static void ReadTrap(RelicEffectScenarioObservation observation)
    {
        RelicEffectTrapObservation trap = new RelicEffectTrapObservation();
        observation.Trap = trap;
        Penitent penitent = Core.Logic.Penitent;
        if (penitent == null)
        {
            trap.Error = "Penitent-unavailable";
            return;
        }
        CheckTrap[] traps = penitent.GetComponentsInChildren<CheckTrap>(true);
        trap.Count = traps.Length;
        if (traps.Length == 0)
        {
            trap.Error = "No-CheckTrap-target";
            return;
        }
        if (traps.Length > 1)
        {
            trap.Error = "Ambiguous-CheckTrap-targets";
            return;
        }
        CheckTrap target = traps[0];
        if (target == null || target.gameObject == null)
        {
            trap.Error = "CheckTrap-target-null";
            return;
        }
        trap.Available = true;
        trap.Target = target.ToString();
        trap.InstanceId = target.GetInstanceID();
        trap.Scene = target.gameObject.scene.name;
        trap.Path = HierarchyPath(target.transform);
        trap.ActiveInHierarchy = target.gameObject.activeInHierarchy;
        trap.AvoidTrapDamage = target.AvoidTrapDamage;
    }

    private static void ReadAreas(RelicEffectScenarioObservation observation, string areaKind)
    {
        if (areaKind == "mud")
        {
            MudAreaEffect[] areas = UnityEngine.Object.FindObjectsOfType<MudAreaEffect>();
            for (int index = 0; index < areas.Length; index++)
            {
                MudAreaEffect area = areas[index];
                if (area == null) continue;
                observation.Areas.Add(new RelicEffectAreaObservation
                {
                    Target = area.ToString(),
                    InstanceId = area.GetInstanceID(),
                    Scene = area.gameObject.scene.name,
                    Path = HierarchyPath(area.transform),
                    Kind = "mud",
                    IsDisabled = area.IsDisabled,
                    IsExempt = area.unafectedByRelic,
                    ActiveInHierarchy = area.gameObject.activeInHierarchy
                });
            }
        }
        else
        {
            PoisonAreaEffect[] areas = UnityEngine.Object.FindObjectsOfType<PoisonAreaEffect>();
            for (int index = 0; index < areas.Length; index++)
            {
                PoisonAreaEffect area = areas[index];
                if (area == null) continue;
                observation.Areas.Add(new RelicEffectAreaObservation
                {
                    Target = area.ToString(),
                    InstanceId = area.GetInstanceID(),
                    Scene = area.gameObject.scene.name,
                    Path = HierarchyPath(area.transform),
                    Kind = "poison",
                    IsDisabled = area.IsDisabled,
                    IsExempt = false,
                    ActiveInHierarchy = area.gameObject.activeInHierarchy
                });
            }
        }
        observation.Areas.Sort(delegate(RelicEffectAreaObservation left, RelicEffectAreaObservation right)
        {
            int compare = string.CompareOrdinal(left.Scene, right.Scene);
            if (compare != 0) return compare;
            compare = string.CompareOrdinal(left.Path, right.Path);
            if (compare != 0) return compare;
            compare = string.CompareOrdinal(left.Target, right.Target);
            if (compare != 0) return compare;
            return left.InstanceId.CompareTo(right.InstanceId);
        });
    }

    private static bool MatchesArea(MonoBehaviour? area, string areaTarget, RelicEffectAreaObservation target)
    {
        return area != null
            && area.GetInstanceID() == target.InstanceId
            && string.Equals(areaTarget ?? string.Empty, target.Target ?? string.Empty, StringComparison.Ordinal);
    }

    private static void SortComponents(List<RelicEffectComponentObservation> components)
    {
        components.Sort(delegate(RelicEffectComponentObservation left, RelicEffectComponentObservation right)
        {
            int compare = string.CompareOrdinal(left.Type, right.Type);
            if (compare != 0) return compare;
            return left.InstanceId.CompareTo(right.InstanceId);
        });
    }

    private static string HierarchyPath(Transform transform)
    {
        List<string> parts = new List<string>();
        Transform? current = transform;
        while (current != null)
        {
            parts.Add(current.name);
            current = current.parent;
        }
        parts.Reverse();
        return string.Join("/", parts.ToArray());
    }

    private static string Describe(Exception ex)
    {
        return ex.GetType().Name + ":" + (ex.Message ?? string.Empty);
    }
}
