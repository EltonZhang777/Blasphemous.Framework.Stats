using Blasphemous.Framework.Items;
using Blasphemous.Framework.Stats.ItemExtensions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Exercises the optional integration at its availability and author-factory gate.
    /// The available case uses the pinned package; the other cases use reflection metadata only.
    /// None of these tests constructs an Items host or runs a Unity lifecycle.
    /// </summary>
    public sealed class ItemExtensionBoundaryTests
    {
        public static IEnumerable<object[]> IncompatibleContractCases()
        {
            yield return new object[] { FakeItemsContractFault.MissingEffectBase, "ModItemEffect is missing" };
            yield return new object[] { FakeItemsContractFault.MissingEquipTrigger, "ModItemEffectOnEquip is missing" };
            yield return new object[] { FakeItemsContractFault.MissingHost, "ModItemEffectSystem is missing" };
            yield return new object[] { FakeItemsContractFault.PublicHost, "ModItemEffectSystem must be an internal" };
            yield return new object[] { FakeItemsContractFault.AbstractHost, "ModItemEffectSystem must be an internal, concrete" };
            yield return new object[] { FakeItemsContractFault.HostWithWrongBase, "Framework.Inventory.ObjectEffect" };
            yield return new object[] { FakeItemsContractFault.HostWithoutPublicConstructor, "public parameterless constructor" };
            yield return new object[] { FakeItemsContractFault.MissingSetEffect, "ModItemEffectSystem.SetEffect" };
            yield return new object[] { FakeItemsContractFault.PrivateSetEffect, "ModItemEffectSystem.SetEffect" };
            yield return new object[] { FakeItemsContractFault.SetEffectWithWrongReturnType, "ModItemEffectSystem.SetEffect" };
            yield return new object[] { FakeItemsContractFault.SetEffectWithWrongParameter, "ModItemEffectSystem.SetEffect" };
            yield return new object[] { FakeItemsContractFault.MissingAbilityName, "ModItemEffectOnAbility.AbilityName" };
            yield return new object[] { FakeItemsContractFault.PublicAbilityName, "ModItemEffectOnAbility.AbilityName" };
            yield return new object[] { FakeItemsContractFault.WritableAbilityName, "ModItemEffectOnAbility.AbilityName" };
            yield return new object[] { FakeItemsContractFault.AbilityNameWithWrongReturnType, "ModItemEffectOnAbility.AbilityName" };
            yield return new object[] { FakeItemsContractFault.ConcreteAbilityName, "ModItemEffectOnAbility.AbilityName" };
            yield return new object[] { FakeItemsContractFault.MissingAbilityEffectTime, "ModItemEffectOnAbility.EffectTime" };
            yield return new object[] { FakeItemsContractFault.AbilityEffectTimeWithWrongReturnType, "ModItemEffectOnAbility.EffectTime" };
            yield return new object[] { FakeItemsContractFault.MissingPrayerEffectTime, "ModItemEffectOnPrayerUse.EffectTime" };
            yield return new object[] { FakeItemsContractFault.PrayerEffectTimeWithWrongReturnType, "ModItemEffectOnPrayerUse.EffectTime" };
            yield return new object[] { FakeItemsContractFault.MissingUsePrayerDurationModifier, "ModItemEffectOnPrayerUse.UsePrayerDurationModifier" };
            yield return new object[] { FakeItemsContractFault.UsePrayerDurationModifierWithWrongReturnType, "ModItemEffectOnPrayerUse.UsePrayerDurationModifier" };
            yield return new object[] { FakeItemsContractFault.MissingActivateOnce, "ModItemEffectOnAcquire.ActivateOnce" };
            yield return new object[] { FakeItemsContractFault.ActivateOnceWithWrongReturnType, "ModItemEffectOnAcquire.ActivateOnce" };
        }

        public static IEnumerable<object[]> IncompatibleIdentityCases()
        {
            yield return new object[] { "ItemFramework", "0.1.0.0", string.Empty, "0.1.0.0" };
            yield return new object[] { "NotItemFramework", "0.2.0.0", string.Empty, "NotItemFramework" };
            yield return new object[] { "ItemFramework", "0.2.0.0", "fr-FR", "fr-FR" };
        }

        [Fact]
        public void TheInstalledCompatibleContractBindsTheStronglyTypedAdapterAndAllowsFactoryUse()
        {
            var diagnostics = new List<string>();
            var boundary = new ItemExtensionBoundary(diagnostics.Add);

            ItemExtensionAvailability availability = boundary.Availability;

            Assert.True(availability.IsAvailable);
            Assert.Null(availability.Diagnostic);
            Assert.True(boundary.IsAvailable);
            Assert.Empty(diagnostics);

            IItemExtensionAdapter adapter = boundary.Adapter
                ?? throw new InvalidOperationException("A compatible Items contract did not bind its production adapter.");
            Assert.IsType<ItemsExtensionAdapter>(adapter);
            Assert.Same(typeof(ModItemEffect), adapter.EffectBaseType);
            Assert.Equal(
                new[]
                {
                    typeof(ModItemEffectOnEquip),
                    typeof(ModItemEffectOnAbility),
                    typeof(ModItemEffectOnPrayerUse),
                    typeof(ModItemEffectOnAcquire),
                },
                adapter.TriggerBaseTypes);
            Assert.Equal(typeof(ModItemEffect).Assembly, adapter.EffectBaseType.Assembly);

            int factoryCalls = 0;
            var expectedEffect = new DummyAuthorEffect();
            bool created = boundary.TryCreateAuthorEffect(
                () =>
                {
                    factoryCalls++;
                    return expectedEffect;
                },
                out DummyAuthorEffect? effect);

            Assert.True(created);
            Assert.Equal(1, factoryCalls);
            Assert.Same(expectedEffect, effect);
            Assert.Same(adapter, boundary.Adapter);
            Assert.Empty(diagnostics);
        }

        [Fact]
        public void AMissingContractDisablesTheExtensionWithActionableDiagnosticsAndNeverCallsTheAuthorFactory()
        {
            var diagnostics = new List<string>();
            var boundary = new ItemExtensionBoundary(() => null, diagnostics.Add);

            AssertUnavailableWithoutAuthorFactory(boundary, diagnostics, "not found");
        }

        [Fact]
        public void AContractLoadFailureIsContainedAsUnavailableDiagnosticsAndNeverCallsTheAuthorFactory()
        {
            var diagnostics = new List<string>();
            var boundary = new ItemExtensionBoundary(
                () => throw new FileNotFoundException("Simulated absent ItemFramework.dll"),
                diagnostics.Add);

            AssertUnavailableWithoutAuthorFactory(boundary, diagnostics, nameof(FileNotFoundException));
        }

        [Theory]
        [MemberData(nameof(IncompatibleIdentityCases))]
        public void AnIncompatibleItemsIdentityDisablesTheExtensionWithoutCallingTheAuthorFactory(
            string name,
            string version,
            string culture,
            string foundIdentity)
        {
            Assembly impostor = FakeItemsContract.EmitWithIdentity(name, version, culture);
            var diagnostics = new List<string>();
            var boundary = new ItemExtensionBoundary(() => impostor, diagnostics.Add);

            AssertUnavailableWithoutAuthorFactory(boundary, diagnostics, foundIdentity);
        }

        [Theory]
        [MemberData(nameof(IncompatibleContractCases))]
        public void AnIncompatibleOrIncompleteContractDisablesTheExtensionWithoutCallingTheAuthorFactory(
            FakeItemsContractFault fault,
            string missingOrMismatchedMember)
        {
            Assembly impostor = FakeItemsContract.Emit(fault);
            var diagnostics = new List<string>();
            var boundary = new ItemExtensionBoundary(() => impostor, diagnostics.Add);

            AssertUnavailableWithoutAuthorFactory(boundary, diagnostics, missingOrMismatchedMember);
        }

        [Fact]
        public void AWellFormedImpostorCannotBindTheProductionTypedAdapterOrReachAnAuthorFactory()
        {
            Assembly impostor = FakeItemsContract.Emit();
            var diagnostics = new List<string>();
            var boundary = new ItemExtensionBoundary(() => impostor, diagnostics.Add);

            AssertUnavailableWithoutAuthorFactory(boundary, diagnostics, "production adapter does not match");
        }

        [Fact]
        public void TheContractInspectorAcceptsTheFullPinnedPublicAndInternalShapeWithoutBindingATypedAdapter()
        {
            Assembly contract = FakeItemsContract.Emit();

            Assert.True(ItemsContractInspector.TryValidateIdentity(contract, out string identityReason), identityReason);
            Assert.True(
                ItemsContractInspector.TryValidateContract(
                    contract,
                    out Type effectBaseType,
                    out Type[] triggerBaseTypes,
                    out Type hostType,
                    out string contractReason),
                contractReason);

            Assert.Equal("ModItemEffect", effectBaseType.Name);
            Assert.Equal(4, triggerBaseTypes.Length);
            Assert.Equal("ModItemEffectSystem", hostType.Name);
            Assert.True(hostType.IsNotPublic);
            Assert.NotSame(typeof(ModItemEffect), effectBaseType);
        }

        [Fact]
        public void AThrowingDiagnosticSinkDoesNotTurnUnavailableIntegrationIntoACoreFailure()
        {
            var boundary = new ItemExtensionBoundary(() => null, _ => throw new InvalidOperationException("Simulated diagnostic sink failure."));
            int factoryCalls = 0;

            ItemExtensionAvailability availability = boundary.Availability;
            bool created = boundary.TryCreateAuthorEffect(
                () =>
                {
                    factoryCalls++;
                    return new DummyAuthorEffect();
                },
                out DummyAuthorEffect? effect);

            Assert.False(availability.IsAvailable);
            Assert.NotNull(availability.Diagnostic);
            Assert.Null(boundary.Adapter);
            Assert.False(created);
            Assert.Equal(0, factoryCalls);
            Assert.Null(effect);
        }

        private static void AssertUnavailableWithoutAuthorFactory(
            ItemExtensionBoundary boundary,
            List<string> diagnostics,
            string expectedDiagnosticFragment)
        {
            int factoryCalls = 0;
            Assert.False(boundary.IsAvailable);
            bool created = boundary.TryCreateAuthorEffect(
                () =>
                {
                    factoryCalls++;
                    return new DummyAuthorEffect();
                },
                out DummyAuthorEffect? effect);

            ItemExtensionAvailability availability = boundary.Availability;
            Assert.False(availability.IsAvailable);
            Assert.Null(boundary.Adapter);
            Assert.False(created);
            Assert.Equal(0, factoryCalls);
            Assert.Null(effect);
            string diagnostic = Assert.IsType<string>(availability.Diagnostic);
            Assert.Contains("C# item extensions are disabled", diagnostic);
            Assert.Contains("Blasphemous.Framework.Items 0.2.0", diagnostic);
            Assert.Contains("Install or enable", diagnostic);
            Assert.Contains("JSON Stats Patches remain available", diagnostic);
            Assert.Contains(expectedDiagnosticFragment, diagnostic);
            string reported = Assert.Single(diagnostics);
            Assert.Equal(diagnostic, reported);
        }

        private sealed class DummyAuthorEffect
        {
        }
    }
}
