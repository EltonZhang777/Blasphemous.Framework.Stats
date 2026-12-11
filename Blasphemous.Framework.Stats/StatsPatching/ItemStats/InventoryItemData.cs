using Blasphemous.Framework.Stats.Components;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Beads;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Relics;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;
using Blasphemous.ModdingAPI;
using Framework.Inventory;
using Framework.Managers;
using HarmonyLib;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Tools.Items;
using UnityEngine;
using static Blasphemous.NewbieEltonLibs.Extensions.GameLibs.InventoryManagerExtensions;
using static Framework.Managers.InventoryManager;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Serialization;
using Blasphemous.NewbieEltonLibs.Extensions.System;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats;

/// <summary>
/// Stats of an of Inventory Item
/// </summary>
public class InventoryItemData : IAccessible_Class<BaseInventoryObject>, IStatsPatchable
{
    [JsonProperty(Required = Required.Always)]
    public string itemId;

    /// <summary>
    /// Can only read/write <see cref="BaseInventoryObject.carryonstart"/> and <see cref="BaseInventoryObject.preserveInNewGamePlus"/>
    /// </summary>
    public BaseInventoryObjectValues inheritenceSettings;

    /// <summary>
    /// Fervour cost for prayers
    /// </summary>
    public int? fervourCost;

    /// <summary>
    /// Cast duration (cooldown) for prayers, written to <see cref="Prayer.EffectTime"/>
    /// </summary>
    public float? prayerDuration;

    /// <summary>
    /// List of <see cref="ObjectEffectValues"/> that will be added to the item.
    /// </summary>
    public List<ObjectEffectValues> effectAdditions = [];

    /// <summary>
    /// List of <see cref="ObjectEffectValues"/> that will be deleted from the item.
    /// </summary>
    public List<ObjectEffectValues> effectDeletions = [];

    /// <summary>
    /// List of <see cref="ObjectEffectValues"/> that are serialized from vanilla MonoBehavior scripts.
    /// </summary>
    public List<ObjectEffectValues> vanillaEffects = [];

    protected BaseInventoryObject target;

    internal bool isApplied = false;

    /// <summary>
    /// The inventory object this patch's values were applied to.
    /// The game recreates inventory objects when a save is loaded, which discards the applied values;
    /// comparing against this reference lets the patch detect that and apply itself again.
    /// </summary>
    private BaseInventoryObject appliedTarget;

    /// <summary>
    /// All the vanilla MonoBehaviors attached to the inventory object's GameObject
    /// </summary>
    internal List<MonoBehaviour> vanillaMonoBehaviors = [];

    /// <summary>
    /// Vanilla <see cref="ObjectEffect"/>s of the item, serialized as <see cref="ObjectEffectValues"/> for inspection. 
    /// Dictionary value indicates whether this effect is deleted by the deletion process.
    /// </summary>
    internal Dictionary<ObjectEffectValues, bool> vanillaEffectsToIsDeleted = [];

    /// <summary>
    /// All the mod-added MonoBehaviors attached to the inventory object's GameObject
    /// </summary>
    internal List<MonoBehaviour> modMonoBehaviors = [];

    /// <summary>
    /// Dictionary to map <see cref="ObjectEffectValues"/> to their corresponding MonoBehaviors.
    /// </summary>
    internal Dictionary<ObjectEffectValues, MonoBehaviour> serializedObjectsToVanillaMonoBehaviors = [];

