using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Gameplay.GameControllers.Effects.Player.Protection;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Applies PR08 follow-speed tuning at the shield system's native per-frame read.
/// </summary>
/// <remarks>
/// <c>PenitentShieldSystem.LateUpdate</c> reads only <c>FollowSpeed</c> through
/// <c>FollowPlayer</c>. Radius, frequency and deploy time are not written here because their
/// native read/spawn point is <c>OnObjectReuse</c>; changed values wait for the next native
/// deployment. With no active PR08 override the prefix is behavior-neutral.
/// </remarks>
[HarmonyPatch(typeof(PenitentShieldSystem), "LateUpdate")]
internal static class PenitentShieldSystem_LateUpdate_PR08GeneratedOwner_Patch
{
    [HarmonyPrefix]
    private static void Prefix(PenitentShieldSystem __instance)
    {
        PrayerRuntimeStatePort.Instance.SynchronizePR08ShieldSystem(
            __instance,
            PR08ShieldSystemFields.FollowSpeed);
    }
}
