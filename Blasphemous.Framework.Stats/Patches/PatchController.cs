using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.EnemyStats;
using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.PenitentStats;
using Framework.Managers;
using Gameplay.GameControllers.Entities;
using System.Collections.Generic;
using System.Linq;

namespace Blasphemous.Framework.Stats.Patches;

/// <summary>
/// Runs stats patch passes. It owns no patch runtime state: the <see cref="PatchSession"/> owns the
/// registration snapshot, activation and applied state.
/// </summary>
internal static class PatchController
{
    /// <summary>
    /// Patch all active stats patches.
    /// </summary>
    internal static void PatchAllStats()
    {
        PatchPenitentStats();
        PatchEnemyStats();
        PatchItemStats();
        PatchRelicMechanics();
    }

    /// <summary>
    /// Gets all living enemies and patch their stats with active stats patches.
    /// </summary>
    internal static void PatchEnemyStats()
    {
        PatchSession session = PatchSession.Current;
        List<string> distinctEntityIds = Entity.LivingEntities.Select(x => x.Id).Distinct().ToList();
        foreach (EnemyStatsPatch patch in session.CreateSnapshot().OfType<EnemyStatsPatch>())
        {
            session.RefreshActivation(patch);
            if (session.IsActive(patch))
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
        PatchSession session = PatchSession.Current;
        foreach (PenitentStatsPatch patch in session.CreateSnapshot().OfType<PenitentStatsPatch>())
        {
            session.RefreshActivation(patch);
            if (session.IsActive(patch))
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

        PatchSession.Current.RunItemPass();

        //// re-equip all objects
        //Core.InventoryManager.EquipItemsInLoadout(loadout);
    }

    /// <summary>
    /// Reconciles active Relic mechanics rules with this scene: named gameplay gates, computed bell
    /// mechanics, and authored consumer fields (with captured-value restoration).
    /// </summary>
    internal static void PatchRelicMechanics()
    {
        PatchSession.Current.RunRelicMechanicsPass();
    }
}
