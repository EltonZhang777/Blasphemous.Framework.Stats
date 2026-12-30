using Blasphemous.Framework.Stats.Patches.ItemPatches;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Framework.Inventory;
using Gameplay.GameControllers.Entities.MiriamPortal;
using Gameplay.GameControllers.Entities.MiriamPortal.AI;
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
    /// Pins PR201's Harmony targets and its sole literal rewrite with synthetic IL. These checks
    /// do not patch or invoke Unity methods; live placement, hit and area timing stay pending.
    /// </summary>
    public sealed class PR201GeneratedPortalAdapterContractTests
    {
        [Fact]
        public void ProductionAdaptersTargetTheVerifiedNativeReadSitesOnly()
        {
            Type placement = typeof(PrayerMiriam_CalculateTargetPosition_PR201Placement_Patch);
            AssertTarget(placement, typeof(PrayerMiriam), "CalculateTargetPosition");
            Assert.NotNull(GetSingle<HarmonyPrefix>(placement));
            Assert.NotNull(GetSingle<HarmonyFinalizer>(placement));
            Assert.Null(placement.GetCustomAttribute<HarmonyTranspiler>(false));
            Assert.Null(placement.GetCustomAttribute<HarmonyPostfix>(false));

            Type hit = typeof(MiriamPortalPrayerAttack_CreateHit_PR201GeneratedOwner_Patch);
            AssertTarget(hit, typeof(MiriamPortalPrayerAttack), nameof(MiriamPortalPrayerAttack.CreateHit));
            Assert.NotNull(GetSingle<HarmonyPrefix>(hit));
            Assert.NotNull(GetSingle<HarmonyTranspiler>(hit));
            Assert.Null(hit.GetCustomAttribute<HarmonyFinalizer>(false));
            Assert.Null(hit.GetCustomAttribute<HarmonyPostfix>(false));

            Type area = typeof(MiriamPortalPrayerBehaviour_CheckAndSpawnLandingVfx_PR201GeneratedOwner_Patch);
            AssertTarget(
                area,
                typeof(MiriamPortalPrayerBehaviour),
                nameof(MiriamPortalPrayerBehaviour.CheckAndSpawnLandingVfx));
            Assert.NotNull(GetSingle<HarmonyPrefix>(area));
            Assert.Null(area.GetCustomAttribute<HarmonyTranspiler>(false));
            Assert.Null(area.GetCustomAttribute<HarmonyFinalizer>(false));
            Assert.Null(area.GetCustomAttribute<HarmonyPostfix>(false));
        }

        [Fact]
        public void HitTranspilerReplacesOnlyTheNativeHalfLiteralWithThePrayerOwnedResolver()
        {
            MethodInfo helper = typeof(MiriamPortalPrayerAttack_CreateHit_PR201GeneratedOwner_Patch)
                .GetMethod("ResolvePR201PortalDamageFactor", BindingFlags.NonPublic | BindingFlags.Static)!;
            var nativeHalf = new CodeInstruction(OpCodes.Ldc_R4, 0.5f);
            var otherFactor = new CodeInstruction(OpCodes.Ldc_R4, 0.2f);
            var otherHalf = new CodeInstruction(OpCodes.Ldc_R8, 0.5d);
            var integer = new CodeInstruction(OpCodes.Ldc_I4_1, null);
            var instructions = new List<CodeInstruction>
            {
                new CodeInstruction(OpCodes.Ldarg_0),
                nativeHalf,
                otherFactor,
                otherHalf,
                integer,
                new CodeInstruction(OpCodes.Mul),
                new CodeInstruction(OpCodes.Ret),
            };

            List<CodeInstruction> result =
                MiriamPortalPrayerAttack_CreateHit_PR201GeneratedOwner_Patch
                    .Transpile(instructions)
                    .ToList();

            Assert.Equal(instructions.Count, result.Count);
            for (int i = 0; i < instructions.Count; i++)
                Assert.Same(instructions[i], result[i]);
            Assert.Equal(OpCodes.Call, result[1].opcode);
            Assert.Equal(helper, result[1].operand);
            Assert.False(helper.IsPublic);
            Assert.Equal(typeof(float), helper.ReturnType);
            Assert.Empty(helper.GetParameters());
            Assert.Equal(OpCodes.Ldc_R4, result[2].opcode);
            Assert.Equal(0.2f, result[2].operand);
            Assert.Equal(OpCodes.Ldc_R8, result[3].opcode);
            Assert.Equal(0.5d, result[3].operand);
            Assert.Equal(OpCodes.Ldc_I4_1, result[4].opcode);
            Assert.Equal(OpCodes.Mul, result[5].opcode);
            Assert.Equal(OpCodes.Ret, result[6].opcode);
        }

        [Fact]
        public void PlacementHooksNeverSkipTheNativeCalculationAndRestoreOnBothExits()
        {
            Type patch = typeof(PrayerMiriam_CalculateTargetPosition_PR201Placement_Patch);
            MethodInfo prefix = GetSingle<HarmonyPrefix>(patch)!;
            MethodInfo finalizer = GetSingle<HarmonyFinalizer>(patch)!;

            Assert.Equal(typeof(void), prefix.ReturnType);
            Assert.Equal(typeof(Exception), finalizer.ReturnType);
            Assert.Contains(prefix.GetParameters(), p => p.Name == "__instance"
                && p.ParameterType == typeof(PrayerMiriam));
            Assert.Contains(prefix.GetParameters(), p => p.Name == "__state"
                && p.ParameterType == typeof(bool).MakeByRefType());

            var noFailure = new InvalidOperationException("native failure");
            object returned = finalizer.Invoke(
                null,
                new object[] { false, noFailure });
            Assert.Same(noFailure, returned);
        }

        [Fact]
        public void PR201NumericValidationIsFiniteSignedForOffsetsAndNonNegativeForNativeInputs()
        {
            foreach (float valid in new[] { -100f, -0f, 0f, 12.5f, float.MaxValue })
            {
                Assert.True(PrayerRuntimeGates.IsValidPR201Offset(valid));
            }
            foreach (float valid in new[] { -0f, 0f, 12.5f, float.MaxValue })
            {
                Assert.True(PrayerRuntimeGates.IsValidPR201PortalInput(valid));
            }
            foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                Assert.False(PrayerRuntimeGates.IsValidPR201Offset(invalid));
                Assert.False(PrayerRuntimeGates.IsValidPR201PortalInput(invalid));
                Assert.False(PrayerRuntimeGates.IsValidPR201Offset(-invalid));
                Assert.False(PrayerRuntimeGates.IsValidPR201PortalInput(-invalid));
            }
            Assert.False(PrayerRuntimeGates.IsValidPR201PortalInput(-0.0001f));
            Assert.True(PrayerRuntimeGates.IsValidPR201AreaCount(0));
            Assert.True(PrayerRuntimeGates.IsValidPR201AreaCount(int.MaxValue));
            Assert.False(PrayerRuntimeGates.IsValidPR201AreaCount(-1));
        }

        [Fact]
        public void RawStrengthAndFactorDriveTheNativeEquivalentHitWithSharedPenitentMultiplierAsInput()
        {
            const float nativeFactor = 0.5f;
            Assert.Equal(nativeFactor, PrayerRuntimeGates.PR201NativeDamageFactor);
            Assert.Equal(nativeFactor, PrayerRuntimeGates.ResolvePR201PortalDamageFactor(null));
            Assert.Equal(1.25f, PrayerRuntimeGates.ResolvePR201PortalDamageFactor(1.25f));

            // The shared Penitent DamageMultiplier.Final is an input, never a framework write.
            float vanilla = PrayerRuntimeGates.ComputePR201PortalHitDamage(200f, 1.5f, nativeFactor);
            float strengthOnly = PrayerRuntimeGates.ComputePR201PortalHitDamage(320f, 1.5f, nativeFactor);
            float factorOnly = PrayerRuntimeGates.ComputePR201PortalHitDamage(200f, 1.5f, 0.75f);
            float sharedScaled = PrayerRuntimeGates.ComputePR201PortalHitDamage(320f, 2f, 0.75f);

            Assert.Equal(150f, vanilla, 4);
            Assert.Equal(240f, strengthOnly, 4);
            Assert.Equal(225f, factorOnly, 4);
            Assert.Equal(480f, sharedScaled, 4);
        }

        [Fact]
        public void PR201TypedSectionHasNoNativeDamageTypeOrTargetSelectionMember()
        {
            string[] fields = typeof(PR201PrayerRuntimeTuning)
                .GetFields(BindingFlags.Public | BindingFlags.Instance)
                .Select(field => field.Name)
                .ToArray();

            Assert.DoesNotContain(fields, name => name.IndexOf("damageType", StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.DoesNotContain(fields, name => name.IndexOf("target", StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.DoesNotContain(fields, name => name.IndexOf("element", StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.DoesNotContain(fields, name => name.IndexOf("stunt", StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.DoesNotContain(fields, name => name.IndexOf("multiplier", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static void AssertTarget(Type patch, Type nativeType, string methodName)
        {
            HarmonyPatch? attribute = patch.GetCustomAttribute<HarmonyPatch>(false);
            Assert.NotNull(attribute);
            Assert.Equal(nativeType, attribute!.info.declaringType);
            Assert.Equal(methodName, attribute.info.methodName);
        }

        private static MethodInfo? GetSingle<TAttribute>(Type patch)
            where TAttribute : Attribute
        {
            return patch.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                .SingleOrDefault(method => method.GetCustomAttribute<TAttribute>(false) != null);
        }
    }
}
