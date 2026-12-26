using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using System.Collections.Generic;
using System.Linq;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers deterministic deactivation and item conflicts: an immediate pass while a scene is loaded,
    /// a deferred pass before a level load, and the rule that one item is only ever patched once per pass.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class ItemConflictTests
    {
        private const string ItemId = "PR01";

        [Fact]
        public void DeactivateWhileASceneIsLoadedRevertsImmediately()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId);
            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            InventoryItemData data = CreateData(carryOnStart: true);
            InventoryItemStatsPatch patch = CreatePatch("immediate", data);
            session.Register(patch);
            session.SetActive(patch, true);
            session.RunItemPass();

            Assert.True(target.CarryOnStart);
            Assert.True(session.GetApplier(data).IsApplied);

            Assert.True(session.Deactivate(patch));

            Assert.False(session.IsActive(patch));
            Assert.False(session.GetApplier(data).IsApplied);
            Assert.False(target.CarryOnStart);
        }

        [Fact]
        public void DeactivateBeforeALevelLoadIsDeferredToTheNextPass()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId);
            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => false };
            InventoryItemData data = CreateData(carryOnStart: true);
            InventoryItemStatsPatch patch = CreatePatch("deferred", data);
            session.Register(patch);
            session.SetActive(patch, true);
            session.RunItemPass();

            Assert.False(session.Deactivate(patch));

            // Outside a scene the state is only recorded; the applied effects are still there
            Assert.False(session.IsActive(patch));
            Assert.True(session.GetApplier(data).IsApplied);
            Assert.True(target.CarryOnStart);

            // The next level load runs the pass and reverts deterministically
            session.RunItemPass();

            Assert.False(session.GetApplier(data).IsApplied);
            Assert.False(target.CarryOnStart);
        }

        [Fact]
        public void SecondActivePatchOnTheSameItemIsRejectedWithADiagnostic()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId);
            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            InventoryItemData firstData = CreateData(carryOnStart: true);
            InventoryItemData secondData = CreateData(carryOnStart: false);
            InventoryItemStatsPatch first = CreatePatch("first", firstData);
            InventoryItemStatsPatch second = CreatePatch("second", secondData);
            session.Register(first);
            session.Register(second);
            session.SetActive(first, true);
            session.SetActive(second, true);
            var conflicts = new List<string>();
            session.ReportConflict = conflicts.Add;

            session.RunItemPass();

            Assert.True(session.GetApplier(firstData).IsApplied);
            Assert.False(session.GetApplier(secondData).IsApplied);

            // No effect-level stacking: only the first patch added its effect
            Assert.Single(target.Components.Where(component => !component.Destroyed));
            Assert.Contains(conflicts, message =>
                message.Contains(ItemId) && message.Contains("first") && message.Contains("second"));
        }

        [Fact]
        public void RejectedPatchIsRetriedAndBecomesEligibleWhenTheEarlierPatchIsInactive()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId);
            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            InventoryItemData firstData = CreateData(carryOnStart: true);
            InventoryItemData secondData = CreateData(carryOnStart: false);
            InventoryItemStatsPatch first = CreatePatch("first", firstData);
            InventoryItemStatsPatch second = CreatePatch("second", secondData);
            session.Register(first);
            session.Register(second);
            session.SetActive(first, true);
            session.SetActive(second, true);
            session.ReportConflict = _ => { };

            session.RunItemPass();
            Assert.False(session.GetApplier(secondData).IsApplied);

            // Deactivating the owner frees the item in the same pass, so the retry succeeds
            session.Deactivate(first);

            Assert.False(session.GetApplier(firstData).IsApplied);
            Assert.True(session.GetApplier(secondData).IsApplied);
            Assert.Single(target.Components.Where(component => !component.Destroyed));
        }

        [Fact]
        public void TheSameItemListedTwiceInOnePatchIsRejected()
        {
            var host = new FakeItemPatchHost();
            host.AddTarget(ItemId);
            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            InventoryItemData firstData = CreateData(carryOnStart: true);
            InventoryItemData secondData = CreateData(carryOnStart: false);
            InventoryItemStatsPatch patch = CreatePatchWith("duplicate", [firstData, secondData]);
            session.Register(patch);
            session.SetActive(patch, true);
            var conflicts = new List<string>();
            session.ReportConflict = conflicts.Add;

            session.RunItemPass();

            Assert.True(session.GetApplier(firstData).IsApplied);
            Assert.False(session.GetApplier(secondData).IsApplied);
            Assert.Contains(conflicts, message => message.Contains("more than once"));
        }

        [Fact]
        public void TheNewOwnerAppliesAfterTheOldOneReverted()
        {
            // A patch that wins the item must not have its writes overwritten by the revert of the
            // patch that held the item in the previous pass
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId);

            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            InventoryItemData previousData = new InventoryItemData(ItemId)
            {
                inheritenceSettings = new BaseInventoryObjectValues { carryOnStart = true },
            };
            InventoryItemData winnerData = new InventoryItemData(ItemId)
            {
                inheritenceSettings = new BaseInventoryObjectValues
                {
                    carryOnStart = true,
                    preserveInNewGamePlus = true,
                },
            };
            InventoryItemStatsPatch winner = CreatePatch("winner", winnerData);
            InventoryItemStatsPatch previous = CreatePatch("previous", previousData);
            session.Register(winner);
            session.Register(previous);
            session.SetActive(previous, true);
            session.RunItemPass();

            Assert.True(session.GetApplier(previousData).IsApplied);
            Assert.True(target.CarryOnStart);

            // The earlier registered patch becomes active and claims the item from the applied one
            var conflicts = new List<string>();
            session.ReportConflict = conflicts.Add;
            session.SetActive(winner, true);
            session.RunItemPass();

            Assert.True(session.GetApplier(winnerData).IsApplied);
            Assert.False(session.GetApplier(previousData).IsApplied);
            // Both patches write carryOnStart, so the loser's revert used to run after the winner
            // applied and put its captured vanilla value back over the winner's write
            Assert.True(target.CarryOnStart);
            Assert.True(target.PreserveInNewGamePlus);
            Assert.Single(conflicts);
        }
        private static InventoryItemData CreateData(bool carryOnStart)
        {
            return new InventoryItemData(ItemId)
            {
                inheritenceSettings = new BaseInventoryObjectValues { carryOnStart = carryOnStart },
                effectAdditions = [new ItemFlagValues { flagName = "added" }],
            };
        }

        private static InventoryItemStatsPatch CreatePatch(string name, InventoryItemData data)
        {
            return CreatePatchWith(name, [data]);
        }

        private static InventoryItemStatsPatch CreatePatchWith(string name, List<InventoryItemData> data)
        {
            return new InventoryItemStatsPatch
            {
                name = name,
                activeType = BaseStatsPatch.ActiveType.Manually,
                statsPatches = data,
            };
        }
    }
}
