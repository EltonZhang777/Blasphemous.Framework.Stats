using Blasphemous.Framework.Stats.TestModBeads.Runtime;
using Blasphemous.NewbieEltonLibs.CheatConsole;
using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.TestModBeads.Commands;

/// <summary>Opt-in verifier command surface. It never grants approval or writes gameplay state directly.</summary>
internal sealed class BeadAcceptanceCommand : AutoModCommand
{
    private readonly BeadAcceptanceRuntime _runtime;
    private readonly CommandOutput _output;

    internal BeadAcceptanceCommand(BeadAcceptanceRuntime runtime, Action<string> log)
    {
        _runtime = runtime;
        _output = new CommandOutput(log);
    }

    protected override string CommandName { get { return "beadaccept177"; } }

    protected override Dictionary<string, Action<string[]>> AddSubCommands()
    {
        Dictionary<string, Action<string[]>> actions = base.AddSubCommands();
        foreach (string name in new List<string>(actions.Keys))
        {
            Action<string[]> action = actions[name];
            actions[name] = parameters =>
            {
                _output.Begin();
                try
                {
                    action(parameters);
                }
                finally
                {
                    string reply = _output.Complete();
                    if (reply.Length != 0) Write(reply);
                }
            };
        }
        return actions;
    }

    [ModSubCommand("help", "bounded command and evidence guidance", null, 0)]
    private void SubCommand_Help(string[] parameters)
    {
        PrintResult(_runtime.Help());
    }

    [ModSubCommand("scenarios", "list the one authored acceptance scenario and its limits", null, 0)]
    private void SubCommand_Scenarios(string[] parameters)
    {
        PrintResult(_runtime.Scenarios());
    }

    [ModSubCommand("profile", "record a sanitized label for the externally authorized disposable profile; metadata only", "<label>", 1)]
    private void SubCommand_Profile(string[] parameters)
    {
        PrintResult(_runtime.SetProfile(Join(parameters)));
    }

    [ModSubCommand("archive", "record the verifier's real acceptance ZIP file name, size, and SHA-256; required before apply", "<path>", 1)]
    private void SubCommand_Archive(string[] parameters)
    {
        PrintResult(_runtime.SetArchive(Join(parameters)));
    }

    [ModSubCommand("select", "select the named scenario and start fresh evidence", "<scenario>", 1)]
    private void SubCommand_Select(string[] parameters)
    {
        PrintResult(_runtime.Select(Arg(parameters)));
    }

    [ModSubCommand("prepare", "request public facade baseline bootstrap (apply once, revert once) and capture native facts", "<scenario>", 1)]
    private void SubCommand_Prepare(string[] parameters)
    {
        PrintResult(_runtime.Prepare(Arg(parameters)));
    }

    [ModSubCommand("apply", "request one public facade apply and compare runtime/native facts", "<scenario>", 1)]
    private void SubCommand_Apply(string[] parameters)
    {
        PrintResult(_runtime.Apply(Arg(parameters)));
    }

    [ModSubCommand("report", "print expected versus observed facts, verdict, and sanitized evidence", null, 0)]
    private void SubCommand_Report(string[] parameters)
    {
        PrintResult(_runtime.Report());
    }

    [ModSubCommand("status", "print compact phase and current verdict", null, 0)]
    private void SubCommand_Status(string[] parameters)
    {
        PrintResult(_runtime.Status());
    }

    [ModSubCommand("cleanup", "request public facade revocation and wait boundedly for confirmed cleanup", null, 0)]
    private void SubCommand_Cleanup(string[] parameters)
    {
        PrintResult(_runtime.Cleanup());
    }

    private static string Arg(string[] parameters)
    {
        return parameters != null && parameters.Length > 0 ? parameters[0] : string.Empty;
    }

    private static string Join(string[] parameters)
    {
        return parameters == null ? string.Empty : string.Join(" ", parameters);
    }

    private void PrintResult(string result)
    {
        string[] lines = (result ?? string.Empty).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int index = 0; index < lines.Length; index++)
            _output.Detail("[beadaccept177] " + lines[index].TrimEnd('\r'));
        if (lines.Length == 0)
        {
            _output.Signal("[beadaccept177] no evidence result");
            return;
        }
        string summary = lines[0].TrimEnd('\r');
        if (lines.Length > 1 && summary.StartsWith("verdict=", StringComparison.Ordinal))
            _output.Signal("[beadaccept177] " + summary + " | full expected/observed evidence in BepInEx log and `beadaccept177 report`");
        else
            _output.Signal("[beadaccept177] " + summary);
    }
}
