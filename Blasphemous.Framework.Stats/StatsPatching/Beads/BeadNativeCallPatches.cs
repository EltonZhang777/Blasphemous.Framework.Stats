using Blasphemous.Framework.Stats.StatsPatching.Beads;
using Framework.Inventory;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.Beads;

/// <summary>
/// Thin Harmony call-site adapter: forwards the real native Equip call as an observed fact. It makes
/// no ownership, activation, or cleanup decision and never schedules an item pass or mutates state.
/// </summary>
[HarmonyPatch(typeof(ObjectEffect), nameof(ObjectEffect.OnEquipInventoryObject))]
internal static class BeadNativeEquipCallPatch
{
    private static void Postfix(ObjectEffect __instance)
    {
        BeadNativeCallGate.Report(__instance, BeadNativeCallKind.Equip,
            BeadNativeCallGate.IsStatEffect, UnityBeadWorld.Instance.RecordExternalNativeCall);
    }
}

/// <summary>
/// Thin Harmony call-site adapter for the game's own native UnEquip call. It only reports the
/// observed fact; runtime reconciliation and any later cleanup stay outside the patch.
/// </summary>
[HarmonyPatch(typeof(ObjectEffect), nameof(ObjectEffect.OnUnEquipInventoryObject))]
internal static class BeadNativeUnequipCallPatch
{
    private static void Postfix(ObjectEffect __instance)
    {
        BeadNativeCallGate.Report(__instance, BeadNativeCallKind.Unequip,
            BeadNativeCallGate.IsStatEffect, UnityBeadWorld.Instance.RecordExternalNativeCall);
    }
}
