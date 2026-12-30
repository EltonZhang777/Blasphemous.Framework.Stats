using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Blasphemous.Framework.Stats.TestMod.RelicVerification;

/// <summary>
/// Game-independent model for the explicit, reversible RelicEffect verification scenarios.
/// This file is compiled into TestMod and linked into the test assembly. It never references
/// Unity, BepInEx, production patch internals or plugin types: the Unity adapter is the only
/// code that reads live game state and calls the framework's public in-place DTO methods.
/// </summary>
internal enum RelicEffectMutation
{
    Add,
    Delete
}

internal enum RelicEffectTargetKind
{
    None,
    CherubTrap,
    MudAreas,
    PoisonAreas
}

internal enum RelicEffectCommandAction
{
    Status,
    Observe,
    Activate,
    Seed,
    Conflict,
    Revert,
    Reset
}

internal sealed class RelicEffectScenarioDefinition
{
    internal string Id = string.Empty;
    internal string RelicId = string.Empty;
    internal RelicEffectMutation Mutation;
    internal RelicEffectTargetKind TargetKind;
    internal string EffectTypeName = string.Empty;
    internal string EffectShortName = string.Empty;
    internal string WritePath = string.Empty;
    internal string Purpose = string.Empty;
    internal string AreaKind = string.Empty;
    internal int ClaimableEnabledMin;
    internal int PreDisabledMin;
    internal int ExemptEnabledMin;

    internal bool TracksAreas
    {
        get { return TargetKind == RelicEffectTargetKind.MudAreas || TargetKind == RelicEffectTargetKind.PoisonAreas; }
    }

    internal bool TracksTrap
    {
        get { return TargetKind == RelicEffectTargetKind.CherubTrap; }
    }

    internal bool IsComponentOnly
    {
        get { return TargetKind == RelicEffectTargetKind.None; }
    }

    internal bool SupportsConflictInjection
    {
        get { return TracksTrap || TracksAreas; }
    }
}

internal static class RelicEffectScenarioCatalog
{
    internal const string Schema = "stats-relic-effect-scenario/1";
    internal const string Marker = "[StatsRelicEffect]";
    internal const string Classification = "test-only-relic-effect-verification-not-gameplay-pass";
    internal const string ClaimScope = "readable-live-state-only-no-gameplay-pass";
    internal const string SeedWriter = "TestModA-raw-write-simulation-not-third-party-mod";
    internal const string ConflictWriter = "TestModA-scenario-later-write-not-external-mod";
    internal const string DriftWriter = "live-state-drift-observed-by-scenario-not-injected";
    internal const string ItemsHostTypeName = "Blasphemous.Framework.Items.ModItemEffectSystem";
    internal const string CherubTypeName = "Framework.Inventory.CherubRelicEffect";
    internal const string DirtyNailTypeName = "Tools.Items.DirtyNailRelicEffect";
    internal const string SilverLungTypeName = "Tools.Items.SilverLungRelicEffect";
    internal const string CherubScenarioId = "reliceffect-cherub-trap";
    internal const string DirtyNailMudScenarioId = "reliceffect-dirtynail-mud";
    internal const string SilverLungPoisonScenarioId = "reliceffect-silverlung-poison";
    internal const string DirtyNailComponentScenarioId = "reliceffect-dirtynail-component";
    internal const string SilverLungComponentScenarioId = "reliceffect-silverlung-component";
    internal const string SceneSlot = "RE05";
    internal const string AreaRelicId = "RE01";

    private static readonly RelicEffectScenarioDefinition[] Definitions =
    {
        new RelicEffectScenarioDefinition
        {
            Id = CherubScenarioId,
            RelicId = "RE05",
            Mutation = RelicEffectMutation.Delete,
            TargetKind = RelicEffectTargetKind.CherubTrap,
            EffectTypeName = CherubTypeName,
            EffectShortName = "CherubRelicEffect",
            WritePath = "InventoryItemData.effectDeletions/SetValueToAllTargets",
            Purpose = "Delete the equipped vanilla RE05 CherubRelicEffect through the public RelicEffect deletion lifecycle, observe AvoidTrapDamage and the exact recreated component after revert. Gameplay trap protection is a player observation only."
        },
        new RelicEffectScenarioDefinition
        {
            Id = DirtyNailMudScenarioId,
            RelicId = "RE01",
            Mutation = RelicEffectMutation.Add,
            TargetKind = RelicEffectTargetKind.MudAreas,
            EffectTypeName = DirtyNailTypeName,
            EffectShortName = "DirtyNailRelicEffect",
            WritePath = "InventoryItemData.effectAdditions/SetValueToAllTargets",
            Purpose = "Add a JSON DirtyNailRelicEffect to equipped RE01 so production gains patch-owned mud areas, while leaving pre-disabled and exempt mud untouched and restoring patch-owned areas on revert.",
            AreaKind = "mud",
            ClaimableEnabledMin = 1,
            PreDisabledMin = 1,
            ExemptEnabledMin = 1
        },
        new RelicEffectScenarioDefinition
        {
            Id = SilverLungPoisonScenarioId,
            RelicId = "RE01",
            Mutation = RelicEffectMutation.Add,
            TargetKind = RelicEffectTargetKind.PoisonAreas,
            EffectTypeName = SilverLungTypeName,
            EffectShortName = "SilverLungRelicEffect",
            WritePath = "InventoryItemData.effectAdditions/SetValueToAllTargets",
            Purpose = "Add a JSON SilverLungRelicEffect to equipped RE01 so production gains patch-owned poison areas, while leaving pre-disabled poison untouched and restoring patch-owned areas on revert.",
            AreaKind = "poison",
            ClaimableEnabledMin = 1,
            PreDisabledMin = 1,
            ExemptEnabledMin = 0
        },
        new RelicEffectScenarioDefinition
        {
            Id = DirtyNailComponentScenarioId,
            RelicId = "RE03",
            Mutation = RelicEffectMutation.Delete,
            TargetKind = RelicEffectTargetKind.None,
            EffectTypeName = DirtyNailTypeName,
            EffectShortName = "DirtyNailRelicEffect",
            WritePath = "InventoryItemData.effectDeletions/SetValueToAllTargets",
            Purpose = "Delete the equipped vanilla RE03 DirtyNailRelicEffect through the exact RelicEffect lifecycle and verify that revert recreates the exact component type as a new instance; no area consequence is exercised by this component-only scenario."
        },
        new RelicEffectScenarioDefinition
        {
            Id = SilverLungComponentScenarioId,
            RelicId = "RE07",
            Mutation = RelicEffectMutation.Delete,
            TargetKind = RelicEffectTargetKind.None,
            EffectTypeName = SilverLungTypeName,
            EffectShortName = "SilverLungRelicEffect",
            WritePath = "InventoryItemData.effectDeletions/SetValueToAllTargets",
            Purpose = "Delete the equipped vanilla RE07 SilverLungRelicEffect through the exact RelicEffect lifecycle and verify that revert recreates the exact component type as a new instance; no area consequence is exercised by this component-only scenario."
        }
    };

    internal static RelicEffectScenarioDefinition? Find(string? scenarioId)
    {
        if (string.IsNullOrEmpty(scenarioId)) return null;
        for (int index = 0; index < Definitions.Length; index++)
        {
            if (string.Equals(Definitions[index].Id, scenarioId, StringComparison.Ordinal))
                return Definitions[index];
        }
        return null;
    }

    internal static List<RelicEffectScenarioDefinition> All()
    {
        return new List<RelicEffectScenarioDefinition>(Definitions);
    }

    internal static List<string> ScenarioIds()
    {
        List<string> ids = new List<string>();
        for (int index = 0; index < Definitions.Length; index++) ids.Add(Definitions[index].Id);
        return ids;
    }
}

internal interface IRelicEffectScenarioIO
{
    RelicEffectScenarioObservation Observe(RelicEffectScenarioDefinition definition);

    RelicEffectScenarioOperationResult Apply(RelicEffectScenarioDefinition definition);

    RelicEffectScenarioOperationResult Revert(RelicEffectScenarioDefinition definition);

    RelicEffectScenarioOperationResult SeedPreDisabled(
        RelicEffectScenarioDefinition definition,
        RelicEffectAreaObservation target);

    RelicEffectScenarioOperationResult WriteTrapValue(bool value);

    RelicEffectScenarioOperationResult WriteAreaValue(
        RelicEffectScenarioDefinition definition,
        RelicEffectAreaObservation target,
        bool isDisabled);
}

internal sealed class RelicEffectScenarioOperationResult
{
    internal bool Succeeded;
    internal string Error = string.Empty;

    internal static RelicEffectScenarioOperationResult Ok()
    {
        return new RelicEffectScenarioOperationResult { Succeeded = true };
    }

    internal static RelicEffectScenarioOperationResult Failed(string error)
    {
        return new RelicEffectScenarioOperationResult { Succeeded = false, Error = error ?? string.Empty };
    }
}

internal sealed class RelicEffectComponentObservation
{
    internal string Type = string.Empty;
    internal int InstanceId;
    internal bool Enabled;

    internal RelicEffectComponentObservation Copy()
    {
        return new RelicEffectComponentObservation
        {
            Type = Type ?? string.Empty,
            InstanceId = InstanceId,
            Enabled = Enabled
        };
    }
}

internal sealed class RelicEffectTrapObservation
{
    internal int Count = 0;
    internal bool Available = false;
    internal string Target = string.Empty;
    internal int InstanceId = 0;
    internal string Scene = string.Empty;
    internal string Path = string.Empty;
    internal bool ActiveInHierarchy = false;
    internal bool? AvoidTrapDamage;
    internal string Error = string.Empty;
}

internal sealed class RelicEffectAreaObservation
{
    internal string Target = string.Empty;
    internal int InstanceId = 0;
    internal string Scene = string.Empty;
    internal string Path = string.Empty;
    internal string Kind = string.Empty;
    internal bool IsDisabled = false;
    internal bool IsExempt = false;
    internal bool ActiveInHierarchy = false;
}

internal sealed class RelicEffectScenarioObservation
{
    internal bool InventoryReady;
    internal bool Owned;
    internal bool Equipped;
    internal bool RelicRead;
    internal string RelicTarget = string.Empty;
    internal string RelicPath = string.Empty;
    internal string RelicScene = string.Empty;
    internal int RelicInstanceId;
    internal string Scene = string.Empty;
    internal List<RelicEffectComponentObservation> RelicEffects = new List<RelicEffectComponentObservation>();
    internal List<RelicEffectComponentObservation> OtherComponents = new List<RelicEffectComponentObservation>();
    internal RelicEffectTrapObservation? Trap;
    internal List<RelicEffectAreaObservation> Areas = new List<RelicEffectAreaObservation>();
    internal string Error = string.Empty;
}

internal sealed class RelicEffectExpectedComponent
{
    internal string Type = string.Empty;
    internal bool Enabled = true;
    internal bool RequiresNewInstance;
    internal List<int> BaselineInstanceIds = new List<int>();
}

internal sealed class RelicEffectAreaExpectation
{
    internal string Target = string.Empty;
    internal int InstanceId;
    internal string Scene = string.Empty;
    internal string Path = string.Empty;
    internal string Kind = string.Empty;
    internal string Role = string.Empty;
    internal bool ExpectedIsDisabled;
    internal bool ExpectedIsExempt;
}

internal sealed class RelicEffectBaselineRequirements
{
    internal int ClaimableEnabledMin;
    internal int PreDisabledMin;
    internal int ExemptEnabledMin;
    internal string AreaKind = string.Empty;
    internal bool TrapRequired;
}

internal sealed class RelicEffectExpectation
{
    internal string Phase = string.Empty;
    internal bool InventoryReady = true;
    internal bool Owned = true;
    internal bool Equipped = true;
    internal bool RelicRead = true;
    internal string RelicTarget = string.Empty;
    internal string RelicPath = string.Empty;
    internal string RelicScene = string.Empty;
    internal int RelicInstanceId;
    internal string Scene = string.Empty;
    internal List<RelicEffectExpectedComponent> RelicEffects = new List<RelicEffectExpectedComponent>();
    internal bool TrapPresent;
    internal string TrapTarget = string.Empty;
    internal int TrapInstanceId;
    internal string TrapScene = string.Empty;
    internal bool ExpectedAvoidTrapDamage;
    internal bool AreasTracked;
    internal List<RelicEffectAreaExpectation> Areas = new List<RelicEffectAreaExpectation>();
    internal List<RelicEffectComponentObservation> BaselineOtherComponents = new List<RelicEffectComponentObservation>();
    internal RelicEffectBaselineRequirements? Requirements;
    internal RelicEffectConflictRecord? ConflictAdjustment;
}

internal sealed class RelicEffectEvaluation
{
    internal bool Match;
    internal bool ComponentTypesMatch;
    internal RelicEffectExpectation Expectation = new RelicEffectExpectation();
    internal List<string> Mismatches = new List<string>();
}

internal sealed class RelicEffectPreconditionSeedRecord
{
    internal string Scenario = string.Empty;
    internal string Writer = RelicEffectScenarioCatalog.SeedWriter;
    internal string Purpose = "create-pre-disabled-precondition-not-gameplay-verification";
    internal string Target = string.Empty;
    internal int InstanceId;
    internal string Scene = string.Empty;
    internal string Path = string.Empty;
    internal string Kind = string.Empty;
    internal string Api = string.Empty;
    internal bool PriorIsDisabled;
    internal bool IsDisabledWritten = true;
    internal bool ObservedDisabledAfter;
    internal bool IsExempt;
    internal bool PersistentAcrossRevertAndReset = true;
    internal string ObservedAfterTarget = string.Empty;
    internal bool ObservedAfterIsExempt;
}

internal sealed class RelicEffectConflictRecord
{
    internal string Scenario = string.Empty;
    internal string Writer = string.Empty;
    internal string Injection = "scenario-raw-write";
    internal string TargetKind = string.Empty;
    internal string Target = string.Empty;
    internal int InstanceId;
    internal string Scene = string.Empty;
    internal string Path = string.Empty;
    internal string RelicId = string.Empty;
    internal string EffectName = string.Empty;
    internal string AreaLabel = string.Empty;
    internal string FieldName = string.Empty;
    internal string WriteApi = string.Empty;
    internal bool PatchedValue;
    internal bool ValueWritten;
    internal bool? ObservedAfter;
    internal string ExpectedProductionDiagnostic = string.Empty;
    internal string DiagnosticExpectedWhen = "revert";
    internal string DiagnosticCaptureHint = "Inspect BepInEx log Error entries written by ModLog.Error when the patch stops the Relic consequence; this scenario never claims a diagnostic was observed.";
}

internal sealed class RelicEffectScenarioOutcome
{
    internal string Scenario = string.Empty;
    internal string Action = string.Empty;
    internal string Status = string.Empty;
    internal bool Match;
    internal string EvidenceLine = string.Empty;
    internal string ConsoleLine = string.Empty;
}

internal static class RelicEffectScenarioEvaluator
{
    internal static RelicEffectExpectation BaselineExpectation(RelicEffectScenarioDefinition definition)
    {
        RelicEffectExpectation expectation = new RelicEffectExpectation
        {
            Phase = "baseline",
            Requirements = new RelicEffectBaselineRequirements
            {
                ClaimableEnabledMin = definition.ClaimableEnabledMin,
                PreDisabledMin = definition.PreDisabledMin,
                ExemptEnabledMin = definition.ExemptEnabledMin,
                AreaKind = definition.AreaKind ?? string.Empty,
                TrapRequired = definition.TracksTrap
            }
        };
        if (definition.Mutation == RelicEffectMutation.Delete)
        {
            expectation.RelicEffects.Add(new RelicEffectExpectedComponent
            {
                Type = definition.EffectTypeName,
                Enabled = true
            });
        }
        return expectation;
    }

