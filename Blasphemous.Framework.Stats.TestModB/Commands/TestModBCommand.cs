using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.Framework.Stats.TestModB.Effects;
using Blasphemous.Framework.Stats.TestModB.Verification;
using Blasphemous.ModdingAPI;
using Blasphemous.NewbieEltonLibs.CheatConsole;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Blasphemous.Framework.Stats.TestModB.Commands;

internal sealed class TestModBCommand : AutoModCommand
{
    private const string SignalNote = "classification=test-only-probe-signal-not-gameplay-pass";
    private readonly TestModB _mod;
    private readonly ProbeLedger _ledger;
    private readonly CommandOutput _output;

    internal TestModBCommand(TestModB mod)
    {
        _mod = mod;
        _ledger = ProbeJournal.Shared;
        _output = new CommandOutput(line => ModLog.Info(line, _mod));
    }

    protected override string CommandName { get { return "statstestb"; } }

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

    protected override Dictionary<string, Action<string[]>> AddCustomSubCommands()
    {
        return new Dictionary<string, Action<string[]>>(StringComparer.Ordinal)
        {
            { "help", SubCommand_Help }
        };
    }

    private void SubCommand_Help(string[] parameters)
    {
        _output.Signal("[statstestb] help: status | registrations | additive | conflict | checks | full details: BepInEx log");
    }

    [ModSubCommand("status", "TestMod B identity, declared dependencies, and evidence boundary", null, 0)]
    private void SubCommand_Status(string[] parameters)
    {
        string full = "[StatsBCheck] check=status ownerB=\"" + ModInfo.ModId + "\" identity=\"" + _mod.Name
            + "\" author=\"" + _mod.Author + "\" version=\"" + _mod.Version
            + "\" declaredDependencyA=\"" + ModInfo.DependencyAModId
            + "\" declaredDependencyAVersion=\"" + ModInfo.DependencyAVersion
            + "\" declaredModdingApiDependency=\"3.0.1\" " + SignalNote;
        _output.Signal(full, "[statstestb] status: B identity=\"" + _mod.Name + "\" version=" + _mod.Version
            + " | probe signals only, not gameplay pass | commands: registrations additive conflict checks | details: BepInEx log");
        WriteLine("Shared read-only probes: supplied by TestMod A Probing; this mod only reads the shared ledger through that public helper surface.");
        WriteLine("Use `statstestb registrations`, `statstestb additive`, `statstestb conflict`, `statstestb checks`. These commands do not mutate game state, inventory, saves, Stats registration state, or the probe ledger.");
        WriteLine("A probe callback, void registration return, and this test console output do not prove acceptance, player-visible effect behavior, or gameplay pass. Retain external BepInEx/Stats diagnostics and player observations.");
    }

    [ModSubCommand("registrations", "report public registration call signals and the expected conflict diagnostic", null, 0)]
    private void SubCommand_Registrations(string[] parameters)
    {
        ReportRegistrations();
    }

    [ModSubCommand("additive", "inspect B and A apply markers for all additive candidate pairs", null, 0)]
    private void SubCommand_Additive(string[] parameters)
    {
        ReportAdditive();
    }

    [ModSubCommand("conflict", "inspect B factory-only discard signal and A peer marker; show expected external diagnostic", null, 0)]
    private void SubCommand_Conflict(string[] parameters)
    {
        ReportConflict();
    }

    [ModSubCommand("checks", "emit the additive coexistence inspections and the once-only conflict inspection", null, 0)]
    private void SubCommand_Checks(string[] parameters)
    {
        ReportAdditive();
        ReportConflict();
    }

    private void ReportRegistrations()
    {
        TestModBRegistrationReport report = _mod.Registrations;
        string full = "[StatsBCheck] check=registrations ownerB=\"" + ModInfo.ModId
            + "\" additiveCandidateCalls=" + report.Additive.Count
            + " conflictClaimCalls=" + (report.Conflict == null ? 0 : 1)
            + " classification=\"registration-call-signals-only-not-acceptance-or-rejection-proof\"";
        _output.Signal(full, "[statstestb] registrations: additiveCandidateCalls=" + report.Additive.Count
            + " conflictClaimCalls=" + (report.Conflict == null ? 0 : 1)
            + " | call signals only, not acceptance/rejection proof | details: BepInEx log");
        foreach (AdditiveRegistrationRecord record in report.Additive)
        {
            Detail("[StatsBCheck] check=registration-line ownerB=\"" + ModInfo.ModId
                + "\" role=AdditiveCandidate item=" + record.ItemId + " trigger=" + record.Trigger
                + " declaredType=\"" + record.DeclaredType + "\" probe=\"" + record.Probe
                + "\" peerOwner=\"" + record.PeerOwner + "\" peerProbe=\"" + record.PeerProbe
                + "\" factoryInstancesDelta=" + record.FactoryInstancesDelta.ToString(CultureInfo.InvariantCulture)
                + " returnedByPublicCall=" + Lower(record.PublicCallReturned)
                + " threw=\"" + record.ExceptionType
                + "\" callEvidence=\"not-acceptance-proof-use-statstestb-additive\"");
        }

        if (report.Conflict != null)
        {
            ConflictRegistrationRecord record = report.Conflict;
            Detail("[StatsBCheck] check=registration-line ownerB=\"" + ModInfo.ModId
                + "\" role=CompetingOnceClaim item=" + record.ItemId + " trigger=" + record.Trigger
                + " declaredType=\"" + record.DeclaredType + "\" probe=\"" + record.Probe
                + "\" peerOwner=\"" + record.PeerOwner + "\" peerProbe=\"" + record.PeerProbe
                + "\" factoryInstancesDelta=" + record.FactoryInstancesDelta.ToString(CultureInfo.InvariantCulture)
                + " returnedByPublicCall=" + Lower(record.PublicCallReturned)
                + " threw=\"" + record.ExceptionType
                + "\" callEvidence=\"not-acceptance-or-rejection-proof-use-statstestb-conflict-and-external-log\"");
            Detail("[StatsBCheck] check=expected-external-diagnostic ownerB=\"" + ModInfo.ModId
                + "\" visibility=\"Tests-do-not-prove-emission-requires-player-inspection-of-BepInEx-log\""
                + " expected=\"" + record.ExpectedDiagnostic + "\"");
        }

        WriteLine("The public registration method returns void. B records only what its own call returned, exception, and factory snapshots; Stats owns acceptance and rejection. The expected diagnostic is the message whose emission must be checked in the external log; B cannot observe it from the registration API.");
    }

