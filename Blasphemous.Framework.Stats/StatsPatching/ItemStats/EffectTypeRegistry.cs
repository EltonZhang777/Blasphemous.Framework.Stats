using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Beads;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Relics;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;
using Framework.Inventory;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Tools.Items;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats;

/// <summary>
/// Single source of the effect-type knowledge used by the item patch lifecycle: the mapping between
/// vanilla script types and their item-effect JSON types (the <see cref="ObjectEffectValues"/>
/// hierarchy and the exact zero-field RelicEffect payloads), the reverse lookup, the reflection
/// factories, and the evaluator that matches a serialized vanilla effect against a JSON condition.
/// </summary>
/// <remarks>
/// This type does not log. Resolution failures are reported through an <c>out string diagnostic</c>
/// so a caller decides how to surface them and the resolution logic stays free of the game runtime.
/// </remarks>
internal static class EffectTypeRegistry
{
    private static readonly Dictionary<Type, Type> _scriptTypeToJsonType = new()
    {
        // basic types
        { typeof(BaseInventoryObject), typeof(BaseInventoryObjectValues) },
        { typeof(ObjectEffect), typeof(ObjectEffectValues) },
        { typeof(ObjectEffect_Stat), typeof(ObjectEffect_StatValues) },
        { typeof(ObjectEffect_ChangeItem), typeof(ObjectEffect_ChangeItemValues) },
        { typeof(ItemGhostTrail), typeof(ItemGhostTrailValues) },
        { typeof(ItemFlag), typeof(ItemFlagValues) },
        { typeof(ItemTemporalEffect), typeof(ItemTemporalEffectValues)},

        // beads
        { typeof(BloodPenitenceBeadEffect), typeof(BloodPenitenceBeadEffectValues) },
        { typeof(GuiltPenitenceBeadEffect), typeof(GuiltPenitenceBeadEffectValues) },
        { typeof(CloisteredGemBeadEffect), typeof(CloisteredGemBeadEffectValues) },
        { typeof(QuickHealingBeadEffect), typeof(QuickHealingBeadEffectValues) },
        { typeof(QuickAreaTransformBeadEffect), typeof(QuickAreaTransformBeadEffectValues) },
        { typeof(HardLandingBeadEffect), typeof(HardLandingBeadEffectValues) },
        { typeof(BidirectionalParryBeadEffect), typeof(BidirectionalParryBeadEffectValues) },
        { typeof(IncreaseSpeedBeadEffect), typeof(IncreaseSpeedBeadEffectValues) },
        { typeof(FamiliarSpawnEffect), typeof(FamiliarSpawnEffectValues) },

        // prayers
        { typeof(PenitentLightBeamEffect), typeof(PenitentLightBeamEffectValues) },
        { typeof(PenitentMultishotEffect), typeof(PenitentMultishotEffectValues) },
        { typeof(PrayerShieldEffect), typeof(PrayerShieldEffectValues) },
        { typeof(PenitentDivineLightEffect), typeof(PenitentDivineLightEffectValues) },
        { typeof(HeavyAttackPrayerEffect), typeof(HeavyAttackPrayerEffectValues) },
        { typeof(PrayerGhostGuardian), typeof(PrayerGhostGuardianValues) },
        { typeof(PenitentGuardianEffect), typeof(PenitentGuardianEffectValues) },
        { typeof(PenitentAreaAttack), typeof(PenitentAreaAttackValues) },
        { typeof(PenitentCrawlerOrbsEffect), typeof(PenitentCrawlerOrbsEffectValues) },
        { typeof(ToxicCloudEffect), typeof(ToxicCloudEffectValues) },
        { typeof(ZambraTearsHarvestEffect), typeof(ZambraTearsHarvestEffectValues) },
        { typeof(PrayerMiriam), typeof(PrayerMiriamValues) },
        { typeof(PenitentTeleportToPriedieu), typeof(PenitentTeleportToPriedieuValues) },
        { typeof(PR203ElmFireLoopEffect), typeof(PR203ElmFireLoopEffectValues) },

        // sword hearts
        { typeof(IncreaseSpeedSwordHeartEffect), typeof(IncreaseSpeedSwordHeartEffectValues) },
        { typeof(PowerSlashesSwordHeartEffect), typeof(PowerSlashesSwordHeartEffectValues) },

        // relics and quest items
        { typeof(IncorruptHandBell), typeof(IncorruptHandBellValues) },
        { typeof(ChaliceEffect), typeof(ChaliceEffectValues) },
        { typeof(RelicEffect), typeof(RelicEffectValues) },
        { typeof(CherubRelicEffect), typeof(CherubRelicEffectValues) },
        { typeof(DirtyNailRelicEffect), typeof(DirtyNailRelicEffectValues) },
        { typeof(SilverLungRelicEffect), typeof(SilverLungRelicEffectValues) },
    };

