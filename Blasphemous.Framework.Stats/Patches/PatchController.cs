using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.EnemyStats;
using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.PenitentStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using Framework.Inventory;
using Framework.Managers;
using Gameplay.GameControllers.Entities;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Blasphemous.Framework.Stats.Patches;

/// <summary>
/// Contains useful accessors and static methods that facilitate Harmony patching.
/// </summary>
internal static class PatchController
{
    internal static HitPatchController Hits { get; set; } = new();

    /// <summary>
    /// Patch all active stats patches.
    /// </summary>
    internal static void PatchAllStats()
    {
        PatchPenitentStats();
        PatchEnemyStats();
        PatchItemStats();
    }

    /// <summary>
    /// Gets all living enemies and patch their stats with active stats patches.
    /// </summary>
    internal static void PatchEnemyStats()
    {
        List<string> distinctEntityIds = Entity.LivingEntities.Select(x => x.Id).Distinct().ToList();
        foreach (EnemyStatsPatch patch in StatsPatchRegister.EnemyPatches)
        {
            patch.UpdateActive();
            if (patch.isActive)
            {
                patch.statsPatches.Where(x => distinctEntityIds.Contains(x.entityId)).ToList().ForEach(x => x.SetValueToAllTargets());
            }
        }
    }

    /// <summary>
    /// Patch all active Penitent stats patches to penitent object.
    /// </summary>
    internal static void PatchPenitentStats()
    {
        foreach (PenitentStatsPatch patch in StatsPatchRegister.PenitentPatches)
        {
            patch.UpdateActive();
            if (patch.isActive)
            {
                patch.statsPatches.ForEach(x => x.SetValueToAllTargets());
            }
        }
    }

    /// <summary>
    /// Patch all active item stats patches to corresponding items.
    /// </summary>
    internal static void PatchItemStats()
    {
        //// store the loadout and unequip everything before patching 
        //EquipmentLoadout loadout = Core.InventoryManager.SaveCurrentEquipmentAsLoadout();
        //Core.InventoryManager.RemoveEquipableObjects();

        HashSet<string> itemIdsToRefresh = [];
        Dictionary<string, float> explicitPrayerDurations = [];
        EffectDestructionTracker.Clear();

        foreach (InventoryItemStatsPatch patch in StatsPatchRegister.ItemPatches)
        {
            patch.UpdateActive();
            if (patch.isActive)
            {
                foreach (InventoryItemData p in patch.statsPatches)
                {
                    p.SetValueToAllTargets();
                    itemIdsToRefresh.Add(p.itemId);
                    if (p.prayerDuration.HasValue)
                        explicitPrayerDurations[p.itemId] = p.prayerDuration.Value;
                }
            }
            else
            {
                foreach (InventoryItemData p in patch.statsPatches)
                {
                    if (!p.isApplied)
                        continue;

                    p.RevertValueToAllTargets();
                    itemIdsToRefresh.Add(p.itemId);
                }
            }
        }

        // Refresh only after every patch applied or reverted its own values,
        // so explicit prayerDuration writes are never overridden
        RefreshPrayerEffectTimes(itemIdsToRefresh, explicitPrayerDurations);
        EffectDestructionTracker.Clear();

        //// re-equip all objects
        //Core.InventoryManager.EquipItemsInLoadout(loadout);
    }

    /// <summary>
    /// Recomputes <see cref="Prayer.EffectTime"/> from each prayer's current OnUse + LimitTime effects,
    /// mirroring <see cref="Prayer.Awake"/>. A prayer targeted by an active patch that sets
    /// <see cref="InventoryItemData.prayerDuration"/> keeps that explicit value; it is re-asserted here
    /// because reverting another patch can restore the vanilla value after the explicit write happened.
    /// </summary>
    private static void RefreshPrayerEffectTimes(HashSet<string> itemIds, Dictionary<string, float> explicitPrayerDurations)
    {
        foreach (string itemId in itemIds)
        {
            BaseInventoryObject item = Core.InventoryManager.GetInventoryItemFromId(itemId);
            if (!(item is Prayer prayer))
                continue;

            float currentEffectTime = prayer.EffectTime;
            float recomputedEffectTime = CalculatePrayerEffectTime(prayer);

            if (explicitPrayerDurations.TryGetValue(itemId, out float explicitEffectTime))
            {
                if (!Mathf.Approximately(currentEffectTime, explicitEffectTime))
                {
                    InventoryItemData.SetPrayerEffectTime(prayer, explicitEffectTime);
                    ModLogExtensions.InfoIfDebugBuild($"Restored explicit Prayer `{itemId}` EffectTime to {explicitEffectTime} (was {currentEffectTime}, recomputed max {recomputedEffectTime})");
                }
                else
                {
                    ModLogExtensions.InfoIfDebugBuild($"Skipping Prayer `{itemId}` EffectTime refresh (current {currentEffectTime}, recomputed max {recomputedEffectTime}): prayerDuration is set explicitly by an active patch");
                }
                continue;
            }

            if (Mathf.Approximately(currentEffectTime, recomputedEffectTime))
                continue;

            InventoryItemData.SetPrayerEffectTime(prayer, recomputedEffectTime);
            ModLogExtensions.InfoIfDebugBuild($"Refreshed Prayer `{itemId}` EffectTime: {currentEffectTime} -> {recomputedEffectTime}");
        }
    }

    /// <summary>
    /// Mirrors <see cref="Prayer.Awake"/>: the maximum EffectTime across the prayer's OnUse + LimitTime effects.
    /// Effects destroyed earlier in this pass are ignored because Unity removes them only at the end of the frame.
    /// </summary>
    private static float CalculatePrayerEffectTime(Prayer prayer)
    {
        float effectTime = 0f;
        foreach (ObjectEffect effect in prayer.GetComponents<ObjectEffect>())
        {
            // Destroyed Unity objects compare equal to null; ignore them before touching GetInstanceID
            if (effect == null || EffectDestructionTracker.IsPendingDestruction(effect))
                continue;

            if (effect.effectType == ObjectEffect.EffectType.OnUse && effect.LimitTime && effect.EffectTime > effectTime)
                effectTime = effect.EffectTime;
        }
        return effectTime;
    }
}
