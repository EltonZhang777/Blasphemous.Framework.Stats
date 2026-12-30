using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Blasphemous.Framework.Stats.TestMod.RelicVerification;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests.TestMod;

/// <summary>
/// Deterministic fake-host coverage for the TestMod A RelicEffect verification scenario model.
/// The game-independent model is linked into this test assembly from the TestMod project. The fake IO
/// below models the documented production effects on plain data; it never loads Unity, BepInEx, the mod
/// plugin or the game, and no test result in this file is a real-game or gameplay pass.
/// </summary>
public class RelicEffectScenarioHarnessTests
{
    private const string Cherub = RelicEffectScenarioCatalog.CherubScenarioId;
    private const string Mud = RelicEffectScenarioCatalog.DirtyNailMudScenarioId;
    private const string Poison = RelicEffectScenarioCatalog.SilverLungPoisonScenarioId;
    private const string DirtyNailComponent = RelicEffectScenarioCatalog.DirtyNailComponentScenarioId;
    private const string SilverLungComponent = RelicEffectScenarioCatalog.SilverLungComponentScenarioId;
    private const string Owner = "unit-test-owner";
    private const string CherubDiagnostic =
        "Conflict restoring a deleted Cherub on Relic `RE05`: AvoidTrapDamage changed from `False` to `True` after this patch's write; the later value is preserved where possible instead of being overwritten.";

    [Fact]
    public void Catalog_DefinesFiveRelicEffectScenariosWithExactTypesAndHonestClassification()
    {
        List<RelicEffectScenarioDefinition> all = RelicEffectScenarioCatalog.All();
        Assert.Equal(new[] { Cherub, Mud, Poison, DirtyNailComponent, SilverLungComponent }, all.Select(item => item.Id).ToArray());
        Assert.Equal("stats-relic-effect-scenario/1", RelicEffectScenarioCatalog.Schema);
        Assert.Equal("[StatsRelicEffect]", RelicEffectScenarioCatalog.Marker);
        Assert.Contains("test-only", RelicEffectScenarioCatalog.Classification);
        Assert.Contains("not-gameplay-pass", RelicEffectScenarioCatalog.Classification);
        Assert.Contains("readable-live-state-only", RelicEffectScenarioCatalog.ClaimScope);

        RelicEffectScenarioDefinition cherub = RelicEffectScenarioCatalog.Find(Cherub)!;
        Assert.Equal("RE05", cherub.RelicId);
        Assert.Equal(RelicEffectMutation.Delete, cherub.Mutation);
        Assert.Equal(RelicEffectTargetKind.CherubTrap, cherub.TargetKind);
        Assert.Equal("Framework.Inventory.CherubRelicEffect", cherub.EffectTypeName);
        Assert.Equal("InventoryItemData.effectDeletions/SetValueToAllTargets", cherub.WritePath);
        Assert.True(cherub.TracksTrap);
        Assert.True(cherub.SupportsConflictInjection);

        RelicEffectScenarioDefinition mud = RelicEffectScenarioCatalog.Find(Mud)!;
        Assert.Equal("RE01", mud.RelicId);
        Assert.Equal(RelicEffectMutation.Add, mud.Mutation);
        Assert.Equal(RelicEffectTargetKind.MudAreas, mud.TargetKind);
        Assert.Equal("Tools.Items.DirtyNailRelicEffect", mud.EffectTypeName);
        Assert.Equal("mud", mud.AreaKind);
        Assert.Equal(1, mud.ClaimableEnabledMin);
        Assert.Equal(1, mud.PreDisabledMin);
        Assert.Equal(1, mud.ExemptEnabledMin);

        RelicEffectScenarioDefinition poison = RelicEffectScenarioCatalog.Find(Poison)!;
        Assert.Equal("RE01", poison.RelicId);
        Assert.Equal(RelicEffectMutation.Add, poison.Mutation);
        Assert.Equal(RelicEffectTargetKind.PoisonAreas, poison.TargetKind);
        Assert.Equal("Tools.Items.SilverLungRelicEffect", poison.EffectTypeName);
        Assert.Equal("poison", poison.AreaKind);
        Assert.Equal(0, poison.ExemptEnabledMin);

        RelicEffectScenarioDefinition nailComponent = RelicEffectScenarioCatalog.Find(DirtyNailComponent)!;
        Assert.Equal("RE03", nailComponent.RelicId);
        Assert.Equal(RelicEffectMutation.Delete, nailComponent.Mutation);
        Assert.True(nailComponent.IsComponentOnly);
        Assert.False(nailComponent.SupportsConflictInjection);
        Assert.Equal("Tools.Items.DirtyNailRelicEffect", nailComponent.EffectTypeName);

        RelicEffectScenarioDefinition lungComponent = RelicEffectScenarioCatalog.Find(SilverLungComponent)!;
        Assert.Equal("RE07", lungComponent.RelicId);
        Assert.Equal(RelicEffectMutation.Delete, lungComponent.Mutation);
        Assert.True(lungComponent.IsComponentOnly);
        Assert.False(lungComponent.SupportsConflictInjection);
        Assert.Equal("Tools.Items.SilverLungRelicEffect", lungComponent.EffectTypeName);
        Assert.Null(RelicEffectScenarioCatalog.Find("reliceffect-unknown"));
    }

    [Fact]
    public void Parser_AcceptsEveryActionForEveryScenarioAndRejectsBadArguments()
    {
        string[] actions = { "status", "observe", "activate", "seed", "conflict", "revert", "reset" };
        RelicEffectCommandAction[] expectedActions =
        {
            RelicEffectCommandAction.Status, RelicEffectCommandAction.Observe, RelicEffectCommandAction.Activate,
            RelicEffectCommandAction.Seed, RelicEffectCommandAction.Conflict, RelicEffectCommandAction.Revert,
            RelicEffectCommandAction.Reset
        };
        foreach (RelicEffectScenarioDefinition definition in RelicEffectScenarioCatalog.All())
        {
            for (int index = 0; index < actions.Length; index++)
            {
                RelicEffectCommandParseResult parsed = RelicEffectCommandParser.Parse(new[] { "reliceffect", definition.Id, actions[index] });
                Assert.True(parsed.Success, definition.Id + " " + actions[index] + ": " + parsed.Error);
                Assert.Equal(definition.Id, parsed.Definition!.Id);
                Assert.Equal(expectedActions[index], parsed.Action);
                Assert.Equal(actions[index], parsed.ActionName);
            }
        }

        RelicEffectCommandParseResult upper = RelicEffectCommandParser.Parse(new[] { "reliceffect", "  RELICEFFECT-CHERUB-TRAP ", " STATUS " });
        Assert.True(upper.Success);
        Assert.Equal(Cherub, upper.Definition!.Id);
        Assert.Equal(RelicEffectCommandAction.Status, upper.Action);

        foreach (string[] bad in new[]
                 {
                     new string[0],
                     new[] { "reliceffect" },
                     new[] { "reliceffect", "help" },
                     new[] { "reliceffect", "HELP" }
                 })
        {
            RelicEffectCommandParseResult usage = RelicEffectCommandParser.Parse(bad);
            Assert.False(usage.Success);
            Assert.True(usage.ShowUsage);
            Assert.False(usage.ScenarioHelpOnly);
            Assert.Null(usage.Definition);
        }

        RelicEffectCommandParseResult scenarioHelp = RelicEffectCommandParser.Parse(new[] { "reliceffect", Cherub, "help" });
        Assert.False(scenarioHelp.Success);
        Assert.True(scenarioHelp.ShowUsage);
        Assert.True(scenarioHelp.ScenarioHelpOnly);
        Assert.Equal(Cherub, scenarioHelp.Definition!.Id);

        RelicEffectCommandParseResult unknownScenario = RelicEffectCommandParser.Parse(new[] { "reliceffect", "reliceffect-bogus", "status" });
        Assert.False(unknownScenario.Success);
        Assert.False(unknownScenario.ShowUsage);
        Assert.Contains("Unknown reliceffect scenario", unknownScenario.Error);
        Assert.Contains("unknown scenario", unknownScenario.ShortError);
        Assert.Null(unknownScenario.Definition);

        RelicEffectCommandParseResult missingAction = RelicEffectCommandParser.Parse(new[] { "reliceffect", Cherub });
        Assert.False(missingAction.Success);
        Assert.Contains("Missing reliceffect action", missingAction.Error);
        Assert.Contains("missing action", missingAction.ShortError);
        Assert.Equal(Cherub, missingAction.Definition!.Id);

        RelicEffectCommandParseResult unknownAction = RelicEffectCommandParser.Parse(new[] { "reliceffect", Cherub, "grant" });
        Assert.False(unknownAction.Success);
        Assert.Contains("Unknown reliceffect action 'grant'", unknownAction.Error);
        Assert.Contains("unknown action", unknownAction.ShortError);
        Assert.Equal(Cherub, unknownAction.Definition!.Id);

        RelicEffectCommandParseResult tooMany = RelicEffectCommandParser.Parse(new[] { "reliceffect", Cherub, "status", "extra" });
        Assert.False(tooMany.Success);
        Assert.Contains("Too many reliceffect arguments", tooMany.Error);
        Assert.Contains("too many arguments", tooMany.ShortError);

        List<string> generalHelp = RelicEffectCommandParser.UsageLines(null);
        string generalText = string.Join("\n", generalHelp.ToArray());
        foreach (string id in RelicEffectScenarioCatalog.ScenarioIds()) Assert.Contains(id, generalText);
        Assert.Contains("test-only", generalText);
        Assert.Contains("gameplayEffectVerified=false", generalText);
        Assert.Contains("No command grants/equips", generalText);
        List<string> scenarioHelpLines = RelicEffectCommandParser.UsageLines(RelicEffectScenarioCatalog.Find(Mud));
        string scenarioText = string.Join("\n", scenarioHelpLines.ToArray());
        Assert.Contains("claimable enabled non-exempt >= 1", scenarioText);
        Assert.Contains("pre-disabled non-exempt >= 1", scenarioText);
        Assert.Contains("exempt enabled >= 1", scenarioText);
        Assert.Contains(RelicEffectScenarioCatalog.Classification, scenarioText);
    }

    [Fact]
    public void CherubDeleteAndRevert_RecordsBaselineActiveAndRestoredReadableValuesAndExactType()
    {
        FakeRelicEffectWorld world = CherubWorld();
        FakeRelicEffectIO io = new FakeRelicEffectIO(world);
        RelicEffectScenarioHarness harness = new RelicEffectScenarioHarness(io, Owner);

        RelicEffectScenarioOutcome baseline = harness.Execute(RelicEffectScenarioCatalog.Find(Cherub)!, RelicEffectCommandAction.Observe);
        JObject baselineRoot = AssertOutcome(baseline, Cherub, "observe", "BASELINE_OBSERVED", true);
        Assert.Equal("baseline", (string?)baselineRoot["phase"]);
        Assert.Equal("Framework.Inventory.CherubRelicEffect", (string?)baselineRoot["effectType"]);
        Assert.Equal("RE05", (string?)baselineRoot["relicId"]);
        JObject baselineTrap = Obj(Obj(baselineRoot, "observed"), "trap");
        Assert.Equal(true, (bool?)baselineTrap["avoidTrapDamage"]);
        Assert.Equal(701, (int)baselineTrap["instanceId"]!);
        Assert.Equal("CheckTrap_Abyss (CheckTrap)", (string?)baselineTrap["target"]);
        Assert.Equal("DummyScene", (string?)baselineTrap["scene"]);
        Assert.Equal("Penitent/CheckTrap", (string?)baselineTrap["path"]);
        Assert.Equal(true, (bool?)baselineTrap["available"]);
        Assert.Equal(1, (int)baselineTrap["count"]!);
        JObject baselineEffect = SingleEffect(Obj(baselineRoot, "observed"), "relicEffects");
        Assert.Equal("Framework.Inventory.CherubRelicEffect", (string?)baselineEffect["type"]);
        Assert.Equal(501, (int)baselineEffect["instanceId"]!);
        Assert.Equal(true, (bool?)baselineEffect["enabled"]);
        AssertJson(baselineRoot, "baseline");
        Assert.Equal(0, io.ApplyCalls);
        Assert.Equal(0, io.RevertCalls);
        Assert.Empty(io.Trace);

        RelicEffectScenarioOutcome active = harness.Execute(RelicEffectScenarioCatalog.Find(Cherub)!, RelicEffectCommandAction.Activate);
        JObject activeRoot = AssertOutcome(active, Cherub, "activate", "APPLIED_PATCH_OBSERVED", true);
        Assert.Equal("active", (string?)activeRoot["phase"]);
        Assert.Equal("InventoryItemData.effectDeletions/SetValueToAllTargets", (string?)activeRoot["writePath"]);
        JObject activeBaseline = AssertJson(activeRoot, "baseline");
        JObject activePatched = AssertJson(activeRoot, "patched");
        JObject activeObserved = AssertJson(activeRoot, "observed");
        Assert.Equal(true, (bool?)Obj(activeBaseline, "trap")["avoidTrapDamage"]);
        Assert.Equal(false, (bool?)Obj(activePatched, "trap")["avoidTrapDamage"]);
        Assert.Equal(false, (bool?)Obj(activeObserved, "trap")["avoidTrapDamage"]);
        Assert.Equal(false, (bool?)Obj(Obj(activeRoot, "expected"), "trap")["avoidTrapDamage"]);
        Assert.Empty(Arr(activeObserved, "relicEffects"));
        AssertJsonNull(activeRoot["reverted"]);
        JObject activeVerification = Obj(activeRoot, "verification");
        Assert.Equal("deleted-then-recreated", (string?)activeVerification["componentLifecycle"]);
        Assert.Equal("Framework.Inventory.CherubRelicEffect", (string?)activeVerification["expectedEffectType"]);
        Assert.Equal(true, (bool?)activeVerification["componentTypesMatch"]);
        Assert.Equal(true, (bool?)activeVerification["unrelatedComponentsUnchanged"]);
        Assert.Equal(1, (int)activeVerification["externalItemsHostsPresent"]!);
        Assert.Equal(true, (bool?)activeVerification["externalItemsHostsUnchanged"]);
        Assert.Equal(false, (bool?)activeVerification["conflictInjected"]);
        AssertJsonNull(activeVerification["recreatedComponentObserved"]);
        Assert.Equal(false, (bool?)activeVerification["diagnosticObservedByScenario"]);
        Assert.Equal(1, io.ApplyCalls);
        Assert.Equal(3, io.ObserveCalls);
        Assert.Equal(new[] { "apply:" + Cherub }, io.Trace.ToArray());
        Assert.True(harness.IsActive);
        Assert.Equal(Cherub, harness.ActiveScenarioId);
        Assert.False(world.Trap!.AvoidTrapDamage);
        Assert.Empty(world.RelicEffects);

        RelicEffectScenarioOutcome readActive = harness.Execute(RelicEffectScenarioCatalog.Find(Cherub)!, RelicEffectCommandAction.Observe);
        JObject readActiveRoot = AssertOutcome(readActive, Cherub, "observe", "ACTIVE_PATCH_OBSERVED", true);
        Assert.Equal(false, (bool?)Obj(Obj(readActiveRoot, "observed"), "trap")["avoidTrapDamage"]);
        Assert.Equal(false, (bool?)Obj(Obj(readActiveRoot, "expected"), "trap")["avoidTrapDamage"]);
        Assert.Equal(1, io.ApplyCalls);
        Assert.Equal(0, io.RevertCalls);

        RelicEffectScenarioOutcome revert = harness.Execute(RelicEffectScenarioCatalog.Find(Cherub)!, RelicEffectCommandAction.Revert);
        JObject revertRoot = AssertOutcome(revert, Cherub, "revert", "REVERTED_BASELINE_RESTORED", true);
        Assert.Equal("reverted", (string?)revertRoot["phase"]);
        JObject expectedReverted = Obj(revertRoot, "expected");
        JObject revertedEffect = SingleEffect(expectedReverted, "relicEffects");
        Assert.Equal("Framework.Inventory.CherubRelicEffect", (string?)revertedEffect["type"]);
        Assert.Equal(true, (bool?)revertedEffect["enabled"]);
        Assert.Equal(true, (bool?)revertedEffect["requiresNewInstance"]);
        Assert.Equal(new[] { 501 }, Arr(revertedEffect, "baselineInstanceIds").Select(item => (int)item!).ToArray());
        JObject revertedObserved = AssertJson(revertRoot, "reverted");
        Assert.Equal(true, (bool?)Obj(revertedObserved, "trap")["avoidTrapDamage"]);
        JObject recreated = SingleEffect(revertedObserved, "relicEffects");
        Assert.Equal("Framework.Inventory.CherubRelicEffect", (string?)recreated["type"]);
        Assert.Equal(true, (bool?)recreated["enabled"]);
        int recreatedId = (int)recreated["instanceId"]!;
        Assert.NotEqual(501, recreatedId);
        Assert.Equal(501, (int)SingleEffect(Obj(revertRoot, "baseline"), "relicEffects")["instanceId"]!);
        JObject revertVerification = Obj(revertRoot, "verification");
        Assert.Equal(true, (bool?)revertVerification["componentTypesMatch"]);
        Assert.Equal(true, (bool?)revertVerification["recreatedComponentObserved"]);
        Assert.Equal(true, (bool?)revertVerification["unrelatedComponentsUnchanged"]);
        Assert.Equal(true, (bool?)revertVerification["externalItemsHostsUnchanged"]);
        Assert.Equal(1, (int)revertVerification["externalItemsHostsPresent"]!);
        AssertJsonNull(revertVerification["conflictValuePreserved"]);
        Assert.Equal(string.Empty, (string?)revertRoot["operationError"]);
        Assert.Equal(1, io.RevertCalls);
        Assert.False(harness.IsActive);
        Assert.True(world.Trap.AvoidTrapDamage);
        Assert.Equal(recreatedId, Assert.Single(world.RelicEffects).InstanceId);
        Assert.Equal(900, world.OtherComponents[0].InstanceId);
        Assert.True(world.OtherComponents[0].Enabled);
        Assert.Equal(901, world.OtherComponents[1].InstanceId);
        Assert.False(world.OtherComponents[1].Enabled);
        Assert.Equal(new[] { "apply:" + Cherub, "revert:" + Cherub }, io.Trace.ToArray());

        RelicEffectScenarioOutcome restored = harness.Execute(RelicEffectScenarioCatalog.Find(Cherub)!, RelicEffectCommandAction.Observe);
        JObject restoredRoot = AssertOutcome(restored, Cherub, "observe", "REVERTED_BASELINE_RESTORED", true);
        Assert.Equal(recreatedId, (int)SingleEffect(Obj(restoredRoot, "observed"), "relicEffects")["instanceId"]!);
        Assert.Equal(1, io.RevertCalls);
        Assert.Equal(1, io.ApplyCalls);
    }

