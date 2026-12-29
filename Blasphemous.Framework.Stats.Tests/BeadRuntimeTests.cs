using Blasphemous.Framework.Stats.StatsPatching.Beads;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Beads;
using Framework.Inventory;
using Gameplay.GameControllers.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Exercises the real normalization, admission, ownership, and lifecycle implementation against
    /// a mechanical world. No Unity object, scene, or timing service is involved.
    /// </summary>
    public sealed class BeadRuntimeTests
    {
        private const string Decl = "patch:0/item:0";

        [Fact]
        public void NormalizesExistingStatShapeAndPreservesPresenceSeparatelyFromEffectiveDefaults()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            world.AddBead("RB07", "instance-2");
            var runtime = new BeadRuntime(world);
            var minimal = new ObjectEffect_StatValues { statType = EntityStats.StatsTypes.Strength };
            var explicitZero = new ObjectEffect_StatValues
            {
                statType = EntityStats.StatsTypes.Defense,
                value = 0f,
                multiplier = 1f,
                effectMode = ObjectEffect_Stat.EffectMode.Bonus,
                valueType = ObjectEffect_Stat.ValueType.Value,
                statValueType = EntityStats.StatsTypes.AttackSpeed,
                useHitAsBaseValue = false,
                effectType = ObjectEffect.EffectType.OnEquip
            };

            runtime.Reconcile(new[]
            {
                Declaration("first", "RB06", true, minimal),
                Declaration("second", "RB07", true, explicitZero)
            });

            BeadRuntimeObservation snapshot = runtime.Observation;
            BeadDeclarationObservation first = snapshot.Declarations.Single(x => x.DeclarationId == "first");
            BeadDeclarationObservation second = snapshot.Declarations.Single(x => x.DeclarationId == "second");
            Assert.Equal(BeadLifecycleState.Effective, first.State);
            Assert.Equal(BeadLifecycleState.Effective, second.State);
            Assert.False(first.Rules[0].ValueSpecified);
            Assert.True(second.Rules[0].ValueSpecified);
            Assert.Equal(0f, first.Rules[0].Value);
            Assert.Equal(0f, second.Rules[0].Value);
            Assert.False(first.Rules[0].MultiplierSpecified);
            Assert.Equal(1f, first.Rules[0].Multiplier);
            Assert.True(second.Rules[0].MultiplierSpecified);
            Assert.True(second.Rules[0].EffectModeSpecified);
            Assert.Equal("Bonus", second.Rules[0].EffectMode);
            Assert.False(first.Rules[0].EffectModeSpecified);
            Assert.Equal("UnconditionalOnEquipStat", first.Rules[0].RuleKind);
            Assert.Equal(2, world.AttachRequests.Count);
            NormalizedBeadStatRule attachedFirst = world.AttachRequests[0].Rule;
            Assert.False(attachedFirst.ValueSpecified);
            Assert.Equal((int)EntityStats.StatsTypes.Strength, attachedFirst.EffectiveStatType);
            Assert.Equal(1f, attachedFirst.MultiplierSpecified ? attachedFirst.Multiplier : 1f);
            Assert.False(minimal.useHitAsBaseValue.HasValue);
            Assert.Null(minimal.valueType);
            Assert.NotNull(world.TokenForScope("bead:RB06"));
            Assert.NotNull(world.TokenForScope("bead:RB07"));
        }

        [Fact]
        public void CanonicalIdentityComesFromTheLiveTargetAndAliasesShareOneOwner()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1", true, " RB06 ");
            var runtime = new BeadRuntime(world);
            InventoryItemData first = StatData(" RB06 ");
            InventoryItemData second = StatData("RB06");

            runtime.Reconcile(new[]
            {
                Declaration("first", " RB06 ", true, first),
                Declaration("second", "RB06", true, second)
            });

            BeadRuntimeObservation snapshot = runtime.Observation;
            BeadDeclarationObservation winner = snapshot.Declarations.Single(x => x.DeclarationId == "first");
            BeadDeclarationObservation loser = snapshot.Declarations.Single(x => x.DeclarationId == "second");
            Assert.Equal("RB06", winner.CanonicalItemId);
            Assert.Equal("RB06", loser.CanonicalItemId);
            Assert.Equal(" RB06 ", winner.DeclaredItemId);
            Assert.Equal("RB06", loser.DeclaredItemId);
            Assert.Equal("RB06", Assert.Single(snapshot.Ownership).CanonicalItemId);
            Assert.Equal("first", snapshot.Ownership[0].OwnerDeclarationId);
            Assert.Equal(BeadLifecycleState.Effective, winner.State);
            Assert.Equal(BeadLifecycleState.Deferred, loser.State);
            Assert.Single(world.AttachRequests);
            Assert.Contains(snapshot.Diagnostics, x => x.Code == BeadIssueCodes.OwnershipConflict && x.DeclarationId == "second");
            Assert.Equal(2, snapshot.Declarations.Select(x => x.DeclarationId).Distinct().Count());
        }

        [Fact]
        public void InvalidOrNonRepresentableNumbersAndUnsupportedShapesMakeNoWorldWrite()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var runtime = new BeadRuntime(world);
            var nan = new ObjectEffect_StatValues { statType = EntityStats.StatsTypes.Strength, value = float.NaN };
            var infinity = new ObjectEffect_StatValues { statType = EntityStats.StatsTypes.Strength, value = 1f, multiplier = float.PositiveInfinity };
            var badEnum = new ObjectEffect_StatValues { statType = (EntityStats.StatsTypes)987654, value = 1f };
            var timing = new ObjectEffect_StatValues { statType = EntityStats.StatsTypes.Strength, value = 1f, effectType = ObjectEffect.EffectType.OnHitEnemy };
            var conditional = new ObjectEffect_StatValues
            {
                statType = EntityStats.StatsTypes.Strength,
                value = 1f,
                conditions = new List<ObjectEffect.Condition> { null }
            };
            var probability = new ObjectEffect_StatValues { statType = EntityStats.StatsTypes.Strength, value = 1f, percentToExecute = 50 };
            var currentSource = new ObjectEffect_StatValues
            {
                statType = EntityStats.StatsTypes.Strength,
                value = 1f,
                valueType = ObjectEffect_Stat.ValueType.BasedOnCurrentStat,
                statValueType = EntityStats.StatsTypes.Strength
            };
            var prayer = new ObjectEffect_StatValues { statType = EntityStats.StatsTypes.Strength, value = 1f, onlyWhenUsingPrayer = true };

            runtime.Reconcile(new[]
            {
                Declaration("nan", "RB06", true, nan),
                Declaration("infinity", "RB06", true, infinity),
                Declaration("bad-enum", "RB06", true, badEnum),
                Declaration("timing", "RB06", true, timing),
                Declaration("conditional", "RB06", true, conditional),
                Declaration("probability", "RB06", true, probability),
                Declaration("current-source", "RB06", true, currentSource),
                Declaration("prayer-only", "RB06", true, prayer)
            });

            BeadRuntimeObservation snapshot = runtime.Observation;
            Assert.All(snapshot.Declarations, x => Assert.Equal(BeadLifecycleState.Rejected, x.State));
            Assert.Empty(snapshot.Ownership);
            Assert.Empty(world.AttachRequests);
            Assert.Empty(world.CleanupRequests);
            Assert.Contains(snapshot.Diagnostics, x => x.Code == BeadIssueCodes.NonFiniteNumber && x.DeclarationId == "nan");
            Assert.Contains(snapshot.Diagnostics, x => x.Code == BeadIssueCodes.NonFiniteNumber && x.DeclarationId == "infinity");
            Assert.Contains(snapshot.Diagnostics, x => x.Code == BeadIssueCodes.InvalidEnum && x.DeclarationId == "bad-enum");
            Assert.Contains(snapshot.Diagnostics, x => x.Code == BeadIssueCodes.UnsupportedEffectType && x.DeclarationId == "timing");
            Assert.Contains(snapshot.Diagnostics, x => x.Code == BeadIssueCodes.UnsupportedConditions && x.DeclarationId == "conditional");
            Assert.Contains(snapshot.Diagnostics, x => x.Code == BeadIssueCodes.UnsupportedBehavior && x.DeclarationId == "probability");
            Assert.Contains(snapshot.Diagnostics, x => x.Code == BeadIssueCodes.UnsupportedValueSource && x.DeclarationId == "current-source");
            Assert.Contains(snapshot.Diagnostics, x => x.Code == BeadIssueCodes.UnsupportedBehavior && x.DeclarationId == "prayer-only");
        }

        [Fact]
        public void LegalNegativeAndOutsideInspectorFiniteValuesArePreservedWithoutBalanceClamp()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            world.AddBead("RB07", "instance-2");
            var runtime = new BeadRuntime(world);
            var negative = new ObjectEffect_StatValues
            {
                // A legal negative finite Bonus value is preserved without a balance clamp.
                statType = EntityStats.StatsTypes.Fervour,
                value = -125.25f,
                multiplier = -0.75f,
                effectMode = ObjectEffect_Stat.EffectMode.Bonus
            };
            var large = new ObjectEffect_StatValues
            {
                statType = EntityStats.StatsTypes.Strength,
                value = float.MaxValue,
                multiplier = 1000000f
            };

            runtime.Reconcile(new[]
            {
                Declaration("negative", "RB06", true, negative),
                Declaration("large", "RB07", true, large)
            });

            Assert.All(runtime.Observation.Declarations, x => Assert.Equal(BeadLifecycleState.Effective, x.State));
            NormalizedBeadStatRule negativeRule = world.AttachRequests.Single(x => x.DeclarationId == "negative").Rule;
            NormalizedBeadStatRule largeRule = world.AttachRequests.Single(x => x.DeclarationId == "large").Rule;
            Assert.Equal(-125.25f, negativeRule.Value);
            Assert.Equal(-0.75f, negativeRule.Multiplier);
            Assert.Equal(0, negativeRule.EffectMode);
            Assert.Equal(float.MaxValue, largeRule.Value);
            Assert.Equal(1000000f, largeRule.Multiplier);
            Assert.Equal(float.MaxValue, runtime.Observation.Declarations.Single(x => x.DeclarationId == "large").Rules[0].Value);
        }

        [Fact]
        public void EveryCurrentModeRuleIsRejectedBeforeAdmissionRegardlessOfNativeStatBranch()
        {
            // Current mode has branch-dependent native behavior (including non-variable no-ops and
            // a penitence-dependent flask regeneration hook). This revision owns only Bonus mode;
            // every Current declaration is refused as a unit rather than whitelisted or clamped.
            foreach (var refused in new[]
            {
                (EntityStats.StatsTypes.Life, 1f),
                (EntityStats.StatsTypes.AttackSpeed, -2.5f),
                (EntityStats.StatsTypes.Fervour, 12f),
                (EntityStats.StatsTypes.Strength, -2f),
                (EntityStats.StatsTypes.Defense, 4f),
                (EntityStats.StatsTypes.Life, 0.5f),
                (EntityStats.StatsTypes.Life, 1.0001f),
                (EntityStats.StatsTypes.Life, 1000f)
            })
            {
                var refusedWorld = new FakeBeadWorld();
                refusedWorld.AddBead("RB06", "instance-1");
                var refusedRuntime = new BeadRuntime(refusedWorld);
                ObjectEffect_StatValues values = (ObjectEffect_StatValues)StatData("RB06", refused.Item1, refused.Item2).effectAdditions[0];
                values.effectMode = ObjectEffect_Stat.EffectMode.Current;
                refusedRuntime.Reconcile(new[] { Declaration("first", "RB06", true, values) });

                BeadDeclarationObservation rejected = Assert.Single(refusedRuntime.Observation.Declarations);
                Assert.Equal(BeadLifecycleState.Rejected, rejected.State);
                Assert.Empty(rejected.Rules);
                Assert.Empty(rejected.OwnedScopes);
                Assert.Contains(refusedRuntime.Observation.Diagnostics,
                    x => x.Code == BeadIssueCodes.UnsupportedBehavior && x.Phase == "normalization");
                Assert.Empty(refusedWorld.AttachRequests);
                Assert.Empty(refusedRuntime.Observation.Ownership);
            }
        }

        [Fact]
        public void CheckedIntegerConversionRejectsOutOfRangeValuesAndAcceptsBoundaries()
        {
            int result;
            Assert.False(BeadAuthoringNormalizer.TryCheckedInt32((long)int.MaxValue + 1L, out result));
            Assert.False(BeadAuthoringNormalizer.TryCheckedInt32((long)int.MinValue - 1L, out result));
            Assert.False(BeadAuthoringNormalizer.TryCheckedInt32(1e30d, out result));
            Assert.False(BeadAuthoringNormalizer.TryCheckedInt32(double.NaN, out result));
            // Fractional reals are not silently truncated by checked integer normalization.
            Assert.False(BeadAuthoringNormalizer.TryCheckedInt32(1.5d, out result));
            Assert.False(BeadAuthoringNormalizer.TryCheckedInt32(-2147483648.5d, out result));
            Assert.True(BeadAuthoringNormalizer.TryCheckedInt32(42d, out result));
            Assert.Equal(42, result);
            Assert.True(BeadAuthoringNormalizer.TryCheckedInt32(int.MaxValue, out result));
            Assert.Equal(int.MaxValue, result);
            Assert.True(BeadAuthoringNormalizer.TryCheckedInt32(int.MinValue, out result));
            Assert.Equal(int.MinValue, result);
            Assert.True(BeadEnum.TryParseName(EntityStats.StatsTypes.Strength, out int strength, out string name));
            Assert.Equal((int)EntityStats.StatsTypes.Strength, strength);
            Assert.Equal("Strength", name);
            Assert.False(BeadEnum.TryParseName((EntityStats.StatsTypes)int.MaxValue, out strength, out name));
        }

        [Fact]
        public void NonFiniteTimingNumbersAreReportedAsNonFiniteAndWriteNothing()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var runtime = new BeadRuntime(world);
            runtime.Reconcile(new[]
            {
                // Neutral timing still has to be a real finite number when it is explicitly present.
                Declaration("nan-time", "RB06", true, new ObjectEffect_StatValues
                {
                    effectTime = float.NaN
                }),
                Declaration("infinite-ping", "RB06", true, new ObjectEffect_StatValues
                {
                    pingTime = float.PositiveInfinity
                })
            });

            Assert.All(runtime.Observation.Declarations, x => Assert.Equal(BeadLifecycleState.Rejected, x.State));
            Assert.Equal(2, runtime.Observation.Diagnostics.Count(x => x.Code == BeadIssueCodes.NonFiniteNumber));
            Assert.Empty(world.AttachRequests);
            Assert.Empty(runtime.Observation.Ownership);
        }

        [Fact]
        public void ATransientNonBeadObservationDoesNotStickToALaterUnavailableTarget()
        {
            var world = new FakeBeadWorld();
            world.AddNonBead("RB98");
            var runtime = new BeadRuntime(world);
            BeadDeclarationInput declaration = Declaration("changing", "RB98", true, StatData("RB98"));

            runtime.Reconcile(new[] { declaration });
            Assert.Contains(runtime.Observation.Diagnostics, x => x.Code == BeadIssueCodes.TargetNotBead && x.DeclarationId == "changing");

            world.RemoveTarget("RB98");
            runtime.Reconcile(new[] { declaration });

            Assert.Equal(BeadLifecycleState.Unavailable, runtime.Observation.Declarations.Single().State);
            Assert.Contains(runtime.Observation.Diagnostics, x => x.Code == BeadIssueCodes.TargetUnavailable && x.DeclarationId == "changing");
            Assert.Equal(1, runtime.Observation.Diagnostics.Count(x => x.Code == BeadIssueCodes.TargetNotBead && x.DeclarationId == "changing"));
            Assert.Empty(world.AttachRequests);
        }

        [Fact]
        public void OneInvalidRuleRejectsTheWholeDeclarationBeforeAnyAdmission()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var runtime = new BeadRuntime(world);
            var effect = new InventoryItemData("RB06");
            effect.effectAdditions.Add(new ObjectEffect_StatValues { statType = EntityStats.StatsTypes.Strength, value = 3f });
            effect.effectAdditions.Add(new ObjectEffect_StatValues { statType = EntityStats.StatsTypes.Defense, value = float.NaN });

            runtime.Reconcile(new[] { Declaration("mixed", "RB06", true, effect) });

            BeadDeclarationObservation rejected = Assert.Single(runtime.Observation.Declarations);
            Assert.Equal(BeadLifecycleState.Rejected, rejected.State);
            // The valid first rule is not exposed as an accepted prefix of the rejected declaration.
            Assert.Empty(rejected.Rules);
            Assert.Empty(runtime.Observation.Ownership);
            Assert.Empty(world.AttachRequests);
            Assert.Empty(world.CleanupRequests);
            Assert.Contains(runtime.Observation.Diagnostics, x => x.Code == BeadIssueCodes.NonFiniteNumber);
        }

        [Fact]
        public void WorldExceptionsAreContainedWithoutInventingAttachmentsOrCleanupCompletion()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var runtime = new BeadRuntime(world);
            BeadDeclarationInput active = Declaration("first", "RB06", true, StatData("RB06"));
            BeadDeclarationInput inactive = Declaration("first", "RB06", false, StatData("RB06"));
            world.AttachScripts.Enqueue(_ => throw new InvalidOperationException("attach exploded"));

            runtime.Reconcile(new[] { active });

            BeadDeclarationObservation failed = Assert.Single(runtime.Observation.Declarations);
            Assert.Equal(BeadLifecycleState.OwnedNotAttached, failed.State);
            Assert.Empty(failed.Attachments);
            Assert.Equal("first", Assert.Single(runtime.Observation.Ownership).OwnerDeclarationId);
            Assert.Contains(runtime.Observation.Diagnostics,
                x => x.Code == BeadIssueCodes.WorldFailure && x.Phase == "attach");
            Assert.Contains(runtime.Observation.Diagnostics,
                x => x.Code == BeadIssueCodes.AttachFailed && x.Phase == "attach");
            Assert.Contains(runtime.Observation.Receipts,
                x => x.Kind == BeadReceiptKind.AttachFailed && x.Phase == "attach");
            Assert.DoesNotContain(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.AttachEffective);

            // A later reconciliation may retry after a world promised that its thrown attach created
            // no resource. The successful attempt receives a fresh runtime generation.
            runtime.Reconcile(new[] { active });
            BeadDeclarationObservation attached = Assert.Single(runtime.Observation.Declarations);
            Assert.Equal(BeadLifecycleState.Effective, attached.State);
            string token = Assert.Single(attached.Attachments).Token;
            Assert.Equal(2, world.AttachRequests.Count);
            Assert.True(world.AttachRequests[1].Generation > world.AttachRequests[0].Generation);

            world.CleanupScripts.Enqueue(_ => throw new InvalidOperationException("cleanup exploded"));
            runtime.Reconcile(new[] { inactive });

            BeadDeclarationObservation cleanupFailed = Assert.Single(runtime.Observation.Declarations);
            Assert.Equal(BeadLifecycleState.CleanupFailed, cleanupFailed.State);
            Assert.Empty(cleanupFailed.OwnedScopes);
            Assert.True(world.IsContributing(token));
            Assert.Contains(runtime.Observation.Diagnostics,
                x => x.Code == BeadIssueCodes.WorldFailure && x.Phase == "cleanup");
            Assert.Contains(runtime.Observation.Diagnostics,
                x => x.Code == BeadIssueCodes.CleanupFailed && x.Phase == "cleanup");
            Assert.DoesNotContain(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.Cleaned);

            // Failed cleanup is retried through the world rather than reclassified as success. The
            // mechanical world reports Pending until its object is actually gone.
            runtime.Reconcile(new[] { inactive });
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, Assert.Single(runtime.Observation.Declarations).State);
            Assert.DoesNotContain(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.Cleaned);
            world.CompleteDestroy(token);
            runtime.Reconcile(new[] { inactive });
            Assert.Equal(BeadLifecycleState.Cleaned, Assert.Single(runtime.Observation.Declarations).State);
            Assert.Contains(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.Cleaned);
        }

        [Fact]
        public void RevocationKeepsTheLastObservedCanonicalIdentityWhileCleaning()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1", true, " RB06 ");
            var runtime = new BeadRuntime(world);
            BeadDeclarationInput active = Declaration("first", " RB06 ", true, StatData(" RB06 "));

            runtime.Reconcile(new[] { active });
            runtime.Reconcile(new[] { Declaration("first", " RB06 ", false, StatData(" RB06 ")) });

            BeadDeclarationObservation pending = Assert.Single(runtime.Observation.Declarations);
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, pending.State);
            Assert.Equal("RB06", pending.CanonicalItemId);
            Assert.Equal(" RB06 ", pending.DeclaredItemId);
            Assert.False(pending.DeclaredActive);
            Assert.Empty(pending.OwnedScopes);
            Assert.Contains(runtime.Observation.Diagnostics,
                x => x.Code == BeadIssueCodes.CleanupPending && x.CanonicalItemId == "RB06");

            world.CompleteDestroy(world.HandleFor("fake:1").Token);
            runtime.Reconcile(new[] { Declaration("first", " RB06 ", false, StatData(" RB06 ")) });

            BeadDeclarationObservation revoked = Assert.Single(runtime.Observation.Declarations);
            Assert.Equal(BeadLifecycleState.Cleaned, revoked.State);
            Assert.Equal("RB06", revoked.CanonicalItemId);
            Assert.Equal(" RB06 ", revoked.DeclaredItemId);
            Assert.False(revoked.DeclaredActive);
            Assert.Empty(revoked.OwnedScopes);
            Assert.Contains(runtime.Observation.Receipts,
                x => x.Kind == BeadReceiptKind.Cleaned && x.CanonicalItemId == "RB06");
        }

        [Fact]
        public void UnavailableAndNonBeadTargetsAreDiagnosedWithoutAnyWrite()
        {
            var world = new FakeBeadWorld();
            world.AddMissing("RB99");
            world.AddNonBead("RB98");
            var runtime = new BeadRuntime(world);

            runtime.Reconcile(new[]
            {
                Declaration("missing", "RB99", true, StatData("RB99")),
                Declaration("nonbead", "RB98", true, StatData("RB98"))
            });

            BeadRuntimeObservation snapshot = runtime.Observation;
            Assert.Equal(BeadLifecycleState.Unavailable, snapshot.Declarations.Single(x => x.DeclarationId == "missing").State);
            Assert.Equal(BeadLifecycleState.Unavailable, snapshot.Declarations.Single(x => x.DeclarationId == "nonbead").State);
            Assert.Contains(snapshot.Diagnostics, x => x.Code == BeadIssueCodes.TargetUnavailable && x.DeclarationId == "missing");
            Assert.Contains(snapshot.Diagnostics, x => x.Code == BeadIssueCodes.TargetNotBead && x.DeclarationId == "nonbead");
            Assert.Empty(world.AttachRequests);
            Assert.Empty(world.CleanupRequests);
            Assert.Empty(snapshot.Ownership);
        }

        [Fact]
        public void BeadSpecificUnsupportedFieldsAndCrossDomainShapesAreRejected()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var runtime = new BeadRuntime(world);
            var inheritance = StatData("RB06");
            inheritance.inheritenceSettings = new BaseInventoryObjectValues { carryOnStart = true };
            var prayerCost = StatData("RB06");
            prayerCost.fervourCost = 10;
            var prayerDuration = StatData("RB06");
            prayerDuration.prayerDuration = 2f;
            var deletion = StatData("RB06");
            deletion.effectDeletions.Add(new ObjectEffect_StatValues { statType = EntityStats.StatsTypes.Strength, value = 2f });
            var prayerShape = Declaration("prayer", "RB06", true, new InventoryItemData("RB06")
            {
                effectAdditions = new List<ObjectEffectValues> { new ObjectEffectValues() }
            });
            var typedBeadShape = Declaration("typed-bead", "RB06", true, new InventoryItemData("RB06")
            {
                effectAdditions = new List<ObjectEffectValues> { new CloisteredGemBeadEffectValues { baseDamage = 5f } }
            });

            runtime.Reconcile(new[]
            {
                Declaration("inheritance", "RB06", true, inheritance),
                Declaration("cost", "RB06", true, prayerCost),
                Declaration("duration", "RB06", true, prayerDuration),
                Declaration("deletion", "RB06", true, deletion),
                prayerShape,
                typedBeadShape
            });

            Assert.All(runtime.Observation.Declarations, x => Assert.Equal(BeadLifecycleState.Rejected, x.State));
            Assert.Empty(world.AttachRequests);
            Assert.Equal(4, runtime.Observation.Diagnostics.Count(x => x.Code == BeadIssueCodes.UnsupportedField));
            Assert.Equal(2, runtime.Observation.Diagnostics.Count(x => x.Code == BeadIssueCodes.UnsupportedRule));
        }

        [Fact]
        public void OneCanonicalItemOwnerCoversAllRulesAndReplacementWaitsForEveryOldCleanup()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var runtime = new BeadRuntime(world);
            InventoryItemData ownerData = StatData("RB06", EntityStats.StatsTypes.Strength, 4f);
            ownerData.effectAdditions.Add(new ObjectEffect_StatValues
            {
                statType = EntityStats.StatsTypes.Fervour,
                value = 4f,
                multiplier = 1f,
                effectMode = ObjectEffect_Stat.EffectMode.Bonus,
                valueType = ObjectEffect_Stat.ValueType.Value,
                effectType = ObjectEffect.EffectType.OnEquip
            });
            BeadDeclarationInput owner = Declaration("owner", "RB06", true, ownerData);
            InventoryItemData challengerData = StatData("RB06", EntityStats.StatsTypes.Strength, 8f);
            challengerData.effectAdditions.Add(new ObjectEffect_StatValues
            {
                statType = EntityStats.StatsTypes.Defense,
                value = 8f,
                multiplier = 1f,
                effectMode = ObjectEffect_Stat.EffectMode.Bonus,
                valueType = ObjectEffect_Stat.ValueType.Value,
                effectType = ObjectEffect.EffectType.OnEquip
            });
            BeadDeclarationInput challenger = Declaration("challenger", "RB06", true, challengerData);

            runtime.Reconcile(new[] { owner, challenger });

            Assert.Equal(BeadLifecycleState.Effective, runtime.Observation.Declarations.Single(x => x.DeclarationId == "owner").State);
            Assert.Equal(BeadLifecycleState.Deferred, runtime.Observation.Declarations.Single(x => x.DeclarationId == "challenger").State);
            Assert.Equal(2, world.AttachRequests.Count);
            Assert.All(world.AttachRequests, x => Assert.Equal("owner", x.DeclarationId));
            Assert.All(world.AttachRequests, x => Assert.Equal("bead:RB06", x.Scope));
            Assert.Equal("owner", Assert.Single(runtime.Observation.Ownership).OwnerDeclarationId);
            Assert.Equal("bead:RB06", runtime.Observation.Ownership[0].Scope);

            // Revocation removes logical ownership at once. The challenger owns the one whole-item scope
            // accounting claim, but cannot attach even its free-looking second rule until every old
            // physical contribution on this bead has confirmed cleanup.
            runtime.Reconcile(new[] { challenger });

            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, runtime.Observation.Declarations.Single(x => x.DeclarationId == "owner").State);
            BeadOwnershipObservation ownership = Assert.Single(runtime.Observation.Ownership);
            Assert.Equal("challenger", ownership.OwnerDeclarationId);
            Assert.Equal("bead:RB06", ownership.Scope);
            Assert.Equal(2, world.AttachRequests.Count);
            Assert.Equal(2, world.CleanupRequests.Count);
            Assert.Equal(BeadLifecycleState.OwnedNotAttached, runtime.Observation.Declarations.Single(x => x.DeclarationId == "challenger").State);
            Assert.Empty(runtime.Observation.Declarations.Single(x => x.DeclarationId == "challenger").Attachments);

            // One surviving old attachment still blocks every replacement rule on the item.
            world.CompleteDestroy("fake:1");
            runtime.Reconcile(new[] { challenger });
            Assert.Equal(2, world.AttachRequests.Count);
            Assert.Equal(BeadLifecycleState.OwnedNotAttached, runtime.Observation.Declarations.Single(x => x.DeclarationId == "challenger").State);

            world.CompleteDestroy("fake:2");
            runtime.Reconcile(new[] { challenger });

            Assert.Equal(BeadLifecycleState.Cleaned, runtime.Observation.Declarations.Single(x => x.DeclarationId == "owner").State);
            Assert.Equal(BeadLifecycleState.Effective, runtime.Observation.Declarations.Single(x => x.DeclarationId == "challenger").State);
            Assert.Equal(new[] { "challenger", "challenger" }, world.AttachRequests.Skip(2).Select(x => x.DeclarationId));
            Assert.All(world.AttachRequests.Skip(2), x => Assert.Equal("bead:RB06", x.Scope));
            ownership = Assert.Single(runtime.Observation.Ownership);
            Assert.Equal("challenger", ownership.OwnerDeclarationId);
        }

        [Fact]
        public void ReconcileAndReactivationAreIdempotentAndPendingCleanupIsNotCompletion()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var runtime = new BeadRuntime(world);
            BeadDeclarationInput active = Declaration("first", "RB06", true, StatData("RB06"));
            BeadDeclarationInput inactive = Declaration("first", "RB06", false, StatData("RB06"));

            runtime.Reconcile(new[] { active });
            runtime.Reconcile(new[] { active });
            runtime.Reconcile(new[] { active });

            Assert.Single(world.AttachRequests);
            BeadAttachmentObservation live = Assert.Single(Assert.Single(runtime.Observation.Declarations).Attachments);
            Assert.True(live.Generation > 0);
            Assert.True(live.Present);
            Assert.True(live.ContributionActive);
            Assert.Equal(BeadLifecycleState.Effective, live.State);
            Assert.Single(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.AttachEffective);

            runtime.Reconcile(new[] { inactive });

            Assert.Empty(runtime.Observation.Ownership);
            BeadDeclarationObservation revoked = Assert.Single(runtime.Observation.Declarations);
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, revoked.State);
            Assert.False(revoked.DeclaredActive);
            Assert.Single(world.CleanupRequests);
            Assert.False(world.IsContributing("fake:1"), "Logical removal must stop contribution before Unity destruction completes.");
            Assert.True(world.IsPresent("fake:1"), "The mechanical world models delayed Unity destruction.");
            Assert.Contains(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.CleanupPending);
            Assert.DoesNotContain(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.Cleaned);

            runtime.Reconcile(new[] { inactive });
            Assert.Single(world.CleanupRequests);
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, revoked.State);

            world.CompleteDestroy("fake:1");
            runtime.Reconcile(new[] { inactive });

            Assert.Equal(BeadLifecycleState.Cleaned, runtime.Observation.Declarations.Single().State);
            Assert.Single(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.Cleaned);
            runtime.Reconcile(new[] { inactive });
            Assert.Single(world.CleanupRequests);
            Assert.Single(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.Cleaned);

            runtime.Reconcile(new[] { active });
            Assert.Equal(BeadLifecycleState.Effective, runtime.Observation.Declarations.Single().State);
            Assert.Equal(2, world.AttachRequests.Count);
            BeadAttachmentObservation replacement = Assert.Single(runtime.Observation.Declarations.Single().Attachments, x => x.State == BeadLifecycleState.Effective);
            Assert.True(replacement.Generation > live.Generation);
        }

        [Fact]
        public void PartialAttachmentAndFailedCleanupKeepExplicitObligationsAndReceipts()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var runtime = new BeadRuntime(world);
            world.AttachScripts.Enqueue(request =>
            {
                BeadAttachmentHandle handle = world.HandleFor(request);
                // The world reports a real handle whose contribution is only partial. The fake stores
                // the receipt's handle; runtime must derive cleanup obligation from it, not from a flag.
                return new BeadAttachReceipt { Status = BeadAttachStatus.Partial, Handle = handle, Message = "only partial attachment" };
            });
            BeadDeclarationInput active = Declaration("first", "RB06", true, StatData("RB06"));

            runtime.Reconcile(new[] { active });

            BeadDeclarationObservation partial = Assert.Single(runtime.Observation.Declarations);
            Assert.Equal(BeadLifecycleState.PartiallyEffective, partial.State);
            Assert.True(partial.Attachments[0].Present);
            Assert.False(partial.Attachments[0].ContributionActive);
            Assert.Contains(runtime.Observation.Diagnostics, x => x.Code == BeadIssueCodes.PartiallyAttached);
            Assert.Contains(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.AttachPartiallyEffective);
            string token = partial.Attachments[0].Token;

            world.CleanupScripts.Enqueue(handle => new BeadCleanupReceipt
            {
                DeclarationId = handle.DeclarationId,
                Generation = handle.Generation,
                Token = handle.Token,
                Status = BeadCleanupStatus.Failed,
                Message = "scripted world cleanup failure"
            });
            BeadDeclarationInput inactive = Declaration("first", "RB06", false, StatData("RB06"));
            runtime.Reconcile(new[] { inactive });

            Assert.Equal(BeadLifecycleState.CleanupFailed, runtime.Observation.Declarations.Single().State);
            Assert.Empty(runtime.Observation.Ownership);
            Assert.Contains(runtime.Observation.Diagnostics, x => x.Code == BeadIssueCodes.CleanupFailed);
            Assert.Contains(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.CleanupFailed);
            Assert.DoesNotContain(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.Cleaned);

            // A failed cleanup is retried on the next reconciliation; pending is still not complete.
            runtime.Reconcile(new[] { inactive });
            Assert.Equal(2, world.CleanupRequests.Count);
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, runtime.Observation.Declarations.Single().State);

            world.CompleteDestroy(token);
            runtime.Reconcile(new[] { inactive });
            Assert.Equal(BeadLifecycleState.Cleaned, runtime.Observation.Declarations.Single().State);
            Assert.Contains(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.Cleaned && x.Generation == partial.Attachments[0].Generation);
        }

        [Fact]
        public void MatchingCleanupCallbackIsTheOnlyWayAQueuedCallbackCompletesThatGeneration()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var runtime = new BeadRuntime(world);
            BeadDeclarationInput active = Declaration("first", "RB06", true, StatData("RB06"));
            runtime.Reconcile(new[] { active });
            BeadAttachmentHandle handle = world.HandleFor("fake:1");

            runtime.Reconcile(new[] { Declaration("first", "RB06", false, StatData("RB06")) });
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, runtime.Observation.Declarations.Single().State);
            Assert.False(world.IsContributing(handle.Token));
            Assert.True(world.IsPresent(handle.Token));

            // A physically complete removal accompanied by its matching callback can settle the
            // obligation directly, without an extra observation request after the callback.
            int observationsBeforeCallback = world.ObserveCleanupRequests.Count;
            world.CompleteDestroy(handle.Token);
            world.EnqueueCallback(handle, BeadCleanupStatus.Cleaned, "confirmed async removal");
            runtime.Reconcile(new[] { Declaration("first", "RB06", false, StatData("RB06")) });

            Assert.Equal(BeadLifecycleState.Cleaned, runtime.Observation.Declarations.Single().State);
            Assert.Contains(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.Cleaned
                && x.Generation == handle.Generation && x.Phase == "callbacks");
            Assert.Equal(observationsBeforeCallback, world.ObserveCleanupRequests.Count);

            // Replaying the same callback after completion is stale and cannot produce a second
            // cleanup receipt or revive ownership.
            world.EnqueueCallback(handle, BeadCleanupStatus.Cleaned, "duplicate callback");
            runtime.Reconcile(new[] { Declaration("first", "RB06", false, StatData("RB06")) });
            Assert.Equal(BeadLifecycleState.Cleaned, runtime.Observation.Declarations.Single().State);
            Assert.Equal(1, runtime.Observation.Receipts.Count(x => x.Kind == BeadReceiptKind.Cleaned));
            Assert.Contains(runtime.Observation.Diagnostics, x => x.Code == BeadIssueCodes.StaleReceipt && x.Phase == "callbacks");
            Assert.Equal(observationsBeforeCallback, world.ObserveCleanupRequests.Count);
        }

        [Fact]
        public void NewTargetGenerationCannotStackOnOldCleanupAndStaleCallbackDoesNotCleanTheNewGeneration()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-old");
            var runtime = new BeadRuntime(world);
            BeadDeclarationInput active = Declaration("first", "RB06", true, StatData("RB06"));
            runtime.Reconcile(new[] { active });
            BeadAttachmentHandle oldHandle = world.HandleFor("fake:1");

            world.RecreateBead("RB06", "instance-new");
            runtime.Reconcile(new[] { active });

            BeadDeclarationObservation replacing = Assert.Single(runtime.Observation.Declarations);
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, replacing.State);
            Assert.Equal("instance-old", replacing.Attachments.Single(x => x.State == BeadLifecycleState.RevokePendingCleanup).TargetToken);
            Assert.Single(world.CleanupRequests);
            Assert.Single(world.AttachRequests);

            // Cleanup of the old token is confirmed. The runtime may now bind the new target instance
            // with a fresh generation.
            world.CompleteDestroy(oldHandle.Token);
            runtime.Reconcile(new[] { active });
            BeadDeclarationObservation rebound = runtime.Observation.Declarations.Single();
            Assert.Equal(BeadLifecycleState.Effective, rebound.State);
            BeadAttachmentObservation fresh = Assert.Single(rebound.Attachments, x => x.State == BeadLifecycleState.Effective);
            Assert.Equal("fake:2", fresh.Token);
            Assert.True(fresh.Generation > oldHandle.Generation);

            // A late callback from the old generation cannot complete or revoke the fresh one.
            world.EnqueueCallback(oldHandle, BeadCleanupStatus.Cleaned, "late old-generation cleanup callback");
            runtime.Reconcile(new[] { active });

            Assert.Equal(BeadLifecycleState.Effective, runtime.Observation.Declarations.Single().State);
            Assert.True(world.IsContributing(fresh.Token));
            Assert.Contains(runtime.Observation.Diagnostics, x => x.Code == BeadIssueCodes.StaleReceipt && x.Generation == oldHandle.Generation);
            Assert.Contains(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.StaleIgnored && x.Generation == oldHandle.Generation);
            Assert.Equal(2, world.AttachRequests.Count);
            Assert.Single(world.CleanupRequests);
        }

        [Fact]
        public void UnexpectedAttachmentLossIsReportedAndNotTreatedAsCompletedCleanup()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var runtime = new BeadRuntime(world);
            BeadDeclarationInput active = Declaration("first", "RB06", true, StatData("RB06"));
            runtime.Reconcile(new[] { active });
            BeadAttachmentHandle first = world.HandleFor("fake:1");

            // Two reconciliations with the same attachment observe it as healthy and stay idempotent.
            runtime.Reconcile(new[] { active });
            world.LoseAttachment(first.Token);

            // The loss is reported truthfully. The still-owned declaration retries with a new identity
            // in this reconciliation, while the old generation remains recorded as AttachmentLost.
            runtime.Reconcile(new[] { active });

            BeadDeclarationObservation declaration = Assert.Single(runtime.Observation.Declarations);
            Assert.Equal(BeadLifecycleState.Effective, declaration.State);
            Assert.Contains(declaration.Attachments, x => x.Generation == first.Generation && x.State == BeadLifecycleState.AttachmentLost && !x.Present);
            Assert.Contains(declaration.Attachments, x => x.Generation > first.Generation && x.State == BeadLifecycleState.Effective && x.Present);
            Assert.Contains(runtime.Observation.Diagnostics, x => x.Code == BeadIssueCodes.AttachmentLost && x.Generation == first.Generation);
            Assert.Contains(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.AttachmentLost && x.Generation == first.Generation);
            Assert.DoesNotContain(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.Cleaned);
            Assert.Equal(2, world.AttachRequests.Count);
            Assert.Empty(world.CleanupRequests);
        }

        [Fact]
        public void LostAttachmentWithResidualContributionKeepsFailedCleanupObligationAndBlocksReplacement()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var runtime = new BeadRuntime(world);
            BeadDeclarationInput active = Declaration("first", "RB06", true, StatData("RB06"));
            runtime.Reconcile(new[] { active });
            BeadAttachmentObservation first = Assert.Single(runtime.Observation.Declarations.Single().Attachments);

            // The Unity object disappears, but the world still observes its native contribution. A
            // missing object is not proof that the owned effect was removed.
            world.LoseAttachmentKeepingContribution(first.Token);
            runtime.Reconcile(new[] { active });

            BeadDeclarationObservation declaration = Assert.Single(runtime.Observation.Declarations);
            Assert.Equal(BeadLifecycleState.CleanupFailed, declaration.State);
            Assert.Equal("first", Assert.Single(runtime.Observation.Ownership).OwnerDeclarationId);
            BeadAttachmentObservation lost = Assert.Single(declaration.Attachments);
            Assert.Equal(first.Generation, lost.Generation);
            Assert.Equal(BeadLifecycleState.CleanupFailed, lost.State);
            Assert.False(lost.Present);
            Assert.True(lost.ContributionActive);
            Assert.Contains(runtime.Observation.Diagnostics,
                x => x.Code == BeadIssueCodes.AttachmentLost && x.Generation == first.Generation);
            Assert.Contains(runtime.Observation.Diagnostics,
                x => x.Code == BeadIssueCodes.CleanupFailed && x.Generation == first.Generation);
            Assert.DoesNotContain(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.Cleaned);
            Assert.Single(world.AttachRequests);

            // Retrying the real cleanup path cannot remove a contribution through a missing object,
            // so the failure is reported again and no replacement generation stacks on top of it.
            runtime.Reconcile(new[] { active });
            Assert.Single(world.CleanupRequests);
            Assert.Single(world.AttachRequests);
            Assert.Equal(BeadLifecycleState.CleanupFailed, runtime.Observation.Declarations.Single().State);

            // Only a world-confirmed inactive contribution releases the scope for a new generation.
            world.CompleteDestroy(first.Token);
            runtime.Reconcile(new[] { active });
            declaration = Assert.Single(runtime.Observation.Declarations);
            Assert.Equal(BeadLifecycleState.Effective, declaration.State);
            Assert.Contains(declaration.Attachments, x => x.Generation == first.Generation && x.State == BeadLifecycleState.Cleaned);
            Assert.Contains(declaration.Attachments, x => x.Generation > first.Generation && x.State == BeadLifecycleState.Effective);
            Assert.Equal(2, world.AttachRequests.Count);
        }

        [Fact]
        public void PendingActivationIsOwnedButNotReportedEffectiveUntilTheWorldActivationOccurs()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1", false);
            var runtime = new BeadRuntime(world);
            BeadDeclarationInput active = Declaration("first", "RB06", true, StatData("RB06"));

            runtime.Reconcile(new[] { active });

            BeadDeclarationObservation pending = Assert.Single(runtime.Observation.Declarations);
            Assert.Equal(BeadLifecycleState.AttachedPendingActivation, pending.State);
            Assert.Equal("first", Assert.Single(runtime.Observation.Ownership).OwnerDeclarationId);
            Assert.False(pending.Attachments.Single().ContributionActive);
            Assert.Contains(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.AttachPendingActivation);
            Assert.DoesNotContain(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.AttachEffective);
            Assert.Single(world.AttachRequests);

            world.SetContribution(world.HandleFor("fake:1").Token, true);
            runtime.Reconcile(new[] { active });

            Assert.Equal(BeadLifecycleState.Effective, runtime.Observation.Declarations.Single().State);
            Assert.True(runtime.Observation.Declarations.Single().Attachments.Single().ContributionActive);
            Assert.Single(world.ObserveAttachmentTokens);
            Assert.Single(world.AttachRequests);
        }

        [Fact]
        public void ExternalNativeFactsRefreshObservationWithoutInventingAttachOrCleanupWork()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var runtime = new BeadRuntime(world);
            BeadDeclarationInput active = Declaration("first", "RB06", true, StatData("RB06"));
            runtime.Reconcile(new[] { active });
            Assert.Equal(BeadLifecycleState.Effective, Assert.Single(runtime.Observation.Declarations).State);

            // The game unequipped the owned component itself. Reading the observation consumes the
            // physical fact without reconciling, replacing, or pretending the runtime cleaned it.
            world.NativeCall("fake:1", false, BeadNativeCallKind.Unequip);
            BeadRuntimeObservation afterUnequip = runtime.Observation;
            BeadDeclarationObservation owned = Assert.Single(afterUnequip.Declarations);
            Assert.Equal(BeadLifecycleState.AttachedPendingActivation, owned.State);
            BeadAttachmentObservation attachment = Assert.Single(owned.Attachments);
            Assert.True(attachment.Present);
            Assert.False(attachment.ContributionActive);
            Assert.Equal("first", Assert.Single(afterUnequip.Ownership).OwnerDeclarationId);
            Assert.Single(world.AttachRequests);
            Assert.Empty(world.CleanupRequests);
            Assert.DoesNotContain(afterUnequip.Receipts, x => x.Kind == BeadReceiptKind.Cleaned
                || x.Kind == BeadReceiptKind.AttachPendingActivation || x.Kind == BeadReceiptKind.AttachmentLost);

            // A later game equip makes the same native attachment effective again; it is not a new
            // runtime generation or another physical write.
            world.NativeCall("fake:1", true, BeadNativeCallKind.Equip);
            BeadDeclarationObservation reequipped = Assert.Single(runtime.Observation.Declarations);
            Assert.Equal(BeadLifecycleState.Effective, reequipped.State);
            Assert.True(Assert.Single(reequipped.Attachments).ContributionActive);
            Assert.Equal(1, Assert.Single(reequipped.Attachments).Generation);
            Assert.Single(world.AttachRequests);
            Assert.Empty(world.CleanupRequests);

            // A later game unequip reconciles as an inactive physical fact, not a cleanup request.
            world.NativeCall("fake:1", false, BeadNativeCallKind.Unequip);
            runtime.Reconcile(new[] { active });
            BeadDeclarationObservation reconciled = Assert.Single(runtime.Observation.Declarations);
            Assert.Equal(BeadLifecycleState.AttachedPendingActivation, reconciled.State);
            Assert.False(Assert.Single(reconciled.Attachments).ContributionActive);
            Assert.Single(world.AttachRequests);
        }

        [Fact]
        public void AttachmentEvidenceDoesNotInferCleanupFromAnUncertainAttachButAcceptsObservedUnequip()
        {
            var fresh = new BeadAttachmentEvidence();
            Assert.True(fresh.ContributionConfirmedInactive);
            Assert.False(fresh.EverConfirmedActive);

            // Equip started but threw. Observing IsApplied=false afterwards must not erase uncertainty.
            fresh.BeginAttachEquip();
            fresh.ObserveApplied(false);
            Assert.False(fresh.ContributionConfirmedInactive);
            Assert.True(fresh.AttachUncertain);

            // A normally completed Equip that reports no active contribution is confirmed inactive.
            var pending = new BeadAttachmentEvidence();
            pending.BeginAttachEquip();
            Assert.False(pending.ContributionConfirmedInactive);
            pending.CompleteAttachEquip(false);
            Assert.True(pending.ContributionConfirmedInactive);
            Assert.False(pending.AttachUncertain);

            // An active effect removed by the game's own unequip is native evidence of removal.
            var natural = new BeadAttachmentEvidence();
            natural.BeginAttachEquip();
            natural.CompleteAttachEquip(true);
            Assert.False(natural.ContributionConfirmedInactive);
            Assert.True(natural.EverConfirmedActive);
            natural.ObserveApplied(false);
            Assert.True(natural.ContributionConfirmedInactive);
            Assert.False(natural.AttachUncertain);

            // If active state was actually observed after an uncertain attach, its later observed
            // removal is evidence too; the runtime did not simply assume inactivity.
            var observedActive = new BeadAttachmentEvidence();
            observedActive.BeginAttachEquip();
            observedActive.ObserveApplied(true);
            Assert.True(observedActive.EverConfirmedActive);
            Assert.False(observedActive.ContributionConfirmedInactive);
            observedActive.ObserveApplied(false);
            Assert.True(observedActive.ContributionConfirmedInactive);
        }

        [Fact]
        public void NativeCallGateForwardsOnlyExternalAcceptedCallsAndRestoresSuppression()
        {
            var forwarded = new List<BeadNativeCallKind>();
            object instance = new object();
            Action<object, BeadNativeCallKind> forward = (target, kind) =>
            {
                Assert.Same(instance, target);
                forwarded.Add(kind);
            };

            BeadNativeCallGate.Report(instance, BeadNativeCallKind.Equip, _ => true, forward);
            BeadNativeCallGate.Report(instance, BeadNativeCallKind.Unequip, _ => false, forward);
            BeadNativeCallGate.Report(null, BeadNativeCallKind.Equip, _ => true, forward);
            BeadNativeCallGate.Report(instance, BeadNativeCallKind.Equip, null, forward);
            BeadNativeCallGate.RunOwnCall(() =>
            {
                Assert.True(BeadNativeCallGate.IsSuppressed);
                BeadNativeCallGate.Report(instance, BeadNativeCallKind.Equip, _ => true, forward);
                BeadNativeCallGate.RunOwnCall(() =>
                {
                    Assert.True(BeadNativeCallGate.IsSuppressed);
                    BeadNativeCallGate.Report(instance, BeadNativeCallKind.Unequip, _ => true, forward);
                });
                Assert.True(BeadNativeCallGate.IsSuppressed);
            });
            Assert.False(BeadNativeCallGate.IsSuppressed);
            Assert.Throws<InvalidOperationException>(() => BeadNativeCallGate.RunOwnCall(() =>
            {
                Assert.True(BeadNativeCallGate.IsSuppressed);
                throw new InvalidOperationException("own native call failed");
            }));
            Assert.False(BeadNativeCallGate.IsSuppressed);
            BeadNativeCallGate.Report(instance, BeadNativeCallKind.Unequip, _ => true, forward);
            Assert.Equal(new[] { BeadNativeCallKind.Equip, BeadNativeCallKind.Unequip }, forwarded);
            Assert.False(BeadNativeCallGate.IsStatEffect(null));
        }

        [Fact]
        public void PublicReceiptCodesAreStableAndIndependentOfLifecycleEnumNames()
        {
            Assert.Equal("BEAD_ATTACH_EFFECTIVE", BeadReceiptCodes.AttachEffective);
            Assert.Equal("BEAD_ATTACH_PENDING_ACTIVATION", BeadReceiptCodes.AttachPendingActivation);
            Assert.Equal("BEAD_CLEANED", BeadReceiptCodes.Cleaned);
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var runtime = new BeadRuntime(world);
            runtime.Reconcile(new[] { Declaration("first", "RB06", true, StatData("RB06")) });
            BeadReceipt attached = Assert.Single(runtime.Observation.Receipts, x => x.Kind == BeadReceiptKind.AttachEffective);
            Assert.Equal(BeadReceiptCodes.AttachEffective, attached.Code);
            Assert.NotEqual("PASS", attached.Code);
        }

        [Fact]
        public void ReadOnlyObservationIsASnapshotAndCannotMutateRuntimeCollections()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var runtime = new BeadRuntime(world);
            runtime.Reconcile(new[] { Declaration("first", "RB06", true, StatData("RB06")) });

            BeadRuntimeObservation snapshot = runtime.Observation;
            long sequence = snapshot.Sequence;
            Assert.Throws<NotSupportedException>(() => ((IList<BeadDeclarationObservation>)snapshot.Declarations).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList<string>)snapshot.Declarations[0].OwnedScopes).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList<BeadStatRuleObservation>)snapshot.Declarations[0].Rules).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList<BeadOwnershipObservation>)snapshot.Ownership).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList<BeadDiagnostic>)snapshot.Diagnostics).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList<BeadReceipt>)snapshot.Receipts).Clear());

            runtime.Reconcile(new[] { Declaration("first", "RB06", false, StatData("RB06")) });
            Assert.Equal(sequence, snapshot.Sequence);
            Assert.Equal(BeadLifecycleState.Effective, snapshot.Declarations[0].State);
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, runtime.Observation.Declarations[0].State);
        }

        [Fact]
        public void ObservationConfirmsAnAlreadyRequestedDelayedCleanupWithoutRequestingAnotherCleanup()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var runtime = new BeadRuntime(world);
            runtime.Reconcile(new[] { Declaration("first", "RB06", true, StatData("RB06")) });
            runtime.RequestRevoke(new[] { "first" }, true);
            Assert.Single(world.CleanupRequests);
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup,
                Assert.Single(runtime.Observation.Declarations).State);
            int observationsBeforeDestroy = world.ObserveCleanupRequests.Count;
            Assert.Single(world.CleanupRequests);

            // Unity destruction is delayed. Once the mechanical world reports the object gone, a
            // public read has to tell the truth without issuing any new cleanup or retry request.
            world.CompleteDestroy("fake:1");
            BeadRuntimeObservation cleaned = runtime.Observation;
            BeadDeclarationObservation declaration = Assert.Single(cleaned.Declarations);
            Assert.Equal(BeadLifecycleState.Cleaned, declaration.State);
            Assert.Equal(BeadLifecycleState.Cleaned, Assert.Single(declaration.Attachments).State);
            Assert.Single(cleaned.Receipts, x => x.Kind == BeadReceiptKind.Cleaned);
            Assert.Single(world.CleanupRequests);
            Assert.Equal(observationsBeforeDestroy + 1, world.ObserveCleanupRequests.Count);

            // Repeated reads are idempotent: no duplicate completion receipt and no world call once
            // the confirmed cleanup is no longer pending.
            BeadRuntimeObservation repeated = runtime.Observation;
            Assert.Equal(BeadLifecycleState.Cleaned, Assert.Single(repeated.Declarations).State);
            Assert.Single(repeated.Receipts, x => x.Kind == BeadReceiptKind.Cleaned);
            Assert.Single(world.CleanupRequests);
            Assert.Equal(observationsBeforeDestroy + 1, world.ObserveCleanupRequests.Count);
        }

        [Fact]
        public void ObservationReportsStillPendingCleanupWithoutPretendingItCompleted()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var runtime = new BeadRuntime(world);
            runtime.Reconcile(new[] { Declaration("first", "RB06", true, StatData("RB06")) });
            runtime.RequestRevoke(new[] { "first" }, true);
            Assert.Single(world.CleanupRequests);

            BeadRuntimeObservation first = runtime.Observation;
            BeadDeclarationObservation declaration = Assert.Single(first.Declarations);
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, declaration.State);
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, Assert.Single(declaration.Attachments).State);
            Assert.DoesNotContain(first.Receipts, x => x.Kind == BeadReceiptKind.Cleaned);
            Assert.Single(first.Receipts, x => x.Kind == BeadReceiptKind.CleanupPending);
            Assert.Single(world.CleanupRequests);

            BeadRuntimeObservation second = runtime.Observation;
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, Assert.Single(second.Declarations).State);
            Assert.Single(second.Receipts, x => x.Kind == BeadReceiptKind.CleanupPending);
            Assert.DoesNotContain(second.Receipts, x => x.Kind == BeadReceiptKind.Cleaned);
            Assert.Single(world.CleanupRequests);
            Assert.Equal(2, world.ObserveCleanupRequests.Count);
        }

        [Fact]
        public void ObservationRecordsFailedRequestedCleanupAndNeverRetriesItDuringARead()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var runtime = new BeadRuntime(world);
            runtime.Reconcile(new[] { Declaration("first", "RB06", true, StatData("RB06")) });
            runtime.RequestRevoke(new[] { "first" }, true);
            world.ObserveCleanupScripts.Enqueue(handle => new BeadCleanupReceipt
            {
                DeclarationId = handle.DeclarationId,
                Generation = handle.Generation,
                Token = handle.Token,
                Status = BeadCleanupStatus.Failed,
                Message = "The native component is still contributing."
            });

            BeadRuntimeObservation failed = runtime.Observation;
            BeadDeclarationObservation declaration = Assert.Single(failed.Declarations);
            Assert.Equal(BeadLifecycleState.CleanupFailed, declaration.State);
            Assert.Equal(BeadLifecycleState.CleanupFailed, Assert.Single(declaration.Attachments).State);
            Assert.Single(failed.Receipts, x => x.Kind == BeadReceiptKind.CleanupFailed);
            Assert.Single(world.CleanupRequests);
            Assert.Single(world.ObserveCleanupRequests);

            // CleanupFailed is an obligation for the next reconciliation to retry, never for a read.
            BeadRuntimeObservation repeated = runtime.Observation;
            Assert.Equal(BeadLifecycleState.CleanupFailed, Assert.Single(repeated.Declarations).State);
            Assert.Single(repeated.Receipts, x => x.Kind == BeadReceiptKind.CleanupFailed);
            Assert.Single(world.CleanupRequests);
            Assert.Single(world.ObserveCleanupRequests);
        }

        private static InventoryItemData StatData(string id, EntityStats.StatsTypes stat = EntityStats.StatsTypes.Strength, float value = 10f)
        {
            var data = new InventoryItemData(id);
            data.effectAdditions.Add(new ObjectEffect_StatValues
            {
                statType = stat,
                value = value,
                multiplier = 1f,
                effectMode = ObjectEffect_Stat.EffectMode.Bonus,
                valueType = ObjectEffect_Stat.ValueType.Value,
                statValueType = EntityStats.StatsTypes.AttackSpeed,
                effectType = ObjectEffect.EffectType.OnEquip,
                useHitAsBaseValue = false
            });
            return data;
        }

        private static BeadDeclarationInput Declaration(string id, string itemId, bool active, params ObjectEffectValues[] additions)
        {
            var data = new InventoryItemData(itemId);
            data.effectAdditions = additions.ToList();
            return Declaration(id, itemId, active, data);
        }

        private static BeadDeclarationInput Declaration(string id, string itemId, bool active, InventoryItemData data)
        {
            return new BeadDeclarationInput
            {
                DeclarationId = id,
                SourcePatchName = "test-patch",
                DeclaredItemId = itemId,
                Active = active,
                Data = data
            };
        }
    }
}
