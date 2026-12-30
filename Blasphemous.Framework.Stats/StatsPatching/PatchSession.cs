using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.Patches;
using Blasphemous.Framework.Stats.Patches.RelicMechanicsPatches;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using Blasphemous.ModdingAPI;
using Blasphemous.ModdingAPI.Helpers;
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
    private RelicMechanicsRuntime _relicMechanics;

    /// <summary>
    /// The game port the appliers and the item pass drive. Tests substitute a fake host.
    /// </summary>
    internal IItemPatchHost Host { get; set; } = UnityItemPatchHost.Instance;

    /// <summary>
    /// Whether a game scene is loaded, which decides if a deactivation can update item stats right away.
    /// </summary>
    internal Func<bool> IsGameSceneLoaded { get; set; } = () => SceneHelper.GameSceneLoaded;

    /// <summary>
    /// The read-only mechanics port used by the Relic gate pass. Tests substitute a plain-data host.
    /// </summary>
    internal IRelicMechanicsHost RelicMechanicsHost { get; set; } = UnityRelicMechanicsHost.Instance;

    /// <summary>
    /// The read-only bell mechanics port used by the independent bell pass. Tests substitute a
    /// plain-data host; production uses the same Unity read-only host as the gate pass.
    /// </summary>
    internal IRelicBellMechanicsHost RelicBellMechanicsHost { get; set; } = UnityRelicMechanicsHost.Instance;

    /// <summary>
    /// The loaded-scene port used by the Relic authored-field pass. Tests substitute a plain-data
    /// host holding fake field values.
    /// </summary>
    internal IRelicFieldHost RelicFieldHost { get; set; } = UnityRelicFieldHost.Instance;

    /// <summary>
    /// Reports a rejected item patch, a losing Relic gate, bell, or field claim, or a malformed Relic
    /// rule. Tests capture the diagnostics instead of reading the mod log.
    /// </summary>
    internal Action<string> ReportConflict { get; set; } = message => ModLog.Warn(message);
    /// <summary>
    /// The prayer hit parameters resolved for the current pass.
    /// </summary>
    internal PrayerHitSpec PrayerSpec { get; private set; } = PrayerHitSpec.Empty;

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
    /// Activates a patch. While a game scene is loaded the item and Relic mechanics passes run
    /// immediately, so applied effects, bound Relic gates, overridden Relic consumer fields, and the
    /// prayer spec match the reported state instead of waiting for a level load.
    /// </summary>
    /// <returns><c>true</c> when the live passes ran immediately.</returns>
    internal bool Activate(BaseStatsPatch patch)
    {
        SetActive(patch, true);

        if (!IsGameSceneLoaded())
        {
            ModLogExtensions.InfoIfDebugBuild($"Deferred activation of `{patch.name}` until the next level load");
            return false;
        }

        RunItemPass();
        RunRelicMechanicsPass();
        return true;
    }
    /// <summary>
    /// Deactivates a patch. While a game scene is loaded the item and Relic mechanics passes run
    /// immediately, so no interval leaves hits disabled while item effects remain applied, a
    /// deactivated Relic gate returns to vanilla evaluation, and overridden Relic consumer fields are
    /// restored to their captured authored values; outside a scene the new activation state is only
    /// recorded and the next level load reconciles it.
    /// </summary>
    /// <returns><c>true</c> when the live passes ran immediately.</returns>
    internal bool Deactivate(BaseStatsPatch patch)
    {
        SetActive(patch, false);

        if (!IsGameSceneLoaded())
        {
            ModLogExtensions.InfoIfDebugBuild($"Deferred deactivation of `{patch.name}` until the next level load");
            return false;
        }

        RunItemPass();
        RunRelicMechanicsPass();
        return true;
    }

    /// <summary>
    /// Runs one item patch pass over the current registration snapshot: active patches apply, applied
    /// but inactive patches revert, then prayer <c>EffectTime</c> is settled once for every touched
    /// prayer.
    /// </summary>
    /// <remarks>
    /// Items are claimed by the first active patch that reaches them in registration order. A later patch
    /// that targets an already claimed item is rejected with a diagnostic and retried on the next pass,
    /// so effects never stack on one item.
    /// </remarks>
    internal void RunItemPass()
    {
        BaseStatsPatch[] snapshot = CreateSnapshot();
        HashSet<string> itemIdsToRefresh = [];
        Dictionary<string, float> explicitPrayerDurations = [];
        EffectDestructionTracker.Clear();

        foreach (InventoryItemStatsPatch patch in snapshot.OfType<InventoryItemStatsPatch>())
        {
            RefreshActivation(patch);
        }

        // Every item is assigned to one owner before any item is touched: a patch that loses an item it
        // still holds from an earlier pass has to release it before the winner captures the vanilla
        // state, otherwise the release writes the loser's captured values over the winner's.
        Dictionary<string, KeyValuePair<InventoryItemStatsPatch, InventoryItemData>> itemOwners = ResolveItemOwners(snapshot);

        foreach (InventoryItemStatsPatch patch in snapshot.OfType<InventoryItemStatsPatch>())
        {
            foreach (InventoryItemData itemPatch in patch.statsPatches)
            {
                bool keepsItem = itemOwners.TryGetValue(itemPatch.itemId, out KeyValuePair<InventoryItemStatsPatch, InventoryItemData> claim)
                    && ReferenceEquals(claim.Value, itemPatch);

                if (keepsItem || !GetApplier(itemPatch).IsApplied)
                    continue;

                GetApplier(itemPatch).Revert();
                itemIdsToRefresh.Add(itemPatch.itemId);
            }
        }

        foreach (InventoryItemStatsPatch patch in snapshot.OfType<InventoryItemStatsPatch>())
        {
            bool appliedAny = false;
            foreach (InventoryItemData itemPatch in patch.statsPatches)
            {
                if (!IsActive(patch))
                    continue;

                if (!itemOwners.TryGetValue(itemPatch.itemId, out KeyValuePair<InventoryItemStatsPatch, InventoryItemData> claim))
                    continue;

                // The conflict was reported while the owners were resolved
                if (!ReferenceEquals(claim.Value, itemPatch))
                    continue;

                if (!GetApplier(itemPatch).Apply())
                    continue;

                appliedAny = true;
                itemIdsToRefresh.Add(itemPatch.itemId);

                if (itemPatch.prayerDuration.HasValue)
                    explicitPrayerDurations[itemPatch.itemId] = itemPatch.prayerDuration.Value;
            }
            MarkApplied(patch, IsActive(patch) && appliedAny);
        }

        // Settle only after every patch applied or reverted its own values,
        // so an explicit prayerDuration is never overridden by the recomputed value
        RefreshPrayerEffectTimes(itemIdsToRefresh, explicitPrayerDurations);

        // The spec is a per-pass aggregate of the effect additions that actually reached their item,
        // so a rejected conflict and a reverted patch never contribute values, keyed by prayer target
        PrayerSpec = ResolvePrayerSpec(snapshot);

        EffectDestructionTracker.Clear();
    }

    /// <summary>
    /// Runs one Relic mechanics pass over the current registration snapshot. Activation is refreshed
    /// for every registered Relic mechanics patch, rule ownership is resolved by first active
    /// registration, and all three rule kinds are reconciled: bound gate results with the live targets
    /// supplied by <see cref="RelicMechanicsHost"/>, bell timing and intensity plans with the live
    /// targets supplied by <see cref="RelicBellMechanicsHost"/>, and FaithPlatform, MudAreaEffect,
    /// and TileableGeo field overrides with the loaded components supplied by
    /// <see cref="RelicFieldHost"/>.
    /// </summary>
    /// <remarks>
    /// Gate and bell rules are read-only. Field rules write only the captured authored fields of
    /// loaded, eligible authored components and restore them on deactivation or revert; runtime-only
    /// inputs such as TileableGeo's effective equip outcome stay in memory. Removing or replacing a
    /// gate or bell binding makes the next named call or computation evaluate through the vanilla
    /// path again, including after a scene load or deactivation.
    /// </remarks>
    internal void RunRelicMechanicsPass()
    {
        BaseStatsPatch[] snapshot = CreateSnapshot();
        RelicMechanicsPatch[] patches = snapshot.OfType<RelicMechanicsPatch>().ToArray();
        if (patches.Length == 0)
            return;

        foreach (RelicMechanicsPatch patch in patches)
            RefreshActivation(patch);

        RelicMechanics.Reconcile(patches, IsActive, ReportConflict);

        foreach (RelicMechanicsPatch patch in patches)
            MarkApplied(patch, IsActive(patch) && RelicMechanics.IsApplied(patch));

        ReconcileAppliedRelicAreaEffects();
    }

    /// <summary>
    /// Gives applied DirtyNail/SilverLung area ownership one existing patch-pass boundary after
    /// Relic field rules settle. This lets an effective <c>unafectedByRelic</c> override written in the
    /// same mechanics pass release or reclaim mud area ownership without adding a Harmony hook.
    /// </summary>
    private void ReconcileAppliedRelicAreaEffects()
    {
        foreach (ItemPatchApplier applier in _appliers.Values.ToList())
        {
            if (applier.IsApplied)
                applier.ReconcileRelicAreaEffectsDuringPass();
        }
    }

    /// <summary>
    /// Answers a named Relic gate query from the production Harmony adapters. It returns <c>true</c>
    /// only when the queried live handle is bound to an active, reconciled owner for this exact named
    /// call site and Relic parameter.
    /// </summary>
    internal bool TryOverrideRelicGate(object target, RelicGateObservation observation, out bool forcedResult)
    {
        return RelicMechanics.TryOverrideRelicGate(target, observation, out forcedResult);
    }

    /// <summary>
    /// Returns the reconciled effective bell plan for one live handle, or <c>false</c> when the
    /// handle is not owned by an active bell rule. Harmony adapters use this to feed the game's own
    /// timing and intensity computation; no game state is written.
    /// </summary>
    internal bool TryGetRelicBellPlan(object target, out RelicBellPlan plan)
    {
        return RelicMechanics.TryGetRelicBellPlan(target, out plan);
    }

    /// <summary>
    /// Completes an intensity level computed by the real game arithmetic for a bound bell handle.
    /// An unbound handle returns the computed level unchanged. The return value reports whether a
    /// bell rule claimed the handle.
    /// </summary>
    internal bool CompleteRelicBellIntensity(
        object target,
        int computedLevel,
        float normalizedProgress,
        out int effectiveLevel)
    {
        return RelicMechanics.TryCompleteRelicBellIntensity(target, computedLevel, normalizedProgress, out effectiveLevel);
    }

    /// <summary>
    /// Returns the reconciled effective <c>TileableGeo</c> gate inputs for one live handle, including
    /// the optional in-memory effective RE10 equip outcome, or <c>false</c> when the handle has no
    /// active field assignment. The TileableGeo Harmony adapter uses this plan only to scope the
    /// equip query made by the game's own distance gate.
    /// </summary>
    internal bool TryGetRelicTileableGeoPlan(object target, out RelicTileableGeoPlan plan)
    {
        return RelicMechanics.TryGetRelicTileableGeoPlan(target, out plan);
    }

    private RelicMechanicsRuntime RelicMechanics =>
        _relicMechanics ??= new RelicMechanicsRuntime(
            new RelicGateOverridePass(() => RelicMechanicsHost),
            new RelicBellOverridePass(() => RelicBellMechanicsHost),
            new RelicFieldOverridePass(() => RelicFieldHost));

    /// <summary>
    /// Assigns every item targeted by an active patch to the first active patch that reaches it in
    /// registration order, reporting every later claim as a conflict.
    /// </summary>
    private Dictionary<string, KeyValuePair<InventoryItemStatsPatch, InventoryItemData>> ResolveItemOwners(BaseStatsPatch[] snapshot)
    {
        Dictionary<string, KeyValuePair<InventoryItemStatsPatch, InventoryItemData>> owners = [];
        foreach (InventoryItemStatsPatch patch in snapshot.OfType<InventoryItemStatsPatch>())
        {
            if (!IsActive(patch))
                continue;

            foreach (InventoryItemData itemPatch in patch.statsPatches)
            {
                if (owners.TryGetValue(itemPatch.itemId, out KeyValuePair<InventoryItemStatsPatch, InventoryItemData> claim))
                {
                    ReportItemConflict(itemPatch.itemId, claim.Key.name, patch.name);
                    continue;
                }

                owners[itemPatch.itemId] = new KeyValuePair<InventoryItemStatsPatch, InventoryItemData>(patch, itemPatch);
            }
        }

        return owners;
    }
    private PrayerHitSpec ResolvePrayerSpec(BaseStatsPatch[] snapshot)
    {
        List<IItemEffectValues> additions = [];
        foreach (InventoryItemStatsPatch patch in snapshot.OfType<InventoryItemStatsPatch>())
        {
            if (!IsActive(patch))
                continue;

            foreach (InventoryItemData itemPatch in patch.statsPatches)
            {
                if (!GetApplier(itemPatch).IsApplied)
                    continue;

                additions.AddRange(itemPatch.effectAdditions);
            }
        }

        return PrayerHitSpec.Resolve(additions);
    }

    private void ReportItemConflict(string itemId, string owner, string rejected)
    {
        if (string.Equals(owner, rejected, StringComparison.Ordinal))
        {
            ReportConflict($"Skipping duplicate item `{itemId}` in stats patch `{rejected}`: it is listed more than once");
            return;
        }

        ReportConflict($"Skipping item `{itemId}` in stats patch `{rejected}`: already patched by `{owner}` in this pass");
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
