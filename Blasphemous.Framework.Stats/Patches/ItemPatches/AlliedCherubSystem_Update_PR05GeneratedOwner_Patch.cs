using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Gameplay.GameControllers.Effects.Player.Protection;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Applies PR05 shared cherub-system tuning immediately before the native per-frame enemy check.
/// </summary>
/// <remarks>
/// <c>AlliedCherubSystem.Update</c> reads <c>MinDistanceAttack</c> and <c>CheckEnemyLapse</c>
/// each frame. The prefix synchronizes only those two shared fields and never changes targeting,
/// attack selection, the seven-slot structure, or early prayer termination. With no active PR05
/// override the prefix is behavior-neutral.
/// </remarks>
[HarmonyPatch(typeof(AlliedCherubSystem), "Update")]
internal static class AlliedCherubSystem_Update_PR05GeneratedOwner_Patch
{
    [HarmonyPrefix]
    private static void Prefix(AlliedCherubSystem __instance)
    {
        PrayerRuntimeStatePort.Instance.SynchronizePR05CherubSystem(
            __instance,
            PR05CherubSystemFields.SystemFields);
    }
}
