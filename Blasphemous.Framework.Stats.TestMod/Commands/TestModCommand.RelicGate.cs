using Blasphemous.Framework.Stats.TestMod.RelicVerification;
using Blasphemous.ModdingAPI;
using Blasphemous.NewbieEltonLibs.CheatConsole;

namespace Blasphemous.Framework.Stats.TestMod.Commands;

internal sealed partial class TestModCommand
{
    [ModSubCommand(
        "relicgate",
        "test-only #129 evidence: list|status|reset|gate <id> <baseline|patched|reverted> <blocked|passed> <rule-inactive|rule-active>|tileable scan|tileable select <index>|tileable <scenario> <phase> <hidden|shown> <rule-state>",
        null,
        1)]
    private void SubCommand_RelicGate(string[] parameters)
    {
        EmitRelicGateResult(RelicGateCommandDispatcher.Execute(parameters, _mod.RelicGateHarness));
    }

    private void EmitRelicGateResult(RelicGateScenarioResult result)
    {
        if (result.EvidenceLines == null || result.EvidenceLines.Length == 0)
        {
            _output.Signal(
                "[StatsCheck] scenario=relicgate action=command status=REJECTED reason=EMPTY_RESULT classification=test-only-relic-gate-scenario-evidence-not-gameplay-pass gameplayEffectVerified=false",
                "[relicgate] command: REJECTED empty result | gameplayEffectVerified=false");
            return;
        }
        _output.Signal(result.EvidenceLines[0], result.ConsoleLine);
        for (int index = 1; index < result.EvidenceLines.Length; index++)
        {
            _output.Detail(result.EvidenceLines[index]);
        }
    }
}
