using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using System.Linq;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers the item patch application lifecycle through the applier: apply, reapply, revert,
    /// recreated targets, and the rule that applying never writes runtime state into the patch data.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class ItemPatchApplierTests
    {
        private const string ItemId = "PR01";

        [Fact]
        public void ApplyWritesInheritanceAndAddsEffects()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId);
            InventoryItemData data = CreatePatch();
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            Assert.True(applier.IsApplied);
            Assert.True(target.CarryOnStart);
            Assert.Contains(target.Components, component => !component.Destroyed && component.AppliedValues is ItemFlagValues);
        }

        [Fact]
        public void ApplyIsIdempotent()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId);
            var applier = new ItemPatchApplier(CreatePatch(), host);

            applier.Apply();
            int componentCount = target.Components.Count;
            int callCount = host.Calls.Count;

            Assert.True(applier.Apply());

            Assert.Equal(componentCount, target.Components.Count);
            Assert.Equal(callCount, host.Calls.Count);
        }

        [Fact]
        public void ApplyToMissingTargetReturnsFalse()
        {
            var host = new FakeItemPatchHost();
            var applier = new ItemPatchApplier(CreatePatch(), host);

            Assert.False(applier.Apply());
            Assert.False(applier.IsApplied);
        }

        [Fact]
        public void ApplyDoesNotMutateTheSerializedPatch()
        {
            var host = new FakeItemPatchHost();
            host.AddTarget(ItemId);
            InventoryItemData data = CreatePatch();
            var applier = new ItemPatchApplier(data, host);

            string before = Serialize(data);
            applier.Apply();
            applier.Revert();

            Assert.Equal(before, Serialize(data));
        }

        [Fact]
        public void RevertRemovesAddedEffectsAndRecreatesDeletedVanillaEffects()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId);
            var vanilla = new ItemFlagValues { flagName = "vanilla" };
            target.Components.Add(new FakeItemComponent(typeof(ItemFlag)) { Values = vanilla });

            var applier = new ItemPatchApplier(CreatePatch(), host);
            applier.Apply();

            FakeItemComponent deleted = target.Components[0];
            Assert.True(deleted.Destroyed);
            Assert.True(deleted.Disabled);

            Assert.True(applier.Revert());

            Assert.False(applier.IsApplied);
            FakeItemComponent recreated = target.Components.Last();
            Assert.Equal(typeof(ItemFlag), recreated.ScriptType);
            Assert.Same(vanilla, recreated.AppliedValues);
        }

        [Fact]
        public void RevertRestoresCapturedInheritanceAndPrayerValues()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId, isPrayer: true);
            target.CarryOnStart = false;
            target.PreserveInNewGamePlus = true;
            target.FervourCost = 50;
            target.EffectTime = 1f;

            InventoryItemData data = CreatePatch();
            data.inheritenceSettings = new BaseInventoryObjectValues { carryOnStart = true, preserveInNewGamePlus = false };
            data.fervourCost = 10;
            data.prayerDuration = 2.5f;

            var applier = new ItemPatchApplier(data, host);
            applier.Apply();

            Assert.True(target.CarryOnStart);
            Assert.False(target.PreserveInNewGamePlus);
            Assert.Equal(10, target.FervourCost);
            Assert.Equal(2.5f, target.EffectTime);

            Assert.True(applier.Revert());

            Assert.False(target.CarryOnStart);
            Assert.True(target.PreserveInNewGamePlus);
            Assert.Equal(50, target.FervourCost);
            Assert.Equal(1f, target.EffectTime);
        }

        [Fact]
        public void RevertOnlyRestoresTheInheritanceFieldsThePatchWrites()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId);
            target.CarryOnStart = false;
            target.PreserveInNewGamePlus = true;

            InventoryItemData data = CreatePatch();
            data.inheritenceSettings = new BaseInventoryObjectValues { carryOnStart = true };

            var applier = new ItemPatchApplier(data, host);
            applier.Apply();

            Assert.True(target.CarryOnStart);
            Assert.True(target.PreserveInNewGamePlus);

            applier.Revert();

            Assert.False(target.CarryOnStart);
            Assert.True(target.PreserveInNewGamePlus);
            Assert.DoesNotContain("write-preserve", host.Calls);
        }

        [Fact]
        public void RecreatedTargetClearsAppliedStateAndIsPatchedAgain()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget first = host.AddTarget(ItemId);
            var applier = new ItemPatchApplier(CreatePatch(), host);
            applier.Apply();

            host.RemoveTarget(ItemId);
            FakeItemTarget second = host.AddTarget(ItemId);
            var recreated = new FakeItemComponent(typeof(ItemFlag)) { Values = new ItemFlagValues { flagName = "vanilla" } };
            second.Components.Add(recreated);

            Assert.True(applier.Apply());

            Assert.True(second.CarryOnStart);
            Assert.True(recreated.Destroyed);
            Assert.All(first.Components, component => Assert.False(component.Destroyed));
        }

        [Fact]
        public void RevertAfterTheTargetWasRecreatedOnlyClearsAppliedState()
        {
            var host = new FakeItemPatchHost();
            host.AddTarget(ItemId);
            var applier = new ItemPatchApplier(CreatePatch(), host);
            applier.Apply();

            host.RemoveTarget(ItemId);
            FakeItemTarget second = host.AddTarget(ItemId);

            Assert.False(applier.Revert());

            Assert.False(applier.IsApplied);
            Assert.Empty(second.Components);
        }

        [Fact]
        public void ItemPassAppliesActivePatchesAndRevertsInactiveOnes()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId, isPrayer: true);
            var session = new PatchSession { Host = host };
            InventoryItemData data = CreatePatch();
            InventoryItemStatsPatch patch = CreateItemPatch("pass", data);
            session.Register(patch);
            session.SetActive(patch, true);

            session.RunItemPass();

            Assert.True(session.GetApplier(data).IsApplied);
            Assert.True(target.CarryOnStart);

            // A second pass must not add a duplicate component
            int componentCount = target.Components.Count;
            session.RunItemPass();

            Assert.True(session.GetApplier(data).IsApplied);
            Assert.Equal(componentCount, target.Components.Count);

            session.SetActive(patch, false);
            session.RunItemPass();

            Assert.False(session.GetApplier(data).IsApplied);
            Assert.False(target.CarryOnStart);
        }

        [Fact]
        public void PassSettlesEffectTimeOnceAndAnExplicitDurationWins()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId, isPrayer: true);
            target.EffectTime = 1f;
            target.RecomputedEffectTime = 1.5f;

            var session = new PatchSession { Host = host };
            var explicitData = new InventoryItemData(ItemId) { prayerDuration = 3f };
            var plainData = new InventoryItemData(ItemId);
            InventoryItemStatsPatch explicitPatch = CreateItemPatch("explicit", explicitData);
            InventoryItemStatsPatch plainPatch = CreateItemPatch("plain", plainData);
            session.Register(explicitPatch);
            session.Register(plainPatch);
            session.SetActive(explicitPatch, true);
            session.SetActive(plainPatch, true);

            session.RunItemPass();

            // The explicit prayerDuration wins over the recomputed 1.5
            Assert.Equal(3f, target.EffectTime);

            session.SetActive(explicitPatch, false);
            session.RunItemPass();

            // Revert restored the vanilla 1, then the pass settled it to the recomputed value
            Assert.Equal(1.5f, target.EffectTime);
        }

        private static InventoryItemData CreatePatch()
        {
            return new InventoryItemData(ItemId)
            {
                inheritenceSettings = new BaseInventoryObjectValues { carryOnStart = true },
                effectDeletions = [new ItemFlagValues { flagName = "vanilla" }],
                effectAdditions = [new ItemFlagValues { flagName = "added" }],
            };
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
    }
}
