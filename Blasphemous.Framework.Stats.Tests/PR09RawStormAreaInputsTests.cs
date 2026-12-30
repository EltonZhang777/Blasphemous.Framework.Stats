using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.Extensions;
using Blasphemous.Framework.Stats.Patches;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
using Gameplay.GameControllers.Entities;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers PR09's typed storm and generated-area inputs: Values round-trip/nullable omission,
    /// runtime tuning validation and owner diagnostics, the shared raw-area-damage precedence,
    /// explicit hitData masking, and the untouched legacy unscaled fresh-area fallback.
    /// </summary>
    public sealed class PR09RawStormAreaInputsTests
    {
        private const string Pr09 = "PR09";
        private const string AreaState = "generated storm-area damage, tick interval, loop duration and unavoidability";

        [Fact]
        public void StormValuesRoundTripAndOmitNullableInputsWithoutDeadEffectOrPoolMembers()
        {
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
            var values = new PenitentDivineLightEffectValues
            {
                totalPrayerDuration = 4f,
                initialXOffsetScale = 1.25f,
                totalLightningBoltsCount = 6,
                distanceBetweenLightningBolts = 0.75f,
                hitData = new HitPatchData { basePrayerDamage = 25f, prayerBonusEfficiency = 1f },
            };

            JObject json = JObject.Parse(JsonConvert.SerializeObject(values, settings));

            Assert.Equal(4f, json.Value<float>("totalPrayerDuration"));
            Assert.Equal(1.25f, json.Value<float>("initialXOffsetScale"));
            Assert.Equal(6, json.Value<int>("totalLightningBoltsCount"));
            Assert.Equal(0.75f, json.Value<float>("distanceBetweenLightningBolts"));
            Assert.NotNull(json["hitData"]);
            Assert.Null(json["rawDamage"]);
            Assert.Null(json["beansCount"]);
            Assert.Null(json["randMaxX"]);
            Assert.Null(json["randMaxY"]);
            Assert.Null(json["DamageAmount"]);
            Assert.Null(json["damageAmount"]);
            Assert.Null(json["poolSize"]);
            Assert.Null(json["lightningBoltPoolSize"]);

            var readBack = JsonConvert.DeserializeObject<PenitentDivineLightEffectValues>(
                json.ToString(),
                settings)!;
            Assert.Equal(4f, readBack.totalPrayerDuration);
            Assert.Equal(1.25f, readBack.initialXOffsetScale);
            Assert.Equal(6, readBack.totalLightningBoltsCount);
            Assert.Equal(0.75f, readBack.distanceBetweenLightningBolts);
            Assert.Equal(25f, readBack.hitData.basePrayerDamage);
            Assert.Equal(1f, readBack.hitData.prayerBonusEfficiency);

            var omitted = new PenitentDivineLightEffectValues();
            JObject omittedJson = JObject.Parse(JsonConvert.SerializeObject(omitted, settings));
            Assert.Null(omittedJson["totalPrayerDuration"]);
            Assert.Null(omittedJson["initialXOffsetScale"]);
            Assert.Null(omittedJson["totalLightningBoltsCount"]);
            Assert.Null(omittedJson["distanceBetweenLightningBolts"]);
            Assert.Null(omittedJson["hitData"]);
        }

        [Fact]
        public void PoolSizingRemainsDerivedFromAreaCountByTheExistingSafeFormula()
        {
            Assert.Equal(20, new PenitentDivineLightEffectValues().LightningBoltPoolSize);
            Assert.Equal(20, new PenitentDivineLightEffectValues { totalLightningBoltsCount = 0 }.LightningBoltPoolSize);
            Assert.Equal(20, new PenitentDivineLightEffectValues { totalLightningBoltsCount = 6 }.LightningBoltPoolSize);
            Assert.Equal(28, new PenitentDivineLightEffectValues { totalLightningBoltsCount = 10 }.LightningBoltPoolSize);
        }

        [Fact]
        public void PR09TuningSerializesTypedFieldsAndOmittedValuesAreNotWritten()
        {
            string fullJson = Serialize(new InventoryItemData(Pr09)
            {
                runtimeTuning = Tuning(30f, 0.25f, 1.25f, false),
            });
            JToken section = JObject.Parse(fullJson)["runtimeTuning"]!["pr09"]!;
            Assert.Equal(30f, section.Value<float>("damage"));
            Assert.Equal(0.25f, section.Value<float>("timeBetweenTicks"));
            Assert.Equal(1.25f, section.Value<float>("loopSeconds"));
            Assert.False(section.Value<bool>("unavoidable"));

            PR09PrayerRuntimeTuning read = ReadBack(fullJson).runtimeTuning!.pr09!;
            Assert.Equal(30f, read.damage);
            Assert.Equal(0.25f, read.timeBetweenTicks);
            Assert.Equal(1.25f, read.loopSeconds);
            Assert.False(read.unavoidable);

            string partialJson = Serialize(new InventoryItemData(Pr09)
            {
                runtimeTuning = Tuning(damage: 0f, loopSeconds: 0f, unavoidable: false),
            });
            JToken partial = JObject.Parse(partialJson)["runtimeTuning"]!["pr09"]!;
            Assert.Equal(0f, partial.Value<float>("damage"));
            Assert.Equal(0f, partial.Value<float>("loopSeconds"));
            Assert.False(partial.Value<bool>("unavoidable"));
            Assert.Null(partial["timeBetweenTicks"]);

            PR09PrayerRuntimeTuning partialRead = ReadBack(partialJson).runtimeTuning!.pr09!;
            Assert.Equal(0f, partialRead.damage);
            Assert.Equal(0f, partialRead.loopSeconds);
            Assert.False(partialRead.unavoidable);
            Assert.Null(partialRead.timeBetweenTicks);
        }

        [Fact]
        public void PR09TuningOnAnotherPrayerOrNonPrayerIsRejectedWithoutPublishing()
        {
            foreach (var scenario in new[]
            {
                (NativeId: "PR03", IsPrayer: true),
                (NativeId: "RB01", IsPrayer: false),
            })
            {
                var runtime = new FakePrayerRuntimeHost();
                var port = new PrayerRuntimeStatePort(runtime);
                var owner = new object();
                var target = new FakeItemTarget(scenario.NativeId, scenario.IsPrayer);

                PrayerRuntimeApplyResult result = port.Acquire(
                    owner,
                    target,
                    scenario.NativeId,
                    Tuning(30f, 0.25f, 1.25f, false));

                Assert.True(result.Rejected);
                Assert.False(result.Published);
                Assert.Null(port.PR09GeneratedAreaOverride);
                Assert.Equal(0, port.PR09GeneratedAreaOwnerCount);
                Assert.Empty(runtime.Calls);
                Assert.Empty(runtime.RouteCalls);
                string diagnostic = Assert.Single(runtime.Diagnostics);
                if (scenario.IsPrayer)
                {
                    Assert.Contains("PR03", diagnostic);
                    Assert.Contains(Pr09, diagnostic);
                    Assert.Contains(AreaState, diagnostic);
                    Assert.Contains("owned only by native Prayer", diagnostic);
                    Assert.Contains("never remapped", diagnostic);
                }
                else
                {
                    Assert.Contains("RB01", diagnostic);
                    Assert.Contains("runtime tuning is valid only on a native Prayer", diagnostic);
                }
            }
        }

        [Fact]
        public void UnknownPR09FieldsIncludingDeadEffectMembersAndPoolSizeAreRejected()
        {
            const string json =
                "{\"itemId\":\"PR09\",\"runtimeTuning\":{\"pr09\":{\"beansCount\":4,\"randMaxX\":10," +
                "\"randMaxY\":5,\"DamageAmount\":30,\"poolSize\":40}}}";
            InventoryItemData data = ReadBack(json);
            var runtime = new FakePrayerRuntimeHost();
            var port = new PrayerRuntimeStatePort(runtime);

            PrayerRuntimeApplyResult result = port.Acquire(
                new object(),
                new FakeItemTarget(Pr09, true),
                data.itemId,
                data.runtimeTuning);

            Assert.True(result.Rejected);
            Assert.Null(port.PR09GeneratedAreaOverride);
            Assert.Empty(runtime.Calls);
            string diagnostic = Assert.Single(runtime.Diagnostics);
            Assert.Contains("PR09", diagnostic);
            Assert.Contains(
                "unsupported PR09 runtime tuning field(s) `DamageAmount, beansCount, poolSize, randMaxX, randMaxY`",
                diagnostic);
            Assert.Contains("never remapped", diagnostic);
        }

        [Fact]
        public void InvalidPR09NumericInputsAreRejectedWithoutPublishingOrWriting()
        {
            foreach (float invalid in new[] { -0.001f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                foreach (string field in new[] { "damage", "timeBetweenTicks", "loopSeconds" })
                {
                    var runtime = new FakePrayerRuntimeHost();
                    var port = new PrayerRuntimeStatePort(runtime);
                    PrayerRuntimeTuning tuning = field switch
                    {
                        "damage" => Tuning(damage: invalid),
                        "timeBetweenTicks" => Tuning(timeBetweenTicks: invalid),
                        "loopSeconds" => Tuning(loopSeconds: invalid),
                        _ => throw new ArgumentOutOfRangeException(nameof(field)),
                    };

                    PrayerRuntimeApplyResult result = port.Acquire(
                        new object(),
                        new FakeItemTarget(Pr09, true),
                        Pr09,
                        tuning);

                    Assert.True(result.Rejected);
                    Assert.Null(port.PR09GeneratedAreaOverride);
                    Assert.Equal(0, port.PR09GeneratedAreaOwnerCount);
                    Assert.Empty(runtime.Calls);
                    Assert.Empty(runtime.RouteCalls);
                    string diagnostic = Assert.Single(runtime.Diagnostics);
                    Assert.Contains(Pr09, diagnostic);
                    Assert.Contains(AreaState, diagnostic);
                    Assert.Contains(field, diagnostic);
                    Assert.Contains("must be a finite, non-negative number", diagnostic);
                }
            }
        }

        [Fact]
        public void RawAreaDamageIsEffectiveOnlyWithoutExplicitHitDataAndUsesTheNativeMultiplierFormula()
        {
            Fixture f = CreateRouteFixture();
            Activate(f, RawPr09Data(damage: 30f, hitData: null));

            Assert.True(f.Session.PrayerSpec.PR09.IsActive());
            Assert.Equal(30f, f.Session.PrayerSpec.PR09.basePrayerDamage);
            Assert.Equal(1f, f.Session.PrayerSpec.PR09.prayerBonusEfficiency);
            Assert.Equal(75f, f.Session.PrayerSpec.PR09.ResolveFinalDamage(0f, 2.5f));
            Assert.Equal(30f, f.Port.PR09GeneratedAreaOverride!.Damage);
            Assert.Equal(0.25f, f.Port.PR09GeneratedAreaOverride.TimeBetweenTicks);
            Assert.Equal(1.25f, f.Port.PR09GeneratedAreaOverride.LoopSeconds);
            Assert.False(f.Port.PR09GeneratedAreaOverride.Unavoidable);
            Assert.True(f.Port.HasPR09StormOverride);
            Assert.Same(f.Session.PrayerSpec.PR09, f.Port.PR09StormOverride.HitData);
            Assert.Empty(f.Runtime.PR09AreaWriteMasks);
        }

        [Fact]
        public void ExplicitHitDataWinsOverRawAreaDamageIncludingZeroAndMultiplierOnlyOverrides()
        {
            Fixture explicitBase = CreateRouteFixture();
            Activate(explicitBase, RawPr09Data(
                damage: 30f,
                hitData: new HitPatchData { basePrayerDamage = 70f, prayerBonusEfficiency = 0.5f }));
            Assert.Equal(70f, explicitBase.Session.PrayerSpec.PR09.basePrayerDamage);
            Assert.Equal(0.5f, explicitBase.Session.PrayerSpec.PR09.prayerBonusEfficiency);
            Assert.Equal(140f, explicitBase.Session.PrayerSpec.PR09.ResolveFinalDamage(0f, 3f));

            Fixture explicitZero = CreateRouteFixture();
            Activate(explicitZero, RawPr09Data(
                damage: 30f,
                hitData: new HitPatchData { basePrayerDamage = 0f, prayerBonusEfficiency = 1f }));
            Assert.Equal(0f, explicitZero.Session.PrayerSpec.PR09.basePrayerDamage);
            Assert.Equal(0f, explicitZero.Session.PrayerSpec.PR09.ResolveFinalDamage(0f, 3f));

            Fixture multiplierOnly = CreateRouteFixture();
            Activate(multiplierOnly, RawPr09Data(
                damage: 30f,
                hitData: new HitPatchData { prayerBonusEfficiency = 0.5f }));
            Assert.Null(multiplierOnly.Session.PrayerSpec.PR09.basePrayerDamage);
            Assert.Equal(0.5f, multiplierOnly.Session.PrayerSpec.PR09.prayerBonusEfficiency);
            Assert.Null(multiplierOnly.Session.PrayerSpec.PR09.ResolveFinalDamage(0f, 3f));
            Assert.NotNull(multiplierOnly.Session.PrayerSpec.PR09ExplicitHitData);
        }

        [Fact]
        public void ActualPR09HitConstructionNeverLeaksMaskedRawDamageAndPreservesExplicitAndRawOutcomes()
        {
            Fixture rawOnly = CreateRouteFixture();
            Activate(rawOnly, RawPr09Data(damage: 30f, hitData: null));
            FakePR09GeneratedArea rawArea = rawOnly.Runtime.InstallPR09GeneratedArea();
            Assert.True(Reuse(rawOnly, rawArea));
            Assert.Equal(30f, rawArea.Damage);

            // The native area is tuned to 30, but raw-only supplies FinalDamage = 30 * PSM.
            Hit rawHit = ConstructActualPR09Hit(rawOnly, rawArea, baseAttackDamage: 0f, PSM: 2.5f);
            Assert.Equal(75f, rawHit.DamageAmount);

            Fixture explicitBase = CreateRouteFixture();
            Activate(explicitBase, RawPr09Data(
                damage: 30f,
                hitData: new HitPatchData { basePrayerDamage = 70f, prayerBonusEfficiency = 0.5f }));
            FakePR09GeneratedArea explicitBaseArea = explicitBase.Runtime.InstallPR09GeneratedArea();
            Assert.True(Reuse(explicitBase, explicitBaseArea));
            Assert.Equal(30f, explicitBaseArea.Damage);
            Hit explicitBaseHit = ConstructActualPR09Hit(
                explicitBase,
                explicitBaseArea,
                baseAttackDamage: 0f,
                PSM: 3f);
            Assert.Equal(140f, explicitBaseHit.DamageAmount);

            Fixture explicitZero = CreateRouteFixture();
            Activate(explicitZero, RawPr09Data(
                damage: 30f,
                hitData: new HitPatchData { basePrayerDamage = 0f, prayerBonusEfficiency = 1f }));
            FakePR09GeneratedArea explicitZeroArea = explicitZero.Runtime.InstallPR09GeneratedArea();
            Assert.True(Reuse(explicitZero, explicitZeroArea));
            Assert.Equal(30f, explicitZeroArea.Damage);
            Hit explicitZeroHit = ConstructActualPR09Hit(
                explicitZero,
                explicitZeroArea,
                baseAttackDamage: 0f,
                PSM: 3f);
            Assert.Equal(0f, explicitZeroHit.DamageAmount);

            Fixture efficiencyOnly = CreateRouteFixture();
            Activate(efficiencyOnly, RawPr09Data(
                damage: 30f,
                hitData: new HitPatchData { prayerBonusEfficiency = 0.5f }));
            FakePR09GeneratedArea efficiencyArea = efficiencyOnly.Runtime.InstallPR09GeneratedArea();
            Assert.True(Reuse(efficiencyOnly, efficiencyArea));
            Assert.Equal(30f, efficiencyArea.Damage);
            Assert.Equal(0.25f, efficiencyArea.TimeBetweenTicks);
            Assert.Equal(1.25f, efficiencyArea.LoopSeconds);
            Assert.False(efficiencyArea.Unavoidable);
            Assert.Null(efficiencyOnly.Session.PrayerSpec.PR09.ResolveFinalDamage(0f, 3f));
            Hit efficiencyHit = ConstructActualPR09Hit(
                efficiencyOnly,
                efficiencyArea,
                baseAttackDamage: 0f,
                PSM: 3f);
            Assert.Equal(20f, efficiencyHit.DamageAmount);
            Assert.NotEqual(30f, efficiencyHit.DamageAmount);
            Assert.Equal(30f, efficiencyArea.Damage);

            Fixture multiplierOnly = CreateRouteFixture();
            Activate(multiplierOnly, RawPr09Data(
                damage: 30f,
                hitData: new HitPatchData { finalMultiplier = 0.5f }));
            FakePR09GeneratedArea multiplierArea = multiplierOnly.Runtime.InstallPR09GeneratedArea();
            Assert.True(Reuse(multiplierOnly, multiplierArea));
            Assert.Equal(30f, multiplierArea.Damage);
            Assert.Equal(0.25f, multiplierArea.TimeBetweenTicks);
            Assert.Equal(1.25f, multiplierArea.LoopSeconds);
            Assert.False(multiplierArea.Unavoidable);
            Assert.Null(multiplierOnly.Session.PrayerSpec.PR09.ResolveFinalDamage(0f, 3f));
            Hit multiplierHit = ConstructActualPR09Hit(
                multiplierOnly,
                multiplierArea,
                baseAttackDamage: 0f,
                PSM: 3f);
            Assert.Equal(20f, multiplierHit.DamageAmount);
            Assert.NotEqual(30f, multiplierHit.DamageAmount);
            Assert.Equal(30f, multiplierArea.Damage);

            Fixture explicitHitValue = CreateRouteFixture();
            Activate(explicitHitValue, RawPr09Data(
                damage: 30f,
                hitData: new HitPatchData { hitValues = new HitValues { damageAmount = 12f } }));
            FakePR09GeneratedArea explicitHitValueArea =
                explicitHitValue.Runtime.InstallPR09GeneratedArea();
            Assert.True(Reuse(explicitHitValue, explicitHitValueArea));
            Assert.Equal(30f, explicitHitValueArea.Damage);
            Assert.Null(explicitHitValue.Session.PrayerSpec.PR09.ResolveFinalDamage(0f, 3f));
            Hit explicitHitValueHit = ConstructActualPR09Hit(
                explicitHitValue,
                explicitHitValueArea,
                baseAttackDamage: 0f,
                PSM: 3f);
            Assert.Equal(12f, explicitHitValueHit.DamageAmount);
        }

        [Fact]
        public void ActualPR09HitConstructionKeepsNextUseIdempotentAndRestoresTheGeneratedArea()
        {
            Fixture f = CreateRouteFixture();
            InventoryItemStatsPatch patch = Activate(f, RawPr09Data(damage: 30f, hitData: null));
            FakePR09GeneratedArea area = f.Runtime.InstallPR09GeneratedArea();

            Assert.True(Reuse(f, area));
            Assert.Equal(75f, ConstructActualPR09Hit(f, area, 0f, 2.5f).DamageAmount);
            Assert.True(Reuse(f, area));
            Assert.Equal(1, f.Runtime.PR09AreaReadCount);
            Assert.Equal(30f, area.Damage);
            Assert.Equal(0.25f, area.TimeBetweenTicks);
            Assert.Equal(1.25f, area.LoopSeconds);
            Assert.False(area.Unavoidable);
            Assert.Equal(75f, ConstructActualPR09Hit(f, area, 0f, 2.5f).DamageAmount);

            f.Session.SetActive(patch, false);
            f.Session.RunItemPass();

            Assert.False(f.Port.HasPR09StormOverride);
            Assert.Null(f.Port.PR09GeneratedAreaOverride);
            Assert.Equal(0, f.Port.PR09GeneratedAreaOwnerCount);
            Assert.Equal(20f, area.Damage);
            Assert.Equal(0.12f, area.TimeBetweenTicks);
            Assert.Equal(0.5f, area.LoopSeconds);
            Assert.True(area.Unavoidable);
            Assert.Equal(PR09GeneratedAreaFields.All, Assert.Single(f.Runtime.PR09AreaRestoreMasks));
            Assert.Equal(999f, f.Port.ResolvePR09GeneratedAreaHitFallbackDamage(area, 999f));
            Assert.Equal(20f, ConstructActualPR09Hit(f, area, 0f, 2.5f).DamageAmount);
        }

        [Fact]
        public void NeitherRawInputNorHitDataKeepsTheUnscaledFreshAreaDamageAndOtherAreaInputsApply()
        {
            Fixture f = CreateRouteFixture();
            Activate(f, new InventoryItemData(Pr09)
            {
                effectAdditions =
                [
                    new PenitentDivineLightEffectValues
                    {
                        totalPrayerDuration = 3f,
                        totalLightningBoltsCount = 4,
                    },
                ],
                runtimeTuning = Tuning(
                    damage: null,
                    timeBetweenTicks: 0.25f,
                    loopSeconds: 1.25f,
                    unavoidable: false),
            });

            Assert.Null(f.Session.PrayerSpec.PR09.basePrayerDamage);
            Assert.Equal(1f, f.Session.PrayerSpec.PR09.prayerBonusEfficiency);
            Assert.Null(f.Session.PrayerSpec.PR09.ResolveFinalDamage(0f, 3f));
            Assert.Null(f.Port.PR09GeneratedAreaOverride!.Damage);
            Assert.Equal(20, f.Session.PrayerSpec.PR09LightningBoltPoolSize);

            FakePR09GeneratedArea area = f.Runtime.InstallPR09GeneratedArea();
            Assert.True(Reuse(f, area));
            Assert.Equal(20f, area.Damage);
            Assert.Equal(0.25f, area.TimeBetweenTicks);
            Assert.Equal(1.25f, area.LoopSeconds);
            Assert.False(area.Unavoidable);
            Assert.Equal(
                PR09GeneratedAreaFields.TimeBetweenTicks
                    | PR09GeneratedAreaFields.LoopSeconds
                    | PR09GeneratedAreaFields.Unavoidable,
                Assert.Single(f.Runtime.PR09AreaWriteMasks));
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void RawAreaDamageReachesAFreshGeneratedAreaWithNativeEquivalentDamageAndDeactivateRestoresIt()
        {
            Fixture f = CreateRouteFixture();
            InventoryItemStatsPatch patch = Activate(f, RawPr09Data(damage: 30f, hitData: null));
            FakePR09GeneratedArea area = f.Runtime.InstallPR09GeneratedArea();

            Assert.Equal(0, f.Runtime.PR09AreaReadCount);
            Assert.True(Reuse(f, area));
            Assert.Equal(30f, area.Damage);
            Assert.Equal(0.25f, area.TimeBetweenTicks);
            Assert.Equal(1.25f, area.LoopSeconds);
            Assert.False(area.Unavoidable);
            Assert.Equal(75f, f.Session.PrayerSpec.PR09.ResolveFinalDamage(0f, 2.5f));
            Assert.Equal(1, f.Runtime.PR09AreaReadCount);
            Assert.Equal(4, f.Runtime.RouteCalls.Count);
            Assert.Equal("read-pr09-area:20:0.12:0.5:true", f.Runtime.RouteCalls[2]);
            Assert.Equal(
                "write-pr09-area:" + PR09GeneratedAreaFields.All + ":30:0.25:1.25:false",
                f.Runtime.RouteCalls[3]);

            f.Session.SetActive(patch, false);
            f.Session.RunItemPass();

            Assert.False(f.Port.HasPR09StormOverride);
            Assert.Null(f.Port.PR09GeneratedAreaOverride);
            Assert.Equal(20f, area.Damage);
            Assert.Equal(0.12f, area.TimeBetweenTicks);
            Assert.Equal(0.5f, area.LoopSeconds);
            Assert.True(area.Unavoidable);
            Assert.Equal(PR09GeneratedAreaFields.All, Assert.Single(f.Runtime.PR09AreaRestoreMasks));
            Assert.Empty(f.Runtime.Diagnostics);
        }

        private static bool Reuse(Fixture f, object area)
        {
            bool scope = f.Port.TryBeginPR09GeneratedAreaSpawn(f.Controller);
            try
            {
                return f.Port.SynchronizePR09GeneratedAreaOnReuse(area);
            }
            finally
            {
                if (scope)
                    f.Port.EndPR09GeneratedAreaSpawn();
            }
        }

        private static Hit ConstructActualPR09Hit(
            Fixture f,
            FakePR09GeneratedArea area,
            float? baseAttackDamage,
            float PSM)
        {
            // Mirrors the native CreateHit baseline after OnObjectReuse has tuned the area.
            var vanillaHit = new Hit { DamageAmount = area.Damage };
            return ModHitExtensions.CreatePR09GeneratedAreaHit(
                f.Port,
                area,
                vanillaHit,
                f.Session.PrayerSpec.PR09,
                baseAttackDamage,
                PSM);
        }

        private static InventoryItemData RawPr09Data(float? damage, HitPatchData? hitData)
        {
            return new InventoryItemData(Pr09)
            {
                effectAdditions =
                [
                    new PenitentDivineLightEffectValues
                    {
                        totalPrayerDuration = 3f,
                        totalLightningBoltsCount = 4,
                        hitData = hitData!,
                    },
                ],
                runtimeTuning = Tuning(damage, 0.25f, 1.25f, false),
            };
        }

        private static InventoryItemStatsPatch Activate(Fixture f, InventoryItemData data)
        {
            var patch = new InventoryItemStatsPatch
            {
                name = "pr09-route-" + data.itemId,
                activeType = BaseStatsPatch.ActiveType.Manually,
                statsPatches = [data],
            };
            f.Session.Register(patch);
            f.Session.SetActive(patch, true);
            f.Session.RunItemPass();
            return patch;
        }

        private static Fixture CreateRouteFixture()
        {
            var items = new FakeItemPatchHost();
            items.AddTarget(Pr09, isPrayer: true);
            var runtime = new FakePrayerRuntimeHost();
            FakePR09StormController controller = runtime.InstallPR09Controller(2f, 2f, 10, 1f, 20);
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
                Controller = controller,
                Port = port,
                Session = session,
            };
        }

        private static PrayerRuntimeTuning Tuning(
            float? damage = null,
            float? timeBetweenTicks = null,
            float? loopSeconds = null,
            bool? unavoidable = null)
        {
            return new PrayerRuntimeTuning
            {
                pr09 = new PR09PrayerRuntimeTuning
                {
                    damage = damage,
                    timeBetweenTicks = timeBetweenTicks,
                    loopSeconds = loopSeconds,
                    unavoidable = unavoidable,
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
            internal FakeItemPatchHost Items { get; set; } = null!;
            internal FakePrayerRuntimeHost Runtime { get; set; } = null!;
            internal FakePR09StormController Controller { get; set; } = null!;
            internal PrayerRuntimeStatePort Port { get; set; } = null!;
            internal PatchSession Session { get; set; } = null!;
        }
    }
}