    internal static readonly Dictionary<Type, Type> scriptTypeToJsonType = new()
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
        { typeof(ChaliceEffect), typeof(ChaliceEffectValues) },
    };

    /// <summary>
    /// Stores vanilla fervour cost, if this inventory object is a prayer.
    /// Captured before this patch writes any value, so reverting can restore the pre-patch value.
    /// </summary>
    private int? _vanillaFervourCost;

    /// <summary>
    /// Stores vanilla cast duration (cooldown), if this inventory object is a prayer.
    /// Captured before this patch writes any value, so reverting can restore the pre-patch value.
    /// </summary>
    private float? _vanillaPrayerDuration;

    internal static Dictionary<Type, Type> JsonTypeToScriptType
    {
        get
        {
            Dictionary<Type, Type> reversedDict = [];
            foreach (KeyValuePair<Type, Type> kvp in scriptTypeToJsonType)
            {
                reversedDict[kvp.Value] = kvp.Key;
            }
            return reversedDict;
        }
    }

    internal Dictionary<MonoBehaviour, ObjectEffectValues> MonoBehaviorsToSerializedObjects
    {
        get
        {
            Dictionary<MonoBehaviour, ObjectEffectValues> reversedDict = [];
            foreach (KeyValuePair<ObjectEffectValues, MonoBehaviour> kvp in serializedObjectsToVanillaMonoBehaviors)
            {
                reversedDict[kvp.Value] = kvp.Key;
            }
            return reversedDict;
        }
    }

    internal List<ObjectEffect> ObjectEffects => vanillaMonoBehaviors.Where(x => x is ObjectEffect).Select(x => x as ObjectEffect).ToList();

    internal ItemType ItemType => Core.InventoryManager.GetItemTypeFromId(itemId);

    [JsonConstructor]
    public InventoryItemData()
    {
    }

    public InventoryItemData(string id)
    {
        itemId = id;
    }

    /// <inheritdoc/>
    public void GetValueFrom(BaseInventoryObject obj)
    {
        if (!ValidationUtils.Validate(obj, x => x != null))
            return;

        vanillaEffects.Clear();
        vanillaEffectsToIsDeleted.Clear();
        serializedObjectsToVanillaMonoBehaviors.Clear();

        // Get MonoBehaviors attached to the inventory object
        vanillaMonoBehaviors = obj.gameObject.GetComponents<MonoBehaviour>()?.ToList();
        if (vanillaMonoBehaviors == null || vanillaMonoBehaviors?.Count == 0)
        {
            ModLog.Error($"No MonoBehaviour scripts found on object with ID: {itemId}!");
            return;
        }

        // serialize each MonoBehavior
        foreach (MonoBehaviour mb in vanillaMonoBehaviors)
        {
            object scriptData = CreateJsonInstanceFromScriptType(mb.GetType());
            ModLogExtensions.WarnIfDebugBuild($"Starting to get value for `{mb}` of type {mb.GetType()}!");
            switch (scriptData)
            {
                case ObjectEffectValues data:
                    ModLogExtensions.WarnIfDebugBuild($"Getting ObjectEffectValues of derived type `{data.GetType()}`!");
                    data.GetValueFrom((object)mb);
                    vanillaEffects.Add(data);
                    vanillaEffectsToIsDeleted.Add(data, false);
                    serializedObjectsToVanillaMonoBehaviors.Add(data, mb);
                    break;
                case BaseInventoryObjectValues data:
                    ModLogExtensions.WarnIfDebugBuild($"Getting BaseInventoryObjectValues!");
                    data.GetValueFrom((BaseInventoryObject)mb);
                    inheritenceSettings = data;

                    // if this is a prayer, get fervour cost
                    if (mb is Prayer prayer)
                    {
                        fervourCost = prayer.fervourNeeded;
                        CaptureVanillaPrayerValues(prayer);
                    }

                    break;
                default:
                    ModLogExtensions.ErrorIfDebugBuild($"Skipping value reading of unpatchable type `{mb.GetType()}`!");
                    break;
            }
        }
    }

    /// <summary>
    /// Records the vanilla fervour cost and cast duration of a prayer.
    /// Only the first capture is kept, so a later <see cref="GetValueFrom"/> call made after this patch has been
    /// applied cannot overwrite the pre-patch values with patched ones.
    /// </summary>
    private void CaptureVanillaPrayerValues(Prayer prayer)
    {
        _vanillaFervourCost ??= prayer.fervourNeeded;
        _vanillaPrayerDuration ??= prayer.EffectTime;
    }

    /// <summary>
    /// Writes a prayer's cast duration (cooldown) through its private setter.
    /// </summary>
    internal static void SetPrayerEffectTime(Prayer prayer, float effectTime)
    {
        TraverseUtils.SetValue(ref prayer, "EffectTime", effectTime, TraverseUtils.TraverseAccessType.Property);
    }

    /// <summary>
    /// Destroys an effect component and records it so the current patch pass's prayer EffectTime
    /// recomputation ignores it until Unity removes it at the end of the frame.
    /// </summary>
    private static void DestroyEffect(MonoBehaviour effect)
    {
        EffectDestructionTracker.MarkForDestruction(effect);
        MonoBehaviour.Destroy(effect);
    }

    /// <inheritdoc/>
    public void GetValueFromFirstTarget()
    {
        if (!TryGetTargets())
        {
            ModLog.Warn($"No targets found when patching `{itemId}`!");
            return;
        }
        GetValueFrom(target);
    }

    /// <inheritdoc/>
    public void SetValueTo(BaseInventoryObject obj)
    {
        if (!ValidationUtils.Validate(obj, x => x != null))
            return;

        // Already applied to this object; nothing to do (the patch re-applies on every level load)
        if (isApplied && ReferenceEquals(obj, appliedTarget))
            return;

        if (isApplied)
        {
            // The game recreated the inventory object, so the previously applied values no longer exist on it
            ModLogExtensions.InfoIfDebugBuild($"Inventory object `{obj.id}` was recreated; re-applying patch data");
            ResetAppliedState();
        }

        isApplied = true;
        appliedTarget = obj;

        // Write inheritenceSettings before it is overwritten by the following data backup step
        inheritenceSettings?.SetValueTo(obj);

        // Capture vanilla prayer values before any patched value is written, so reverting restores the vanilla values
        if (obj is Prayer prayer)
        {
            CaptureVanillaPrayerValues(prayer);

            // Apply fervour cost change
            if (fervourCost.HasValue)
            {
                prayer.fervourNeeded = fervourCost.Value;
            }

            // Apply prayer cast duration (cooldown) change
            if (prayerDuration.HasValue)
            {
                SetPrayerEffectTime(prayer, prayerDuration.Value);
                ModLogExtensions.InfoIfDebugBuild($"Setting Prayer `{obj.id}` EffectTime to {prayerDuration.Value}");
            }
        }

        // Get MonoBehaviors attached to the inventory object and serialize them for comparison
        if (vanillaMonoBehaviors == null || vanillaMonoBehaviors?.Count == 0)
        {
            GetValueFrom(obj);
        }

        // Apply deletions before additions
        foreach (ObjectEffectValues vanillaEffect in vanillaEffectsToIsDeleted.Keys.ToList())
        {
            foreach (ObjectEffectValues deletion in effectDeletions)
            {
#if DEBUG
                JsonSerializerSettings jsonSerializerSettings = JsonSerializerSettingsFactory.CreateInventoryComparisonSettings();
                ModLog.Info($"Checking if \n`{JsonConvert.SerializeObject(vanillaEffect, Formatting.Indented, jsonSerializerSettings)}`\n matches deletion condition \n`{JsonConvert.SerializeObject(deletion, Formatting.Indented, jsonSerializerSettings)}`\n for inventory object `{obj.id}`!");
#endif

                if (!ObjectEffectValuesMatchEvaluator(vanillaEffect, deletion))
                    continue;
                ModLogExtensions.InfoIfDebugBuild($"the evaluator matches current vanillaEffect!");

                // This effect matches the delete condition, destroy its MonoBehavior
                if (!serializedObjectsToVanillaMonoBehaviors.TryGetValue(vanillaEffect, out MonoBehaviour mb))
                    continue;

                Traverse.Create(mb).Method("OnUnEquipInventoryObject").GetValue(null);  // disable the effect if it is activated
                DestroyEffect(mb);
                vanillaEffectsToIsDeleted[vanillaEffect] = true;  // update deleted status to dictionary
                ModLogExtensions.WarnIfDebugBuild($"Disabling MonoBehavior of type `{mb.GetType()}` to inventory object `{obj.id}`!");
                break;
            }
        }

        // Apply additions
        foreach (ObjectEffectValues addition in effectAdditions)
        {
            if (!TryFindTypeOrBaseTypeFromList(addition.GetType(), JsonTypeToScriptType.Keys.ToList(), out Type finalJsonType))
            {
                ModLog.Error($"Failed to create MonoBehavior from JSON type `{addition.GetType()}`!");
                continue;
            }
            MonoBehaviour mb = obj.gameObject.AddComponent(JsonTypeToScriptType[finalJsonType]) as MonoBehaviour;
            if (mb == null)
            {
                ModLog.Error($"Failed to create MonoBehavior from JSON type `{addition.GetType()}`!");
                continue;
            }
            ModLogExtensions.WarnIfDebugBuild($"Adding MonoBehavior of type `{mb.GetType()}` to inventory object `{obj.id}`!");

            // An addition that replaces a deleted vanilla effect inherits the values that the JSON
            // model does not carry (layer masks, VFX prefabs, ...) before its JSON overrides are applied.
            ObjectEffectValues replacedVanilla = vanillaEffectsToIsDeleted
                .Where(pair => pair.Value)
                .Select(pair => pair.Key)
                .FirstOrDefault(effect => effect.GetType() == addition.GetType());
            addition.InheritVanillaValues(replacedVanilla);

            addition.SetValueTo(mb);
            modMonoBehaviors.Add(mb);
        }
    }

    /// <inheritdoc/>
    public void SetValueToAllTargets()
    {
        if (!TryGetTargets())
        {
            ModLog.Warn($"No targets found when patching `{itemId}`!");
            return;
        }
        SetValueTo(target);
    }

    /// <summary>
    /// Revert all changes done to the inventory object
    /// </summary>
    public void RevertValueTo(BaseInventoryObject obj)
    {
        if (obj == null || !ReferenceEquals(obj, appliedTarget))
        {
            // The patched object no longer exists, so its patched values are already gone.
            // Only clear the applied state so the patch can be applied to a new object later.
            ModLogExtensions.InfoIfDebugBuild($"Skipping revert of `{itemId}`: the patched inventory object no longer exists");
            ResetAppliedState();
            return;
        }

        // Revert inheritenceSettings
        new BaseInventoryObjectValues() { carryOnStart = false, preserveInNewGamePlus = true }.SetValueTo(obj);

        // Revert fervour cost and prayer cast duration
        if (obj is Prayer prayer)
        {
            if (_vanillaFervourCost.HasValue)
            {
                prayer.fervourNeeded = _vanillaFervourCost.Value;
                ModLogExtensions.InfoIfDebugBuild($"Reverting Prayer `{obj.id}` fervourNeeded to {_vanillaFervourCost.Value}");
            }

            if (_vanillaPrayerDuration.HasValue)
            {
                SetPrayerEffectTime(prayer, _vanillaPrayerDuration.Value);
                ModLogExtensions.InfoIfDebugBuild($"Reverting Prayer `{obj.id}` EffectTime to {_vanillaPrayerDuration.Value}");
            }
        }

        // Revert additions
        foreach (MonoBehaviour mb in modMonoBehaviors)
        {
            DestroyEffect(mb);
        }

        // Revert deletions
        foreach (ObjectEffectValues vanillaEffect in vanillaEffectsToIsDeleted.Keys.Where(x => vanillaEffectsToIsDeleted[x] == true))
        {
            if (vanillaEffect == null)
            {
                ModLog.Error($"Serialized vanilla MonoBehavior is null for inventory object `{obj.id}`!");
                continue;
            }

            // Recreate the MonoBehavior from the serialized data
            if (!TryFindTypeOrBaseTypeFromList(vanillaEffect.GetType(), JsonTypeToScriptType.Keys.ToList(), out Type finalJsonType))
            {
                ModLog.Error($"Failed to create MonoBehavior from JSON type `{vanillaEffect.GetType()}` for inventory object `{obj.id}`!");
                continue;
            }

            MonoBehaviour mb = obj.gameObject.AddComponent(JsonTypeToScriptType[finalJsonType]) as MonoBehaviour;
            if (mb == null)
            {
                ModLog.Error($"Failed to create MonoBehavior from JSON type `{JsonTypeToScriptType[finalJsonType]}` for inventory object `{obj.id}`!");
                continue;
            }

            vanillaEffect.SetValueTo(mb);
            ModLogExtensions.WarnIfDebugBuild($"Successfully reverted vanilla ObjectEffect `{mb}` of type `{mb.GetType()}`!");
        }

        ResetAppliedState();
    }

    /// <summary>
    /// Clears the runtime application state so the patch can be applied to a (possibly recreated) inventory object.
    /// It does not touch the previously patched object; that object is either gone or already reverted.
    /// </summary>
    private void ResetAppliedState()
    {
        isApplied = false;
        appliedTarget = null;
        vanillaMonoBehaviors = null;
        vanillaEffects.Clear();
        vanillaEffectsToIsDeleted.Clear();
        serializedObjectsToVanillaMonoBehaviors.Clear();
        modMonoBehaviors.Clear();
    }

    /// <summary>
    /// Revert all changes done by the patch
    /// </summary>
    public void RevertValueToAllTargets()
    {
        if (!TryGetTargets())
        {
            if (appliedTarget == null)
            {
                // The patch was applied to an object that no longer exists; there is nothing left to revert
                ModLogExtensions.InfoIfDebugBuild($"Patched inventory object `{itemId}` no longer exists; clearing applied state");
                ResetAppliedState();
            }
            else
            {
                ModLog.Warn($"No targets found when reverting `{itemId}`!");
            }
            return;
        }
        RevertValueTo(target);
    }

    /// <inheritdoc/>
    public bool TryGetTargets()
    {
        target = Core.InventoryManager.GetInventoryItemFromId(itemId);
        return target != null;
    }

    internal static object CreateJsonInstanceFromScriptType(Type scriptType)
    {
        return CreateJsonInstanceFromScriptType<object>(scriptType);
    }

    internal static TResult CreateJsonInstanceFromScriptType<TResult>(Type scriptType)
    {
        if (TryFindTypeOrBaseTypeFromList(scriptType, scriptTypeToJsonType.Keys.ToList(), out Type targetType))
        {
            Type jsonType = scriptTypeToJsonType[targetType];
            ModLogExtensions.WarnIfDebugBuild($"JSON type: {jsonType}");
            return (TResult)jsonType.GetConstructor(Type.EmptyTypes)?.Invoke(null);
        }
        else
        {
            ModLog.Error($"No JSON type found for script type: {scriptType}");
            return default;
        }
    }

    internal static object CreateScriptInstanceFromJsonType(Type jsonType)
    {
        return CreateScriptInstanceFromJsonType<object>(jsonType);
    }

    internal static TResult CreateScriptInstanceFromJsonType<TResult>(Type jsonType)
    {
        if (TryFindTypeOrBaseTypeFromList(jsonType, JsonTypeToScriptType.Keys.ToList(), out Type targetType))
        {
            Type scriptType = JsonTypeToScriptType[targetType];
            ModLogExtensions.WarnIfDebugBuild($"script type: {scriptType}");
            return (TResult)scriptType.GetConstructor(Type.EmptyTypes)?.Invoke(null);
        }
        else
        {
            ModLog.Error($"No JSON type found for json type: {jsonType}");
            return default;
        }
    }

    internal static bool TryFindTypeOrBaseTypeFromList(Type targetType, List<Type> typeList, out Type outputType)
    {
        // Check for an exact match
        if (typeList.Contains(targetType))
        {
            outputType = targetType;
            return true;
        }

        // If no exact match is found, heck for the most derived base type
        Type baseType = targetType.BaseType;
        while (baseType != null)
        {
            if (typeList.Contains(baseType))
            {
                outputType = baseType;
                return true;
            }
            baseType = baseType.BaseType;
        }

        outputType = null;
        return false;
    }

    /// <summary>
    /// First check type, if the <paramref name="target"/> and <paramref name="conditions"/> are not of the same type, return false. 
    /// Then check if the non-null fields of <paramref name="conditions"/> object matches the corresponding fields of <paramref name="target"/>. 
    /// If all the checked fields match, returns true.
    /// </summary>
    internal static bool ObjectEffectValuesMatchEvaluator(ObjectEffectValues target, ObjectEffectValues conditions)
    {
        // Check type match
        if (target.GetType().Name != conditions.GetType().Name)
            return false;

        // Check non-null properties of the conditions object
        List<FieldInfo> conditionsToBeChecked = conditions.GetType()
            .GetFields(BindingFlags.Public | BindingFlags.Instance)
            .Where(x => x.GetValue(conditions) != null)
            .ToList();
#if DEBUG
        foreach (FieldInfo item in conditionsToBeChecked)
        {
            ModLog.Info($"condition field to be checked: {item.Name}");
        }
#endif
        if (conditionsToBeChecked.Count == 0)
        {
            ModLog.Info($"No fields to be checked in the evaluator! Returning false");
            return false;
        }
        foreach (FieldInfo conditionField in conditionsToBeChecked)
        {
            object targetFieldValue = target.GetType().GetField(conditionField.Name).GetValue(target);
            object conditionFieldValue = conditionField.GetValue(conditions);
            ModLogExtensions.InfoIfDebugBuild($"Checking field `{conditionField.Name}`! \n  `{targetFieldValue}` V.S. `{conditionFieldValue}` = {targetFieldValue.Equals(conditionFieldValue)}");
            if (!targetFieldValue.Equals(conditionFieldValue))
                return false;
        }
        return true;
    }
}