    [Fact]
    public void DirtyNailMudAddAndRevert_TouchesOnlyEnabledNonExemptAreasAndPreservesOtherStates()
    {
        FakeRelicEffectWorld world = MudWorld();
        FakeRelicEffectIO io = new FakeRelicEffectIO(world);
        RelicEffectScenarioHarness harness = new RelicEffectScenarioHarness(io, Owner);
        RelicEffectScenarioDefinition definition = RelicEffectScenarioCatalog.Find(Mud)!;

        JObject baselineRoot = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Observe), Mud, "observe", "BASELINE_OBSERVED", true);
        JObject baselineRequirements = Obj(Obj(baselineRoot, "expected"), "requirements");
        Assert.Equal(1, (int)baselineRequirements["claimableEnabledMin"]!);
        Assert.Equal(1, (int)baselineRequirements["preDisabledMin"]!);
        Assert.Equal(1, (int)baselineRequirements["exemptEnabledMin"]!);
        Assert.Equal("mud", (string?)baselineRequirements["areaKind"]);
        Assert.Equal(false, (bool?)baselineRequirements["trapRequired"]);
        JObject baselineObserved = AssertJson(baselineRoot, "observed");
        Assert.Empty(Arr(baselineObserved, "relicEffects"));
        AssertTrapAbsent(baselineRoot);
        AssertMudStates(baselineObserved, owned: false, second: false, preDisabled: true, exemptEnabled: false, exemptDisabled: true);

        JObject activeRoot = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Activate), Mud, "activate", "APPLIED_PATCH_OBSERVED", true);
        JObject activeExpected = Obj(activeRoot, "expected");
        Assert.Equal("patch-owned", (string?)AreaIn(activeExpected, 801)["role"]);
        Assert.Equal("patch-owned", (string?)AreaIn(activeExpected, 805)["role"]);
        Assert.Equal("pre-disabled", (string?)AreaIn(activeExpected, 802)["role"]);
        Assert.Equal("exempt-enabled", (string?)AreaIn(activeExpected, 803)["role"]);
        Assert.Equal("exempt-disabled", (string?)AreaIn(activeExpected, 804)["role"]);
        Assert.Equal(true, (bool?)AreaIn(activeExpected, 801)["isDisabled"]);
        Assert.Equal(true, (bool?)AreaIn(activeExpected, 805)["isDisabled"]);
        Assert.Equal(true, (bool?)AreaIn(activeExpected, 802)["isDisabled"]);
        Assert.Equal(false, (bool?)AreaIn(activeExpected, 803)["isDisabled"]);
        Assert.Equal(true, (bool?)AreaIn(activeExpected, 804)["isDisabled"]);
        JObject activeObserved = AssertJson(activeRoot, "observed");
        AssertMudStates(activeObserved, owned: true, second: true, preDisabled: true, exemptEnabled: false, exemptDisabled: true);
        JObject activeEffect = SingleEffect(activeObserved, "relicEffects");
        Assert.Equal("Tools.Items.DirtyNailRelicEffect", (string?)activeEffect["type"]);
        Assert.Equal(true, (bool?)activeEffect["enabled"]);
        Assert.NotEqual(0, (int)activeEffect["instanceId"]!);
        JObject activeVerification = Obj(activeRoot, "verification");
        Assert.Equal("added-then-removed", (string?)activeVerification["componentLifecycle"]);
        Assert.Equal(true, (bool?)activeVerification["componentTypesMatch"]);
        Assert.Equal(true, (bool?)activeVerification["addedComponentObserved"]);
        AssertJsonNull(activeVerification["recreatedComponentObserved"]);
        Assert.Equal(true, (bool?)activeVerification["unrelatedComponentsUnchanged"]);
        Assert.Equal(true, (bool?)activeVerification["externalItemsHostsUnchanged"]);
        Assert.Equal(1, (int)activeVerification["externalItemsHostsPresent"]!);
        Assert.Equal(new[] { "apply:" + Mud }, io.Trace.ToArray());
        Assert.True(world.Areas.Single(area => area.InstanceId == 801).IsDisabled);
        Assert.True(world.Areas.Single(area => area.InstanceId == 805).IsDisabled);
        Assert.True(world.Areas.Single(area => area.InstanceId == 802).IsDisabled);
        Assert.False(world.Areas.Single(area => area.InstanceId == 803).IsDisabled);
        Assert.True(world.Areas.Single(area => area.InstanceId == 804).IsDisabled);

        JObject revertRoot = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Revert), Mud, "revert", "REVERTED_BASELINE_RESTORED", true);
        JObject revertedObserved = AssertJson(revertRoot, "reverted");
        Assert.Empty(Arr(revertedObserved, "relicEffects"));
        AssertMudStates(revertedObserved, owned: false, second: false, preDisabled: true, exemptEnabled: false, exemptDisabled: true);
        JObject revertVerification = Obj(revertRoot, "verification");
        Assert.Equal(true, (bool?)revertVerification["componentTypesMatch"]);
        Assert.Equal(true, (bool?)revertVerification["addedComponentRemoved"]);
        Assert.Equal(true, (bool?)revertVerification["unrelatedComponentsUnchanged"]);
        Assert.Equal(true, (bool?)revertVerification["externalItemsHostsUnchanged"]);
        AssertJsonNull(revertVerification["conflictValuePreserved"]);
        Assert.Equal(new[] { "apply:" + Mud, "revert:" + Mud }, io.Trace.ToArray());
        Assert.Equal(1, io.ApplyCalls);
        Assert.Equal(1, io.RevertCalls);
        Assert.False(harness.IsActive);
        AssertMudWorldStates(world, owned: false, second: false, preDisabled: true, exemptEnabled: false, exemptDisabled: true);
        Assert.Equal(900, world.OtherComponents[0].InstanceId);
        Assert.True(world.OtherComponents[0].Enabled);
    }

    [Fact]
    public void SilverLungPoisonAddAndRevert_LeavesPreDisabledPoisonUntouchedAndRestoresOwnedAreas()
    {
        FakeRelicEffectWorld world = PoisonWorld();
        FakeRelicEffectIO io = new FakeRelicEffectIO(world);
        RelicEffectScenarioHarness harness = new RelicEffectScenarioHarness(io, Owner);
        RelicEffectScenarioDefinition definition = RelicEffectScenarioCatalog.Find(Poison)!;

        JObject baselineRoot = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Observe), Poison, "observe", "BASELINE_OBSERVED", true);
        AssertPoisonStates(AssertJson(baselineRoot, "observed"), owned: false, second: false, preDisabled: true);
        Assert.Equal(0, (int)Obj(Obj(baselineRoot, "expected"), "requirements")["exemptEnabledMin"]!);

        JObject activeRoot = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Activate), Poison, "activate", "APPLIED_PATCH_OBSERVED", true);
        JObject activeExpected = Obj(activeRoot, "expected");
        Assert.Equal("patch-owned", (string?)AreaIn(activeExpected, 811)["role"]);
        Assert.Equal("patch-owned", (string?)AreaIn(activeExpected, 813)["role"]);
        Assert.Equal("pre-disabled", (string?)AreaIn(activeExpected, 812)["role"]);
        JObject activeObserved = AssertJson(activeRoot, "observed");
        AssertPoisonStates(activeObserved, owned: true, second: true, preDisabled: true);
        JObject activeEffect = SingleEffect(activeObserved, "relicEffects");
        Assert.Equal("Tools.Items.SilverLungRelicEffect", (string?)activeEffect["type"]);
        Assert.Equal(true, (bool?)activeEffect["enabled"]);
        Assert.Equal(true, (bool?)Obj(activeRoot, "verification")["addedComponentObserved"]);
        Assert.True(world.Areas.Single(area => area.InstanceId == 811).IsDisabled);
        Assert.True(world.Areas.Single(area => area.InstanceId == 813).IsDisabled);
        Assert.True(world.Areas.Single(area => area.InstanceId == 812).IsDisabled);

        JObject revertRoot = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Revert), Poison, "revert", "REVERTED_BASELINE_RESTORED", true);
        JObject revertedObserved = AssertJson(revertRoot, "reverted");
        Assert.Empty(Arr(revertedObserved, "relicEffects"));
        AssertPoisonStates(revertedObserved, owned: false, second: false, preDisabled: true);
        Assert.Equal(true, (bool?)Obj(revertRoot, "verification")["addedComponentRemoved"]);
        AssertPoisonWorldStates(world, owned: false, second: false, preDisabled: true);
        Assert.Equal(new[] { "apply:" + Poison, "revert:" + Poison }, io.Trace.ToArray());
        Assert.Equal(900, world.OtherComponents[0].InstanceId);
        Assert.True(world.OtherComponents[0].Enabled);
    }

    [Theory]
    [InlineData(DirtyNailComponent, "RE03", "Tools.Items.DirtyNailRelicEffect")]
    [InlineData(SilverLungComponent, "RE07", "Tools.Items.SilverLungRelicEffect")]
    public void ComponentOnlyDeleteAndRevert_RecreatesExactSubclassAndNeverTouchesAreasOrTrap(string scenarioId, string relicId, string effectType)
    {
        FakeRelicEffectWorld world = ComponentWorld(scenarioId);
        FakeRelicEffectIO io = new FakeRelicEffectIO(world);
        RelicEffectScenarioHarness harness = new RelicEffectScenarioHarness(io, Owner);
        RelicEffectScenarioDefinition definition = RelicEffectScenarioCatalog.Find(scenarioId)!;

        JObject baselineRoot = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Observe), scenarioId, "observe", "BASELINE_OBSERVED", true);
        Assert.Equal(relicId, (string?)baselineRoot["relicId"]);
        Assert.Equal(effectType, (string?)baselineRoot["effectType"]);
        JObject baselineEffect = SingleEffect(AssertJson(baselineRoot, "observed"), "relicEffects");
        Assert.Equal(effectType, (string?)baselineEffect["type"]);
        Assert.Equal(true, (bool?)baselineEffect["enabled"]);
        AssertTrapAbsent(baselineRoot);
        AssertEmptyAreas(baselineRoot);

        JObject activeRoot = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Activate), scenarioId, "activate", "APPLIED_PATCH_OBSERVED", true);
        Assert.Empty(Arr(AssertJson(activeRoot, "observed"), "relicEffects"));
        AssertTrapAbsent(activeRoot);
        AssertEmptyAreas(activeRoot);
        Assert.Equal(true, (bool?)Obj(activeRoot, "verification")["unrelatedComponentsUnchanged"]);
        Assert.Equal(1, (int)Obj(activeRoot, "verification")["externalItemsHostsPresent"]!);
        Assert.Equal(true, (bool?)Obj(activeRoot, "verification")["externalItemsHostsUnchanged"]);

        JObject revertRoot = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Revert), scenarioId, "revert", "REVERTED_BASELINE_RESTORED", true);
        JObject recreated = SingleEffect(AssertJson(revertRoot, "reverted"), "relicEffects");
        Assert.Equal(effectType, (string?)recreated["type"]);
        Assert.Equal(true, (bool?)recreated["enabled"]);
        Assert.NotEqual((int)baselineEffect["instanceId"]!, (int)recreated["instanceId"]!);
        JObject verification = Obj(revertRoot, "verification");
        Assert.Equal(true, (bool?)verification["componentTypesMatch"]);
        Assert.Equal(true, (bool?)verification["recreatedComponentObserved"]);
        Assert.Equal(true, (bool?)verification["unrelatedComponentsUnchanged"]);
        Assert.Equal(true, (bool?)verification["externalItemsHostsUnchanged"]);
        Assert.Equal(new[] { "apply:" + scenarioId, "revert:" + scenarioId }, io.Trace.ToArray());
        Assert.Equal(effectType, Assert.Single(world.RelicEffects).Type);
        Assert.Equal(900, world.OtherComponents[0].InstanceId);
        Assert.True(world.OtherComponents[0].Enabled);
        Assert.Empty(world.Areas);
        Assert.Null(world.Trap);
    }

    [Fact]
    public void CherubLaterWriteConflict_IsReadBackAndPreservedOnRevertWithExactExpectedDiagnostic()
    {
        FakeRelicEffectWorld world = CherubWorld();
        FakeRelicEffectIO io = new FakeRelicEffectIO(world);
        RelicEffectScenarioHarness harness = new RelicEffectScenarioHarness(io, Owner);
        RelicEffectScenarioDefinition definition = RelicEffectScenarioCatalog.Find(Cherub)!;
        AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Activate), Cherub, "activate", "APPLIED_PATCH_OBSERVED", true);
        Assert.False(world.Trap!.AvoidTrapDamage);

        RelicEffectScenarioOutcome conflict = harness.Execute(definition, RelicEffectCommandAction.Conflict);
        JObject conflictRoot = AssertOutcome(conflict, Cherub, "conflict", "CONFLICT_LATER_WRITE_OBSERVED", true);
        Assert.Equal("active", (string?)conflictRoot["phase"]);
        JObject recorded = Obj(conflictRoot, "conflictWrite");
        Assert.Equal(Cherub, (string?)recorded["scenario"]);
        Assert.Equal(RelicEffectScenarioCatalog.ConflictWriter, (string?)recorded["writer"]);
        Assert.Equal("scenario-raw-write", (string?)recorded["injection"]);
        Assert.Equal("trap", (string?)recorded["targetKind"]);
        Assert.Equal("CheckTrap_Abyss (CheckTrap)", (string?)recorded["target"]);
        Assert.Equal(701, (int)recorded["instanceId"]!);
        Assert.Equal("DummyScene", (string?)recorded["scene"]);
        Assert.Equal("Penitent/CheckTrap", (string?)recorded["path"]);
        Assert.Equal("RE05", (string?)recorded["relicId"]);
        Assert.Equal("CherubRelicEffect", (string?)recorded["effectName"]);
        Assert.Equal("AvoidTrapDamage", (string?)recorded["fieldName"]);
        Assert.Equal("CheckTrap.AvoidTrapDamage", (string?)recorded["writeApi"]);
        Assert.Equal(false, (bool?)recorded["patchedValue"]);
        Assert.Equal(true, (bool?)recorded["valueWritten"]);
        Assert.Equal(true, (bool?)recorded["observedAfter"]);
        Assert.Equal(CherubDiagnostic, (string?)recorded["expectedProductionDiagnostic"]);
        Assert.Equal("revert", (string?)recorded["diagnosticExpectedWhen"]);
        Assert.Equal(false, (bool?)recorded["diagnosticObservedByScenario"]);
        Assert.Equal(false, (bool?)recorded["externalWriterAttributionVerified"]);
        Assert.Contains("BepInEx log", (string?)recorded["diagnosticCaptureHint"] ?? string.Empty);
        Assert.Equal(true, (bool?)Obj(conflictRoot, "observed")["trap"]!["avoidTrapDamage"]!);
        Assert.Equal(true, (bool?)Obj(Obj(conflictRoot, "expected"), "trap")["avoidTrapDamage"]);
        JObject conflictVerification = Obj(conflictRoot, "verification");
        Assert.Equal(true, (bool?)conflictVerification["conflictInjected"]);
        Assert.Equal(true, (bool?)conflictVerification["conflictValuePreserved"]);
        Assert.Equal(false, (bool?)conflictVerification["diagnosticObservedByScenario"]);
        Assert.Equal(CherubDiagnostic, (string?)conflictVerification["expectedProductionDiagnostic"]);
        Assert.Equal(true, (bool?)Obj(conflictRoot, "session")["conflictInjected"]);
        Assert.Equal(new[] { "apply:" + Cherub, "write-trap:True" }, io.Trace.ToArray());
        Assert.True(world.Trap.AvoidTrapDamage);

        JObject activeObserved = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Observe), Cherub, "observe", "ACTIVE_CONFLICT_LATER_VALUE_OBSERVED", true);
        Assert.Equal(CherubDiagnostic, (string?)Obj(activeObserved, "conflictWrite")["expectedProductionDiagnostic"]);
        Assert.Equal(true, (bool?)Obj(activeObserved, "observed")["trap"]!["avoidTrapDamage"]!);
        Assert.Equal(1, io.TrapWriteCalls);

        RelicEffectScenarioOutcome revert = harness.Execute(definition, RelicEffectCommandAction.Revert);
        JObject revertRoot = AssertOutcome(revert, Cherub, "revert", "REVERTED_CONFLICT_VALUE_PRESERVED", true);
        Assert.Equal(true, (bool?)Obj(AssertJson(revertRoot, "reverted"), "trap")["avoidTrapDamage"]);
        JObject revertVerification = Obj(revertRoot, "verification");
        Assert.Equal(true, (bool?)revertVerification["conflictInjected"]);
        Assert.Equal(true, (bool?)revertVerification["conflictValuePreserved"]);
        Assert.Equal(CherubDiagnostic, (string?)revertVerification["expectedProductionDiagnostic"]);
        Assert.Equal(false, (bool?)revertVerification["diagnosticObservedByScenario"]);
        Assert.Equal(true, (bool?)revertVerification["componentTypesMatch"]);
        Assert.Equal(true, (bool?)revertVerification["recreatedComponentObserved"]);
        Assert.Equal(CherubDiagnostic, (string?)Obj(revertRoot, "conflictWrite")["expectedProductionDiagnostic"]);
        Assert.True(world.Trap.AvoidTrapDamage);
        Assert.Equal("Framework.Inventory.CherubRelicEffect", Assert.Single(world.RelicEffects).Type);
        Assert.Equal(1, io.RevertCalls);
        Assert.Equal(1, io.TrapWriteCalls);

        JObject rejected = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Conflict), Cherub, "conflict", "CONFLICT_REFUSED_NOT_ACTIVE", false);
        Assert.Equal(CherubDiagnostic, (string?)Obj(rejected, "conflictWrite")["expectedProductionDiagnostic"]);
        Assert.Equal(1, io.TrapWriteCalls);
        Assert.Equal(new[] { "apply:" + Cherub, "write-trap:True", "revert:" + Cherub }, io.Trace.ToArray());
    }

    [Theory]
    [InlineData(Mud, "DirtyNailRelicEffect", "mud", "MudArea_Owned (MudAreaEffect)", "MudAreaEffect.EnableEffect(true) raw external-style call writes IsDisabled=false")]
    [InlineData(Poison, "SilverLungRelicEffect", "poison", "PoisonArea_Owned (PoisonAreaEffect)", "PoisonAreaEffect.EnableEffect(true) raw external-style call writes IsDisabled=false")]
    public void AreaLaterWriteConflict_IsPreservedOnRevertAndLeavesOtherAreasAtTheirExpectedValues(
        string scenarioId, string effectName, string areaLabel, string targetName, string writeApi)
    {
        FakeRelicEffectWorld world = scenarioId == Mud ? MudWorld() : PoisonWorld();
        FakeRelicEffectIO io = new FakeRelicEffectIO(world);
        RelicEffectScenarioHarness harness = new RelicEffectScenarioHarness(io, Owner);
        RelicEffectScenarioDefinition definition = RelicEffectScenarioCatalog.Find(scenarioId)!;
        AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Activate), scenarioId, "activate", "APPLIED_PATCH_OBSERVED", true);
        int targetId = scenarioId == Mud ? 801 : 811;
        Assert.True(world.Areas.Single(area => area.InstanceId == targetId).IsDisabled);

        JObject conflictRoot = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Conflict), scenarioId, "conflict", "CONFLICT_LATER_WRITE_OBSERVED", true);
        string expectedDiagnostic = "Conflict while stopping the Relic area consequence on Relic `RE01`: " + effectName
            + " changed " + areaLabel + " area `" + targetName + "` IsDisabled from `True` to `False` after this patch's write; the later value is preserved instead of being overwritten.";
        JObject recorded = Obj(conflictRoot, "conflictWrite");
        Assert.Equal(RelicEffectScenarioCatalog.ConflictWriter, (string?)recorded["writer"]);
        Assert.Equal("scenario-raw-write", (string?)recorded["injection"]);
        Assert.Equal("area", (string?)recorded["targetKind"]);
        Assert.Equal(targetName, (string?)recorded["target"]);
        Assert.Equal(targetId, (int)recorded["instanceId"]!);
        Assert.Equal("DummyScene", (string?)recorded["scene"]);
        Assert.Equal("Level/" + areaLabel + "/Owned", (string?)recorded["path"]);
        Assert.Equal("RE01", (string?)recorded["relicId"]);
        Assert.Equal(effectName, (string?)recorded["effectName"]);
        Assert.Equal(areaLabel, (string?)recorded["areaLabel"]);
        Assert.Equal("IsDisabled", (string?)recorded["fieldName"]);
        Assert.Equal(writeApi, (string?)recorded["writeApi"]);
        Assert.Equal(true, (bool?)recorded["patchedValue"]);
        Assert.Equal(false, (bool?)recorded["valueWritten"]);
        Assert.Equal(false, (bool?)recorded["observedAfter"]);
        Assert.Equal(expectedDiagnostic, (string?)recorded["expectedProductionDiagnostic"]);
        Assert.Equal("revert", (string?)recorded["diagnosticExpectedWhen"]);
        Assert.Equal(false, (bool?)recorded["diagnosticObservedByScenario"]);
        Assert.Equal(false, (bool?)recorded["externalWriterAttributionVerified"]);
        Assert.Equal(expectedDiagnostic, (string?)Obj(conflictRoot, "verification")["expectedProductionDiagnostic"]);
        Assert.Equal(true, (bool?)Obj(conflictRoot, "verification")["conflictValuePreserved"]);
        Assert.Equal(false, (bool?)Obj(conflictRoot, "verification")["diagnosticObservedByScenario"]);
        Assert.False(world.Areas.Single(area => area.InstanceId == targetId).IsDisabled);
        Assert.Equal(new[] { "apply:" + scenarioId, "write-area:" + scenarioId + ":" + targetId + ":False" }, io.Trace.ToArray());

        JObject revertRoot = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Revert), scenarioId, "revert", "REVERTED_CONFLICT_VALUE_PRESERVED", true);
        JObject revertedObserved = AssertJson(revertRoot, "reverted");
        Assert.Empty(Arr(revertedObserved, "relicEffects"));
        Assert.Equal(false, (bool?)AreaIn(revertedObserved, targetId)["isDisabled"]);
        if (scenarioId == Mud)
        {
            AssertMudStates(revertedObserved, owned: false, second: false, preDisabled: true, exemptEnabled: false, exemptDisabled: true);
            AssertMudWorldStates(world, owned: false, second: false, preDisabled: true, exemptEnabled: false, exemptDisabled: true);
        }
        else
        {
            AssertPoisonStates(revertedObserved, owned: false, second: false, preDisabled: true);
            AssertPoisonWorldStates(world, owned: false, second: false, preDisabled: true);
        }
        JObject revertVerification = Obj(revertRoot, "verification");
        Assert.Equal(true, (bool?)revertVerification["conflictInjected"]);
        Assert.Equal(true, (bool?)revertVerification["conflictValuePreserved"]);
        Assert.Equal(expectedDiagnostic, (string?)revertVerification["expectedProductionDiagnostic"]);
        Assert.Equal(false, (bool?)revertVerification["diagnosticObservedByScenario"]);
        Assert.Equal(true, (bool?)revertVerification["addedComponentRemoved"]);
        Assert.Equal(expectedDiagnostic, (string?)Obj(revertRoot, "conflictWrite")["expectedProductionDiagnostic"]);
        Assert.Equal(1, io.RevertCalls);
        Assert.Equal(1, io.AreaWriteCalls);
        Assert.Equal(new[] { "apply:" + scenarioId, "write-area:" + scenarioId + ":" + targetId + ":False", "revert:" + scenarioId }, io.Trace.ToArray());
    }

    [Theory]
    [InlineData(Cherub)]
    [InlineData(Mud)]
    [InlineData(Poison)]
    public void ObservedDriftDuringActiveRead_IsRecordedWithoutInjectingAWriteAndPreservedOnRevert(string scenarioId)
    {
        FakeRelicEffectWorld world = scenarioId == Cherub ? CherubWorld() : scenarioId == Mud ? MudWorld() : PoisonWorld();
        FakeRelicEffectIO io = new FakeRelicEffectIO(world);
        RelicEffectScenarioHarness harness = new RelicEffectScenarioHarness(io, Owner);
        RelicEffectScenarioDefinition definition = RelicEffectScenarioCatalog.Find(scenarioId)!;
        AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Activate), scenarioId, "activate", "APPLIED_PATCH_OBSERVED", true);

        if (scenarioId == Cherub) world.Trap!.AvoidTrapDamage = true;
        else world.Areas.Single(area => area.InstanceId == (scenarioId == Mud ? 801 : 811)).IsDisabled = false;

        JObject driftRoot = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Observe), scenarioId, "observe", "ACTIVE_DRIFT_LATER_VALUE_OBSERVED", true);
        JObject recorded = Obj(driftRoot, "conflictWrite");
        Assert.Equal(RelicEffectScenarioCatalog.DriftWriter, (string?)recorded["writer"]);
        Assert.Equal("observed-drift", (string?)recorded["injection"]);
        Assert.Equal("unrecorded external/player write (observed only)", (string?)recorded["writeApi"]);
        Assert.Equal(false, (bool?)recorded["externalWriterAttributionVerified"]);
        Assert.Equal(false, (bool?)recorded["diagnosticObservedByScenario"]);
        Assert.Equal("revert", (string?)recorded["diagnosticExpectedWhen"]);
        Assert.Contains("Conflict", (string?)recorded["expectedProductionDiagnostic"] ?? string.Empty);
        Assert.Equal(true, (bool?)Obj(driftRoot, "verification")["conflictValuePreserved"]);
        Assert.Equal(false, (bool?)Obj(driftRoot, "verification")["diagnosticObservedByScenario"]);
        Assert.Equal(0, io.TrapWriteCalls);
        Assert.Equal(0, io.AreaWriteCalls);
        Assert.Single(io.Trace);

        JObject revertRoot = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Revert), scenarioId, "revert", "REVERTED_CONFLICT_VALUE_PRESERVED", true);
        Assert.Equal((string?)recorded["expectedProductionDiagnostic"], (string?)Obj(revertRoot, "verification")["expectedProductionDiagnostic"]);
        Assert.Equal(true, (bool?)Obj(revertRoot, "verification")["conflictValuePreserved"]);
        Assert.Equal(0, io.TrapWriteCalls);
        Assert.Equal(0, io.AreaWriteCalls);
        if (scenarioId == Cherub)
        {
            Assert.Equal(true, (bool?)Obj(AssertJson(revertRoot, "reverted"), "trap")["avoidTrapDamage"]);
        }
        else
        {
            int targetId = scenarioId == Mud ? 801 : 811;
            Assert.Equal(false, (bool?)AreaIn(AssertJson(revertRoot, "reverted"), targetId)["isDisabled"]);
        }
    }

    [Fact]
    public void ConflictFailureOrUnobservedWrite_IsNotRecordedAndCanBeRetried()
    {
        FakeRelicEffectWorld world = CherubWorld();
        FakeRelicEffectIO io = new FakeRelicEffectIO(world);
        RelicEffectScenarioHarness harness = new RelicEffectScenarioHarness(io, Owner);
        RelicEffectScenarioDefinition definition = RelicEffectScenarioCatalog.Find(Cherub)!;
        AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Activate), Cherub, "activate", "APPLIED_PATCH_OBSERVED", true);

        io.FailTrapWrite = true;
        JObject failed = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Conflict), Cherub, "conflict", "CONFLICT_WRITE_FAILED", false);
        Assert.Equal("TrapWriteFailed", (string?)failed["operationError"]);
        AssertJsonNull(failed["conflictWrite"]);
        Assert.Equal(false, (bool?)Obj(failed, "session")["conflictInjected"]);
        Assert.Equal(false, (bool?)world.Trap!.AvoidTrapDamage);
        io.FailTrapWrite = false;

        io.SuppressTrapWrite = true;
        JObject notObserved = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Conflict), Cherub, "conflict", "CONFLICT_WRITE_NOT_OBSERVED", false);
        AssertJsonNull(notObserved["conflictWrite"]);
        Assert.Equal(false, (bool?)Obj(notObserved, "session")["conflictInjected"]);
        Assert.Equal(false, (bool?)Obj(notObserved, "verification")["conflictInjected"]);
        io.SuppressTrapWrite = false;

        JObject retried = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Conflict), Cherub, "conflict", "CONFLICT_LATER_WRITE_OBSERVED", true);
        Assert.Equal(true, (bool?)Obj(retried, "conflictWrite")["observedAfter"]);
        Assert.Equal(true, (bool?)Obj(retried, "session")["conflictInjected"]);
        Assert.Equal(3, io.TrapWriteCalls);
        Assert.Equal(new[] { "apply:" + Cherub, "write-trap:True", "write-trap:True", "write-trap:True" }, io.Trace.ToArray());
        Assert.True(world.Trap.AvoidTrapDamage);

        JObject already = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Conflict), Cherub, "conflict", "CONFLICT_REFUSED_ALREADY_INJECTED", false);
        Assert.Equal(true, (bool?)Obj(already, "conflictWrite")["observedAfter"]);
        Assert.Equal(3, io.TrapWriteCalls);
    }

    [Fact]
    public void Conflict_RefusesInactiveUnsupportedPendingAndDriftAmbiguousStatesWithoutWrites()
    {
        RelicEffectScenarioDefinition cherub = RelicEffectScenarioCatalog.Find(Cherub)!;
        RelicEffectScenarioDefinition mud = RelicEffectScenarioCatalog.Find(Mud)!;
        RelicEffectScenarioDefinition component = RelicEffectScenarioCatalog.Find(DirtyNailComponent)!;

        FakeRelicEffectWorld inactiveWorld = CherubWorld();
        FakeRelicEffectIO inactiveIo = new FakeRelicEffectIO(inactiveWorld);
        RelicEffectScenarioHarness inactive = new RelicEffectScenarioHarness(inactiveIo, Owner);
        JObject notActive = AssertOutcome(inactive.Execute(cherub, RelicEffectCommandAction.Conflict), Cherub, "conflict", "CONFLICT_REFUSED_NOT_ACTIVE", false);
        Assert.Contains("no write was made", (string?)notActive["note"] ?? string.Empty);
        Assert.Empty(inactiveIo.Trace);
        Assert.True(inactiveWorld.Trap!.AvoidTrapDamage);

        FakeRelicEffectWorld componentWorld = ComponentWorld(DirtyNailComponent);
        FakeRelicEffectIO componentIo = new FakeRelicEffectIO(componentWorld);
        RelicEffectScenarioHarness componentHarness = new RelicEffectScenarioHarness(componentIo, Owner);
        AssertOutcome(componentHarness.Execute(component, RelicEffectCommandAction.Activate), DirtyNailComponent, "activate", "APPLIED_PATCH_OBSERVED", true);
        AssertOutcome(componentHarness.Execute(component, RelicEffectCommandAction.Conflict), DirtyNailComponent, "conflict", "CONFLICT_REFUSED_UNSUPPORTED_SCENARIO", false);
        Assert.Equal(new[] { "apply:" + DirtyNailComponent }, componentIo.Trace.ToArray());

        FakeRelicEffectWorld pendingWorld = CherubWorld();
        FakeRelicEffectIO pendingIo = new FakeRelicEffectIO(pendingWorld) { DeferDestroyedRemoval = true };
        RelicEffectScenarioHarness pending = new RelicEffectScenarioHarness(pendingIo, Owner);
        AssertOutcome(pending.Execute(cherub, RelicEffectCommandAction.Activate), Cherub, "activate", "APPLIED_OBSERVATION_PENDING_NEXT_FRAME", false);
        JObject pendingRefused = AssertOutcome(pending.Execute(cherub, RelicEffectCommandAction.Conflict), Cherub, "conflict", "CONFLICT_REFUSED_PATCH_OBSERVATION_PENDING", false);
        AssertJsonNull(pendingRefused["conflictWrite"]);
        Assert.Equal(0, pendingIo.TrapWriteCalls);
        pendingWorld.AdvanceFrame();
        AssertOutcome(pending.Execute(cherub, RelicEffectCommandAction.Observe), Cherub, "observe", "ACTIVE_PATCH_OBSERVED", true);
        AssertOutcome(pending.Execute(cherub, RelicEffectCommandAction.Conflict), Cherub, "conflict", "CONFLICT_LATER_WRITE_OBSERVED", true);
        Assert.Equal(1, pendingIo.TrapWriteCalls);

        FakeRelicEffectWorld driftWorld = CherubWorld();
        FakeRelicEffectIO driftIo = new FakeRelicEffectIO(driftWorld);
        RelicEffectScenarioHarness drift = new RelicEffectScenarioHarness(driftIo, Owner);
        AssertOutcome(drift.Execute(cherub, RelicEffectCommandAction.Activate), Cherub, "activate", "APPLIED_PATCH_OBSERVED", true);
        driftWorld.Trap!.AvoidTrapDamage = true;
        JObject ambiguous = AssertOutcome(drift.Execute(cherub, RelicEffectCommandAction.Conflict), Cherub, "conflict", "CONFLICT_REFUSED_ACTIVE_STATE_MISMATCH", false);
        AssertJsonNull(ambiguous["conflictWrite"]);
        Assert.Equal(0, driftIo.TrapWriteCalls);
        AssertOutcome(drift.Execute(cherub, RelicEffectCommandAction.Observe), Cherub, "observe", "ACTIVE_DRIFT_LATER_VALUE_OBSERVED", true);
        Assert.Equal(new[] { "apply:" + Cherub }, driftIo.Trace.ToArray());

        FakeRelicEffectWorld areaWorld = MudWorld();
        FakeRelicEffectIO areaIo = new FakeRelicEffectIO(areaWorld);
        RelicEffectScenarioHarness area = new RelicEffectScenarioHarness(areaIo, Owner);
        AssertOutcome(area.Execute(mud, RelicEffectCommandAction.Activate), Mud, "activate", "APPLIED_PATCH_OBSERVED", true);
        areaIo.FailAreaWrite = true;
        JObject areaFailed = AssertOutcome(area.Execute(mud, RelicEffectCommandAction.Conflict), Mud, "conflict", "CONFLICT_WRITE_FAILED", false);
        Assert.Equal("AreaWriteFailed", (string?)areaFailed["operationError"]);
        AssertJsonNull(areaFailed["conflictWrite"]);
        areaIo.FailAreaWrite = false;
        areaIo.SuppressAreaWrite = true;
        AssertOutcome(area.Execute(mud, RelicEffectCommandAction.Conflict), Mud, "conflict", "CONFLICT_WRITE_NOT_OBSERVED", false);
        areaIo.SuppressAreaWrite = false;
        AssertOutcome(area.Execute(mud, RelicEffectCommandAction.Conflict), Mud, "conflict", "CONFLICT_LATER_WRITE_OBSERVED", true);
        Assert.Equal(3, areaIo.AreaWriteCalls);
        Assert.True(areaWorld.Areas.Single(item => item.InstanceId == 805).IsDisabled);
        Assert.True(areaWorld.Areas.Single(item => item.InstanceId == 802).IsDisabled);
        Assert.False(areaWorld.Areas.Single(item => item.InstanceId == 803).IsDisabled);
    }

    [Fact]
    public void PendingDestroyedComponent_IsObservedOnNextFrameAfterActivateAndAfterAddRevert()
    {
        RelicEffectScenarioDefinition cherub = RelicEffectScenarioCatalog.Find(Cherub)!;
        FakeRelicEffectWorld deleteWorld = CherubWorld();
        FakeRelicEffectIO deleteIo = new FakeRelicEffectIO(deleteWorld) { DeferDestroyedRemoval = true };
        RelicEffectScenarioHarness deleteHarness = new RelicEffectScenarioHarness(deleteIo, Owner);
        JObject pending = AssertOutcome(deleteHarness.Execute(cherub, RelicEffectCommandAction.Activate), Cherub, "activate", "APPLIED_OBSERVATION_PENDING_NEXT_FRAME", false);
        Assert.Equal(false, (bool?)Obj(AssertJson(pending, "observed"), "trap")["avoidTrapDamage"]);
        Assert.Equal(501, (int)SingleEffect(AssertJson(pending, "observed"), "relicEffects")["instanceId"]!);
        Assert.True(deleteHarness.IsActive);
        JObject mismatchBeforeFrame = AssertOutcome(deleteHarness.Execute(cherub, RelicEffectCommandAction.Observe), Cherub, "observe", "ACTIVE_PATCH_MISMATCH", false);
        Assert.Equal(false, (bool?)Obj(mismatchBeforeFrame, "verification")["componentTypesMatch"]);
        deleteWorld.AdvanceFrame();
        JObject confirmed = AssertOutcome(deleteHarness.Execute(cherub, RelicEffectCommandAction.Observe), Cherub, "observe", "ACTIVE_PATCH_OBSERVED", true);
        Assert.Empty(Arr(AssertJson(confirmed, "observed"), "relicEffects"));
        Assert.Equal(true, (bool?)Obj(confirmed, "verification")["componentTypesMatch"]);
        AssertOutcome(deleteHarness.Execute(cherub, RelicEffectCommandAction.Revert), Cherub, "revert", "REVERTED_BASELINE_RESTORED", true);
        Assert.Equal(new[] { "apply:" + Cherub, "revert:" + Cherub }, deleteIo.Trace.ToArray());

        RelicEffectScenarioDefinition mud = RelicEffectScenarioCatalog.Find(Mud)!;
        FakeRelicEffectWorld addWorld = MudWorld();
        FakeRelicEffectIO addIo = new FakeRelicEffectIO(addWorld) { DeferDestroyedRemoval = true };
        RelicEffectScenarioHarness addHarness = new RelicEffectScenarioHarness(addIo, Owner);
        JObject added = AssertOutcome(addHarness.Execute(mud, RelicEffectCommandAction.Activate), Mud, "activate", "APPLIED_PATCH_OBSERVED", true);
        int addedId = (int)SingleEffect(AssertJson(added, "observed"), "relicEffects")["instanceId"]!;
        JObject pendingRevert = AssertOutcome(addHarness.Execute(mud, RelicEffectCommandAction.Revert), Mud, "revert", "REVERTED_OBSERVATION_PENDING_NEXT_FRAME", false);
        Assert.False(addHarness.IsActive);
        Assert.Equal(addedId, (int)SingleEffect(AssertJson(pendingRevert, "reverted"), "relicEffects")["instanceId"]!);
        AssertMudWorldStates(addWorld, owned: false, second: false, preDisabled: true, exemptEnabled: false, exemptDisabled: true);
        Assert.Equal(false, (bool?)Obj(pendingRevert, "verification")["addedComponentRemoved"]);
        JObject preFrame = AssertOutcome(addHarness.Execute(mud, RelicEffectCommandAction.Observe), Mud, "observe", "RESTORATION_MISMATCH", false);
        Assert.Equal(false, (bool?)Obj(preFrame, "verification")["addedComponentRemoved"]);
        addWorld.AdvanceFrame();
        JObject restored = AssertOutcome(addHarness.Execute(mud, RelicEffectCommandAction.Observe), Mud, "observe", "REVERTED_BASELINE_RESTORED", true);
        Assert.Empty(Arr(AssertJson(restored, "observed"), "relicEffects"));
        Assert.Equal(true, (bool?)Obj(restored, "verification")["addedComponentRemoved"]);
        Assert.Equal(1, addIo.RevertCalls);
        Assert.Equal(new[] { "apply:" + Mud, "revert:" + Mud }, addIo.Trace.ToArray());
    }

    [Fact]
    public void ApplyCallFailures_AreReportedHonestlyAndDoNotCountAsObservedSuccess()
    {
        RelicEffectScenarioDefinition cherub = RelicEffectScenarioCatalog.Find(Cherub)!;

        FakeRelicEffectWorld failedWorld = CherubWorld();
        FakeRelicEffectIO failedIo = new FakeRelicEffectIO(failedWorld) { FailApply = true };
        RelicEffectScenarioHarness failed = new RelicEffectScenarioHarness(failedIo, Owner);
        JObject failedRoot = AssertOutcome(failed.Execute(cherub, RelicEffectCommandAction.Activate), Cherub, "activate", "APPLY_CALL_FAILED", false);
        Assert.Equal("ApplyFailed", (string?)failedRoot["operationError"]);
        Assert.Equal(true, (bool?)Obj(AssertJson(failedRoot, "observed"), "trap")["avoidTrapDamage"]);
        Assert.True(failed.IsActive);
        Assert.Equal(new[] { "apply:" + Cherub }, failedIo.Trace.ToArray());
        AssertOutcome(failed.Execute(cherub, RelicEffectCommandAction.Activate), Cherub, "activate", "ALREADY_ACTIVE_STATE_MISMATCH", false);
        Assert.Equal(1, failedIo.ApplyCalls);

        FakeRelicEffectWorld partialWorld = CherubWorld();
        FakeRelicEffectIO partialIo = new FakeRelicEffectIO(partialWorld) { ApplyChangesButReportsFailure = true };
        RelicEffectScenarioHarness partial = new RelicEffectScenarioHarness(partialIo, Owner);
        JObject partialRoot = AssertOutcome(partial.Execute(cherub, RelicEffectCommandAction.Activate), Cherub, "activate", "APPLY_CALL_FAILED_PATCH_OBSERVED", true);
        Assert.Equal("ApplyReportedFailure", (string?)partialRoot["operationError"]);
        Assert.Equal(false, (bool?)Obj(AssertJson(partialRoot, "observed"), "trap")["avoidTrapDamage"]);
        Assert.Empty(Arr(AssertJson(partialRoot, "observed"), "relicEffects"));
        Assert.True(partial.IsActive);
        AssertOutcome(partial.Execute(cherub, RelicEffectCommandAction.Revert), Cherub, "revert", "REVERTED_BASELINE_RESTORED", true);

        FakeRelicEffectWorld silentWorld = CherubWorld();
        FakeRelicEffectIO silentIo = new FakeRelicEffectIO(silentWorld) { SuppressApply = true };
        RelicEffectScenarioHarness silent = new RelicEffectScenarioHarness(silentIo, Owner);
        JObject silentRoot = AssertOutcome(silent.Execute(cherub, RelicEffectCommandAction.Activate), Cherub, "activate", "APPLIED_PATCH_MISMATCH", false);
        Assert.Equal(true, (bool?)Obj(AssertJson(silentRoot, "observed"), "trap")["avoidTrapDamage"]);
        Assert.Equal(501, (int)SingleEffect(AssertJson(silentRoot, "observed"), "relicEffects")["instanceId"]!);
        AssertJsonNull(Obj(silentRoot, "verification")["recreatedComponentObserved"]);
    }

    [Fact]
    public void RevertAndResetCallFailures_KeepTheHarnessActiveForRetryThenClearOnSuccess()
    {
        RelicEffectScenarioDefinition cherub = RelicEffectScenarioCatalog.Find(Cherub)!;
        FakeRelicEffectWorld world = CherubWorld();
        FakeRelicEffectIO io = new FakeRelicEffectIO(world) { FailRevert = true };
        RelicEffectScenarioHarness harness = new RelicEffectScenarioHarness(io, Owner);
        AssertOutcome(harness.Execute(cherub, RelicEffectCommandAction.Activate), Cherub, "activate", "APPLIED_PATCH_OBSERVED", true);
        JObject failedRevert = AssertOutcome(harness.Execute(cherub, RelicEffectCommandAction.Revert), Cherub, "revert", "REVERT_CALL_FAILED", false);
        Assert.Equal("RevertFailed", (string?)failedRevert["operationError"]);
        Assert.True(harness.IsActive);
        Assert.Equal(Cherub, harness.ActiveScenarioId);
        Assert.Equal(false, (bool?)Obj(AssertJson(failedRevert, "observed"), "trap")["avoidTrapDamage"]);
        Assert.Equal(new[] { "apply:" + Cherub, "revert:" + Cherub }, io.Trace.ToArray());

        JObject failedReset = AssertOutcome(harness.Execute(cherub, RelicEffectCommandAction.Reset), Cherub, "reset", "RESET_REVERT_CALL_FAILED", false);
        Assert.Equal("RevertFailed", (string?)failedReset["operationError"]);
        Assert.True(harness.IsActive);
        Assert.Equal(Cherub, (string?)Obj(failedReset, "session")["historyScenario"]);
        Assert.Equal(2, io.RevertCalls);
        io.FailRevert = false;
        JObject reset = AssertOutcome(harness.Execute(cherub, RelicEffectCommandAction.Reset), Cherub, "reset", "RESET_REVERTED_BASELINE_RESTORED", true);
        Assert.False(harness.IsActive);
        Assert.Equal(string.Empty, harness.ActiveScenarioId);
        Assert.Equal(string.Empty, (string?)Obj(reset, "session")["historyScenario"]);
        Assert.Equal(3, io.RevertCalls);
        Assert.True(world.Trap!.AvoidTrapDamage);
        Assert.Equal("Framework.Inventory.CherubRelicEffect", Assert.Single(world.RelicEffects).Type);
        Assert.NotEqual(501, Assert.Single(world.RelicEffects).InstanceId);
        Assert.Equal(new[] { "apply:" + Cherub, "revert:" + Cherub, "revert:" + Cherub, "revert:" + Cherub }, io.Trace.ToArray());

        JObject afterReset = AssertOutcome(harness.Execute(cherub, RelicEffectCommandAction.Status), Cherub, "status", "INACTIVE_BASELINE_OBSERVED", true);
        Assert.Equal("baseline", (string?)afterReset["phase"]);
        Assert.Equal(string.Empty, (string?)Obj(afterReset, "session")["historyScenario"]);
        Assert.Equal(string.Empty, (string?)Obj(afterReset, "session")["activeScenario"]);

        FakeRelicEffectWorld observedWorld = CherubWorld();
        FakeRelicEffectIO observedIo = new FakeRelicEffectIO(observedWorld) { RevertChangesButReportsFailure = true };
        RelicEffectScenarioHarness observed = new RelicEffectScenarioHarness(observedIo, Owner);
        AssertOutcome(observed.Execute(cherub, RelicEffectCommandAction.Activate), Cherub, "activate", "APPLIED_PATCH_OBSERVED", true);
        JObject observedFailure = AssertOutcome(observed.Execute(cherub, RelicEffectCommandAction.Revert), Cherub, "revert", "REVERT_CALL_FAILED_BASELINE_OBSERVED", true);
        Assert.Equal("RevertReportedFailure", (string?)observedFailure["operationError"]);
        Assert.True(observed.IsActive);
        Assert.True(observedWorld.Trap!.AvoidTrapDamage);
    }

    [Fact]
    public void RevertOrResetWithoutActive_IsReadOnlyAndDoesNotCallTheDtoAgain()
    {
        RelicEffectScenarioDefinition cherub = RelicEffectScenarioCatalog.Find(Cherub)!;
        FakeRelicEffectWorld world = CherubWorld();
        FakeRelicEffectIO io = new FakeRelicEffectIO(world);
        RelicEffectScenarioHarness harness = new RelicEffectScenarioHarness(io, Owner);

        JObject freshRevert = AssertOutcome(harness.Execute(cherub, RelicEffectCommandAction.Revert), Cherub, "revert", "ALREADY_BASELINE", true);
        Assert.Equal(0, io.RevertCalls);
        Assert.Equal("baseline", (string?)freshRevert["phase"]);
        AssertOutcome(harness.Execute(cherub, RelicEffectCommandAction.Reset), Cherub, "reset", "RESET_ALREADY_BASELINE", true);
        Assert.Equal(0, io.RevertCalls);

        AssertOutcome(harness.Execute(cherub, RelicEffectCommandAction.Activate), Cherub, "activate", "APPLIED_PATCH_OBSERVED", true);
        AssertOutcome(harness.Execute(cherub, RelicEffectCommandAction.Revert), Cherub, "revert", "REVERTED_BASELINE_RESTORED", true);
        Assert.Equal(1, io.RevertCalls);
        JObject secondRevert = AssertOutcome(harness.Execute(cherub, RelicEffectCommandAction.Revert), Cherub, "revert", "ALREADY_REVERTED_BASELINE_RESTORED", true);
        Assert.Equal(1, io.RevertCalls);
        Assert.NotNull(Obj(secondRevert, "reverted"));
        Assert.Equal("reverted", (string?)secondRevert["phase"]);

        JObject reset = AssertOutcome(harness.Execute(cherub, RelicEffectCommandAction.Reset), Cherub, "reset", "RESET_ALREADY_RESTORED_BASELINE", true);
        Assert.Equal(1, io.RevertCalls);
        Assert.Equal(string.Empty, (string?)Obj(reset, "session")["historyScenario"]);

        world.Trap!.AvoidTrapDamage = false;
        JObject mismatched = AssertOutcome(harness.Execute(cherub, RelicEffectCommandAction.Revert), Cherub, "revert", "INACTIVE_BASELINE_MISMATCH", false);
        Assert.Equal(false, (bool?)Obj(AssertJson(mismatched, "observed"), "trap")["avoidTrapDamage"]);
        Assert.Equal(1, io.RevertCalls);
        AssertOutcome(harness.Execute(cherub, RelicEffectCommandAction.Reset), Cherub, "reset", "RESET_INACTIVE_BASELINE_MISMATCH", false);
        Assert.Equal(1, io.RevertCalls);
    }

    [Fact]
    public void Activate_RefusesEveryBaselineGateWithoutAnyWrite()
    {
        List<(string Name, string Expected, Action<FakeRelicEffectWorld, FakeRelicEffectIO> Arrange, string Scenario)> cases =
            new List<(string, string, Action<FakeRelicEffectWorld, FakeRelicEffectIO>, string)>
            {
                ("inventory-unavailable", "ACTIVATE_REFUSED_INVENTORY_UNAVAILABLE", (w, i) => w.InventoryReady = false, Cherub),
                ("observation-error", "ACTIVATE_REFUSED_OBSERVATION_ERROR", (w, i) => w.Error = "ReadFailed", Cherub),
                ("not-owned", "ACTIVATE_REFUSED_NOT_OWNED", (w, i) => w.Owned = false, Cherub),
                ("not-equipped", "ACTIVATE_REFUSED_NOT_EQUIPPED", (w, i) => w.Equipped = false, Cherub),
                ("relic-unreadable", "ACTIVATE_REFUSED_RELIC_UNREADABLE", (w, i) => w.RelicRead = false, Cherub),
                ("relic-target-missing", "ACTIVATE_REFUSED_IDENTITY_MISSING", (w, i) => w.RelicTarget = string.Empty, Cherub),
                ("scene-missing", "ACTIVATE_REFUSED_IDENTITY_MISSING", (w, i) => w.Scene = string.Empty, Cherub),
                ("cherub-component-missing", "ACTIVATE_REFUSED_RELIC_EFFECT_BASELINE_MISMATCH", (w, i) => w.RelicEffects.Clear(), Cherub),
                ("cherub-component-wrong-exact-type", "ACTIVATE_REFUSED_RELIC_EFFECT_BASELINE_MISMATCH", (w, i) => w.RelicEffects[0].Type = RelicEffectScenarioCatalog.DirtyNailTypeName, Cherub),
                ("cherub-component-disabled", "ACTIVATE_REFUSED_RELIC_EFFECT_BASELINE_MISMATCH", (w, i) => w.RelicEffects[0].Enabled = false, Cherub),
                ("cherub-extra-component", "ACTIVATE_REFUSED_RELIC_EFFECT_BASELINE_MISMATCH", (w, i) => w.RelicEffects.Add(new FakeRelicComponent { Type = RelicEffectScenarioCatalog.CherubTypeName, InstanceId = 555, Enabled = true }), Cherub),
                ("add-baseline-already-has-relic-effect", "ACTIVATE_REFUSED_RELIC_EFFECT_BASELINE_MISMATCH", (w, i) => w.RelicEffects.Add(new FakeRelicComponent { Type = RelicEffectScenarioCatalog.DirtyNailTypeName, InstanceId = 556, Enabled = true }), Mud),
                ("trap-observation-missing", "ACTIVATE_REFUSED_TRAP_OBSERVATION_MISSING", (w, i) => w.Trap = null, Cherub),
                ("trap-count-zero", "ACTIVATE_REFUSED_NO_TRAP_TARGET", (w, i) => w.TrapCount = 0, Cherub),
                ("trap-count-two", "ACTIVATE_REFUSED_AMBIGUOUS_TRAP_TARGET", (w, i) => w.TrapCount = 2, Cherub),
                ("trap-unavailable", "ACTIVATE_REFUSED_TRAP_UNREADABLE", (w, i) => w.Trap!.Available = false, Cherub),
                ("trap-value-unreadable", "ACTIVATE_REFUSED_TRAP_UNREADABLE", (w, i) => w.Trap!.AvoidTrapDamage = null, Cherub),
                ("trap-target-missing", "ACTIVATE_REFUSED_TRAP_IDENTITY_MISSING", (w, i) => w.Trap!.Target = string.Empty, Cherub),
                ("trap-scene-missing", "ACTIVATE_REFUSED_TRAP_IDENTITY_MISSING", (w, i) => w.Trap!.Scene = string.Empty, Cherub),
                ("trap-inactive", "ACTIVATE_REFUSED_TRAP_INACTIVE", (w, i) => w.Trap!.ActiveInHierarchy = false, Cherub),
                ("trap-not-protected", "ACTIVATE_REFUSED_TRAP_BASELINE_NOT_PROTECTED", (w, i) => w.Trap!.AvoidTrapDamage = false, Cherub),
                ("area-kind-mismatch", "ACTIVATE_REFUSED_AREA_KIND_MISMATCH", (w, i) => w.Areas[0].Kind = "poison", Mud),
                ("area-inactive", "ACTIVATE_REFUSED_AREA_INACTIVE", (w, i) => w.Areas[0].ActiveInHierarchy = false, Mud),
                ("area-target-missing", "ACTIVATE_REFUSED_AREA_IDENTITY_MISSING", (w, i) => w.Areas[0].Target = string.Empty, Mud),
                ("area-scene-missing", "ACTIVATE_REFUSED_AREA_IDENTITY_MISSING", (w, i) => w.Areas[0].Scene = string.Empty, Mud),
                ("mud-no-claimable-enabled", "ACTIVATE_REFUSED_NO_CLAIMABLE_ENABLED_AREA", (w, i) => { w.Areas.Single(a => a.InstanceId == 801).IsDisabled = true; w.Areas.Single(a => a.InstanceId == 805).IsDisabled = true; }, Mud),
                ("mud-no-pre-disabled", "ACTIVATE_REFUSED_NO_PRE_DISABLED_AREA", (w, i) => w.Areas.Single(a => a.InstanceId == 802).IsDisabled = false, Mud),
                ("mud-no-exempt-enabled", "ACTIVATE_REFUSED_NO_EXEMPT_ENABLED_MUD_AREA", (w, i) => w.Areas.Single(a => a.InstanceId == 803).IsDisabled = true, Mud),
                ("poison-no-pre-disabled", "ACTIVATE_REFUSED_NO_PRE_DISABLED_AREA", (w, i) => w.Areas.Single(a => a.InstanceId == 812).IsDisabled = false, Poison),
                ("poison-no-claimable-enabled", "ACTIVATE_REFUSED_NO_CLAIMABLE_ENABLED_AREA", (w, i) => { w.Areas.Single(a => a.InstanceId == 811).IsDisabled = true; w.Areas.Single(a => a.InstanceId == 813).IsDisabled = true; }, Poison)
            };
        Assert.Equal(30, cases.Count);

        foreach ((string name, string expected, Action<FakeRelicEffectWorld, FakeRelicEffectIO> arrange, string scenarioId) in cases)
        {
            FakeRelicEffectWorld world = scenarioId == Mud ? MudWorld() : scenarioId == Poison ? PoisonWorld() : CherubWorld();
            FakeRelicEffectIO io = new FakeRelicEffectIO(world);
            arrange(world, io);
            RelicEffectScenarioHarness harness = new RelicEffectScenarioHarness(io, Owner);
            RelicEffectScenarioOutcome outcome = harness.Execute(RelicEffectScenarioCatalog.Find(scenarioId)!, RelicEffectCommandAction.Activate);
            JObject root = AssertOutcome(outcome, scenarioId, "activate", expected, false);
            Assert.True(name.Length > 0);
            Assert.Equal(0, io.ApplyCalls);
            Assert.Equal(0, io.RevertCalls);
            Assert.Equal(0, io.SeedCalls);
            Assert.Equal(0, io.TrapWriteCalls);
            Assert.Equal(0, io.AreaWriteCalls);
            Assert.Empty(io.Trace);
            Assert.False(harness.IsActive);
            Assert.Equal(string.Empty, harness.ActiveScenarioId);
            Assert.Contains("refused before any game change", (string?)root["note"] ?? string.Empty);
            Assert.Equal(false, (bool?)root["gameplayEffectVerified"]!);
        }
    }

    [Fact]
    public void ActiveScenarioIsExclusive_OtherScenariosGetReadOnlyRefusalsAndTheActiveScenarioCannotBeAppliedTwice()
    {
        RelicEffectScenarioDefinition cherub = RelicEffectScenarioCatalog.Find(Cherub)!;
        RelicEffectScenarioDefinition mud = RelicEffectScenarioCatalog.Find(Mud)!;
        FakeRelicEffectWorld cherubWorld = CherubWorld();
        FakeRelicEffectIO cherubIo = new FakeRelicEffectIO(cherubWorld);
        RelicEffectScenarioHarness harness = new RelicEffectScenarioHarness(cherubIo, Owner);
        AssertOutcome(harness.Execute(cherub, RelicEffectCommandAction.Activate), Cherub, "activate", "APPLIED_PATCH_OBSERVED", true);
        JObject again = AssertOutcome(harness.Execute(cherub, RelicEffectCommandAction.Activate), Cherub, "activate", "ALREADY_ACTIVE_PATCH_OBSERVED", true);
        Assert.Equal(1, cherubIo.ApplyCalls);
        Assert.Equal(false, (bool?)Obj(AssertJson(again, "observed"), "trap")["avoidTrapDamage"]);

        FakeRelicEffectWorld mudWorld = MudWorld();
        cherubIo.OtherWorld = mudWorld;
        mudWorld.RelicEffects.Add(new FakeRelicComponent { Type = RelicEffectScenarioCatalog.DirtyNailTypeName, InstanceId = 777, Enabled = true });
        string[] actions = { "status", "observe", "activate", "seed", "conflict", "revert", "reset" };
        RelicEffectCommandAction[] expectedActions =
        {
            RelicEffectCommandAction.Status, RelicEffectCommandAction.Observe, RelicEffectCommandAction.Activate,
            RelicEffectCommandAction.Seed, RelicEffectCommandAction.Conflict, RelicEffectCommandAction.Revert,
            RelicEffectCommandAction.Reset
        };
        for (int index = 0; index < actions.Length; index++)
        {
            JObject refused = AssertOutcome(harness.Execute(mud, expectedActions[index]), Mud, actions[index], "OTHER_SCENARIO_ACTIVE", false);
            Assert.Contains(Cherub, (string?)refused["note"] ?? string.Empty);
            Assert.Equal(Mud, (string?)refused["scenario"]);
            Assert.Equal(Cherub, (string?)Obj(refused, "session")["activeScenario"]);
            Assert.Equal(Cherub, (string?)Obj(refused, "session")["activeScenario"]);
            Assert.Equal(1, cherubIo.ApplyCalls);
            Assert.Equal(0, cherubIo.RevertCalls);
            Assert.Equal(0, cherubIo.SeedCalls);
            Assert.Equal(0, cherubIo.TrapWriteCalls);
            Assert.Equal(0, cherubIo.AreaWriteCalls);
        }
        Assert.Equal(777, Assert.Single(mudWorld.RelicEffects).InstanceId);
        Assert.False(mudWorld.Areas.Single(area => area.InstanceId == 801).IsDisabled);
        Assert.Equal(new[] { "apply:" + Cherub }, cherubIo.Trace.ToArray());
        Assert.True(harness.IsActive);
        Assert.Equal(Cherub, harness.ActiveScenarioId);
        AssertOutcome(harness.Execute(cherub, RelicEffectCommandAction.Revert), Cherub, "revert", "REVERTED_BASELINE_RESTORED", true);
        Assert.Equal(new[] { "apply:" + Cherub, "revert:" + Cherub }, cherubIo.Trace.ToArray());
    }

    [Fact]
    public void Seed_PreDisabledPreconditionSuccessPersistsAcrossRevertResetAndCannotRepeat()
    {
        foreach ((string scenarioId, int targetId) in new[] { (Mud, 805), (Poison, 813) })
        {
            FakeRelicEffectWorld world = scenarioId == Mud ? MudWorld() : PoisonWorld();
            FakeRelicEffectIO io = new FakeRelicEffectIO(world);
            RelicEffectScenarioHarness harness = new RelicEffectScenarioHarness(io, Owner);
            RelicEffectScenarioDefinition definition = RelicEffectScenarioCatalog.Find(scenarioId)!;
            string targetName = scenarioId == Mud ? "MudArea_OwnedSecond (MudAreaEffect)" : "PoisonArea_OwnedSecond (PoisonAreaEffect)";
            string api = scenarioId == Mud ? "MudAreaEffect.EnableEffect(false)" : "PoisonAreaEffect.EnableEffect(false)";

            JObject seeded = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Seed), scenarioId, "seed", "SEED_APPLIED_PRECONDITION_OBSERVED", true);
            JObject record = Obj(seeded, "preconditionSeed");
            Assert.Equal(scenarioId, (string?)record["scenario"]);
            Assert.Equal(RelicEffectScenarioCatalog.SeedWriter, (string?)record["writer"]);
            Assert.Equal(targetName, (string?)record["target"]);
            Assert.Equal(targetId, (int)record["instanceId"]!);
            Assert.Equal("DummyScene", (string?)record["scene"]);
            Assert.Equal("Level/" + (scenarioId == Mud ? "mud" : "poison") + "/OwnedSecond", (string?)record["path"]);
            Assert.Equal(scenarioId == Mud ? "mud" : "poison", (string?)record["kind"]);
            Assert.Equal(api, (string?)record["api"]);
            Assert.Equal(false, (bool?)record["priorIsDisabled"]);
            Assert.Equal(true, (bool?)record["isDisabledWritten"]);
            Assert.Equal(true, (bool?)record["observedDisabledAfter"]);
            Assert.Equal(targetName, (string?)record["observedAfterTarget"]);
            Assert.Equal(false, (bool?)record["isExempt"]);
            Assert.Equal(false, (bool?)record["observedAfterIsExempt"]);
            Assert.Equal(true, (bool?)record["persistentAcrossRevertAndReset"]);
            Assert.Equal(false, (bool?)record["isGameplayVerification"]);
            Assert.Equal(true, (bool?)Obj(seeded, "session")["seedInSession"]);
            Assert.True(world.Areas.Single(area => area.InstanceId == targetId).IsDisabled);
            Assert.Equal(new[] { "seed:" + scenarioId + ":" + targetId }, io.Trace.ToArray());

            JObject activeRoot = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Activate), scenarioId, "activate", "APPLIED_PATCH_OBSERVED", true);
            Assert.Equal("pre-disabled", (string?)AreaIn(Obj(activeRoot, "expected"), targetId)["role"]);
            Assert.True(world.Areas.Single(area => area.InstanceId == targetId).IsDisabled);
            int otherOwned = scenarioId == Mud ? 801 : 811;
            Assert.True(world.Areas.Single(area => area.InstanceId == otherOwned).IsDisabled);
            Assert.Equal(targetId, (int)Obj(activeRoot, "preconditionSeed")["instanceId"]!);

            JObject reverted = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Revert), scenarioId, "revert", "REVERTED_BASELINE_RESTORED", true);
            Assert.True(world.Areas.Single(area => area.InstanceId == targetId).IsDisabled);
            Assert.False(world.Areas.Single(area => area.InstanceId == otherOwned).IsDisabled);
            Assert.Equal(targetId, (int)Obj(reverted, "preconditionSeed")["instanceId"]!);

            JObject cleared = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Reset), scenarioId, "reset", "RESET_ALREADY_RESTORED_BASELINE", true);
            Assert.True(world.Areas.Single(area => area.InstanceId == targetId).IsDisabled);
            Assert.Equal(targetId, (int)Obj(cleared, "preconditionSeed")["instanceId"]!);
            Assert.Equal(string.Empty, (string?)Obj(cleared, "session")["historyScenario"]);

            JObject already = AssertOutcome(harness.Execute(definition, RelicEffectCommandAction.Seed), scenarioId, "seed", "SEED_ALREADY_SEEDED", false);
            Assert.Equal(targetId, (int)Obj(already, "preconditionSeed")["instanceId"]!);
            Assert.Equal(1, io.SeedCalls);
            Assert.Equal(new[] { "seed:" + scenarioId + ":" + targetId, "apply:" + scenarioId, "revert:" + scenarioId }, io.Trace.ToArray());
        }
    }

    [Fact]
    public void Seed_RefusesUnsupportedActiveObservationErrorInsufficientAreasAndWriteFailureWithoutRecording()
    {
        RelicEffectScenarioDefinition cherub = RelicEffectScenarioCatalog.Find(Cherub)!;
        RelicEffectScenarioDefinition mud = RelicEffectScenarioCatalog.Find(Mud)!;
        RelicEffectScenarioDefinition component = RelicEffectScenarioCatalog.Find(DirtyNailComponent)!;

        FakeRelicEffectWorld cherubWorld = CherubWorld();
        FakeRelicEffectIO cherubIo = new FakeRelicEffectIO(cherubWorld);
        RelicEffectScenarioHarness cherubHarness = new RelicEffectScenarioHarness(cherubIo, Owner);
        JObject unsupported = AssertOutcome(cherubHarness.Execute(cherub, RelicEffectCommandAction.Seed), Cherub, "seed", "SEED_REFUSED_UNSUPPORTED_SCENARIO", false);
        AssertJsonNull(unsupported["preconditionSeed"]);
        Assert.Empty(cherubIo.Trace);
        Assert.True(cherubWorld.Trap!.AvoidTrapDamage);

        FakeRelicEffectWorld componentWorld = ComponentWorld(DirtyNailComponent);
        FakeRelicEffectIO componentIo = new FakeRelicEffectIO(componentWorld);
        RelicEffectScenarioHarness componentHarness = new RelicEffectScenarioHarness(componentIo, Owner);
        AssertOutcome(componentHarness.Execute(component, RelicEffectCommandAction.Seed), DirtyNailComponent, "seed", "SEED_REFUSED_UNSUPPORTED_SCENARIO", false);
        Assert.Empty(componentIo.Trace);

        FakeRelicEffectWorld activeWorld = MudWorld();
        FakeRelicEffectIO activeIo = new FakeRelicEffectIO(activeWorld);
        RelicEffectScenarioHarness activeHarness = new RelicEffectScenarioHarness(activeIo, Owner);
        AssertOutcome(activeHarness.Execute(mud, RelicEffectCommandAction.Activate), Mud, "activate", "APPLIED_PATCH_OBSERVED", true);
        JObject activeRefused = AssertOutcome(activeHarness.Execute(mud, RelicEffectCommandAction.Seed), Mud, "seed", "SEED_REFUSED_ACTIVE_SCENARIO", false);
        Assert.Equal(0, activeIo.SeedCalls);
        Assert.Equal(new[] { "apply:" + Mud }, activeIo.Trace.ToArray());
        AssertJsonNull(activeRefused["preconditionSeed"]);

        FakeRelicEffectWorld errorWorld = MudWorld();
        errorWorld.Error = "ReadFailed";
        FakeRelicEffectIO errorIo = new FakeRelicEffectIO(errorWorld);
        RelicEffectScenarioHarness errorHarness = new RelicEffectScenarioHarness(errorIo, Owner);
        JObject errorRefused = AssertOutcome(errorHarness.Execute(mud, RelicEffectCommandAction.Seed), Mud, "seed", "SEED_REFUSED_OBSERVATION_ERROR", false);
        AssertJsonNull(errorRefused["preconditionSeed"]);
        Assert.Empty(errorIo.Trace);

        FakeRelicEffectWorld scarceWorld = MudWorld();
        scarceWorld.Areas.Single(area => area.InstanceId == 805).IsDisabled = true;
        FakeRelicEffectIO scarceIo = new FakeRelicEffectIO(scarceWorld);
        RelicEffectScenarioHarness scarceHarness = new RelicEffectScenarioHarness(scarceIo, Owner);
        JObject scarceRefused = AssertOutcome(scarceHarness.Execute(mud, RelicEffectCommandAction.Seed), Mud, "seed", "SEED_REFUSED_INSUFFICIENT_ENABLED_AREAS", false);
        AssertJsonNull(scarceRefused["preconditionSeed"]);
        Assert.Empty(scarceIo.Trace);

        FakeRelicEffectWorld failWorld = MudWorld();
        FakeRelicEffectIO failIo = new FakeRelicEffectIO(failWorld) { FailSeed = true };
        RelicEffectScenarioHarness failHarness = new RelicEffectScenarioHarness(failIo, Owner);
        JObject failed = AssertOutcome(failHarness.Execute(mud, RelicEffectCommandAction.Seed), Mud, "seed", "SEED_WRITE_FAILED", false);
        Assert.Equal("SeedFailed", (string?)failed["operationError"]);
        AssertJsonNull(failed["preconditionSeed"]);
        Assert.False(failWorld.Areas.Single(area => area.InstanceId == 805).IsDisabled);
        failIo.FailSeed = false;
        JObject retried = AssertOutcome(failHarness.Execute(mud, RelicEffectCommandAction.Seed), Mud, "seed", "SEED_APPLIED_PRECONDITION_OBSERVED", true);
        Assert.Equal(805, (int)Obj(retried, "preconditionSeed")["instanceId"]!);
        Assert.Equal(2, failIo.SeedCalls);
        Assert.Equal(new[] { "seed:" + Mud + ":805", "seed:" + Mud + ":805" }, failIo.Trace.ToArray());

        FakeRelicEffectWorld silentWorld = MudWorld();
        FakeRelicEffectIO silentIo = new FakeRelicEffectIO(silentWorld) { SuppressSeedWrite = true };
        RelicEffectScenarioHarness silentHarness = new RelicEffectScenarioHarness(silentIo, Owner);
        JObject silent = AssertOutcome(silentHarness.Execute(mud, RelicEffectCommandAction.Seed), Mud, "seed", "SEED_WRITE_NOT_OBSERVED", false);
        JObject silentRecord = Obj(silent, "preconditionSeed");
        Assert.Equal(805, (int)silentRecord["instanceId"]!);
        Assert.Equal(false, (bool?)silentRecord["observedDisabledAfter"]);
        Assert.False(silentWorld.Areas.Single(area => area.InstanceId == 805).IsDisabled);
        AssertOutcome(silentHarness.Execute(mud, RelicEffectCommandAction.Seed), Mud, "seed", "SEED_ALREADY_SEEDED", false);
        Assert.Equal(1, silentIo.SeedCalls);
    }

    [Fact]
    public void RestorationChecks_RejectWrongTypeOrReusedInstanceIdAndUnrelatedComponentChanges()
    {
        RelicEffectScenarioDefinition cherub = RelicEffectScenarioCatalog.Find(Cherub)!;

        FakeRelicEffectWorld wrongWorld = CherubWorld();
        FakeRelicEffectIO wrongIo = new FakeRelicEffectIO(wrongWorld);
        RelicEffectScenarioHarness wrong = new RelicEffectScenarioHarness(wrongIo, Owner);
        AssertOutcome(wrong.Execute(cherub, RelicEffectCommandAction.Activate), Cherub, "activate", "APPLIED_PATCH_OBSERVED", true);
        wrongWorld.RevertComponentTypeOverride = RelicEffectScenarioCatalog.DirtyNailTypeName;
        JObject wrongRoot = AssertOutcome(wrong.Execute(cherub, RelicEffectCommandAction.Revert), Cherub, "revert", "REVERTED_RESTORATION_MISMATCH", false);
        JObject wrongVerification = Obj(wrongRoot, "verification");
        Assert.Equal(false, (bool?)wrongVerification["componentTypesMatch"]);
        Assert.Equal(false, (bool?)wrongVerification["recreatedComponentObserved"]);
        JArray wrongObserved = Arr(AssertJson(wrongRoot, "observed"), "relicEffects");
        Assert.Single(wrongObserved);
        Assert.Equal(RelicEffectScenarioCatalog.DirtyNailTypeName, (string?)wrongObserved[0]!["type"]);

        FakeRelicEffectWorld reuseWorld = CherubWorld();
        FakeRelicEffectIO reuseIo = new FakeRelicEffectIO(reuseWorld);
        RelicEffectScenarioHarness reuse = new RelicEffectScenarioHarness(reuseIo, Owner);
        AssertOutcome(reuse.Execute(cherub, RelicEffectCommandAction.Activate), Cherub, "activate", "APPLIED_PATCH_OBSERVED", true);
        reuseWorld.RevertReusesComponentId = true;
        JObject reuseRoot = AssertOutcome(reuse.Execute(cherub, RelicEffectCommandAction.Revert), Cherub, "revert", "REVERTED_RESTORATION_MISMATCH", false);
        JObject reuseVerification = Obj(reuseRoot, "verification");
        Assert.Equal(true, (bool?)reuseVerification["componentTypesMatch"]);
        Assert.Equal(false, (bool?)reuseVerification["recreatedComponentObserved"]);
        Assert.Equal(501, (int)SingleEffect(AssertJson(reuseRoot, "reverted"), "relicEffects")["instanceId"]!);

        FakeRelicEffectWorld hostWorld = CherubWorld();
        FakeRelicEffectIO hostIo = new FakeRelicEffectIO(hostWorld);
        RelicEffectScenarioHarness host = new RelicEffectScenarioHarness(hostIo, Owner);
        AssertOutcome(host.Execute(cherub, RelicEffectCommandAction.Activate), Cherub, "activate", "APPLIED_PATCH_OBSERVED", true);
        hostWorld.OtherComponents[0].Enabled = false;
        JObject mismatch = AssertOutcome(host.Execute(cherub, RelicEffectCommandAction.Observe), Cherub, "observe", "ACTIVE_PATCH_MISMATCH", false);
        JObject hostVerification = Obj(mismatch, "verification");
        Assert.Equal(false, (bool?)hostVerification["unrelatedComponentsUnchanged"]);
        Assert.Equal(false, (bool?)hostVerification["externalItemsHostsUnchanged"]);
        Assert.Equal(1, (int)hostVerification["externalItemsHostsPresent"]!);
        JObject changedHost = Arr(AssertJson(mismatch, "observed"), "otherComponents").Children<JObject>().Single(item => (int)item["instanceId"]! == 900);
        Assert.Equal(false, (bool?)changedHost["enabled"]);
        Assert.Equal(true, (bool?)changedHost["itemsHost"]);
        Assert.Equal(new[] { "apply:" + Cherub }, hostIo.Trace.ToArray());
    }

    [Fact]
    public void CommandWiring_ExposesAdditiveReliceffectSubCommandAndRetainsRelicSubCommand()
    {
        Type? command = typeof(Blasphemous.Framework.Stats.TestMod.Probing.EffectProbe).Assembly.GetType("Blasphemous.Framework.Stats.TestMod.Commands.TestModCommand", false);
        Assert.NotNull(command);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        MethodInfo? relicEffect = command!.GetMethod("SubCommand_RelicEffect", flags);
        MethodInfo? relic = command.GetMethod("SubCommand_Relic", flags);
        Assert.NotNull(relicEffect);
        Assert.NotNull(relic);
        Assert.True(relicEffect!.IsPrivate);
        Assert.True(relic!.IsPrivate);
        Assert.Contains(relicEffect.GetParameters(), parameter => parameter.ParameterType == typeof(string[]));
        string? relicEffectName = relicEffect.GetCustomAttributesData()
            .Where(data => data.AttributeType.Name == "ModSubCommandAttribute")
            .Select(data => data.ConstructorArguments.Count > 0 ? data.ConstructorArguments[0].Value as string : null)
            .SingleOrDefault();
        string? relicName = relic.GetCustomAttributesData()
            .Where(data => data.AttributeType.Name == "ModSubCommandAttribute")
            .Select(data => data.ConstructorArguments.Count > 0 ? data.ConstructorArguments[0].Value as string : null)
            .SingleOrDefault();
        Assert.Equal("reliceffect", relicEffectName);
        Assert.Equal("relic", relicName);
        Assert.NotNull(typeof(RelicEffectScenarioHarnessTests).Assembly.GetType("Blasphemous.Framework.Stats.TestMod.RelicVerification.RelicEffectScenarioHarness"));
    }

    private static JObject AssertOutcome(
        RelicEffectScenarioOutcome outcome, string scenarioId, string action, string expectedStatus, bool expectedMatch)
    {
        Assert.Equal(scenarioId, outcome.Scenario);
        Assert.Equal(action, outcome.Action);
        Assert.Equal(expectedStatus, outcome.Status);
        Assert.Equal(expectedMatch, outcome.Match);
        string expectedConsole = "[statstest] reliceffect " + scenarioId + " " + action + ": status=" + expectedStatus
            + " match=" + (expectedMatch ? "true" : "false") + " | test-only not-gameplay-pass | evidence=[StatsRelicEffect] JSON in BepInEx log";
        Assert.Equal(expectedConsole, outcome.ConsoleLine);
        Assert.DoesNotContain("\r", outcome.ConsoleLine);
        Assert.DoesNotContain("\n", outcome.ConsoleLine);
        Assert.True(outcome.ConsoleLine.Length <= 240, "Console line exceeded 240 characters: " + outcome.ConsoleLine.Length);
        Assert.StartsWith(RelicEffectScenarioCatalog.Marker + " ", outcome.EvidenceLine);
        Assert.DoesNotContain("\r", outcome.EvidenceLine);
        Assert.DoesNotContain("\n", outcome.EvidenceLine);
        JObject root = JObject.Parse(outcome.EvidenceLine.Substring(RelicEffectScenarioCatalog.Marker.Length + 1));
        Assert.Equal("stats-relic-effect-scenario/1", (string?)root["schema"]);
        Assert.Equal(Owner, (string?)root["owner"]);
        Assert.Equal(scenarioId, (string?)root["scenario"]);
        Assert.Equal(action, (string?)root["action"]);
        Assert.Equal(expectedStatus, (string?)root["status"]);
        Assert.Equal(RelicEffectScenarioCatalog.Classification, (string?)root["classification"]);
        Assert.Equal(false, (bool?)root["gameplayEffectVerified"]);
        Assert.Equal(RelicEffectScenarioCatalog.ClaimScope, (string?)root["claimScope"]);
        Assert.Equal(true, (bool?)root["playerObservationRequired"]);
        Assert.Equal(expectedMatch, (bool?)root["match"]);
        Assert.Equal(false, (bool?)Obj(root, "verification")["diagnosticObservedByScenario"]);
        Assert.False(string.IsNullOrEmpty((string?)root["note"]));
        Assert.NotNull(root["session"]);
        Assert.NotNull(root["expected"]);
        Assert.NotNull(root["observed"]);
        Assert.NotNull(root["baseline"]);
        return root;
    }

    private static JObject Obj(JObject parent, string name)
    {
        JObject? value = parent[name] as JObject;
        Assert.True(value != null, "Expected JSON object at '" + name + "'.");
        return value!;
    }

    private static JArray Arr(JObject parent, string name)
    {
        JArray? value = parent[name] as JArray;
        Assert.True(value != null, "Expected JSON array at '" + name + "'.");
        return value!;
    }

    private static JObject AssertJson(JObject root, params string[] path)
    {
        JToken? current = root;
        foreach (string part in path)
        {
            JObject? obj = current as JObject;
            Assert.True(obj != null, "Expected JSON object while resolving " + string.Join(".", path));
            current = obj![part];
        }
        JObject? result = current as JObject;
        Assert.True(result != null, "Expected JSON object at " + string.Join(".", path));
        return result!;
    }

    private static JObject SingleEffect(JObject parent, string property)
    {
        JArray array = Arr(parent, property);
        Assert.Single(array);
        return Assert.IsType<JObject>(array[0]);
    }

    private static JObject AreaIn(JObject container, int instanceId)
    {
        JArray areas = Arr(container, "areas");
        JObject? found = areas.Children<JObject>().SingleOrDefault(area => (int)area["instanceId"]! == instanceId);
        Assert.True(found != null, "Area instance " + instanceId + " not found in " + areas.ToString(Newtonsoft.Json.Formatting.None));
        return found!;
    }

    private static void AssertTrapAbsent(JObject root)
    {
        AssertJsonNull(Obj(root, "expected")["trap"]);
        AssertJsonNull(Obj(root, "observed")["trap"]);
        Assert.Equal(false, (bool?)Obj(root, "expected")["areasTracked"]);
    }

    private static void AssertJsonNull(JToken? token)
    {
        Assert.True(token == null || token.Type == JTokenType.Null, "Expected JSON null but got: " + (token == null ? "<missing>" : token.ToString()));
    }

    private static void AssertEmptyAreas(JObject root)
    {
        Assert.Empty(Arr(Obj(root, "expected"), "areas"));
        Assert.Empty(Arr(Obj(root, "observed"), "areas"));
    }

    private static void AssertMudStates(JObject observation, bool owned, bool second, bool preDisabled, bool exemptEnabled, bool exemptDisabled)
    {
        Assert.Equal(owned, (bool?)AreaIn(observation, 801)["isDisabled"]);
        Assert.Equal(second, (bool?)AreaIn(observation, 805)["isDisabled"]);
        Assert.Equal(preDisabled, (bool?)AreaIn(observation, 802)["isDisabled"]);
        Assert.Equal(exemptEnabled, (bool?)AreaIn(observation, 803)["isDisabled"]);
        Assert.Equal(exemptDisabled, (bool?)AreaIn(observation, 804)["isDisabled"]);
        Assert.Equal(false, (bool?)AreaIn(observation, 801)["isExempt"]);
        Assert.Equal(false, (bool?)AreaIn(observation, 805)["isExempt"]);
        Assert.Equal(false, (bool?)AreaIn(observation, 802)["isExempt"]);
        Assert.Equal(true, (bool?)AreaIn(observation, 803)["isExempt"]);
        Assert.Equal(true, (bool?)AreaIn(observation, 804)["isExempt"]);
        foreach (JObject area in Arr(observation, "areas").Children<JObject>())
        {
            Assert.Equal("mud", (string?)area["kind"]);
            Assert.Equal("DummyScene", (string?)area["scene"]);
            Assert.Equal(true, (bool?)area["activeInHierarchy"]);
        }
    }

    private static void AssertMudWorldStates(FakeRelicEffectWorld world, bool owned, bool second, bool preDisabled, bool exemptEnabled, bool exemptDisabled)
    {
        Assert.Equal(owned, world.Areas.Single(area => area.InstanceId == 801).IsDisabled);
        Assert.Equal(second, world.Areas.Single(area => area.InstanceId == 805).IsDisabled);
        Assert.Equal(preDisabled, world.Areas.Single(area => area.InstanceId == 802).IsDisabled);
        Assert.Equal(exemptEnabled, world.Areas.Single(area => area.InstanceId == 803).IsDisabled);
        Assert.Equal(exemptDisabled, world.Areas.Single(area => area.InstanceId == 804).IsDisabled);
    }

    private static void AssertPoisonStates(JObject observation, bool owned, bool second, bool preDisabled)
    {
        Assert.Equal(owned, (bool?)AreaIn(observation, 811)["isDisabled"]);
        Assert.Equal(second, (bool?)AreaIn(observation, 813)["isDisabled"]);
        Assert.Equal(preDisabled, (bool?)AreaIn(observation, 812)["isDisabled"]);
        foreach (JObject area in Arr(observation, "areas").Children<JObject>())
        {
            Assert.Equal("poison", (string?)area["kind"]);
            Assert.Equal("DummyScene", (string?)area["scene"]);
            Assert.Equal(false, (bool?)area["isExempt"]);
            Assert.Equal(true, (bool?)area["activeInHierarchy"]);
        }
    }

    private static void AssertPoisonWorldStates(FakeRelicEffectWorld world, bool owned, bool second, bool preDisabled)
    {
        Assert.Equal(owned, world.Areas.Single(area => area.InstanceId == 811).IsDisabled);
        Assert.Equal(second, world.Areas.Single(area => area.InstanceId == 813).IsDisabled);
        Assert.Equal(preDisabled, world.Areas.Single(area => area.InstanceId == 812).IsDisabled);
    }

    private static FakeRelicEffectWorld CherubWorld()
    {
        FakeRelicEffectWorld world = new FakeRelicEffectWorld
        {
            RelicTarget = "RE05_Cherub (Relic)",
            RelicPath = "Penitent/Relics/RE05",
            RelicScene = "DummyScene",
            Scene = "DummyScene",
            RelicInstanceId = 105
        };
        world.RelicEffects.Add(new FakeRelicComponent { Type = RelicEffectScenarioCatalog.CherubTypeName, InstanceId = 501, Enabled = true });
        AddExternalComponents(world);
        world.Trap = new FakeTrapState
        {
            Target = "CheckTrap_Abyss (CheckTrap)", InstanceId = 701, Scene = "DummyScene", Path = "Penitent/CheckTrap",
            ActiveInHierarchy = true, Available = true, AvoidTrapDamage = true
        };
        return world;
    }

    private static FakeRelicEffectWorld MudWorld()
    {
        FakeRelicEffectWorld world = AreaBaseWorld("RE01_DirtyNail (Relic)", "Penitent/Relics/RE01", 101);
        world.Areas.Add(new FakeAreaState { Target = "MudArea_Owned (MudAreaEffect)", InstanceId = 801, Scene = "DummyScene", Path = "Level/mud/Owned", Kind = "mud", IsDisabled = false, IsExempt = false, ActiveInHierarchy = true });
        world.Areas.Add(new FakeAreaState { Target = "MudArea_OwnedSecond (MudAreaEffect)", InstanceId = 805, Scene = "DummyScene", Path = "Level/mud/OwnedSecond", Kind = "mud", IsDisabled = false, IsExempt = false, ActiveInHierarchy = true });
        world.Areas.Add(new FakeAreaState { Target = "MudArea_PreDisabled (MudAreaEffect)", InstanceId = 802, Scene = "DummyScene", Path = "Level/mud/PreDisabled", Kind = "mud", IsDisabled = true, IsExempt = false, ActiveInHierarchy = true });
        world.Areas.Add(new FakeAreaState { Target = "MudArea_ExemptEnabled (MudAreaEffect)", InstanceId = 803, Scene = "DummyScene", Path = "Level/mud/ExemptEnabled", Kind = "mud", IsDisabled = false, IsExempt = true, ActiveInHierarchy = true });
        world.Areas.Add(new FakeAreaState { Target = "MudArea_ExemptDisabled (MudAreaEffect)", InstanceId = 804, Scene = "DummyScene", Path = "Level/mud/ExemptDisabled", Kind = "mud", IsDisabled = true, IsExempt = true, ActiveInHierarchy = true });
        return world;
    }

    private static FakeRelicEffectWorld PoisonWorld()
    {
        FakeRelicEffectWorld world = AreaBaseWorld("RE01_SilverLung (Relic)", "Penitent/Relics/RE01", 111);
        world.Areas.Add(new FakeAreaState { Target = "PoisonArea_Owned (PoisonAreaEffect)", InstanceId = 811, Scene = "DummyScene", Path = "Level/poison/Owned", Kind = "poison", IsDisabled = false, IsExempt = false, ActiveInHierarchy = true });
        world.Areas.Add(new FakeAreaState { Target = "PoisonArea_OwnedSecond (PoisonAreaEffect)", InstanceId = 813, Scene = "DummyScene", Path = "Level/poison/OwnedSecond", Kind = "poison", IsDisabled = false, IsExempt = false, ActiveInHierarchy = true });
        world.Areas.Add(new FakeAreaState { Target = "PoisonArea_PreDisabled (PoisonAreaEffect)", InstanceId = 812, Scene = "DummyScene", Path = "Level/poison/PreDisabled", Kind = "poison", IsDisabled = true, IsExempt = false, ActiveInHierarchy = true });
        return world;
    }

    private static FakeRelicEffectWorld AreaBaseWorld(string relicTarget, string relicPath, int relicInstanceId)
    {
        FakeRelicEffectWorld world = new FakeRelicEffectWorld
        {
            RelicTarget = relicTarget, RelicPath = relicPath, RelicScene = "DummyScene", Scene = "DummyScene", RelicInstanceId = relicInstanceId
        };
        AddExternalComponents(world);
        return world;
    }

    private static FakeRelicEffectWorld ComponentWorld(string scenarioId)
    {
        bool nail = scenarioId == DirtyNailComponent;
        FakeRelicEffectWorld world = new FakeRelicEffectWorld
        {
            RelicTarget = nail ? "RE03_DirtyNail (Relic)" : "RE07_SilverLung (Relic)",
            RelicPath = nail ? "Penitent/Relics/RE03" : "Penitent/Relics/RE07",
            RelicScene = "DummyScene",
            Scene = "DummyScene",
            RelicInstanceId = nail ? 103 : 107
        };
        world.RelicEffects.Add(new FakeRelicComponent
        {
            Type = nail ? RelicEffectScenarioCatalog.DirtyNailTypeName : RelicEffectScenarioCatalog.SilverLungTypeName,
            InstanceId = nail ? 502 : 503,
            Enabled = true
        });
        AddExternalComponents(world);
        return world;
    }

    private static void AddExternalComponents(FakeRelicEffectWorld world)
    {
        world.OtherComponents.Add(new FakeRelicComponent { Type = RelicEffectScenarioCatalog.ItemsHostTypeName, InstanceId = 900, Enabled = true });
        world.OtherComponents.Add(new FakeRelicComponent { Type = "Blasphemous.Framework.Items.FakeItemFlag", InstanceId = 901, Enabled = false });
    }
}

