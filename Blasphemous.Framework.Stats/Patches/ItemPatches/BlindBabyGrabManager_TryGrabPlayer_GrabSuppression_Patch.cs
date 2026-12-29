using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Framework.Managers;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Routes only the literal <c>IsPrayerEquipped("PR202")</c> operand inside the native
/// <c>BlindBabyGrabManager.TryGrabPlayer</c> grab branch through PR202's published runtime gate.
/// </summary>
/// <remarks>
/// The transpiler rewrites exactly one call: the <c>IsPrayerEquipped(string)</c> call guarded by
/// the immediate <c>ldstr "PR202"</c>. The overlap test, the Penitent invulnerability check,
/// <c>PrayerCast.IsUsingAbility</c>, and every other <c>IsPrayerEquipped</c> call remain native.
/// With no active PR202 override the wrapper returns the native query's result unchanged. No
/// game state is mutated; the published boolean only supplies the PR202 operand of this branch.
/// Vanilla IL shape is pinned by synthetic-IL tests and live branch behavior is pending in-game
/// verification.
/// </remarks>
[HarmonyPatch(typeof(BlindBabyGrabManager), "TryGrabPlayer")]
internal static class BlindBabyGrabManager_TryGrabPlayer_GrabSuppression_Patch
{
    private const string NativePrayerId = "PR202";

    [HarmonyTranspiler]
    internal static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
    {
        List<CodeInstruction> result = new List<CodeInstruction>(instructions);
        MethodInfo nativeCall = AccessTools.Method(
            typeof(InventoryManager),
            "IsPrayerEquipped",
            new[] { typeof(string) });
        MethodInfo gateCall = AccessTools.Method(
            typeof(BlindBabyGrabManager_TryGrabPlayer_GrabSuppression_Patch),
            "IsPR202EquippedForGrab");

        for (int i = 1; i < result.Count; i++)
        {
            CodeInstruction call = result[i];
            if (!IsNativeCall(call, nativeCall))
                continue;
            if (!IsExactLiteral(result[i - 1], NativePrayerId))
                continue;

            call.opcode = OpCodes.Call;
            call.operand = gateCall;
        }

        return result;
    }

    private static bool IsNativeCall(CodeInstruction instruction, MethodInfo nativeCall)
    {
        return (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt)
            && Equals(instruction.operand, nativeCall);
    }

    private static bool IsExactLiteral(CodeInstruction instruction, string literal)
    {
        return instruction.opcode == OpCodes.Ldstr
            && string.Equals(instruction.operand as string, literal, StringComparison.Ordinal);
    }

    private static bool IsPR202EquippedForGrab(InventoryManager inventory, string prayerId)
    {
        bool nativeEquipped = inventory.IsPrayerEquipped(prayerId);
        return PrayerRuntimeStatePort.Instance.ResolvePR202EquippedForGrab(nativeEquipped);
    }
}
