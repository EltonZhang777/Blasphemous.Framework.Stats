using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
using Framework.Inventory;
using Gameplay.GameControllers.Entities;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Linq;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// End-to-end coverage of the item patch boundary: a serialized patch goes through the registry,
    /// the session, the applier and the prayer hit spec in one pass. The host is the plain-data fake,
    /// so this proves the wiring, not the Unity component lifecycle.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class ItemPatchLifecycleScenarioTests
    {
        [Fact]
        public void ASerializedPatchDrivesTheApplyTheSpecAndTheRevert()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("PR07", isPrayer: true);
            target.FervourCost = 40;
            target.EffectTime = 2f;
            target.RecomputedEffectTime = 2f;
            var vanillaBeam = new PenitentLightBeamEffectValues { penitentColorWhileCasting = "#000000FF" };
            target.Components.Add(new FakeItemComponent(typeof(PenitentLightBeamEffect)) { Values = vanillaBeam });

            // The patch is serialized and read back so the registry's $type wiring is part of the test
            InventoryItemData data = SerializeAndReadBack(new InventoryItemData("PR07")
            {
                fervourCost = 10,
                inheritenceSettings = new BaseInventoryObjectValues { preserveInNewGamePlus = true },
                effectAdditions =
                [
                    new PenitentMultishotEffectValues { beamsCount = 4, delayBetweenHitsSeconds = 0.2f },
                ],
                effectDeletions = [new PenitentLightBeamEffectValues { penitentColorWhileCasting = "#000000FF" }],
            });

            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            InventoryItemStatsPatch patch = CreateItemPatch("pr07", data);
            session.Register(patch);
            session.SetActive(patch, true);

            session.RunItemPass();

            // Registry: the JSON $type resolves to the game script type the host is asked to add
            Assert.Contains(target.Components, x => !x.Destroyed && x.ScriptType == typeof(PenitentMultishotEffect));
            // Applier: the inheritance and fervour writes, and the deletion, reached the target
            Assert.True(target.PreserveInNewGamePlus);
            Assert.Equal(10, target.FervourCost);
            Assert.True(host.Calls.Contains("destroy:PenitentLightBeamEffect"));
            // Prayer hit spec: the addition is aggregated for the patched prayer only
            Assert.True(session.PrayerSpec.PR07.IsActive());
            Assert.Equal(4, session.PrayerSpec.PR07BeamsCount);
            Assert.Equal(0.2f, session.PrayerSpec.PR07DelayBetweenHitsSeconds);
            Assert.False(session.PrayerSpec.PR03.IsActive());

            session.Deactivate(patch);

            // Deactivation ran the pass immediately, because a game scene is loaded
            Assert.False(session.GetApplier(data).IsApplied);
            Assert.DoesNotContain(target.Components, x => !x.Destroyed && x.ScriptType == typeof(PenitentMultishotEffect));
            Assert.False(target.PreserveInNewGamePlus);
            Assert.Equal(40, target.FervourCost);
            Assert.False(session.PrayerSpec.PR07.IsActive());
            // The deleted vanilla effect is recreated from its serialized values
            Assert.Contains(target.Components, x => !x.Destroyed && x.ScriptType == typeof(PenitentLightBeamEffect));
        }

        [Fact]
        public void AlliedCherubPatchAddsDeletesAndRecreatesTheExactCherubScriptAcrossRepeatedCycles()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("PR05", isPrayer: true);
            PrayerAlliedCherubEffectValues vanillaValues = CreateVanillaAlliedCherubValues();
            var vanilla = new FakeItemComponent(typeof(PrayerAlliedCherubEffect)) { Values = vanillaValues };
            target.Components.Add(vanilla);

            PrayerAlliedCherubEffectValues addedValues = CreateAddedAlliedCherubValues();
            InventoryItemData data = SerializeAndReadBack(new InventoryItemData("PR05")
            {
                effectAdditions =
                [
                    new PrayerAlliedCherubEffectValues
                    {
                        effectType = addedValues.effectType,
                        abilityName = addedValues.abilityName,
                        limitTime = addedValues.limitTime,
                        effectTime = addedValues.effectTime,
                        percentToExecute = addedValues.percentToExecute,
                        statType = addedValues.statType,
                        value = addedValues.value,
                        multiplier = addedValues.multiplier,
                    },
                ],
                effectDeletions =
                [
                    new PrayerAlliedCherubEffectValues { abilityName = "allied-cherub-vanilla" },
                ],
            });
            Assert.IsType<PrayerAlliedCherubEffectValues>(Assert.Single(data.effectAdditions));
            Assert.IsType<PrayerAlliedCherubEffectValues>(Assert.Single(data.effectDeletions));

            var applier = new ItemPatchApplier(data, host);
            for (int cycle = 0; cycle < 3; cycle++)
            {
                Assert.True(applier.Apply());

                FakeItemComponent added = Assert.Single(target.Components.Where(component => !component.Destroyed));
                Assert.NotSame(vanilla, added);
                Assert.Equal(typeof(PrayerAlliedCherubEffect), added.ScriptType);
                var applied = Assert.IsType<PrayerAlliedCherubEffectValues>(added.AppliedValues);
                Assert.Equal("allied-cherub-added", applied.abilityName);
                Assert.Equal(12f, applied.effectTime);
                Assert.Equal(2f, applied.value);
                Assert.Equal(1.5f, applied.multiplier);
                Assert.Equal(EntityStats.StatsTypes.AttackSpeed, applied.statType);
                Assert.True(vanilla.Destroyed);
                Assert.True(vanilla.Disabled);

                Assert.True(applier.Revert());

                FakeItemComponent restored = Assert.Single(target.Components.Where(component => !component.Destroyed));
                Assert.NotSame(vanilla, restored);
                Assert.NotSame(added, restored);
                Assert.Equal(typeof(PrayerAlliedCherubEffect), restored.ScriptType);
                Assert.Same(vanillaValues, restored.AppliedValues);
                var restoredValues = Assert.IsType<PrayerAlliedCherubEffectValues>(restored.AppliedValues);
                Assert.Equal("allied-cherub-vanilla", restoredValues.abilityName);
                Assert.Equal(15f, restoredValues.effectTime);
                Assert.Equal(1f, restoredValues.multiplier);
                Assert.True(added.Destroyed);
            }

            // Every creation used the exact Allied Cherub script; no base stat script was substituted.
            Assert.Equal(6, host.Calls.Count(call => call == "add:PrayerAlliedCherubEffect"));
            Assert.DoesNotContain(host.Calls, call => call.Contains("ObjectEffect_Stat"));
        }

        [Fact]
        public void AlliedCherubPatchRecreatesTheExactCherubScriptOnARecreatedTarget()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget first = host.AddTarget("PR05", isPrayer: true);
            var firstVanilla = new FakeItemComponent(typeof(PrayerAlliedCherubEffect)) { Values = CreateVanillaAlliedCherubValues() };
            first.Components.Add(firstVanilla);
            InventoryItemData data = new InventoryItemData("PR05")
            {
                effectDeletions =
                [
                    new PrayerAlliedCherubEffectValues { abilityName = "allied-cherub-vanilla" },
                ],
                effectAdditions =
                [
                    new PrayerAlliedCherubEffectValues
                    {
                        effectType = ObjectEffect.EffectType.OnUse,
                        abilityName = "allied-cherub-vanilla",
                        limitTime = true,
                        effectTime = 12f,
                        percentToExecute = 100,
                        statType = EntityStats.StatsTypes.AttackSpeed,
                        value = 2f,
                        multiplier = 1.5f,
                    },
                ],
            };
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            FakeItemComponent firstAdded = Assert.Single(first.Components.Where(component => !component.Destroyed));
            Assert.Equal(typeof(PrayerAlliedCherubEffect), firstAdded.ScriptType);

            host.RemoveTarget("PR05");
            FakeItemTarget second = host.AddTarget("PR05", isPrayer: true);
            PrayerAlliedCherubEffectValues secondVanillaValues = CreateVanillaAlliedCherubValues();
            secondVanillaValues.effectTime = 14f;
            var secondVanilla = new FakeItemComponent(typeof(PrayerAlliedCherubEffect)) { Values = secondVanillaValues };
            second.Components.Add(secondVanilla);

            Assert.True(applier.Apply());

            // The replaced target is left alone; the recreated target gets the exact addition.
            Assert.False(firstAdded.Destroyed);
            Assert.True(firstVanilla.Destroyed);
            Assert.True(secondVanilla.Destroyed);
            Assert.True(secondVanilla.Disabled);
            FakeItemComponent secondAdded = Assert.Single(second.Components.Where(component => !component.Destroyed));
            Assert.Equal(typeof(PrayerAlliedCherubEffect), secondAdded.ScriptType);
            Assert.Equal(12f, Assert.IsType<PrayerAlliedCherubEffectValues>(secondAdded.AppliedValues).effectTime);

            Assert.True(applier.Revert());

            FakeItemComponent restored = Assert.Single(second.Components.Where(component => !component.Destroyed));
            Assert.NotSame(secondVanilla, restored);
            Assert.Equal(typeof(PrayerAlliedCherubEffect), restored.ScriptType);
            Assert.Same(secondVanillaValues, restored.AppliedValues);
            var restoredValues = Assert.IsType<PrayerAlliedCherubEffectValues>(restored.AppliedValues);
            Assert.Equal(14f, restoredValues.effectTime);
            Assert.Equal(1f, restoredValues.multiplier);
            Assert.True(secondAdded.Destroyed);
        }

        [Fact]
        public void AConflictingPatchIsReportedAndTakesOverOnceTheFirstIsDeactivated()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("PR09", isPrayer: true);
            target.Components.Add(new FakeItemComponent(typeof(PenitentDivineLightEffect))
            {
                Values = new PenitentDivineLightEffectValues { totalPrayerDuration = 1f },
            });

            var conflicts = new List<string>();
            var session = new PatchSession
            {
                Host = host,
                IsGameSceneLoaded = () => true,
                ReportConflict = conflicts.Add,
            };
            InventoryItemData firstData = new InventoryItemData("PR09")
            {
                effectAdditions = [new PenitentDivineLightEffectValues { totalPrayerDuration = 2f }],
            };
            InventoryItemData secondData = new InventoryItemData("PR09")
            {
                effectAdditions = [new PenitentDivineLightEffectValues { totalPrayerDuration = 9f }],
            };
            InventoryItemStatsPatch first = CreateItemPatch("first", firstData);
            InventoryItemStatsPatch second = CreateItemPatch("second", secondData);
            session.Register(first);
            session.Register(second);
            session.SetActive(first, true);
            session.SetActive(second, true);

            session.RunItemPass();

            // The first patch in registration order wins, and the spec follows the applied patch
            Assert.True(session.GetApplier(firstData).IsApplied);
            Assert.False(session.GetApplier(secondData).IsApplied);
            Assert.Equal(2f, session.PrayerSpec.PR09TotalPrayerDuration);

            string conflict = Assert.Single(conflicts);
            Assert.Contains("PR09", conflict);
            Assert.Contains("first", conflict);
            Assert.Contains("second", conflict);

            session.Deactivate(first);

            // The rejected patch is retried and applies once the conflict is gone
            Assert.True(session.GetApplier(secondData).IsApplied);
            Assert.Equal(9f, session.PrayerSpec.PR09TotalPrayerDuration);
            // The vanilla effect survives and exactly one mod-added effect carries the patch values
            Assert.Single(target.Components.Where(x => !x.Destroyed && x.AppliedValues != null));
        }

        [Fact]
        public void ReapplyingThroughTheSessionIsIdempotent()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RB01");
            target.Components.Add(new FakeItemComponent(typeof(ItemFlag))
            {
                Values = new ItemFlagValues { flagName = "vanilla" },
            });
            InventoryItemData data = new InventoryItemData("RB01")
            {
                effectAdditions = [new ItemFlagValues { flagName = "added" }],
            };
            string before = Serialize(data);

            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            InventoryItemStatsPatch patch = CreateItemPatch("bead", data);
            session.Register(patch);
            session.SetActive(patch, true);

            session.RunItemPass();
            int appliedComponentCount = LiveComponentCount(target);

            // A second pass must not add a duplicate mod component
            session.RunItemPass();

            Assert.Equal(appliedComponentCount, LiveComponentCount(target));
            Assert.True(session.GetApplier(data).IsApplied);

            session.Deactivate(patch);

            Assert.False(session.GetApplier(data).IsApplied);
            Assert.Equal(1, LiveComponentCount(target));

            // A second deactivation leaves the state alone, and reactivating applies exactly once
            Assert.True(session.Deactivate(patch));
            Assert.False(session.GetApplier(data).IsApplied);
            Assert.Equal(1, LiveComponentCount(target));

            session.SetActive(patch, true);
            session.RunItemPass();

            Assert.Equal(appliedComponentCount, LiveComponentCount(target));
            Assert.True(session.GetApplier(data).IsApplied);

            // Applying and reverting never rewrote the serialized patch
            Assert.Equal(before, Serialize(data));
        }

        [Fact]
        public void SerializedPrayerMetadataAppliesExportsAndRevertsWithoutTouchingDecipherProgress()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("PR01", isPrayer: true);
            target.PrayerType = Prayer.PrayerType.Thanksgiving;
            target.DecipherMax = 3;
            target.CurrentDecipher = 1;
            target.FervourCost = 40;
            target.EffectTime = 2f;
            target.RecomputedEffectTime = 2f;
            target.PrayerDurationAddition = 5f;
            target.Components.Add(new FakeItemComponent(typeof(Prayer)));

            InventoryItemData data = SerializeAndReadBack(new InventoryItemData("PR01")
            {
                prayerType = Prayer.PrayerType.Hymn,
                decipherMax = 6,
                prayerDuration = 7f,
            });
            Assert.Equal(Prayer.PrayerType.Hymn, data.prayerType);
            Assert.Equal(6, data.decipherMax);

            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            InventoryItemStatsPatch patch = CreateItemPatch("pr01", data);
            session.Register(patch);

            Assert.True(session.Activate(patch));

            Assert.True(session.GetApplier(data).IsApplied);
            Assert.Equal(Prayer.PrayerType.Hymn, target.PrayerType);
            Assert.Equal(6, target.DecipherMax);
            Assert.Equal(7f, target.EffectTime);
            Assert.Equal(1, target.CurrentDecipher);
            Assert.Equal(0, target.AddDecipherCallCount);
            Assert.Equal(5f, target.PrayerDurationAddition);
            Assert.Equal(12f, NativeCastDuration(target));

            data.GetValueFrom(target, host);
            Assert.Equal(Prayer.PrayerType.Hymn, data.prayerType);
            Assert.Equal(6, data.decipherMax);

            // Native progression while the patch is active stays game-owned and uses the patched cap.
            target.AddDecipher(3);
            Assert.Equal(4, target.CurrentDecipher);
            Assert.Equal(1, target.AddDecipherCallCount);

            Assert.True(session.Deactivate(patch));

            Assert.False(session.GetApplier(data).IsApplied);
            Assert.Equal(Prayer.PrayerType.Thanksgiving, target.PrayerType);
            Assert.Equal(3, target.DecipherMax);
            Assert.Equal(40, target.FervourCost);
            Assert.Equal(2f, target.EffectTime);
            // Restoring the lower native cap does not reset or clamp persisted progress.
            Assert.Equal(4, target.CurrentDecipher);
            Assert.Equal(1, target.AddDecipherCallCount);
            Assert.Equal(5f, target.PrayerDurationAddition);
            Assert.Equal(7f, NativeCastDuration(target));

            // A later native AddDecipher call still clamps against the restored cap.
            target.AddDecipher(2);
            Assert.Equal(3, target.CurrentDecipher);
            Assert.Equal(2, target.AddDecipherCallCount);
        }

        private static float NativeCastDuration(FakeItemTarget target)
        {
            return target.EffectTime > 0f ? target.EffectTime + target.PrayerDurationAddition : 0f;
        }

        private static int LiveComponentCount(FakeItemTarget target)
        {
            return target.Components.Count(x => !x.Destroyed);
        }

        private static PrayerAlliedCherubEffectValues CreateVanillaAlliedCherubValues()
        {
            return new PrayerAlliedCherubEffectValues
            {
                effectType = ObjectEffect.EffectType.OnUse,
                abilityName = "allied-cherub-vanilla",
                limitTime = true,
                effectTime = 15f,
                percentToExecute = 100,
                statType = EntityStats.StatsTypes.AttackSpeed,
                value = 0f,
                multiplier = 1f,
            };
        }

        private static PrayerAlliedCherubEffectValues CreateAddedAlliedCherubValues()
        {
            return new PrayerAlliedCherubEffectValues
            {
                effectType = ObjectEffect.EffectType.OnUse,
                abilityName = "allied-cherub-added",
                limitTime = true,
                effectTime = 12f,
                percentToExecute = 100,
                statType = EntityStats.StatsTypes.AttackSpeed,
                value = 2f,
                multiplier = 1.5f,
            };
        }

        private static InventoryItemData SerializeAndReadBack(InventoryItemData data)
        {
            string json = Serialize(data);
            return JsonConvert.DeserializeObject<InventoryItemData>(
                json,
                JsonSerializerSettingsFactory.CreateStatsPatchSettings())!;
        }

        private static string Serialize(InventoryItemData data)
        {
            return JsonConvert.SerializeObject(data, Formatting.None, JsonSerializerSettingsFactory.CreateStatsPatchSettings());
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
    }
}
