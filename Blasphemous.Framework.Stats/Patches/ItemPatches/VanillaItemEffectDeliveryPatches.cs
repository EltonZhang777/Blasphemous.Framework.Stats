using Blasphemous.Framework.Stats.ItemExtensions;
using Framework.Inventory;
using Framework.Managers;
using HarmonyLib;
using System;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Observes the game's own inventory creation pass. The prefix closes the startup registration
/// window before any live item exists; the high-priority postfix mounts remaining registrations
/// after the vanilla clones and components exist but before Items' normal-priority custom-item
/// postfix. The finalizer only clears the pass guard if the original throws.
/// </summary>
[HarmonyPatch(typeof(InventoryManager), "InitializeObjects")]
internal static class InventoryManager_InitializeObjects_VanillaItemEffects_Patch
{
    [HarmonyPrefix]
    public static void Prefix()
    {
        VanillaItemEffectRegistry.Current.BeginInventoryCreation();
    }

    [HarmonyPriority(Priority.High)]
    [HarmonyPostfix]
    public static void Postfix()
    {
        VanillaItemEffectRegistry.Current.EndInventoryCreation();
    }

    [HarmonyFinalizer]
    public static Exception Finalizer(Exception __exception)
    {
        VanillaItemEffectRegistry.Current.AbortInventoryCreation();
        return __exception;
    }
}

/// <summary>
/// Within an inventory creation pass only, runs before BaseInventoryObject.Add sends its natural
/// OnAddInventoryObject message. This is not a general Add hook: outside a creation pass the
/// registry ignores it, so it can never become a lazy or post-message attachment point.
/// </summary>
[HarmonyPatch(typeof(BaseInventoryObject), nameof(BaseInventoryObject.Add))]
internal static class BaseInventoryObject_Add_VanillaItemEffects_Patch
{
    [HarmonyPrefix]
    public static void Prefix(BaseInventoryObject __instance)
    {
        VanillaItemEffectRegistry.Current.MountBeforeNaturalAdd(__instance);
    }
}