    internal static RelicEffectExpectation BuildExpectation(
        RelicEffectScenarioDefinition definition,
        string phase,
        RelicEffectScenarioObservation baseline,
        RelicEffectConflictRecord? conflict)
    {
        if (phase == "baseline") return BaselineExpectation(definition);
        RelicEffectExpectation expectation = new RelicEffectExpectation
        {
            Phase = phase,
            RelicTarget = baseline.RelicTarget ?? string.Empty,
            RelicPath = baseline.RelicPath ?? string.Empty,
            RelicScene = baseline.RelicScene ?? string.Empty,
            RelicInstanceId = baseline.RelicInstanceId,
            Scene = baseline.Scene ?? string.Empty,
            BaselineOtherComponents = CloneComponents(baseline.OtherComponents),
            ConflictAdjustment = conflict
        };

        bool active = phase == "active";
        if (definition.Mutation == RelicEffectMutation.Add)
        {
            if (active)
            {
                expectation.RelicEffects.Add(new RelicEffectExpectedComponent
                {
                    Type = definition.EffectTypeName,
                    Enabled = true,
                    RequiresNewInstance = true
                });
            }
        }
        else if (!active)
        {
            List<int> baselineIds = new List<int>();
            for (int index = 0; index < baseline.RelicEffects.Count; index++)
            {
                RelicEffectComponentObservation component = baseline.RelicEffects[index];
                if (string.Equals(component.Type, definition.EffectTypeName, StringComparison.Ordinal))
                    baselineIds.Add(component.InstanceId);
            }
            expectation.RelicEffects.Add(new RelicEffectExpectedComponent
            {
                Type = definition.EffectTypeName,
                Enabled = true,
                RequiresNewInstance = true,
                BaselineInstanceIds = baselineIds
            });
        }

        if (definition.TracksTrap)
        {
            expectation.TrapPresent = true;
            RelicEffectTrapObservation? trap = baseline.Trap;
            expectation.TrapTarget = trap != null ? trap.Target ?? string.Empty : string.Empty;
            expectation.TrapInstanceId = trap != null ? trap.InstanceId : 0;
            expectation.TrapScene = trap != null ? trap.Scene ?? string.Empty : string.Empty;
            bool baselineValue = trap != null && trap.AvoidTrapDamage.HasValue && trap.AvoidTrapDamage.Value;
            bool patchedValue = active ? !baselineValue : baselineValue;
            if (conflict != null && conflict.TargetKind == "trap")
                patchedValue = conflict.ValueWritten;
            expectation.ExpectedAvoidTrapDamage = patchedValue;
        }

        if (definition.TracksAreas)
        {
            expectation.AreasTracked = true;
            for (int index = 0; index < baseline.Areas.Count; index++)
            {
                RelicEffectAreaObservation area = baseline.Areas[index];
                string role = RoleForArea(area);
                bool expectedDisabled;
                if (role == "patch-owned")
                {
                    expectedDisabled = active ? true : area.IsDisabled;
                    if (conflict != null && conflict.TargetKind == "area"
                        && string.Equals(conflict.Target, area.Target, StringComparison.Ordinal)
                        && conflict.InstanceId == area.InstanceId)
                    {
                        expectedDisabled = conflict.ValueWritten;
                    }
                }
                else
                {
                    expectedDisabled = area.IsDisabled;
                }
                expectation.Areas.Add(new RelicEffectAreaExpectation
                {
                    Target = area.Target ?? string.Empty,
                    InstanceId = area.InstanceId,
                    Scene = area.Scene ?? string.Empty,
                    Path = area.Path ?? string.Empty,
                    Kind = area.Kind ?? string.Empty,
                    Role = role,
                    ExpectedIsDisabled = expectedDisabled,
                    ExpectedIsExempt = area.IsExempt
                });
            }
        }
        return expectation;
    }

    internal static string RoleForArea(RelicEffectAreaObservation area)
    {
        if (area.IsExempt) return area.IsDisabled ? "exempt-disabled" : "exempt-enabled";
        return area.IsDisabled ? "pre-disabled" : "patch-owned";
    }

    internal static RelicEffectEvaluation Evaluate(
        RelicEffectScenarioDefinition definition,
        RelicEffectExpectation expectation,
        RelicEffectScenarioObservation? observation)
    {
        RelicEffectEvaluation evaluation = new RelicEffectEvaluation { Expectation = expectation };
        if (observation == null)
        {
            evaluation.Mismatches.Add("observation-missing");
            return evaluation;
        }
        if (expectation.Phase == "baseline")
        {
            EvaluateBaseline(definition, observation, evaluation);
        }
        else
        {
            EvaluateConcrete(definition, expectation, observation, evaluation);
        }
        evaluation.Match = evaluation.Mismatches.Count == 0;
        return evaluation;
    }

    private static void EvaluateBaseline(
        RelicEffectScenarioDefinition definition,
        RelicEffectScenarioObservation observation,
        RelicEffectEvaluation evaluation)
    {
        RelicEffectExpectation expectation = evaluation.Expectation;
        CheckCommonInventory(observation, evaluation.Mismatches);
        if (!observation.RelicRead) evaluation.Mismatches.Add("relic-unreadable");
        if (string.IsNullOrEmpty(observation.Scene)) evaluation.Mismatches.Add("scene-missing");
        if (string.IsNullOrEmpty(observation.RelicTarget)) evaluation.Mismatches.Add("relic-target-missing");
        EvaluateRelicEffects(expectation, observation, evaluation);

        if (definition.TracksTrap)
        {
            RelicEffectTrapObservation? trap = observation.Trap;
            if (trap == null) evaluation.Mismatches.Add("trap-observation-missing");
            else
            {
                if (trap.Count == 0) evaluation.Mismatches.Add("trap-target-count-zero");
                if (trap.Count > 1) evaluation.Mismatches.Add("trap-target-ambiguous:" + trap.Count.ToString(CultureInfo.InvariantCulture));
                if (!trap.Available) evaluation.Mismatches.Add("trap-state-unreadable");
                if (string.IsNullOrEmpty(trap.Target)) evaluation.Mismatches.Add("trap-identity-missing");
                if (string.IsNullOrEmpty(trap.Scene)) evaluation.Mismatches.Add("trap-scene-missing");
                if (!trap.ActiveInHierarchy) evaluation.Mismatches.Add("trap-inactive-in-hierarchy");
                if (!trap.AvoidTrapDamage.HasValue || !trap.AvoidTrapDamage.Value)
                    evaluation.Mismatches.Add("trap-baseline-not-protected");
            }
        }

        if (definition.TracksAreas)
        {
            int claimable = 0;
            int preDisabled = 0;
            int exemptEnabled = 0;
            List<RelicEffectAreaObservation> areas = observation.Areas ?? new List<RelicEffectAreaObservation>();
            for (int index = 0; index < areas.Count; index++)
            {
                RelicEffectAreaObservation area = areas[index];
                if (!string.Equals(area.Kind, definition.AreaKind, StringComparison.Ordinal))
                    evaluation.Mismatches.Add("area-kind-mismatch:" + (area.Target ?? string.Empty));
                if (!area.ActiveInHierarchy)
                    evaluation.Mismatches.Add("area-inactive-in-hierarchy:" + (area.Target ?? string.Empty));
                if (string.IsNullOrEmpty(area.Target))
                    evaluation.Mismatches.Add("area-identity-missing");
                if (!area.IsExempt && !area.IsDisabled) claimable++;
                if (!area.IsExempt && area.IsDisabled) preDisabled++;
                if (area.IsExempt && !area.IsDisabled) exemptEnabled++;
            }
            if (claimable < definition.ClaimableEnabledMin)
                evaluation.Mismatches.Add("claimable-enabled-area-count:" + claimable.ToString(CultureInfo.InvariantCulture) + "<" + definition.ClaimableEnabledMin.ToString(CultureInfo.InvariantCulture));
            if (preDisabled < definition.PreDisabledMin)
                evaluation.Mismatches.Add("pre-disabled-area-count:" + preDisabled.ToString(CultureInfo.InvariantCulture) + "<" + definition.PreDisabledMin.ToString(CultureInfo.InvariantCulture));
            if (exemptEnabled < definition.ExemptEnabledMin)
                evaluation.Mismatches.Add("exempt-enabled-area-count:" + exemptEnabled.ToString(CultureInfo.InvariantCulture) + "<" + definition.ExemptEnabledMin.ToString(CultureInfo.InvariantCulture));
        }
    }

    private static void EvaluateConcrete(
        RelicEffectScenarioDefinition definition,
        RelicEffectExpectation expectation,
        RelicEffectScenarioObservation observation,
        RelicEffectEvaluation evaluation)
    {
        CheckCommonInventory(observation, evaluation.Mismatches);
        if (!observation.InventoryReady && expectation.InventoryReady) evaluation.Mismatches.Add("inventory-not-ready");
        if (!observation.Owned && expectation.Owned) evaluation.Mismatches.Add("relic-not-owned");
        if (!observation.Equipped && expectation.Equipped) evaluation.Mismatches.Add("relic-not-equipped");
        if (!observation.RelicRead && expectation.RelicRead) evaluation.Mismatches.Add("relic-unreadable");
        if (!string.Equals(observation.RelicTarget, expectation.RelicTarget, StringComparison.Ordinal))
            evaluation.Mismatches.Add("relic-target-changed");
        if (!string.Equals(observation.RelicPath, expectation.RelicPath, StringComparison.Ordinal))
            evaluation.Mismatches.Add("relic-path-changed");
        if (!string.Equals(observation.RelicScene, expectation.RelicScene, StringComparison.Ordinal))
            evaluation.Mismatches.Add("relic-scene-changed");
        if (observation.RelicInstanceId != expectation.RelicInstanceId)
            evaluation.Mismatches.Add("relic-instance-changed");
        if (!string.Equals(observation.Scene, expectation.Scene, StringComparison.Ordinal))
            evaluation.Mismatches.Add("gameplay-scene-changed");

        EvaluateRelicEffects(expectation, observation, evaluation);
        if (!UnrelatedUnchanged(expectation.BaselineOtherComponents, observation.OtherComponents))
            evaluation.Mismatches.Add("unrelated-components-changed");

        if (expectation.TrapPresent)
        {
            RelicEffectTrapObservation? trap = observation.Trap;
            if (trap == null) evaluation.Mismatches.Add("trap-observation-missing");
            else
            {
                if (trap.Count != 1)
                    evaluation.Mismatches.Add("trap-target-count:" + trap.Count.ToString(CultureInfo.InvariantCulture));
                if (!trap.Available)
                    evaluation.Mismatches.Add("trap-state-unreadable");
                if (!string.Equals(trap.Target, expectation.TrapTarget, StringComparison.Ordinal)
                    || trap.InstanceId != expectation.TrapInstanceId
                    || !string.Equals(trap.Scene, expectation.TrapScene, StringComparison.Ordinal))
                    evaluation.Mismatches.Add("trap-identity-changed");
                if (!trap.ActiveInHierarchy)
                    evaluation.Mismatches.Add("trap-inactive-in-hierarchy");
                if (!trap.AvoidTrapDamage.HasValue || trap.AvoidTrapDamage.Value != expectation.ExpectedAvoidTrapDamage)
                    evaluation.Mismatches.Add("avoid-trap-damage-observed:" + (trap.AvoidTrapDamage.HasValue ? trap.AvoidTrapDamage.Value.ToString() : "unreadable") + ",expected:" + expectation.ExpectedAvoidTrapDamage.ToString());
            }
        }

        if (expectation.AreasTracked)
        {
            List<RelicEffectAreaObservation> actual = observation.Areas ?? new List<RelicEffectAreaObservation>();
            List<bool> matched = new List<bool>();
            for (int index = 0; index < actual.Count; index++) matched.Add(false);
            for (int expectedIndex = 0; expectedIndex < expectation.Areas.Count; expectedIndex++)
            {
                RelicEffectAreaExpectation expectedArea = expectation.Areas[expectedIndex];
                int found = -1;
                for (int actualIndex = 0; actualIndex < actual.Count; actualIndex++)
                {
                    RelicEffectAreaObservation area = actual[actualIndex];
                    if (area.InstanceId == expectedArea.InstanceId
                        && string.Equals(area.Target, expectedArea.Target, StringComparison.Ordinal))
                    {
                        found = actualIndex;
                        break;
                    }
                }
                if (found < 0)
                {
                    evaluation.Mismatches.Add("area-missing:" + expectedArea.Target);
                    continue;
                }
                matched[found] = true;
                RelicEffectAreaObservation observedArea = actual[found];
                if (!string.Equals(observedArea.Scene, expectedArea.Scene, StringComparison.Ordinal)
                    || !string.Equals(observedArea.Path, expectedArea.Path, StringComparison.Ordinal))
                    evaluation.Mismatches.Add("area-identity-changed:" + expectedArea.Target);
                if (!string.Equals(observedArea.Kind, expectedArea.Kind, StringComparison.Ordinal))
                    evaluation.Mismatches.Add("area-kind-changed:" + expectedArea.Target);
                if (observedArea.IsDisabled != expectedArea.ExpectedIsDisabled)
                    evaluation.Mismatches.Add("area-is-disabled-observed:" + expectedArea.Target + ":" + observedArea.IsDisabled.ToString() + ",expected:" + expectedArea.ExpectedIsDisabled.ToString());
                if (observedArea.IsExempt != expectedArea.ExpectedIsExempt)
                    evaluation.Mismatches.Add("area-is-exempt-observed:" + expectedArea.Target + ":" + observedArea.IsExempt.ToString() + ",expected:" + expectedArea.ExpectedIsExempt.ToString());
            }
            for (int actualIndex = 0; actualIndex < actual.Count; actualIndex++)
            {
                if (!matched[actualIndex])
                    evaluation.Mismatches.Add("area-unexpected:" + (actual[actualIndex].Target ?? string.Empty));
            }
        }
    }

    private static void CheckCommonInventory(RelicEffectScenarioObservation observation, List<string> mismatches)
    {
        if (!observation.InventoryReady) mismatches.Add("inventory-not-ready");
        if (!string.IsNullOrEmpty(observation.Error)) mismatches.Add("observation-error:" + observation.Error);
    }

    private static void EvaluateRelicEffects(
        RelicEffectExpectation expectation,
        RelicEffectScenarioObservation observation,
        RelicEffectEvaluation evaluation)
    {
        List<string> expectedKeys = new List<string>();
        for (int index = 0; index < expectation.RelicEffects.Count; index++)
        {
            RelicEffectExpectedComponent expected = expectation.RelicEffects[index];
            expectedKeys.Add((expected.Type ?? string.Empty) + "|" + (expected.Enabled ? "enabled" : "disabled"));
        }
        List<string> observedTypesOnly = new List<string>();
        List<string> observedKeys = new List<string>();
        List<RelicEffectComponentObservation> observed = observation.RelicEffects ?? new List<RelicEffectComponentObservation>();
        for (int index = 0; index < observed.Count; index++)
        {
            RelicEffectComponentObservation component = observed[index];
            observedKeys.Add((component.Type ?? string.Empty) + "|" + (component.Enabled ? "enabled" : "disabled"));
            observedTypesOnly.Add(component.Type ?? string.Empty);
        }
        List<string> expectedTypesOnly = new List<string>();
        for (int index = 0; index < expectation.RelicEffects.Count; index++)
            expectedTypesOnly.Add(expectation.RelicEffects[index].Type ?? string.Empty);
        expectedKeys.Sort(StringComparer.Ordinal);
        observedKeys.Sort(StringComparer.Ordinal);
        expectedTypesOnly.Sort(StringComparer.Ordinal);
        observedTypesOnly.Sort(StringComparer.Ordinal);
        evaluation.ComponentTypesMatch = string.Join(",", expectedTypesOnly.ToArray()) == string.Join(",", observedTypesOnly.ToArray());
        if (string.Join(",", expectedKeys.ToArray()) != string.Join(",", observedKeys.ToArray()))
        {
            evaluation.Mismatches.Add("relic-effects-observed:[" + string.Join(",", observedKeys.ToArray()) + "],expected:[" + string.Join(",", expectedKeys.ToArray()) + "]");
            return;
        }

        for (int expectedIndex = 0; expectedIndex < expectation.RelicEffects.Count; expectedIndex++)
        {
            RelicEffectExpectedComponent expected = expectation.RelicEffects[expectedIndex];
            if (!expected.RequiresNewInstance) continue;
            bool recreated = false;
            for (int actualIndex = 0; actualIndex < observed.Count; actualIndex++)
            {
                RelicEffectComponentObservation actual = observed[actualIndex];
                if (actual.Enabled != expected.Enabled) continue;
                if (!string.Equals(actual.Type, expected.Type, StringComparison.Ordinal)) continue;
                if (!expected.BaselineInstanceIds.Contains(actual.InstanceId))
                {
                    recreated = true;
                    break;
                }
            }
            if (!recreated)
            {
                evaluation.Mismatches.Add("relic-effect-not-recreated-as-new-instance:" + expected.Type);
            }
        }
    }

