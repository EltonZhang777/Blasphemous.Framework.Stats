using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using Framework.Inventory;
using Framework.Managers;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Blasphemous.Framework.Stats.StatsPatching;

/// <summary>
/// Owns the live set of registered stats patches, the per-pass registration snapshot, each patch's
/// activation state, and each patch's applied state.
/// </summary>
/// <remarks>
/// A session lives for the process lifetime. It is not a per-level object: an applied patch must stay
/// applied across consecutive passes in the same level so a second pass does not add a duplicate
/// component.
/// </remarks>
internal sealed class PatchSession
{
    /// <summary>
    /// The session used by the running mod.
    /// </summary>
    internal static PatchSession Current { get; } = new();

    private readonly List<BaseStatsPatch> _registrations = [];
    private readonly Dictionary<BaseStatsPatch, PatchRuntimeState> _runtimeStates = [];

    /// <summary>
    /// Number of registered patches.
    /// </summary>
    internal int RegistrationCount => _registrations.Count;

    /// <summary>
    /// The live registration set, in registration order.
    /// </summary>
    internal IEnumerable<BaseStatsPatch> Registrations => _registrations;

    /// <summary>
    /// The registered patch at <paramref name="index"/>.
    /// </summary>
    internal BaseStatsPatch AtIndex(int index) => _registrations[index];

    /// <summary>
    /// The registered patch with the given name, or <c>null</c>.
    /// </summary>
    internal BaseStatsPatch Find(string name) => _registrations.FirstOrDefault(x => x.name == name);

    /// <summary>
    /// Whether a patch with the given name is registered.
    /// </summary>
    internal bool Contains(string name) => _registrations.Any(x => x.name == name);

    /// <summary>
    /// Adds a patch to the live registration set. Returns <c>false</c> when the patch is null or a
    /// patch with the same name is already registered, so repeated registration is ignored.
    /// </summary>
    internal bool Register(BaseStatsPatch patch)
    {
        if (patch == null || Contains(patch.name))
            return false;

        _registrations.Add(patch);
        return true;
    }

    /// <summary>
    /// Copies the live registration set for one pass. A patch registered while the pass runs is not
    /// visited by that pass.
    /// </summary>
    internal BaseStatsPatch[] CreateSnapshot() => _registrations.ToArray();

    /// <summary>
    /// Whether the patch is currently active. Activation is session-owned runtime state, not part of
    /// the serializable patch.
    /// </summary>
    internal bool IsActive(BaseStatsPatch patch) => GetState(patch).IsActive;

    /// <summary>
    /// Sets the activation state directly, as manual control does.
    /// </summary>
    internal void SetActive(BaseStatsPatch patch, bool active) => GetState(patch).IsActive = active;

    /// <summary>
    /// Whether the patch holds applied state that a later pass has to revert.
    /// </summary>
    internal bool IsApplied(BaseStatsPatch patch) => GetState(patch).IsApplied;

    /// <summary>
    /// Records whether the patch holds applied state.
    /// </summary>
    internal void MarkApplied(BaseStatsPatch patch, bool applied) => GetState(patch).IsApplied = applied;

    /// <summary>
    /// Recomputes the activation state from the patch's activation configuration. A patch whose
    /// activation type leaves the decision to manual control keeps its current state.
    /// </summary>
    internal void RefreshActivation(BaseStatsPatch patch)
    {
        bool? evaluated = patch.EvaluateActive();
        if (evaluated.HasValue)
            GetState(patch).IsActive = evaluated.Value;
    }

    /// <summary>
    /// Runs one item patch pass over the current registration snapshot: active patches apply,
    /// applied but inactive patches revert, then prayer <see cref="Prayer.EffectTime"/> is settled
    /// once for every touched prayer.
    /// </summary>
    internal void RunItemPass()
    {
        BaseStatsPatch[] snapshot = CreateSnapshot();
        HashSet<string> itemIdsToRefresh = [];
        Dictionary<string, float> explicitPrayerDurations = [];
        EffectDestructionTracker.Clear();

        foreach (InventoryItemStatsPatch patch in snapshot.OfType<InventoryItemStatsPatch>())
        {
            RefreshActivation(patch);

            if (IsActive(patch))
            {
                foreach (InventoryItemData itemPatch in patch.statsPatches)
                {
                    itemPatch.SetValueToAllTargets();
                    itemIdsToRefresh.Add(itemPatch.itemId);
                    if (itemPatch.prayerDuration.HasValue)
                        explicitPrayerDurations[itemPatch.itemId] = itemPatch.prayerDuration.Value;
                }
                MarkApplied(patch, true);
            }
            else if (IsApplied(patch))
            {
                foreach (InventoryItemData itemPatch in patch.statsPatches)
                {
                    if (!itemPatch.isApplied)
                        continue;

                    itemPatch.RevertValueToAllTargets();
                    itemIdsToRefresh.Add(itemPatch.itemId);
                }
                MarkApplied(patch, false);
            }
        }

        // Refresh only after every patch applied or reverted its own values,
        // so explicit prayerDuration writes are never overridden
        RefreshPrayerEffectTimes(itemIdsToRefresh, explicitPrayerDurations);
        EffectDestructionTracker.Clear();
    }

    private PatchRuntimeState GetState(BaseStatsPatch patch)
    {
        if (!_runtimeStates.TryGetValue(patch, out PatchRuntimeState state))
        {
            state = new PatchRuntimeState();
            _runtimeStates[patch] = state;
        }
        return state;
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

    /// <summary>
    /// The runtime state the session owns for one patch.
    /// </summary>
    private sealed class PatchRuntimeState
    {
        internal bool IsActive;
        internal bool IsApplied;
    }
}
