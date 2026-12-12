using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Blasphemous.Framework.Stats.StatsPatching;

/// <summary>
/// Owns the live set of registered stats patches, the per-pass registration snapshot, each patch's
/// activation state, and each item patch's <see cref="ItemPatchApplier"/>.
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
    private readonly Dictionary<InventoryItemData, ItemPatchApplier> _appliers = [];

    /// <summary>
    /// The game port the appliers and the item pass drive. Tests substitute a fake host.
    /// </summary>
    internal IItemPatchHost Host { get; set; } = UnityItemPatchHost.Instance;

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
    /// The applier that owns this item patch's applied state.
    /// </summary>
    internal ItemPatchApplier GetApplier(InventoryItemData data)
    {
        if (!_appliers.TryGetValue(data, out ItemPatchApplier applier))
        {
            applier = new ItemPatchApplier(data, Host);
            _appliers[data] = applier;
        }
        return applier;
    }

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
    /// applied but inactive patches revert, then prayer <c>EffectTime</c> is settled once for every
    /// touched prayer.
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
                    GetApplier(itemPatch).Apply();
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
                    if (!GetApplier(itemPatch).IsApplied)
                        continue;

                    GetApplier(itemPatch).Revert();
                    itemIdsToRefresh.Add(itemPatch.itemId);
                }
                MarkApplied(patch, false);
            }
        }

        // Settle only after every patch applied or reverted its own values,
        // so an explicit prayerDuration is never overridden by the recomputed value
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
    /// Recomputes the cast duration of each touched prayer from its current OnUse + LimitTime effects,
    /// mirroring <c>Prayer.Awake</c>. A prayer targeted by an active patch that sets
    /// <see cref="InventoryItemData.prayerDuration"/> keeps that explicit value; it is re-asserted here
    /// because reverting another patch can restore the vanilla value after the explicit write happened.
    /// </summary>
    private void RefreshPrayerEffectTimes(HashSet<string> itemIds, Dictionary<string, float> explicitPrayerDurations)
    {
        foreach (string itemId in itemIds)
        {
            object target = Host.ResolveTarget(itemId);
            if (target == null || !Host.IsPrayer(target))
                continue;

            float currentEffectTime = Host.ReadEffectTime(target);

            if (explicitPrayerDurations.TryGetValue(itemId, out float explicitEffectTime))
            {
                if (!IsApproximately(currentEffectTime, explicitEffectTime))
                {
                    Host.WriteEffectTime(target, explicitEffectTime);
                    ModLogExtensions.InfoIfDebugBuild($"Restored explicit Prayer `{itemId}` EffectTime to {explicitEffectTime} (was {currentEffectTime})");
                }
                else
                {
                    ModLogExtensions.InfoIfDebugBuild($"Skipping Prayer `{itemId}` EffectTime refresh (current {currentEffectTime}): prayerDuration is set explicitly by an active patch");
                }
                continue;
            }

            float recomputedEffectTime = Host.RecomputeEffectTime(target);
            if (IsApproximately(currentEffectTime, recomputedEffectTime))
                continue;

            Host.WriteEffectTime(target, recomputedEffectTime);
            ModLogExtensions.InfoIfDebugBuild($"Refreshed Prayer `{itemId}` EffectTime: {currentEffectTime} -> {recomputedEffectTime}");
        }
    }

    /// <summary>
    /// Same tolerance as <c>UnityEngine.Mathf.Approximately</c>, without pulling Unity into the tested core.
    /// </summary>
    private static bool IsApproximately(float left, float right)
    {
        return Math.Abs(left - right) < 1e-5f;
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