    internal static bool UnrelatedUnchanged(
        List<RelicEffectComponentObservation>? expected,
        List<RelicEffectComponentObservation>? actual)
    {
        List<string> expectedKeys = ComponentKeys(expected);
        List<string> actualKeys = ComponentKeys(actual);
        return string.Join(",", expectedKeys.ToArray()) == string.Join(",", actualKeys.ToArray());
    }

    internal static bool ItemsHostsUnchanged(
        List<RelicEffectComponentObservation>? expected,
        List<RelicEffectComponentObservation>? actual)
    {
        return string.Join(",", ItemsHostKeys(expected).ToArray()) == string.Join(",", ItemsHostKeys(actual).ToArray());
    }

    internal static int CountItemsHosts(List<RelicEffectComponentObservation>? components)
    {
        int count = 0;
        if (components == null) return 0;
        for (int index = 0; index < components.Count; index++)
        {
            if (string.Equals(components[index].Type, RelicEffectScenarioCatalog.ItemsHostTypeName, StringComparison.Ordinal))
                count++;
        }
        return count;
    }

    private static List<string> ItemsHostKeys(List<RelicEffectComponentObservation>? components)
    {
        List<string> keys = new List<string>();
        if (components == null) return keys;
        for (int index = 0; index < components.Count; index++)
        {
            RelicEffectComponentObservation component = components[index];
            if (!string.Equals(component.Type, RelicEffectScenarioCatalog.ItemsHostTypeName, StringComparison.Ordinal)) continue;
            keys.Add(ComponentKey(component));
        }
        keys.Sort(StringComparer.Ordinal);
        return keys;
    }

    private static List<string> ComponentKeys(List<RelicEffectComponentObservation>? components)
    {
        List<string> keys = new List<string>();
        if (components == null) return keys;
        for (int index = 0; index < components.Count; index++) keys.Add(ComponentKey(components[index]));
        keys.Sort(StringComparer.Ordinal);
        return keys;
    }

    private static string ComponentKey(RelicEffectComponentObservation component)
    {
        return (component.Type ?? string.Empty)
            + "#" + component.InstanceId.ToString("D10", CultureInfo.InvariantCulture)
            + "#" + (component.Enabled ? "enabled" : "disabled");
    }

    internal static List<RelicEffectComponentObservation> CloneComponents(List<RelicEffectComponentObservation>? components)
    {
        List<RelicEffectComponentObservation> clone = new List<RelicEffectComponentObservation>();
        if (components == null) return clone;
        for (int index = 0; index < components.Count; index++) clone.Add(components[index].Copy());
        return clone;
    }

    internal static bool? ConflictValueObserved(RelicEffectConflictRecord? conflict, RelicEffectScenarioObservation? observation)
    {
        if (conflict == null || observation == null) return null;
        if (conflict.TargetKind == "trap")
        {
            RelicEffectTrapObservation? trap = observation.Trap;
            if (trap == null || !trap.Available || !trap.AvoidTrapDamage.HasValue) return null;
            if (!string.Equals(trap.Target, conflict.Target, StringComparison.Ordinal) || trap.InstanceId != conflict.InstanceId) return false;
            return trap.AvoidTrapDamage.Value == conflict.ValueWritten;
        }
        if (conflict.TargetKind == "area")
        {
            List<RelicEffectAreaObservation> areas = observation.Areas ?? new List<RelicEffectAreaObservation>();
            for (int index = 0; index < areas.Count; index++)
            {
                RelicEffectAreaObservation area = areas[index];
                if (string.Equals(area.Target, conflict.Target, StringComparison.Ordinal) && area.InstanceId == conflict.InstanceId)
                    return area.IsDisabled == conflict.ValueWritten;
            }
            return false;
        }
        return null;
    }
}

internal static class RelicEffectScenarioDiagnostics
{
    internal static string ExpectedConflictDiagnostic(RelicEffectConflictRecord conflict)
    {
        if (conflict.TargetKind == "trap")
        {
            return "Conflict restoring a deleted Cherub on Relic `" + conflict.RelicId + "`: AvoidTrapDamage changed from `"
                + Bool(conflict.PatchedValue) + "` to `" + Bool(conflict.ValueWritten)
                + "` after this patch's write; the later value is preserved where possible instead of being overwritten.";
        }
        return "Conflict while stopping the Relic area consequence on Relic `" + conflict.RelicId + "`: "
            + conflict.EffectName + " changed " + conflict.AreaLabel + " area `" + conflict.Target + "` IsDisabled from `"
            + Bool(conflict.PatchedValue) + "` to `" + Bool(conflict.ValueWritten)
            + "` after this patch's write; the later value is preserved instead of being overwritten.";
    }

    internal static string Bool(bool value)
    {
        return value ? "True" : "False";
    }
}

internal sealed class RelicEffectCommandParseResult
{
    internal bool Success;
    internal bool ShowUsage;
    internal bool ScenarioHelpOnly;
    internal string Error = string.Empty;
    internal string ShortError = string.Empty;
    internal RelicEffectScenarioDefinition? Definition;
    internal RelicEffectCommandAction Action;
    internal string ActionName = string.Empty;
}

internal static class RelicEffectCommandParser
{
    internal const string ActionList = "status | observe | activate | seed | conflict | revert | reset";

    internal static RelicEffectCommandParseResult Parse(string[]? parameters)
    {
        RelicEffectCommandParseResult result = new RelicEffectCommandParseResult();
        if (parameters == null || parameters.Length < 2 || IsHelp(parameters[1]))
        {
            result.ShowUsage = true;
            return result;
        }
        string scenario = (parameters[1] ?? string.Empty).Trim().ToLowerInvariant();
        RelicEffectScenarioDefinition? definition = RelicEffectScenarioCatalog.Find(scenario);
        if (definition == null)
        {
            result.Error = "Unknown reliceffect scenario '" + scenario + "'. Scenarios: " + string.Join(", ", RelicEffectScenarioCatalog.ScenarioIds().ToArray()) + ".";
            result.ShortError = "unknown scenario; run statstest reliceffect for usage";
            return result;
        }
        result.Definition = definition;
        if (parameters.Length < 3)
        {
            result.Error = "Missing reliceffect action for scenario '" + definition.Id + "'. Use: " + ActionList + ".";
            result.ShortError = "missing action for " + definition.Id + "; use " + ActionList;
            return result;
        }
        if (IsHelp(parameters[2]))
        {
            result.ShowUsage = true;
            result.ScenarioHelpOnly = true;
            return result;
        }
        string action = (parameters[2] ?? string.Empty).Trim().ToLowerInvariant();
        result.ActionName = action;
        switch (action)
        {
            case "status": result.Action = RelicEffectCommandAction.Status; break;
            case "observe": result.Action = RelicEffectCommandAction.Observe; break;
            case "activate": result.Action = RelicEffectCommandAction.Activate; break;
            case "seed": result.Action = RelicEffectCommandAction.Seed; break;
            case "conflict": result.Action = RelicEffectCommandAction.Conflict; break;
            case "revert": result.Action = RelicEffectCommandAction.Revert; break;
            case "reset": result.Action = RelicEffectCommandAction.Reset; break;
            default:
                result.Error = "Unknown reliceffect action '" + action + "' for scenario '" + definition.Id + "'. Use: " + ActionList + ".";
                result.ShortError = "unknown action; use " + ActionList;
                return result;
        }
        if (parameters.Length > 3)
        {
            result.Error = "Too many reliceffect arguments for scenario '" + definition.Id + "' action '" + action + "'. Use: statstest reliceffect <scenario> <action>.";
            result.ShortError = "too many arguments; use statstest reliceffect <scenario> <action>";
            return result;
        }
        result.Success = true;
        return result;
    }

    private static bool IsHelp(string? value)
    {
        return string.Equals((value ?? string.Empty).Trim(), "help", StringComparison.OrdinalIgnoreCase);
    }

    internal static List<string> UsageLines(RelicEffectScenarioDefinition? definition)
    {
        List<string> lines = new List<string>();
        lines.Add("RelicEffect verification scenarios (TestMod A only; test-only, not a gameplay pass; gameplayEffectVerified=false):");
        if (definition == null)
        {
            lines.Add("  statstest reliceffect <scenario> <action>");
            lines.Add("  Actions: " + ActionList);
            lines.Add("  status/observe are read-only; activate requests the public RelicEffect DTO lifecycle only after all baseline gates pass.");
            lines.Add("  seed/conflict are explicit raw public-property/area writes that simulate an external precondition/later writer; they are not third-party-mod evidence.");
            lines.Add("  revert requests RevertValueToAllTargets; reset reverts when active then clears harness history. No command grants/equips a Relic or writes a save.");
            for (int index = 0; index < RelicEffectScenarioCatalog.All().Count; index++)
            {
                RelicEffectScenarioDefinition item = RelicEffectScenarioCatalog.All()[index];
                lines.Add("  " + item.Id + " -> " + item.RelicId + " " + (item.Mutation == RelicEffectMutation.Add ? "add " : "delete ") + item.EffectShortName + " (" + item.WritePath + ")");
            }
            lines.Add("  Full evidence is single-line JSON prefixed " + RelicEffectScenarioCatalog.Marker + " in the BepInEx log; the console line is only a bounded summary.");
            lines.Add("  Player-observed gameplay (trap protection/mud/poison consequences) must be recorded separately; this scenario never sets gameplayEffectVerified=true.");
        }
        else
        {
            lines.Add("  Scenario: " + definition.Id);
            lines.Add("  Relic: " + definition.RelicId + " (must already be owned and equipped; TestMod never grants/equips)");
            lines.Add("  Effect: " + definition.EffectTypeName + " (" + definition.EffectShortName + "), mutation=" + (definition.Mutation == RelicEffectMutation.Add ? "effectAdditions add" : "effectDeletions delete"));
            lines.Add("  Public DTO write path: " + definition.WritePath);
            lines.Add("  Purpose: " + definition.Purpose);
            if (definition.TracksAreas)
            {
                lines.Add("  Baseline area gates: " + definition.AreaKind + " areas; claimable enabled non-exempt >= " + definition.ClaimableEnabledMin
                    + ", pre-disabled non-exempt >= " + definition.PreDisabledMin + ", exempt enabled >= " + definition.ExemptEnabledMin + ".");
            }
            if (definition.TracksTrap) lines.Add("  Baseline trap gates: exactly one active CheckTrap child of the Penitent with AvoidTrapDamage=true.");
            lines.Add("  Actions: " + ActionList + " | help");
            lines.Add("  seed is only for area-add scenarios while inactive; conflict is only for an active trap/area scenario and is one raw public write per active cycle.");
            lines.Add("  Evidence: [StatsRelicEffect] JSON in BepInEx log; classification=" + RelicEffectScenarioCatalog.Classification + "; gameplayEffectVerified=false.");
        }
        return lines;
    }
}

internal sealed class RelicEffectOutcomeContext
{
    internal RelicEffectScenarioDefinition Definition = new RelicEffectScenarioDefinition();
    internal string Action = string.Empty;
    internal string Status = string.Empty;
    internal bool Match;
    internal RelicEffectExpectation? Expected;
    internal RelicEffectScenarioObservation? Observed;
    internal RelicEffectScenarioObservation? Baseline;
    internal RelicEffectScenarioObservation? Patched;
    internal RelicEffectScenarioObservation? Reverted;
    internal RelicEffectConflictRecord? Conflict;
    internal RelicEffectPreconditionSeedRecord? Seed;
    internal string OperationError = string.Empty;
    internal string Note = string.Empty;
}

/// <summary>
/// Deterministic, single-active-scenario state machine. All game reads/writes go through
/// <see cref="IRelicEffectScenarioIO"/>; every action returns one bounded console summary and one
/// single-line JSON evidence record. It never marks a real-game gameplay effect as verified.
/// </summary>
internal sealed class RelicEffectScenarioHarness
{
    private readonly IRelicEffectScenarioIO _io;
    private readonly string _owner;
    private readonly Dictionary<string, RelicEffectPreconditionSeedRecord> _seeds =
        new Dictionary<string, RelicEffectPreconditionSeedRecord>(StringComparer.Ordinal);
    private RelicEffectScenarioDefinition? _historyDefinition;
    private RelicEffectScenarioObservation? _baseline;
    private RelicEffectScenarioObservation? _patched;
    private RelicEffectScenarioObservation? _reverted;
    private RelicEffectConflictRecord? _conflict;
    private bool _active;
    private bool _patchedPending;
    private bool _revertedPending;

    internal RelicEffectScenarioHarness(IRelicEffectScenarioIO io, string owner)
    {
        _io = io ?? throw new ArgumentNullException("io");
        _owner = owner ?? string.Empty;
    }

    internal bool IsActive
    {
        get { return _active; }
    }

    internal string ActiveScenarioId
    {
        get { return _active && _historyDefinition != null ? _historyDefinition.Id : string.Empty; }
    }

    internal RelicEffectScenarioOutcome Execute(RelicEffectScenarioDefinition definition, RelicEffectCommandAction action)
    {
        if (definition == null) throw new ArgumentNullException("definition");
        switch (action)
        {
            case RelicEffectCommandAction.Status: return Status(definition);
            case RelicEffectCommandAction.Observe: return Observe(definition);
            case RelicEffectCommandAction.Activate: return Activate(definition);
            case RelicEffectCommandAction.Seed: return Seed(definition);
            case RelicEffectCommandAction.Conflict: return Conflict(definition);
            case RelicEffectCommandAction.Revert: return Revert(definition);
            case RelicEffectCommandAction.Reset: return Reset(definition);
            default: throw new ArgumentOutOfRangeException("action");
        }
    }

    internal RelicEffectScenarioOutcome Status(RelicEffectScenarioDefinition definition)
    {
        return ReadOnlyObservation(definition, "status");
    }

    internal RelicEffectScenarioOutcome Observe(RelicEffectScenarioDefinition definition)
    {
        return ReadOnlyObservation(definition, "observe");
    }

