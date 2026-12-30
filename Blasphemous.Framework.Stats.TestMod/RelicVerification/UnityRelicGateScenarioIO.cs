using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Framework.Inventory;
using Framework.Managers;
using Tools.Level.Actionables;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Blasphemous.Framework.Stats.TestMod.RelicVerification;

/// <summary>
/// Read-only live-game adapter for the #129 scenario. It reads public inventory queries, pure
/// in-memory persistent projections, real saved-flag projection values, enum state, transforms,
/// and TileableGeo serialized fields. It never calls equip/add/remove/save/load/use/hide/show or a
/// component setter. The runtime-only RE10 equip input is deliberately not read or written here.
/// </summary>
internal sealed class UnityRelicGateScenarioIO : IRelicGateScenarioGameIO
{
    public RelicGateSceneRead ReadActiveScene()
    {
        try
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return SceneUnavailable("active-scene-invalid");
            if (!scene.isLoaded) return SceneUnavailable("active-scene-not-loaded");
            string normalized = NormalizeScene(scene.name);
            if (normalized.Length == 0) return SceneUnavailable("active-scene-name-empty");
            return new RelicGateSceneRead { Available = true, SceneId = normalized };
        }
        catch (Exception ex)
        {
            return SceneUnavailable(ExceptionText(ex));
        }
    }

    private static RelicGateSceneRead SceneUnavailable(string error)
    {
        return new RelicGateSceneRead { Available = false, Error = error };
    }

    public RelicGateInventoryRead ReadInventoryAndFlags()
    {
        RelicGateInventoryRead result = new RelicGateInventoryRead();
        try
        {
            InventoryManager inventory = Core.InventoryManager;
            if (inventory == null)
            {
                result.Error = "Core.InventoryManager-is-null";
                return result;
            }
            ReadOnlyCollection<Relic>? owned = inventory.GetRelicsOwned();
            if (owned == null)
            {
                result.Error = "GetRelicsOwned-returned-null";
                return result;
            }
            List<string> ownedIds = new List<string>();
            foreach (Relic relic in owned)
            {
                ownedIds.Add(relic == null ? "<null-relic>" : (relic.id ?? "<null-id>"));
            }
            string[] slots = new string[3];
            for (int slot = 0; slot < slots.Length; slot++)
            {
                Relic relic = inventory.GetRelicInSlot(slot);
                slots[slot] = relic == null ? "<empty>" : (relic.id ?? "<null-id>");
            }
            InventoryManager.InventoryPersistenceData? projection =
                inventory.GetCurrentPersistentState(string.Empty, false) as InventoryManager.InventoryPersistenceData;
            if (projection == null)
            {
                result.Error = "InventoryPersistenceData-projection-unavailable";
                return result;
            }
            result.OwnedRelics = ownedIds.ToArray();
            result.RelicSlots = slots;
            result.PersistentProjection = CanonicalInventoryProjection(projection);
            result.Re03Owned = inventory.IsRelicOwned("RE03");
            result.Re03Equipped = inventory.IsRelicEquipped("RE03");
            result.Re04Owned = inventory.IsRelicOwned("RE04");
            result.Re04Equipped = inventory.IsRelicEquipped("RE04");
            result.Re10Owned = inventory.IsRelicOwned("RE10");
            result.Re10Equipped = inventory.IsRelicEquipped("RE10");
            result.Available = true;
        }
        catch (Exception ex)
        {
            result.Available = false;
            result.Error = "inventory:" + ExceptionText(ex);
            return result;
        }

        try
        {
            EventManager events = Core.Events;
            if (events == null)
            {
                result.EventFlagsError = "Core.Events-is-null";
                return result;
            }
            EventManager.FlagPersistenceData? projection =
                events.GetCurrentPersistentState(string.Empty, false) as EventManager.FlagPersistenceData;
            if (projection == null || projection.flags == null)
            {
                result.EventFlagsError = "EventManager-flag-projection-unavailable";
                return result;
            }
            SortedDictionary<string, bool> sorted = new SortedDictionary<string, bool>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, bool> pair in projection.flags)
            {
                sorted[pair.Key] = pair.Value;
            }
            List<string> entries = new List<string>();
            foreach (KeyValuePair<string, bool> pair in sorted)
            {
                entries.Add(pair.Key + "=" + (pair.Value ? "true" : "false"));
            }
            result.EventFlags = entries.ToArray();
            result.EventFlagsAvailable = true;
        }
        catch (Exception ex)
        {
            result.EventFlagsAvailable = false;
            result.EventFlagsError = "events:" + ExceptionText(ex);
        }
        return result;
    }

    private static string CanonicalInventoryProjection(InventoryManager.InventoryPersistenceData projection)
    {
        StringBuilder builder = new StringBuilder();
        AppendList(builder, "ownRellics", projection.ownRellics);
        AppendArray(builder, "wearRellics", projection.wearRellics);
        AppendList(builder, "ownBeads", projection.ownBeads);
        AppendArray(builder, "wearBeads", projection.wearBeads);
        AppendList(builder, "ownQuestItems", projection.ownQuestItems);
        AppendList(builder, "ownCollectibleItems", projection.ownCollectibleItems);
        AppendList(builder, "ownPrayers", projection.ownPrayers);
        AppendArray(builder, "wearPrayers", projection.wearPrayers);
        builder.Append("prayerDecipher=[");
        if (projection.prayerDecipher != null)
        {
            SortedDictionary<string, int> sorted = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, int> pair in projection.prayerDecipher)
            {
                sorted[pair.Key] = pair.Value;
            }
            bool first = true;
            foreach (KeyValuePair<string, int> pair in sorted)
            {
                if (!first) builder.Append(',');
                first = false;
                builder.Append(Value(pair.Key)).Append(':').Append(pair.Value.ToString(CultureInfo.InvariantCulture));
            }
        }
        builder.Append("] ");
        AppendList(builder, "ownSwords", projection.ownSwords);
        AppendArray(builder, "wearSwords", projection.wearSwords);
        builder.Append("keys=[");
        if (projection.keys != null)
        {
            for (int index = 0; index < projection.keys.Length; index++)
            {
                if (index > 0) builder.Append(',');
                builder.Append(projection.keys[index] ? "true" : "false");
            }
        }
        builder.Append(']');
        return builder.ToString();
    }

    private static void AppendList(StringBuilder builder, string name, List<string>? values)
    {
        builder.Append(name).Append("=[");
        if (values != null)
        {
            for (int index = 0; index < values.Count; index++)
            {
                if (index > 0) builder.Append(',');
                builder.Append(Value(values[index]));
            }
        }
        builder.Append("] ");
    }

    private static void AppendArray(StringBuilder builder, string name, string[]? values)
    {
        builder.Append(name).Append("=[");
        if (values != null)
        {
            for (int index = 0; index < values.Length; index++)
            {
                if (index > 0) builder.Append(',');
                builder.Append(Value(values[index]));
            }
        }
        builder.Append("] ");
    }

    private static string Value(string? value)
    {
        if (value == null) return "<null>";
        return value.Replace("\\", "\\\\").Replace(",", "\\c").Replace("]", "\\d").Replace(":", "\\s");
    }

    public RelicGateTileableRead ReadTileables()
    {
        try
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return TileablesUnavailable("active-scene-invalid-or-not-loaded");
            }
            string sceneId = NormalizeScene(scene.name);
            if (sceneId.Length == 0) return TileablesUnavailable("active-scene-name-empty");
            GameObject[] roots = scene.GetRootGameObjects();
            List<RawTileable> raw = new List<RawTileable>();
            foreach (GameObject root in roots)
            {
                if (root == null) continue;
                TileableGeo[] components = root.GetComponentsInChildren<TileableGeo>(true);
                foreach (TileableGeo component in components)
                {
                    if (component == null || component.gameObject == null) continue;
                    string path = BuildHierarchyPath(component.transform);
                    if (path.Length == 0) continue;
                    if (path.IndexOf("(Clone)", StringComparison.Ordinal) >= 0) continue;
                    TileableGeo[] siblings = component.gameObject.GetComponents<TileableGeo>();
                    int componentOrdinal = Array.IndexOf(siblings, component);
                    if (componentOrdinal < 0) continue;
                    raw.Add(new RawTileable
                    {
                        Component = component,
                        Path = path,
                        SortKey = BuildSortKey(component.transform, componentOrdinal)
                    });
                }
            }
            raw.Sort((left, right) =>
            {
                int path = string.CompareOrdinal(left.Path, right.Path);
                return path != 0 ? path : string.CompareOrdinal(left.SortKey, right.SortKey);
            });
            Transform? player = Core.Logic == null || Core.Logic.Penitent == null ? null : Core.Logic.Penitent.transform;
            List<RelicGateTileableEntry> entries = new List<RelicGateTileableEntry>();
            int occurrence = 0;
            string previousPath = string.Empty;
            foreach (RawTileable candidate in raw)
            {
                if (candidate.Path == previousPath) occurrence++;
                else
                {
                    previousPath = candidate.Path;
                    occurrence = 0;
                }
                TileableGeo component = candidate.Component;
                RelicGateTileableEntry entry = new RelicGateTileableEntry
                {
                    SceneId = sceneId,
                    HierarchyPath = candidate.Path,
                    ComponentType = RelicFieldIds.TileableGeoComponentType,
                    Occurrence = occurrence,
                    AffectedByRelic = TraverseUtils.GetValue<bool>(
                        component, RelicFieldIds.AffectedByRelic, TraverseUtils.TraverseAccessType.Field),
                    RelicEffectiveRadius = TraverseUtils.GetValue<float>(
                        component, RelicFieldIds.RelicEffectiveRadius, TraverseUtils.TraverseAccessType.Field),
                    CurrentState = component.currentState.ToString()
                };
                if (player == null)
                {
                    entry.DistanceAvailable = false;
                    entry.DistanceError = "Core.Logic.Penitent-or-transform-is-null";
                }
                else
                {
                    Vector2 playerPosition = new Vector2(player.position.x, player.position.y);
                    Vector2 targetPosition = new Vector2(component.transform.position.x, component.transform.position.y);
                    entry.Distance = Vector2.Distance(playerPosition, targetPosition);
                    entry.DistanceAvailable = true;
                }
                entries.Add(entry);
            }
            return new RelicGateTileableRead { Available = true, Entries = entries.ToArray() };
        }
        catch (Exception ex)
        {
            return TileablesUnavailable(ExceptionText(ex));
        }
    }

    private static RelicGateTileableRead TileablesUnavailable(string error)
    {
        return new RelicGateTileableRead { Available = false, Error = error };
    }

    private static string NormalizeScene(string? sceneName)
    {
        string normalized = (sceneName ?? string.Empty).Trim();
        const string suffix = "_LOGIC";
        if (normalized.EndsWith(suffix, StringComparison.Ordinal))
        {
            normalized = normalized.Substring(0, normalized.Length - suffix.Length);
        }
        return normalized;
    }

    private static string BuildHierarchyPath(Transform? transform)
    {
        if (transform == null) return string.Empty;
        List<string> segments = new List<string>();
        Transform? current = transform;
        while (current != null)
        {
            if (string.IsNullOrEmpty(current.name)) return string.Empty;
            segments.Add(current.name);
            current = current.parent;
        }
        segments.Reverse();
        return string.Join("/", segments.ToArray());
    }

    private static string BuildSortKey(Transform transform, int componentOrdinal)
    {
        List<int> siblingIndices = new List<int>();
        Transform? current = transform;
        while (current != null)
        {
            siblingIndices.Add(current.GetSiblingIndex());
            current = current.parent;
        }
        siblingIndices.Reverse();
        StringBuilder builder = new StringBuilder();
        for (int index = 0; index < siblingIndices.Count; index++)
        {
            if (index > 0) builder.Append('/');
            builder.Append(siblingIndices[index].ToString("D8", CultureInfo.InvariantCulture));
        }
        builder.Append('|').Append(componentOrdinal.ToString("D4", CultureInfo.InvariantCulture));
        return builder.ToString();
    }

    private static string ExceptionText(Exception ex)
    {
        return ex.GetType().Name + ":" + (ex.Message ?? string.Empty);
    }

    private sealed class RawTileable
    {
        internal TileableGeo Component { get; set; } = null!;
        internal string Path { get; set; } = string.Empty;
        internal string SortKey { get; set; } = string.Empty;
    }
}
