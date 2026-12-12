using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using Gameplay.GameControllers.Entities;
using Gameplay.GameControllers.Penitent.Abilities;
using HarmonyLib;
using Tools.Items;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Routes PR12: Cante Jondo of the Three Sisters through the resolved <see cref="PrayerHitSpec"/>.
/// </summary>
[HarmonyPatch(typeof(PenitentAreaAttack))]
internal static class PenitentAreaAttack_CreateHit_Hit_Patch
{
    [HarmonyPatch("CreateHit")]
    [HarmonyPostfix]
    public static void CreateHit(ref Hit ___attackHit)
    {
        PrayerHitSpec spec = PatchSession.Current.PrayerSpec;
        if (!spec.PR12.IsActive())
            return;

        ModLogExtensions.WarnIfDebugBuild($"Modding PR12 hit!");
        ___attackHit = spec.PR12.CreateHit(___attackHit);
    }
}
