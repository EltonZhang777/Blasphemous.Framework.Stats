using Blasphemous.Framework.Stats.Patches.ItemPatches;
using Framework.Inventory;
using Framework.Managers;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Metadata and synthetic-IL checks for the two thin Prayer gate transpilers. They prove the
    /// adapters target the verified native methods and rewrite only the exact literal-guarded
    /// <c>IsPrayerEquipped(string)</c> call. They do not apply Harmony patches or execute native
    /// Unity methods; live branch evidence remains pending in-game verification.
    /// </summary>
    public sealed class PrayerGateAdapterContractTests
    {
        private const string Pr201 = "PR201";
        private const string Pr202 = "PR202";

        [Fact]
        public void ProductionGateAdaptersAreTranspilersOnTheVerifiedNativeMethods()
        {
            Type pr202Patch = typeof(BlindBabyGrabManager_TryGrabPlayer_GrabSuppression_Patch);
            HarmonyPatch? pr202Target = pr202Patch.GetCustomAttribute<HarmonyPatch>(false);
            Assert.NotNull(pr202Target);
            Assert.Equal(typeof(BlindBabyGrabManager), pr202Target!.info.declaringType);
            Assert.Equal("TryGrabPlayer", pr202Target.info.methodName);
            MethodInfo pr202Transpiler = SingleMarked<HarmonyTranspiler>(pr202Patch);
            Assert.Equal(typeof(IEnumerable<CodeInstruction>), pr202Transpiler.ReturnType);
            Assert.Equal(
                new[] { typeof(IEnumerable<CodeInstruction>) },
                pr202Transpiler.GetParameters().Select(parameter => parameter.ParameterType).ToArray());
            Assert.Null(pr202Patch.GetCustomAttribute<HarmonyPrefix>(false));
            Assert.Null(pr202Patch.GetCustomAttribute<HarmonyPostfix>(false));

            Type pr201Patch = typeof(PrayerMiriam_OnUpdate_UnequipPortalDisposal_Patch);
            HarmonyPatch? pr201Target = pr201Patch.GetCustomAttribute<HarmonyPatch>(false);
            Assert.NotNull(pr201Target);
            Assert.Equal(typeof(PrayerMiriam), pr201Target!.info.declaringType);
            Assert.Equal("OnUpdate", pr201Target.info.methodName);
            MethodInfo pr201Transpiler = SingleMarked<HarmonyTranspiler>(pr201Patch);
            Assert.Equal(typeof(IEnumerable<CodeInstruction>), pr201Transpiler.ReturnType);
            Assert.Equal(
                new[] { typeof(IEnumerable<CodeInstruction>) },
                pr201Transpiler.GetParameters().Select(parameter => parameter.ParameterType).ToArray());
            Assert.Null(pr201Patch.GetCustomAttribute<HarmonyPrefix>(false));
            Assert.Null(pr201Patch.GetCustomAttribute<HarmonyPostfix>(false));
        }

        [Fact]
        public void PR202TranspilerRewritesOnlyTheLiteralPR202StringOverloadCall()
        {
            MethodInfo stringOverload = StringOverload();
            MethodInfo prayerOverload = PrayerOverload();
            var unrelated201Load = new CodeInstruction(OpCodes.Ldstr, Pr201);
            var unrelated201Call = new CodeInstruction(OpCodes.Callvirt, stringOverload);
            var dynamicLoad = new CodeInstruction(OpCodes.Ldloc_0);
            var dynamicCall = new CodeInstruction(OpCodes.Callvirt, stringOverload);
            var targetLoad = new CodeInstruction(OpCodes.Ldstr, Pr202);
            var targetCall = new CodeInstruction(OpCodes.Callvirt, stringOverload);
            var otherOverloadCall = new CodeInstruction(OpCodes.Callvirt, prayerOverload);
            var instructions = new List<CodeInstruction>
            {
                new CodeInstruction(OpCodes.Ldarg_0),
                unrelated201Load,
                unrelated201Call,
                new CodeInstruction(OpCodes.Ldarg_1),
                dynamicLoad,
                dynamicCall,
                new CodeInstruction(OpCodes.Ldarg_0),
                targetLoad,
                targetCall,
                new CodeInstruction(OpCodes.Ldarg_2),
                otherOverloadCall,
                new CodeInstruction(OpCodes.Ret),
            };
            int targetIndex = instructions.IndexOf(targetCall);

            List<CodeInstruction> result =
                BlindBabyGrabManager_TryGrabPlayer_GrabSuppression_Patch.Transpile(instructions).ToList();

            Assert.Equal(instructions.Count, result.Count);
            for (int i = 0; i < result.Count; i++)
                Assert.Same(instructions[i], result[i]);
            Assert.Equal(OpCodes.Call, result[targetIndex].opcode);
            Assert.Equal(
                typeof(BlindBabyGrabManager_TryGrabPlayer_GrabSuppression_Patch)
                    .GetMethod("IsPR202EquippedForGrab", BindingFlags.NonPublic | BindingFlags.Static),
                result[targetIndex].operand);
            Assert.Equal(OpCodes.Callvirt, result[2].opcode);
            Assert.Equal(stringOverload, result[2].operand);
            Assert.Equal(OpCodes.Callvirt, result[5].opcode);
            Assert.Equal(stringOverload, result[5].operand);
            Assert.Equal(OpCodes.Callvirt, result[10].opcode);
            Assert.Equal(prayerOverload, result[10].operand);
        }

        [Fact]
        public void PR201TranspilerRewritesOnlyTheLiteralPR201StringOverloadCall()
        {
            MethodInfo stringOverload = StringOverload();
            MethodInfo prayerOverload = PrayerOverload();
            var unrelated202Load = new CodeInstruction(OpCodes.Ldstr, Pr202);
            var unrelated202Call = new CodeInstruction(OpCodes.Callvirt, stringOverload);
            var dynamicLoad = new CodeInstruction(OpCodes.Ldloc_0);
            var dynamicCall = new CodeInstruction(OpCodes.Callvirt, stringOverload);
            var targetLoad = new CodeInstruction(OpCodes.Ldstr, Pr201);
            var targetCall = new CodeInstruction(OpCodes.Callvirt, stringOverload);
            var otherOverloadCall = new CodeInstruction(OpCodes.Callvirt, prayerOverload);
            var instructions = new List<CodeInstruction>
            {
                new CodeInstruction(OpCodes.Ldarg_0),
                unrelated202Load,
                unrelated202Call,
                new CodeInstruction(OpCodes.Ldarg_1),
                dynamicLoad,
                dynamicCall,
                new CodeInstruction(OpCodes.Ldarg_0),
                targetLoad,
                targetCall,
                new CodeInstruction(OpCodes.Ldarg_2),
                otherOverloadCall,
                new CodeInstruction(OpCodes.Ret),
            };
            int targetIndex = instructions.IndexOf(targetCall);

            List<CodeInstruction> result =
                PrayerMiriam_OnUpdate_UnequipPortalDisposal_Patch.Transpile(instructions).ToList();

            Assert.Equal(instructions.Count, result.Count);
            for (int i = 0; i < result.Count; i++)
                Assert.Same(instructions[i], result[i]);
            Assert.Equal(OpCodes.Call, result[targetIndex].opcode);
            Assert.Equal(
                typeof(PrayerMiriam_OnUpdate_UnequipPortalDisposal_Patch)
                    .GetMethod("IsPR201EquippedForUnequipDisposal", BindingFlags.NonPublic | BindingFlags.Static),
                result[targetIndex].operand);
            Assert.Equal(OpCodes.Callvirt, result[2].opcode);
            Assert.Equal(stringOverload, result[2].operand);
            Assert.Equal(OpCodes.Callvirt, result[5].opcode);
            Assert.Equal(stringOverload, result[5].operand);
            Assert.Equal(OpCodes.Callvirt, result[10].opcode);
            Assert.Equal(prayerOverload, result[10].operand);
        }

        [Fact]
        public void TranspilersLeaveAStringCallWithoutTheExactLiteralUntouched()
        {
            MethodInfo stringOverload = StringOverload();
            var dynamicCall = new CodeInstruction(OpCodes.Callvirt, stringOverload);
            var otherLiteralCall = new CodeInstruction(OpCodes.Call, stringOverload);
            var instructions = new List<CodeInstruction>
            {
                new CodeInstruction(OpCodes.Ldloc_0),
                dynamicCall,
                new CodeInstruction(OpCodes.Ldstr, "PR07"),
                otherLiteralCall,
                new CodeInstruction(OpCodes.Ret),
            };

            List<CodeInstruction> pr202Result =
                BlindBabyGrabManager_TryGrabPlayer_GrabSuppression_Patch.Transpile(instructions).ToList();
            List<CodeInstruction> pr201Result =
                PrayerMiriam_OnUpdate_UnequipPortalDisposal_Patch.Transpile(instructions).ToList();

            Assert.Equal(instructions.Count, pr202Result.Count);
            Assert.Equal(instructions.Count, pr201Result.Count);
            for (int i = 0; i < instructions.Count; i++)
            {
                Assert.Same(instructions[i], pr202Result[i]);
                Assert.Same(instructions[i], pr201Result[i]);
            }
            Assert.Equal(OpCodes.Callvirt, pr202Result[1].opcode);
            Assert.Equal(stringOverload, pr202Result[1].operand);
            Assert.Equal(OpCodes.Callvirt, pr201Result[1].opcode);
            Assert.Equal(stringOverload, pr201Result[1].operand);
            Assert.Equal(OpCodes.Call, pr202Result[3].opcode);
            Assert.Equal(stringOverload, pr202Result[3].operand);
            Assert.Equal(OpCodes.Call, pr201Result[3].opcode);
            Assert.Equal(stringOverload, pr201Result[3].operand);
        }

        private static MethodInfo StringOverload()
        {
            return typeof(InventoryManager).GetMethod(
                "IsPrayerEquipped",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                new[] { typeof(string) },
                null)!;
        }

        private static MethodInfo PrayerOverload()
        {
            return typeof(InventoryManager).GetMethod(
                "IsPrayerEquipped",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                new[] { typeof(Prayer) },
                null)!;
        }

        private static MethodInfo SingleMarked<TAttribute>(Type type)
            where TAttribute : Attribute
        {
            return Assert.Single(type
                .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(method => method.GetCustomAttribute<TAttribute>(false) != null));
        }
    }
}
