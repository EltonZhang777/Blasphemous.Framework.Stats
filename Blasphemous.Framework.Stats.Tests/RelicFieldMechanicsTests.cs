using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Pure-data tests for the authored Relic consumer field overrides. No Unity component, scene
    /// asset, or game runtime participates: the fake field host exposes plain data objects and records
    /// every write so capture and restoration can be asserted directly.
    /// </summary>
    public sealed class RelicFieldMechanicsTests
    {
        [Fact]
        public void JsonContractRoundTripsFamilyDefaultsAndInstanceExceptions()
        {
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
            var patch = new RelicMechanicsPatch
            {
                name = "relic-fields",
                activeType = BaseStatsPatch.ActiveType.Manually,
                fieldRules =
                [
                    FamilyBool(RelicFieldIds.FaithPlatform, RelicFieldIds.FirstPlatform, true),
                    FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.ActivationDelay, 0.25f),
                    FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.DeactivationDelay, 1.5f),
                    InstanceFloat(
                        RelicFieldIds.FaithPlatform,
                        RelicFieldIds.DeactivationDelay,
                        0f,
                        "D01Z05S21",
                        "Level/Platforms/FaithPlatform (3)",
                        RelicFieldIds.FaithPlatformComponentType,
                        0),
                    FamilyBool(RelicFieldIds.MudAreaEffect, RelicFieldIds.UnafectedByRelic, true),
                    InstanceBool(
                        RelicFieldIds.MudAreaEffect,
                        RelicFieldIds.UnafectedByRelic,
                        false,
                        "D02Z01S02",
                        "Level/Environment/MudArea",
                        RelicFieldIds.MudAreaEffectComponentType,
                        1),
                ],
            };

            BaseStatsPatch authored = patch;
            string json = JsonConvert.SerializeObject(authored, Formatting.None, settings);
            BaseStatsPatch? polymorphicCopy = JsonConvert.DeserializeObject<BaseStatsPatch>(json, settings);

            RelicMechanicsPatch copy = Assert.IsType<RelicMechanicsPatch>(polymorphicCopy);
            Assert.Equal("relic-fields", copy!.name);
            Assert.Equal(BaseStatsPatch.ActiveType.Manually, copy.activeType);
            Assert.Equal(6, copy.fieldRules.Count);

            Assert.Equal(RelicFieldIds.FaithPlatform, copy.fieldRules[0].family);
            Assert.Equal(RelicFieldIds.FirstPlatform, copy.fieldRules[0].field);
            Assert.True(copy.fieldRules[0].boolValue);
            Assert.Null(copy.fieldRules[0].floatValue);
            Assert.Null(copy.fieldRules[0].instance);

            Assert.Equal(RelicFieldIds.ActivationDelay, copy.fieldRules[1].field);
            Assert.Equal(0.25f, copy.fieldRules[1].floatValue);
            Assert.Null(copy.fieldRules[1].boolValue);

            Assert.Equal(RelicFieldIds.DeactivationDelay, copy.fieldRules[2].field);
            Assert.Equal(1.5f, copy.fieldRules[2].floatValue);
            Assert.Equal(RelicFieldIds.DeactivationDelay, copy.fieldRules[3].field);
            Assert.Equal(0f, copy.fieldRules[3].floatValue);
            RelicInstanceSelector faithSelector = Assert.IsType<RelicInstanceSelector>(copy.fieldRules[3].instance);
            Assert.Equal("D01Z05S21", faithSelector.scene);
            Assert.Equal("Level/Platforms/FaithPlatform (3)", faithSelector.path);
            Assert.Equal(RelicFieldIds.FaithPlatformComponentType, faithSelector.componentType);
            Assert.Equal(0, faithSelector.occurrence);

            Assert.Equal(RelicFieldIds.MudAreaEffect, copy.fieldRules[4].family);
            Assert.Equal(RelicFieldIds.UnafectedByRelic, copy.fieldRules[4].field);
            Assert.True(copy.fieldRules[4].boolValue);
            Assert.Equal(RelicFieldIds.MudAreaEffect, copy.fieldRules[5].family);
            Assert.False(copy.fieldRules[5].boolValue);
            RelicInstanceSelector mudSelector = Assert.IsType<RelicInstanceSelector>(copy.fieldRules[5].instance);
            Assert.Equal("D02Z01S02", mudSelector.scene);
            Assert.Equal("Level/Environment/MudArea", mudSelector.path);
            Assert.Equal(RelicFieldIds.MudAreaEffectComponentType, mudSelector.componentType);
            Assert.Equal(1, mudSelector.occurrence);

            Assert.Contains("RelicMechanics.RelicMechanicsPatch", json);
            Assert.Contains("\"$type\":", json);
            Assert.Contains("\"fieldRules\":", json);
            Assert.DoesNotContain("isActive", json);
            Assert.DoesNotContain("isApplied", json);
            Assert.DoesNotContain("parentModId", json);

            RelicMechanicsPatch? concreteCopy = JsonConvert.DeserializeObject<RelicMechanicsPatch>(json, settings);
            Assert.NotNull(concreteCopy);
            Assert.Equal(6, concreteCopy!.fieldRules.Count);
            Assert.Equal(0f, concreteCopy.fieldRules[3].floatValue);
            Assert.Equal(1, concreteCopy.fieldRules[5].instance!.occurrence);
        }

        [Fact]
        public void FieldCatalogDefinesFaithPlatformAndMudFamiliesWithCanonicalTypes()
        {
            Assert.Equal(RelicFieldIds.FaithPlatform, RelicFieldCatalog.FaithPlatform.Key);
            Assert.Equal("Tools.Level.Actionables.FaithPlatform", RelicFieldCatalog.FaithPlatform.ComponentType);
            Assert.Equal(
                [RelicFieldIds.FirstPlatform, RelicFieldIds.ActivationDelay, RelicFieldIds.DeactivationDelay],
                RelicFieldCatalog.FaithPlatform.Fields.Select(x => x.Name).ToArray());
            Assert.Equal(RelicFieldValueKind.Boolean, RelicFieldCatalog.FaithPlatform.Fields[0].Kind);
            Assert.Equal(RelicFieldValueKind.Single, RelicFieldCatalog.FaithPlatform.Fields[1].Kind);
            Assert.Equal(RelicFieldValueKind.Single, RelicFieldCatalog.FaithPlatform.Fields[2].Kind);

            Assert.Equal(RelicFieldIds.MudAreaEffect, RelicFieldCatalog.MudAreaEffect.Key);
            Assert.Equal(
                "Gameplay.GameControllers.Environment.AreaEffects.MudAreaEffect",
                RelicFieldCatalog.MudAreaEffect.ComponentType);
            Assert.Equal([RelicFieldIds.UnafectedByRelic], RelicFieldCatalog.MudAreaEffect.Fields.Select(x => x.Name).ToArray());
            Assert.Equal(RelicFieldValueKind.Boolean, RelicFieldCatalog.MudAreaEffect.Fields[0].Kind);
            Assert.Equal("unafectedByRelic", RelicFieldCatalog.MudAreaEffect.Fields[0].Name);

            Assert.True(RelicFieldCatalog.TryFindFamily("FaithPlatform", out RelicFieldFamily faith));
            Assert.Same(RelicFieldCatalog.FaithPlatform, faith);
            Assert.True(RelicFieldCatalog.TryFindFamily("MudAreaEffect", out RelicFieldFamily mud));
            Assert.Same(RelicFieldCatalog.MudAreaEffect, mud);
            Assert.False(RelicFieldCatalog.TryFindFamily("TileableGeo", out _));
            Assert.False(RelicFieldCatalog.TryFindFamily("", out _));

            Assert.True(RelicFieldCatalog.TryFindField("FaithPlatform", "activationDelay", out RelicFieldDefinition activation));
            Assert.Equal("FaithPlatform.activationDelay", activation.QualifiedName);
            Assert.False(RelicFieldCatalog.TryFindField("FaithPlatform", "swichTime", out _));
            Assert.False(RelicFieldCatalog.TryFindField("MudAreaEffect", "firstPlatform", out _));
            Assert.Equal("D01Z05S21", RelicSceneId.Normalize("D01Z05S21_LOGIC"));
            Assert.Equal("D01Z05S21", RelicSceneId.Normalize("D01Z05S21"));
            Assert.Equal(string.Empty, RelicSceneId.Normalize(null));
        }

        [Fact]
        public void FamilyDefaultsApplyToAllMatchingLoadedInstancesAndLeaveOtherFieldsAlone()
        {
            var host = new FakeFieldHost();
            FakeFieldTarget first = FaithPlatform("Level/Platforms/FaithPlatform (1)", 0, firstPlatform: false, activationDelay: 0f, deactivationDelay: 3f);
            FakeFieldTarget second = FaithPlatform("Level/Platforms/FaithPlatform (2)", 0, firstPlatform: true, activationDelay: 0.1f, deactivationDelay: 3f);
            FakeFieldTarget mud = Mud();
            host.Targets.AddRange([first, second, mud]);
            var diagnostics = new List<string>();
            var patch = FieldPatch(
                "faith-defaults",
                FamilyBool(RelicFieldIds.FaithPlatform, RelicFieldIds.FirstPlatform, true),
                FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.ActivationDelay, 0.25f),
                FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.DeactivationDelay, 1.5f));
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile([patch], p => true, diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.True(first.FirstPlatform);
            Assert.Equal(0.25f, first.ActivationDelay);
            Assert.Equal(1.5f, first.DeactivationDelay);
            Assert.Equal(1f, first.SwichTime);
            Assert.True(second.FirstPlatform);
            Assert.Equal(0.25f, second.ActivationDelay);
            Assert.Equal(1.5f, second.DeactivationDelay);
            Assert.False(mud.UnafectedByRelic);
            Assert.True(pass.IsApplied(patch));

            host.Writes.Clear();
            pass.Reconcile([patch], p => true, diagnostics.Add);
            Assert.Empty(host.Writes);
            Assert.Empty(diagnostics);
        }

        [Fact]
        public void InstanceExceptionReplacesFamilyDefaultOnlyForNamedInstanceAndField()
        {
            const string path = "Level/Platforms/FaithPlatform (1)";
            var host = new FakeFieldHost();
            FakeFieldTarget occurrenceZero = FaithPlatform(path, 0, firstPlatform: false, activationDelay: 0.1f, deactivationDelay: 3f);
            FakeFieldTarget occurrenceOne = FaithPlatform(path, 1, firstPlatform: true, activationDelay: 0.2f, deactivationDelay: 3f);
            host.Targets.AddRange([occurrenceZero, occurrenceOne]);
            var diagnostics = new List<string>();
            var patch = FieldPatch(
                "faith-layers",
                FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.DeactivationDelay, 1.5f),
                FamilyBool(RelicFieldIds.FaithPlatform, RelicFieldIds.FirstPlatform, true),
                InstanceFloat(
                    RelicFieldIds.FaithPlatform,
                    RelicFieldIds.DeactivationDelay,
                    0f,
                    "D01Z05S21",
                    path,
                    RelicFieldIds.FaithPlatformComponentType,
                    1));
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile([patch], p => true, diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.Equal(1.5f, occurrenceZero.DeactivationDelay);
            Assert.True(occurrenceZero.FirstPlatform);
            Assert.Equal(0.1f, occurrenceZero.ActivationDelay);
            Assert.Equal(0f, occurrenceOne.DeactivationDelay);
            Assert.True(occurrenceOne.FirstPlatform);
            Assert.Equal(0.2f, occurrenceOne.ActivationDelay);

            host.Writes.Clear();
            pass.Reconcile([patch], p => false, diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.Equal(3f, occurrenceZero.DeactivationDelay);
            Assert.False(occurrenceZero.FirstPlatform);
            Assert.Equal(0.1f, occurrenceZero.ActivationDelay);
            Assert.Equal(3f, occurrenceOne.DeactivationDelay);
            Assert.True(occurrenceOne.FirstPlatform);
            Assert.Equal(0.2f, occurrenceOne.ActivationDelay);
            Assert.Equal(1f, occurrenceZero.SwichTime);
            Assert.Equal(1f, occurrenceOne.SwichTime);
            Assert.False(pass.IsApplied(patch));
            Assert.NotEmpty(host.Writes);

            host.Writes.Clear();
            pass.Reconcile([patch], p => false, diagnostics.Add);
            Assert.Empty(host.Writes);
        }

        [Fact]
        public void MudExemptionFamilyDefaultAndInstanceExceptionAreObservedByConsumerAndRestored()
        {
            var host = new FakeFieldHost();
            FakeFieldTarget exempted = Mud("Level/Environment/MudArea", 0, unafectedByRelic: false);
            FakeFieldTarget exception = Mud("Level/Environment/MudArea", 1, unafectedByRelic: false);
            FakeFieldTarget alreadyExempt = Mud("Level/Environment/MudArea (2)", 0, unafectedByRelic: true);
            host.Targets.AddRange([exempted, exception, alreadyExempt]);
            var diagnostics = new List<string>();
            var patch = FieldPatch(
                "mud-layers",
                FamilyBool(RelicFieldIds.MudAreaEffect, RelicFieldIds.UnafectedByRelic, true),
                InstanceBool(
                    RelicFieldIds.MudAreaEffect,
                    RelicFieldIds.UnafectedByRelic,
                    false,
                    "D01Z05S21",
                    "Level/Environment/MudArea",
                    RelicFieldIds.MudAreaEffectComponentType,
                    1));
            var pass = new RelicFieldOverridePass(() => host);
            Assert.True(RelicFieldCatalog.TryFindField("MudAreaEffect", "unafectedByRelic", out RelicFieldDefinition mudField));

            pass.Reconcile([patch], p => true, diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.True(exempted.UnafectedByRelic);
            Assert.False(exception.UnafectedByRelic);
            Assert.True(alreadyExempt.UnafectedByRelic);
            Assert.True(host.ReadField(exempted, mudField).BoolValue);
            // DirtyNail disables everything it scans that is not exempt, so it now skips exempted
            // and still disables the explicit exception.
            Assert.False(WouldDirtyNailDisable(host, mudField, exempted));
            Assert.True(WouldDirtyNailDisable(host, mudField, exception));
            Assert.True(pass.IsApplied(patch));

            pass.Reconcile([patch], p => false, diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.False(exempted.UnafectedByRelic);
            Assert.False(exception.UnafectedByRelic);
            Assert.True(alreadyExempt.UnafectedByRelic);
            Assert.True(WouldDirtyNailDisable(host, mudField, exempted));
            Assert.True(WouldDirtyNailDisable(host, mudField, exception));
            Assert.False(pass.IsApplied(patch));
        }

        [Fact]
        public void ActivationAndDeactivationInLoadedSceneApplyAndRestoreCurrentObjects()
        {
            var host = new FakeFieldHost();
            FakeFieldTarget target = FaithPlatform(firstPlatform: false, activationDelay: 0.1f, deactivationDelay: 3f);
            host.Targets.Add(target);
            var diagnostics = new List<string>();
            var session = new PatchSession
            {
                IsGameSceneLoaded = () => true,
                RelicFieldHost = host,
                RelicMechanicsHost = new FakeGateHost(),
                ReportConflict = diagnostics.Add,
            };
            var patch = new RelicMechanicsPatch
            {
                name = "faith-live",
                activeType = BaseStatsPatch.ActiveType.Manually,
                fieldRules =
                [
                    FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.ActivationDelay, 0.5f),
                    FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.DeactivationDelay, 1.5f),
                ],
            };
            session.Register(patch);
            session.RunRelicMechanicsPass();

            Assert.False(session.IsActive(patch));
            Assert.False(session.IsApplied(patch));
            Assert.Empty(host.Writes);
            Assert.Equal(0.1f, target.ActivationDelay);
            Assert.Equal(3f, target.DeactivationDelay);

            Assert.True(session.Activate(patch));
            Assert.True(session.IsActive(patch));
            Assert.True(session.IsApplied(patch));
            Assert.Equal(0.5f, target.ActivationDelay);
            Assert.Equal(1.5f, target.DeactivationDelay);
            Assert.Empty(diagnostics);

            Assert.True(session.Deactivate(patch));
            Assert.False(session.IsActive(patch));
            Assert.False(session.IsApplied(patch));
            Assert.Equal(0.1f, target.ActivationDelay);
            Assert.Equal(3f, target.DeactivationDelay);
            Assert.Empty(diagnostics);
        }

        [Fact]
        public void DeferredActivationAndDeactivationWaitForTheNextPassBoundary()
        {
            var host = new FakeFieldHost();
            FakeFieldTarget target = FaithPlatform(firstPlatform: false, activationDelay: 0f, deactivationDelay: 3f);
            host.Targets.Add(target);
            bool loaded = false;
            var diagnostics = new List<string>();
            var session = new PatchSession
            {
                IsGameSceneLoaded = () => loaded,
                RelicFieldHost = host,
                RelicMechanicsHost = new FakeGateHost(),
                ReportConflict = diagnostics.Add,
            };
            var patch = new RelicMechanicsPatch
            {
                name = "faith-deferred",
                activeType = BaseStatsPatch.ActiveType.Manually,
                fieldRules = [FamilyBool(RelicFieldIds.FaithPlatform, RelicFieldIds.FirstPlatform, true)],
            };
            session.Register(patch);

            Assert.False(session.Activate(patch));
            Assert.Empty(host.Writes);
            Assert.False(target.FirstPlatform);
            Assert.False(session.IsApplied(patch));

            loaded = true;
            session.RunRelicMechanicsPass();
            Assert.True(target.FirstPlatform);
            Assert.True(session.IsApplied(patch));
            Assert.Empty(diagnostics);

            loaded = false;
            Assert.False(session.Deactivate(patch));
            Assert.True(target.FirstPlatform);
            // Outside a scene the recorded applied state is only settled by the next pass boundary.
            Assert.True(session.IsApplied(patch));

            loaded = true;
            session.RunRelicMechanicsPass();
            Assert.False(target.FirstPlatform);
            Assert.False(session.IsApplied(patch));
            Assert.Empty(diagnostics);
        }

        [Fact]
        public void ReloadCapturesFreshAuthoredValuesAndInactiveRulesDoNotWrite()
        {
            var host = new FakeFieldHost();
            const string path = "Level/Platforms/FaithPlatform (1)";
            FakeFieldTarget firstGeneration = FaithPlatform(path, 0, deactivationDelay: 3f);
            host.Targets.Add(firstGeneration);
            var diagnostics = new List<string>();
            var session = new PatchSession
            {
                IsGameSceneLoaded = () => true,
                RelicFieldHost = host,
                RelicMechanicsHost = new FakeGateHost(),
                ReportConflict = diagnostics.Add,
            };
            var patch = new RelicMechanicsPatch
            {
                name = "faith-reload",
                activeType = BaseStatsPatch.ActiveType.Manually,
                fieldRules = [FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.DeactivationDelay, 1.5f)],
            };
            session.Register(patch);
            Assert.True(session.Activate(patch));
            Assert.Equal(1.5f, firstGeneration.DeactivationDelay);

            // Same identity, new object handle: authored value changed with the reloaded scene.
            FakeFieldTarget secondGeneration = FaithPlatform(path, 0, deactivationDelay: 2f);
            host.Targets.Clear();
            host.Targets.Add(secondGeneration);
            host.Writes.Clear();
            session.RunRelicMechanicsPass();

            Assert.Equal(1.5f, secondGeneration.DeactivationDelay);
            Assert.Equal(1.5f, firstGeneration.DeactivationDelay);
            Assert.True(session.IsApplied(patch));
            Assert.Empty(diagnostics);

            // The second generation captured its own authored value, not the first scene's value.
            Assert.True(session.Deactivate(patch));
            Assert.Equal(2f, secondGeneration.DeactivationDelay);
            Assert.Equal(1.5f, firstGeneration.DeactivationDelay);
            Assert.False(session.IsApplied(patch));

            FakeFieldTarget thirdGeneration = FaithPlatform(path, 0, deactivationDelay: 2.5f);
            host.Targets.Clear();
            host.Targets.Add(thirdGeneration);
            host.Writes.Clear();
            session.RunRelicMechanicsPass();

            Assert.Empty(host.Writes);
            Assert.Equal(2.5f, thirdGeneration.DeactivationDelay);
            Assert.False(session.IsApplied(patch));
            Assert.Empty(diagnostics);
        }

        [Fact]
        public void StaleCapturesAreDroppedWhenTargetDisappearsAndReappearWithFreshCaptures()
        {
            var host = new FakeFieldHost();
            const string path = "Level/Platforms/FaithPlatform (1)";
            FakeFieldTarget first = FaithPlatform(path, 0, deactivationDelay: 3f);
            host.Targets.Add(first);
            var diagnostics = new List<string>();
            var patch = FieldPatch("faith-stale", FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.DeactivationDelay, 1.5f));
            var pass = new RelicFieldOverridePass(() => host);
            pass.Reconcile([patch], p => true, diagnostics.Add);
            Assert.Equal(1.5f, first.DeactivationDelay);

            host.Targets.Clear();
            host.Writes.Clear();
            pass.Reconcile([patch], p => true, diagnostics.Add);
            Assert.Empty(host.Writes);
            Assert.Contains(diagnostics, x => x.Contains("No live target found") && x.Contains("FaithPlatform.deactivationDelay"));
            Assert.False(pass.IsApplied(patch));

            diagnostics.Clear();
            FakeFieldTarget second = FaithPlatform(path, 0, deactivationDelay: 2.25f);
            host.Targets.Add(second);
            pass.Reconcile([patch], p => true, diagnostics.Add);
            Assert.Equal(1.5f, second.DeactivationDelay);
            Assert.Empty(diagnostics);
            Assert.True(pass.IsApplied(patch));

            diagnostics.Clear();
            pass.Reconcile([patch], p => false, diagnostics.Add);
            Assert.Equal(2.25f, second.DeactivationDelay);
            // The disappeared handle was dropped without a write, so the stale object is untouched.
            Assert.Equal(1.5f, first.DeactivationDelay);
            Assert.Empty(diagnostics);
        }

        [Fact]
        public void RuntimeCreatedUnloadedAndAmbiguousTargetsAreDiagnosedAndNeverWritten()
        {
            var host = new FakeFieldHost();
            FakeFieldTarget authored = FaithPlatform("Level/Platforms/FaithPlatform (1)", 0, deactivationDelay: 3f);
            FakeFieldTarget runtime = FaithPlatform("Level/Platforms/FaithPlatform (2)", 0, deactivationDelay: 3f, status: RelicFieldTargetStatus.RuntimeCreated);
            FakeFieldTarget unloaded = FaithPlatform("Level/Platforms/FaithPlatform (3)", 0, deactivationDelay: 3f, status: RelicFieldTargetStatus.Unloaded);
            FakeFieldTarget ambiguous = FaithPlatform("Level/Platforms/FaithPlatform (4)", 0, deactivationDelay: 3f, status: RelicFieldTargetStatus.Ambiguous);
            FakeFieldTarget incomplete = FaithPlatform("Level/Platforms/FaithPlatform (5)", -1, deactivationDelay: 3f);
            host.Targets.AddRange([authored, runtime, unloaded, ambiguous, incomplete]);
            var diagnostics = new List<string>();
            var patch = FieldPatch("faith-ineligible", FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.DeactivationDelay, 1.5f));
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile([patch], p => true, diagnostics.Add);

            Assert.Equal(1.5f, authored.DeactivationDelay);
            Assert.Equal(3f, runtime.DeactivationDelay);
            Assert.Equal(3f, unloaded.DeactivationDelay);
            Assert.Equal(3f, ambiguous.DeactivationDelay);
            Assert.Equal(3f, incomplete.DeactivationDelay);
            Assert.Contains(diagnostics, x => x.Contains("runtime") && x.Contains("FaithPlatform.deactivationDelay") && x.Contains("no override applied"));
            Assert.Contains(diagnostics, x => x.Contains("not loaded") && x.Contains("FaithPlatform.deactivationDelay"));
            Assert.Contains(diagnostics, x => x.Contains("ambiguous") && x.Contains("FaithPlatform.deactivationDelay"));
            Assert.Contains(diagnostics, x => x.Contains("incomplete") && x.Contains("FaithPlatform.deactivationDelay"));
            Assert.True(pass.IsApplied(patch));

            host.Targets.Remove(authored);
            diagnostics.Clear();
            pass.Reconcile([patch], p => true, diagnostics.Add);
            Assert.False(pass.IsApplied(patch));
            Assert.Equal(3f, runtime.DeactivationDelay);
            Assert.Equal(3f, unloaded.DeactivationDelay);
            Assert.Equal(3f, ambiguous.DeactivationDelay);
            Assert.Equal(3f, incomplete.DeactivationDelay);
            Assert.Contains(diagnostics, x => x.Contains("runtime") && x.Contains("FaithPlatform.deactivationDelay"));
        }

        [Fact]
        public void InstanceSelectorRequiresCompleteIdentityAndReportsMissingOrUnloadedTargets()
        {
            var host = new FakeFieldHost { LoadedSceneId = "D01Z05S21" };
            FakeFieldTarget target = FaithPlatform("Level/Platforms/FaithPlatform (1)", 0, deactivationDelay: 3f);
            host.Targets.Add(target);
            var diagnostics = new List<string>();
            var unloadedScene = FieldPatch(
                "unloaded-scene",
                InstanceFloat(
                    RelicFieldIds.FaithPlatform,
                    RelicFieldIds.DeactivationDelay,
                    0.5f,
                    "D99Z99S99",
                    "Level/Platforms/FaithPlatform (1)",
                    RelicFieldIds.FaithPlatformComponentType,
                    0));
            var missingOccurrence = FieldPatch(
                "missing-occurrence",
                InstanceFloat(
                    RelicFieldIds.FaithPlatform,
                    RelicFieldIds.DeactivationDelay,
                    0.5f,
                    "D01Z05S21",
                    "Level/Platforms/FaithPlatform (1)",
                    RelicFieldIds.FaithPlatformComponentType,
                    2));
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile([unloadedScene, missingOccurrence], p => true, diagnostics.Add);

            Assert.Equal(3f, target.DeactivationDelay);
            Assert.Empty(host.Writes);
            Assert.False(pass.IsApplied(unloadedScene));
            Assert.False(pass.IsApplied(missingOccurrence));
            Assert.Contains(diagnostics, x => x.Contains("not loaded") && x.Contains("D99Z99S99") && x.Contains("FaithPlatform.deactivationDelay"));
            Assert.Contains(diagnostics, x => x.Contains("No live target found") && x.Contains("D01Z05S21") && x.Contains("FaithPlatform.deactivationDelay"));

            diagnostics.Clear();
            var exact = FieldPatch(
                "exact-instance",
                InstanceFloat(
                    RelicFieldIds.FaithPlatform,
                    RelicFieldIds.DeactivationDelay,
                    0.5f,
                    "D01Z05S21_LOGIC",
                    "Level/Platforms/FaithPlatform (1)",
                    RelicFieldIds.FaithPlatformComponentType,
                    0));
            pass.Reconcile([exact], p => true, diagnostics.Add);
            Assert.Empty(diagnostics);
            Assert.Equal(0.5f, target.DeactivationDelay);
            Assert.True(pass.IsApplied(exact));
        }

        [Fact]
        public void DuplicateLiveIdentitiesAreDiagnosedAndNeverWritten()
        {
            var host = new FakeFieldHost();
            const string path = "Level/Platforms/FaithPlatform (1)";
            FakeFieldTarget duplicateA = FaithPlatform(path, 0, deactivationDelay: 3f);
            FakeFieldTarget duplicateB = FaithPlatform(path, 0, deactivationDelay: 3f);
            FakeFieldTarget sibling = FaithPlatform("Level/Platforms/FaithPlatform (2)", 0, deactivationDelay: 3f);
            host.Targets.AddRange([duplicateA, duplicateB, sibling]);
            var diagnostics = new List<string>();
            var patch = FieldPatch(
                "duplicate-targets",
                FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.DeactivationDelay, 1.5f),
                InstanceFloat(
                    RelicFieldIds.FaithPlatform,
                    RelicFieldIds.DeactivationDelay,
                    0f,
                    "D01Z05S21",
                    path,
                    RelicFieldIds.FaithPlatformComponentType,
                    0));
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile([patch], p => true, diagnostics.Add);

            Assert.Equal(3f, duplicateA.DeactivationDelay);
            Assert.Equal(3f, duplicateB.DeactivationDelay);
            // The deterministic family default still reaches the unambiguous sibling.
            Assert.Equal(1.5f, sibling.DeactivationDelay);
            Assert.Contains(diagnostics, x => x.Contains("multiple live targets") && x.Contains("FaithPlatform.deactivationDelay"));
            Assert.True(pass.IsApplied(patch));
        }

        [Fact]
        public void FirstActiveRegistrationOwnsAFieldScopeAndLoserIsDiagnosedUntilTakeover()
        {
            var host = new FakeFieldHost();
            FakeFieldTarget target = FaithPlatform(firstPlatform: false, activationDelay: 0.1f, deactivationDelay: 3f);
            host.Targets.Add(target);
            var diagnostics = new List<string>();
            var inactiveEarly = FieldPatch("early-inactive", FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.DeactivationDelay, 9f));
            var first = FieldPatch("first", FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.DeactivationDelay, 0.25f));
            var loser = FieldPatch("loser", FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.DeactivationDelay, 0.75f));
            var otherField = FieldPatch("other-field", FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.ActivationDelay, 0.5f));
            RelicMechanicsPatch[] patches = [inactiveEarly, first, loser, otherField];
            var active = new HashSet<RelicMechanicsPatch> { first, loser, otherField };
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile(patches, p => active.Contains(p), diagnostics.Add);

            Assert.Equal(0.25f, target.DeactivationDelay);
            Assert.Equal(0.5f, target.ActivationDelay);
            Assert.True(pass.IsApplied(first));
            Assert.False(pass.IsApplied(loser));
            Assert.False(pass.IsApplied(inactiveEarly));
            Assert.True(pass.IsApplied(otherField));
            Assert.Contains(diagnostics, x => x.Contains("loser") && x.Contains("first") && x.Contains("FaithPlatform.deactivationDelay") && x.Contains("already controlled"));
            Assert.DoesNotContain(diagnostics, x => x.Contains("early-inactive") || x.Contains("other-field"));

            diagnostics.Clear();
            active.Remove(first);
            pass.Reconcile(patches, p => active.Contains(p), diagnostics.Add);

            Assert.Equal(0.75f, target.DeactivationDelay);
            Assert.True(pass.IsApplied(loser));
            Assert.False(pass.IsApplied(first));
            Assert.Empty(diagnostics);

            diagnostics.Clear();
            active.Remove(loser);
            pass.Reconcile(patches, p => active.Contains(p), diagnostics.Add);

            Assert.Equal(3f, target.DeactivationDelay);
            Assert.Equal(0.5f, target.ActivationDelay);
            Assert.False(pass.IsApplied(loser));
            Assert.Empty(diagnostics);
        }

        [Fact]
        public void FieldScopeKeyDistinguishesFamilyAndInstancesAndRejectsDuplicateInOnePatch()
        {
            const string path = "Level/Platforms/FaithPlatform (1)";
            var host = new FakeFieldHost();
            FakeFieldTarget target = FaithPlatform(path, 0, deactivationDelay: 3f);
            host.Targets.Add(target);
            var diagnostics = new List<string>();
            var patch = FieldPatch(
                "same-patch",
                FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.DeactivationDelay, 1.25f),
                FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.DeactivationDelay, 2.25f),
                InstanceFloat(
                    RelicFieldIds.FaithPlatform,
                    RelicFieldIds.DeactivationDelay,
                    0f,
                    "D01Z05S21",
                    path,
                    RelicFieldIds.FaithPlatformComponentType,
                    0),
                InstanceFloat(
                    RelicFieldIds.FaithPlatform,
                    RelicFieldIds.DeactivationDelay,
                    0.5f,
                    "D01Z05S21_LOGIC",
                    path,
                    RelicFieldIds.FaithPlatformComponentType,
                    0));
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile([patch], p => true, diagnostics.Add);

            // Family default and instance exception are different layers; the normalized duplicate
            // instance rule is rejected and the first one still wins.
            Assert.Equal(0f, target.DeactivationDelay);
            Assert.Contains(diagnostics, x => x.Contains("duplicate") && x.Contains("FaithPlatform.deactivationDelay") && x.Contains("family default"));
            Assert.Contains(diagnostics, x => x.Contains("duplicate") && x.Contains("FaithPlatform.deactivationDelay") && x.Contains("instance"));
            Assert.DoesNotContain(diagnostics, x => x.Contains("already controlled"));
        }

        [Fact]
        public void ExplicitInstanceRuleShadowsFamilyDefaultAndFamilyTakesOverWhenInstanceStops()
        {
            const string path = "Level/Platforms/FaithPlatform (1)";
            var host = new FakeFieldHost();
            FakeFieldTarget target = FaithPlatform(path, 0, deactivationDelay: 3f);
            host.Targets.Add(target);
            var diagnostics = new List<string>();
            var family = FieldPatch("family", FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.DeactivationDelay, 1.5f));
            var exception = FieldPatch(
                "exception",
                InstanceFloat(
                    RelicFieldIds.FaithPlatform,
                    RelicFieldIds.DeactivationDelay,
                    0f,
                    "D01Z05S21",
                    path,
                    RelicFieldIds.FaithPlatformComponentType,
                    0));
            RelicMechanicsPatch[] patches = [family, exception];
            var active = new HashSet<RelicMechanicsPatch> { family, exception };
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile(patches, p => active.Contains(p), diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.Equal(0f, target.DeactivationDelay);
            Assert.False(pass.IsApplied(family));
            Assert.True(pass.IsApplied(exception));

            active.Remove(exception);
            pass.Reconcile(patches, p => active.Contains(p), diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.Equal(1.5f, target.DeactivationDelay);
            Assert.True(pass.IsApplied(family));
            Assert.False(pass.IsApplied(exception));

            active.Remove(family);
            pass.Reconcile(patches, p => active.Contains(p), diagnostics.Add);

            Assert.Empty(diagnostics);
            Assert.Equal(3f, target.DeactivationDelay);
            Assert.False(pass.IsApplied(family));
        }

        [Fact]
        public void MalformedRulesAreDiagnosedWithoutSuppressingValidSiblings()
        {
            var host = new FakeFieldHost();
            const string faithPath = "Level/Platforms/FaithPlatform (1)";
            FakeFieldTarget faith = FaithPlatform(faithPath, 0, firstPlatform: false, activationDelay: 0.1f, deactivationDelay: 3f);
            FakeFieldTarget mud = Mud();
            host.Targets.AddRange([faith, mud]);
            var diagnostics = new List<string>();
            var patch = FieldPatch(
                "malformed",
                FamilyBool(RelicFieldIds.FaithPlatform, RelicFieldIds.FirstPlatform, true),
                FamilyBool(RelicFieldIds.FaithPlatform, RelicFieldIds.FirstPlatform, false),
                null!,
                new RelicFieldRule { field = RelicFieldIds.DeactivationDelay, floatValue = 1f },
                new RelicFieldRule { family = "TileableGeo", field = "relicEffectiveRadius", floatValue = 1f },
                new RelicFieldRule { family = RelicFieldIds.FaithPlatform, floatValue = 1f },
                new RelicFieldRule { family = RelicFieldIds.FaithPlatform, field = "swichTime", floatValue = 1f },
                new RelicFieldRule { family = RelicFieldIds.FaithPlatform, field = RelicFieldIds.FirstPlatform },
                new RelicFieldRule { family = RelicFieldIds.FaithPlatform, field = RelicFieldIds.FirstPlatform, floatValue = 1f },
                new RelicFieldRule { family = RelicFieldIds.FaithPlatform, field = RelicFieldIds.ActivationDelay, boolValue = true, floatValue = 1f },
                new RelicFieldRule { family = RelicFieldIds.FaithPlatform, field = RelicFieldIds.ActivationDelay, floatValue = -0.5f },
                FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.ActivationDelay, float.NaN),
                FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.ActivationDelay, float.PositiveInfinity),
                new RelicFieldRule
                {
                    family = RelicFieldIds.FaithPlatform,
                    field = RelicFieldIds.FirstPlatform,
                    boolValue = true,
                    instance = new RelicInstanceSelector
                    {
                        path = faithPath,
                        componentType = RelicFieldIds.FaithPlatformComponentType,
                        occurrence = 0,
                    },
                },
                new RelicFieldRule
                {
                    family = RelicFieldIds.FaithPlatform,
                    field = RelicFieldIds.FirstPlatform,
                    boolValue = true,
                    instance = new RelicInstanceSelector
                    {
                        scene = "D01Z05S21",
                        componentType = RelicFieldIds.FaithPlatformComponentType,
                        occurrence = 0,
                    },
                },
                new RelicFieldRule
                {
                    family = RelicFieldIds.FaithPlatform,
                    field = RelicFieldIds.FirstPlatform,
                    boolValue = true,
                    instance = new RelicInstanceSelector
                    {
                        scene = "D01Z05S21",
                        path = faithPath,
                        occurrence = 0,
                    },
                },
                new RelicFieldRule
                {
                    family = RelicFieldIds.FaithPlatform,
                    field = RelicFieldIds.FirstPlatform,
                    boolValue = true,
                    instance = new RelicInstanceSelector
                    {
                        scene = "D01Z05S21",
                        path = faithPath,
                        componentType = RelicFieldIds.FaithPlatformComponentType,
                    },
                },
                new RelicFieldRule
                {
                    family = RelicFieldIds.FaithPlatform,
                    field = RelicFieldIds.FirstPlatform,
                    boolValue = true,
                    instance = new RelicInstanceSelector
                    {
                        scene = "D01Z05S21",
                        path = faithPath,
                        componentType = RelicFieldIds.FaithPlatformComponentType,
                        occurrence = -1,
                    },
                },
                new RelicFieldRule
                {
                    family = RelicFieldIds.FaithPlatform,
                    field = RelicFieldIds.FirstPlatform,
                    boolValue = true,
                    instance = new RelicInstanceSelector
                    {
                        scene = "D01Z05S21",
                        path = faithPath,
                        componentType = RelicFieldIds.MudAreaEffectComponentType,
                        occurrence = 0,
                    },
                },
                FamilyBool(RelicFieldIds.MudAreaEffect, RelicFieldIds.UnafectedByRelic, true),
                InstanceFloat(
                    RelicFieldIds.FaithPlatform,
                    RelicFieldIds.DeactivationDelay,
                    0f,
                    "D01Z05S21",
                    faithPath,
                    RelicFieldIds.FaithPlatformComponentType,
                    0));
            var pass = new RelicFieldOverridePass(() => host);

            pass.Reconcile([patch], p => true, diagnostics.Add);

            Assert.True(faith.FirstPlatform);
            Assert.Equal(0.1f, faith.ActivationDelay);
            Assert.Equal(0f, faith.DeactivationDelay);
            Assert.Equal(1f, faith.SwichTime);
            Assert.True(mud.UnafectedByRelic);
            Assert.True(diagnostics.Count >= 16);
            Assert.Contains(diagnostics, x => x.Contains("duplicate") && x.Contains("FaithPlatform.firstPlatform"));
            Assert.Contains(diagnostics, x => x.Contains("null field rule"));
            Assert.Contains(diagnostics, x => x.Contains("no family"));
            Assert.Contains(diagnostics, x => x.Contains("unknown Relic field family") && x.Contains("TileableGeo"));
            Assert.Contains(diagnostics, x => x.Contains("has no field"));
            Assert.Contains(diagnostics, x => x.Contains("unknown Relic field") && x.Contains("FaithPlatform.swichTime"));
            Assert.Contains(diagnostics, x => x.Contains("missing boolValue"));
            Assert.Contains(diagnostics, x => x.Contains("must use boolValue"));
            Assert.Contains(diagnostics, x => x.Contains("must use floatValue"));
            Assert.Contains(diagnostics, x => x.Contains("invalid floatValue") && x.Contains("finite and non-negative"));
            Assert.Contains(diagnostics, x => x.Contains("without a scene"));
            Assert.Contains(diagnostics, x => x.Contains("without a hierarchy path"));
            Assert.Contains(diagnostics, x => x.Contains("without a componentType"));
            Assert.Contains(diagnostics, x => x.Contains("without an occurrence"));
            Assert.Contains(diagnostics, x => x.Contains("negative occurrence"));
            Assert.Contains(diagnostics, x => x.Contains("does not match family") && x.Contains("FaithPlatform"));
            Assert.DoesNotContain(diagnostics, x => x.Contains("MudAreaEffect.unafectedByRelic"));
            Assert.DoesNotContain(diagnostics, x => x.Contains("Skipping Relic field") && x.Contains("DeactivationDelay"));

            diagnostics.Clear();
            pass.Reconcile([patch], p => false, diagnostics.Add);
            Assert.False(faith.FirstPlatform);
            Assert.Equal(0.1f, faith.ActivationDelay);
            Assert.Equal(3f, faith.DeactivationDelay);
            Assert.False(mud.UnafectedByRelic);
        }

        [Fact]
        public void NullAndEmptyFieldRuleListsBehaveAdditivelyAndInactiveMalformedRulesStillDiagnose()
        {
            var host = new FakeFieldHost();
            FakeFieldTarget faith = FaithPlatform(firstPlatform: false, deactivationDelay: 3f);
            host.Targets.Add(faith);
            var diagnostics = new List<string>();
            var session = new PatchSession
            {
                IsGameSceneLoaded = () => true,
                RelicFieldHost = host,
                RelicMechanicsHost = new FakeGateHost(),
                ReportConflict = diagnostics.Add,
            };

            var empty = new RelicMechanicsPatch
            {
                name = "empty-fields",
                activeType = BaseStatsPatch.ActiveType.Manually,
                fieldRules = [],
            };
            session.Register(empty);
            Assert.True(session.Activate(empty));
            Assert.False(session.IsApplied(empty));
            Assert.Contains(diagnostics, x => x.Contains("gateRules") && x.Contains("empty-fields"));
            Assert.DoesNotContain(diagnostics, x => x.Contains("fieldRules"));
            Assert.Equal(3f, faith.DeactivationDelay);

            diagnostics.Clear();
            var nullFields = new RelicMechanicsPatch
            {
                name = "null-fields",
                activeType = BaseStatsPatch.ActiveType.Unconditional,
                gateRules = [new RelicGateRule { gate = RelicGateIds.Re04LeftPuzzleCheck, forceResult = true }],
                fieldRules = null!,
            };
            session.Register(nullFields);
            session.RunRelicMechanicsPass();
            Assert.Contains(diagnostics, x => x.Contains("null fieldRules") && x.Contains("null-fields"));
            Assert.Equal(3f, faith.DeactivationDelay);
            Assert.False(session.IsApplied(nullFields));

            diagnostics.Clear();
            var inactiveMalformed = new RelicMechanicsPatch
            {
                name = "inactive-malformed",
                activeType = BaseStatsPatch.ActiveType.Manually,
                gateRules = [],
                fieldRules =
                [
                    new RelicFieldRule { family = "FaithPlatform", field = "unknownField", floatValue = 1f },
                    FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.DeactivationDelay, 1.5f),
                ],
            };
            session.Register(inactiveMalformed);
            session.RunRelicMechanicsPass();
            Assert.Contains(diagnostics, x => x.Contains("unknown Relic field") && x.Contains("inactive-malformed"));
            Assert.Equal(3f, faith.DeactivationDelay);
            Assert.False(session.IsApplied(inactiveMalformed));
            Assert.Empty(host.Writes);
        }

        [Fact]
        public void FieldOnlyAndGateOnlyPatchesStayIndependentInOnePass()
        {
            var fieldHost = new FakeFieldHost();
            FakeFieldTarget faith = FaithPlatform(firstPlatform: false, deactivationDelay: 3f);
            fieldHost.Targets.Add(faith);
            var gateHost = new FakeGateHost();
            var gateTarget = new object();
            gateHost.Add(gateTarget, CreateGateObservation(RelicGateIds.Re04LeftPuzzleCheck));
            gateHost.Add(new object(), CreateGateObservation(RelicGateIds.Re04RightPuzzleCheck));
            var diagnostics = new List<string>();
            var session = new PatchSession
            {
                IsGameSceneLoaded = () => true,
                RelicFieldHost = fieldHost,
                RelicMechanicsHost = gateHost,
                ReportConflict = diagnostics.Add,
            };

            var fieldOnly = new RelicMechanicsPatch
            {
                name = "field-only",
                activeType = BaseStatsPatch.ActiveType.Unconditional,
                fieldRules = [FamilyBool(RelicFieldIds.FaithPlatform, RelicFieldIds.FirstPlatform, true)],
            };
            session.Register(fieldOnly);
            session.RunRelicMechanicsPass();
            Assert.Empty(diagnostics);
            Assert.True(faith.FirstPlatform);
            Assert.True(session.IsApplied(fieldOnly));
            Assert.False(session.TryOverrideRelicGate(gateTarget, CreateGateObservation(RelicGateIds.Re04LeftPuzzleCheck), out _));

            diagnostics.Clear();
            var gateOnly = new RelicMechanicsPatch
            {
                name = "gate-only",
                activeType = BaseStatsPatch.ActiveType.Unconditional,
                gateRules = [new RelicGateRule { gate = RelicGateIds.Re04LeftPuzzleCheck, forceResult = false }],
            };
            session.Register(gateOnly);
            session.RunRelicMechanicsPass();
            Assert.Empty(diagnostics);
            Assert.True(session.IsApplied(gateOnly));
            Assert.True(session.IsApplied(fieldOnly));
            Assert.True(session.TryOverrideRelicGate(gateTarget, CreateGateObservation(RelicGateIds.Re04LeftPuzzleCheck), out bool forced));
            Assert.False(forced);

            diagnostics.Clear();
            var both = new RelicMechanicsPatch
            {
                name = "both",
                activeType = BaseStatsPatch.ActiveType.Unconditional,
                gateRules = [new RelicGateRule { gate = RelicGateIds.Re04RightPuzzleCheck, forceResult = true }],
                fieldRules = [FamilyFloat(RelicFieldIds.FaithPlatform, RelicFieldIds.DeactivationDelay, 1.5f)],
            };
            session.Register(both);
            session.RunRelicMechanicsPass();
            Assert.Empty(diagnostics);
            Assert.True(session.IsApplied(both));
            Assert.Equal(1.5f, faith.DeactivationDelay);
        }

        private static bool WouldDirtyNailDisable(FakeFieldHost host, RelicFieldDefinition mudField, FakeFieldTarget target)
        {
            // Tools.Items.DirtyNailRelicEffect.EnableMudAreas: if (!mudAreaEffect.unafectedByRelic)
            // mudAreaEffect.EnableEffect(enableMudAreas);
            return !host.ReadField(target, mudField).BoolValue;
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

        private static FakeFieldTarget FaithPlatform(
            string? path = null,
            int occurrence = 0,
            string scene = "D01Z05S21",
            bool firstPlatform = false,
            float activationDelay = 0f,
            float deactivationDelay = 3f,
            RelicFieldTargetStatus status = RelicFieldTargetStatus.Authored)
        {
            return new FakeFieldTarget
            {
                SceneId = scene,
                HierarchyPath = path ?? "Level/Platforms/FaithPlatform (1)",
                ComponentType = RelicFieldIds.FaithPlatformComponentType,
                Occurrence = occurrence,
                Status = status,
                FirstPlatform = firstPlatform,
                ActivationDelay = activationDelay,
                DeactivationDelay = deactivationDelay,
            };
        }

        private static FakeFieldTarget Mud(
            string? path = null,
            int occurrence = 0,
            string scene = "D01Z05S21",
            bool unafectedByRelic = false,
            RelicFieldTargetStatus status = RelicFieldTargetStatus.Authored)
        {
            return new FakeFieldTarget
            {
                SceneId = scene,
                HierarchyPath = path ?? "Level/Environment/MudArea",
                ComponentType = RelicFieldIds.MudAreaEffectComponentType,
                Occurrence = occurrence,
                Status = status,
                UnafectedByRelic = unafectedByRelic,
            };
        }

        private static RelicGateObservation CreateGateObservation(string gate)
        {
            bool isRe04 = gate.StartsWith("RE04.", StringComparison.Ordinal);
            bool left = gate == RelicGateIds.Re04LeftPuzzleCheck;
            string defaultScene = isRe04 ? "D01Z05S21" : gate.Substring("RE03.Redento.".Length);
            return new RelicGateObservation
            {
                Action = isRe04 ? RelicGateActionKind.ItemIsEquiped : RelicGateActionKind.ItemIsOwned,
                SceneName = defaultScene,
                GameObjectName = isRe04 ? (left ? "LeftPuzzleCheck" : "RightPuzzleCheck") : "Redento",
                FsmName = isRe04 ? "Puzzle Check" : "FSM",
                StateName = isRe04 ? "Is RE04 equipped?" : "Penitent has RE03?",
                ItemId = isRe04 ? "RE04" : "RE03",
                IsRelic = true,
            };
        }

        private sealed class FakeFieldTarget
        {
            internal string SceneId { get; set; } = "D01Z05S21";
            internal string HierarchyPath { get; set; } = "Level/Platforms/FaithPlatform (1)";
            internal string ComponentType { get; set; } = RelicFieldIds.FaithPlatformComponentType;
            internal int Occurrence { get; set; }
            internal RelicFieldTargetStatus Status { get; set; } = RelicFieldTargetStatus.Authored;
            internal bool FirstPlatform { get; set; }
            internal float ActivationDelay { get; set; }
            internal float DeactivationDelay { get; set; } = 3f;
            internal float SwichTime { get; set; } = 1f;
            internal bool UnafectedByRelic { get; set; }

            internal string Label => $"{HierarchyPath}#{Occurrence}";

            internal RelicFieldTargetObservation ToObservation()
            {
                return new RelicFieldTargetObservation
                {
                    SceneId = SceneId,
                    HierarchyPath = HierarchyPath,
                    ComponentType = ComponentType,
                    Occurrence = Occurrence,
                    Status = Status,
                };
            }

            internal RelicFieldValue Read(RelicFieldDefinition field)
            {
                if (field.Family.Key == RelicFieldIds.FaithPlatform)
                {
                    switch (field.Name)
                    {
                        case RelicFieldIds.FirstPlatform:
                            return RelicFieldValue.FromBool(FirstPlatform);
                        case RelicFieldIds.ActivationDelay:
                            return RelicFieldValue.FromFloat(ActivationDelay);
                        case RelicFieldIds.DeactivationDelay:
                            return RelicFieldValue.FromFloat(DeactivationDelay);
                    }
                }
                else if (field.Family.Key == RelicFieldIds.MudAreaEffect && field.Name == RelicFieldIds.UnafectedByRelic)
                {
                    return RelicFieldValue.FromBool(UnafectedByRelic);
                }
                throw new InvalidOperationException("Unknown field " + field.QualifiedName);
            }

            internal void Write(RelicFieldDefinition field, RelicFieldValue value)
            {
                if (field.Family.Key == RelicFieldIds.FaithPlatform)
                {
                    switch (field.Name)
                    {
                        case RelicFieldIds.FirstPlatform:
                            FirstPlatform = value.BoolValue;
                            return;
                        case RelicFieldIds.ActivationDelay:
                            ActivationDelay = value.FloatValue;
                            return;
                        case RelicFieldIds.DeactivationDelay:
                            DeactivationDelay = value.FloatValue;
                            return;
                    }
                }
                else if (field.Family.Key == RelicFieldIds.MudAreaEffect && field.Name == RelicFieldIds.UnafectedByRelic)
                {
                    UnafectedByRelic = value.BoolValue;
                    return;
                }
                throw new InvalidOperationException("Unknown field " + field.QualifiedName);
            }
        }

        private sealed class FakeFieldHost : IRelicFieldHost
        {
            public string LoadedSceneId { get; set; } = "D01Z05S21";
            internal List<FakeFieldTarget> Targets { get; } = [];
            internal List<string> Writes { get; } = [];

            public IEnumerable<RelicFieldLiveTarget> FindLiveFieldTargets()
            {
                return Targets.Select(target => new RelicFieldLiveTarget(target, target.ToObservation())).ToArray();
            }

            public RelicFieldValue ReadField(object target, RelicFieldDefinition field)
            {
                return ((FakeFieldTarget)target).Read(field);
            }

            public void WriteField(object target, RelicFieldDefinition field, RelicFieldValue value)
            {
                var fake = (FakeFieldTarget)target;
                Writes.Add($"{fake.Label}:{field.QualifiedName}={(value.IsFloat ? value.FloatValue.ToString() : value.BoolValue.ToString())}");
                fake.Write(field, value);
            }
        }

        private sealed class FakeGateHost : IRelicMechanicsHost
        {
            private readonly List<RelicGateLiveTarget> _targets = [];

            internal void Add(object target, RelicGateObservation observation)
            {
                _targets.Add(new RelicGateLiveTarget(target, observation));
            }

            public IEnumerable<RelicGateLiveTarget> FindLiveGateTargets() => _targets.ToArray();
        }
    }
}
