using Blasphemous.Framework.Stats.TestMod.RelicVerification;
using Blasphemous.NewbieEltonLibs.CheatConsole;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.TestMod.Commands;

internal sealed partial class TestModCommand
{
    private RelicEffectScenarioHarness? _relicEffectHarness;

    private RelicEffectScenarioHarness RelicEffectHarness
    {
        get
        {
            if (_relicEffectHarness == null)
            {
                _relicEffectHarness = new RelicEffectScenarioHarness(UnityRelicEffectScenarioIO.Instance, ModInfo.ModId);
            }
            return _relicEffectHarness;
        }
    }

    [ModSubCommand(
        "reliceffect",
        "explicit, reversible TestMod-only RelicEffect lifecycle and runtime-state verification scenario",
        "<scenario> <status|observe|activate|seed|conflict|revert|reset|help>",
        1)]
    private void SubCommand_RelicEffect(string[] parameters)
    {
        RelicEffectCommandParseResult parsed = RelicEffectCommandParser.Parse(parameters);
        if (parsed.ShowUsage)
        {
            RelicEffectScenarioDefinition? usageDefinition = parsed.ScenarioHelpOnly ? parsed.Definition : null;
            List<string> lines = RelicEffectCommandParser.UsageLines(usageDefinition);
            for (int index = 0; index < lines.Count; index++) WriteLine(lines[index]);
            _output.Signal("[statstest] reliceffect: usage logged to BepInEx log; test-only not-gameplay-pass");
            return;
        }
        if (!parsed.Success || parsed.Definition == null)
        {
            WriteLine(parsed.Error);
            WriteLine("Use: statstest reliceffect <scenario> <action>; run statstest reliceffect for the scenario list and help.");
            _output.Signal("[statstest] reliceffect: " + parsed.ShortError + " | test-only not-gameplay-pass");
            return;
        }

        RelicEffectScenarioOutcome outcome = RelicEffectHarness.Execute(parsed.Definition, parsed.Action);
        Show(outcome.EvidenceLine, outcome.ConsoleLine);
    }
}
