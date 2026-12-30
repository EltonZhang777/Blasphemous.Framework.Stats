using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Linq;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers PR14's typed runtime projectile inputs and generated-owner binding through the fake
    /// prayer host: nullable JSON omission, invalid and unknown-input diagnostics, native PR14
    /// ownership, capture before write, both spawn directions, several live projectiles, the next
    /// spawn/use, restore/revert, scope isolation, idempotence, multi-hit suppression and lost
    /// owners. Timing of these effects in the actual game remains unobserved and PENDING.
    /// </summary>
    public sealed class PR14GeneratedOwnerBindingTests
    {
        private const string Pr14 = "PR14";
        private const string ProjectileState =
            "projectile speed, hit multiplicity, hit count, lifetime, unavoidability and acceleration";
        private const float NativeSpeed = 16f;
        private const bool NativeMultiHit = true;
        private const int NativeHitCount = 3;
        private const float NativeLifetime = 2f;
        private const bool NativeUnavoidable = true;
        private const float NativeAccelerationX = -8f;
        private const float NativeAccelerationY = 0f;

        [Fact]
        public void PR14TuningRoundTripsNullableInputsAndExcludesPoolCapacityAndDamage()
        {
            string json = Serialize(new InventoryItemData(Pr14)
            {
                runtimeTuning = FullTuning(),
            });
            JObject root = JObject.Parse(json);
            JToken section = root["runtimeTuning"]!["pr14"]!;

            Assert.Equal(
                new[]
                {
                    "acceleration", "multiHit", "numberOfHits", "projectileSpeed",
                    "timeToLive", "unavoidable",
                },
                section.Children<JProperty>()
                    .Select(property => property.Name)
                    .Where(name => name != "$type")
                    .OrderBy(name => name));
            Assert.Equal(24f, section.Value<float>("projectileSpeed"));
            Assert.False(section.Value<bool>("multiHit"));
            Assert.Equal(1, section.Value<int>("numberOfHits"));
            Assert.Equal(4.5f, section.Value<float>("timeToLive"));
            Assert.False(section.Value<bool>("unavoidable"));
            Assert.Equal(-3f, section["acceleration"]!.Value<float>("x"));
            Assert.Equal(2.5f, section["acceleration"]!.Value<float>("y"));
            Assert.Null(section["poolSize"]);
            Assert.Null(section["poolCapacity"]);
            Assert.Null(section["damage"]);
            Assert.Null(section["rawDamage"]);

            PR14PrayerRuntimeTuning readBack = ReadBack(json).runtimeTuning!.pr14!;
            Assert.Equal(24f, readBack.projectileSpeed);
            Assert.False(readBack.multiHit);
            Assert.Equal(1, readBack.numberOfHits);
            Assert.Equal(4.5f, readBack.timeToLive);
            Assert.False(readBack.unavoidable);
            Assert.Equal(-3f, readBack.acceleration.x);
            Assert.Equal(2.5f, readBack.acceleration.y);

            string partialJson = Serialize(new InventoryItemData(Pr14)
            {
                runtimeTuning = Tuning(
                    projectileSpeed: 0f,
                    multiHit: false,
                    numberOfHits: 0,
                    timeToLive: 0f,
                    unavoidable: false,
                    accelerationX: 0f),
            });
            JToken partial = JObject.Parse(partialJson)["runtimeTuning"]!["pr14"]!;
            Assert.Equal(0f, partial.Value<float>("projectileSpeed"));
            Assert.Equal(0, partial.Value<int>("numberOfHits"));
            Assert.Equal(0f, partial.Value<float>("timeToLive"));
            Assert.NotNull(partial["multiHit"]);
            Assert.False(partial.Value<bool>("multiHit"));
            Assert.NotNull(partial["unavoidable"]);
            Assert.False(partial.Value<bool>("unavoidable"));
            Assert.Equal(0f, partial["acceleration"]!.Value<float>("x"));
            Assert.Null(partial["acceleration"]!["y"]);

            string omittedJson = Serialize(new InventoryItemData(Pr14)
            {
                runtimeTuning = new PrayerRuntimeTuning
                {
                    pr14 = new PR14PrayerRuntimeTuning(),
                },
            });
            JToken omittedSection = JObject.Parse(omittedJson)["runtimeTuning"]!["pr14"]!;
            Assert.Empty(omittedSection.Children<JProperty>().Where(property => property.Name != "$type"));
            PR14PrayerRuntimeTuning omitted = ReadBack(omittedJson).runtimeTuning!.pr14!;
            Assert.Null(omitted.projectileSpeed);
            Assert.Null(omitted.multiHit);
            Assert.Null(omitted.numberOfHits);
            Assert.Null(omitted.timeToLive);
            Assert.Null(omitted.unavoidable);
            Assert.Null(omitted.acceleration);
        }

        [Fact]
        public void PR14SectionOnAnotherPrayerOrANonPrayerIsRejectedWithoutPublishing()
        {
            Fixture wrongPrayer = CreateFixture(nativeId: "PR09");
            PrayerRuntimeApplyResult wrongResult = wrongPrayer.Port.Acquire(
                wrongPrayer.Owner,
                wrongPrayer.Target,
                "PR09",
                FullTuning());

            Assert.True(wrongResult.Rejected);
            Assert.False(wrongResult.Published);
            Assert.Null(wrongPrayer.Port.PR14ProjectileOverride);
            Assert.Equal(0, wrongPrayer.Port.PR14ProjectileOwnerCount);
            Assert.Empty(wrongPrayer.Runtime.Calls);
            Assert.Empty(wrongPrayer.Runtime.RouteCalls);
            string wrongDiagnostic = Assert.Single(wrongPrayer.Runtime.Diagnostics);
            Assert.Contains("PR09", wrongDiagnostic);
            Assert.Contains("PR14", wrongDiagnostic);
            Assert.Contains(ProjectileState, wrongDiagnostic);
            Assert.Contains("owned only by native Prayer", wrongDiagnostic);
            Assert.Contains("never remapped", wrongDiagnostic);

            Fixture nonPrayer = CreateFixture(nativeId: "RB01", isPrayer: false);
            PrayerRuntimeApplyResult nonPrayerResult = nonPrayer.Port.Acquire(
                nonPrayer.Owner,
                nonPrayer.Target,
                "RB01",
                FullTuning());

            Assert.True(nonPrayerResult.Rejected);
            Assert.False(nonPrayerResult.Published);
            Assert.Null(nonPrayer.Port.PR14ProjectileOverride);
            Assert.Empty(nonPrayer.Runtime.Calls);
            string nonPrayerDiagnostic = Assert.Single(nonPrayer.Runtime.Diagnostics);
            Assert.Contains("RB01", nonPrayerDiagnostic);
            Assert.Contains("runtime tuning is valid only on a native Prayer", nonPrayerDiagnostic);
        }

        [Fact]
        public void UnknownPR14AndAccelerationFieldsAreRejectedWithoutRemapping()
        {
            const string topLevelJson =
                "{\"itemId\":\"PR14\",\"runtimeTuning\":{\"pr14\":{\"projectileSpeed\":24," +
                "\"poolSize\":3,\"damageAmount\":18,\"prefabDamage\":28}}}";
            InventoryItemData topLevel = ReadBack(topLevelJson);
            Fixture topLevelFixture = CreateFixture();

            PrayerRuntimeApplyResult topLevelResult = topLevelFixture.Port.Acquire(
                topLevelFixture.Owner,
                topLevelFixture.Target,
                topLevel.itemId,
                topLevel.runtimeTuning);

            Assert.True(topLevelResult.Rejected);
            Assert.Null(topLevelFixture.Port.PR14ProjectileOverride);
            Assert.Empty(topLevelFixture.Runtime.Calls);
            string topLevelDiagnostic = Assert.Single(topLevelFixture.Runtime.Diagnostics);
            Assert.Contains("PR14", topLevelDiagnostic);
            Assert.Contains(
                "unsupported PR14 runtime tuning field(s) `damageAmount, poolSize, prefabDamage`",
                topLevelDiagnostic);
            Assert.Contains("never remapped", topLevelDiagnostic);

            const string accelerationJson =
                "{\"itemId\":\"PR14\",\"runtimeTuning\":{\"pr14\":{\"acceleration\":{\"x\":1,\"z\":2}}}}";
            InventoryItemData acceleration = ReadBack(accelerationJson);
            Fixture accelerationFixture = CreateFixture();

            PrayerRuntimeApplyResult accelerationResult = accelerationFixture.Port.Acquire(
                accelerationFixture.Owner,
                accelerationFixture.Target,
                acceleration.itemId,
                acceleration.runtimeTuning);

            Assert.True(accelerationResult.Rejected);
            Assert.Null(accelerationFixture.Port.PR14ProjectileOverride);
            Assert.Empty(accelerationFixture.Runtime.Calls);
            string accelerationDiagnostic = Assert.Single(accelerationFixture.Runtime.Diagnostics);
            Assert.Contains("unsupported PR14 acceleration field(s) `z`", accelerationDiagnostic);
            Assert.Contains("never remapped", accelerationDiagnostic);
        }

        [Fact]
        public void InvalidPR14InputsAreRejectedWithoutPublishingOrWriting()
        {
            foreach (float invalid in new[] { -0.001f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                foreach (string field in new[] { "projectileSpeed", "timeToLive" })
                {
                    Fixture f = CreateFixture();
                    PrayerRuntimeTuning tuning = field == "projectileSpeed"
                        ? Tuning(projectileSpeed: invalid)
                        : Tuning(timeToLive: invalid);

                    PrayerRuntimeApplyResult result = f.Port.Acquire(f.Owner, f.Target, Pr14, tuning);

                    Assert.True(result.Rejected);
                    Assert.False(result.Published);
                    Assert.Null(f.Port.PR14ProjectileOverride);
                    Assert.Equal(0, f.Port.PR14ProjectileOwnerCount);
                    Assert.Empty(f.Runtime.Calls);
                    string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                    Assert.Contains("PR14", diagnostic);
                    Assert.Contains(ProjectileState, diagnostic);
                    Assert.Contains(field, diagnostic);
                    Assert.Contains("must be a finite, non-negative number", diagnostic);
                }
            }

            foreach (int invalid in new[] { -1, int.MinValue })
            {
                Fixture f = CreateFixture();
                PrayerRuntimeApplyResult result = f.Port.Acquire(
                    f.Owner,
                    f.Target,
                    Pr14,
                    Tuning(numberOfHits: invalid));

                Assert.True(result.Rejected);
                Assert.Null(f.Port.PR14ProjectileOverride);
                Assert.Empty(f.Runtime.Calls);
                string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                Assert.Contains("numberOfHits", diagnostic);
                Assert.Contains("must be a non-negative integer", diagnostic);
            }

            foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                foreach (string field in new[] { "acceleration.x", "acceleration.y" })
                {
                    Fixture f = CreateFixture();
                    PrayerRuntimeTuning tuning = field == "acceleration.x"
                        ? Tuning(accelerationX: invalid)
                        : Tuning(accelerationY: invalid);

                    PrayerRuntimeApplyResult result = f.Port.Acquire(f.Owner, f.Target, Pr14, tuning);

                    Assert.True(result.Rejected);
                    Assert.False(result.Published);
                    Assert.Null(f.Port.PR14ProjectileOverride);
                    Assert.Empty(f.Runtime.Calls);
                    string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                    Assert.Contains("PR14", diagnostic);
                    Assert.Contains(ProjectileState, diagnostic);
                    Assert.Contains(field, diagnostic);
                    Assert.Contains("must be a finite number", diagnostic);
                }
            }
        }

        [Fact]
        public void AcquirePublishesWithoutWritesAndFirstSpawnCapturesThenAppliesAllInputs()
        {
            Fixture f = CreateFixture();
            FakePR14Projectile orb = f.Runtime.InstallPR14Projectile();

            PrayerRuntimeApplyResult acquired = f.Port.Acquire(f.Owner, f.Target, Pr14, FullTuning());

            Assert.True(acquired.Published);
            Assert.NotNull(f.Port.PR14ProjectileOverride);
            Assert.Equal(24f, f.Port.PR14ProjectileOverride!.ProjectileSpeed);
            Assert.False(f.Port.PR14ProjectileOverride.MultiHit);
            Assert.Equal(1, f.Port.PR14ProjectileOverride.NumberOfHits);
            Assert.Equal(4.5f, f.Port.PR14ProjectileOverride.TimeToLive);
            Assert.False(f.Port.PR14ProjectileOverride.Unavoidable);
            Assert.Equal(-3f, f.Port.PR14ProjectileOverride.AccelerationX);
            Assert.Equal(2.5f, f.Port.PR14ProjectileOverride.AccelerationY);
            Assert.Equal(0, f.Port.PR14ProjectileOwnerCount);
            Assert.Empty(f.Runtime.Calls);
            Assert.Empty(f.Runtime.RouteCalls);
            Assert.Equal(0, f.Runtime.PR14ReadCount);
            Assert.Equal(0, f.Runtime.PR14SpeedReadCount);

            f.Port.BeginPR14ProjectileSpawn();
            try
            {
                Assert.True(f.Port.SynchronizePR14ProjectileOnReuse(orb));
                Assert.Equal(1, f.Runtime.PR14ReadCount);
                Assert.Equal(NativeSpeed, orb.ProjectileSpeed);
                Assert.False(orb.MultiHit);
                Assert.Equal(1, orb.HitCount);
                Assert.Equal(4.5f, orb.Lifetime);
                Assert.False(orb.Unavoidable);
                Assert.Equal(-3f, orb.AccelerationX);
                Assert.Equal(2.5f, orb.AccelerationY);

                // Native Init assigns the base velocity before this postfix observes it.
                orb.ProjectileSpeed = NativeSpeed;
                Assert.True(f.Port.SynchronizePR14ProjectileSpeedOnInit(orb));
            }
            finally
            {
                f.Port.EndPR14ProjectileSpawn();
            }

            Assert.Equal(24f, orb.ProjectileSpeed);
            Assert.Equal(1, f.Port.PR14ProjectileOwnerCount);
            Assert.Equal(1, f.Runtime.PR14SpeedReadCount);
            Assert.Equal(2, f.Runtime.PR14WriteMasks.Count);
            Assert.Equal(
                PR14ProjectileFields.MultiHit
                | PR14ProjectileFields.HitCount
                | PR14ProjectileFields.Lifetime
                | PR14ProjectileFields.Unavoidable
                | PR14ProjectileFields.AccelerationX
                | PR14ProjectileFields.AccelerationY,
                f.Runtime.PR14WriteMasks[0]);
            Assert.Equal(PR14ProjectileFields.ProjectileSpeed, f.Runtime.PR14WriteMasks[1]);
            Assert.False(orb.MultiHit);
            Assert.Equal(1, orb.HitCount);
            Assert.Equal(4.5f, orb.Lifetime);
            Assert.False(orb.Unavoidable);
            Assert.Equal(-3f, orb.AccelerationX);
            Assert.Equal(2.5f, orb.AccelerationY);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void BothDirectionsAndMultipleLiveProjectilesApplyTogetherAndRestoreIndependently()
        {
            Fixture f = CreateFixture();
            FakePR14Projectile right = f.Runtime.InstallPR14Projectile(directionX: 1);
            FakePR14Projectile left = f.Runtime.InstallPR14Projectile(
                hitCount: 5,
                lifetime: 3f,
                accelerationX: -2f,
                directionX: -1);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr14,
                Tuning(
                    projectileSpeed: 30f,
                    multiHit: false,
                    numberOfHits: 1,
                    timeToLive: 6.5f,
                    unavoidable: false,
                    accelerationX: -1.5f)).Published);

            // Both native Shoot calls share one PR14 spawn scope; omit acceleration.y and leave
            // each projectile's own y acceleration untouched.
            f.Port.BeginPR14ProjectileSpawn();
            try
            {
                Assert.True(f.Port.SynchronizePR14ProjectileOnReuse(right));
                Assert.True(f.Port.SynchronizePR14ProjectileOnReuse(left));
                Assert.Equal(1, right.HitCount);
                Assert.Equal(1, left.HitCount);
                Assert.Equal(6.5f, right.Lifetime);
                Assert.Equal(6.5f, left.Lifetime);
                right.ProjectileSpeed = NativeSpeed;
                left.ProjectileSpeed = NativeSpeed;
                Assert.True(f.Port.SynchronizePR14ProjectileSpeedOnInit(right));
                Assert.True(f.Port.SynchronizePR14ProjectileSpeedOnInit(left));
            }
            finally
            {
                f.Port.EndPR14ProjectileSpawn();
            }

            Assert.Equal(2, f.Port.PR14ProjectileOwnerCount);
            Assert.Equal(1, right.DirectionX);
            Assert.Equal(-1, left.DirectionX);
            foreach (FakePR14Projectile orb in new[] { right, left })
            {
                Assert.Equal(30f, orb.ProjectileSpeed);
                Assert.False(orb.MultiHit);
                Assert.Equal(1, orb.HitCount);
                Assert.Equal(6.5f, orb.Lifetime);
                Assert.False(orb.Unavoidable);
                Assert.Equal(-1.5f, orb.AccelerationX);
                Assert.Equal(NativeAccelerationY, orb.AccelerationY);
            }
            Assert.Equal(2, f.Runtime.PR14ReadCount);
            Assert.Equal(2, f.Runtime.PR14SpeedReadCount);
            Assert.Equal(4, f.Runtime.PR14WriteMasks.Count);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.HadBinding);
            Assert.True(released.Restored);
            Assert.False(released.RuntimePending);
            Assert.Null(f.Port.PR14ProjectileOverride);
            Assert.Equal(0, f.Port.PR14ProjectileOwnerCount);
            PR14ProjectileFields expectedDirty =
                PR14ProjectileFields.All & ~PR14ProjectileFields.AccelerationY;
            Assert.Equal(2, f.Runtime.PR14RestoreMasks.Count);
            Assert.All(f.Runtime.PR14RestoreMasks, mask => Assert.Equal(expectedDirty, mask));
            Assert.Equal(NativeSpeed, right.ProjectileSpeed);
            Assert.True(right.MultiHit);
            Assert.Equal(NativeHitCount, right.HitCount);
            Assert.Equal(NativeLifetime, right.Lifetime);
            Assert.True(right.Unavoidable);
            Assert.Equal(NativeAccelerationX, right.AccelerationX);
            Assert.Equal(NativeAccelerationY, right.AccelerationY);
            Assert.Equal(NativeSpeed, left.ProjectileSpeed);
            Assert.True(left.MultiHit);
            Assert.Equal(5, left.HitCount);
            Assert.Equal(3f, left.Lifetime);
            Assert.True(left.Unavoidable);
            Assert.Equal(-2f, left.AccelerationX);
            Assert.Equal(NativeAccelerationY, left.AccelerationY);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void ChangesWaitForNextUseAndNeverRetroactivelyAlterAlreadySpawnedOrbs()
        {
            Fixture f = CreateFixture();
            FakePR14Projectile old = f.Runtime.InstallPR14Projectile(directionX: 1);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr14,
                Tuning(projectileSpeed: 24f, numberOfHits: 1, timeToLive: 4f)).Published);
            Spawn(f.Port, old);
            Assert.Equal(24f, old.ProjectileSpeed);
            Assert.Equal(1, old.HitCount);
            Assert.Equal(4f, old.Lifetime);

            PrayerRuntimeApplyResult changed = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr14,
                Tuning(projectileSpeed: 8f, numberOfHits: 2));

            Assert.True(changed.Published);
            Assert.Equal(8f, f.Port.PR14ProjectileOverride!.ProjectileSpeed);
            Assert.Equal(2, f.Port.PR14ProjectileOverride.NumberOfHits);
            Assert.Null(f.Port.PR14ProjectileOverride.TimeToLive);
            // The already-fired orb keeps its captured values and receives no write now.
            Assert.Equal(24f, old.ProjectileSpeed);
            Assert.Equal(1, old.HitCount);
            Assert.Equal(4f, old.Lifetime);
            Assert.Equal(2, f.Runtime.PR14WriteMasks.Count);
            Assert.Equal(1, f.Runtime.PR14ReadCount);

            // The same pooled orb sees the changed values only on its next spawn/use. Its omitted
            // lifetime returns to the native original captured at first observation.
            Spawn(f.Port, old);
            Assert.Equal(8f, old.ProjectileSpeed);
            Assert.Equal(2, old.HitCount);
            Assert.Equal(NativeLifetime, old.Lifetime);
            Assert.True(old.MultiHit);
            Assert.True(old.Unavoidable);
            Assert.Equal(4, f.Runtime.PR14WriteMasks.Count);

            // A second, leftward orb born after the change receives the new publication directly.
            FakePR14Projectile fresh = f.Runtime.InstallPR14Projectile(directionX: -1);
            Spawn(f.Port, fresh);
            Assert.Equal(8f, fresh.ProjectileSpeed);
            Assert.Equal(2, fresh.HitCount);
            Assert.Equal(NativeLifetime, fresh.Lifetime);
            Assert.Equal(-1, fresh.DirectionX);
            Assert.Equal(8f, old.ProjectileSpeed);
            Assert.Equal(2, old.HitCount);
            Assert.Equal(6, f.Runtime.PR14WriteMasks.Count);
            Assert.Equal(2, f.Port.PR14ProjectileOwnerCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void RepeatedAcquireAndSynchronizationAreIdempotentAndReleaseRestoresNativeUse()
        {
            Fixture f = CreateFixture();
            FakePR14Projectile orb = f.Runtime.InstallPR14Projectile();
            PrayerRuntimeTuning tuning = FullTuning();
            Assert.True(f.Port.Acquire(f.Owner, f.Target, Pr14, tuning).Published);
            Spawn(f.Port, orb);

            PrayerRuntimeApplyResult repeated = f.Port.Acquire(f.Owner, f.Target, Pr14, tuning);

            Assert.True(repeated.AlreadyApplied);
            Assert.True(repeated.Published);
            Assert.Equal(2, f.Runtime.PR14WriteMasks.Count);
            Assert.Equal(2, f.Runtime.RouteCalls.Count);

            Assert.True(ReuseInScope(f.Port, orb));
            Assert.Equal(2, f.Runtime.PR14WriteMasks.Count);
            Assert.Equal(1, f.Runtime.PR14ReadCount);
            Assert.Equal(24f, orb.ProjectileSpeed);
            Assert.Equal(1, orb.HitCount);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.HadBinding);
            Assert.True(released.Restored);
            Assert.False(released.RuntimePending);
            Assert.Null(f.Port.PR14ProjectileOverride);
            Assert.Equal(0, f.Port.PR14ProjectileOwnerCount);
            Assert.Equal(AllDirtyFields(), Assert.Single(f.Runtime.PR14RestoreMasks));
            Assert.Equal(NativeSpeed, orb.ProjectileSpeed);
            Assert.Equal(NativeMultiHit, orb.MultiHit);
            Assert.Equal(NativeHitCount, orb.HitCount);
            Assert.Equal(NativeLifetime, orb.Lifetime);
            Assert.Equal(NativeUnavoidable, orb.Unavoidable);
            Assert.Equal(NativeAccelerationX, orb.AccelerationX);
            Assert.Equal(NativeAccelerationY, orb.AccelerationY);
            Assert.Equal(3, f.Runtime.RouteCalls.Count);
            Assert.StartsWith("restore-pr14:", f.Runtime.RouteCalls.Last());

            PrayerRuntimeReleaseResult again = f.Port.Release(f.Owner);
            Assert.False(again.HadBinding);
            Assert.True(again.Restored);

            int writeCountAfterRelease = f.Runtime.PR14WriteMasks.Count;
            Assert.False(ReuseInScope(f.Port, orb));
            orb.ProjectileSpeed = NativeSpeed;
            f.Port.BeginPR14ProjectileSpawn();
            try
            {
                Assert.False(f.Port.SynchronizePR14ProjectileSpeedOnInit(orb));
            }
            finally
            {
                f.Port.EndPR14ProjectileSpawn();
            }
            Assert.Equal(writeCountAfterRelease, f.Runtime.PR14WriteMasks.Count);
            Assert.Equal(1, f.Runtime.PR14ReadCount);
            Assert.Equal(1, f.Runtime.PR14SpeedReadCount);
            Assert.Equal(NativeSpeed, orb.ProjectileSpeed);
            Assert.Equal(0, f.Port.PR14ProjectileOwnerCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void OmittedInputsStayNativeAndOnlyDirtyFieldsAreRestored()
        {
            Fixture f = CreateFixture();
            FakePR14Projectile orb = f.Runtime.InstallPR14Projectile();
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr14,
                Tuning(unavoidable: false, accelerationX: -3f)).Published);

            Spawn(f.Port, orb);

            PR14ProjectileFields expected =
                PR14ProjectileFields.Unavoidable | PR14ProjectileFields.AccelerationX;
            Assert.Equal(expected, Assert.Single(f.Runtime.PR14WriteMasks));
            Assert.Equal(NativeSpeed, orb.ProjectileSpeed);
            Assert.Equal(NativeMultiHit, orb.MultiHit);
            Assert.Equal(NativeHitCount, orb.HitCount);
            Assert.Equal(NativeLifetime, orb.Lifetime);
            Assert.False(orb.Unavoidable);
            Assert.Equal(-3f, orb.AccelerationX);
            Assert.Equal(NativeAccelerationY, orb.AccelerationY);
            Assert.Equal(1, f.Runtime.PR14SpeedReadCount);

            Assert.True(f.Port.Release(f.Owner).Restored);

            Assert.Equal(expected, Assert.Single(f.Runtime.PR14RestoreMasks));
            Assert.Equal(NativeUnavoidable, orb.Unavoidable);
            Assert.Equal(NativeAccelerationX, orb.AccelerationX);
            Assert.Equal(NativeAccelerationY, orb.AccelerationY);
            Assert.Equal(NativeSpeed, orb.ProjectileSpeed);
            Assert.Equal(NativeHitCount, orb.HitCount);
            Assert.Equal(NativeLifetime, orb.Lifetime);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void ZeroSpeedOverrideRestoresOriginalMagnitudeAndLeftLaunchDirection()
        {
            Fixture f = CreateFixture();
            FakePR14Projectile left = f.Runtime.InstallPR14Projectile(directionX: -1);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr14,
                Tuning(projectileSpeed: 0f)).Published);

            Spawn(f.Port, left);

            Assert.Equal(0f, left.ProjectileSpeed);
            Assert.Equal(0f, left.VelocityDirectionX);
            Assert.Equal(0f, left.VelocityDirectionY);
            Assert.Equal(
                PR14ProjectileFields.ProjectileSpeed,
                Assert.Single(f.Runtime.PR14WriteMasks));

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.Restored);
            Assert.Equal(
                PR14ProjectileFields.ProjectileSpeed,
                Assert.Single(f.Runtime.PR14RestoreMasks));
            Assert.Equal(NativeSpeed, left.ProjectileSpeed);
            Assert.Equal(-1f, left.VelocityDirectionX);
            Assert.Equal(0f, left.VelocityDirectionY);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void PR14ScopeAndPublicationIsolateProjectileWritesFromUnrelatedUses()
        {
            Fixture f = CreateFixture();
            FakePR14Projectile orb = f.Runtime.InstallPR14Projectile();

            Assert.False(f.Port.SynchronizePR14Projectile(orb, PR14ProjectileFields.All));
            Assert.False(ReuseInScope(f.Port, orb));
            Assert.False(SpeedInScope(f.Port, orb));
            Assert.Equal(0, f.Runtime.PR14ReadCount);
            Assert.Equal(0, f.Runtime.PR14SpeedReadCount);
            Assert.Empty(f.Runtime.RouteCalls);

            Assert.True(f.Port.Acquire(f.Owner, f.Target, Pr14, FullTuning()).Published);

            // Even with a publication, hooks outside the PR14-owned native spawn do nothing.
            Assert.False(f.Port.SynchronizePR14Projectile(orb, PR14ProjectileFields.All));
            Assert.False(f.Port.SynchronizePR14ProjectileOnReuse(orb));
            Assert.False(f.Port.SynchronizePR14ProjectileSpeedOnInit(orb));
            Assert.Equal(0, f.Port.PR14ProjectileOwnerCount);
            Assert.Equal(0, f.Runtime.PR14ReadCount);
            Assert.Equal(0, f.Runtime.PR14SpeedReadCount);
            Assert.Empty(f.Runtime.RouteCalls);

            f.Port.BeginPR14ProjectileSpawn();
            Assert.True(f.Port.IsPR14ProjectileSpawnActive);
            f.Port.EndPR14ProjectileSpawn();
            Assert.False(f.Port.IsPR14ProjectileSpawnActive);
            f.Port.EndPR14ProjectileSpawn();
            Assert.False(f.Port.IsPR14ProjectileSpawnActive);
            Assert.Equal(0, f.Runtime.PR14ReadCount);
            Assert.Empty(f.Runtime.RouteCalls);

            Spawn(f.Port, orb);
            Assert.Equal(1, f.Port.PR14ProjectileOwnerCount);
            Assert.Equal(24f, orb.ProjectileSpeed);
            Assert.Equal(1, orb.HitCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void AnotherOwnerCannotReplaceThePublishedPR14Override()
        {
            Fixture f = CreateFixture();
            Assert.True(f.Port.Acquire(f.Owner, f.Target, Pr14, FullTuning()).Published);
            var otherOwner = new object();

            PrayerRuntimeApplyResult conflict = f.Port.Acquire(
                otherOwner,
                f.Target,
                Pr14,
                Tuning(projectileSpeed: 99f));

            Assert.True(conflict.Rejected);
            Assert.False(conflict.Published);
            Assert.Equal(24f, f.Port.PR14ProjectileOverride!.ProjectileSpeed);
            Assert.Equal(1, f.Port.PR14ProjectileOverride.NumberOfHits);
            Assert.Equal(0, f.Port.PR14ProjectileOwnerCount);
            Assert.Empty(f.Runtime.Calls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("already owned by another active patch", diagnostic);
            Assert.Contains("existing override stays published", diagnostic);
        }

        [Fact]
        public void RuntimeMultiHitDisableSuppressesOnlyTheChangedPR14StayPathAndReleaseClearsIt()
        {
            Fixture f = CreateFixture();
            FakePR14Projectile tracked = f.Runtime.InstallPR14Projectile(multiHit: true);
            FakePR14Projectile untracked = f.Runtime.InstallPR14Projectile(multiHit: true);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr14,
                Tuning(multiHit: false)).Published);

            Assert.False(f.Port.ShouldSuppressPR14Stay(tracked, true));
            Spawn(f.Port, tracked);

            Assert.False(tracked.MultiHit);
            Assert.Equal(PR14ProjectileFields.MultiHit, Assert.Single(f.Runtime.PR14WriteMasks));
            Assert.True(f.Port.ShouldSuppressPR14Stay(tracked, tracked.MultiHit));
            Assert.False(f.Port.ShouldSuppressPR14Stay(tracked, true));
            Assert.False(f.Port.ShouldSuppressPR14Stay(untracked, untracked.MultiHit));
            Assert.False(f.Port.ShouldSuppressPR14Stay(null!, false));

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.True(tracked.MultiHit);
            Assert.False(f.Port.ShouldSuppressPR14Stay(tracked, false));
            Assert.Empty(f.Runtime.Diagnostics);

            // Disabling an already-disabled prefab field is not an effective change and must not
            // suppress or create restore work.
            Fixture alreadyOff = CreateFixture();
            FakePR14Projectile off = alreadyOff.Runtime.InstallPR14Projectile(multiHit: false);
            Assert.True(alreadyOff.Port.Acquire(
                alreadyOff.Owner,
                alreadyOff.Target,
                Pr14,
                Tuning(multiHit: false)).Published);
            Spawn(alreadyOff.Port, off);
            Assert.False(off.MultiHit);
            Assert.Empty(alreadyOff.Runtime.PR14WriteMasks);
            Assert.False(alreadyOff.Port.ShouldSuppressPR14Stay(off, off.MultiHit));
            Assert.True(alreadyOff.Port.Release(alreadyOff.Owner).Restored);
            Assert.Empty(alreadyOff.Runtime.PR14RestoreMasks);
            Assert.Empty(alreadyOff.Runtime.Diagnostics);
        }

        [Fact]
        public void DestroyedGeneratedOwnersMakeReleasePendingWhileLiveOrbsStillRestore()
        {
            Fixture f = CreateFixture();
            FakePR14Projectile lost = f.Runtime.InstallPR14Projectile(directionX: 1);
            FakePR14Projectile live = f.Runtime.InstallPR14Projectile(directionX: -1);
            Assert.True(f.Port.Acquire(f.Owner, f.Target, Pr14, FullTuning()).Published);
            Spawn(f.Port, lost);
            Spawn(f.Port, live);
            f.Runtime.DestroyPR14Projectile(lost);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.HadBinding);
            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.Contains(
                "one generated projectile owner is destroyed, replaced, or unreachable",
                released.Diagnostic);
            Assert.Contains("could not be fully restored", released.Diagnostic);
            Assert.Contains("runtime result is pending", released.Diagnostic);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Equal(released.Diagnostic, diagnostic);
            Assert.Null(f.Port.PR14ProjectileOverride);
            Assert.Equal(0, f.Port.PR14ProjectileOwnerCount);
            Assert.Equal(AllDirtyFields(), Assert.Single(f.Runtime.PR14RestoreMasks));
            Assert.Equal(NativeSpeed, live.ProjectileSpeed);
            Assert.Equal(NativeHitCount, live.HitCount);
            Assert.Equal(NativeLifetime, live.Lifetime);
            Assert.True(live.MultiHit);
            Assert.True(live.Unavoidable);
            Assert.Equal(NativeAccelerationX, live.AccelerationX);
            Assert.Equal(NativeAccelerationY, live.AccelerationY);
            Assert.False(lost.Alive);
        }

        [Fact]
        public void LostOwnerObservedDuringSpawnRecordsPendingDiagnosticAndReleasesBindingState()
        {
            Fixture f = CreateFixture();
            FakePR14Projectile orb = f.Runtime.InstallPR14Projectile();
            Assert.True(f.Port.Acquire(f.Owner, f.Target, Pr14, FullTuning()).Published);
            Spawn(f.Port, orb);
            f.Runtime.DestroyPR14Projectile(orb);
            int writes = f.Runtime.PR14WriteMasks.Count;

            Assert.False(ReuseInScope(f.Port, orb));

            Assert.Equal(writes, f.Runtime.PR14WriteMasks.Count);
            Assert.Equal(0, f.Port.PR14ProjectileOwnerCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR14", diagnostic);
            Assert.Contains(ProjectileState, diagnostic);
            Assert.Contains(
                "a generated projectile owner is destroyed, replaced, or unreachable",
                diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Empty(f.Runtime.PR14RestoreMasks);
        }

        [Fact]
        public void ApplierApplyAndRevertDriveOnlyThePR14ProjectileBinding()
        {
            var runtime = new FakePrayerRuntimeHost();
            var items = new FakeItemPatchHost();
            items.AddTarget(Pr14, isPrayer: true);
            var port = new PrayerRuntimeStatePort(runtime);
            InventoryItemData data = ReadBack(Serialize(new InventoryItemData(Pr14)
            {
                runtimeTuning = FullTuning(),
            }));
            var applier = new ItemPatchApplier(data, items, port);
            FakePR14Projectile orb = runtime.InstallPR14Projectile();

            Assert.True(applier.Apply());
            Assert.NotNull(port.PR14ProjectileOverride);
            Assert.Equal(24f, port.PR14ProjectileOverride!.ProjectileSpeed);
            Assert.Equal(0, runtime.PR14ReadCount);
            Assert.Equal(0, runtime.PR14SpeedReadCount);
            Assert.Empty(runtime.RouteCalls);

            Spawn(port, orb);
            Assert.Equal(24f, orb.ProjectileSpeed);
            Assert.Equal(1, orb.HitCount);
            Assert.Equal(4.5f, orb.Lifetime);
            Assert.False(orb.MultiHit);
            Assert.False(orb.Unavoidable);
            Assert.Equal(-3f, orb.AccelerationX);
            Assert.Equal(2.5f, orb.AccelerationY);

            Assert.True(applier.Revert());
            Assert.Null(port.PR14ProjectileOverride);
            Assert.Equal(0, port.PR14ProjectileOwnerCount);
            Assert.Equal(NativeSpeed, orb.ProjectileSpeed);
            Assert.Equal(NativeHitCount, orb.HitCount);
            Assert.Equal(NativeLifetime, orb.Lifetime);
            Assert.True(orb.MultiHit);
            Assert.True(orb.Unavoidable);
            Assert.Equal(NativeAccelerationX, orb.AccelerationX);
            Assert.Equal(NativeAccelerationY, orb.AccelerationY);
            Assert.Equal(1, runtime.PR14ReadCount);
            Assert.Equal(1, runtime.PR14SpeedReadCount);
            Assert.Equal(AllDirtyFields(), Assert.Single(runtime.PR14RestoreMasks));
            Assert.Empty(runtime.Diagnostics);

            Assert.True(applier.Apply());
            Assert.NotNull(port.PR14ProjectileOverride);
            Assert.True(applier.Revert());
            Assert.Null(port.PR14ProjectileOverride);
            Assert.Empty(runtime.Diagnostics);
        }

        private static bool ReuseInScope(PrayerRuntimeStatePort port, FakePR14Projectile projectile)
        {
            port.BeginPR14ProjectileSpawn();
            try
            {
                return port.SynchronizePR14ProjectileOnReuse(projectile);
            }
            finally
            {
                port.EndPR14ProjectileSpawn();
            }
        }

        private static bool SpeedInScope(PrayerRuntimeStatePort port, FakePR14Projectile projectile)
        {
            port.BeginPR14ProjectileSpawn();
            try
            {
                return port.SynchronizePR14ProjectileSpeedOnInit(projectile);
            }
            finally
            {
                port.EndPR14ProjectileSpawn();
            }
        }

        private static void Spawn(
            PrayerRuntimeStatePort port,
            FakePR14Projectile projectile,
            float nativeSpeed = NativeSpeed)
        {
            port.BeginPR14ProjectileSpawn();
            try
            {
                Assert.True(port.SynchronizePR14ProjectileOnReuse(projectile));
                // Native StraightProjectile.Init assigns the base-speed velocity each spawn.
                projectile.ResetNativeVelocity(nativeSpeed);
                Assert.True(port.SynchronizePR14ProjectileSpeedOnInit(projectile));
            }
            finally
            {
                port.EndPR14ProjectileSpawn();
            }
        }

        private static PR14ProjectileFields AllDirtyFields()
        {
            return PR14ProjectileFields.All;
        }

        private static Fixture CreateFixture(string nativeId = Pr14, bool isPrayer = true)
        {
            var runtime = new FakePrayerRuntimeHost();
            var target = new FakeItemTarget(nativeId, isPrayer);
            var port = new PrayerRuntimeStatePort(runtime);
            return new Fixture
            {
                Owner = new object(),
                Target = target,
                Runtime = runtime,
                Port = port,
            };
        }

        private static PrayerRuntimeTuning FullTuning()
        {
            return Tuning(
                projectileSpeed: 24f,
                multiHit: false,
                numberOfHits: 1,
                timeToLive: 4.5f,
                unavoidable: false,
                accelerationX: -3f,
                accelerationY: 2.5f);
        }

        private static PrayerRuntimeTuning Tuning(
            float? projectileSpeed = null,
            bool? multiHit = null,
            int? numberOfHits = null,
            float? timeToLive = null,
            bool? unavoidable = null,
            float? accelerationX = null,
            float? accelerationY = null)
        {
            return new PrayerRuntimeTuning
            {
                pr14 = new PR14PrayerRuntimeTuning
                {
                    projectileSpeed = projectileSpeed,
                    multiHit = multiHit,
                    numberOfHits = numberOfHits,
                    timeToLive = timeToLive,
                    unavoidable = unavoidable,
                    acceleration = accelerationX.HasValue || accelerationY.HasValue
                        ? new PR14ProjectileAcceleration
                        {
                            x = accelerationX,
                            y = accelerationY,
                        }
                        : null,
                },
            };
        }

        private static InventoryItemData ReadBack(string json)
        {
            return JsonConvert.DeserializeObject<InventoryItemData>(
                json,
                JsonSerializerSettingsFactory.CreateStatsPatchSettings())!;
        }

        private static string Serialize(InventoryItemData data)
        {
            return JsonConvert.SerializeObject(
                data,
                Formatting.None,
                JsonSerializerSettingsFactory.CreateStatsPatchSettings());
        }

        private sealed class Fixture
        {
            internal object Owner { get; set; } = null!;
            internal FakeItemTarget Target { get; set; } = null!;
            internal FakePrayerRuntimeHost Runtime { get; set; } = null!;
            internal PrayerRuntimeStatePort Port { get; set; } = null!;
        }
    }
}