    /// <summary>
    /// Reverse lookup, built once from <see cref="_scriptTypeToJsonType"/>.
    /// </summary>
    private static readonly Dictionary<Type, Type> _jsonTypeToScriptType = BuildReverseMap();

    /// <summary>
    /// Vanilla script type to JSON type map. Treat it as read-only.
    /// </summary>
    internal static Dictionary<Type, Type> ScriptTypeToJsonType => _scriptTypeToJsonType;

    /// <summary>
    /// JSON type to vanilla script type map. Treat it as read-only.
    /// </summary>
    internal static Dictionary<Type, Type> JsonTypeToScriptType => _jsonTypeToScriptType;

    private static Dictionary<Type, Type> BuildReverseMap()
    {
        Dictionary<Type, Type> reversedDict = [];
        foreach (KeyValuePair<Type, Type> kvp in _scriptTypeToJsonType)
        {
            reversedDict[kvp.Value] = kvp.Key;
        }
        return reversedDict;
    }

    /// <summary>
    /// Resolves the JSON type of a vanilla script type: an exact mapping first, then the nearest
    /// mapped base type.
    /// </summary>
    internal static bool TryResolveJsonType(Type scriptType, out Type jsonType, out string diagnostic)
    {
        return TryResolveJsonTypeFromScript(scriptType, out jsonType, out diagnostic);
    }

    /// <summary>
    /// Resolves the vanilla script type of a JSON type. A JSON <c>$type</c> must name a registered
    /// type exactly: an unregistered type is a load-time failure, not a silent fallback to a base type.
    /// </summary>
    internal static bool TryResolveScriptType(Type jsonType, out Type scriptType, out string diagnostic)
    {
        scriptType = null;
        diagnostic = null;

        if (jsonType == null)
        {
            diagnostic = "Cannot resolve a script type because the JSON type is null.";
            return false;
        }

        if (_jsonTypeToScriptType.TryGetValue(jsonType, out scriptType))
            return true;

        scriptType = null;
        string registeredTypes = string.Join(
            ", ",
            _jsonTypeToScriptType.Keys.Select(x => x.FullName).OrderBy(x => x, StringComparer.Ordinal).ToArray());
        diagnostic = $"No script type is registered for the JSON type `{jsonType.FullName}`. " +
            $"Remove the type from the patch or re-export it with one of the registered JSON types: {registeredTypes}.";
        return false;
    }

    /// <summary>
    /// Creates the JSON value instance that represents a vanilla script type. The instance is an
    /// <see cref="ObjectEffectValues"/> subclass, an exact zero-field RelicEffect values payload, or
    /// a <see cref="BaseInventoryObjectValues"/>. Returns <c>null</c> and a diagnostic when the script
    /// type is not mapped.
    /// </summary>
    internal static object CreateJsonValuesInstance(Type scriptType, out string diagnostic)
    {
        if (!TryResolveJsonType(scriptType, out Type jsonType, out diagnostic))
            return null;

        return jsonType.GetConstructor(Type.EmptyTypes)?.Invoke(null);
    }