    internal RelicEffectScenarioOutcome Activate(RelicEffectScenarioDefinition definition)
    {
        if (OtherScenarioActive(definition, "activate", out RelicEffectScenarioOutcome? other)) return other!;
        if (_active && HistoryMatches(definition))
        {
            return ReadOnlyObservation(definition, "activate");
        }

        RelicEffectScenarioObservation baseline = SafeObserve(definition);
        string? refusal = ActivationRefusal(definition, baseline);
        if (refusal != null)
        {
            RelicEffectOutcomeContext refused = BaseContext(definition, "activate", refusal, false);
            refused.Expected = RelicEffectScenarioEvaluator.BaselineExpectation(definition);
            refused.Observed = baseline;
            refused.Baseline = baseline;
            refused.Seed = SeedFor(definition);
            refused.Note = "Activation refused before any game change; no DTO was applied and no history was replaced.";
            return BuildOutcome(refused);
        }

        _historyDefinition = definition;
        _baseline = baseline;
        _patched = null;
        _reverted = null;
        _conflict = null;
        _patchedPending = false;
        _revertedPending = false;
        _active = true;

        RelicEffectScenarioOperationResult apply = SafeApply(definition);
        RelicEffectScenarioObservation patched = SafeObserve(definition);
        _patched = patched;
        RelicEffectExpectation expected = RelicEffectScenarioEvaluator.BuildExpectation(definition, "active", baseline, null);
        RelicEffectEvaluation evaluation = RelicEffectScenarioEvaluator.Evaluate(definition, expected, patched);

        RelicEffectOutcomeContext context = BaseContext(definition, "activate", string.Empty, false);
        context.Expected = expected;
        context.Observed = patched;
        context.Baseline = _baseline;
        context.Patched = _patched;
        context.Reverted = null;
        context.Seed = SeedFor(definition);
        context.OperationError = apply.Error ?? string.Empty;
        if (!apply.Succeeded)
        {
            context.Status = evaluation.Match ? "APPLY_CALL_FAILED_PATCH_OBSERVED" : "APPLY_CALL_FAILED";
            context.Match = evaluation.Match;
            context.Note = "SetValueToAllTargets reported failure; the DTO remains owned by the active harness so revert or reset can retry. The evidence read is the live state only.";
        }
        else if (evaluation.Match)
        {
            context.Status = "APPLIED_PATCH_OBSERVED";
            context.Match = true;
            context.Note = "Public InventoryItemData " + (definition.Mutation == RelicEffectMutation.Add ? "effectAdditions" : "effectDeletions")
                + " requested through SetValueToAllTargets; this is a readable state observation, not a gameplay pass.";
        }
        else if (EvaluateIgnoringPendingDeletedComponents(definition, expected, patched, baseline).Match)
        {
            _patchedPending = true;
            context.Status = "APPLIED_OBSERVATION_PENDING_NEXT_FRAME";
            context.Match = false;
            context.Note = "SetValueToAllTargets returned success and only the old RelicEffect component is still visible. Unity may remove a destroyed component at the end of the frame; run observe after at least one frame before recording active evidence.";
        }
        else
        {
            context.Status = "APPLIED_PATCH_MISMATCH";
            context.Match = false;
            context.Note = "SetValueToAllTargets was requested but the live observation does not match the expected active RelicEffect/state values.";
        }
        return BuildOutcome(context);
    }

    internal RelicEffectScenarioOutcome Revert(RelicEffectScenarioDefinition definition)
    {
        if (OtherScenarioActive(definition, "revert", out RelicEffectScenarioOutcome? other)) return other!;
        if (!_active)
        {
            RelicEffectScenarioObservation live = SafeObserve(definition);
            if (HistoryMatches(definition))
            {
                RelicEffectExpectation expected = RelicEffectScenarioEvaluator.BuildExpectation(definition, "reverted", _baseline!, _conflict);
                RelicEffectEvaluation revertedCheck = RelicEffectScenarioEvaluator.Evaluate(definition, expected, live);
                _reverted = live;
                _revertedPending = false;
                RelicEffectOutcomeContext inactiveContext = BaseContext(definition, "revert", string.Empty, revertedCheck.Match);
                inactiveContext.Expected = expected;
                inactiveContext.Observed = live;
                inactiveContext.Baseline = _baseline;
                inactiveContext.Patched = _patched;
                inactiveContext.Reverted = _reverted;
                inactiveContext.Conflict = _conflict;
                inactiveContext.Seed = SeedFor(definition);
                inactiveContext.Status = revertedCheck.Match
                    ? (_conflict != null ? "ALREADY_REVERTED_CONFLICT_VALUE_PRESERVED" : "ALREADY_REVERTED_BASELINE_RESTORED")
                    : "INACTIVE_RESTORED_STATE_MISMATCH";
                inactiveContext.Note = "No override is active in this harness; RevertValueToAllTargets was not called. The observation was compared with the captured restoration expectation.";
                return BuildOutcome(inactiveContext);
            }
            RelicEffectExpectation baselineExpected = RelicEffectScenarioEvaluator.BaselineExpectation(definition);
            RelicEffectEvaluation baselineEvaluation = RelicEffectScenarioEvaluator.Evaluate(definition, baselineExpected, live);
            RelicEffectOutcomeContext baselineContext = BaseContext(definition, "revert", string.Empty, baselineEvaluation.Match);
            baselineContext.Expected = baselineExpected;
            baselineContext.Observed = live;
            baselineContext.Baseline = live;
            baselineContext.Seed = SeedFor(definition);
            baselineContext.Status = baselineEvaluation.Match ? "ALREADY_BASELINE" : "INACTIVE_BASELINE_MISMATCH";
            baselineContext.Note = "No override is active in this harness; RevertValueToAllTargets was not called." + OtherHistoryNote(definition);
            return BuildOutcome(baselineContext);
        }

        RelicEffectScenarioOperationResult result = SafeRevert(definition);
        RelicEffectScenarioObservation reverted = SafeObserve(definition);
        RelicEffectExpectation revertedExpected = RelicEffectScenarioEvaluator.BuildExpectation(definition, "reverted", _baseline!, _conflict);
        RelicEffectEvaluation evaluation = RelicEffectScenarioEvaluator.Evaluate(definition, revertedExpected, reverted);
        _reverted = reverted;
        bool pending = false;
        if (result.Succeeded && !evaluation.Match)
        {
            pending = EvaluateIgnoringPendingDeletedComponents(definition, revertedExpected, reverted, _baseline!).Match;
        }
        if (result.Succeeded)
        {
            _active = false;
            _patchedPending = false;
            _revertedPending = pending;
        }

        RelicEffectOutcomeContext context = BaseContext(definition, "revert", string.Empty, evaluation.Match && result.Succeeded);
        context.Expected = revertedExpected;
        context.Observed = reverted;
        context.Baseline = _baseline;
        context.Patched = _patched;
        context.Reverted = _reverted;
        context.Conflict = _conflict;
        context.Seed = SeedFor(definition);
        context.OperationError = result.Error ?? string.Empty;
        if (!result.Succeeded)
        {
            context.Status = evaluation.Match
                ? (_conflict != null ? "REVERT_CALL_FAILED_CONFLICT_VALUE_OBSERVED" : "REVERT_CALL_FAILED_BASELINE_OBSERVED")
                : "REVERT_CALL_FAILED";
            context.Match = evaluation.Match;
            context.Note = "RevertValueToAllTargets reported failure; the harness remains active with its DTO and history retained so revert or reset can retry.";
        }
        else if (evaluation.Match)
        {
            context.Status = _conflict != null ? "REVERTED_CONFLICT_VALUE_PRESERVED" : "REVERTED_BASELINE_RESTORED";
            context.Match = true;
            context.Note = _conflict != null
                ? "RevertValueToAllTargets returned success. The recorded later value is still readable after revert; the expected production diagnostic must be checked separately in the BepInEx log and is never auto-claimed."
                : "RevertValueToAllTargets returned success and the captured baseline values/types were observed again. Gameplay behavior remains a player observation only.";
        }
        else if (pending)
        {
            context.Status = "REVERTED_OBSERVATION_PENDING_NEXT_FRAME";
            context.Match = false;
            context.Note = "RevertValueToAllTargets returned success and only an added RelicEffect component expected to be destroyed is still visible. Unity may remove it at end of frame; run observe after at least one frame to confirm restoration. The patch DTO was released.";
        }
        else
        {
            context.Status = "REVERTED_RESTORATION_MISMATCH";
            context.Match = false;
            context.Note = "RevertValueToAllTargets returned success but the live observation does not match the restoration expectation. Inspect expected/observed and the BepInEx log.";
        }
        return BuildOutcome(context);
    }

    internal RelicEffectScenarioOutcome Reset(RelicEffectScenarioDefinition definition)
    {
        if (OtherScenarioActive(definition, "reset", out RelicEffectScenarioOutcome? other)) return other!;
        if (_active)
        {
            RelicEffectScenarioOperationResult result = SafeRevert(definition);
            RelicEffectScenarioObservation reverted = SafeObserve(definition);
            RelicEffectExpectation expected = RelicEffectScenarioEvaluator.BuildExpectation(definition, "reverted", _baseline!, _conflict);
            RelicEffectEvaluation evaluation = RelicEffectScenarioEvaluator.Evaluate(definition, expected, reverted);
            _reverted = reverted;
            bool pending = false;
            if (result.Succeeded && !evaluation.Match)
                pending = EvaluateIgnoringPendingDeletedComponents(definition, expected, reverted, _baseline!).Match;

            RelicEffectOutcomeContext context = BaseContext(definition, "reset", string.Empty, evaluation.Match && result.Succeeded);
            context.Expected = expected;
            context.Observed = reverted;
            context.Baseline = _baseline;
            context.Patched = _patched;
            context.Reverted = _reverted;
            context.Conflict = _conflict;
            context.Seed = SeedFor(definition);
            context.OperationError = result.Error ?? string.Empty;
            if (!result.Succeeded)
            {
                context.Status = evaluation.Match
                    ? (_conflict != null ? "RESET_REVERT_CALL_FAILED_CONFLICT_VALUE_OBSERVED" : "RESET_REVERT_CALL_FAILED_BASELINE_OBSERVED")
                    : "RESET_REVERT_CALL_FAILED";
                context.Match = evaluation.Match;
                context.Note = "Reset did not clear harness history because RevertValueToAllTargets reported failure; the session stays active so revert or reset can retry.";
                return BuildOutcome(context);
            }
            if (evaluation.Match)
            {
                context.Status = _conflict != null ? "RESET_REVERTED_CONFLICT_VALUE_PRESERVED" : "RESET_REVERTED_BASELINE_RESTORED";
                context.Match = true;
                context.Note = "Reset requested RevertValueToAllTargets, observed the restoration expectation and then cleared harness history. Precondition seed records persist; a raw seed is not undone by reset.";
            }
            else if (pending)
            {
                context.Status = "RESET_REVERTED_OBSERVATION_PENDING_NEXT_FRAME";
                context.Match = false;
                context.Note = "Reset requested RevertValueToAllTargets and the call returned success, but an added component may still be visible until end of frame. Harness history was cleared; run baseline status/observe on a later frame to confirm the readable state. Precondition seed records persist.";
            }
            else
            {
                context.Status = "RESET_REVERTED_RESTORATION_MISMATCH";
                context.Match = false;
                context.Note = "Reset requested RevertValueToAllTargets; the call returned success and history was cleared, but the immediate observation did not match the restoration expectation. Inspect expected/observed and the BepInEx log. Precondition seed records persist.";
            }
            ClearHistory();
            return BuildOutcome(context);
        }

        RelicEffectScenarioObservation live = SafeObserve(definition);
        if (HistoryMatches(definition))
        {
            RelicEffectExpectation expected = RelicEffectScenarioEvaluator.BuildExpectation(definition, "reverted", _baseline!, _conflict);
            RelicEffectEvaluation evaluation = RelicEffectScenarioEvaluator.Evaluate(definition, expected, live);
            _reverted = live;
            RelicEffectOutcomeContext context = BaseContext(definition, "reset", string.Empty, evaluation.Match);
            context.Expected = expected;
            context.Observed = live;
            context.Baseline = _baseline;
            context.Patched = _patched;
            context.Reverted = _reverted;
            context.Conflict = _conflict;
            context.Seed = SeedFor(definition);
            context.Status = evaluation.Match
                ? (_conflict != null ? "RESET_ALREADY_RESTORED_CONFLICT_VALUE_PRESERVED" : "RESET_ALREADY_RESTORED_BASELINE")
                : "RESET_INACTIVE_RESTORED_STATE_MISMATCH";
            context.Note = "No override is active; reset only cleared this scenario's harness history after a read-only comparison. Precondition seed records persist.";
            ClearHistory();
            return BuildOutcome(context);
        }

        RelicEffectExpectation baselineExpected = RelicEffectScenarioEvaluator.BaselineExpectation(definition);
        RelicEffectEvaluation baselineEvaluation = RelicEffectScenarioEvaluator.Evaluate(definition, baselineExpected, live);
        RelicEffectOutcomeContext baselineContext = BaseContext(definition, "reset", string.Empty, baselineEvaluation.Match);
        baselineContext.Expected = baselineExpected;
        baselineContext.Observed = live;
        baselineContext.Baseline = live;
        baselineContext.Seed = SeedFor(definition);
        baselineContext.Status = baselineEvaluation.Match ? "RESET_ALREADY_BASELINE" : "RESET_INACTIVE_BASELINE_MISMATCH";
        baselineContext.Note = "No override is active and no history existed for this scenario; reset only confirmed the live baseline observation. Precondition seed records persist." + OtherHistoryNote(definition);
        return BuildOutcome(baselineContext);
    }

