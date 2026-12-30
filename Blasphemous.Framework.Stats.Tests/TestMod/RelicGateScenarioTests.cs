using System;
using System.Collections.Generic;
using System.Linq;
using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using Blasphemous.Framework.Stats.TestMod.RelicVerification;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests.TestMod;

/// <summary>
/// Deterministic fake-IO tests for the game-independent #129 evidence model. These tests exercise
/// protocol and argument handling only; they do not execute Unity, the plugin, a real stats patch,
/// a loaded scene, a save, or real gameplay.
/// </summary>
public sealed class RelicGateScenarioTests
{
    private const string Scene = "D01Z05S21";
    private const string Classification = "classification=test-only-relic-gate-scenario-evidence-not-gameplay-pass";

    [Fact]
    public void Catalog_has_exact_eight_named_gates_and_matches_public_ids()
    {
        IList<RelicGateScenarioTarget> gates = RelicGateScenarioCatalog.Gates;
        Assert.Equal(8, gates.Count);
        Assert.Equal(2, gates.Count(gate => gate.RequiredRule == "RE04"));
        Assert.Equal(6, gates.Count(gate => gate.RequiredRule == "RE03"));
        Assert.Equal(
            new[]
            {
                RelicGateIds.Re04LeftPuzzleCheck, RelicGateIds.Re04RightPuzzleCheck,
                RelicGateIds.Re03RedentoD01Z03S06, RelicGateIds.Re03RedentoD03Z01S03,
                RelicGateIds.Re03RedentoD04BZ02S01, RelicGateIds.Re03RedentoD04Z01S04,
                RelicGateIds.Re03RedentoD04Z02S20, RelicGateIds.Re03RedentoD17Z01S04
            }.OrderBy(id => id, StringComparer.Ordinal),
            gates.Select(gate => gate.GateId).OrderBy(id => id, StringComparer.Ordinal));
        Assert.Equal(8, gates.Select(gate => gate.GateId).Distinct().Count());
        Assert.Equal(8, gates.Select(gate => gate.PatchName).Distinct().Count());

        foreach (RelicGateScenarioTarget gate in gates.Where(gate => gate.RequiredRule == "RE04"))
        {
            Assert.Equal(Scene, gate.SceneId);
            Assert.Equal(gate.GameObjectName + "/FSM/Puzzle Check/Is RE04 equipped?", gate.ConsumerIdentity);
            Assert.Equal("ItemIsEquiped", gate.Action);
            Assert.EndsWith("PuzzleCheck", gate.GateId, StringComparison.Ordinal);
            Assert.True(gate.GameObjectName == "LeftPuzzleCheck" || gate.GameObjectName == "RightPuzzleCheck");
        }
        foreach (RelicGateScenarioTarget gate in gates.Where(gate => gate.RequiredRule == "RE03"))
        {
            Assert.Equal("Redento", gate.GameObjectName);
            Assert.Equal("Redento/FSM/Penitent has RE03?", gate.ConsumerIdentity);
            Assert.Equal("ItemIsOwned", gate.Action);
            Assert.Equal("RE03." + gate.SceneId, gate.GateId.Replace("RE03.Redento.", "RE03."));
            Assert.Contains(gate.SceneId, new[] { "D01Z03S06", "D03Z01S03", "D04BZ02S01", "D04Z01S04", "D04Z02S20", "D17Z01S04" });
        }
    }

    [Fact]
    public void Patch_factory_authors_only_manual_relic_rules_with_expected_values()
    {
        RelicGateScenarioTarget gate = RelicGateScenarioCatalog.Gates[0];
        RelicMechanicsPatch gatePatch = RelicGatePatchFactory.Gate(gate);
        Assert.Equal(BaseStatsPatch.ActiveType.Manually, gatePatch.activeType);
        Assert.Equal(gate.PatchName, gatePatch.name);
        Assert.Single(gatePatch.gateRules);
        Assert.Equal(gate.GateId, gatePatch.gateRules[0].gate);
        Assert.True(gatePatch.gateRules[0].forceResult);
        Assert.Empty(gatePatch.bellRules);
        Assert.Empty(gatePatch.fieldRules);

        RelicMechanicsPatch affected = RelicGatePatchFactory.TileAffected();
        Assert.Equal(BaseStatsPatch.ActiveType.Manually, affected.activeType);
        Assert.Empty(affected.gateRules);
        Assert.Empty(affected.bellRules);
        Assert.Single(affected.fieldRules);
        Assert.Equal(RelicFieldIds.TileableGeo, affected.fieldRules[0].family);
        Assert.Equal(RelicFieldIds.AffectedByRelic, affected.fieldRules[0].field);
        Assert.False(affected.fieldRules[0].boolValue);
        Assert.Null(affected.fieldRules[0].floatValue);
        Assert.Null(affected.fieldRules[0].instance);

        RelicMechanicsPatch radius = RelicGatePatchFactory.TileRadiusDefault();
        Assert.Equal(24f, radius.fieldRules[0].floatValue);
        Assert.Equal(RelicFieldIds.RelicEffectiveRadius, radius.fieldRules[0].field);
        Assert.Null(radius.fieldRules[0].boolValue);
        Assert.Null(radius.fieldRules[0].instance);

        RelicMechanicsPatch equipped = RelicGatePatchFactory.TileEquipped();
        Assert.Equal(RelicFieldIds.RelicEquipped, equipped.fieldRules[0].field);
        Assert.True(equipped.fieldRules[0].boolValue);
        Assert.Null(equipped.fieldRules[0].floatValue);
        Assert.Null(equipped.fieldRules[0].instance);

        RelicInstanceSelector selector = new RelicInstanceSelector
        {
            scene = Scene, path = "Root/Focus", componentType = RelicFieldIds.TileableGeoComponentType, occurrence = 2
        };
        RelicMechanicsPatch instance = RelicGatePatchFactory.TileRadiusInstance("instance_name", selector);
        Assert.Equal("instance_name", instance.name);
        Assert.Equal(BaseStatsPatch.ActiveType.Manually, instance.activeType);
        Assert.Equal(5.5f, instance.fieldRules[0].floatValue);
        Assert.Equal(Scene, instance.fieldRules[0].instance.scene);
        Assert.Equal("Root/Focus", instance.fieldRules[0].instance.path);
        Assert.Equal(RelicFieldIds.TileableGeoComponentType, instance.fieldRules[0].instance.componentType);
        Assert.Equal(2, instance.fieldRules[0].instance.occurrence);
        Assert.NotSame(selector, instance.fieldRules[0].instance);
    }

    [Fact]
    public void Static_registration_is_idempotent_and_requests_only_expected_fixed_patches()
    {
        Fixture fixture = CreateFixture(false);
        Assert.Empty(fixture.Sink.Patches);
        Assert.Empty(fixture.Harness.RegistrationRequests);

        fixture.Harness.RegisterStaticPatches();
        string[] expected = RelicGateScenarioCatalog.Gates.Select(gate => gate.PatchName).Concat(new[]
        {
            RelicGateScenarioCatalog.PatchAffected,
            RelicGateScenarioCatalog.PatchRadiusDefault,
            RelicGateScenarioCatalog.PatchEquipped
        }).ToArray();
        Assert.Equal(expected.OrderBy(name => name, StringComparer.Ordinal), fixture.Harness.RegistrationRequests.OrderBy(name => name, StringComparer.Ordinal));
        Assert.Equal(11, fixture.Sink.Patches.Count);
        Assert.Equal(11, fixture.Sink.Patches.Select(patch => patch.name).Distinct().Count());
        Assert.All(fixture.Sink.Patches, patch => Assert.Equal(BaseStatsPatch.ActiveType.Manually, patch.activeType));
        Assert.Empty(fixture.Harness.RegistrationErrors);

        fixture.Harness.RegisterStaticPatches();
        Assert.Equal(11, fixture.Sink.Patches.Count);
        Assert.Equal(11, fixture.Harness.RegistrationRequests.Count);
    }

