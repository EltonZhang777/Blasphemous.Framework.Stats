using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Gameplay.GameControllers.Bosses.Quirce.Attack;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Captures and applies PR09 generated storm-area inputs immediately before the native pooled
/// area is reused, so native <c>OnObjectReuse</c> reads the effective damage, loop duration and
/// unavoidability and the following ticks read the effective tick interval.
/// </summary>
/// <remarks>
/// <c>BossSpawnedAreaAttack</c> is shared by PR03 beam areas, PR09 storm areas and boss attacks.
/// The prefix only reaches the port while a PR09-owned generated-area spawn scope is active.
/// With no PR09 runtime override published, or for any reuse outside a PR09 storm spawn, the
/// hook is behavior-neutral and performs no host read, write or diagnostic.
/// </remarks>
[HarmonyPatch(typeof(BossSpawnedAreaAttack), nameof(BossSpawnedAreaAttack.OnObjectReuse))]
internal static class BossSpawnedAreaAttack_OnObjectReuse_PR09GeneratedOwner_Patch
{
    [HarmonyPrefix]
    private static void Prefix(BossSpawnedAreaAttack __instance)
    {
        PrayerRuntimeStatePort.Instance.SynchronizePR09GeneratedAreaOnReuse(__instance);
    }
}
