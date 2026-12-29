using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Framework.Inventory;
using Gameplay.GameControllers.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Fake-lifecycle coverage for Prayer effect residue ownership: native cleanup owns removal,
    /// framework destruction reconciles only exact recorded contributions, and ambiguous shared or
    /// external-host state stays runtime-pending or untouched.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class PrayerEffectResidueLifecycleTests
    {
        private const string Pr01 = "PR01";
        private const string Pr05 = "PR05";
        private const string Pr10 = "PR10";

        [Fact]
        public void FrameworkRemovalOfBonusStatEffectRestoresExactRawBonusOnce()
        {
            Fixture fixture = CreateFixture(Pr01);
            InventoryItemData data = StatAddition(
                EntityStats.StatsTypes.AttackSpeed,
                ObjectEffect_Stat.EffectMode.Bonus,
                value: 1f,
                multiplier: 1f);
            var applier = new ItemPatchApplier(data, fixture.Items, fixture.Port);

            Assert.True(applier.Apply());
            FakeItemComponent effect = Assert.Single(fixture.Target.Components.Where(x => !x.Destroyed));
            Assert.True(effect.IsApplied);
            Assert.Single(fixture.State.Attribute(EntityStats.StatsTypes.AttackSpeed).RawBonuses);

            fixture.State.ClearMutations();
            Assert.True(applier.Revert());

            Assert.True(effect.Destroyed);
            Assert.Empty(fixture.State.Attribute(EntityStats.StatsTypes.AttackSpeed).RawBonuses);
            Assert.Contains(fixture.State.Mutations, x => x.Contains("remove-rawbonus"));
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:RawBonus"));

            PrayerEffectReconcileResult repeated = fixture.Port.ReconcileEffect(effect);
            Assert.Equal(PrayerEffectReconcileStatus.AlreadyCleaned, repeated.Status);
            Assert.Equal(PrayerEffectRestorationPart.RawBonus, repeated.RestoredParts);
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:RawBonus"));
            Assert.False(applier.Revert());
        }

        [Fact]
        public void FrameworkRemovalOfTemporalEffectRestoresRecordedTemporalStateOnce()
        {
            Fixture fixture = CreateFixture(Pr01);
            InventoryItemData data = TemporalAddition(
                ItemTemporalEffect.PenitentEffects.StopFervourRecolection,
                ItemTemporalEffect.PenitentEffects.Invulnerable,
                ItemTemporalEffect.PenitentEffects.Level2Attack,
                ItemTemporalEffect.PenitentEffects.RedAttack,
                ItemTemporalEffect.PenitentEffects.StopGuiltDrop,
                ItemTemporalEffect.PenitentEffects.DisableUnEquipSword);
            var applier = new ItemPatchApplier(data, fixture.Items, fixture.Port);

            Assert.True(applier.Apply());
            FakeItemComponent effect = Assert.Single(fixture.Target.Components.Where(x => !x.Destroyed));
            Assert.False(fixture.State.ObtainsFervour);
            Assert.True(fixture.State.Invulnerable);
            Assert.Equal(2, fixture.State.AttackLevel);
            Assert.Equal(Gameplay.GameControllers.Penitent.Attack.PenitentSword.AttackColor.Red, fixture.State.AttackColor);
            Assert.False(fixture.State.GuiltDrop);
            Assert.False(fixture.State.AllowEquipSwords);

            fixture.State.ClearMutations();
            Assert.True(applier.Revert());

            Assert.True(effect.Destroyed);
            Assert.True(fixture.State.ObtainsFervour);
            Assert.False(fixture.State.Invulnerable);
            Assert.Equal(1, fixture.State.AttackLevel);
            Assert.Equal(Gameplay.GameControllers.Penitent.Attack.PenitentSword.AttackColor.Default, fixture.State.AttackColor);
            Assert.True(fixture.State.GuiltDrop);
            Assert.True(fixture.State.AllowEquipSwords);
            foreach (PrayerEffectRestorationPart part in new[]
            {
                PrayerEffectRestorationPart.FervourCollection,
                PrayerEffectRestorationPart.Invulnerability,
                PrayerEffectRestorationPart.AttackLevel,
                PrayerEffectRestorationPart.AttackColor,
                PrayerEffectRestorationPart.GuiltDrop,
                PrayerEffectRestorationPart.SwordEquip,
            })
            {
                Assert.Equal(1, CountCalls(fixture.Runtime, "restore:" + part));
            }

            PrayerEffectReconcileResult repeated = fixture.Port.ReconcileEffect(effect);
            Assert.Equal(PrayerEffectReconcileStatus.AlreadyCleaned, repeated.Status);
            Assert.Equal(PrayerEffectRestorationPart.None, repeated.PendingParts);
            foreach (PrayerEffectRestorationPart part in new[]
            {
                PrayerEffectRestorationPart.FervourCollection,
                PrayerEffectRestorationPart.Invulnerability,
                PrayerEffectRestorationPart.AttackLevel,
                PrayerEffectRestorationPart.AttackColor,
                PrayerEffectRestorationPart.GuiltDrop,
                PrayerEffectRestorationPart.SwordEquip,
            })
            {
                Assert.Equal(1, CountCalls(fixture.Runtime, "restore:" + part));
            }
        }

        [Fact]
        public void FrameworkRemovalOfHeavyPrayerRestoresFlagLevelAndRawBonusExactlyOnce()
        {
            Fixture fixture = CreateFixture(Pr10);
            InventoryItemData data = HeavyAddition(value: 0f, multiplier: 2.5f);
            var applier = new ItemPatchApplier(data, fixture.Items, fixture.Port);

            Assert.True(applier.Apply());
            FakeItemComponent effect = Assert.Single(fixture.Target.Components.Where(x => !x.Destroyed));
            Assert.True(fixture.State.HeavyAttackPrayerEquipped);
            Assert.Equal(2, fixture.State.AttackLevel);
            Assert.Single(fixture.State.Attribute(EntityStats.StatsTypes.Strength).RawBonuses);

            fixture.State.ClearMutations();
            Assert.True(applier.Revert());

            Assert.True(effect.Destroyed);
            Assert.False(fixture.State.HeavyAttackPrayerEquipped);
            Assert.Equal(1, fixture.State.AttackLevel);
            Assert.Empty(fixture.State.Attribute(EntityStats.StatsTypes.Strength).RawBonuses);
            Assert.Contains(fixture.State.Mutations, x => x.Contains("remove-rawbonus"));
            Assert.Contains(fixture.State.Mutations, x => x == "set:heavy-flag=false");
            Assert.Contains(fixture.State.Mutations, x => x == "set:attack-level=1");
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:RawBonus"));
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:HeavyAttackFlag"));
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:HeavyAttackLevel"));

            PrayerEffectReconcileResult repeated = fixture.Port.ReconcileEffect(effect);
            Assert.Equal(PrayerEffectReconcileStatus.AlreadyCleaned, repeated.Status);
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:RawBonus"));
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:HeavyAttackFlag"));
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:HeavyAttackLevel"));
        }

        [Fact]
        public void SessionDeactivateRevertsHeavyPrayerEffectThroughThePort()
        {
            Fixture fixture = CreateFixture(Pr10);
            InventoryItemData data = HeavyAddition(value: 0f, multiplier: 2.5f);
            InventoryItemStatsPatch patch = CreatePatch("heavy-prayer", data);
            var session = new PatchSession
            {
                Host = fixture.Items,
                PrayerRuntimeState = fixture.Port,
                IsGameSceneLoaded = () => true,
                ReportConflict = _ => { },
            };
            session.Register(patch);
            session.SetActive(patch, true);
            session.RunItemPass();

            FakeItemComponent effect = Assert.Single(fixture.Target.Components.Where(x => !x.Destroyed));
            Assert.True(fixture.State.HeavyAttackPrayerEquipped);

            fixture.State.ClearMutations();
            session.SetActive(patch, false);
            session.RunItemPass();

            Assert.True(effect.Destroyed);
            Assert.False(fixture.State.HeavyAttackPrayerEquipped);
            Assert.Equal(1, fixture.State.AttackLevel);
            Assert.Empty(fixture.State.Attribute(EntityStats.StatsTypes.Strength).RawBonuses);
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:HeavyAttackFlag"));
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:HeavyAttackLevel"));
        }

        [Fact]
        public void NativeTimedExpiryFollowedByRevertDoesNotRunASecondCleanup()
        {
            Fixture fixture = CreateFixture(Pr01);
            InventoryItemData data = StatAddition(
                EntityStats.StatsTypes.AttackSpeed,
                ObjectEffect_Stat.EffectMode.Bonus,
                value: 1f,
                multiplier: 1f);
            var applier = new ItemPatchApplier(data, fixture.Items, fixture.Port);
            applier.Apply();
            FakeItemComponent effect = Assert.Single(fixture.Target.Components.Where(x => !x.Destroyed));

            fixture.Runtime.NativeTimedExpiry(effect);
            Assert.False(effect.IsApplied);
            Assert.Empty(fixture.State.Attribute(EntityStats.StatsTypes.AttackSpeed).RawBonuses);
            fixture.State.ClearMutations();
            int restoresBeforeRevert = CountCalls(fixture.Runtime, "restore:RawBonus");

            Assert.True(applier.Revert());

            Assert.True(effect.Destroyed);
            Assert.Empty(fixture.State.Mutations);
            Assert.Equal(restoresBeforeRevert, CountCalls(fixture.Runtime, "restore:RawBonus"));
            Assert.Equal(PrayerEffectReconcileStatus.NothingToDo, fixture.Port.ReconcileEffect(effect).Status);
            Assert.False(applier.Revert());
        }

        [Fact]
        public void NormalNativeRemovalAndRepeatedReconcileAreIdempotent()
        {
            Fixture fixture = CreateFixture(Pr01);
            FakeItemComponent effect = new FakeItemComponent(typeof(ObjectEffect_Stat));
            fixture.Target.Components.Add(effect);
            fixture.Runtime.Initialize(effect);
            effect.StatType = EntityStats.StatsTypes.AttackSpeed;
            effect.EffectMode = ObjectEffect_Stat.EffectMode.Bonus;
            effect.EffectValue = 1f;
            fixture.Runtime.NativeApply(effect);
            Assert.Single(fixture.State.Attribute(EntityStats.StatsTypes.AttackSpeed).RawBonuses);

            fixture.Items.DisableComponent(effect);

            Assert.False(effect.IsApplied);
            Assert.Empty(fixture.State.Attribute(EntityStats.StatsTypes.AttackSpeed).RawBonuses);
            PrayerEffectReconcileResult first = fixture.Port.ReconcileEffect(effect);
            PrayerEffectReconcileResult second = fixture.Port.ReconcileEffect(effect);

            Assert.Equal(PrayerEffectReconcileStatus.NothingToDo, first.Status);
            Assert.Equal(PrayerEffectReconcileStatus.NothingToDo, second.Status);
            Assert.Equal(0, CountCalls(fixture.Runtime, "restore:RawBonus"));
        }

        [Fact]
        public void ConsumedCurrentHealingAndRewardsAreNotRewoundAfterFrameworkRemoval()
        {
            Fixture fixture = CreateFixture(Pr01);
            fixture.Items.ComponentCreated = component =>
            {
                fixture.Runtime.Initialize(component);
                component.CurrentDelta = 5f;
                component.ConsumeCurrentImmediately = true;
            };
            InventoryItemData data = StatAddition(
                EntityStats.StatsTypes.Life,
                ObjectEffect_Stat.EffectMode.Current,
                value: 5f,
                multiplier: 1f);
            var applier = new ItemPatchApplier(data, fixture.Items, fixture.Port);

            Assert.True(applier.Apply());
            FakeItemComponent effect = Assert.Single(fixture.Target.Components.Where(x => !x.Destroyed));
            Assert.False(effect.IsApplied);
            Assert.Equal(5f, fixture.State.Attribute(EntityStats.StatsTypes.Life).Current);

            // Later multi-trigger hits continue completed native heals/rewards; these are not snapshot state.
            fixture.Runtime.ApplyConsumedCurrent(effect, 10f);
            Assert.Equal(15f, fixture.State.Attribute(EntityStats.StatsTypes.Life).Current);
            fixture.State.ClearMutations();

            Assert.True(applier.Revert());

            Assert.True(effect.Destroyed);
            Assert.Equal(15f, fixture.State.Attribute(EntityStats.StatsTypes.Life).Current);
            Assert.Empty(fixture.State.Mutations);
            Assert.Equal(0, CountCalls(fixture.Runtime, "restore:"));
            Assert.Equal(PrayerEffectReconcileStatus.NothingToDo, fixture.Port.ReconcileEffect(effect).Status);
            Assert.False(applier.Revert());
        }

        [Fact]
        public void PartialStatApplyCleansOnlyTheRecordedRawBonus()
        {
            Fixture fixture = CreateFixture(Pr01);
            fixture.Items.ComponentCreated = component =>
            {
                fixture.Runtime.Initialize(component);
                component.Failure = FakeApplyFailure.AfterRawBonus;
            };
            InventoryItemData data = StatAddition(
                EntityStats.StatsTypes.AttackSpeed,
                ObjectEffect_Stat.EffectMode.Bonus,
                value: 1f,
                multiplier: 1f);
            var applier = new ItemPatchApplier(data, fixture.Items, fixture.Port);

            Assert.True(applier.Apply());
            FakeItemComponent effect = Assert.Single(fixture.Target.Components);
            Assert.True(effect.Destroyed);
            Assert.False(effect.IsApplied);
            Assert.Empty(fixture.State.Attribute(EntityStats.StatsTypes.AttackSpeed).RawBonuses);
            Assert.Equal(1, CountCalls(fixture.Runtime, "capture:ObjectEffect_Stat"));
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:RawBonus"));
            Assert.Contains(fixture.Items.Diagnostics, x => x.Contains("Applying effect addition") && x.Contains("simulated partial native stat apply failure"));

            PrayerEffectReconcileResult repeated = fixture.Port.ReconcileEffect(effect);
            Assert.Equal(PrayerEffectReconcileStatus.AlreadyCleaned, repeated.Status);
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:RawBonus"));
            Assert.True(applier.Revert());
            Assert.False(applier.Revert());
        }

        [Fact]
        public void PartialTemporalApplyCleansOnlyTheRecordedFervourContribution()
        {
            Fixture fixture = CreateFixture(Pr01);
            fixture.Items.ComponentCreated = component =>
            {
                fixture.Runtime.Initialize(component);
                component.ThrowAfterTemporalChanges = 1;
            };
            InventoryItemData data = TemporalAddition(
                ItemTemporalEffect.PenitentEffects.StopFervourRecolection,
                ItemTemporalEffect.PenitentEffects.Invulnerable);
            var applier = new ItemPatchApplier(data, fixture.Items, fixture.Port);

            Assert.True(applier.Apply());
            FakeItemComponent effect = Assert.Single(fixture.Target.Components);
            Assert.True(effect.Destroyed);
            Assert.True(fixture.State.ObtainsFervour);
            Assert.False(fixture.State.Invulnerable);
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:FervourCollection"));
            Assert.Equal(0, CountCalls(fixture.Runtime, "restore:Invulnerability"));
            Assert.Contains(fixture.Items.Diagnostics, x => x.Contains("simulated partial native temporal apply failure"));
        }

        [Fact]
        public void PartialHeavyApplyRestoresRecordedSharedHeavyState()
        {
            Fixture fixture = CreateFixture(Pr10);
            fixture.Items.ComponentCreated = component =>
            {
                fixture.Runtime.Initialize(component);
                component.Failure = FakeApplyFailure.AfterSharedState;
            };
            InventoryItemData data = HeavyAddition(value: 0f, multiplier: 2.5f);
            var applier = new ItemPatchApplier(data, fixture.Items, fixture.Port);

            Assert.True(applier.Apply());
            FakeItemComponent effect = Assert.Single(fixture.Target.Components);
            Assert.True(effect.Destroyed);
            Assert.False(fixture.State.HeavyAttackPrayerEquipped);
            Assert.Equal(1, fixture.State.AttackLevel);
            Assert.Empty(fixture.State.Attribute(EntityStats.StatsTypes.Strength).RawBonuses);
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:HeavyAttackFlag"));
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:HeavyAttackLevel"));
            Assert.Equal(0, CountCalls(fixture.Runtime, "restore:RawBonus"));
        }

        [Fact]
        public void PartialInvulnerableResidueIsRuntimePendingAndNeverBlindlyCleared()
        {
            Fixture fixture = CreateFixture(Pr01);
            fixture.Items.ComponentCreated = component =>
            {
                fixture.Runtime.Initialize(component);
                component.ThrowAfterTemporalChanges = 2;
            };
            InventoryItemData data = TemporalAddition(
                ItemTemporalEffect.PenitentEffects.StopFervourRecolection,
                ItemTemporalEffect.PenitentEffects.Invulnerable);
            var applier = new ItemPatchApplier(data, fixture.Items, fixture.Port);

            Assert.True(applier.Apply());
            FakeItemComponent effect = Assert.Single(fixture.Target.Components);
            Assert.False(effect.Destroyed);
            Assert.True(fixture.State.ObtainsFervour);
            Assert.True(fixture.State.Invulnerable);
            Assert.Equal(1, fixture.Port.PendingRestorationCount);
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:FervourCollection"));
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:Invulnerability"));
            Assert.Contains(fixture.Runtime.Diagnostics, x => x.Contains("shared Invulnerable") && x.Contains("runtime result is pending"));
            Assert.Contains(fixture.Items.Diagnostics, x => x.Contains("RuntimePending"));

            Assert.True(applier.Revert());
            Assert.True(effect.Destroyed);
            Assert.True(fixture.State.Invulnerable);
            Assert.Equal(1, fixture.Port.PendingRestorationCount);
            int invulnerabilityRestores = CountCalls(fixture.Runtime, "restore:Invulnerability");
            Assert.True(invulnerabilityRestores >= 2);

            Assert.False(applier.Revert());
            Assert.Equal(invulnerabilityRestores, CountCalls(fixture.Runtime, "restore:Invulnerability"));
        }

        [Fact]
        public void UnsupportedEffectContributionIsDiagnosticAndRuntimePendingWithoutGuessedWrites()
        {
            Fixture fixture = CreateFixture(Pr05);
            var effect = new FakeItemComponent(typeof(PrayerAlliedCherubEffect));
            fixture.Target.Components.Add(effect);
            fixture.Runtime.Initialize(effect);
            fixture.State.ClearMutations();

            PrayerEffectReconcileResult first = fixture.Port.ReconcileEffect(effect);
            PrayerEffectReconcileResult second = fixture.Port.ReconcileEffect(effect);

            Assert.Equal(PrayerEffectReconcileStatus.RuntimePending, first.Status);
            Assert.Equal(PrayerEffectReconcileStatus.RuntimePending, second.Status);
            Assert.False(string.IsNullOrWhiteSpace(first.Diagnostic));
            Assert.Equal(1, fixture.Port.PendingRestorationCount);
            Assert.Empty(fixture.State.Mutations);
            Assert.Equal(1, CountCalls(fixture.Runtime, "capture:PrayerAlliedCherubEffect"));
            Assert.Equal(0, CountCalls(fixture.Runtime, "restore:"));
            Assert.Single(fixture.Runtime.Diagnostics);
        }

        [Fact]
        public void ActiveCurrentEffectIsRuntimePendingWithoutResourceSubtraction()
        {
            Fixture fixture = CreateFixture(Pr01);
            fixture.Items.ComponentCreated = component =>
            {
                fixture.Runtime.Initialize(component);
                component.CurrentDelta = 5f;
            };
            InventoryItemData data = StatAddition(
                EntityStats.StatsTypes.Life,
                ObjectEffect_Stat.EffectMode.Current,
                value: 5f,
                multiplier: 1f);
            var applier = new ItemPatchApplier(data, fixture.Items, fixture.Port);

            Assert.True(applier.Apply());
            FakeItemComponent effect = Assert.Single(fixture.Target.Components);
            Assert.True(effect.IsApplied);
            Assert.Equal(5f, fixture.State.Attribute(EntityStats.StatsTypes.Life).Current);

            Assert.True(applier.Revert());
            Assert.True(effect.Destroyed);
            Assert.Equal(5f, fixture.State.Attribute(EntityStats.StatsTypes.Life).Current);
            Assert.DoesNotContain(fixture.State.Mutations, x => x.StartsWith("current-subtract:", StringComparison.Ordinal));
            Assert.Equal(1, fixture.Port.PendingRestorationCount);
            Assert.Contains(fixture.Runtime.Diagnostics, x => x.Contains("consumable resource") && x.Contains("runtime result is pending"));
        }

        [Fact]
        public void VanillaPrayerEffectDeletionLetsNativeRemovalOwnCleanupBeforeFrameworkDestroy()
        {
            Fixture fixture = CreateFixture(Pr01);
            var effect = new FakeItemComponent(typeof(ObjectEffect_Stat));
            fixture.Target.Components.Add(effect);
            fixture.Runtime.Initialize(effect);
            effect.StatType = EntityStats.StatsTypes.AttackSpeed;
            effect.EffectMode = ObjectEffect_Stat.EffectMode.Bonus;
            effect.EffectValue = 2f;
            effect.EffectMultiplier = 1f;
            var vanillaValues = new ObjectEffect_StatValues
            {
                statType = EntityStats.StatsTypes.AttackSpeed,
                effectMode = ObjectEffect_Stat.EffectMode.Bonus,
                value = 2f,
                multiplier = 1f,
            };
            effect.Values = vanillaValues;
            fixture.Runtime.NativeApply(effect);
            fixture.State.ClearMutations();
            InventoryItemData data = new InventoryItemData(Pr01)
            {
                effectDeletions = [vanillaValues],
            };
            var applier = new ItemPatchApplier(data, fixture.Items, fixture.Port);

            Assert.True(applier.Apply());

            Assert.True(effect.Destroyed);
            Assert.False(effect.IsApplied);
            Assert.Empty(fixture.State.Attribute(EntityStats.StatsTypes.AttackSpeed).RawBonuses);
            Assert.Contains(fixture.State.Mutations, x => x == "remove-rawbonus:AttackSpeed");
            Assert.DoesNotContain(fixture.State.Mutations, x => x.Contains("add-rawbonus"));
            Assert.Equal(0, CountCalls(fixture.Runtime, "restore:RawBonus"));
            Assert.Equal(0, fixture.Port.PendingRestorationCount);
        }

        [Fact]
        public void TrackedExternalHostIsRefusedBeforeCaptureOrCleanup()
        {
            Fixture fixture = CreateFixture(Pr01);
            var values = new ObjectEffect_StatValues
            {
                statType = EntityStats.StatsTypes.AttackSpeed,
                effectMode = ObjectEffect_Stat.EffectMode.Bonus,
                value = 1f,
                multiplier = 1f,
            };
            FakeItemComponent tracked = fixture.Items.ProvisionTrackedEffect(
                fixture.Target,
                typeof(ObjectEffect_Stat),
                values);
            fixture.Runtime.Initialize(tracked);
            tracked.IsApplied = true;
            var bonus = new FakeRawBonus(1f, 1f);
            tracked.Bonus = bonus;
            fixture.State.Attribute(EntityStats.StatsTypes.AttackSpeed).AddRawBonus(bonus);

            InventoryItemData data = new InventoryItemData(Pr01)
            {
                effectDeletions = [new ObjectEffect_StatValues()],
            };
            var applier = new ItemPatchApplier(data, fixture.Items, fixture.Port);
            Assert.True(applier.Apply());

            Assert.False(tracked.Disabled);
            Assert.False(tracked.Destroyed);
            Assert.Single(fixture.State.Attribute(EntityStats.StatsTypes.AttackSpeed).RawBonuses);
            Assert.Equal(0, CountCalls(fixture.Runtime, "capture:"));
            Assert.Equal(0, CountCalls(fixture.Runtime, "restore:"));
            Assert.Contains(fixture.Items.Diagnostics, x => x.Contains("Refusing to snapshot or delete tracked external effect host"));

            PrayerEffectReconcileResult result = fixture.Port.ReconcileEffect(tracked);
            Assert.Equal(PrayerEffectReconcileStatus.RefusedTracked, result.Status);
            Assert.Single(fixture.State.Attribute(EntityStats.StatsTypes.AttackSpeed).RawBonuses);
            Assert.Equal(0, CountCalls(fixture.Runtime, "capture:"));
            Assert.Equal(0, CountCalls(fixture.Runtime, "restore:"));
            Assert.Contains(fixture.Runtime.Diagnostics, x => x.Contains("tracked external host"));
        }

        [Fact]
        public void ActiveSiblingTemporalInvulnerabilityBlocksBlindSharedRestore()
        {
            Fixture first = CreateFixture(Pr01);
            FakeItemTarget secondTarget = first.Items.AddTarget(Pr05, isPrayer: true);
            var sibling = new FakeItemComponent(typeof(ItemTemporalEffect));
            secondTarget.Components.Add(sibling);
            first.Runtime.Initialize(sibling);
            sibling.TemporalEffects = [ItemTemporalEffect.PenitentEffects.Invulnerable];
            first.Runtime.NativeApply(sibling);

            var effect = new FakeItemComponent(typeof(ItemTemporalEffect));
            first.Target.Components.Add(effect);
            first.Runtime.Initialize(effect);
            effect.TemporalEffects = [ItemTemporalEffect.PenitentEffects.Invulnerable];
            first.Runtime.NativeApply(effect);
            Assert.True(first.State.Invulnerable);
            first.State.ClearMutations();

            PrayerEffectReconcileResult result = first.Port.ReconcileEffect(effect);

            Assert.Equal(PrayerEffectReconcileStatus.RuntimePending, result.Status);
            Assert.Equal(PrayerEffectRestorationPart.Invulnerability, result.PendingParts);
            Assert.True(first.State.Invulnerable);
            Assert.Empty(first.State.Mutations);
            Assert.Equal(1, CountCalls(first.Runtime, "restore:Invulnerability"));
            Assert.False(string.IsNullOrWhiteSpace(result.Diagnostic));
            Assert.Contains("PR05", result.Diagnostic);
            Assert.Contains("Invulnerability", result.Diagnostic);
            Assert.Equal(1, first.Port.PendingRestorationCount);

            PrayerEffectReconcileResult retry = first.Port.ReconcileEffect(effect);
            Assert.Equal(PrayerEffectReconcileStatus.RuntimePending, retry.Status);
            Assert.Equal(1, CountCalls(first.Runtime, "capture:ItemTemporalEffect"));
            Assert.Equal(2, CountCalls(first.Runtime, "restore:Invulnerability"));
            Assert.True(first.State.Invulnerable);
        }

        [Fact]
        public void ActiveSiblingHeavyOrLevelTwoBlocksSharedHeavyRestoreButRawBonusIsRemoved()
        {
            Fixture fixture = CreateFixture(Pr10);
            FakeItemTarget siblingTarget = fixture.Items.AddTarget(Pr05, isPrayer: true);
            var sibling = new FakeItemComponent(typeof(ItemTemporalEffect));
            siblingTarget.Components.Add(sibling);
            fixture.Runtime.Initialize(sibling);
            sibling.TemporalEffects = [ItemTemporalEffect.PenitentEffects.Level2Attack];
            fixture.Runtime.NativeApply(sibling);

            var effect = new FakeItemComponent(typeof(HeavyAttackPrayerEffect));
            fixture.Target.Components.Add(effect);
            fixture.Runtime.Initialize(effect);
            effect.StatType = EntityStats.StatsTypes.Strength;
            effect.EffectValue = 0f;
            effect.EffectMultiplier = 2.5f;
            fixture.Runtime.NativeApply(effect);
            Assert.True(fixture.State.HeavyAttackPrayerEquipped);
            Assert.Equal(2, fixture.State.AttackLevel);
            Assert.Single(fixture.State.Attribute(EntityStats.StatsTypes.Strength).RawBonuses);
            fixture.State.ClearMutations();

            PrayerEffectReconcileResult result = fixture.Port.ReconcileEffect(effect);

            Assert.Equal(PrayerEffectReconcileStatus.RuntimePending, result.Status);
            Assert.True(result.PendingParts.HasFlag(PrayerEffectRestorationPart.HeavyAttackFlag));
            Assert.True(result.PendingParts.HasFlag(PrayerEffectRestorationPart.HeavyAttackLevel));
            Assert.Empty(fixture.State.Attribute(EntityStats.StatsTypes.Strength).RawBonuses);
            Assert.True(fixture.State.HeavyAttackPrayerEquipped);
            Assert.Equal(2, fixture.State.AttackLevel);
            Assert.Contains(fixture.State.Mutations, x => x.Contains("remove-rawbonus"));
            Assert.DoesNotContain(fixture.State.Mutations, x => x == "set:heavy-flag=false");
            Assert.DoesNotContain(fixture.State.Mutations, x => x == "set:attack-level=1");
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:RawBonus"));
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:HeavyAttackFlag"));
            Assert.Contains("PR05", result.Diagnostic);

            PrayerEffectReconcileResult retry = fixture.Port.ReconcileEffect(effect);
            Assert.Equal(PrayerEffectReconcileStatus.RuntimePending, retry.Status);
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:RawBonus"));
            Assert.Equal(2, CountCalls(fixture.Runtime, "restore:HeavyAttackFlag"));
            Assert.True(fixture.State.HeavyAttackPrayerEquipped);

            fixture.Items.DisableComponent(sibling);
            PrayerEffectReconcileResult afterSiblingRemoval = fixture.Port.ReconcileEffect(effect);
            Assert.Equal(PrayerEffectReconcileStatus.Reconciled, afterSiblingRemoval.Status);
            Assert.False(fixture.State.HeavyAttackPrayerEquipped);
            // The heavy effect recorded level 2 as its previous value because the sibling was already active.
            Assert.Equal(2, fixture.State.AttackLevel);
            Assert.Equal(1, CountCalls(fixture.Runtime, "restore:RawBonus"));
            Assert.Equal(0, fixture.Port.PendingRestorationCount);
        }

        [Fact]
        public void ZeroPatchSessionLeavesPrayerRuntimeStateUntouched()
        {
            Fixture fixture = CreateFixture(Pr01);
            var session = new PatchSession
            {
                Host = fixture.Items,
                PrayerRuntimeState = fixture.Port,
                IsGameSceneLoaded = () => true,
                ReportConflict = _ => { },
            };
            fixture.State.ObtainsFervour = false;
            fixture.State.Invulnerable = true;
            fixture.State.ClearMutations();

            session.RunItemPass();

            Assert.Empty(fixture.Runtime.Calls);
            Assert.Empty(fixture.State.Mutations);
            Assert.Equal(0, fixture.Port.PendingRestorationCount);
            Assert.False(fixture.State.ObtainsFervour);
            Assert.True(fixture.State.Invulnerable);
        }

        private static Fixture CreateFixture(string prayerId)
        {
            var items = new FakeItemPatchHost();
            FakeItemTarget target = items.AddTarget(prayerId, isPrayer: true);
            var runtime = new FakePrayerRuntimeHost();
            runtime.AttachItems(items);
            var port = new PrayerRuntimeStatePort(runtime);
            return new Fixture
            {
                Items = items,
                Target = target,
                Runtime = runtime,
                State = runtime.State,
                Port = port,
            };
        }

        private static InventoryItemData StatAddition(
            EntityStats.StatsTypes statType,
            ObjectEffect_Stat.EffectMode mode,
            float value,
            float multiplier)
        {
            return new InventoryItemData(Pr01)
            {
                effectAdditions =
                [
                    new ObjectEffect_StatValues
                    {
                        statType = statType,
                        effectMode = mode,
                        value = value,
                        multiplier = multiplier,
                    },
                ],
            };
        }

        private static InventoryItemData HeavyAddition(float value, float multiplier)
        {
            return new InventoryItemData(Pr10)
            {
                effectAdditions =
                [
                    new HeavyAttackPrayerEffectValues
                    {
                        statType = EntityStats.StatsTypes.Strength,
                        effectMode = ObjectEffect_Stat.EffectMode.Bonus,
                        value = value,
                        multiplier = multiplier,
                    },
                ],
            };
        }

        private static InventoryItemData TemporalAddition(params ItemTemporalEffect.PenitentEffects[] effects)
        {
            return new InventoryItemData(Pr01)
            {
                effectAdditions =
                [
                    new ItemTemporalEffectValues
                    {
                        temporalEffects = effects.ToList(),
                    },
                ],
            };
        }

        private static InventoryItemStatsPatch CreatePatch(string name, InventoryItemData data)
        {
            return new InventoryItemStatsPatch
            {
                name = name,
                activeType = BaseStatsPatch.ActiveType.Manually,
                statsPatches = [data],
            };
        }

        private static int CountCalls(FakePrayerRuntimeHost runtime, string call)
        {
            return runtime.Calls.Count(x => x.StartsWith(call, StringComparison.Ordinal));
        }

        private sealed class Fixture
        {
            internal FakeItemPatchHost Items { get; set; } = null!;
            internal FakeItemTarget Target { get; set; } = null!;
            internal FakePrayerRuntimeHost Runtime { get; set; } = null!;
            internal FakePenitentState State { get; set; } = null!;
            internal PrayerRuntimeStatePort Port { get; set; } = null!;
        }
    }
}