    private void ReportAdditive()
    {
        int candidates = _mod.Registrations.Additive.Count;
        int both = 0;
        foreach (AdditiveRegistrationRecord record in _mod.Registrations.Additive)
        {
            CoexistencePairObservation observation = CoexistenceInspector.InspectAdditive(
                _ledger, ModInfo.ModId, record.Probe, record.PeerOwner, record.PeerProbe,
                record.ItemId, record.Trigger);
            Detail(observation.ToLogLine());
            if (observation.BothApplyMarkersObserved)
            {
                both++;
            }
        }

        string overall;
        if (candidates == 0)
        {
            overall = "NO_ADDITIVE_CANDIDATES";
        }
        else if (both == candidates)
        {
            overall = "ALL_ADDITIVE_CANDIDATES_BOTH_MODS_APPLY_OBSERVED";
        }
        else if (both > 0)
        {
            overall = "PARTIAL_ADDITIVE_COEXISTENCE_MARKERS_OBSERVED";
        }
        else
        {
            overall = "ADDITIVE_APPLY_MARKERS_PENDING";
        }

        string full = "[StatsBCheck] check=additive ownerB=\"" + ModInfo.ModId
            + "\" candidates=" + candidates + " bothApplyObserved=" + both
            + " overall=\"" + overall + "\" " + SignalNote;
        _output.Signal(full, "[statstestb] additive " + both + "/" + candidates + " " + overall + " (not gameplay pass)");
        WriteLine("Additive success requires each side to have at least one Initialize event followed later in ledger order by an ApplyEffect event on the same probe instance, with exact owner, probe, item, and trigger. Aggregate counts alone never qualify: ApplyEffect before Initialize on its instance (even when Initialize and ApplyEffect were both counted), an apply-only or initialize-only instance, and Initialize/ApplyEffect split across different instances remain pending. When neither side qualifies and at least one ApplyEffect lacked an earlier Initialize on that instance, the status is APPLY_BEFORE_INITIALIZE_MARKERS_UNORDERED. A later qualifying Initialize-then-ApplyEffect pair can still qualify even if an unordered ApplyEffect occurred earlier; historical qualifying markers remain observed after Dispose. These are author callbacks only. They do not prove host acceptance, visible damage, timing, inventory state, persistence, or gameplay pass; retain player observations for those claims.");
    }

    private void ReportConflict()
    {
        ConflictRegistrationRecord? record = _mod.Registrations.Conflict;
        if (record == null)
        {
            Emit("[StatsBCheck] check=conflict status=\"NOT_REGISTERED\" " + SignalNote);
            return;
        }

        ConflictCoexistenceObservation observation = CoexistenceInspector.InspectConflict(
            _ledger, ModInfo.ModId, record.Probe, record.PeerOwner, record.PeerProbe,
            record.ItemId, record.Trigger);
        Detail(observation.ToLogLine());
        string full = "[StatsBCheck] check=conflict ownerB=\"" + ModInfo.ModId + "\" status=\"" + observation.Status
            + "\" competitorOnlyFactoryDiscarded=" + Lower(observation.CompetitorOnlyFactoryDiscarded)
            + "\" acceptedOnceIntactObserved=" + Lower(observation.AcceptedOnceIntactObserved)
            + "\" statsRejectionDiagnosticVisibility=\"external-BepInEx-log-only\" " + SignalNote;
        _output.Signal(full, "[statstestb] conflict " + observation.Status
            + " factoryDiscard=" + Lower(observation.CompetitorOnlyFactoryDiscarded)
            + " AIntact=" + Lower(observation.AcceptedOnceIntactObserved) + " (not gameplay pass)");
        WriteLine("Expected Stats rejection diagnostic (Stats owns emission; B only records the expected text):");
        WriteLine(record.ExpectedDiagnostic);
        WriteLine("B registration public call: returnedByPublicCall=" + Lower(record.PublicCallReturned)
            + " factoryInstancesDelta=" + record.FactoryInstancesDelta.ToString(CultureInfo.InvariantCulture)
            + " threw=\"" + record.ExceptionType + "\". A void return is not acceptance or rejection proof.");
        WriteLine("Desired marker signal: exactly one B competing factory snapshot with every Initialize/ApplyEffect/RemoveEffect/Update/Dispose counter zero, alongside an initialized and undisposed A peer snapshot. This is only a factory-discard and callback-lifecycle signal. A real rejection claim requires the player to find the expected Stats diagnostic in the external log; intact A once behavior requires player observation.");
    }

    private void Emit(string line)
    {
        _output.Signal(line);
    }

    private void Detail(string line)
    {
        _output.Detail(line);
    }

    private void WriteLine(string line)
    {
        _output.Detail(line);
    }

    private static string Lower(bool value)
    {
        return value ? "true" : "false";
    }
}
