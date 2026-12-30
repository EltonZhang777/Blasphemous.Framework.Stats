using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Fake-host evidence for PR201's numeric runtime inputs: typed nullable data, ownership and
    /// validation, native-read scheduling, reference-keyed portal ownership, capture/restore,
    /// idempotence and lost-owner diagnostics. Native Unity execution remains pending.
    /// </summary>
    public sealed class PR201GeneratedPortalBindingTests
    {
        private const string Pr201 = "PR201";
        private const string PortalState = "portal placement offsets, base strength, damage factor and area-summon inputs";

        [Fact]
        public void TypedPR201InputsRoundTripAndPreserveTheIndependentlyOwnedGate()
        {
            PR201PrayerRuntimeTuning typed = new PR201PrayerRuntimeTuning
            {
                unequipPortalDisposalEnabled = false,
                verticalOffset = -1.5f,
                horizontalOffset = 3.25f,
                portalBaseStrength = 275.5f,
                portalDamageFactor = 0.75f,
                areaSummonCount = 7,
                areaSummonDuration = 2.5f,
                areaSummonSpacing = 0.125f,
            };
            string json = Serialize(new InventoryItemData(Pr201) { runtimeTuning = new PrayerRuntimeTuning { pr201 = typed } });
            JToken section = JObject.Parse(json)["runtimeTuning"]!["pr201"]!;

            Assert.False(section.Value<bool>("unequipPortalDisposalEnabled"));
            Assert.Equal(-1.5f, section.Value<float>("verticalOffset"));
            Assert.Equal(3.25f, section.Value<float>("horizontalOffset"));
            Assert.Equal(275.5f, section.Value<float>("portalBaseStrength"));
            Assert.Equal(0.75f, section.Value<float>("portalDamageFactor"));
            Assert.Equal(7, section.Value<int>("areaSummonCount"));
            Assert.Equal(2.5f, section.Value<float>("areaSummonDuration"));
            Assert.Equal(0.125f, section.Value<float>("areaSummonSpacing"));
            Assert.Null(section["damageType"]);
            Assert.Null(section["damageElement"]);
            Assert.Null(section["target"]);

            PR201PrayerRuntimeTuning readBack = ReadBack(json).runtimeTuning!.pr201!;
            Assert.False(readBack.unequipPortalDisposalEnabled);
            Assert.Equal(-1.5f, readBack.verticalOffset);
            Assert.Equal(3.25f, readBack.horizontalOffset);
            Assert.Equal(275.5f, readBack.portalBaseStrength);
            Assert.Equal(0.75f, readBack.portalDamageFactor);
            Assert.Equal(7, readBack.areaSummonCount);
            Assert.Equal(2.5f, readBack.areaSummonDuration);
            Assert.Equal(0.125f, readBack.areaSummonSpacing);
        }

        [Fact]
        public void OmittedPR201InputsAreNotSerializedOrPublishedWhileExplicitZeroIsAnOverride()
        {
            string partialJson = Serialize(new InventoryItemData(Pr201)
            {
                runtimeTuning = Tuning(portalBaseStrength: 250f, areaSummonCount: 5),
            });
            JToken partial = JObject.Parse(partialJson)["runtimeTuning"]!["pr201"]!;
            foreach (string omitted in new[]
            {
                "verticalOffset", "horizontalOffset", "portalDamageFactor",
                "areaSummonDuration", "areaSummonSpacing", "unequipPortalDisposalEnabled",
            })
            {
                Assert.Null(partial[omitted]);
            }
            PR201PrayerRuntimeTuning readBack = ReadBack(partialJson).runtimeTuning!.pr201!;
            Assert.Null(readBack.verticalOffset);
            Assert.Null(readBack.horizontalOffset);
            Assert.Null(readBack.portalDamageFactor);
            Assert.Null(readBack.areaSummonDuration);
            Assert.Null(readBack.areaSummonSpacing);

            string zeroJson = Serialize(new InventoryItemData(Pr201) { runtimeTuning = TuningZero() });
            JToken zeros = JObject.Parse(zeroJson)["runtimeTuning"]!["pr201"]!;
            foreach (string field in new[]
            {
                "verticalOffset", "horizontalOffset", "portalBaseStrength", "portalDamageFactor",
                "areaSummonDuration", "areaSummonSpacing",
            })
            {
                Assert.NotNull(zeros[field]);
            }
            Assert.NotNull(zeros["areaSummonCount"]);

            Fixture f = CreateFixture();
            FakePR201Portal portal = f.Runtime.InstallPR201Portal();
            Assert.True(f.Port.Acquire(f.Owner, f.Target, Pr201, TuningZero()).Published);
            Assert.True(f.Port.SynchronizePR201Portal(portal, PR201PortalFields.BaseStrength));
            Assert.Equal(0f, portal.BaseStrength);
            Assert.True(f.Port.TryBeginPR201PlacementRead(f.Target));
            Assert.Equal(0f, f.Target.VerticalOffset);
            Assert.Equal(0f, f.Target.HorizontalOffset);
            f.Port.EndPR201PlacementRead();
            Assert.Equal(0f, f.Port.ResolvePR201PortalDamageFactor());
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(200f, portal.BaseStrength);
            Assert.Equal(3f, f.Target.VerticalOffset);
            Assert.Equal(2f, f.Target.HorizontalOffset);
        }

        [Fact]
        public void UnknownPR201FieldsIncludingNativeDamageTypeAreRejectedAndNeverRemapped()
        {
            foreach (string unknown in new[]
            {
                "damageType", "damageElement", "optionalStunt", "target", "portalStrength",
            })
            {
                string json = "{\"itemId\":\"PR201\",\"runtimeTuning\":{\"pr201\":{\"" + unknown + "\":1}}}";
                InventoryItemData data = ReadBack(json);
                Fixture f = CreateFixture();
                FakePR201Portal portal = f.Runtime.InstallPR201Portal();

                PrayerRuntimeApplyResult result = f.Port.Acquire(
                    f.Owner, f.Target, Pr201, data.runtimeTuning);

                Assert.True(result.Rejected);
                Assert.Null(f.Port.PR201PortalOverride);
                Assert.Equal(0, f.Port.PR201PortalOwnerCount);
                Assert.False(f.Port.SynchronizePR201Portal(portal, PR201PortalFields.All));
                Assert.Equal(200f, portal.BaseStrength);
                Assert.Equal(0.5f, f.Port.ResolvePR201PortalDamageFactor());
                string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                Assert.Contains("unsupported PR201 runtime tuning field(s) `" + unknown + "`", diagnostic);
                Assert.Contains("never remapped", diagnostic);
            }
        }

        [Fact]
        public void WrongPrayerOwnerOrNonPrayerTargetIsDiagnosedWithoutPublishing()
        {
            foreach (bool isPrayer in new[] { true, false })
            {
                Fixture f = CreateFixture(isPrayer ? "PR04" : "RB01", isPrayer);
                FakePR201Portal portal = f.Runtime.InstallPR201Portal();

                PrayerRuntimeApplyResult result = f.Port.Acquire(
                    f.Owner,
                    f.Target,
                    f.Target.ItemId,
                    Tuning(portalBaseStrength: 300f, portalDamageFactor: 0.9f));

                Assert.True(result.Rejected);
                Assert.Null(f.Port.PR201PortalOverride);
                Assert.False(f.Port.SynchronizePR201Portal(portal, PR201PortalFields.All));
                Assert.Equal(0, f.Port.PR201PortalOwnerCount);
                Assert.Equal(200f, portal.BaseStrength);
                Assert.Empty(f.Runtime.Calls);
                string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                if (isPrayer)
                {
                    Assert.Contains(PortalState, diagnostic);
                    Assert.Contains("never remapped", diagnostic);
                    Assert.Contains("owned only by native Prayer", diagnostic);
                }
                else
                {
                    Assert.Contains("valid only on a native Prayer", diagnostic);
                }
            }
        }

        [Fact]
        public void InvalidPR201NumericInputsAreRejectedBeforeAnyCapturePublicationOrWrite()
        {
            foreach (string field in new[]
            {
                "verticalOffset", "horizontalOffset", "portalBaseStrength", "portalDamageFactor",
                "areaSummonDuration", "areaSummonSpacing", "areaSummonCount",
            })
            {
                IEnumerable<object> values = field == "areaSummonCount"
                    ? new object[] { -1 }
                    : field == "verticalOffset" || field == "horizontalOffset"
                        ? new object[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity }
                        : new object[] { -0.001f, float.NaN, float.PositiveInfinity, float.NegativeInfinity };
                foreach (object value in values)
                {
                    Fixture f = CreateFixture();
                    PrayerRuntimeTuning tuning = TuningForField(field, value);

                    PrayerRuntimeApplyResult result = f.Port.Acquire(f.Owner, f.Target, Pr201, tuning);

                    Assert.True(result.Rejected);
                    Assert.Null(f.Port.PR201PortalOverride);
                    Assert.Equal(0, f.Port.PR201PortalOwnerCount);
                    Assert.Empty(f.Runtime.Calls);
                    string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                    Assert.Contains("PR201 `" + field + "`", diagnostic);
                    if (field == "areaSummonCount")
                        Assert.Contains("non-negative integer", diagnostic);
                    else
                        Assert.Contains("finite", diagnostic);
                }
            }
        }

        [Fact]
        public void SignedFiniteOffsetsAreAcceptedWithoutUsingNonNegativePortalValidation()
        {
            Fixture f = CreateFixture();
            PrayerRuntimeApplyResult result = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr201,
                Tuning(verticalOffset: -4.5f, horizontalOffset: -2.25f));

            Assert.True(result.Published);
            Assert.Equal(-4.5f, f.Port.PR201PortalOverride.VerticalOffset);
            Assert.Equal(-2.25f, f.Port.PR201PortalOverride.HorizontalOffset);
            Assert.True(f.Port.TryBeginPR201PlacementRead(f.Target));
            Assert.Equal(-4.5f, f.Target.VerticalOffset);
            Assert.Equal(-2.25f, f.Target.HorizontalOffset);
            f.Port.EndPR201PlacementRead();
            Assert.Single(f.Runtime.PR201PlacementWriteMasks);
            Assert.True(f.Port.Release(f.Owner).Restored);
        }

        [Fact]
        public void EmptyAndAbsentPR201SectionsAreBehaviorNeutral()
        {
            Fixture f = CreateFixture();
            FakePR201Portal portal = f.Runtime.InstallPR201Portal();

            Assert.Equal(PrayerRuntimeApplyResult.None, f.Port.Acquire(f.Owner, f.Target, Pr201, new PrayerRuntimeTuning()));
            Assert.Equal(PrayerRuntimeApplyResult.None, f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning()));
            Assert.Null(f.Port.PR201PortalOverride);
            Assert.False(f.Port.SynchronizePR201Portal(portal, PR201PortalFields.All));
            Assert.False(f.Port.TryBeginPR201PlacementRead(f.Target));
            Assert.Equal(0.5f, f.Port.ResolvePR201PortalDamageFactor());
            Assert.Empty(f.Runtime.Calls);
            Assert.Equal(0, f.Runtime.PR201PlacementReadCount);
            Assert.Equal(0, f.Runtime.PR201PortalReadCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void AcquisitionCapturesOnlyRequestedPlacementAndWaitsForNativePortalReads()
        {
            Fixture f = CreateFixture();
            FakePR201Portal portal = f.Runtime.InstallPR201Portal();

            Assert.True(f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(
                portalBaseStrength: 260f,
                portalDamageFactor: 0.8f,
                areaSummonCount: 6,
                areaSummonDuration: 2f,
                areaSummonSpacing: 0.5f)).Published);

            Assert.Equal(0, f.Runtime.PR201PlacementReadCount);
            Assert.Equal(0, f.Runtime.PR201PortalReadCount);
            Assert.Empty(f.Runtime.PR201PlacementWriteMasks);
            Assert.Empty(f.Runtime.PR201PortalWriteMasks);
            Assert.Equal(200f, portal.BaseStrength);
            Assert.Equal(12, portal.AreaCount);
            Assert.Equal(1f, portal.AreaDuration);
            Assert.Equal(1f, portal.AreaSpacing);
            Assert.Equal(3f, f.Target.VerticalOffset);
            Assert.Equal(2f, f.Target.HorizontalOffset);
            Assert.Equal(0.8f, f.Port.ResolvePR201PortalDamageFactor());
        }

        [Fact]
        public void RawStrengthAndFactorAtHitBoundaryDriveTheNativeEquivalentHit()
        {
            Fixture f = CreateFixture();
            FakePR201Portal portal = f.Runtime.InstallPR201Portal();
            float vanilla = NativeEquivalentHit(portal, f.Port, 1.5f);
            Assert.Equal(150f, vanilla, 4);
            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(
                portalBaseStrength: 320f,
                portalDamageFactor: 0.75f,
                areaSummonCount: 6));

            Assert.True(f.Port.SynchronizePR201Portal(
                portal,
                PR201PortalFields.BaseStrength | PR201PortalFields.DamageFactor));
            float overridden = NativeEquivalentHit(portal, f.Port, 1.5f);

            Assert.Equal(360f, overridden, 4);
            Assert.Equal(0.5f, portal.DamageFactor);
            Assert.Equal(new[] { PR201PortalFields.BaseStrength | PR201PortalFields.DamageFactor },
                f.Runtime.PR201PortalWriteMasks);
            Assert.Equal(1, f.Runtime.PR201PortalReadCount);
            Assert.Equal(320f, portal.BaseStrength);
            Assert.Equal(12, portal.AreaCount);
            Assert.Equal(1f, portal.AreaDuration);
            Assert.Equal(1f, portal.AreaSpacing);
        }

        [Fact]
        public void AreaCountDurationAndSpacingDriveNativeEquivalentAreaSummoning()
        {
            Fixture f = CreateFixture();
            FakePR201Portal portal = f.Runtime.InstallPR201Portal();
            float[] vanilla = SimulateNativeAreaSummoning(portal, frameDelta: 0.3f, normalizedCurve: 0.9f);
            Assert.Equal(new[] { 2f, 3f, 4f, 5f }, vanilla);

            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(
                areaSummonCount: 6,
                areaSummonDuration: 0.5f,
                areaSummonSpacing: 0.25f));
            Assert.True(f.Port.SynchronizePR201Portal(
                portal,
                PR201PortalFields.BaseStrength
                    | PR201PortalFields.AreaCount
                    | PR201PortalFields.AreaDuration
                    | PR201PortalFields.AreaSpacing));

            float[] tuned = SimulateNativeAreaSummoning(portal, frameDelta: 0.3f, normalizedCurve: 0.9f);
            Assert.Equal(new[] { 2f, 2.25f }, tuned);
            Assert.Equal(6, portal.AreaCount);
            Assert.Equal(0.5f, portal.AreaDuration);
            Assert.Equal(0.25f, portal.AreaSpacing);
            Assert.Equal(200f, portal.BaseStrength);
            Assert.Equal(new[]
            {
                PR201PortalFields.AreaCount
                    | PR201PortalFields.AreaDuration
                    | PR201PortalFields.AreaSpacing,
            }, f.Runtime.PR201PortalWriteMasks);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(new[] { 2f, 3f, 4f, 5f }, SimulateNativeAreaSummoning(portal, 0.3f, 0.9f));
        }

        [Fact]
        public void HitReadSynchronizesStrengthButNotAreaInputsAndRestoreRevertsAllDirtyFields()
        {
            Fixture f = CreateFixture();
            FakePR201Portal portal = f.Runtime.InstallPR201Portal();
            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(
                verticalOffset: -1f,
                horizontalOffset: -4f,
                portalBaseStrength: 340f,
                portalDamageFactor: 0.9f,
                areaSummonCount: 3,
                areaSummonDuration: 4f,
                areaSummonSpacing: 2f));

            Assert.True(f.Port.SynchronizePR201Portal(
                portal,
                PR201PortalFields.BaseStrength | PR201PortalFields.DamageFactor));
            Assert.Equal(340f, portal.BaseStrength);
            Assert.Equal(12, portal.AreaCount);
            Assert.Equal(1f, portal.AreaDuration);
            Assert.Equal(1f, portal.AreaSpacing);

            Assert.True(f.Port.SynchronizePR201Portal(
                portal,
                PR201PortalFields.BaseStrength
                    | PR201PortalFields.AreaCount
                    | PR201PortalFields.AreaDuration
                    | PR201PortalFields.AreaSpacing));
            Assert.Equal(new[] { 3, 4f, 2f }, new[] { portal.AreaCount, portal.AreaDuration, portal.AreaSpacing });

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.Restored);
            Assert.False(released.RuntimePending);
            Assert.Equal(200f, portal.BaseStrength);
            Assert.Equal(12, portal.AreaCount);
            Assert.Equal(1f, portal.AreaDuration);
            Assert.Equal(1f, portal.AreaSpacing);
            Assert.Equal(3f, f.Target.VerticalOffset);
            Assert.Equal(2f, f.Target.HorizontalOffset);
            Assert.Equal(0.5f, f.Port.ResolvePR201PortalDamageFactor());
            Assert.Equal(0, f.Port.PR201PortalOwnerCount);
            Assert.Null(f.Port.PR201PortalOverride);
            Assert.Equal(new[]
            {
                PR201PortalFields.BaseStrength
                    | PR201PortalFields.AreaCount
                    | PR201PortalFields.AreaDuration
                    | PR201PortalFields.AreaSpacing
                    | PR201PortalFields.DamageFactor,
            }, f.Runtime.PR201PortalRestoreMasks);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void PartialPortalPublicationCapturesOnlyOnFirstNativeObservationAndRestoresOnlyDirtyFields()
        {
            Fixture f = CreateFixture();
            FakePR201Portal portal = f.Runtime.InstallPR201Portal(180f, 9, 1.5f, 0.75f);
            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(areaSummonSpacing: 0.25f));

            Assert.True(f.Port.SynchronizePR201Portal(portal, PR201PortalFields.BaseStrength | PR201PortalFields.DamageFactor));
            Assert.Equal(180f, portal.BaseStrength);
            Assert.Equal(9, portal.AreaCount);
            Assert.Empty(f.Runtime.PR201PortalWriteMasks);
            Assert.Equal(1, f.Runtime.PR201PortalReadCount);
            Assert.Equal(1, f.Port.PR201PortalOwnerCount);

            Assert.True(f.Port.SynchronizePR201Portal(portal, PR201PortalFields.All));
            Assert.Equal(0.25f, portal.AreaSpacing);
            Assert.Equal(180f, portal.BaseStrength);
            Assert.Equal(new[] { PR201PortalFields.AreaSpacing }, f.Runtime.PR201PortalWriteMasks);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(0.75f, portal.AreaSpacing);
            Assert.Equal(new[] { PR201PortalFields.AreaSpacing }, f.Runtime.PR201PortalRestoreMasks);
        }

        [Fact]
        public void MultiplePortalsKeepSeparateCapturedOriginalsAndRestoreByReference()
        {
            Fixture f = CreateFixture();
            FakePR201Portal first = f.Runtime.InstallPR201Portal(200f, 12, 1f, 1f);
            FakePR201Portal second = f.Runtime.InstallPR201Portal(150f, 5, 2f, 0.5f);
            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(
                portalBaseStrength: 280f, areaSummonCount: 8, areaSummonDuration: 3f, areaSummonSpacing: 0.4f));

            Assert.True(f.Port.SynchronizePR201Portal(first, PR201PortalFields.BaseStrength));
            Assert.Equal(280f, first.BaseStrength);
            Assert.Equal(150f, second.BaseStrength);
            Assert.True(f.Port.SynchronizePR201Portal(second, PR201PortalFields.BaseStrength | PR201PortalFields.AreaCount));
            Assert.Equal(280f, second.BaseStrength);
            Assert.Equal(8, second.AreaCount);
            Assert.Equal(12, first.AreaCount);
            Assert.Equal(2, f.Port.PR201PortalOwnerCount);
            Assert.Equal(2, f.Runtime.PR201PortalReadCount);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(200f, first.BaseStrength);
            Assert.Equal(12, first.AreaCount);
            Assert.Equal(150f, second.BaseStrength);
            Assert.Equal(5, second.AreaCount);
            Assert.Equal(0, f.Port.PR201PortalOwnerCount);
            Assert.Equal(new[]
            {
                PR201PortalFields.BaseStrength,
                PR201PortalFields.BaseStrength | PR201PortalFields.AreaCount,
            }, f.Runtime.PR201PortalRestoreMasks);
        }

        [Fact]
        public void ReapplyingIdenticalInputsIsIdempotentAndWritesNothing()
        {
            Fixture f = CreateFixture();
            FakePR201Portal portal = f.Runtime.InstallPR201Portal();
            PrayerRuntimeTuning tuning = Tuning(
                verticalOffset: -2f, horizontalOffset: 1f, portalBaseStrength: 250f,
                portalDamageFactor: 0.75f, areaSummonCount: 4, areaSummonDuration: 2f, areaSummonSpacing: 0.5f);
            Assert.True(f.Port.Acquire(f.Owner, f.Target, Pr201, tuning).Published);
            Assert.True(f.Port.SynchronizePR201Portal(portal, PR201PortalFields.All));
            int calls = f.Runtime.Calls.Count;
            int writes = f.Runtime.PR201PortalWriteMasks.Count;

            PrayerRuntimeApplyResult repeated = f.Port.Acquire(f.Owner, f.Target, Pr201, tuning);

            Assert.Equal(PrayerRuntimeApplyResult.AlreadyAppliedResult, repeated);
            Assert.True(repeated.AlreadyApplied);
            Assert.Equal(calls, f.Runtime.Calls.Count);
            Assert.Equal(writes, f.Runtime.PR201PortalWriteMasks.Count);
            Assert.Equal(1, f.Runtime.PR201PortalReadCount);
            Assert.Equal(1, f.Runtime.PR201PlacementReadCount);
            Assert.True(f.Port.Release(f.Owner).Restored);
        }

        [Fact]
        public void SameOwnerUpdateTakesEffectAtNextNativeReadsAndOmittedFieldsReturnToOriginal()
        {
            Fixture f = CreateFixture();
            FakePR201Portal portal = f.Runtime.InstallPR201Portal();
            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(
                portalBaseStrength: 250f,
                portalDamageFactor: 0.75f,
                areaSummonCount: 4,
                areaSummonSpacing: 0.5f));
            f.Port.SynchronizePR201Portal(portal, PR201PortalFields.All);
            Assert.Equal(250f, portal.BaseStrength);
            Assert.Equal(4, portal.AreaCount);
            Assert.Equal(0.5f, portal.AreaSpacing);

            PrayerRuntimeApplyResult updated = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr201,
                Tuning(portalBaseStrength: 300f, areaSummonDuration: 2f));

            Assert.True(updated.Published);
            Assert.False(updated.AlreadyApplied);
            Assert.Equal(250f, portal.BaseStrength);
            Assert.Equal(4, portal.AreaCount);
            Assert.Equal(0.5f, portal.AreaSpacing);
            Assert.Equal(0.5f, f.Port.ResolvePR201PortalDamageFactor());

            Assert.True(f.Port.SynchronizePR201Portal(portal, PR201PortalFields.All));
            Assert.Equal(300f, portal.BaseStrength);
            Assert.Equal(12, portal.AreaCount);
            Assert.Equal(2f, portal.AreaDuration);
            Assert.Equal(1f, portal.AreaSpacing);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(200f, portal.BaseStrength);
            Assert.Equal(12, portal.AreaCount);
            Assert.Equal(1f, portal.AreaDuration);
            Assert.Equal(1f, portal.AreaSpacing);
        }

        [Fact]
        public void NarrowingNumericPublicationToAnIndependentGateReconcilesNativeStateOnNextReads()
        {
            Fixture f = CreateFixture();
            FakePR201Portal portal = f.Runtime.InstallPR201Portal();
            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(
                portalBaseStrength: 250f, portalDamageFactor: 0.75f, areaSummonCount: 4, areaSummonDuration: 2f));
            f.Port.SynchronizePR201Portal(portal, PR201PortalFields.All);
            Assert.Equal(250f, portal.BaseStrength);
            Assert.Equal(4, portal.AreaCount);

            PrayerRuntimeApplyResult narrowed = f.Port.Acquire(
                f.Owner, f.Target, Pr201, Tuning(gate: false));

            Assert.True(narrowed.Published);
            Assert.False(narrowed.AlreadyApplied);
            Assert.False(f.Port.PR201UnequipPortalDisposalOverride ?? true);
            Assert.True(f.Port.ResolvePR201EquippedForUnequipCheck(false));
            Assert.NotNull(f.Port.PR201PortalOverride);
            Assert.False(f.Port.PR201PortalOverride.HasAnyValue);
            Assert.Equal(0.5f, f.Port.ResolvePR201PortalDamageFactor());
            Assert.Equal(1, f.Port.PR201PortalOwnerCount);

            Assert.True(f.Port.SynchronizePR201Portal(portal, PR201PortalFields.All));
            Assert.Equal(200f, portal.BaseStrength);
            Assert.Equal(12, portal.AreaCount);
            Assert.Equal(1f, portal.AreaDuration);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Null(f.Port.PR201UnequipPortalDisposalOverride);
            Assert.False(f.Port.ResolvePR201EquippedForUnequipCheck(false));
        }

        [Fact]
        public void NumericAndGateInputsCoexistAndOmittedGateClearsOnNumericReapply()
        {
            Fixture f = CreateFixture();
            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(portalBaseStrength: 250f, gate: false));

            Assert.False(f.Port.PR201UnequipPortalDisposalOverride ?? true);
            Assert.True(f.Port.ResolvePR201EquippedForUnequipCheck(false));
            Assert.Equal(250f, f.Port.PR201PortalOverride.BaseStrength);

            PrayerRuntimeApplyResult numericOnly = f.Port.Acquire(
                f.Owner, f.Target, Pr201, Tuning(portalBaseStrength: 260f));

            Assert.True(numericOnly.Published);
            Assert.False(numericOnly.AlreadyApplied);
            Assert.Null(f.Port.PR201UnequipPortalDisposalOverride);
            Assert.False(f.Port.ResolvePR201EquippedForUnequipCheck(false));
            Assert.Equal(260f, f.Port.PR201PortalOverride.BaseStrength);
            Assert.True(f.Port.Release(f.Owner).Restored);
        }

        [Fact]
        public void AnotherOwnerCannotReplaceAPublishedPR201Binding()
        {
            Fixture f = CreateFixture();
            FakePR201Portal portal = f.Runtime.InstallPR201Portal();
            var other = new object();
            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(portalBaseStrength: 250f));
            int calls = f.Runtime.Calls.Count;

            PrayerRuntimeApplyResult conflict = f.Port.Acquire(
                other, f.Target, Pr201, Tuning(portalBaseStrength: 999f, portalDamageFactor: 2f));

            Assert.True(conflict.Rejected);
            Assert.Equal(250f, f.Port.PR201PortalOverride.BaseStrength);
            Assert.Equal(calls, f.Runtime.Calls.Count);
            Assert.True(f.Port.SynchronizePR201Portal(portal, PR201PortalFields.BaseStrength));
            Assert.Equal(250f, portal.BaseStrength);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(200f, portal.BaseStrength);
        }

        [Fact]
        public void OtherPrayerPublicationsNeverReadOrWritePR201PlacementOrPortals()
        {
            Fixture f = CreateFixture(isPrayer: true);
            f.Runtime.InstallSwordController();
            FakeItemTarget pr04 = new FakeItemTarget("PR04", true);
            FakeItemTarget pr08 = new FakeItemTarget("PR08", true);
            FakePR201Portal portal = f.Runtime.InstallPR201Portal();
            f.Port.Acquire(f.Owner, pr04, "PR04", new PrayerRuntimeTuning
            {
                pr04 = new PR04PrayerRuntimeTuning { equippedSwordLifeDrainCoefficient = 12f },
            });
            f.Port.Acquire(f.Owner, pr08, "PR08", new PrayerRuntimeTuning
            {
                pr08 = new PR08PrayerRuntimeTuning { radius = 4f },
            });

            Assert.False(f.Port.SynchronizePR201Portal(portal, PR201PortalFields.All));
            Assert.False(f.Port.TryBeginPR201PlacementRead(f.Target));
            Assert.Equal(0.5f, f.Port.ResolvePR201PortalDamageFactor());
            Assert.Equal(200f, portal.BaseStrength);
            Assert.Equal(3f, f.Target.VerticalOffset);
            Assert.Empty(f.Runtime.PR201PortalWriteMasks);
            Assert.Empty(f.Runtime.PR201PlacementWriteMasks);
            Assert.Equal(0, f.Runtime.PR201PortalReadCount);
            Assert.Equal(0, f.Runtime.PR201PlacementReadCount);
            Assert.Equal(0, f.Port.PR201PortalOwnerCount);
            Assert.Equal(12f, f.Port.PR04EquippedSwordLifeDrainOverride ?? 0f);
            Assert.Equal(4f, f.Port.PR08ShieldSystemOverride.Radius);
            Assert.True(f.Port.Release(f.Owner).Restored);
        }

        [Fact]
        public void PlacementProjectsOnlyForTheBoundPR201TargetAndRestoresAfterTheNativeRead()
        {
            Fixture f = CreateFixture();
            var anotherPr201 = new FakeItemTarget(Pr201, true);
            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(verticalOffset: -2.5f, horizontalOffset: -1f));
            Assert.Equal(1, f.Runtime.PR201PlacementReadCount);
            Assert.Equal(3f, f.Target.VerticalOffset);
            Assert.False(f.Port.TryBeginPR201PlacementRead(anotherPr201));
            Assert.Equal(3f, anotherPr201.VerticalOffset);
            Assert.Equal(2f, anotherPr201.HorizontalOffset);

            Assert.True(f.Port.TryBeginPR201PlacementRead(f.Target));
            Assert.Equal(-2.5f, f.Target.VerticalOffset);
            Assert.Equal(-1f, f.Target.HorizontalOffset);
            Assert.Equal(6.5f, NativeEquivalentPortalPositionX(f.Target, orientationRight: true));
            Assert.Equal(4.5f, NativeEquivalentPortalPositionX(f.Target, orientationRight: false));
            Assert.Equal(3f, anotherPr201.VerticalOffset);
            Assert.Equal(2f, anotherPr201.HorizontalOffset);
            f.Port.EndPR201PlacementRead();

            Assert.Equal(3f, f.Target.VerticalOffset);
            Assert.Equal(2f, f.Target.HorizontalOffset);
            Assert.Equal(new[]
            {
                PR201PlacementFields.VerticalOffset | PR201PlacementFields.HorizontalOffset,
            }, f.Runtime.PR201PlacementWriteMasks);
            Assert.Equal(new[]
            {
                PR201PlacementFields.VerticalOffset | PR201PlacementFields.HorizontalOffset,
            }, f.Runtime.PR201PlacementRestoreMasks);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Empty(f.Runtime.PR201PlacementRestoreMasks.Skip(1));
        }

        [Fact]
        public void PartialPlacementOverrideLeavesTheOmittedOffsetUntouchedAndReleaseRestoresOnlyItsMask()
        {
            Fixture f = CreateFixture();
            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(horizontalOffset: 6f));
            Assert.True(f.Port.TryBeginPR201PlacementRead(f.Target));
            Assert.Equal(3f, f.Target.VerticalOffset);
            Assert.Equal(6f, f.Target.HorizontalOffset);
            f.Port.EndPR201PlacementRead();
            Assert.Equal(3f, f.Target.VerticalOffset);
            Assert.Equal(2f, f.Target.HorizontalOffset);
            Assert.Equal(new[] { PR201PlacementFields.HorizontalOffset }, f.Runtime.PR201PlacementWriteMasks);
            Assert.Equal(new[] { PR201PlacementFields.HorizontalOffset }, f.Runtime.PR201PlacementRestoreMasks);
        }

        [Fact]
        public void ReleasingDuringAnOpenPlacementReadRestoresOnceAndFinalizerIsANoOp()
        {
            Fixture f = CreateFixture();
            FakePR201Portal portal = f.Runtime.InstallPR201Portal();
            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(
                verticalOffset: -2f, horizontalOffset: -1f, portalBaseStrength: 260f));
            f.Port.SynchronizePR201Portal(portal, PR201PortalFields.BaseStrength);
            Assert.True(f.Port.TryBeginPR201PlacementRead(f.Target));
            Assert.Equal(-2f, f.Target.VerticalOffset);
            Assert.Equal(260f, portal.BaseStrength);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.Restored);
            Assert.Equal(3f, f.Target.VerticalOffset);
            Assert.Equal(2f, f.Target.HorizontalOffset);
            Assert.Equal(200f, portal.BaseStrength);
            Assert.Single(f.Runtime.PR201PlacementRestoreMasks);
            f.Port.EndPR201PlacementRead();
            Assert.Single(f.Runtime.PR201PlacementRestoreMasks);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void LostPlacementTargetDuringTheReadRestoresNothingAndLeavesAPendingDiagnostic()
        {
            Fixture f = CreateFixture();
            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(verticalOffset: -2f));
            Assert.True(f.Port.TryBeginPR201PlacementRead(f.Target));
            Assert.Equal(-2f, f.Target.VerticalOffset);
            f.Target.Alive = false;

            f.Port.EndPR201PlacementRead();

            Assert.Empty(f.Runtime.PR201PlacementRestoreMasks);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("placement offsets", diagnostic);
            Assert.Null(f.Port.PR201PortalOverride);
            Assert.False(f.Port.TryBeginPR201PlacementRead(f.Target));
        }

        [Fact]
        public void LostPortalAtTheNextNativeReadIsDiagnosedAndCannotBeRestored()
        {
            Fixture f = CreateFixture();
            FakePR201Portal lost = f.Runtime.InstallPR201Portal();
            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(portalBaseStrength: 320f, areaSummonCount: 5));
            Assert.True(f.Port.SynchronizePR201Portal(lost, PR201PortalFields.All));
            Assert.Equal(320f, lost.BaseStrength);
            f.Runtime.DestroyPR201Portal(lost);

            Assert.False(f.Port.SynchronizePR201Portal(lost, PR201PortalFields.All));
            Assert.Equal(0, f.Port.PR201PortalOwnerCount);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("generated portal owner", diagnostic);
            Assert.Empty(f.Runtime.PR201PortalRestoreMasks);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.Equal(320f, lost.BaseStrength);
        }

        [Fact]
        public void LostPortalAtReleaseIsDiagnosedWhileAnotherLivePortalStillRestores()
        {
            Fixture f = CreateFixture();
            FakePR201Portal lost = f.Runtime.InstallPR201Portal(200f, 12, 1f, 1f);
            FakePR201Portal live = f.Runtime.InstallPR201Portal(150f, 8, 2f, 0.5f);
            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(portalBaseStrength: 300f));
            f.Port.SynchronizePR201Portal(lost, PR201PortalFields.BaseStrength);
            f.Port.SynchronizePR201Portal(live, PR201PortalFields.BaseStrength);
            f.Runtime.DestroyPR201Portal(lost);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.Equal(150f, live.BaseStrength);
            Assert.Equal(300f, lost.BaseStrength);
            Assert.Equal(0, f.Port.PR201PortalOwnerCount);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.Single(f.Runtime.Diagnostics);
            Assert.Equal(new[] { PR201PortalFields.BaseStrength }, f.Runtime.PR201PortalRestoreMasks);
        }

        [Fact]
        public void ReplacementLivePortalCanBeCapturedAfterALossWhilePendingIsRetained()
        {
            Fixture f = CreateFixture();
            FakePR201Portal lost = f.Runtime.InstallPR201Portal();
            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(portalBaseStrength: 280f));
            f.Port.SynchronizePR201Portal(lost, PR201PortalFields.BaseStrength);
            f.Runtime.DestroyPR201Portal(lost);
            Assert.False(f.Port.SynchronizePR201Portal(lost, PR201PortalFields.BaseStrength));

            FakePR201Portal replacement = f.Runtime.InstallPR201Portal(175f, 9, 1.5f, 1f);
            Assert.True(f.Port.SynchronizePR201Portal(replacement, PR201PortalFields.BaseStrength));
            Assert.Equal(280f, replacement.BaseStrength);
            Assert.Equal(1, f.Port.PR201PortalOwnerCount);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(175f, replacement.BaseStrength);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.Single(f.Runtime.Diagnostics);
        }

        [Fact]
        public void LostPlacementTargetAtReleaseLeavesPendingDiagnosticsAfterLivePortalRestores()
        {
            Fixture f = CreateFixture();
            FakePR201Portal portal = f.Runtime.InstallPR201Portal();
            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(verticalOffset: -1f, portalBaseStrength: 260f));
            f.Port.SynchronizePR201Portal(portal, PR201PortalFields.BaseStrength);
            Assert.True(f.Port.TryBeginPR201PlacementRead(f.Target));
            f.Target.Alive = false;

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.Equal(200f, portal.BaseStrength);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("placement offsets", diagnostic);
        }

        [Fact]
        public void RecreatedTargetForgetsTheOldBindingRestoresItsLivePortalAndScopesNewOffsetsToNewTarget()
        {
            Fixture f = CreateFixture();
            FakePR201Portal portal = f.Runtime.InstallPR201Portal();
            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(
                verticalOffset: -3f, portalBaseStrength: 270f));
            f.Port.SynchronizePR201Portal(portal, PR201PortalFields.BaseStrength);
            Assert.Equal(270f, portal.BaseStrength);

            f.Port.ForgetForRecreatedTarget(f.Owner);

            Assert.Equal(200f, portal.BaseStrength);
            Assert.Equal(0, f.Port.PR201PortalOwnerCount);
            Assert.Null(f.Port.PR201PortalOverride);
            Assert.False(f.Port.TryBeginPR201PlacementRead(f.Target));
            Assert.Equal(3f, f.Target.VerticalOffset);
            Assert.Empty(f.Runtime.Diagnostics);

            // Native target removal disposes the old generated portal before the replacement
            // PrayerMiriam instantiates its own portal. Model that Unity object loss explicitly.
            f.Runtime.DestroyPR201Portal(portal);
            var recreated = new FakeItemTarget(Pr201, true) { VerticalOffset = 8f, HorizontalOffset = 4f };
            PrayerRuntimeApplyResult reacquired = f.Port.Acquire(f.Owner, recreated, Pr201, Tuning(
                verticalOffset: -5f, horizontalOffset: -2f, portalBaseStrength: 310f));
            Assert.True(reacquired.Published, string.Join(" | ", f.Runtime.Diagnostics));
            Assert.False(f.Port.TryBeginPR201PlacementRead(f.Target));
            Assert.True(f.Port.TryBeginPR201PlacementRead(recreated));
            Assert.Equal(-5f, recreated.VerticalOffset);
            Assert.Equal(-2f, recreated.HorizontalOffset);
            f.Port.EndPR201PlacementRead();
            Assert.Equal(8f, recreated.VerticalOffset);
            Assert.Equal(4f, recreated.HorizontalOffset);
            Assert.Equal(3f, f.Target.VerticalOffset);
            Assert.False(f.Port.SynchronizePR201Portal(portal, PR201PortalFields.BaseStrength));
            FakePR201Portal recreatedPortal = f.Runtime.InstallPR201Portal();
            Assert.True(f.Port.SynchronizePR201Portal(recreatedPortal, PR201PortalFields.BaseStrength));
            Assert.Equal(310f, recreatedPortal.BaseStrength);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(200f, recreatedPortal.BaseStrength);
        }

        [Fact]
        public void PR201PortalRoutesNeverTouchUnrelatedNativePortalFields()
        {
            Fixture f = CreateFixture();
            FakePR201Portal portal = f.Runtime.InstallPR201Portal();
            f.Port.Acquire(f.Owner, f.Target, Pr201, Tuning(portalBaseStrength: 260f));
            Assert.True(f.Port.SynchronizePR201Portal(portal, PR201PortalFields.BaseStrength));
            Assert.Equal(260f, portal.BaseStrength);
            Assert.Equal(12, portal.AreaCount);
            Assert.Equal(1f, portal.AreaDuration);
            Assert.Equal(1f, portal.AreaSpacing);
            Assert.Equal(3f, f.Target.VerticalOffset);
            Assert.Equal(2f, f.Target.HorizontalOffset);
            Assert.Equal(new[] { PR201PortalFields.BaseStrength }, f.Runtime.PR201PortalWriteMasks);
            Assert.Empty(f.Runtime.PR201PlacementWriteMasks);
        }

        private static float NativeEquivalentHit(
            FakePR201Portal portal,
            PrayerRuntimeStatePort port,
            float sharedPenitentDamageMultiplierFinal)
        {
            // CreateHit computes portalStats.Strength.Final * shared Penitent multiplier * factor.
            // With no bonuses Final equals Base, and the shared multiplier is supplied unchanged.
            return PrayerRuntimeGates.ComputePR201PortalHitDamage(
                portal.BaseStrength,
                sharedPenitentDamageMultiplierFinal,
                port.ResolvePR201PortalDamageFactor());
        }

        private static float[] SimulateNativeAreaSummoning(
            FakePR201Portal portal,
            float frameDelta,
            float normalizedCurve)
        {
            // Mirrors BossAreaSummonAttack.SummonAreasCoroutine with a fixed curve value, no
            // collision branch and direction +1. Spawn cadence is one InstantiateArea at most per
            // frame while the native ratio is at or below the normalized curve value.
            int currentTotalAreas = portal.AreaCount;
            float currentSpacing = portal.AreaSpacing;
            float lastPoint = 2f;
            float counter = 0f;
            int areasSummoned = 0;
            var spawned = new List<float>();
            while (counter < portal.AreaDuration)
            {
                if ((float)areasSummoned / currentTotalAreas <= normalizedCurve)
                {
                    spawned.Add(lastPoint);
                    areasSummoned++;
                    lastPoint += currentSpacing;
                }
                counter += frameDelta;
            }
            return spawned.ToArray();
        }

        private static float NativeEquivalentPortalPositionX(FakeItemTarget prayer, bool orientationRight)
        {
            // PrayerMiriam.CalculateTargetPosition starts at Penitent.x plus signed hOffest.
            const float penitentX = 5.5f;
            return penitentX + (orientationRight ? -prayer.HorizontalOffset : prayer.HorizontalOffset);
        }

        private static Fixture CreateFixture(string nativeId = Pr201, bool isPrayer = true)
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
            float? verticalOffset = null,
            float? horizontalOffset = null,
            float? portalBaseStrength = null,
            float? portalDamageFactor = null,
            int? areaSummonCount = null,
            float? areaSummonDuration = null,
            float? areaSummonSpacing = null,
            bool? gate = null)
        {
            return new PrayerRuntimeTuning
            {
                pr201 = new PR201PrayerRuntimeTuning
                {
                    unequipPortalDisposalEnabled = gate,
                    verticalOffset = verticalOffset,
                    horizontalOffset = horizontalOffset,
                    portalBaseStrength = portalBaseStrength,
                    portalDamageFactor = portalDamageFactor,
                    areaSummonCount = areaSummonCount,
                    areaSummonDuration = areaSummonDuration,
                    areaSummonSpacing = areaSummonSpacing,
                },
            };
        }

        private static PrayerRuntimeTuning TuningZero()
        {
            return Tuning(
                verticalOffset: 0f,
                horizontalOffset: 0f,
                portalBaseStrength: 0f,
                portalDamageFactor: 0f,
                areaSummonCount: 0,
                areaSummonDuration: 0f,
                areaSummonSpacing: 0f);
        }

        private static PrayerRuntimeTuning TuningForField(string field, object value)
        {
            switch (field)
            {
                case "verticalOffset": return Tuning(verticalOffset: (float)value);
                case "horizontalOffset": return Tuning(horizontalOffset: (float)value);
                case "portalBaseStrength": return Tuning(portalBaseStrength: (float)value);
                case "portalDamageFactor": return Tuning(portalDamageFactor: (float)value);
                case "areaSummonCount": return Tuning(areaSummonCount: (int)value);
                case "areaSummonDuration": return Tuning(areaSummonDuration: (float)value);
                case "areaSummonSpacing": return Tuning(areaSummonSpacing: (float)value);
                default: throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown PR201 field.");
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
