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
    /// Pure-data tests for the named Relic gate slice. No Unity object, real inventory slot, or live
    /// PlayMaker FSM participates: the fake mechanics host exposes only plain observations and handles.
    /// </summary>
    public sealed class RelicMechanicsTests
    {
        [Fact]
        public void JsonContractRoundTripsBothForcedResultsWithoutRuntimeState()
        {
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
            var patch = new RelicMechanicsPatch
            {
                name = "relic-gates",
                activeType = BaseStatsPatch.ActiveType.Manually,
                activeFlag = "",
                gateRules =
                [
                    new RelicGateRule { gate = RelicGateIds.Re04LeftPuzzleCheck, forceResult = true },
                    new RelicGateRule { gate = RelicGateIds.Re03RedentoD01Z03S06, forceResult = false },
                ],
            };

            BaseStatsPatch authored = patch;
            string json = JsonConvert.SerializeObject(authored, Formatting.None, settings);
            BaseStatsPatch? polymorphicCopy = JsonConvert.DeserializeObject<BaseStatsPatch>(json, settings);

            RelicMechanicsPatch copy = Assert.IsType<RelicMechanicsPatch>(polymorphicCopy);
            Assert.Equal("relic-gates", copy!.name);
            Assert.Equal(BaseStatsPatch.ActiveType.Manually, copy.activeType);
            Assert.Equal(2, copy.gateRules.Count);
            Assert.Equal(RelicGateIds.Re04LeftPuzzleCheck, copy.gateRules[0].gate);
            Assert.True(copy.gateRules[0].forceResult);
            Assert.Equal(RelicGateIds.Re03RedentoD01Z03S06, copy.gateRules[1].gate);
            Assert.False(copy.gateRules[1].forceResult);
            Assert.Contains("RelicMechanics.RelicMechanicsPatch", json);
            Assert.Contains("\"$type\":", json);
            Assert.DoesNotContain("isActive", json);
            Assert.DoesNotContain("isApplied", json);
            Assert.DoesNotContain("parentModId", json);

            RelicMechanicsPatch? concreteCopy = JsonConvert.DeserializeObject<RelicMechanicsPatch>(json, settings);
            Assert.NotNull(concreteCopy);
            Assert.Equal(2, concreteCopy!.gateRules.Count);
            Assert.True(concreteCopy.gateRules[0].forceResult);
            Assert.False(concreteCopy.gateRules[1].forceResult);
        }

        [Fact]
        public void RegistrationAndSnapshotsUseTheExistingSessionRules()
        {
            var session = new PatchSession();
            var first = CreatePatch("first", RelicGateIds.Re04LeftPuzzleCheck, true);
            var other = CreatePatch("other", RelicGateIds.Re04RightPuzzleCheck, true);

            Assert.True(session.Register(first));
            Assert.True(session.Register(other));
            Assert.False(session.Register(CreatePatch("first", RelicGateIds.Re04LeftPuzzleCheck, false)));

            BaseStatsPatch[] snapshot = session.CreateSnapshot();
            session.Register(CreatePatch("later", RelicGateIds.Re03RedentoD17Z01S04, true));

            Assert.Equal(2, snapshot.Length);
            Assert.Equal(3, session.RegistrationCount);
            Assert.Same(first, session.Find("first"));
            Assert.Contains("first", session.Registrations.Select(x => x.name));
        }

        [Fact]
        public void CatalogCoversExactlyTheTwoNamedEquipSitesAndSixNamedOwnershipSites()
        {
            string[] expected =
            [
                RelicGateIds.Re04LeftPuzzleCheck,
                RelicGateIds.Re04RightPuzzleCheck,
                RelicGateIds.Re03RedentoD01Z03S06,
                RelicGateIds.Re03RedentoD03Z01S03,
                RelicGateIds.Re03RedentoD04BZ02S01,
                RelicGateIds.Re03RedentoD04Z01S04,
                RelicGateIds.Re03RedentoD04Z02S20,
                RelicGateIds.Re03RedentoD17Z01S04,
            ];

            Assert.Equal(expected, RelicGateCatalog.All.Select(x => x.Id).ToArray());
            foreach (RelicGateDefinition definition in RelicGateCatalog.All)
            {
                RelicGateObservation observation = CreateObservation(definition.Id);
                Assert.True(RelicGateCatalog.TryMatch(observation, out RelicGateDefinition match));
                Assert.Equal(definition.Id, match.Id);
            }
        }

        [Fact]
        public void MatchRequiresTheNamedActionStateParameterAndRelicBranch()
        {
            string id = RelicGateIds.Re03RedentoD01Z03S06;
            Assert.False(RelicGateCatalog.TryMatch(CreateObservation(id, itemId: "RE04"), out _));
            Assert.False(RelicGateCatalog.TryMatch(CreateObservation(id, gameObjectName: "OtherRedento"), out _));
            Assert.False(RelicGateCatalog.TryMatch(CreateObservation(id, fsmName: "OtherFSM"), out _));
            Assert.False(RelicGateCatalog.TryMatch(CreateObservation(id, stateName: "Another state"), out _));
            Assert.False(RelicGateCatalog.TryMatch(CreateObservation(id, action: RelicGateActionKind.ItemIsEquiped), out _));
            Assert.False(RelicGateCatalog.TryMatch(CreateObservation(id, isRelic: false), out _));
            Assert.False(RelicGateCatalog.TryMatch(CreateObservation(id, sceneName: "D01Z03S07"), out _));
            Assert.False(RelicGateCatalog.TryMatch(CreateObservation(RelicGateIds.Re04LeftPuzzleCheck, sceneName: "D01Z05S25"), out _));

            Assert.True(RelicGateCatalog.TryMatch(CreateObservation(id, sceneName: "D01Z03S06_LOGIC"), out _));
        }

        [Fact]
        public void UniformUnconditionalAndFlagDecisionsUseTheBaseActivationModel()
        {
            var patch = new RelicMechanicsPatch { name = "decision", activeType = BaseStatsPatch.ActiveType.Unconditional };
            Assert.True(patch.EvaluateActive());

            patch.activeType = BaseStatsPatch.ActiveType.Manually;
            Assert.Null(patch.EvaluateActive());

            var controlled = new ControlledRelicPatch
            {
                name = "controlled",
                gateRules = [new RelicGateRule { gate = RelicGateIds.Re04LeftPuzzleCheck, forceResult = false }],
            };
            var session = new PatchSession();
            session.Register(controlled);
            var host = new FakeRelicMechanicsHost();
            session.RelicMechanicsHost = host;
            object target = new object();
            host.Add(target, CreateObservation(RelicGateIds.Re04LeftPuzzleCheck));

            session.RunRelicMechanicsPass();
            Assert.False(session.TryOverrideRelicGate(target, CreateObservation(RelicGateIds.Re04LeftPuzzleCheck), out _));
            Assert.False(session.IsApplied(controlled));

            controlled.ActivationResult = true;
            session.RunRelicMechanicsPass();
            Assert.True(session.IsApplied(controlled));
            Assert.True(session.TryOverrideRelicGate(target, CreateObservation(RelicGateIds.Re04LeftPuzzleCheck), out bool forced));
            Assert.False(forced);

            controlled.ActivationResult = false;
            session.RunRelicMechanicsPass();
            Assert.False(session.IsApplied(controlled));
            Assert.False(session.TryOverrideRelicGate(target, CreateObservation(RelicGateIds.Re04LeftPuzzleCheck), out _));
        }

        [Fact]
        public void ActivationAndDeactivationInALoadedSceneApplyAndRevertBothBooleanResults()
        {
            var host = new FakeRelicMechanicsHost { OwnedRelics = { "RE03" }, EquippedRelics = { "RE04" } };
            var session = new PatchSession { IsGameSceneLoaded = () => true, RelicMechanicsHost = host };
            var target = new object();
            RelicGateObservation observation = CreateObservation(RelicGateIds.Re03RedentoD01Z03S06);
            host.Add(target, observation);
            RelicMechanicsPatch patch = CreatePatch("redento", RelicGateIds.Re03RedentoD01Z03S06, true);
            session.Register(patch);
            string[] originalOwned = host.OwnedRelics.ToArray();
            string[] originalEquipped = host.EquippedRelics.ToArray();

            Assert.True(session.Activate(patch));
            Assert.True(session.IsActive(patch));
            Assert.True(session.IsApplied(patch));
            Assert.True(session.TryOverrideRelicGate(target, observation, out bool forcedTrue));
            Assert.True(forcedTrue);
            Assert.Equal(originalOwned, host.OwnedRelics);
            Assert.Equal(originalEquipped, host.EquippedRelics);
            Assert.False(session.TryOverrideRelicGate(new object(), observation, out _));

            Assert.True(session.Deactivate(patch));
            Assert.False(session.IsActive(patch));
            Assert.False(session.IsApplied(patch));
            Assert.False(session.TryOverrideRelicGate(target, observation, out _));

            patch.gateRules[0].forceResult = false;
            Assert.True(session.Activate(patch));
            Assert.True(session.TryOverrideRelicGate(target, observation, out bool forcedFalse));
            Assert.False(forcedFalse);
            Assert.Equal(originalOwned, host.OwnedRelics);
            Assert.Equal(originalEquipped, host.EquippedRelics);

            Assert.True(session.Deactivate(patch));
            Assert.False(session.TryOverrideRelicGate(target, observation, out _));
            Assert.Equal(originalOwned, host.OwnedRelics);
            Assert.Equal(originalEquipped, host.EquippedRelics);
        }

        [Fact]
        public void ActivationOutsideAGameSceneDefersBindingUntilTheNextPass()
        {
            var host = new FakeRelicMechanicsHost();
            var session = new PatchSession { IsGameSceneLoaded = () => false, RelicMechanicsHost = host };
            object target = new object();
            RelicGateObservation observation = CreateObservation(RelicGateIds.Re04LeftPuzzleCheck);
            host.Add(target, observation);
            RelicMechanicsPatch patch = CreatePatch("deferred", RelicGateIds.Re04LeftPuzzleCheck, false);
            session.Register(patch);

            Assert.False(session.Activate(patch));
            Assert.True(session.IsActive(patch));
            Assert.False(session.IsApplied(patch));
            Assert.False(session.TryOverrideRelicGate(target, observation, out _));

            session.IsGameSceneLoaded = () => true;
            session.RunRelicMechanicsPass();

            Assert.True(session.IsApplied(patch));
            Assert.True(session.TryOverrideRelicGate(target, observation, out bool forced));
            Assert.False(forced);
        }

        [Fact]
        public void LaterSceneLoadsRebindStillActiveRulesAndReleaseOldLiveHandles()
        {
            var host = new FakeRelicMechanicsHost();
            var session = new PatchSession { IsGameSceneLoaded = () => true, RelicMechanicsHost = host };
            RelicMechanicsPatch patch = CreatePatch("sewer", RelicGateIds.Re04LeftPuzzleCheck, false);
            session.Register(patch);
            object oldSceneTarget = new object();
            host.Add(oldSceneTarget, CreateObservation(RelicGateIds.Re04LeftPuzzleCheck));

            Assert.True(session.Activate(patch));
            Assert.True(session.TryOverrideRelicGate(oldSceneTarget, CreateObservation(RelicGateIds.Re04LeftPuzzleCheck), out _));

            host.Clear();
            object newSceneTarget = new object();
            host.Add(newSceneTarget, CreateObservation(RelicGateIds.Re04LeftPuzzleCheck));
            session.RunRelicMechanicsPass();

            Assert.True(session.IsActive(patch));
            Assert.True(session.IsApplied(patch));
            Assert.False(session.TryOverrideRelicGate(oldSceneTarget, CreateObservation(RelicGateIds.Re04LeftPuzzleCheck), out _));
            Assert.True(session.TryOverrideRelicGate(newSceneTarget, CreateObservation(RelicGateIds.Re04LeftPuzzleCheck), out bool forced));
            Assert.False(forced);

            host.Clear();
            session.RunRelicMechanicsPass();
            Assert.False(session.IsApplied(patch));
            Assert.False(session.TryOverrideRelicGate(newSceneTarget, CreateObservation(RelicGateIds.Re04LeftPuzzleCheck), out _));
        }

        [Fact]
        public void OnlyTheBoundTargetAndItsRelicObservationAtTheNamedSiteAreOverridden()
        {
            var host = new FakeRelicMechanicsHost();
            var session = new PatchSession { IsGameSceneLoaded = () => true, RelicMechanicsHost = host };
            RelicMechanicsPatch patch = CreatePatch("left", RelicGateIds.Re04LeftPuzzleCheck, true);
            session.Register(patch);
            object namedTarget = new object();
            object unrelatedTarget = new object();
            RelicGateObservation named = CreateObservation(RelicGateIds.Re04LeftPuzzleCheck);
            host.Add(namedTarget, named);
            session.Activate(patch);

            Assert.True(session.TryOverrideRelicGate(namedTarget, named, out bool forced));
            Assert.True(forced);
            Assert.False(session.TryOverrideRelicGate(unrelatedTarget, named, out _));
            Assert.False(session.TryOverrideRelicGate(namedTarget, CreateObservation(RelicGateIds.Re04RightPuzzleCheck), out _));
            Assert.False(session.TryOverrideRelicGate(namedTarget, CreateObservation(RelicGateIds.Re04LeftPuzzleCheck, isRelic: false), out _));
            Assert.False(session.TryOverrideRelicGate(namedTarget, CreateObservation(RelicGateIds.Re04LeftPuzzleCheck, itemId: "RE05"), out _));
        }

        [Fact]
        public void ActiveConflictsUseFirstActiveRegistrationAndReportTheLosingRule()
        {
            var host = new FakeRelicMechanicsHost();
            var diagnostics = new List<string>();
            var session = new PatchSession
            {
                IsGameSceneLoaded = () => true,
                RelicMechanicsHost = host,
                ReportConflict = diagnostics.Add,
            };
            object target = new object();
            RelicGateObservation observation = CreateObservation(RelicGateIds.Re04LeftPuzzleCheck);
            host.Add(target, observation);
            RelicMechanicsPatch firstRegistered = CreatePatch("first", RelicGateIds.Re04LeftPuzzleCheck, true);
            RelicMechanicsPatch secondRegistered = CreatePatch("second", RelicGateIds.Re04LeftPuzzleCheck, false);
            session.Register(firstRegistered);
            session.Register(secondRegistered);

            session.Activate(secondRegistered);
            Assert.True(session.IsApplied(secondRegistered));
            Assert.False(session.IsApplied(firstRegistered));
            Assert.True(session.TryOverrideRelicGate(target, observation, out bool forced));
            Assert.False(forced);
            Assert.Empty(diagnostics);

            session.Activate(firstRegistered);
            Assert.True(session.IsApplied(firstRegistered));
            Assert.False(session.IsApplied(secondRegistered));
            Assert.True(session.TryOverrideRelicGate(target, observation, out forced));
            Assert.True(forced);
            Assert.Contains(diagnostics, x => x.Contains("`second`") && x.Contains(RelicGateIds.Re04LeftPuzzleCheck) && x.Contains("`first`"));

            diagnostics.Clear();
            session.Deactivate(firstRegistered);
            Assert.Empty(diagnostics);
            Assert.True(session.IsApplied(secondRegistered));
            Assert.True(session.TryOverrideRelicGate(target, observation, out forced));
            Assert.False(forced);

            diagnostics.Clear();
            session.SetActive(firstRegistered, true);
            session.RunRelicMechanicsPass();
            Assert.True(session.IsApplied(firstRegistered));
            Assert.False(session.IsApplied(secondRegistered));
            Assert.Contains(diagnostics, x => x.Contains("`second`") && x.Contains("`first`"));
        }

        [Fact]
        public void UnknownMalformedAndDuplicateRulesProduceDiagnosticsAndNeverBind()
        {
            var host = new FakeRelicMechanicsHost();
            var diagnostics = new List<string>();
            var session = new PatchSession
            {
                IsGameSceneLoaded = () => true,
                RelicMechanicsHost = host,
                ReportConflict = diagnostics.Add,
            };
            object unknownTarget = new object();
            host.Add(unknownTarget, CreateObservation("RE04.NotARealGate"));
            object validTarget = new object();
            host.Add(validTarget, CreateObservation(RelicGateIds.Re04LeftPuzzleCheck));
            var patch = new RelicMechanicsPatch
            {
                name = "broken",
                activeType = BaseStatsPatch.ActiveType.Unconditional,
                gateRules =
                [
                    null!,
                    new RelicGateRule { gate = "", forceResult = true },
                    new RelicGateRule { gate = "RE04.UnknownGate", forceResult = true },
                    new RelicGateRule { gate = RelicGateIds.Re04LeftPuzzleCheck },
                    new RelicGateRule { gate = RelicGateIds.Re04LeftPuzzleCheck, forceResult = true },
                    new RelicGateRule { gate = RelicGateIds.Re04LeftPuzzleCheck, forceResult = false },
                ],
            };
            session.Register(patch);

            session.RunRelicMechanicsPass();

            Assert.True(session.IsApplied(patch));
            Assert.False(session.TryOverrideRelicGate(unknownTarget, CreateObservation("RE04.NotARealGate"), out _));
            Assert.True(session.TryOverrideRelicGate(validTarget, CreateObservation(RelicGateIds.Re04LeftPuzzleCheck), out bool forced));
            Assert.True(forced);
            Assert.Contains(diagnostics, x => x.Contains("index 0") && x.Contains("broken"));
            Assert.Contains(diagnostics, x => x.Contains("index 1") && x.Contains("without a gate"));
            Assert.Contains(diagnostics, x => x.Contains("index 2") && x.Contains("RE04.UnknownGate"));
            Assert.Contains(diagnostics, x => x.Contains("index 3") && x.Contains("missing forceResult"));
            Assert.Contains(diagnostics, x => x.Contains("index 5") && x.Contains("duplicate") && x.Contains(RelicGateIds.Re04LeftPuzzleCheck));

            var empty = new RelicMechanicsPatch { name = "empty", activeType = BaseStatsPatch.ActiveType.Unconditional, gateRules = null! };
            session.Register(empty);
            diagnostics.Clear();
            session.RunRelicMechanicsPass();
            Assert.False(session.IsApplied(empty));
            Assert.Contains(diagnostics, x => x.Contains("empty") && x.Contains("gateRules"));
        }

        [Fact]
        public void InactivePatchesAreDiagnosedButNeverClaimEvenWithValidRules()
        {
            var host = new FakeRelicMechanicsHost();
            var diagnostics = new List<string>();
            var session = new PatchSession
            {
                IsGameSceneLoaded = () => true,
                RelicMechanicsHost = host,
                ReportConflict = diagnostics.Add,
            };
            object target = new object();
            RelicGateObservation observation = CreateObservation(RelicGateIds.Re04LeftPuzzleCheck);
            host.Add(target, observation);
            var inactive = new ControlledRelicPatch
            {
                name = "inactive",
                gateRules =
                [
                    new RelicGateRule { gate = "RE04.NotSupported", forceResult = true },
                    new RelicGateRule { gate = RelicGateIds.Re04LeftPuzzleCheck, forceResult = true },
                ],
            };
            session.Register(inactive);

            session.RunRelicMechanicsPass();

            Assert.False(session.IsApplied(inactive));
            Assert.False(session.TryOverrideRelicGate(target, observation, out _));
            Assert.Contains(diagnostics, x => x.Contains("inactive") && x.Contains("RE04.NotSupported"));
            Assert.DoesNotContain(diagnostics, x => x.Contains("No live target"));

            inactive.ActivationResult = true;
            session.RunRelicMechanicsPass();

            Assert.True(session.IsApplied(inactive));
            Assert.True(session.TryOverrideRelicGate(target, observation, out bool forced));
            Assert.True(forced);
        }

        [Fact]
        public void MissingLiveTargetIsDiagnosedAndApplyingNeverGuessesAnotherTarget()
        {
            var host = new FakeRelicMechanicsHost();
            var diagnostics = new List<string>();
            var session = new PatchSession
            {
                IsGameSceneLoaded = () => true,
                RelicMechanicsHost = host,
                ReportConflict = diagnostics.Add,
            };
            RelicMechanicsPatch patch = CreatePatch("missing", RelicGateIds.Re04RightPuzzleCheck, true);
            session.Register(patch);
            object unrelated = new object();
            RelicGateObservation unrelatedObservation = CreateObservation(RelicGateIds.Re04LeftPuzzleCheck);
            host.Add(unrelated, unrelatedObservation);

            Assert.True(session.Activate(patch));

            Assert.True(session.IsActive(patch));
            Assert.False(session.IsApplied(patch));
            Assert.False(session.TryOverrideRelicGate(unrelated, unrelatedObservation, out _));
            Assert.Contains(diagnostics, x => x.Contains("missing") && x.Contains(RelicGateIds.Re04RightPuzzleCheck) && x.Contains("No live target"));

            object target = new object();
            RelicGateObservation observation = CreateObservation(RelicGateIds.Re04RightPuzzleCheck);
            host.Add(target, observation);
            diagnostics.Clear();
            session.RunRelicMechanicsPass();

            Assert.True(session.IsApplied(patch));
            Assert.Empty(diagnostics);
            Assert.True(session.TryOverrideRelicGate(target, observation, out bool forced));
            Assert.True(forced);
        }

        [Fact]
        public void NullOrEmptyGateRulesNeverBindOrThrow()
        {
            var host = new FakeRelicMechanicsHost();
            var diagnostics = new List<string>();
            var session = new PatchSession
            {
                IsGameSceneLoaded = () => true,
                RelicMechanicsHost = host,
                ReportConflict = diagnostics.Add,
            };
            var patch = new RelicMechanicsPatch
            {
                name = "empty-list",
                activeType = BaseStatsPatch.ActiveType.Unconditional,
                gateRules = [],
            };
            session.Register(patch);

            Assert.True(session.Activate(patch));
            Assert.False(session.IsApplied(patch));
            Assert.Contains(diagnostics, x => x.Contains("empty-list") && x.Contains("gateRules"));
        }

        private static RelicMechanicsPatch CreatePatch(string name, string gate, bool forceResult)
        {
            return new RelicMechanicsPatch
            {
                name = name,
                activeType = BaseStatsPatch.ActiveType.Manually,
                gateRules = [new RelicGateRule { gate = gate, forceResult = forceResult }],
            };
        }

        private static RelicGateObservation CreateObservation(
            string gate,
            RelicGateActionKind? action = null,
            string? sceneName = null,
            string? gameObjectName = null,
            string? fsmName = null,
            string? stateName = null,
            string? itemId = null,
            bool? isRelic = null)
        {
            bool isRe04 = gate.StartsWith("RE04.", StringComparison.Ordinal);
            bool left = gate == RelicGateIds.Re04LeftPuzzleCheck;
            string defaultScene = isRe04
                ? "D01Z05S21"
                : gate.Substring("RE03.Redento.".Length);
            return new RelicGateObservation
            {
                Action = action ?? (isRe04 ? RelicGateActionKind.ItemIsEquiped : RelicGateActionKind.ItemIsOwned),
                SceneName = sceneName ?? defaultScene,
                GameObjectName = gameObjectName ?? (isRe04 ? (left ? "LeftPuzzleCheck" : "RightPuzzleCheck") : "Redento"),
                FsmName = fsmName ?? (isRe04 ? "Puzzle Check" : "FSM"),
                StateName = stateName ?? (isRe04 ? "Is RE04 equipped?" : "Penitent has RE03?"),
                ItemId = itemId ?? (isRe04 ? "RE04" : "RE03"),
                IsRelic = isRelic ?? true,
            };
        }

        private sealed class ControlledRelicPatch : RelicMechanicsPatch
        {
            internal bool? ActivationResult;

            public override bool? EvaluateActive() => ActivationResult;
        }

        private sealed class FakeRelicMechanicsHost : IRelicMechanicsHost
        {
            private readonly List<RelicGateLiveTarget> _targets = [];

            internal List<string> OwnedRelics { get; } = [];
            internal List<string> EquippedRelics { get; } = [];

            internal void Add(object target, RelicGateObservation observation)
            {
                _targets.Add(new RelicGateLiveTarget(target, observation));
            }

            internal void Clear() => _targets.Clear();

            public IEnumerable<RelicGateLiveTarget> FindLiveGateTargets() => _targets.ToArray();
        }
    }
}
