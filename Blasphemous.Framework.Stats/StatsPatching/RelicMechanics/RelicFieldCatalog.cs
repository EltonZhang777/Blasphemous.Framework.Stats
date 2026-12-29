using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;

/// <summary>
/// Value kind of a supported authored consumer field.
/// </summary>
internal enum RelicFieldValueKind
{
    Boolean,
    Single,
}

/// <summary>
/// Plain-data value written to or captured from one authored consumer field. It never contains a
/// Unity object or a presentation value.
/// </summary>
internal struct RelicFieldValue : IEquatable<RelicFieldValue>
{
    private RelicFieldValue(bool isFloat, bool boolValue, float floatValue)
    {
        IsFloat = isFloat;
        BoolValue = boolValue;
        FloatValue = floatValue;
    }

    internal bool IsFloat { get; }
    internal bool BoolValue { get; }
    internal float FloatValue { get; }

    internal static RelicFieldValue FromBool(bool value)
    {
        return new RelicFieldValue(false, value, 0f);
    }

    internal static RelicFieldValue FromFloat(float value)
    {
        return new RelicFieldValue(true, false, value);
    }

    public bool Equals(RelicFieldValue other)
    {
        return IsFloat == other.IsFloat
            && BoolValue == other.BoolValue
            && FloatValue.Equals(other.FloatValue);
    }

    public override bool Equals(object obj)
    {
        return obj is RelicFieldValue other && Equals(other);
    }

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = IsFloat ? 1 : 0;
            hash = (hash * 397) ^ BoolValue.GetHashCode();
            hash = (hash * 397) ^ FloatValue.GetHashCode();
            return hash;
        }
    }
}

/// <summary>
/// One supported authored or runtime-only field in a Relic field family.
/// </summary>
internal sealed class RelicFieldDefinition
{
    internal RelicFieldDefinition(
        RelicFieldFamily family,
        string name,
        RelicFieldValueKind kind,
        bool isAuthored)
    {
        Family = family;
        Name = name;
        Kind = kind;
        IsAuthored = isAuthored;
        QualifiedName = family.Key + "." + name;
    }

    internal RelicFieldFamily Family { get; }
    internal string Name { get; }
    internal RelicFieldValueKind Kind { get; }
    internal bool IsAuthored { get; }
    internal string QualifiedName { get; }
}

/// <summary>
/// A component family with a canonical component type and the authored fields authors may override.
/// </summary>
internal sealed class RelicFieldFamily
{
    private readonly RelicFieldDefinition[] _fields;
    private readonly Dictionary<string, RelicFieldDefinition> _fieldsByName;

    internal RelicFieldFamily(
        string key,
        string componentType,
        string[] fieldNames,
        RelicFieldValueKind[] kinds,
        bool[] authoredFields = null)
    {
        if (fieldNames == null || kinds == null || fieldNames.Length != kinds.Length)
            throw new ArgumentException("Relic field family names and kinds must have the same length.");
        if (authoredFields != null && authoredFields.Length != fieldNames.Length)
            throw new ArgumentException("Relic field family authored flags must match the field count.");

        Key = key;
        ComponentType = componentType;
        _fields = new RelicFieldDefinition[fieldNames.Length];
        _fieldsByName = new Dictionary<string, RelicFieldDefinition>(fieldNames.Length, StringComparer.Ordinal);
        for (int index = 0; index < fieldNames.Length; index++)
        {
            bool isAuthored = authoredFields == null || authoredFields[index];
            var field = new RelicFieldDefinition(this, fieldNames[index], kinds[index], isAuthored);
            _fields[index] = field;
            _fieldsByName.Add(fieldNames[index], field);
        }
    }

    internal string Key { get; }
    internal string ComponentType { get; }
    internal IList<RelicFieldDefinition> Fields => _fields;

    internal bool TryFindField(string name, out RelicFieldDefinition field)
    {
        if (string.IsNullOrEmpty(name))
        {
            field = null;
            return false;
        }

        return _fieldsByName.TryGetValue(name, out field);
    }
}

/// <summary>
/// Catalog of the authored Relic consumer fields this ticket supports. Each family maps to one exact
/// component type and a closed set of authored fields.
/// </summary>
internal static class RelicFieldCatalog
{
    internal static readonly RelicFieldFamily FaithPlatform = new RelicFieldFamily(
        RelicFieldIds.FaithPlatform,
        RelicFieldIds.FaithPlatformComponentType,
        new[]
        {
            RelicFieldIds.FirstPlatform,
            RelicFieldIds.ActivationDelay,
            RelicFieldIds.DeactivationDelay,
        },
        new[]
        {
            RelicFieldValueKind.Boolean,
            RelicFieldValueKind.Single,
            RelicFieldValueKind.Single,
        });

    internal static readonly RelicFieldFamily MudAreaEffect = new RelicFieldFamily(
        RelicFieldIds.MudAreaEffect,
        RelicFieldIds.MudAreaEffectComponentType,
        new[] { RelicFieldIds.UnafectedByRelic },
        new[] { RelicFieldValueKind.Boolean });

    internal static readonly RelicFieldFamily TileableGeo = new RelicFieldFamily(
        RelicFieldIds.TileableGeo,
        RelicFieldIds.TileableGeoComponentType,
        new[]
        {
            RelicFieldIds.AffectedByRelic,
            RelicFieldIds.RelicEffectiveRadius,
            RelicFieldIds.RelicEquipped,
        },
        new[]
        {
            RelicFieldValueKind.Boolean,
            RelicFieldValueKind.Single,
            RelicFieldValueKind.Boolean,
        },
        new[] { true, true, false });

