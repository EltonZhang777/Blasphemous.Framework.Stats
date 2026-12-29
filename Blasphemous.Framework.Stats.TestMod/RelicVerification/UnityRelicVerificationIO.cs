using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Framework.Inventory;
using Framework.Managers;
using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.TestMod.RelicVerification;

/// <summary>
/// Live-game adapter for the Relic verification scenario. Observation uses only public read
/// surfaces: inventory ownership/equip queries, a fresh <see cref="InventoryItemData"/> snapshot
/// (<see cref="InventoryItemData.GetValueFrom"/>) and <see cref="EventManager.GetFlag"/>. The only
/// mutation is the Relic-only <see cref="InventoryItemData.effectOverrides"/> DTO applied and
/// reverted through the framework's public <see cref="InventoryItemData.SetValueToAllTargets"/> and
/// <see cref="InventoryItemData.RevertValueToAllTargets"/> methods. TestMod never calls
/// <c>Core.Events.SetFlag</c> and never edits prefabs, serialized assets, or production defaults.
/// </summary>
internal sealed class UnityRelicVerificationIO : IRelicVerificationIO
{
    private InventoryItemData? _patch;

    internal UnityRelicVerificationIO()
    {
    }

    public RelicVerificationObservation Observe()
    {
        RelicVerificationObservation observation = new RelicVerificationObservation();
        try
        {
            InventoryManager inventory = Core.InventoryManager;
            if (inventory == null)
            {
                observation.Error = "Core.InventoryManager-is-null";
                return observation;
            }
            observation.InventoryReady = true;
            observation.Owned = inventory.IsRelicOwned(RelicVerificationCatalog.RelicId);
            observation.Equipped = inventory.IsRelicEquipped(RelicVerificationCatalog.RelicId);

            BaseInventoryObject? relic = inventory.GetRelic(RelicVerificationCatalog.RelicId);
            if (relic != null)
            {
                // A fresh probe DTO keeps the patch DTO's captured vanilla state untouched.
                InventoryItemData snapshot = new InventoryItemData(RelicVerificationCatalog.RelicId);
                snapshot.GetValueFrom(relic);
                int count = 0;
                string flagName = string.Empty;
                foreach (ObjectEffectValues values in snapshot.vanillaEffects)
                {
                    ItemFlagValues? itemFlag = values as ItemFlagValues;
                    if (itemFlag == null) continue;
                    if (count == 0) flagName = itemFlag.flagName ?? string.Empty;
                    count++;
                }
                observation.ItemFlagCount = count;
                observation.FlagName = flagName;
            }

            EventManager events = Core.Events;
            if (events == null)
            {
                observation.Error = "Core.Events-is-null";
                return observation;
            }
            observation.RevealFlag = events.GetFlag(RelicVerificationCatalog.BaselineFlagName);
            observation.TestFlag = events.GetFlag(RelicVerificationCatalog.TestFlagName);
            observation.FlagsRead = true;
            return observation;
        }
        catch (Exception ex)
        {
            observation.Error = ex.GetType().Name + ":" + (ex.Message ?? string.Empty);
            return observation;
        }
    }

    public RelicVerificationOperationResult ApplyOverride()
    {
        try
        {
            if (_patch != null)
            {
                // Defensive retry for a DTO left behind by a failed revert; activation is gated on
                // observed baseline values, so this can only clear a stale applier.
                try { _patch.RevertValueToAllTargets(); }
                catch (Exception) { }
                _patch = null;
            }

            InventoryItemData patch = new InventoryItemData(RelicVerificationCatalog.RelicId);
            patch.effectOverrides = new List<ObjectEffectOverrideValues>
            {
                new ObjectEffectOverrideValues
                {
                    match = new ItemFlagValues { flagName = RelicVerificationCatalog.BaselineFlagName },
                    values = new ItemFlagValues { flagName = RelicVerificationCatalog.TestFlagName }
                }
            };
            _patch = patch;
            patch.SetValueToAllTargets();
            return RelicVerificationOperationResult.Ok();
        }
        catch (Exception ex)
        {
            return RelicVerificationOperationResult.Failed(ex.GetType().Name + ":" + (ex.Message ?? string.Empty));
        }
    }

    public RelicVerificationOperationResult RevertOverride()
    {
        if (_patch == null) return RelicVerificationOperationResult.Failed("NoPatchDto");
        try
        {
            InventoryItemData patch = _patch;
            patch.RevertValueToAllTargets();
            _patch = null;
            return RelicVerificationOperationResult.Ok();
        }
        catch (Exception ex)
        {
            return RelicVerificationOperationResult.Failed(ex.GetType().Name + ":" + (ex.Message ?? string.Empty));
        }
    }
}
