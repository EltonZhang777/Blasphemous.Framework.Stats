using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Linq;
using System.Reflection;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers PR101's generated guardian binding: typed nullable tuning of the four input groups,
    /// wrong-owner and structural diagnostics, identity-keyed multiple live instances,
    /// capture-before-write, next-native-read/spawn application, isolation, restore, idempotence,
    /// conflicts, recreated targets and lost owners. The fake host mirrors the native guardian
    /// hit formula and the native timing/movement inputs; it does not run Unity or Harmony.
    /// </summary>
    public sealed class PR101GeneratedOwnerBindingTests
    {
        private const string Pr101 = "PR101";
        private const string GuardianState =
            "guardian base strength, action cooldown, attack distance and follow-distance inputs";

        [Fact]
        public void PR101TuningSerializesAllFourInputGroupsAndExposesNoSharedMultiplier()
        {
            PrayerRuntimeTuning full = Tuning(
                baseStrength: 300f,
                actionCooldown: 1.5f,
                attackDistance: 4f,
                followDistanceMin: 3f,
                followDistanceMax: 7f);
            string json = Serialize(new InventoryItemData(Pr101) { runtimeTuning = full });
            JObject root = JObject.Parse(json);
            JToken section = root["runtimeTuning"]!["pr101"]!;

            Assert.Equal(300f, section.Value<float>("baseStrength"));
            Assert.Equal(1.5f, section.Value<float>("actionCooldown"));
            Assert.Equal(4f, section.Value<float>("attackDistance"));
            Assert.Equal(3f, section.Value<float>("followDistanceMin"));
            Assert.Equal(7f, section.Value<float>("followDistanceMax"));
            Assert.Null(section["damageMultiplier"]);
            Assert.Null(section["prayerStrengthMultiplier"]);
            Assert.Null(section["prayerStrength"]);
            Assert.Null(root["runtimeTuning"]!["pr08"]);

            InventoryItemData readBack = ReadBack(json);
            PR101PrayerRuntimeTuning pr101 = readBack.runtimeTuning!.pr101!;
            Assert.Equal(300f, pr101.baseStrength);
            Assert.Equal(1.5f, pr101.actionCooldown);
            Assert.Equal(4f, pr101.attackDistance);
            Assert.Equal(3f, pr101.followDistanceMin);
            Assert.Equal(7f, pr101.followDistanceMax);

            // The typed section exposes exactly the guardian-owned inputs; neither the shared
            // Penitent DamageMultiplier nor PrayerStrengthMultiplier is a field of this contract.
            string[] fields = typeof(PR101PrayerRuntimeTuning)
                .GetFields(BindingFlags.Public | BindingFlags.Instance)
                .Select(field => field.Name)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
            Assert.Equal(
                new[]
                {
                    "actionCooldown",
                    "attackDistance",
                    "baseStrength",
                    "followDistanceMax",
                    "followDistanceMin",
                },
                fields);
        }

        [Fact]
        public void OmittedPR101FieldsAreNotSerializedAndExplicitZeroIsAnOverride()
        {
            string partialJson = Serialize(new InventoryItemData(Pr101)
            {
                runtimeTuning = Tuning(baseStrength: 240f),
            });
            JObject partialRoot = JObject.Parse(partialJson);
            JToken partial = partialRoot["runtimeTuning"]!["pr101"]!;

            Assert.NotNull(partial["baseStrength"]);
            Assert.Null(partial["actionCooldown"]);
            Assert.Null(partial["attackDistance"]);
            Assert.Null(partial["followDistanceMin"]);
            Assert.Null(partial["followDistanceMax"]);

            InventoryItemData partialRead = ReadBack(partialJson);
            PR101PrayerRuntimeTuning partialTuning = partialRead.runtimeTuning!.pr101!;
            Assert.Equal(240f, partialTuning.baseStrength);
            Assert.Null(partialTuning.actionCooldown);
            Assert.Null(partialTuning.attackDistance);
            Assert.Null(partialTuning.followDistanceMin);
            Assert.Null(partialTuning.followDistanceMax);

            string zeroJson = Serialize(new InventoryItemData(Pr101)
            {
                runtimeTuning = Tuning(baseStrength: 0f, actionCooldown: 0f, attackDistance: 0f),
            });
            JToken zeroSection = JObject.Parse(zeroJson)["runtimeTuning"]!["pr101"]!;
            Assert.NotNull(zeroSection["baseStrength"]);
            Assert.Equal(0f, zeroSection.Value<float>("baseStrength"));
            Assert.NotNull(zeroSection["actionCooldown"]);
            Assert.Equal(0f, zeroSection.Value<float>("actionCooldown"));
            Assert.NotNull(zeroSection["attackDistance"]);
            Assert.Equal(0f, zeroSection.Value<float>("attackDistance"));
            Assert.Null(zeroSection["followDistanceMin"]);
            Assert.Null(zeroSection["followDistanceMax"]);
        }

        [Fact]
        public void PR101SectionOnAnotherPrayerIsRejectedWithoutPublishingOrWriting()
        {
            Fixture f = CreateFixture(nativeId: "PR04");

            PrayerRuntimeApplyResult result = f.Port.Acquire(
                f.Owner,
                f.Target,
                "PR04",
                Tuning(baseStrength: 300f, actionCooldown: 1.5f));

            Assert.True(result.Rejected);
            Assert.False(result.Published);
            Assert.Null(f.Port.PR101GuardianOverride);
            Assert.Equal(0, f.Port.PR101GuardianOwnerCount);
            Assert.Empty(f.Runtime.Calls);
            Assert.Empty(f.Runtime.RouteCalls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR04", diagnostic);
            Assert.Contains(Pr101, diagnostic);
            Assert.Contains(GuardianState, diagnostic);
            Assert.Contains("owned only by native Prayer", diagnostic);
            Assert.Contains("never remapped", diagnostic);
        }

        [Fact]
        public void PR101SectionOnANonPrayerIsRejectedWithANonRemappedOwnerDiagnostic()
        {
            Fixture f = CreateFixture(nativeId: "RB01", isPrayer: false);

            PrayerRuntimeApplyResult result = f.Port.Acquire(
                f.Owner,
                f.Target,
                "RB01",
                Tuning(baseStrength: 300f));

            Assert.True(result.Rejected);
            Assert.False(result.Published);
            Assert.Null(f.Port.PR101GuardianOverride);
            Assert.Empty(f.Runtime.Calls);
            Assert.Empty(f.Runtime.RouteCalls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("RB01", diagnostic);
            Assert.Contains("runtime tuning is valid only on a native Prayer", diagnostic);
        }

        [Fact]
        public void UnknownPR101FieldsIncludingSharedMultipliersAreRejectedAndNeverRemapped()
        {
            const string json =
                "{\"itemId\":\"PR101\",\"runtimeTuning\":{\"pr101\":" +
                "{\"damageMultiplier\":2,\"prayerStrengthMultiplier\":3}}}";
            InventoryItemData data = ReadBack(json);
            Fixture f = CreateFixture();

            PrayerRuntimeApplyResult result = f.Port.Acquire(
                f.Owner,
                f.Target,
                data.itemId,
                data.runtimeTuning);

            Assert.True(result.Rejected);
            Assert.Null(f.Port.PR101GuardianOverride);
            Assert.Equal(0, f.Port.PR101GuardianOwnerCount);
            Assert.Empty(f.Runtime.Calls);
            Assert.Empty(f.Runtime.RouteCalls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains(Pr101, diagnostic);
            Assert.Contains(
                "unsupported PR101 runtime tuning field(s) `damageMultiplier, prayerStrengthMultiplier`",
                diagnostic);
            Assert.Contains("never remapped", diagnostic);
        }

        [Fact]
        public void InvalidPR101InputsAreRejectedWithoutPublishingOrWriting()
        {
            foreach (float invalid in new[] { -0.001f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                foreach (string field in new[]
                {
                    "baseStrength",
                    "actionCooldown",
                    "attackDistance",
                    "followDistanceMin",
                    "followDistanceMax",
                })
                {
                    Fixture f = CreateFixture();
                    PrayerRuntimeTuning tuning = TuningForField(field, invalid);

                    PrayerRuntimeApplyResult result = f.Port.Acquire(
                        f.Owner,
                        f.Target,
                        Pr101,
                        tuning);

                    Assert.True(result.Rejected);
                    Assert.False(result.Published);
                    Assert.Null(f.Port.PR101GuardianOverride);
                    Assert.Equal(0, f.Port.PR101GuardianOwnerCount);
                    Assert.Empty(f.Runtime.Calls);
                    Assert.Empty(f.Runtime.RouteCalls);
                    string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                    Assert.Contains(Pr101, diagnostic);
                    Assert.Contains(GuardianState, diagnostic);
                    Assert.Contains(field, diagnostic);
                    Assert.Contains("must be a finite, non-negative number", diagnostic);
                }
            }
        }

        [Fact]
        public void InvertedOrEqualPR101FollowDistanceBoundsAreRejectedWithoutWriting()
        {
            foreach ((float min, float max) in new[] { (5f, 2f), (4f, 4f), (0f, 0f) })
            {
                Fixture f = CreateFixture();

                PrayerRuntimeApplyResult result = f.Port.Acquire(
                    f.Owner,
                    f.Target,
                    Pr101,
                    Tuning(followDistanceMin: min, followDistanceMax: max));

                Assert.True(result.Rejected);
                Assert.False(result.Published);
                Assert.Null(f.Port.PR101GuardianOverride);
                Assert.Empty(f.Runtime.RouteCalls);
                string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                Assert.Contains(Pr101, diagnostic);
                Assert.Contains(GuardianState, diagnostic);
                Assert.Contains("`followDistanceMin` value", diagnostic);
                Assert.Contains("must be smaller than `followDistanceMax` value", diagnostic);
                Assert.Contains("divides by their difference", diagnostic);
            }
        }

        [Fact]
        public void SingleFollowDistanceBoundIsValidAndComposesWithTheCapturedNativeCounterpart()
        {
            Fixture minOnly = CreateFixture();
            FakePR101Guardian first = minOnly.Runtime.InstallPR101Guardian(minOnly.Target);
            Assert.True(minOnly.Port.Acquire(
                minOnly.Owner,
                minOnly.Target,
                Pr101,
                Tuning(followDistanceMin: 4f)).Published);

            Assert.True(minOnly.Port.SynchronizePR101Guardian(first, PR101GuardianFields.FollowDistance));
            Assert.Equal(4f, first.FollowDistanceMin);
            Assert.Equal(5f, first.FollowDistanceMax);
            Assert.Equal(
                PR101GuardianFields.FollowDistanceMin,
                Assert.Single(minOnly.Runtime.PR101WriteMasks));

            Assert.True(minOnly.Port.Release(minOnly.Owner).Restored);
            Assert.Equal(2f, first.FollowDistanceMin);
            Assert.Equal(5f, first.FollowDistanceMax);
            Assert.Equal(
                PR101GuardianFields.FollowDistanceMin,
                Assert.Single(minOnly.Runtime.PR101RestoreMasks));

            Fixture maxOnly = CreateFixture();
            FakePR101Guardian second = maxOnly.Runtime.InstallPR101Guardian(maxOnly.Target);
            Assert.True(maxOnly.Port.Acquire(
                maxOnly.Owner,
                maxOnly.Target,
                Pr101,
                Tuning(followDistanceMax: 8f)).Published);

            Assert.True(maxOnly.Port.SynchronizePR101Guardian(second, PR101GuardianFields.FollowDistance));
            Assert.Equal(2f, second.FollowDistanceMin);
            Assert.Equal(8f, second.FollowDistanceMax);
            Assert.Equal(
                PR101GuardianFields.FollowDistanceMax,
                Assert.Single(maxOnly.Runtime.PR101WriteMasks));

            Assert.True(maxOnly.Port.Release(maxOnly.Owner).Restored);
            Assert.Equal(2f, second.FollowDistanceMin);
            Assert.Equal(5f, second.FollowDistanceMax);
        }

        [Fact]
        public void ComposedFollowDistanceWithoutPositiveWidthIsDiagnosedOnceAndTheOriginalsAreKept()
        {
            Fixture f = CreateFixture();
            FakePR101Guardian guardian = f.Runtime.InstallPR101Guardian(f.Target);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(actionCooldown: 1.5f, followDistanceMax: 1f)).Published);

            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.All));

            Assert.Equal(1.5f, guardian.ActionCooldown);
            Assert.Equal(2f, guardian.FollowDistanceMin);
            Assert.Equal(5f, guardian.FollowDistanceMax);
            Assert.Equal(
                PR101GuardianFields.ActionCooldown,
                Assert.Single(f.Runtime.PR101WriteMasks));
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains(Pr101, diagnostic);
            Assert.Contains(GuardianState, diagnostic);
            Assert.Contains("`2` and `1`", diagnostic);
            Assert.Contains("smaller than", diagnostic);
            Assert.Contains("original follow-distance inputs are kept", diagnostic);

            // Per-frame follow-state reads keep the same answer without repeating the diagnostic.
            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.FollowDistance));
            Assert.Single(f.Runtime.PR101WriteMasks);
            Assert.Single(f.Runtime.Diagnostics);
            Assert.Equal(2f, guardian.FollowDistanceMin);
            Assert.Equal(5f, guardian.FollowDistanceMax);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(0.7f, guardian.ActionCooldown);
            Assert.Equal(2f, guardian.FollowDistanceMin);
            Assert.Equal(5f, guardian.FollowDistanceMax);
            Assert.Equal(
                PR101GuardianFields.ActionCooldown,
                Assert.Single(f.Runtime.PR101RestoreMasks));

            // A minimum-only override that collides with the native maximum writes nothing.
            Fixture minCollision = CreateFixture();
            FakePR101Guardian second = minCollision.Runtime.InstallPR101Guardian(minCollision.Target);
            Assert.True(minCollision.Port.Acquire(
                minCollision.Owner,
                minCollision.Target,
                Pr101,
                Tuning(followDistanceMin: 8f)).Published);
            Assert.True(minCollision.Port.SynchronizePR101Guardian(second, PR101GuardianFields.All));
            Assert.Equal(2f, second.FollowDistanceMin);
            Assert.Equal(5f, second.FollowDistanceMax);
            Assert.Empty(minCollision.Runtime.PR101WriteMasks);
            Assert.Single(minCollision.Runtime.Diagnostics);
            Assert.True(minCollision.Port.Release(minCollision.Owner).Restored);
            Assert.Empty(minCollision.Runtime.PR101RestoreMasks);
        }

        [Fact]
        public void AcquirePublishesWithoutImmediateWriteAndSpawnCapturesNativeValuesBeforeApplying()
        {
            Fixture f = CreateFixture();
            FakePR101Guardian guardian = f.Runtime.InstallPR101Guardian(f.Target);

            PrayerRuntimeApplyResult acquired = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(300f, 1.5f, 4f, 3f, 7f));

            Assert.True(acquired.Published);
            Assert.NotNull(f.Port.PR101GuardianOverride);
            Assert.Equal(300f, f.Port.PR101GuardianOverride!.BaseStrength);
            Assert.Equal(1.5f, f.Port.PR101GuardianOverride!.ActionCooldown);
            Assert.Equal(4f, f.Port.PR101GuardianOverride!.AttackDistance);
            Assert.Equal(3f, f.Port.PR101GuardianOverride!.FollowDistanceMin);
            Assert.Equal(7f, f.Port.PR101GuardianOverride!.FollowDistanceMax);
            Assert.Equal(0, f.Port.PR101GuardianOwnerCount);
            Assert.Empty(f.Runtime.RouteCalls);

            bool handled = f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.All);

            Assert.True(handled);
            Assert.Equal(300f, guardian.BaseStrength);
            Assert.Equal(1.5f, guardian.ActionCooldown);
            Assert.Equal(4f, guardian.AttackDistance);
            Assert.Equal(3f, guardian.FollowDistanceMin);
            Assert.Equal(7f, guardian.FollowDistanceMax);
            Assert.Equal(1, f.Runtime.PR101ReadCount);
            Assert.Equal(PR101GuardianFields.All, Assert.Single(f.Runtime.PR101WriteMasks));
            Assert.Equal(1, f.Port.PR101GuardianOwnerCount);
            Assert.Equal(2, f.Runtime.RouteCalls.Count);
            Assert.StartsWith("read-pr101:180:", f.Runtime.RouteCalls[0]);
            Assert.Equal("write-pr101:All:300:1.5:4:3:7", f.Runtime.RouteCalls[1]);

            // The captured instance is already at the published values: another native hook is
            // a no-op without a new host read or write.
            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.All));
            Assert.Equal(1, f.Runtime.PR101ReadCount);
            Assert.Single(f.Runtime.PR101WriteMasks);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void EachGuardianInputIsAppliedOnlyAtItsNextNativeReadPoint()
        {
            Fixture f = CreateFixture();
            FakePR101Guardian guardian = f.Runtime.InstallPR101Guardian(f.Target);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(300f, 1.5f, 4f, 3f, 7f)).Published);

            // GuardianPrayerBehaviour.Update reads ActionCooldown.
            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.ActionCooldown));
            Assert.Equal(1.5f, guardian.ActionCooldown);
            Assert.Equal(180f, guardian.BaseStrength);
            Assert.Equal(2f, guardian.AttackDistance);
            Assert.Equal(2f, guardian.FollowDistanceMin);
            Assert.Equal(5f, guardian.FollowDistanceMax);
            Assert.Equal(PR101GuardianFields.ActionCooldown, f.Runtime.PR101WriteMasks[0]);

            // GuardianPrayerFollowState.LateUpdate reads both follow-distance bounds.
            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.FollowDistance));
            Assert.Equal(3f, guardian.FollowDistanceMin);
            Assert.Equal(7f, guardian.FollowDistanceMax);
            Assert.Equal(180f, guardian.BaseStrength);
            Assert.Equal(2f, guardian.AttackDistance);
            Assert.Equal(PR101GuardianFields.FollowDistance, f.Runtime.PR101WriteMasks[1]);

            // GuardianPrayerAttackState.OnStateEnter reads AttackDistance.
            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.AttackDistance));
            Assert.Equal(4f, guardian.AttackDistance);
            Assert.Equal(180f, guardian.BaseStrength);
            Assert.Equal(PR101GuardianFields.AttackDistance, f.Runtime.PR101WriteMasks[2]);

            // GuardianPrayerAttack.OnStart reads base strength as CreateHit builds the hit.
            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.BaseStrength));
            Assert.Equal(300f, guardian.BaseStrength);
            Assert.Equal(PR101GuardianFields.BaseStrength, f.Runtime.PR101WriteMasks[3]);

            Assert.Equal(1, f.Runtime.PR101ReadCount);
            Assert.Equal(4, f.Runtime.PR101WriteMasks.Count);
            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.ActionCooldown));
            Assert.Equal(1, f.Runtime.PR101ReadCount);
            Assert.Equal(4, f.Runtime.PR101WriteMasks.Count);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void NativeGuardianHitUsesRawGuardianBaseStrengthAndSharedPenitentDamageMultiplier()
        {
            Fixture f = CreateFixture();
            FakePR101Guardian guardian = f.Runtime.InstallPR101Guardian(f.Target);

            // Native CreateHit: DamageAmount = EntityOwner.Stats.Strength.Final *
            // Core.Logic.Penitent.Stats.DamageMultiplier.Final. The guardian has no strength
            // bonuses in the fake, so its raw base strength is its Final strength.
            float nativeHit = guardian.EmitNativeAttack(FakePrayerRuntimeHost.SharedPenitentDamageMultiplier);
            Assert.Equal(270f, nativeHit);
            Assert.Equal(1, guardian.AttacksEmitted);

            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(baseStrength: 300f)).Published);
            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.BaseStrength));

            // The next native hit creation reads the tuned raw guardian strength and the same
            // shared Penitent DamageMultiplier.Final.
            float tunedHit = guardian.EmitNativeAttack(FakePrayerRuntimeHost.SharedPenitentDamageMultiplier);
            Assert.Equal(450f, tunedHit);
            Assert.Equal(2, guardian.AttacksEmitted);

            // A native change of the shared multiplier still scales the guardian hit: it stays
            // native-owned and is never written or bypassed by the tuning.
            float sharedBuffHit = guardian.EmitNativeAttack(2f);
            Assert.Equal(600f, sharedBuffHit);
            Assert.Equal(3, guardian.AttacksEmitted);

            // The already-emitted hit value is not rewritten by the later input change.
            Assert.Equal(600f, guardian.LastHitDamage);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(180f, guardian.BaseStrength);
            Assert.Equal(270f, guardian.EmitNativeAttack(1.5f));
        }

        [Fact]
        public void CooldownAttackDistanceAndFollowInputsDriveNativeTimingAndMovementWithoutNewAttacks()
        {
            Fixture f = CreateFixture();
            FakePR101Guardian guardian = f.Runtime.InstallPR101Guardian(f.Target);

            // Native behaviour before any override: ActionCooldown 0.7, AttackDistance 2,
            // FollowDistance (2, 5).
            Assert.False(guardian.CanConsumeActionCooldown(0.6f));
            Assert.True(guardian.CanConsumeActionCooldown(0.7f));
            Assert.Equal(2f, guardian.GetActionDisplacement(6f));
            Assert.Equal(0.5f, guardian.GetFollowSpeedFactor(3.5f));

            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(300f, 1.5f, 4f, 3f, 7f)).Published);
            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.All));

            // ActionCooldown gates the native ConsumeActionCooldown check in Update.
            Assert.False(guardian.CanConsumeActionCooldown(0.7f));
            Assert.False(guardian.CanConsumeActionCooldown(1.49f));
            Assert.True(guardian.CanConsumeActionCooldown(1.5f));

            // AttackDistance drives the native attack-state displacement and keeps the native
            // max-displacement clamp.
            Assert.Equal(4f, guardian.GetActionDisplacement(6f));
            Assert.Equal(3f, guardian.GetActionDisplacement(3f));

            // FollowDistance bounds drive the native follow-speed factor.
            Assert.Equal(0.125f, guardian.GetFollowSpeedFactor(3.5f));
            Assert.Equal(0.5f, guardian.GetFollowSpeedFactor(5f));
            Assert.Equal(1f, guardian.GetFollowSpeedFactor(8f));

            // Tuning writes only the captured inputs: no attack, target or projectile is added or
            // emitted by the port or the hooks.
            Assert.Equal(0, guardian.AttacksEmitted);
            Assert.Equal(1, f.Runtime.PR101ReadCount);
            Assert.Single(f.Runtime.PR101WriteMasks);
            Assert.All(f.Runtime.RouteCalls, call => Assert.True(
                call.StartsWith("read-pr101:", StringComparison.Ordinal)
                || call.StartsWith("write-pr101:", StringComparison.Ordinal)));

            // A hit is emitted only when the native attack path actually runs.
            Assert.Equal(450f, guardian.EmitNativeAttack(FakePrayerRuntimeHost.SharedPenitentDamageMultiplier));
            Assert.Equal(1, guardian.AttacksEmitted);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(180f, guardian.BaseStrength);
            Assert.Equal(0.7f, guardian.ActionCooldown);
            Assert.Equal(2f, guardian.AttackDistance);
            Assert.Equal(2f, guardian.FollowDistanceMin);
            Assert.Equal(5f, guardian.FollowDistanceMax);
            Assert.Equal(PR101GuardianFields.All, Assert.Single(f.Runtime.PR101RestoreMasks));
            Assert.False(guardian.CanConsumeActionCooldown(0.6f));
            Assert.Equal(2f, guardian.GetActionDisplacement(6f));
            Assert.Equal(0.5f, guardian.GetFollowSpeedFactor(3.5f));
            Assert.Equal(1, guardian.AttacksEmitted);
        }

        [Fact]
        public void ExplicitZerosAreAppliedAsOverridesAndRestored()
        {
            Fixture f = CreateFixture();
            FakePR101Guardian guardian = f.Runtime.InstallPR101Guardian(f.Target);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(0f, 0f, 0f, 0f, 6f)).Published);

            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.All));

            Assert.Equal(0f, guardian.BaseStrength);
            Assert.Equal(0f, guardian.ActionCooldown);
            Assert.Equal(0f, guardian.AttackDistance);
            Assert.Equal(0f, guardian.FollowDistanceMin);
            Assert.Equal(6f, guardian.FollowDistanceMax);
            Assert.Equal(PR101GuardianFields.All, Assert.Single(f.Runtime.PR101WriteMasks));
            Assert.Equal(0f, guardian.EmitNativeAttack(FakePrayerRuntimeHost.SharedPenitentDamageMultiplier));
            Assert.True(guardian.CanConsumeActionCooldown(0f));
            Assert.Equal(0f, guardian.GetActionDisplacement(6f));
            Assert.Equal(0.5f, guardian.GetFollowSpeedFactor(3f));

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(180f, guardian.BaseStrength);
            Assert.Equal(0.7f, guardian.ActionCooldown);
            Assert.Equal(2f, guardian.AttackDistance);
            Assert.Equal(2f, guardian.FollowDistanceMin);
            Assert.Equal(5f, guardian.FollowDistanceMax);
            Assert.Equal(PR101GuardianFields.All, Assert.Single(f.Runtime.PR101RestoreMasks));
            Assert.Equal(270f, guardian.EmitNativeAttack(1.5f));
        }

        [Fact]
        public void MultipleGeneratedInstancesAreCapturedAndRestoredIndependentlyByIdentity()
        {
            Fixture f = CreateFixture();
            FakePR101Guardian first = f.Runtime.InstallPR101Guardian(f.Target);
            FakePR101Guardian second = f.Runtime.InstallPR101Guardian(
                f.Target,
                baseStrength: 240f,
                actionCooldown: 0.5f,
                attackDistance: 3f,
                followDistanceMin: 4f,
                followDistanceMax: 8f);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(300f, 1.25f, 4.5f, 3f, 7f)).Published);

            Assert.True(f.Port.SynchronizePR101Guardian(first, PR101GuardianFields.All));
            Assert.True(f.Port.SynchronizePR101Guardian(second, PR101GuardianFields.All));

            Assert.Equal(300f, first.BaseStrength);
            Assert.Equal(300f, second.BaseStrength);
            Assert.Equal(1.25f, first.ActionCooldown);
            Assert.Equal(1.25f, second.ActionCooldown);
            Assert.Equal(4.5f, first.AttackDistance);
            Assert.Equal(4.5f, second.AttackDistance);
            Assert.Equal(3f, first.FollowDistanceMin);
            Assert.Equal(3f, second.FollowDistanceMin);
            Assert.Equal(7f, first.FollowDistanceMax);
            Assert.Equal(7f, second.FollowDistanceMax);
            Assert.Equal(2, f.Runtime.PR101ReadCount);
            Assert.Equal(2, f.Port.PR101GuardianOwnerCount);
            Assert.Equal(2, f.Runtime.PR101WriteMasks.Count);

            // The same references are already captured and applied: another hook is a no-op.
            Assert.True(f.Port.SynchronizePR101Guardian(first, PR101GuardianFields.All));
            Assert.Equal(2, f.Runtime.PR101ReadCount);
            Assert.Equal(2, f.Runtime.PR101WriteMasks.Count);

            // An object that is not a captured live guardian is ignored without a diagnostic.
            Assert.False(f.Port.SynchronizePR101Guardian(new object(), PR101GuardianFields.All));
            Assert.Empty(f.Runtime.Diagnostics);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(180f, first.BaseStrength);
            Assert.Equal(0.7f, first.ActionCooldown);
            Assert.Equal(2f, first.AttackDistance);
            Assert.Equal(2f, first.FollowDistanceMin);
            Assert.Equal(5f, first.FollowDistanceMax);
            Assert.Equal(240f, second.BaseStrength);
            Assert.Equal(0.5f, second.ActionCooldown);
            Assert.Equal(3f, second.AttackDistance);
            Assert.Equal(4f, second.FollowDistanceMin);
            Assert.Equal(8f, second.FollowDistanceMax);
            Assert.Equal(2, f.Runtime.PR101RestoreMasks.Count);
            Assert.Equal(0, f.Port.PR101GuardianOwnerCount);
            Assert.Null(f.Port.PR101GuardianOverride);
        }

        [Fact]
        public void PartialOverrideLeavesOmittedInputsNativeAndRestoresOnlyDirtyInputs()
        {
            Fixture f = CreateFixture();
            FakePR101Guardian guardian = f.Runtime.InstallPR101Guardian(f.Target);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(actionCooldown: 1.25f, followDistanceMax: 7f)).Published);

            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.All));

            Assert.Equal(180f, guardian.BaseStrength);
            Assert.Equal(1.25f, guardian.ActionCooldown);
            Assert.Equal(2f, guardian.AttackDistance);
            Assert.Equal(2f, guardian.FollowDistanceMin);
            Assert.Equal(7f, guardian.FollowDistanceMax);
            PR101GuardianFields expected =
                PR101GuardianFields.ActionCooldown | PR101GuardianFields.FollowDistanceMax;
            Assert.Equal(expected, Assert.Single(f.Runtime.PR101WriteMasks));

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(180f, guardian.BaseStrength);
            Assert.Equal(0.7f, guardian.ActionCooldown);
            Assert.Equal(2f, guardian.AttackDistance);
            Assert.Equal(2f, guardian.FollowDistanceMin);
            Assert.Equal(5f, guardian.FollowDistanceMax);
            Assert.Equal(expected, Assert.Single(f.Runtime.PR101RestoreMasks));
        }

        [Fact]
        public void SuppliedValueEqualToTheCapturedOriginalIsNotWrittenOrRestored()
        {
            Fixture f = CreateFixture();
            FakePR101Guardian guardian = f.Runtime.InstallPR101Guardian(f.Target);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(baseStrength: 180f, actionCooldown: 0.7f)).Published);

            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.All));
            Assert.Equal(180f, guardian.BaseStrength);
            Assert.Equal(0.7f, guardian.ActionCooldown);
            Assert.Empty(f.Runtime.PR101WriteMasks);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(180f, guardian.BaseStrength);
            Assert.Equal(0.7f, guardian.ActionCooldown);
            Assert.Empty(f.Runtime.PR101RestoreMasks);
            Assert.Equal(0, f.Port.PendingRestorationCount);
        }

        [Fact]
        public void UnpatchedOtherPrayerAndForeignGuardianHooksRemainNative()
        {
            Fixture noBinding = CreateFixture();
            FakePR101Guardian unpatched = noBinding.Runtime.InstallPR101Guardian(noBinding.Target);

            Assert.False(noBinding.Port.SynchronizePR101Guardian(unpatched, PR101GuardianFields.All));
            Assert.Equal(180f, unpatched.BaseStrength);
            Assert.Equal(0.7f, unpatched.ActionCooldown);
            Assert.Equal(2f, unpatched.AttackDistance);
            Assert.Equal(2f, unpatched.FollowDistanceMin);
            Assert.Equal(5f, unpatched.FollowDistanceMax);
            Assert.Equal(0, noBinding.Runtime.PR101ReadCount);
            Assert.Empty(noBinding.Runtime.PR101WriteMasks);
            Assert.Empty(noBinding.Runtime.Diagnostics);

            // A guardian owned by another Prayer or another PR101 instance is ignored and never
            // written, with no diagnostic and no host read.
            Fixture f = CreateFixture();
            Assert.True(f.Port.Acquire(f.Owner, f.Target, Pr101, Tuning(300f, 1.5f, 4f, 3f, 7f)).Published);
            var otherPrayerTarget = new FakeItemTarget("PR08", true);
            FakePR101Guardian foreignPrayerGuardian =
                f.Runtime.InstallPR101Guardian(otherPrayerTarget, baseStrength: 50f);
            var otherInstanceTarget = new FakeItemTarget(Pr101, true);
            FakePR101Guardian foreignInstanceGuardian =
                f.Runtime.InstallPR101Guardian(otherInstanceTarget, baseStrength: 60f);

            Assert.False(f.Port.SynchronizePR101Guardian(foreignPrayerGuardian, PR101GuardianFields.All));
            Assert.False(f.Port.SynchronizePR101Guardian(foreignInstanceGuardian, PR101GuardianFields.All));
            Assert.Equal(50f, foreignPrayerGuardian.BaseStrength);
            Assert.Equal(60f, foreignInstanceGuardian.BaseStrength);
            Assert.Equal(0, f.Runtime.PR101ReadCount);
            Assert.Empty(f.Runtime.PR101WriteMasks);
            Assert.Empty(f.Runtime.Diagnostics);

            FakePR101Guardian owned = f.Runtime.InstallPR101Guardian(f.Target);
            Assert.True(f.Port.SynchronizePR101Guardian(owned, PR101GuardianFields.All));
            Assert.Equal(300f, owned.BaseStrength);
            Assert.Equal(50f, foreignPrayerGuardian.BaseStrength);
            Assert.Equal(60f, foreignInstanceGuardian.BaseStrength);
            Assert.Equal(1, f.Runtime.PR101ReadCount);

            // The PR08 generated-owner binding and ledger are untouched by the PR101 binding.
            FakePR08ShieldSystem shield = f.Runtime.InstallPR08ShieldSystem();
            Assert.False(f.Port.SynchronizePR08ShieldSystem(shield, PR08ShieldSystemFields.All));
            Assert.Equal(2f, shield.Radius);
            Assert.Equal(0, f.Runtime.PR08ReadCount);
            Assert.Empty(f.Runtime.PR08WriteMasks);

            // Conversely a PR08-only publication leaves PR101 guardian hooks native.
            Fixture pr08Only = CreateFixture(nativeId: "PR08");
            Assert.True(pr08Only.Port.Acquire(
                pr08Only.Owner,
                pr08Only.Target,
                "PR08",
                new PrayerRuntimeTuning
                {
                    pr08 = new PR08PrayerRuntimeTuning { radius = 5f },
                }).Published);
            FakePR101Guardian bystander = pr08Only.Runtime.InstallPR101Guardian(pr08Only.Target);
            Assert.False(pr08Only.Port.SynchronizePR101Guardian(bystander, PR101GuardianFields.All));
            Assert.Equal(180f, bystander.BaseStrength);
            Assert.Equal(0, pr08Only.Runtime.PR101ReadCount);
            Assert.Empty(pr08Only.Runtime.PR101WriteMasks);
        }

        [Fact]
        public void RepeatedAcquireIsIdempotentUpdatesWaitForNextReadAndRevertStopsInjection()
        {
            Fixture f = CreateFixture();
            FakePR101Guardian guardian = f.Runtime.InstallPR101Guardian(f.Target);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(300f, 1.5f, 4f, 3f, 7f)).Published);
            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.All));
            Assert.Equal(300f, guardian.BaseStrength);
            Assert.Equal(1, f.Runtime.PR101WriteMasks.Count);

            PrayerRuntimeApplyResult repeated = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(300f, 1.5f, 4f, 3f, 7f));
            Assert.True(repeated.AlreadyApplied);
            Assert.Equal(1, f.Runtime.PR101WriteMasks.Count);
            Assert.Equal(1, f.Runtime.PR101ReadCount);

            // A later update for the same owner and target publishes without an eager write.
            PrayerRuntimeApplyResult updated = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(420f, 1.5f, 4f, 3f, 7f));
            Assert.True(updated.Published);
            Assert.False(updated.AlreadyApplied);
            Assert.Equal(300f, guardian.BaseStrength);
            Assert.Equal(1, f.Runtime.PR101WriteMasks.Count);
            Assert.Equal(1, f.Runtime.PR101ReadCount);

            // An unchanged input is not rewritten at its read point.
            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.ActionCooldown));
            Assert.Equal(1, f.Runtime.PR101WriteMasks.Count);
            Assert.Equal(300f, guardian.BaseStrength);

            // The next native attack start reads the changed base strength.
            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.BaseStrength));
            Assert.Equal(420f, guardian.BaseStrength);
            Assert.Equal(PR101GuardianFields.BaseStrength, f.Runtime.PR101WriteMasks[1]);
            Assert.Equal(2, f.Runtime.PR101WriteMasks.Count);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.HadBinding);
            Assert.True(released.Restored);
            Assert.Equal(180f, guardian.BaseStrength);
            Assert.Equal(0.7f, guardian.ActionCooldown);
            Assert.Equal(2f, guardian.AttackDistance);
            Assert.Equal(2f, guardian.FollowDistanceMin);
            Assert.Equal(5f, guardian.FollowDistanceMax);
            Assert.Equal(PR101GuardianFields.All, Assert.Single(f.Runtime.PR101RestoreMasks));
            int restoreCount = f.Runtime.PR101RestoreMasks.Count;
            int writeCount = f.Runtime.PR101WriteMasks.Count;

            PrayerRuntimeReleaseResult releasedAgain = f.Port.Release(f.Owner);
            Assert.False(releasedAgain.HadBinding);
            Assert.True(releasedAgain.Restored);
            Assert.Equal(restoreCount, f.Runtime.PR101RestoreMasks.Count);

            // Revert removed the publication: future native hooks are behavior-neutral.
            Assert.False(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.All));
            Assert.Equal(writeCount, f.Runtime.PR101WriteMasks.Count);
            Assert.Equal(180f, guardian.BaseStrength);
            Assert.Null(f.Port.PR101GuardianOverride);

            PrayerRuntimeApplyResult reapplied = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(200f, 0.5f, 1f, 1f, 3f));
            Assert.True(reapplied.Published);
            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.All));
            Assert.Equal(200f, guardian.BaseStrength);
            Assert.Equal(0.5f, guardian.ActionCooldown);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(180f, guardian.BaseStrength);
            Assert.Equal(0.7f, guardian.ActionCooldown);
            Assert.Equal(2f, guardian.AttackDistance);
            Assert.Equal(2f, guardian.FollowDistanceMin);
            Assert.Equal(5f, guardian.FollowDistanceMax);
        }

        [Fact]
        public void ConflictingOwnerCannotReplaceThePublishedPR101Override()
        {
            Fixture f = CreateFixture();
            FakePR101Guardian guardian = f.Runtime.InstallPR101Guardian(f.Target);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(300f, 1.5f, 4f, 3f, 7f)).Published);
            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.All));

            object otherOwner = new object();
            PrayerRuntimeApplyResult conflict = f.Port.Acquire(
                otherOwner,
                f.Target,
                Pr101,
                Tuning(600f, 3f, 8f, 6f, 9f));

            Assert.True(conflict.Rejected);
            Assert.Equal(300f, f.Port.PR101GuardianOverride!.BaseStrength);
            Assert.Equal(1.5f, f.Port.PR101GuardianOverride!.ActionCooldown);
            Assert.Equal(300f, guardian.BaseStrength);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains(Pr101, diagnostic);
            Assert.Contains(GuardianState, diagnostic);
            Assert.Contains("already owned by another active patch", diagnostic);
            Assert.Contains("existing override stays published", diagnostic);

            Assert.False(f.Port.Release(otherOwner).HadBinding);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(180f, guardian.BaseStrength);
        }

        [Fact]
        public void DestroyedGeneratedGuardianIsDiagnosedAndReleaseReportsPendingWhileLiveOwnerIsRestored()
        {
            Fixture f = CreateFixture();
            FakePR101Guardian live = f.Runtime.InstallPR101Guardian(f.Target);
            FakePR101Guardian lost = f.Runtime.InstallPR101Guardian(
                f.Target,
                baseStrength: 100f,
                actionCooldown: 0.5f,
                attackDistance: 1f,
                followDistanceMin: 1f,
                followDistanceMax: 3f);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(300f, 1.5f, 4f, 3f, 7f)).Published);
            Assert.True(f.Port.SynchronizePR101Guardian(live, PR101GuardianFields.All));
            Assert.True(f.Port.SynchronizePR101Guardian(lost, PR101GuardianFields.All));
            f.Runtime.DestroyPR101Guardian(lost);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.HadBinding);
            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.NotNull(released.Diagnostic);
            Assert.Contains(Pr101, released.Diagnostic);
            Assert.Contains(GuardianState, released.Diagnostic);
            Assert.Contains("one generated guardian owner", released.Diagnostic);
            Assert.Contains("destroyed, replaced, or unreachable", released.Diagnostic);
            Assert.Contains("runtime result is pending", released.Diagnostic);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.Equal(180f, live.BaseStrength);
            Assert.Equal(0.7f, live.ActionCooldown);
            Assert.Equal(2f, live.AttackDistance);
            Assert.Equal(2f, live.FollowDistanceMin);
            Assert.Equal(5f, live.FollowDistanceMax);
            Assert.Equal(PR101GuardianFields.All, Assert.Single(f.Runtime.PR101RestoreMasks));
            Assert.Equal(0, f.Port.PR101GuardianOwnerCount);
            Assert.Null(f.Port.PR101GuardianOverride);
            Assert.Single(f.Runtime.Diagnostics);

            // Two lost owners are counted in the diagnostic and nothing is restored.
            Fixture both = CreateFixture();
            FakePR101Guardian first = both.Runtime.InstallPR101Guardian(both.Target);
            FakePR101Guardian second = both.Runtime.InstallPR101Guardian(both.Target);
            Assert.True(both.Port.Acquire(
                both.Owner,
                both.Target,
                Pr101,
                Tuning(baseStrength: 300f)).Published);
            Assert.True(both.Port.SynchronizePR101Guardian(first, PR101GuardianFields.All));
            Assert.True(both.Port.SynchronizePR101Guardian(second, PR101GuardianFields.All));
            both.Runtime.DestroyPR101Guardian(first);
            both.Runtime.DestroyPR101Guardian(second);
            PrayerRuntimeReleaseResult bothReleased = both.Port.Release(both.Owner);
            Assert.False(bothReleased.Restored);
            Assert.True(bothReleased.RuntimePending);
            Assert.Contains("2 generated guardian owners", bothReleased.Diagnostic);
            Assert.Empty(both.Runtime.PR101RestoreMasks);
            Assert.Equal(1, both.Port.PendingRestorationCount);
        }

        [Fact]
        public void OwnerNoLongerBelongingToThePublishedTargetIsDiagnosedAndNeverWritten()
        {
            Fixture f = CreateFixture();
            FakePR101Guardian guardian = f.Runtime.InstallPR101Guardian(f.Target);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(300f, 1.5f, 4f, 3f, 7f)).Published);
            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.All));
            Assert.Equal(300f, guardian.BaseStrength);

            // The captured object now belongs to another PR101 Prayer instance (for example its
            // owning effect was replaced). It is unreachable for this publication: never written
            // or guessed from shared state, removed from the ledger and diagnosed as pending.
            guardian.OwnerTarget = new FakeItemTarget(Pr101, true);
            Assert.False(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.All));

            Assert.Equal(300f, guardian.BaseStrength);
            Assert.Equal(1.5f, guardian.ActionCooldown);
            Assert.Equal(0, f.Port.PR101GuardianOwnerCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains(Pr101, diagnostic);
            Assert.Contains(GuardianState, diagnostic);
            Assert.Contains("destroyed, replaced, or unreachable", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);
            Assert.Equal(1, f.Runtime.PR101WriteMasks.Count);
            Assert.Equal(1, f.Port.PendingRestorationCount);

            // The pending record is retained after the binding is released.
            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.Restored);
            Assert.Empty(f.Runtime.PR101RestoreMasks);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.Single(f.Runtime.Diagnostics);
        }

        [Fact]
        public void RecreatedPrayerTargetRestoresLiveOwnedGuardiansThenTheNewTargetUsesItsOwnGuardians()
        {
            Fixture f = CreateFixture();
            FakePR101Guardian oldGuardian = f.Runtime.InstallPR101Guardian(f.Target);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(300f, 1.5f, 4f, 3f, 7f)).Published);
            Assert.True(f.Port.SynchronizePR101Guardian(oldGuardian, PR101GuardianFields.All));
            Assert.Equal(300f, oldGuardian.BaseStrength);

            f.Port.ForgetForRecreatedTarget(f.Owner);

            Assert.Equal(180f, oldGuardian.BaseStrength);
            Assert.Equal(0.7f, oldGuardian.ActionCooldown);
            Assert.Equal(2f, oldGuardian.AttackDistance);
            Assert.Equal(2f, oldGuardian.FollowDistanceMin);
            Assert.Equal(5f, oldGuardian.FollowDistanceMax);
            Assert.Equal(PR101GuardianFields.All, Assert.Single(f.Runtime.PR101RestoreMasks));
            Assert.Equal(0, f.Port.PR101GuardianOwnerCount);
            Assert.Null(f.Port.PR101GuardianOverride);
            Assert.Empty(f.Runtime.Diagnostics);

            var recreatedTarget = new FakeItemTarget(Pr101, true);
            FakePR101Guardian newGuardian = f.Runtime.InstallPR101Guardian(recreatedTarget);
            Assert.True(f.Port.Acquire(
                f.Owner,
                recreatedTarget,
                Pr101,
                Tuning(baseStrength: 222f)).Published);

            // The old guardian belongs to the old target and is never touched by the new binding.
            Assert.False(f.Port.SynchronizePR101Guardian(oldGuardian, PR101GuardianFields.All));
            Assert.Equal(180f, oldGuardian.BaseStrength);
            Assert.Equal(1, f.Runtime.PR101ReadCount);

            Assert.True(f.Port.SynchronizePR101Guardian(newGuardian, PR101GuardianFields.All));
            Assert.Equal(222f, newGuardian.BaseStrength);
            Assert.Equal(1, f.Port.PR101GuardianOwnerCount);
            Assert.Equal(2, f.Runtime.PR101ReadCount);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(180f, newGuardian.BaseStrength);
        }

        [Fact]
        public void ReacquireOnADestroyedTargetRestoresLiveGuardianAndReportsRuntimePending()
        {
            Fixture f = CreateFixture();
            FakePR101Guardian guardian = f.Runtime.InstallPR101Guardian(f.Target);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(300f, 1.5f, 4f, 3f, 7f)).Published);
            Assert.True(f.Port.SynchronizePR101Guardian(guardian, PR101GuardianFields.All));
            f.Target.Alive = false;

            PrayerRuntimeApplyResult reacquired = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr101,
                Tuning(300f, 1.5f, 4f, 3f, 7f));

            Assert.True(reacquired.RuntimePending);
            Assert.False(reacquired.Rejected);
            Assert.False(reacquired.Published);
            Assert.Null(f.Port.PR101GuardianOverride);
            Assert.Equal(0, f.Port.PR101GuardianOwnerCount);
            Assert.Equal(180f, guardian.BaseStrength);
            Assert.Equal(0.7f, guardian.ActionCooldown);
            Assert.Equal(2f, guardian.AttackDistance);
            Assert.Equal(2f, guardian.FollowDistanceMin);
            Assert.Equal(5f, guardian.FollowDistanceMax);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains(Pr101, diagnostic);
            Assert.Contains(GuardianState, diagnostic);
            Assert.Contains("patched Prayer target is destroyed or replaced", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);

            // A first acquire against an already dead target publishes nothing.
            Fixture dead = CreateFixture();
            dead.Target.Alive = false;
            PrayerRuntimeApplyResult rejected = dead.Port.Acquire(
                dead.Owner,
                dead.Target,
                Pr101,
                Tuning(baseStrength: 300f));
            Assert.True(rejected.Rejected);
            Assert.Null(dead.Port.PR101GuardianOverride);
            Assert.Empty(dead.Runtime.RouteCalls);
            string deadDiagnostic = Assert.Single(dead.Runtime.Diagnostics);
            Assert.Contains(Pr101, deadDiagnostic);
            Assert.Contains("Prayer target is destroyed or unreachable", deadDiagnostic);
        }

        private static Fixture CreateFixture(string nativeId = Pr101, bool isPrayer = true)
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

        private static PrayerRuntimeTuning Tuning(
            float? baseStrength = null,
            float? actionCooldown = null,
            float? attackDistance = null,
            float? followDistanceMin = null,
            float? followDistanceMax = null)
        {
            return new PrayerRuntimeTuning
            {
                pr101 = new PR101PrayerRuntimeTuning
                {
                    baseStrength = baseStrength,
                    actionCooldown = actionCooldown,
                    attackDistance = attackDistance,
                    followDistanceMin = followDistanceMin,
                    followDistanceMax = followDistanceMax,
                },
            };
        }

        private static PrayerRuntimeTuning TuningForField(string field, float value)
        {
            switch (field)
            {
                case "baseStrength":
                    return Tuning(baseStrength: value);
                case "actionCooldown":
                    return Tuning(actionCooldown: value);
                case "attackDistance":
                    return Tuning(attackDistance: value);
                case "followDistanceMin":
                    return Tuning(followDistanceMin: value);
                case "followDistanceMax":
                    return Tuning(followDistanceMax: value);
                default:
                    throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown PR101 field.");
            }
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
