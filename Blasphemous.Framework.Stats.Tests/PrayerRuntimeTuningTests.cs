using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.Linq;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers the typed runtime-tuning section of an inventory item patch and its integration
    /// with the existing applier and item pass. The fake hosts prove the wiring and lifecycle;
    /// the native Harmony branch is recorded as pending in-game evidence.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class PrayerRuntimeTuningTests
    {
        private const string Pr04 = "PR04";

        [Fact]
        public void OmittedRuntimeTuningIsAbsentFromTheItemPatchAndRoundTripsAsNull()
        {
            string json = Serialize(new InventoryItemData(Pr04));
            JObject root = JObject.Parse(json);

            Assert.Equal(Pr04, root.Value<string>("itemId"));
            Assert.Null(root["runtimeTuning"]);

            InventoryItemData readBack = ReadBack(json);
            Assert.Equal(Pr04, readBack.itemId);
            Assert.Null(readBack.runtimeTuning);
        }

        [Fact]
        public void SerializedExplicitZeroAndPositiveCoefficientsRoundTripInsideTheSameItemPatch()
        {
            AssertRoundTrips(0f);
            AssertRoundTrips(0.75f);
        }

        [Fact]
        public void ExplicitNullCoefficientInJsonRoundTripsAsOmittedWhileTheEmptySectionsRemainTyped()
        {
            const string json =
                "{\"itemId\":\"PR04\",\"runtimeTuning\":{\"pr04\":{\"equippedSwordLifeDrainCoefficient\":null}}}";

            InventoryItemData data = ReadBack(json);

            Assert.NotNull(data.runtimeTuning);
            Assert.NotNull(data.runtimeTuning.pr04);
            Assert.Null(data.runtimeTuning.pr04.equippedSwordLifeDrainCoefficient);
        }

        [Fact]
        public void SerializedInvalidCoefficientSurvivesRoundTripForDiagnosisInsteadOfBecomingAnOverride()
        {
            foreach (float invalid in new[] { -0.25f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                InventoryItemData data = RoundTrip(new InventoryItemData(Pr04) { runtimeTuning = Tuning(invalid) });
                RuntimeFixture f = CreateRuntimeFixture();

                Assert.Equal(invalid, data.runtimeTuning.pr04.equippedSwordLifeDrainCoefficient.GetValueOrDefault(123f));
                PrayerRuntimeApplyResult result = f.Port.Acquire(
                    new object(), f.Target, data.itemId, data.runtimeTuning);

                Assert.True(result.Rejected);
                Assert.False(result.Published);
                Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
                Assert.Empty(f.Runtime.Calls);
                Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
                string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                Assert.Contains("PR04", diagnostic);
                Assert.Contains("equipped-sword Life-drain coefficient", diagnostic);
                Assert.Contains("must be a finite, non-negative number", diagnostic);
            }
        }

        [Fact]
        public void UnknownRuntimeTuningSectionSurvivesDeserializationAndIsDiagnosedWithoutPublishing()
        {
            InventoryItemData data = WithExtraRuntimeMember(
                new JProperty("pr999", new JObject(new JProperty("unused", true))));
            RuntimeFixture f = CreateRuntimeFixture();

            Assert.Equal(0.5f, data.runtimeTuning.pr04.equippedSwordLifeDrainCoefficient);
            PrayerRuntimeApplyResult result = f.Port.Acquire(
                new object(), f.Target, data.itemId, data.runtimeTuning);

            Assert.True(result.Rejected);
            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Empty(f.Runtime.Calls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR04", diagnostic);
            Assert.Contains("unsupported runtime tuning section(s) `pr999`", diagnostic);
            Assert.Contains("never remapped", diagnostic);
        }

        [Fact]
        public void UnknownPR04RuntimeFieldSurvivesDeserializationAndIsDiagnosedWithoutPublishing()
        {
            InventoryItemData data = WithExtraPR04Member(
                new JProperty("drainScale", 2.0f));
            RuntimeFixture f = CreateRuntimeFixture();

            Assert.Equal(0.5f, data.runtimeTuning.pr04.equippedSwordLifeDrainCoefficient);
            PrayerRuntimeApplyResult result = f.Port.Acquire(
                new object(), f.Target, data.itemId, data.runtimeTuning);

            Assert.True(result.Rejected);
            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Empty(f.Runtime.Calls);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR04", diagnostic);
            Assert.Contains("unsupported PR04 runtime tuning field(s) `drainScale`", diagnostic);
            Assert.Contains("never remapped", diagnostic);
        }

        [Fact]
        public void RuntimeTuningAlonePublishesExplicitZeroWithoutAttachingAComponentOrActivatingPrayerHitSpec()
        {
            RuntimeFixture f = CreateRuntimeFixture();
            InventoryItemData data = RoundTrip(new InventoryItemData(Pr04)
            {
                runtimeTuning = Tuning(0f),
            });
            InventoryItemStatsPatch patch = CreatePatch("runtime-only", data);
            f.Session.Register(patch);
            f.Session.SetActive(patch, true);

            f.Session.RunItemPass();

            Assert.True(f.Session.IsApplied(patch));
            Assert.True(f.Session.GetApplier(data).IsApplied);
            Assert.True(f.Port.PR04EquippedSwordLifeDrainOverride.HasValue);
            Assert.Equal(0f, f.Port.PR04EquippedSwordLifeDrainOverride ?? -1f);
            Assert.Empty(f.Target.Components);
            Assert.False(f.Session.PrayerSpec.PR03.IsActive());
            Assert.False(f.Session.PrayerSpec.PR07.IsActive());
            Assert.False(f.Session.PrayerSpec.PR09.IsActive());
            Assert.False(f.Session.PrayerSpec.PR12.IsActive());
            Assert.False(f.Session.PrayerSpec.PR14.IsActive());

            // The native PR04 equipped-sword branch sees an explicit supplied zero.
            Assert.True(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.Equal(0f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Equal(0f, 100f * f.Controller.LifeDrainedByPrayerUse * 100f);
            f.Port.EndPR04EquippedSwordDrainRead();
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);

            f.Session.Deactivate(patch);

            Assert.False(f.Session.GetApplier(data).IsApplied);
            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void RuntimeTuningCoexistsWithGenericAttachmentAndPrayerHitSpecContribution()
        {
            RuntimeFixture f = CreateRuntimeFixture();
            InventoryItemData data = RoundTrip(new InventoryItemData(Pr04)
            {
                runtimeTuning = Tuning(0.75f),
                effectAdditions =
                [
                    new PenitentDivineLightEffectValues { totalPrayerDuration = 2f },
                ],
            });
            InventoryItemStatsPatch patch = CreatePatch("drain-and-values", data);
            f.Session.Register(patch);
            f.Session.SetActive(patch, true);

            f.Session.RunItemPass();

            FakeItemComponent addition = Assert.Single(f.Target.Components.Where(x => !x.Destroyed));
            Assert.Equal(typeof(PenitentDivineLightEffect), addition.ScriptType);
            Assert.IsType<PenitentDivineLightEffectValues>(addition.AppliedValues);
            Assert.Equal(2f, f.Session.PrayerSpec.PR09TotalPrayerDuration);
            Assert.True(f.Session.PrayerSpec.PR09.IsActive());
            Assert.False(f.Session.PrayerSpec.PR07.IsActive());
            Assert.True(f.Session.IsApplied(patch));
            Assert.Equal(0.75f, f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);

            // Only the transient PR04 read scope observes the override; other consumers read vanilla.
            Assert.True(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.Equal(0.75f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Equal(7500f, 100f * f.Controller.LifeDrainedByPrayerUse * 100f);
            f.Port.EndPR04EquippedSwordDrainRead();
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Equal(2500f, 100f * f.Controller.LifeDrainedByPrayerUse * 100f);
            Assert.Equal(0.75f, f.Port.PR04EquippedSwordLifeDrainOverride);

            f.Session.Deactivate(patch);

            Assert.False(f.Session.GetApplier(data).IsApplied);
            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            Assert.DoesNotContain(f.Target.Components, x => !x.Destroyed);
            Assert.False(f.Session.PrayerSpec.PR09.IsActive());
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void NonPrayerTargetDiagnosesRuntimeTuningWhileItsGenericAdditionStillApplies()
        {
            const string itemId = "RB01";
            RuntimeFixture f = CreateRuntimeFixture(itemId, isPrayer: false);
            InventoryItemData data = RoundTrip(new InventoryItemData(itemId)
            {
                runtimeTuning = Tuning(0.75f),
                effectAdditions =
                [
                    new PenitentDivineLightEffectValues { totalPrayerDuration = 2f },
                ],
            });
            InventoryItemStatsPatch patch = CreatePatch("non-prayer", data);
            f.Session.Register(patch);
            f.Session.SetActive(patch, true);

            f.Session.RunItemPass();

            Assert.True(f.Session.IsApplied(patch));
            Assert.Contains(f.Target.Components, x => !x.Destroyed && x.ScriptType == typeof(PenitentDivineLightEffect));
            Assert.True(f.Session.PrayerSpec.PR09.IsActive());
            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Empty(f.Runtime.Calls);
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains(itemId, diagnostic);
            Assert.Contains("valid only on a native Prayer", diagnostic);

            f.Session.Deactivate(patch);

            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Single(f.Runtime.Diagnostics);
        }

        [Fact]
        public void PrayerThatDoesNotOwnPR04DiagnosesMismatchWithoutRemappingOrDroppingItsOwnAddition()
        {
            const string pr09 = "PR09";
            RuntimeFixture f = CreateRuntimeFixture(pr09, isPrayer: true);
            InventoryItemData data = RoundTrip(new InventoryItemData(pr09)
            {
                runtimeTuning = Tuning(0.75f),
                effectAdditions =
                [
                    new PenitentDivineLightEffectValues { totalPrayerDuration = 2f },
                ],
            });
            InventoryItemStatsPatch patch = CreatePatch("mismatched-owner", data);
            f.Session.Register(patch);
            f.Session.SetActive(patch, true);

            f.Session.RunItemPass();

            Assert.True(f.Session.IsApplied(patch));
            Assert.Contains(f.Target.Components, x => !x.Destroyed && x.ScriptType == typeof(PenitentDivineLightEffect));
            Assert.Equal(2f, f.Session.PrayerSpec.PR09TotalPrayerDuration);
            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Empty(f.Runtime.Calls);
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains(pr09, diagnostic);
            Assert.Contains(Pr04, diagnostic);
            Assert.Contains("equipped-sword Life-drain coefficient", diagnostic);
            Assert.Contains("never remapped", diagnostic);

            f.Session.Deactivate(patch);

            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            Assert.False(f.Session.PrayerSpec.PR09.IsActive());
            Assert.Single(f.Runtime.Diagnostics);
        }

        [Fact]
        public void OnlyTheActiveClaimantPublishesAndTheConflictedOrInactivePatchNeverReadsTheController()
        {
            var conflicts = new List<string>();
            RuntimeFixture f = CreateRuntimeFixture(conflicts: conflicts);
            InventoryItemData firstData = RoundTrip(new InventoryItemData(Pr04) { runtimeTuning = Tuning(0.5f) });
            InventoryItemData secondData = RoundTrip(new InventoryItemData(Pr04) { runtimeTuning = Tuning(0.75f) });
            InventoryItemData inactiveData = RoundTrip(new InventoryItemData(Pr04) { runtimeTuning = Tuning(1.5f) });
            InventoryItemStatsPatch first = CreatePatch("first-drain", firstData);
            InventoryItemStatsPatch second = CreatePatch("second-drain", secondData);
            InventoryItemStatsPatch inactive = CreatePatch("inactive-drain", inactiveData);
            f.Session.Register(first);
            f.Session.Register(second);
            f.Session.Register(inactive);
            f.Session.SetActive(first, true);
            f.Session.SetActive(second, true);

            f.Session.RunItemPass();

            Assert.True(f.Session.IsApplied(first));
            Assert.False(f.Session.IsApplied(second));
            Assert.False(f.Session.IsApplied(inactive));
            Assert.Equal(0.5f, f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(1, f.Runtime.ReadCount);
            Assert.Equal(new[] { "read-drain:0.25" }, f.Runtime.Calls);
            Assert.Empty(f.Runtime.Diagnostics);
            string conflict = Assert.Single(conflicts);
            Assert.Contains("second-drain", conflict);
            Assert.True(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.Equal(0.5f, f.Controller.LifeDrainedByPrayerUse);
            f.Port.EndPR04EquippedSwordDrainRead();
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);

            // Deactivation releases the first claimant before the previously conflicted patch applies.
            f.Session.Deactivate(first);

            Assert.False(f.Session.IsApplied(first));
            Assert.True(f.Session.IsApplied(second));
            Assert.False(f.Session.IsApplied(inactive));
            Assert.Equal(0.75f, f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(2, f.Runtime.ReadCount);
            Assert.Equal("read-drain:0.25", f.Runtime.Calls.Last());
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.True(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.Equal(0.75f, f.Controller.LifeDrainedByPrayerUse);
            f.Port.EndPR04EquippedSwordDrainRead();
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);

            f.Session.Deactivate(second);

            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Equal(2, f.Runtime.ReadCount);
            Assert.False(f.Session.IsApplied(inactive));
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void RecreatedPrayerTargetResetsStaleOwnershipAndCapturesTheNewTargetThroughTheApplier()
        {
            RuntimeFixture f = CreateRuntimeFixture();
            InventoryItemData data = RoundTrip(new InventoryItemData(Pr04) { runtimeTuning = Tuning(0.75f) });
            var applier = new ItemPatchApplier(data, f.Items, f.Port);

            Assert.True(applier.Apply());
            Assert.Equal(0.75f, f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(1, f.Runtime.ReadCount);
            FakeSwordController oldController = f.Controller;

            f.Items.RemoveTarget(Pr04);
            FakeItemTarget replacementTarget = f.Items.AddTarget(Pr04, isPrayer: true);
            // The live controller is retained across the inventory recreation; its vanilla
            // coefficient is different from the original captured value.
            f.Controller.LifeDrainedByPrayerUse = 0.4f;

            Assert.True(applier.Apply());

            Assert.NotSame(f.Target, replacementTarget);
            Assert.Equal(2, f.Runtime.ReadCount);
            Assert.Equal("read-drain:0.4", f.Runtime.Calls.Last());
            Assert.Equal(0.75f, f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Same(f.Controller, oldController);
            // The new capture owns 0.4; the stale 0.25 capture is never restored over it.
            Assert.Equal(0.4f, oldController.LifeDrainedByPrayerUse);
            Assert.Equal(0.4f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.False(f.Port.HasPendingRestoration);
            Assert.True(f.Port.TryBeginPR04EquippedSwordDrainRead());
            Assert.Equal(0.75f, oldController.LifeDrainedByPrayerUse);
            Assert.Equal(0.75f, f.Controller.LifeDrainedByPrayerUse);
            f.Port.EndPR04EquippedSwordDrainRead();
            Assert.Equal(0.4f, f.Controller.LifeDrainedByPrayerUse);

            Assert.True(applier.Revert());

            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(0.4f, oldController.LifeDrainedByPrayerUse);
            Assert.Equal(0.4f, f.Controller.LifeDrainedByPrayerUse);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void LostPrayerTargetOnApplierRevertRestoresTheLiveFieldAndReportsRuntimePending()
        {
            RuntimeFixture f = CreateRuntimeFixture();
            InventoryItemData data = RoundTrip(new InventoryItemData(Pr04) { runtimeTuning = Tuning(0.5f) });
            var applier = new ItemPatchApplier(data, f.Items, f.Port);

            Assert.True(applier.Apply());
            Assert.Equal(0.5f, f.Port.PR04EquippedSwordLifeDrainOverride);
            f.Items.RemoveTarget(Pr04);

            Assert.False(applier.Revert());

            Assert.False(applier.IsApplied);
            Assert.Null(f.Port.PR04EquippedSwordLifeDrainOverride);
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
            Assert.True(f.Port.HasPendingRestoration);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            string recordedDiagnostic = Assert.Single(f.Port.PendingRestorations);
            Assert.Contains("PR04", recordedDiagnostic);
            Assert.Contains("equipped-sword Life-drain coefficient", recordedDiagnostic);
            Assert.Contains("PR04", diagnostic);
            Assert.Contains("equipped-sword Life-drain coefficient", diagnostic);
            Assert.Contains("target is destroyed or replaced", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);

            Assert.False(applier.Revert());
            Assert.Single(f.Runtime.Diagnostics);
            Assert.Equal(1, f.Port.PendingRestorationCount);
        }

        private static void AssertRoundTrips(float coefficient)
        {
            InventoryItemData data = new InventoryItemData(Pr04)
            {
                runtimeTuning = Tuning(coefficient),
            };

            string json = Serialize(data);
            JObject root = JObject.Parse(json);
            JToken section = root["runtimeTuning"]!;
            Assert.NotNull(section);
            Assert.Equal(Pr04, root.Value<string>("itemId"));
            JToken decimals = section["pr04"]!;
            Assert.NotNull(decimals);
            JToken token = decimals["equippedSwordLifeDrainCoefficient"]!;
            Assert.NotNull(token);
            Assert.Equal(coefficient, token.Value<float>());

            InventoryItemData readBack = ReadBack(json);
            Assert.Equal(Pr04, readBack.itemId);
            Assert.NotNull(readBack.runtimeTuning);
            Assert.NotNull(readBack.runtimeTuning.pr04);
            Assert.Equal(
                coefficient,
                readBack.runtimeTuning.pr04.equippedSwordLifeDrainCoefficient.GetValueOrDefault(-1f));
        }

        private static InventoryItemData WithExtraRuntimeMember(JProperty extra)
        {
            string json = Serialize(new InventoryItemData(Pr04) { runtimeTuning = Tuning(0.5f) });
            JObject root = JObject.Parse(json);
            JObject runtime = Assert.IsType<JObject>(root["runtimeTuning"]);
            runtime.Add(extra);
            return ReadBack(root.ToString(Formatting.None));
        }

        private static InventoryItemData WithExtraPR04Member(JProperty extra)
        {
            string json = Serialize(new InventoryItemData(Pr04) { runtimeTuning = Tuning(0.5f) });
            JObject root = JObject.Parse(json);
            JObject runtime = Assert.IsType<JObject>(root["runtimeTuning"]);
            JObject pr04 = Assert.IsType<JObject>(runtime["pr04"]);
            pr04.Add(extra);
            return ReadBack(root.ToString(Formatting.None));
        }

        private static PrayerRuntimeTuning Tuning(float? coefficient)
        {
            return new PrayerRuntimeTuning
            {
                pr04 = new PR04PrayerRuntimeTuning
                {
                    equippedSwordLifeDrainCoefficient = coefficient,
                },
            };
        }

        private static InventoryItemData RoundTrip(InventoryItemData data)
        {
            return ReadBack(Serialize(data));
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

        private static InventoryItemStatsPatch CreatePatch(string name, InventoryItemData data)
        {
            return new InventoryItemStatsPatch
            {
                name = name,
                activeType = BaseStatsPatch.ActiveType.Manually,
                statsPatches = [data],
            };
        }

        private static RuntimeFixture CreateRuntimeFixture(
            string itemId = Pr04,
            bool isPrayer = true,
            List<string> conflicts = null!)
        {
            var items = new FakeItemPatchHost();
            FakeItemTarget target = items.AddTarget(itemId, isPrayer);
            var runtime = new FakePrayerRuntimeHost();
            FakeSwordController controller = runtime.InstallSwordController(0.25f);
            runtime.InstallPR07Controller();
            runtime.InstallPR09Controller();
            var port = new PrayerRuntimeStatePort(runtime);
            var session = new PatchSession
            {
                Host = items,
                PrayerRuntimeState = port,
                IsGameSceneLoaded = () => true,
                ReportConflict = conflicts != null ? (System.Action<string>)conflicts.Add : _ => { },
            };
            return new RuntimeFixture
            {
                Items = items,
                Target = target,
                Runtime = runtime,
                Controller = controller,
                Port = port,
                Session = session,
            };
        }

        private sealed class RuntimeFixture
        {
            internal FakeItemPatchHost Items { get; set; } = null!;
            internal FakeItemTarget Target { get; set; } = null!;
            internal FakePrayerRuntimeHost Runtime { get; set; } = null!;
            internal FakeSwordController Controller { get; set; } = null!;
            internal PrayerRuntimeStatePort Port { get; set; } = null!;
            internal PatchSession Session { get; set; } = null!;
        }
    }
}
