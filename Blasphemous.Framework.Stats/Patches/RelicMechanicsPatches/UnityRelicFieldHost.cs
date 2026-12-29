using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Gameplay.GameControllers.Environment.AreaEffects;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Tools.Level.Actionables;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Blasphemous.Framework.Stats.Patches.RelicMechanicsPatches;

/// <summary>
/// Production port for the Relic consumer fields. It describes loaded <see cref="FaithPlatform"/>,
/// <see cref="MudAreaEffect"/>, and <see cref="TileableGeo"/> components with a plain-data authored
/// identity and reads or writes only the supported authored fields on those components. TileableGeo
/// candidates are enumerated only from valid loaded scenes; its runtime-only equip input never
/// reaches this host. The adapter never touches scene assets, <c>swichTime</c>, colors, tweens,
/// animators, colliders, tile geometry, show/hide state, or area effects' enabled state.
/// </summary>
/// <remarks>
/// Authored identity is normalized scene name, exact hierarchy path, exact component type, and a
/// zero-based occurrence ordered by sibling-index path and component order. Each normalized scene has
/// its own snapshot: components already present when that scene is first observed form its authored
/// set, and components that appear later while its recorded authored components are alive, objects
/// under <c>DontDestroyOnLoad</c>, and objects whose hierarchy path contains <c>(Clone)</c> are reported
/// as runtime-created and are never written. A newly loaded additive scene is snapshotted on its own,
/// and once all recorded authored components of a scene are gone (for example after a reload) its next
/// observation starts a fresh snapshot. Because the host only sees live objects, a runtime-created
/// object already present at a scene's first observation is indistinguishable from an authored one; it
/// is documented as a heuristic limit, not guessed away. The game is not launched by unit tests;
/// in-game FaithPlatform evidence belongs to the dedicated verification ticket.
/// </remarks>
internal sealed class UnityRelicFieldHost : IRelicFieldHost
{
    private const string CloneMarker = "(Clone)";
    private const string DontDestroyOnLoadSceneName = "DontDestroyOnLoad";

    private readonly Dictionary<string, SceneSnapshot> _snapshots =
        new Dictionary<string, SceneSnapshot>(StringComparer.Ordinal);

    internal static UnityRelicFieldHost Instance { get; } = new UnityRelicFieldHost();

    private UnityRelicFieldHost()
    {
    }