/// <summary>Plain-data stand-in for Unity RelicEffect/area/trap reads. It never claims a real game or Unity execution.</summary>
internal sealed class FakeRelicEffectWorld
{
    internal bool InventoryReady = true;
    internal bool Owned = true;
    internal bool Equipped = true;
    internal bool RelicRead = true;
    internal string RelicTarget = string.Empty;
    internal string RelicPath = string.Empty;
    internal string RelicScene = string.Empty;
    internal int RelicInstanceId;
    internal string Scene = string.Empty;
    internal string Error = string.Empty;
    internal List<FakeRelicComponent> RelicEffects = new List<FakeRelicComponent>();
    internal List<FakeRelicComponent> OtherComponents = new List<FakeRelicComponent>();
    internal FakeTrapState? Trap;
    internal int TrapCount = 1;
    internal List<FakeAreaState> Areas = new List<FakeAreaState>();
    internal string? RevertComponentTypeOverride;
    internal bool RevertReusesComponentId;
    private readonly HashSet<int> _patchOwned = new HashSet<int>();
    private int _nextComponentId = 600;
    private int _deletedBaselineId;

    internal RelicEffectScenarioObservation Snapshot(RelicEffectScenarioDefinition definition)
    {
        RelicEffectScenarioObservation observation = new RelicEffectScenarioObservation
        {
            InventoryReady = InventoryReady,
            Owned = Owned,
            Equipped = Equipped,
            RelicRead = RelicRead,
            RelicTarget = RelicTarget,
            RelicPath = RelicPath,
            RelicScene = RelicScene,
            RelicInstanceId = RelicInstanceId,
            Scene = Scene,
            Error = Error
        };
        if (InventoryReady && RelicRead)
        {
            foreach (FakeRelicComponent component in RelicEffects) observation.RelicEffects.Add(component.Observe());
            foreach (FakeRelicComponent component in OtherComponents) observation.OtherComponents.Add(component.Observe());
        }
        if (definition.TracksTrap && Trap != null)
        {
            RelicEffectTrapObservation trap = new RelicEffectTrapObservation
            {
                Count = TrapCount,
                Available = Trap.Available,
                Target = Trap.Target,
                InstanceId = Trap.InstanceId,
                Scene = Trap.Scene,
                Path = Trap.Path,
                ActiveInHierarchy = Trap.ActiveInHierarchy,
                AvoidTrapDamage = Trap.AvoidTrapDamage
            };
            observation.Trap = trap;
        }
        if (definition.TracksAreas)
        {
            foreach (FakeAreaState area in Areas)
            {
                observation.Areas.Add(new RelicEffectAreaObservation
                {
                    Target = area.Target, InstanceId = area.InstanceId, Scene = area.Scene, Path = area.Path, Kind = area.Kind,
                    IsDisabled = area.IsDisabled, IsExempt = area.IsExempt, ActiveInHierarchy = area.ActiveInHierarchy
                });
            }
        }
        return observation;
    }