    internal RelicEffectScenarioOutcome Seed(RelicEffectScenarioDefinition definition)
    {
        if (OtherScenarioActive(definition, "seed", out RelicEffectScenarioOutcome? other)) return other!;
        if (!definition.TracksAreas)
        {
            RelicEffectScenarioObservation observed = SafeObserve(definition);
            RelicEffectOutcomeContext unsupported = BaseContext(definition, "seed", "SEED_REFUSED_UNSUPPORTED_SCENARIO", false);
            unsupported.Expected = RelicEffectScenarioEvaluator.BaselineExpectation(definition);
            unsupported.Observed = observed;
            unsupported.Baseline = HistoryMatches(definition) ? _baseline : observed;
            unsupported.Patched = HistoryMatches(definition) ? _patched : null;
            unsupported.Reverted = HistoryMatches(definition) ? _reverted : null;
            unsupported.Conflict = HistoryMatches(definition) ? _conflict : null;
            unsupported.Seed = SeedFor(definition);
            unsupported.Note = "Seed only exists for area-add scenarios (mud/poison); no raw write was made.";
            return BuildOutcome(unsupported);
        }
        if (_active)
        {
            RelicEffectScenarioObservation observed = SafeObserve(definition);
            RelicEffectExpectation expected = RelicEffectScenarioEvaluator.BuildExpectation(definition, "active", _baseline!, _conflict);
            RelicEffectOutcomeContext refused = BaseContext(definition, "seed", "SEED_REFUSED_ACTIVE_SCENARIO", false);
            refused.Expected = expected;
            refused.Observed = observed;
            refused.Baseline = _baseline;
            refused.Patched = _patched;
            refused.Reverted = _reverted;
            refused.Conflict = _conflict;
            refused.Seed = SeedFor(definition);
            refused.Note = "Seed is refused while this scenario is active; no raw write was made. Seed only before activate, or revert/reset first.";
            return BuildOutcome(refused);
        }

        RelicEffectPreconditionSeedRecord? existing;
        if (_seeds.TryGetValue(definition.Id, out existing))
        {
            RelicEffectScenarioObservation observed = SafeObserve(definition);
            RelicEffectOutcomeContext already = BaseContext(definition, "seed", "SEED_ALREADY_SEEDED", false);
            already.Expected = RelicEffectScenarioEvaluator.BaselineExpectation(definition);
            already.Observed = observed;
            already.Baseline = HistoryMatches(definition) ? _baseline : observed;
            already.Patched = HistoryMatches(definition) ? _patched : null;
            already.Reverted = HistoryMatches(definition) ? _reverted : null;
            already.Conflict = HistoryMatches(definition) ? _conflict : null;
            already.Seed = existing;
            already.Note = "One precondition seed per scenario per TestMod session; no second raw write was made. Revert and reset intentionally do not undo the seed; restart/load a disposable profile to discard it.";
            return BuildOutcome(already);
        }

        RelicEffectScenarioObservation before = SafeObserve(definition);
        if (!before.InventoryReady || !string.IsNullOrEmpty(before.Error))
        {
            RelicEffectOutcomeContext failedRead = BaseContext(definition, "seed", "SEED_REFUSED_OBSERVATION_ERROR", false);
            failedRead.Expected = RelicEffectScenarioEvaluator.BaselineExpectation(definition);
            failedRead.Observed = before;
            failedRead.Baseline = before;
            failedRead.Seed = null;
            failedRead.Note = "Seed refused because the read-only area observation was unavailable; no raw write was made.";
            return BuildOutcome(failedRead);
        }
        List<RelicEffectAreaObservation> areas = before.Areas ?? new List<RelicEffectAreaObservation>();
        List<RelicEffectAreaObservation> eligible = new List<RelicEffectAreaObservation>();
        for (int index = 0; index < areas.Count; index++)
        {
            RelicEffectAreaObservation area = areas[index];
            if (!string.Equals(area.Kind, definition.AreaKind, StringComparison.Ordinal)) continue;
            if (area.IsExempt || area.IsDisabled) continue;
            eligible.Add(area);
        }
        if (eligible.Count < 2)
        {
            RelicEffectOutcomeContext insufficient = BaseContext(definition, "seed", "SEED_REFUSED_INSUFFICIENT_ENABLED_AREAS", false);
            insufficient.Expected = RelicEffectScenarioEvaluator.BaselineExpectation(definition);
            insufficient.Observed = before;
            insufficient.Baseline = before;
            insufficient.Seed = null;
            insufficient.Note = "Seed needs at least two enabled non-exempt " + definition.AreaKind + " areas so one remains claimable after the raw precondition write; no write was made.";
            return BuildOutcome(insufficient);
        }

        RelicEffectAreaObservation target = eligible[eligible.Count - 1];
        RelicEffectScenarioOperationResult write = SafeSeed(definition, target);
        RelicEffectScenarioObservation after = SafeObserve(definition);
        RelicEffectAreaObservation? afterArea = FindArea(after.Areas, target.Target, target.InstanceId);
        bool observedDisabled = afterArea != null && afterArea.IsDisabled && string.Equals(afterArea.Kind, definition.AreaKind, StringComparison.Ordinal);
        RelicEffectPreconditionSeedRecord record = new RelicEffectPreconditionSeedRecord
        {
            Scenario = definition.Id,
            Writer = RelicEffectScenarioCatalog.SeedWriter,
            Target = target.Target ?? string.Empty,
            InstanceId = target.InstanceId,
            Scene = target.Scene ?? string.Empty,
            Path = target.Path ?? string.Empty,
            Kind = target.Kind ?? string.Empty,
            Api = definition.AreaKind == "mud" ? "MudAreaEffect.EnableEffect(false)" : "PoisonAreaEffect.EnableEffect(false)",
            PriorIsDisabled = target.IsDisabled,
            IsDisabledWritten = true,
            ObservedDisabledAfter = observedDisabled,
            IsExempt = target.IsExempt,
            ObservedAfterTarget = afterArea != null ? afterArea.Target ?? string.Empty : string.Empty,
            ObservedAfterIsExempt = afterArea != null && afterArea.IsExempt
        };

        RelicEffectOutcomeContext context = BaseContext(definition, "seed", string.Empty, false);
        context.Baseline = before;
        context.Observed = after;
        context.OperationError = write.Error ?? string.Empty;
        if (!write.Succeeded)
        {
            context.Status = "SEED_WRITE_FAILED";
            context.Expected = RelicEffectScenarioEvaluator.BaselineExpectation(definition);
            context.Seed = null;
            context.Note = "The raw precondition write call failed; no seed is recorded and retry is allowed after inspecting the error.";
            return BuildOutcome(context);
        }

        _seeds[definition.Id] = record;
        context.Seed = record;
        if (!observedDisabled)
        {
            context.Status = "SEED_WRITE_NOT_OBSERVED";
            context.Expected = RelicEffectScenarioEvaluator.BaselineExpectation(definition);
            context.Note = "The raw precondition write call returned success but the target area was not observed disabled afterwards. The attempt is recorded and not repeated automatically; inspect the area before continuing.";
            return BuildOutcome(context);
        }

        RelicEffectExpectation baselineExpected = RelicEffectScenarioEvaluator.BaselineExpectation(definition);
        RelicEffectEvaluation evaluation = RelicEffectScenarioEvaluator.Evaluate(definition, baselineExpected, after);
        context.Expected = baselineExpected;
        context.Match = evaluation.Match;
        context.Status = evaluation.Match ? "SEED_APPLIED_PRECONDITION_OBSERVED" : "SEED_APPLIED_PREREQUISITES_INCOMPLETE";
        context.Note = "TestMod A raw area write simulated an external pre-disabled precondition. The seed is deliberately NOT undone by revert/reset and persists for this TestMod session; it is setup evidence, not gameplay verification.";
        return BuildOutcome(context);
    }

    internal RelicEffectScenarioOutcome Conflict(RelicEffectScenarioDefinition definition)
    {
        if (OtherScenarioActive(definition, "conflict", out RelicEffectScenarioOutcome? other)) return other!;
        if (!definition.SupportsConflictInjection)
        {
            RelicEffectScenarioObservation observed = SafeObserve(definition);
            RelicEffectOutcomeContext unsupported = BaseContext(definition, "conflict", "CONFLICT_REFUSED_UNSUPPORTED_SCENARIO", false);
            unsupported.Observed = observed;
            if (HistoryMatches(definition) && _baseline != null)
            {
                unsupported.Expected = _active
                    ? RelicEffectScenarioEvaluator.BuildExpectation(definition, "active", _baseline, _conflict)
                    : RelicEffectScenarioEvaluator.BuildExpectation(definition, "reverted", _baseline, _conflict);
                unsupported.Baseline = _baseline;
                unsupported.Patched = _patched;
                unsupported.Reverted = _reverted;
                unsupported.Conflict = _conflict;
            }
            else
            {
                unsupported.Expected = RelicEffectScenarioEvaluator.BaselineExpectation(definition);
                unsupported.Baseline = observed;
            }
            unsupported.Seed = SeedFor(definition);
            unsupported.Note = "This component-only scenario deletes/recreates the exact RelicEffect without any trap/area runtime value owned by the patch, so a later-write conflict cannot be simulated here. No write was made.";
            return BuildOutcome(unsupported);
        }
        if (!_active)
        {
            RelicEffectScenarioObservation observed = SafeObserve(definition);
            bool matchesHistory = HistoryMatches(definition);
            RelicEffectOutcomeContext inactive = BaseContext(definition, "conflict", "CONFLICT_REFUSED_NOT_ACTIVE", false);
            inactive.Observed = observed;
            inactive.Expected = matchesHistory
                ? RelicEffectScenarioEvaluator.BuildExpectation(definition, "reverted", _baseline!, _conflict)
                : RelicEffectScenarioEvaluator.BaselineExpectation(definition);
            inactive.Baseline = matchesHistory ? _baseline : observed;
            inactive.Patched = matchesHistory ? _patched : null;
            inactive.Reverted = matchesHistory ? _reverted : null;
            inactive.Conflict = matchesHistory ? _conflict : null;
            inactive.Seed = SeedFor(definition);
            inactive.Note = "No scenario is active; conflict refused and no write was made. Activate first and confirm active observation." + OtherHistoryNote(definition);
            return BuildOutcome(inactive);
        }
        if (_conflict != null)
        {
            RelicEffectScenarioObservation observed = SafeObserve(definition);
            RelicEffectExpectation expected = RelicEffectScenarioEvaluator.BuildExpectation(definition, "active", _baseline!, _conflict);
            RelicEffectOutcomeContext already = BaseContext(definition, "conflict", "CONFLICT_REFUSED_ALREADY_INJECTED", false);
            already.Expected = expected;
            already.Observed = observed;
            already.Baseline = _baseline;
            already.Patched = _patched;
            already.Reverted = _reverted;
            already.Conflict = _conflict;
            already.Seed = SeedFor(definition);
            already.Note = "One later-write simulation is allowed per active cycle; no second raw write was made. Inspect the recorded later value and revert to observe conflict handling.";
            return BuildOutcome(already);
        }
        if (_patchedPending)
        {
            RelicEffectScenarioObservation observed = SafeObserve(definition);
            RelicEffectExpectation expected = RelicEffectScenarioEvaluator.BuildExpectation(definition, "active", _baseline!, null);
            RelicEffectOutcomeContext pending = BaseContext(definition, "conflict", "CONFLICT_REFUSED_PATCH_OBSERVATION_PENDING", false);
            pending.Expected = expected;
            pending.Observed = observed;
            pending.Baseline = _baseline;
            pending.Patched = _patched;
            pending.Seed = SeedFor(definition);
            pending.Note = "The active observation is still waiting for Unity's end-of-frame component removal; no write was made. Run observe after at least one frame and retry conflict only if the active state matches.";
            return BuildOutcome(pending);
        }

        RelicEffectScenarioObservation live = SafeObserve(definition);
        RelicEffectExpectation expectedNoConflict = RelicEffectScenarioEvaluator.BuildExpectation(definition, "active", _baseline!, null);
        RelicEffectEvaluation noConflictEvaluation = RelicEffectScenarioEvaluator.Evaluate(definition, expectedNoConflict, live);
        if (!noConflictEvaluation.Match)
        {
            RelicEffectOutcomeContext mismatch = BaseContext(definition, "conflict", "CONFLICT_REFUSED_ACTIVE_STATE_MISMATCH", false);
            mismatch.Expected = expectedNoConflict;
            mismatch.Observed = live;
            mismatch.Baseline = _baseline;
            mismatch.Patched = _patched;
            mismatch.Seed = SeedFor(definition);
            mismatch.Note = "The live active observation no longer matches the expected patched state, so injecting a later write would be ambiguous; no write was made. Inspect observe evidence first.";
            return BuildOutcome(mismatch);
        }

        RelicEffectConflictRecord candidate = new RelicEffectConflictRecord
        {
            Scenario = definition.Id,
            Writer = RelicEffectScenarioCatalog.ConflictWriter,
            Injection = "scenario-raw-write",
            RelicId = definition.RelicId,
            EffectName = definition.EffectShortName,
            AreaLabel = definition.AreaKind ?? string.Empty
        };
        RelicEffectScenarioOperationResult write;
        if (definition.TracksTrap)
        {
            RelicEffectTrapObservation? trap = live.Trap;
            if (trap == null || !trap.Available || !trap.AvoidTrapDamage.HasValue)
            {
                RelicEffectOutcomeContext noTarget = BaseContext(definition, "conflict", "CONFLICT_REFUSED_NO_OWNED_TARGET", false);
                noTarget.Expected = expectedNoConflict;
                noTarget.Observed = live;
                noTarget.Baseline = _baseline;
                noTarget.Patched = _patched;
                noTarget.Seed = SeedFor(definition);
                noTarget.Note = "No readable trap target was available for the later-write simulation; no write was made.";
                return BuildOutcome(noTarget);
            }
            candidate.TargetKind = "trap";
            candidate.Target = trap.Target ?? string.Empty;
            candidate.InstanceId = trap.InstanceId;
            candidate.Scene = trap.Scene ?? string.Empty;
            candidate.Path = trap.Path ?? string.Empty;
            candidate.FieldName = "AvoidTrapDamage";
            candidate.WriteApi = "CheckTrap.AvoidTrapDamage";
            candidate.PatchedValue = expectedNoConflict.ExpectedAvoidTrapDamage;
            candidate.ValueWritten = !candidate.PatchedValue;
            candidate.ExpectedProductionDiagnostic = RelicEffectScenarioDiagnostics.ExpectedConflictDiagnostic(candidate);
            write = SafeWriteTrap(candidate.ValueWritten);
        }
        else
        {
            RelicEffectAreaExpectation? targetExpectation = null;
            RelicEffectAreaObservation? targetArea = null;
            for (int index = 0; index < expectedNoConflict.Areas.Count; index++)
            {
                RelicEffectAreaExpectation expectedArea = expectedNoConflict.Areas[index];
                if (expectedArea.Role != "patch-owned") continue;
                RelicEffectAreaObservation? observedArea = FindArea(live.Areas, expectedArea.Target, expectedArea.InstanceId);
                if (observedArea == null) continue;
                targetExpectation = expectedArea;
                targetArea = observedArea;
                break;
            }
            if (targetExpectation == null || targetArea == null)
            {
                RelicEffectOutcomeContext noTarget = BaseContext(definition, "conflict", "CONFLICT_REFUSED_NO_OWNED_TARGET", false);
                noTarget.Expected = expectedNoConflict;
                noTarget.Observed = live;
                noTarget.Baseline = _baseline;
                noTarget.Patched = _patched;
                noTarget.Seed = SeedFor(definition);
                noTarget.Note = "No live patch-owned area target was available for the later-write simulation; no write was made.";
                return BuildOutcome(noTarget);
            }
            candidate.TargetKind = "area";
            candidate.Target = targetExpectation.Target ?? string.Empty;
            candidate.InstanceId = targetExpectation.InstanceId;
            candidate.Scene = targetExpectation.Scene ?? string.Empty;
            candidate.Path = targetExpectation.Path ?? string.Empty;
            candidate.FieldName = "IsDisabled";
            candidate.WriteApi = definition.AreaKind == "mud"
                ? "MudAreaEffect.EnableEffect(true) raw external-style call writes IsDisabled=false"
                : "PoisonAreaEffect.EnableEffect(true) raw external-style call writes IsDisabled=false";
            candidate.PatchedValue = targetExpectation.ExpectedIsDisabled;
            candidate.ValueWritten = !candidate.PatchedValue;
            candidate.ExpectedProductionDiagnostic = RelicEffectScenarioDiagnostics.ExpectedConflictDiagnostic(candidate);
            write = SafeWriteArea(definition, targetArea, candidate.ValueWritten);
        }

        if (!write.Succeeded)
        {
            RelicEffectOutcomeContext failed = BaseContext(definition, "conflict", "CONFLICT_WRITE_FAILED", false);
            failed.Expected = expectedNoConflict;
            failed.Observed = live;
            failed.Baseline = _baseline;
            failed.Patched = _patched;
            failed.Seed = SeedFor(definition);
            failed.OperationError = write.Error ?? string.Empty;
            failed.Note = "The raw later-write call failed; no conflict record was stored and retry is allowed after inspecting the error.";
            return BuildOutcome(failed);
        }

        RelicEffectScenarioObservation after = SafeObserve(definition);
        bool readableValue;
        bool identityMatch;
        bool valueAfter;
        ReadControlledValue(candidate, after, out readableValue, out identityMatch, out valueAfter);
        if (readableValue) candidate.ObservedAfter = valueAfter;
        bool writeObserved = readableValue && identityMatch && valueAfter == candidate.ValueWritten;
        RelicEffectOutcomeContext context = BaseContext(definition, "conflict", string.Empty, false);
        context.Observed = after;
        context.Baseline = _baseline;
        context.Patched = _patched;
        context.Reverted = _reverted;
        context.Conflict = null;
        context.Seed = SeedFor(definition);
        context.OperationError = write.Error ?? string.Empty;
        if (!writeObserved)
        {
            context.Expected = expectedNoConflict;
            context.Status = "CONFLICT_WRITE_NOT_OBSERVED";
            context.Note = "The raw later-write call returned success but the later value/target identity was not observed afterwards; no conflict record was stored and the later value is not claimed as preserved.";
            return BuildOutcome(context);
        }

        _conflict = candidate;
        RelicEffectExpectation expectedWithConflict = RelicEffectScenarioEvaluator.BuildExpectation(definition, "active", _baseline!, candidate);
        RelicEffectEvaluation evaluation = RelicEffectScenarioEvaluator.Evaluate(definition, expectedWithConflict, after);
        context.Expected = expectedWithConflict;
        context.Conflict = candidate;
        context.Match = evaluation.Match;
        context.Status = evaluation.Match ? "CONFLICT_LATER_WRITE_OBSERVED" : "CONFLICT_LATER_WRITE_OBSERVED_WITH_STATE_MISMATCH";
        context.Note = "TestMod A applied a raw public-value later write to simulate an external writer; it is not third-party attribution evidence. The harness did not overwrite the later write after recording it. Production's conflict diagnostic is expected only when revert stops the Relic consequence; inspect the BepInEx log separately. diagnosticObservedByScenario=false.";
        return BuildOutcome(context);
    }

