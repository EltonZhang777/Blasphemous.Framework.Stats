using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;
using Blasphemous.NewbieEltonLibs.Serialization;
using Framework.Inventory;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Fake-host lifecycle coverage for ticket #110: the serialized power-slash patch reaches the
    /// session-owned Sword Heart runtime, native evaluations consume the active override, target
    /// recreation and revert restore the captured baseline, and runtime state stays out of patch data.
    /// These tests do not prove the Unity/Harmony behavior in the running game.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class SwordHeartPowerSlashLifecycleTests
    {
        [Fact]
        public void SerializedPatchActivatesRuntimeIsIdempotentRecreatesAndRevertsCleanly()
        {
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 1,
                LiveAttackColor = PowerSlashColor.Blue,
                AnimatorType = 6,
                AnimatorLevel = 1,
                AnimatorColor = 0,
            };
            FakeItemTarget originalTarget = host.AddTarget("HE201");
            InventoryItemData data = SerializeAndReadBack(new InventoryItemData("HE201")
            {
                effectAdditions =
                [
                    new PowerSlashesSwordHeartEffectValues
                    {
                        slashColor = PowerSlashColor.Red,
                        attackLevel = 2,
                    },
                ],
            });
            string before = Serialize(data);
            string json = before;
            Assert.Contains("\"slashColor\":\"Red\"", json);
            Assert.Contains("\"attackLevel\":2", json);

            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            InventoryItemStatsPatch patch = CreateItemPatch("he201", data);
            session.Register(patch);
            session.SetActive(patch, true);

            session.RunItemPass();

            Assert.True(session.GetApplier(data).IsApplied);
            Assert.Contains(originalTarget.Components, x => !x.Destroyed && x.ScriptType == typeof(PowerSlashesSwordHeartEffect));
            var applied = (PowerSlashesSwordHeartEffectValues)originalTarget.Components
                .Single(x => !x.Destroyed && x.ScriptType == typeof(PowerSlashesSwordHeartEffect))
                .AppliedValues;
            Assert.Equal(PowerSlashColor.Red, applied.slashColor);
            Assert.Equal(2, applied.attackLevel);

            // Applying the patch captures the native baseline and activates the runtime selection,
            // but does not touch live HE201 state until the next native equip/attack evaluation.
            Assert.True(session.SwordHearts.HasActivePowerSlash);
            Assert.False(session.SwordHearts.LiveOverrideApplied);
            Assert.Equal(1, host.PowerSlashCaptureCount);
            Assert.Equal(0, host.PowerSlashApplyCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(6, host.AnimatorType);

            host.PowerSlashEffectApplied = true;
            Assert.True(SwordHeartPowerSlashAdapter.ApplyEquipOverride(session.SwordHearts, "HE201", host));
            Assert.True(session.SwordHearts.LiveOverrideApplied);
            Assert.True(SwordHeartPowerSlashAdapter.ApplyAttackOverride(session.SwordHearts, host));
            host.EvaluateNativeSwordSlash();
            Assert.Equal(2, host.LastEvaluatedAttackLevel);
            Assert.Equal(PowerSlashColor.Red, host.LastEvaluatedAttackColor);
            Assert.Equal(2, host.AnimatorLevel);
            Assert.Equal(1, host.AnimatorColor);
            Assert.Equal(2, host.PowerSlashApplyCount);

            // A second pass is idempotent: no duplicate component, recapture, or overwrite.
            session.RunItemPass();
            Assert.Single(originalTarget.Components.Where(x => !x.Destroyed));
            Assert.Equal(1, host.PowerSlashCaptureCount);
            Assert.Equal(2, host.PowerSlashApplyCount);
            Assert.True(session.SwordHearts.LiveOverrideApplied);
            Assert.Equal(before, Serialize(data));

            // The game recreates the inventory object while the override is live. The old runtime
            // restores its captured baseline before the new target captures fresh state.
            host.PowerSlashEffectApplied = false;
            host.RemoveTarget("HE201");
            FakeItemTarget recreatedTarget = host.AddTarget("HE201");
            session.RunItemPass();

            Assert.True(session.GetApplier(data).IsApplied);
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(6, host.AnimatorType);
            Assert.Equal(1, host.AnimatorLevel);
            Assert.Equal(0, host.AnimatorColor);
            Assert.Equal(2, host.PowerSlashCaptureCount);
            Assert.True(session.SwordHearts.HasActivePowerSlash);
            Assert.False(session.SwordHearts.LiveOverrideApplied);
            Assert.Equal(2, session.SwordHearts.ActivePowerSlash.AttackLevel);
            Assert.Equal(PowerSlashColor.Red, session.SwordHearts.ActivePowerSlash.AttackColor);
            Assert.Single(recreatedTarget.Components.Where(x => !x.Destroyed && x.ScriptType == typeof(PowerSlashesSwordHeartEffect)));
            Assert.Equal(before, Serialize(data));

            // Equipping the recreated effect uses the still-active override, and revert restores
            // color, level, and animator parameters before destroying the added effect.
            Assert.True(SwordHeartPowerSlashAdapter.ApplyEquipOverride(session.SwordHearts, "HE201", host));
            Assert.Equal(PowerSlashColor.Red, host.LiveAttackColor);
            Assert.Equal(2, host.LiveAttackLevel);
            session.Deactivate(patch);

            Assert.False(session.GetApplier(data).IsApplied);
            Assert.False(session.SwordHearts.HasActivePowerSlash);
            Assert.False(session.SwordHearts.LiveOverrideApplied);
            Assert.Equal(2, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(6, host.AnimatorType);
            Assert.Equal(1, host.AnimatorLevel);
            Assert.Equal(0, host.AnimatorColor);
            Assert.DoesNotContain(recreatedTarget.Components, x => !x.Destroyed && x.ScriptType == typeof(PowerSlashesSwordHeartEffect));
            Assert.Equal(before, Serialize(data));
        }

        [Fact]
        public void InvalidSerializedPowerSlashValuesAreDiagnosedWithoutComponentCaptureOrFalseSuccess()
        {
            foreach (PowerSlashesSwordHeartEffectValues invalid in new[]
            {
                new PowerSlashesSwordHeartEffectValues { attackLevel = 0 },
                new PowerSlashesSwordHeartEffectValues { attackLevel = 3 },
                new PowerSlashesSwordHeartEffectValues { slashColor = (PowerSlashColor)99 },
            })
            {
                var host = new FakeItemPatchHost();
                FakeItemTarget target = host.AddTarget("HE201");
                InventoryItemData data = SerializeAndReadBack(new InventoryItemData("HE201")
                {
                    effectAdditions = [invalid],
                });
                string before = Serialize(data);
                var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
                InventoryItemStatsPatch patch = CreateItemPatch("invalid-he201", data);
                session.Register(patch);
                session.SetActive(patch, true);

                session.RunItemPass();

                Assert.False(session.GetApplier(data).IsApplied);
                Assert.False(session.IsApplied(patch));
                Assert.Contains(host.Diagnostics, message =>
                    message.Contains("attackLevel") || message.Contains("slashColor"));
                Assert.Empty(target.Components.Where(x => !x.Destroyed));
                Assert.Equal(0, host.PowerSlashCaptureCount);
                Assert.Equal(0, host.PowerSlashApplyCount);
                Assert.Equal(0, host.PowerSlashRestoreCount);
                Assert.False(session.SwordHearts.HasActivePowerSlash);
                Assert.Equal(before, Serialize(data));
            }
        }

        [Fact]
        public void DeletionAndAdditionCaptureBeforeDeleteAndRevertRecreatesTheVanillaEffect()
        {
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 1,
                LiveAttackColor = PowerSlashColor.Blue,
                AnimatorType = 3,
                AnimatorLevel = 1,
                AnimatorColor = 0,
            };
            FakeItemTarget target = host.AddTarget("HE201");
            target.Components.Add(new FakeItemComponent(typeof(PowerSlashesSwordHeartEffect))
            {
                Values = new PowerSlashesSwordHeartEffectValues { slashColor = PowerSlashColor.Blue },
            });
            InventoryItemData data = SerializeAndReadBack(new InventoryItemData("HE201")
            {
                effectDeletions = [new PowerSlashesSwordHeartEffectValues { slashColor = PowerSlashColor.Blue }],
                effectAdditions =
                [
                    new PowerSlashesSwordHeartEffectValues
                    {
                        slashColor = PowerSlashColor.Red,
                        attackLevel = 2,
                    },
                ],
            });
            string before = Serialize(data);
            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            InventoryItemStatsPatch patch = CreateItemPatch("replace-he201", data);
            session.Register(patch);
            session.SetActive(patch, true);

            session.RunItemPass();

            List<string> calls = host.Calls.ToList();
            int capture = calls.IndexOf("capture-power-slash");
            int disable = calls.IndexOf("disable:PowerSlashesSwordHeartEffect");
            int destroyVanilla = calls.IndexOf("destroy:PowerSlashesSwordHeartEffect");
            Assert.True(capture >= 0);
            Assert.True(disable > capture, string.Join(",", calls));
            Assert.True(destroyVanilla > capture, string.Join(",", calls));
            Assert.Equal(1, host.PowerSlashCaptureCount);
            Assert.Equal(0, host.PowerSlashApplyCount);
            Assert.Single(target.Components.Where(x => !x.Destroyed));
            Assert.True(session.SwordHearts.HasActivePowerSlash);
            Assert.Equal(2, session.SwordHearts.ActivePowerSlash.AttackLevel);
            Assert.Equal(PowerSlashColor.Red, session.SwordHearts.ActivePowerSlash.AttackColor);

            host.PowerSlashEffectApplied = true;
            Assert.True(SwordHeartPowerSlashAdapter.ApplyEquipOverride(session.SwordHearts, "HE201", host));
            Assert.Equal(2, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Red, host.LiveAttackColor);

            session.Deactivate(patch);

            Assert.False(session.SwordHearts.HasActivePowerSlash);
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(3, host.AnimatorType);
            Assert.Equal(1, host.AnimatorLevel);
            Assert.Equal(0, host.AnimatorColor);
            FakeItemComponent restored = Assert.Single(target.Components.Where(x => !x.Destroyed));
            Assert.Equal(typeof(PowerSlashesSwordHeartEffect), restored.ScriptType);
            var restoredValues = Assert.IsType<PowerSlashesSwordHeartEffectValues>(restored.AppliedValues);
            Assert.Equal(PowerSlashColor.Blue, restoredValues.slashColor);
            Assert.Equal(before, Serialize(data));
        }

        [Fact]
        public void SerializedOmittedSlashColorUsesRegisteredHe201DefaultForNewAndReplacementEffects()
        {
            foreach (bool replace in new[] { false, true })
            {
                var host = new FakeItemPatchHost
                {
                    LiveAttackLevel = 1,
                    LiveAttackColor = PowerSlashColor.Blue,
                    AnimatorType = 5,
                    AnimatorLevel = 1,
                    AnimatorColor = 0,
                };
                FakeItemTarget target = host.AddTarget("HE201");
                if (replace)
                {
                    target.Components.Add(new FakeItemComponent(typeof(PowerSlashesSwordHeartEffect))
                    {
                        Values = new PowerSlashesSwordHeartEffectValues
                        {
                            abilityName = "HE201",
                            slashColor = PowerSlashColor.Blue,
                        },
                    });
                }

                var raw = new InventoryItemData("HE201")
                {
                    effectAdditions = [new PowerSlashesSwordHeartEffectValues()],
                };
                if (replace)
                {
                    // slashColor is omitted from the deletion condition: it remains a wildcard.
                    raw.effectDeletions = [new PowerSlashesSwordHeartEffectValues { abilityName = "HE201" }];
                }
                InventoryItemData data = SerializeAndReadBack(raw);
                string before = Serialize(data);
                var omission = (PowerSlashesSwordHeartEffectValues)data.effectAdditions[0];
                Assert.Null(omission.slashColor);
                Assert.Null(omission.attackLevel);
                if (replace)
                    Assert.Null(Assert.IsType<PowerSlashesSwordHeartEffectValues>(data.effectDeletions[0]).slashColor);

                var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
                InventoryItemStatsPatch patch = CreateItemPatch("omitted-he201-" + replace, data);
                session.Register(patch);
                session.SetActive(patch, true);

                session.RunItemPass();

                Assert.True(session.GetApplier(data).IsApplied);
                Assert.True(session.SwordHearts.HasActivePowerSlash);
                Assert.Equal(2, session.SwordHearts.ActivePowerSlash.AttackLevel);
                Assert.Equal(PowerSlashColor.Red, session.SwordHearts.ActivePowerSlash.AttackColor);
                FakeItemComponent added = Assert.Single(
                    target.Components.Where(x => !x.Destroyed && x.ScriptType == typeof(PowerSlashesSwordHeartEffect)));
                Assert.Same(omission, added.AppliedValues);
                if (replace)
                    Assert.Equal(1, host.PowerSlashReadCount);

                Assert.True(SwordHeartPowerSlashAdapter.ApplyEquipOverride(session.SwordHearts, "HE201", host));
                Assert.Equal(2, host.LiveAttackLevel);
                Assert.Equal(PowerSlashColor.Red, host.LiveAttackColor);

                session.Deactivate(patch);
                Assert.False(session.SwordHearts.HasActivePowerSlash);
                Assert.Equal(1, host.LiveAttackLevel);
                Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
                Assert.Equal(5, host.AnimatorType);
                Assert.Equal(1, host.AnimatorLevel);
                Assert.Equal(0, host.AnimatorColor);
                Assert.Equal(before, Serialize(data));
            }
        }

        [Fact]
        public void InvalidSerializedPowerSlashDeletionsAreDiagnosedBeforeAnyMutationOrAddition()
        {
            foreach (PowerSlashesSwordHeartEffectValues invalidDeletion in new[]
            {
                new PowerSlashesSwordHeartEffectValues { slashColor = (PowerSlashColor)99 },
                new PowerSlashesSwordHeartEffectValues { attackLevel = 0 },
                new PowerSlashesSwordHeartEffectValues { attackLevel = 3 },
                // attackLevel is a runtime-only selection, so even 1 or 2 cannot be a snapshot condition.
                new PowerSlashesSwordHeartEffectValues { attackLevel = 1 },
            })
            {
                var host = new FakeItemPatchHost();
                FakeItemTarget target = host.AddTarget("HE201");
                var vanilla = new FakeItemComponent(typeof(PowerSlashesSwordHeartEffect))
                {
                    Values = new PowerSlashesSwordHeartEffectValues { slashColor = PowerSlashColor.Red },
                };
                target.Components.Add(vanilla);
                InventoryItemData data = SerializeAndReadBack(new InventoryItemData("HE201")
                {
                    effectDeletions = [invalidDeletion],
                    effectAdditions =
                    [
                        new PowerSlashesSwordHeartEffectValues
                        {
                            slashColor = PowerSlashColor.Blue,
                            attackLevel = 1,
                        },
                    ],
                });
                string before = Serialize(data);
                var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
                InventoryItemStatsPatch patch = CreateItemPatch("invalid-deletion-he201", data);
                session.Register(patch);
                session.SetActive(patch, true);

                session.RunItemPass();

                Assert.False(session.GetApplier(data).IsApplied);
                Assert.False(session.IsApplied(patch));
                Assert.Contains(host.Diagnostics, message =>
                    message.Contains("deletion") && message.Contains("PowerSlashesSwordHeartEffectValues"));
                Assert.False(vanilla.Disabled);
                Assert.False(vanilla.Destroyed);
                Assert.Same(vanilla, Assert.Single(target.Components));
                Assert.DoesNotContain(host.Calls, call => call.StartsWith("add:") || call.StartsWith("apply-values:"));
                Assert.Equal(0, host.PowerSlashReadCount);
                Assert.Equal(0, host.PowerSlashCaptureCount);
                Assert.Equal(0, host.PowerSlashApplyCount);
                Assert.Equal(0, host.PowerSlashRestoreCount);
                Assert.False(session.SwordHearts.HasActivePowerSlash);
                Assert.Equal(before, Serialize(data));
            }
        }

        [Fact]
        public void ReplacingAlreadyActiveHe201CapturesNeutralBaselineAndLeavesNoStaleColorLevelOrAnimator()
        {
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 1,
                LiveAttackColor = PowerSlashColor.Blue,
                AnimatorType = 3,
                AnimatorLevel = 1,
                AnimatorColor = 0,
            };
            FakeItemTarget target = host.AddTarget("HE201");
            target.Components.Add(new FakeItemComponent(typeof(PowerSlashesSwordHeartEffect))
            {
                Values = new PowerSlashesSwordHeartEffectValues { slashColor = PowerSlashColor.Red },
            });
            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };

            // The runtime observes the native equip before the original writes HE201's live state.
            Assert.True(SwordHeartPowerSlashAdapter.BeforeNativePowerSlashApply(session.SwordHearts, "HE201", host));
            host.PowerSlashEffectApplied = true;
            host.LiveAttackLevel = 2;
            host.LiveAttackColor = PowerSlashColor.Red;

            InventoryItemData data = SerializeAndReadBack(new InventoryItemData("HE201")
            {
                effectDeletions = [new PowerSlashesSwordHeartEffectValues { slashColor = PowerSlashColor.Red }],
                effectAdditions =
                [
                    new PowerSlashesSwordHeartEffectValues
                    {
                        slashColor = PowerSlashColor.Red,
                        attackLevel = 2,
                    },
                ],
            });
            string before = Serialize(data);
            InventoryItemStatsPatch patch = CreateItemPatch("active-he201", data);
            session.Register(patch);
            session.SetActive(patch, true);

            session.RunItemPass();

            Assert.True(session.SwordHearts.HasActivePowerSlash);
            Assert.Equal(1, host.PowerSlashCaptureCount);
            Assert.Equal(0, host.PowerSlashApplyCount);
            Assert.Equal(2, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Red, host.LiveAttackColor);
            Assert.Single(target.Components.Where(x => !x.Destroyed));

            // Native remove leaves the native Red residue. The postfix restores the captured neutral
            // baseline rather than the already HE201-polluted level 2 / Red state.
            host.PowerSlashEffectApplied = false;
            host.LiveAttackLevel = 1;
            host.AnimatorType = 0;
            host.AnimatorLevel = 0;
            host.AnimatorColor = 0;
            Assert.True(SwordHeartPowerSlashAdapter.RestoreAfterNativeRemove(session.SwordHearts, "HE201", host));
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(3, host.AnimatorType);
            Assert.Equal(1, host.AnimatorLevel);
            Assert.Equal(0, host.AnimatorColor);
            Assert.True(session.SwordHearts.HasActivePowerSlash);
            Assert.False(session.SwordHearts.LiveOverrideApplied);

            // The override writes again on the next equip; revert restores the neutral baseline and
            // clears every active flag without changing serialized patch data.
            Assert.True(SwordHeartPowerSlashAdapter.ApplyEquipOverride(session.SwordHearts, "HE201", host));
            host.EvaluateNativeSwordSlash();
            Assert.Equal(2, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Red, host.LiveAttackColor);
            Assert.Equal(2, host.AnimatorLevel);
            Assert.Equal(1, host.AnimatorColor);

            session.Deactivate(patch);

            Assert.False(session.SwordHearts.HasActivePowerSlash);
            Assert.False(session.SwordHearts.LiveOverrideApplied);
            Assert.Equal(2, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(3, host.AnimatorType);
            Assert.Equal(1, host.AnimatorLevel);
            Assert.Equal(0, host.AnimatorColor);
            Assert.Equal(before, Serialize(data));
        }

        [Fact]
        public void DeletionOnlyPatchRestoresNeutralBaselineAcrossLifetimeRevertAndReapply()
        {
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 1,
                LiveAttackColor = PowerSlashColor.Blue,
                AnimatorType = 5,
                AnimatorLevel = 1,
                AnimatorColor = 0,
            };
            FakeItemTarget target = host.AddTarget("HE201");
            target.Components.Add(new FakeItemComponent(typeof(PowerSlashesSwordHeartEffect))
            {
                Values = new PowerSlashesSwordHeartEffectValues { slashColor = PowerSlashColor.Red },
            });
            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            Assert.True(SwordHeartPowerSlashAdapter.BeforeNativePowerSlashApply(session.SwordHearts, "HE201", host));
            host.PowerSlashEffectApplied = true;
            host.LiveAttackLevel = 2;
            host.LiveAttackColor = PowerSlashColor.Red;
            host.AnimatorType = 1;
            host.AnimatorLevel = 2;
            host.AnimatorColor = 1;

            InventoryItemData data = SerializeAndReadBack(new InventoryItemData("HE201")
            {
                effectDeletions = [new PowerSlashesSwordHeartEffectValues { slashColor = PowerSlashColor.Red }],
            });
            string before = Serialize(data);
            InventoryItemStatsPatch patch = CreateItemPatch("delete-only-he201", data);
            session.Register(patch);
            session.SetActive(patch, true);

            session.RunItemPass();

            Assert.True(session.GetApplier(data).IsApplied);
            Assert.Empty(target.Components.Where(x => !x.Destroyed));
            Assert.Equal(1, host.PowerSlashCaptureCount);
            Assert.Equal(0, host.PowerSlashApplyCount);
            Assert.True(session.SwordHearts.HasPowerSlashOwnership);
            Assert.True(session.SwordHearts.HasPowerSlashDeletionOwnership);
            Assert.False(session.SwordHearts.HasActivePowerSlash);
            Assert.Null(session.SwordHearts.ActivePowerSlash);
            Assert.False(session.SwordHearts.LiveOverrideApplied);
            Assert.Contains("disable:PowerSlashesSwordHeartEffect", host.Calls);
            Assert.Contains("destroy:PowerSlashesSwordHeartEffect", host.Calls);

            // Model the synchronous native removal and its Harmony postfix. Native removal leaves
            // Red behind, so the postfix restores the pre-application neutral baseline.
            SimulateNativePowerSlashRemoval(host);
            Assert.True(SwordHeartPowerSlashAdapter.RestoreAfterNativeRemove(session.SwordHearts, "HE201", host));
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(5, host.AnimatorType);
            Assert.Equal(1, host.AnimatorLevel);
            Assert.Equal(0, host.AnimatorColor);
            Assert.True(session.SwordHearts.HasPowerSlashDeletionOwnership);
            Assert.False(session.SwordHearts.HasActivePowerSlash);
            Assert.False(SwordHeartPowerSlashAdapter.ApplyEquipOverride(session.SwordHearts, "HE201", host));
            Assert.False(SwordHeartPowerSlashAdapter.ApplyAttackOverride(session.SwordHearts, host));
            Assert.Equal(0, host.PowerSlashApplyCount);

            session.Deactivate(patch);

            Assert.False(session.GetApplier(data).IsApplied);
            Assert.False(session.SwordHearts.HasPowerSlashOwnership);
            Assert.False(session.SwordHearts.HasPowerSlashDeletionOwnership);
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            FakeItemComponent restored = Assert.Single(target.Components.Where(x => !x.Destroyed));
            var restoredValues = Assert.IsType<PowerSlashesSwordHeartEffectValues>(restored.AppliedValues);
            Assert.Equal(PowerSlashColor.Red, restoredValues.slashColor);
            Assert.Equal(before, Serialize(data));

            // Reapplying after revert deletes the recreated (unapplied) component using a fresh
            // neutral capture and leaves no stale ownership or live writes.
            host.PowerSlashEffectApplied = false;
            session.SetActive(patch, true);
            session.RunItemPass();

            Assert.True(session.GetApplier(data).IsApplied);
            Assert.Empty(target.Components.Where(x => !x.Destroyed));
            Assert.Equal(2, host.PowerSlashCaptureCount);
            Assert.Equal(0, host.PowerSlashApplyCount);
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.True(session.SwordHearts.HasPowerSlashDeletionOwnership);
            Assert.False(session.SwordHearts.HasActivePowerSlash);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(5, host.AnimatorType);
            Assert.Equal(1, host.AnimatorLevel);
            Assert.Equal(0, host.AnimatorColor);

            session.Deactivate(patch);

            Assert.False(session.GetApplier(data).IsApplied);
            Assert.False(session.SwordHearts.HasPowerSlashOwnership);
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.Single(target.Components.Where(x => !x.Destroyed));
            Assert.Equal(before, Serialize(data));
        }

        [Fact]
        public void DeletionOnlyPatchReleasesOldOwnershipAndCapturesFreshBaselineForRecreatedTarget()
        {
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 1,
                LiveAttackColor = PowerSlashColor.Blue,
                AnimatorType = 3,
                AnimatorLevel = 1,
                AnimatorColor = 0,
            };
            FakeItemTarget oldTarget = host.AddTarget("HE201");
            oldTarget.Components.Add(new FakeItemComponent(typeof(PowerSlashesSwordHeartEffect))
            {
                Values = new PowerSlashesSwordHeartEffectValues { slashColor = PowerSlashColor.Red },
            });
            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            Assert.True(SwordHeartPowerSlashAdapter.BeforeNativePowerSlashApply(session.SwordHearts, "HE201", host));
            host.PowerSlashEffectApplied = true;
            host.LiveAttackLevel = 2;
            host.LiveAttackColor = PowerSlashColor.Red;
            host.AnimatorType = 1;
            host.AnimatorLevel = 2;
            host.AnimatorColor = 1;

            InventoryItemData data = SerializeAndReadBack(new InventoryItemData("HE201")
            {
                effectDeletions = [new PowerSlashesSwordHeartEffectValues { slashColor = PowerSlashColor.Red }],
            });
            string before = Serialize(data);
            InventoryItemStatsPatch patch = CreateItemPatch("delete-only-recreated-he201", data);
            session.Register(patch);
            session.SetActive(patch, true);
            session.RunItemPass();
            Assert.True(session.SwordHearts.HasPowerSlashDeletionOwnership);
            Assert.Empty(oldTarget.Components.Where(x => !x.Destroyed));

            SimulateNativePowerSlashRemoval(host);
            Assert.True(SwordHeartPowerSlashAdapter.RestoreAfterNativeRemove(session.SwordHearts, "HE201", host));
            Assert.Equal(1, host.PowerSlashRestoreCount);

            // The game establishes a new neutral baseline and recreates the inventory target.
            host.LiveAttackLevel = 1;
            host.LiveAttackColor = PowerSlashColor.Blue;
            host.AnimatorType = 7;
            host.AnimatorLevel = 2;
            host.AnimatorColor = 0;
            host.PowerSlashEffectApplied = false;
            host.RemoveTarget("HE201");
            FakeItemTarget recreatedTarget = host.AddTarget("HE201");
            recreatedTarget.Components.Add(new FakeItemComponent(typeof(PowerSlashesSwordHeartEffect))
            {
                Values = new PowerSlashesSwordHeartEffectValues { slashColor = PowerSlashColor.Red },
            });

            session.RunItemPass();

            Assert.True(session.GetApplier(data).IsApplied);
            Assert.Single(oldTarget.Components.Where(x => x.Destroyed));
            Assert.Empty(recreatedTarget.Components.Where(x => !x.Destroyed));
            Assert.Equal(2, host.PowerSlashCaptureCount);
            Assert.Equal(0, host.PowerSlashApplyCount);
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.True(session.SwordHearts.HasPowerSlashDeletionOwnership);
            Assert.False(session.SwordHearts.HasActivePowerSlash);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(7, host.AnimatorType);
            Assert.Equal(2, host.AnimatorLevel);
            Assert.Equal(0, host.AnimatorColor);

            session.Deactivate(patch);

            Assert.False(session.GetApplier(data).IsApplied);
            Assert.False(session.SwordHearts.HasPowerSlashOwnership);
            Assert.Equal(1, host.PowerSlashRestoreCount);
            FakeItemComponent restored = Assert.Single(recreatedTarget.Components.Where(x => !x.Destroyed));
            var restoredValues = Assert.IsType<PowerSlashesSwordHeartEffectValues>(restored.AppliedValues);
            Assert.Equal(PowerSlashColor.Red, restoredValues.slashColor);
            Assert.Equal(before, Serialize(data));
        }

        [Fact]
        public void DeletionOnlyPatchWithoutPreApplicationBaselineIsDiagnosedBeforeAnyMutation()
        {
            var host = new FakeItemPatchHost
            {
                PowerSlashEffectApplied = true,
                LiveAttackLevel = 2,
                LiveAttackColor = PowerSlashColor.Red,
                AnimatorType = 1,
                AnimatorLevel = 2,
                AnimatorColor = 1,
            };
            FakeItemTarget target = host.AddTarget("HE201");
            var component = new FakeItemComponent(typeof(PowerSlashesSwordHeartEffect))
            {
                Values = new PowerSlashesSwordHeartEffectValues { slashColor = PowerSlashColor.Red },
            };
            target.Components.Add(component);
            InventoryItemData data = SerializeAndReadBack(new InventoryItemData("HE201")
            {
                effectDeletions = [new PowerSlashesSwordHeartEffectValues { slashColor = PowerSlashColor.Red }],
            });
            string before = Serialize(data);
            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            InventoryItemStatsPatch patch = CreateItemPatch("delete-missing-baseline-he201", data);
            session.Register(patch);
            session.SetActive(patch, true);

            session.RunItemPass();

            Assert.False(session.GetApplier(data).IsApplied);
            Assert.False(session.IsApplied(patch));
            Assert.Contains(host.Diagnostics, message =>
                message.Contains("neutral baseline") && message.Contains("HE201") && message.Contains("deletion"));
            Assert.Equal(1, host.PowerSlashReadCount);
            Assert.Equal(0, host.PowerSlashCaptureCount);
            Assert.Equal(0, host.PowerSlashApplyCount);
            Assert.Equal(0, host.PowerSlashRestoreCount);
            Assert.DoesNotContain(host.Calls, call =>
                call.StartsWith("disable:")
                || call.StartsWith("destroy:")
                || call.StartsWith("add:")
                || call.StartsWith("apply-values:")
                || call == "capture-power-slash"
                || call.StartsWith("apply-power-slash:")
                || call == "restore-power-slash");
            Assert.Single(target.Components.Where(x => !x.Destroyed));
            Assert.False(component.Disabled);
            Assert.False(component.Destroyed);
            Assert.False(session.SwordHearts.HasPowerSlashOwnership);
            Assert.False(session.SwordHearts.HasPowerSlashDeletionOwnership);
            Assert.Equal(2, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Red, host.LiveAttackColor);
            Assert.Equal(1, host.AnimatorType);
            Assert.Equal(2, host.AnimatorLevel);
            Assert.Equal(1, host.AnimatorColor);
            Assert.Equal(before, Serialize(data));
        }

        [Fact]
        public void DeletionOnlyConditionMatchingNoPowerSlashComponentNeitherAcquiresNorBlocksOwnership()
        {
            foreach (bool includeMismatchedComponent in new[] { false, true })
            {
                var host = new FakeItemPatchHost
                {
                    LiveAttackLevel = 1,
                    LiveAttackColor = PowerSlashColor.Blue,
                    AnimatorType = 4,
                    AnimatorLevel = 1,
                    AnimatorColor = 0,
                };
                FakeItemTarget target = host.AddTarget("HE201");
                if (includeMismatchedComponent)
                {
                    target.Components.Add(new FakeItemComponent(typeof(PowerSlashesSwordHeartEffect))
                    {
                        Values = new PowerSlashesSwordHeartEffectValues { slashColor = PowerSlashColor.Blue },
                    });
                }
                InventoryItemData data = SerializeAndReadBack(new InventoryItemData("HE201")
                {
                    effectDeletions = [new PowerSlashesSwordHeartEffectValues { slashColor = PowerSlashColor.Red }],
                });
                string before = Serialize(data);
                var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
                InventoryItemStatsPatch patch = CreateItemPatch("delete-no-match-he201", data);
                session.Register(patch);
                session.SetActive(patch, true);

                session.RunItemPass();

                Assert.True(session.GetApplier(data).IsApplied);
                Assert.Equal(includeMismatchedComponent ? 1 : 0, target.Components.Count(x => !x.Destroyed));
                if (includeMismatchedComponent)
                    Assert.False(Assert.Single(target.Components).Disabled);
                Assert.Equal(0, host.PowerSlashCaptureCount);
                Assert.Equal(0, host.PowerSlashApplyCount);
                Assert.Equal(0, host.PowerSlashRestoreCount);
                Assert.False(session.SwordHearts.HasPowerSlashOwnership);
                Assert.False(session.SwordHearts.HasPowerSlashDeletionOwnership);
                Assert.False(session.SwordHearts.HasActivePowerSlash);
                Assert.DoesNotContain(host.Calls, call =>
                    call.StartsWith("disable:")
                    || call.StartsWith("destroy:")
                    || call == "capture-power-slash"
                    || call == "restore-power-slash");

                // No-match must not reserve the shared runtime against a later valid owner.
                var otherOwner = new object();
                var values = new PowerSlashesSwordHeartEffectValues
                {
                    slashColor = PowerSlashColor.Blue,
                    attackLevel = 1,
                };
                Assert.True(session.SwordHearts.TryReservePowerSlash(
                    otherOwner,
                    "HE201",
                    values,
                    host,
                    out string diagnostic), diagnostic);
                Assert.Equal(1, host.PowerSlashCaptureCount);
                Assert.False(session.SwordHearts.HasPowerSlashDeletionOwnership);
                Assert.True(session.SwordHearts.HasPowerSlashOwnership);
                Assert.True(session.SwordHearts.ReleasePowerSlash(otherOwner, host));
                Assert.Equal(0, host.PowerSlashRestoreCount);

                session.Deactivate(patch);

                Assert.False(session.GetApplier(data).IsApplied);
                Assert.False(session.SwordHearts.HasPowerSlashOwnership);
                Assert.Equal(0, host.PowerSlashRestoreCount);
                Assert.Equal(includeMismatchedComponent ? 1 : 0, target.Components.Count(x => !x.Destroyed));
                Assert.Equal(before, Serialize(data));
            }
        }

        private static void SimulateNativePowerSlashRemoval(FakeItemPatchHost host)
        {
            host.PowerSlashEffectApplied = false;
            // Native UnsetPowerSlashes restores prevAttackLevel and resets animator parameters but
            // leaves AttackColor behind.
            host.LiveAttackLevel = 1;
            host.AnimatorType = 0;
            host.AnimatorLevel = 0;
            host.AnimatorColor = 0;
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