    internal void Apply(RelicEffectScenarioDefinition definition, bool deferDestroyedRemoval)
    {
        if (definition.Mutation == RelicEffectMutation.Delete)
        {
            FakeRelicComponent? target = RelicEffects.FirstOrDefault(component => component.Enabled && component.Type == definition.EffectTypeName);
            if (target != null)
            {
                _deletedBaselineId = target.InstanceId;
                if (deferDestroyedRemoval) target.PendingRemoval = true;
                else RelicEffects.Remove(target);
            }
            if (definition.TracksTrap && Trap != null) Trap.AvoidTrapDamage = false;
            return;
        }
        string type = definition.TargetKind == RelicEffectTargetKind.MudAreas
            ? RelicEffectScenarioCatalog.DirtyNailTypeName : RelicEffectScenarioCatalog.SilverLungTypeName;
        RelicEffects.Add(new FakeRelicComponent { Type = type, InstanceId = _nextComponentId++, Enabled = true });
        foreach (FakeAreaState area in Areas)
        {
            if (!string.Equals(area.Kind, definition.AreaKind, StringComparison.Ordinal)) continue;
            if (area.IsExempt || area.IsDisabled) continue;
            _patchOwned.Add(area.InstanceId);
            area.IsDisabled = true;
        }
    }

