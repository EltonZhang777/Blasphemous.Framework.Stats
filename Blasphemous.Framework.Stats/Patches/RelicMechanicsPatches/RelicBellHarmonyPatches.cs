using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Tools.Items;
using UnityEngine;

namespace Blasphemous.Framework.Stats.Patches.RelicMechanicsPatches;

/// <summary>
/// Release runtime helpers called from the vanilla bell instruction streams. Timing helpers return
/// the vanilla constants when no plan owns the handle. The intensity helper receives the candidate
/// already computed by the game and only completes it with the active mapping.
/// </summary>
internal static class RelicBellRuntime
{
    internal static float GetDetectionInterval(IncorruptHandBell bell)
    {
        return !ReferenceEquals(bell, null) && PatchSession.Current.TryGetRelicBellPlan(bell, out RelicBellPlan plan)
            ? plan.DetectionInterval
            : RelicBellVanilla.DetectionInterval;
    }

    internal static float GetInitialWarningDelay(IncorruptHandBell bell)
    {
        return !ReferenceEquals(bell, null) && PatchSession.Current.TryGetRelicBellPlan(bell, out RelicBellPlan plan)
            ? plan.InitialWarningDelay
            : RelicBellVanilla.InitialWarningDelay;
    }

    internal static float GetIntensityLevels(IncorruptHandBell bell)
    {
        return !ReferenceEquals(bell, null) && PatchSession.Current.TryGetRelicBellPlan(bell, out RelicBellPlan plan)
            ? plan.IntensityLevels
            : RelicBellVanilla.IntensityLevels;
    }

    internal static int CompleteIntensity(int computedLevel, float normalizedProgress, IncorruptHandBell bell)
    {
        return !ReferenceEquals(bell, null)
            && PatchSession.Current.CompleteRelicBellIntensity(bell, computedLevel, normalizedProgress, out int effectiveLevel)
            ? effectiveLevel
            : computedLevel;
    }
}

/// <summary>
/// Shared IL editing operations for the bell timing and intensity transpilers.
/// </summary>
internal static class RelicBellIl
{
    internal static MethodInfo OwnRuntimeMethod(string name)
    {
        MethodInfo method = typeof(RelicBellRuntime).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
        if (method == null)
            throw new MissingMethodException(typeof(RelicBellRuntime).FullName, name);
        return method;
    }

    internal static List<CodeInstruction> ReplaceFloatConstant(
        IEnumerable<CodeInstruction> instructions,
        float originalValue,
        MethodInfo replacement,
        int expectedCount,
        string owner)
    {
        var result = new List<CodeInstruction>();
        int count = 0;
        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Ldc_R4
                && instruction.operand is float value
                && value == originalValue)
            {
                count++;
                var loadReceiver = new CodeInstruction(OpCodes.Ldarg_0);
                loadReceiver.MoveLabelsFrom(instruction);
                loadReceiver.MoveBlocksFrom(instruction);
                result.Add(loadReceiver);
                result.Add(new CodeInstruction(OpCodes.Call, replacement));
                continue;
            }

            result.Add(instruction);
        }

        if (count != expectedCount)
        {
            throw new InvalidOperationException(
                $"Relic bell IL adapter `{owner}` expected {expectedCount} float constant(s) {originalValue} but found {count}; the game method shape is unsupported");
        }

        return result;
    }

    /// <summary>
    /// Rewrites an intensity instruction stream whose normalized-progress operand has already been
    /// identified by the caller. Keeping this transformation separate lets tests verify the exact
    /// stack shape with a public-data getter instead of reflecting over the game's private members.
    /// </summary>
    internal static List<CodeInstruction> TransformIntensity(
        IEnumerable<CodeInstruction> instructions,
        MethodInfo normalizedProgress,
        MethodInfo levelsReplacement,
        MethodInfo completion,
        string owner)
    {
        List<CodeInstruction> withLevels = ReplaceFloatConstant(
            instructions,
            RelicBellVanilla.IntensityLevels,
            levelsReplacement,
            2,
            owner + " level count");

        var result = new List<CodeInstruction>();
        int ceilCalls = 0;
        foreach (CodeInstruction instruction in withLevels)
        {
            result.Add(instruction);
            if (instruction.opcode == OpCodes.Call
                && instruction.operand is MethodInfo called
                && called.DeclaringType == typeof(Mathf)
                && called.Name == "CeilToInt")
            {
                ceilCalls++;
                result.Add(new CodeInstruction(OpCodes.Ldarg_0));
                result.Add(new CodeInstruction(OpCodes.Call, normalizedProgress));
                result.Add(new CodeInstruction(OpCodes.Ldarg_0));
                result.Add(new CodeInstruction(OpCodes.Call, completion));
            }
        }

        if (ceilCalls != 1)
        {
            throw new InvalidOperationException(
                $"Relic bell IL adapter `{owner}` expected 1 Mathf.CeilToInt call but found {ceilCalls}; the game method shape is unsupported");
        }

        return result;
    }
}

