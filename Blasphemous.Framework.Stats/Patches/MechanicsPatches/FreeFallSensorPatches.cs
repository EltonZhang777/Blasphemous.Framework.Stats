using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.MechanicsPatches;

/// <summary>
/// Suppress the vanilla prolonged-fall forced death implemented by <see cref="FreeFallSensor"/>.
/// Gated by the <c>disableFallDeathProtection</c> configuration switch.
/// </summary>
[HarmonyPatch(typeof(FreeFallSensor), "KillPlayer")]
internal static class FreeFallSensor_KillPlayer_DisableFallDeathProtection_Patch
{
    /// <summary>
    /// Skips the vanilla lethal method body when the switch is on,
    /// and lets the vanilla method run when it is off.
    /// </summary>
    [HarmonyPrefix]
    public static bool Prefix()
    {
        return !StatsFramework.DisableFallDeathProtectionEnabled;
    }
}