    internal void Revert(RelicEffectScenarioDefinition definition, bool deferDestroyedRemoval)
    {
        if (definition.Mutation == RelicEffectMutation.Delete)
        {
            string type = RevertComponentTypeOverride ?? definition.EffectTypeName;
            int instanceId = RevertReusesComponentId ? _deletedBaselineId : _nextComponentId++;
            RelicEffects.Add(new FakeRelicComponent { Type = type, InstanceId = instanceId, Enabled = true });
            if (definition.TracksTrap && Trap != null) Trap.AvoidTrapDamage = true;
            return;
        }
        List<FakeRelicComponent> added = RelicEffects.Where(component => component.Type == definition.EffectTypeName).ToList();
        foreach (FakeRelicComponent component in added)
        {
            if (deferDestroyedRemoval) component.PendingRemoval = true;
            else RelicEffects.Remove(component);
        }
        foreach (FakeAreaState area in Areas)
        {
            if (_patchOwned.Contains(area.InstanceId)) area.IsDisabled = false;
        }
        _patchOwned.Clear();
    }

    internal void AdvanceFrame()
    {
        RelicEffects.RemoveAll(component => component.PendingRemoval);
    }

    internal void SeedArea(FakeAreaState area)
    {
        area.IsDisabled = true;
    }
}

