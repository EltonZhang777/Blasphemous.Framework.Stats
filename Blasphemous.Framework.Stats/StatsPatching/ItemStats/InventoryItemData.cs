using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Beads;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Relics;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;
using Blasphemous.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Blasphemous.NewbieEltonLibs.Serialization;
using Framework.Inventory;
using Framework.Managers;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Blasphemous.NewbieEltonLibs.Extensions.GameLibs.InventoryManagerExtensions;
using static Framework.Managers.InventoryManager;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats;

/// <summary>
/// Stats of an of Inventory Item
/// </summary>
/// <remarks>
/// This is the serialized patch data. Applying and reverting it is the job of
/// <see cref="ItemPatchApplier"/>, which keeps runtime state out of this type: the only writer of
/// these values is the export path (<see cref="GetValueFrom(BaseInventoryObject)"/>).
/// </remarks>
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

    /// <summary>
    /// The vanilla MonoBehaviors attached to the inventory object, as serialized by the export path.
    /// </summary>
    internal List<MonoBehaviour> vanillaMonoBehaviors = [];

    /// <summary>
    /// Maps the <see cref="ObjectEffectValues"/> serialized by the export path to their vanilla MonoBehaviors.
    /// </summary>
    internal Dictionary<ObjectEffectValues, MonoBehaviour> serializedObjectsToVanillaMonoBehaviors = [];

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
            if (scriptData == null)
                continue;
            ModLogExtensions.WarnIfDebugBuild($"Starting to get value for `{mb}` of type {mb.GetType()}!");
            switch (scriptData)
            {
                case ObjectEffectValues data:
                    ModLogExtensions.WarnIfDebugBuild($"Getting ObjectEffectValues of derived type `{data.GetType()}`!");
                    data.GetValueFrom((object)mb);
                    vanillaEffects.Add(data);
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
                    }

                    break;
                default:
                    ModLogExtensions.ErrorIfDebugBuild($"Skipping value reading of unpatchable type `{mb.GetType()}`!");
                    break;
            }
        }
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
    /// <remarks>
    /// The applied target is resolved from <see cref="itemId"/> by the applier, so the argument is only
    /// validated here. Use <see cref="SetValueToAllTargets"/> to apply the patch.
    /// </remarks>
    public void SetValueTo(BaseInventoryObject obj)
    {
        if (!ValidationUtils.Validate(obj, x => x != null))
            return;

        SetValueToAllTargets();
    }

    /// <inheritdoc/>
    public void SetValueToAllTargets()
    {
        PatchSession.Current.GetApplier(this).Apply();
    }

    /// <summary>
    /// Revert all changes done to the inventory object
    /// </summary>
    public void RevertValueTo(BaseInventoryObject obj)
    {
        if (!ValidationUtils.Validate(obj, x => x != null))
            return;

        RevertValueToAllTargets();
    }

    /// <summary>
    /// Revert all changes done by the patch
    /// </summary>
    public void RevertValueToAllTargets()
    {
        PatchSession.Current.GetApplier(this).Revert();
    }

    /// <inheritdoc/>
    public bool TryGetTargets()
    {
        target = Core.InventoryManager.GetInventoryItemFromId(itemId);
        return target != null;
    }

    internal static object CreateJsonInstanceFromScriptType(Type scriptType)
    {
        object instance = EffectTypeRegistry.CreateJsonValuesInstance(scriptType, out string diagnostic);
        if (instance == null)
            ModLog.Error(diagnostic);
        else
            ModLogExtensions.WarnIfDebugBuild($"JSON type: {instance.GetType()}");
        return instance;
    }

    internal static object CreateScriptInstanceFromJsonType(Type jsonType)
    {
        return CreateScriptInstanceFromJsonType<object>(jsonType);
    }

    internal static TResult CreateScriptInstanceFromJsonType<TResult>(Type jsonType)
    {
        TResult instance = EffectTypeRegistry.CreateScriptInstance<TResult>(jsonType, out string diagnostic);
        if (diagnostic != null)
            ModLog.Error(diagnostic);
        else
            ModLogExtensions.WarnIfDebugBuild($"script type: {instance?.GetType()}");
        return instance;
    }
}
