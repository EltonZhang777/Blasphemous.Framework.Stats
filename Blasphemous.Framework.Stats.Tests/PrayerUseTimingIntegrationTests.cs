using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.ItemExtensions;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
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
    /// Exercises an actually mounted, tracked prayer-use host through the plain-data Items runtime
    /// and the existing Prayer timing pass. The fake Items base mirrors the pinned Items configuration,
    /// including its separate getter reread when configuring a host; this is automated seam coverage,
    /// not Unity or gameplay verification.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class PrayerUseTimingIntegrationTests : IDisposable
    {
        private readonly FakeVanillaItemEffectRuntime _runtime = new();
        private readonly List<string> _diagnostics = new();

        public PrayerUseTimingIntegrationTests()
        {
            VanillaItemEffectRegistry.InstallForTests(_runtime, _diagnostics.Add);
        }

        public void Dispose()
        {
            VanillaItemEffectRegistry.ResetForTests();
        }

        [Fact]
        public void MountedPrayerUseHostIsIncludedInRuntimeMaximumUntilItsHostIsPendingDestruction()
        {
            var timing = new FakeItemPatchHost();
            FakeItemTarget target = timing.AddTarget("PR01", isPrayer: true);
            target.EffectTime = 0.5f;
            target.RecomputedEffectTime = 0f;
            var vanillaValues = new ObjectEffectValues
            {
                abilityName = "json-vanilla-onuse",
                effectType = ObjectEffect.EffectType.OnUse,
                limitTime = true,
                effectTime = 1.25f,
            };
            target.Components.Add(new FakeItemComponent(typeof(ObjectEffect))
            {
                Values = vanillaValues,
                EffectType = ObjectEffect.EffectType.OnUse,
                LimitTime = true,
                EffectTime = 1.25f,
            });
            var author = new RecordingPrayerUseEffect
            {
                EffectTimeValue = 3.5f,
                UsePrayerDurationModifierValue = true,
            };
            FakeVanillaItemEffectHost mounted = MountPrayerAuthor("PR01", author, target);
            var data = new InventoryItemData("PR01");
            var session = new PatchSession { Host = timing };
            InventoryItemStatsPatch patch = CreateItemPatch("timing", data);
            session.Register(patch);
            session.SetActive(patch, true);

            Assert.Contains(target.Components, component => ReferenceEquals(component, mounted));
            Assert.True(timing.IsTrackedEffect(mounted));
            Assert.True(TrackedEffectHostRegistry<FakeItemComponent>.IsTracked(mounted));
            Assert.Equal(ObjectEffect.EffectType.OnUse, mounted.PrayerUseConfiguration!.effectType);
            Assert.True(mounted.PrayerUseConfiguration.limitTime);
            Assert.Equal(3.5f, mounted.PrayerUseConfiguration.effectTime);
            Assert.True(mounted.PrayerUseConfiguration.usePrayerDurationAddition);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            // Once each for Stats validation and once each for the fake Items host's configuration reread.
            Assert.Equal(2, author.EffectTimeReads);
            Assert.Equal(2, author.UsePrayerDurationModifierReads);

            session.RunItemPass();

            Assert.True(session.GetApplier(data).IsApplied);
            Assert.Equal(3.5f, target.EffectTime);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.Equal(2, author.EffectTimeReads);
            Assert.Equal(2, author.UsePrayerDurationModifierReads);

            // The mounted host is quarantined from JSON before export, but its active timing still counts.
            data.GetValueFrom(target, timing);
            Assert.Single(data.vanillaEffects);
            Assert.Same(vanillaValues, data.vanillaEffects[0]);
            Assert.Equal(0, mounted.ReadCount);

            // The external teardown announces pending destruction on the live host. It is no longer
            // active timing, while provenance still quarantines it until the engine destroys it.
            NotifyMountedHostPendingDestruction(mounted);
            Assert.True(TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsPendingDestruction(mounted));
            Assert.True(TrackedEffectHostRegistry<FakeItemComponent>.IsPendingDestruction(mounted));
            Assert.False(mounted.Destroyed);

            session.RunItemPass();

            Assert.Equal(1.25f, target.EffectTime);
            Assert.False(mounted.Destroyed);
            Assert.False(mounted.Disabled);
            Assert.True(timing.IsTrackedEffect(mounted));
            Assert.Null(mounted.AppliedValues);
            Assert.Equal(0, mounted.ReadCount);
            Assert.Equal(3.5f, mounted.PrayerUseConfiguration.effectTime);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.Equal(2, author.EffectTimeReads);
            Assert.Equal(2, author.UsePrayerDurationModifierReads);
            Assert.DoesNotContain(timing.Calls, call => call.Contains(nameof(ObjectEffect)));
        }

        [Fact]
        public void ExplicitPrayerDurationStillWinsAndRevertRecomputesIncludingTheMountedHost()
        {
            var timing = new FakeItemPatchHost();
            FakeItemTarget target = timing.AddTarget("PR01", isPrayer: true);
            target.EffectTime = 1f;
            target.RecomputedEffectTime = 0f;
            var author = new RecordingPrayerUseEffect
            {
                EffectTimeValue = 4f,
                UsePrayerDurationModifierValue = true,
            };
            FakeVanillaItemEffectHost mounted = MountPrayerAuthor("PR01", author, target);
            var data = new InventoryItemData("PR01") { prayerDuration = 2.5f };
            var session = new PatchSession { Host = timing };
            InventoryItemStatsPatch patch = CreateItemPatch("explicit", data);
            session.Register(patch);
            session.SetActive(patch, true);

            session.RunItemPass();

            // Explicit JSON duration wins even though the active mounted host is longer.
            Assert.Equal(2.5f, target.EffectTime);
            Assert.False(mounted.Destroyed);
            Assert.False(mounted.Disabled);
            Assert.Null(mounted.AppliedValues);
            Assert.Equal(0, mounted.ReadCount);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.Equal(2, author.EffectTimeReads);
            Assert.Equal(2, author.UsePrayerDurationModifierReads);
            Assert.DoesNotContain(timing.Calls, call => call.Contains(nameof(ObjectEffect)));

            session.SetActive(patch, false);
            session.RunItemPass();

            // Revert restored the vanilla duration, then the existing pass recomputed the maximum.
            Assert.Equal(4f, target.EffectTime);
            Assert.False(mounted.Destroyed);
            Assert.False(mounted.Disabled);
            Assert.Null(mounted.AppliedValues);
            Assert.Equal(0, mounted.ReadCount);
            Assert.Contains(target.Components, component => ReferenceEquals(component, mounted));
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.Equal(2, author.EffectTimeReads);
            Assert.Equal(2, author.UsePrayerDurationModifierReads);
            Assert.DoesNotContain(timing.Calls, call => call.Contains(nameof(ObjectEffect)));
        }

        [Fact]
        public void MountedHostIsOmittedFromSnapshotsExportAndDeletionAndSurvivesJsonRevert()
        {
            var timing = new FakeItemPatchHost();
            FakeItemTarget target = timing.AddTarget("PR09", isPrayer: true);
            target.EffectTime = 0.5f;
            target.RecomputedEffectTime = 0f;
            var vanillaValues = new ObjectEffectValues
            {
                abilityName = "json-vanilla-onuse",
                effectType = ObjectEffect.EffectType.OnUse,
                limitTime = true,
                effectTime = 0.75f,
            };
            target.Components.Add(new FakeItemComponent(typeof(ObjectEffect))
            {
                Values = vanillaValues,
                EffectType = ObjectEffect.EffectType.OnUse,
                LimitTime = true,
                EffectTime = 0.75f,
            });
            var author = new RecordingPrayerUseEffect
            {
                EffectTimeValue = 3.25f,
                UsePrayerDurationModifierValue = true,
            };
            FakeVanillaItemEffectHost mounted = MountPrayerAuthor("PR09", author, target);
            // A marker in the fake host's mapped values makes any leaked export observable.
            mounted.MappedValues.abilityName = "mounted-author-prayer-use-only";
            var deletionMatchingMappedHost = new ObjectEffectValues
            {
                effectType = ObjectEffect.EffectType.OnUse,
                limitTime = true,
                effectTime = 3.25f,
                onlyWhenUsingPrayer = true,
                useWhenCastingPrayer = true,
                usePrayerDurationAddition = true,
            };
            var jsonAddition = new ItemFlagValues { flagName = "added-by-json" };
            var data = new InventoryItemData("PR09")
            {
                effectDeletions = [deletionMatchingMappedHost],
                effectAdditions = [jsonAddition],
            };

            // Snapshot/export reads only the unmanaged vanilla component.
            data.GetValueFrom(target, timing);
            Assert.Single(data.vanillaEffects);
            Assert.Same(vanillaValues, data.vanillaEffects[0]);
            Assert.DoesNotContain(data.vanillaEffects, values => ReferenceEquals(values, mounted.Values));
            string json = Serialize(data);
            Assert.Contains("json-vanilla-onuse", json);
            Assert.DoesNotContain("mounted-author-prayer-use-only", json);
            Assert.Equal(0, mounted.ReadCount);
            Assert.True(timing.IsTrackedEffect(mounted));

            // A direct snapshot request is also refused without touching the host.
            Assert.Null(timing.ReadEffectValues(mounted));
            Assert.Equal(0, mounted.ReadCount);
            Assert.NotEmpty(timing.Diagnostics);
            Assert.All(timing.Diagnostics, diagnostic => Assert.Contains("tracked", diagnostic.ToLowerInvariant()));

            var session = new PatchSession { Host = timing };
            InventoryItemStatsPatch patch = CreateItemPatch("deletion", data);
            session.Register(patch);
            session.SetActive(patch, true);

            session.RunItemPass();

            // The deletion conditions describe the mapped host exactly. Provenance skips it first;
            // the unrelated vanilla component and the JSON-added flag follow the ordinary path.
            Assert.True(session.GetApplier(data).IsApplied);
            Assert.False(mounted.Destroyed);
            Assert.False(mounted.Disabled);
            Assert.Null(mounted.AppliedValues);
            Assert.Equal(0, mounted.ReadCount);
            Assert.Equal("mounted-author-prayer-use-only", mounted.MappedValues.abilityName);
            Assert.Equal(3.25f, mounted.MappedValues.effectTime);
            Assert.Contains(target.Components, component => ReferenceEquals(component, mounted));
            Assert.Contains(target.Components, component => !component.Destroyed
                && ReferenceEquals(component.Values, vanillaValues));
            Assert.Contains(target.Components, component => !component.Destroyed
                && component.ScriptType == typeof(ItemFlag) && ReferenceEquals(component.AppliedValues, jsonAddition));
            Assert.DoesNotContain(timing.Calls, call => call.Contains(nameof(ObjectEffect)));
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.Equal(2, author.EffectTimeReads);
            Assert.Equal(2, author.UsePrayerDurationModifierReads);
            Assert.Equal(3.25f, target.EffectTime);

            session.SetActive(patch, false);
            session.RunItemPass();

            // Revert removed only JSON-owned state; the mounted host is still the same live instance.
            Assert.False(session.PrayerSpec.PR09.IsActive());
            Assert.False(mounted.Destroyed);
            Assert.False(mounted.Disabled);
            Assert.Null(mounted.AppliedValues);
            Assert.Equal(0, mounted.ReadCount);
            Assert.Equal("mounted-author-prayer-use-only", mounted.MappedValues.abilityName);
            Assert.Equal(3.25f, mounted.MappedValues.effectTime);
            List<FakeItemComponent> surviving = target.Components.Where(component => !component.Destroyed).ToList();
            Assert.Equal(2, surviving.Count);
            Assert.Contains(mounted, surviving);
            Assert.Contains(surviving, component => ReferenceEquals(component.Values, vanillaValues));
            Assert.DoesNotContain(target.Components, component => !component.Destroyed
                && component.ScriptType == typeof(ItemFlag));
            Assert.Equal(1, timing.Calls.Count(call => call == "add:ItemFlag"));
            Assert.Equal(1, timing.Calls.Count(call => call == "destroy:ItemFlag"));
            Assert.DoesNotContain(timing.Calls, call => call.Contains(nameof(ObjectEffect)));
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.Equal(3.25f, target.EffectTime);
        }

        [Fact]
        public void DeletionConditionsMatchingTheMappedHostDeleteOnlyAnUntrackedTwinAndRevertRecreatesThatTwin()
        {
            var timing = new FakeItemPatchHost();
            FakeItemTarget target = timing.AddTarget("PR01", isPrayer: true);
            target.EffectTime = 0.5f;
            target.RecomputedEffectTime = 0f;
            var author = new RecordingPrayerUseEffect
            {
                EffectTimeValue = 3.25f,
                UsePrayerDurationModifierValue = true,
            };
            FakeVanillaItemEffectHost mounted = MountPrayerAuthor("PR01", author, target);
            var twinValues = new ObjectEffectValues
            {
                effectType = ObjectEffect.EffectType.OnUse,
                limitTime = true,
                effectTime = 3.25f,
                onlyWhenUsingPrayer = true,
                useWhenCastingPrayer = true,
                usePrayerDurationAddition = true,
            };
            var untrackedTwin = new FakeItemComponent(typeof(ObjectEffect))
            {
                Values = twinValues,
                EffectType = ObjectEffect.EffectType.OnUse,
                LimitTime = true,
                EffectTime = 3.25f,
            };
            target.Components.Add(untrackedTwin);
            var deletionConditions = new ObjectEffectValues
            {
                effectType = ObjectEffect.EffectType.OnUse,
                limitTime = true,
                effectTime = 3.25f,
                onlyWhenUsingPrayer = true,
                useWhenCastingPrayer = true,
                usePrayerDurationAddition = true,
            };
            var data = new InventoryItemData("PR01") { effectDeletions = [deletionConditions] };
            var session = new PatchSession { Host = timing };
            InventoryItemStatsPatch patch = CreateItemPatch("matching-deletion", data);
            session.Register(patch);
            session.SetActive(patch, true);

            Assert.True(EffectTypeRegistry.Matches(twinValues, deletionConditions));
            session.RunItemPass();

            // The identical shape on an untracked twin is deleted; the mounted host is skipped first.
            Assert.True(session.GetApplier(data).IsApplied);
            Assert.True(untrackedTwin.Destroyed);
            Assert.True(untrackedTwin.Disabled);
            Assert.Equal(1, timing.Calls.Count(call => call == "disable:" + nameof(ObjectEffect)));
            Assert.Equal(1, timing.Calls.Count(call => call == "destroy:" + nameof(ObjectEffect)));
            Assert.False(mounted.Destroyed);
            Assert.False(mounted.Disabled);
            Assert.Null(mounted.AppliedValues);
            Assert.Equal(0, mounted.ReadCount);
            Assert.Contains(timing.Diagnostics, diagnostic => diagnostic.ToLowerInvariant().Contains("tracked"));
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.Equal(2, author.EffectTimeReads);
            Assert.Equal(2, author.UsePrayerDurationModifierReads);
            Assert.Equal(3.25f, target.EffectTime);

            session.SetActive(patch, false);
            session.RunItemPass();

            // Revert recreates only the JSON-managed twin snapshot, never the tracked mounted host.
            Assert.Equal(1, timing.Calls.Count(call => call == "add:" + nameof(ObjectEffect)));
            Assert.Equal(1, timing.Calls.Count(call => call == "destroy:" + nameof(ObjectEffect)));
            Assert.Equal(1, timing.Calls.Count(call => call == "apply-values:" + nameof(ObjectEffect)));
            List<FakeItemComponent> surviving = target.Components.Where(component => !component.Destroyed).ToList();
            Assert.Equal(2, surviving.Count);
            Assert.Contains(mounted, surviving);
            Assert.Contains(surviving, component => ReferenceEquals(component.AppliedValues, twinValues));
            Assert.False(mounted.Destroyed);
            Assert.False(mounted.Disabled);
            Assert.Null(mounted.AppliedValues);
            Assert.Equal(0, mounted.ReadCount);
            Assert.Equal(3.25f, mounted.MappedValues.effectTime);
            Assert.True(mounted.MappedValues.usePrayerDurationAddition);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.Equal(2, author.EffectTimeReads);
            Assert.Equal(2, author.UsePrayerDurationModifierReads);
            Assert.Equal(3.25f, target.EffectTime);
        }

        [Fact]
        public void MountedHostDoesNotEnterPrayerHitSpecWhileJsonAdditionsStillAggregate()
        {
            var timing = new FakeItemPatchHost();
            FakeItemTarget target = timing.AddTarget("PR09", isPrayer: true);
            target.EffectTime = 0.5f;
            target.RecomputedEffectTime = 0f;
            var author = new RecordingPrayerUseEffect
            {
                EffectTimeValue = 3f,
                UsePrayerDurationModifierValue = true,
            };
            FakeVanillaItemEffectHost mounted = MountPrayerAuthor("PR09", author, target);
            var jsonAddition = new PenitentDivineLightEffectValues { totalPrayerDuration = 2f };
            var data = new InventoryItemData("PR09") { effectAdditions = [jsonAddition] };
            var session = new PatchSession { Host = timing };
            InventoryItemStatsPatch patch = CreateItemPatch("hit-spec", data);
            session.Register(patch);
            session.SetActive(patch, true);

            session.RunItemPass();

            // The external host's mapped snapshot is not in the JSON aggregate; the JSON addition alone is.
            Assert.True(session.PrayerSpec.PR09.IsActive());
            Assert.Equal(2f, session.PrayerSpec.PR09TotalPrayerDuration);
            Assert.Equal(3f, target.EffectTime);
            Assert.Contains(target.Components, component => !component.Destroyed
                && ReferenceEquals(component.AppliedValues, jsonAddition));
            Assert.False(mounted.Destroyed);
            Assert.False(mounted.Disabled);
            Assert.Null(mounted.AppliedValues);
            Assert.Equal(0, mounted.ReadCount);
            Assert.Equal(3f, mounted.MappedValues.effectTime);
            Assert.True(mounted.MappedValues.onlyWhenUsingPrayer);
            Assert.True(mounted.MappedValues.useWhenCastingPrayer);
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.Equal(2, author.EffectTimeReads);
            Assert.Equal(2, author.UsePrayerDurationModifierReads);
            Assert.DoesNotContain("destroy:" + nameof(ObjectEffect), timing.Calls);
            Assert.DoesNotContain("apply-values:" + nameof(ObjectEffect), timing.Calls);

            session.SetActive(patch, false);
            session.RunItemPass();

            Assert.False(session.PrayerSpec.PR09.IsActive());
            Assert.Null(session.PrayerSpec.PR09TotalPrayerDuration);
            Assert.DoesNotContain(target.Components, component => !component.Destroyed
                && ReferenceEquals(component.AppliedValues, jsonAddition));
            FakeItemComponent survivingMounted = Assert.Single(target.Components.Where(component => !component.Destroyed));
            Assert.Same(mounted, survivingMounted);
            Assert.False(mounted.Destroyed);
            Assert.False(mounted.Disabled);
            Assert.Null(mounted.AppliedValues);
            Assert.Equal(0, mounted.ReadCount);
            Assert.Equal(3f, mounted.MappedValues.effectTime);
            Assert.Equal(1, timing.Calls.Count(call => call == "add:" + nameof(PenitentDivineLightEffect)));
            Assert.Equal(1, timing.Calls.Count(call => call == "destroy:" + nameof(PenitentDivineLightEffect)));
            Assert.DoesNotContain(timing.Calls, call => call.Contains(nameof(ObjectEffect)));
            Assert.Equal(new[] { "Initialize" }, author.Lifecycle);
            Assert.Equal(2, author.EffectTimeReads);
            Assert.Equal(2, author.UsePrayerDurationModifierReads);
            Assert.Equal(3f, target.EffectTime);
        }

        private FakeVanillaItemEffectHost MountPrayerAuthor(
            string itemId,
            RecordingPrayerUseEffect author,
            FakeItemTarget timingTarget)
        {
            VanillaItemEffectRegistry.Current.RegisterForOwner("mod.author", itemId, () => author);
            FakeVanillaItem item = _runtime.InstallItem(itemId, VanillaItemFamily.Prayer);
            item.TimingTarget = timingTarget;
            VanillaItemEffectRegistry.Current.BeginInventoryCreation();
            VanillaItemEffectRegistry.Current.EndInventoryCreation();
            Assert.Empty(_diagnostics);
            return Assert.Single(_runtime.Hosts);
        }

        private static void NotifyMountedHostPendingDestruction(FakeVanillaItemEffectHost host)
        {
            // The fake bridge tracks the same host in both registries to model provenance and timing.
            TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.NotifyPendingDestruction(host);
            TrackedEffectHostRegistry<FakeItemComponent>.NotifyPendingDestruction(host);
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