    private RelicEffectScenarioOutcome ReadOnlyObservation(RelicEffectScenarioDefinition definition, string action)
    {
        if (OtherScenarioActive(definition, action, out RelicEffectScenarioOutcome? other)) return other!;
        RelicEffectScenarioObservation live = SafeObserve(definition);
        bool matchesHistory = HistoryMatches(definition);
        if (_active)
        {
            RelicEffectExpectation expectedNoConflict = RelicEffectScenarioEvaluator.BuildExpectation(definition, "active", _baseline!, null);
            RelicEffectEvaluation evaluation = RelicEffectScenarioEvaluator.Evaluate(definition, expectedNoConflict, live);
            bool wasPending = _patchedPending;
            if (wasPending)
            {
                _patched = live;
                _patchedPending = false;
                evaluation = RelicEffectScenarioEvaluator.Evaluate(definition, expectedNoConflict, live);
            }
            if (_conflict == null && !evaluation.Match)
            {
                TryRecordObservedDrift(definition, live, expectedNoConflict);
            }
            RelicEffectExpectation finalExpected = expectedNoConflict;
            if (_conflict != null)
            {
                finalExpected = RelicEffectScenarioEvaluator.BuildExpectation(definition, "active", _baseline!, _conflict);
                evaluation = RelicEffectScenarioEvaluator.Evaluate(definition, finalExpected, live);
            }

            RelicEffectOutcomeContext context = BaseContext(definition, action, string.Empty, evaluation.Match);
            context.Expected = finalExpected;
            context.Observed = live;
            context.Baseline = _baseline;
            context.Patched = _patched;
            context.Reverted = _reverted;
            context.Conflict = _conflict;
            context.Seed = SeedFor(definition);
            if (wasPending && evaluation.Match)
            {
                context.Status = action == "activate"
                    ? "ALREADY_ACTIVE_PATCH_OBSERVED"
                    : (action == "status" ? "ACTIVE_EXPECTED_OBSERVED" : "ACTIVE_PATCH_OBSERVED");
                context.Note = "Next-frame observation confirmed the pending end-of-frame RelicEffect removal; read-only, no game change was requested.";
            }
            else if (_conflict != null && evaluation.Match)
            {
                context.Status = _conflict.Injection == "observed-drift"
                    ? "ACTIVE_DRIFT_LATER_VALUE_OBSERVED"
                    : "ACTIVE_CONFLICT_LATER_VALUE_OBSERVED";
                context.Note = _conflict.Injection == "observed-drift"
                    ? "The live state showed a controlled target at the opposite of the expected patched value; the scenario recorded the readable later value for revert evidence and did not overwrite it. No writer attribution is claimed."
                    : "The recorded conflict later value remains readable while the patch is active; read-only, no write was requested. Revert to exercise production conflict handling.";
            }
            else if (_conflict != null)
            {
                context.Status = action == "activate" ? "ALREADY_ACTIVE_STATE_MISMATCH" : "ACTIVE_CONFLICT_STATE_MISMATCH";
                context.Note = "The live active observation does not match the current expectation (including a recorded conflict later value). Inspect expected/observed; no write was requested.";
            }
            else if (evaluation.Match)
            {
                context.Status = action == "activate"
                    ? "ALREADY_ACTIVE_PATCH_OBSERVED"
                    : (action == "status" ? "ACTIVE_EXPECTED_OBSERVED" : "ACTIVE_PATCH_OBSERVED");
                context.Note = "Read-only observation; the live state matches the expected active RelicEffect/runtime values; no game change was requested.";
            }
            else
            {
                context.Status = action == "activate"
                    ? "ALREADY_ACTIVE_STATE_MISMATCH"
                    : (action == "status" ? "ACTIVE_MISMATCH" : "ACTIVE_PATCH_MISMATCH");
                context.Note = "Read-only observation; no game change was requested. The live state differs from the expected active RelicEffect/runtime values.";
            }
            return BuildOutcome(context);
        }

        if (matchesHistory)
        {
            RelicEffectExpectation expected = RelicEffectScenarioEvaluator.BuildExpectation(definition, "reverted", _baseline!, _conflict);
            RelicEffectEvaluation evaluation = RelicEffectScenarioEvaluator.Evaluate(definition, expected, live);
            bool wasPending = _revertedPending;
            _reverted = live;
            _revertedPending = false;
            RelicEffectOutcomeContext context = BaseContext(definition, action, string.Empty, evaluation.Match);
            context.Expected = expected;
            context.Observed = live;
            context.Baseline = _baseline;
            context.Patched = _patched;
            context.Reverted = _reverted;
            context.Conflict = _conflict;
            context.Seed = SeedFor(definition);
            if (evaluation.Match)
            {
                context.Status = _conflict != null ? "REVERTED_CONFLICT_VALUE_PRESERVED" : "REVERTED_BASELINE_RESTORED";
                context.Note = wasPending
                    ? "Next-frame observation confirmed the pending end-of-frame RelicEffect removal after revert; the restored/conflict values match. Read-only, no game change was requested."
                    : "Read-only observation of the restored state for the recorded scenario; no game change was requested.";
            }
            else
            {
                context.Status = "RESTORATION_MISMATCH";
                context.Note = "Read-only observation; the live state differs from the recorded restoration expectation. No game change was requested.";
            }
            return BuildOutcome(context);
        }

        RelicEffectExpectation baselineExpected = RelicEffectScenarioEvaluator.BaselineExpectation(definition);
        RelicEffectEvaluation baselineEvaluation = RelicEffectScenarioEvaluator.Evaluate(definition, baselineExpected, live);
        RelicEffectOutcomeContext baselineContext = BaseContext(definition, action, string.Empty, baselineEvaluation.Match);
        baselineContext.Expected = baselineExpected;
        baselineContext.Observed = live;
        baselineContext.Baseline = live;
        baselineContext.Seed = SeedFor(definition);
        if (action == "status")
        {
            baselineContext.Status = baselineEvaluation.Match ? "INACTIVE_BASELINE_OBSERVED" : "INACTIVE_BASELINE_MISMATCH";
        }
        else if (action == "observe")
        {
            baselineContext.Status = baselineEvaluation.Match ? "BASELINE_OBSERVED" : "BASELINE_MISMATCH";
        }
        else
        {
            baselineContext.Status = baselineEvaluation.Match ? "ALREADY_ACTIVE_BASELINE_OBSERVED" : "ALREADY_ACTIVE_STATE_MISMATCH";
        }
        baselineContext.Note = "Read-only baseline observation; no game change was requested." + OtherHistoryNote(definition);
        return BuildOutcome(baselineContext);
    }

    private void TryRecordObservedDrift(
        RelicEffectScenarioDefinition definition,
        RelicEffectScenarioObservation live,
        RelicEffectExpectation expectedNoConflict)
    {
        RelicEffectConflictRecord candidate = new RelicEffectConflictRecord
        {
            Scenario = definition.Id,
            Writer = RelicEffectScenarioCatalog.DriftWriter,
            Injection = "observed-drift",
            RelicId = definition.RelicId,
            EffectName = definition.EffectShortName,
            AreaLabel = definition.AreaKind ?? string.Empty
        };
        if (definition.TracksTrap)
        {
            RelicEffectTrapObservation? trap = live.Trap;
            if (trap == null || !trap.Available || !trap.AvoidTrapDamage.HasValue) return;
            bool expectedValue = expectedNoConflict.ExpectedAvoidTrapDamage;
            if (trap.AvoidTrapDamage.Value == expectedValue) return;
            if (trap.Count != 1 || !string.Equals(trap.Target, expectedNoConflict.TrapTarget, StringComparison.Ordinal)
                || trap.InstanceId != expectedNoConflict.TrapInstanceId) return;
            candidate.TargetKind = "trap";
            candidate.Target = trap.Target ?? string.Empty;
            candidate.InstanceId = trap.InstanceId;
            candidate.Scene = trap.Scene ?? string.Empty;
            candidate.Path = trap.Path ?? string.Empty;
            candidate.FieldName = "AvoidTrapDamage";
            candidate.WriteApi = "unrecorded external/player write (observed only)";
            candidate.PatchedValue = expectedValue;
            candidate.ValueWritten = trap.AvoidTrapDamage.Value;
            candidate.ObservedAfter = trap.AvoidTrapDamage.Value;
            candidate.ExpectedProductionDiagnostic = RelicEffectScenarioDiagnostics.ExpectedConflictDiagnostic(candidate);
            candidate.DiagnosticCaptureHint = "A drift was observed during a read-only observation, not written by this scenario. No attribution is claimed. If revert preserves the readable later value, inspect BepInEx log Error entries separately for the production diagnostic.";
            _conflict = candidate;
            return;
        }
        if (definition.TracksAreas)
        {
            for (int index = 0; index < expectedNoConflict.Areas.Count; index++)
            {
                RelicEffectAreaExpectation expectedArea = expectedNoConflict.Areas[index];
                if (expectedArea.Role != "patch-owned") continue;
                RelicEffectAreaObservation? actual = FindArea(live.Areas, expectedArea.Target, expectedArea.InstanceId);
                if (actual == null) continue;
                if (actual.IsDisabled == expectedArea.ExpectedIsDisabled) continue;
                candidate.TargetKind = "area";
                candidate.Target = expectedArea.Target ?? string.Empty;
                candidate.InstanceId = expectedArea.InstanceId;
                candidate.Scene = expectedArea.Scene ?? string.Empty;
                candidate.Path = expectedArea.Path ?? string.Empty;
                candidate.FieldName = "IsDisabled";
                candidate.WriteApi = "unrecorded external/player write (observed only)";
                candidate.PatchedValue = expectedArea.ExpectedIsDisabled;
                candidate.ValueWritten = actual.IsDisabled;
                candidate.ObservedAfter = actual.IsDisabled;
                candidate.ExpectedProductionDiagnostic = RelicEffectScenarioDiagnostics.ExpectedConflictDiagnostic(candidate);
                candidate.DiagnosticCaptureHint = "A drift was observed during a read-only observation, not written by this scenario. No attribution is claimed. If revert preserves the readable later value, inspect BepInEx log Error entries separately for the production diagnostic.";
                _conflict = candidate;
                return;
            }
        }
    }

    private static string? ActivationRefusal(RelicEffectScenarioDefinition definition, RelicEffectScenarioObservation observation)
    {
        if (!observation.InventoryReady) return "ACTIVATE_REFUSED_INVENTORY_UNAVAILABLE";
        if (!string.IsNullOrEmpty(observation.Error)) return "ACTIVATE_REFUSED_OBSERVATION_ERROR";
        if (!observation.Owned) return "ACTIVATE_REFUSED_NOT_OWNED";
        if (!observation.Equipped) return "ACTIVATE_REFUSED_NOT_EQUIPPED";
        if (!observation.RelicRead) return "ACTIVATE_REFUSED_RELIC_UNREADABLE";
        if (string.IsNullOrEmpty(observation.RelicTarget) || string.IsNullOrEmpty(observation.Scene)) return "ACTIVATE_REFUSED_IDENTITY_MISSING";

        RelicEffectExpectation baselineExpected = RelicEffectScenarioEvaluator.BaselineExpectation(definition);
        RelicEffectEvaluation components = RelicEffectScenarioEvaluator.Evaluate(definition, baselineExpected, observation);
        bool componentMismatch = false;
        for (int index = 0; index < components.Mismatches.Count; index++)
        {
            string mismatch = components.Mismatches[index];
            if (mismatch.StartsWith("relic-effects-", StringComparison.Ordinal)) { componentMismatch = true; break; }
        }
        if (componentMismatch) return "ACTIVATE_REFUSED_RELIC_EFFECT_BASELINE_MISMATCH";

        if (definition.TracksTrap)
        {
            RelicEffectTrapObservation? trap = observation.Trap;
            if (trap == null) return "ACTIVATE_REFUSED_TRAP_OBSERVATION_MISSING";
            if (trap.Count == 0) return "ACTIVATE_REFUSED_NO_TRAP_TARGET";
            if (trap.Count > 1) return "ACTIVATE_REFUSED_AMBIGUOUS_TRAP_TARGET";
            if (!trap.Available || !trap.AvoidTrapDamage.HasValue) return "ACTIVATE_REFUSED_TRAP_UNREADABLE";
            if (string.IsNullOrEmpty(trap.Target) || string.IsNullOrEmpty(trap.Scene)) return "ACTIVATE_REFUSED_TRAP_IDENTITY_MISSING";
            if (!trap.ActiveInHierarchy) return "ACTIVATE_REFUSED_TRAP_INACTIVE";
            if (!trap.AvoidTrapDamage.Value) return "ACTIVATE_REFUSED_TRAP_BASELINE_NOT_PROTECTED";
        }

        if (definition.TracksAreas)
        {
            List<RelicEffectAreaObservation> areas = observation.Areas ?? new List<RelicEffectAreaObservation>();
            int claimable = 0;
            int preDisabled = 0;
            int exemptEnabled = 0;
            for (int index = 0; index < areas.Count; index++)
            {
                RelicEffectAreaObservation area = areas[index];
                if (!string.Equals(area.Kind, definition.AreaKind, StringComparison.Ordinal)) return "ACTIVATE_REFUSED_AREA_KIND_MISMATCH";
                if (!area.ActiveInHierarchy) return "ACTIVATE_REFUSED_AREA_INACTIVE";
                if (string.IsNullOrEmpty(area.Target) || string.IsNullOrEmpty(area.Scene)) return "ACTIVATE_REFUSED_AREA_IDENTITY_MISSING";
                if (!area.IsExempt && !area.IsDisabled) claimable++;
                if (!area.IsExempt && area.IsDisabled) preDisabled++;
                if (area.IsExempt && !area.IsDisabled) exemptEnabled++;
            }
            if (claimable < definition.ClaimableEnabledMin) return "ACTIVATE_REFUSED_NO_CLAIMABLE_ENABLED_AREA";
            if (preDisabled < definition.PreDisabledMin) return "ACTIVATE_REFUSED_NO_PRE_DISABLED_AREA";
            if (exemptEnabled < definition.ExemptEnabledMin) return "ACTIVATE_REFUSED_NO_EXEMPT_ENABLED_MUD_AREA";
        }

        if (!RelicEffectScenarioEvaluator.Evaluate(definition, baselineExpected, observation).Match)
            return "ACTIVATE_REFUSED_BASELINE_MISMATCH";
        return null;
    }

    private RelicEffectEvaluation EvaluateIgnoringPendingDeletedComponents(
        RelicEffectScenarioDefinition definition,
        RelicEffectExpectation expectation,
        RelicEffectScenarioObservation observed,
        RelicEffectScenarioObservation baseline)
    {
        RelicEffectScenarioObservation filtered = new RelicEffectScenarioObservation
        {
            InventoryReady = observed.InventoryReady,
            Owned = observed.Owned,
            Equipped = observed.Equipped,
            RelicRead = observed.RelicRead,
            RelicTarget = observed.RelicTarget,
            RelicPath = observed.RelicPath,
            RelicScene = observed.RelicScene,
            RelicInstanceId = observed.RelicInstanceId,
            Scene = observed.Scene,
            Trap = observed.Trap,
            Areas = observed.Areas,
            OtherComponents = observed.OtherComponents,
            Error = observed.Error
        };
        List<int> baselineIds = new List<int>();
        for (int index = 0; index < baseline.RelicEffects.Count; index++)
            baselineIds.Add(baseline.RelicEffects[index].InstanceId);
        for (int index = 0; index < observed.RelicEffects.Count; index++)
        {
            RelicEffectComponentObservation component = observed.RelicEffects[index];
            bool isBaselineInstance = baselineIds.Contains(component.InstanceId);
            if (definition.Mutation == RelicEffectMutation.Delete)
            {
                if (isBaselineInstance) continue;
            }
            else
            {
                if (!isBaselineInstance) continue;
            }
            filtered.RelicEffects.Add(component);
        }
        return RelicEffectScenarioEvaluator.Evaluate(definition, expectation, filtered);
    }

    private bool OtherScenarioActive(
        RelicEffectScenarioDefinition definition,
        string action,
        out RelicEffectScenarioOutcome? outcome)
    {
        outcome = null;
        if (!_active || _historyDefinition == null || string.Equals(_historyDefinition.Id, definition.Id, StringComparison.Ordinal))
            return false;
        RelicEffectScenarioObservation observed = SafeObserve(definition);
        RelicEffectOutcomeContext context = BaseContext(definition, action, "OTHER_SCENARIO_ACTIVE", false);
        context.Observed = observed;
        context.Seed = SeedFor(definition);
        context.Note = "Scenario '" + _historyDefinition.Id + "' is active in this harness. No read/write action was executed for '"
            + definition.Id + "'; only its read-only state was captured. Revert or reset the active scenario first.";
        outcome = BuildOutcome(context);
        return true;
    }

