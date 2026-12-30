using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Gameplay.GameControllers.Bosses.Quirce.Attack;
using HarmonyLib;
using System;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Opens a transient PR09 generated-area spawn scope around the native
/// <c>BossAreaSummonAttack.InstantiateArea</c> call so only pooled areas created by the live PR09
/// storm controller receive the published PR09 generated-area inputs.
/// </summary>
/// <remarks>
/// <c>BossAreaSummonAttack</c> is also the controller type used by PR03 beams and boss attacks.
/// The prefix only opens the scope when the instance is the current live PR09 storm controller and
/// a PR09 generated-area override is published; otherwise both hooks are behavior-neutral. The
/// finalizer closes the scope whether the native spawn returns normally or throws. The custom-hit
/// PR09 spawn path wraps its own pooled reuse in the same scope.
/// </remarks>
[HarmonyPatch(typeof(BossAreaSummonAttack), "InstantiateArea")]
internal static class BossAreaSummonAttack_InstantiateArea_PR09GeneratedOwner_Patch
{
    [HarmonyPrefix]
    private static void Prefix(BossAreaSummonAttack __instance, ref bool __state)
    {
        __state = PrayerRuntimeStatePort.Instance.TryBeginPR09GeneratedAreaSpawn(__instance);
    }

    [HarmonyFinalizer]
    private static Exception Finalizer(bool __state, Exception __exception)
    {
        if (__state)
            PrayerRuntimeStatePort.Instance.EndPR09GeneratedAreaSpawn();
        return __exception;
    }
}
