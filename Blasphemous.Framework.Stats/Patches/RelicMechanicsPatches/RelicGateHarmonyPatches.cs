using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using Framework.Managers;
using HarmonyLib;
using Tools.Playmaker2.Condition;

namespace Blasphemous.Framework.Stats.Patches.RelicMechanicsPatches;

/// <summary>
/// Prefix on the RE04 equip condition. It changes only the returned boolean for a reconciled named
/// RE04 call site; the vanilla InventoryManager query and the action's event flow are untouched.
/// </summary>
[HarmonyPatch(typeof(ItemIsEquiped), "executeAction")]
internal static class ItemIsEquiped_ExecuteAction_RelicGatePatch
{
    [HarmonyPrefix]
    public static bool Prefix(
        ItemIsEquiped __instance,
        string objectIdStting,
        InventoryManager.ItemType objType,
        ref bool __result)
    {
        RelicGateObservation observation = UnityRelicMechanicsHost.CreateInvocationObservation(
            RelicGateActionKind.ItemIsEquiped,
            __instance,
            objectIdStting,
            objType);

        if (!PatchSession.Current.TryOverrideRelicGate(__instance, observation, out bool forcedResult))
            return true;

        __result = forcedResult;
        return false;
    }
}

/// <summary>
/// Prefix on the RE03 ownership condition. It changes only the returned boolean for a reconciled
/// named RE03 call site; the vanilla InventoryManager query and the action's event flow are
/// untouched.
/// </summary>
[HarmonyPatch(typeof(ItemIsOwned), "executeAction")]
internal static class ItemIsOwned_ExecuteAction_RelicGatePatch
{
    [HarmonyPrefix]
    public static bool Prefix(
        ItemIsOwned __instance,
        string objectIdStting,
        InventoryManager.ItemType objType,
        ref bool __result)
    {
        RelicGateObservation observation = UnityRelicMechanicsHost.CreateInvocationObservation(
            RelicGateActionKind.ItemIsOwned,
            __instance,
            objectIdStting,
            objType);

        if (!PatchSession.Current.TryOverrideRelicGate(__instance, observation, out bool forcedResult))
            return true;

        __result = forcedResult;
        return false;
    }
}
