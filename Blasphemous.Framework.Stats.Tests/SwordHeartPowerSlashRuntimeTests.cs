using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Pins the shared Sword Heart runtime boundary without Unity: an inactive runtime is neutral,
    /// a reserved override only becomes active when committed, native evaluations consume its live
    /// state, and restoration returns the captured color, attack level and animator parameters.
    /// </summary>
    public sealed class SwordHeartPowerSlashRuntimeTests
    {
        [Fact]
        public void InactiveRuntimeIsBehaviorNeutral()
        {
            var runtime = new SwordHeartRuntimeState();
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 1,
                LiveAttackColor = PowerSlashColor.Red,
                AnimatorType = 4,
                AnimatorLevel = 1,
                AnimatorColor = 1,
            };
            var owner = new object();

            Assert.False(SwordHeartPowerSlashAdapter.ApplyEquipOverride(runtime, "HE201", host));
            Assert.False(SwordHeartPowerSlashAdapter.ApplyAttackOverride(runtime, host));
            Assert.False(SwordHeartPowerSlashAdapter.RestoreAfterNativeRemove(runtime, "HE201", host));
            Assert.False(runtime.ReleasePowerSlash(owner, host));

            Assert.Equal(0, host.PowerSlashCaptureCount);
            Assert.Equal(0, host.PowerSlashApplyCount);
            Assert.Equal(0, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Red, host.LiveAttackColor);
            Assert.Equal(4, host.AnimatorType);
        }

        [Fact]
        public void ReservedOverrideBecomesActiveOnlyWhenCommittedAndNativeEvaluationConsumesIt()
        {
            var runtime = new SwordHeartRuntimeState();
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 1,
                LiveAttackColor = PowerSlashColor.Blue,
                AnimatorType = 5,
                AnimatorLevel = 1,
                AnimatorColor = 0,
            };
            var owner = new object();
            var values = new PowerSlashesSwordHeartEffectValues
            {
                slashColor = PowerSlashColor.Red,
                attackLevel = 2,
            };

            Assert.True(runtime.TryReservePowerSlash(owner, "HE201", values, host, out string diagnostic), diagnostic);
            Assert.Null(diagnostic);
            Assert.False(runtime.HasActivePowerSlash);
            Assert.Equal(1, host.PowerSlashCaptureCount);
            Assert.Equal(0, host.PowerSlashApplyCount);

            // The native equip postfix must not run for a different item, and an attack is not
            // overridden while the live power-slash effect is not applied.
            Assert.True(runtime.CommitReservedPowerSlash(owner, out diagnostic), diagnostic);
            Assert.True(runtime.HasActivePowerSlash);
            Assert.False(runtime.LiveOverrideApplied);
            Assert.False(SwordHeartPowerSlashAdapter.ApplyEquipOverride(runtime, "HE202", host));
            Assert.False(SwordHeartPowerSlashAdapter.ApplyAttackOverride(runtime, host));
            Assert.Equal(0, host.PowerSlashApplyCount);

            Assert.True(SwordHeartPowerSlashAdapter.ApplyEquipOverride(runtime, "HE201", host));
            Assert.True(runtime.LiveOverrideApplied);
            Assert.Equal(2, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Red, host.LiveAttackColor);

            host.PowerSlashEffectApplied = true;
            Assert.True(SwordHeartPowerSlashAdapter.ApplyAttackOverride(runtime, host));
            host.EvaluateNativeSwordSlash();

            Assert.Equal(2, host.PowerSlashApplyCount);
            Assert.Equal(2, host.LastEvaluatedAttackLevel);
            Assert.Equal(PowerSlashColor.Red, host.LastEvaluatedAttackColor);
            Assert.Equal(2, host.AnimatorLevel);
            Assert.Equal(1, host.AnimatorColor);
        }

        [Fact]
        public void LevelOneSelectsOnlyTheRegisteredNativeLevelOneSlash()
        {
            var runtime = new SwordHeartRuntimeState();
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 2,
                LiveAttackColor = PowerSlashColor.Red,
                AnimatorType = 4,
                AnimatorLevel = 2,
                AnimatorColor = 1,
            };
            var owner = new object();
            var values = new PowerSlashesSwordHeartEffectValues
            {
                slashColor = PowerSlashColor.Red,
                attackLevel = 1,
            };

            Assert.True(runtime.TryReservePowerSlash(owner, "HE201", values, host, out string diagnostic), diagnostic);
            Assert.True(runtime.CommitReservedPowerSlash(owner, out diagnostic), diagnostic);
            Assert.True(SwordHeartPowerSlashAdapter.ApplyEquipOverride(runtime, "he201", host));
            host.PowerSlashEffectApplied = true;
            Assert.True(SwordHeartPowerSlashAdapter.ApplyAttackOverride(runtime, host));
            host.EvaluateNativeSwordSlash();

            Assert.Equal(1, host.LastEvaluatedAttackLevel);
            // Native SetSwordSlash forces Default color at level 1 even when AttackColor is Red.
            Assert.Equal(PowerSlashColor.Blue, host.LastEvaluatedAttackColor);
            Assert.Equal(1, host.AnimatorLevel);
            Assert.Equal(0, host.AnimatorColor);
        }

        [Fact]
        public void OmittedSlashSettingsSelectTheNativePowerSlashDefaults()
        {
            var runtime = new SwordHeartRuntimeState();
            var host = new FakeItemPatchHost();
            var owner = new object();
            var values = new PowerSlashesSwordHeartEffectValues();

            Assert.True(runtime.TryReservePowerSlash(owner, "HE201", values, host, out string diagnostic), diagnostic);
            Assert.True(runtime.CommitReservedPowerSlash(owner, out diagnostic), diagnostic);
            Assert.True(SwordHeartPowerSlashAdapter.ApplyEquipOverride(runtime, "HE201", host));

            Assert.Equal(2, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Red, host.LiveAttackColor);
        }

        [Fact]
        public void NativeApplyBeforeBaselineCaptureUsesNeutralStateWhenHe201WasAlreadyActive()
        {
            var runtime = new SwordHeartRuntimeState();
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 1,
                LiveAttackColor = PowerSlashColor.Blue,
                AnimatorType = 3,
                AnimatorLevel = 1,
                AnimatorColor = 0,
            };
            var owner = new object();

            // Native OnApplyEffect is about to run. Only the read-only pre-application observation
            // is allowed before the original writes the HE201 state.
            Assert.True(SwordHeartPowerSlashAdapter.BeforeNativePowerSlashApply(runtime, "HE201", host));
            Assert.Equal(1, host.PowerSlashCaptureCount);
            Assert.Equal(0, host.PowerSlashApplyCount);
            Assert.Equal(0, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);

            // Vanilla HE201 has already applied before this Stats patch is installed.
            host.PowerSlashEffectApplied = true;
            host.LiveAttackLevel = 2;
            host.LiveAttackColor = PowerSlashColor.Red;

            var values = new PowerSlashesSwordHeartEffectValues
            {
                slashColor = PowerSlashColor.Red,
                attackLevel = 2,
            };
            Assert.True(runtime.TryReservePowerSlash(owner, "HE201", values, host, out string diagnostic), diagnostic);
            Assert.True(runtime.CommitReservedPowerSlash(owner, out diagnostic), diagnostic);
            Assert.Equal(1, host.PowerSlashCaptureCount);

            Assert.True(SwordHeartPowerSlashAdapter.ApplyEquipOverride(runtime, "HE201", host));
            host.EvaluateNativeSwordSlash();
            Assert.Equal(2, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Red, host.LiveAttackColor);

            // Native removal restores only prevAttackLevel and reset animator parameters, leaving
            // the Red color behind. The postfix must restore the neutral pre-application baseline.
            host.PowerSlashEffectApplied = false;
            host.LiveAttackLevel = 1;
            host.LiveAttackColor = PowerSlashColor.Red;
            host.AnimatorType = 0;
            host.AnimatorLevel = 0;
            host.AnimatorColor = 0;

            Assert.True(SwordHeartPowerSlashAdapter.RestoreAfterNativeRemove(runtime, "HE201", host));
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(3, host.AnimatorType);
            Assert.Equal(1, host.AnimatorLevel);
            Assert.Equal(0, host.AnimatorColor);
            Assert.True(runtime.HasActivePowerSlash);
            Assert.False(runtime.LiveOverrideApplied);

            // A later native apply must not overwrite the cached neutral baseline with the
            // override or native state, and the next removal restores the same neutral state.
            Assert.False(SwordHeartPowerSlashAdapter.BeforeNativePowerSlashApply(runtime, "HE201", host));
            Assert.Equal(1, host.PowerSlashCaptureCount);
            host.PowerSlashEffectApplied = true;
            host.LiveAttackLevel = 2;
            host.LiveAttackColor = PowerSlashColor.Red;
            host.AnimatorType = 8;
            host.AnimatorLevel = 2;
            host.AnimatorColor = 1;
            Assert.True(SwordHeartPowerSlashAdapter.ApplyEquipOverride(runtime, "HE201", host));
            Assert.True(SwordHeartPowerSlashAdapter.RestoreAfterNativeRemove(runtime, "HE201", host));
            Assert.Equal(2, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(3, host.AnimatorType);
            Assert.Equal(1, host.AnimatorLevel);
            Assert.Equal(0, host.AnimatorColor);

            Assert.True(runtime.ReleasePowerSlash(owner, host));
            Assert.Equal(2, host.PowerSlashRestoreCount);
            Assert.False(runtime.HasActivePowerSlash);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(3, host.AnimatorType);
            Assert.Equal(1, host.AnimatorLevel);
            Assert.Equal(0, host.AnimatorColor);
        }

        [Fact]
        public void ReleasingAnOverrideOfAnAlreadyActiveHe201RestoresNeutralBaselineNotLiveRedOrLevelTwo()
        {
            var runtime = new SwordHeartRuntimeState();
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 1,
                LiveAttackColor = PowerSlashColor.Blue,
                AnimatorType = 5,
                AnimatorLevel = 1,
                AnimatorColor = 0,
            };
            var owner = new object();
            Assert.True(SwordHeartPowerSlashAdapter.BeforeNativePowerSlashApply(runtime, "he201", host));
            host.PowerSlashEffectApplied = true;
            host.LiveAttackLevel = 2;
            host.LiveAttackColor = PowerSlashColor.Red;

            var values = new PowerSlashesSwordHeartEffectValues
            {
                slashColor = PowerSlashColor.Red,
                attackLevel = 2,
            };
            Assert.True(runtime.TryReservePowerSlash(owner, "HE201", values, host, out string diagnostic), diagnostic);
            Assert.True(runtime.CommitReservedPowerSlash(owner, out diagnostic), diagnostic);
            Assert.True(SwordHeartPowerSlashAdapter.ApplyEquipOverride(runtime, "HE201", host));
            host.EvaluateNativeSwordSlash();
            Assert.Equal(2, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Red, host.LiveAttackColor);
            Assert.Equal(2, host.AnimatorLevel);
            Assert.Equal(1, host.AnimatorColor);

            Assert.True(runtime.ReleasePowerSlash(owner, host));
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.PowerSlashCaptureCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(5, host.AnimatorType);
            Assert.Equal(1, host.AnimatorLevel);
            Assert.Equal(0, host.AnimatorColor);
            Assert.False(runtime.HasActivePowerSlash);
            Assert.False(runtime.LiveOverrideApplied);

            Assert.False(runtime.ReleasePowerSlash(owner, host));
            Assert.Equal(1, host.PowerSlashRestoreCount);
        }

        [Fact]
        public void AppliedHe201WithoutPreApplicationObservationIsRejectedInsteadOfCapturingPollutedLiveState()
        {
            var runtime = new SwordHeartRuntimeState();
            var host = new FakeItemPatchHost
            {
                PowerSlashEffectApplied = true,
                LiveAttackLevel = 2,
                LiveAttackColor = PowerSlashColor.Red,
            };
            var values = new PowerSlashesSwordHeartEffectValues
            {
                slashColor = PowerSlashColor.Blue,
                attackLevel = 1,
            };

            Assert.False(runtime.TryReservePowerSlash(new object(), "HE201", values, host, out string diagnostic));
            Assert.Contains("neutral baseline", diagnostic);
            Assert.Equal(0, host.PowerSlashCaptureCount);
            Assert.Equal(0, host.PowerSlashApplyCount);
            Assert.Equal(0, host.PowerSlashRestoreCount);
            Assert.False(runtime.HasActivePowerSlash);
        }

        [Fact]
        public void NativeRemoveWhileAReservationIsPendingRestoresNeutralBaselineBeforeCommitOrRelease()
        {
            var runtime = new SwordHeartRuntimeState();
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 1,
                LiveAttackColor = PowerSlashColor.Blue,
                AnimatorType = 7,
                AnimatorLevel = 1,
                AnimatorColor = 0,
            };
            var owner = new object();
            Assert.True(SwordHeartPowerSlashAdapter.BeforeNativePowerSlashApply(runtime, "HE201", host));
            host.PowerSlashEffectApplied = true;
            host.LiveAttackLevel = 2;
            host.LiveAttackColor = PowerSlashColor.Red;
            var values = new PowerSlashesSwordHeartEffectValues
            {
                slashColor = PowerSlashColor.Blue,
                attackLevel = 1,
            };
            Assert.True(runtime.TryReservePowerSlash(owner, "HE201", values, host, out string diagnostic), diagnostic);

            // Native deletion runs during Apply, while the applier still holds only a reservation.
            host.PowerSlashEffectApplied = false;
            host.LiveAttackLevel = 1;
            host.AnimatorType = 0;
            host.AnimatorLevel = 0;
            host.AnimatorColor = 0;
            Assert.True(SwordHeartPowerSlashAdapter.RestoreAfterNativeRemove(runtime, "HE201", host));
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(7, host.AnimatorType);
            Assert.Equal(1, host.AnimatorLevel);
            Assert.False(runtime.HasActivePowerSlash);
            Assert.False(runtime.LiveOverrideApplied);

            Assert.True(runtime.CommitReservedPowerSlash(owner, out diagnostic), diagnostic);
            Assert.True(runtime.HasActivePowerSlash);
            Assert.True(runtime.ReleasePowerSlash(owner, host));
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(7, host.AnimatorType);
        }

        [Fact]
        public void NativeRemoveRestoresCapturedStateWithoutLosingTheActiveOverride()
        {
            var runtime = new SwordHeartRuntimeState();
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 1,
                LiveAttackColor = PowerSlashColor.Blue,
                AnimatorType = 6,
                AnimatorLevel = 1,
                AnimatorColor = 0,
            };
            var owner = new object();
            var values = new PowerSlashesSwordHeartEffectValues
            {
                slashColor = PowerSlashColor.Red,
                attackLevel = 2,
            };

            Assert.True(runtime.TryReservePowerSlash(owner, "HE201", values, host, out string diagnostic), diagnostic);
            Assert.True(runtime.CommitReservedPowerSlash(owner, out diagnostic), diagnostic);
            Assert.True(SwordHeartPowerSlashAdapter.ApplyEquipOverride(runtime, "HE201", host));
            host.EvaluateNativeSwordSlash();
            Assert.Equal(2, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Red, host.LiveAttackColor);
            Assert.Equal(2, host.AnimatorLevel);
            Assert.Equal(1, host.AnimatorColor);

            // Native UnsetPowerSlashes restores the level, resets the animator parameters, and
            // leaves the slash color at the overridden value.
            host.PowerSlashEffectApplied = false;
            host.LiveAttackLevel = 1;
            host.AnimatorType = 0;
            host.AnimatorLevel = 0;
            host.AnimatorColor = 0;

            Assert.True(SwordHeartPowerSlashAdapter.RestoreAfterNativeRemove(runtime, "HE201", host));
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(6, host.AnimatorType);
            Assert.Equal(1, host.AnimatorLevel);
            Assert.Equal(0, host.AnimatorColor);
            Assert.True(runtime.HasActivePowerSlash);
            Assert.False(runtime.LiveOverrideApplied);

            // Re-equipping the same active patch reasserts the override.
            Assert.True(SwordHeartPowerSlashAdapter.ApplyEquipOverride(runtime, "HE201", host));
            Assert.Equal(2, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Red, host.LiveAttackColor);
        }

        [Fact]
        public void ReleasingAnAppliedOverrideRestoresEverythingAndLeavesNoActiveResidue()
        {
            var runtime = new SwordHeartRuntimeState();
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 1,
                LiveAttackColor = PowerSlashColor.Blue,
                AnimatorType = 7,
                AnimatorLevel = 1,
                AnimatorColor = 0,
            };
            var owner = new object();
            var values = new PowerSlashesSwordHeartEffectValues
            {
                slashColor = PowerSlashColor.Red,
                attackLevel = 2,
            };

            Assert.True(runtime.TryReservePowerSlash(owner, "HE201", values, host, out string diagnostic), diagnostic);
            Assert.True(runtime.CommitReservedPowerSlash(owner, out diagnostic), diagnostic);
            Assert.True(SwordHeartPowerSlashAdapter.ApplyEquipOverride(runtime, "HE201", host));
            host.EvaluateNativeSwordSlash();

            Assert.True(runtime.ReleasePowerSlash(owner, host));
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(7, host.AnimatorType);
            Assert.Equal(1, host.AnimatorLevel);
            Assert.Equal(0, host.AnimatorColor);
            Assert.False(runtime.HasActivePowerSlash);
            Assert.False(runtime.LiveOverrideApplied);

            Assert.False(runtime.ReleasePowerSlash(owner, host));
            Assert.False(SwordHeartPowerSlashAdapter.ApplyEquipOverride(runtime, "HE201", host));
            host.PowerSlashEffectApplied = true;
            Assert.False(SwordHeartPowerSlashAdapter.ApplyAttackOverride(runtime, host));
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.PowerSlashApplyCount);
        }

        [Fact]
        public void ReleasingAnUnconsumedReservationDoesNotOverwriteLiveChanges()
        {
            var runtime = new SwordHeartRuntimeState();
            var host = new FakeItemPatchHost();
            var owner = new object();
            var values = new PowerSlashesSwordHeartEffectValues
            {
                slashColor = PowerSlashColor.Red,
                attackLevel = 2,
            };

            Assert.True(runtime.TryReservePowerSlash(owner, "HE201", values, host, out string diagnostic), diagnostic);
            Assert.True(runtime.CommitReservedPowerSlash(owner, out diagnostic), diagnostic);
            host.LiveAttackLevel = 1;
            host.LiveAttackColor = PowerSlashColor.Blue;
            host.AnimatorType = 8;

            Assert.True(runtime.ReleasePowerSlash(owner, host));
            Assert.Equal(0, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(8, host.AnimatorType);
            Assert.False(runtime.HasActivePowerSlash);
        }

        [Fact]
        public void ASecondOwnerCannotReplaceActiveOrReservedOverrideAndInvalidValuesAreRejected()
        {
            var runtime = new SwordHeartRuntimeState();
            var host = new FakeItemPatchHost();
            var first = new object();
            var second = new object();
            var values = new PowerSlashesSwordHeartEffectValues
            {
                slashColor = PowerSlashColor.Red,
                attackLevel = 1,
            };

            Assert.False(runtime.TryReservePowerSlash(
                first,
                "HE201",
                new PowerSlashesSwordHeartEffectValues { attackLevel = 3 },
                host,
                out string invalidDiagnostic));
            Assert.Contains("attackLevel", invalidDiagnostic);
            Assert.Equal(0, host.PowerSlashCaptureCount);

            Assert.True(runtime.TryReservePowerSlash(first, "HE201", values, host, out string diagnostic), diagnostic);
            Assert.False(runtime.TryReservePowerSlash(second, "HE201", values, host, out diagnostic));
            Assert.Contains("HE201", diagnostic);
            Assert.Equal(1, host.PowerSlashCaptureCount);

            Assert.True(runtime.CommitReservedPowerSlash(first, out diagnostic), diagnostic);
            Assert.False(runtime.TryReservePowerSlash(second, "HE201", values, host, out diagnostic));
            Assert.Contains("HE201", diagnostic);
            Assert.Equal(PowerSlashColor.Red, runtime.ActivePowerSlash.AttackColor);
            Assert.Equal(1, host.PowerSlashCaptureCount);
        }

        [Fact]
        public void UnownedNativeCyclesClearBookkeepingAndLaterOwnershipUsesTheCurrentCycleBaseline()
        {
            var runtime = new SwordHeartRuntimeState();
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 1,
                LiveAttackColor = PowerSlashColor.Blue,
                AnimatorType = 3,
                AnimatorLevel = 1,
                AnimatorColor = 0,
            };

            // First unowned native application/removal cycle. The pre-application observation is
            // read-only; unowned native removal leaves its residue untouched and clears the entry.
            Assert.True(SwordHeartPowerSlashAdapter.BeforeNativePowerSlashApply(runtime, "HE201", host));
            Assert.Equal(1, host.PowerSlashCaptureCount);
            host.PowerSlashEffectApplied = true;
            host.LiveAttackLevel = 2;
            host.LiveAttackColor = PowerSlashColor.Red;
            host.AnimatorType = 1;
            host.AnimatorLevel = 2;
            host.AnimatorColor = 1;
            host.PowerSlashEffectApplied = false;
            host.LiveAttackLevel = 1;
            host.AnimatorType = 0;
            host.AnimatorLevel = 0;
            host.AnimatorColor = 0;
            Assert.False(SwordHeartPowerSlashAdapter.RestoreAfterNativeRemove(runtime, "HE201", host));
            Assert.Equal(0, host.PowerSlashApplyCount);
            Assert.Equal(0, host.PowerSlashRestoreCount);
            Assert.Equal(PowerSlashColor.Red, host.LiveAttackColor);

            // Gameplay establishes a different neutral baseline before the next native cycle.
            host.LiveAttackLevel = 1;
            host.LiveAttackColor = PowerSlashColor.Blue;
            host.AnimatorType = 5;
            host.AnimatorLevel = 2;
            host.AnimatorColor = 0;
            Assert.True(SwordHeartPowerSlashAdapter.BeforeNativePowerSlashApply(runtime, "he201", host));
            Assert.Equal(2, host.PowerSlashCaptureCount);
            host.PowerSlashEffectApplied = true;
            host.LiveAttackLevel = 2;
            host.LiveAttackColor = PowerSlashColor.Red;
            host.PowerSlashEffectApplied = false;
            host.LiveAttackLevel = 1;
            host.AnimatorType = 0;
            host.AnimatorLevel = 0;
            host.AnimatorColor = 0;
            Assert.False(SwordHeartPowerSlashAdapter.RestoreAfterNativeRemove(runtime, "HE201", host));
            Assert.Equal(0, host.PowerSlashApplyCount);
            Assert.Equal(0, host.PowerSlashRestoreCount);
            Assert.False(runtime.HasPowerSlashOwnership);

            // A third current cycle establishes another neutral baseline and is still native-active
            // when Stats reserves an addition. Reservation must consume that current baseline.
            host.LiveAttackLevel = 1;
            host.LiveAttackColor = PowerSlashColor.Blue;
            host.AnimatorType = 7;
            host.AnimatorLevel = 2;
            host.AnimatorColor = 0;
            Assert.True(SwordHeartPowerSlashAdapter.BeforeNativePowerSlashApply(runtime, "HE201", host));
            Assert.Equal(3, host.PowerSlashCaptureCount);
            host.PowerSlashEffectApplied = true;
            host.LiveAttackLevel = 2;
            host.LiveAttackColor = PowerSlashColor.Red;
            host.AnimatorType = 8;
            host.AnimatorLevel = 2;
            host.AnimatorColor = 1;

            var owner = new object();
            var values = new PowerSlashesSwordHeartEffectValues
            {
                slashColor = PowerSlashColor.Red,
                attackLevel = 2,
            };
            Assert.True(runtime.TryReservePowerSlash(owner, "HE201", values, host, out string diagnostic), diagnostic);
            Assert.Equal(3, host.PowerSlashCaptureCount);
            Assert.True(runtime.CommitReservedPowerSlash(owner, out diagnostic), diagnostic);
            Assert.True(SwordHeartPowerSlashAdapter.ApplyEquipOverride(runtime, "HE201", host));
            Assert.Equal(1, host.PowerSlashApplyCount);

            // Native removal under Stats ownership restores the fresh third-cycle baseline, not an
            // obsolete earlier cycle and not the native Red residue.
            host.PowerSlashEffectApplied = false;
            host.LiveAttackLevel = 1;
            host.AnimatorType = 0;
            host.AnimatorLevel = 0;
            host.AnimatorColor = 0;
            Assert.True(SwordHeartPowerSlashAdapter.RestoreAfterNativeRemove(runtime, "HE201", host));
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(7, host.AnimatorType);
            Assert.Equal(2, host.AnimatorLevel);
            Assert.Equal(0, host.AnimatorColor);
            Assert.True(runtime.HasActivePowerSlash);

            Assert.True(runtime.ReleasePowerSlash(owner, host));
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.False(runtime.HasPowerSlashOwnership);
            Assert.False(runtime.HasActivePowerSlash);
        }

        [Fact]
        public void DeletionOnlyOwnershipRestoresBaselineWithoutBecomingAnActiveAdditionOverride()
        {
            var runtime = new SwordHeartRuntimeState();
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 1,
                LiveAttackColor = PowerSlashColor.Blue,
                AnimatorType = 4,
                AnimatorLevel = 1,
                AnimatorColor = 0,
            };
            var owner = new object();
            Assert.True(SwordHeartPowerSlashAdapter.BeforeNativePowerSlashApply(runtime, "HE201", host));
            host.PowerSlashEffectApplied = true;
            host.LiveAttackLevel = 2;
            host.LiveAttackColor = PowerSlashColor.Red;
            host.AnimatorType = 1;
            host.AnimatorLevel = 2;
            host.AnimatorColor = 1;

            Assert.True(runtime.TryOwnPowerSlashDeletion(owner, "HE201", host, out string diagnostic), diagnostic);
            Assert.True(runtime.HasPowerSlashOwnership);
            Assert.True(runtime.HasPowerSlashDeletionOwnership);
            Assert.False(runtime.HasActivePowerSlash);
            Assert.Null(runtime.ActivePowerSlash);
            Assert.False(runtime.LiveOverrideApplied);
            Assert.Equal(1, host.PowerSlashCaptureCount);
            Assert.Equal(0, host.PowerSlashApplyCount);
            Assert.Equal(0, host.PowerSlashRestoreCount);

            Assert.False(SwordHeartPowerSlashAdapter.ApplyEquipOverride(runtime, "HE201", host));
            Assert.False(SwordHeartPowerSlashAdapter.ApplyAttackOverride(runtime, host));
            runtime.MarkPowerSlashLiveApplied();
            Assert.False(runtime.LiveOverrideApplied);

            host.PowerSlashEffectApplied = false;
            host.LiveAttackLevel = 1;
            host.AnimatorType = 0;
            host.AnimatorLevel = 0;
            host.AnimatorColor = 0;
            Assert.True(SwordHeartPowerSlashAdapter.RestoreAfterNativeRemove(runtime, "HE201", host));
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(4, host.AnimatorType);
            Assert.Equal(1, host.AnimatorLevel);
            Assert.Equal(0, host.AnimatorColor);
            Assert.True(runtime.HasPowerSlashDeletionOwnership);
            Assert.False(runtime.HasActivePowerSlash);
            Assert.False(SwordHeartPowerSlashAdapter.ApplyEquipOverride(runtime, "HE201", host));
            Assert.Equal(0, host.PowerSlashApplyCount);

            Assert.True(runtime.ReleasePowerSlash(owner, host));
            Assert.Equal(1, host.PowerSlashRestoreCount);
            Assert.False(runtime.HasPowerSlashOwnership);
            Assert.False(runtime.HasPowerSlashDeletionOwnership);
        }

        [Fact]
        public void DeletionOnlyOwnershipRejectsPollutedHe201AndSharesTheSingleOwnerBoundary()
        {
            var pollutedHost = new FakeItemPatchHost
            {
                PowerSlashEffectApplied = true,
                LiveAttackLevel = 2,
                LiveAttackColor = PowerSlashColor.Red,
            };
            var pollutedRuntime = new SwordHeartRuntimeState();
            var rejectedOwner = new object();
            Assert.False(pollutedRuntime.TryOwnPowerSlashDeletion(
                rejectedOwner,
                "HE201",
                pollutedHost,
                out string diagnostic));
            Assert.Contains("neutral baseline", diagnostic);
            Assert.Equal(0, pollutedHost.PowerSlashCaptureCount);
            Assert.Equal(0, pollutedHost.PowerSlashApplyCount);
            Assert.Equal(0, pollutedHost.PowerSlashRestoreCount);
            Assert.False(pollutedRuntime.HasPowerSlashOwnership);

            var runtime = new SwordHeartRuntimeState();
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 1,
                LiveAttackColor = PowerSlashColor.Blue,
            };
            var additionOwner = new object();
            var deletionOwner = new object();
            var values = new PowerSlashesSwordHeartEffectValues
            {
                slashColor = PowerSlashColor.Red,
                attackLevel = 2,
            };

            Assert.True(runtime.TryReservePowerSlash(
                additionOwner,
                "HE201",
                values,
                host,
                out diagnostic), diagnostic);
            Assert.False(runtime.TryOwnPowerSlashDeletion(
                deletionOwner,
                "HE201",
                host,
                out diagnostic));
            Assert.Contains("HE201", diagnostic);
            Assert.Equal(1, host.PowerSlashCaptureCount);
            Assert.False(runtime.HasPowerSlashDeletionOwnership);

            Assert.True(runtime.CommitReservedPowerSlash(additionOwner, out diagnostic), diagnostic);
            Assert.False(runtime.TryOwnPowerSlashDeletion(
                deletionOwner,
                "HE201",
                host,
                out diagnostic));
            Assert.True(runtime.HasActivePowerSlash);
            Assert.True(runtime.ReleasePowerSlash(additionOwner, host));

            Assert.True(runtime.TryOwnPowerSlashDeletion(
                deletionOwner,
                "HE201",
                host,
                out diagnostic), diagnostic);
            Assert.True(runtime.HasPowerSlashDeletionOwnership);
            Assert.False(runtime.HasActivePowerSlash);
            Assert.False(runtime.TryReservePowerSlash(
                new object(),
                "HE201",
                values,
                host,
                out diagnostic));
            Assert.Contains("HE201", diagnostic);
            Assert.True(runtime.ReleasePowerSlash(deletionOwner, host));
            Assert.False(runtime.HasPowerSlashOwnership);
            Assert.Equal(0, host.PowerSlashApplyCount);
            Assert.Equal(0, host.PowerSlashRestoreCount);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void DiscardOrReleaseOfReservationClearsBaselineBeforeLaterOwnership(bool discard)
        {
            var runtime = new SwordHeartRuntimeState();
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 1,
                LiveAttackColor = PowerSlashColor.Blue,
                AnimatorType = 3,
                AnimatorLevel = 1,
                AnimatorColor = 0,
            };
            var firstOwner = new object();
            var secondOwner = new object();
            var values = new PowerSlashesSwordHeartEffectValues
            {
                slashColor = PowerSlashColor.Red,
                attackLevel = 2,
            };

            Assert.True(runtime.TryReservePowerSlash(firstOwner, "HE201", values, host, out string diagnostic), diagnostic);
            Assert.Equal(1, host.PowerSlashCaptureCount);
            int expectedRestores;
            if (discard)
            {
                Assert.False(SwordHeartPowerSlashAdapter.BeforeNativePowerSlashApply(runtime, "HE201", host));
                host.PowerSlashEffectApplied = true;
                host.LiveAttackLevel = 2;
                host.LiveAttackColor = PowerSlashColor.Red;
                host.AnimatorType = 1;
                host.AnimatorLevel = 2;
                host.AnimatorColor = 1;
                runtime.DiscardReservedPowerSlash(firstOwner, host);
                expectedRestores = 1;
                Assert.Equal(1, host.PowerSlashRestoreCount);
                Assert.Equal(1, host.LiveAttackLevel);
                Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
                Assert.Equal(3, host.AnimatorType);
                Assert.Equal(1, host.AnimatorLevel);
                Assert.Equal(0, host.AnimatorColor);
                host.PowerSlashEffectApplied = false;
            }
            else
            {
                Assert.True(runtime.ReleasePowerSlash(firstOwner, host));
                expectedRestores = 0;
                Assert.Equal(0, host.PowerSlashRestoreCount);
            }
            Assert.False(runtime.HasPowerSlashOwnership);

            // If the reservation left its baseline behind, this applied native cycle would wrongly
            // qualify for ownership instead of requiring a fresh pre-application observation.
            host.PowerSlashEffectApplied = true;
            host.LiveAttackLevel = 2;
            host.LiveAttackColor = PowerSlashColor.Red;
            host.AnimatorType = 8;
            host.AnimatorLevel = 2;
            host.AnimatorColor = 1;
            Assert.False(runtime.TryReservePowerSlash(secondOwner, "HE201", values, host, out diagnostic));
            Assert.Contains("neutral baseline", diagnostic);
            Assert.Equal(1, host.PowerSlashCaptureCount);
            Assert.False(runtime.HasPowerSlashOwnership);

            host.PowerSlashEffectApplied = false;
            host.LiveAttackLevel = 1;
            host.LiveAttackColor = PowerSlashColor.Blue;
            host.AnimatorType = 6;
            host.AnimatorLevel = 2;
            host.AnimatorColor = 0;
            Assert.True(runtime.TryReservePowerSlash(secondOwner, "HE201", values, host, out diagnostic), diagnostic);
            Assert.Equal(2, host.PowerSlashCaptureCount);
            Assert.True(runtime.ReleasePowerSlash(secondOwner, host));
            Assert.Equal(expectedRestores, host.PowerSlashRestoreCount);
        }
    }
}
