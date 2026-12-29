using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.NewbieEltonLibs.Serialization;
using Framework.Inventory;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers the Relic-only in-place effect override lifecycle through the existing plain-data item
    /// patch host. These tests prove the applier contract and flag symmetry model, not Unity timing.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class RelicItemFlagOverrideTests
    {
        private const string Reveal = "REVEAL_FAITH_PLATFORMS";
        private const string Bell = "INCORRUPT_HAND_BELL";

        [Fact]
        public void AnOverrideWritesTheLiveRelicItemFlagInPlaceAndRevertRestoresOnlyCapturedFields()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE01", isRelic: true);
            FakeItemComponent flag = AddItemFlag(target, new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = Reveal,
                limitTime = false,
                effectTime = 1.25f,
                triggerOnlyOnce = true,
                timeToWait = 3f,
                activationFxSound = "VANILLA_SFX",
            });
            FakeItemComponent otherFlag = AddItemFlag(target, new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = "OTHER_RELIC_FLAG",
                limitTime = false,
            });
            host.Equip(target);
            host.SetFlag("UNRELATED_FLAG", true);

            InventoryItemData data = CreateOverridePatch("RE01",
                Override(new ItemFlagValues { flagName = Reveal }, new ItemFlagValues
                {
                    flagName = "MOD_REVEAL",
                    limitTime = true,
                    effectTime = 12.5f,
                    activationFxSound = "MOD_SFX",
                }));
            string dtoBefore = Serialize(data);
            var applier = new ItemPatchApplier(data, host);
            int callsBeforeApply = host.Calls.Count;

            Assert.True(applier.Apply());

            Assert.True(applier.IsApplied);
            Assert.Equal(2, target.Components.Count);
            Assert.Contains(flag, target.Components);
            Assert.False(flag.Destroyed);
            Assert.Equal(
                new[] { "disable:ItemFlag", "apply-values:ItemFlag", "enable:ItemFlag" },
                host.Calls.Skip(callsBeforeApply).ToArray());
            ItemFlagValues live = Assert.IsType<ItemFlagValues>(flag.Values);
            Assert.Equal("MOD_REVEAL", live.flagName);
            Assert.True(live.limitTime);
            Assert.Equal(12.5f, live.effectTime);
            Assert.Equal("MOD_SFX", live.activationFxSound);
            Assert.True(live.triggerOnlyOnce);
            Assert.Equal(3f, live.timeToWait);
            Assert.False(host.IsFlagSet(Reveal));
            Assert.True(host.IsFlagSet("MOD_REVEAL"));
            Assert.True(host.IsFlagSet("OTHER_RELIC_FLAG"));
            Assert.True(host.IsFlagSet("UNRELATED_FLAG"));
            Assert.Equal("OTHER_RELIC_FLAG", Assert.IsType<ItemFlagValues>(otherFlag.Values).flagName);

            int callsAfterApply = host.Calls.Count;
            Assert.True(applier.Apply());
            Assert.Equal(callsAfterApply, host.Calls.Count);
            Assert.Equal(2, target.Components.Count);
            Assert.Equal("MOD_REVEAL", Assert.IsType<ItemFlagValues>(flag.Values).flagName);
            Assert.Equal(dtoBefore, Serialize(data));

            int callsBeforeRevert = host.Calls.Count;
            Assert.True(applier.Revert());

            Assert.False(applier.IsApplied);
            Assert.Equal(2, target.Components.Count);
            Assert.Contains(flag, target.Components);
            Assert.False(flag.Destroyed);
            Assert.Equal(
                new[] { "disable:ItemFlag", "apply-values:ItemFlag", "enable:ItemFlag" },
                host.Calls.Skip(callsBeforeRevert).ToArray());
            ItemFlagValues restored = Assert.IsType<ItemFlagValues>(flag.Values);
            Assert.Equal(Reveal, restored.flagName);
            Assert.False(restored.limitTime);
            Assert.Equal(1.25f, restored.effectTime);
            Assert.Equal("VANILLA_SFX", restored.activationFxSound);
            Assert.True(restored.triggerOnlyOnce);
            Assert.Equal(3f, restored.timeToWait);
            Assert.True(host.IsFlagSet(Reveal));
            Assert.False(host.IsFlagSet("MOD_REVEAL"));
            Assert.True(host.IsFlagSet("OTHER_RELIC_FLAG"));
            Assert.True(host.IsFlagSet("UNRELATED_FLAG"));
            Assert.Equal(dtoBefore, Serialize(data));

            int callsAfterRevert = host.Calls.Count;
            Assert.False(applier.Revert());
            Assert.Equal(callsAfterRevert, host.Calls.Count);
        }

        [Fact]
        public void AnOverrideThatMatchesTheLiveValuesDoesNotWriteOrCallLifecycleHooks()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE01", isRelic: true);
            ItemFlagValues original = new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = Reveal,
                limitTime = false,
                effectTime = 1.25f,
                activationFxSound = "VANILLA_SFX",
            };
            FakeItemComponent flag = AddItemFlag(target, original);
            host.Equip(target);
            InventoryItemData data = CreateOverridePatch("RE01",
                Override(new ItemFlagValues { flagName = Reveal }, new ItemFlagValues
                {
                    effectType = ObjectEffect.EffectType.OnEquip,
                    flagName = Reveal,
                    limitTime = false,
                    effectTime = 1.25f,
                    activationFxSound = "VANILLA_SFX",
                }));
            var applier = new ItemPatchApplier(data, host);
            int callsBefore = host.Calls.Count;

            Assert.True(applier.Apply());
            Assert.Equal(callsBefore, host.Calls.Count);
            Assert.Same(original, flag.Values);
            Assert.True(host.IsFlagSet(Reveal));

            Assert.True(applier.Revert());
            Assert.Equal(callsBefore, host.Calls.Count);
            Assert.Same(original, flag.Values);
            Assert.True(host.IsFlagSet(Reveal));
        }

        [Fact]
        public void AnOverrideOnAnUnequippedRelicWritesInPlaceAndLaterEquipAppliesTheNewFlag()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE01", isRelic: true);
            FakeItemComponent flag = AddItemFlag(target, new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = Reveal,
                limitTime = false,
            });
            InventoryItemData data = CreateOverridePatch("RE01",
                Override(new ItemFlagValues { flagName = Reveal }, new ItemFlagValues { flagName = "MOD_REVEAL" }));
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());

            Assert.Equal("MOD_REVEAL", Assert.IsType<ItemFlagValues>(flag.Values).flagName);
            Assert.Empty(host.SetFlagIds);
            Assert.DoesNotContain("enable:ItemFlag", host.Calls);

            host.Equip(target);
            Assert.True(host.IsFlagSet("MOD_REVEAL"));
            Assert.False(host.IsFlagSet(Reveal));

            Assert.True(applier.Revert());
            Assert.Equal(Reveal, Assert.IsType<ItemFlagValues>(flag.Values).flagName);
            Assert.True(host.IsFlagSet(Reveal));
            Assert.False(host.IsFlagSet("MOD_REVEAL"));
        }

        [Fact]
        public void AChangedFlagNameClearsOnlyItsOldFlagAndRevertRestoresTheOriginalFlag()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE01", isRelic: true);
            FakeItemComponent flag = AddItemFlag(target, new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = Reveal,
                limitTime = false,
            });
            AddItemFlag(target, new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = "OTHER_RELIC_FLAG",
                limitTime = false,
            });
            host.Equip(target);
            host.SetFlag("UNRELATED_FLAG", true);
            InventoryItemData data = CreateOverridePatch("RE01",
                Override(new ItemFlagValues { flagName = Reveal }, new ItemFlagValues { flagName = "MOD_FLAG" }));
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            Assert.Equal(new[] { "MOD_FLAG", "OTHER_RELIC_FLAG", "UNRELATED_FLAG" }, host.SetFlagIds.OrderBy(x => x).ToArray());
            Assert.False(host.IsFlagSet(Reveal));

            Assert.True(applier.Revert());
            Assert.Equal(new[] { Reveal, "OTHER_RELIC_FLAG", "UNRELATED_FLAG" }.OrderBy(x => x).ToArray(), host.SetFlagIds.OrderBy(x => x).ToArray());
            Assert.False(host.IsFlagSet("MOD_FLAG"));
            Assert.Equal(Reveal, Assert.IsType<ItemFlagValues>(flag.Values).flagName);
        }

        [Fact]
        public void ANullOriginalFlagNameIsRestoredAsNullRatherThanKeptAsTheAddedFlag()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE01", isRelic: true);
            FakeItemComponent flag = AddItemFlag(target, new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = null,
                limitTime = false,
            });
            host.Equip(target);
            Assert.Empty(host.SetFlagIds);
            InventoryItemData data = CreateOverridePatch("RE01",
                Override(new ItemFlagValues { effectType = ObjectEffect.EffectType.OnEquip }, new ItemFlagValues { flagName = "TEMP_FLAG" }));
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            Assert.Equal("TEMP_FLAG", Assert.IsType<ItemFlagValues>(flag.Values).flagName);
            Assert.True(host.IsFlagSet("TEMP_FLAG"));

            Assert.True(applier.Revert());
            Assert.Null(Assert.IsType<ItemFlagValues>(flag.Values).flagName);
            Assert.False(host.IsFlagSet("TEMP_FLAG"));
            Assert.Empty(host.SetFlagIds);
        }

        [Fact]
        public void NullOriginalSharedFieldsAreRestoredAsNullRatherThanKeptAsTheWrittenValues()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE01", isRelic: true);
            FakeItemComponent flag = AddItemFlag(target, new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = Reveal,
                limitTime = false,
                abilityName = null,
                activationFxSound = null,
            });
            host.Equip(target);
            InventoryItemData data = CreateOverridePatch("RE01",
                Override(
                    new ItemFlagValues { effectType = ObjectEffect.EffectType.OnEquip },
                    new ItemFlagValues
                    {
                        effectType = ObjectEffect.EffectType.OnEquip,
                        abilityName = "TEMP_ABILITY",
                        activationFxSound = "TEMP_SFX",
                    }));
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            var written = Assert.IsType<ItemFlagValues>(flag.Values);
            Assert.Equal("TEMP_ABILITY", written.abilityName);
            Assert.Equal("TEMP_SFX", written.activationFxSound);
            Assert.True(host.IsFlagSet(Reveal));

            Assert.True(applier.Revert());
            var restored = Assert.IsType<ItemFlagValues>(flag.Values);
            Assert.Null(restored.abilityName);
            Assert.Null(restored.activationFxSound);
            Assert.Equal(Reveal, restored.flagName);
            Assert.True(host.IsFlagSet(Reveal));
        }

        [Theory]
        [InlineData("RE01", Reveal)]
        [InlineData("RE02", Bell)]
        [InlineData("RE03", "")]
        [InlineData("RE07", "")]
        public void EachRelicItemFlagCorpusIdRemainsWritableInPlaceAndReversible(string itemId, string originalFlagName)
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(itemId, isRelic: true);
            FakeItemComponent flag = AddItemFlag(target, new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = originalFlagName,
                limitTime = false,
                effectTime = 2f,
                activationFxSound = "VANILLA_SFX",
            });
            host.Equip(target);
            if (!string.IsNullOrEmpty(originalFlagName))
                Assert.True(host.IsFlagSet(originalFlagName));
            else
                Assert.Empty(host.SetFlagIds);

            InventoryItemData data = CreateOverridePatch(itemId,
                Override(new ItemFlagValues { flagName = originalFlagName }, new ItemFlagValues
                {
                    effectTime = 9f,
                    activationFxSound = "PATCHED_SFX",
                }));
            string dtoBefore = Serialize(data);
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            Assert.Single(target.Components);
            Assert.Same(flag, target.Components[0]);
            Assert.False(flag.Destroyed);
            ItemFlagValues live = Assert.IsType<ItemFlagValues>(flag.Values);
            Assert.Equal(originalFlagName, live.flagName);
            Assert.Equal(9f, live.effectTime);
            Assert.Equal("PATCHED_SFX", live.activationFxSound);
            if (!string.IsNullOrEmpty(originalFlagName))
                Assert.Equal(new[] { originalFlagName }, host.SetFlagIds.ToArray());
            else
                Assert.Empty(host.SetFlagIds);
            Assert.Equal(dtoBefore, Serialize(data));

            Assert.True(applier.Revert());
            Assert.Single(target.Components);
            Assert.Same(flag, target.Components[0]);
            ItemFlagValues restored = Assert.IsType<ItemFlagValues>(flag.Values);
            Assert.Equal(originalFlagName, restored.flagName);
            Assert.Equal(2f, restored.effectTime);
            Assert.Equal("VANILLA_SFX", restored.activationFxSound);
            if (!string.IsNullOrEmpty(originalFlagName))
                Assert.Equal(new[] { originalFlagName }, host.SetFlagIds.ToArray());
            else
                Assert.Empty(host.SetFlagIds);
            Assert.Equal(dtoBefore, Serialize(data));
        }

        [Theory]
        [InlineData("RE01")]
        [InlineData("RE02")]
        [InlineData("RE03")]
        [InlineData("RE04")]
        [InlineData("RE05")]
        [InlineData("RE07")]
        [InlineData("RE10")]
        public void AllSevenLiveRelicIdsRemainAddressableThroughTheInventoryItemPatchEntry(string itemId)
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(itemId, isRelic: true);
            var data = new InventoryItemData(itemId)
            {
                inheritenceSettings = new BaseInventoryObjectValues
                {
                    carryOnStart = true,
                    preserveInNewGamePlus = true,
                },
            };
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            Assert.True(target.CarryOnStart);
            Assert.True(target.PreserveInNewGamePlus);

            Assert.True(applier.Revert());
            Assert.False(target.CarryOnStart);
            Assert.False(target.PreserveInNewGamePlus);
        }

        [Fact]
        public void OverridesAreRefusedOnNonRelicTargetsWithoutReadingOrWritingTheirEffects()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RB01");
            var original = new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnUse,
                flagName = "BEAD_FLAG",
                limitTime = true,
            };
            FakeItemComponent flag = AddItemFlag(target, original);
            InventoryItemData data = CreateOverridePatch("RB01",
                Override(new ItemFlagValues { flagName = "BEAD_FLAG" }, new ItemFlagValues { flagName = "MOD_BEAD_FLAG" }));
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            Assert.Contains(host.Diagnostics, diagnostic =>
                diagnostic.Contains("effectOverrides")
                && diagnostic.Contains("Relic")
                && diagnostic.Contains("RB01"));
            Assert.Empty(host.Calls);
            Assert.Same(original, flag.Values);
            Assert.Empty(host.SetFlagIds);

            Assert.True(applier.Revert());
            Assert.Empty(host.Calls);
            Assert.Same(original, flag.Values);
        }

        [Fact]
        public void InvalidOverridesAreDiagnosedAndNeverPartiallyWritten()
        {
            var cases = new List<(string Name, ObjectEffectOverrideValues? Entry, string Expected)>
            {
                ("null entry", null, "null"),
                ("null match", new ObjectEffectOverrideValues { match = null, values = new ItemFlagValues { flagName = "MOD" } }, "match"),
                ("null values", new ObjectEffectOverrideValues { match = new ItemFlagValues { flagName = Reveal }, values = null }, "values"),
                ("different concrete types", new ObjectEffectOverrideValues
                {
                    match = new ItemFlagValues { flagName = Reveal },
                    values = new ObjectEffectValues { effectTime = 5f },
                }, "same exact"),
                ("unregistered item flag values", new ObjectEffectOverrideValues
                {
                    match = new UnregisteredItemFlagValues { flagName = Reveal },
                    values = new UnregisteredItemFlagValues { flagName = "MOD" },
                }, "registered"),
                ("unregistered shared values", new ObjectEffectOverrideValues
                {
                    match = new UnregisteredObjectEffectValues { effectType = ObjectEffect.EffectType.OnEquip },
                    values = new UnregisteredObjectEffectValues { effectTime = 5f },
                }, "registered"),
                ("empty match condition", new ObjectEffectOverrideValues
                {
                    match = new ItemFlagValues(),
                    values = new ItemFlagValues { effectTime = 5f },
                }, "condition"),
                ("empty write values", new ObjectEffectOverrideValues
                {
                    match = new ItemFlagValues { flagName = Reveal },
                    values = new ItemFlagValues(),
                }, "write"),
            };

            foreach ((string name, ObjectEffectOverrideValues? entry, string expected) in cases)
            {
                var host = new FakeItemPatchHost();
                FakeItemTarget target = host.AddTarget("RE01", isRelic: true);
                var original = new ItemFlagValues
                {
                    effectType = ObjectEffect.EffectType.OnEquip,
                    flagName = Reveal,
                    limitTime = false,
                    effectTime = 1f,
                };
                FakeItemComponent flag = AddItemFlag(target, original);
                host.Equip(target);
                InventoryItemData data = new InventoryItemData("RE01") { effectOverrides = [entry!] };
                var applier = new ItemPatchApplier(data, host);
                int callsBefore = host.Calls.Count;

                Assert.True(applier.Apply());
                Assert.Contains(host.Diagnostics, diagnostic =>
                    diagnostic.Contains("effectOverrides[0]")
                    && diagnostic.Contains(expected));
                Assert.Equal(callsBefore, host.Calls.Count);
                Assert.Same(original, flag.Values);
                Assert.True(host.IsFlagSet(Reveal));
                Assert.False(host.IsFlagSet("MOD"));

                Assert.True(applier.Revert());
                Assert.Equal(callsBefore, host.Calls.Count);
                Assert.Same(original, flag.Values);
                Assert.True(host.IsFlagSet(Reveal));
                Assert.False(host.IsFlagSet("MOD"));
            }
        }

        [Fact]
        public void AMissingMatchIsDiagnosedAndWritesNothing()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE01", isRelic: true);
            var original = new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = Reveal,
                limitTime = false,
            };
            FakeItemComponent flag = AddItemFlag(target, original);
            host.Equip(target);
            InventoryItemData data = CreateOverridePatch("RE01",
                Override(new ItemFlagValues { flagName = "ABSENT_FLAG" }, new ItemFlagValues { flagName = "MOD_FLAG" }));
            var applier = new ItemPatchApplier(data, host);
            int callsBefore = host.Calls.Count;

            Assert.True(applier.Apply());
            Assert.Contains(host.Diagnostics, diagnostic =>
                diagnostic.Contains("No live") && diagnostic.Contains("ABSENT_FLAG") && diagnostic.Contains("effectOverrides[0]"));
            Assert.Equal(callsBefore, host.Calls.Count);
            Assert.Same(original, flag.Values);
            Assert.True(host.IsFlagSet(Reveal));
            Assert.False(host.IsFlagSet("MOD_FLAG"));

            Assert.True(applier.Revert());
            Assert.Equal(callsBefore, host.Calls.Count);
        }

        [Fact]
        public void AnAmbiguousMatchIsDiagnosedAndNeitherComponentIsWritten()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE01", isRelic: true);
            var firstOriginal = new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = "DUPLICATE_FLAG",
                limitTime = false,
                effectTime = 1f,
            };
            var secondOriginal = new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = "DUPLICATE_FLAG",
                limitTime = false,
                effectTime = 2f,
            };
            FakeItemComponent first = AddItemFlag(target, firstOriginal);
            FakeItemComponent second = AddItemFlag(target, secondOriginal);
            host.Equip(target);
            InventoryItemData data = CreateOverridePatch("RE01",
                Override(new ItemFlagValues { flagName = "DUPLICATE_FLAG" }, new ItemFlagValues { flagName = "MOD_DUP" }));
            var applier = new ItemPatchApplier(data, host);
            int callsBefore = host.Calls.Count;

            Assert.True(applier.Apply());
            Assert.Contains(host.Diagnostics, diagnostic =>
                diagnostic.Contains("2 live components")
                && diagnostic.Contains("DUPLICATE_FLAG")
                && diagnostic.Contains("effectOverrides[0]"));
            Assert.Equal(callsBefore, host.Calls.Count);
            Assert.Same(firstOriginal, first.Values);
            Assert.Same(secondOriginal, second.Values);
            Assert.True(host.IsFlagSet("DUPLICATE_FLAG"));
            Assert.False(host.IsFlagSet("MOD_DUP"));

            Assert.True(applier.Revert());
            Assert.Equal(callsBefore, host.Calls.Count);
        }

        [Fact]
        public void ATrackedExternalItemFlagIsRefusedAndLeftIntact()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE01", isRelic: true);
            var trackedValues = new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = Reveal,
                limitTime = false,
            };
            FakeItemComponent tracked = host.ProvisionTrackedEffect(
                target, typeof(ItemFlag), trackedValues, effectType: ObjectEffect.EffectType.OnEquip, limitTime: false);
            InventoryItemData data = CreateOverridePatch("RE01",
                Override(new ItemFlagValues { flagName = Reveal }, new ItemFlagValues { flagName = "MOD_TRACKED" }));
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            Assert.Contains(host.Diagnostics, diagnostic =>
                diagnostic.Contains("tracked external effect host") && diagnostic.Contains("ItemFlag"));
            Assert.Empty(host.Calls);
            Assert.Same(trackedValues, tracked.Values);
            Assert.Null(tracked.AppliedValues);
            Assert.False(host.IsFlagSet("MOD_TRACKED"));

            Assert.True(applier.Revert());
            Assert.Empty(host.Calls);
            Assert.Same(trackedValues, tracked.Values);
        }

        [Fact]
        public void MultipleOverridesRunInOrderCaptureEachOriginalOnceAndRestoreEveryCapturedField()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE01", isRelic: true);
            FakeItemComponent flag = AddItemFlag(target, new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = "FLAG_ONE",
                limitTime = false,
                effectTime = 1f,
                timeToWait = 2f,
            });
            host.Equip(target);
            InventoryItemData data = new InventoryItemData("RE01")
            {
                effectOverrides =
                [
                    Override(new ItemFlagValues { flagName = "FLAG_ONE" }, new ItemFlagValues { flagName = "FLAG_TWO" }),
                    Override(new ItemFlagValues { flagName = "FLAG_TWO" }, new ItemFlagValues { flagName = "FLAG_THREE", effectTime = 5f }),
                    Override(new ItemFlagValues { flagName = "FLAG_THREE" }, new ItemFlagValues { effectTime = 7f, timeToWait = 9f }),
                ],
            };
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            ItemFlagValues live = Assert.IsType<ItemFlagValues>(flag.Values);
            Assert.Equal("FLAG_THREE", live.flagName);
            Assert.Equal(7f, live.effectTime);
            Assert.Equal(9f, live.timeToWait);
            Assert.Equal(new[] { "FLAG_THREE" }, host.SetFlagIds.ToArray());
            Assert.Same(flag, target.Components.Single());

            Assert.True(applier.Revert());
            ItemFlagValues restored = Assert.IsType<ItemFlagValues>(flag.Values);
            Assert.Equal("FLAG_ONE", restored.flagName);
            Assert.Equal(1f, restored.effectTime);
            Assert.Equal(2f, restored.timeToWait);
            Assert.Equal(new[] { "FLAG_ONE" }, host.SetFlagIds.ToArray());
            Assert.Same(flag, target.Components.Single());
            Assert.False(flag.Destroyed);
        }

        [Fact]
        public void DeletingAddingAndReplacingRelicItemFlagsLeavesNoStaleFlagAndRestoresTheVanillaFlag()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE01", isRelic: true);
            FakeItemComponent original = AddItemFlag(target, new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = Reveal,
                limitTime = false,
                effectTime = 1.5f,
            });
            host.Equip(target);
            var data = new InventoryItemData("RE01")
            {
                effectDeletions = [new ItemFlagValues { flagName = Reveal }],
                effectAdditions =
                [
                    new ItemFlagValues
                    {
                        effectType = ObjectEffect.EffectType.OnEquip,
                        flagName = "ADDED_FLAG",
                        limitTime = false,
                    },
                ],
            };
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            Assert.True(original.Destroyed);
            Assert.False(host.IsFlagSet(Reveal));
            Assert.Equal(new[] { "ADDED_FLAG" }, host.SetFlagIds.ToArray());
            FakeItemComponent added = Assert.Single(host.GetComponents(target).Cast<FakeItemComponent>());
            Assert.NotSame(original, added);
            Assert.Equal("ADDED_FLAG", Assert.IsType<ItemFlagValues>(added.Values).flagName);

            Assert.True(applier.Revert());
            Assert.True(added.Destroyed);
            Assert.False(host.IsFlagSet("ADDED_FLAG"));
            Assert.Equal(new[] { Reveal }, host.SetFlagIds.ToArray());
            // The pending-destruction handle remains visible in this pass by design;
            // the recreated component is the one live handle.
            FakeItemComponent recreated = Assert.Single(
                host.GetComponents(target).Cast<FakeItemComponent>().Where(c => !c.Destroyed));
            Assert.NotSame(original, recreated);
            Assert.False(recreated.Disabled);
            Assert.Equal(Reveal, Assert.IsType<ItemFlagValues>(recreated.Values).flagName);
            Assert.Equal(1.5f, Assert.IsType<ItemFlagValues>(recreated.Values).effectTime);
        }

        [Fact]
        public void AnAddedFlagOnAnUnequippedRelicIsClearedOnRevertEvenAfterALaterEquip()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE01", isRelic: true);
            AddItemFlag(target, new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = Reveal,
                limitTime = false,
            });
            var data = new InventoryItemData("RE01")
            {
                effectAdditions =
                [
                    new ItemFlagValues
                    {
                        effectType = ObjectEffect.EffectType.OnEquip,
                        flagName = "ADDED_FLAG",
                        limitTime = false,
                    },
                ],
            };
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            Assert.Empty(host.SetFlagIds);
            FakeItemComponent added = host.GetComponents(target).Cast<FakeItemComponent>().Single(component => !ReferenceEquals(component, target.Components[0]));
            Assert.False(added.Disabled);

            host.Equip(target);
            Assert.Equal(new[] { "ADDED_FLAG", Reveal }, host.SetFlagIds.OrderBy(x => x).ToArray());

            Assert.True(applier.Revert());
            Assert.True(added.Destroyed);
            Assert.Equal(new[] { Reveal }, host.SetFlagIds.ToArray());
            Assert.Single(host.GetComponents(target).Cast<FakeItemComponent>());
        }

        [Fact]
        public void AnOverrideOfAnAddedRelicItemFlagIsCleanedUpWithTheAddedComponent()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE01", isRelic: true);
            AddItemFlag(target, new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = Reveal,
                limitTime = false,
            });
            host.Equip(target);
            var data = new InventoryItemData("RE01")
            {
                effectAdditions =
                [
                    new ItemFlagValues
                    {
                        effectType = ObjectEffect.EffectType.OnEquip,
                        flagName = "ADDED_OLD",
                        limitTime = false,
                    },
                ],
                effectOverrides =
                [
                    Override(new ItemFlagValues { flagName = "ADDED_OLD" }, new ItemFlagValues
                    {
                        flagName = "ADDED_NEW",
                        effectTime = 4f,
                    }),
                ],
            };
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            Assert.Equal(new[] { "ADDED_NEW", Reveal }, host.SetFlagIds.OrderBy(x => x).ToArray());
            FakeItemComponent added = host.GetComponents(target).Cast<FakeItemComponent>().Single(component => component.Values is ItemFlagValues values && values.flagName == "ADDED_NEW");
            Assert.Equal(4f, Assert.IsType<ItemFlagValues>(added.Values).effectTime);

            Assert.True(applier.Revert());
            Assert.True(added.Destroyed);
            Assert.Equal(new[] { Reveal }, host.SetFlagIds.ToArray());
            Assert.Single(host.GetComponents(target).Cast<FakeItemComponent>());
            Assert.Equal(Reveal, Assert.IsType<ItemFlagValues>(target.Components[0].Values).flagName);
        }

        [Fact]
        public void AnItemFlagDeletedEarlierInTheSamePassIsNotAnOverrideTarget()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE01", isRelic: true);
            var originalValues = new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = Reveal,
                limitTime = false,
            };
            FakeItemComponent original = AddItemFlag(target, originalValues);
            // Unity removes destroyed components at end of frame. Model that window so the
            // override phase can see the deleted handle and must ignore it.
            original.PendingDestructionVisible = true;
            host.Equip(target);
            int callsBeforeApply = host.Calls.Count;
            var data = new InventoryItemData("RE01")
            {
                effectDeletions = [new ItemFlagValues { flagName = Reveal }],
                effectOverrides =
                [
                    Override(new ItemFlagValues { flagName = Reveal }, new ItemFlagValues
                    {
                        flagName = "MOD_ON_DELETED",
                        effectTime = 9f,
                    }),
                ],
            };
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            Assert.True(original.Destroyed);
            Assert.Equal(
                new[] { "disable:ItemFlag", "destroy:ItemFlag" },
                host.Calls.Skip(callsBeforeApply).ToArray());
            Assert.Same(originalValues, original.Values);
            Assert.Equal(Reveal, originalValues.flagName);
            Assert.Null(originalValues.effectTime);
            Assert.Contains(host.Diagnostics, diagnostic =>
                diagnostic.Contains("No live components matched")
                && diagnostic.Contains("effectOverrides[0]")
                && diagnostic.Contains(Reveal));
            Assert.False(host.IsFlagSet(Reveal));
            Assert.False(host.IsFlagSet("MOD_ON_DELETED"));

            Assert.True(applier.Revert());
            Assert.True(original.Destroyed);
            Assert.Same(originalValues, original.Values);
            // The pending-destruction handle remains visible in this pass by design;
            // the recreated component is the one live handle.
            FakeItemComponent recreated = Assert.Single(
                host.GetComponents(target).Cast<FakeItemComponent>().Where(c => !c.Destroyed));
            Assert.NotSame(original, recreated);
            Assert.False(recreated.Destroyed);
            ItemFlagValues restored = Assert.IsType<ItemFlagValues>(recreated.Values);
            Assert.Equal(Reveal, restored.flagName);
            Assert.Null(restored.effectTime);
            Assert.True(host.IsFlagSet(Reveal));
            Assert.False(host.IsFlagSet("MOD_ON_DELETED"));
        }

        [Fact]
        public void ARelicOverrideSurvivesRepeatedPassesAndReactivationWithoutMutatingTheDto()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE01", isRelic: true);
            ItemFlagValues original = new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = Reveal,
                limitTime = false,
                effectTime = 2f,
            };
            FakeItemComponent flag = AddItemFlag(target, original);
            host.Equip(target);
            InventoryItemData data = CreateOverridePatch("RE01",
                Override(new ItemFlagValues { flagName = Reveal }, new ItemFlagValues
                {
                    flagName = "MOD_REVEAL",
                    effectTime = 11f,
                }));
            string dtoBefore = Serialize(data);
            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            InventoryItemStatsPatch patch = CreateItemPatch("relic-override", data);
            session.Register(patch);
            session.SetActive(patch, true);

            session.RunItemPass();
            Assert.True(session.GetApplier(data).IsApplied);
            Assert.Equal("MOD_REVEAL", Assert.IsType<ItemFlagValues>(flag.Values).flagName);
            Assert.True(host.IsFlagSet("MOD_REVEAL"));
            Assert.False(host.IsFlagSet(Reveal));
            int callsAfterFirstPass = host.Calls.Count;
            Assert.Equal(dtoBefore, Serialize(data));

            session.RunItemPass();
            Assert.Equal(callsAfterFirstPass, host.Calls.Count);
            Assert.Single(target.Components);
            Assert.Same(flag, target.Components[0]);
            Assert.Equal("MOD_REVEAL", Assert.IsType<ItemFlagValues>(flag.Values).flagName);
            Assert.Equal(dtoBefore, Serialize(data));

            session.Deactivate(patch);
            Assert.False(session.GetApplier(data).IsApplied);
            Assert.Equal(Reveal, Assert.IsType<ItemFlagValues>(flag.Values).flagName);
            Assert.Equal(2f, Assert.IsType<ItemFlagValues>(flag.Values).effectTime);
            Assert.True(host.IsFlagSet(Reveal));
            Assert.False(host.IsFlagSet("MOD_REVEAL"));
            int callsAfterDeactivate = host.Calls.Count;
            session.RunItemPass();
            Assert.Equal(callsAfterDeactivate, host.Calls.Count);
            Assert.Equal(dtoBefore, Serialize(data));

            session.SetActive(patch, true);
            session.RunItemPass();
            Assert.True(session.GetApplier(data).IsApplied);
            Assert.Equal("MOD_REVEAL", Assert.IsType<ItemFlagValues>(flag.Values).flagName);
            Assert.Equal(11f, Assert.IsType<ItemFlagValues>(flag.Values).effectTime);
            Assert.True(host.IsFlagSet("MOD_REVEAL"));
            Assert.False(host.IsFlagSet(Reveal));
            Assert.Single(target.Components);
            Assert.Same(flag, target.Components[0]);
            Assert.Equal(dtoBefore, Serialize(data));
        }

        [Fact]
        public void AnEmptyNameIsWritableDataThatCanLaterOwnAFlagAndRevertToEmpty()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE03", isRelic: true);
            var original = new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = "",
            };
            FakeItemComponent flag = AddItemFlag(target, original);
            host.Equip(target);
            Assert.Empty(host.SetFlagIds);
            Assert.True(flag.IsApplied);

            InventoryItemData data = CreateOverridePatch("RE03",
                Override(new ItemFlagValues { flagName = "" }, new ItemFlagValues { flagName = "TEMP_FLAG" }));
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            Assert.Same(flag, Assert.Single(target.Components));
            Assert.Equal("TEMP_FLAG", Assert.IsType<ItemFlagValues>(flag.Values).flagName);
            Assert.True(host.IsFlagSet("TEMP_FLAG"));
            Assert.Equal(new[] { "TEMP_FLAG" }, host.SetFlagIds.ToArray());

            Assert.True(applier.Revert());
            Assert.Same(flag, Assert.Single(target.Components));
            Assert.Equal("", Assert.IsType<ItemFlagValues>(flag.Values).flagName);
            Assert.False(host.IsFlagSet("TEMP_FLAG"));
            Assert.Empty(host.SetFlagIds);
            Assert.True(flag.IsApplied);
        }

        [Fact]
        public void WritingAnEmptyNameClearsTheOldOwnedFlagAndRevertRestoresIt()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE01", isRelic: true);
            var original = new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = Reveal,
            };
            FakeItemComponent flag = AddItemFlag(target, original);
            host.Equip(target);
            Assert.True(host.IsFlagSet(Reveal));

            InventoryItemData data = CreateOverridePatch("RE01",
                Override(new ItemFlagValues { flagName = Reveal }, new ItemFlagValues { flagName = "" }));
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            Assert.Same(flag, Assert.Single(target.Components));
            Assert.Equal("", Assert.IsType<ItemFlagValues>(flag.Values).flagName);
            Assert.False(host.IsFlagSet(Reveal));
            Assert.Empty(host.SetFlagIds);
            Assert.True(flag.IsApplied);

            Assert.True(applier.Revert());
            Assert.Same(flag, Assert.Single(target.Components));
            Assert.Equal(Reveal, Assert.IsType<ItemFlagValues>(flag.Values).flagName);
            Assert.True(host.IsFlagSet(Reveal));
            Assert.Equal(new[] { Reveal }, host.SetFlagIds.ToArray());
        }

        private static FakeItemComponent AddItemFlag(FakeItemTarget target, ItemFlagValues values)
        {
            var component = new FakeItemComponent(typeof(ItemFlag)) { Values = values };
            target.Components.Add(component);
            return component;
        }

        private static ObjectEffectOverrideValues Override(ItemFlagValues match, ItemFlagValues values)
        {
            return new ObjectEffectOverrideValues { match = match, values = values };
        }

        private static InventoryItemData CreateOverridePatch(string itemId, params ObjectEffectOverrideValues[] overrides)
        {
            return new InventoryItemData(itemId) { effectOverrides = overrides.ToList() };
        }

        private static InventoryItemStatsPatch CreateItemPatch(string name, InventoryItemData data)
        {
            return new InventoryItemStatsPatch
            {
                name = name,
                activeType = BaseStatsPatch.ActiveType.Manually,
                statsPatches = [data],
            };
        }

        private static string Serialize(InventoryItemData data)
        {
            return JsonConvert.SerializeObject(data, Formatting.None, JsonSerializerSettingsFactory.CreateStatsPatchSettings());
        }

        private sealed class UnregisteredItemFlagValues : ItemFlagValues
        {
        }

        private sealed class UnregisteredObjectEffectValues : ObjectEffectValues
        {
        }
    }
}
