using Blasphemous.Framework.Stats.StatsPatching.PenitentReach;
using Gameplay.GameControllers.Penitent.Attack;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.PenitentReachPatches;

/// <summary>
/// Routes the real critical-chance consumer through the Penitent reach coordinator at its existing
/// evaluation point. When no active owned patch claims the field, the prefix returns <c>true</c>
/// and the original native method runs unchanged.
/// </summary>
[HarmonyPatch(typeof(PenitentAttack), "CheckCriticalHit")]
internal static class PenitentAttack_CheckCriticalHit_PenitentReach_Patch
{
    [HarmonyPrefix]
    public static bool Prefix(PenitentAttack __instance, ref bool __result)
    {
        if (!PenitentCriticalChanceConsumer.TryEvaluate(
                PenitentReachRuntime.Coordinator,
                __instance,
                PenitentReachRuntime.CriticalChanceRoll,
                out _,
                out bool criticalHit))
        {
            return true;
        }

        __result = criticalHit;
        return false;
    }
}