internal sealed class FakeRelicComponent
{
    internal string Type = string.Empty;
    internal int InstanceId;
    internal bool Enabled;
    internal bool PendingRemoval;

    internal RelicEffectComponentObservation Observe()
    {
        return new RelicEffectComponentObservation { Type = Type, InstanceId = InstanceId, Enabled = Enabled };
    }
}

internal sealed class FakeTrapState
{
    internal bool Available = true;
    internal string Target = string.Empty;
    internal int InstanceId;
    internal string Scene = string.Empty;
    internal string Path = string.Empty;
    internal bool ActiveInHierarchy;
    internal bool? AvoidTrapDamage;
}

internal sealed class FakeAreaState
{
    internal string Target = string.Empty;
    internal int InstanceId;
    internal string Scene = string.Empty;
    internal string Path = string.Empty;
    internal string Kind = string.Empty;
    internal bool IsDisabled;
    internal bool IsExempt;
    internal bool ActiveInHierarchy;
}

/// <summary>Scripted fake of the TestMod IO boundary. All state transitions are plain-data approximations.</summary>
internal sealed class FakeRelicEffectIO : IRelicEffectScenarioIO
{
    internal readonly FakeRelicEffectWorld World;
    internal FakeRelicEffectWorld? OtherWorld;
    internal bool DeferDestroyedRemoval;
    internal bool FailApply;
    internal bool ApplyChangesButReportsFailure;
    internal bool SuppressApply;
    internal bool FailRevert;
    internal bool RevertChangesButReportsFailure;
    internal bool FailSeed;
    internal bool SuppressSeedWrite;
    internal bool FailTrapWrite;
    internal bool SuppressTrapWrite;
    internal bool FailAreaWrite;
    internal bool SuppressAreaWrite;
    internal int ObserveCalls;
    internal int ApplyCalls;
    internal int RevertCalls;
    internal int SeedCalls;
    internal int TrapWriteCalls;
    internal int AreaWriteCalls;
    internal readonly List<string> Trace = new List<string>();