    internal static readonly RelicFieldFamily[] Families = { FaithPlatform, MudAreaEffect, TileableGeo };

    private static readonly Dictionary<string, RelicFieldFamily> FamiliesByKey = CreateFamiliesByKey();
    private static readonly Dictionary<string, RelicFieldFamily> FamiliesByComponentType = CreateFamiliesByComponentType();

    internal static bool TryFindFamily(string key, out RelicFieldFamily family)
    {
        if (string.IsNullOrEmpty(key))
        {
            family = null;
            return false;
        }

        return FamiliesByKey.TryGetValue(key, out family);
    }

    internal static bool TryFindField(string familyKey, string fieldName, out RelicFieldDefinition field)
    {
        if (!TryFindFamily(familyKey, out RelicFieldFamily family) || !family.TryFindField(fieldName, out field))
        {
            field = null;
            return false;
        }

        return true;
    }

    internal static bool TryFindFamilyByComponentType(string componentType, out RelicFieldFamily family)
    {
        if (string.IsNullOrEmpty(componentType))
        {
            family = null;
            return false;
        }

        return FamiliesByComponentType.TryGetValue(componentType, out family);
    }

    private static Dictionary<string, RelicFieldFamily> CreateFamiliesByKey()
    {
        var result = new Dictionary<string, RelicFieldFamily>(StringComparer.Ordinal);
        foreach (RelicFieldFamily family in Families)
            result.Add(family.Key, family);
        return result;
    }

    private static Dictionary<string, RelicFieldFamily> CreateFamiliesByComponentType()
    {
        var result = new Dictionary<string, RelicFieldFamily>(StringComparer.Ordinal);
        foreach (RelicFieldFamily family in Families)
            result.Add(family.ComponentType, family);
        return result;
    }
}

/// <summary>
/// Scene identity normalization shared by Relic selectors and live observations. The game sometimes
/// loads the authored scene under a trailing <c>_LOGIC</c> name; both sides normalize to the authored
/// scene id.
/// </summary>
internal static class RelicSceneId
{
    private const string LogicSuffix = "_LOGIC";

    internal static string Normalize(string scene)
    {
        if (string.IsNullOrEmpty(scene))
            return string.Empty;

        if (scene.Length > LogicSuffix.Length && scene.EndsWith(LogicSuffix, StringComparison.OrdinalIgnoreCase))
            return scene.Substring(0, scene.Length - LogicSuffix.Length);

        return scene;
    }
}

/// <summary>
/// Plain-data authored component identity: normalized scene, exact hierarchy path, exact component
/// type, and zero-based occurrence. Object handles are intentionally excluded so the identity survives
/// reloads of the same authored occurrence.
/// </summary>
internal sealed class RelicInstanceIdentity : IEquatable<RelicInstanceIdentity>
{
    internal RelicInstanceIdentity(string sceneId, string hierarchyPath, string componentType, int occurrence)
    {
        SceneId = RelicSceneId.Normalize(sceneId);
        HierarchyPath = hierarchyPath ?? string.Empty;
        ComponentType = componentType ?? string.Empty;
        Occurrence = occurrence;
    }

    internal string SceneId { get; }
    internal string HierarchyPath { get; }
    internal string ComponentType { get; }
    internal int Occurrence { get; }

    public bool Equals(RelicInstanceIdentity other)
    {
        if (other == null)
            return false;

        return Occurrence == other.Occurrence
            && string.Equals(SceneId, other.SceneId, StringComparison.Ordinal)
            && string.Equals(HierarchyPath, other.HierarchyPath, StringComparison.Ordinal)
            && string.Equals(ComponentType, other.ComponentType, StringComparison.Ordinal);
    }

    public override bool Equals(object obj)
    {
        return Equals(obj as RelicInstanceIdentity);
    }

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = StringComparer.Ordinal.GetHashCode(SceneId);
            hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(HierarchyPath);
            hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(ComponentType);
            hash = (hash * 397) ^ Occurrence;
            return hash;
        }
    }
}

/// <summary>
/// Resolution scope of one field rule: a family-wide default (null instance) or one explicit
/// authored instance. Family and instance scopes never conflict with each other.
/// </summary>
internal sealed class RelicFieldScopeKey : IEquatable<RelicFieldScopeKey>
{
    internal RelicFieldScopeKey(RelicFieldDefinition field, RelicInstanceIdentity instance)
    {
        Field = field;
        Instance = instance;
    }

    internal RelicFieldDefinition Field { get; }
    internal RelicInstanceIdentity Instance { get; }
    internal bool IsInstance => Instance != null;

    public bool Equals(RelicFieldScopeKey other)
    {
        if (other == null)
            return false;

        if (!string.Equals(Field.QualifiedName, other.Field.QualifiedName, StringComparison.Ordinal))
            return false;

        if (Instance == null || other.Instance == null)
            return Instance == null && other.Instance == null;

        return Instance.Equals(other.Instance);
    }

    public override bool Equals(object obj)
    {
        return Equals(obj as RelicFieldScopeKey);
    }

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = StringComparer.Ordinal.GetHashCode(Field.QualifiedName);
            hash = (hash * 397) ^ (Instance != null ? Instance.GetHashCode() : 0);
            return hash;
        }
    }
}
