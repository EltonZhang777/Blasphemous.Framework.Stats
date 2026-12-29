using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using Framework.Managers;
using HarmonyLib;
using System;
using Tools.Level.Actionables;

namespace Blasphemous.Framework.Stats.Patches.RelicMechanicsPatches;

/// <summary>
/// Thread-static scope for the effective RE10 equip outcome during one vanilla TileableGeo distance
/// gate invocation. The scope is entered only for a reconciled TileableGeo handle and only when an
/// active field rule supplies the runtime-only <c>relicEquipped</c> input; it is always cleared when
/// the vanilla method exits, including when it throws.
/// </summary>
internal static class RelicTileableGeoEquipScope
{
    private const string RelicId = "RE10";

    [ThreadStatic]
    private static bool _active;

    [ThreadStatic]
    private static bool _forcedEquipped;

    internal static void Begin(bool forcedEquipped)
    {
        _active = true;
        _forcedEquipped = forcedEquipped;
    }

    internal static void End()
    {
        _active = false;
        _forcedEquipped = false;
    }

    internal static bool TryOverrideEquip(string relicId, out bool equipped)
    {
        if (_active && string.Equals(relicId, RelicId, StringComparison.Ordinal))
        {
            equipped = _forcedEquipped;
            return true;
        }

        equipped = false;
        return false;
    }
}

/// <summary>
/// Enters the effective equip scope around the game's own TileableGeo distance check. The prefix does
/// not reimplement distance, state, Show, or Hide logic: after the effective authored fields have been
/// reconciled, the vanilla method still performs that work and only its RE10 equip query is scoped.
/// </summary>
[HarmonyPatch(typeof(TileableGeo), "CheckDistanceToPenitent")]
internal static class TileableGeo_CheckDistanceToPenitent_RelicFieldPatch
{
    [HarmonyPrefix]
    public static void Prefix(TileableGeo __instance)
    {
        if (__instance != null
            && PatchSession.Current.TryGetRelicTileableGeoPlan(__instance, out RelicTileableGeoPlan plan)
            && plan.RelicEquippedOverride.HasValue)
        {
            RelicTileableGeoEquipScope.Begin(plan.RelicEquippedOverride.Value);
        }
    }

    [HarmonyPostfix]
    public static void Postfix()
    {
        RelicTileableGeoEquipScope.End();
    }

    [HarmonyFinalizer]
    public static Exception Finalizer(Exception __exception)
    {
        RelicTileableGeoEquipScope.End();
        return __exception;
    }
}

/// <summary>
/// Redirects only the string RE10 equip query made inside a scoped TileableGeo distance gate. Calls
/// outside that exact invocation, other relic ids, and the real inventory/save state are untouched.
/// </summary>
[HarmonyPatch(typeof(InventoryManager), nameof(InventoryManager.IsRelicEquipped), new[] { typeof(string) })]
internal static class InventoryManager_IsRelicEquipped_TileableGeoRelicPatch
{
    [HarmonyPrefix]
    public static bool Prefix(string __0, ref bool __result)
    {
        if (!RelicTileableGeoEquipScope.TryOverrideEquip(__0, out bool equipped))
            return true;

        __result = equipped;
        return false;
    }
}