    internal FakeRelicEffectIO(FakeRelicEffectWorld world)
    {
        World = world;
    }

    public RelicEffectScenarioObservation Observe(RelicEffectScenarioDefinition definition)
    {
        ObserveCalls++;
        FakeRelicEffectWorld selected = OtherWorld != null && definition.Id == RelicEffectScenarioCatalog.DirtyNailMudScenarioId ? OtherWorld : World;
        return selected.Snapshot(definition);
    }

    public RelicEffectScenarioOperationResult Apply(RelicEffectScenarioDefinition definition)
    {
        ApplyCalls++;
        Trace.Add("apply:" + definition.Id);
        if (FailApply) return RelicEffectScenarioOperationResult.Failed("ApplyFailed");
        if (SuppressApply) return RelicEffectScenarioOperationResult.Ok();
        World.Apply(definition, DeferDestroyedRemoval);
        if (ApplyChangesButReportsFailure) return RelicEffectScenarioOperationResult.Failed("ApplyReportedFailure");
        return RelicEffectScenarioOperationResult.Ok();
    }

    public RelicEffectScenarioOperationResult Revert(RelicEffectScenarioDefinition definition)
    {
        RevertCalls++;
        Trace.Add("revert:" + definition.Id);
        if (FailRevert) return RelicEffectScenarioOperationResult.Failed("RevertFailed");
        World.Revert(definition, DeferDestroyedRemoval);
        if (RevertChangesButReportsFailure) return RelicEffectScenarioOperationResult.Failed("RevertReportedFailure");
        return RelicEffectScenarioOperationResult.Ok();
    }

