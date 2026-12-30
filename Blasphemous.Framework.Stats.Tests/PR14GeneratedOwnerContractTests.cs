using Blasphemous.Framework.Stats.Patches.ItemPatches;
using Blasphemous.Framework.Stats.Patches;
using Gameplay.GameControllers.Bosses.CommonAttacks;
using Gameplay.GameControllers.Bosses.Quirce.Attack;
using Gameplay.GameControllers.Enemies.BellGhost;
using Gameplay.GameControllers.Enemies.Projectiles;
using Gameplay.GameControllers.Entities;
using Gameplay.GameControllers.Penitent;
using HarmonyLib;
using System;
using System.Linq;
using System.Reflection;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Metadata-only contract checks for the PR14 generated-projectile adapters and hit scope.
    /// They verify declared native targets and thin prefix/postfix shapes without applying
    /// Harmony, executing a projectile, or claiming in-game behavior; live evidence is PENDING.
    /// </summary>
    public sealed class PR14GeneratedOwnerContractTests
    {
        [Fact]
        public void ReusePrefixTargetsNativeProjectileWeaponReuseWithoutSuppression()
        {
            MethodInfo nativeReuse = typeof(ProjectileWeapon).GetMethod(
                nameof(ProjectileWeapon.OnObjectReuse),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                Type.EmptyTypes,
                null);
            Assert.NotNull(nativeReuse);

            AssertHook(
                typeof(ProjectileWeapon_OnObjectReuse_PR14GeneratedOwner_Patch),
                typeof(HarmonyPrefix),
                typeof(ProjectileWeapon),
                nameof(ProjectileWeapon.OnObjectReuse),
                typeof(void),
                typeof(ProjectileWeapon));
        }

        [Fact]
        public void InitPostfixTargetsNativeVectorSpeedOverloadOnly()
        {
            MethodInfo nativeInit = typeof(StraightProjectile).GetMethod(
                nameof(StraightProjectile.Init),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                new[] { typeof(UnityEngine.Vector3), typeof(float) },
                null);
            Assert.NotNull(nativeInit);

            AssertHook(
                typeof(StraightProjectile_Init_PR14GeneratedOwner_Patch),
                typeof(HarmonyPostfix),
                typeof(StraightProjectile),
                nameof(StraightProjectile.Init),
                typeof(void),
                typeof(StraightProjectile));
        }

        [Fact]
        public void StayPrefixIsTheOnlyShapeAllowedToSuppressTheNativeRepeatedHit()
        {
            MethodInfo[] nativeStay = typeof(ProjectileWeapon)
                .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(method => method.Name == "AttackArea_OnStay")
                .ToArray();
            Assert.NotEmpty(nativeStay);

            AssertHook(
                typeof(ProjectileWeapon_AttackArea_OnStay_PR14GeneratedOwner_Patch),
                typeof(HarmonyPrefix),
                typeof(ProjectileWeapon),
                "AttackArea_OnStay",
                typeof(bool),
                typeof(ProjectileWeapon));
        }

        [Fact]
        public void HitPatchDeclaresBalancedScopePostfixAndFinalizerWithOriginalNativePrefixShape()
        {
            MethodInfo nativeApply = typeof(PenitentCrawlerOrbsEffect).GetMethod(
                "OnApplyEffect",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                Type.EmptyTypes,
                null);
            Assert.NotNull(nativeApply);

            Type patchType = typeof(PenitentCrawlerOrbsEffect_OnApplyEffect_Hit_Patch);
            HarmonyPatch? target = patchType.GetCustomAttribute<HarmonyPatch>(false);
            Assert.NotNull(target);
            Assert.Equal(typeof(PenitentCrawlerOrbsEffect), target!.info.declaringType);

            MethodInfo prefix = Assert.Single(
                patchType.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                    .Where(method => method.GetCustomAttribute<HarmonyPrefix>(false) != null));
            Assert.Equal("OnApplyEffect", prefix.GetCustomAttribute<HarmonyPatch>()!.info.methodName);
            Assert.Equal(typeof(bool), prefix.ReturnType);
            Assert.Equal(
                new[] { typeof(Penitent), typeof(BossStraightProjectileAttack) },
                prefix.GetParameters().Select(parameter => parameter.ParameterType).ToArray());
            Assert.Null(prefix.GetCustomAttribute<HarmonyPostfix>(false));
            Assert.Null(prefix.GetCustomAttribute<HarmonyFinalizer>(false));
            Assert.Null(prefix.GetCustomAttribute<HarmonyTranspiler>(false));

            MethodInfo postfix = Assert.Single(
                patchType.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                    .Where(method => method.GetCustomAttribute<HarmonyPostfix>(false) != null));
            Assert.Equal(typeof(void), postfix.ReturnType);
            Assert.Empty(postfix.GetParameters());

            MethodInfo finalizer = Assert.Single(
                patchType.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                    .Where(method => method.GetCustomAttribute<HarmonyFinalizer>(false) != null));
            Assert.Equal(typeof(void), finalizer.ReturnType);
            Assert.Empty(finalizer.GetParameters());
            Assert.Null(finalizer.GetCustomAttribute<HarmonyTranspiler>(false));
        }

        [Fact]
        public void HitPatchComposesFromTheNativeWeaponHitInsteadOfANoBaselineCreateHit()
        {
            MethodInfo baselineFactory = typeof(PR14OrbHitComposition).GetMethod(
                nameof(PR14OrbHitComposition.CreateEffectiveHit),
                BindingFlags.Static | BindingFlags.NonPublic,
                null,
                new[] { typeof(ProjectileWeapon), typeof(HitPatchData) },
                null)!;
            Assert.NotNull(baselineFactory);
            MethodInfo noBaselineFactory = typeof(HitPatchData).GetMethod(
                nameof(HitPatchData.CreateHit),
                BindingFlags.Instance | BindingFlags.Public,
                null,
                Type.EmptyTypes,
                null)!;
            Assert.NotNull(noBaselineFactory);

            Type patchType = typeof(PenitentCrawlerOrbsEffect_OnApplyEffect_Hit_Patch);
            var patchTypes = new[] { patchType }.Concat(patchType.GetNestedTypes(
                BindingFlags.Public | BindingFlags.NonPublic));
            bool callsBaselineFactory = false;
            bool callsNoBaselineFactory = false;
            foreach (Type type in patchTypes)
            {
                foreach (MethodInfo method in type
                    .GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly |
                                BindingFlags.Public | BindingFlags.NonPublic)
                    .Where(method => method.GetMethodBody() != null))
                {
                    byte[] il = method.GetMethodBody()!.GetILAsByteArray()!;
                    callsBaselineFactory |= Calls(il, baselineFactory);
                    callsNoBaselineFactory |= Calls(il, noBaselineFactory);
                }
            }

            Assert.True(
                callsBaselineFactory,
                "The PR14 hit patch must construct its effective hit from the native weaponHit baseline.");
            Assert.False(
                callsNoBaselineFactory,
                "The PR14 hit patch must not call the no-original HitPatchData.CreateHit().");
        }

        private static bool Calls(byte[] il, MethodInfo target)
        {
            int token = target.MetadataToken;
            for (int index = 0; index + 4 < il.Length; index++)
            {
                if ((il[index] == 0x28 || il[index] == 0x6F)
                    && il[index + 1] == (byte)token
                    && il[index + 2] == (byte)(token >> 8)
                    && il[index + 3] == (byte)(token >> 16)
                    && il[index + 4] == (byte)(token >> 24))
                {
                    return true;
                }
            }
            return false;
        }

        private static void AssertHook(
            Type patchType,
            Type hookAttributeType,
            Type declaringType,
            string methodName,
            Type returnType,
            params Type[] parameterTypes)
        {
            HarmonyPatch? target = patchType.GetCustomAttribute<HarmonyPatch>(false);
            Assert.NotNull(target);
            Assert.Equal(declaringType, target!.info.declaringType);
            Assert.Equal(methodName, target.info.methodName);

            MethodInfo[] hooks = patchType
                .GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                .Where(method => method.GetCustomAttribute(hookAttributeType, false) != null)
                .ToArray();
            MethodInfo hook = Assert.Single(hooks);
            Assert.Equal(returnType, hook.ReturnType);
            Assert.Equal(
                parameterTypes,
                hook.GetParameters().Select(parameter => parameter.ParameterType).ToArray());
            if (hookAttributeType != typeof(HarmonyPrefix))
                Assert.Null(hook.GetCustomAttribute<HarmonyPrefix>(false));
            if (hookAttributeType != typeof(HarmonyPostfix))
                Assert.Null(hook.GetCustomAttribute<HarmonyPostfix>(false));
            if (hookAttributeType != typeof(HarmonyFinalizer))
                Assert.Null(hook.GetCustomAttribute<HarmonyFinalizer>(false));
            Assert.Null(hook.GetCustomAttribute<HarmonyTranspiler>(false));
        }
    }
}