    public string LoadedSceneId
    {
        get
        {
            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || !active.isLoaded)
                return string.Empty;

            return RelicSceneId.Normalize(active.name ?? string.Empty);
        }
    }

    public IEnumerable<RelicFieldLiveTarget> FindLiveFieldTargets()
    {
        var candidates = new List<Candidate>();
        AddCandidates(candidates, Resources.FindObjectsOfTypeAll<FaithPlatform>(), RelicFieldIds.FaithPlatformComponentType);
        AddCandidates(candidates, Resources.FindObjectsOfTypeAll<MudAreaEffect>(), RelicFieldIds.MudAreaEffectComponentType);
        AddCandidates(
            candidates,
            Resources.FindObjectsOfTypeAll<TileableGeo>(),
            RelicFieldIds.TileableGeoComponentType,
            requireLoaded: true);

        // Snapshot each scene independently so a newly loaded additive scene gets authored recognition
        // and a reloaded scene whose old handles are all gone starts over without disturbing other scenes.
        var observedScenes = new HashSet<string>(StringComparer.Ordinal);
        foreach (Candidate candidate in candidates)
        {
            string sceneId = candidate.SceneId;
            if (string.IsNullOrEmpty(sceneId) || !observedScenes.Add(sceneId))
                continue;

            if (!_snapshots.TryGetValue(sceneId, out SceneSnapshot snapshot))
            {
                snapshot = new SceneSnapshot();
                _snapshots[sceneId] = snapshot;
                continue;
            }

            if (snapshot.Captured && !snapshot.HasLiveAuthored())
            {
                snapshot.Authored.Clear();
                snapshot.Captured = false;
            }
        }

        var groups = new Dictionary<GroupKey, List<Candidate>>();
        foreach (Candidate candidate in candidates)
        {
            candidate.Ambiguous = candidate.Ambiguous
                || string.IsNullOrEmpty(candidate.Path)
                || string.IsNullOrEmpty(candidate.SortKey)
                || candidate.Occurrence < 0;
            if (candidate.Ambiguous)
                continue;

            var key = new GroupKey(candidate.SceneId, candidate.Path, candidate.ComponentType);
            if (!groups.TryGetValue(key, out List<Candidate> group))
            {
                group = new List<Candidate>();
                groups[key] = group;
            }
            group.Add(candidate);
        }

        foreach (List<Candidate> group in groups.Values)
        {
            group.Sort((left, right) => string.CompareOrdinal(left.SortKey, right.SortKey));
            for (int index = 0; index < group.Count; index++)
                group[index].Occurrence = index;

            for (int index = 1; index < group.Count; index++)
            {
                if (string.Equals(group[index - 1].SortKey, group[index].SortKey, StringComparison.Ordinal))
                {
                    group[index - 1].Ambiguous = true;
                    group[index].Ambiguous = true;
                }
            }
        }

        var targets = new List<RelicFieldLiveTarget>(candidates.Count);
        foreach (Candidate candidate in candidates)
        {
            _snapshots.TryGetValue(candidate.SceneId ?? string.Empty, out SceneSnapshot snapshot);
            RelicFieldTargetStatus status = Classify(candidate, snapshot);
            targets.Add(new RelicFieldLiveTarget(
                candidate.Handle,
                new RelicFieldTargetObservation
                {
                    SceneId = candidate.SceneId,
                    HierarchyPath = candidate.Path ?? string.Empty,
                    ComponentType = candidate.ComponentType,
                    Occurrence = candidate.Occurrence,
                    Status = status,
                }));
        }

        foreach (string sceneId in observedScenes)
            _snapshots[sceneId].Captured = true;

        var staleScenes = new List<string>();
        foreach (KeyValuePair<string, SceneSnapshot> pair in _snapshots)
        {
            if (!observedScenes.Contains(pair.Key) && !pair.Value.HasLiveAuthored())
                staleScenes.Add(pair.Key);
        }

        foreach (string sceneId in staleScenes)
            _snapshots.Remove(sceneId);

        return targets;
    }

    public RelicFieldValue ReadField(object target, RelicFieldDefinition field)
    {
        FaithPlatform platform = target as FaithPlatform;
        if (platform != null)
            return ReadFaithPlatform(platform, field);

        MudAreaEffect mudArea = target as MudAreaEffect;
        if (mudArea != null)
            return ReadMudAreaEffect(mudArea, field);

        TileableGeo tileable = target as TileableGeo;
        if (tileable != null)
            return ReadTileableGeo(tileable, field);

        throw new NotSupportedException("Unsupported Relic authored field target.");
    }

    public void WriteField(object target, RelicFieldDefinition field, RelicFieldValue value)
    {
        FaithPlatform platform = target as FaithPlatform;
        if (platform != null)
        {
            WriteFaithPlatform(ref platform, field, value);
            return;
        }

        MudAreaEffect mudArea = target as MudAreaEffect;
        if (mudArea != null)
        {
            WriteMudAreaEffect(mudArea, field, value);
            return;
        }

        TileableGeo tileable = target as TileableGeo;
        if (tileable != null)
        {
            WriteTileableGeo(ref tileable, field, value);
            return;
        }

        throw new NotSupportedException("Unsupported Relic authored field target.");
    }

    private static RelicFieldValue ReadFaithPlatform(FaithPlatform platform, RelicFieldDefinition field)
    {
        if (!ReferenceEquals(field.Family, RelicFieldCatalog.FaithPlatform))
            throw new NotSupportedException($"Field `{field.QualifiedName}` is not a FaithPlatform field.");

        switch (field.Name)
        {
            case RelicFieldIds.FirstPlatform:
                return RelicFieldValue.FromBool(
                    TraverseUtils.GetValue<bool>(platform, RelicFieldIds.FirstPlatform, TraverseUtils.TraverseAccessType.Field));
            case RelicFieldIds.ActivationDelay:
                return RelicFieldValue.FromFloat(
                    TraverseUtils.GetValue<float>(platform, RelicFieldIds.ActivationDelay, TraverseUtils.TraverseAccessType.Field));
            case RelicFieldIds.DeactivationDelay:
                return RelicFieldValue.FromFloat(
                    TraverseUtils.GetValue<float>(platform, RelicFieldIds.DeactivationDelay, TraverseUtils.TraverseAccessType.Field));
            default:
                throw new NotSupportedException($"Unsupported FaithPlatform Relic field `{field.Name}`.");
        }
    }

    private static void WriteFaithPlatform(ref FaithPlatform platform, RelicFieldDefinition field, RelicFieldValue value)
    {
        if (!ReferenceEquals(field.Family, RelicFieldCatalog.FaithPlatform))
            throw new NotSupportedException($"Field `{field.QualifiedName}` is not a FaithPlatform field.");

        switch (field.Name)
        {
            case RelicFieldIds.FirstPlatform:
                RequireBool(field, value);
                TraverseUtils.SetValue(ref platform, RelicFieldIds.FirstPlatform, value.BoolValue, TraverseUtils.TraverseAccessType.Field);
                return;
            case RelicFieldIds.ActivationDelay:
                RequireFloat(field, value);
                TraverseUtils.SetValue(ref platform, RelicFieldIds.ActivationDelay, value.FloatValue, TraverseUtils.TraverseAccessType.Field);
                return;
            case RelicFieldIds.DeactivationDelay:
                RequireFloat(field, value);
                TraverseUtils.SetValue(ref platform, RelicFieldIds.DeactivationDelay, value.FloatValue, TraverseUtils.TraverseAccessType.Field);
                return;
            default:
                throw new NotSupportedException($"Unsupported FaithPlatform Relic field `{field.Name}`.");
        }
    }

    private static RelicFieldValue ReadMudAreaEffect(MudAreaEffect mudArea, RelicFieldDefinition field)
    {
        if (!ReferenceEquals(field.Family, RelicFieldCatalog.MudAreaEffect)
            || !string.Equals(field.Name, RelicFieldIds.UnafectedByRelic, StringComparison.Ordinal))
        {
            throw new NotSupportedException($"Field `{field.QualifiedName}` is not a MudAreaEffect field.");
        }

        return RelicFieldValue.FromBool(mudArea.unafectedByRelic);
    }

    private static void WriteMudAreaEffect(MudAreaEffect mudArea, RelicFieldDefinition field, RelicFieldValue value)
    {
        if (!ReferenceEquals(field.Family, RelicFieldCatalog.MudAreaEffect)
            || !string.Equals(field.Name, RelicFieldIds.UnafectedByRelic, StringComparison.Ordinal))
        {
            throw new NotSupportedException($"Field `{field.QualifiedName}` is not a MudAreaEffect field.");
        }

        RequireBool(field, value);
        mudArea.unafectedByRelic = value.BoolValue;
    }

    private static RelicFieldValue ReadTileableGeo(TileableGeo tileable, RelicFieldDefinition field)
    {
        if (!ReferenceEquals(field.Family, RelicFieldCatalog.TileableGeo) || !field.IsAuthored)
            throw new NotSupportedException($"Field `{field.QualifiedName}` is not an authored TileableGeo field.");

        switch (field.Name)
        {
            case RelicFieldIds.AffectedByRelic:
                return RelicFieldValue.FromBool(
                    TraverseUtils.GetValue<bool>(tileable, RelicFieldIds.AffectedByRelic, TraverseUtils.TraverseAccessType.Field));
            case RelicFieldIds.RelicEffectiveRadius:
                return RelicFieldValue.FromFloat(
                    TraverseUtils.GetValue<float>(tileable, RelicFieldIds.RelicEffectiveRadius, TraverseUtils.TraverseAccessType.Field));
            default:
                throw new NotSupportedException($"Unsupported TileableGeo Relic field `{field.Name}`.");
        }
    }

    private static void WriteTileableGeo(ref TileableGeo tileable, RelicFieldDefinition field, RelicFieldValue value)
    {
        if (!ReferenceEquals(field.Family, RelicFieldCatalog.TileableGeo) || !field.IsAuthored)
            throw new NotSupportedException($"Field `{field.QualifiedName}` is not an authored TileableGeo field.");

        switch (field.Name)
        {
            case RelicFieldIds.AffectedByRelic:
                RequireBool(field, value);
                TraverseUtils.SetValue(
                    ref tileable,
                    RelicFieldIds.AffectedByRelic,
                    value.BoolValue,
                    TraverseUtils.TraverseAccessType.Field);
                return;
            case RelicFieldIds.RelicEffectiveRadius:
                RequireFloat(field, value);
                TraverseUtils.SetValue(
                    ref tileable,
                    RelicFieldIds.RelicEffectiveRadius,
                    value.FloatValue,
                    TraverseUtils.TraverseAccessType.Field);
                return;
            default:
                throw new NotSupportedException($"Unsupported TileableGeo Relic field `{field.Name}`.");
        }
    }

    private static void RequireBool(RelicFieldDefinition field, RelicFieldValue value)
    {
        if (value.IsFloat)
            throw new ArgumentException($"Field `{field.QualifiedName}` requires a boolean value.", nameof(value));
    }

    private static void RequireFloat(RelicFieldDefinition field, RelicFieldValue value)
    {
        if (!value.IsFloat)
            throw new ArgumentException($"Field `{field.QualifiedName}` requires a numeric value.", nameof(value));
    }

    private static void AddCandidates<T>(
        List<Candidate> candidates,
        T[] components,
        string componentType,
        bool requireLoaded = false)
        where T : Component
    {
        if (components == null)
            return;

        foreach (T component in components)
        {
            if (component == null)
                continue;

            GameObject gameObject = component.gameObject;
            if (gameObject == null)
                continue;

            Scene scene = gameObject.scene;
            if (!scene.IsValid())
                continue;

            string sceneName = scene.name ?? string.Empty;
            if (sceneName.Length == 0)
                continue;
            if (requireLoaded && !scene.isLoaded)
                continue;

            string path = BuildHierarchyPath(component.transform);
            int ordinal = IndexOf(gameObject.GetComponents<T>(), component);
            string sortKey = BuildSortKey(component.transform, ordinal);
            candidates.Add(new Candidate(
                component,
                sceneName,
                RelicSceneId.Normalize(sceneName),
                path,
                componentType,
                sortKey,
                ordinal,
                scene.isLoaded));
        }
    }

    private static RelicFieldTargetStatus Classify(Candidate candidate, SceneSnapshot snapshot)
    {
        if (!candidate.SceneLoaded)
            return RelicFieldTargetStatus.Unloaded;

        if (candidate.Ambiguous || candidate.Occurrence < 0)
            return RelicFieldTargetStatus.Ambiguous;

        if (string.Equals(candidate.RawSceneName, DontDestroyOnLoadSceneName, StringComparison.Ordinal)
            || candidate.Path.IndexOf(CloneMarker, StringComparison.Ordinal) >= 0)
        {
            return RelicFieldTargetStatus.RuntimeCreated;
        }

        if (snapshot == null)
            return RelicFieldTargetStatus.RuntimeCreated;

        if (!snapshot.Captured)
        {
            snapshot.Authored.Add(candidate.Handle);
            return RelicFieldTargetStatus.Authored;
        }

        return snapshot.Authored.Contains(candidate.Handle)
            ? RelicFieldTargetStatus.Authored
            : RelicFieldTargetStatus.RuntimeCreated;
    }

    private sealed class SceneSnapshot
    {
        internal HashSet<object> Authored { get; } = new HashSet<object>(ReferenceComparer.Instance);
        internal bool Captured { get; set; }

        internal bool HasLiveAuthored()
        {
            foreach (object handle in Authored)
            {
                var unityObject = handle as UnityEngine.Object;
                if (unityObject != null)
                    return true;
            }

            return false;
        }
    }

    private static int IndexOf<T>(T[] components, T component)
        where T : Component
    {
        if (components == null)
            return -1;

        for (int index = 0; index < components.Length; index++)
        {
            if (ReferenceEquals(components[index], component))
                return index;
        }

        return -1;
    }

    private static string BuildHierarchyPath(Transform transform)
    {
        if (transform == null)
            return string.Empty;

        var segments = new List<string>();
        Transform current = transform;
        while (current != null)
        {
            if (string.IsNullOrEmpty(current.name))
                return string.Empty;

            segments.Add(current.name);
            current = current.parent;
        }

        segments.Reverse();
        return string.Join("/", segments.ToArray());
    }

    private static string BuildSortKey(Transform transform, int componentOrdinal)
    {
        if (transform == null || componentOrdinal < 0)
            return null;

        var siblingIndices = new List<int>();
        Transform current = transform;
        while (current != null)
        {
            siblingIndices.Add(current.GetSiblingIndex());
            current = current.parent;
        }

        siblingIndices.Reverse();
        var builder = new StringBuilder();
        for (int index = 0; index < siblingIndices.Count; index++)
        {
            if (index > 0)
                builder.Append('/');
            builder.Append(siblingIndices[index].ToString("D8", CultureInfo.InvariantCulture));
        }

        builder.Append('|');
        builder.Append(componentOrdinal.ToString("D4", CultureInfo.InvariantCulture));
        return builder.ToString();
    }

    private sealed class Candidate
    {
        internal Candidate(
            object handle,
            string rawSceneName,
            string sceneId,
            string path,
            string componentType,
            string sortKey,
            int componentOrdinal,
            bool sceneLoaded)
        {
            Handle = handle;
            RawSceneName = rawSceneName;
            SceneId = sceneId;
            Path = path;
            ComponentType = componentType;
            SortKey = sortKey;
            Occurrence = componentOrdinal;
            SceneLoaded = sceneLoaded;
            Ambiguous = false;
        }

        internal object Handle { get; }
        internal string RawSceneName { get; }
        internal string SceneId { get; }
        internal string Path { get; }
        internal string ComponentType { get; }
        internal string SortKey { get; }
        internal bool SceneLoaded { get; }
        internal int Occurrence { get; set; }
        internal bool Ambiguous { get; set; }
    }

    private struct GroupKey : IEquatable<GroupKey>
    {
        internal GroupKey(string sceneId, string path, string componentType)
        {
            SceneId = sceneId;
            Path = path;
            ComponentType = componentType;
        }

        internal string SceneId { get; }
        internal string Path { get; }
        internal string ComponentType { get; }

        public bool Equals(GroupKey other)
        {
            return string.Equals(SceneId, other.SceneId, StringComparison.Ordinal)
                && string.Equals(Path, other.Path, StringComparison.Ordinal)
                && string.Equals(ComponentType, other.ComponentType, StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is GroupKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = StringComparer.Ordinal.GetHashCode(SceneId);
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(Path);
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(ComponentType);
                return hash;
            }
        }
    }

    private sealed class ReferenceComparer : IEqualityComparer<object>
    {
        internal static readonly ReferenceComparer Instance = new ReferenceComparer();

        public new bool Equals(object x, object y)
        {
            return ReferenceEquals(x, y);
        }

        public int GetHashCode(object obj)
        {
            return RuntimeHelpers.GetHashCode(obj);
        }
    }
}
