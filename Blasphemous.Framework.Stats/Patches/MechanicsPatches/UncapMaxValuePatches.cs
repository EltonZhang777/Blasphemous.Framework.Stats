using Framework.FrameworkCore.Attributes.Logic;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.MechanicsPatches;

/// <summary>
/// Uncap the max value of <see cref="VariableAttribute"/>.
/// Gated by the <c>uncapMaxValue</c> configuration switch.
/// </summary>
[HarmonyPatch(typeof(VariableAttribute), "MaxValue", MethodType.Getter)]
internal static class VariableAttribute_MaxValue_UncapMaxValue_Patch
{
    /// <summary>
    /// Skips the vanilla getter and returns <see cref="float.MaxValue"/> when the switch is on,
    /// and lets the vanilla getter run when it is off.
    /// </summary>
    [HarmonyPrefix]
    public static bool Prefix(
        ref float __result)
    {
        if (!StatsFramework.UncapMaxValueEnabled)
        {
            return true;
        }

        __result = float.MaxValue;
        return false;
    }
}
