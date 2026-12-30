using Blasphemous.Framework.Stats.Patches;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
using Gameplay.GameControllers.Entities;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Tools.Items;
using UnityEngine;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// PR12's raw radial effect inputs. These tests exercise the Values writer against native
    /// reference types without running a game; live radial behavior is evidence owned by #175.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class PR12RawRadialValuesTests
    {
        [Fact]
        public void RawRadialInputsRoundTripThroughValuesJsonIncludingExplicitZeroAndFalse()
        {
            var values = new PenitentAreaAttackValues
            {
                attackRangeRadius = 0f,
                rawDamage = 0f,
                delayBetweenHitsSeconds = 0f,
                slowTimeDuration = 0f,
                force = 0f,
                unavoidable = false,
                damageType = DamageArea.DamageType.Normal,
            };
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();

            JObject json = JObject.Parse(JsonConvert.SerializeObject(values, settings));
            var readBack = JsonConvert.DeserializeObject<PenitentAreaAttackValues>(json.ToString(), settings)!;

            Assert.Equal(0f, readBack.attackRangeRadius);
            Assert.Equal(0f, readBack.rawDamage);
            Assert.Equal(0f, readBack.delayBetweenHitsSeconds);
            Assert.Equal(0f, readBack.slowTimeDuration);
            Assert.Equal(0f, readBack.force);
            Assert.False(readBack.unavoidable);
            Assert.Equal(DamageArea.DamageType.Normal, readBack.damageType);

            var omitted = new PenitentAreaAttackValues();
            JObject omittedJson = JObject.Parse(JsonConvert.SerializeObject(omitted, settings));
            Assert.Null(omittedJson["rawDamage"]);
            Assert.Null(omittedJson["force"]);
            Assert.Null(omittedJson["unavoidable"]);
            Assert.Null(omittedJson["damageType"]);
        }

        [Fact]
        public void ReadCapturesEveryRawRadialInputAndRecreationRestoresThem()
        {
            const float radius = 4.25f;
            const float amount = 210f;
            const float delay = 0.35f;
            const float slowTime = 0.6f;
            const float force = 3.5f;
            var vanilla = NewTarget();
            SetField(vanilla, "Radius", radius);
            SetField(vanilla, "damageDelay", delay);
            SetField(vanilla, "slowTimeDuration", slowTime);
            SetField(vanilla, "Amount", amount);
            SetField(vanilla, "Force", force);
            SetField(vanilla, "Unnavoidable", true);
            SetField(vanilla, "DamageType", DamageArea.DamageType.Heavy);
            SetField(vanilla, "DamageElement", DamageArea.DamageElement.Fire);
            SetField(vanilla, "attackHit", new Hit
            {
                AttackingEntity = (GameObject)FormatterServices.GetUninitializedObject(typeof(GameObject)),
            });
            var snapshot = new PenitentAreaAttackValues();

            snapshot.GetValueFrom(vanilla);

            Assert.Equal(radius, snapshot.attackRangeRadius);
            Assert.Equal(amount, snapshot.rawDamage);
            Assert.Equal(delay, snapshot.delayBetweenHitsSeconds);
            Assert.Equal(slowTime, snapshot.slowTimeDuration);
            Assert.Equal(force, snapshot.force);
            Assert.True(snapshot.unavoidable);
            Assert.Equal(DamageArea.DamageType.Heavy, snapshot.damageType);
            Assert.Equal(amount, snapshot.hitData.basePrayerDamage);

            PenitentAreaAttack recreated = NewTarget();
            snapshot.SetValueTo(recreated);

            Assert.Equal(radius, GetField<float>(recreated, "Radius"));
            Assert.Equal(amount, GetField<float>(recreated, "Amount"));
            Assert.Equal(delay, GetField<float>(recreated, "damageDelay"));
            Assert.Equal(slowTime, GetField<float>(recreated, "slowTimeDuration"));
            Assert.Equal(force, GetField<float>(recreated, "Force"));
            Assert.True(GetField<bool>(recreated, "Unnavoidable"));
            Assert.Equal(DamageArea.DamageType.Heavy, GetField<DamageArea.DamageType>(recreated, "DamageType"));
            Assert.Equal(DamageArea.DamageElement.Fire, GetField<DamageArea.DamageElement>(recreated, "DamageElement"));
        }

        [Fact]
        public void FreshAdditionReceivesEveryModeledRawRadialInput()
        {
            PenitentAreaAttack added = NewTarget();
            var values = new PenitentAreaAttackValues
            {
                attackRangeRadius = 4.25f,
                rawDamage = 210f,
                delayBetweenHitsSeconds = 0.35f,
                slowTimeDuration = 0.6f,
                force = 3.5f,
                unavoidable = true,
                damageType = DamageArea.DamageType.Critical,
            };

            values.SetValueTo(added);

            Assert.Equal(4.25f, GetField<float>(added, "Radius"));
            Assert.Equal(210f, GetField<float>(added, "Amount"));
            Assert.Equal(0.35f, GetField<float>(added, "damageDelay"));
            Assert.Equal(0.6f, GetField<float>(added, "slowTimeDuration"));
            Assert.Equal(3.5f, GetField<float>(added, "Force"));
            Assert.True(GetField<bool>(added, "Unnavoidable"));
            Assert.Equal(DamageArea.DamageType.Critical, GetField<DamageArea.DamageType>(added, "DamageType"));
        }

        [Fact]
        public void ExplicitZerosAndFalseAreWrittenToAFreshNativeValidTarget()
        {
            PenitentAreaAttack added = NewTarget();
            SetField(added, "Radius", 7f);
            SetField(added, "Amount", 99f);
            SetField(added, "damageDelay", 2f);
            SetField(added, "slowTimeDuration", 3f);
            SetField(added, "Force", 4f);
            SetField(added, "Unnavoidable", true);
            SetField(added, "DamageType", DamageArea.DamageType.Heavy);
            var values = new PenitentAreaAttackValues
            {
                attackRangeRadius = 0f,
                rawDamage = 0f,
                delayBetweenHitsSeconds = 0f,
                slowTimeDuration = 0f,
                force = 0f,
                unavoidable = false,
                damageType = DamageArea.DamageType.Normal,
            };

            values.SetValueTo(added);

            Assert.Equal(0f, GetField<float>(added, "Radius"));
            Assert.Equal(0f, GetField<float>(added, "Amount"));
            Assert.Equal(0f, GetField<float>(added, "damageDelay"));
            Assert.Equal(0f, GetField<float>(added, "slowTimeDuration"));
            Assert.Equal(0f, GetField<float>(added, "Force"));
            Assert.False(GetField<bool>(added, "Unnavoidable"));
            Assert.Equal(DamageArea.DamageType.Normal, GetField<DamageArea.DamageType>(added, "DamageType"));
        }

        [Fact]
        public void InvalidDamageTypeAndStructurallyUnsafeNumbersAreDiagnosedAndNeverWritten()
        {
            PenitentAreaAttack target = NewTarget();
            SetField(target, "Radius", 7f);
            SetField(target, "Amount", 99f);
            SetField(target, "damageDelay", 2f);
            SetField(target, "slowTimeDuration", 3f);
            SetField(target, "Force", 4f);
            SetField(target, "DamageType", DamageArea.DamageType.Heavy);
            var values = new PenitentAreaAttackValues
            {
                attackRangeRadius = float.NaN,
                rawDamage = -1f,
                delayBetweenHitsSeconds = float.PositiveInfinity,
                slowTimeDuration = -0.5f,
                force = float.NegativeInfinity,
                damageType = (DamageArea.DamageType)999,
            };

            string diagnostic = values.DescribeInvalidRawInputs();

            Assert.NotNull(diagnostic);
            Assert.Contains("attackRangeRadius", diagnostic);
            Assert.Contains("rawDamage", diagnostic);
            Assert.Contains("delayBetweenHitsSeconds", diagnostic);
            Assert.Contains("slowTimeDuration", diagnostic);
            Assert.Contains("force", diagnostic);
            Assert.Contains("damageType", diagnostic);
            Assert.Contains("999", diagnostic);

            values.SetValueTo(target);

            Assert.Equal(7f, GetField<float>(target, "Radius"));
            Assert.Equal(99f, GetField<float>(target, "Amount"));
            Assert.Equal(2f, GetField<float>(target, "damageDelay"));
            Assert.Equal(3f, GetField<float>(target, "slowTimeDuration"));
            Assert.Equal(4f, GetField<float>(target, "Force"));
            Assert.Equal(DamageArea.DamageType.Heavy, GetField<DamageArea.DamageType>(target, "DamageType"));
        }

        [Fact]
        public void InvalidRawRadialValuesAreReportedByTheApplierWithoutThrowing()
        {
            var items = new FakeItemPatchHost();
            items.AddTarget("PR12", isPrayer: true);
            var data = new InventoryItemData("PR12")
            {
                effectAdditions =
                [
                    new PenitentAreaAttackValues
                    {
                        rawDamage = -5f,
                        damageType = (DamageArea.DamageType)999,
                    },
                ],
            };
            var applier = new ItemPatchApplier(data, items);

            Assert.True(applier.Apply());
            string diagnostic = Assert.Single(items.Diagnostics);
            Assert.Contains("PenitentAreaAttackValues", diagnostic);
            Assert.Contains("rawDamage", diagnostic);
            Assert.Contains("damageType", diagnostic);
        }

        [Fact]
        public void FakeApplierReplacementReceivesAuthoredInputsAndRevertRestoresTheCapturedNativeInspector()
        {
            const float radius = 7f;
            const float amount = 210f;
            const float delay = 0.5f;
            const float slowTime = 0.5f;
            const float force = 4f;
            PenitentAreaAttack vanillaNative = NewTarget();
            SetField(vanillaNative, "Radius", radius);
            SetField(vanillaNative, "Amount", amount);
            SetField(vanillaNative, "damageDelay", delay);
            SetField(vanillaNative, "slowTimeDuration", slowTime);
            SetField(vanillaNative, "Force", force);
            SetField(vanillaNative, "Unnavoidable", true);
            SetField(vanillaNative, "DamageType", DamageArea.DamageType.Heavy);
            SetField(vanillaNative, "DamageElement", DamageArea.DamageElement.Fire);
            LayerMask vanillaMask = LayerMaskWithValue(13);
            SetField(vanillaNative, "damageMask", vanillaMask);
            SetField(vanillaNative, "HitSound", "vanilla-hit-sound");
            SetField(vanillaNative, "attackHit", new Hit
            {
                AttackingEntity = (GameObject)FormatterServices.GetUninitializedObject(typeof(GameObject)),
            });
            var captured = new PenitentAreaAttackValues();
            captured.GetValueFrom(vanillaNative);

            var items = new FakeItemPatchHost();
            FakeItemTarget item = items.AddTarget("PR12", isPrayer: true);
            var vanillaFake = new FakeItemComponent(typeof(PenitentAreaAttack)) { Values = captured };
            item.Components.Add(vanillaFake);
            var natives = new Dictionary<FakeItemComponent, PenitentAreaAttack>();
            items.ComponentCreated = component =>
            {
                if (component.ScriptType == typeof(PenitentAreaAttack))
                    natives[component] = NewTarget();
            };
            items.EffectValuesApplied = (component, values) =>
            {
                if (values is PenitentAreaAttackValues authored)
                    authored.SetValueTo(natives[component]);
            };
            var data = new InventoryItemData("PR12")
            {
                effectAdditions =
                [
                    new PenitentAreaAttackValues
                    {
                        attackRangeRadius = 1.5f,
                        rawDamage = 80f,
                        delayBetweenHitsSeconds = 0.125f,
                        slowTimeDuration = 0.25f,
                        force = 2.5f,
                        unavoidable = false,
                        damageType = DamageArea.DamageType.Critical,
                    },
                ],
                effectDeletions = [new PenitentAreaAttackValues { rawDamage = amount }],
            };
            var applier = new ItemPatchApplier(data, items);

            Assert.True(applier.Apply());
            FakeItemComponent added = Assert.Single(item.Components.Where(component => !component.Destroyed));
            Assert.NotSame(vanillaFake, added);
            PenitentAreaAttack addedNative = natives[added];
            Assert.Equal(1.5f, GetField<float>(addedNative, "Radius"));
            Assert.Equal(80f, GetField<float>(addedNative, "Amount"));
            Assert.Equal(0.125f, GetField<float>(addedNative, "damageDelay"));
            Assert.Equal(0.25f, GetField<float>(addedNative, "slowTimeDuration"));
            Assert.Equal(2.5f, GetField<float>(addedNative, "Force"));
            Assert.False(GetField<bool>(addedNative, "Unnavoidable"));
            Assert.Equal(DamageArea.DamageType.Critical, GetField<DamageArea.DamageType>(addedNative, "DamageType"));
            // The replacement also received the captured inspector values JSON does not author.
            Assert.Equal(DamageArea.DamageElement.Fire, GetField<DamageArea.DamageElement>(addedNative, "DamageElement"));
            Assert.Equal(vanillaMask, GetField<LayerMask>(addedNative, "damageMask"));
            Assert.Equal("vanilla-hit-sound", GetField<string>(addedNative, "HitSound"));

            Assert.True(applier.Revert());
            Assert.True(added.Destroyed);
            FakeItemComponent restored = Assert.Single(item.Components.Where(component => !component.Destroyed));
            Assert.NotSame(vanillaFake, restored);
            PenitentAreaAttack restoredNative = natives[restored];
            Assert.Equal(radius, GetField<float>(restoredNative, "Radius"));
            Assert.Equal(amount, GetField<float>(restoredNative, "Amount"));
            Assert.Equal(delay, GetField<float>(restoredNative, "damageDelay"));
            Assert.Equal(slowTime, GetField<float>(restoredNative, "slowTimeDuration"));
            Assert.Equal(force, GetField<float>(restoredNative, "Force"));
            Assert.True(GetField<bool>(restoredNative, "Unnavoidable"));
            Assert.Equal(DamageArea.DamageType.Heavy, GetField<DamageArea.DamageType>(restoredNative, "DamageType"));
            Assert.Equal(DamageArea.DamageElement.Fire, GetField<DamageArea.DamageElement>(restoredNative, "DamageElement"));
            Assert.Equal(vanillaMask, GetField<LayerMask>(restoredNative, "damageMask"));
            Assert.Equal("vanilla-hit-sound", GetField<string>(restoredNative, "HitSound"));
            Assert.Empty(items.Diagnostics);
        }

        [Theory]
        [InlineData(1f, 210f)]
        [InlineData(2f, 315f)]
        [InlineData(3f, 420f)]
        public void RawOnlyAmountDrivesNativeEquivalentHalfEfficiencyHitFormula(
            float prayerStrengthMultiplier,
            float expectedDamage)
        {
            var values = new PenitentAreaAttackValues { rawDamage = 210f };

            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[] { values });

            Assert.True(spec.PR12.IsActive());
            Assert.Equal(210f, spec.PR12.basePrayerDamage);
            Assert.Equal(0.5f, spec.PR12.prayerBonusEfficiency);
            Assert.Equal(expectedDamage, spec.PR12.ResolveFinalDamage(1f, prayerStrengthMultiplier));
        }

        [Fact]
        public void RawOnlyZeroAmountDrivesExplicitZeroWithSeededHalfEfficiency()
        {
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new ObjectEffectValues[]
            {
                new PenitentAreaAttackValues { rawDamage = 0f },
            });

            Assert.True(spec.PR12.IsActive());
            Assert.Equal(0f, spec.PR12.basePrayerDamage);
            Assert.Equal(0.5f, spec.PR12.prayerBonusEfficiency);
            float? finalDamage = spec.PR12.ResolveFinalDamage(1f, 3f);
            Assert.True(finalDamage.HasValue);
            Assert.Equal(0f, finalDamage.GetValueOrDefault(-1f));
        }

        [Fact]
        public void InvalidRawAmountNeverDrivesTheHitButAnExplicitHitDataStillWins()
        {
            foreach (float invalid in new[] { -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                PrayerHitSpec rawOnly = PrayerHitSpec.Resolve(new ObjectEffectValues[]
                {
                    new PenitentAreaAttackValues { rawDamage = invalid },
                });
                Assert.True(rawOnly.PR12.IsActive());
                Assert.Null(rawOnly.PR12.basePrayerDamage);
                Assert.Equal(0.5f, rawOnly.PR12.prayerBonusEfficiency);
                Assert.Null(rawOnly.PR12.ResolveFinalDamage(1f, 2f));

                PrayerHitSpec explicitHit = PrayerHitSpec.Resolve(new ObjectEffectValues[]
                {
                    new PenitentAreaAttackValues
                    {
                        rawDamage = invalid,
                        hitData = new HitPatchData { basePrayerDamage = 70f, prayerBonusEfficiency = 0.5f },
                    },
                });
                Assert.Equal(70f, explicitHit.PR12.basePrayerDamage);
                Assert.Equal(140f, explicitHit.PR12.ResolveFinalDamage(1f, 3f));
            }
        }

        [Fact]
        public void ExplicitHitDataWinsOverRawAmountAndNeitherLeavesThePostfixFallbackUntouched()
        {
            var explicitValues = new PenitentAreaAttackValues
            {
                rawDamage = 210f,
                hitData = new HitPatchData
                {
                    basePrayerDamage = 70f,
                    prayerBonusEfficiency = 0.5f,
                },
            };
            PrayerHitSpec explicitSpec = PrayerHitSpec.Resolve(new ObjectEffectValues[] { explicitValues });
            Assert.Equal(70f, explicitSpec.PR12.basePrayerDamage);
            Assert.Equal(0.5f, explicitSpec.PR12.prayerBonusEfficiency);
            Assert.Equal(140f, explicitSpec.PR12.ResolveFinalDamage(1f, 3f));

            var zeroValues = new PenitentAreaAttackValues
            {
                rawDamage = 210f,
                hitData = new HitPatchData { basePrayerDamage = 0f, prayerBonusEfficiency = 1f },
            };
            PrayerHitSpec zeroSpec = PrayerHitSpec.Resolve(new ObjectEffectValues[] { zeroValues });
            Assert.Equal(0f, zeroSpec.PR12.basePrayerDamage);
            Assert.Equal(0f, zeroSpec.PR12.ResolveFinalDamage(1f, 3f));

            var efficiencyOnlyValues = new PenitentAreaAttackValues
            {
                rawDamage = 210f,
                hitData = new HitPatchData { prayerBonusEfficiency = 0.75f },
            };
            PrayerHitSpec efficiencyOnlySpec = PrayerHitSpec.Resolve(new ObjectEffectValues[] { efficiencyOnlyValues });
            Assert.Null(efficiencyOnlySpec.PR12.basePrayerDamage);
            Assert.Equal(0.75f, efficiencyOnlySpec.PR12.prayerBonusEfficiency);
            Assert.Null(efficiencyOnlySpec.PR12.ResolveFinalDamage(1f, 3f));

            var multiplierOnlyValues = new PenitentAreaAttackValues
            {
                rawDamage = 210f,
                hitData = new HitPatchData { attackDamageMultiplier = 0.25f },
            };
            PrayerHitSpec multiplierOnlySpec = PrayerHitSpec.Resolve(new ObjectEffectValues[] { multiplierOnlyValues });
            Assert.Null(multiplierOnlySpec.PR12.basePrayerDamage);
            Assert.Equal(0.5f, multiplierOnlySpec.PR12.prayerBonusEfficiency);
            Assert.Null(multiplierOnlySpec.PR12.ResolveFinalDamage(1f, 3f));

            var omittedValues = new PenitentAreaAttackValues();
            PrayerHitSpec omittedSpec = PrayerHitSpec.Resolve(new ObjectEffectValues[] { omittedValues });
            Assert.True(omittedSpec.PR12.IsActive());
            Assert.Null(omittedSpec.PR12.basePrayerDamage);
            Assert.Equal(0.5f, omittedSpec.PR12.prayerBonusEfficiency);
            Assert.Null(omittedSpec.PR12.ResolveFinalDamage(1f, 3f));
        }

        private static PenitentAreaAttack NewTarget()
        {
            return (PenitentAreaAttack)FormatterServices.GetUninitializedObject(typeof(PenitentAreaAttack));
        }

        private static LayerMask LayerMaskWithValue(int value)
        {
            object boxed = FormatterServices.GetUninitializedObject(typeof(LayerMask));
            FieldInfo? maskField = FindField(typeof(LayerMask), "m_Mask");
            Assert.NotNull(maskField);
            maskField!.SetValue(boxed, value);
            return (LayerMask)boxed;
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo? field = FindField(target.GetType(), name);
            Assert.NotNull(field);
            field!.SetValue(target, value);
        }

        private static T GetField<T>(object target, string name)
        {
            FieldInfo? field = FindField(target.GetType(), name);
            Assert.NotNull(field);
            return (T)field!.GetValue(target);
        }

        private static FieldInfo? FindField(Type type, string name)
        {
            for (Type current = type; current != null; current = current.BaseType)
            {
                foreach (FieldInfo field in current.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                {
                    if (field.Name == name)
                        return field;
                }
            }
            return null;
        }
    }
}
