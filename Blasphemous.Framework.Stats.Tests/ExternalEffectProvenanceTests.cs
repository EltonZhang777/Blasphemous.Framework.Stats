using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
using Framework.Inventory;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Linq;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers the provenance boundary between Stats-tracked external effect hosts and the JSON item-patch
    /// machinery. Tracked hosts are provisioned by the plain-data host; these tests prove the boundary
    /// and its wiring through the automated seams, not the Unity component lifecycle.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class ExternalEffectProvenanceTests
    {
        private const string ItemId = "PR01";

        [Fact]
        public void ProvenanceIsKeyedByInstanceIdentityAndSurvivesOrdinaryJsonReads()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RB01");
            var trackedValues = new ObjectEffectValues { abilityName = "tracked-external", effectTime = 7f };
            FakeItemComponent tracked = host.ProvisionTrackedEffect(target, typeof(ExternalModEffect), trackedValues, effectTime: 7f);
            var untracked = new FakeItemComponent(typeof(ExternalModEffect))
            {
                Values = new ObjectEffectValues { abilityName = "legitimate-unmanaged", effectTime = 0.75f },
            };
            target.Components.Add(untracked);
            var fresh = new FakeItemComponent(typeof(ExternalModEffect))
            {
                Values = new ObjectEffectValues { abilityName = "fresh-unmanaged" },
            };
            target.Components.Add(fresh);

            // Same script type on all three components: only the provisioned instance is tracked
            Assert.True(host.IsTrackedEffect(tracked));
            Assert.False(host.IsTrackedEffect(untracked));
            Assert.False(host.IsTrackedEffect(fresh));

            var data = new InventoryItemData("RB01");
            data.GetValueFrom(target, host);
            data.GetValueFrom(target, host);

            Assert.Equal(0, tracked.ReadCount);
            Assert.Equal(2, untracked.ReadCount);
            Assert.Equal(2, fresh.ReadCount);
            Assert.Equal(2, data.vanillaEffects.Count);
            Assert.All(data.vanillaEffects, values => Assert.IsType<ObjectEffectValues>(values));
            Assert.DoesNotContain(data.vanillaEffects, values => ReferenceEquals(values, trackedValues));
            Assert.True(host.IsTrackedEffect(tracked));
            Assert.Same(trackedValues, tracked.Values);
        }

        [Fact]
        public void VanillaEffectsExportOmitsTrackedHostsAndSerializesNoDefaultRepresentationForThem()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId);
            var trackedCustomValues = new ObjectEffectValues
            {
                abilityName = "external-custom-ability",
                effectType = ObjectEffect.EffectType.OnUse,
                limitTime = true,
                effectTime = 12f,
            };
            FakeItemComponent trackedCustom = host.ProvisionTrackedEffect(
                target, typeof(ExternalModEffect), trackedCustomValues, effectTime: 12f);
            var trackedBaseValues = new ObjectEffectValues
            {
                abilityName = "external-object-effect-ability",
                effectTime = 9f,
            };
            FakeItemComponent trackedBase = host.ProvisionTrackedEffect(
                target, typeof(ObjectEffect), trackedBaseValues, effectTime: 9f);
            var flagValues = new ItemFlagValues { flagName = "vanilla-flag" };
            target.Components.Add(new FakeItemComponent(typeof(ItemFlag)) { Values = flagValues });
            var derivedValues = new ObjectEffectValues { abilityName = "legacy-vanilla-ability", effectTime = 0.75f };
            target.Components.Add(new FakeItemComponent(typeof(UnmanagedVanillaEffect)) { Values = derivedValues });

            var data = new InventoryItemData(ItemId);
            data.GetValueFrom(target, host);

            // Only the JSON-managed vanilla components are serialized, including the nearest-mapped-base subclass
            Assert.Equal(2, data.vanillaEffects.Count);
            Assert.Contains(data.vanillaEffects, values => ReferenceEquals(values, flagValues));
            Assert.Contains(data.vanillaEffects, values => ReferenceEquals(values, derivedValues));
            Assert.DoesNotContain(data.vanillaEffects, values => ReferenceEquals(values, trackedCustomValues));
            Assert.DoesNotContain(data.vanillaEffects, values => ReferenceEquals(values, trackedBaseValues));
            Assert.Equal(0, trackedCustom.ReadCount);
            Assert.Equal(0, trackedBase.ReadCount);

            // Each skipped tracked host emits a fail-safe diagnostic
            Assert.Equal(2, host.Diagnostics.Count);
            Assert.All(host.Diagnostics, diagnostic => Assert.Contains("tracked", diagnostic.ToLowerInvariant()));

            string json = Serialize(data);
            Assert.Contains("vanilla-flag", json);
            Assert.Contains("legacy-vanilla-ability", json);
            Assert.DoesNotContain("external-custom-ability", json);
            Assert.DoesNotContain("external-object-effect-ability", json);
            Assert.True(host.IsTrackedEffect(trackedCustom));
            Assert.True(host.IsTrackedEffect(trackedBase));
        }

        [Fact]
        public void HostRefusesTrackedHostSnapshotsAndDestructiveJsonActionsWithDiagnostics()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId);
            var trackedValues = new ObjectEffectValues
            {
                abilityName = "external-only",
                effectType = ObjectEffect.EffectType.OnUse,
                limitTime = true,
                effectTime = 2f,
            };
            FakeItemComponent tracked = host.ProvisionTrackedEffect(
                target, typeof(ExternalModEffect), trackedValues, effectTime: 2f);
            Assert.True(host.IsTrackedEffect(tracked));

            Assert.Null(host.ReadEffectValues(tracked));
            Assert.Equal(0, tracked.ReadCount);
            string snapshotDiagnostic = Assert.Single(host.Diagnostics);
            Assert.Contains("tracked", snapshotDiagnostic.ToLowerInvariant());

            host.DisableComponent(tracked);
            host.DestroyComponent(tracked);
            host.ApplyEffectValues(tracked, new ObjectEffectValues { abilityName = "overwrite-attempt" });

            Assert.False(tracked.Disabled);
            Assert.False(tracked.Destroyed);
            Assert.Null(tracked.AppliedValues);
            Assert.Same(trackedValues, tracked.Values);
            Assert.Empty(host.Calls);
            Assert.Equal(4, host.Diagnostics.Count);
            Assert.All(host.Diagnostics, diagnostic => Assert.Contains("tracked", diagnostic.ToLowerInvariant()));
            Assert.True(host.IsTrackedEffect(tracked));
        }

        [Fact]
        public void RegistryKeepsNearestMappedBaseFallbackForUnmanagedSubclasses()
        {
            Assert.True(
                EffectTypeRegistry.TryResolveJsonType(typeof(UnmanagedVanillaEffect), out System.Type jsonType, out string resolveDiagnostic),
                resolveDiagnostic);
            Assert.Equal(typeof(ObjectEffectValues), jsonType);

            ObjectEffectValues vanillaRead = EffectTypeRegistry.CreateReadValuesInstance(
                typeof(UnmanagedVanillaEffect), out string vanillaDiagnostic);
            Assert.NotNull(vanillaRead);
            Assert.Equal(typeof(ObjectEffectValues), vanillaRead.GetType());
            Assert.Null(vanillaDiagnostic);

            ObjectEffectValues mappedRead = EffectTypeRegistry.CreateReadValuesInstance(
                typeof(PenitentDivineLightEffect), out string mappedDiagnostic);
            Assert.NotNull(mappedRead);
            Assert.Equal(typeof(PenitentDivineLightEffectValues), mappedRead.GetType());
            Assert.Null(mappedDiagnostic);
        }

        [Fact]
        public void PendingTrackedHostsLeaveActiveTimingAndDestroyedTrackedHostsArePruned()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId, isPrayer: true);
            target.RecomputedEffectTime = 0f;
            var trackedValues = new ObjectEffectValues
            {
                abilityName = "shared-ability",
                effectType = ObjectEffect.EffectType.OnUse,
                limitTime = true,
                effectTime = 6f,
            };
            FakeItemComponent tracked = host.ProvisionTrackedEffect(
                target, typeof(ExternalModEffect), trackedValues, effectTime: 6f);

            Assert.True(host.IsTrackedEffect(tracked));
            Assert.Equal(6f, host.RecomputeEffectTime(target));

            TrackedEffectHostRegistry<FakeItemComponent>.NotifyPendingDestruction(tracked);

            // Retired from active timing immediately, but still quarantined from JSON while it is dying
            Assert.Equal(0f, host.RecomputeEffectTime(target));
            Assert.True(host.IsTrackedEffect(tracked));
            var data = new InventoryItemData(ItemId);
            data.GetValueFrom(target, host);
            Assert.Empty(data.vanillaEffects);
            Assert.Equal(0, tracked.ReadCount);

            var deletion = new InventoryItemData(ItemId)
            {
                effectDeletions = [new ObjectEffectValues { abilityName = "shared-ability", effectTime = 6f }],
            };
            var applier = new ItemPatchApplier(deletion, host);
            Assert.True(applier.Apply());
            Assert.False(tracked.Destroyed);
            Assert.False(tracked.Disabled);
            Assert.Null(tracked.AppliedValues);
            Assert.True(applier.Revert());
            Assert.Single(target.Components);
            Assert.Same(tracked, target.Components[0]);
            Assert.Null(target.Components[0].AppliedValues);
            Assert.DoesNotContain("destroy:ExternalModEffect", host.Calls);

            // Once the external teardown has actually destroyed the host, its provenance is pruned
            tracked.Destroyed = true;
            Assert.False(host.IsTrackedEffect(tracked));
            Assert.Equal(0f, host.RecomputeEffectTime(target));
        }

        [Fact]
        public void EffectDeletionsSkipTrackedHostsBeforeMatchingAndRevertRestoresOnlyVanillaSnapshots()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId);
            var trackedValues = new ObjectEffectValues
            {
                abilityName = "shared-ability",
                effectType = ObjectEffect.EffectType.OnUse,
                limitTime = true,
                effectTime = 1.25f,
            };
            FakeItemComponent tracked = host.ProvisionTrackedEffect(
                target, typeof(ExternalModEffect), trackedValues, effectTime: 1.25f);
            var untrackedValues = new ObjectEffectValues
            {
                abilityName = "shared-ability",
                effectType = ObjectEffect.EffectType.OnUse,
                limitTime = true,
                effectTime = 1.25f,
            };
            var untracked = new FakeItemComponent(typeof(ExternalModEffect)) { Values = untrackedValues };
            target.Components.Add(untracked);
            var flagValues = new ItemFlagValues { flagName = "vanilla" };
            var flag = new FakeItemComponent(typeof(ItemFlag)) { Values = flagValues };
            target.Components.Add(flag);

            var data = new InventoryItemData(ItemId)
            {
                effectDeletions =
                [
                    new ObjectEffectValues
                    {
                        abilityName = "shared-ability",
                        effectType = ObjectEffect.EffectType.OnUse,
                        limitTime = true,
                        effectTime = 1.25f,
                    },
                    new ItemFlagValues { flagName = "vanilla" },
                ],
                effectAdditions = [new ItemFlagValues { flagName = "added" }],
            };
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());

            // The tracked host was skipped before its snapshot was read or its condition evaluated
            Assert.Equal(0, tracked.ReadCount);
            Assert.True(host.IsTrackedEffect(tracked));
            Assert.False(tracked.Destroyed);
            Assert.False(tracked.Disabled);
            Assert.Null(tracked.AppliedValues);
            Assert.Same(trackedValues, tracked.Values);
            Assert.NotEmpty(host.Diagnostics);
            Assert.Contains(host.Diagnostics, diagnostic => diagnostic.ToLowerInvariant().Contains("tracked"));

            // The untracked sibling with the same script type and snapshot shape was JSON-managed
            Assert.Equal(1, untracked.ReadCount);
            Assert.True(untracked.Destroyed);
            Assert.True(untracked.Disabled);
            Assert.True(flag.Destroyed);
            Assert.True(flag.Disabled);
            Assert.Equal(1, host.Calls.Count(call => call == "disable:ExternalModEffect"));
            Assert.Equal(1, host.Calls.Count(call => call == "destroy:ExternalModEffect"));
            Assert.Equal(1, host.Calls.Count(call => call == "apply-values:ItemFlag"));
            Assert.DoesNotContain("apply-values:ExternalModEffect", host.Calls);
            Assert.DoesNotContain("add:ExternalModEffect", host.Calls);

            Assert.True(applier.Revert());

            // The tracked host is the same live instance and was never written, destroyed, or recreated
            Assert.False(tracked.Destroyed);
            Assert.False(tracked.Disabled);
            Assert.Null(tracked.AppliedValues);
            Assert.Same(trackedValues, tracked.Values);
            Assert.Same(tracked, Assert.Single(target.Components.Where(component => ReferenceEquals(component, tracked))));
            Assert.Equal(1, host.Calls.Count(call => call == "destroy:ExternalModEffect"));
            Assert.DoesNotContain("add:ExternalModEffect", host.Calls);
            Assert.DoesNotContain("apply-values:ExternalModEffect", host.Calls);
            Assert.DoesNotContain(target.Components, component => ReferenceEquals(component.AppliedValues, trackedValues));

            // Only the two JSON-managed vanilla snapshots were recreated; the unmanaged subclass comes back as its mapped base
            List<FakeItemComponent> recreated = target.Components
                .Where(component => component != tracked && component != untracked && component != flag && !component.Destroyed)
                .ToList();
            Assert.Equal(2, recreated.Count);
            FakeItemComponent recreatedEffect = Assert.Single(recreated.Where(component => component.ScriptType == typeof(ObjectEffect)));
            Assert.Same(untrackedValues, recreatedEffect.AppliedValues);
            Assert.NotSame(trackedValues, recreatedEffect.AppliedValues);
            FakeItemComponent recreatedFlag = Assert.Single(recreated.Where(component => component.ScriptType == typeof(ItemFlag)));
            Assert.Same(flagValues, recreatedFlag.AppliedValues);
        }

        [Fact]
        public void AlliedCherubPatchPreservesTrackedExternalCherubHostAcrossApplyAndRevert()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("PR05", isPrayer: true);
            var trackedValues = new PrayerAlliedCherubEffectValues
            {
                effectType = ObjectEffect.EffectType.OnUse,
                abilityName = "external-cherub",
                limitTime = true,
                effectTime = 9f,
                statType = Gameplay.GameControllers.Entities.EntityStats.StatsTypes.AttackSpeed,
                value = 3f,
                multiplier = 1.25f,
            };
            FakeItemComponent tracked = host.ProvisionTrackedEffect(
                target, typeof(PrayerAlliedCherubEffect), trackedValues, effectTime: 9f);
            var vanillaValues = new PrayerAlliedCherubEffectValues
            {
                effectType = ObjectEffect.EffectType.OnUse,
                abilityName = "vanilla-cherub",
                limitTime = true,
                effectTime = 15f,
                percentToExecute = 100,
                statType = Gameplay.GameControllers.Entities.EntityStats.StatsTypes.AttackSpeed,
                value = 0f,
                multiplier = 1f,
            };
            var vanilla = new FakeItemComponent(typeof(PrayerAlliedCherubEffect)) { Values = vanillaValues };
            target.Components.Add(vanilla);

            var data = new InventoryItemData("PR05")
            {
                effectDeletions =
                [
                    new PrayerAlliedCherubEffectValues { abilityName = "vanilla-cherub" },
                ],
                effectAdditions =
                [
                    new PrayerAlliedCherubEffectValues
                    {
                        effectType = ObjectEffect.EffectType.OnUse,
                        abilityName = "added-cherub",
                        limitTime = true,
                        effectTime = 12f,
                        percentToExecute = 100,
                        statType = Gameplay.GameControllers.Entities.EntityStats.StatsTypes.AttackSpeed,
                        value = 2f,
                        multiplier = 1.5f,
                    },
                ],
            };
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());

            // The tracked cherub host was skipped before any read or destructive operation.
            Assert.Equal(0, tracked.ReadCount);
            Assert.True(host.IsTrackedEffect(tracked));
            Assert.False(tracked.Destroyed);
            Assert.False(tracked.Disabled);
            Assert.Null(tracked.AppliedValues);
            Assert.Same(trackedValues, tracked.Values);
            Assert.Contains(host.Diagnostics, diagnostic => diagnostic.ToLowerInvariant().Contains("tracked"));

            Assert.True(vanilla.Destroyed);
            Assert.True(vanilla.Disabled);
            FakeItemComponent added = Assert.Single(target.Components.Where(component =>
                !component.Destroyed && !ReferenceEquals(component, tracked)));
            Assert.Equal(typeof(PrayerAlliedCherubEffect), added.ScriptType);
            var addedValues = Assert.IsType<PrayerAlliedCherubEffectValues>(added.AppliedValues);
            Assert.Equal("added-cherub", addedValues.abilityName);
            Assert.Equal(1, host.Calls.Count(call => call == "add:PrayerAlliedCherubEffect"));
            Assert.Equal(1, host.Calls.Count(call => call == "apply-values:PrayerAlliedCherubEffect"));
            Assert.Equal(1, host.Calls.Count(call => call == "disable:PrayerAlliedCherubEffect"));
            Assert.Equal(1, host.Calls.Count(call => call == "destroy:PrayerAlliedCherubEffect"));

            Assert.True(applier.Revert());

            Assert.Equal(0, tracked.ReadCount);
            Assert.True(host.IsTrackedEffect(tracked));
            Assert.False(tracked.Destroyed);
            Assert.False(tracked.Disabled);
            Assert.Null(tracked.AppliedValues);
            Assert.Same(trackedValues, tracked.Values);
            Assert.Same(tracked, Assert.Single(target.Components.Where(component => ReferenceEquals(component, tracked))));
            Assert.True(added.Destroyed);

            FakeItemComponent restored = Assert.Single(target.Components.Where(component =>
                !component.Destroyed && !ReferenceEquals(component, tracked)));
            Assert.Equal(typeof(PrayerAlliedCherubEffect), restored.ScriptType);
            Assert.Same(vanillaValues, restored.AppliedValues);
            Assert.Equal("vanilla-cherub", Assert.IsType<PrayerAlliedCherubEffectValues>(restored.AppliedValues).abilityName);

            // Only the JSON addition was created and only the JSON addition plus the vanilla snapshot were destroyed.
            Assert.Equal(2, host.Calls.Count(call => call == "add:PrayerAlliedCherubEffect"));
            Assert.Equal(2, host.Calls.Count(call => call == "apply-values:PrayerAlliedCherubEffect"));
            Assert.Equal(2, host.Calls.Count(call => call == "destroy:PrayerAlliedCherubEffect"));
            Assert.DoesNotContain(target.Components, component => ReferenceEquals(component.AppliedValues, trackedValues));
        }

        [Fact]
        public void PrayerPassMaxIncludesActiveTrackedOnUseLimitTimeHostsAndDropsRetiredOnes()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId, isPrayer: true);
            target.EffectTime = 0.5f;
            target.RecomputedEffectTime = 0f;
            var vanillaValues = new ObjectEffectValues
            {
                abilityName = "vanilla-onuse",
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
            FakeItemComponent trackedActive = host.ProvisionTrackedEffect(
                target,
                typeof(ExternalModEffect),
                new ObjectEffectValues { abilityName = "tracked-active", effectType = ObjectEffect.EffectType.OnUse, limitTime = true, effectTime = 3.5f },
                effectTime: 3.5f);
            host.ProvisionTrackedEffect(
                target,
                typeof(ExternalModEffect),
                new ObjectEffectValues { abilityName = "tracked-unlimited", effectType = ObjectEffect.EffectType.OnUse, limitTime = false, effectTime = 9f },
                effectTime: 9f,
                limitTime: false);
            host.ProvisionTrackedEffect(
                target,
                typeof(ExternalModEffect),
                new ObjectEffectValues { abilityName = "tracked-not-onuse", effectType = default(ObjectEffect.EffectType), limitTime = true, effectTime = 8f },
                effectTime: 8f,
                effectType: default(ObjectEffect.EffectType));
            host.ProvisionTrackedEffect(
                target,
                typeof(ExternalModEffect),
                new ObjectEffectValues { abilityName = "tracked-pending", effectType = ObjectEffect.EffectType.OnUse, limitTime = true, effectTime = 12f },
                effectTime: 12f,
                pendingDestruction: true);
            FakeItemComponent trackedDestroyed = host.ProvisionTrackedEffect(
                target,
                typeof(ExternalModEffect),
                new ObjectEffectValues { abilityName = "tracked-destroyed", effectType = ObjectEffect.EffectType.OnUse, limitTime = true, effectTime = 15f },
                effectTime: 15f);
            trackedDestroyed.Destroyed = true;
            Assert.False(host.IsTrackedEffect(trackedDestroyed));

            var data = new InventoryItemData(ItemId);
            var session = new PatchSession { Host = host };
            InventoryItemStatsPatch patch = CreateItemPatch("json", data);
            session.Register(patch);
            session.SetActive(patch, true);

            session.RunItemPass();

            Assert.True(session.GetApplier(data).IsApplied);
            Assert.Equal(3.5f, target.EffectTime);

            // The active tracked host is still excluded from JSON export alongside unmanaged vanilla
            data.GetValueFrom(target, host);
            Assert.Contains(data.vanillaEffects, values => ReferenceEquals(values, vanillaValues));
            Assert.DoesNotContain(data.vanillaEffects, values => ReferenceEquals(values, trackedActive.Values));

            TrackedEffectHostRegistry<FakeItemComponent>.NotifyPendingDestruction(trackedActive);
            session.RunItemPass();

            Assert.Equal(1.25f, target.EffectTime);
            Assert.False(trackedActive.Destroyed);
            Assert.True(host.IsTrackedEffect(trackedActive));
            Assert.DoesNotContain(host.Calls, call => call.Contains("ExternalModEffect"));
        }

        [Fact]
        public void ExplicitPendingNotificationRetiresTrackedHostsFromPrayerMaxAcrossPasses()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId, isPrayer: true);
            target.EffectTime = 0.5f;
            target.RecomputedEffectTime = 0f;
            FakeItemComponent underway = host.ProvisionTrackedEffect(
                target,
                typeof(ExternalModEffect),
                new ObjectEffectValues { abilityName = "tracked-teardown", effectType = ObjectEffect.EffectType.OnUse, limitTime = true, effectTime = 6f },
                effectTime: 6f);
            FakeItemComponent surviving = host.ProvisionTrackedEffect(
                target,
                typeof(ExternalModEffect),
                new ObjectEffectValues { abilityName = "tracked-survivor", effectType = ObjectEffect.EffectType.OnUse, limitTime = true, effectTime = 2.75f },
                effectTime: 2.75f);
            var data = new InventoryItemData(ItemId);
            var session = new PatchSession { Host = host };
            InventoryItemStatsPatch patch = CreateItemPatch("json", data);
            session.Register(patch);
            session.SetActive(patch, true);

            session.RunItemPass();
            Assert.Equal(6f, target.EffectTime);

            // The external teardown notifies production provenance before Unity destroys the host.
            // This is independent of EffectDestructionTracker, which the pass owns and clears.
            TrackedEffectHostRegistry<FakeItemComponent>.NotifyPendingDestruction(underway);
            TrackedEffectHostRegistry<FakeItemComponent>.Track(underway);
            Assert.True(TrackedEffectHostRegistry<FakeItemComponent>.IsPendingDestruction(underway));
            Assert.False(TrackedEffectHostRegistry<FakeItemComponent>.IsPendingDestruction(surviving));
            EffectDestructionTracker.Clear();
            session.RunItemPass();

            // The pending host is still alive and quarantined, but already excluded from the Prayer maximum.
            Assert.Equal(2.75f, target.EffectTime);
            Assert.False(underway.Destroyed);
            Assert.True(host.IsTrackedEffect(underway));
            Assert.Equal(0, underway.ReadCount);
            Assert.DoesNotContain(host.Calls, call => call.Contains("ExternalModEffect"));

            // Only the engine's actual destruction prunes it; the surviving tracked host keeps contributing.
            underway.Destroyed = true;
            Assert.False(TrackedEffectHostRegistry<FakeItemComponent>.IsTracked(underway));
            Assert.False(TrackedEffectHostRegistry<FakeItemComponent>.IsPendingDestruction(underway));
            Assert.True(TrackedEffectHostRegistry<FakeItemComponent>.IsTracked(surviving));
            session.RunItemPass();
            Assert.Equal(2.75f, target.EffectTime);
        }

        [Fact]
        public void ExplicitPrayerDurationWinsOverTrackedHostsAndRecomputeIncludesThemAfterRevert()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId, isPrayer: true);
            target.EffectTime = 1f;
            target.RecomputedEffectTime = 0f;
            var trackedValues = new ObjectEffectValues
            {
                abilityName = "tracked-active",
                effectType = ObjectEffect.EffectType.OnUse,
                limitTime = true,
                effectTime = 4f,
            };
            FakeItemComponent tracked = host.ProvisionTrackedEffect(
                target, typeof(ExternalModEffect), trackedValues, effectTime: 4f);
            var data = new InventoryItemData(ItemId) { prayerDuration = 2.5f };
            var session = new PatchSession { Host = host };
            InventoryItemStatsPatch patch = CreateItemPatch("explicit", data);
            session.Register(patch);
            session.SetActive(patch, true);

            session.RunItemPass();

            // The explicit JSON duration is lower than the tracked host's time and still wins
            Assert.Equal(2.5f, target.EffectTime);
            Assert.False(tracked.Destroyed);
            Assert.Null(tracked.AppliedValues);
            Assert.Equal(0, tracked.ReadCount);

            session.SetActive(patch, false);
            session.RunItemPass();

            // Revert restored the vanilla 1, then recomputation took the maximum including the tracked host
            Assert.Equal(4f, target.EffectTime);
            Assert.False(tracked.Destroyed);
            Assert.False(tracked.Disabled);
            Assert.Null(tracked.AppliedValues);
            Assert.Same(trackedValues, tracked.Values);
        }

        [Fact]
        public void ExplicitBaseDurationWinsOverComponentsAndTrackedHostsWithoutTouchingNativeDurationAddition()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId, isPrayer: true);
            target.EffectTime = 3f;
            target.RecomputedEffectTime = 0f;
            target.PrayerDurationAddition = 5f;
            target.Components.Add(new FakeItemComponent(typeof(ObjectEffect))
            {
                Values = new ObjectEffectValues
                {
                    abilityName = "vanilla-onuse",
                    effectType = ObjectEffect.EffectType.OnUse,
                    limitTime = true,
                    effectTime = 6f,
                },
                EffectType = ObjectEffect.EffectType.OnUse,
                LimitTime = true,
                EffectTime = 6f,
            });
            FakeItemComponent tracked = host.ProvisionTrackedEffect(
                target,
                typeof(ExternalModEffect),
                new ObjectEffectValues
                {
                    abilityName = "tracked-external-onuse",
                    effectType = ObjectEffect.EffectType.OnUse,
                    limitTime = true,
                    effectTime = 9f,
                },
                effectTime: 9f);
            var data = new InventoryItemData(ItemId) { prayerDuration = 7f };
            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            InventoryItemStatsPatch patch = CreateItemPatch("explicit-base", data);
            session.Register(patch);

            Assert.True(session.Activate(patch));

            // The explicit base wins over both the 6s OnUse component and the 9s qualifying tracked host.
            Assert.Equal(7f, target.EffectTime);
            Assert.Equal(5f, target.PrayerDurationAddition);
            Assert.Equal(12f, NativeCastDuration(target));
            Assert.Equal(0, host.RecomputeEffectTimeCallCount);
            Assert.DoesNotContain(host.Calls, call => call.ToLowerInvariant().Contains("durationaddition"));
            Assert.False(tracked.Destroyed);
            Assert.Null(tracked.AppliedValues);

            Assert.True(session.Deactivate(patch));

            // Without an explicit value, settlement derives from the live effects; the native +5 stays additive.
            Assert.Equal(9f, target.EffectTime);
            Assert.Equal(5f, target.PrayerDurationAddition);
            Assert.Equal(14f, NativeCastDuration(target));
            Assert.Equal(1, host.RecomputeEffectTimeCallCount);
            Assert.DoesNotContain(host.Calls, call => call.ToLowerInvariant().Contains("durationaddition"));
            Assert.False(tracked.Destroyed);
            Assert.Null(tracked.AppliedValues);
        }

        private static float NativeCastDuration(FakeItemTarget target)
        {
            return target.EffectTime > 0f ? target.EffectTime + target.PrayerDurationAddition : 0f;
        }

        [Fact]
        public void TrackedExternalHostsStayOutOfJsonPrayerHitSpecWhileJsonAdditionsStillAggregate()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("PR09", isPrayer: true);
            target.RecomputedEffectTime = 0f;
            var externalValues = new PenitentDivineLightEffectValues { totalPrayerDuration = 1f };
            FakeItemComponent tracked = host.ProvisionTrackedEffect(
                target, typeof(PenitentDivineLightEffect), externalValues, effectTime: 3f);
            var jsonAddition = new PenitentDivineLightEffectValues { totalPrayerDuration = 2f };
            var data = new InventoryItemData("PR09")
            {
                effectAdditions = [jsonAddition],
            };
            var session = new PatchSession { Host = host };
            InventoryItemStatsPatch patch = CreateItemPatch("json", data);
            session.Register(patch);
            session.SetActive(patch, true);

            session.RunItemPass();

            // The tracked host's hit-shaped snapshot (1s) never reaches the spec; only the JSON addition (2s) does
            Assert.True(session.PrayerSpec.PR09.IsActive());
            Assert.Equal(2f, session.PrayerSpec.PR09TotalPrayerDuration);
            Assert.Equal(3f, target.EffectTime);
            Assert.Contains(target.Components, component => !component.Destroyed && ReferenceEquals(component.AppliedValues, jsonAddition));
            Assert.False(tracked.Destroyed);
            Assert.Null(tracked.AppliedValues);
            Assert.Equal(0, tracked.ReadCount);
            Assert.Same(externalValues, tracked.Values);
            Assert.DoesNotContain("destroy:PenitentDivineLightEffect", host.Calls);

            session.SetActive(patch, false);
            session.RunItemPass();

            // Revert removes only the JSON-added component; the tracked host of the very same script type stays intact
            Assert.False(session.PrayerSpec.PR09.IsActive());
            Assert.Null(session.PrayerSpec.PR09TotalPrayerDuration);
            Assert.DoesNotContain(target.Components, component => !component.Destroyed && ReferenceEquals(component.AppliedValues, jsonAddition));
            Assert.Single(target.Components.Where(component => !component.Destroyed));
            Assert.False(tracked.Destroyed);
            Assert.False(tracked.Disabled);
            Assert.Same(externalValues, tracked.Values);
            Assert.Equal(3f, target.EffectTime);
            Assert.Equal(1, host.Calls.Count(call => call == "add:PenitentDivineLightEffect"));
            Assert.Equal(1, host.Calls.Count(call => call == "destroy:PenitentDivineLightEffect"));
        }

        [Fact]
        public void JsonRevertRestoresOnlyJsonOwnedStateOnAnItemSharedWithTrackedHosts()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget(ItemId, isPrayer: true);
            target.CarryOnStart = false;
            target.PreserveInNewGamePlus = true;
            target.FervourCost = 50;
            target.EffectTime = 1f;
            target.RecomputedEffectTime = 0f;
            var trackedValues = new ObjectEffectValues
            {
                abilityName = "tracked-external",
                effectType = ObjectEffect.EffectType.OnUse,
                limitTime = true,
                effectTime = 4f,
            };
            FakeItemComponent tracked = host.ProvisionTrackedEffect(
                target, typeof(ExternalModEffect), trackedValues, effectTime: 4f);
            var flagValues = new ItemFlagValues { flagName = "vanilla" };
            var flag = new FakeItemComponent(typeof(ItemFlag)) { Values = flagValues };
            target.Components.Add(flag);

            var data = new InventoryItemData(ItemId)
            {
                inheritenceSettings = new BaseInventoryObjectValues { carryOnStart = true },
                fervourCost = 10,
                prayerDuration = 2.5f,
                effectDeletions = [new ItemFlagValues { flagName = "vanilla" }],
                effectAdditions = [new ItemFlagValues { flagName = "added" }],
            };
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());

            Assert.True(target.CarryOnStart);
            Assert.True(target.PreserveInNewGamePlus);
            Assert.Equal(10, target.FervourCost);
            Assert.Equal(2.5f, target.EffectTime);
            Assert.False(tracked.Destroyed);
            Assert.False(tracked.Disabled);
            Assert.Null(tracked.AppliedValues);
            Assert.Same(trackedValues, tracked.Values);
            Assert.True(flag.Destroyed);
            Assert.DoesNotContain(host.Calls, call => call.Contains(nameof(ExternalModEffect)));

            Assert.True(applier.Revert());

            // Every JSON-owned field is restored, while the tracked instance is still the same untouched host
            Assert.False(target.CarryOnStart);
            Assert.True(target.PreserveInNewGamePlus);
            Assert.Equal(50, target.FervourCost);
            Assert.Equal(1f, target.EffectTime);
            Assert.Same(tracked, target.Components.First());
            Assert.False(tracked.Destroyed);
            Assert.False(tracked.Disabled);
            Assert.Null(tracked.AppliedValues);
            Assert.Same(trackedValues, tracked.Values);
            Assert.True(flag.Destroyed);
            Assert.DoesNotContain(host.Calls, call => call.Contains(nameof(ExternalModEffect)));
            Assert.Contains(target.Components, component =>
                !component.Destroyed && component.ScriptType == typeof(ItemFlag) && ReferenceEquals(component.AppliedValues, flagValues));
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

        private sealed class ExternalModEffect : ObjectEffect
        {
        }

        private sealed class UnmanagedVanillaEffect : ObjectEffect
        {
        }
    }
}
