using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;
using Gameplay.GameControllers.Penitent.Attack;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Exercises the pure gate used by the native sword-slash and desired-time attack entry points.
    /// These fake-host checks do not prove Harmony discovery or Unity playback in the running game.
    /// </summary>
    public sealed class SwordHeartPowerSlashAttackGateTests
    {
        private const string SwordSlashPath = "SwordSlash";
        private const string BasicDesiredTimePath = "Basic1_Lv";
        private const string GroundUpwardDesiredTimePath = "BasicUpward_Lv";

        [Theory]
        [InlineData(SwordSlashPath)]
        [InlineData(BasicDesiredTimePath)]
        [InlineData(GroundUpwardDesiredTimePath)]
        public void InactiveAttackGateLeavesEveryNativeAttackPathUntouched(string attackPath)
        {
            var runtime = new SwordHeartRuntimeState();
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 2,
                LiveAttackColor = PowerSlashColor.Red,
                PowerSlashEffectApplied = true,
                AnimatorType = 4,
            };
            int attackLevel = 2;
            PenitentSword.AttackColor color = PenitentSword.AttackColor.Red;

            bool applied = ApplyAttackGate(attackPath, runtime, host, ref attackLevel, ref color);

            Assert.False(applied);
            Assert.Equal(2, attackLevel);
            Assert.Equal(PenitentSword.AttackColor.Red, color);
            Assert.Equal(0, host.PowerSlashCaptureCount);
            Assert.Equal(0, host.PowerSlashApplyCount);
            Assert.Equal(0, host.PowerSlashRestoreCount);
            Assert.Null(host.LastDesiredAttackState);
            Assert.Equal(2, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Red, host.LiveAttackColor);
        }

        [Theory]
        [InlineData(SwordSlashPath)]
        [InlineData(BasicDesiredTimePath)]
        [InlineData(GroundUpwardDesiredTimePath)]
        public void ActiveButUnappliedHe201LeavesEveryAttackPathAtItsNativeValues(string attackPath)
        {
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 2,
                LiveAttackColor = PowerSlashColor.Red,
                AnimatorType = 4,
            };
            SwordHeartRuntimeState runtime = CreateActiveRuntime(host, PowerSlashColor.Blue, 1);
            int attackLevel = 2;
            PenitentSword.AttackColor color = PenitentSword.AttackColor.Red;

            bool applied = ApplyAttackGate(attackPath, runtime, host, ref attackLevel, ref color);

            Assert.False(applied);
            Assert.Equal(2, attackLevel);
            Assert.Equal(PenitentSword.AttackColor.Red, color);
            Assert.Equal(1, host.PowerSlashCaptureCount);
            Assert.Equal(0, host.PowerSlashApplyCount);
            Assert.Equal(0, host.PowerSlashRestoreCount);
            Assert.Null(host.LastDesiredAttackState);
            Assert.Equal(2, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Red, host.LiveAttackColor);
        }

        [Theory]
        [InlineData(SwordSlashPath)]
        [InlineData(BasicDesiredTimePath)]
        [InlineData(GroundUpwardDesiredTimePath)]
        public void ActiveAppliedRedLevelTwoOverrideReachesEveryNativeAttackPath(string attackPath)
        {
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 1,
                LiveAttackColor = PowerSlashColor.Blue,
                AnimatorType = 6,
            };
            SwordHeartRuntimeState runtime = CreateActiveRuntime(host, PowerSlashColor.Red, 2);
            host.PowerSlashEffectApplied = true;
            int attackLevel = 1;
            PenitentSword.AttackColor color = PenitentSword.AttackColor.Default;

            bool applied = ApplyAttackGate(attackPath, runtime, host, ref attackLevel, ref color);

            Assert.True(applied);
            Assert.Equal(1, host.PowerSlashApplyCount);
            Assert.Equal(2, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Red, host.LiveAttackColor);
            Assert.True(runtime.LiveOverrideApplied);

            if (attackPath == SwordSlashPath)
            {
                // This entry reads the live state and does not take level/color arguments.
                host.EvaluateNativeSwordSlash();
                Assert.Equal(2, host.LastEvaluatedAttackLevel);
                Assert.Equal(PowerSlashColor.Red, host.LastEvaluatedAttackColor);
                Assert.Equal(2, host.AnimatorLevel);
                Assert.Equal(1, host.AnimatorColor);
            }
            else
            {
                Assert.Equal(2, attackLevel);
                Assert.Equal(PenitentSword.AttackColor.Red, color);
                Assert.Equal(attackPath + "2_Red", host.EvaluateNativePlayAttackDesiredTime(
                    attackPath, attackLevel, color));
            }
        }

        [Theory]
        [InlineData(BasicDesiredTimePath)]
        [InlineData(GroundUpwardDesiredTimePath)]
        public void ActiveAppliedBlueLevelTwoOverrideUsesTheRegisteredDefaultColorState(string attackLabel)
        {
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 2,
                LiveAttackColor = PowerSlashColor.Red,
            };
            SwordHeartRuntimeState runtime = CreateActiveRuntime(host, PowerSlashColor.Blue, 2);
            host.PowerSlashEffectApplied = true;
            int attackLevel = 2;
            PenitentSword.AttackColor color = PenitentSword.AttackColor.Red;

            Assert.True(SwordHeartPowerSlashAdapter.ApplyPlayAttackDesiredTimeOverride(
                runtime, host, ref attackLevel, ref color));

            Assert.Equal(2, attackLevel);
            Assert.Equal(PenitentSword.AttackColor.Default, color);
            Assert.Equal(attackLabel + "2", host.EvaluateNativePlayAttackDesiredTime(attackLabel, attackLevel, color));
            Assert.Equal(1, host.PowerSlashApplyCount);
            Assert.Equal(2, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            Assert.Equal(0, host.AnimatorType);
            Assert.Equal(0, host.AnimatorLevel);
            Assert.Equal(0, host.AnimatorColor);
        }

        [Theory]
        [InlineData(SwordSlashPath)]
        [InlineData(BasicDesiredTimePath)]
        [InlineData(GroundUpwardDesiredTimePath)]
        public void MidGameActivationChangesTheNextApplicableAttackFromNativeHe201ToTheOverride(
            string attackPath)
        {
            var host = new FakeItemPatchHost
            {
                LiveAttackLevel = 1,
                LiveAttackColor = PowerSlashColor.Blue,
                AnimatorType = 6,
                AnimatorLevel = 1,
                AnimatorColor = 0,
            };
            var runtime = new SwordHeartRuntimeState();
            bool captured = SwordHeartPowerSlashAdapter.BeforeNativePowerSlashApply(runtime, "HE201", host);
            Assert.True(captured);
            Assert.Equal(1, host.PowerSlashCaptureCount);

            // Model the native equip polluting live state before the patch activates.
            host.LiveAttackLevel = 2;
            host.LiveAttackColor = PowerSlashColor.Red;
            host.PowerSlashEffectApplied = true;
            int attackLevel = 2;
            PenitentSword.AttackColor color = PenitentSword.AttackColor.Red;

            Assert.False(ApplyAttackGate(attackPath, runtime, host, ref attackLevel, ref color));
            Assert.Equal(0, host.PowerSlashApplyCount);
            if (attackPath == SwordSlashPath)
            {
                host.EvaluateNativeSwordSlash();
                Assert.Equal(2, host.LastEvaluatedAttackLevel);
                Assert.Equal(PowerSlashColor.Red, host.LastEvaluatedAttackColor);
            }
            else
            {
                Assert.Equal(attackPath + "2_Red", host.EvaluateNativePlayAttackDesiredTime(
                    attackPath, attackLevel, color));
            }

            var owner = new object();
            var values = new PowerSlashesSwordHeartEffectValues
            {
                slashColor = PowerSlashColor.Blue,
                attackLevel = 1,
            };
            Assert.True(runtime.TryReservePowerSlash(owner, "HE201", values, host, out string diagnostic), diagnostic);
            Assert.True(runtime.CommitReservedPowerSlash(owner, out diagnostic), diagnostic);
            Assert.Equal(1, host.PowerSlashCaptureCount);

            Assert.True(ApplyAttackGate(attackPath, runtime, host, ref attackLevel, ref color));
            Assert.Equal(1, host.PowerSlashApplyCount);
            Assert.Equal(1, host.LiveAttackLevel);
            Assert.Equal(PowerSlashColor.Blue, host.LiveAttackColor);
            if (attackPath == SwordSlashPath)
            {
                host.EvaluateNativeSwordSlash();
                Assert.Equal(1, host.LastEvaluatedAttackLevel);
                Assert.Equal(PowerSlashColor.Blue, host.LastEvaluatedAttackColor);
                Assert.Equal(1, host.AnimatorLevel);
                Assert.Equal(0, host.AnimatorColor);
            }
            else
            {
                Assert.Equal(1, attackLevel);
                Assert.Equal(PenitentSword.AttackColor.Default, color);
                Assert.Equal(attackPath + "1", host.EvaluateNativePlayAttackDesiredTime(
                    attackPath, attackLevel, color));
                Assert.Equal(0, host.AnimatorLevel);
                Assert.Equal(0, host.AnimatorColor);
            }
        }

        private static SwordHeartRuntimeState CreateActiveRuntime(
            FakeItemPatchHost host,
            PowerSlashColor color,
            int attackLevel)
        {
            var runtime = new SwordHeartRuntimeState();
            var owner = new object();
            var values = new PowerSlashesSwordHeartEffectValues
            {
                slashColor = color,
                attackLevel = attackLevel,
            };
            Assert.True(runtime.TryReservePowerSlash(owner, "HE201", values, host, out string diagnostic), diagnostic);
            Assert.True(runtime.CommitReservedPowerSlash(owner, out diagnostic), diagnostic);
            return runtime;
        }

        private static bool ApplyAttackGate(
            string attackPath,
            SwordHeartRuntimeState runtime,
            FakeItemPatchHost host,
            ref int attackLevel,
            ref PenitentSword.AttackColor color)
        {
            if (attackPath == SwordSlashPath)
            {
                return SwordHeartPowerSlashAdapter.ApplyAttackOverride(runtime, host);
            }

            return SwordHeartPowerSlashAdapter.ApplyPlayAttackDesiredTimeOverride(
                runtime, host, ref attackLevel, ref color);
        }
    }
}
