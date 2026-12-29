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
/// the patch session and the bead runtime. Non-bead entries retain the legacy
/// <see cref="ItemPatchApplier"/>; live bead entries are normalized and owned by the bead runtime,
/// which keeps runtime state out of this type. The only writer of these values is the export path
/// (<see cref="GetValueFrom(BaseInventoryObject)"/>).
/// </remarks>
public class InventoryItemData : IValueAccessor<BaseInventoryObject>, IStatsPatchable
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

        GetValueFrom((object)obj, UnityItemPatchHost.Instance);
    }

    /// <summary>
    /// Exports the JSON-managed state of a target through the item-patch host. Tracked external hosts
    /// are excluded before any type resolution or snapshot read, so their fields never enter
    /// <see cref="vanillaEffects"/> and no default JSON representation is invented for them.
    /// </summary>
    internal void GetValueFrom(object target, IItemPatchHost host)
    {
        if (target == null)
            return;
        if (host == null)
            throw new ArgumentNullException(nameof(host));

        vanillaEffects.Clear();
        vanillaMonoBehaviors.Clear();
        serializedObjectsToVanillaMonoBehaviors.Clear();

        List<object> components = host.GetComponents(target)?.ToList();
        if (components == null || components.Count == 0)
        {
            ModLog.Error($"No MonoBehaviour scripts found on object with ID: {itemId}!");
            return;
        }

        foreach (object component in components)
        {
            Type scriptType = host.GetComponentType(component);
            if (host.IsTrackedEffect(component))
            {
                host.ReportDiagnostic(
                    $"Skipping tracked external effect host `{scriptType?.FullName}` while exporting `{itemId}`; " +
                    "it is not a JSON-managed vanilla component and has no JSON representation.");
                continue;
            }

            if (!EffectTypeRegistry.TryResolveJsonType(scriptType, out Type jsonType, out string diagnostic))
            {
                ModLog.Error(diagnostic);
                continue;
            }

            if (typeof(ObjectEffectValues).IsAssignableFrom(jsonType))
            {
                // Only untracked components reach this read; the host still owns the snapshot factory
                ObjectEffectValues snapshot = host.ReadEffectValues(component);
                if (snapshot == null)
                    continue;

                vanillaEffects.Add(snapshot);
                if (component is MonoBehaviour mb)
                {
                    vanillaMonoBehaviors.Add(mb);
                    serializedObjectsToVanillaMonoBehaviors[snapshot] = mb;
                }
            }
            else if (typeof(BaseInventoryObjectValues).IsAssignableFrom(jsonType))
            {
                inheritenceSettings = new BaseInventoryObjectValues
                {
                    carryOnStart = host.ReadCarryOnStart(target),
                    preserveInNewGamePlus = host.ReadPreserveInNewGamePlus(target),
                };

                if (host.IsPrayer(target))
                    fervourCost = host.ReadFervourCost(target);
            }
            else
            {
                ModLogExtensions.ErrorIfDebugBuild($"Skipping value reading of unpatchable type `{scriptType}`!");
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
    /// <remarks>
    /// For a live bead entry, <see cref="SetValueToAllTargets"/> is a facade command to the bead
    /// runtime: activation, normalized admission, ownership, and reconciliation still decide the
    /// outcome. Calling it for a bead never writes a component directly and never bypasses ownership.
    /// </remarks>
    public void SetValueToAllTargets()
    {
        if (!PatchSession.Current.TryHandleBeadApply(this))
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
    /// <remarks>
    /// For a live bead entry, this is a facade command to the bead runtime. It revokes logical
    /// ownership immediately; physical cleanup is reported separately and is not assumed complete.
    /// </remarks>
    public void RevertValueToAllTargets()
    {
        if (!PatchSession.Current.TryHandleBeadRevert(this))
            PatchSession.Current.GetApplier(this).Revert();
    }

    /// <inheritdoc/>
    public bool TryGetTargets()
    {
        target = Core.InventoryManager.GetInventoryItemFromId(itemId);
        return target != null;
    }

}
