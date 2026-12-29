using Blasphemous.Framework.Stats.ItemExtensions;
using Blasphemous.Framework.Stats.Patches.ItemPatches;
using Blasphemous.ModdingAPI;
using Framework.Inventory;
using Framework.Managers;
using HarmonyLib;
using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Metadata-only checks of the supported observation wiring. These tests do not apply Harmony
    /// patches, detour game methods or instantiate Items/Unity components; the actual game-hook
    /// feasibility evidence remains the static source/contract inspection reported with the change.
    /// </summary>
    public sealed class VanillaItemEffectDeliveryContractTests
    {
        [Fact]
        public void InventoryCreationPatchTargetsTheVerifiedPrivateMethodAndOrdersMountBeforeItemsPostfix()
        {
            Type patchType = typeof(InventoryManager_InitializeObjects_VanillaItemEffects_Patch);
            var target = patchType.GetCustomAttribute<HarmonyPatch>(false);
            Assert.NotNull(target);
            Assert.Equal(typeof(InventoryManager), target.info.declaringType);
            Assert.Equal("InitializeObjects", target.info.methodName);

            MethodInfo prefix = SingleMarked<HarmonyPrefix>(patchType);
            Assert.Equal(typeof(void), prefix.ReturnType);
            Assert.Equal(Type.EmptyTypes, prefix.GetParameters().Select(parameter => parameter.ParameterType).ToArray());

            MethodInfo postfix = SingleMarked<HarmonyPostfix>(patchType);
            Assert.Equal(typeof(void), postfix.ReturnType);
            Assert.Equal(Type.EmptyTypes, postfix.GetParameters().Select(parameter => parameter.ParameterType).ToArray());
            var priority = postfix.GetCustomAttribute<HarmonyPriority>(false);
            Assert.NotNull(priority);
            Assert.Equal(Priority.High, priority.info.priority);
            Assert.True(Priority.High > Priority.Normal);

            MethodInfo finalizer = SingleMarked<HarmonyFinalizer>(patchType);
            Assert.Equal(typeof(Exception), finalizer.ReturnType);
            Assert.Equal(new[] { typeof(Exception) }, finalizer.GetParameters().Select(parameter => parameter.ParameterType).ToArray());
        }

        [Fact]
        public void CreationOnlyAddPatchTargetsTheExactVanillaRelayAndIsAPrefix()
        {
            Type patchType = typeof(BaseInventoryObject_Add_VanillaItemEffects_Patch);
            var target = patchType.GetCustomAttribute<HarmonyPatch>(false);
            Assert.NotNull(target);
            Assert.Equal(typeof(BaseInventoryObject), target.info.declaringType);
            Assert.Equal(nameof(BaseInventoryObject.Add), target.info.methodName);
            Assert.NotNull(typeof(BaseInventoryObject).GetMethod(nameof(BaseInventoryObject.Add), Type.EmptyTypes).GetMethodBody());

            MethodInfo prefix = SingleMarked<HarmonyPrefix>(patchType);
            Assert.Equal(typeof(void), prefix.ReturnType);
            Assert.Equal(new[] { typeof(BaseInventoryObject) }, prefix.GetParameters().Select(parameter => parameter.ParameterType).ToArray());
            Assert.Null(prefix.GetCustomAttribute<HarmonyPostfix>(false));
        }

        [Fact]
        public void PublicRegistrationSurfaceIsOnlyTheExactVoidGenericExtension()
        {
            MethodInfo[] methods = typeof(VanillaItemEffectExtensions)
                .GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
            MethodInfo method = Assert.Single(methods);
            Assert.Equal(nameof(VanillaItemEffectExtensions.RegisterVanillaItemEffect), method.Name);
            Assert.True(method.IsGenericMethodDefinition);
            Assert.Equal(new[] { typeof(ModServiceProvider), typeof(string), typeof(Func<>) }, method.GetParameters().Select(parameter =>
            {
                Type type = parameter.ParameterType;
                return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Func<>) ? typeof(Func<>) : type;
            }).ToArray());
            Assert.Equal(new[] { "provider", "itemId", "factory" }, method.GetParameters().Select(parameter => parameter.Name).ToArray());
            Assert.NotNull(method.GetCustomAttribute<ExtensionAttribute>(false));
            Assert.Equal(typeof(void), method.ReturnType);
            Assert.Empty(method.GetGenericArguments()[0].GetGenericParameterConstraints());
        }

        [Fact]
        public void StatsStartupConstructorCapturesTheMainThreadForVanillaEffectRegistration()
        {
            ConstructorInfo constructor = typeof(Blasphemous.Framework.Stats.StatsFramework).GetConstructor(
                BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                Type.EmptyTypes,
                null);
            Assert.NotNull(constructor);
            MethodInfo capture = typeof(VanillaItemEffectMainThread).GetMethod(
                nameof(VanillaItemEffectMainThread.CaptureCurrentThread),
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.NotNull(capture);
            byte[] il = constructor!.GetMethodBody()!.GetILAsByteArray()!;
            int token = capture!.MetadataToken;

            bool callsCapture = false;
            for (int index = 0; index + 4 < il.Length; index++)
            {
                if (il[index] == 0x28
                    && il[index + 1] == (byte)token
                    && il[index + 2] == (byte)(token >> 8)
                    && il[index + 3] == (byte)(token >> 16)
                    && il[index + 4] == (byte)(token >> 24))
                {
                    callsCapture = true;
                    break;
                }
            }

            Assert.True(callsCapture, "The Stats startup constructor must call VanillaItemEffectMainThread.CaptureCurrentThread.");
        }

        private static MethodInfo SingleMarked<TAttribute>(Type declaringType)
            where TAttribute : Attribute
        {
            MethodInfo[] marked = declaringType
                .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(method => method.GetCustomAttribute<TAttribute>(false) != null)
                .ToArray();
            return Assert.Single(marked);
        }
    }
}
