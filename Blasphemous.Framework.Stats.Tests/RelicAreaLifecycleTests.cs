using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Relics;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using System;
using System.Collections.Generic;
using System.Linq;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Plain-data lifecycle coverage for the Relic-only area ownership consequence of
    /// DirtyNailRelicEffect and SilverLungRelicEffect. These tests prove the fake-host protocol, not
    /// real-game behaviour; in-game verification remains with #132.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class RelicAreaLifecycleTests
    {
        private const string ItemId = "RB01";

        [Fact]
        public void AddingDirtyNailDisablesOnlyAffectedEnabledMudAreasAndRevertRestoresPrior()
        {
            var host = new FakeItemPatchHost();
            FakeRelicAreaTarget affected = host.AddMudArea("Mud.Affected");
            FakeRelicAreaTarget preDisabled = host.AddMudArea("Mud.PreDisabled", disabled: true);
            FakeRelicAreaTarget exempt = host.AddMudArea("Mud.Exempt", unafectedByRelic: true);
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            target.IsEquipped = true;
            var applier = new ItemPatchApplier(CreateAreaPatch(RelicAreaEffectKind.Mud), host);

            Assert.True(applier.Apply());

            Assert.True(affected.IsDisabled);
            Assert.True(preDisabled.IsDisabled);
            Assert.False(exempt.IsDisabled);
            Assert.Equal(
                new[] { "area-state:Mud:Mud.Affected:disabled" },
                AreaStateCalls(host));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("enable:DirtyNail", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("disable:DirtyNail", StringComparison.Ordinal));
            FakeItemComponent added = Assert.Single(target.Components.Where(component => !component.Destroyed));
            Assert.Equal(typeof(DirtyNailRelicEffect), added.ScriptType);
            Assert.False(added.Disabled);
            Assert.False(added.IsApplied);
            Assert.Empty(host.Diagnostics);

            int callsAfterApply = host.Calls.Count;
            Assert.True(applier.Apply());
            Assert.Equal(callsAfterApply, host.Calls.Count);
            Assert.True(affected.IsDisabled);
            Assert.Empty(host.Diagnostics);

            Assert.True(applier.Revert());

            Assert.False(affected.IsDisabled);
            Assert.True(preDisabled.IsDisabled);
            Assert.False(exempt.IsDisabled);
            Assert.True(added.Destroyed);
            Assert.Equal(
                new[]
                {
                    "area-state:Mud:Mud.Affected:disabled",
                    "area-state:Mud:Mud.Affected:enabled",
                },
                AreaStateCalls(host));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("enable:DirtyNail", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("disable:DirtyNail", StringComparison.Ordinal));
            Assert.Empty(host.Diagnostics);
            int callsAfterRevert = host.Calls.Count;
            Assert.False(applier.Revert());
            Assert.Equal(callsAfterRevert, host.Calls.Count);

            Assert.True(applier.Apply());
            Assert.True(affected.IsDisabled);
            Assert.True(preDisabled.IsDisabled);
            Assert.False(exempt.IsDisabled);
            Assert.True(applier.Revert());
            Assert.False(affected.IsDisabled);
            Assert.True(preDisabled.IsDisabled);
            Assert.False(exempt.IsDisabled);
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
            Assert.Empty(host.Diagnostics);
        }

        [Fact]
        public void AddingSilverLungDisablesEveryLoadedPoisonAreaAndRevertRestoresPrior()
        {
            var host = new FakeItemPatchHost();
            FakeRelicAreaTarget enabled = host.AddPoisonArea("Poison.Enabled");
            FakeRelicAreaTarget preDisabled = host.AddPoisonArea("Poison.PreDisabled", disabled: true);
            FakeRelicAreaTarget mud = host.AddMudArea("Mud.Unrelated");
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            target.IsEquipped = true;
            var applier = new ItemPatchApplier(CreateAreaPatch(RelicAreaEffectKind.Poison), host);

            Assert.True(applier.Apply());

            Assert.True(enabled.IsDisabled);
            Assert.True(preDisabled.IsDisabled);
            Assert.False(mud.IsDisabled);
            Assert.Equal(
                new[] { "area-state:Poison:Poison.Enabled:disabled" },
                AreaStateCalls(host));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("enable:SilverLung", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("disable:SilverLung", StringComparison.Ordinal));
            FakeItemComponent added = Assert.Single(target.Components.Where(component => !component.Destroyed));
            Assert.Equal(typeof(SilverLungRelicEffect), added.ScriptType);
            Assert.False(added.IsApplied);
            Assert.Empty(host.Diagnostics);

            int callsAfterApply = host.Calls.Count;
            Assert.True(applier.Apply());
            Assert.Equal(callsAfterApply, host.Calls.Count);

            Assert.True(applier.Revert());

            Assert.False(enabled.IsDisabled);
            Assert.True(preDisabled.IsDisabled);
            Assert.False(mud.IsDisabled);
            Assert.Equal(
                new[]
                {
                    "area-state:Poison:Poison.Enabled:disabled",
                    "area-state:Poison:Poison.Enabled:enabled",
                },
                AreaStateCalls(host));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("enable:SilverLung", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("disable:SilverLung", StringComparison.Ordinal));
            Assert.Empty(host.Diagnostics);
        }

        [Theory]
        [InlineData(typeof(DirtyNailRelicEffect), typeof(DirtyNailRelicEffectValues))]
        [InlineData(typeof(SilverLungRelicEffect), typeof(SilverLungRelicEffectValues))]
        public void DeletionAndAdditionRecreateExactAreaEffectTypesWithoutVanillaHooks(
            Type scriptType,
            Type valuesType)
        {
            var host = new FakeItemPatchHost();
            RelicAreaEffectKind kind = scriptType == typeof(DirtyNailRelicEffect)
                ? RelicAreaEffectKind.Mud
                : RelicAreaEffectKind.Poison;
            FakeRelicAreaTarget enabled = AddArea(host, kind, "Area.Enabled");
            FakeRelicAreaTarget preDisabled = AddArea(host, kind, "Area.PreDisabled", disabled: true);
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            target.IsEquipped = true;
            var vanillaValues = (IItemEffectValues)Activator.CreateInstance(valuesType)!;
            var vanilla = new FakeItemComponent(scriptType) { Values = vanillaValues };
            target.Components.Add(vanilla);
            var addition = (IItemEffectValues)Activator.CreateInstance(valuesType)!;
            var data = new InventoryItemData(ItemId)
            {
                effectDeletions = [(IItemEffectValues)Activator.CreateInstance(valuesType)!],
                effectAdditions = [addition],
            };
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());

            Assert.True(vanilla.Destroyed);
            Assert.False(vanilla.Disabled);
            FakeItemComponent added = Assert.Single(target.Components.Where(component => !component.Destroyed));
            Assert.Equal(scriptType, added.ScriptType);
            Assert.Same(addition, added.AppliedValues);
            Assert.False(added.IsApplied);
            Assert.False(added.Disabled);
            Assert.True(enabled.IsDisabled);
            Assert.True(preDisabled.IsDisabled);
            Assert.Single(AreaStateCalls(host));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call == $"disable:{scriptType.Name}" || call == $"enable:{scriptType.Name}");
            Assert.Empty(host.Diagnostics);

            Assert.True(applier.Revert());

            FakeItemComponent restored = Assert.Single(target.Components.Where(component => !component.Destroyed));
            Assert.NotSame(vanilla, restored);
            Assert.Equal(scriptType, restored.ScriptType);
            Assert.Same(vanillaValues, restored.AppliedValues);
            Assert.False(restored.IsApplied);
            Assert.True(added.Destroyed);
            Assert.False(added.Disabled);
            Assert.False(enabled.IsDisabled);
            Assert.True(preDisabled.IsDisabled);
            Assert.Equal(2, AreaStateCalls(host).Count);
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call == $"disable:{scriptType.Name}" || call == $"enable:{scriptType.Name}");
            Assert.Empty(host.Diagnostics);
        }

        [Fact]
        public void DirtyNailReconcilesLiveEffectiveMudExemptionWhileActive()
        {
            var host = new FakeItemPatchHost();
            FakeRelicAreaTarget a = host.AddMudArea("Mud.A");
            FakeRelicAreaTarget b = host.AddMudArea("Mud.B", unafectedByRelic: true);
            FakeRelicAreaTarget c = host.AddMudArea("Mud.C", disabled: true, unafectedByRelic: true);
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            target.IsEquipped = true;
            var applier = new ItemPatchApplier(CreateAreaPatch(RelicAreaEffectKind.Mud), host);

            Assert.True(applier.Apply());

            Assert.True(a.IsDisabled);
            Assert.False(b.IsDisabled);
            Assert.True(c.IsDisabled);
            Assert.Equal(new[] { "area-state:Mud:Mud.A:disabled" }, AreaStateCalls(host));

            // A Relic field pass writes effective unafectedByRelic values into the live components.
            a.UnafectedByRelic = true;
            b.UnafectedByRelic = false;

            Assert.True(applier.Apply());

            Assert.False(a.IsDisabled);
            Assert.True(b.IsDisabled);
            Assert.True(c.IsDisabled);
            Assert.Equal(
                new[]
                {
                    "area-state:Mud:Mud.A:disabled",
                    "area-state:Mud:Mud.A:enabled",
                    "area-state:Mud:Mud.B:disabled",
                },
                AreaStateCalls(host));
            Assert.Empty(host.Diagnostics);

            int callsAfterReconcile = host.Calls.Count;
            Assert.True(applier.Apply());
            Assert.Equal(callsAfterReconcile, host.Calls.Count);

            a.UnafectedByRelic = false;
            b.UnafectedByRelic = true;

            Assert.True(applier.Apply());

            Assert.True(a.IsDisabled);
            Assert.False(b.IsDisabled);
            Assert.True(c.IsDisabled);
            Assert.Equal(
                new[]
                {
                    "area-state:Mud:Mud.A:disabled",
                    "area-state:Mud:Mud.A:enabled",
                    "area-state:Mud:Mud.B:disabled",
                    "area-state:Mud:Mud.B:enabled",
                    "area-state:Mud:Mud.A:disabled",
                },
                AreaStateCalls(host));

            Assert.True(applier.Revert());

            Assert.False(a.IsDisabled);
            Assert.False(b.IsDisabled);
            Assert.True(c.IsDisabled);
            Assert.Empty(host.Diagnostics);
        }

        [Fact]
        public void PatchSessionRelicFieldPassAndAreaOwnershipConvergeOnEffectiveExemption()
        {
            var host = new FakeItemPatchHost();
            FakeRelicAreaTarget a = host.AddMudArea("Mud.A");
            FakeRelicAreaTarget b = host.AddMudArea("Mud.B");
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            target.IsEquipped = true;
            var fieldHost = new AreaFieldHost(host);
            var diagnostics = new List<string>();
            var session = new PatchSession
            {
                Host = host,
                RelicFieldHost = fieldHost,
                RelicMechanicsHost = new EmptyGateHost(),
                RelicBellMechanicsHost = new EmptyBellHost(),
                IsGameSceneLoaded = () => true,
                ReportConflict = diagnostics.Add,
            };
            InventoryItemData data = CreateAreaPatch(RelicAreaEffectKind.Mud);
            var itemPatch = new InventoryItemStatsPatch
            {
                name = "dirty-nail-item",
                activeType = BaseStatsPatch.ActiveType.Manually,
                statsPatches = [data],
            };
            var mechanicsPatch = new RelicMechanicsPatch
            {
                name = "mud-exemption",
                activeType = BaseStatsPatch.ActiveType.Manually,
                fieldRules =
                [
                    new RelicFieldRule
                    {
                        family = RelicFieldIds.MudAreaEffect,
                        field = RelicFieldIds.UnafectedByRelic,
                        boolValue = true,
                    },
                ],
            };
            Assert.True(session.Register(itemPatch));
            Assert.True(session.Register(mechanicsPatch));

            Assert.True(session.Activate(itemPatch));

            Assert.True(a.IsDisabled);
            Assert.True(b.IsDisabled);
            Assert.Equal(2, AreaStateCalls(host).Count);
            Assert.Empty(diagnostics);

            Assert.True(session.Activate(mechanicsPatch));

            Assert.True(a.UnafectedByRelic);
            Assert.True(b.UnafectedByRelic);
            Assert.False(a.IsDisabled);
            Assert.False(b.IsDisabled);
            Assert.Contains(fieldHost.Writes, write => write.Contains(RelicFieldIds.UnafectedByRelic + "=True"));
            int callsWhileExempt = host.Calls.Count;
            session.RunItemPass();
            session.RunRelicMechanicsPass();
            Assert.Equal(callsWhileExempt, host.Calls.Count);
            Assert.False(a.IsDisabled);
            Assert.False(b.IsDisabled);
            Assert.Empty(diagnostics);

            Assert.True(session.Deactivate(mechanicsPatch));

            Assert.False(a.UnafectedByRelic);
            Assert.False(b.UnafectedByRelic);
            Assert.True(a.IsDisabled);
            Assert.True(b.IsDisabled);
            Assert.Empty(diagnostics);

            Assert.True(session.Deactivate(itemPatch));

            Assert.False(a.IsDisabled);
            Assert.False(b.IsDisabled);
            Assert.False(session.GetApplier(data).IsApplied);
            Assert.Empty(diagnostics);
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
        }

        [Fact]
        public void PatchSessionPassReconcilesLateLoadedMudAreasWithoutDuplicateToggles()
        {
            var host = new FakeItemPatchHost();
            FakeRelicAreaTarget original = host.AddMudArea("Mud.Original");
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            target.IsEquipped = true;
            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            InventoryItemData data = CreateAreaPatch(RelicAreaEffectKind.Mud);
            var patch = new InventoryItemStatsPatch
            {
                name = "dirty-nail-late",
                activeType = BaseStatsPatch.ActiveType.Manually,
                statsPatches = [data],
            };
            session.Register(patch);

            Assert.True(session.Activate(patch));
            Assert.True(original.IsDisabled);
            Assert.Equal(new[] { "area-state:Mud:Mud.Original:disabled" }, AreaStateCalls(host));

            FakeRelicAreaTarget late = host.AddMudArea("Mud.Late");
            FakeRelicAreaTarget latePreDisabled = host.AddMudArea("Mud.LatePreDisabled", disabled: true);
            FakeRelicAreaTarget lateExempt = host.AddMudArea("Mud.LateExempt", unafectedByRelic: true);

            session.RunItemPass();

            Assert.True(original.IsDisabled);
            Assert.True(late.IsDisabled);
            Assert.True(latePreDisabled.IsDisabled);
            Assert.False(lateExempt.IsDisabled);
            Assert.Equal(
                new[]
                {
                    "area-state:Mud:Mud.Original:disabled",
                    "area-state:Mud:Mud.Late:disabled",
                },
                AreaStateCalls(host));
            Assert.Empty(host.Diagnostics);

            int callsAfterPass = host.Calls.Count;
            session.RunItemPass();
            Assert.Equal(callsAfterPass, host.Calls.Count);

            Assert.True(session.Deactivate(patch));

            Assert.False(original.IsDisabled);
            Assert.False(late.IsDisabled);
            Assert.True(latePreDisabled.IsDisabled);
            Assert.False(lateExempt.IsDisabled);
            Assert.Equal(
                new[]
                {
                    "area-state:Mud:Mud.Original:disabled",
                    "area-state:Mud:Mud.Late:disabled",
                    "area-state:Mud:Mud.Original:enabled",
                    "area-state:Mud:Mud.Late:enabled",
                },
                AreaStateCalls(host));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
            Assert.Empty(host.Diagnostics);
        }

        [Fact]
        public void LateLoadedPoisonAreasAreReconciledAtNextApplyWithoutDuplicateToggles()
        {
            var host = new FakeItemPatchHost();
            FakeRelicAreaTarget original = host.AddPoisonArea("Poison.Original");
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            target.IsEquipped = true;
            var applier = new ItemPatchApplier(CreateAreaPatch(RelicAreaEffectKind.Poison), host);

            Assert.True(applier.Apply());
            Assert.True(original.IsDisabled);

            FakeRelicAreaTarget late = host.AddPoisonArea("Poison.Late");
            FakeRelicAreaTarget latePreDisabled = host.AddPoisonArea("Poison.LatePreDisabled", disabled: true);

            Assert.True(applier.Apply());

            Assert.True(original.IsDisabled);
            Assert.True(late.IsDisabled);
            Assert.True(latePreDisabled.IsDisabled);
            Assert.Equal(
                new[]
                {
                    "area-state:Poison:Poison.Original:disabled",
                    "area-state:Poison:Poison.Late:disabled",
                },
                AreaStateCalls(host));
            int callsAfterPass = host.Calls.Count;
            Assert.True(applier.Apply());
            Assert.Equal(callsAfterPass, host.Calls.Count);

            Assert.True(applier.Revert());

            Assert.False(original.IsDisabled);
            Assert.False(late.IsDisabled);
            Assert.True(latePreDisabled.IsDisabled);
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
            Assert.Empty(host.Diagnostics);
        }

        [Fact]
        public void DeletingActiveDirtyNailSkipsTheLossyUnequipHookAndRevertRestoresTheExactComponent()
        {
            var host = new FakeItemPatchHost();
            FakeRelicAreaTarget enabled = host.AddMudArea("Mud.Enabled");
            FakeRelicAreaTarget preDisabled = host.AddMudArea("Mud.PreDisabled", disabled: true);
            FakeRelicAreaTarget exempt = host.AddMudArea("Mud.Exempt", unafectedByRelic: true);
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            target.IsEquipped = true;
            var vanillaValues = new DirtyNailRelicEffectValues();
            var vanilla = new FakeItemComponent(typeof(DirtyNailRelicEffect)) { Values = vanillaValues };
            target.Components.Add(vanilla);
            var applier = new ItemPatchApplier(CreateAreaPatch(RelicAreaEffectKind.Mud, add: false), host);

            Assert.True(applier.Apply());

            Assert.True(vanilla.Destroyed);
            Assert.False(enabled.IsDisabled);
            Assert.True(preDisabled.IsDisabled);
            Assert.False(exempt.IsDisabled);
            Assert.Empty(AreaStateCalls(host));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("enable:DirtyNail", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("disable:DirtyNail", StringComparison.Ordinal));
            Assert.Empty(host.Diagnostics);

            int callsAfterApply = host.Calls.Count;
            Assert.True(applier.Apply());
            Assert.Equal(callsAfterApply, host.Calls.Count);

            Assert.True(applier.Revert());

            FakeItemComponent restored = Assert.Single(target.Components.Where(component => !component.Destroyed));
            Assert.NotSame(vanilla, restored);
            Assert.Equal(typeof(DirtyNailRelicEffect), restored.ScriptType);
            Assert.Same(vanillaValues, restored.AppliedValues);
            Assert.False(restored.Disabled);
            Assert.False(restored.IsApplied);
            Assert.False(enabled.IsDisabled);
            Assert.True(preDisabled.IsDisabled);
            Assert.False(exempt.IsDisabled);
            Assert.Empty(AreaStateCalls(host));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("enable:DirtyNail", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("disable:DirtyNail", StringComparison.Ordinal));
            Assert.Empty(host.Diagnostics);
        }

        [Fact]
        public void DeletingActiveSilverLungSkipsTheLossyUnequipHookAndRevertRestoresTheExactComponent()
        {
            var host = new FakeItemPatchHost();
            FakeRelicAreaTarget enabled = host.AddPoisonArea("Poison.Enabled");
            FakeRelicAreaTarget preDisabled = host.AddPoisonArea("Poison.PreDisabled", disabled: true);
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            target.IsEquipped = true;
            var vanillaValues = new SilverLungRelicEffectValues();
            var vanilla = new FakeItemComponent(typeof(SilverLungRelicEffect)) { Values = vanillaValues };
            target.Components.Add(vanilla);
            var applier = new ItemPatchApplier(CreateAreaPatch(RelicAreaEffectKind.Poison, add: false), host);

            Assert.True(applier.Apply());

            Assert.True(vanilla.Destroyed);
            Assert.False(enabled.IsDisabled);
            Assert.True(preDisabled.IsDisabled);
            Assert.Empty(AreaStateCalls(host));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("enable:SilverLung", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("disable:SilverLung", StringComparison.Ordinal));

            Assert.True(applier.Revert());

            FakeItemComponent restored = Assert.Single(target.Components.Where(component => !component.Destroyed));
            Assert.NotSame(vanilla, restored);
            Assert.Equal(typeof(SilverLungRelicEffect), restored.ScriptType);
            Assert.Same(vanillaValues, restored.AppliedValues);
            Assert.False(restored.Disabled);
            Assert.False(restored.IsApplied);
            Assert.False(enabled.IsDisabled);
            Assert.True(preDisabled.IsDisabled);
            Assert.Empty(AreaStateCalls(host));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
            Assert.Empty(host.Diagnostics);
        }

        [Fact]
        public void AddingAreaEffectsOnUnequippedRelicLeavesAreasAndHooksUntouched()
        {
            var host = new FakeItemPatchHost();
            FakeRelicAreaTarget mud = host.AddMudArea("Mud.Enabled");
            FakeRelicAreaTarget mudPreDisabled = host.AddMudArea("Mud.PreDisabled", disabled: true);
            FakeRelicAreaTarget poison = host.AddPoisonArea("Poison.Enabled");
            FakeRelicAreaTarget poisonPreDisabled = host.AddPoisonArea("Poison.PreDisabled", disabled: true);
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            var data = new InventoryItemData(ItemId)
            {
                effectAdditions =
                [
                    new DirtyNailRelicEffectValues(),
                    new SilverLungRelicEffectValues(),
                ],
            };
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());

            Assert.False(mud.IsDisabled);
            Assert.True(mudPreDisabled.IsDisabled);
            Assert.False(poison.IsDisabled);
            Assert.True(poisonPreDisabled.IsDisabled);
            Assert.Equal(2, target.Components.Count(component => !component.Destroyed));
            Assert.Empty(AreaStateCalls(host));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("enable:", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("disable:", StringComparison.Ordinal));
            Assert.Empty(host.Diagnostics);

            Assert.True(applier.Revert());

            Assert.False(mud.IsDisabled);
            Assert.True(mudPreDisabled.IsDisabled);
            Assert.False(poison.IsDisabled);
            Assert.True(poisonPreDisabled.IsDisabled);
            Assert.Empty(target.Components.Where(component => !component.Destroyed));
            Assert.Empty(AreaStateCalls(host));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("enable:", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("disable:", StringComparison.Ordinal));
            Assert.Empty(host.Diagnostics);
        }

        [Fact]
        public void DeletingAreaEffectsOnUnequippedRelicLeavesAreasAndHooksUntouched()
        {
            var host = new FakeItemPatchHost();
            FakeRelicAreaTarget mud = host.AddMudArea("Mud.Enabled");
            FakeRelicAreaTarget mudPreDisabled = host.AddMudArea("Mud.PreDisabled", disabled: true);
            FakeRelicAreaTarget poison = host.AddPoisonArea("Poison.Enabled");
            FakeRelicAreaTarget poisonPreDisabled = host.AddPoisonArea("Poison.PreDisabled", disabled: true);
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            var dirtyNailValues = new DirtyNailRelicEffectValues();
            var silverLungValues = new SilverLungRelicEffectValues();
            var dirtyNail = new FakeItemComponent(typeof(DirtyNailRelicEffect)) { Values = dirtyNailValues };
            var silverLung = new FakeItemComponent(typeof(SilverLungRelicEffect)) { Values = silverLungValues };
            target.Components.Add(dirtyNail);
            target.Components.Add(silverLung);
            var data = new InventoryItemData(ItemId)
            {
                effectDeletions =
                [
                    new DirtyNailRelicEffectValues(),
                    new SilverLungRelicEffectValues(),
                ],
            };
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());

            Assert.True(dirtyNail.Destroyed);
            Assert.True(silverLung.Destroyed);
            Assert.False(mud.IsDisabled);
            Assert.True(mudPreDisabled.IsDisabled);
            Assert.False(poison.IsDisabled);
            Assert.True(poisonPreDisabled.IsDisabled);
            Assert.Empty(AreaStateCalls(host));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("enable:", StringComparison.Ordinal));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("disable:", StringComparison.Ordinal));

            Assert.True(applier.Revert());

            FakeItemComponent restoredDirtyNail = Assert.Single(
                target.Components.Where(component => !component.Destroyed && component.ScriptType == typeof(DirtyNailRelicEffect)));
            FakeItemComponent restoredSilverLung = Assert.Single(
                target.Components.Where(component => !component.Destroyed && component.ScriptType == typeof(SilverLungRelicEffect)));
            Assert.NotSame(dirtyNail, restoredDirtyNail);
            Assert.NotSame(silverLung, restoredSilverLung);
            Assert.Same(dirtyNailValues, restoredDirtyNail.AppliedValues);
            Assert.Same(silverLungValues, restoredSilverLung.AppliedValues);
            Assert.False(mud.IsDisabled);
            Assert.True(mudPreDisabled.IsDisabled);
            Assert.False(poison.IsDisabled);
            Assert.True(poisonPreDisabled.IsDisabled);
            Assert.Empty(AreaStateCalls(host));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
            Assert.Empty(host.Diagnostics);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ExternalWriteToOwnedAreaIsPreservedWithConflictDiagnosticOnRevert(bool muddy)
        {
            var host = new FakeItemPatchHost();
            RelicAreaEffectKind kind = muddy ? RelicAreaEffectKind.Mud : RelicAreaEffectKind.Poison;
            FakeRelicAreaTarget owned = AddArea(host, kind, "Area.Owned");
            FakeRelicAreaTarget preDisabled = AddArea(host, kind, "Area.PreDisabled", disabled: true);
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            target.IsEquipped = true;
            var applier = new ItemPatchApplier(CreateAreaPatch(kind), host);

            Assert.True(applier.Apply());
            Assert.True(owned.IsDisabled);
            Assert.True(preDisabled.IsDisabled);
            Assert.Single(AreaStateCalls(host));

            // Another writer re-enables the area while the patch is active.
            owned.IsDisabled = false;

            Assert.True(applier.Revert());

            Assert.False(owned.IsDisabled);
            Assert.True(preDisabled.IsDisabled);
            Assert.Single(AreaStateCalls(host));
            Assert.Contains(
                host.Diagnostics,
                message => message.Contains("Conflict")
                    && message.Contains("IsDisabled")
                    && message.Contains("Area.Owned")
                    && message.Contains(ItemId));
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("area-vanilla-hook:", StringComparison.Ordinal));
        }

        [Fact]
        public void ExternalWriteDetectedDuringAnActivePassIsPreservedAndNotOverwritten()
        {
            var host = new FakeItemPatchHost();
            FakeRelicAreaTarget owned = host.AddMudArea("Mud.Owned");
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            target.IsEquipped = true;
            var applier = new ItemPatchApplier(CreateAreaPatch(RelicAreaEffectKind.Mud), host);

            Assert.True(applier.Apply());
            Assert.True(owned.IsDisabled);

            owned.IsDisabled = false;

            Assert.True(applier.Apply());

            Assert.False(owned.IsDisabled);
            Assert.Single(AreaStateCalls(host));
            Assert.Contains(
                host.Diagnostics,
                message => message.Contains("Conflict") && message.Contains("IsDisabled") && message.Contains("Mud.Owned"));

            int callsAfterDetection = host.Calls.Count;
            Assert.True(applier.Apply());
            Assert.Equal(callsAfterDetection, host.Calls.Count);
            Assert.False(owned.IsDisabled);
            Assert.Single(host.Diagnostics, message => message.Contains("Conflict"));

            Assert.True(applier.Revert());

            Assert.False(owned.IsDisabled);
            Assert.Single(AreaStateCalls(host));
            Assert.Single(host.Diagnostics, message => message.Contains("Conflict"));
        }

        [Fact]
        public void DestroyedOwnedAreaIsDiagnosedWithoutGuessedWrites()
        {
            var host = new FakeItemPatchHost();
            FakeRelicAreaTarget owned = host.AddMudArea("Mud.Owned");
            FakeRelicAreaTarget unaffected = host.AddMudArea("Mud.Other");
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            target.IsEquipped = true;
            var applier = new ItemPatchApplier(CreateAreaPatch(RelicAreaEffectKind.Mud), host);

            Assert.True(applier.Apply());
            Assert.True(owned.IsDisabled);
            Assert.True(unaffected.IsDisabled);
            int stateCallsBefore = AreaStateCalls(host).Count;

            owned.Destroyed = true;

            Assert.True(applier.Apply());

            Assert.Equal(stateCallsBefore, AreaStateCalls(host).Count);
            Assert.Contains(
                host.Diagnostics,
                message => message.Contains("Mud.Owned")
                    && message.Contains("IsDisabled")
                    && message.Contains("missing"));

            Assert.True(applier.Revert());

            Assert.Equal(stateCallsBefore + 1, AreaStateCalls(host).Count);
            Assert.False(unaffected.IsDisabled);
            Assert.Single(host.Diagnostics, message => message.Contains("Mud.Owned") && message.Contains("missing"));
        }

        [Fact]
        public void OwnedAreaLeavingTheLoadedScopeIsDiagnosedAndNeverWritten()
        {
            var host = new FakeItemPatchHost();
            FakeRelicAreaTarget owned = host.AddMudArea("Mud.Owned");
            FakeRelicAreaTarget other = host.AddMudArea("Mud.Other");
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            target.IsEquipped = true;
            var applier = new ItemPatchApplier(CreateAreaPatch(RelicAreaEffectKind.Mud), host);

            Assert.True(applier.Apply());
            Assert.True(owned.IsDisabled);
            Assert.True(other.IsDisabled);
            int stateCallsBefore = AreaStateCalls(host).Count;

            // The component still exists but is no longer in the loaded active vanilla scan scope.
            owned.InLoadedScope = false;

            Assert.True(applier.Apply());

            Assert.Equal(stateCallsBefore, AreaStateCalls(host).Count);
            Assert.True(owned.IsDisabled);
            Assert.Contains(
                host.Diagnostics,
                message => message.Contains("Mud.Owned")
                    && message.Contains("IsDisabled")
                    && message.Contains("outside the loaded active vanilla scope"));

            Assert.True(applier.Revert());

            Assert.Equal(stateCallsBefore + 1, AreaStateCalls(host).Count);
            Assert.True(owned.IsDisabled);
            Assert.False(other.IsDisabled);
            Assert.Single(host.Diagnostics, message => message.Contains("Mud.Owned") && message.Contains("outside the loaded active vanilla scope"));
        }

        [Fact]
        public void ReplacedAreaTargetIsNotGuessedAndTheNewAreaIsHandledByIdentity()
        {
            var host = new FakeItemPatchHost();
            FakeRelicAreaTarget oldArea = host.AddMudArea("Mud.Shared");
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            target.IsEquipped = true;
            var applier = new ItemPatchApplier(CreateAreaPatch(RelicAreaEffectKind.Mud), host);

            Assert.True(applier.Apply());
            Assert.True(oldArea.IsDisabled);

            oldArea.Destroyed = true;
            FakeRelicAreaTarget replacement = host.AddMudArea("Mud.Shared");

            Assert.True(applier.Apply());

            Assert.True(replacement.IsDisabled);
            Assert.Contains(
                host.Diagnostics,
                message => message.Contains("Mud.Shared") && message.Contains("missing"));
            Assert.Equal(
                new[]
                {
                    "area-state:Mud:Mud.Shared:disabled",
                    "area-state:Mud:Mud.Shared:disabled",
                },
                AreaStateCalls(host));

            Assert.True(applier.Revert());

            Assert.False(replacement.IsDisabled);
            Assert.Equal(3, AreaStateCalls(host).Count);
            Assert.Equal("area-state:Mud:Mud.Shared:enabled", AreaStateCalls(host).Last());
        }

        [Fact]
        public void MissingManagedComponentStopsOwnedAreaConsequenceWithDiagnostic()
        {
            var host = new FakeItemPatchHost();
            FakeRelicAreaTarget owned = host.AddMudArea("Mud.Owned");
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            target.IsEquipped = true;
            var applier = new ItemPatchApplier(CreateAreaPatch(RelicAreaEffectKind.Mud), host);

            Assert.True(applier.Apply());
            Assert.True(owned.IsDisabled);
            FakeItemComponent added = Assert.Single(target.Components.Where(component => !component.Destroyed));
            int stateCallsAfterApply = AreaStateCalls(host).Count;

            added.Destroyed = true;

            Assert.True(applier.Apply());

            Assert.False(owned.IsDisabled);
            Assert.Equal(stateCallsAfterApply + 1, AreaStateCalls(host).Count);
            Assert.Contains(
                host.Diagnostics,
                message => message.Contains("DirtyNail")
                    && message.Contains("component")
                    && message.Contains("missing"));

            Assert.True(applier.Revert());

            Assert.False(owned.IsDisabled);
            Assert.Equal(stateCallsAfterApply + 1, AreaStateCalls(host).Count);
            Assert.False(applier.IsApplied);
        }

        [Fact]
        public void LosingRelicTargetBeforeRevertStillRestoresOwnedAreaAndClearsState()
        {
            var host = new FakeItemPatchHost();
            FakeRelicAreaTarget owned = host.AddMudArea("Mud.Owned");
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            target.IsEquipped = true;
            var applier = new ItemPatchApplier(CreateAreaPatch(RelicAreaEffectKind.Mud), host);

            Assert.True(applier.Apply());
            Assert.True(owned.IsDisabled);

            host.RemoveTarget(ItemId);

            Assert.False(applier.Revert());

            Assert.False(owned.IsDisabled);
            Assert.False(applier.IsApplied);
            Assert.Empty(host.Diagnostics);

            FakeItemTarget replacement = host.AddTarget(ItemId, isRelic: true);
            replacement.IsEquipped = true;

            Assert.True(applier.Apply());
            Assert.True(owned.IsDisabled);
            Assert.True(applier.Revert());
            Assert.False(owned.IsDisabled);
        }

        [Fact]
        public void RecreatedRelicTargetStopsPreviousAreaOwnershipBeforeApplyingToTheReplacement()
        {
            var host = new FakeItemPatchHost();
            FakeRelicAreaTarget owned = host.AddMudArea("Mud.Owned");
            FakeItemTarget original = host.AddTarget(ItemId, isRelic: true);
            original.IsEquipped = true;
            var applier = new ItemPatchApplier(CreateAreaPatch(RelicAreaEffectKind.Mud), host);

            Assert.True(applier.Apply());
            Assert.True(owned.IsDisabled);

            FakeItemTarget replacement = host.AddTarget(ItemId, isRelic: true);
            replacement.IsEquipped = false;

            Assert.True(applier.Apply());

            // The replaced target owns no new area state because it is not equipped; the previous
            // application's owned consequence must still have been restored.
            Assert.False(owned.IsDisabled);
            Assert.Equal(
                new[]
                {
                    "area-state:Mud:Mud.Owned:disabled",
                    "area-state:Mud:Mud.Owned:enabled",
                },
                AreaStateCalls(host));
            Assert.Single(replacement.Components.Where(component => !component.Destroyed && component.ScriptType == typeof(DirtyNailRelicEffect)));
            Assert.Empty(host.Diagnostics);
        }

        [Fact]
        public void AddingDuplicateAreaEffectsOwnsEachAreaOnlyOnce()
        {
            var host = new FakeItemPatchHost();
            FakeRelicAreaTarget owned = host.AddMudArea("Mud.Owned");
            FakeItemTarget target = host.AddTarget(ItemId, isRelic: true);
            target.IsEquipped = true;
            var data = new InventoryItemData(ItemId)
            {
                effectAdditions =
                [
                    new DirtyNailRelicEffectValues(),
                    new DirtyNailRelicEffectValues(),
                ],
            };
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());

            Assert.True(owned.IsDisabled);
            Assert.Equal(2, target.Components.Count(component => !component.Destroyed));
            Assert.Equal(new[] { "area-state:Mud:Mud.Owned:disabled" }, AreaStateCalls(host));

            Assert.True(applier.Revert());

            Assert.False(owned.IsDisabled);
            Assert.Empty(target.Components.Where(component => !component.Destroyed));
            Assert.Equal(
                new[]
                {
                    "area-state:Mud:Mud.Owned:disabled",
                    "area-state:Mud:Mud.Owned:enabled",
                },
                AreaStateCalls(host));
            Assert.Empty(host.Diagnostics);
        }

        private static InventoryItemData CreateAreaPatch(RelicAreaEffectKind kind, bool add = true)
        {
            var data = new InventoryItemData(ItemId);
            if (kind == RelicAreaEffectKind.Mud)
            {
                if (add)
                    data.effectAdditions = [new DirtyNailRelicEffectValues()];
                else
                    data.effectDeletions = [new DirtyNailRelicEffectValues()];
            }
            else
            {
                if (add)
                    data.effectAdditions = [new SilverLungRelicEffectValues()];
                else
                    data.effectDeletions = [new SilverLungRelicEffectValues()];
            }
            return data;
        }

        private static FakeRelicAreaTarget AddArea(
            FakeItemPatchHost host,
            RelicAreaEffectKind kind,
            string name,
            bool disabled = false)
        {
            return kind == RelicAreaEffectKind.Mud
                ? host.AddMudArea(name, disabled)
                : host.AddPoisonArea(name, disabled);
        }

        private static IReadOnlyList<string> AreaStateCalls(FakeItemPatchHost host)
        {
            return host.Calls
                .Where(call => call.StartsWith("area-state:", StringComparison.Ordinal))
                .ToList();
        }

        private sealed class AreaFieldHost : IRelicFieldHost
        {
            private readonly FakeItemPatchHost _host;

            internal AreaFieldHost(FakeItemPatchHost host)
            {
                _host = host;
            }

            public string LoadedSceneId => "D01Z05S21";
            internal List<string> Writes { get; } = [];

            public IEnumerable<RelicFieldLiveTarget> FindLiveFieldTargets()
            {
                return _host.RelicAreas
                    .Where(area => area.Kind == RelicAreaEffectKind.Mud && !area.Destroyed && area.InLoadedScope)
                    .Select(area => new RelicFieldLiveTarget(
                        area,
                        new RelicFieldTargetObservation
                        {
                            SceneId = LoadedSceneId,
                            HierarchyPath = "Level/Environment/" + area.Name,
                            ComponentType = RelicFieldIds.MudAreaEffectComponentType,
                            Occurrence = 0,
                            Status = RelicFieldTargetStatus.Authored,
                        }))
                    .ToList();
            }

            public RelicFieldValue ReadField(object target, RelicFieldDefinition field)
            {
                var area = (FakeRelicAreaTarget)target;
                if (field.Family.Key == RelicFieldIds.MudAreaEffect
                    && field.Name == RelicFieldIds.UnafectedByRelic)
                {
                    return RelicFieldValue.FromBool(area.UnafectedByRelic);
                }
                throw new InvalidOperationException("Unknown field " + field.QualifiedName);
            }

            public void WriteField(object target, RelicFieldDefinition field, RelicFieldValue value)
            {
                var area = (FakeRelicAreaTarget)target;
                if (field.Family.Key != RelicFieldIds.MudAreaEffect
                    || field.Name != RelicFieldIds.UnafectedByRelic)
                {
                    throw new InvalidOperationException("Unknown field " + field.QualifiedName);
                }

                area.UnafectedByRelic = value.BoolValue;
                Writes.Add($"{area.Name}:{field.QualifiedName}={value.BoolValue}");
            }
        }

        private sealed class EmptyGateHost : IRelicMechanicsHost
        {
            public IEnumerable<RelicGateLiveTarget> FindLiveGateTargets() => [];
        }

        private sealed class EmptyBellHost : IRelicBellMechanicsHost
        {
            public IEnumerable<RelicBellLiveTarget> FindLiveBellTargets() => [];
        }
    }
}