    private RelicEffectOutcomeContext BaseContext(
        RelicEffectScenarioDefinition definition,
        string action,
        string status,
        bool match)
    {
        return new RelicEffectOutcomeContext
        {
            Definition = definition,
            Action = action ?? string.Empty,
            Status = status ?? string.Empty,
            Match = match
        };
    }

    private bool HistoryMatches(RelicEffectScenarioDefinition definition)
    {
        return _historyDefinition != null
            && string.Equals(_historyDefinition.Id, definition.Id, StringComparison.Ordinal)
            && (_baseline != null);
    }

    private string OtherHistoryNote(RelicEffectScenarioDefinition definition)
    {
        if (_historyDefinition != null && !HistoryMatches(definition) && _baseline != null)
            return " Harness history currently belongs to scenario '" + _historyDefinition.Id + "' and was not modified by this command.";
        return string.Empty;
    }

    private RelicEffectPreconditionSeedRecord? SeedFor(RelicEffectScenarioDefinition definition)
    {
        RelicEffectPreconditionSeedRecord? record;
        return _seeds.TryGetValue(definition.Id, out record) ? record : null;
    }

    private RelicEffectScenarioObservation SafeObserve(RelicEffectScenarioDefinition definition)
    {
        try
        {
            RelicEffectScenarioObservation? observation = _io.Observe(definition);
            if (observation == null) return new RelicEffectScenarioObservation { Error = "MissingObservation" };
            return observation;
        }
        catch (Exception ex)
        {
            return new RelicEffectScenarioObservation { Error = Describe(ex) };
        }
    }

    private RelicEffectScenarioOperationResult SafeApply(RelicEffectScenarioDefinition definition)
    {
        return SafeOperation(delegate { return _io.Apply(definition); }, "MissingApplyResult");
    }

    private RelicEffectScenarioOperationResult SafeRevert(RelicEffectScenarioDefinition definition)
    {
        return SafeOperation(delegate { return _io.Revert(definition); }, "MissingRevertResult");
    }

    private RelicEffectScenarioOperationResult SafeSeed(
        RelicEffectScenarioDefinition definition,
        RelicEffectAreaObservation target)
    {
        return SafeOperation(delegate { return _io.SeedPreDisabled(definition, target); }, "MissingSeedResult");
    }

    private RelicEffectScenarioOperationResult SafeWriteTrap(bool value)
    {
        return SafeOperation(delegate { return _io.WriteTrapValue(value); }, "MissingTrapWriteResult");
    }

    private RelicEffectScenarioOperationResult SafeWriteArea(
        RelicEffectScenarioDefinition definition,
        RelicEffectAreaObservation target,
        bool isDisabled)
    {
        return SafeOperation(delegate { return _io.WriteAreaValue(definition, target, isDisabled); }, "MissingAreaWriteResult");
    }

    private static RelicEffectScenarioOperationResult SafeOperation(
        Func<RelicEffectScenarioOperationResult> operation,
        string missingMessage)
    {
        try
        {
            RelicEffectScenarioOperationResult? result = operation();
            return result ?? RelicEffectScenarioOperationResult.Failed(missingMessage);
        }
        catch (Exception ex)
        {
            return RelicEffectScenarioOperationResult.Failed(Describe(ex));
        }
    }

    private static string Describe(Exception ex)
    {
        return ex.GetType().Name + ":" + (ex.Message ?? string.Empty);
    }

    private static RelicEffectAreaObservation? FindArea(
        List<RelicEffectAreaObservation>? areas,
        string target,
        int instanceId)
    {
        if (areas == null) return null;
        for (int index = 0; index < areas.Count; index++)
        {
            RelicEffectAreaObservation area = areas[index];
            if (area.InstanceId == instanceId && string.Equals(area.Target, target, StringComparison.Ordinal))
                return area;
        }
        return null;
    }

    private static void ReadControlledValue(
        RelicEffectConflictRecord conflict,
        RelicEffectScenarioObservation observation,
        out bool readableValue,
        out bool identityMatch,
        out bool value)
    {
        readableValue = false;
        identityMatch = false;
        value = false;
        if (observation == null) return;
        if (conflict.TargetKind == "trap")
        {
            RelicEffectTrapObservation? trap = observation.Trap;
            if (trap == null || !trap.Available || !trap.AvoidTrapDamage.HasValue) return;
            readableValue = true;
            value = trap.AvoidTrapDamage.Value;
            identityMatch = trap.Count == 1
                && string.Equals(trap.Target, conflict.Target, StringComparison.Ordinal)
                && trap.InstanceId == conflict.InstanceId
                && string.Equals(trap.Scene, conflict.Scene, StringComparison.Ordinal);
            return;
        }
        RelicEffectAreaObservation? area = FindArea(observation.Areas, conflict.Target, conflict.InstanceId);
        if (area == null) return;
        readableValue = true;
        value = area.IsDisabled;
        identityMatch = string.Equals(area.Scene, conflict.Scene, StringComparison.Ordinal)
            && string.Equals(area.Path, conflict.Path, StringComparison.Ordinal);
    }

    private void ClearHistory()
    {
        _historyDefinition = null;
        _baseline = null;
        _patched = null;
        _reverted = null;
        _conflict = null;
        _active = false;
        _patchedPending = false;
        _revertedPending = false;
    }

    private RelicEffectScenarioOutcome BuildOutcome(RelicEffectOutcomeContext context)
    {
        bool sessionActive = _active;
        string activeScenario = _active && _historyDefinition != null ? _historyDefinition.Id : string.Empty;
        string historyScenario = _historyDefinition != null ? _historyDefinition.Id : string.Empty;
        bool sessionConflict = _conflict != null;
        string evidenceLine = RelicEffectScenarioJson.BuildEvidenceLine(
            _owner, context, sessionActive, activeScenario, historyScenario, sessionConflict);
        string compactStatus = context.Status ?? string.Empty;
        string consoleLine = "[statstest] reliceffect " + context.Definition.Id + " " + context.Action
            + ": status=" + compactStatus
            + " match=" + (context.Match ? "true" : "false")
            + " | test-only not-gameplay-pass | evidence=" + RelicEffectScenarioCatalog.Marker + " JSON in BepInEx log";
        return new RelicEffectScenarioOutcome
        {
            Scenario = context.Definition.Id,
            Action = context.Action,
            Status = compactStatus,
            Match = context.Match,
            EvidenceLine = evidenceLine,
            ConsoleLine = consoleLine
        };
    }
}

