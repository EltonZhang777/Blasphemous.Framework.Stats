using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Framework.Inventory;
using Framework.Managers;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Routes only the literal <c>IsPrayerEquipped("PR201")</c> operand inside
/// <c>PrayerMiriam.OnUpdate</c>'s unequip-time portal-disposal check through PR201's published
/// runtime gate.
/// </summary>
/// <remarks>
/// The transpiler rewrites exactly one call: the <c>IsPrayerEquipped(string)</c> call guarded by
/// the immediate <c>ldstr "PR201"</c>. <c>PrayerMiriam.OnRemoveEffect</c> and its unconditional
/// normal effect-removal disposal are never patched, and native portal lifetime and vanish rules
/// remain untouched. With no active PR201 override the wrapper returns the native query's result
/// unchanged. No game state is mutated; the published boolean only supplies the PR201 operand of
/// this check. Vanilla IL shape is pinned by synthetic-IL tests and live branch behavior is
/// pending in-game verification.
/// </remarks>
[HarmonyPatch(typeof(PrayerMiriam), "OnUpdate")]
internal static class PrayerMiriam_OnUpdate_UnequipPortalDisposal_Patch
{
    private const string NativePrayerId = "PR201";

    [HarmonyTranspiler]
    internal static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
    {
        List<CodeInstruction> result = new List<CodeInstruction>(instructions);
        MethodInfo nativeCall = AccessTools.Method(
            typeof(InventoryManager),
            "IsPrayerEquipped",
            new[] { typeof(string) });
        MethodInfo gateCall = AccessTools.Method(
            typeof(PrayerMiriam_OnUpdate_UnequipPortalDisposal_Patch),
            "IsPR201EquippedForUnequipDisposal");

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

    private static bool IsPR201EquippedForUnequipDisposal(InventoryManager inventory, string prayerId)
    {
        bool nativeEquipped = inventory.IsPrayerEquipped(prayerId);
        return PrayerRuntimeStatePort.Instance.ResolvePR201EquippedForUnequipCheck(nativeEquipped);
    }
}
