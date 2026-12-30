using Blasphemous.Framework.Stats.Patches.ItemPatches;
using Gameplay.GameControllers.AlliedCherub.AI;
using Gameplay.GameControllers.Effects.Player.Protection;
using Gameplay.GameControllers.Entities;
using HarmonyLib;
using System;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Metadata-only contract checks for the PR05 generated-owner adapters. They verify the
    /// declared native Update, Attack and private CalculateDamageStrength targets and the thin
    /// prefix shapes, without applying Harmony, mutating global PrayerStrengthMultiplier or proving
    /// in-game cherub behavior. That scoped evidence remains PENDING in the English verification
    /// guide.
    /// </summary>
    public sealed class PR05GeneratedOwnerContractTests
    {
        [Fact]
        public void SystemUpdatePrefixTargetsNativeUpdateWithoutSuppression()
        {
            MethodInfo nativeUpdate = typeof(AlliedCherubSystem).GetMethod(
                "Update",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                Type.EmptyTypes,
                null);
            Assert.NotNull(nativeUpdate);

            AssertPrefix(
                typeof(AlliedCherubSystem_Update_PR05GeneratedOwner_Patch),
                typeof(AlliedCherubSystem),
                "Update",
                typeof(void),
                typeof(AlliedCherubSystem));
        }

        [Fact]
        public void AttackPrefixTargetsNativeAttackWithoutSuppressionOrRewrittenDamage()
        {
            MethodInfo nativeAttack = typeof(AlliedCherubBehaviour).GetMethod(
                nameof(AlliedCherubBehaviour.Attack),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                new[] { typeof(Entity) },
                null);
            Assert.NotNull(nativeAttack);

            AssertPrefix(
                typeof(AlliedCherubBehaviour_Attack_PR05GeneratedOwner_Patch),
                typeof(AlliedCherubBehaviour),
                nameof(AlliedCherubBehaviour.Attack),
                typeof(void),
                typeof(AlliedCherubBehaviour));
        }

        [Fact]
        public void CalculateDamageStrengthPrefixIsScopedToTheFormulaResultOnly()
        {
            MethodInfo nativeCalculate = typeof(AlliedCherubBehaviour).GetMethod(
                "CalculateDamageStrength",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                new[] { typeof(float) },
                null);
            Assert.NotNull(nativeCalculate);
            Assert.Equal(typeof(float), nativeCalculate!.ReturnType);

            AssertPrefix(
                typeof(AlliedCherubBehaviour_CalculateDamageStrength_PR05GeneratedOwner_Patch),
                typeof(AlliedCherubBehaviour),
                "CalculateDamageStrength",
                typeof(bool),
                typeof(AlliedCherubBehaviour),
                typeof(float),
                typeof(float).MakeByRefType());
        }

        private static void AssertPrefix(
            Type patchType,
            Type declaringType,
            string methodName,
            Type returnType,
            params Type[] parameterTypes)
        {
            HarmonyPatch? target = patchType.GetCustomAttribute<HarmonyPatch>(false);
            Assert.NotNull(target);
            Assert.Equal(declaringType, target!.info.declaringType);
            Assert.Equal(methodName, target.info.methodName);

            MethodInfo[] prefixes = patchType
                .GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                .Where(method => method.GetCustomAttribute<HarmonyPrefix>(false) != null)
                .ToArray();
            MethodInfo prefix = Assert.Single(prefixes);
            Assert.Equal(returnType, prefix.ReturnType);
            Assert.Equal(
                parameterTypes,
                prefix.GetParameters().Select(parameter => parameter.ParameterType).ToArray());
            Assert.Null(prefix.GetCustomAttribute<HarmonyPostfix>(false));
            Assert.Null(prefix.GetCustomAttribute<HarmonyTranspiler>(false));
            Assert.Null(prefix.GetCustomAttribute<HarmonyFinalizer>(false));
        }
    }
}