    /// <summary>
    /// Creates the JSON snapshot instance for reading an effect component using the normal type mapping,
    /// including the nearest-mapped-base fallback for vanilla subclasses the map does not list.
    /// Provenance is decided by the host before this pure type lookup is called.
    /// </summary>
    internal static ObjectEffectValues CreateReadValuesInstance(
        Type scriptType,
        out string diagnostic)
    {
        return CreateReadEffectValuesInstance(scriptType, out diagnostic) as ObjectEffectValues;
    }

    /// <summary>
    /// Creates the item-effect snapshot for a component. This is the same mapping as
    /// <see cref="CreateReadValuesInstance"/>, including zero-field RelicEffect payloads.
    /// </summary>
    internal static IItemEffectValues CreateReadEffectValuesInstance(
        Type scriptType,
        out string diagnostic)
    {
        object instance = CreateJsonValuesInstance(scriptType, out diagnostic);
        if (instance == null)
            return null;

        if (instance is IItemEffectValues values)
            return values;

        // Mapped non-effect components (for example the inventory object itself) have no effect snapshot
        return null;
    }

    /// <summary>
    /// Creates the vanilla script instance that a JSON type describes.
    /// Returns <c>null</c> and a diagnostic when the JSON type is not mapped.
    /// </summary>
    internal static TResult CreateScriptInstance<TResult>(Type jsonType, out string diagnostic)
    {
        if (!TryResolveScriptType(jsonType, out Type scriptType, out diagnostic))
            return default;

        return (TResult)scriptType.GetConstructor(Type.EmptyTypes)?.Invoke(null);
    }

    /// <summary>
    /// Whether <paramref name="conditions"/> describes <paramref name="target"/>: same actual type,
    /// and every non-null public field of the condition equals the corresponding field of the target.
    /// </summary>
    internal static bool Matches(IItemEffectValues target, IItemEffectValues conditions)
    {
        if (target == null || conditions == null)
            return false;

        // Compare the actual types, not type-name strings
        Type targetType = target.GetType();
        Type conditionType = conditions.GetType();
        if (targetType != conditionType)
            return false;

        List<FieldInfo> conditionsToBeChecked = conditionType
            .GetFields(BindingFlags.Public | BindingFlags.Instance)
            .Where(x => x.GetValue(conditions) != null)
            .ToList();
        if (conditionsToBeChecked.Count == 0)
            return conditionType.GetFields(BindingFlags.Public | BindingFlags.Instance).Length == 0;

        foreach (FieldInfo conditionField in conditionsToBeChecked)
        {
            FieldInfo targetField = targetType.GetField(conditionField.Name);
            if (targetField == null)
                return false;

            object targetFieldValue = targetField.GetValue(target);
            object conditionFieldValue = conditionField.GetValue(conditions);
            if (!Equals(targetFieldValue, conditionFieldValue))
                return false;
        }
        return true;
    }

    /// <summary>
    /// Resolves a vanilla script type to its JSON type: an exact mapping first, then the nearest mapped
    /// base type, because the game can hand over a MonoBehaviour subtype the map does not list.
    /// </summary>
    private static bool TryResolveJsonTypeFromScript(
        Type scriptType,
        out Type jsonType,
        out string diagnostic)
    {
        jsonType = null;
        diagnostic = null;

        if (scriptType == null)
        {
            diagnostic = "Cannot resolve a JSON type because the script type is null.";
            return false;
        }

        if (_scriptTypeToJsonType.TryGetValue(scriptType, out jsonType))
            return true;

        // No exact mapping: use the nearest mapped base type
        Type baseType = scriptType.BaseType;
        while (baseType != null)
        {
            if (_scriptTypeToJsonType.TryGetValue(baseType, out jsonType))
                return true;
            baseType = baseType.BaseType;
        }

        jsonType = null;
        diagnostic = $"No JSON type is registered for the script type `{scriptType.FullName}`, and none of its base types is registered.";
        return false;
    }
}