/// <summary>
/// Feeds the resolved detection interval to the vanilla scan timer comparison in OnUpdate.
/// </summary>
[HarmonyPatch(typeof(IncorruptHandBell), "OnUpdate")]
internal static class IncorruptHandBell_OnUpdate_RelicBellDetectionPatch
{
    [HarmonyTranspiler]
    internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return RelicBellIl.ReplaceFloatConstant(
            instructions,
            RelicBellVanilla.DetectionInterval,
            RelicBellIl.OwnRuntimeMethod(nameof(RelicBellRuntime.GetDetectionInterval)),
            1,
            "IncorruptHandBell.OnUpdate detection interval");
    }
}

/// <summary>
/// Feeds the resolved detection interval to the vanilla initial scan seed in OnApplyEffect.
/// </summary>
[HarmonyPatch(typeof(IncorruptHandBell), "OnApplyEffect")]
internal static class IncorruptHandBell_OnApplyEffect_RelicBellDetectionPatch
{
    [HarmonyTranspiler]
    internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return RelicBellIl.ReplaceFloatConstant(
            instructions,
            RelicBellVanilla.DetectionInterval,
            RelicBellIl.OwnRuntimeMethod(nameof(RelicBellRuntime.GetDetectionInterval)),
            1,
            "IncorruptHandBell.OnApplyEffect detection interval seed");
    }
}

/// <summary>
/// Feeds the resolved initial warning delay to the vanilla threshold in UpdateItemLogic while
/// leaving its glow selection, halo fields, and audio calls untouched.
/// </summary>
[HarmonyPatch(typeof(IncorruptHandBell), "UpdateItemLogic")]
internal static class IncorruptHandBell_UpdateItemLogic_RelicBellWarningDelayPatch
{
    [HarmonyTranspiler]
    internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return RelicBellIl.ReplaceFloatConstant(
            instructions,
            RelicBellVanilla.InitialWarningDelay,
            RelicBellIl.OwnRuntimeMethod(nameof(RelicBellRuntime.GetInitialWarningDelay)),
            1,
            "IncorruptHandBell.UpdateItemLogic initial warning delay");
    }
}

/// <summary>
/// Feeds the effective level count into both operands of the real UpdateIntensity arithmetic, then
/// passes the game's CeilToInt result and normalized progress through the optional mapping. The
/// game retains its ceil, audioIntensity store, FMOD parameter call, and glow updates.
/// </summary>
[HarmonyPatch(typeof(IncorruptHandBell), "UpdateIntensity")]
internal static class IncorruptHandBell_UpdateIntensity_RelicBellPatch
{
    [HarmonyTranspiler]
    internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var source = new List<CodeInstruction>(instructions);
        MethodInfo normalizedProgress = null;
        foreach (CodeInstruction instruction in source)
        {
            if (instruction.opcode == OpCodes.Call
                && instruction.operand is MethodInfo called
                && called.DeclaringType == typeof(IncorruptHandBell)
                && called.Name == "get_NormalizedProgress")
            {
                if (normalizedProgress != null)
                    throw new InvalidOperationException("Relic bell IL adapter `IncorruptHandBell.UpdateIntensity` found more than one NormalizedProgress call; the game method shape is unsupported");
                normalizedProgress = called;
            }
        }

        if (normalizedProgress == null)
            throw new InvalidOperationException("Relic bell IL adapter `IncorruptHandBell.UpdateIntensity` did not find the game's NormalizedProgress call; the game method shape is unsupported");

        return RelicBellIl.TransformIntensity(
            source,
            normalizedProgress,
            RelicBellIl.OwnRuntimeMethod(nameof(RelicBellRuntime.GetIntensityLevels)),
            RelicBellIl.OwnRuntimeMethod(nameof(RelicBellRuntime.CompleteIntensity)),
            "IncorruptHandBell.UpdateIntensity");
    }
}
