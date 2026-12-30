using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Relics;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Framework.Inventory;
using Framework.Managers;
using System;
using System.Collections;
using System.Collections.Generic;
using Tools.Items;
using UnityEngine;

namespace Blasphemous.Framework.Stats.TestMod.RelicVerification;

/// <summary>
/// Live RE02 adapter for the local TestMod scenario. Observation is read-only: public inventory
/// queries, a fresh <see cref="InventoryItemData"/> snapshot, the game scene name from a public Unity
/// query, and point-in-time <see cref="TraverseUtils"/> reads of existing bell fields. The only
/// mutation is the exact typed <see cref="IncorruptHandBellValues.interactionDistance"/> override
/// requested through public <see cref="InventoryItemData.SetValueToAllTargets"/> and restored with
/// <see cref="InventoryItemData.RevertValueToAllTargets"/>. This adapter never equips/grants RE02,
/// never changes timers, glow, audio, debug caches, saves, assets, or production rules.
/// </summary>
internal sealed class UnityRelicBellVerificationIO : IRelicBellVerificationIO
{
    private InventoryItemData? _patch;

    internal UnityRelicBellVerificationIO()
    {
    }

    public RelicBellObservation Observe()
    {
        RelicBellObservation observation = new RelicBellObservation();
        try
        {
            InventoryManager? inventory = Core.InventoryManager;
            if (inventory == null)
            {
                observation.Error = "Core.InventoryManager-is-null";
                return observation;
            }
            observation.InventoryReady = true;
            observation.Owned = inventory.IsRelicOwned(RelicBellScenarioCatalog.RelicId);
            observation.Equipped = inventory.IsRelicEquipped(RelicBellScenarioCatalog.RelicId);

            BaseInventoryObject? relic = inventory.GetRelic(RelicBellScenarioCatalog.RelicId);
            if (relic != null)
            {
                // A fresh probe snapshot never shares state with the mutation DTO retained below.
                InventoryItemData snapshot = new InventoryItemData(RelicBellScenarioCatalog.RelicId);
                snapshot.GetValueFrom(relic);
                observation.SnapshotCaptured = true;
                int count = 0;
                foreach (IItemEffectValues effect in snapshot.vanillaEffects)
                {
                    IncorruptHandBellValues? bellValues = effect as IncorruptHandBellValues;
                    if (bellValues == null) continue;
                    if (bellValues.interactionDistance.HasValue)
                        observation.SnapshotDistance = bellValues.interactionDistance.Value;
                    count++;
                }
                observation.BellValueCount = count;
            }

            List<IncorruptHandBell> live = FindLiveBells();
            observation.LiveBellCount = live.Count;
            if (live.Count != 1) return observation;

            IncorruptHandBell bell = live[0];
            observation.SceneName = bell.gameObject.scene.name ?? string.Empty;
            try
            {
                observation.LiveDistance = TraverseUtils.GetValue<float>(
                    bell, "interactionDistance", TraverseUtils.TraverseAccessType.Field);
                ReadOptionalFields(bell, observation);
                observation.LiveFieldsRead = true;
            }
            catch (Exception ex)
            {
                observation.LiveFieldsError = ex.GetType().Name + ":" + (ex.Message ?? string.Empty);
            }
            return observation;
        }
        catch (Exception ex)
        {
            observation.Error = ex.GetType().Name + ":" + (ex.Message ?? string.Empty);
            return observation;
        }
    }

    public RelicVerificationOperationResult ApplyDistanceOverride(float baselineDistance, float targetDistance)
    {
        try
        {
            if (_patch != null)
            {
                // A failed revert leaves the DTO available for an explicit retry. Never issue an
                // implicit cleanup mutation from apply; the session blocks apply while active.
                return RelicVerificationOperationResult.Failed("PatchAlreadyRetained");
            }

            InventoryItemData patch = RelicBellOverrideDtoFactory.CreateDistanceOverride(baselineDistance, targetDistance);
            _patch = patch;
            patch.SetValueToAllTargets();
            return RelicVerificationOperationResult.Ok();
        }
        catch (Exception ex)
        {
            return RelicVerificationOperationResult.Failed(ex.GetType().Name + ":" + (ex.Message ?? string.Empty));
        }
    }

    public RelicVerificationOperationResult RevertDistanceOverride()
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

    private static List<IncorruptHandBell> FindLiveBells()
    {
        List<IncorruptHandBell> result = new List<IncorruptHandBell>();
        IncorruptHandBell[] all = Resources.FindObjectsOfTypeAll<IncorruptHandBell>();
        foreach (IncorruptHandBell bell in all)
        {
            if (bell == null || bell.gameObject == null || !bell.gameObject.scene.IsValid()) continue;
            result.Add(bell);
        }
        return result;
    }

    private static void ReadOptionalFields(IncorruptHandBell bell, RelicBellObservation observation)
    {
        int? audioIntensity = TryRead<int>(bell, "audioIntensity", TraverseUtils.TraverseAccessType.Field);
        float? haloDuration = TryRead<float>(bell, "haloDuration", TraverseUtils.TraverseAccessType.Field);
        float? updateLapse = TryRead<float>(bell, "UpdateLapse", TraverseUtils.TraverseAccessType.Property);
        float? warningCounter = TryRead<float>(bell, "InitialWarningDelayCounter", TraverseUtils.TraverseAccessType.Field);
        observation.AudioIntensity = audioIntensity;
        observation.HaloDurationReadback = haloDuration;
        observation.UpdateLapse = updateLapse;
        observation.InitialWarningDelayCounter = warningCounter;

        try
        {
            object? secrets = TraverseUtils.GetValue<object>(bell, "secrets", TraverseUtils.TraverseAccessType.Field);
            IList? list = secrets as IList;
            if (list != null) observation.SecretsCount = list.Count;
            object? closest = TraverseUtils.GetValue<object>(bell, "closestTarget", TraverseUtils.TraverseAccessType.Field);
            observation.ClosestTargetPresent = closest != null;
        }
        catch (Exception)
        {
            // Optional diagnostic readbacks stay null; essential distance readability is checked by the caller.
        }
    }

    private static T? TryRead<T>(object target, string name, TraverseUtils.TraverseAccessType access) where T : struct
    {
        try
        {
            return TraverseUtils.GetValue<T>(target, name, access);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
