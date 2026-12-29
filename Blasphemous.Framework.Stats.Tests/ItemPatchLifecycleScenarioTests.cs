using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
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
            // This scenario covers the unchanged legacy item-patch contract for a non-bead item.
            // Bead apply/reconcile/revert idempotence is covered against the real BeadRuntime in
            // BeadRuntimeTests and BeadSessionIntegrationTests.
            FakeItemTarget target = host.AddTarget("RE01");
            target.Components.Add(new FakeItemComponent(typeof(ItemFlag))
            {
                Values = new ItemFlagValues { flagName = "vanilla" },
            });
            InventoryItemData data = new InventoryItemData("RE01")
            {
                effectAdditions = [new ItemFlagValues { flagName = "added" }],
            };
            string before = Serialize(data);

            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            InventoryItemStatsPatch patch = CreateItemPatch("non-bead", data);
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

        private static int LiveComponentCount(FakeItemTarget target)
        {
            return target.Components.Count(x => !x.Destroyed);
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