internal static class RelicEffectScenarioJson
{
    internal static string Quote(string? value)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('"');
        if (value != null)
        {
            for (int index = 0; index < value.Length; index++)
            {
                char current = value[index];
                switch (current)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (current < 0x20 || current == '\u2028' || current == '\u2029')
                            sb.Append("\\u").Append(((int)current).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            sb.Append(current);
                        break;
                }
            }
        }
        sb.Append('"');
        return sb.ToString();
    }

    internal static void AppendString(StringBuilder sb, ref bool first, string name, string? value)
    {
        if (!first) sb.Append(',');
        first = false;
        sb.Append(Quote(name)).Append(':').Append(Quote(value));
    }

    internal static void AppendBool(StringBuilder sb, ref bool first, string name, bool value)
    {
        if (!first) sb.Append(',');
        first = false;
        sb.Append(Quote(name)).Append(':').Append(value ? "true" : "false");
    }

    internal static void AppendNullableBool(StringBuilder sb, ref bool first, string name, bool? value)
    {
        if (!first) sb.Append(',');
        first = false;
        sb.Append(Quote(name)).Append(':').Append(value.HasValue ? (value.Value ? "true" : "false") : "null");
    }

    internal static void AppendInt(StringBuilder sb, ref bool first, string name, int value)
    {
        if (!first) sb.Append(',');
        first = false;
        sb.Append(Quote(name)).Append(':').Append(value.ToString(CultureInfo.InvariantCulture));
    }

    internal static void AppendRaw(StringBuilder sb, ref bool first, string name, string rawJson)
    {
        if (!first) sb.Append(',');
        first = false;
        sb.Append(Quote(name)).Append(':').Append(rawJson);
    }

    internal static void AppendStringArray(StringBuilder sb, ref bool first, string name, List<string>? values)
    {
        StringBuilder array = new StringBuilder();
        array.Append('[');
        if (values != null)
        {
            for (int index = 0; index < values.Count; index++)
            {
                if (index > 0) array.Append(',');
                array.Append(Quote(values[index]));
            }
        }
        array.Append(']');
        AppendRaw(sb, ref first, name, array.ToString());
    }

    private static void AppendIntArray(StringBuilder sb, ref bool first, string name, List<int>? values)
    {
        StringBuilder array = new StringBuilder();
        array.Append('[');
        if (values != null)
        {
            for (int index = 0; index < values.Count; index++)
            {
                if (index > 0) array.Append(',');
                array.Append(values[index].ToString(CultureInfo.InvariantCulture));
            }
        }
        array.Append(']');
        AppendRaw(sb, ref first, name, array.ToString());
    }

    internal static string BuildEvidenceLine(
        string owner,
        RelicEffectOutcomeContext context,
        bool sessionActive,
        string activeScenario,
        string historyScenario,
        bool sessionConflict)
    {
        RelicEffectExpectation? expected = context.Expected;
        RelicEffectScenarioObservation? observed = context.Observed;
        RelicEffectScenarioObservation? baseline = context.Baseline;
        StringBuilder sb = new StringBuilder();
        sb.Append(RelicEffectScenarioCatalog.Marker).Append(' ');
        sb.Append('{');
        bool first = true;
        AppendString(sb, ref first, "schema", RelicEffectScenarioCatalog.Schema);
        AppendString(sb, ref first, "owner", owner ?? string.Empty);
        AppendString(sb, ref first, "scenario", context.Definition.Id);
        AppendString(sb, ref first, "action", context.Action);
        AppendString(sb, ref first, "status", context.Status);
        AppendString(sb, ref first, "classification", RelicEffectScenarioCatalog.Classification);
        AppendBool(sb, ref first, "gameplayEffectVerified", false);
        AppendString(sb, ref first, "claimScope", RelicEffectScenarioCatalog.ClaimScope);
        AppendBool(sb, ref first, "playerObservationRequired", true);
        AppendString(sb, ref first, "relicId", context.Definition.RelicId);
        AppendString(sb, ref first, "effectType", context.Definition.EffectTypeName);
        AppendString(sb, ref first, "writePath", context.Definition.WritePath);
        AppendString(sb, ref first, "phase", expected != null ? expected.Phase : "none");
        AppendBool(sb, ref first, "match", context.Match);
        AppendRaw(sb, ref first, "session", SessionJson(sessionActive, activeScenario, historyScenario, sessionConflict, context.Seed != null));
        AppendRaw(sb, ref first, "expected", ExpectationJson(expected));
        AppendRaw(sb, ref first, "observed", ObservationJson(observed));
        AppendRaw(sb, ref first, "baseline", ObservationJson(baseline));
        AppendRaw(sb, ref first, "patched", ObservationJson(context.Patched));
        AppendRaw(sb, ref first, "reverted", ObservationJson(context.Reverted));
        AppendRaw(sb, ref first, "verification", VerificationJson(context, expected, observed, baseline));
        AppendRaw(sb, ref first, "preconditionSeed", SeedJson(context.Seed));
        AppendRaw(sb, ref first, "conflictWrite", ConflictJson(context.Conflict));
        AppendString(sb, ref first, "operationError", context.OperationError ?? string.Empty);
        AppendString(sb, ref first, "note", context.Note ?? string.Empty);
        sb.Append('}');
        return sb.ToString();
    }

    private static string SessionJson(
        bool active,
        string activeScenario,
        string historyScenario,
        bool conflictInjected,
        bool seedInSession)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        AppendBool(sb, ref first, "active", active);
        AppendString(sb, ref first, "activeScenario", activeScenario ?? string.Empty);
        AppendString(sb, ref first, "historyScenario", historyScenario ?? string.Empty);
        AppendBool(sb, ref first, "conflictInjected", conflictInjected);
        AppendBool(sb, ref first, "seedInSession", seedInSession);
        sb.Append('}');
        return sb.ToString();
    }

    internal static string ExpectationJson(RelicEffectExpectation? expectation)
    {
        if (expectation == null) return "null";
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        AppendString(sb, ref first, "phase", expectation.Phase);
        AppendBool(sb, ref first, "inventoryReady", expectation.InventoryReady);
        AppendBool(sb, ref first, "owned", expectation.Owned);
        AppendBool(sb, ref first, "equipped", expectation.Equipped);
        AppendBool(sb, ref first, "relicRead", expectation.RelicRead);
        AppendString(sb, ref first, "relicTarget", expectation.RelicTarget);
        AppendString(sb, ref first, "relicPath", expectation.RelicPath);
        AppendString(sb, ref first, "relicScene", expectation.RelicScene);
        AppendInt(sb, ref first, "relicInstanceId", expectation.RelicInstanceId);
        AppendString(sb, ref first, "scene", expectation.Scene);
        StringBuilder effects = new StringBuilder();
        effects.Append('[');
        for (int index = 0; index < expectation.RelicEffects.Count; index++)
        {
            if (index > 0) effects.Append(',');
            RelicEffectExpectedComponent component = expectation.RelicEffects[index];
            StringBuilder item = new StringBuilder();
            item.Append('{');
            bool itemFirst = true;
            AppendString(item, ref itemFirst, "type", component.Type);
            AppendBool(item, ref itemFirst, "enabled", component.Enabled);
            AppendBool(item, ref itemFirst, "requiresNewInstance", component.RequiresNewInstance);
            AppendIntArray(item, ref itemFirst, "baselineInstanceIds", component.BaselineInstanceIds);
            item.Append('}');
            effects.Append(item.ToString());
        }
        effects.Append(']');
        AppendRaw(sb, ref first, "relicEffects", effects.ToString());
        if (!expectation.TrapPresent)
        {
            AppendRaw(sb, ref first, "trap", "null");
        }
        else
        {
            StringBuilder trap = new StringBuilder();
            trap.Append('{');
            bool trapFirst = true;
            AppendInt(trap, ref trapFirst, "count", 1);
            AppendBool(trap, ref trapFirst, "available", true);
            AppendString(trap, ref trapFirst, "target", expectation.TrapTarget);
            AppendInt(trap, ref trapFirst, "instanceId", expectation.TrapInstanceId);
            AppendString(trap, ref trapFirst, "scene", expectation.TrapScene);
            AppendBool(trap, ref trapFirst, "activeInHierarchy", true);
            AppendBool(trap, ref trapFirst, "avoidTrapDamage", expectation.ExpectedAvoidTrapDamage);
            trap.Append('}');
            AppendRaw(sb, ref first, "trap", trap.ToString());
        }
        StringBuilder areas = new StringBuilder();
        areas.Append('[');
        for (int index = 0; index < expectation.Areas.Count; index++)
        {
            if (index > 0) areas.Append(',');
            RelicEffectAreaExpectation area = expectation.Areas[index];
            StringBuilder item = new StringBuilder();
            item.Append('{');
            bool itemFirst = true;
            AppendString(item, ref itemFirst, "target", area.Target);
            AppendInt(item, ref itemFirst, "instanceId", area.InstanceId);
            AppendString(item, ref itemFirst, "scene", area.Scene);
            AppendString(item, ref itemFirst, "path", area.Path);
            AppendString(item, ref itemFirst, "kind", area.Kind);
            AppendString(item, ref itemFirst, "role", area.Role);
            AppendBool(item, ref itemFirst, "isDisabled", area.ExpectedIsDisabled);
            AppendBool(item, ref itemFirst, "isExempt", area.ExpectedIsExempt);
            item.Append('}');
            areas.Append(item.ToString());
        }
        areas.Append(']');
        AppendRaw(sb, ref first, "areasTracked", expectation.AreasTracked ? "true" : "false");
        AppendRaw(sb, ref first, "areas", areas.ToString());
        if (expectation.Requirements == null)
        {
            AppendRaw(sb, ref first, "requirements", "null");
        }
        else
        {
            StringBuilder requirements = new StringBuilder();
            requirements.Append('{');
            bool reqFirst = true;
            AppendInt(requirements, ref reqFirst, "claimableEnabledMin", expectation.Requirements.ClaimableEnabledMin);
            AppendInt(requirements, ref reqFirst, "preDisabledMin", expectation.Requirements.PreDisabledMin);
            AppendInt(requirements, ref reqFirst, "exemptEnabledMin", expectation.Requirements.ExemptEnabledMin);
            AppendString(requirements, ref reqFirst, "areaKind", expectation.Requirements.AreaKind);
            AppendBool(requirements, ref reqFirst, "trapRequired", expectation.Requirements.TrapRequired);
            requirements.Append('}');
            AppendRaw(sb, ref first, "requirements", requirements.ToString());
        }
        if (expectation.ConflictAdjustment == null)
        {
            AppendRaw(sb, ref first, "conflictAdjustment", "null");
        }
        else
        {
            RelicEffectConflictRecord conflict = expectation.ConflictAdjustment;
            StringBuilder adjustment = new StringBuilder();
            adjustment.Append('{');
            bool adjFirst = true;
            AppendString(adjustment, ref adjFirst, "writer", conflict.Writer);
            AppendString(adjustment, ref adjFirst, "injection", conflict.Injection);
            AppendString(adjustment, ref adjFirst, "targetKind", conflict.TargetKind);
            AppendString(adjustment, ref adjFirst, "target", conflict.Target);
            AppendInt(adjustment, ref adjFirst, "instanceId", conflict.InstanceId);
            AppendBool(adjustment, ref adjFirst, "patchedValue", conflict.PatchedValue);
            AppendBool(adjustment, ref adjFirst, "valueWritten", conflict.ValueWritten);
            adjustment.Append('}');
            AppendRaw(sb, ref first, "conflictAdjustment", adjustment.ToString());
        }
        sb.Append('}');
        return sb.ToString();
    }

    internal static string ObservationJson(RelicEffectScenarioObservation? observation)
    {
        if (observation == null) return "null";
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        AppendBool(sb, ref first, "inventoryReady", observation.InventoryReady);
        AppendBool(sb, ref first, "owned", observation.Owned);
        AppendBool(sb, ref first, "equipped", observation.Equipped);
        AppendBool(sb, ref first, "relicRead", observation.RelicRead);
        AppendString(sb, ref first, "relicTarget", observation.RelicTarget);
        AppendString(sb, ref first, "relicPath", observation.RelicPath);
        AppendString(sb, ref first, "relicScene", observation.RelicScene);
        AppendInt(sb, ref first, "relicInstanceId", observation.RelicInstanceId);
        AppendString(sb, ref first, "scene", observation.Scene);
        AppendRaw(sb, ref first, "relicEffects", ComponentListJson(observation.RelicEffects, false));
        AppendRaw(sb, ref first, "otherComponents", ComponentListJson(observation.OtherComponents, true));
        if (observation.Trap == null)
        {
            AppendRaw(sb, ref first, "trap", "null");
        }
        else
        {
            RelicEffectTrapObservation trap = observation.Trap;
            StringBuilder item = new StringBuilder();
            item.Append('{');
            bool trapFirst = true;
            AppendInt(item, ref trapFirst, "count", trap.Count);
            AppendBool(item, ref trapFirst, "available", trap.Available);
            AppendString(item, ref trapFirst, "target", trap.Target);
            AppendInt(item, ref trapFirst, "instanceId", trap.InstanceId);
            AppendString(item, ref trapFirst, "scene", trap.Scene);
            AppendString(item, ref trapFirst, "path", trap.Path);
            AppendBool(item, ref trapFirst, "activeInHierarchy", trap.ActiveInHierarchy);
            AppendNullableBool(item, ref trapFirst, "avoidTrapDamage", trap.AvoidTrapDamage);
            AppendString(item, ref trapFirst, "error", trap.Error);
            item.Append('}');
            AppendRaw(sb, ref first, "trap", item.ToString());
        }
        StringBuilder areas = new StringBuilder();
        areas.Append('[');
        List<RelicEffectAreaObservation>? areaList = observation.Areas;
        if (areaList != null)
        {
            for (int index = 0; index < areaList.Count; index++)
            {
                if (index > 0) areas.Append(',');
                RelicEffectAreaObservation area = areaList[index];
                StringBuilder item = new StringBuilder();
                item.Append('{');
                bool areaFirst = true;
                AppendString(item, ref areaFirst, "target", area.Target);
                AppendInt(item, ref areaFirst, "instanceId", area.InstanceId);
                AppendString(item, ref areaFirst, "scene", area.Scene);
                AppendString(item, ref areaFirst, "path", area.Path);
                AppendString(item, ref areaFirst, "kind", area.Kind);
                AppendBool(item, ref areaFirst, "isDisabled", area.IsDisabled);
                AppendBool(item, ref areaFirst, "isExempt", area.IsExempt);
                AppendBool(item, ref areaFirst, "activeInHierarchy", area.ActiveInHierarchy);
                item.Append('}');
                areas.Append(item.ToString());
            }
        }
        areas.Append(']');
        AppendRaw(sb, ref first, "areas", areas.ToString());
        AppendString(sb, ref first, "error", observation.Error);
        sb.Append('}');
        return sb.ToString();
    }

    private static string ComponentListJson(
        List<RelicEffectComponentObservation>? components,
        bool includeItemsHostFlag)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('[');
        if (components != null)
        {
            for (int index = 0; index < components.Count; index++)
            {
                if (index > 0) sb.Append(',');
                RelicEffectComponentObservation component = components[index];
                StringBuilder item = new StringBuilder();
                item.Append('{');
                bool first = true;
                AppendString(item, ref first, "type", component.Type);
                AppendInt(item, ref first, "instanceId", component.InstanceId);
                AppendBool(item, ref first, "enabled", component.Enabled);
                if (includeItemsHostFlag)
                {
                    AppendBool(item, ref first, "itemsHost",
                        string.Equals(component.Type, RelicEffectScenarioCatalog.ItemsHostTypeName, StringComparison.Ordinal));
                }
                item.Append('}');
                sb.Append(item.ToString());
            }
        }
        sb.Append(']');
        return sb.ToString();
    }

    private static string VerificationJson(
        RelicEffectOutcomeContext context,
        RelicEffectExpectation? expected,
        RelicEffectScenarioObservation? observed,
        RelicEffectScenarioObservation? baseline)
    {
        RelicEffectScenarioDefinition definition = context.Definition;
        bool componentTypesMatch = false;
        List<string> expectedTypes = new List<string>();
        List<string> observedTypes = new List<string>();
        if (expected != null)
        {
            for (int index = 0; index < expected.RelicEffects.Count; index++)
                expectedTypes.Add(expected.RelicEffects[index].Type ?? string.Empty);
        }
        if (observed != null && observed.RelicEffects != null)
        {
            for (int index = 0; index < observed.RelicEffects.Count; index++)
                observedTypes.Add(observed.RelicEffects[index].Type ?? string.Empty);
        }
        if (expected != null)
        {
            List<string> expectedSorted = new List<string>(expectedTypes);
            List<string> observedSorted = new List<string>(observedTypes);
            expectedSorted.Sort(StringComparer.Ordinal);
            observedSorted.Sort(StringComparer.Ordinal);
            componentTypesMatch = string.Join(",", expectedSorted.ToArray()) == string.Join(",", observedSorted.ToArray());
        }

        bool? recreated = null;
        bool? addedObserved = null;
        bool? addedRemoved = null;
        if (expected != null && expected.Phase == "reverted" && definition.Mutation == RelicEffectMutation.Delete && observed != null && baseline != null)
        {
            List<int> baselineIds = new List<int>();
            for (int index = 0; index < baseline.RelicEffects.Count; index++)
            {
                if (string.Equals(baseline.RelicEffects[index].Type, definition.EffectTypeName, StringComparison.Ordinal))
                    baselineIds.Add(baseline.RelicEffects[index].InstanceId);
            }
            bool found = false;
            List<RelicEffectComponentObservation> observedEffects = observed.RelicEffects ?? new List<RelicEffectComponentObservation>();
            for (int index = 0; index < observedEffects.Count; index++)
            {
                RelicEffectComponentObservation component = observedEffects[index];
                if (component.Enabled
                    && string.Equals(component.Type, definition.EffectTypeName, StringComparison.Ordinal)
                    && !baselineIds.Contains(component.InstanceId))
                {
                    found = true;
                    break;
                }
            }
            recreated = found;
        }
        if (expected != null && expected.Phase == "active" && definition.Mutation == RelicEffectMutation.Add && observed != null && baseline != null)
        {
            List<int> baselineIds = new List<int>();
            for (int index = 0; index < baseline.RelicEffects.Count; index++)
                baselineIds.Add(baseline.RelicEffects[index].InstanceId);
            bool found = false;
            List<RelicEffectComponentObservation> observedEffects = observed.RelicEffects ?? new List<RelicEffectComponentObservation>();
            for (int index = 0; index < observedEffects.Count; index++)
            {
                RelicEffectComponentObservation component = observedEffects[index];
                if (component.Enabled
                    && string.Equals(component.Type, definition.EffectTypeName, StringComparison.Ordinal)
                    && !baselineIds.Contains(component.InstanceId))
                {
                    found = true;
                    break;
                }
            }
            addedObserved = found;
        }
        if (expected != null && expected.Phase == "reverted" && definition.Mutation == RelicEffectMutation.Add && observed != null)
        {
            addedRemoved = observed.RelicEffects == null || observed.RelicEffects.Count == 0;
        }

        bool? unrelatedUnchanged = null;
        bool? hostsUnchanged = null;
        if (expected != null && (expected.Phase == "active" || expected.Phase == "reverted") && observed != null && baseline != null)
        {
            unrelatedUnchanged = RelicEffectScenarioEvaluator.UnrelatedUnchanged(baseline.OtherComponents, observed.OtherComponents);
            hostsUnchanged = RelicEffectScenarioEvaluator.ItemsHostsUnchanged(baseline.OtherComponents, observed.OtherComponents);
        }
        List<RelicEffectComponentObservation>? hostSource = observed != null ? observed.OtherComponents : (baseline != null ? baseline.OtherComponents : null);
        int hostCount = RelicEffectScenarioEvaluator.CountItemsHosts(hostSource);
        bool conflictInjected = context.Conflict != null;
        bool? conflictPreserved = context.Conflict != null
            ? RelicEffectScenarioEvaluator.ConflictValueObserved(context.Conflict, observed)
            : null;

        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        AppendString(sb, ref first, "componentLifecycle", definition.Mutation == RelicEffectMutation.Delete ? "deleted-then-recreated" : "added-then-removed");
        AppendString(sb, ref first, "expectedEffectType", definition.EffectTypeName);
        AppendStringArray(sb, ref first, "expectedRelicEffectTypes", expectedTypes);
        AppendStringArray(sb, ref first, "observedRelicEffectTypes", observedTypes);
        AppendBool(sb, ref first, "componentTypesMatch", componentTypesMatch);
        AppendNullableBool(sb, ref first, "recreatedComponentObserved", recreated);
        AppendNullableBool(sb, ref first, "addedComponentObserved", addedObserved);
        AppendNullableBool(sb, ref first, "addedComponentRemoved", addedRemoved);
        AppendNullableBool(sb, ref first, "unrelatedComponentsUnchanged", unrelatedUnchanged);
        AppendInt(sb, ref first, "externalItemsHostsPresent", hostCount);
        AppendNullableBool(sb, ref first, "externalItemsHostsUnchanged", hostsUnchanged);
        AppendBool(sb, ref first, "conflictInjected", conflictInjected);
        AppendNullableBool(sb, ref first, "conflictValuePreserved", conflictPreserved);
        AppendString(sb, ref first, "expectedProductionDiagnostic", context.Conflict != null ? context.Conflict.ExpectedProductionDiagnostic : string.Empty);
        AppendString(sb, ref first, "diagnosticExpectedWhen", context.Conflict != null ? context.Conflict.DiagnosticExpectedWhen : string.Empty);
        AppendBool(sb, ref first, "diagnosticObservedByScenario", false);
        AppendBool(sb, ref first, "playerObservationRequired", true);
        sb.Append('}');
        return sb.ToString();
    }

    private static string SeedJson(RelicEffectPreconditionSeedRecord? seed)
    {
        if (seed == null) return "null";
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        AppendString(sb, ref first, "scenario", seed.Scenario);
        AppendString(sb, ref first, "writer", seed.Writer);
        AppendString(sb, ref first, "purpose", seed.Purpose);
        AppendString(sb, ref first, "target", seed.Target);
        AppendInt(sb, ref first, "instanceId", seed.InstanceId);
        AppendString(sb, ref first, "scene", seed.Scene);
        AppendString(sb, ref first, "path", seed.Path);
        AppendString(sb, ref first, "kind", seed.Kind);
        AppendString(sb, ref first, "api", seed.Api);
        AppendBool(sb, ref first, "priorIsDisabled", seed.PriorIsDisabled);
        AppendBool(sb, ref first, "isDisabledWritten", seed.IsDisabledWritten);
        AppendBool(sb, ref first, "observedDisabledAfter", seed.ObservedDisabledAfter);
        AppendString(sb, ref first, "observedAfterTarget", seed.ObservedAfterTarget);
        AppendBool(sb, ref first, "observedAfterIsExempt", seed.ObservedAfterIsExempt);
        AppendBool(sb, ref first, "isExempt", seed.IsExempt);
        AppendBool(sb, ref first, "persistentAcrossRevertAndReset", seed.PersistentAcrossRevertAndReset);
        AppendBool(sb, ref first, "isGameplayVerification", false);
        AppendString(sb, ref first, "note", "Raw TestMod A write simulating a pre-existing externally disabled area. It is not a third-party or gameplay observation and is intentionally not undone by revert or reset.");
        sb.Append('}');
        return sb.ToString();
    }

    private static string ConflictJson(RelicEffectConflictRecord? conflict)
    {
        if (conflict == null) return "null";
        StringBuilder sb = new StringBuilder();
        sb.Append('{');
        bool first = true;
        AppendString(sb, ref first, "scenario", conflict.Scenario);
        AppendString(sb, ref first, "writer", conflict.Writer);
        AppendString(sb, ref first, "injection", conflict.Injection);
        AppendString(sb, ref first, "targetKind", conflict.TargetKind);
        AppendString(sb, ref first, "target", conflict.Target);
        AppendInt(sb, ref first, "instanceId", conflict.InstanceId);
        AppendString(sb, ref first, "scene", conflict.Scene);
        AppendString(sb, ref first, "path", conflict.Path);
        AppendString(sb, ref first, "relicId", conflict.RelicId);
        AppendString(sb, ref first, "effectName", conflict.EffectName);
        AppendString(sb, ref first, "areaLabel", conflict.AreaLabel);
        AppendString(sb, ref first, "fieldName", conflict.FieldName);
        AppendString(sb, ref first, "writeApi", conflict.WriteApi);
        AppendBool(sb, ref first, "patchedValue", conflict.PatchedValue);
        AppendBool(sb, ref first, "valueWritten", conflict.ValueWritten);
        AppendNullableBool(sb, ref first, "observedAfter", conflict.ObservedAfter);
        AppendString(sb, ref first, "expectedProductionDiagnostic", conflict.ExpectedProductionDiagnostic);
        AppendString(sb, ref first, "diagnosticExpectedWhen", conflict.DiagnosticExpectedWhen);
        AppendBool(sb, ref first, "diagnosticObservedByScenario", false);
        AppendString(sb, ref first, "diagnosticCaptureHint", conflict.DiagnosticCaptureHint);
        AppendBool(sb, ref first, "externalWriterAttributionVerified", false);
        sb.Append('}');
        return sb.ToString();
    }
}
