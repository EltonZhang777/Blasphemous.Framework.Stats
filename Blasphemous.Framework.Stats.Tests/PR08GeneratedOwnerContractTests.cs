using Blasphemous.Framework.Stats.Patches.ItemPatches;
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
    /// Metadata-only contract checks for the third PR08 generated-owner adapter. They do not apply
    /// Harmony, execute native Unity combat, or prove in-game hit behavior; that evidence remains
    /// PENDING in the English verification guide.
    /// </summary>
    public sealed class PR08GeneratedOwnerContractTests
    {
        [Fact]
        public void ShieldAttackPrefixTargetsNativeAttackWithoutSuppressionOrRewrittenDamage()
        {
            Type patchType = typeof(PenitentShield_Attack_PR08GeneratedOwner_Patch);

            HarmonyPatch? target = patchType.GetCustomAttribute<HarmonyPatch>(false);
            Assert.NotNull(target);
            Assert.Equal(typeof(PenitentShield), target!.info.declaringType);
            Assert.Equal(nameof(PenitentShield.Attack), target.info.methodName);

            MethodInfo nativeAttack = typeof(PenitentShield).GetMethod(
                nameof(PenitentShield.Attack),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                new[] { typeof(Hit) },
                null);
            Assert.NotNull(nativeAttack);

            MethodInfo[] prefixes = patchType
                .GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                .Where(method => method.GetCustomAttribute<HarmonyPrefix>(false) != null)
                .ToArray();
            MethodInfo prefix = Assert.Single(prefixes);
            Assert.Equal(typeof(void), prefix.ReturnType);
            Assert.Equal(
                new[] { typeof(PenitentShield) },
                prefix.GetParameters().Select(parameter => parameter.ParameterType).ToArray());
            Assert.Null(prefix.GetCustomAttribute<HarmonyPostfix>(false));
            Assert.Null(prefix.GetCustomAttribute<HarmonyTranspiler>(false));
            Assert.Null(prefix.GetCustomAttribute<HarmonyFinalizer>(false));
        }
    }
}
