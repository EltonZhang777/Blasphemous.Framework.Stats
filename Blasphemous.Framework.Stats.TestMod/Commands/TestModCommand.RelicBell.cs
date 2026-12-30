using Blasphemous.Framework.Stats.TestMod.RelicVerification;
using Blasphemous.ModdingAPI;
using Blasphemous.NewbieEltonLibs.CheatConsole;

namespace Blasphemous.Framework.Stats.TestMod.Commands;

internal sealed partial class TestModCommand
{
    [ModSubCommand("relicbell", "explicit, repeatable, reversible RE02 IncorruptHandBell local scenario; not a gameplay pass", "<help|catalog|status|observe|apply|revert|reset|rules-baseline|rules-active|rules-reverted|arm-invalid|invalid-observe|clear-invalid>", 1)]
    private void SubCommand_RelicBell(string[] parameters)
    {
        RelicBellCommandResult result = RelicBellCommand.Execute(parameters, _mod.RelicBellHarness);
        foreach (string line in result.DetailLines) WriteLine(line);
        if (result.EvidenceLine != null)
            Show(result.EvidenceLine, result.ConsoleLine ?? string.Empty);
        else if (result.ConsoleLine != null)
            _output.Signal(result.ConsoleLine);
    }
}
