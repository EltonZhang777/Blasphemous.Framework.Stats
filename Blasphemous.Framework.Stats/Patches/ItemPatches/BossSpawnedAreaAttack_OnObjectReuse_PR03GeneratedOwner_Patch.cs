using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Gameplay.GameControllers.Bosses.Quirce.Attack;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Captures and applies PR03 generated beam-area inputs immediately before the native pooled
/// area is reused, so native <c>OnObjectReuse</c> reads the effective loop duration,
/// ground-detection range and unavoidability and the following ticks read the effective tick
/// interval.
/// </summary>
/// <remarks>
/// <c>BossSpawnedAreaAttack</c> is shared by PR09 storm areas and boss attacks, so the prefix
/// only reaches the port while a PR03-owned beam spawn scope is active. With no PR03 runtime
/// override published, or for any reuse outside a PR03 beam spawn, the hook is behavior-neutral
/// and performs no host read, write or diagnostic.
/// </remarks>
[HarmonyPatch(typeof(BossSpawnedAreaAttack), nameof(BossSpawnedAreaAttack.OnObjectReuse))]
internal static class BossSpawnedAreaAttack_OnObjectReuse_PR03GeneratedOwner_Patch
{
    [HarmonyPrefix]
    private static void Prefix(BossSpawnedAreaAttack __instance)
    {
        PrayerRuntimeStatePort.Instance.SynchronizePR03BeamAreaOnReuse(__instance);
    }
}