    [Fact]
    public void Registration_failure_is_reported_and_blocks_baseline_without_claiming_acceptance()
    {
        Fixture fixture = CreateFixture(false);
        fixture.Sink.FailNames.Add(RelicGateScenarioCatalog.Gates[0].PatchName);
        fixture.Sink.FailNames.Add(RelicGateScenarioCatalog.PatchEquipped);
        fixture.Harness.RegisterStaticPatches();
        RelicGateScenarioResult gate = fixture.Harness.RecordGate(RelicGateScenarioCatalog.Gates[0].GateId, "baseline", "blocked", "rule-inactive");
        AssertRejected(gate, "PATCH_REGISTRATION_UNAVAILABLE");
        Assert.Equal(0, ParseStatusCount(fixture.Harness.Status(), "gateBaselines"));

        fixture.Sink.FailNames.Clear();
        fixture.Harness.RegisterStaticPatches();
        Assert.Contains("request-failed", Join(gate));
        Assert.Equal(11, fixture.Harness.RegistrationRequests.Count);
        RelicGateScenarioResult stillFailed = fixture.Harness.RecordGate(RelicGateScenarioCatalog.Gates[0].GateId, "baseline", "blocked", "rule-inactive");
        AssertRejected(stillFailed, "PATCH_REGISTRATION_UNAVAILABLE");
        RelicGateScenarioResult independent = fixture.Harness.RecordGate(RelicGateScenarioCatalog.Gates[1].GateId, "baseline", "blocked", "rule-inactive");
        Assert.True(independent.Accepted);
        Assert.Contains("registrationEvidence=request-returned-acceptance-not-readable-by-testmod", Join(independent));
    }

