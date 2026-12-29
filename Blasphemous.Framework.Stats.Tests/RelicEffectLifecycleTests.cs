using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Relics;
using Blasphemous.NewbieEltonLibs.Serialization;
using Framework.Inventory;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Linq;
using System.Reflection;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Contract and fake-host lifecycle coverage for exact zero-field RelicEffect payloads. These
    /// tests prove the JSON/type boundary and the AvoidTrapDamage ownership protocol; they do not
    /// substitute for the in-game verification reserved for #132.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class RelicEffectLifecycleTests
    {
        private static readonly JsonSerializerSettings Settings =
            JsonSerializerSettingsFactory.CreateStatsPatchSettings();

        [Theory]
        [InlineData(typeof(RelicEffect), typeof(RelicEffectValues))]
        [InlineData(typeof(CherubRelicEffect), typeof(CherubRelicEffectValues))]
        [InlineData(typeof(DirtyNailRelicEffect), typeof(DirtyNailRelicEffectValues))]
        [InlineData(typeof(SilverLungRelicEffect), typeof(SilverLungRelicEffectValues))]
        public void RelicEffectValuesResolveExactlyAndRoundTripAsZeroFieldPayloads(Type scriptType, Type valuesType)
        {
            Assert.True(EffectTypeRegistry.TryResolveJsonType(scriptType, out Type jsonType, out string diagnostic), diagnostic);
            Assert.Equal(valuesType, jsonType);
            Assert.True(EffectTypeRegistry.TryResolveScriptType(valuesType, out Type resolvedScript, out diagnostic), diagnostic);
            Assert.Equal(scriptType, resolvedScript);

            Assert.False(typeof(ObjectEffectValues).IsAssignableFrom(valuesType));
            Assert.Empty(valuesType.GetFields(BindingFlags.Public | BindingFlags.Instance));
            Assert.True(typeof(IItemEffectValues).IsAssignableFrom(valuesType));

            object original = Activator.CreateInstance(valuesType)!;
            string json = JsonConvert.SerializeObject(original, Settings);
            JObject payload = JObject.Parse(json);
            Assert.Equal("$type", Assert.Single(payload.Properties()).Name);

            object roundTripped = JsonConvert.DeserializeObject(json, Settings)!;
            Assert.Equal(valuesType, roundTripped.GetType());
        }

        [Fact]
        public void InventoryItemDataListsRoundTripAllFourExactRelicEffectPayloadTypes()
        {
            Type[] expected =
            [
                typeof(RelicEffectValues),
                typeof(CherubRelicEffectValues),
                typeof(DirtyNailRelicEffectValues),
                typeof(SilverLungRelicEffectValues),
            ];
            IItemEffectValues[] Create() =>
            [
                new RelicEffectValues(),
                new CherubRelicEffectValues(),
                new DirtyNailRelicEffectValues(),
                new SilverLungRelicEffectValues(),
            ];
            var data = new InventoryItemData("RB01")
            {
                effectAdditions = [.. Create()],
                effectDeletions = [.. Create()],
                vanillaEffects = [.. Create()],
            };

            string json = JsonConvert.SerializeObject(data, Settings);
            InventoryItemData readBack = JsonConvert.DeserializeObject<InventoryItemData>(json, Settings)!;

            Assert.Equal(expected, readBack.effectAdditions.Select(value => value.GetType()));
            Assert.Equal(expected, readBack.effectDeletions.Select(value => value.GetType()));
            Assert.Equal(expected, readBack.vanillaEffects.Select(value => value.GetType()));
            Assert.Equal(json, JsonConvert.SerializeObject(readBack, Settings));
        }

        [Fact]
        public void ZeroFieldRelicConditionsMatchOnlyTheirExactType()
        {
            foreach ((IItemEffectValues target, IItemEffectValues same, IItemEffectValues different) in new[]
            {
                ((IItemEffectValues)new RelicEffectValues(), (IItemEffectValues)new RelicEffectValues(), (IItemEffectValues)new CherubRelicEffectValues()),
                ((IItemEffectValues)new CherubRelicEffectValues(), (IItemEffectValues)new CherubRelicEffectValues(), (IItemEffectValues)new DirtyNailRelicEffectValues()),
                ((IItemEffectValues)new DirtyNailRelicEffectValues(), (IItemEffectValues)new DirtyNailRelicEffectValues(), (IItemEffectValues)new SilverLungRelicEffectValues()),
                ((IItemEffectValues)new SilverLungRelicEffectValues(), (IItemEffectValues)new SilverLungRelicEffectValues(), (IItemEffectValues)new RelicEffectValues()),
            })
            {
                Assert.True(EffectTypeRegistry.Matches(target, same));
                Assert.False(EffectTypeRegistry.Matches(target, different));
            }
        }

        [Theory]
        [InlineData(typeof(RelicEffect), typeof(RelicEffectValues))]
        [InlineData(typeof(CherubRelicEffect), typeof(CherubRelicEffectValues))]
        [InlineData(typeof(DirtyNailRelicEffect), typeof(DirtyNailRelicEffectValues))]
        [InlineData(typeof(SilverLungRelicEffect), typeof(SilverLungRelicEffectValues))]
        public void ExportingALiveRelicIncludesItsExactRelicEffectPayloadWithoutDiagnostics(Type scriptType, Type valuesType)
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RB01", isRelic: true);
            var component = new FakeItemComponent(scriptType)
            {
                Values = (IItemEffectValues)Activator.CreateInstance(valuesType)!,
            };
            target.Components.Add(component);
            var data = new InventoryItemData("RB01");

            data.GetValueFrom(target, host);

            IItemEffectValues exported = Assert.Single(data.vanillaEffects);
            Assert.Equal(valuesType, exported.GetType());
            Assert.Equal(1, component.ReadCount);
            Assert.Empty(host.Diagnostics);
        }

        [Fact]
        public void TrackedExternalRelicHostIsNotExportedDeletedRecreatedOrOverridden()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RB01", isRelic: true);
            target.IsEquipped = true;
            FakeItemComponent tracked = host.ProvisionTrackedEffect(
                target,
                typeof(CherubRelicEffect),
                new CherubRelicEffectValues());
            var data = new InventoryItemData("RB01");

            data.GetValueFrom(target, host);

            Assert.Empty(data.vanillaEffects);
            Assert.Contains(host.Diagnostics, message => message.IndexOf("tracked external effect host", StringComparison.Ordinal) >= 0);
            Assert.Equal(0, tracked.ReadCount);

            data.effectDeletions = [new CherubRelicEffectValues()];
            var applier = new ItemPatchApplier(data, host);
            Assert.True(applier.Apply());
            Assert.False(tracked.Destroyed);
            Assert.False(tracked.Disabled);
            Assert.Null(tracked.AppliedValues);
            Assert.Equal(0, tracked.ReadCount);
            Assert.Contains(host.Diagnostics, message => message.IndexOf("Refusing to snapshot or delete tracked external effect host", StringComparison.Ordinal) >= 0);

            Assert.True(applier.Revert());
            Assert.False(tracked.Destroyed);
            Assert.False(tracked.Disabled);
            Assert.Null(tracked.AppliedValues);
            Assert.Equal(0, tracked.ReadCount);
            Assert.Single(target.Components.Where(component => !component.Destroyed));

            tracked.Destroyed = true;
        }

        [Theory]
        [InlineData(typeof(RelicEffect), typeof(RelicEffectValues))]
        [InlineData(typeof(CherubRelicEffect), typeof(CherubRelicEffectValues))]
        [InlineData(typeof(DirtyNailRelicEffect), typeof(DirtyNailRelicEffectValues))]
        [InlineData(typeof(SilverLungRelicEffect), typeof(SilverLungRelicEffectValues))]
        public void DeletionAndAdditionRecreateTheExactRealSubclassAndInvokeItsHooks(Type scriptType, Type valuesType)
        {
            var host = new FakeItemPatchHost();
            host.AddTrapTarget(avoidTrapDamage: false);
            FakeItemTarget target = host.AddTarget("RB01", isRelic: true);
            target.IsEquipped = true;
            var vanillaValues = (IItemEffectValues)Activator.CreateInstance(valuesType)!;
            var vanilla = new FakeItemComponent(scriptType) { Values = vanillaValues };
            target.Components.Add(vanilla);
            var addition = (IItemEffectValues)Activator.CreateInstance(valuesType)!;
            var data = new InventoryItemData("RB01")
            {
                effectDeletions = [(IItemEffectValues)Activator.CreateInstance(valuesType)!],
                effectAdditions = [addition],
            };
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());

            Assert.True(vanilla.Destroyed);
            Assert.True(vanilla.Disabled);
            FakeItemComponent added = Assert.Single(target.Components.Where(component => !component.Destroyed));
            Assert.Equal(scriptType, added.ScriptType);
            Assert.Same(addition, added.AppliedValues);
            Assert.True(added.IsApplied);
            Assert.Equal(1, host.Calls.Count(call => call == $"disable:{scriptType.Name}"));
            Assert.Equal(1, host.Calls.Count(call => call == $"enable:{scriptType.Name}"));

            Assert.True(applier.Revert());

            FakeItemComponent restored = Assert.Single(target.Components.Where(component => !component.Destroyed));
            Assert.NotSame(vanilla, restored);
            Assert.Equal(scriptType, restored.ScriptType);
            Assert.Same(vanillaValues, restored.AppliedValues);
            Assert.True(restored.IsApplied);
            Assert.True(added.Destroyed);
            Assert.True(added.Disabled);
            Assert.Equal(2, host.Calls.Count(call => call == $"disable:{scriptType.Name}"));
            Assert.Equal(2, host.Calls.Count(call => call == $"enable:{scriptType.Name}"));
            Assert.Empty(host.Diagnostics);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void DeletingActiveCherubStopsOnlyItsOwnedStateAndRevertRestoresPriorState(bool prior)
        {
            var host = new FakeItemPatchHost();
            FakeTrapTarget trap = host.AddTrapTarget(prior);
            FakeItemTarget target = host.AddTarget("RB01", isRelic: true);
            target.IsEquipped = true;
            var vanillaValues = new CherubRelicEffectValues();
            var vanilla = new FakeItemComponent(typeof(CherubRelicEffect)) { Values = vanillaValues };
            target.Components.Add(vanilla);
            var applier = new ItemPatchApplier(
                new InventoryItemData("RB01") { effectDeletions = [new CherubRelicEffectValues()] },
                host);

            Assert.True(applier.Apply());

            Assert.True(vanilla.Destroyed);
            Assert.True(vanilla.Disabled);
            Assert.False(trap.AvoidTrapDamage);
            Assert.Contains($"disable:{nameof(CherubRelicEffect)}", host.Calls);
            Assert.Contains("trap-avoid-hook:False", host.Calls);
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("trap-avoid:", StringComparison.Ordinal));
            Assert.Empty(host.Diagnostics);

            int callsWhileApplied = host.Calls.Count;
            Assert.True(applier.Apply());
            Assert.Equal(callsWhileApplied, host.Calls.Count);
            Assert.False(trap.AvoidTrapDamage);

            Assert.True(applier.Revert());

            FakeItemComponent restored = Assert.Single(target.Components.Where(component => !component.Destroyed));
            Assert.NotSame(vanilla, restored);
            Assert.Equal(typeof(CherubRelicEffect), restored.ScriptType);
            Assert.Same(vanillaValues, restored.AppliedValues);
            Assert.True(restored.IsApplied);
            Assert.False(restored.Disabled);
            Assert.Equal(prior, trap.AvoidTrapDamage);
            Assert.Empty(host.Diagnostics);

            int callsAfterRevert = host.Calls.Count;
            Assert.False(applier.Revert());
            Assert.Equal(callsAfterRevert, host.Calls.Count);
            Assert.Equal(prior, trap.AvoidTrapDamage);

            Assert.True(applier.Apply());
            Assert.False(trap.AvoidTrapDamage);
            Assert.True(applier.Revert());
            Assert.Equal(prior, trap.AvoidTrapDamage);
            Assert.Single(target.Components.Where(component => !component.Destroyed));
            Assert.Empty(host.Diagnostics);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void RemovingActiveAddedCherubRestoresPriorStateAndRepeatedPassesAreIdempotent(bool prior)
        {
            var host = new FakeItemPatchHost();
            FakeTrapTarget trap = host.AddTrapTarget(prior);
            FakeItemTarget target = host.AddTarget("RB01", isRelic: true);
            target.IsEquipped = true;
            var addition = new CherubRelicEffectValues();
            var applier = new ItemPatchApplier(
                new InventoryItemData("RB01") { effectAdditions = [addition] },
                host);

            Assert.True(applier.Apply());

            FakeItemComponent added = Assert.Single(target.Components);
            Assert.Equal(typeof(CherubRelicEffect), added.ScriptType);
            Assert.Same(addition, added.AppliedValues);
            Assert.True(added.IsApplied);
            Assert.True(trap.AvoidTrapDamage);
            Assert.Empty(host.Diagnostics);

            int callsWhileApplied = host.Calls.Count;
            Assert.True(applier.Apply());
            Assert.Equal(callsWhileApplied, host.Calls.Count);
            Assert.Single(target.Components);

            Assert.True(applier.Revert());

            Assert.True(added.Destroyed);
            Assert.True(added.Disabled);
            Assert.Empty(target.Components.Where(component => !component.Destroyed));
            Assert.Equal(prior, trap.AvoidTrapDamage);
            Assert.Empty(host.Diagnostics);

            int callsAfterRevert = host.Calls.Count;
            Assert.False(applier.Revert());
            Assert.Equal(callsAfterRevert, host.Calls.Count);
            Assert.Equal(prior, trap.AvoidTrapDamage);
        }

        [Fact]
        public void DeletingInactiveCherubDoesNotCallTheUnEquipHookOrClearExistingAvoidance()
        {
            var host = new FakeItemPatchHost();
            FakeTrapTarget trap = host.AddTrapTarget(avoidTrapDamage: true);
            FakeItemTarget target = host.AddTarget("RB01", isRelic: true);
            var vanilla = new FakeItemComponent(typeof(CherubRelicEffect)) { Values = new CherubRelicEffectValues() };
            target.Components.Add(vanilla);
            var applier = new ItemPatchApplier(
                new InventoryItemData("RB01") { effectDeletions = [new CherubRelicEffectValues()] },
                host);

            Assert.True(applier.Apply());
            Assert.True(vanilla.Destroyed);
            Assert.False(vanilla.Disabled);
            Assert.True(trap.AvoidTrapDamage);
            Assert.DoesNotContain($"disable:{nameof(CherubRelicEffect)}", host.Calls);
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("trap-avoid", StringComparison.Ordinal));

            Assert.True(applier.Revert());
            FakeItemComponent restored = Assert.Single(target.Components.Where(component => !component.Destroyed));
            Assert.Equal(typeof(CherubRelicEffect), restored.ScriptType);
            Assert.False(restored.IsApplied);
            Assert.True(trap.AvoidTrapDamage);
            Assert.DoesNotContain($"enable:{nameof(CherubRelicEffect)}", host.Calls);
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("trap-avoid", StringComparison.Ordinal));
            Assert.Empty(host.Diagnostics);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void CherubAddedWhileUnequippedFollowsTheGamesLaterEquipAndRestoresPriorStateOnRevert(bool prior)
        {
            var host = new FakeItemPatchHost();
            FakeTrapTarget trap = host.AddTrapTarget(prior);
            FakeItemTarget target = host.AddTarget("RB01", isRelic: true);
            var applier = new ItemPatchApplier(
                new InventoryItemData("RB01") { effectAdditions = [new CherubRelicEffectValues()] },
                host);

            Assert.True(applier.Apply());
            FakeItemComponent added = Assert.Single(target.Components);
            Assert.False(added.IsApplied);
            Assert.Equal(prior, trap.AvoidTrapDamage);
            Assert.DoesNotContain("trap-avoid-hook:True", host.Calls);

            host.Equip(target);

            Assert.True(target.IsEquipped);
            Assert.True(added.IsApplied);
            Assert.True(trap.AvoidTrapDamage);
            Assert.Equal(1, host.Calls.Count(call => call == "trap-avoid-hook:True"));

            Assert.True(applier.Revert());

            Assert.True(added.Destroyed);
            Assert.Equal(prior, trap.AvoidTrapDamage);
            Assert.Equal(1, host.Calls.Count(call => call == "trap-avoid-hook:True"));
            Assert.Equal(1, host.Calls.Count(call => call == "trap-avoid-hook:False"));
            Assert.Empty(host.Diagnostics);
        }

        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public void CherubAddedWhileUnequippedRetainsALaterTrapWriteAndReportsConflict(bool prior, bool later)
        {
            var host = new FakeItemPatchHost();
            FakeTrapTarget trap = host.AddTrapTarget(prior);
            FakeItemTarget target = host.AddTarget("RB01", isRelic: true);
            var applier = new ItemPatchApplier(
                new InventoryItemData("RB01") { effectAdditions = [new CherubRelicEffectValues()] },
                host);

            Assert.True(applier.Apply());
            Assert.Equal(prior, trap.AvoidTrapDamage);
            trap.AvoidTrapDamage = later;

            Assert.True(applier.Revert());

            Assert.False(target.IsEquipped);
            Assert.Equal(later, trap.AvoidTrapDamage);
            Assert.True(Assert.Single(target.Components).Destroyed);
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("trap-avoid", StringComparison.Ordinal));
            string diagnostic = Assert.Single(host.Diagnostics);
            Assert.Contains("Conflict", diagnostic);
            Assert.Contains($"from `{prior}` to `{later}`", diagnostic);
        }

        [Theory]
        [InlineData(false, true)]
        [InlineData(true, true)]
        public void RevertOfDeletedCherubPreservesLaterTrapWriteAndReportsConflict(bool prior, bool later)
        {
            var host = new FakeItemPatchHost();
            FakeTrapTarget trap = host.AddTrapTarget(prior);
            FakeItemTarget target = host.AddTarget("RB01", isRelic: true);
            target.IsEquipped = true;
            target.Components.Add(new FakeItemComponent(typeof(CherubRelicEffect))
            {
                Values = new CherubRelicEffectValues(),
            });
            var applier = new ItemPatchApplier(
                new InventoryItemData("RB01") { effectDeletions = [new CherubRelicEffectValues()] },
                host);

            Assert.True(applier.Apply());
            Assert.False(trap.AvoidTrapDamage);
            trap.AvoidTrapDamage = later;

            Assert.True(applier.Revert());

            Assert.Equal(later, trap.AvoidTrapDamage);
            Assert.Equal(typeof(CherubRelicEffect),
                Assert.Single(target.Components.Where(component => !component.Destroyed)).ScriptType);
            string diagnostic = Assert.Single(host.Diagnostics);
            Assert.Contains("Conflict", diagnostic);
            Assert.Contains("AvoidTrapDamage", diagnostic);
            Assert.Contains($"from `False` to `{later}`", diagnostic);
            Assert.Contains("later value is preserved", diagnostic);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void RemovingAddedCherubPreservesLaterTrapWriteAndReportsConflict(bool prior)
        {
            var host = new FakeItemPatchHost();
            FakeTrapTarget trap = host.AddTrapTarget(prior);
            FakeItemTarget target = host.AddTarget("RB01", isRelic: true);
            target.IsEquipped = true;
            var applier = new ItemPatchApplier(
                new InventoryItemData("RB01") { effectAdditions = [new CherubRelicEffectValues()] },
                host);

            Assert.True(applier.Apply());
            Assert.True(trap.AvoidTrapDamage);
            trap.AvoidTrapDamage = false;

            Assert.True(applier.Revert());

            Assert.False(trap.AvoidTrapDamage);
            Assert.True(Assert.Single(target.Components).Destroyed);
            string diagnostic = Assert.Single(host.Diagnostics);
            Assert.Contains("Conflict", diagnostic);
            Assert.Contains("AvoidTrapDamage", diagnostic);
            Assert.Contains("from `True` to `False`", diagnostic);
        }

        [Fact]
        public void LaterEquipFollowedByExternalFalseReportsConflictEvenWhenPriorWasFalse()
        {
            var host = new FakeItemPatchHost();
            FakeTrapTarget trap = host.AddTrapTarget(avoidTrapDamage: false);
            FakeItemTarget target = host.AddTarget("RB01", isRelic: true);
            var applier = new ItemPatchApplier(
                new InventoryItemData("RB01") { effectAdditions = [new CherubRelicEffectValues()] },
                host);

            Assert.True(applier.Apply());
            host.Equip(target);
            Assert.True(trap.AvoidTrapDamage);
            trap.AvoidTrapDamage = false;

            Assert.True(applier.Revert());

            Assert.False(trap.AvoidTrapDamage);
            FakeItemComponent added = Assert.Single(target.Components);
            Assert.True(added.Destroyed);
            string diagnostic = Assert.Single(host.Diagnostics);
            Assert.Contains("Conflict", diagnostic);
            Assert.Contains("from `True` to `False`", diagnostic);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void GameUnequipOfAddedActiveCherubUsesItsLifecycleFalseAndRevertRestoresPrior(bool prior)
        {
            var host = new FakeItemPatchHost();
            FakeTrapTarget trap = host.AddTrapTarget(prior);
            FakeItemTarget target = host.AddTarget("RB01", isRelic: true);
            target.IsEquipped = true;
            var applier = new ItemPatchApplier(
                new InventoryItemData("RB01") { effectAdditions = [new CherubRelicEffectValues()] },
                host);

            Assert.True(applier.Apply());
            Assert.True(trap.AvoidTrapDamage);

            host.Unequip(target);

            Assert.False(target.IsEquipped);
            Assert.False(trap.AvoidTrapDamage);
            Assert.False(Assert.Single(target.Components).IsApplied);

            Assert.True(applier.Revert());

            Assert.True(Assert.Single(target.Components).Destroyed);
            Assert.Equal(prior, trap.AvoidTrapDamage);
            Assert.Empty(host.Diagnostics);
        }

        [Theory]
        [InlineData("missing", "no CheckTrap target")]
        [InlineData("ambiguous", "ambiguous")]
        [InlineData("destroyed", "already destroyed")]
        public void UnusableCherubTargetOnlyDiagnosesAndNeverCallsGuessedTrapHooks(string mode, string reason)
        {
            var host = new FakeItemPatchHost();
            FakeTrapTarget first = null!;
            FakeTrapTarget second = null!;
            if (mode == "ambiguous")
            {
                first = host.AddTrapTarget(avoidTrapDamage: false);
                second = host.AddTrapTarget(avoidTrapDamage: true);
            }
            else if (mode == "destroyed")
            {
                first = host.AddTrapTarget(avoidTrapDamage: true);
                first.Destroyed = true;
            }

            FakeItemTarget target = host.AddTarget("RB01", isRelic: true);
            target.IsEquipped = true;
            var vanilla = new FakeItemComponent(typeof(CherubRelicEffect)) { Values = new CherubRelicEffectValues() };
            target.Components.Add(vanilla);
            var applier = new ItemPatchApplier(
                new InventoryItemData("RB01") { effectDeletions = [new CherubRelicEffectValues()] },
                host);

            Assert.True(applier.Apply());
            Assert.True(vanilla.Destroyed);
            Assert.False(vanilla.Disabled);
            Assert.DoesNotContain($"disable:{nameof(CherubRelicEffect)}", host.Calls);
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("trap-avoid", StringComparison.Ordinal));
            if (mode == "ambiguous")
            {
                Assert.False(first.AvoidTrapDamage);
                Assert.True(second.AvoidTrapDamage);
            }
            else if (mode == "destroyed")
            {
                Assert.True(first.AvoidTrapDamage);
            }
            string diagnostic = Assert.Single(host.Diagnostics);
            Assert.Contains(reason, diagnostic);
            Assert.Contains("AvoidTrapDamage was not captured or written", diagnostic);

            Assert.True(applier.Revert());
            FakeItemComponent restored = Assert.Single(target.Components.Where(component => !component.Destroyed));
            Assert.Equal(typeof(CherubRelicEffect), restored.ScriptType);
            Assert.DoesNotContain($"enable:{nameof(CherubRelicEffect)}", host.Calls);
            Assert.DoesNotContain(host.Calls, call => call.StartsWith("trap-avoid", StringComparison.Ordinal));
            if (mode == "ambiguous")
            {
                Assert.False(first.AvoidTrapDamage);
                Assert.True(second.AvoidTrapDamage);
            }
            else if (mode == "destroyed")
            {
                Assert.True(first.AvoidTrapDamage);
            }
        }

        [Theory]
        [InlineData("delete")]
        [InlineData("add")]
        public void DestroyedCherubTargetDuringPatchIsDiagnosedAtRevertWithoutGuessedWrites(string operation)
        {
            var host = new FakeItemPatchHost();
            FakeTrapTarget trap = host.AddTrapTarget(avoidTrapDamage: false);
            FakeItemTarget target = host.AddTarget("RB01", isRelic: true);
            target.IsEquipped = true;
            if (operation == "delete")
            {
                target.Components.Add(new FakeItemComponent(typeof(CherubRelicEffect))
                {
                    Values = new CherubRelicEffectValues(),
                });
            }
            var data = new InventoryItemData("RB01");
            if (operation == "delete")
                data.effectDeletions = [new CherubRelicEffectValues()];
            else
                data.effectAdditions = [new CherubRelicEffectValues()];
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            Assert.Equal(operation == "add", trap.AvoidTrapDamage);
            Assert.Empty(host.Diagnostics);
            trap.AvoidTrapDamage = true;
            trap.Destroyed = true;
            int callsBeforeRevert = host.Calls.Count;

            Assert.True(applier.Revert());

            Assert.True(trap.AvoidTrapDamage);
            Assert.DoesNotContain($"disable:{nameof(CherubRelicEffect)}", host.Calls.Skip(callsBeforeRevert));
            Assert.DoesNotContain($"enable:{nameof(CherubRelicEffect)}", host.Calls.Skip(callsBeforeRevert));
            Assert.DoesNotContain(host.Calls.Skip(callsBeforeRevert), call => call.StartsWith("trap-avoid", StringComparison.Ordinal));
            string diagnostic = Assert.Single(host.Diagnostics);
            Assert.Contains("missing or destroyed", diagnostic);
        }
    }
}
