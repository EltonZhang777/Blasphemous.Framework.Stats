using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.Patches.RelicMechanicsPatches;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Pure tests for the RE10 TileableGeo contracts: layered authored radius/affected rules and the
    /// runtime-only effective equip outcome. A fake world host records every authored read and write;
    /// no Unity component, scene, inventory, or game runtime participates. Real geometry evidence is
    /// intentionally out of scope for these tests.
    /// </summary>
    public sealed class RelicTileableGeoMechanicsTests
    {
        private const string BlockPath = "Level/TileableGeo/Block";
        private const string OtherPath = "Level/TileableGeo/OtherBlock";

        [Fact]
        public void CatalogDefinesTileableGeoAuthoredFieldsAndRuntimeOnlyEquipInput()
        {
            Assert.Equal("TileableGeo", RelicFieldCatalog.TileableGeo.Key);
            Assert.Equal("Tools.Level.Actionables.TileableGeo", RelicFieldCatalog.TileableGeo.ComponentType);
            Assert.Equal(
                [RelicFieldIds.AffectedByRelic, RelicFieldIds.RelicEffectiveRadius, RelicFieldIds.RelicEquipped],
                RelicFieldCatalog.TileableGeo.Fields.Select(x => x.Name).ToArray());
            Assert.Equal(
                [RelicFieldValueKind.Boolean, RelicFieldValueKind.Single, RelicFieldValueKind.Boolean],
                RelicFieldCatalog.TileableGeo.Fields.Select(x => x.Kind).ToArray());
            Assert.Equal(
                [true, true, false],
                RelicFieldCatalog.TileableGeo.Fields.Select(x => x.IsAuthored).ToArray());
            Assert.Equal("TileableGeo.relicEquipped", RelicFieldCatalog.TileableGeo.Fields[2].QualifiedName);
            Assert.Contains(RelicFieldCatalog.TileableGeo, RelicFieldCatalog.Families);

            Assert.True(RelicFieldCatalog.TryFindFamily("TileableGeo", out RelicFieldFamily family));
            Assert.Same(RelicFieldCatalog.TileableGeo, family);
            Assert.True(RelicFieldCatalog.TryFindFamilyByComponentType(
                RelicFieldIds.TileableGeoComponentType,
                out RelicFieldFamily byType));
            Assert.Same(RelicFieldCatalog.TileableGeo, byType);
            Assert.True(RelicFieldCatalog.TryFindField("TileableGeo", "relicEffectiveRadius", out RelicFieldDefinition radius));
            Assert.True(radius.IsAuthored);
            Assert.True(RelicFieldCatalog.TryFindField("TileableGeo", "relicEquipped", out RelicFieldDefinition equipped));
            Assert.False(equipped.IsAuthored);

            // Geometry and presentation fields are deliberately outside the closed catalog.
            Assert.False(RelicFieldCatalog.TryFindField("TileableGeo", "maxSize", out _));
            Assert.False(RelicFieldCatalog.TryFindField("TileableGeo", "secondsToGrow", out _));
            Assert.False(RelicFieldCatalog.TryFindField("TileableGeo", "growCurve", out _));
            Assert.False(RelicFieldCatalog.TryFindField("TileableGeo", "currentState", out _));
        }

        [Fact]
        public void JsonContractRoundTripsTileableGeoFamilyAndInstanceRules()
        {
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
            var patch = new RelicMechanicsPatch
            {
                name = "tileable-geo-json",
                activeType = BaseStatsPatch.ActiveType.Manually,
                fieldRules =
                [
                    FamilyBool(RelicFieldIds.TileableGeo, RelicFieldIds.AffectedByRelic, false),
                    FamilyFloat(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEffectiveRadius, 18.5f),
                    InstanceFloat(
                        RelicFieldIds.TileableGeo,
                        RelicFieldIds.RelicEffectiveRadius,
                        4.25f,
                        "D01Z05S21",
                        OtherPath,
                        RelicFieldIds.TileableGeoComponentType,
                        1),
                    FamilyBool(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEquipped, false),
                    InstanceBool(
                        RelicFieldIds.TileableGeo,
                        RelicFieldIds.RelicEquipped,
                        true,
                        "D01Z05S21_LOGIC",
                        BlockPath,
                        RelicFieldIds.TileableGeoComponentType,
                        0),
                ],
            };

            BaseStatsPatch authored = patch;
            string json = JsonConvert.SerializeObject(authored, Formatting.None, settings);
            BaseStatsPatch? polymorphicCopy = JsonConvert.DeserializeObject<BaseStatsPatch>(json, settings);

            RelicMechanicsPatch copy = Assert.IsType<RelicMechanicsPatch>(polymorphicCopy);
            Assert.Equal("tileable-geo-json", copy!.name);
            Assert.Equal(BaseStatsPatch.ActiveType.Manually, copy.activeType);
            Assert.Equal(5, copy.fieldRules.Count);
            Assert.Equal(RelicFieldIds.TileableGeo, copy.fieldRules[0].family);
            Assert.Equal(RelicFieldIds.AffectedByRelic, copy.fieldRules[0].field);
            Assert.False(copy.fieldRules[0].boolValue);
            Assert.Null(copy.fieldRules[0].instance);
            Assert.Equal(18.5f, copy.fieldRules[1].floatValue);
            Assert.Equal(4.25f, copy.fieldRules[2].floatValue);
            RelicInstanceSelector radiusSelector = Assert.IsType<RelicInstanceSelector>(copy.fieldRules[2].instance);
            Assert.Equal("D01Z05S21", radiusSelector.scene);
            Assert.Equal(OtherPath, radiusSelector.path);
            Assert.Equal(RelicFieldIds.TileableGeoComponentType, radiusSelector.componentType);
            Assert.Equal(1, radiusSelector.occurrence);
            Assert.Equal(RelicFieldIds.RelicEquipped, copy.fieldRules[3].field);
            Assert.False(copy.fieldRules[3].boolValue);
            Assert.Equal(RelicFieldIds.RelicEquipped, copy.fieldRules[4].field);
            Assert.True(copy.fieldRules[4].boolValue);
            RelicInstanceSelector equipSelector = Assert.IsType<RelicInstanceSelector>(copy.fieldRules[4].instance);
            Assert.Equal("D01Z05S21_LOGIC", equipSelector.scene);
            Assert.Equal(BlockPath, equipSelector.path);
            Assert.Equal(0, equipSelector.occurrence);

            Assert.Contains("RelicMechanics.RelicMechanicsPatch", json);
            Assert.Contains("\"fieldRules\":", json);
            Assert.DoesNotContain("authoredValue", json);
            Assert.DoesNotContain("appliedValue", json);
            Assert.DoesNotContain("isApplied", json);
            Assert.DoesNotContain("externalConflict", json);
            Assert.DoesNotContain("\"plan\":", json);
        }

        [Fact]
        public void FamilyRadiusAppliesUniformlyToAllAuthoredVariantsWithoutTouchingGeometry()
        {
            var host = new FakeTileableHost();
            float[] authoredRadii = [9f, 10f, 11f, 12f, 13f, 15f, 16.75f];
            var targets = new List<FakeTileableTarget>();
            for (int index = 0; index < authoredRadii.Length; index++)
            {
                FakeTileableTarget target = Tileable(
                    radius: authoredRadii[index],
                    path: $"Level/TileableGeo/Block {index}",
                    maxSize: 37f + index,
                    secondsToGrow: 1.25f + index);
                targets.Add(target);
                host.Targets.Add(target);
            }
            var diagnostics = new List<string>();
            var patch = FieldPatch(
                "geo-family-radius",
                FamilyFloat(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEffectiveRadius, 18.5f));
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile([patch], p => true, diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.Equal(authoredRadii.Length, host.Writes.Count);
            for (int index = 0; index < targets.Count; index++)
            {
                FakeTileableTarget target = targets[index];
                Assert.Equal(18.5f, target.RelicEffectiveRadius);
                Assert.True(target.AffectedByRelic);
                Assert.Equal(37f + index, target.MaxSize);
                Assert.Equal(1.25f + index, target.SecondsToGrow);
                Assert.Equal(RelicTileableGeoGateAction.Show, RelicTileableGeoGate.Evaluate(
                    target.AffectedByRelic,
                    target.RelicEffectiveRadius,
                    vanillaEquipped: true,
                    relicEquippedOverride: null,
                    RelicTileableGeoGateState.Hidden,
                    distance: 17f));
            }
            Assert.All(host.Writes, write => Assert.EndsWith(":TileableGeo.relicEffectiveRadius=18.5", write));
            Assert.DoesNotContain(host.Writes, write => write.Contains(RelicFieldIds.RelicEquipped));

            // A second pass with the same configuration is a no-op.
            pass.Reconcile([patch], p => true, diagnostics.Add);
            Assert.Equal(authoredRadii.Length, host.Writes.Count);
            Assert.Empty(diagnostics);
            Assert.True(pass.IsApplied(patch));

            pass.Reconcile([patch], p => false, diagnostics.Add);
            Assert.Empty(diagnostics);
            Assert.Equal(authoredRadii.Length * 2, host.Writes.Count);
            for (int index = 0; index < targets.Count; index++)
            {
                FakeTileableTarget target = targets[index];
                Assert.Equal(authoredRadii[index], target.RelicEffectiveRadius);
                Assert.Equal(37f + index, target.MaxSize);
                Assert.Equal(1.25f + index, target.SecondsToGrow);
                Assert.False(pass.IsApplied(patch));
                Assert.False(pass.TryGetPlan(target, out _));
            }

            pass.Reconcile([patch], p => false, diagnostics.Add);
            Assert.Equal(authoredRadii.Length * 2, host.Writes.Count);
            Assert.Empty(diagnostics);
        }

        [Fact]
        public void InstanceOnlyRadiusRuleChangesOneOccurrenceAndLeavesOtherVariantsAuthored()
        {
            var host = new FakeTileableHost();
            FakeTileableTarget first = Tileable(BlockPath, occurrence: 0, radius: 9f);
            FakeTileableTarget second = Tileable(BlockPath, occurrence: 1, radius: 11f);
            FakeTileableTarget other = Tileable(OtherPath, occurrence: 0, radius: 16.75f);
            host.Targets.AddRange([first, second, other]);
            var diagnostics = new List<string>();
            var patch = FieldPatch(
                "geo-instance-only",
                InstanceFloat(
                    RelicFieldIds.TileableGeo,
                    RelicFieldIds.RelicEffectiveRadius,
                    4.5f,
                    "D01Z05S21_LOGIC",
                    BlockPath,
                    RelicFieldIds.TileableGeoComponentType,
                    1));
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile([patch], p => true, diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.Equal(9f, first.RelicEffectiveRadius);
            Assert.Equal(4.5f, second.RelicEffectiveRadius);
            Assert.Equal(16.75f, other.RelicEffectiveRadius);
            Assert.Single(host.Writes);
            Assert.StartsWith($"{BlockPath}#1:TileableGeo.relicEffectiveRadius=", host.Writes[0]);
            // Untouched instances remain on vanilla behavior and need no runtime plan.
            Assert.False(pass.TryGetPlan(first, out _));
            Assert.False(pass.TryGetPlan(other, out _));
            Assert.True(pass.TryGetPlan(second, out RelicTileableGeoPlan secondPlan));
            Assert.Equal(4.5f, secondPlan.RelicEffectiveRadius);
            Assert.Null(secondPlan.RelicEquippedOverride);

            pass.Reconcile([patch], p => false, diagnostics.Add);
            Assert.Empty(diagnostics);
            Assert.Equal(9f, first.RelicEffectiveRadius);
            Assert.Equal(11f, second.RelicEffectiveRadius);
            Assert.Equal(16.75f, other.RelicEffectiveRadius);
            Assert.Equal(2, host.Writes.Count);
            Assert.DoesNotContain(host.Writes, write => write.Contains(RelicFieldIds.AffectedByRelic));
            Assert.False(pass.TryGetPlan(second, out _));
        }

        [Fact]
        public void FamilyDefaultAndInstanceExceptionShadowOnlyTheSelectedFieldAndRestoreThroughTakeover()
        {
            var host = new FakeTileableHost();
            FakeTileableTarget selected = Tileable(BlockPath, occurrence: 0, radius: 16.75f);
            FakeTileableTarget sibling = Tileable(OtherPath, occurrence: 0, radius: 11f);
            host.Targets.AddRange([selected, sibling]);
            var diagnostics = new List<string>();
            RelicMechanicsPatch family = FieldPatch(
                "geo-family",
                FamilyFloat(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEffectiveRadius, 18.5f));
            RelicMechanicsPatch exception = FieldPatch(
                "geo-exception",
                InstanceFloat(
                    RelicFieldIds.TileableGeo,
                    RelicFieldIds.RelicEffectiveRadius,
                    4.25f,
                    "D01Z05S21",
                    BlockPath,
                    RelicFieldIds.TileableGeoComponentType,
                    0));
            RelicMechanicsPatch[] patches = [family, exception];
            var active = new HashSet<RelicMechanicsPatch> { family, exception };
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile(patches, p => active.Contains(p), diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.Equal(4.25f, selected.RelicEffectiveRadius);
            Assert.Equal(18.5f, sibling.RelicEffectiveRadius);
            Assert.Equal(2, host.Writes.Count);
            Assert.DoesNotContain(host.Writes, write => write.Contains($"{selected.Label}:") && write.Contains("=18.5"));
            Assert.True(pass.IsApplied(family));
            Assert.True(pass.IsApplied(exception));

            // Removing the exception lets the still-active family layer take over the same field.
            active.Remove(exception);
            pass.Reconcile(patches, p => active.Contains(p), diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.Equal(18.5f, selected.RelicEffectiveRadius);
            Assert.Equal(18.5f, sibling.RelicEffectiveRadius);
            Assert.Equal(3, host.Writes.Count);
            Assert.False(pass.IsApplied(exception));
            Assert.True(pass.IsApplied(family));

            // Removing the family restores each component's own captured authored variant.
            active.Remove(family);
            pass.Reconcile(patches, p => active.Contains(p), diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.Equal(16.75f, selected.RelicEffectiveRadius);
            Assert.Equal(11f, sibling.RelicEffectiveRadius);
            Assert.Equal(5, host.Writes.Count);
            Assert.False(pass.IsApplied(family));
        }

        [Fact]
        public void EffectiveAffectedFalseSkipsTheDistanceGateRegardlessOfEquipRadiusAndDistance()
        {
            var host = new FakeTileableHost();
            FakeTileableTarget target = Tileable(BlockPath, affectedByRelic: true, radius: 9f);
            host.Targets.Add(target);
            var diagnostics = new List<string>();
            var patch = FieldPatch(
                "geo-affected-off",
                FamilyBool(RelicFieldIds.TileableGeo, RelicFieldIds.AffectedByRelic, false));
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile([patch], p => true, diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.False(target.AffectedByRelic);
            Assert.Equal(9f, target.RelicEffectiveRadius);
            Assert.Single(host.Writes);
            Assert.True(pass.TryGetPlan(target, out RelicTileableGeoPlan plan));
            Assert.False(plan.AffectedByRelic);
            Assert.Equal(9f, plan.RelicEffectiveRadius);
            Assert.Null(plan.RelicEquippedOverride);
            foreach (bool vanillaEquipped in new[] { false, true })
            {
                foreach (bool? equipOverride in new bool?[] { null, false, true })
                {
                    foreach (RelicTileableGeoGateState state in Enum.GetValues(typeof(RelicTileableGeoGateState)).Cast<RelicTileableGeoGateState>())
                    {
                        foreach (float distance in new[] { 0f, 8.999f, 9f, 100f })
                        {
                            Assert.Equal(RelicTileableGeoGateAction.None, RelicTileableGeoGate.Evaluate(
                                plan.AffectedByRelic,
                                plan.RelicEffectiveRadius,
                                vanillaEquipped,
                                equipOverride,
                                state,
                                distance));
                        }
                    }
                }
            }

            pass.Reconcile([patch], p => false, diagnostics.Add);
            Assert.Empty(diagnostics);
            Assert.True(target.AffectedByRelic);
            Assert.Equal(9f, target.RelicEffectiveRadius);
            Assert.Equal(2, host.Writes.Count);
            Assert.False(pass.TryGetPlan(target, out _));
            Assert.False(pass.IsApplied(patch));
            Assert.Equal(RelicTileableGeoGateAction.Show, RelicTileableGeoGate.Evaluate(
                target.AffectedByRelic, target.RelicEffectiveRadius, true, null, RelicTileableGeoGateState.Hidden, 8.999f));
            Assert.Equal(RelicTileableGeoGateAction.Hide, RelicTileableGeoGate.Evaluate(
                target.AffectedByRelic, target.RelicEffectiveRadius, false, null, RelicTileableGeoGateState.Shown, 0f));
        }

        [Fact]
        public void PureGateMatrixUsesVanillaStrictComparisonsAndScopedEquipOutcome()
        {
            const bool affected = true;
            const float radius = 10f;
            const bool vanillaEquipped = true;
            const bool vanillaUnequipped = false;

            // Hidden: Show only when strictly inside the radius and effectively equipped.
            AssertGate(RelicTileableGeoGateAction.Show, affected, radius, vanillaEquipped, null, RelicTileableGeoGateState.Hidden, 9.999f);
            AssertGate(RelicTileableGeoGateAction.None, affected, radius, vanillaEquipped, null, RelicTileableGeoGateState.Hidden, 10f);
            AssertGate(RelicTileableGeoGateAction.None, affected, radius, vanillaEquipped, null, RelicTileableGeoGateState.Hidden, 10.001f);
            AssertGate(RelicTileableGeoGateAction.None, affected, radius, vanillaUnequipped, null, RelicTileableGeoGateState.Hidden, 0f);
            AssertGate(RelicTileableGeoGateAction.Show, affected, radius, vanillaUnequipped, true, RelicTileableGeoGateState.Hidden, 9.5f);
            AssertGate(RelicTileableGeoGateAction.None, affected, radius, vanillaEquipped, false, RelicTileableGeoGateState.Hidden, 9.5f);

            // Shown: Hide when unequipped or strictly outside the radius; equality stays shown.
            AssertGate(RelicTileableGeoGateAction.None, affected, radius, vanillaEquipped, null, RelicTileableGeoGateState.Shown, 0f);
            AssertGate(RelicTileableGeoGateAction.None, affected, radius, vanillaEquipped, null, RelicTileableGeoGateState.Shown, 10f);
            AssertGate(RelicTileableGeoGateAction.Hide, affected, radius, vanillaEquipped, null, RelicTileableGeoGateState.Shown, 10.001f);
            AssertGate(RelicTileableGeoGateAction.Hide, affected, radius, vanillaUnequipped, null, RelicTileableGeoGateState.Shown, 0f);
            AssertGate(RelicTileableGeoGateAction.Hide, affected, radius, vanillaEquipped, false, RelicTileableGeoGateState.Shown, 2f);
            AssertGate(RelicTileableGeoGateAction.None, affected, radius, vanillaUnequipped, true, RelicTileableGeoGateState.Shown, 10f);
            AssertGate(RelicTileableGeoGateAction.Hide, affected, radius, vanillaUnequipped, true, RelicTileableGeoGateState.Shown, 10.001f);

            // Transitional visibility states are not driven by the distance gate.
            AssertGate(RelicTileableGeoGateAction.None, affected, radius, vanillaEquipped, null, RelicTileableGeoGateState.Showing, 0f);
            AssertGate(RelicTileableGeoGateAction.None, affected, radius, vanillaUnequipped, null, RelicTileableGeoGateState.Showing, 100f);
            AssertGate(RelicTileableGeoGateAction.None, affected, radius, vanillaEquipped, null, RelicTileableGeoGateState.Hiding, 0f);
            AssertGate(RelicTileableGeoGateAction.None, affected, radius, vanillaUnequipped, null, RelicTileableGeoGateState.Hiding, 100f);

            // Zero radius follows the same strict comparisons.
            AssertGate(RelicTileableGeoGateAction.None, affected, 0f, vanillaEquipped, null, RelicTileableGeoGateState.Hidden, 0f);
            AssertGate(RelicTileableGeoGateAction.Hide, affected, 0f, vanillaEquipped, null, RelicTileableGeoGateState.Shown, 0.001f);
        }

        [Fact]
        public void EquipOnlyRuleIsInMemoryReadOnlyAndClearsWithoutAuthoredWrites()
        {
            var host = new FakeTileableHost();
            FakeTileableTarget target = Tileable(BlockPath, affectedByRelic: true, radius: 9f);
            host.Targets.Add(target);
            var diagnostics = new List<string>();
            var patch = FieldPatch(
                "geo-equip-only",
                FamilyBool(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEquipped, false));
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile([patch], p => true, diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.Empty(host.Writes);
            Assert.True(target.AffectedByRelic);
            Assert.Equal(9f, target.RelicEffectiveRadius);
            Assert.True(pass.IsApplied(patch));
            Assert.True(pass.TryGetPlan(target, out RelicTileableGeoPlan plan));
            Assert.True(plan.AffectedByRelic);
            Assert.Equal(9f, plan.RelicEffectiveRadius);
            Assert.False(plan.RelicEquippedOverride);
            Assert.DoesNotContain(host.Reads, read => read.Contains(RelicFieldIds.RelicEquipped));
            Assert.Equal(RelicTileableGeoGateAction.None, RelicTileableGeoGate.Evaluate(
                plan.AffectedByRelic, plan.RelicEffectiveRadius, vanillaEquipped: true, plan.RelicEquippedOverride,
                RelicTileableGeoGateState.Hidden, 1f));

            pass.Reconcile([patch], p => true, diagnostics.Add);
            Assert.Empty(diagnostics);
            Assert.Empty(host.Writes);

            // Unconfigured authored inputs remain live reads, not cached copies.
            target.RelicEffectiveRadius = 10f;
            Assert.True(pass.TryGetPlan(target, out RelicTileableGeoPlan updated));
            Assert.Equal(10f, updated.RelicEffectiveRadius);
            Assert.False(updated.RelicEquippedOverride);

            pass.Reconcile([patch], p => false, diagnostics.Add);
            Assert.Empty(diagnostics);
            Assert.Empty(host.Writes);
            Assert.Equal(10f, target.RelicEffectiveRadius);
            Assert.False(pass.IsApplied(patch));
            Assert.False(pass.TryGetPlan(target, out _));
        }

        [Fact]
        public void EquipOutcomeLayersFamilyDefaultAndInstanceExceptionInMemory()
        {
            var host = new FakeTileableHost();
            FakeTileableTarget a = Tileable("Level/TileableGeo/A", radius: 9f);
            FakeTileableTarget b = Tileable("Level/TileableGeo/B", radius: 11f);
            FakeTileableTarget c = Tileable("Level/TileableGeo/C", radius: 16.75f);
            host.Targets.AddRange([a, b, c]);
            var diagnostics = new List<string>();
            RelicMechanicsPatch family = FieldPatch(
                "geo-equip-family",
                FamilyBool(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEquipped, false));
            RelicMechanicsPatch exception = FieldPatch(
                "geo-equip-exception",
                InstanceBool(
                    RelicFieldIds.TileableGeo,
                    RelicFieldIds.RelicEquipped,
                    true,
                    "D01Z05S21",
                    "Level/TileableGeo/B",
                    RelicFieldIds.TileableGeoComponentType,
                    0));
            RelicMechanicsPatch[] patches = [family, exception];
            var active = new HashSet<RelicMechanicsPatch> { family, exception };
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile(patches, p => active.Contains(p), diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.Empty(host.Writes);
            Assert.False(PlanFor(pass, a).RelicEquippedOverride);
            Assert.True(PlanFor(pass, b).RelicEquippedOverride);
            Assert.False(PlanFor(pass, c).RelicEquippedOverride);
            Assert.Equal(9f, a.RelicEffectiveRadius);
            Assert.Equal(11f, b.RelicEffectiveRadius);
            Assert.Equal(16.75f, c.RelicEffectiveRadius);

            active.Remove(exception);
            pass.Reconcile(patches, p => active.Contains(p), diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.False(PlanFor(pass, b).RelicEquippedOverride);
            Assert.True(pass.IsApplied(family));
            Assert.False(pass.IsApplied(exception));
            Assert.Empty(host.Writes);

            active.Remove(family);
            pass.Reconcile(patches, p => active.Contains(p), diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.False(pass.IsApplied(family));
            Assert.False(pass.TryGetPlan(a, out _));
            Assert.False(pass.TryGetPlan(b, out _));
            Assert.False(pass.TryGetPlan(c, out _));
            Assert.Empty(host.Writes);
        }

        [Fact]
        public void ReconciledEffectiveInputsCombineAuthoredWritesWithVirtualEquipOutcome()
        {
            var host = new FakeTileableHost();
            FakeTileableTarget first = Tileable(BlockPath, occurrence: 0, radius: 9f);
            FakeTileableTarget second = Tileable(OtherPath, occurrence: 0, radius: 16.75f);
            host.Targets.AddRange([first, second]);
            var diagnostics = new List<string>();
            var patch = FieldPatch(
                "geo-combined",
                FamilyBool(RelicFieldIds.TileableGeo, RelicFieldIds.AffectedByRelic, false),
                FamilyFloat(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEffectiveRadius, 5.5f),
                FamilyBool(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEquipped, false),
                InstanceBool(RelicFieldIds.TileableGeo, RelicFieldIds.AffectedByRelic, true, "D01Z05S21", BlockPath, RelicFieldIds.TileableGeoComponentType, 0),
                InstanceFloat(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEffectiveRadius, 12.5f, "D01Z05S21", BlockPath, RelicFieldIds.TileableGeoComponentType, 0),
                InstanceBool(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEquipped, true, "D01Z05S21", BlockPath, RelicFieldIds.TileableGeoComponentType, 0));
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile([patch], p => true, diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.Equal(3, host.Writes.Count);
            Assert.DoesNotContain(host.Writes, write => write.Contains(RelicFieldIds.RelicEquipped));
            Assert.DoesNotContain(host.Writes, write => write.Contains($"{first.Label}:TileableGeo.affectedByRelic="));
            Assert.True(first.AffectedByRelic);
            Assert.Equal(12.5f, first.RelicEffectiveRadius);
            Assert.False(second.AffectedByRelic);
            Assert.Equal(5.5f, second.RelicEffectiveRadius);
            RelicTileableGeoPlan firstPlan = PlanFor(pass, first);
            Assert.True(firstPlan.AffectedByRelic);
            Assert.Equal(12.5f, firstPlan.RelicEffectiveRadius);
            Assert.True(firstPlan.RelicEquippedOverride);
            RelicTileableGeoPlan secondPlan = PlanFor(pass, second);
            Assert.False(secondPlan.AffectedByRelic);
            Assert.Equal(5.5f, secondPlan.RelicEffectiveRadius);
            Assert.False(secondPlan.RelicEquippedOverride);

            AssertGate(firstPlan, vanillaEquipped: false, RelicTileableGeoGateState.Hidden, 12.499f, RelicTileableGeoGateAction.Show);
            AssertGate(firstPlan, vanillaEquipped: false, RelicTileableGeoGateState.Hidden, 12.5f, RelicTileableGeoGateAction.None);
            AssertGate(firstPlan, vanillaEquipped: false, RelicTileableGeoGateState.Shown, 12.501f, RelicTileableGeoGateAction.Hide);
            AssertGate(secondPlan, vanillaEquipped: true, RelicTileableGeoGateState.Hidden, 0f, RelicTileableGeoGateAction.None);
            AssertGate(secondPlan, vanillaEquipped: false, RelicTileableGeoGateState.Shown, 100f, RelicTileableGeoGateAction.None);

            pass.Reconcile([patch], p => true, diagnostics.Add);
            Assert.Empty(diagnostics);
            Assert.Equal(3, host.Writes.Count);
            Assert.Equal(12.5f, PlanFor(pass, first).RelicEffectiveRadius);
            Assert.True(PlanFor(pass, first).RelicEquippedOverride);

            pass.Reconcile([patch], p => false, diagnostics.Add);
            Assert.Empty(diagnostics);
            Assert.Equal(6, host.Writes.Count);
            Assert.DoesNotContain(host.Writes, write => write.Contains(RelicFieldIds.RelicEquipped));
            Assert.True(first.AffectedByRelic);
            Assert.Equal(9f, first.RelicEffectiveRadius);
            Assert.True(second.AffectedByRelic);
            Assert.Equal(16.75f, second.RelicEffectiveRadius);
            Assert.False(pass.TryGetPlan(first, out _));
            Assert.False(pass.TryGetPlan(second, out _));
            Assert.False(pass.IsApplied(patch));
        }

        [Fact]
        public void IneligibleRuntimeUnloadedAmbiguousIncompleteAndDuplicateTargetsAreDiagnosedAndUntouched()
        {
            var host = new FakeTileableHost();
            FakeTileableTarget authored = Tileable("Level/TileableGeo/Authored", radius: 9f);
            FakeTileableTarget runtime = Tileable("Level/TileableGeo/Runtime", radius: 10f, status: RelicFieldTargetStatus.RuntimeCreated);
            FakeTileableTarget unloaded = Tileable("Level/TileableGeo/Unloaded", radius: 11f, status: RelicFieldTargetStatus.Unloaded);
            FakeTileableTarget ambiguous = Tileable("Level/TileableGeo/Ambiguous", radius: 12f, status: RelicFieldTargetStatus.Ambiguous);
            FakeTileableTarget incomplete = Tileable("Level/TileableGeo/Incomplete", occurrence: -1, radius: 13f);
            FakeTileableTarget duplicateA = Tileable("Level/TileableGeo/Duplicate", occurrence: 0, radius: 15f);
            FakeTileableTarget duplicateB = Tileable("Level/TileableGeo/Duplicate", occurrence: 0, radius: 16.75f);
            host.Targets.AddRange([authored, runtime, unloaded, ambiguous, incomplete, duplicateA, duplicateB]);
            var diagnostics = new List<string>();
            var patch = FieldPatch(
                "geo-ineligible",
                FamilyFloat(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEffectiveRadius, 18f),
                FamilyBool(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEquipped, true));
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile([patch], p => true, diagnostics.Add);

            Assert.Equal(18f, authored.RelicEffectiveRadius);
            Assert.Single(host.Writes);
            Assert.StartsWith($"{authored.Label}:TileableGeo.relicEffectiveRadius=", host.Writes[0]);
            Assert.Equal(10f, runtime.RelicEffectiveRadius);
            Assert.Equal(11f, unloaded.RelicEffectiveRadius);
            Assert.Equal(12f, ambiguous.RelicEffectiveRadius);
            Assert.Equal(13f, incomplete.RelicEffectiveRadius);
            Assert.Equal(15f, duplicateA.RelicEffectiveRadius);
            Assert.Equal(16.75f, duplicateB.RelicEffectiveRadius);
            Assert.Contains(diagnostics, x => x.Contains("created at runtime") && x.Contains("TileableGeo.relicEffectiveRadius"));
            Assert.Contains(diagnostics, x => x.Contains("not loaded") && x.Contains("TileableGeo.relicEffectiveRadius"));
            Assert.Contains(diagnostics, x => x.Contains("ambiguous") && x.Contains("TileableGeo.relicEffectiveRadius"));
            Assert.Contains(diagnostics, x => x.Contains("identity is incomplete") && x.Contains("TileableGeo.relicEffectiveRadius"));
            Assert.Contains(diagnostics, x => x.Contains("multiple live targets") && x.Contains("Level/TileableGeo/Duplicate"));
            Assert.DoesNotContain(diagnostics, x => x.Contains($"`{authored.Label}`"));
            Assert.True(pass.TryGetPlan(authored, out RelicTileableGeoPlan plan));
            Assert.Equal(18f, plan.RelicEffectiveRadius);
            Assert.True(plan.RelicEquippedOverride);
            Assert.False(pass.TryGetPlan(runtime, out _));
            Assert.False(pass.TryGetPlan(unloaded, out _));
            Assert.False(pass.TryGetPlan(ambiguous, out _));
            Assert.False(pass.TryGetPlan(incomplete, out _));
            Assert.False(pass.TryGetPlan(duplicateA, out _));
            Assert.False(pass.TryGetPlan(duplicateB, out _));
            Assert.True(pass.IsApplied(patch));

            pass.Reconcile([patch], p => false, diagnostics.Add);
            Assert.Equal(9f, authored.RelicEffectiveRadius);
            Assert.Equal(10f, runtime.RelicEffectiveRadius);
            Assert.Equal(15f, duplicateA.RelicEffectiveRadius);
            Assert.False(pass.TryGetPlan(authored, out _));
            Assert.Equal(2, host.Writes.Count);
        }

        [Fact]
        public void MissingUnloadedAndRuntimeTileableGeoInstanceRulesAreDiagnosedWithoutWritesOrPlans()
        {
            var host = new FakeTileableHost { LoadedSceneId = "D01Z05S21" };
            FakeTileableTarget authored = Tileable(BlockPath, radius: 9f);
            FakeTileableTarget runtime = Tileable("Level/TileableGeo/Runtime", radius: 10f, status: RelicFieldTargetStatus.RuntimeCreated);
            host.Targets.AddRange([authored, runtime]);
            var diagnostics = new List<string>();
            var patch = FieldPatch(
                "geo-instance-diagnostics",
                InstanceFloat(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEffectiveRadius, 4f, "D01Z05S21", BlockPath, RelicFieldIds.TileableGeoComponentType, 2),
                InstanceFloat(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEffectiveRadius, 5f, "D99Z99S99", OtherPath, RelicFieldIds.TileableGeoComponentType, 0),
                InstanceBool(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEquipped, false, "D01Z05S21", "Level/TileableGeo/Runtime", RelicFieldIds.TileableGeoComponentType, 0));
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile([patch], p => true, diagnostics.Add);

            Assert.Equal(9f, authored.RelicEffectiveRadius);
            Assert.Equal(10f, runtime.RelicEffectiveRadius);
            Assert.Empty(host.Writes);
            Assert.Contains(diagnostics, x => x.Contains("No live target found") && x.Contains("instance") && x.Contains("TileableGeo.relicEffectiveRadius") && x.Contains("#2"));
            Assert.Contains(diagnostics, x => x.Contains("not loaded") && x.Contains("D99Z99S99") && x.Contains("TileableGeo.relicEffectiveRadius"));
            Assert.Contains(diagnostics, x => x.Contains("created at runtime") && x.Contains("TileableGeo.relicEquipped") && x.Contains("no override applied"));
            Assert.False(pass.TryGetPlan(runtime, out _));
            Assert.False(pass.IsApplied(patch));
            Assert.DoesNotContain(host.Writes, write => write.Contains(RelicFieldIds.RelicEquipped));
        }

        [Fact]
        public void ReloadDropsStaleTileableGeoCapturesAndRestoresFreshAuthoredValues()
        {
            var host = new FakeTileableHost();
            FakeTileableTarget firstGeneration = Tileable(BlockPath, radius: 11f);
            host.Targets.Add(firstGeneration);
            var diagnostics = new List<string>();
            var session = NewSession(host, diagnostics);
            var patch = new RelicMechanicsPatch
            {
                name = "geo-reload",
                activeType = BaseStatsPatch.ActiveType.Manually,
                fieldRules =
                [
                    FamilyFloat(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEffectiveRadius, 18.5f),
                    FamilyBool(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEquipped, false),
                ],
            };
            session.Register(patch);
            Assert.True(session.Activate(patch));
            Assert.Equal(18.5f, firstGeneration.RelicEffectiveRadius);
            Assert.True(session.TryGetRelicTileableGeoPlan(firstGeneration, out RelicTileableGeoPlan firstPlan));
            Assert.Equal(18.5f, firstPlan.RelicEffectiveRadius);
            Assert.False(firstPlan.RelicEquippedOverride);

            // Same authored identity, new handle with a different loaded authored radius.
            FakeTileableTarget secondGeneration = Tileable(BlockPath, radius: 13f);
            host.Targets.Clear();
            host.Targets.Add(secondGeneration);
            host.Writes.Clear();
            diagnostics.Clear();
            session.RunRelicMechanicsPass();

            Assert.Empty(diagnostics);
            Assert.Equal(18.5f, secondGeneration.RelicEffectiveRadius);
            Assert.Equal(18.5f, firstGeneration.RelicEffectiveRadius);
            Assert.True(session.IsApplied(patch));
            Assert.True(session.TryGetRelicTileableGeoPlan(secondGeneration, out RelicTileableGeoPlan secondPlan));
            Assert.Equal(18.5f, secondPlan.RelicEffectiveRadius);
            Assert.False(secondPlan.RelicEquippedOverride);
            Assert.False(session.TryGetRelicTileableGeoPlan(firstGeneration, out _));

            Assert.True(session.Deactivate(patch));
            Assert.Empty(diagnostics);
            Assert.Equal(13f, secondGeneration.RelicEffectiveRadius);
            Assert.Equal(18.5f, firstGeneration.RelicEffectiveRadius);
            Assert.False(session.TryGetRelicTileableGeoPlan(secondGeneration, out _));
            Assert.False(session.IsApplied(patch));

            FakeTileableTarget thirdGeneration = Tileable(BlockPath, radius: 10f);
            host.Targets.Clear();
            host.Targets.Add(thirdGeneration);
            host.Writes.Clear();
            session.RunRelicMechanicsPass();
            Assert.Empty(diagnostics);
            Assert.Empty(host.Writes);
            Assert.Equal(10f, thirdGeneration.RelicEffectiveRadius);
            Assert.False(session.TryGetRelicTileableGeoPlan(thirdGeneration, out _));
        }

        [Fact]
        public void ExternalWriteAfterApplyIsDiagnosedOncePreservedAndReleased()
        {
            var host = new FakeTileableHost();
            FakeTileableTarget target = Tileable(BlockPath, radius: 9f);
            host.Targets.Add(target);
            var diagnostics = new List<string>();
            var patch = FieldPatch(
                "geo-external-active",
                FamilyFloat(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEffectiveRadius, 14.5f));
            var pass = new RelicFieldOverridePass(() => host);
            pass.Reconcile([patch], p => true, diagnostics.Add);
            Assert.Equal(14.5f, target.RelicEffectiveRadius);
            Assert.Single(host.Writes);

            // Another writer changes the same field after our last applied value.
            target.RelicEffectiveRadius = 22f;
            pass.Reconcile([patch], p => true, diagnostics.Add);

            Assert.Equal(22f, target.RelicEffectiveRadius);
            Assert.Single(host.Writes);
            Assert.Single(diagnostics);
            Assert.Contains("External conflict", diagnostics[0]);
            Assert.Contains("TileableGeo.relicEffectiveRadius", diagnostics[0]);
            Assert.Contains("geo-external-active", diagnostics[0]);
            Assert.Contains("D01Z05S21:Level/TileableGeo/Block", diagnostics[0]);
            Assert.Contains("preserving the later value", diagnostics[0]);
            Assert.False(pass.IsApplied(patch));
            // No effective owned rule remains for this handle, so no gate plan is exposed.
            Assert.False(pass.TryGetPlan(target, out _));

            pass.Reconcile([patch], p => true, diagnostics.Add);
            Assert.Equal(22f, target.RelicEffectiveRadius);
            Assert.Single(host.Writes);
            Assert.Single(diagnostics);

            pass.Reconcile([patch], p => false, diagnostics.Add);
            Assert.Equal(22f, target.RelicEffectiveRadius);
            Assert.Single(host.Writes);
            Assert.Single(diagnostics);
            Assert.False(pass.TryGetPlan(target, out _));

            diagnostics.Clear();
            pass.Reconcile([patch], p => false, diagnostics.Add);
            Assert.Empty(diagnostics);
            Assert.Equal(22f, target.RelicEffectiveRadius);
        }

        [Fact]
        public void ExternalWriteBeforeRestoreIsDiagnosedAndRestoreNeverOverwritesIt()
        {
            var host = new FakeTileableHost();
            FakeTileableTarget target = Tileable(BlockPath, radius: 9f);
            host.Targets.Add(target);
            var diagnostics = new List<string>();
            var patch = FieldPatch(
                "geo-external-restore",
                FamilyFloat(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEffectiveRadius, 14.5f));
            var pass = new RelicFieldOverridePass(() => host);
            pass.Reconcile([patch], p => true, diagnostics.Add);
            Assert.Equal(14.5f, target.RelicEffectiveRadius);

            target.RelicEffectiveRadius = 24f;
            pass.Reconcile([patch], p => false, diagnostics.Add);

            Assert.Equal(24f, target.RelicEffectiveRadius);
            Assert.Single(host.Writes);
            Assert.Single(diagnostics);
            Assert.Contains("External conflict", diagnostics[0]);
            Assert.Contains("TileableGeo.relicEffectiveRadius", diagnostics[0]);
            Assert.Contains("geo-external-restore", diagnostics[0]);
            Assert.False(pass.IsApplied(patch));
            Assert.False(pass.TryGetPlan(target, out _));

            pass.Reconcile([patch], p => false, diagnostics.Add);
            Assert.Equal(24f, target.RelicEffectiveRadius);
            Assert.Single(host.Writes);
            Assert.Single(diagnostics);
        }

        [Fact]
        public void EquipScopeOverridesOnlyRe10WhileActiveAndAlwaysClears()
        {
            RelicTileableGeoEquipScope.End();
            Assert.False(RelicTileableGeoEquipScope.TryOverrideEquip("RE10", out bool equipped));
            Assert.False(equipped);

            RelicTileableGeoEquipScope.Begin(false);
            Assert.True(RelicTileableGeoEquipScope.TryOverrideEquip("RE10", out equipped));
            Assert.False(equipped);
            Assert.False(RelicTileableGeoEquipScope.TryOverrideEquip("RE04", out _));
            Assert.False(RelicTileableGeoEquipScope.TryOverrideEquip("re10", out _));
            Assert.False(RelicTileableGeoEquipScope.TryOverrideEquip(null!, out _));

            RelicTileableGeoEquipScope.Begin(true);
            Assert.True(RelicTileableGeoEquipScope.TryOverrideEquip("RE10", out equipped));
            Assert.True(equipped);
            Assert.False(RelicTileableGeoEquipScope.TryOverrideEquip("RE07", out _));

            RelicTileableGeoEquipScope.End();
            Assert.False(RelicTileableGeoEquipScope.TryOverrideEquip("RE10", out equipped));
            Assert.False(equipped);
            // Clearing an inactive scope is idempotent.
            RelicTileableGeoEquipScope.End();
            Assert.False(RelicTileableGeoEquipScope.TryOverrideEquip("RE10", out _));
        }

        [Fact]
        public void MalformedTileableGeoRulesAreDiagnosedWithoutSuppressingValidSiblings()
        {
            var host = new FakeTileableHost();
            FakeTileableTarget target = Tileable(BlockPath, radius: 9f, maxSize: 55f, secondsToGrow: 3.5f);
            host.Targets.Add(target);
            var diagnostics = new List<string>();
            var patch = FieldPatch(
                "geo-malformed",
                FamilyFloat(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEquipped, 1f),
                new RelicFieldRule { family = RelicFieldIds.TileableGeo, field = RelicFieldIds.RelicEquipped },
                FamilyFloat(RelicFieldIds.TileableGeo, "maxSize", 1f),
                FamilyFloat(RelicFieldIds.TileableGeo, "secondsToGrow", 1f),
                FamilyBool(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEffectiveRadius, true),
                FamilyFloat(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEffectiveRadius, -1f),
                InstanceFloat(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEffectiveRadius, 4f, "D01Z05S21", BlockPath, RelicFieldIds.FaithPlatformComponentType, 0),
                FamilyBool(RelicFieldIds.TileableGeo, RelicFieldIds.AffectedByRelic, false),
                FamilyBool(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEquipped, true));
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile([patch], p => true, diagnostics.Add);

            Assert.False(target.AffectedByRelic);
            Assert.Equal(9f, target.RelicEffectiveRadius);
            Assert.Equal(55f, target.MaxSize);
            Assert.Equal(3.5f, target.SecondsToGrow);
            Assert.Single(host.Writes);
            Assert.StartsWith($"{target.Label}:TileableGeo.affectedByRelic=False", host.Writes[0]);
            Assert.True(diagnostics.Count >= 7);
            Assert.Contains(diagnostics, x => x.Contains("TileableGeo.relicEquipped") && x.Contains("must use boolValue"));
            Assert.Contains(diagnostics, x => x.Contains("TileableGeo.relicEquipped") && x.Contains("missing boolValue"));
            Assert.Contains(diagnostics, x => x.Contains("unknown Relic field") && x.Contains("TileableGeo.maxSize"));
            Assert.Contains(diagnostics, x => x.Contains("unknown Relic field") && x.Contains("TileableGeo.secondsToGrow"));
            Assert.Contains(diagnostics, x => x.Contains("TileableGeo.relicEffectiveRadius") && x.Contains("must use floatValue"));
            Assert.Contains(diagnostics, x => x.Contains("TileableGeo.relicEffectiveRadius") && x.Contains("finite and non-negative"));
            Assert.Contains(diagnostics, x => x.Contains("does not match family") && x.Contains("TileableGeo"));
            Assert.DoesNotContain(diagnostics, x => x.Contains("TileableGeo.affectedByRelic"));
            Assert.DoesNotContain(diagnostics, x => x.Contains("relicEquipped") && x.Contains("index 8"));
            RelicTileableGeoPlan plan = PlanFor(pass, target);
            Assert.False(plan.AffectedByRelic);
            Assert.Equal(9f, plan.RelicEffectiveRadius);
            Assert.True(plan.RelicEquippedOverride);

            diagnostics.Clear();
            pass.Reconcile([patch], p => false, diagnostics.Add);
            // Validation is independent of activation, so malformed rules stay diagnosed.
            Assert.True(diagnostics.Count >= 7);
            Assert.True(target.AffectedByRelic);
            Assert.Equal(2, host.Writes.Count);
            Assert.False(pass.TryGetPlan(target, out _));
        }

        [Fact]
        public void PatchSessionLifecycleKeepsTileableGeoStateInMemoryAndSerializesOnlyAuthoredRules()
        {
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
            var host = new FakeTileableHost();
            FakeTileableTarget target = Tileable(BlockPath, radius: 9f);
            host.Targets.Add(target);
            var diagnostics = new List<string>();
            PatchSession session = NewSession(host, diagnostics);
            var patch = new RelicMechanicsPatch
            {
                name = "geo-session",
                activeType = BaseStatsPatch.ActiveType.Manually,
                fieldRules =
                [
                    FamilyFloat(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEffectiveRadius, 14.5f),
                    FamilyBool(RelicFieldIds.TileableGeo, RelicFieldIds.RelicEquipped, false),
                ],
            };
            session.Register(patch);
            string before = JsonConvert.SerializeObject(patch, Formatting.None, settings);
            session.RunRelicMechanicsPass();
            Assert.False(session.IsActive(patch));
            Assert.False(session.IsApplied(patch));
            Assert.Equal(9f, target.RelicEffectiveRadius);
            Assert.False(session.TryGetRelicTileableGeoPlan(target, out _));
            Assert.Empty(host.Writes);

            Assert.True(session.Activate(patch));
            Assert.True(session.IsActive(patch));
            Assert.True(session.IsApplied(patch));
            Assert.Equal(14.5f, target.RelicEffectiveRadius);
            Assert.True(target.AffectedByRelic);
            Assert.Single(host.Writes);
            Assert.True(session.TryGetRelicTileableGeoPlan(target, out RelicTileableGeoPlan plan));
            Assert.True(plan.AffectedByRelic);
            Assert.Equal(14.5f, plan.RelicEffectiveRadius);
            Assert.False(plan.RelicEquippedOverride);
            string afterActivate = JsonConvert.SerializeObject(patch, Formatting.None, settings);
            Assert.Equal(before, afterActivate);
            Assert.DoesNotContain("captured", afterActivate);
            Assert.DoesNotContain("appliedValue", afterActivate);
            Assert.DoesNotContain("authoredValue", afterActivate);

            session.RunRelicMechanicsPass();
            Assert.Empty(diagnostics);
            Assert.Single(host.Writes);
            Assert.Equal(before, JsonConvert.SerializeObject(patch, Formatting.None, settings));

            Assert.True(session.Deactivate(patch));
            Assert.False(session.IsActive(patch));
            Assert.False(session.IsApplied(patch));
            Assert.Equal(9f, target.RelicEffectiveRadius);
            Assert.True(target.AffectedByRelic);
            Assert.Equal(2, host.Writes.Count);
            Assert.DoesNotContain(host.Writes, write => write.Contains(RelicFieldIds.RelicEquipped));
            Assert.False(session.TryGetRelicTileableGeoPlan(target, out _));
            Assert.Empty(diagnostics);
            Assert.Equal(before, JsonConvert.SerializeObject(patch, Formatting.None, settings));
        }

        private static PatchSession NewSession(FakeTileableHost host, List<string> diagnostics)
        {
            return new PatchSession
            {
                IsGameSceneLoaded = () => true,
                RelicFieldHost = host,
                RelicMechanicsHost = new EmptyGateHost(),
                ReportConflict = diagnostics.Add,
            };
        }

        private static RelicTileableGeoPlan PlanFor(IRelicTileableGeoPlanSource source, object target)
        {
            Assert.True(source.TryGetPlan(target, out RelicTileableGeoPlan plan));
            Assert.NotNull(plan);
            return plan;
        }

        private static void AssertGate(
            RelicTileableGeoGateAction expected,
            bool affectedByRelic,
            float radius,
            bool vanillaEquipped,
            bool? relicEquippedOverride,
            RelicTileableGeoGateState state,
            float distance)
        {
            Assert.Equal(expected, RelicTileableGeoGate.Evaluate(
                affectedByRelic,
                radius,
                vanillaEquipped,
                relicEquippedOverride,
                state,
                distance));
        }

        private static void AssertGate(
            RelicTileableGeoPlan plan,
            bool vanillaEquipped,
            RelicTileableGeoGateState state,
            float distance,
            RelicTileableGeoGateAction expected)
        {
            AssertGate(
                expected,
                plan.AffectedByRelic,
                plan.RelicEffectiveRadius,
                vanillaEquipped,
                plan.RelicEquippedOverride,
                state,
                distance);
        }

        private static RelicFieldRule FamilyBool(string family, string field, bool value)
        {
            return new RelicFieldRule { family = family, field = field, boolValue = value };
        }

        private static RelicFieldRule FamilyFloat(string family, string field, float value)
        {
            return new RelicFieldRule { family = family, field = field, floatValue = value };
        }

        private static RelicFieldRule InstanceBool(
            string family,
            string field,
            bool value,
            string scene,
            string path,
            string componentType,
            int occurrence)
        {
            return new RelicFieldRule
            {
                family = family,
                field = field,
                boolValue = value,
                instance = new RelicInstanceSelector
                {
                    scene = scene,
                    path = path,
                    componentType = componentType,
                    occurrence = occurrence,
                },
            };
        }

        private static RelicFieldRule InstanceFloat(
            string family,
            string field,
            float value,
            string scene,
            string path,
            string componentType,
            int occurrence)
        {
            return new RelicFieldRule
            {
                family = family,
                field = field,
                floatValue = value,
                instance = new RelicInstanceSelector
                {
                    scene = scene,
                    path = path,
                    componentType = componentType,
                    occurrence = occurrence,
                },
            };
        }

        private static RelicMechanicsPatch FieldPatch(string name, params RelicFieldRule[] rules)
        {
            return new RelicMechanicsPatch
            {
                name = name,
                activeType = BaseStatsPatch.ActiveType.Unconditional,
                fieldRules = rules.ToList(),
            };
        }

        private static FakeTileableTarget Tileable(
            string path = BlockPath,
            int occurrence = 0,
            string scene = "D01Z05S21",
            bool affectedByRelic = true,
            float radius = 9f,
            RelicFieldTargetStatus status = RelicFieldTargetStatus.Authored,
            float maxSize = 37f,
            float secondsToGrow = 1.25f)
        {
            return new FakeTileableTarget
            {
                SceneId = scene,
                HierarchyPath = path,
                Occurrence = occurrence,
                Status = status,
                AffectedByRelic = affectedByRelic,
                RelicEffectiveRadius = radius,
                MaxSize = maxSize,
                SecondsToGrow = secondsToGrow,
            };
        }

        private sealed class FakeTileableTarget
        {
            internal string SceneId { get; set; } = "D01Z05S21";
            internal string HierarchyPath { get; set; } = BlockPath;
            internal int Occurrence { get; set; }
            internal RelicFieldTargetStatus Status { get; set; } = RelicFieldTargetStatus.Authored;
            internal bool AffectedByRelic { get; set; } = true;
            internal float RelicEffectiveRadius { get; set; } = 9f;
            // Geometry sentinels: no production rule can name or write these fields.
            internal float MaxSize { get; set; } = 37f;
            internal float SecondsToGrow { get; set; } = 1.25f;

            internal string Label => $"{HierarchyPath}#{Occurrence}";

            internal RelicFieldTargetObservation ToObservation()
            {
                return new RelicFieldTargetObservation
                {
                    SceneId = SceneId,
                    HierarchyPath = HierarchyPath,
                    ComponentType = RelicFieldIds.TileableGeoComponentType,
                    Occurrence = Occurrence,
                    Status = Status,
                };
            }

            internal RelicFieldValue Read(RelicFieldDefinition field)
            {
                if (!field.IsAuthored || field.Family.Key != RelicFieldIds.TileableGeo)
                    throw new InvalidOperationException("Not an authored TileableGeo field " + field.QualifiedName);

                switch (field.Name)
                {
                    case RelicFieldIds.AffectedByRelic:
                        return RelicFieldValue.FromBool(AffectedByRelic);
                    case RelicFieldIds.RelicEffectiveRadius:
                        return RelicFieldValue.FromFloat(RelicEffectiveRadius);
                    default:
                        throw new InvalidOperationException("Unknown field " + field.QualifiedName);
                }
            }

            internal void Write(RelicFieldDefinition field, RelicFieldValue value)
            {
                if (!field.IsAuthored || field.Family.Key != RelicFieldIds.TileableGeo)
                    throw new InvalidOperationException("Not an authored TileableGeo field " + field.QualifiedName);

                switch (field.Name)
                {
                    case RelicFieldIds.AffectedByRelic:
                        AffectedByRelic = value.BoolValue;
                        return;
                    case RelicFieldIds.RelicEffectiveRadius:
                        RelicEffectiveRadius = value.FloatValue;
                        return;
                    default:
                        throw new InvalidOperationException("Unknown field " + field.QualifiedName);
                }
            }
        }

        private sealed class FakeTileableHost : IRelicFieldHost
        {
            public string LoadedSceneId { get; set; } = "D01Z05S21";
            internal List<FakeTileableTarget> Targets { get; } = [];
            internal List<string> Writes { get; } = [];
            internal List<string> Reads { get; } = [];

            public IEnumerable<RelicFieldLiveTarget> FindLiveFieldTargets()
            {
                return Targets.Select(target => new RelicFieldLiveTarget(target, target.ToObservation())).ToArray();
            }

            public RelicFieldValue ReadField(object target, RelicFieldDefinition field)
            {
                var fake = (FakeTileableTarget)target;
                Reads.Add($"{fake.Label}:{field.QualifiedName}");
                return fake.Read(field);
            }

            public void WriteField(object target, RelicFieldDefinition field, RelicFieldValue value)
            {
                var fake = (FakeTileableTarget)target;
                Writes.Add($"{fake.Label}:{field.QualifiedName}={(value.IsFloat ? value.FloatValue.ToString(CultureInfo.InvariantCulture) : value.BoolValue.ToString())}");
                fake.Write(field, value);
            }
        }

        private sealed class EmptyGateHost : IRelicMechanicsHost
        {
            public IEnumerable<RelicGateLiveTarget> FindLiveGateTargets()
            {
                return Array.Empty<RelicGateLiveTarget>();
            }
        }
    }
}