    [Fact]
    public void Registration_exception_is_contained_as_boundary_error()
    {
        Fixture fixture = CreateFixture(false);
        fixture.Sink.Throw = true;
        fixture.Harness.RegisterStaticPatches();
        Assert.Equal(11, fixture.Harness.RegistrationErrors.Count);
        Assert.All(fixture.Harness.RegistrationRequests, name => Assert.StartsWith("rel129_", name));
        RelicGateScenarioResult result = fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "baseline", "shown", "rule-inactive");
        AssertRejected(result, "TILEABLE_TARGET_REQUIRED");
    }

    [Fact]
    public void Dispatcher_rejects_missing_or_malformed_arguments_with_marked_evidence()
    {
        Fixture fixture = CreateFixture(true);
        RelicGateScenarioResult[] results =
        {
            RelicGateCommandDispatcher.Execute(null, fixture.Harness),
            RelicGateCommandDispatcher.Execute(new[] { "relicgate" }, fixture.Harness),
            RelicGateCommandDispatcher.Execute(new[] { "relicgate", "unknown" }, fixture.Harness),
            RelicGateCommandDispatcher.Execute(new[] { "relicgate", "list", "extra" }, fixture.Harness),
            RelicGateCommandDispatcher.Execute(new[] { "relicgate", "status", "extra" }, fixture.Harness),
            RelicGateCommandDispatcher.Execute(new[] { "relicgate", "reset", "extra" }, fixture.Harness),
            RelicGateCommandDispatcher.Execute(new[] { "relicgate", "gate", "too", "few" }, fixture.Harness),
            RelicGateCommandDispatcher.Execute(new[] { "relicgate", "tileable" }, fixture.Harness),
            RelicGateCommandDispatcher.Execute(new[] { "relicgate", "tileable", "scan", "extra" }, fixture.Harness),
            RelicGateCommandDispatcher.Execute(new[] { "relicgate", "tileable", "select" }, fixture.Harness),
            RelicGateCommandDispatcher.Execute(new[] { "relicgate", "tileable", "select", "0", "extra" }, fixture.Harness),
            RelicGateCommandDispatcher.Execute(new[] { "relicgate", "tileable", RelicGateScenarioCatalog.TileAffected, "baseline", "shown" }, fixture.Harness)
        };
        foreach (RelicGateScenarioResult result in results)
        {
            Assert.False(result.Accepted);
            Assert.Equal("REJECTED", result.StatusCode);
            Assert.Contains("reason=INVALID_ARGUMENTS", Join(result));
            AssertMarked(result);
        }
    }

    [Fact]
    public void Dispatcher_handles_list_status_reset_and_scan_shapes()
    {
        Fixture fixture = CreateFixture(true);
        RelicGateScenarioResult list = RelicGateCommandDispatcher.Execute(new[] { "relicgate", "list" }, fixture.Harness);
        Assert.True(list.Accepted);
        Assert.Contains("gateCount=8 tileableScenarioCount=4", Join(list));
        Assert.Equal(13, list.EvidenceLines.Length);
        foreach (RelicGateScenarioResult result in new[] { list, fixture.Harness.Status(), fixture.Harness.Reset() })
        {
            AssertMarked(result);
        }
    }

    [Fact]
    public void Gate_arguments_reject_unknown_tokens_and_phase_rule_mismatch_without_recording()
    {
        Fixture fixture = CreateFixture(true);
        string gate = RelicGateIds.Re04LeftPuzzleCheck;
        AssertRejected(fixture.Harness.RecordGate("RE04.Left", "baseline", "blocked", "rule-inactive"), "UNKNOWN_GATE");
        AssertRejected(fixture.Harness.RecordGate(gate, "before", "blocked", "rule-inactive"), "UNKNOWN_PHASE");
        AssertRejected(fixture.Harness.RecordGate(gate, "baseline", "visible", "rule-inactive"), "UNKNOWN_OUTCOME");
        AssertRejected(fixture.Harness.RecordGate(gate, "baseline", "blocked", "active"), "UNKNOWN_RULE_STATE");
        AssertRejected(fixture.Harness.RecordGate(gate, "baseline", "blocked", "rule-active"), "RULE_STATE_PHASE_MISMATCH");
        AssertRejected(fixture.Harness.RecordGate(gate, "patched", "passed", "rule-inactive"), "RULE_STATE_PHASE_MISMATCH");
        AssertRejected(fixture.Harness.RecordGate(gate, "patched", "passed", "rule-active"), "BASELINE_REQUIRED");
        AssertRejected(fixture.Harness.RecordGate(gate, "reverted", "blocked", "rule-inactive"), "BASELINE_REQUIRED");
        Assert.Equal(0, ParseStatusCount(fixture.Harness.Status(), "gateBaselines"));
        Assert.Equal(0, ParseStatusCount(fixture.Harness.Status(), "gatePatched"));
    }

    [Fact]
    public void Gate_order_is_strict_and_failed_later_phases_do_not_advance_state()
    {
        Fixture fixture = CreateFixture(true);
        string gate = RelicGateIds.Re04LeftPuzzleCheck;
        RelicGateScenarioResult baseline = fixture.Harness.RecordGate(gate, "baseline", "blocked", "rule-inactive");
        Assert.True(baseline.Accepted);
        Assert.Equal("BASELINE_RECORDED", baseline.StatusCode);
        AssertRejected(fixture.Harness.RecordGate(gate, "baseline", "blocked", "rule-inactive"), "BASELINE_ALREADY_RECORDED");
        AssertRejected(fixture.Harness.RecordGate(gate, "reverted", "blocked", "rule-inactive"), "PATCHED_REQUIRED");

        fixture.Sink.FailNames.Clear();
        RelicGateScenarioResult patched = fixture.Harness.RecordGate(gate, "patched", "passed", "rule-active");
        Assert.True(patched.Accepted);
        Assert.Equal("PATCHED_RECORDED", patched.StatusCode);
        AssertRejected(fixture.Harness.RecordGate(gate, "patched", "passed", "rule-active"), "PATCHED_ALREADY_RECORDED");

        RelicGateScenarioResult reverted = fixture.Harness.RecordGate(gate, "reverted", "blocked", "rule-inactive");
        Assert.True(reverted.Accepted);
        Assert.Equal("EVIDENCE_COMPLETE_NOT_GAMEPLAY_PASS", reverted.StatusCode);
        AssertRejected(fixture.Harness.RecordGate(gate, "reverted", "blocked", "rule-inactive"), "REVERTED_ALREADY_RECORDED");
        AssertRejected(fixture.Harness.RecordGate(gate, "baseline", "blocked", "rule-inactive"), "BASELINE_ALREADY_RECORDED");
        AssertMarked(baseline);
        AssertMarked(patched);
        AssertMarked(reverted);
    }

    [Fact]
    public void Gate_baseline_rejects_wrong_scene_or_unavailable_reads_then_allows_retry()
    {
        Fixture fixture = CreateFixture(true);
        string gate = RelicGateIds.Re04LeftPuzzleCheck;
        fixture.IO.Scene.SceneId = "D01Z05S21_LOGIC";
        AssertRejected(fixture.Harness.RecordGate(gate, "baseline", "blocked", "rule-inactive"), "WRONG_SCENE");
        fixture.IO.Scene.SceneId = Scene;
        fixture.IO.Scene.Available = false;
        AssertRejected(fixture.Harness.RecordGate(gate, "baseline", "blocked", "rule-inactive"), "SCENE_UNAVAILABLE");
        fixture.IO.Scene.Available = true;
        fixture.IO.Inventory.Available = false;
        AssertRejected(fixture.Harness.RecordGate(gate, "baseline", "blocked", "rule-inactive"), "INVENTORY_UNAVAILABLE");
        fixture.IO.Inventory.Available = true;
        RelicGateScenarioResult retry = fixture.Harness.RecordGate(gate, "baseline", "blocked", "rule-inactive");
        Assert.True(retry.Accepted);
        Assert.Equal("BASELINE_RECORDED", retry.StatusCode);
    }

    [Fact]
    public void Gate_baseline_preconditions_require_real_relic_absent_and_never_change_inventory()
    {
        Fixture fixture = CreateFixture(true);
        fixture.IO.Inventory.Re04Equipped = true;
        AssertRejected(fixture.Harness.RecordGate(RelicGateIds.Re04LeftPuzzleCheck, "baseline", "blocked", "rule-inactive"), "BASELINE_PRECONDITION_UNMET");
        fixture.IO.Inventory.Re04Equipped = false;
        fixture.IO.Scene.SceneId = "D01Z03S06";
        fixture.IO.Inventory.Re03Owned = true;
        AssertRejected(fixture.Harness.RecordGate(RelicGateIds.Re03RedentoD01Z03S06, "baseline", "blocked", "rule-inactive"), "BASELINE_PRECONDITION_UNMET");
        fixture.IO.Inventory.Re03Owned = false;
        Assert.True(fixture.Harness.RecordGate(RelicGateIds.Re03RedentoD01Z03S06, "baseline", "blocked", "rule-inactive").Accepted);
        Assert.Equal(0, ParseStatusCount(fixture.Harness.Status(), "gatePatched"));
    }

    [Fact]
    public void All_eight_named_gates_record_baseline_patched_reverted_as_player_reported_evidence()
    {
        foreach (RelicGateScenarioTarget target in RelicGateScenarioCatalog.Gates)
        {
            Fixture fixture = CreateFixture(true);
            fixture.IO.Scene.SceneId = target.SceneId;
            StopwatchFreeGateEvidence(target, fixture);
        }
    }

    private static void StopwatchFreeGateEvidence(RelicGateScenarioTarget target, Fixture fixture)
    {
        RelicGateScenarioResult baseline = RelicGateCommandDispatcher.Execute(
            new[] { "relicgate", "gate", target.GateId, "baseline", "blocked", "rule-inactive" }, fixture.Harness);
        Assert.True(baseline.Accepted);
        Assert.Contains("gateId=" + target.GateId, Join(baseline));
        Assert.Contains("patch=" + target.PatchName, Join(baseline));
        Assert.Contains("scene=" + target.SceneId, Join(baseline));
        Assert.Contains("consumer=\"" + target.ConsumerIdentity + "\"", Join(baseline));
        Assert.Contains("actionKind=" + target.Action, Join(baseline));
        Assert.Contains("item=" + target.ItemId, Join(baseline));
        Assert.Contains("expectedRuleActive=false", Join(baseline));
        Assert.Contains("ruleActivationState=operator-reported-inactive-unverified-by-testmod", Join(baseline));
        Assert.Contains("ruleActivationEvidenceSource=operator-attestation-not-read-from-PatchSession", Join(baseline));
        Assert.Contains("expectedResult=blocked reportedOutcome=blocked observedResult=blocked", Join(baseline));
        Assert.Contains("observedSource=player-observation-not-instrumentation", Join(baseline));
        Assert.Contains("inventoryEvidenceKind=in-memory-persistent-projection-not-disk-save", Join(baseline));
        Assert.Contains("realInventoryRelicOwned=[RB01,RE10]", Join(baseline));
        Assert.Contains("realInventoryRelicSlots=[RE10,<empty>,<empty>]", Join(baseline));
        Assert.Contains("testModInventoryWrites=none testModSaveWrites=none", Join(baseline));
        Assert.Contains("gameplayEffectVerified=false", Join(baseline));
        AssertMarked(baseline);

        RelicGateScenarioResult patched = fixture.Harness.RecordGate(target.GateId, "patched", "passed", "rule-active");
        Assert.True(patched.Accepted);
        Assert.Equal("PATCHED_RECORDED", patched.StatusCode);
        Assert.Contains("expectedRuleActive=true", Join(patched));
        Assert.Contains("ruleActivationState=operator-reported-active-unverified-by-testmod", Join(patched));
        Assert.Contains("expectedResult=passed reportedOutcome=passed observedResult=passed", Join(patched));
        Assert.Contains("inventoryInvariant=UNCHANGED ownedListUnchanged=true relicSlotsUnchanged=true", Join(patched));
        Assert.Contains("persistentProjectionUnchanged=true realRelicFlagsUnchanged=true", Join(patched));
        AssertMarked(patched);

        RelicGateScenarioResult reverted = fixture.Harness.RecordGate(target.GateId, "reverted", "blocked", "rule-inactive");
        Assert.True(reverted.Accepted);
        Assert.Equal("EVIDENCE_COMPLETE_NOT_GAMEPLAY_PASS", reverted.StatusCode);
        Assert.Contains("comparison=EXPECTED_SEQUENCE_REPORTED", Join(reverted));
        Assert.Contains("evidenceComplete=true gameplayEffectVerified=false", Join(reverted));
        AssertMarked(reverted);
        Assert.Contains("kind=gateStatus gateId=" + target.GateId + " state=COMPLETE_NOT_GAMEPLAY_PASS comparison=EXPECTED_SEQUENCE_REPORTED", Join(fixture.Harness.Status()));
    }

    [Fact]
    public void Gate_player_report_mismatch_is_recorded_but_never_becomes_a_pass()
    {
        Fixture fixture = CreateFixture(true);
        string gate = RelicGateIds.Re04RightPuzzleCheck;
        Assert.True(fixture.Harness.RecordGate(gate, "baseline", "blocked", "rule-inactive").Accepted);
        RelicGateScenarioResult patched = fixture.Harness.RecordGate(gate, "patched", "blocked", "rule-active");
        Assert.True(patched.Accepted);
        Assert.Contains("matchesExpected=false", Join(patched));
        RelicGateScenarioResult reverted = fixture.Harness.RecordGate(gate, "reverted", "blocked", "rule-inactive");
        Assert.True(reverted.Accepted);
        Assert.Equal("EVIDENCE_COMPLETE_WITH_MISMATCH_NOT_GAMEPLAY_PASS", reverted.StatusCode);
        Assert.Contains("comparison=REPORTED_SEQUENCE_MISMATCH", Join(reverted));
        AssertMarked(reverted);
        Assert.Contains("gameplayEffectVerified=false", Join(reverted));
    }

    [Fact]
    public void Gate_inventory_invariant_rejects_owned_slot_projection_or_real_flag_changes_and_allows_retry()
    {
        Fixture fixture = CreateFixture(true);
        string gate = RelicGateIds.Re03RedentoD17Z01S04;
        fixture.IO.Scene.SceneId = "D17Z01S04";
        Assert.True(fixture.Harness.RecordGate(gate, "baseline", "blocked", "rule-inactive").Accepted);
        string[] owned = fixture.IO.Inventory.OwnedRelics.ToArray();
        string[] slots = fixture.IO.Inventory.RelicSlots.ToArray();
        string projection = fixture.IO.Inventory.PersistentProjection;

        fixture.IO.Inventory.OwnedRelics = owned.Concat(new[] { "RE03" }).ToArray();
        AssertRejected(fixture.Harness.RecordGate(gate, "patched", "passed", "rule-active"), "INVENTORY_INVARIANT_CHANGED");
        fixture.IO.Inventory.OwnedRelics = owned.ToArray();

        fixture.IO.Inventory.RelicSlots = new[] { "<empty>", "RE10", "<empty>" };
        AssertRejected(fixture.Harness.RecordGate(gate, "patched", "passed", "rule-active"), "INVENTORY_INVARIANT_CHANGED");
        fixture.IO.Inventory.RelicSlots = slots.ToArray();

        fixture.IO.Inventory.PersistentProjection = projection + " changed";
        AssertRejected(fixture.Harness.RecordGate(gate, "patched", "passed", "rule-active"), "INVENTORY_INVARIANT_CHANGED");
        fixture.IO.Inventory.PersistentProjection = projection;

        fixture.IO.Inventory.Re03Owned = true;
        AssertRejected(fixture.Harness.RecordGate(gate, "patched", "passed", "rule-active"), "INVENTORY_INVARIANT_CHANGED");
        fixture.IO.Inventory.Re03Owned = false;

        Assert.Equal(0, ParseStatusCount(fixture.Harness.Status(), "gatePatched"));
        RelicGateScenarioResult retry = fixture.Harness.RecordGate(gate, "patched", "passed", "rule-active");
        Assert.True(retry.Accepted);
        fixture.IO.Inventory.Re10Equipped = false;
        AssertRejected(fixture.Harness.RecordGate(gate, "reverted", "blocked", "rule-inactive"), "INVENTORY_INVARIANT_CHANGED");
        fixture.IO.Inventory.Re10Equipped = true;
        Assert.True(fixture.Harness.RecordGate(gate, "reverted", "blocked", "rule-inactive").Accepted);
    }

    [Fact]
    public void Gate_event_flag_changes_are_allowed_as_diagnostics_while_inventory_stays_hard_invariant()
    {
        Fixture fixture = CreateFixture(true);
        string gate = RelicGateIds.Re04LeftPuzzleCheck;
        Assert.True(fixture.Harness.RecordGate(gate, "baseline", "blocked", "rule-inactive").Accepted);
        fixture.IO.Inventory.EventFlags = new[] { "D01Z05S21_LEFTSHOW1=true", "D01Z05S21_RIGHTSTATE=2", "FIXTURE_BASELINE=true", "MOVED_AREA=false" };
        RelicGateScenarioResult patched = fixture.Harness.RecordGate(gate, "patched", "passed", "rule-active");
        Assert.True(patched.Accepted);
        Assert.Contains("eventFlagDiffCount=2", Join(patched));
        Assert.Contains("D01Z05S21_LEFTSHOW1:<absent>->true", Join(patched));
        Assert.Contains("D01Z05S21_RIGHTSTATE:<absent>->2", Join(patched));
        Assert.Contains("eventFlagDiffInterpretation=diagnostic-only-gameplay-progression-may-change-flags", Join(patched));
        RelicGateScenarioResult reverted = fixture.Harness.RecordGate(gate, "reverted", "blocked", "rule-inactive");
        Assert.Equal("EVIDENCE_COMPLETE_NOT_GAMEPLAY_PASS", reverted.StatusCode);
        AssertMarked(patched);
    }

    [Fact]
    public void Reset_clears_only_local_evidence_and_preserves_registration_state()
    {
        Fixture fixture = CreateFixture(true);
        string gate = RelicGateIds.Re04LeftPuzzleCheck;
        Assert.True(fixture.Harness.RecordGate(gate, "baseline", "blocked", "rule-inactive").Accepted);
        int registrationsBefore = fixture.Sink.Patches.Count;
        RelicGateScenarioResult reset = fixture.Harness.Reset();
        Assert.True(reset.Accepted);
        Assert.Contains("clearedGateProgress=1 clearedTileProgress=0", Join(reset));
        Assert.Contains("patchRegistrationRetained=true ruleActivationRetained=true statspatchChanges=none inventoryWrites=none", Join(reset));
        Assert.Contains("gateBaselines=0 gatePatched=0 gateComplete=0", Join(fixture.Harness.Status()));
        Assert.Equal(registrationsBefore, fixture.Sink.Patches.Count);
        RelicGateScenarioResult restarted = fixture.Harness.RecordGate(gate, "baseline", "blocked", "rule-inactive");
        Assert.True(restarted.Accepted);
        Assert.Equal(registrationsBefore, fixture.Sink.Patches.Count);
        AssertMarked(reset);
    }

    [Fact]
    public void Tileable_scan_lists_sorted_runtime_candidates_and_never_reports_runtime_equipped()
    {
        Fixture fixture = CreateFixture(true);
        fixture.IO.Tileables.Entries = new[]
        {
            TileEntry("Root/Z_Later", true, 11f, "HIDDEN", 4f),
            TileEntry("Root/A_Focus", true, 9f, "SHOWN", 7.5f)
        };
        RelicGateScenarioResult scan = RelicGateCommandDispatcher.Execute(new[] { "relicgate", "tileable", "scan" }, fixture.Harness);
        Assert.True(scan.Accepted);
        Assert.Equal("READ", scan.StatusCode);
        Assert.Contains("candidates=2", Join(scan));
        Assert.Contains("fieldReadMode=read-only-public-component-fields runtimeRelicEquipped=unavailable-not-readable-by-public-api", Join(scan));
        Assert.Equal(3, scan.EvidenceLines.Length);
        Assert.Contains("index=0 scene=D01Z05S21 path=\"Root/A_Focus\"", scan.EvidenceLines[1]);
        Assert.Contains("observedAffectedByRelic=true observedRelicEffectiveRadius=9", scan.EvidenceLines[1]);
        Assert.Contains("currentState=SHOWN distance=7.5", scan.EvidenceLines[1]);
        Assert.Contains("index=1 scene=D01Z05S21 path=\"Root/Z_Later\"", scan.EvidenceLines[2]);
        Assert.Contains("componentType=Tools.Level.Actionables.TileableGeo occurrence=0", scan.EvidenceLines[1]);
        foreach (string line in scan.EvidenceLines) AssertMarkedLine(line);
    }

    [Fact]
    public void Tileable_scan_rejects_empty_unavailable_or_missing_scene()
    {
        Fixture fixture = CreateFixture(true);
        fixture.IO.Tileables.Entries = new RelicGateTileableEntry[0];
        AssertRejected(fixture.Harness.ScanTileables(), "NO_LOADED_TILEABLE_GEO");
        fixture.IO.Tileables.Entries = new[] { TileEntry("Root/A", true, 9f, "HIDDEN", 7f) };
        fixture.IO.Tileables.Available = false;
        AssertRejected(fixture.Harness.ScanTileables(), "TILEABLE_READ_UNAVAILABLE");
        fixture.IO.Tileables.Available = true;
        fixture.IO.Scene.Available = false;
        AssertRejected(fixture.Harness.ScanTileables(), "SCENE_UNAVAILABLE");
    }

    [Fact]
    public void Tileable_select_rejects_bad_index_duplicate_identity_or_wrong_scene_and_allows_retry()
    {
        Fixture fixture = CreateFixture(true);
        RelicGateTileableEntry entry = TileEntry("Root/A", true, 9f, "HIDDEN", 7f);
        fixture.IO.Tileables.Entries = new[] { entry };
        AssertRejected(fixture.Harness.SelectTileable("-1"), "INVALID_INDEX");
        AssertRejected(fixture.Harness.SelectTileable("x"), "INVALID_INDEX");
        AssertRejected(fixture.Harness.SelectTileable("1"), "INDEX_OUT_OF_RANGE");
        fixture.IO.Tileables.Entries = new[] { entry, TileEntry("Root/A", true, 10f, "HIDDEN", 7f) };
        AssertRejected(fixture.Harness.SelectTileable("0"), "AMBIGUOUS_TILEABLE_IDENTITY");
        fixture.IO.Tileables.Entries = new[] { TileEntry("Root/A", true, 9f, "HIDDEN", 7f, "WRONG_SCENE") };
        AssertRejected(fixture.Harness.SelectTileable("0"), "TILEABLE_SCENE_MISMATCH");
        fixture.IO.Tileables.Entries = new[] { entry };
        RelicGateScenarioResult selected = fixture.Harness.SelectTileable("0");
        Assert.True(selected.Accepted);
        Assert.Equal("SELECTED", selected.StatusCode);
        Assert.Contains("selectedIdentity=\"" + entry.Identity + "\"", Join(selected));
        Assert.Contains("realInventoryChanges=none realComponentWrites=none", Join(selected));
        AssertMarked(selected);
        Assert.Empty(fixture.Sink.Patches.Skip(11));
    }

    [Theory]
    [InlineData(RelicGateScenarioCatalog.TileAffected, "shown", "hidden")]
    [InlineData(RelicGateScenarioCatalog.TileRadiusDefault, "hidden", "shown")]
    [InlineData(RelicGateScenarioCatalog.TileRadiusInstance, "shown", "hidden")]
    [InlineData(RelicGateScenarioCatalog.TileEquipped, "hidden", "shown")]
    public void Tileable_all_four_scenarios_record_fields_and_player_outcomes_baseline_patched_reverted(string scenario, string baselineOutcome, string patchedOutcome)
    {
        TileFixture tile = CreateTileFixture(scenario);
        RelicGateScenarioResult baseline = tile.Fixture.Harness.RecordTileable(scenario, "baseline", baselineOutcome, "rule-inactive");
        Assert.True(baseline.Accepted);
        Assert.Equal("BASELINE_RECORDED", baseline.StatusCode);
        Assert.Contains("scenario=" + scenario + " phase=baseline", Join(baseline));
        Assert.Contains("expectedRuleActive=false", Join(baseline));
        Assert.Contains("ruleActivationState=operator-reported-inactive-unverified-by-testmod", Join(baseline));
        Assert.Contains("expectedResult=" + baselineOutcome + " reportedOutcome=" + baselineOutcome + " observedResult=" + baselineOutcome, Join(baseline));
        Assert.Contains("observedSource=player-observation-not-instrumentation", Join(baseline));
        Assert.Contains("observedFocusRuntimeRelicEquipped=unavailable-never-written-to-component-or-publicly-readable", Join(baseline));
        Assert.Contains("inventoryEvidenceKind=in-memory-persistent-projection-not-disk-save", Join(baseline));
        Assert.Contains("realInventoryRelicOwned=[RB01,RE10]", Join(baseline));
        string expectedSlots = scenario == RelicGateScenarioCatalog.TileEquipped ? "[<empty>,<empty>,<empty>]" : "[RE10,<empty>,<empty>]";
        Assert.Contains("realInventoryRelicSlots=" + expectedSlots, Join(baseline));
        Assert.Contains("gameplayEffectVerified=false", Join(baseline));
        AssertMarked(baseline);

        ApplySimulatedPatchFields(tile, scenario);
        RelicGateScenarioResult patched = tile.Fixture.Harness.RecordTileable(scenario, "patched", patchedOutcome, "rule-active");
        Assert.True(patched.Accepted);
        Assert.Equal("PATCHED_RECORDED", patched.StatusCode);
        Assert.Contains("phase=patched patch=" + tile.PatchName(scenario), Join(patched));
        Assert.Contains("expectedRuleActive=true", Join(patched));
        Assert.Contains("ruleActivationState=operator-reported-active-unverified-by-testmod", Join(patched));
        Assert.Contains("expectedResult=" + patchedOutcome + " reportedOutcome=" + patchedOutcome + " observedResult=" + patchedOutcome, Join(patched));
        Assert.Contains("inventoryInvariant=UNCHANGED ownedListUnchanged=true relicSlotsUnchanged=true", Join(patched));
        Assert.Contains("persistentProjectionUnchanged=true realRelicFlagsUnchanged=true", Join(patched));
        Assert.Contains("testModInventoryWrites=none testModSaveWrites=none testModComponentWrites=none", Join(patched));
        Assert.Contains("registrationEvidence=request-returned-acceptance-not-readable-by-testmod", Join(patched));
        AssertScenarioFieldEvidence(patched, tile, scenario);
        AssertMarked(patched);

        RestoreBaselineTileFields(tile, scenario);
        RelicGateScenarioResult reverted = tile.Fixture.Harness.RecordTileable(scenario, "reverted", baselineOutcome, "rule-inactive");
        Assert.True(reverted.Accepted);
        Assert.Equal("EVIDENCE_COMPLETE_NOT_GAMEPLAY_PASS", reverted.StatusCode);
        Assert.Contains("comparison=EXPECTED_SEQUENCE_REPORTED", Join(reverted));
        Assert.Contains("stateReportConsistency=ALL_PHASES", Join(reverted));
        Assert.Contains("evidenceComplete=true gameplayEffectVerified=false", Join(reverted));
        Assert.Contains("scenario=" + scenario + " state=COMPLETE_NOT_GAMEPLAY_PASS comparison=EXPECTED_SEQUENCE_REPORTED", Join(tile.Fixture.Harness.Status()));
        AssertMarked(reverted);
    }

    private static void AssertScenarioFieldEvidence(RelicGateScenarioResult patched, TileFixture tile, string scenario)
    {
        string evidence = Join(patched);
        if (scenario == RelicGateScenarioCatalog.TileAffected)
        {
            Assert.Contains("expectedFocusAffectedByRelic=false observedFocusAffectedByRelic=false", evidence);
            Assert.Contains("expectedFocusRelicEffectiveRadius=9 observedFocusRelicEffectiveRadius=9", evidence);
            Assert.Contains("expectedFocusRuntimeRelicEquipped=true-runtime-read-through-inventory-only", evidence);
            Assert.Contains("authoredFieldCheck=all-1-loaded-runtime-candidates-match-expected-values", evidence);
        }
        else if (scenario == RelicGateScenarioCatalog.TileRadiusDefault)
        {
            Assert.Contains("expectedFocusAffectedByRelic=true observedFocusAffectedByRelic=true", evidence);
            Assert.Contains("expectedFocusRelicEffectiveRadius=24 observedFocusRelicEffectiveRadius=24", evidence);
            Assert.Contains("baselineFocusRelicEffectiveRadius=9", evidence);
            Assert.Contains("observedDistance=12", evidence);
        }
        else if (scenario == RelicGateScenarioCatalog.TileRadiusInstance)
        {
            Assert.Contains("expectedFocusRelicEffectiveRadius=5.5 observedFocusRelicEffectiveRadius=5.5", evidence);
            Assert.Contains("authoredFieldCheck=all-2-loaded-runtime-candidates-match-expected-values", evidence);
            Assert.Contains("nonSelectedInstancesMatchBaseline=true", evidence);
            Assert.Contains("observedDistance=7", evidence);
        }
        else
        {
            Assert.Contains("expectedFocusAffectedByRelic=true observedFocusAffectedByRelic=true", evidence);
            Assert.Contains("expectedFocusRelicEffectiveRadius=9 observedFocusRelicEffectiveRadius=9", evidence);
            Assert.Contains("expectedFocusRuntimeRelicEquipped=true-runtime-override-unreadable-by-public-api", evidence);
            Assert.Contains("realRE10Equipped=false", evidence);
        }
    }

    [Fact]
    public void Tileable_baseline_preconditions_reject_equip_distance_and_radius_setup_then_retry_after_player_changes_state()
    {
        Fixture affected = CreateFixture(true);
        RelicGateTileableEntry focus = TileEntry("Root/A", true, 9f, "HIDDEN", 7f);
        affected.IO.Tileables.Entries = new[] { focus };
        Assert.True(affected.Harness.SelectTileable("0").Accepted);
        affected.IO.Inventory.Re10Equipped = false;
        AssertRejected(affected.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "baseline", "hidden", "rule-inactive"), "TILEABLE_SETUP_PRECONDITION_UNMET");
        affected.IO.Inventory.Re10Equipped = true;
        focus.Distance = 9f;
        AssertRejected(affected.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "baseline", "hidden", "rule-inactive"), "TILEABLE_SETUP_PRECONDITION_UNMET");
        focus.DistanceAvailable = false;
        AssertRejected(affected.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "baseline", "hidden", "rule-inactive"), "TILEABLE_SETUP_PRECONDITION_UNMET");
        focus.DistanceAvailable = true;
        focus.Distance = 7f;
        Assert.True(affected.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "baseline", "shown", "rule-inactive").Accepted);

        Fixture radiusDefault = CreateFixture(true);
        focus = TileEntry("Root/A", true, 9f, "HIDDEN", 9f);
        radiusDefault.IO.Tileables.Entries = new[] { focus };
        Assert.True(radiusDefault.Harness.SelectTileable("0").Accepted);
        AssertRejected(radiusDefault.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusDefault, "baseline", "hidden", "rule-inactive"), "TILEABLE_SETUP_PRECONDITION_UNMET");
        focus.Distance = 24f;
        AssertRejected(radiusDefault.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusDefault, "baseline", "hidden", "rule-inactive"), "TILEABLE_SETUP_PRECONDITION_UNMET");
        focus.Distance = 12f;
        Assert.True(radiusDefault.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusDefault, "baseline", "hidden", "rule-inactive").Accepted);

        Fixture radiusInstance = CreateFixture(true);
        focus = TileEntry("Root/A", true, 9f, "SHOWN", 5.5f);
        radiusInstance.IO.Tileables.Entries = new[] { focus };
        Assert.True(radiusInstance.Harness.SelectTileable("0").Accepted);
        AssertRejected(radiusInstance.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusInstance, "baseline", "shown", "rule-inactive"), "TILEABLE_SETUP_PRECONDITION_UNMET");
        focus.Distance = 7f;
        focus.RelicEffectiveRadius = 5.5f;
        AssertRejected(radiusInstance.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusInstance, "baseline", "shown", "rule-inactive"), "TILEABLE_SETUP_PRECONDITION_UNMET");
        focus.RelicEffectiveRadius = 9f;
        Assert.True(radiusInstance.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusInstance, "baseline", "shown", "rule-inactive").Accepted);

        Fixture equipped = CreateFixture(true);
        focus = TileEntry("Root/A", true, 9f, "HIDDEN", 7f);
        equipped.IO.Tileables.Entries = new[] { focus };
        equipped.IO.Inventory.Re10Equipped = true;
        Assert.True(equipped.Harness.SelectTileable("0").Accepted);
        AssertRejected(equipped.Harness.RecordTileable(RelicGateScenarioCatalog.TileEquipped, "baseline", "hidden", "rule-inactive"), "TILEABLE_SETUP_PRECONDITION_UNMET");
        equipped.IO.Inventory.Re10Equipped = false;
        focus.Distance = 10f;
        AssertRejected(equipped.Harness.RecordTileable(RelicGateScenarioCatalog.TileEquipped, "baseline", "hidden", "rule-inactive"), "TILEABLE_SETUP_PRECONDITION_UNMET");
        focus.Distance = 7f;
        Assert.True(equipped.Harness.RecordTileable(RelicGateScenarioCatalog.TileEquipped, "baseline", "hidden", "rule-inactive").Accepted);
    }

    [Fact]
    public void Tileable_requires_selection_and_strict_order_and_retry_does_not_advance_state()
    {
        TileFixture tile = CreateTileFixture(RelicGateScenarioCatalog.TileAffected);
        Assert.True(tile.Fixture.Harness.Reset().Accepted);
        AssertRejected(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "baseline", "shown", "rule-inactive"), "TILEABLE_TARGET_REQUIRED");
        AssertRejected(tile.Fixture.Harness.RecordTileable("tileable.unknown", "baseline", "shown", "rule-inactive"), "UNKNOWN_SCENARIO");
        Assert.True(tile.Fixture.Harness.SelectTileable("0").Accepted);
        AssertRejected(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "baseline", "blocked", "rule-inactive"), "UNKNOWN_OUTCOME");
        AssertRejected(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "baseline", "shown", "rule-active"), "RULE_STATE_PHASE_MISMATCH");
        AssertRejected(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "patched", "hidden", "rule-active"), "BASELINE_REQUIRED");
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "baseline", "shown", "rule-inactive").Accepted);
        AssertRejected(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "baseline", "shown", "rule-inactive"), "BASELINE_ALREADY_RECORDED");
        AssertRejected(tile.Fixture.Harness.SelectTileable("0"), "SELECTION_LOCKED");
        AssertRejected(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "reverted", "shown", "rule-inactive"), "PATCHED_REQUIRED");
        ApplySimulatedPatchFields(tile, RelicGateScenarioCatalog.TileAffected);
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "patched", "hidden", "rule-active").Accepted);
        AssertRejected(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "patched", "hidden", "rule-active"), "PATCHED_ALREADY_RECORDED");
        RestoreBaselineTileFields(tile, RelicGateScenarioCatalog.TileAffected);
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "reverted", "shown", "rule-inactive").Accepted);
        AssertRejected(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "reverted", "shown", "rule-inactive"), "REVERTED_ALREADY_RECORDED");
    }

    [Fact]
    public void Tileable_patch_fields_must_apply_to_focus_and_family_then_failed_attempt_can_retry()
    {
        TileFixture tile = CreateTileFixture(RelicGateScenarioCatalog.TileAffected);
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "baseline", "shown", "rule-inactive").Accepted);
        tile.Focus.CurrentState = "SHOWN";
        AssertRejected(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "patched", "shown", "rule-active"), "TILEABLE_FIELDS_NOT_AS_EXPECTED");
        Assert.Equal(0, ParseStatusCount(tile.Fixture.Harness.Status(), "tilePatched"));
        ApplySimulatedPatchFields(tile, RelicGateScenarioCatalog.TileAffected);
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "patched", "hidden", "rule-active").Accepted);

        RestoreBaselineTileFields(tile, RelicGateScenarioCatalog.TileAffected);
        // A patched field still present is rejected on revert and can be retried after actual restoration.
        tile.Focus.AffectedByRelic = false;
        AssertRejected(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "reverted", "shown", "rule-inactive"), "TILEABLE_FIELDS_NOT_AS_EXPECTED");
        tile.Focus.AffectedByRelic = true;
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "reverted", "shown", "rule-inactive").Accepted);
    }

    [Fact]
    public void Tileable_loaded_instance_exception_must_leave_non_selected_instances_unchanged()
    {
        TileFixture tile = CreateTileFixture(RelicGateScenarioCatalog.TileRadiusInstance);
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusInstance, "baseline", "shown", "rule-inactive").Accepted);
        tile.Focus.CurrentState = "HIDDEN";
        tile.Focus.RelicEffectiveRadius = 5.5f;
        tile.Sibling!.RelicEffectiveRadius = 5.5f;
        RelicGateScenarioResult overbroad = tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusInstance, "patched", "hidden", "rule-active");
        AssertRejected(overbroad, "TILEABLE_FIELDS_NOT_AS_EXPECTED");
        Assert.Contains("Root/Z_Sibling", Join(overbroad));
        tile.Sibling.RelicEffectiveRadius = 11f;
        RelicGateScenarioResult patched = tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusInstance, "patched", "hidden", "rule-active");
        Assert.True(patched.Accepted);
        Assert.Contains("authoredFieldCheck=all-2-loaded-runtime-candidates-match-expected-values", Join(patched));
        RestoreBaselineTileFields(tile, RelicGateScenarioCatalog.TileRadiusInstance);
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusInstance, "reverted", "shown", "rule-inactive").Accepted);
    }

    [Fact]
    public void Tileable_moving_outside_patched_radius_is_rejected_setup_and_retry_is_possible()
    {
        TileFixture tile = CreateTileFixture(RelicGateScenarioCatalog.TileRadiusDefault);
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusDefault, "baseline", "hidden", "rule-inactive").Accepted);
        ApplySimulatedPatchFields(tile, RelicGateScenarioCatalog.TileRadiusDefault);
        tile.Focus.Distance = 24f;
        AssertRejected(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusDefault, "patched", "shown", "rule-active"), "TILEABLE_SETUP_PRECONDITION_UNMET");
        Assert.Equal(0, ParseStatusCount(tile.Fixture.Harness.Status(), "tilePatched"));
        tile.Focus.Distance = 12f;
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusDefault, "patched", "shown", "rule-active").Accepted);
        RestoreBaselineTileFields(tile, RelicGateScenarioCatalog.TileRadiusDefault);
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusDefault, "reverted", "hidden", "rule-inactive").Accepted);
    }

    [Fact]
    public void Tileable_state_read_is_diagnostic_and_mismatch_never_marks_gameplay_verified()
    {
        TileFixture tile = CreateTileFixture(RelicGateScenarioCatalog.TileAffected);
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "baseline", "shown", "rule-inactive").Accepted);
        ApplySimulatedPatchFields(tile, RelicGateScenarioCatalog.TileAffected);
        tile.Focus.CurrentState = "SHOWING";
        RelicGateScenarioResult patched = tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "patched", "hidden", "rule-active");
        Assert.True(patched.Accepted);
        Assert.Contains("currentState=SHOWING stateAgreesWithReport=false", Join(patched));
        RestoreBaselineTileFields(tile, RelicGateScenarioCatalog.TileAffected);
        RelicGateScenarioResult reverted = tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "reverted", "shown", "rule-inactive");
        Assert.True(reverted.Accepted);
        Assert.Equal("EVIDENCE_COMPLETE_NOT_GAMEPLAY_PASS", reverted.StatusCode);
        Assert.Contains("stateReportConsistency=NOT_ALL_PHASES_DIAGNOSTIC", Join(reverted));
        Assert.Contains("gameplayEffectVerified=false", Join(reverted));
    }

    [Fact]
    public void Tileable_player_mismatch_is_recorded_as_mismatch_not_pass()
    {
        TileFixture tile = CreateTileFixture(RelicGateScenarioCatalog.TileRadiusInstance);
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusInstance, "baseline", "shown", "rule-inactive").Accepted);
        ApplySimulatedPatchFields(tile, RelicGateScenarioCatalog.TileRadiusInstance);
        RelicGateScenarioResult patched = tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusInstance, "patched", "shown", "rule-active");
        Assert.True(patched.Accepted);
        Assert.Contains("matchesExpected=false", Join(patched));
        RestoreBaselineTileFields(tile, RelicGateScenarioCatalog.TileRadiusInstance);
        RelicGateScenarioResult reverted = tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusInstance, "reverted", "shown", "rule-inactive");
        Assert.Equal("EVIDENCE_COMPLETE_WITH_MISMATCH_NOT_GAMEPLAY_PASS", reverted.StatusCode);
        Assert.Contains("comparison=REPORTED_SEQUENCE_MISMATCH", Join(reverted));
        AssertMarked(reverted);
    }

    [Fact]
    public void Tileable_inventory_and_candidate_set_changes_reject_patched_phase_without_advancing()
    {
        TileFixture tile = CreateTileFixture(RelicGateScenarioCatalog.TileRadiusDefault);
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusDefault, "baseline", "hidden", "rule-inactive").Accepted);
        ApplySimulatedPatchFields(tile, RelicGateScenarioCatalog.TileRadiusDefault);
        string projection = tile.Fixture.IO.Inventory.PersistentProjection;
        tile.Fixture.IO.Inventory.PersistentProjection = "changed";
        AssertRejected(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusDefault, "patched", "shown", "rule-active"), "INVENTORY_INVARIANT_CHANGED");
        tile.Fixture.IO.Inventory.PersistentProjection = projection;
        RelicGateTileableEntry[] baselineCandidates = tile.Fixture.IO.Tileables.Entries;
        tile.Fixture.IO.Tileables.Entries = baselineCandidates.Concat(new[] { TileEntry("Root/Extra", true, 9f, "HIDDEN", 5f) }).ToArray();
        AssertRejected(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusDefault, "patched", "shown", "rule-active"), "TILEABLE_FIELDS_NOT_AS_EXPECTED");
        tile.Fixture.IO.Tileables.Entries = baselineCandidates;
        Assert.Equal(0, ParseStatusCount(tile.Fixture.Harness.Status(), "tilePatched"));
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusDefault, "patched", "shown", "rule-active").Accepted);
    }

    [Fact]
    public void Tileable_localized_event_flag_changes_are_diagnostic_and_real_inventory_must_remain_equal()
    {
        TileFixture tile = CreateTileFixture(RelicGateScenarioCatalog.TileEquipped);
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileEquipped, "baseline", "hidden", "rule-inactive").Accepted);
        ApplySimulatedPatchFields(tile, RelicGateScenarioCatalog.TileEquipped);
        tile.Fixture.IO.Inventory.EventFlags = new[] { "FIXTURE_BASELINE=true", "MOVED_AREA=true" };
        RelicGateScenarioResult patched = tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileEquipped, "patched", "shown", "rule-active");
        Assert.True(patched.Accepted);
        Assert.Contains("eventFlagDiffCount=1", Join(patched));
        Assert.Contains("MOVED_AREA:false->true", Join(patched));
        Assert.Contains("inventoryInvariant=UNCHANGED", Join(patched));
        RestoreBaselineTileFields(tile, RelicGateScenarioCatalog.TileEquipped);
        tile.Fixture.IO.Inventory.Re10Equipped = true;
        AssertRejected(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileEquipped, "reverted", "hidden", "rule-inactive"), "INVENTORY_INVARIANT_CHANGED");
        tile.Fixture.IO.Inventory.Re10Equipped = false;
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileEquipped, "reverted", "hidden", "rule-inactive").Accepted);
    }

    [Fact]
    public void Tileable_wrong_scene_missing_focus_unavailable_reads_reject_then_retry()
    {
        TileFixture tile = CreateTileFixture(RelicGateScenarioCatalog.TileAffected);
        tile.Fixture.IO.Scene.SceneId = "D01Z05S20";
        AssertRejected(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "baseline", "shown", "rule-inactive"), "WRONG_SCENE");
        tile.Fixture.IO.Scene.SceneId = Scene;
        RelicGateTileableEntry saved = tile.Focus;
        tile.Fixture.IO.Tileables.Entries = new[] { TileEntry("Root/Other", true, 9f, "HIDDEN", 7f) };
        AssertRejected(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "baseline", "shown", "rule-inactive"), "SELECTED_TILEABLE_NOT_FOUND");
        tile.Fixture.IO.Tileables.Entries = new[] { saved };
        tile.Fixture.IO.Tileables.Available = false;
        AssertRejected(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "baseline", "shown", "rule-inactive"), "TILEABLE_READ_UNAVAILABLE");
        tile.Fixture.IO.Tileables.Available = true;
        tile.Fixture.IO.Inventory.Available = false;
        AssertRejected(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "baseline", "shown", "rule-inactive"), "INVENTORY_UNAVAILABLE");
        tile.Fixture.IO.Inventory.Available = true;
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileAffected, "baseline", "shown", "rule-inactive").Accepted);
    }

    [Fact]
    public void Instance_patch_registration_failure_does_not_record_and_retry_uses_same_name_and_exact_selector()
    {
        TileFixture tile = CreateTileFixture(RelicGateScenarioCatalog.TileRadiusInstance);
        tile.Fixture.Sink.FailNames.Add("rel129_tile_radius_instance_01");
        RelicGateScenarioResult failed = tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusInstance, "baseline", "shown", "rule-inactive");
        AssertRejected(failed, "PATCH_REGISTRATION_UNAVAILABLE");
        Assert.Equal(0, ParseStatusCount(tile.Fixture.Harness.Status(), "tileBaselines"));
        tile.Fixture.Sink.FailNames.Clear();
        RelicGateScenarioResult accepted = tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusInstance, "baseline", "shown", "rule-inactive");
        Assert.True(accepted.Accepted);
        Assert.Contains("patch=rel129_tile_radius_instance_01", Join(accepted));
        RelicMechanicsPatch dynamic = tile.Fixture.Sink.Patches.Last();
        Assert.Equal("rel129_tile_radius_instance_01", dynamic.name);
        Assert.Equal(BaseStatsPatch.ActiveType.Manually, dynamic.activeType);
        RelicFieldRule rule = Assert.Single(dynamic.fieldRules);
        Assert.Equal(RelicFieldIds.RelicEffectiveRadius, rule.field);
        Assert.Equal(5.5f, rule.floatValue);
        Assert.Equal(Scene, rule.instance.scene);
        Assert.Equal("Root/A_Focus", rule.instance.path);
        Assert.Equal(RelicFieldIds.TileableGeoComponentType, rule.instance.componentType);
        Assert.Equal(0, rule.instance.occurrence);
        Assert.Empty(dynamic.gateRules);
        Assert.Empty(dynamic.bellRules);
    }

    [Fact]
    public void Reset_retains_registered_instance_patch_and_next_baseline_uses_sequence_two()
    {
        TileFixture tile = CreateTileFixture(RelicGateScenarioCatalog.TileRadiusInstance);
        Assert.True(tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusInstance, "baseline", "shown", "rule-inactive").Accepted);
        int registrations = tile.Fixture.Sink.Patches.Count;
        Assert.True(tile.Fixture.Harness.Reset().Accepted);
        Assert.Equal(registrations, tile.Fixture.Sink.Patches.Count);
        Assert.True(tile.Fixture.Harness.SelectTileable("0").Accepted);
        RelicGateScenarioResult second = tile.Fixture.Harness.RecordTileable(RelicGateScenarioCatalog.TileRadiusInstance, "baseline", "shown", "rule-inactive");
        Assert.True(second.Accepted);
        Assert.Contains("patch=rel129_tile_radius_instance_02", Join(second));
        Assert.Equal(registrations + 1, tile.Fixture.Sink.Patches.Count);
    }

    private static void AssertRejected(RelicGateScenarioResult result, string reason)
    {
        Assert.False(result.Accepted);
        Assert.Equal("REJECTED", result.StatusCode);
        Assert.Contains("reason=" + reason, Join(result));
        AssertMarked(result);
    }

    private static void AssertMarked(RelicGateScenarioResult result)
    {
        Assert.NotNull(result.EvidenceLines);
        Assert.NotEmpty(result.EvidenceLines);
        foreach (string line in result.EvidenceLines) AssertMarkedLine(line);
        Assert.Contains("gameplayEffectVerified=false", result.ConsoleLine);
    }

    private static void AssertMarkedLine(string line)
    {
        Assert.Contains("[StatsCheck] scenario=relicgate", line);
        Assert.Contains(Classification, line);
        Assert.Contains("gameplayEffectVerified=false", line);
    }

    private static string Join(RelicGateScenarioResult result)
    {
        return string.Join("\n", result.EvidenceLines);
    }

    private static int ParseStatusCount(RelicGateScenarioResult status, string key)
    {
        string token = key + "=";
        string evidence = status.EvidenceLines[0];
        int start = evidence.IndexOf(token, StringComparison.Ordinal);
        Assert.True(start >= 0);
        start += token.Length;
        int end = start;
        while (end < evidence.Length && char.IsDigit(evidence[end])) end++;
        return int.Parse(evidence.Substring(start, end - start), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static Fixture CreateFixture(bool registerStatic)
    {
        FakeIO io = new FakeIO
        {
            Scene = new RelicGateSceneRead { Available = true, SceneId = Scene },
            Inventory = MakeInventory(true),
            Tileables = new RelicGateTileableRead { Available = true, Entries = new[] { TileEntry("Root/A_Focus", true, 9f, "HIDDEN", 7f) } }
        };
        PatchSink sink = new PatchSink();
        RelicGateScenario harness = new RelicGateScenario(io, sink.Register, "test-only-owner");
        if (registerStatic) harness.RegisterStaticPatches();
        return new Fixture(io, sink, harness);
    }

    private static RelicGateInventoryRead MakeInventory(bool re10Equipped)
    {
        return new RelicGateInventoryRead
        {
            Available = true,
            OwnedRelics = new[] { "RB01", "RE10" },
            RelicSlots = re10Equipped ? new[] { "RE10", "<empty>", "<empty>" } : new[] { "<empty>", "<empty>", "<empty>" },
            PersistentProjection = "ownRellics=[RB01,RE10] wearRellics=[" + (re10Equipped ? "RE10" : "<null>") + ",<null>,<null>]",
            Re03Owned = false,
            Re03Equipped = false,
            Re04Owned = false,
            Re04Equipped = false,
            Re10Owned = true,
            Re10Equipped = re10Equipped,
            EventFlags = new[] { "FIXTURE_BASELINE=true", "MOVED_AREA=false" },
            EventFlagsAvailable = true
        };
    }

    private static RelicGateTileableEntry TileEntry(string path, bool affected, float radius, string state, float distance, string scene = Scene)
    {
        return new RelicGateTileableEntry
        {
            SceneId = scene,
            HierarchyPath = path,
            ComponentType = RelicFieldIds.TileableGeoComponentType,
            Occurrence = 0,
            AffectedByRelic = affected,
            RelicEffectiveRadius = radius,
            CurrentState = state,
            Distance = distance,
            DistanceAvailable = true
        };
    }

    private static TileFixture CreateTileFixture(string scenario)
    {
        bool equipped = scenario != RelicGateScenarioCatalog.TileEquipped;
        float distance = scenario == RelicGateScenarioCatalog.TileRadiusDefault ? 12f : 7f;
        string state = scenario == RelicGateScenarioCatalog.TileAffected || scenario == RelicGateScenarioCatalog.TileRadiusInstance ? "SHOWN" : "HIDDEN";
        Fixture fixture = CreateFixture(true);
        fixture.IO.Inventory = MakeInventory(equipped);
        RelicGateTileableEntry focus = TileEntry("Root/A_Focus", true, 9f, state, distance);
        RelicGateTileableEntry? sibling = null;
        if (scenario == RelicGateScenarioCatalog.TileRadiusInstance)
        {
            sibling = TileEntry("Root/Z_Sibling", true, 11f, "HIDDEN", 5f);
            fixture.IO.Tileables.Entries = new[] { focus, sibling };
        }
        else
        {
            fixture.IO.Tileables.Entries = new[] { focus };
        }
        Assert.True(fixture.Harness.SelectTileable("0").Accepted);
        return new TileFixture(fixture, focus, sibling);
    }

    private static void ApplySimulatedPatchFields(TileFixture tile, string scenario)
    {
        if (scenario == RelicGateScenarioCatalog.TileAffected)
        {
            tile.Focus.AffectedByRelic = false;
            tile.Focus.CurrentState = "HIDDEN";
        }
        else if (scenario == RelicGateScenarioCatalog.TileRadiusDefault)
        {
            tile.Focus.RelicEffectiveRadius = 24f;
            tile.Focus.CurrentState = "SHOWN";
        }
        else if (scenario == RelicGateScenarioCatalog.TileRadiusInstance)
        {
            tile.Focus.RelicEffectiveRadius = 5.5f;
            tile.Focus.CurrentState = "HIDDEN";
        }
        else
        {
            tile.Focus.CurrentState = "SHOWN";
        }
    }

    private static void RestoreBaselineTileFields(TileFixture tile, string scenario)
    {
        tile.Focus.AffectedByRelic = true;
        tile.Focus.RelicEffectiveRadius = 9f;
        if (scenario == RelicGateScenarioCatalog.TileAffected || scenario == RelicGateScenarioCatalog.TileRadiusInstance) tile.Focus.CurrentState = "SHOWN";
        else tile.Focus.CurrentState = "HIDDEN";
        if (tile.Sibling != null)
        {
            tile.Sibling.AffectedByRelic = true;
            tile.Sibling.RelicEffectiveRadius = 11f;
        }
    }

    private sealed class Fixture
    {
        internal Fixture(FakeIO io, PatchSink sink, RelicGateScenario harness)
        {
            IO = io;
            Sink = sink;
            Harness = harness;
        }

        internal FakeIO IO { get; }
        internal PatchSink Sink { get; }
        internal RelicGateScenario Harness { get; }
    }

    private sealed class TileFixture
    {
        internal TileFixture(Fixture fixture, RelicGateTileableEntry focus, RelicGateTileableEntry? sibling)
        {
            Fixture = fixture;
            Focus = focus;
            Sibling = sibling;
        }

        internal Fixture Fixture { get; }
        internal RelicGateTileableEntry Focus { get; }
        internal RelicGateTileableEntry? Sibling { get; }

        internal string PatchName(string scenario)
        {
            if (scenario == RelicGateScenarioCatalog.TileAffected) return RelicGateScenarioCatalog.PatchAffected;
            if (scenario == RelicGateScenarioCatalog.TileRadiusDefault) return RelicGateScenarioCatalog.PatchRadiusDefault;
            if (scenario == RelicGateScenarioCatalog.TileRadiusInstance) return "rel129_tile_radius_instance_01";
            return RelicGateScenarioCatalog.PatchEquipped;
        }
    }

    private sealed class PatchSink
    {
        internal List<RelicMechanicsPatch> Patches { get; } = new List<RelicMechanicsPatch>();
        internal HashSet<string> FailNames { get; } = new HashSet<string>(StringComparer.Ordinal);
        internal bool Throw { get; set; }

        internal string? Register(RelicMechanicsPatch patch)
        {
            if (Throw) throw new InvalidOperationException("fixture-registration-failure");
            if (FailNames.Contains(patch.name)) return "fixture-registration-not-called";
            Patches.Add(patch);
            return null;
        }
    }

    private sealed class FakeIO : IRelicGateScenarioGameIO
    {
        internal RelicGateSceneRead Scene { get; set; } = new RelicGateSceneRead();
        internal RelicGateInventoryRead Inventory { get; set; } = new RelicGateInventoryRead();
        internal RelicGateTileableRead Tileables { get; set; } = new RelicGateTileableRead();

        public RelicGateSceneRead ReadActiveScene() { return Scene; }
        public RelicGateInventoryRead ReadInventoryAndFlags() { return Inventory; }
        public RelicGateTileableRead ReadTileables() { return Tileables; }
    }
}