    public RelicEffectScenarioOperationResult SeedPreDisabled(RelicEffectScenarioDefinition definition, RelicEffectAreaObservation target)
    {
        SeedCalls++;
        Trace.Add("seed:" + definition.Id + ":" + target.InstanceId);
        if (FailSeed) return RelicEffectScenarioOperationResult.Failed("SeedFailed");
        if (SuppressSeedWrite) return RelicEffectScenarioOperationResult.Ok();
        FakeAreaState? area = World.Areas.FirstOrDefault(item => item.InstanceId == target.InstanceId && item.Target == target.Target);
        if (area == null) return RelicEffectScenarioOperationResult.Failed("TargetAreaNotFound");
        World.SeedArea(area);
        return RelicEffectScenarioOperationResult.Ok();
    }

    public RelicEffectScenarioOperationResult WriteTrapValue(bool value)
    {
        TrapWriteCalls++;
        Trace.Add("write-trap:" + (value ? "True" : "False"));
        if (FailTrapWrite) return RelicEffectScenarioOperationResult.Failed("TrapWriteFailed");
        if (SuppressTrapWrite) return RelicEffectScenarioOperationResult.Ok();
        if (World.Trap == null) return RelicEffectScenarioOperationResult.Failed("TrapNotFound");
        World.Trap.AvoidTrapDamage = value;
        return RelicEffectScenarioOperationResult.Ok();
    }

    public RelicEffectScenarioOperationResult WriteAreaValue(RelicEffectScenarioDefinition definition, RelicEffectAreaObservation target, bool isDisabled)
    {
        AreaWriteCalls++;
        Trace.Add("write-area:" + definition.Id + ":" + target.InstanceId + ":" + (isDisabled ? "True" : "False"));
        if (FailAreaWrite) return RelicEffectScenarioOperationResult.Failed("AreaWriteFailed");
        if (SuppressAreaWrite) return RelicEffectScenarioOperationResult.Ok();
        FakeAreaState? area = World.Areas.FirstOrDefault(item => item.InstanceId == target.InstanceId && item.Target == target.Target);
        if (area == null) return RelicEffectScenarioOperationResult.Failed("TargetAreaNotFound");
        area.IsDisabled = isDisabled;
        return RelicEffectScenarioOperationResult.Ok();
    }
}
