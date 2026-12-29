using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.Patches;
using Blasphemous.Framework.Stats.StatsPatching.Beads;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.ModdingAPI;
using Blasphemous.ModdingAPI.Helpers;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using Framework.Managers;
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
    private IItemPatchHost _host = UnityItemPatchHost.Instance;
    private IBeadWorld _beadHost = UnityBeadWorld.Instance;
    private BeadRuntime _beadRuntime;

    /// <summary>
    /// The game port the appliers and the item pass drive. Tests substitute a fake host.
    /// </summary>
    internal IItemPatchHost Host
    {
        get => _host;
        set
        {
            _host = value ?? UnityItemPatchHost.Instance;
        }
    }

    /// <summary>
    /// The single game port beneath the bead runtime. Tests substitute a mechanical fake world.
    /// </summary>
    internal IBeadWorld BeadHost
    {
        get => _beadHost;
        set
        {
            _beadHost = value ?? UnityBeadWorld.Instance;
            _beadRuntime = null;
        }
    }

    /// <summary>The runtime that owns every live bead inventory entry.</summary>
    internal BeadRuntime Beads => _beadRuntime ?? (_beadRuntime = new BeadRuntime(_beadHost));

    /// <summary>A read-only snapshot of bead declarations, ownership, physical states, receipts, and diagnostics.</summary>
    internal BeadRuntimeObservation BeadObservation => Beads.Observation;

    /// <summary>
    /// Whether a game scene is loaded, which decides if a deactivation can update item stats right away.
    /// </summary>
    internal Func<bool> IsGameSceneLoaded { get; set; } = () => SceneHelper.GameSceneLoaded;

    /// <summary>
    /// Reports a rejected item patch. Tests capture the diagnostics instead of reading the mod log.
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
    /// Whether an entry is dispatched to the bead runtime. The world classifies through the bundled
    /// inventory helper and requires a live rosary bead target; a helper-classified bead without a
    /// live target still routes to the runtime as unavailable instead of falling into legacy mutation.
    /// </summary>
    internal bool IsBeadEntry(string itemId)
    {
        BeadTargetObservation target = Beads.InspectForClassification(itemId);
        return target.ClassifiedAsBead || target.Status == BeadTargetStatus.Bead;
    }

    /// <summary>
    /// Classify the facade's id family without resolving or observing a live inventory object. The
    /// bundled helper owns the spelling rules and only reads the id; outside a loaded scene there
    /// must be no world observation for the direct facade commands.
    /// </summary>
    private static bool IsBeadFamilyWithoutWorld(string itemId)
    {
        try
        {
            InventoryManager inventory = null;
            try
            {
                inventory = Core.InventoryManager;
            }
            catch
            {
                // Offline process tests have no game Core. The bundled family parser does not
                // dereference its receiver; the same helper still classifies known ids.
            }
            return inventory.TryGetItemTypeFromId(itemId, out InventoryManager.ItemType itemType)
                && itemType == InventoryManager.ItemType.Bead;
        }
        catch
        {
            return false;
        }
    }

    private string DeclarationId(InventoryItemStatsPatch patch, int itemIndex)
    {
        return "patch:" + _registrations.IndexOf(patch).ToString(System.Globalization.CultureInfo.InvariantCulture)
            + "/item:" + itemIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private List<KeyValuePair<string, BeadOccurrence>> FindBeadOccurrences(InventoryItemData data)
    {
        List<KeyValuePair<string, BeadOccurrence>> occurrences = [];
        foreach (InventoryItemStatsPatch patch in _registrations.OfType<InventoryItemStatsPatch>())
        {
            if (patch.statsPatches == null)
                continue;
            for (int index = 0; index < patch.statsPatches.Count; index++)
            {
                if (ReferenceEquals(patch.statsPatches[index], data))
                {
                    occurrences.Add(new KeyValuePair<string, BeadOccurrence>(
                        DeclarationId(patch, index), new BeadOccurrence(patch, index)));
                }
            }
        }
        return occurrences;
    }

    /// <summary>
    /// Public direct-method facade for a bead entry. Returns false for non-bead entries so their
    /// legacy/prayer path remains untouched.
    /// </summary>
    internal bool TryHandleBeadApply(InventoryItemData data)
    {
        if (data == null)
            return false;
        bool sceneLoaded = IsGameSceneLoaded();
        if (!(sceneLoaded ? IsBeadEntry(data.itemId) : IsBeadFamilyWithoutWorld(data.itemId)))
            return false;
        List<KeyValuePair<string, BeadOccurrence>> occurrences = FindBeadOccurrences(data);
        if (occurrences.Count == 0)
        {
            Beads.ReportFacadeRejected("apply", data.itemId, BeadIssueCodes.UnregisteredRequest,
                "Direct apply was rejected: no registered inventory patch declares this bead entry.");
            return true;
        }

        if (!sceneLoaded)
        {
            // No item pass or world call is safe outside a loaded scene. Evaluate activation, reject
            // an inactive request, and otherwise only clear a prior durable facade revocation so the
            // next safe pass can claim and attach this entry.
            foreach (KeyValuePair<string, BeadOccurrence> occurrence in occurrences)
                RefreshActivation(occurrence.Value.Patch);
            if (!occurrences.Any(x => IsActive(x.Value.Patch)))
            {
                Beads.ReportFacadeRejected("apply", data.itemId, BeadIssueCodes.InactiveRequest,
                    "Direct apply was rejected outside a loaded scene: no declaring patch is active; the deferred request was not accepted.");
                return true;
            }
            Beads.ClearFacadeRevocation(occurrences.Select(x => x.Key));
            return true;
        }

        bool active = occurrences.Any(x => IsActive(x.Value.Patch));
        if (!active)
        {
            Beads.ReportFacadeRejected("apply", data.itemId, BeadIssueCodes.InactiveRequest,
                "Direct apply was rejected: no declaring patch is active; ownership and game state were not changed.");
            return true;
        }

        // Subject the request to the normal activation evaluation, normalized admission, ownership,
        // and reconciliation path. No legacy applier is involved.
        RunItemPass();
        if (occurrences.Any(x => Beads.IsDeclaredActive(x.Key)))
        {
            // Explicit apply also clears an earlier facade revert, but only after activation has
            // been evaluated. The normal owner table still decides whether it may attach.
            if (Beads.ClearFacadeRevocation(occurrences.Select(x => x.Key)))
                RunItemPass();
        }
        else
        {
            Beads.ReportFacadeRejected("apply", data.itemId, BeadIssueCodes.InactiveRequest,
                "Direct apply was rejected after activation evaluation: no declaring patch is active.");
        }
        return true;
    }

    /// <summary>
    /// Public direct-method facade revert for a bead entry. Logical ownership is revoked immediately;
    /// physical cleanup is confirmed by the runtime and never inferred from this command returning.
    /// </summary>
    internal bool TryHandleBeadRevert(InventoryItemData data)
    {
        if (data == null)
            return false;
        bool sceneLoaded = IsGameSceneLoaded();
        if (!(sceneLoaded ? IsBeadEntry(data.itemId) : IsBeadFamilyWithoutWorld(data.itemId)))
            return false;
        List<KeyValuePair<string, BeadOccurrence>> occurrences = FindBeadOccurrences(data);
        if (occurrences.Count == 0)
        {
            Beads.ReportFacadeRejected("revert", data.itemId, BeadIssueCodes.UnregisteredRequest,
                "Direct revert was rejected: no registered inventory patch declares this bead entry.");
            return true;
        }
        Beads.RequestRevoke(occurrences.Select(x => x.Key), sceneLoaded);
        return true;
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
    /// Activates a patch. While a game scene is loaded the item pass runs immediately, so the applied
    /// effects and the prayer spec match the reported state instead of waiting for a level load.
    /// </summary>
    /// <returns><c>true</c> when the item pass ran immediately.</returns>
    internal bool Activate(BaseStatsPatch patch)
    {
        SetActive(patch, true);
        if (_beadRuntime != null && patch is InventoryItemStatsPatch inventory && inventory.statsPatches != null)
        {
            List<string> declarationIds = [];
            for (int index = 0; index < inventory.statsPatches.Count; index++)
                declarationIds.Add(DeclarationId(inventory, index));
            _beadRuntime.ClearFacadeRevocation(declarationIds);
        }

        if (!IsGameSceneLoaded())
        {
            ModLogExtensions.InfoIfDebugBuild($"Deferred activation of `{patch.name}` until the next level load");
            return false;
        }

        RunItemPass();
        return true;
    }
    /// <summary>
    /// Deactivates a patch. While a game scene is loaded the item pass runs immediately, so no interval
    /// leaves hits disabled while the item effects are still applied; outside a scene the new activation
    /// state is only recorded and the next level load applies it.
    /// </summary>
    /// <returns><c>true</c> when the item pass ran immediately.</returns>
    internal bool Deactivate(BaseStatsPatch patch)
    {
        SetActive(patch, false);

        if (!IsGameSceneLoaded())
        {
            // Bead logical ownership and decisions cannot survive until the next level load. Revoke
            // them now without touching Unity; the next safe pass performs physical cleanup.
            InventoryItemStatsPatch inventory = patch as InventoryItemStatsPatch;
            if (inventory != null && inventory.statsPatches != null && _beadRuntime != null)
            {
                List<string> declarationIds = [];
                for (int index = 0; index < inventory.statsPatches.Count; index++)
                    declarationIds.Add(DeclarationId(inventory, index));
                _beadRuntime.RevokeDeclaredInactive(declarationIds);
            }
            ModLogExtensions.InfoIfDebugBuild($"Deferred deactivation of `{patch.name}` until the next level load");
            return false;
        }

        RunItemPass();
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
        Dictionary<InventoryItemData, bool> beadEntries = new Dictionary<InventoryItemData, bool>();
        EffectDestructionTracker.Clear();

        foreach (InventoryItemStatsPatch patch in snapshot.OfType<InventoryItemStatsPatch>())
        {
            RefreshActivation(patch);
        }

        List<BeadDeclarationInput> beadInputs = [];
        foreach (InventoryItemStatsPatch patch in snapshot.OfType<InventoryItemStatsPatch>())
        {
            if (patch.statsPatches == null)
                continue;
            for (int index = 0; index < patch.statsPatches.Count; index++)
            {
                InventoryItemData item = patch.statsPatches[index];
                if (item == null)
                    continue;
                bool isBead;
                if (!beadEntries.TryGetValue(item, out isBead))
                {
                    isBead = IsBeadEntry(item.itemId);
                    beadEntries[item] = isBead;
                }
                if (!isBead)
                    continue;
                beadInputs.Add(new BeadDeclarationInput
                {
                    DeclarationId = DeclarationId(patch, index),
                    SourcePatchName = patch.name,
                    DeclaredItemId = item.itemId,
                    Active = IsActive(patch),
                    Data = item
                });
            }
        }

        // Bead declarations normalize, claim scopes, and reconcile only through BeadRuntime. The
        // legacy applier and prayer aggregation below never see these entries.
        Beads.Reconcile(beadInputs);

        // Every non-bead item is assigned to one owner before any item is touched: a patch that loses an item it
        // still holds from an earlier pass has to release it before the winner captures the vanilla
        // state, otherwise the release writes the loser's captured values over the winner's.
        Dictionary<string, KeyValuePair<InventoryItemStatsPatch, InventoryItemData>> itemOwners = ResolveItemOwners(snapshot, beadEntries);

        foreach (InventoryItemStatsPatch patch in snapshot.OfType<InventoryItemStatsPatch>())
        {
            foreach (InventoryItemData itemPatch in patch.statsPatches)
            {
                if (IsBead(itemPatch, beadEntries))
                    continue;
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

                if (IsBead(itemPatch, beadEntries))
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
            bool beadApplied = false;
            if (IsActive(patch) && patch.statsPatches != null)
            {
                List<string> declarationIds = [];
                for (int index = 0; index < patch.statsPatches.Count; index++)
                {
                    InventoryItemData item = patch.statsPatches[index];
                    if (item != null && IsBead(item, beadEntries))
                        declarationIds.Add(DeclarationId(patch, index));
                }
                beadApplied = Beads.HasLiveOwnershipOrObligation(declarationIds);
            }
            MarkApplied(patch, IsActive(patch) && (appliedAny || beadApplied));
        }

        // Settle only after every patch applied or reverted its own values,
        // so an explicit prayerDuration is never overridden by the recomputed value
        RefreshPrayerEffectTimes(itemIdsToRefresh, explicitPrayerDurations);

        // The spec is a per-pass aggregate of the effect additions that actually reached their item,
        // so a rejected conflict and a reverted patch never contribute values, keyed by prayer target
        PrayerSpec = ResolvePrayerSpec(snapshot, beadEntries);

        EffectDestructionTracker.Clear();
    }

    /// <summary>
    /// Assigns every item targeted by an active patch to the first active patch that reaches it in
    /// registration order, reporting every later claim as a conflict.
    /// </summary>
    private Dictionary<string, KeyValuePair<InventoryItemStatsPatch, InventoryItemData>> ResolveItemOwners(
        BaseStatsPatch[] snapshot, Dictionary<InventoryItemData, bool> beadEntries)
    {
        Dictionary<string, KeyValuePair<InventoryItemStatsPatch, InventoryItemData>> owners = [];
        foreach (InventoryItemStatsPatch patch in snapshot.OfType<InventoryItemStatsPatch>())
        {
            if (!IsActive(patch))
                continue;

            foreach (InventoryItemData itemPatch in patch.statsPatches)
            {
                if (IsBead(itemPatch, beadEntries))
                    continue;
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
    private static bool IsBead(InventoryItemData item, Dictionary<InventoryItemData, bool> beadEntries)
    {
        return item != null && beadEntries.TryGetValue(item, out bool isBead) && isBead;
    }

    private PrayerHitSpec ResolvePrayerSpec(BaseStatsPatch[] snapshot, Dictionary<InventoryItemData, bool> beadEntries)
    {
        List<ObjectEffectValues> additions = [];
        foreach (InventoryItemStatsPatch patch in snapshot.OfType<InventoryItemStatsPatch>())
        {
            if (!IsActive(patch))
                continue;

            foreach (InventoryItemData itemPatch in patch.statsPatches)
            {
                if (IsBead(itemPatch, beadEntries))
                    continue;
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

    private sealed class BeadOccurrence
    {
        internal BeadOccurrence(InventoryItemStatsPatch patch, int itemIndex)
        {
            Patch = patch;
            ItemIndex = itemIndex;
        }

        internal InventoryItemStatsPatch Patch { get; }
        internal int ItemIndex { get; }
    }
}
