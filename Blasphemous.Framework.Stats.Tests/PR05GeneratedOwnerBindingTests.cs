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
    /// Fake-host coverage for PR05's generated-owner cherub tuning: typed nullable JSON, the
    /// structural seven-slot contract, native-order per-child base damage, shared system inputs,
    /// the independent Prayer-strength efficiency formula, next-native-use application,
    /// capture-before-write, restore, idempotence, conflicts, recreation and lost owners/children.
    /// These tests never apply Harmony, start the game, or prove in-game behavior; live evidence
    /// remains PENDING in the English verification guide.
    /// </summary>
    public sealed class PR05GeneratedOwnerBindingTests
    {
        private const string Pr05 = "PR05";
        private const string CherubState =
            "cherub-system attack distance and enemy-check interval, Prayer-strength efficiency, and generated cherub-child base projectile damage in native slot order";

        [Fact]
        public void PR05TuningSerializesOnlySuppliedNullableFieldsWithoutPerChildDamageWhenOmitted()
        {
            PrayerRuntimeTuning full = Tuning(
                minDistanceAttack: 5.5f,
                checkEnemyLapse: 0.5f,
                prayerStrengthEfficiency: 0.25f);
            string json = Serialize(new InventoryItemData(Pr05) { runtimeTuning = full });
            JObject root = JObject.Parse(json);
            JToken section = root["runtimeTuning"]!["pr05"]!;

            Assert.Equal(5.5f, section.Value<float>("minDistanceAttack"));
            Assert.Equal(0.5f, section.Value<float>("checkEnemyLapse"));
            Assert.Equal(0.25f, section.Value<float>("prayerStrengthEfficiency"));
            Assert.Null(section["cherubBaseDamage"]);
            Assert.Null(section["slotCount"]);
            Assert.Null(section["cherubCount"]);
            Assert.DoesNotContain(
                section.Children<JProperty>(),
                property => property.Name == "slotCount" || property.Name == "cherubCount");

            InventoryItemData readBack = ReadBack(json);
            PR05PrayerRuntimeTuning pr05 = readBack.runtimeTuning!.pr05!;
            Assert.Equal(5.5f, pr05.minDistanceAttack);
            Assert.Equal(0.5f, pr05.checkEnemyLapse);
            Assert.Equal(0.25f, pr05.prayerStrengthEfficiency);
            Assert.Null(pr05.cherubBaseDamage);

            string omittedSectionJson = Serialize(new InventoryItemData(Pr05));
            Assert.Null(JObject.Parse(omittedSectionJson).SelectToken("runtimeTuning.pr05"));
        }

        [Fact]
        public void OmittedPR05FieldsAreNotSerializedAndExplicitZeroIsAnOverride()
        {
            string partialJson = Serialize(new InventoryItemData(Pr05)
            {
                runtimeTuning = Tuning(minDistanceAttack: 0f),
            });
            JToken partial = JObject.Parse(partialJson)["runtimeTuning"]!["pr05"]!;

            Assert.NotNull(partial["minDistanceAttack"]);
            Assert.Equal(JTokenType.Float, partial["minDistanceAttack"]!.Type);
            Assert.Equal(0f, partial.Value<float>("minDistanceAttack"));
            Assert.Null(partial["checkEnemyLapse"]);
            Assert.Null(partial["prayerStrengthEfficiency"]);
            Assert.Null(partial["cherubBaseDamage"]);

            InventoryItemData partialRead = ReadBack(partialJson);
            PR05PrayerRuntimeTuning partialTuning = partialRead.runtimeTuning!.pr05!;
            Assert.Equal(0f, partialTuning.minDistanceAttack);
            Assert.Null(partialTuning.checkEnemyLapse);
            Assert.Null(partialTuning.prayerStrengthEfficiency);
            Assert.Null(partialTuning.cherubBaseDamage);

            string zeroJson = Serialize(new InventoryItemData(Pr05)
            {
                runtimeTuning = Tuning(checkEnemyLapse: 0f, prayerStrengthEfficiency: 0f),
            });
            JToken zeroSection = JObject.Parse(zeroJson)["runtimeTuning"]!["pr05"]!;
            Assert.Equal(JTokenType.Float, zeroSection["checkEnemyLapse"]!.Type);
            Assert.Equal(JTokenType.Float, zeroSection["prayerStrengthEfficiency"]!.Type);
            Assert.Equal(0f, zeroSection.Value<float>("checkEnemyLapse"));
            Assert.Equal(0f, zeroSection.Value<float>("prayerStrengthEfficiency"));
            Assert.Null(zeroSection["minDistanceAttack"]);

            PR05PrayerRuntimeTuning zeroRead = ReadBack(zeroJson).runtimeTuning!.pr05!;
            Assert.Equal(0f, zeroRead.checkEnemyLapse);
            Assert.Equal(0f, zeroRead.prayerStrengthEfficiency);
            Assert.Null(zeroRead.minDistanceAttack);
        }

        [Fact]
        public void CherubBaseDamageSerializesNativeOrderWithPartialAndExplicitZeroSlots()
        {
            string fullJson = Serialize(new InventoryItemData(Pr05)
            {
                runtimeTuning = Tuning(cherubBaseDamage: new float?[]
                {
                    10f, 20f, 30f, 40f, 50f, 60f, 70f,
                }),
            });
            JToken fullSection = JObject.Parse(fullJson)["runtimeTuning"]!["pr05"]!;
            JArray full = Assert.IsType<JArray>(fullSection["cherubBaseDamage"]);
            Assert.Equal(new[] { 10f, 20f, 30f, 40f, 50f, 60f, 70f }, full.Values<float>().ToArray());
            Assert.Null(fullSection["slotCount"]);
            Assert.Null(fullSection["cherubCount"]);

            InventoryItemData fullRead = ReadBack(fullJson);
            PR05CherubBaseDamageTuning fullTuning = fullRead.runtimeTuning!.pr05!.cherubBaseDamage!;
            Assert.True(fullTuning.IsShapeValid);
            Assert.Equal(
                new float?[] { 10f, 20f, 30f, 40f, 50f, 60f, 70f },
                fullTuning.Slots);

            string partialJson = Serialize(new InventoryItemData(Pr05)
            {
                runtimeTuning = Tuning(cherubBaseDamage: new float?[]
                {
                    11f, null, 0f, null, 55f, null, 77f,
                }),
            });
            JArray partial = (JArray)JObject.Parse(partialJson)["runtimeTuning"]!["pr05"]!["cherubBaseDamage"]!;
            Assert.Equal(7, partial.Count);
            Assert.Equal(JTokenType.Float, partial[0].Type);
            Assert.Equal(JTokenType.Null, partial[1].Type);
            Assert.Equal(JTokenType.Float, partial[2].Type);
            Assert.Equal(JTokenType.Null, partial[3].Type);
            Assert.Equal(JTokenType.Float, partial[4].Type);
            Assert.Equal(JTokenType.Null, partial[5].Type);
            Assert.Equal(JTokenType.Float, partial[6].Type);
            Assert.Equal(0f, partial[2].Value<float>());

            InventoryItemData partialRead = ReadBack(partialJson);
            PR05CherubBaseDamageTuning partialTuning = partialRead.runtimeTuning!.pr05!.cherubBaseDamage!;
            Assert.True(partialTuning.IsShapeValid);
            Assert.Equal(
                new float?[] { 11f, null, 0f, null, 55f, null, 77f },
                partialTuning.Slots);

            string omittedArrayJson = Serialize(new InventoryItemData(Pr05)
            {
                runtimeTuning = Tuning(minDistanceAttack: 6f),
            });
            Assert.Null(JObject.Parse(omittedArrayJson)["runtimeTuning"]!["pr05"]!["cherubBaseDamage"]);

            string nullSlotsJson = Serialize(new InventoryItemData(Pr05)
            {
                runtimeTuning = Tuning(cherubBaseDamage: new float?[7]),
            });
            JArray nullSlots = (JArray)JObject.Parse(nullSlotsJson)["runtimeTuning"]!["pr05"]!["cherubBaseDamage"]!;
            Assert.Equal(7, nullSlots.Count);
            Assert.All(nullSlots, token => Assert.Equal(JTokenType.Null, token.Type));
            InventoryItemData nullSlotsRead = ReadBack(nullSlotsJson);
            PR05PrayerRuntimeTuning nullSlotsTuning = nullSlotsRead.runtimeTuning!.pr05!;
            Assert.NotNull(nullSlotsTuning.cherubBaseDamage);
            Assert.True(nullSlotsTuning.cherubBaseDamage.IsShapeValid);
            Assert.All(nullSlotsTuning.cherubBaseDamage.Slots, slot => Assert.Null(slot));
            Assert.False(nullSlotsTuning.HasAnyValue);
        }

        [Fact]
        public void InvalidCherubBaseDamageShapesAreRetainedForConcreteRejectionAndNeverRemapped()
        {
            foreach (string value in new[]
            {
                "18",
                "[]",
                "[18]",
                "[18,30,42,44,55,66]",
                "[18,30,42,44,55,66,77,88]",
                "{}",
                "{\"minDistanceAttack\":18}",
                "\"18\"",
                "[18,\"30\",42,44,55,66,77]",
                "[18,true,42,44,55,66,77]",
                "[18,{},42,44,55,66,77]",
                "[[18],42,44,55,66,77,88]",
            })
            {
                string json =
                    "{\"itemId\":\"PR05\",\"runtimeTuning\":{\"pr05\":{\"cherubBaseDamage\":" +
                    value + "}}}";
                InventoryItemData data = ReadBack(json);
                Assert.NotNull(data.runtimeTuning!.pr05!.cherubBaseDamage);
                Assert.False(data.runtimeTuning.pr05.cherubBaseDamage.IsShapeValid);
                Fixture f = CreateFixture();

                PrayerRuntimeApplyResult result = f.Port.Acquire(
                    f.Owner,
                    f.Target,
                    data.itemId,
                    data.runtimeTuning);

                Assert.True(result.Rejected);
                Assert.False(result.Published);
                Assert.Null(f.Port.PR05CherubSystemOverride);
                Assert.Equal(0, f.Port.PR05CherubSystemOwnerCount);
                Assert.Empty(f.Runtime.Calls);
                string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                Assert.Contains("PR05", diagnostic);
                Assert.Contains(CherubState, diagnostic);
                Assert.Contains("`cherubBaseDamage`", diagnostic);
                Assert.Contains("exactly seven slots", diagnostic);
                Assert.Contains("native cherub-slot order", diagnostic);
                Assert.Contains("number or null", diagnostic);

                Assert.Throws<JsonSerializationException>(() => Serialize(data));
            }
        }

        [Fact]
        public void InvalidPR05InputsAreRejectedWithoutPublishingOrWriting()
        {
            foreach (float invalid in new[] { -0.001f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                foreach (string field in new[] { "minDistanceAttack", "checkEnemyLapse", "prayerStrengthEfficiency" })
                {
                    Fixture f = CreateFixture();
                    PrayerRuntimeTuning tuning = TuningForField(field, invalid);

                    PrayerRuntimeApplyResult result = f.Port.Acquire(
                        f.Owner,
                        f.Target,
                        Pr05,
                        tuning);

                    Assert.True(result.Rejected);
                    Assert.False(result.Published);
                    Assert.Null(f.Port.PR05CherubSystemOverride);
                    Assert.Equal(0, f.Port.PR05CherubSystemOwnerCount);
                    Assert.Empty(f.Runtime.Calls);
                    string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                    Assert.Contains("PR05", diagnostic);
                    Assert.Contains(CherubState, diagnostic);
                    Assert.Contains(field, diagnostic);
                    Assert.Contains("must be a finite, non-negative number", diagnostic);
                }
            }
        }

        [Fact]
        public void InvalidCherubBaseDamageSlotValuesUseSlotSpecificDiagnosticsAndRejectWholePublication()
        {
            foreach (float invalid in new[] { -0.001f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                for (int slot = 0; slot < 7; slot++)
                {
                    Fixture f = CreateFixture();
                    var damages = new float?[7];
                    damages[slot] = invalid;
                    damages[(slot + 1) % 7] = 30f;

                    PrayerRuntimeApplyResult result = f.Port.Acquire(
                        f.Owner,
                        f.Target,
                        Pr05,
                        Tuning(cherubBaseDamage: damages));

                    Assert.True(result.Rejected);
                    Assert.False(result.Published);
                    Assert.Null(f.Port.PR05CherubSystemOverride);
                    Assert.Equal(0, f.Port.PR05CherubSystemOwnerCount);
                    Assert.Empty(f.Runtime.Calls);
                    string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                    Assert.Contains("PR05", diagnostic);
                    Assert.Contains(CherubState, diagnostic);
                    Assert.Contains($"`cherubBaseDamage[{slot}]`", diagnostic);
                    Assert.Contains("must be a finite, non-negative number", diagnostic);
                }
            }

            const string negativeJson =
                "{\"itemId\":\"PR05\",\"runtimeTuning\":{\"pr05\":{\"cherubBaseDamage\":[10,20,30,-1,50,60,70]}}}";
            InventoryItemData data = ReadBack(negativeJson);
            Fixture jsonFixture = CreateFixture();
            PrayerRuntimeApplyResult jsonResult = jsonFixture.Port.Acquire(
                jsonFixture.Owner,
                jsonFixture.Target,
                data.itemId,
                data.runtimeTuning);
            Assert.True(jsonResult.Rejected);
            Assert.Null(jsonFixture.Port.PR05CherubSystemOverride);
            Assert.Contains(
                "`cherubBaseDamage[3]`",
                Assert.Single(jsonFixture.Runtime.Diagnostics));
        }

        [Fact]
        public void PR05SectionOnAnotherPrayerOrNonPrayerIsRejectedWithoutPublishingOrWriting()
        {
            foreach (bool prayerOwner in new[] { true, false })
            {
                Fixture f = CreateFixture(
                    nativeId: prayerOwner ? "PR04" : "RB01",
                    isPrayer: prayerOwner);
                PrayerRuntimeApplyResult result = f.Port.Acquire(
                    f.Owner,
                    f.Target,
                    prayerOwner ? "PR04" : "RB01",
                    Tuning(
                        minDistanceAttack: 6.5f,
                        checkEnemyLapse: 0.5f,
                        prayerStrengthEfficiency: 0.25f,
                        cherubBaseDamage: new float?[] { 11f, null, null, null, null, null, null }));

                Assert.True(result.Rejected);
                Assert.False(result.Published);
                Assert.Null(f.Port.PR05CherubSystemOverride);
                Assert.Equal(0, f.Port.PR05CherubSystemOwnerCount);
                Assert.Empty(f.Runtime.Calls);
                string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                if (prayerOwner)
                {
                    Assert.Contains("PR05", diagnostic);
                    Assert.Contains("PR04", diagnostic);
                    Assert.Contains(CherubState, diagnostic);
                    Assert.Contains("owned only by native Prayer", diagnostic);
                    Assert.Contains("never remapped", diagnostic);
                }
                else
                {
                    Assert.Contains("runtime tuning is valid only on a native Prayer", diagnostic);
                }
            }
        }

        [Fact]
        public void UnknownPR05FieldsIncludingSlotCountAliasAreRejectedAndNotRemapped()
        {
            foreach (string fields in new[]
            {
                "\"slotCount\":7",
                "\"cherubCount\":7",
                "\"baseDamages\":[10,20,30,40,50,60,70]",
                "\"bogus\":1,\"slotCount\":7",
                "\"cherubBaseDamage\":[10,20,30,40,50,60,70],\"slotCount\":7",
            })
            {
                string json =
                    "{\"itemId\":\"PR05\",\"runtimeTuning\":{\"pr05\":{" + fields + "}}}";
                InventoryItemData data = ReadBack(json);
                Fixture f = CreateFixture();

                PrayerRuntimeApplyResult result = f.Port.Acquire(
                    f.Owner,
                    f.Target,
                    data.itemId,
                    data.runtimeTuning);

                Assert.True(result.Rejected);
                Assert.False(result.Published);
                Assert.Null(f.Port.PR05CherubSystemOverride);
                Assert.Equal(0, f.Port.PR05CherubSystemOwnerCount);
                Assert.Empty(f.Runtime.Calls);
                string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                Assert.Contains("unsupported PR05 runtime tuning field(s)", diagnostic);
                Assert.Contains("never remapped", diagnostic);
                if (fields.Contains("slotCount"))
                    Assert.Contains("slotCount", diagnostic);
                if (fields.Contains("cherubCount"))
                    Assert.Contains("cherubCount", diagnostic);
                if (fields.Contains("baseDamages"))
                    Assert.Contains("baseDamages", diagnostic);
                if (fields.StartsWith("\"bogus\""))
                    Assert.Contains("bogus, slotCount", diagnostic);
            }
        }

        [Fact]
        public void AcquirePublishesWithoutImmediateWriteAndUpdateCapturesBeforeApplyingSharedInputs()
        {
            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem();

            PrayerRuntimeApplyResult acquired = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    minDistanceAttack: 6.5f,
                    checkEnemyLapse: 0.5f,
                    prayerStrengthEfficiency: 0.25f,
                    cherubBaseDamage: new float?[] { 11f, 22f, 33f, 44f, 55f, 66f, 77f }));

            Assert.True(acquired.Published);
            PR05CherubSystemOverride published = f.Port.PR05CherubSystemOverride!;
            Assert.NotNull(published);
            Assert.Equal(6.5f, published.MinDistanceAttack);
            Assert.Equal(0.5f, published.CheckEnemyLapse);
            Assert.Equal(0.25f, published.PrayerStrengthEfficiency);
            Assert.Equal(
                new float?[] { 11f, 22f, 33f, 44f, 55f, 66f, 77f },
                published.CherubBaseDamage);
            Assert.Equal(0, f.Port.PR05CherubSystemOwnerCount);
            Assert.Empty(f.Runtime.Calls);

            bool handled = f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields);

            Assert.True(handled);
            Assert.Equal(6.5f, system.MinDistanceAttack);
            Assert.Equal(0.5f, system.CheckEnemyLapse);
            Assert.All(system.Slots, child => Assert.Equal(40f, child.BaseDamage));
            Assert.Equal(1, f.Runtime.PR05ReadCount);
            Assert.Equal(PR05CherubSystemFields.SystemFields, Assert.Single(f.Runtime.PR05WriteMasks));
            Assert.Equal(1, f.Port.PR05CherubSystemOwnerCount);
            Assert.StartsWith("read-pr05:", f.Runtime.RouteCalls[0]);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void UpdateAppliesOnlySharedFieldsAndEachCherubAttackAppliesOnlyItsOwnBaseDamage()
        {
            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem();
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    minDistanceAttack: 6.5f,
                    checkEnemyLapse: 0.5f,
                    prayerStrengthEfficiency: 0.25f,
                    cherubBaseDamage: new float?[] { 11f, 22f, 33f, 44f, 55f, 66f, 77f })).Published);

            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.Equal(6.5f, system.MinDistanceAttack);
            Assert.Equal(0.5f, system.CheckEnemyLapse);
            Assert.All(system.Slots, child => Assert.Equal(40f, child.BaseDamage));
            Assert.Equal(PR05CherubSystemFields.SystemFields, Assert.Single(f.Runtime.PR05WriteMasks));

            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[4]));
            Assert.Equal(55f, system.Slots[4].BaseDamage);
            Assert.Equal(40f, system.Slots[0].BaseDamage);
            Assert.Equal(PR05CherubFields.ChildBit(4), f.Runtime.PR05WriteMasks[1]);
            Assert.Equal(2, f.Runtime.PR05WriteMasks.Count);

            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[0]));
            Assert.Equal(11f, system.Slots[0].BaseDamage);
            Assert.Equal(55f, system.Slots[4].BaseDamage);
            Assert.Equal(PR05CherubFields.ChildBit(0), f.Runtime.PR05WriteMasks[2]);
            Assert.Equal(3, f.Runtime.PR05WriteMasks.Count);
            Assert.Equal(1, f.Runtime.PR05ReadCount);
        }

        [Fact]
        public void MultipleCherubsWithDistinctNativeBaseDamagesKeepIndependentOverrides()
        {
            Fixture f = CreateFixture();
            float[] originals = { 12f, 18f, 24f, 30f, 36f, 42f, 48f };
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem(
                minDistanceAttack: 10f,
                checkEnemyLapse: 1f,
                cherubBaseDamages: originals);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(cherubBaseDamage: new float?[]
                {
                    null, 100f, null, 30f, null, 0f, null,
                })).Published);

            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.Equal(originals, system.Slots.Select(child => child.BaseDamage).ToArray());

            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[1]));
            Assert.Equal(100f, system.Slots[1].BaseDamage);
            Assert.Equal(PR05CherubFields.ChildBit(1), Assert.Single(f.Runtime.PR05WriteMasks));

            // Supplying the captured native value again is a no-op write and never becomes dirty.
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[3]));
            Assert.Equal(30f, system.Slots[3].BaseDamage);
            Assert.Single(f.Runtime.PR05WriteMasks);

            // An explicit zero is an active override, not an omission.
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[5]));
            Assert.Equal(0f, system.Slots[5].BaseDamage);
            Assert.Equal(
                new[] { PR05CherubFields.ChildBit(1), PR05CherubFields.ChildBit(5) },
                f.Runtime.PR05WriteMasks);

            for (int i = 0; i < originals.Length; i++)
            {
                if (i != 1 && i != 5)
                    Assert.Equal(originals[i], system.Slots[i].BaseDamage);
            }

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.Restored);
            Assert.False(released.RuntimePending);
            Assert.Equal(originals, system.Slots.Select(child => child.BaseDamage).ToArray());
            Assert.Equal(
                PR05CherubFields.ChildBit(1) | PR05CherubFields.ChildBit(5),
                Assert.Single(f.Runtime.PR05RestoreMasks));
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void AttackBeforeAnyUpdateCapturesBeforeWritingOnlyTheAttackingChild()
        {
            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem();
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    minDistanceAttack: 6.5f,
                    checkEnemyLapse: 0.5f,
                    cherubBaseDamage: new float?[] { null, null, 33f, null, null, null, null })).Published);

            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[2]));

            Assert.Equal(33f, system.Slots[2].BaseDamage);
            Assert.Equal(10f, system.MinDistanceAttack);
            Assert.Equal(1f, system.CheckEnemyLapse);
            Assert.Equal(1, f.Runtime.PR05ReadCount);
            Assert.Equal(PR05CherubFields.ChildBit(2), Assert.Single(f.Runtime.PR05WriteMasks));
            Assert.Equal(1, f.Port.PR05CherubSystemOwnerCount);
            Assert.All(
                system.Slots.Where((child, index) => index != 2),
                child => Assert.Equal(40f, child.BaseDamage));

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(40f, system.Slots[2].BaseDamage);
            Assert.Equal(10f, system.MinDistanceAttack);
            Assert.Equal(1f, system.CheckEnemyLapse);
            Assert.Equal(PR05CherubFields.ChildBit(2), Assert.Single(f.Runtime.PR05RestoreMasks));
        }

        [Fact]
        public void RepeatedAcquireIsIdempotentAndChangedValuesWaitForNextNativeReads()
        {
            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem();
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    minDistanceAttack: 6.5f,
                    checkEnemyLapse: 0.5f,
                    cherubBaseDamage: new float?[] { null, 22f, null, null, null, null, null })).Published);
            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[1]));
            int writesAfterFirstUse = f.Runtime.PR05WriteMasks.Count;
            Assert.Equal(22f, system.Slots[1].BaseDamage);

            PrayerRuntimeApplyResult repeated = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    minDistanceAttack: 6.5f,
                    checkEnemyLapse: 0.5f,
                    cherubBaseDamage: new float?[] { null, 22f, null, null, null, null, null }));
            Assert.True(repeated.AlreadyApplied);
            Assert.Equal(writesAfterFirstUse, f.Runtime.PR05WriteMasks.Count);

            PrayerRuntimeApplyResult updated = f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    minDistanceAttack: 8f,
                    checkEnemyLapse: 0.25f,
                    cherubBaseDamage: new float?[] { null, 24f, 30f, null, null, null, null }));
            Assert.True(updated.Published);
            Assert.False(updated.AlreadyApplied);
            Assert.Equal(writesAfterFirstUse, f.Runtime.PR05WriteMasks.Count);
            Assert.Equal(6.5f, system.MinDistanceAttack);
            Assert.Equal(0.5f, system.CheckEnemyLapse);
            Assert.Equal(22f, system.Slots[1].BaseDamage);
            Assert.Equal(40f, system.Slots[2].BaseDamage);

            // The shared fields wait for the next native Update; children wait for their own Attack.
            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.Equal(8f, system.MinDistanceAttack);
            Assert.Equal(0.25f, system.CheckEnemyLapse);
            Assert.Equal(22f, system.Slots[1].BaseDamage);
            Assert.Equal(40f, system.Slots[2].BaseDamage);
            Assert.Equal(
                PR05CherubSystemFields.MinDistanceAttack | PR05CherubSystemFields.CheckEnemyLapse,
                f.Runtime.PR05WriteMasks[writesAfterFirstUse]);

            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[1]));
            Assert.Equal(24f, system.Slots[1].BaseDamage);
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[2]));
            Assert.Equal(30f, system.Slots[2].BaseDamage);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.Restored);
            Assert.Equal(10f, system.MinDistanceAttack);
            Assert.Equal(1f, system.CheckEnemyLapse);
            Assert.Equal(40f, system.Slots[1].BaseDamage);
            Assert.Equal(40f, system.Slots[2].BaseDamage);
            Assert.Equal(
                PR05CherubSystemFields.SystemFields
                    | PR05CherubFields.ChildBit(1)
                    | PR05CherubFields.ChildBit(2),
                Assert.Single(f.Runtime.PR05RestoreMasks));
        }

        [Fact]
        public void PartialOverrideLeavesOmittedInputsNativeAndExplicitZeroIsAnActiveOverride()
        {
            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem(
                minDistanceAttack: 10f,
                checkEnemyLapse: 1f,
                cherubBaseDamages: new[] { 12f, 18f, 24f, 30f, 36f, 42f, 48f });
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    checkEnemyLapse: 0f,
                    prayerStrengthEfficiency: 0f,
                    cherubBaseDamage: new float?[] { null, null, null, null, 0f, null, null })).Published);

            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.Equal(10f, system.MinDistanceAttack);
            Assert.Equal(0f, system.CheckEnemyLapse);
            Assert.Equal(PR05CherubSystemFields.CheckEnemyLapse, Assert.Single(f.Runtime.PR05WriteMasks));

            Assert.True(f.Port.TryGetPR05CherubDamageStrength(system.Slots[4], 3f, out float strength));
            Assert.Equal(1f, strength);
            Assert.Equal(36f, system.Slots[4].BaseDamage);

            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[4]));
            Assert.Equal(0f, system.Slots[4].BaseDamage);
            Assert.Equal(PR05CherubFields.ChildBit(4), f.Runtime.PR05WriteMasks[1]);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(10f, system.MinDistanceAttack);
            Assert.Equal(1f, system.CheckEnemyLapse);
            Assert.Equal(36f, system.Slots[4].BaseDamage);
            Assert.Equal(
                PR05CherubSystemFields.CheckEnemyLapse | PR05CherubFields.ChildBit(4),
                Assert.Single(f.Runtime.PR05RestoreMasks));
        }

        [Fact]
        public void SuppliedValueEqualToTheCapturedOriginalIsNotWrittenOrRestored()
        {
            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem();
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    minDistanceAttack: 10f,
                    checkEnemyLapse: 1f,
                    prayerStrengthEfficiency: 0.125f,
                    cherubBaseDamage: new float?[] { 40f, 40f, 40f, 40f, 40f, 40f, 40f })).Published);

            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.Empty(f.Runtime.PR05WriteMasks);
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[0]));
            Assert.Empty(f.Runtime.PR05WriteMasks);

            // The efficiency override is still published and equals the native formula value.
            Assert.True(f.Port.TryGetPR05CherubDamageStrength(system.Slots[0], 2f, out float strength));
            Assert.Equal(1.125f, strength);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.Restored);
            Assert.Empty(f.Runtime.PR05RestoreMasks);
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void ReleaseRestoresOnlyDirtyLiveFieldsAndRepeatedReleaseOrFutureCastIsNative()
        {
            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem();
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    minDistanceAttack: 6.5f,
                    checkEnemyLapse: 0.5f,
                    prayerStrengthEfficiency: 0.25f,
                    cherubBaseDamage: new float?[] { 11f, 22f, 33f, 44f, 55f, 66f, 77f })).Published);
            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[1]));
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[5]));
            int writeCount = f.Runtime.PR05WriteMasks.Count;

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.HadBinding);
            Assert.True(released.Restored);
            Assert.False(released.RuntimePending);
            Assert.Equal(10f, system.MinDistanceAttack);
            Assert.Equal(1f, system.CheckEnemyLapse);
            Assert.Equal(40f, system.Slots[0].BaseDamage);
            Assert.Equal(40f, system.Slots[1].BaseDamage);
            Assert.Equal(40f, system.Slots[5].BaseDamage);
            Assert.Equal(writeCount, f.Runtime.PR05WriteMasks.Count);
            Assert.Equal(
                PR05CherubSystemFields.SystemFields
                    | PR05CherubFields.ChildBit(1)
                    | PR05CherubFields.ChildBit(5),
                Assert.Single(f.Runtime.PR05RestoreMasks));
            Assert.Null(f.Port.PR05CherubSystemOverride);

            PrayerRuntimeReleaseResult again = f.Port.Release(f.Owner);
            Assert.False(again.HadBinding);
            Assert.True(again.Restored);
            Assert.Single(f.Runtime.PR05RestoreMasks);
            Assert.Empty(f.Runtime.Diagnostics);

            // Future native hooks after revert are behavior-neutral, including a later cast system.
            Assert.False(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.False(f.Port.SynchronizePR05CherubAttack(system.Slots[0]));
            Assert.False(f.Port.TryGetPR05CherubDamageStrength(system.Slots[0], 2f, out float strength));
            Assert.Equal(0f, strength);
            FakePR05CherubSystem future = f.Runtime.InstallPR05CherubSystem();
            Assert.False(f.Port.SynchronizePR05CherubSystem(future, PR05CherubSystemFields.SystemFields));
            Assert.All(future.Slots, child => Assert.Equal(40f, child.BaseDamage));
            Assert.Equal(10f, future.MinDistanceAttack);
            Assert.Equal(1f, future.CheckEnemyLapse);
            Assert.Equal(writeCount, f.Runtime.PR05WriteMasks.Count);
        }

        [Fact]
        public void EfficiencyOnlyTuningCapturesSystemForFormulaWithoutWritingAnyField()
        {
            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem();
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(prayerStrengthEfficiency: 0.25f)).Published);

            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.Equal(1, f.Runtime.PR05ReadCount);
            Assert.Empty(f.Runtime.PR05WriteMasks);
            Assert.Equal(10f, system.MinDistanceAttack);
            Assert.Equal(1f, system.CheckEnemyLapse);
            Assert.All(system.Slots, child => Assert.Equal(40f, child.BaseDamage));

            Assert.True(f.Port.TryGetPR05CherubDamageStrength(system.Slots[0], 2f, out float strength2));
            Assert.Equal(1.25f, strength2);
            Assert.True(f.Port.TryGetPR05CherubDamageStrength(system.Slots[0], 3f, out float strength3));
            Assert.Equal(1.5f, strength3);
            Assert.True(f.Port.TryGetPR05CherubDamageStrength(system.Slots[0], 1f, out float strength1));
            Assert.Equal(1f, strength1);
            Assert.True(f.Port.TryGetPR05CherubDamageStrength(system.Slots[0], 0.5f, out float strengthHalf));
            Assert.Equal(0.875f, strengthHalf);
            Assert.All(system.Slots, child => Assert.Equal(40f, child.BaseDamage));

            Assert.False(f.Port.SynchronizePR05CherubAttack(system.Slots[0]));
            Assert.Empty(f.Runtime.PR05WriteMasks);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.Restored);
            Assert.False(released.RuntimePending);
            Assert.Empty(f.Runtime.PR05RestoreMasks);
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.False(f.Port.TryGetPR05CherubDamageStrength(system.Slots[0], 2f, out _));
        }

        [Fact]
        public void EfficiencyFormulaMatchesNativeDefaultAndIsScopedToLivePR05Owner()
        {
            // Native default: 1 + 0.125 * (PSM - 1); efficiency only replaces the coefficient.
            Assert.Equal(1.125f, PrayerRuntimeGates.CalculatePR05CherubDamageStrength(2f, 0.125f));
            Assert.Equal(1.25f, PrayerRuntimeGates.CalculatePR05CherubDamageStrength(3f, 0.125f));
            Assert.Equal(1f, PrayerRuntimeGates.CalculatePR05CherubDamageStrength(3f, 0f));
            Assert.Equal(1f, PrayerRuntimeGates.CalculatePR05CherubDamageStrength(1f, 0.5f));
            Assert.Equal(1.5f, PrayerRuntimeGates.CalculatePR05CherubDamageStrength(3f, 0.25f));

            Fixture noBinding = CreateFixture();
            FakePR05CherubSystem untuned = noBinding.Runtime.InstallPR05CherubSystem();
            Assert.False(noBinding.Port.TryGetPR05CherubDamageStrength(untuned.Slots[0], 2f, out float none));
            Assert.Equal(0f, none);
            Assert.Empty(noBinding.Runtime.Calls);

            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem();
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(minDistanceAttack: 6.5f)).Published);
            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.False(f.Port.TryGetPR05CherubDamageStrength(system.Slots[0], 2f, out float omitted));
            Assert.Equal(0f, omitted);

            // Supplying the same value with an efficiency override is an active formula publication.
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(minDistanceAttack: 6.5f, prayerStrengthEfficiency: 0.125f)).Published);
            Assert.True(f.Port.TryGetPR05CherubDamageStrength(system.Slots[0], 2f, out float nativeEquivalent));
            Assert.Equal(1.125f, nativeEquivalent);
            int writes = f.Runtime.PR05WriteMasks.Count;

            // The formula only reads the passed PrayerStrengthMultiplier; no host write or mutation.
            Assert.Equal(writes, f.Runtime.PR05WriteMasks.Count);
            Assert.Equal(6.5f, system.MinDistanceAttack);
            Assert.All(system.Slots, child => Assert.Equal(40f, child.BaseDamage));

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.False(f.Port.TryGetPR05CherubDamageStrength(system.Slots[0], 2f, out _));
        }

        [Fact]
        public void SystemOnlyTuningDoesNotManageOrDiagnoseMissingCherubChildren()
        {
            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem(
                minDistanceAttack: 10f,
                checkEnemyLapse: 1f,
                cherubBaseDamages: new[] { 12f, 18f, 24f, 30f, 36f, 42f, 48f });
            FakePR05CherubChild removedFirst = system.Slots[0];
            system.RemoveCherub(0);

            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    minDistanceAttack: 6.5f,
                    checkEnemyLapse: 0.5f,
                    prayerStrengthEfficiency: 0.25f)).Published);

            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.Equal(6.5f, system.MinDistanceAttack);
            Assert.Equal(0.5f, system.CheckEnemyLapse);
            Assert.Equal(PR05CherubSystemFields.SystemFields, Assert.Single(f.Runtime.PR05WriteMasks));
            Assert.Empty(f.Runtime.Diagnostics);

            Assert.False(f.Port.SynchronizePR05CherubAttack(system.Slots[1]));
            Assert.False(f.Port.SynchronizePR05CherubAttack(removedFirst));
            Assert.Single(f.Runtime.PR05WriteMasks);
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.Equal(18f, system.Slots[1].BaseDamage);

            Assert.True(f.Port.TryGetPR05CherubDamageStrength(system.Slots[1], 2f, out float strength));
            Assert.Equal(1.25f, strength);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.Restored);
            Assert.False(released.RuntimePending);
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Equal(PR05CherubSystemFields.SystemFields, Assert.Single(f.Runtime.PR05RestoreMasks));
            Assert.Equal(10f, system.MinDistanceAttack);
            Assert.Equal(1f, system.CheckEnemyLapse);
            Assert.Equal(18f, system.Slots[1].BaseDamage);
        }

        [Fact]
        public void ProgressiveSpawnIsCapturedAtLaterUpdateWithoutDiagnosingNotYetSpawnedSlots()
        {
            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem();
            system.RemoveCherub(0);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    minDistanceAttack: 6.5f,
                    checkEnemyLapse: 0.5f,
                    cherubBaseDamage: new float?[] { 11f, 22f, null, null, null, null, null })).Published);

            // First native Update sees only the six spawned slots; slot 0 is not diagnosed as lost.
            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.Equal(1, f.Runtime.PR05ReadCount);
            Assert.Equal(PR05CherubSystemFields.SystemFields, Assert.Single(f.Runtime.PR05WriteMasks));
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.Equal(40f, system.Slots[1].BaseDamage);

            // The later progressive spawn is captured before its first override is composed.
            FakePR05CherubChild spawned = system.SpawnCherub(0, 25f);
            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.Equal(2, f.Runtime.PR05ReadCount);
            Assert.Single(f.Runtime.PR05WriteMasks);
            Assert.Empty(f.Runtime.Diagnostics);

            Assert.True(f.Port.SynchronizePR05CherubAttack(spawned));
            Assert.Equal(11f, spawned.BaseDamage);
            Assert.Equal(PR05CherubFields.ChildBit(0), f.Runtime.PR05WriteMasks[1]);
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[1]));
            Assert.Equal(22f, system.Slots[1].BaseDamage);

            // Once captured, losing that child is a concrete pending diagnostic.
            system.DestroyCherub(0);
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[1]));
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("generated cherub child 0", diagnostic);
            Assert.Contains("native slot 0", diagnostic);
            Assert.Contains("missing, destroyed, or replaced", diagnostic);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.Equal(diagnostic, released.Diagnostic);
            Assert.Single(f.Runtime.Diagnostics);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.Equal(11f, spawned.BaseDamage);
            Assert.Equal(40f, system.Slots[1].BaseDamage);
            Assert.Equal(
                PR05CherubSystemFields.SystemFields | PR05CherubFields.ChildBit(1),
                Assert.Single(f.Runtime.PR05RestoreMasks));
        }

        [Fact]
        public void MissingChildNeverCapturedAtFirstAttackIsNotDiagnosedAndSiblingStillApplies()
        {
            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem();
            system.RemoveCherub(0);
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(cherubBaseDamage: new float?[] { 11f, 22f, null, null, null, null, null })).Published);

            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[1]));
            Assert.Equal(22f, system.Slots[1].BaseDamage);
            Assert.Null(system.Slots[0]);
            Assert.Equal(PR05CherubFields.ChildBit(1), Assert.Single(f.Runtime.PR05WriteMasks));
            Assert.Empty(f.Runtime.Diagnostics);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.Restored);
            Assert.False(released.RuntimePending);
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.Equal(0, f.Port.PendingRestorationCount);
            Assert.Equal(40f, system.Slots[1].BaseDamage);
            Assert.Equal(10f, system.MinDistanceAttack);
            Assert.Equal(1f, system.CheckEnemyLapse);
            Assert.Equal(PR05CherubFields.ChildBit(1), Assert.Single(f.Runtime.PR05RestoreMasks));
        }

        [Fact]
        public void DestroyedChildDuringActiveHooksIsNotResurrectedAndSiblingRestoreContinues()
        {
            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem();
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    minDistanceAttack: 6.5f,
                    checkEnemyLapse: 0.5f,
                    cherubBaseDamage: new float?[] { 11f, 22f, null, null, null, null, null })).Published);
            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[0]));
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[1]));

            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    minDistanceAttack: 6.5f,
                    checkEnemyLapse: 0.5f,
                    cherubBaseDamage: new float?[] { 60f, 66f, null, null, null, null, null })).Published);
            FakePR05CherubChild destroyedFirst = system.Slots[0];
            system.DestroyCherub(0);

            // The live sibling still receives its next native read value.
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[1]));
            Assert.Equal(66f, system.Slots[1].BaseDamage);
            Assert.Equal(11f, destroyedFirst.BaseDamage);

            // A late native hit from the destroyed child cannot write or rebind that slot.
            Assert.False(f.Port.SynchronizePR05CherubAttack(destroyedFirst));
            Assert.Equal(11f, destroyedFirst.BaseDamage);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("generated cherub child 0", diagnostic);
            Assert.Contains("native slot 0", diagnostic);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.Equal(diagnostic, released.Diagnostic);
            Assert.Single(f.Runtime.Diagnostics);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.False(destroyedFirst.Alive);
            Assert.Same(destroyedFirst, system.Slots[0]);
            Assert.Equal(11f, destroyedFirst.BaseDamage);
            Assert.Equal(40f, system.Slots[1].BaseDamage);
            Assert.Equal(
                PR05CherubSystemFields.SystemFields | PR05CherubFields.ChildBit(1),
                Assert.Single(f.Runtime.PR05RestoreMasks));
        }

        [Fact]
        public void ReplacedChildIsNotWrittenOrRestoredAndReplacementRemainsUntouched()
        {
            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem();
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    minDistanceAttack: 6.5f,
                    checkEnemyLapse: 0.5f,
                    cherubBaseDamage: new float?[] { 11f, 22f, null, null, null, null, null })).Published);
            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[0]));
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[1]));
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    minDistanceAttack: 6.5f,
                    checkEnemyLapse: 0.5f,
                    cherubBaseDamage: new float?[] { 60f, 66f, null, null, null, null, null })).Published);

            FakePR05CherubChild oldFirst = system.Slots[0];
            FakePR05CherubChild replacement = system.ReplaceCherub(0, 55f);

            // The replacement resolves to slot 0, but the captured original handle is stale, so the
            // port must not inject the old child's pending value into the replacement.
            Assert.False(f.Port.SynchronizePR05CherubAttack(replacement));
            Assert.Equal(55f, replacement.BaseDamage);
            Assert.Equal(11f, oldFirst.BaseDamage);

            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[1]));
            Assert.Equal(66f, system.Slots[1].BaseDamage);
            Assert.Equal(55f, replacement.BaseDamage);
            Assert.Equal(11f, oldFirst.BaseDamage);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("generated cherub child 0", diagnostic);
            Assert.Contains("missing, destroyed, or replaced", diagnostic);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.Equal(diagnostic, released.Diagnostic);
            Assert.Single(f.Runtime.Diagnostics);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            Assert.False(oldFirst.Alive);
            Assert.True(replacement.Alive);
            Assert.Same(replacement, system.Slots[0]);
            Assert.Equal(11f, oldFirst.BaseDamage);
            Assert.Equal(55f, replacement.BaseDamage);
            Assert.Equal(40f, system.Slots[1].BaseDamage);
            Assert.Equal(
                PR05CherubSystemFields.SystemFields | PR05CherubFields.ChildBit(1),
                Assert.Single(f.Runtime.PR05RestoreMasks));
        }

        [Fact]
        public void ChildLostOnlyAtReleaseIsPendingOnceAndLiveSiblingIsRestored()
        {
            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem();
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    minDistanceAttack: 6.5f,
                    checkEnemyLapse: 0.5f,
                    cherubBaseDamage: new float?[] { 11f, 22f, null, null, null, null, null })).Published);
            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[0]));
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[1]));

            FakePR05CherubChild removedFirst = system.Slots[0];
            system.RemoveCherub(0);
            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.HadBinding);
            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.NotNull(released.Diagnostic);
            Assert.Contains("generated cherub child 0", released.Diagnostic);
            Assert.Contains("native slot 0", released.Diagnostic);
            Assert.Contains("missing, destroyed, or replaced", released.Diagnostic);
            Assert.Contains("runtime result is pending", released.Diagnostic);
            Assert.Equal(released.Diagnostic, Assert.Single(f.Runtime.Diagnostics));
            Assert.Equal(1, f.Port.PendingRestorationCount);

            Assert.False(removedFirst.Alive);
            Assert.Null(system.Slots[0]);
            Assert.Equal(11f, removedFirst.BaseDamage);
            Assert.Equal(40f, system.Slots[1].BaseDamage);
            Assert.Equal(
                PR05CherubSystemFields.SystemFields | PR05CherubFields.ChildBit(1),
                Assert.Single(f.Runtime.PR05RestoreMasks));
        }

        [Fact]
        public void DeadWholeCherubSystemDoesNotBlockAnotherLiveSystemOrItsChildRestore()
        {
            Fixture f = CreateFixture();
            FakePR05CherubSystem live = f.Runtime.InstallPR05CherubSystem(
                minDistanceAttack: 10f,
                checkEnemyLapse: 1f,
                cherubBaseDamages: new[] { 12f, 18f, 24f, 30f, 36f, 42f, 48f });
            FakePR05CherubSystem lost = f.Runtime.InstallPR05CherubSystem(
                minDistanceAttack: 20f,
                checkEnemyLapse: 2f,
                cherubBaseDamages: new[] { 50f, 51f, 52f, 53f, 54f, 55f, 56f });
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    minDistanceAttack: 6.5f,
                    checkEnemyLapse: 0.5f,
                    cherubBaseDamage: new float?[] { 11f, 22f, null, null, null, null, null })).Published);
            Assert.True(f.Port.SynchronizePR05CherubSystem(live, PR05CherubSystemFields.SystemFields));
            Assert.True(f.Port.SynchronizePR05CherubSystem(lost, PR05CherubSystemFields.SystemFields));
            Assert.True(f.Port.SynchronizePR05CherubAttack(live.Slots[0]));
            Assert.True(f.Port.SynchronizePR05CherubAttack(lost.Slots[0]));

            f.Runtime.DestroyPR05CherubSystem(lost);
            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);

            Assert.True(released.HadBinding);
            Assert.False(released.Restored);
            Assert.True(released.RuntimePending);
            Assert.NotNull(released.Diagnostic);
            Assert.Contains("PR05", released.Diagnostic);
            Assert.Contains(CherubState, released.Diagnostic);
            Assert.Contains("one generated cherub-system owner", released.Diagnostic);
            Assert.Contains("destroyed, replaced, or unreachable", released.Diagnostic);
            Assert.Contains("runtime result is pending", released.Diagnostic);
            Assert.Equal(released.Diagnostic, Assert.Single(f.Runtime.Diagnostics));
            Assert.Equal(1, f.Port.PendingRestorationCount);

            Assert.Equal(10f, live.MinDistanceAttack);
            Assert.Equal(1f, live.CheckEnemyLapse);
            Assert.Equal(12f, live.Slots[0].BaseDamage);
            Assert.Equal(6.5f, lost.MinDistanceAttack);
            Assert.Equal(0.5f, lost.CheckEnemyLapse);
            Assert.Equal(11f, lost.Slots[0].BaseDamage);
            Assert.Equal(
                PR05CherubSystemFields.SystemFields | PR05CherubFields.ChildBit(0),
                Assert.Single(f.Runtime.PR05RestoreMasks));
            Assert.Equal(0, f.Port.PR05CherubSystemOwnerCount);
            Assert.Null(f.Port.PR05CherubSystemOverride);
        }

        [Fact]
        public void ConflictingOwnerCannotReplaceThePublishedPR05Override()
        {
            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem();
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(minDistanceAttack: 6.5f, prayerStrengthEfficiency: 0.25f)).Published);
            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));

            object otherOwner = new object();
            PrayerRuntimeApplyResult conflict = f.Port.Acquire(
                otherOwner,
                f.Target,
                Pr05,
                Tuning(minDistanceAttack: 9f, prayerStrengthEfficiency: 0.5f));

            Assert.True(conflict.Rejected);
            Assert.Equal(6.5f, f.Port.PR05CherubSystemOverride!.MinDistanceAttack);
            Assert.Equal(6.5f, system.MinDistanceAttack);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR05", diagnostic);
            Assert.Contains("already owned by another active patch", diagnostic);
            Assert.Contains("existing override stays published", diagnostic);

            Assert.False(f.Port.Release(otherOwner).HadBinding);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(10f, system.MinDistanceAttack);
        }

        [Fact]
        public void DestroyedOwnerObservedAtANativeHookIsDiagnosedAndRemovedFromTheLedger()
        {
            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem();
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(minDistanceAttack: 6.5f, checkEnemyLapse: 0.5f)).Published);
            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));

            f.Runtime.DestroyPR05CherubSystem(system);
            bool handled = f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields);

            Assert.False(handled);
            Assert.Equal(0, f.Port.PR05CherubSystemOwnerCount);
            Assert.Equal(1, f.Port.PendingRestorationCount);
            string diagnostic = Assert.Single(f.Runtime.Diagnostics);
            Assert.Contains("PR05", diagnostic);
            Assert.Contains(CherubState, diagnostic);
            Assert.Contains("could not be kept active", diagnostic);
            Assert.Contains("a generated cherub-system owner is destroyed, replaced, or unreachable", diagnostic);
            Assert.Contains("runtime result is pending", diagnostic);

            PrayerRuntimeReleaseResult released = f.Port.Release(f.Owner);
            Assert.True(released.HadBinding);
            Assert.True(released.Restored);
            Assert.Single(f.Runtime.Diagnostics);
        }

        [Fact]
        public void RecreatedPrayerTargetRestoresLiveGeneratedOwnersBeforeTheNextAcquire()
        {
            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem();
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    minDistanceAttack: 6.5f,
                    checkEnemyLapse: 0.5f,
                    cherubBaseDamage: new float?[] { 11f, 22f, null, null, null, null, null })).Published);
            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[0]));
            Assert.Equal(6.5f, system.MinDistanceAttack);
            Assert.Equal(11f, system.Slots[0].BaseDamage);

            f.Port.ForgetForRecreatedTarget(f.Owner);

            Assert.Equal(10f, system.MinDistanceAttack);
            Assert.Equal(1f, system.CheckEnemyLapse);
            Assert.Equal(40f, system.Slots[0].BaseDamage);
            Assert.Equal(0, f.Port.PR05CherubSystemOwnerCount);
            Assert.Null(f.Port.PR05CherubSystemOverride);
            Assert.Empty(f.Runtime.Diagnostics);

            var recreatedTarget = new FakeItemTarget(Pr05, true);
            PrayerRuntimeApplyResult reapplied = f.Port.Acquire(
                f.Owner,
                recreatedTarget,
                Pr05,
                Tuning(
                    minDistanceAttack: 5f,
                    cherubBaseDamage: new float?[] { null, 25f, null, null, null, null, null }));
            Assert.True(reapplied.Published);

            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.Equal(5f, system.MinDistanceAttack);
            Assert.Equal(1f, system.CheckEnemyLapse);
            Assert.Equal(40f, system.Slots[0].BaseDamage);
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[1]));
            Assert.Equal(25f, system.Slots[1].BaseDamage);
            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(10f, system.MinDistanceAttack);
            Assert.Equal(40f, system.Slots[1].BaseDamage);
        }

        [Fact]
        public void WrongTypedHandlesAndNoBindingAreBehaviorNeutralNoOps()
        {
            Fixture noBinding = CreateFixture();
            FakePR05CherubSystem untuned = noBinding.Runtime.InstallPR05CherubSystem();
            Assert.False(noBinding.Port.SynchronizePR05CherubSystem(untuned, PR05CherubSystemFields.SystemFields));
            Assert.False(noBinding.Port.SynchronizePR05CherubAttack(untuned.Slots[0]));
            Assert.False(noBinding.Port.TryGetPR05CherubDamageStrength(untuned.Slots[0], 2f, out float none));
            Assert.Equal(0f, none);
            Assert.Empty(noBinding.Runtime.Calls);
            Assert.Empty(noBinding.Runtime.Diagnostics);

            Fixture f = CreateFixture();
            FakePR05CherubSystem system = f.Runtime.InstallPR05CherubSystem();
            Assert.True(f.Port.Acquire(
                f.Owner,
                f.Target,
                Pr05,
                Tuning(
                    minDistanceAttack: 6.5f,
                    prayerStrengthEfficiency: 0.25f,
                    cherubBaseDamage: new float?[] { 11f, null, null, null, null, null, null })).Published);
            Assert.True(f.Port.SynchronizePR05CherubSystem(system, PR05CherubSystemFields.SystemFields));
            Assert.True(f.Port.SynchronizePR05CherubAttack(system.Slots[0]));
            int callsBefore = f.Runtime.Calls.Count;
            int writesBefore = f.Runtime.PR05WriteMasks.Count;

            object wrong = new object();
            Assert.False(f.Port.SynchronizePR05CherubSystem(wrong, PR05CherubSystemFields.SystemFields));
            Assert.False(f.Port.SynchronizePR05CherubAttack(wrong));
            Assert.False(f.Port.TryGetPR05CherubDamageStrength(wrong, 2f, out float strength));
            Assert.Equal(0f, strength);
            Assert.Equal(callsBefore, f.Runtime.Calls.Count);
            Assert.Equal(writesBefore, f.Runtime.PR05WriteMasks.Count);
            Assert.Empty(f.Runtime.Diagnostics);
            Assert.Equal(1, f.Port.PR05CherubSystemOwnerCount);
            Assert.Equal(11f, system.Slots[0].BaseDamage);
            Assert.Equal(6.5f, system.MinDistanceAttack);

            Assert.True(f.Port.Release(f.Owner).Restored);
            Assert.Equal(40f, system.Slots[0].BaseDamage);
            Assert.Equal(10f, system.MinDistanceAttack);
        }

        private static Fixture CreateFixture(string nativeId = Pr05, bool isPrayer = true)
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
            float? minDistanceAttack = null,
            float? checkEnemyLapse = null,
            float? prayerStrengthEfficiency = null,
            float?[]? cherubBaseDamage = null)
        {
            PR05CherubBaseDamageTuning damages = null!;
            if (cherubBaseDamage != null)
            {
                damages = new PR05CherubBaseDamageTuning();
                for (int i = 0; i < cherubBaseDamage.Length; i++)
                    damages.Slots[i] = cherubBaseDamage[i];
            }

            return new PrayerRuntimeTuning
            {
                pr05 = new PR05PrayerRuntimeTuning
                {
                    minDistanceAttack = minDistanceAttack,
                    checkEnemyLapse = checkEnemyLapse,
                    prayerStrengthEfficiency = prayerStrengthEfficiency,
                    cherubBaseDamage = damages,
                },
            };
        }

        private static PrayerRuntimeTuning TuningForField(string field, float value)
        {
            switch (field)
            {
                case "minDistanceAttack":
                    return Tuning(minDistanceAttack: value);
                case "checkEnemyLapse":
                    return Tuning(checkEnemyLapse: value);
                case "prayerStrengthEfficiency":
                    return Tuning(prayerStrengthEfficiency: value);
                default:
                    throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown PR05 field.");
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
