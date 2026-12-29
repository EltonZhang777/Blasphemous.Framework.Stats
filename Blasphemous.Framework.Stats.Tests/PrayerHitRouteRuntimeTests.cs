using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.Patches;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using System.Collections.Generic;
using System.Linq;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers the PR07 multishot and PR09 storm routes through the Prayer runtime-state port. The
    /// fake hosts prove per-native-Prayer isolation, transient scoped projection, restoration and
    /// legacy payload preservation without Unity; native execution remains pending in-game evidence.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class PrayerHitRouteRuntimeTests
    {
        private const string Pr07 = "PR07";
        private const string Pr09 = "PR09";

        [Fact]
        public void PR07PublishesCapturedOverrideWithoutWritingSharedControllerUntilNativeShotScope()
        {
            Fixture f = CreateFixture();
            object originalHit = f.PR07.Hit;
            InventoryItemStatsPatch patch = Activate(f, new InventoryItemData(Pr07)
            {
                effectAdditions =
                [
                    new PenitentMultishotEffectValues
                    {
                        beamsCount = 4,
                        delayBetweenHitsSeconds = 0.05f,
                        slowTimeDuration = 0.42f,
                        beamShootSound = "mod-shot",
                        hitData = new HitPatchData
                        {
                            basePrayerDamage = 90f,
                            prayerBonusEfficiency = 0.35f,
                        },
                    },
                ],
            });

            Assert.True(f.Session.PrayerSpec.PR07.IsActive());
            Assert.True(f.Port.HasPR07MultishotOverride);
            Assert.NotNull(f.Port.PR07MultishotOverride);
            Assert.Equal(0.42f, f.Port.PR07MultishotOverride.SlowTimeDuration);
            Assert.Equal("mod-shot", f.Port.PR07MultishotOverride.ShotSound);
            Assert.Same(f.Session.PrayerSpec.PR07, f.Port.PR07MultishotOverride.HitData);

            // Capture happens at publication time; no write exists before the native shot scope.
            Assert.Equal(new[] { "read-pr07:0.08:native-shot" }, f.Runtime.RouteCalls);
            Assert.Same(f.PR07, f.Port.PR07MultishotController);
            Assert.Equal(0.08f, f.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);

            // Another consumer reading the shared controller sees the original native value while
            // the override is published, including the unrelated PR09 controller and PR04 field.
            Assert.Equal(2f, f.PR09.Seconds);
            Assert.Equal(2f, f.PR09.Offset);
            Assert.Equal(10, f.PR09.TotalAreas);
            Assert.Equal(1f, f.PR09.DistanceBetweenAreas);
            Assert.Equal(20, f.PR09.PoolSize);
            Assert.Empty(f.Runtime.Calls);
            Assert.False(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.Empty(f.Runtime.Calls);
            Assert.Empty(f.Runtime.Diagnostics);

            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.42f, f.PR07.SlowTimeDuration);
            Assert.Equal("mod-shot", f.PR07.ShotSound);
            Assert.Equal(1f, f.PR07.DamageStrength);
            Assert.Equal("modded-hit", f.PR07.Hit);
            Assert.Equal(2f, f.PR09.Seconds);
            Assert.Equal("write-pr07:0.42:mod-shot", f.Runtime.RouteCalls[1]);

            f.Port.EndPR07MultishotShot();
            Assert.Equal(0.08f, f.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);
            Assert.Equal("restore-pr07:0.08:native-shot", f.Runtime.RouteCalls.Last());
            Assert.Equal(3, f.Runtime.RouteCalls.Count);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void PR07ScopedWriteProjectsExplicitZeroAndLeavesOmittedInputsNative()
        {
            Fixture zero = CreateFixture();
            Activate(zero, new InventoryItemData(Pr07)
            {
                effectAdditions =
                [
                    new PenitentMultishotEffectValues
                    {
                        slowTimeDuration = 0f,
                        beamShootSound = "",
                    },
                ],
            });

            Assert.True(zero.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0f, zero.PR07.SlowTimeDuration);
            Assert.Equal("", zero.PR07.ShotSound);
            Assert.Equal(1f, zero.PR07.DamageStrength);
            Assert.Equal("modded-hit", zero.PR07.Hit);
            zero.Port.EndPR07MultishotShot();
            Assert.Equal(0.08f, zero.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", zero.PR07.ShotSound);

            Fixture omitted = CreateFixture();
            object originalHit = omitted.PR07.Hit;
            Activate(omitted, new InventoryItemData(Pr07)
            {
                effectAdditions = [new PenitentMultishotEffectValues()],
            });

            Assert.True(omitted.Port.HasPR07MultishotOverride);
            Assert.Null(omitted.Port.PR07MultishotOverride.SlowTimeDuration);
            Assert.Null(omitted.Port.PR07MultishotOverride.ShotSound);
            Assert.True(omitted.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.08f, omitted.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", omitted.PR07.ShotSound);
            Assert.Equal(1f, omitted.PR07.DamageStrength);
            Assert.Equal("modded-hit", omitted.PR07.Hit);
            omitted.Port.EndPR07MultishotShot();
            Assert.Equal(0.08f, omitted.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", omitted.PR07.ShotSound);
            Assert.Equal(1.5f, omitted.PR07.DamageStrength);
            Assert.Same(originalHit, omitted.PR07.Hit);
            Assert.Empty(omitted.Runtime.Diagnostics);
        }

        [Fact]
        public void PR07NestedNativeScopesWriteOnceAndRestoreOnlyAfterOutermostEnd()
        {
            Fixture f = CreateFixture();
            object originalHit = f.PR07.Hit;
            Activate(f, Pr07Override(0.42f, "mod-shot"));

            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Single(f.Runtime.RouteCalls, call => call.StartsWith("write-pr07:"));
            Assert.Equal(0.42f, f.PR07.SlowTimeDuration);
            Assert.Equal("modded-hit", f.PR07.Hit);

            f.Port.EndPR07MultishotShot();
            Assert.Equal(0.42f, f.PR07.SlowTimeDuration);
            Assert.Equal("mod-shot", f.PR07.ShotSound);
            Assert.Equal("modded-hit", f.PR07.Hit);
            Assert.DoesNotContain(f.Runtime.RouteCalls, call => call.StartsWith("restore-pr07:"));

            f.Port.EndPR07MultishotShot();
            Assert.Equal(0.08f, f.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);
            Assert.Single(f.Runtime.RouteCalls, call => call.StartsWith("restore-pr07:"));

            f.Port.EndPR07MultishotShot();
            Assert.Single(f.Runtime.RouteCalls, call => call.StartsWith("restore-pr07:"));
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void PR07DeactivateReleasesOverrideBetweenShotsAndLeavesCapturedOriginals()
        {
            Fixture f = CreateFixture();
            object originalHit = f.PR07.Hit;
            InventoryItemStatsPatch patch = Activate(f, Pr07Override(0.42f, "mod-shot"));

            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.42f, f.PR07.SlowTimeDuration);
            f.Port.EndPR07MultishotShot();
            int callsBeforeDeactivate = f.Runtime.RouteCalls.Count;

            Assert.True(f.Session.Deactivate(patch));

            Assert.False(f.Port.HasPR07MultishotOverride);
            Assert.Null(f.Port.PR07MultishotOverride);
            Assert.Null(f.Port.PR07MultishotController);
            Assert.False(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.08f, f.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);
            Assert.Equal(callsBeforeDeactivate, f.Runtime.RouteCalls.Count);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);

            f.Session.RunItemPass();
            Assert.Equal(callsBeforeDeactivate, f.Runtime.RouteCalls.Count);
        }

        [Fact]
        public void PR07RevertDuringOpenNativeShotStopsFutureReadsAndDefersRestoreUntilShotEnds()
        {
            Fixture f = CreateFixture();
            object originalHit = f.PR07.Hit;
            InventoryItemStatsPatch patch = Activate(f, Pr07Override(0.42f, "mod-shot"));
            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.42f, f.PR07.SlowTimeDuration);
            Assert.Equal("modded-hit", f.PR07.Hit);

            // Revert arrives while a native shot is still reading the projected field.
            f.Session.SetActive(patch, false);
            f.Session.RunItemPass();

            Assert.False(f.Port.HasPR07MultishotOverride);
            Assert.Null(f.Port.PR07MultishotOverride);
            Assert.False(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.42f, f.PR07.SlowTimeDuration);
            Assert.Equal("mod-shot", f.PR07.ShotSound);
            Assert.Equal(1f, f.PR07.DamageStrength);
            Assert.Equal("modded-hit", f.PR07.Hit);
            Assert.DoesNotContain(f.Runtime.RouteCalls, call => call.StartsWith("restore-pr07:"));
            Assert.Empty(f.Runtime.Diagnostics);

            f.Port.EndPR07MultishotShot();

            Assert.Equal(0.08f, f.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);
            Assert.Single(f.Runtime.RouteCalls, call => call.StartsWith("restore-pr07:"));

            f.Port.EndPR07MultishotShot();
            Assert.Single(f.Runtime.RouteCalls, call => call.StartsWith("restore-pr07:"));
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void PR07RepeatedApplyAndRevertIsIdempotent()
        {
            Fixture f = CreateFixture();
            object originalHit = f.PR07.Hit;
            InventoryItemStatsPatch patch = Activate(f, Pr07Override(0.42f, "mod-shot"));

            f.Session.RunItemPass();
            f.Session.RunItemPass();
            Assert.Single(f.Runtime.RouteCalls, call => call.StartsWith("read-pr07:"));
            Assert.DoesNotContain(f.Runtime.RouteCalls, call => call.StartsWith("write-pr07:"));
            Assert.Equal(0.08f, f.PR07.SlowTimeDuration);
            Assert.Same(originalHit, f.PR07.Hit);

            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.42f, f.PR07.SlowTimeDuration);
            f.Port.EndPR07MultishotShot();
            Assert.Same(originalHit, f.PR07.Hit);

            f.Session.Deactivate(patch);
            Assert.False(f.Port.HasPR07MultishotOverride);
            Assert.Equal(0.08f, f.PR07.SlowTimeDuration);
            Assert.Same(originalHit, f.PR07.Hit);
            int callsAfterDeactivate = f.Runtime.RouteCalls.Count;

            f.Session.Deactivate(patch);
            f.Session.RunItemPass();
            Assert.Equal(callsAfterDeactivate, f.Runtime.RouteCalls.Count);

            f.Session.SetActive(patch, true);
            f.Session.RunItemPass();
            Assert.True(f.Port.HasPR07MultishotOverride);
            Assert.Equal(2, f.Runtime.RouteCalls.Count(call => call.StartsWith("read-pr07:")));
            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.42f, f.PR07.SlowTimeDuration);
            f.Port.EndPR07MultishotShot();
            Assert.Equal(0.08f, f.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void PR07ReapplyDuringDeferredNativeShotReusesCaptureAndRestoresBeforeFutureScopes()
        {
            Fixture f = CreateFixture();
            InventoryItemData data = Pr07Override(0.42f, "first-shot");
            InventoryItemStatsPatch patch = Activate(f, data);

            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.42f, f.PR07.SlowTimeDuration);

            // Deactivate/revert removes publication while the synchronous native shot scope is
            // still open. The field cannot be restored until that scope ends.
            Assert.True(f.Session.Deactivate(patch));
            Assert.False(f.Port.HasPR07MultishotOverride);
            Assert.Equal(0.42f, f.PR07.SlowTimeDuration);
            Assert.Equal("first-shot", f.PR07.ShotSound);

            var values = Assert.IsType<PenitentMultishotEffectValues>(data.effectAdditions[0]);
            values.slowTimeDuration = 0.25f;
            values.beamShootSound = "second-shot";
            f.Session.SetActive(patch, true);
            f.Session.RunItemPass();

            Assert.True(f.Port.HasPR07MultishotOverride);
            Assert.Equal(0.25f, f.Port.PR07MultishotOverride.SlowTimeDuration);
            Assert.Equal("second-shot", f.Port.PR07MultishotOverride.ShotSound);
            Assert.Equal(0.42f, f.PR07.SlowTimeDuration);

            // The old native scope is still nested. Ending an inner/new scope must not restore
            // while the outermost old read remains active.
            Assert.True(f.Port.TryBeginPR07MultishotShot());
            f.Port.EndPR07MultishotShot();
            Assert.Equal(0.42f, f.PR07.SlowTimeDuration);

            f.Port.EndPR07MultishotShot();
            Assert.Equal(0.08f, f.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal(1.5f, f.PR07.DamageStrength);

            // A later shot uses the new publication and restores the same captured originals.
            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.25f, f.PR07.SlowTimeDuration);
            Assert.Equal("second-shot", f.PR07.ShotSound);
            f.Port.EndPR07MultishotShot();
            Assert.Equal(0.08f, f.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void PR07DestroyedControllerDuringOpenShotReportsPendingInsteadOfClaimingRestoration()
        {
            Fixture f = CreateFixture();
            Activate(f, Pr07Override(0.42f, "mod-shot"));
            Assert.True(f.Port.TryBeginPR07MultishotShot());

            f.Runtime.DestroyPR07Controller();
            f.Port.EndPR07MultishotShot();

            Assert.False(f.Port.HasPR07MultishotOverride);
            Assert.False(f.Port.TryBeginPR07MultishotShot());
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR07", diagnostic);
            Assert.Contains("multishot slow-time and attack inputs", diagnostic);
            Assert.Contains("could not be restored after the native shot", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.Contains("PR07: multishot slow-time and attack inputs", f.Port.PendingRestorations);
        }

        [Fact]
        public void PR07MissingControllerPublishesNoOverrideReportsPendingAndRecapturesAfterReinstall()
        {
            Fixture f = CreateFixture();
            f.Runtime.RemovePR07Controller();
            Activate(f, Pr07Override(0.42f, "mod-shot"));

            Assert.False(f.Port.HasPR07MultishotOverride);
            Assert.Null(f.Port.PR07MultishotOverride);
            Assert.Empty(f.Runtime.RouteCalls);
            Assert.Empty(f.Runtime.Calls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR07", diagnostic);
            Assert.Contains("runtime-pending", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);
            Assert.Equal(1, f.Port.PendingRestorationCount);

            FakePR07MultishotController recreated = f.Runtime.InstallPR07Controller();
            f.Session.RunItemPass();

            Assert.True(f.Port.HasPR07MultishotOverride);
            Assert.Same(recreated, f.Port.PR07MultishotController);
            Assert.Contains("read-pr07:0.08:native-shot", f.Runtime.RouteCalls);
            Assert.Single(f.Runtime.Diagnostics);
            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.42f, recreated.SlowTimeDuration);
            Assert.Equal("mod-shot", recreated.ShotSound);
            Assert.Equal("modded-hit", recreated.Hit);
            f.Port.EndPR07MultishotShot();
            Assert.Equal(0.08f, recreated.SlowTimeDuration);
            Assert.Equal("native-shot", recreated.ShotSound);
            Assert.Equal("native-hit", recreated.Hit);
            Assert.Equal(1, f.Port.PendingRestorationCount);
        }

        [Fact]
        public void PR09PublishesCapturedOverrideWithoutWritingSharedControllerUntilNativeStormFrameScope()
        {
            Fixture f = CreateFixture();
            InventoryItemStatsPatch patch = Activate(f, new InventoryItemData(Pr09)
            {
                effectAdditions =
                [
                    new PenitentDivineLightEffectValues
                    {
                        totalPrayerDuration = 5f,
                        initialXOffsetScale = 3f,
                        totalLightningBoltsCount = 6,
                        distanceBetweenLightningBolts = 0.75f,
                        hitData = new HitPatchData
                        {
                            basePrayerDamage = 30f,
                            prayerBonusEfficiency = 1f,
                        },
                    },
                ],
            });

            Assert.True(f.Session.PrayerSpec.PR09.IsActive());
            Assert.Equal(20, f.Session.PrayerSpec.PR09LightningBoltPoolSize);
            Assert.True(f.Port.HasPR09StormOverride);
            PR09StormOverride published = f.Port.PR09StormOverride;
            Assert.NotNull(published);
            Assert.Equal(5f, published.Seconds);
            Assert.Equal(3f, published.Offset);
            Assert.Equal(6, published.TotalAreas);
            Assert.Equal(0.75f, published.DistanceBetweenAreas);
            Assert.Equal(20, published.DerivedPoolSize);
            Assert.Same(f.Session.PrayerSpec.PR09, published.HitData);

            // Capture precedes any scoped write; the pool size is only read for diagnosis.
            Assert.Equal(
                new[] { "read-pr09:2:2:10:1", "read-pool-pr09:20" },
                f.Runtime.RouteCalls);
            Assert.Same(f.PR09, f.Port.PR09StormController);
            Assert.Equal(2f, f.PR09.Seconds);
            Assert.Equal(2f, f.PR09.Offset);
            Assert.Equal(10, f.PR09.TotalAreas);
            Assert.Equal(1f, f.PR09.DistanceBetweenAreas);
            Assert.Equal(20, f.PR09.PoolSize);

            // Unrelated PR07 inputs, PR04 field and sword calls stay untouched.
            Assert.Equal(0.08f, f.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Equal("native-hit", f.PR07.Hit);
            Assert.Empty(f.Runtime.Calls);
            Assert.False(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.Empty(f.Runtime.Calls);
            Assert.Empty(f.Runtime.Diagnostics);

            Assert.True(f.Port.TryBeginPR09StormFrame(out PR09StormOverride effective));
            Assert.Same(published, effective);
            Assert.Equal(5f, f.PR09.Seconds);
            Assert.Equal(3f, f.PR09.Offset);
            Assert.Equal(6, f.PR09.TotalAreas);
            Assert.Equal(0.75f, f.PR09.DistanceBetweenAreas);
            Assert.Equal(20, f.PR09.PoolSize);
            Assert.Equal(0.08f, f.PR07.SlowTimeDuration);
            Assert.Equal("write-pr09:5:3:6:0.75", f.Runtime.RouteCalls[2]);
            Assert.Equal(3, f.Runtime.RouteCalls.Count);

            f.Port.EndPR09StormFrame();
            Assert.Equal(2f, f.PR09.Seconds);
            Assert.Equal(2f, f.PR09.Offset);
            Assert.Equal(10, f.PR09.TotalAreas);
            Assert.Equal(1f, f.PR09.DistanceBetweenAreas);
            Assert.Equal("restore-pr09:2:2:10:1", f.Runtime.RouteCalls.Last());
            Assert.Equal(4, f.Runtime.RouteCalls.Count);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void PR09ScopedWriteProjectsExplicitZeroAndLeavesOmittedInputsNative()
        {
            Fixture zero = CreateFixture();
            Activate(zero, new InventoryItemData(Pr09)
            {
                effectAdditions =
                [
                    new PenitentDivineLightEffectValues
                    {
                        totalPrayerDuration = 0f,
                        initialXOffsetScale = 0f,
                        totalLightningBoltsCount = 0,
                        distanceBetweenLightningBolts = 0f,
                    },
                ],
            });

            Assert.True(zero.Port.TryBeginPR09StormFrame(out PR09StormOverride zeroEffective));
            Assert.NotNull(zeroEffective);
            Assert.Equal(0f, zero.PR09.Seconds);
            Assert.Equal(0f, zero.PR09.Offset);
            Assert.Equal(0, zero.PR09.TotalAreas);
            Assert.Equal(0f, zero.PR09.DistanceBetweenAreas);
            zero.Port.EndPR09StormFrame();
            Assert.Equal(2f, zero.PR09.Seconds);
            Assert.Equal(2f, zero.PR09.Offset);
            Assert.Equal(10, zero.PR09.TotalAreas);
            Assert.Equal(1f, zero.PR09.DistanceBetweenAreas);
            Assert.Empty(zero.Runtime.Diagnostics);

            Fixture omitted = CreateFixture();
            Activate(omitted, new InventoryItemData(Pr09)
            {
                effectAdditions = [new PenitentDivineLightEffectValues()],
            });

            Assert.True(omitted.Port.HasPR09StormOverride);
            Assert.Null(omitted.Port.PR09StormOverride.Seconds);
            Assert.Null(omitted.Port.PR09StormOverride.Offset);
            Assert.Null(omitted.Port.PR09StormOverride.TotalAreas);
            Assert.Null(omitted.Port.PR09StormOverride.DistanceBetweenAreas);
            Assert.True(omitted.Port.TryBeginPR09StormFrame(out PR09StormOverride omittedEffective));
            Assert.NotNull(omittedEffective);
            Assert.Equal(2f, omitted.PR09.Seconds);
            Assert.Equal(2f, omitted.PR09.Offset);
            Assert.Equal(10, omitted.PR09.TotalAreas);
            Assert.Equal(1f, omitted.PR09.DistanceBetweenAreas);
            omitted.Port.EndPR09StormFrame();
            Assert.Equal(2f, omitted.PR09.Seconds);
            Assert.Equal(2f, omitted.PR09.Offset);
            Assert.Equal(10, omitted.PR09.TotalAreas);
            Assert.Equal(1f, omitted.PR09.DistanceBetweenAreas);
            Assert.Empty(omitted.Runtime.Diagnostics);
        }

        [Fact]
        public void PR09RevertDuringOpenStormFrameStopsFutureFramesAndDefersRestoreUntilFrameEnds()
        {
            Fixture f = CreateFixture();
            InventoryItemStatsPatch patch = Activate(f, Pr09Override());

            Assert.True(f.Port.TryBeginPR09StormFrame(out PR09StormOverride effective));
            Assert.NotNull(effective);
            Assert.Equal(5f, f.PR09.Seconds);
            Assert.Equal(3f, f.PR09.Offset);
            Assert.Equal(6, f.PR09.TotalAreas);
            Assert.Equal(0.75f, f.PR09.DistanceBetweenAreas);

            // Revert arrives while the running storm coroutine is reading the projected fields.
            f.Session.SetActive(patch, false);
            f.Session.RunItemPass();

            Assert.False(f.Port.HasPR09StormOverride);
            Assert.Null(f.Port.PR09StormOverride);
            Assert.Null(f.Port.PR09StormController);
            Assert.False(f.Port.TryBeginPR09StormFrame(out PR09StormOverride afterRelease));
            Assert.Null(afterRelease);
            Assert.Equal(5f, f.PR09.Seconds);
            Assert.Equal(3f, f.PR09.Offset);
            Assert.Equal(6, f.PR09.TotalAreas);
            Assert.Equal(0.75f, f.PR09.DistanceBetweenAreas);
            Assert.DoesNotContain(f.Runtime.RouteCalls, call => call.StartsWith("restore-pr09:"));
            Assert.Empty(f.Runtime.Diagnostics);

            f.Port.EndPR09StormFrame();

            Assert.Equal(2f, f.PR09.Seconds);
            Assert.Equal(2f, f.PR09.Offset);
            Assert.Equal(10, f.PR09.TotalAreas);
            Assert.Equal(1f, f.PR09.DistanceBetweenAreas);
            Assert.Single(f.Runtime.RouteCalls, call => call.StartsWith("restore-pr09:"));
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);

            f.Port.EndPR09StormFrame();
            Assert.Single(f.Runtime.RouteCalls, call => call.StartsWith("restore-pr09:"));
        }

        [Fact]
        public void PR09RepeatedFramesRestoreEachFrameAndRepeatedApplyRevertIsIdempotent()
        {
            Fixture f = CreateFixture();
            InventoryItemStatsPatch patch = Activate(f, Pr09Override());

            Assert.True(f.Port.TryBeginPR09StormFrame(out _));
            Assert.Equal(5f, f.PR09.Seconds);
            f.Port.EndPR09StormFrame();
            Assert.Equal(2f, f.PR09.Seconds);

            Assert.True(f.Port.TryBeginPR09StormFrame(out _));
            Assert.Equal(5f, f.PR09.Seconds);
            f.Port.EndPR09StormFrame();
            Assert.Equal(2f, f.PR09.Seconds);
            Assert.Equal(2f, f.PR09.Offset);
            Assert.Equal(10, f.PR09.TotalAreas);
            Assert.Equal(1f, f.PR09.DistanceBetweenAreas);
            Assert.Equal(2, f.Runtime.RouteCalls.Count(call => call.StartsWith("write-pr09:")));
            Assert.Equal(2, f.Runtime.RouteCalls.Count(call => call.StartsWith("restore-pr09:")));

            f.Session.RunItemPass();
            f.Session.RunItemPass();
            Assert.Single(f.Runtime.RouteCalls, call => call.StartsWith("read-pr09:"));
            Assert.Equal(2, f.Runtime.RouteCalls.Count(call => call.StartsWith("write-pr09:")));
            Assert.Equal(2f, f.PR09.Seconds);

            Assert.True(f.Session.Deactivate(patch));
            Assert.False(f.Port.HasPR09StormOverride);
            Assert.Equal(2f, f.PR09.Seconds);
            int callsAfterDeactivate = f.Runtime.RouteCalls.Count;
            f.Session.Deactivate(patch);
            f.Session.RunItemPass();
            Assert.Equal(callsAfterDeactivate, f.Runtime.RouteCalls.Count);

            f.Session.SetActive(patch, true);
            f.Session.RunItemPass();
            Assert.True(f.Port.HasPR09StormOverride);
            Assert.Equal(2, f.Runtime.RouteCalls.Count(call => call.StartsWith("read-pr09:")));
            Assert.True(f.Port.TryBeginPR09StormFrame(out _));
            Assert.Equal(5f, f.PR09.Seconds);
            f.Port.EndPR09StormFrame();
            Assert.Equal(2f, f.PR09.Seconds);
            Assert.Equal(2f, f.PR09.Offset);
            Assert.Equal(10, f.PR09.TotalAreas);
            Assert.Equal(1f, f.PR09.DistanceBetweenAreas);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void PR09ReapplyDuringDeferredStormFrameReusesCaptureAndRestoresBeforeFutureFrames()
        {
            Fixture f = CreateFixture();
            InventoryItemData data = Pr09Override();
            InventoryItemStatsPatch patch = Activate(f, data);

            Assert.True(f.Port.TryBeginPR09StormFrame(out _));
            Assert.Equal(5f, f.PR09.Seconds);
            Assert.Equal(3f, f.PR09.Offset);

            Assert.True(f.Session.Deactivate(patch));
            Assert.False(f.Port.HasPR09StormOverride);
            Assert.Equal(5f, f.PR09.Seconds);
            Assert.Equal(3f, f.PR09.Offset);

            var values = Assert.IsType<PenitentDivineLightEffectValues>(data.effectAdditions[0]);
            values.totalPrayerDuration = 4f;
            values.initialXOffsetScale = 2.5f;
            f.Session.SetActive(patch, true);
            f.Session.RunItemPass();

            Assert.True(f.Port.HasPR09StormOverride);
            Assert.Equal(4f, f.Port.PR09StormOverride.Seconds);
            Assert.Equal(2.5f, f.Port.PR09StormOverride.Offset);
            Assert.Equal(5f, f.PR09.Seconds);
            Assert.Equal(3f, f.PR09.Offset);

            Assert.True(f.Port.TryBeginPR09StormFrame(out _));
            f.Port.EndPR09StormFrame();
            Assert.Equal(5f, f.PR09.Seconds);

            f.Port.EndPR09StormFrame();
            Assert.Equal(2f, f.PR09.Seconds);
            Assert.Equal(2f, f.PR09.Offset);
            Assert.Equal(10, f.PR09.TotalAreas);
            Assert.Equal(1f, f.PR09.DistanceBetweenAreas);

            Assert.True(f.Port.TryBeginPR09StormFrame(out _));
            Assert.Equal(4f, f.PR09.Seconds);
            Assert.Equal(2.5f, f.PR09.Offset);
            f.Port.EndPR09StormFrame();
            Assert.Equal(2f, f.PR09.Seconds);
            Assert.Equal(2f, f.PR09.Offset);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void PR09DerivedPoolSizeMismatchIsEscalatedWithoutWritingSharedController()
        {
            Fixture f = CreateFixture();
            InventoryItemStatsPatch patch = Activate(f, new InventoryItemData(Pr09)
            {
                effectAdditions =
                [
                    new PenitentDivineLightEffectValues
                    {
                        totalPrayerDuration = 4f,
                        initialXOffsetScale = 1.5f,
                        totalLightningBoltsCount = 12,
                        distanceBetweenLightningBolts = 0.5f,
                    },
                ],
            });

            Assert.True(f.Session.PrayerSpec.PR09.IsActive());
            Assert.Equal(32, f.Session.PrayerSpec.PR09LightningBoltPoolSize);
            Assert.True(f.Port.HasPR09StormOverride);
            Assert.Equal(32, f.Port.PR09StormOverride.DerivedPoolSize);

            // The live pool size is read only; the shared controller never receives a global write.
            Assert.Equal(20, f.PR09.PoolSize);
            Assert.Equal(new[] { "read-pr09:2:2:10:1", "read-pool-pr09:20" }, f.Runtime.RouteCalls);
            Assert.DoesNotContain(f.Runtime.RouteCalls, call => call.StartsWith("write-pr09:"));
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR09", diagnostic);
            Assert.Contains("storm timing, placement and attack inputs", diagnostic);
            Assert.Contains("derived lightning-bolt pool size `32`", diagnostic);
            Assert.Contains("`20`", diagnostic);
            Assert.Contains("does not meet runtime-effective reach", diagnostic);
            Assert.Contains("escalated instead of being written globally", diagnostic);
            Assert.Equal(0, f.Port.PendingRestorationCount);

            f.Session.RunItemPass();
            Assert.Single(f.Runtime.Diagnostics);
            Assert.Equal(20, f.PR09.PoolSize);

            Assert.True(f.Port.TryBeginPR09StormFrame(out PR09StormOverride effective));
            Assert.Equal(32, effective.DerivedPoolSize);
            Assert.Equal(4f, f.PR09.Seconds);
            Assert.Equal(1.5f, f.PR09.Offset);
            Assert.Equal(12, f.PR09.TotalAreas);
            Assert.Equal(0.5f, f.PR09.DistanceBetweenAreas);
            Assert.Equal(20, f.PR09.PoolSize);
            f.Port.EndPR09StormFrame();
            Assert.Equal(2f, f.PR09.Seconds);
            Assert.Equal(2f, f.PR09.Offset);
            Assert.Equal(10, f.PR09.TotalAreas);
            Assert.Equal(1f, f.PR09.DistanceBetweenAreas);
            Assert.Equal(20, f.PR09.PoolSize);
            Assert.Single(f.Runtime.Diagnostics);

            f.Session.Deactivate(patch);
            Assert.False(f.Port.HasPR09StormOverride);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Single(f.Runtime.Diagnostics);
        }

        [Fact]
        public void PR07ActiveWithoutHitDataPreservesLegacyDefaultsAndExistingInputs()
        {
            Fixture f = CreateFixture();
            object originalHit = f.PR07.Hit;
            InventoryItemData data = new InventoryItemData(Pr07)
            {
                effectAdditions =
                [
                    new PenitentMultishotEffectValues
                    {
                        beamsCount = 4,
                        delayBetweenHitsSeconds = 0.05f,
                        slowTimeDuration = 0.3f,
                        beamShootSound = "legacy-shot",
                        hitData = null,
                    },
                ],
            };
            Assert.Null(data.runtimeTuning);
            Activate(f, data);

            HitPatchData pr07 = f.Session.PrayerSpec.PR07;
            Assert.True(pr07.IsActive());
            Assert.Equal(0f, pr07.baseDamage);
            Assert.Equal(0f, pr07.attackDamageMultiplier);
            Assert.Null(pr07.basePrayerDamage);
            Assert.Equal(0.35f, pr07.prayerBonusEfficiency);
            Assert.Equal(1f, pr07.finalMultiplier);
            Assert.NotNull(pr07.hitValues);

            Assert.True(f.Port.HasPR07MultishotOverride);
            Assert.Same(pr07, f.Port.PR07MultishotOverride.HitData);
            Assert.Equal(0.3f, f.Port.PR07MultishotOverride.SlowTimeDuration);
            Assert.Equal("legacy-shot", f.Port.PR07MultishotOverride.ShotSound);
            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.3f, f.PR07.SlowTimeDuration);
            Assert.Equal("legacy-shot", f.PR07.ShotSound);
            Assert.Equal(1f, f.PR07.DamageStrength);
            Assert.Equal("modded-hit", f.PR07.Hit);
            f.Port.EndPR07MultishotShot();
            Assert.Equal(0.08f, f.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal(1.5f, f.PR07.DamageStrength);
            Assert.Same(originalHit, f.PR07.Hit);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void PR09ActiveWithoutHitDataPreservesLegacyDefaultsAndExistingInputs()
        {
            Fixture f = CreateFixture();
            InventoryItemData data = new InventoryItemData(Pr09)
            {
                effectAdditions =
                [
                    new PenitentDivineLightEffectValues
                    {
                        totalPrayerDuration = 4f,
                        initialXOffsetScale = 1.5f,
                        totalLightningBoltsCount = 6,
                        distanceBetweenLightningBolts = 0.5f,
                        hitData = null,
                    },
                ],
            };
            Assert.Null(data.runtimeTuning);
            Activate(f, data);

            HitPatchData pr09 = f.Session.PrayerSpec.PR09;
            Assert.True(pr09.IsActive());
            Assert.Equal(0f, pr09.baseDamage);
            Assert.Equal(0f, pr09.attackDamageMultiplier);
            Assert.Null(pr09.basePrayerDamage);
            Assert.Equal(1f, pr09.prayerBonusEfficiency);
            Assert.Equal(1f, pr09.finalMultiplier);
            Assert.NotNull(pr09.hitValues);
            Assert.Equal(20, f.Session.PrayerSpec.PR09LightningBoltPoolSize);

            Assert.True(f.Port.HasPR09StormOverride);
            PR09StormOverride published = f.Port.PR09StormOverride;
            Assert.Same(pr09, published.HitData);
            Assert.Equal(4f, published.Seconds);
            Assert.Equal(1.5f, published.Offset);
            Assert.Equal(6, published.TotalAreas);
            Assert.Equal(0.5f, published.DistanceBetweenAreas);
            Assert.Equal(20, published.DerivedPoolSize);
            Assert.True(f.Port.TryBeginPR09StormFrame(out PR09StormOverride effective));
            Assert.Same(pr09, effective.HitData);
            Assert.Equal(4f, f.PR09.Seconds);
            Assert.Equal(1.5f, f.PR09.Offset);
            Assert.Equal(6, f.PR09.TotalAreas);
            Assert.Equal(0.5f, f.PR09.DistanceBetweenAreas);
            Assert.Equal(20, f.PR09.PoolSize);
            f.Port.EndPR09StormFrame();
            Assert.Equal(2f, f.PR09.Seconds);
            Assert.Equal(2f, f.PR09.Offset);
            Assert.Equal(10, f.PR09.TotalAreas);
            Assert.Equal(1f, f.PR09.DistanceBetweenAreas);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void PR09MissingControllerReportsRuntimePendingWithoutGlobalWritesAndRecapturesAfterReinstall()
        {
            Fixture f = CreateFixture();
            f.Runtime.RemovePR09Controller();
            Activate(f, Pr09Override());

            Assert.True(f.Session.PrayerSpec.PR09.IsActive());
            Assert.False(f.Port.HasPR09StormOverride);
            Assert.Null(f.Port.PR09StormOverride);
            Assert.Null(f.Port.PR09StormController);
            Assert.Empty(f.Runtime.RouteCalls);
            Assert.Empty(f.Runtime.Calls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR09", diagnostic);
            Assert.Contains("storm timing, placement and attack inputs", diagnostic);
            Assert.Contains("runtime-pending", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.Contains("PR09: storm timing, placement and attack inputs", f.Port.PendingRestorations);

            FakePR09StormController recreated = f.Runtime.InstallPR09Controller(1f, 1f, 5, 2f, 20);
            f.Session.RunItemPass();

            Assert.True(f.Port.HasPR09StormOverride);
            Assert.Same(recreated, f.Port.PR09StormController);
            Assert.Contains("read-pr09:1:1:5:2", f.Runtime.RouteCalls);
            Assert.Single(f.Runtime.Diagnostics);
            Assert.True(f.Port.TryBeginPR09StormFrame(out PR09StormOverride effective));
            Assert.NotNull(effective);
            Assert.Equal(5f, recreated.Seconds);
            Assert.Equal(3f, recreated.Offset);
            Assert.Equal(6, recreated.TotalAreas);
            Assert.Equal(0.75f, recreated.DistanceBetweenAreas);
            f.Port.EndPR09StormFrame();
            Assert.Equal(1f, recreated.Seconds);
            Assert.Equal(1f, recreated.Offset);
            Assert.Equal(5, recreated.TotalAreas);
            Assert.Equal(2f, recreated.DistanceBetweenAreas);
            Assert.Equal(1, f.Port.PendingRestorationCount);
        }

        [Fact]
        public void PR09DestroyedControllerDuringOpenStormFrameReportsPendingInsteadOfClaimingRestoration()
        {
            Fixture f = CreateFixture();
            Activate(f, Pr09Override());
            Assert.True(f.Port.TryBeginPR09StormFrame(out _));

            f.Runtime.DestroyPR09Controller();
            f.Port.EndPR09StormFrame();

            Assert.False(f.Port.HasPR09StormOverride);
            Assert.False(f.Port.TryBeginPR09StormFrame(out PR09StormOverride afterDestroy));
            Assert.Null(afterDestroy);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR09", diagnostic);
            Assert.Contains("storm timing, placement and attack inputs", diagnostic);
            Assert.Contains("could not be restored after the native storm frame", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.Contains("PR09: storm timing, placement and attack inputs", f.Port.PendingRestorations);
        }

        [Fact]
        public void PR07AndPR09ScopesAreIndependentAndNestedWithoutCrossContamination()
        {
            Fixture f = CreateFixture();
            Activate(f, Pr07Override(0.42f, "mod-shot"));
            Activate(f, Pr09Override());

            Assert.True(f.Port.HasPR07MultishotOverride);
            Assert.True(f.Port.HasPR09StormOverride);
            Assert.Equal(0.08f, f.PR07.SlowTimeDuration);
            Assert.Equal(2f, f.PR09.Seconds);

            Assert.True(f.Port.TryBeginPR07MultishotShot());
            Assert.Equal(0.42f, f.PR07.SlowTimeDuration);
            Assert.Equal(2f, f.PR09.Seconds);

            Assert.True(f.Port.TryBeginPR09StormFrame(out PR09StormOverride effective));
            Assert.NotNull(effective);
            Assert.Equal(0.42f, f.PR07.SlowTimeDuration);
            Assert.Equal(5f, f.PR09.Seconds);

            f.Port.EndPR09StormFrame();
            Assert.Equal(2f, f.PR09.Seconds);
            Assert.Equal(0.42f, f.PR07.SlowTimeDuration);

            f.Port.EndPR07MultishotShot();
            Assert.Equal(0.08f, f.PR07.SlowTimeDuration);
            Assert.Equal("native-shot", f.PR07.ShotSound);
            Assert.Equal("native-hit", f.PR07.Hit);
            Assert.Equal(2f, f.PR09.Seconds);
            Assert.Equal(2f, f.PR09.Offset);
            Assert.Equal(10, f.PR09.TotalAreas);
            Assert.Equal(1f, f.PR09.DistanceBetweenAreas);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        private static InventoryItemData Pr07Override(float slowTimeDuration, string beamShootSound)
        {
            return new InventoryItemData(Pr07)
            {
                effectAdditions =
                [
                    new PenitentMultishotEffectValues
                    {
                        beamsCount = 3,
                        delayBetweenHitsSeconds = 0.1f,
                        slowTimeDuration = slowTimeDuration,
                        beamShootSound = beamShootSound,
                    },
                ],
            };
        }

        private static InventoryItemData Pr09Override()
        {
            return new InventoryItemData(Pr09)
            {
                effectAdditions =
                [
                    new PenitentDivineLightEffectValues
                    {
                        totalPrayerDuration = 5f,
                        initialXOffsetScale = 3f,
                        totalLightningBoltsCount = 6,
                        distanceBetweenLightningBolts = 0.75f,
                    },
                ],
            };
        }

        private static InventoryItemStatsPatch Activate(Fixture f, InventoryItemData data)
        {
            var patch = new InventoryItemStatsPatch
            {
                name = "route-" + data.itemId,
                activeType = BaseStatsPatch.ActiveType.Manually,
                statsPatches = [data],
            };
            f.Session.Register(patch);
            f.Session.SetActive(patch, true);
            f.Session.RunItemPass();
            return patch;
        }

        private static Fixture CreateFixture()
        {
            var items = new FakeItemPatchHost();
            items.AddTarget(Pr07, isPrayer: true);
            items.AddTarget(Pr09, isPrayer: true);
            var runtime = new FakePrayerRuntimeHost();
            FakeSwordController sword = runtime.InstallSwordController(0.25f);
            FakePR07MultishotController pr07 = runtime.InstallPR07Controller(0.08f, "native-shot", 1.5f, "native-hit");
            FakePR09StormController pr09 = runtime.InstallPR09Controller(2f, 2f, 10, 1f, 20);
            var port = new PrayerRuntimeStatePort(runtime);
            var session = new PatchSession
            {
                Host = items,
                PrayerRuntimeState = port,
                IsGameSceneLoaded = () => true,
                ReportConflict = _ => { },
            };
            return new Fixture
            {
                Items = items,
                Runtime = runtime,
                Sword = sword,
                PR07 = pr07,
                PR09 = pr09,
                Port = port,
                Session = session,
            };
        }

        private sealed class Fixture
        {
            internal FakeItemPatchHost Items { get; set; } = null!;
            internal FakePrayerRuntimeHost Runtime { get; set; } = null!;
            internal FakeSwordController Sword { get; set; } = null!;
            internal FakePR07MultishotController PR07 { get; set; } = null!;
            internal FakePR09StormController PR09 { get; set; } = null!;
            internal PrayerRuntimeStatePort Port { get; set; } = null!;
            internal PatchSession Session { get; set; } = null!;
        }
    }
}
