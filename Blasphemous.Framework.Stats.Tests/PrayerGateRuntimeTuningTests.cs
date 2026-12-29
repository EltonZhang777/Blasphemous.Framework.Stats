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
    /// Covers JSON round-tripping and applier lifecycle for the PR201 and PR202 Prayer-ID gates.
    /// Fake hosts prove typed publication and ownership rules; native branch selection and
    /// restoration in Unity remain pending in-game evidence.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class PrayerGateRuntimeTuningTests
    {
        private const string Pr201 = "PR201";
        private const string Pr202 = "PR202";

        [Fact]
        public void OmittedAndEmptyGateSectionsStayBehaviorNeutralAndExplicitNullRoundTripsAsOmitted()
        {
            string omittedJson = Serialize(new InventoryItemData(Pr201));
            Assert.Null(JObject.Parse(omittedJson)["runtimeTuning"]);
            Assert.Null(ReadBack(omittedJson).runtimeTuning);

            string emptyJson = Serialize(new InventoryItemData(Pr202)
            {
                runtimeTuning = new PrayerRuntimeTuning
                {
                    pr201 = new PR201PrayerRuntimeTuning(),
                    pr202 = new PR202PrayerRuntimeTuning(),
                },
            });
            JObject emptyRoot = JObject.Parse(emptyJson);
            JObject runtime = Assert.IsType<JObject>(emptyRoot["runtimeTuning"]);
            JObject pr201Section = Assert.IsType<JObject>(runtime["pr201"]);
            JObject pr202Section = Assert.IsType<JObject>(runtime["pr202"]);
            Assert.Equal("$type", Assert.Single(pr201Section.Properties()).Name);
            Assert.Equal("$type", Assert.Single(pr202Section.Properties()).Name);
            Assert.Contains("PR201PrayerRuntimeTuning", pr201Section["$type"]!.Value<string>());
            Assert.Contains("PR202PrayerRuntimeTuning", pr202Section["$type"]!.Value<string>());

            InventoryItemData emptyReadBack = ReadBack(emptyJson);
            Assert.NotNull(emptyReadBack.runtimeTuning.pr201);
            Assert.Null(emptyReadBack.runtimeTuning.pr201.unequipPortalDisposalEnabled);
            Assert.NotNull(emptyReadBack.runtimeTuning.pr202);
            Assert.Null(emptyReadBack.runtimeTuning.pr202.grabSuppressionEnabled);

            const string explicitNullJson =
                "{\"itemId\":\"PR201\",\"runtimeTuning\":{" +
                "\"pr201\":{\"unequipPortalDisposalEnabled\":null}," +
                "\"pr202\":{\"grabSuppressionEnabled\":null}}}";
            InventoryItemData explicitNull = ReadBack(explicitNullJson);
            Assert.NotNull(explicitNull.runtimeTuning.pr201);
            Assert.Null(explicitNull.runtimeTuning.pr201.unequipPortalDisposalEnabled);
            Assert.NotNull(explicitNull.runtimeTuning.pr202);
            Assert.Null(explicitNull.runtimeTuning.pr202.grabSuppressionEnabled);

            string serializedNull = Serialize(new InventoryItemData(Pr201)
            {
                runtimeTuning = TuningFor(Pr201, null),
            });
            JObject nullRoot = JObject.Parse(serializedNull);
            JObject nullSection = Assert.IsType<JObject>(nullRoot["runtimeTuning"]!["pr201"]);
            Assert.Equal("$type", Assert.Single(nullSection.Properties()).Name);
            Assert.Null(nullSection["unequipPortalDisposalEnabled"]);
            Assert.Null(nullRoot["runtimeTuning"]!["pr202"]);
        }

        [Theory]
        [InlineData(Pr201, true)]
        [InlineData(Pr201, false)]
        [InlineData(Pr202, true)]
        [InlineData(Pr202, false)]
        public void ExplicitTrueAndFalseGateValuesRoundTripInsideTheItemPatch(string itemId, bool enabled)
        {
            InventoryItemData data = new InventoryItemData(itemId)
            {
                runtimeTuning = TuningFor(itemId, enabled),
            };

            string json = Serialize(data);
            JObject root = JObject.Parse(json);
            Assert.Equal(itemId, root.Value<string>("itemId"));
            JObject runtime = Assert.IsType<JObject>(root["runtimeTuning"]);
            string sectionName = itemId == Pr201 ? "pr201" : "pr202";
            string fieldName = itemId == Pr201 ? "unequipPortalDisposalEnabled" : "grabSuppressionEnabled";
            JObject section = Assert.IsType<JObject>(runtime[sectionName]);
            Assert.Equal(enabled, section[fieldName]!.Value<bool>());

            InventoryItemData readBack = ReadBack(json);
            Assert.Equal(itemId, readBack.itemId);
            Assert.NotNull(readBack.runtimeTuning);
            if (itemId == Pr201)
            {
                Assert.NotNull(readBack.runtimeTuning.pr201);
                Assert.Equal(
                    enabled,
                    readBack.runtimeTuning.pr201.unequipPortalDisposalEnabled.GetValueOrDefault(!enabled));
            }
            else
            {
                Assert.NotNull(readBack.runtimeTuning.pr202);
                Assert.Equal(
                    enabled,
                    readBack.runtimeTuning.pr202.grabSuppressionEnabled.GetValueOrDefault(!enabled));
            }
        }

        [Theory]
        [InlineData(Pr201, "pr201", "disposalScale")]
        [InlineData(Pr202, "pr202", "grabScale")]
        public void UnknownGateFieldsSurviveDeserializationAndAreDiagnosedWithoutPublishing(
            string itemId,
            string sectionName,
            string extraField)
        {
            string json = Serialize(new InventoryItemData(itemId)
            {
                runtimeTuning = TuningFor(itemId, true),
            });
            JObject root = JObject.Parse(json);
            JObject runtime = Assert.IsType<JObject>(root["runtimeTuning"]);
            JObject section = Assert.IsType<JObject>(runtime[sectionName]);
            section.Add(new JProperty(extraField, 2));
            InventoryItemData data = ReadBack(root.ToString(Formatting.None));
            RuntimeFixture f = CreateRuntimeFixture(itemId);
            PrayerRuntimeApplyResult result = f.Port.Acquire(
                new object(),
                f.Target,
                data.itemId,
                data.runtimeTuning);

            Assert.True(result.Rejected);
            Assert.False(result.Published);
            Assert.Null(f.Port.PR201UnequipPortalDisposalOverride);
            Assert.Null(f.Port.PR202GrabSuppressionOverride);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains(itemId, diagnostic);
            Assert.Contains(
                $"unsupported {itemId} runtime tuning field(s) `{extraField}`",
                diagnostic);
            Assert.Contains("never remapped", diagnostic);
            Assert.Empty(f.Runtime.Calls);
        }

        [Theory]
        [InlineData(Pr201, true)]
        [InlineData(Pr201, false)]
        [InlineData(Pr202, true)]
        [InlineData(Pr202, false)]
        public void RuntimeGateAlonePublishesWithoutAttachingAComponentOrActivatingPrayerHitSpec(
            string itemId,
            bool enabled)
        {
            RuntimeFixture f = CreateRuntimeFixture(itemId);
            InventoryItemData data = RoundTrip(new InventoryItemData(itemId)
            {
                runtimeTuning = TuningFor(itemId, enabled),
            });
            InventoryItemStatsPatch patch = CreatePatch("gate-runtime-only", data);
            f.Session.Register(patch);
            f.Session.SetActive(patch, true);

            f.Session.RunItemPass();

            Assert.True(f.Session.IsApplied(patch));
            Assert.True(f.Session.GetApplier(data).IsApplied);
            Assert.Empty(f.Target.Components);
            Assert.False(f.Session.PrayerSpec.PR03.IsActive());
            Assert.False(f.Session.PrayerSpec.PR07.IsActive());
            Assert.False(f.Session.PrayerSpec.PR09.IsActive());
            Assert.False(f.Session.PrayerSpec.PR12.IsActive());
            Assert.False(f.Session.PrayerSpec.PR14.IsActive());
            if (itemId == Pr201)
            {
                Assert.Equal(enabled, f.Port.PR201UnequipPortalDisposalOverride ?? !enabled);
                Assert.Null(f.Port.PR202GrabSuppressionOverride);
                Assert.True(f.Port.ResolvePR201EquippedForUnequipCheck(true));
                Assert.Equal(enabled, !f.Port.ResolvePR201EquippedForUnequipCheck(false));
            }
            else
            {
                Assert.Equal(enabled, f.Port.PR202GrabSuppressionOverride ?? !enabled);
                Assert.Null(f.Port.PR201UnequipPortalDisposalOverride);
                Assert.Equal(enabled, f.Port.ResolvePR202EquippedForGrab(true));
                Assert.False(f.Port.ResolvePR202EquippedForGrab(false));
            }
            Assert.Empty(f.Runtime.Calls);
            Assert.Equal(0, f.Runtime.ReadCount);
            Assert.Empty(f.Runtime.Diagnostics);

            f.Session.Deactivate(patch);

            Assert.False(f.Session.GetApplier(data).IsApplied);
            Assert.Null(f.Port.PR201UnequipPortalDisposalOverride);
            Assert.Null(f.Port.PR202GrabSuppressionOverride);
            Assert.True(f.Port.ResolvePR201EquippedForUnequipCheck(true));
            Assert.False(f.Port.ResolvePR201EquippedForUnequipCheck(false));
            Assert.True(f.Port.ResolvePR202EquippedForGrab(true));
            Assert.False(f.Port.ResolvePR202EquippedForGrab(false));
            Assert.Empty(f.Runtime.Calls);
            Assert.Equal(0, f.Runtime.ReadCount);
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Equal(0.25f, f.Controller.LifeDrainedByPrayerUse);
        }

        [Theory]
        [InlineData(Pr201)]
        [InlineData(Pr202)]
        public void InactiveAndConflictedGatePatchesNeverPublishAndDeactivationReleasesTheGate(string itemId)
        {
            var conflicts = new List<string>();
            RuntimeFixture f = CreateRuntimeFixture(itemId, conflicts);
            InventoryItemData firstData = RoundTrip(new InventoryItemData(itemId)
            {
                runtimeTuning = TuningFor(itemId, true),
            });
            InventoryItemData secondData = RoundTrip(new InventoryItemData(itemId)
            {
                runtimeTuning = TuningFor(itemId, false),
            });
            InventoryItemData inactiveData = RoundTrip(new InventoryItemData(itemId)
            {
                runtimeTuning = TuningFor(itemId, true),
            });
            string firstName = "gate-first-" + itemId;
            string secondName = "gate-second-" + itemId;
            string inactiveName = "gate-inactive-" + itemId;
            InventoryItemStatsPatch first = CreatePatch(firstName, firstData);
            InventoryItemStatsPatch second = CreatePatch(secondName, secondData);
            InventoryItemStatsPatch inactive = CreatePatch(inactiveName, inactiveData);
            f.Session.Register(first);
            f.Session.Register(second);
            f.Session.Register(inactive);
            f.Session.SetActive(first, true);
            f.Session.SetActive(second, true);

            f.Session.RunItemPass();

            Assert.True(f.Session.IsApplied(first));
            Assert.False(f.Session.GetApplier(secondData).IsApplied);
            Assert.False(f.Session.GetApplier(inactiveData).IsApplied);
            Assert.True(GateOverride(f.Port, itemId) ?? false);
            string conflict = Assert.Single(conflicts);
            Assert.Contains(secondName, conflict);
            Assert.Contains(itemId, conflict);
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.Empty(f.Runtime.Calls);

            f.Session.Deactivate(first);

            Assert.False(f.Session.GetApplier(firstData).IsApplied);
            Assert.True(f.Session.IsApplied(second));
            Assert.False(f.Session.GetApplier(inactiveData).IsApplied);
            Assert.False(GateOverride(f.Port, itemId) ?? true);
            Assert.Single(conflicts);

            f.Session.Deactivate(second);

            Assert.False(f.Session.GetApplier(secondData).IsApplied);
            Assert.False(f.Session.GetApplier(inactiveData).IsApplied);
            Assert.Null(GateOverride(f.Port, itemId));
            Assert.True(f.Port.ResolvePR201EquippedForUnequipCheck(true));
            Assert.False(f.Port.ResolvePR201EquippedForUnequipCheck(false));
            Assert.True(f.Port.ResolvePR202EquippedForGrab(true));
            Assert.False(f.Port.ResolvePR202EquippedForGrab(false));
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.Empty(f.Runtime.Calls);
        }

        [Theory]
        [InlineData(Pr201)]
        [InlineData(Pr202)]
        public void RejectedGateTuningIsDiagnosedWhileTheSameItemsGenericAdditionStillApplies(string itemId)
        {
            RuntimeFixture f = CreateRuntimeFixture("PR09");
            InventoryItemData data = RoundTrip(new InventoryItemData("PR09")
            {
                runtimeTuning = TuningFor(itemId, false),
                effectAdditions =
                [
                    new PenitentDivineLightEffectValues { totalPrayerDuration = 2f },
                ],
            });
            InventoryItemStatsPatch patch = CreatePatch("mismatched-gate-with-values", data);
            f.Session.Register(patch);
            f.Session.SetActive(patch, true);

            f.Session.RunItemPass();

            Assert.True(f.Session.IsApplied(patch));
            FakeItemComponent addition = Assert.Single(f.Target.Components.Where(x => !x.Destroyed));
            Assert.Equal(typeof(PenitentDivineLightEffect), addition.ScriptType);
            Assert.Equal(2f, f.Session.PrayerSpec.PR09TotalPrayerDuration);
            Assert.True(f.Session.PrayerSpec.PR09.IsActive());
            Assert.Null(f.Port.PR201UnequipPortalDisposalOverride);
            Assert.Null(f.Port.PR202GrabSuppressionOverride);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR09", diagnostic);
            Assert.Contains(itemId, diagnostic);
            Assert.Contains("owned only by native Prayer", diagnostic);
            Assert.Contains("native Prayer ids are never remapped", diagnostic);
            Assert.Empty(f.Runtime.Calls);
        }

        private static bool? GateOverride(PrayerRuntimeStatePort port, string itemId)
        {
            return itemId == Pr201
                ? port.PR201UnequipPortalDisposalOverride
                : port.PR202GrabSuppressionOverride;
        }

        private static PrayerRuntimeTuning TuningFor(string itemId, bool? enabled)
        {
            if (itemId == Pr201)
            {
                return new PrayerRuntimeTuning
                {
                    pr201 = new PR201PrayerRuntimeTuning
                    {
                        unequipPortalDisposalEnabled = enabled,
                    },
                };
            }
            return new PrayerRuntimeTuning
            {
                pr202 = new PR202PrayerRuntimeTuning
                {
                    grabSuppressionEnabled = enabled,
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
            string itemId,
            List<string> conflicts = null!)
        {
            var items = new FakeItemPatchHost();
            FakeItemTarget target = items.AddTarget(itemId, isPrayer: true);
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
