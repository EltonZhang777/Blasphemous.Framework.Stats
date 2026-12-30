using Blasphemous.Framework.Stats.TestMod.Effects;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.Framework.Stats.TestMod.RelicVerification;
using Blasphemous.Framework.Stats.TestMod.Verification;
using Blasphemous.ModdingAPI;
using Blasphemous.NewbieEltonLibs.CheatConsole;
using Framework.Inventory;
using Framework.Managers;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Blasphemous.Framework.Stats.TestMod.Commands;

internal sealed partial class TestModCommand : AutoModCommand
{
    private const string SignalNote = "classification=test-only-probe-signal-not-gameplay-pass";
    private readonly TestMod _mod;
    private readonly ProbeLedger _ledger;
    private readonly CommandOutput _output;
    private Dictionary<long, ProbeInstanceSnapshot>? _jsonBaseline;

    internal TestModCommand(TestMod mod)
    {
        _mod = mod;
        _ledger = ProbeJournal.Shared;
        _output = new CommandOutput(line => ModLog.Info(line, _mod));
    }

    protected override string CommandName { get { return "statstest"; } }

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
        _output.Signal("[statstest] help: status | probes | events | registrations | scenarios | prepare <id> | check <id> | equip/unequip/add/remove <RB|PR|HE|RE> | relic <status|catalog|activate|observe|revert|reset> | relicgate <list|status|reset|gate|tileable> | relicbell <help|catalog|status|observe|apply|revert|reset> | reliceffect <scenario> <action> | relicfield <status|catalog|observe|apply|revert|reset> | relicobjecteffect <status|catalog|observe|apply|revert|reset> | full guidance: BepInEx log");
    }

    [ModSubCommand("status", "compact registration, lifecycle, and host-marker overview", null, 0)]
    private void SubCommand_Status(string[] parameters)
    {
        WriteLine("external owner=" + ModInfo.ModId + " identity=" + _mod.Name
            + " author=" + _mod.Author + " version=" + _mod.Version);
        WriteLine("Shared read-only probe helpers: EffectProbe, ProbeLedger, ProbeInspector, ProbeJournal.Shared.");
        WriteLine("Use `statstest probes`, `statstest events`, `statstest registrations`, `statstest scenarios`.");
        WriteLine("No command enables, disables, replaces, or persists Stats effects or writes game flags; prepare/equip/unequip request public inventory APIs for test-only setup.");
        _output.Signal("[statstest] status: owner=" + ModInfo.ModId + " identity=" + _mod.Name + " author=" + _mod.Author
            + " version=" + _mod.Version + " | probe signals only, not gameplay pass | details: BepInEx log");
    }

    [ModSubCommand("probes", "list every probe instance, including disposed instances", null, 0)]
    private void SubCommand_Probes(string[] parameters)
    {
        int instances = 0;
        foreach (ProbeInstanceSnapshot s in _ledger.ReadInstances())
        {
            instances++;
            WriteLine("instance=" + s.InstanceId.ToString("D6", CultureInfo.InvariantCulture)
                + " owner=\"" + s.Owner + "\" probe=\"" + s.Probe + "\" effect=" + s.Effect
                + " item=" + s.ItemId + " trigger=" + s.Trigger
                + " initializes=" + s.InitializeCount + " applies=" + s.ApplyCount
                + " removes=" + s.RemoveCount + " updates=" + s.UpdateCount
                + " disposes=" + s.DisposeCount + " hosted=" + Lower(s.IsHosted)
                + " applied=" + Lower(s.IsApplied)
                + " lastApplyDuration=" + Number(s.LastApplyDurationSeconds)
                + " metadata=\"" + s.Metadata + "\"");
        }
        int summaries = 0;
        foreach (ProbeLifecycleSummary summary in ProbeInspector.Summarize(_ledger, ModInfo.ModId))
        {
            summaries++;
            WriteLine(summary.ToSummaryLine());
        }
        _output.Signal("[statstest] probes: logged " + instances + " instances and " + summaries
            + " summaries to BepInEx log (probe signals only, not gameplay pass).");
    }

    [ModSubCommand("events", "show the most recent 120 structured probe and host markers", null, 0)]
    private void SubCommand_Events(string[] parameters)
    {
        List<ProbeEvent> events = new List<ProbeEvent>(_ledger.ReadEvents());
        int first = Math.Max(0, events.Count - 120);
        if (first > 0) WriteLine("... " + first + " earlier probe markers omitted; see BepInEx log.");
        int loggedEvents = 0;
        for (int index = first; index < events.Count; index++)
        {
            WriteLine(events[index].ToLogLine());
            loggedEvents++;
        }
        int hostMarkers = 0;
        foreach (HostMarker marker in _mod.HostEvents.ReadMarkers())
        {
            WriteLine(marker.Line);
            hostMarkers++;
        }
        _output.Signal("[statstest] events: logged recent=" + loggedEvents + " omittedEarlier=" + first
            + " hostMarkers=" + hostMarkers + " to BepInEx log (signals only, not gameplay pass).");
    }

    [ModSubCommand("registrations", "report accepted expectations and rejected no-factory diagnostics", null, 0)]
    private void SubCommand_Registrations(string[] parameters)
    {
        Emit(RegistrationReport());
    }

    [ModSubCommand("relic", "explicit, repeatable, reversible Relic ItemFlag verification scenario", "<status|catalog|activate|observe|revert|reset>", 1)]
    private void SubCommand_Relic(string[] parameters)
    {
        if (parameters.Length < 2)
        {
            WriteLine("Relic verification harness (TestMod only; data and engine flag state, no gameplay effect claim):");
            WriteLine("  statstest relic status   - read-only harness state and live RE01 observation");
            WriteLine("  statstest relic catalog  - static RE01/RE02/RE03/RE07 ItemFlag reference data; no mutation");
            WriteLine("  statstest relic activate - gate on owned, equipped RE01; override its live ItemFlag flagName in place");
            WriteLine("  statstest relic observe  - read-only observation compared with the expected values for the current phase");
            WriteLine("  statstest relic revert   - revert the in-place override and observe the captured baseline");
            WriteLine("  statstest relic reset    - revert when active, then clear harness history");
            Catalog();
            return;
        }

        string action = (parameters[1] ?? string.Empty).ToLowerInvariant();
        RelicVerificationOutcome outcome;
        switch (action)
        {
            case "status":
                outcome = _mod.RelicHarness.Status();
                break;
            case "catalog":
                Catalog();
                return;
            case "activate":
                outcome = _mod.RelicHarness.Activate();
                break;
            case "observe":
                outcome = _mod.RelicHarness.Observe();
                break;
            case "revert":
                outcome = _mod.RelicHarness.Revert();
                break;
            case "reset":
                outcome = _mod.RelicHarness.Reset();
                break;
            default:
                WriteLine("Unknown relic action '" + action + "'. Use: status | catalog | activate | observe | revert | reset");
                _output.Signal("[statstest] relic: unknown action; use status | catalog | activate | observe | revert | reset");
                return;
        }
        Show(outcome.EvidenceLine, outcome.ConsoleLine);
    }

    private void Catalog()
    {
        Show(RelicVerificationCatalog.BuildLine(ModInfo.ModId),
            "[statstest] relic catalog: RE01/RE02/RE03/RE07 reference data only; JSON evidence: BepInEx log");
    }

    [ModSubCommand("scenarios", "list scenario ids accepted by prepare and check", null, 0)]
    private void SubCommand_Scenarios(string[] parameters)
    {
        List<string> ids = new List<string>();
        foreach (ScenarioInfo scenario in Scenarios)
        {
            WriteLine(scenario.Id + " : " + scenario.Description);
            ids.Add(scenario.Id);
        }
        _output.Signal("[statstest] scenarios: " + string.Join(" ", ids.ToArray()) + " | full descriptions: BepInEx log");
    }

    [ModSubCommand("prepare", "prepare a scenario or print its required player actions", "<scenario-id>", 2)]
    private void SubCommand_Prepare(string[] parameters)
    {
        string scenario = parameters[1].ToLowerInvariant();
        if (!Known(scenario))
        {
            Emit(Line(scenario, "prepare", "UNKNOWN_SCENARIO", "use `statstest scenarios`"));
            return;
        }
        switch (scenario)
        {
            case "registrations":
                Show("[StatsCheck] scenario=registrations action=prepare status=OBSERVE_STARTUP " + SignalNote,
                    "[statstest] prepare registrations: observe startup, run registrations + check registrations; inspect Reject warnings in BepInEx log.");
                WriteLine("Startup markers are already in the BepInEx log. Run `statstest registrations` and `statstest check registrations`.");
                WriteLine("For each A.Reject.* entry, inspect the Stats warning: [Stats][VanillaItemEffect] Rejected: owner='...', itemId='...', declaredType='...', trigger='...', reason=...");
                WriteLine("No Reject Factory marker may exist. Expected accepted probes have exactly one Factory marker each at startup.");
                break;
            case "acquire":
                Show("[StatsCheck] scenario=acquire action=prepare " + RemoveFamily("RB") + " " + InventoryState("RB")
                    + " sharedFlag=" + ReadSharedFlag() + " " + SignalNote,
                    "[statstest] prepare acquire: RB01 prepared; acquire naturally, remove RB and reacquire, then check acquire. Full steps + flag boundary: BepInEx log.");
                WriteLine("Acquire RB01 naturally on a state where the Items-owned RB01_EFFECT flag is absent for a first-acquire observation.");
                WriteLine("Observe A.Acquire.RB01.Once and A.Acquire.RB01.Persistent ApplyEffect/RemoveEffect markers.");
                WriteLine("Then unown/remove RB01 (statstest remove RB) and acquire it again. Persistent should apply again on the SAME instance ID; Once must be suppressed by the shared flag and must not be written by TestMod.");
                WriteLine("TestMod never calls Core.Events.SetFlag or edits the flag. Run `statstest check acquire` and inspect sharedFlag before/after save reload or new game.");
                break;
            case "equip":
                Show("[StatsCheck] scenario=equip action=prepare " + EquipAll() + " " + SignalNote,
                    "[statstest] prepare equip: RB/PR/HE/RE prepared; cycle unequip/equip, then check equip. Full steps: BepInEx log.");
                WriteLine("Each family now has its public-API ownership/equip preparation. Observe ApplyEffect and Update markers.");
                WriteLine("Cycle with `statstest unequip RB|PR|HE|RE`, `statstest equip RB|PR|HE|RE`, or normal game UI.");
                WriteLine("Run `statstest check equip` after unequip/re-equip; same instance ID should accumulate applies/removes/updates.");
                break;
            case "ability":
                Show("[StatsCheck] scenario=ability action=prepare " + EnsureEquipped("RB") + " " + ObserveHealing()
                    + " " + SignalNote,
                    "[statstest] prepare ability: RB01 prepared; use the real Healing ability, then check ability. Full steps: BepInEx log.");
                WriteLine("RB01 is prepared. A real ability becoming available is a game condition; TestMod does not unlock or invoke an ability.");
                WriteLine("Use the real Healing ability while RB01 is equipped and inspect both zero and positive EffectTime probes.");
                WriteLine("`check ability` reports the live Healing object/state and both probe summaries; zero means ability-duration-only, positive arms the Items timer.");
                break;
            case "prayer":
                Show("[StatsCheck] scenario=prayer action=prepare " + EnsureEquipped("PR") + " " + ObservePrayer()
                    + " " + SignalNote,
                    "[statstest] prepare prayer: PR01 equipped; use the real prayer, then check prayer. Full steps + metadata: BepInEx log.");
                WriteLine("Use the real equipped prayer PR01 in game. TestMod does not force-cast it.");
                WriteLine("Compare A.PrayerUse.PR01.Modified (usePrayerDurationModifier=true, EffectTime=3) and Unmodified (false, EffectTime=2).");
                WriteLine("The Items host owns cast timing and duration addition. Run `statstest check prayer` for observed Apply/Remove sinceApply timing and metadata.");
                break;
            case "premount":
                Show("[StatsCheck] scenario=premount action=prepare status=MANUAL_STARTUP_ORDER " + InventoryState("RB")
                    + " " + InventoryState("PR") + " " + InventoryState("HE") + " " + InventoryState("RE") + " " + SignalNote,
                    "[statstest] prepare premount: manual startup-order case; requires launch with targets already owned/equipped. Run check premount after loading. Full steps: BepInEx log.");
                WriteLine("This cannot be fabricated from a console command: launch TestMod A on a disposable verification save where the targets are already owned/equipped BEFORE the mod's message pass.");
                WriteLine("Do not use statstest equip for this observation. Confirm in startup log that Initialize/ApplyEffect precedes any manual equip message; run `statstest check premount` after loading.");
                WriteLine("The check reports markers and current inventory state, but console timing alone never proves before-message attachment.");
                break;
            case "repeated":
                Show("[StatsCheck] scenario=repeated action=prepare " + EquipAll() + " " + SignalNote,
                    "[statstest] prepare repeated: targets prepared; repeat triggers on hosted items, then check repeated. Full steps: BepInEx log.");
                WriteLine("Repeat triggers on the SAME hosted item: unequip/equip each family, cast Healing repeatedly, cast PR01 repeatedly, or remove/re-add RB01.");
                WriteLine("Run `statstest check repeated`. Counters must grow on one instance ID; a fresh ID with Initialize would indicate a different host lifetime.");
                break;
            case "rebuild":
                Show("[StatsCheck] scenario=rebuild action=prepare " + EquipAll() + " " + SignalNote,
                    "[statstest] prepare rebuild: record baseline IDs, cause scoped inventory recreation, then check rebuild. Full steps: BepInEx log.");
                WriteLine("Record baseline IDs with `statstest probes`. Cause the scoped inventory recreation that destroys the live item (for example reset/new game/save reload only when that path actually rebuilds inventory).");
                WriteLine("Expected structured causal sequence: Dispose on old ID, then Factory and Initialize on a new ID for the same probe; the old ID must never be reused.");
                WriteLine("If the game preserves the live object instead, that is the preservation/reload observation, not a rebuild. Run `statstest check rebuild`.");
                break;
            case "scene":
                Show("[StatsCheck] scenario=scene action=prepare " + EquipAll() + " " + SignalNote,
                    "[statstest] prepare scene: targets prepared; make an ordinary scene transition, then check scene. Full steps: BepInEx log.");
                WriteLine("Make an ordinary in-game scene transition that keeps persistent inventory objects alive. Do not start a new game or reload.");
                WriteLine("Correlate [StatsHost] event=LevelLoaded with unchanged instance IDs, no intervening Dispose, and continuing Update counters.");
                WriteLine("Run `statstest check scene`; [StatsHost] is only a ModdingAPI lifecycle marker, not gameplay proof.");
                break;
            case "reload":
                Show("[StatsCheck] scenario=reload action=prepare " + EquipAll() + " sharedFlag=" + ReadSharedFlag() + " " + SignalNote,
                    "[statstest] prepare reload: record IDs/flag, save and reload normally, then check reload. Full steps: BepInEx log.");
                WriteLine("Record current IDs and shared RB01_EFFECT flag. Save and reload the same verification slot normally.");
                WriteLine("Inspect [StatsHost] event=LoadGame plus Dispose/Factory/Initialize. Reused live objects keep IDs; only a real reconstruction gets a fresh ID.");
                WriteLine("Run `statstest check reload`; report separately whether the save replay preserved or rebuilt hosts and the flag state you observed.");
                break;
            case "newgame":
                Show("[StatsCheck] scenario=newgame action=prepare " + EquipAll() + " sharedFlag=" + ReadSharedFlag() + " " + SignalNote,
                    "[statstest] prepare newgame: record IDs/flag, start a new game normally, then check newgame. Full steps: BepInEx log.");
                WriteLine("Record current IDs and shared RB01_EFFECT flag. Start a new game normally through the game menu.");
                WriteLine("Inspect [StatsHost] event=NewGame and old Dispose/fresh Factory/Initialize IDs. Report shared RB01_EFFECT flag and Once/Persistent applies after new game.");
                WriteLine("TestMod only reports Items/game-owned flag state read-only; it does not implement or alter persistence. Run `statstest check newgame`.");
                break;
            case "jsonpatch":
                PrepareJsonPatch();
                break;
        }
    }

    [ModSubCommand("check", "inspect structured evidence for a scenario without claiming gameplay pass", "<scenario-id>", 2)]
    private void SubCommand_Check(string[] parameters)
    {
        string scenario = parameters[1].ToLowerInvariant();
        if (!Known(scenario))
        {
            Emit(Line(scenario, "check", "UNKNOWN_SCENARIO", "use `statstest scenarios`"));
            return;
        }
        switch (scenario)
        {
            case "registrations": Emit(RegistrationReport()); break;
            case "acquire": CheckAcquire(); break;
            case "equip": CheckEquip(); break;
            case "ability": CheckAbility(); break;
            case "prayer": CheckPrayer(); break;
            case "premount": CheckPremount(); break;
            case "repeated": CheckRepeated(); break;
            case "rebuild": CheckRebuild(); break;
            case "scene": CheckScene(); break;
            case "reload": CheckSaveMarker("reload", "LoadGame"); break;
            case "newgame": CheckSaveMarker("newgame", "NewGame"); break;
            case "jsonpatch": CheckJsonPatch(); break;
        }
    }

    [ModSubCommand("equip", "test-only preparation: own and equip the representative family item", "<RB|PR|HE|RE>", 2)]
    private void SubCommand_Equip(string[] parameters)
    {
        Emit("[StatsAction] action=equip family=" + parameters[1].ToUpperInvariant() + " "
            + EnsureEquipped(parameters[1].ToUpperInvariant()));
    }

    [ModSubCommand("unequip", "test-only preparation: unequip the representative family item", "<RB|PR|HE|RE>", 2)]
    private void SubCommand_Unequip(string[] parameters)
    {
        string family = parameters[1].ToUpperInvariant();
        Emit("[StatsAction] action=unequip family=" + family + " " + UnequipFamily(family) + " " + InventoryState(family));
    }

    [ModSubCommand("add", "test-only preparation: grant ownership of the representative item", "<RB|PR|HE|RE>", 2)]
    private void SubCommand_Add(string[] parameters)
    {
        string family = parameters[1].ToUpperInvariant();
        Emit("[StatsAction] action=add family=" + family + " " + EnsureOwned(family) + " " + InventoryState(family));
    }

    [ModSubCommand("remove", "test-only preparation: unown the representative item through public inventory API", "<RB|PR|HE|RE>", 2)]
    private void SubCommand_Remove(string[] parameters)
    {
        string family = parameters[1].ToUpperInvariant();
        Emit("[StatsAction] action=remove family=" + family + " " + RemoveFamily(family) + " " + InventoryState(family));
    }

    private string RegistrationReport()
    {
        StringBuilder builder = new StringBuilder();
        StringBuilder detail = new StringBuilder();
        bool startupSignal = true;
        detail.AppendLine("Expected accepted registrations (10 concrete self-authored effects; public call returns void):");
        foreach (AcceptedRegistration item in _mod.Registrations.Accepted)
        {
            ReadOnlyActivity a = Activity(item.Probe);
            bool startupOkay = item.ExceptionType == null && item.InstancesAfterAttempt == 1;
            startupSignal &= startupOkay;
            detail.AppendLine("  probe=\"" + item.Probe + "\" item=" + item.ItemId + " trigger=" + item.Trigger
                + " declaredType=\"" + item.DeclaredType + "\" startupFactoryInstances=" + item.InstancesAfterAttempt
                + " publicCallThrew=" + (item.ExceptionType ?? "none") + " instances=" + a.Instances
                + " hosted=" + a.Hosted + " initialized=" + a.Initializes
                + " runtimeInitialized=" + Lower(a.Initializes > 0)
                + " acceptanceProof=unavailable-from-public-void-api-check-external-Stats-warning");
        }
        detail.AppendLine("Expected rejected registrations (factory must remain silent; Stats warning is the actionable diagnostic):");
        detail.AppendLine("  Log filter: [Stats][VanillaItemEffect] Rejected: owner='...', itemId='...', declaredType='...', trigger='...', reason=...");
        foreach (DiagnosticRegistration item in _mod.Registrations.Diagnostics)
        {
            bool silent = item.Returned && item.ExceptionType == null && item.FactoryInstancesDelta == 0;
            startupSignal &= silent;
            detail.AppendLine("  probe=\"" + item.Name + "\" item=" + item.ItemId + " trigger=" + item.Trigger
                + " declaredType=\"" + item.DeclaredType + "\" returned=" + Lower(item.Returned)
                + " threw=" + (item.ExceptionType ?? "none") + " factoryInstancesDelta=" + item.FactoryInstancesDelta
                + " factorySilent=" + Lower(silent) + " expectedDiagnostic=\"" + item.ExpectedDiagnosticFragment + "\"");
        }
        builder.Append("[StatsCheck] scenario=registrations action=check status=")
            .Append(startupSignal ? "EXPECTED_PUBLIC_CALL_AND_FACTORY_SIGNALS" : "INCOMPLETE_OR_EXCEPTION")
            .Append(" acceptedStartupFactories=").Append(_mod.Registrations.Accepted.Count)
            .Append(" rejectedFactorySilent=").Append(CountSilentDiagnostics())
            .Append('/').Append(_mod.Registrations.Diagnostics.Count)
            .Append(" rejectedDiagnosticsVisibility=external-BepInEx-log acceptanceProof=public-void-no-accepted-log ").Append(SignalNote);
        _output.Detail(detail.ToString());
        return builder.ToString();
    }

    private int CountSilentDiagnostics()
    {
        int count = 0;
        foreach (DiagnosticRegistration item in _mod.Registrations.Diagnostics)
        {
            if (item.Returned && item.ExceptionType == null && item.FactoryInstancesDelta == 0) count++;
        }
        return count;
    }

    private void CheckAcquire()
    {
        ProbeLifecycleSummary once = Summary("A.Acquire.RB01.Once");
        ProbeLifecycleSummary persistent = Summary("A.Acquire.RB01.Persistent");
        string flag = ReadSharedFlag();
        string onceState = ApplyMarkerState(once, "A.Acquire.RB01.Once");
        string persistentState = ApplyMarkerState(persistent, "A.Acquire.RB01.Persistent");
        string status = PairApplyStatus(once, persistent, onceState, persistentState);
        Emit(Line("acquire", "check", status,
            "sharedFlag=" + flag + " onceState=" + onceState + " persistentState=" + persistentState
            + " once={" + once.ToSummaryLine() + "} persistent={" + persistent.ToSummaryLine() + "}"
            + " " + InventoryState("RB") + " flagWriter=ItemsOnly"));
        WriteLine("States describe observed ApplyEffect markers only, not whether the Items host suppressed Once. A zero Once count can also mean the initial shared flag was already present. flag RB01_EFFECT is read-only here; TestMod never writes it or implements persistence.");
    }

    private void CheckEquip()
    {
        string[] labels = { "A.Equip.RB01", "A.Equip.PR01", "A.Equip.HE01", "A.Equip.RE01" };
        string[] families = { "RB", "PR", "HE", "RE" };
        bool all = true;
        bool anyEquipMarker = false;
        bool anyEquipInitialize = false;
        StringBuilder facts = new StringBuilder();
        for (int index = 0; index < labels.Length; index++)
        {
            ProbeLifecycleSummary s = Summary(labels[index]);
            TriggerTrail trail = ObserveTrail(labels[index]);
            string state = EquipState(s, trail);
            all &= trail.OrderedReapply;
            anyEquipMarker |= trail.Apply || trail.RemoveAfterApply;
            anyEquipInitialize |= s.Initializes > 0;
            facts.Append(labels[index]).Append("State=").Append(state).Append(" {")
                .Append(s.ToSummaryLine()).Append("} ").Append(InventoryState(families[index])).Append(' ');
        }
        string status = all ? "ALL_FAMILIES_ORDERED_APPLY_REMOVE_REAPPLY_MARKERS"
            : anyEquipMarker ? "PARTIAL_EQUIP_MARKER_EVIDENCE_NOT_ALL_FOUR_ORDERED"
            : anyEquipInitialize ? "INITIALIZED_ONLY_NO_APPLY"
            : "PENDING_TRIGGER";
        Emit(Line("equip", "check", status, facts.ToString().Trim() + " " + SignalNote));
        WriteLine("Only an ApplyEffect marker followed later by RemoveEffect and then another ApplyEffect on the same registered probe counts as reapply evidence; counters and metadata alone do not establish the trigger outcome.");
    }

    private void CheckAbility()
    {
        ProbeLifecycleSummary zero = Summary("A.Ability.Healing.Zero.RB01");
        ProbeLifecycleSummary positive = Summary("A.Ability.Healing.Positive.RB01");
        string actual = ObserveHealing();
        string zeroState = ApplyMarkerState(zero, "A.Ability.Healing.Zero.RB01");
        string positiveState = ApplyMarkerState(positive, "A.Ability.Healing.Positive.RB01");
        string status = PairApplyStatus(zero, positive, zeroState, positiveState);
        Emit(Line("ability", "check", status,
            "zeroState=" + zeroState + " positiveState=" + positiveState
            + " zero={" + zero.ToSummaryLine() + "} positive={" + positive.ToSummaryLine() + "} realAbility=" + actual + " " + SignalNote));
        WriteLine("Initialization and Healing presence/state are reported separately and are not ApplyEffect evidence. " + status + " describes observed callback markers only, not cast success or timing correctness. Completed Apply-to-Remove/Dispose duration is lastApplyDuration; zero EffectTime is ability-duration-only and the Items host owns cast/timer rules.");
    }

    private void CheckPrayer()
    {
        ProbeLifecycleSummary modified = Summary("A.PrayerUse.PR01.Modified");
        ProbeLifecycleSummary unmodified = Summary("A.PrayerUse.PR01.Unmodified");
        string actual = ObservePrayer();
        string modifiedState = ApplyMarkerState(modified, "A.PrayerUse.PR01.Modified");
        string unmodifiedState = ApplyMarkerState(unmodified, "A.PrayerUse.PR01.Unmodified");
        string status = PairApplyStatus(modified, unmodified, modifiedState, unmodifiedState);
        Emit(Line("prayer", "check", status,
            "modifiedState=" + modifiedState + " unmodifiedState=" + unmodifiedState
            + " modified={" + modified.ToSummaryLine() + "} unmodified={" + unmodified.ToSummaryLine() + "} realPrayerState=" + actual + " " + SignalNote));
        WriteLine("Both author variants are required for BOTH; one variant alone is PARTIAL. Modified declares UsePrayerDurationModifier=true (EffectTime=3); Unmodified declares false (EffectTime=2). Apply markers do not verify the modifier's effect on duration; completed lastApplyDuration/sinceApply timing and actual cast behavior require player observation.");
    }

    private void CheckPremount()
    {
        int targetApplied = 0;
        int targetEquipped = 0;
        int targetHosted = 0;
        StringBuilder facts = new StringBuilder();
        foreach (AcceptedRegistration target in _mod.Registrations.Accepted)
        {
            if (target.Trigger != "OnEquip" || !IsRepresentativeItem(target.ItemId)) continue;
            ProbeLifecycleSummary s = Summary(target.Probe);
            TriggerTrail trail = ObserveTrail(target.Probe);
            bool equipped = IsItemEquipped(target.ItemId);
            bool applied = trail.Apply && s.Applies > 0;
            bool hosted = s.HostedInstances > 0;
            if (equipped) targetEquipped++;
            if (hosted) targetHosted++;
            if (applied) targetApplied++;
            facts.Append("{owner=\"").Append(ModInfo.ModId).Append("\" registered=true probe=\"")
                .Append(target.Probe).Append("\" item=").Append(target.ItemId)
                .Append(" currentlyEquipped=").Append(Lower(equipped))
                .Append(" applyMarkerObserved=").Append(Lower(applied))
                .Append(" hosted=").Append(Lower(hosted))
                .Append(" applies=").Append(s.Applies).Append(" initializes=").Append(s.Initializes).Append("} ");
        }
        bool allTargetsApplied = targetApplied == 4 && targetEquipped == 4;
        string status = allTargetsApplied ? "FOUR_REGISTERED_EQUIP_TARGETS_APPLIED_AND_CURRENTLY_EQUIPPED_ORDER_UNPROVEN"
            : targetApplied > 0 || targetHosted > 0 ? "PARTIAL_REGISTERED_TARGET_MARKERS_ORDER_UNPROVEN"
            : "PENDING_REGISTERED_TARGET_MARKERS";
        Emit(Line("premount", "check", status,
            "registeredEquipTargets=4 currentlyEquipped=" + targetEquipped + " withApplyMarker=" + targetApplied
            + " hosted=" + targetHosted + " targets=\"" + facts.ToString().Trim() + "\" "
            + InventoryState("RB") + " " + InventoryState("PR") + " " + InventoryState("HE") + " " + InventoryState("RE")
            + " evidenceLimit=current-state-and-markers-only-startup-order-unproven " + SignalNote));
        WriteLine("Only the four registered OnEquip target owner/probe pairs are counted; arbitrary A probes do not qualify. Inventory and Apply markers are sampled now, after startup. Only the launch log paired with player confirmation that these targets were already owned/equipped before natural messages can establish premount order.");
    }

    private void CheckRepeated()
    {
        int count = 0;
        StringBuilder facts = new StringBuilder();
        foreach (ProbeLifecycleSummary s in AcceptedSummaries())
        {
            if (s.RepeatedApplySameInstance || s.RepeatedRemoveSameInstance)
            {
                count++;
                facts.Append('{').Append(s.ToSummaryLine()).Append("} ");
            }
        }
        string status = count > 0 ? "SAME_INSTANCE_REPEATED_APPLY_OR_REMOVE_COUNTER_COUNTS"
            : HasAnyAcceptedInitialize() || HasAnyAcceptedMarker() ? "INITIALIZED_OR_SINGLE_APPLY_ONLY_NO_REPEAT_COUNTER"
            : "PENDING_REPEAT";
        Emit(Line("repeated", "check", status,
            "probesWithRepeatCounters=" + count + " " + facts.ToString().Trim() + " " + SignalNote));
        WriteLine("Use `statstest probes` to compare exact IDs. Only an ApplyCount or RemoveCount greater than one on the SAME instance counts here. A later Factory/Initialize on a new ID is a rebuild marker, not reuse; trigger cause remains a player observation.");
    }

    private void CheckRebuild()
    {
        List<string> rebuilt = new List<string>();
        foreach (ProbeLifecycleSummary s in AcceptedSummaries())
        {
            if (!s.DisposeThenFresh) continue;
            long oldId = 0;
            long oldSequence = 0;
            long newId = 0;
            long newSequence = 0;
            foreach (ProbeEvent observation in ProbeInspector.EventsFor(_ledger, ModInfo.ModId, s.Probe))
            {
                if (observation.Stage == ProbeStages.Dispose && oldId == 0)
                {
                    oldId = observation.InstanceId;
                    oldSequence = observation.Sequence;
                }
                else if (oldSequence > 0 && observation.Stage == ProbeStages.Initialize && observation.InstanceId != oldId)
                {
                    newId = observation.InstanceId;
                    newSequence = observation.Sequence;
                }
            }
            if (oldSequence == 0 || newSequence == 0) continue;
            rebuilt.Add(s.Probe + ":disposeId=" + oldId.ToString("D6", CultureInfo.InvariantCulture)
                + "@sequence=" + oldSequence.ToString(CultureInfo.InvariantCulture)
                + "->differentInitializeId=" + newId.ToString("D6", CultureInfo.InvariantCulture)
                + "@sequence=" + newSequence.ToString(CultureInfo.InvariantCulture));
        }
        string status = rebuilt.Count > 0 ? "ORDERED_DISPOSE_MARKER_THEN_DIFFERENT_INSTANCE_INITIALIZE_MARKER"
            : HasAnyAcceptedInitialize() ? "INITIALIZED_ONLY_NO_ORDERED_DISPOSE_THEN_FRESH_INITIALIZE"
            : "PENDING_REBUILD";
        Emit(Line("rebuild", "check", status,
            "rebuiltProbes=" + rebuilt.Count + " evidence=\"" + string.Join("; ", rebuilt.ToArray()) + "\" " + SignalNote));
        WriteLine("This reports increasing ledger sequence markers only: an earlier Dispose and a later Initialize on a different factory ID of the same registered probe. It does not by itself prove which game action rebuilt the inventory.");
    }

    private void CheckScene()
    {
        HostMarker? latest = LatestMarker("LevelLoaded");
        int initializedBeforeMarker = 0;
        List<string> ids = new List<string>();
        if (latest != null)
        {
            foreach (AcceptedRegistration target in _mod.Registrations.Accepted)
            {
                foreach (ProbeInstanceSnapshot instance in ProbeInspector.InstancesFor(_ledger, ModInfo.ModId, target.Probe))
                {
                    if (instance.DisposeCount != 0) continue;
                    double initAt = InitializeTimestamp(instance.InstanceId);
                    if (initAt >= 0d && initAt <= latest.TimestampSeconds)
                    {
                        initializedBeforeMarker++;
                        ids.Add(instance.InstanceId.ToString("D6", CultureInfo.InvariantCulture));
                    }
                }
            }
        }
        string status = latest == null ? "PENDING_LEVEL_LOADED_MARKER"
            : initializedBeforeMarker > 0 ? "LEVEL_LOADED_MARKER_WITH_REGISTERED_HOST_INITIALIZED_BEFORE_MARKER_STILL_HOSTED"
            : "LEVEL_LOADED_MARKER_WITHOUT_PREEXISTING_REGISTERED_HOST";
        Emit(Line("scene", "check", status,
            "levelLoadedMarkers=" + MarkerCount("LevelLoaded") + " hostsInitializedBeforeMarkerStillNotDisposed=" + initializedBeforeMarker
            + " ids=\"" + string.Join(",", ids.ToArray()) + "\" latestLevel=\""
            + (latest == null ? "none" : latest.NewValue) + "\" registeredProbes=" + _mod.Registrations.Accepted.Count
            + " evidence=firstInitializeTimestampAtOrBeforeLatestMarkerAndCurrentZeroDisposeCount " + SignalNote));
        WriteLine("This narrow presence/timestamp check does not prove an ordinary scene transition or host preservation: a new host constructed during that load can also have an Initialize timestamp before the LevelLoaded marker. Correlate continuing Update counters, absence of Dispose across the transition and player observation from the launch log.");
    }

    private void CheckSaveMarker(string scenario, string markerName)
    {
        HostMarker? latest = LatestMarker(markerName);
        int alive = 0;
        int disposed = 0;
        StringBuilder facts = new StringBuilder();
        foreach (ProbeLifecycleSummary s in AcceptedSummaries())
        {
            alive += s.HostedInstances;
            disposed += s.DisposedInstances;
            if (s.Instances > 0) facts.Append('{').Append(s.ToSummaryLine()).Append("} ");
        }
        Emit(Line(scenario, "check", latest != null ? "LIFECYCLE_MARKER_PRESENT_CURRENT_COUNTS_ONLY" : "PENDING_" + markerName.ToUpperInvariant(),
            "markerCount=" + MarkerCount(markerName) + " currentHostedInstances=" + alive + " currentDisposedInstances=" + disposed
            + " sharedFlag=" + ReadSharedFlag() + " baselineComparison=not-performed "
            + facts.ToString().Trim() + " " + SignalNote));
        WriteLine("This only reports that a " + markerName + " host marker exists and the current registered probe counts. It does not compare pre-action IDs and cannot prove the save reload/new-game action occurred. Compare launch-log Dispose/Factory/Initialize IDs and record shared flag and Once/Persistent applies separately with player confirmation.");
    }

    private void PrepareJsonPatch()
    {
        string prep = EnsureEquipped("RB");
        CaptureJsonBaseline();
        int baseline = _jsonBaseline == null ? 0 : _jsonBaseline.Count;
        string status = !_mod.JsonPatch.RegistrationCallReturned ? "PENDING_PUBLIC_REGISTRATION_CALL_RETURN"
            : baseline > 0 ? "PUBLIC_CALL_RETURNED_AND_BASELINE_CAPTURED" : "PENDING_HOSTED_REGISTERED_RB01";
        Show(Line("jsonpatch", "prepare", status,
            "patch=\"" + TestModJsonPatch.PatchName + "\" publicRegisterCallReturned=" + Lower(_mod.JsonPatch.RegistrationCallReturned)
            + (string.IsNullOrEmpty(_mod.JsonPatch.FailureReason) ? string.Empty : " registrationFailure=\"" + _mod.JsonPatch.FailureReason + "\"")
            + " baselineHostedInstances=" + baseline + " " + prep + " " + SignalNote),
            baseline > 0
                ? "[statstest] prepare jsonpatch: baseline captured; run statspatch activate/deactivate for testmod_a_rb01_patch, then check jsonpatch. Steps/limits: BepInEx log."
                : "[statstest] prepare jsonpatch: baseline pending (" + status + "). Full state, setup and limits: BepInEx log.");
        WriteLine("The test-only JSON patch targets RB01 and has activeType=Manually. It requests deletion of RB01's vanilla NormalDmgReduction Bonus/Value 0.1/1 effect and addition of an OnEquip NormalDmgReduction Bonus/Value 0.25/1 stat effect. The public registration call returning is not proof Stats accepted it. The patch is embedded in TestMod A and materialized only into its own content folder; no production resource is changed.");
        WriteLine("Patch content and the model JSON mapping are statically checked; actual matching, apply success and restoration/revert behavior are not proven until run in game. The baseline includes only currently hosted registered RB01 external probes.");
        WriteLine("With RB01 externally hosted, run existing Stats console commands: `statspatch activate " + TestModJsonPatch.PatchName + "`, follow its immediate/next-level-load message, then `statspatch deactivate " + TestModJsonPatch.PatchName + "` and follow its message.");
        WriteLine("After apply and revert, run `statstest check jsonpatch`. It compares only host presence and selected counters; it cannot prove the two statspatch commands ran or that effects applied/reverted. Retain Stats console output and player observations.");
    }

    private void CaptureJsonBaseline()
    {
        Dictionary<long, ProbeInstanceSnapshot> baseline = new Dictionary<long, ProbeInstanceSnapshot>();
        List<string> targetProbes = new List<string>();
        foreach (AcceptedRegistration registration in _mod.Registrations.Accepted)
        {
            if (registration.ItemId == "RB01") targetProbes.Add(registration.Probe);
        }
        foreach (ProbeInstanceSnapshot instance in _ledger.ReadInstances())
        {
            if (instance.Owner == ModInfo.ModId && instance.ItemId == "RB01" && instance.IsHosted
                && targetProbes.Contains(instance.Probe))
            {
                baseline[instance.InstanceId] = instance;
            }
        }
        _jsonBaseline = baseline;
    }

    private void CheckJsonPatch()
    {
        if (_jsonBaseline == null || _jsonBaseline.Count == 0)
        {
            Emit(Line("jsonpatch", "check", "PENDING_BASELINE",
                "run `statstest prepare jsonpatch`, then apply/revert the JSON patch; baselineHostedInstances=0 " + SignalNote));
            return;
        }
        List<ProbeInstanceSnapshot> current = new List<ProbeInstanceSnapshot>(_ledger.ReadInstances());
        int intact = 0;
        int changed = 0;
        StringBuilder changedIds = new StringBuilder();
        foreach (KeyValuePair<long, ProbeInstanceSnapshot> pair in _jsonBaseline)
        {
            ProbeInstanceSnapshot now = current.Find(item => item.InstanceId == pair.Key);
            bool same = now != null && now.IsHosted && now.DisposeCount == pair.Value.DisposeCount
                && now.InitializeCount == pair.Value.InitializeCount && now.Probe == pair.Value.Probe;
            if (same) intact++;
            else
            {
                changed++;
                changedIds.Append(pair.Key.ToString("D6", CultureInfo.InvariantCulture)).Append(',');
            }
        }
        string status = !_mod.JsonPatch.RegistrationCallReturned ? "PUBLIC_REGISTRATION_CALL_NOT_RETURNED"
            : changed == 0 ? "BASELINE_HOSTS_STILL_HOSTED_IDS_INITIALIZE_DISPOSE_COUNTS_UNCHANGED" : "BASELINE_HOST_CHANGED";
        Emit(Line("jsonpatch", "check", status,
            "patch=\"" + TestModJsonPatch.PatchName + "\" publicRegisterCallReturned=" + Lower(_mod.JsonPatch.RegistrationCallReturned)
            + " baseline=" + _jsonBaseline.Count + " matching=" + intact
            + " changed=" + changed + " changedIds=\"" + changedIds.ToString().TrimEnd(',')
            + "\" actionsEvidence=player-statspatch-activate-deactivate-output " + SignalNote));
        WriteLine("Matching proves only that each captured registered RB01 external probe still exists with the same ID/probe, InitializeCount and zero DisposeCount. Apply/Remove/Update counts are recorded in the summaries but are not required to stay unchanged by this comparison. It does not prove Stats accepted the patch, JSON apply/revert ran, damage stats changed or restoration succeeded; retain those Stats console outputs and player observations.");
    }

    private void Emit(string line)
    {
        _output.Signal(line);
    }

    private void Show(string fullLine, string consoleLine)
    {
        _output.Signal(fullLine, consoleLine);
    }

    private void WriteLine(string line)
    {
        _output.Detail(line);
    }

    private string Line(string scenario, string action, string status, string facts)
    {
        return "[StatsCheck] scenario=" + scenario + " action=" + action + " status=" + status
            + " owner=\"" + ModInfo.ModId + "\" " + facts;
    }

    private TriggerTrail ObserveTrail(string probe)
    {
        TriggerTrail trail = new TriggerTrail();
        foreach (ProbeEvent observation in ProbeInspector.EventsFor(_ledger, ModInfo.ModId, probe))
        {
            if (observation.Stage == ProbeStages.ApplyEffect)
            {
                if (trail.RemoveAfterApply) trail.OrderedReapply = true;
                trail.Apply = true;
            }
            else if (observation.Stage == ProbeStages.RemoveEffect && trail.Apply)
            {
                trail.RemoveAfterApply = true;
            }
        }
        return trail;
    }

    private string ApplyMarkerState(ProbeLifecycleSummary summary, string probe)
    {
        return ApplyMarkerState(summary, ObserveTrail(probe));
    }

    private static string ApplyMarkerState(ProbeLifecycleSummary summary, TriggerTrail trail)
    {
        if (summary.Applies > 0 && trail.Apply) return "APPLY_MARKER_OBSERVED";
        if (summary.Initializes > 0) return "INITIALIZED_ONLY_NO_APPLY_MARKER";
        return "PENDING_TRIGGER";
    }

    private static string PairApplyStatus(
        ProbeLifecycleSummary first, ProbeLifecycleSummary second, string firstState, string secondState)
    {
        bool firstApplied = firstState == "APPLY_MARKER_OBSERVED";
        bool secondApplied = secondState == "APPLY_MARKER_OBSERVED";
        if (firstApplied && secondApplied) return "BOTH_VARIANT_APPLY_MARKERS_OBSERVED";
        if (firstApplied || secondApplied) return "PARTIAL_ONLY_ONE_VARIANT_APPLY_MARKER";
        if (first.Initializes > 0 || second.Initializes > 0) return "INITIALIZED_ONLY_NO_APPLY_MARKER";
        return "PENDING_TRIGGER";
    }

    private static string EquipState(ProbeLifecycleSummary summary, TriggerTrail trail)
    {
        if (trail.OrderedReapply) return "APPLY_THEN_REMOVE_THEN_APPLY_ORDER_OBSERVED";
        if (trail.RemoveAfterApply) return "APPLY_THEN_REMOVE_ORDER_OBSERVED_NO_REAPPLY";
        if (trail.Apply) return "APPLY_MARKER_OBSERVED_NO_REMOVE";
        if (summary.Initializes > 0) return "INITIALIZED_ONLY_NO_APPLY_MARKER";
        return "PENDING_TRIGGER";
    }

    private bool HasAnyAcceptedMarker()
    {
        foreach (ProbeLifecycleSummary summary in AcceptedSummaries())
        {
            if (summary.Applies > 0 || summary.Removes > 0) return true;
        }
        return false;
    }

    private bool HasAnyAcceptedInitialize()
    {
        foreach (ProbeLifecycleSummary summary in AcceptedSummaries())
        {
            if (summary.Initializes > 0) return true;
        }
        return false;
    }

    private static bool IsRepresentativeItem(string itemId)
    {
        return itemId == "RB01" || itemId == "PR01" || itemId == "HE01" || itemId == "RE01";
    }

    private static bool IsItemEquipped(string itemId)
    {
        if (!IsRepresentativeItem(itemId)) return false;
        if (!TryInventory(out InventoryManager inventory, out string _)) return false;
        try
        {
            return IsEquipped(inventory, itemId.Substring(0, 2), itemId);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private ReadOnlyActivity Activity(string probe)
    {
        ProbeLifecycleSummary s = Summary(probe);
        return new ReadOnlyActivity(s.Instances, s.HostedInstances, s.Initializes, s.Applies);
    }

    private ProbeLifecycleSummary Summary(string probe)
    {
        return ProbeInspector.SummarizeProbe(_ledger, ModInfo.ModId, probe);
    }

    private IEnumerable<ProbeLifecycleSummary> AcceptedSummaries()
    {
        List<ProbeLifecycleSummary> list = new List<ProbeLifecycleSummary>();
        foreach (AcceptedRegistration item in _mod.Registrations.Accepted)
        {
            list.Add(Summary(item.Probe));
        }
        return list;
    }

    private double InitializeTimestamp(long instanceId)
    {
        foreach (ProbeEvent observation in _ledger.ReadEvents())
        {
            if (observation.InstanceId == instanceId && observation.Stage == ProbeStages.Initialize)
            {
                return observation.TimestampSeconds;
            }
        }
        return -1d;
    }

    private HostMarker? LatestMarker(string name)
    {
        HostMarker? latest = null;
        foreach (HostMarker marker in _mod.HostEvents.ReadMarkers())
        {
            if (marker.Name == name) latest = marker;
        }
        return latest;
    }

    private int MarkerCount(string name)
    {
        int count = 0;
        foreach (HostMarker marker in _mod.HostEvents.ReadMarkers())
        {
            if (marker.Name == name) count++;
        }
        return count;
    }

    private string ReadSharedFlag()
    {
        try
        {
            if (Core.Events == null) return "unavailable";
            return Core.Events.GetFlag("RB01_EFFECT") ? "true" : "false";
        }
        catch (Exception ex)
        {
            return "unavailable(" + ex.GetType().Name + ")";
        }
    }

    private string ObserveHealing()
    {
        try
        {
            if (Core.Logic == null || Core.Logic.Penitent == null) return "present=false reason=player-not-ready";
            var ability = Core.Logic.Penitent.Healing;
            if (ability == null) return "present=false reason=Healing-is-null";
            return "present=true IsUsingAbility=" + Lower(ability.IsUsingAbility)
                + " ReadyToUse=" + Lower(ability.ReadyToUse) + " Casting=" + Lower(ability.Casting)
                + " HasEnoughFervour=" + Lower(ability.HasEnoughFervour)
                + " CastingTime=" + Number(ability.CastingTime);
        }
        catch (Exception ex)
        {
            return "present=unavailable error=" + ex.GetType().Name;
        }
    }

    private string ObservePrayer()
    {
        try
        {
            if (Core.Logic == null || Core.Logic.Penitent == null) return "present=false reason=player-not-ready";
            var ability = Core.Logic.Penitent.PrayerCast;
            if (ability == null) return "present=false reason=PrayerCast-is-null";
            return "present=true IsUsingAbility=" + Lower(ability.IsUsingAbility)
                + " ReadyToUse=" + Lower(ability.ReadyToUse) + " Casting=" + Lower(ability.Casting)
                + " HasEnoughFervour=" + Lower(ability.HasEnoughFervour)
                + " CastingTime=" + Number(ability.CastingTime);
        }
        catch (Exception ex)
        {
            return "present=unavailable error=" + ex.GetType().Name;
        }
    }

    private string EquipAll()
    {
        return EnsureEquipped("RB") + "; " + EnsureEquipped("PR") + "; "
            + EnsureEquipped("HE") + "; " + EnsureEquipped("RE");
    }

    private string EnsureEquipped(string family)
    {
        if (!TryInventory(out InventoryManager inventory, out string reason)) return "family=" + family + " ready=false reason=\"" + reason + "\"";
        string? id = IdFor(family);
        if (id == null) return "family=" + family + " ready=false reason=unsupported-family";
        try
        {
            StringBuilder actions = new StringBuilder();
            actions.Append("family=").Append(family).Append(" id=").Append(id).Append(" ownedBefore=")
                .Append(Lower(IsOwned(inventory, family, id)));
            if (!IsOwned(inventory, family, id))
            {
                bool added = AddOwned(inventory, family, id);
                actions.Append(" addReturned=").Append(Lower(added));
            }
            if (IsOwned(inventory, family, id))
            {
                if (!IsEquipped(inventory, family, id))
                {
                    bool equipped = SetSlot(inventory, family, id);
                    actions.Append(" setSlotReturned=").Append(Lower(equipped));
                }
            }
            else
            {
                actions.Append(" error=item-not-owned-after-add");
            }
            actions.Append(" ownedAfter=").Append(Lower(IsOwned(inventory, family, id)))
                .Append(" equippedAfter=").Append(Lower(IsEquipped(inventory, family, id)));
            return actions.ToString();
        }
        catch (Exception ex)
        {
            return "family=" + family + " ready=false error=" + SafeException(ex);
        }
    }

    private string EnsureOwned(string family)
    {
        if (!TryInventory(out InventoryManager inventory, out string reason)) return "family=" + family + " ready=false reason=\"" + reason + "\"";
        string? id = IdFor(family);
        if (id == null) return "family=" + family + " ready=false reason=unsupported-family";
        try
        {
            bool wasOwned = IsOwned(inventory, family, id);
            bool returned = wasOwned || AddOwned(inventory, family, id);
            return "family=" + family + " id=" + id + " ownedBefore=" + Lower(wasOwned)
                + " addCalled=" + Lower(!wasOwned) + " addReturned=" + Lower(returned)
                + " ownedAfter=" + Lower(IsOwned(inventory, family, id));
        }
        catch (Exception ex)
        {
            return "family=" + family + " ready=false error=" + SafeException(ex);
        }
    }

    private string UnequipFamily(string family)
    {
        if (!TryInventory(out InventoryManager inventory, out string reason)) return "family=" + family + " ready=false reason=\"" + reason + "\"";
        string? id = IdFor(family);
        if (id == null) return "family=" + family + " ready=false reason=unsupported-family";
        try
        {
            bool before = IsEquipped(inventory, family, id);
            EquipableInventoryObject? item = GetEquipable(inventory, family, id);
            if (before && item != null)
            {
                item.UnEquip();
            }
            return "family=" + family + " id=" + id + " equippedBefore=" + Lower(before)
                + " liveObjectPresent=" + Lower(item != null)
                + " equippedAfter=" + Lower(IsEquipped(inventory, family, id));
        }
        catch (Exception ex)
        {
            return "family=" + family + " ready=false error=" + SafeException(ex);
        }
    }

    private string RemoveFamily(string family)
    {
        if (!TryInventory(out InventoryManager inventory, out string reason)) return "family=" + family + " ready=false reason=\"" + reason + "\"";
        string? id = IdFor(family);
        if (id == null) return "family=" + family + " ready=false reason=unsupported-family";
        try
        {
            bool wasOwned = IsOwned(inventory, family, id);
            bool wasEquipped = IsEquipped(inventory, family, id);
            EquipableInventoryObject? item = GetEquipable(inventory, family, id);
            if (wasEquipped && item != null)
            {
                item.UnEquip();
            }
            bool removed = wasOwned && RemoveOwned(inventory, family, id);
            return "family=" + family + " id=" + id + " ownedBefore=" + Lower(wasOwned)
                + " equippedBefore=" + Lower(wasEquipped) + " removeReturned=" + Lower(removed)
                + " ownedAfter=" + Lower(IsOwned(inventory, family, id));
        }
        catch (Exception ex)
        {
            return "family=" + family + " ready=false error=" + SafeException(ex);
        }
    }

    private string InventoryState(string family)
    {
        if (!TryInventory(out InventoryManager inventory, out string reason))
            return "inventory={family=" + family + " ready=false reason=\"" + reason + "\"}";
        string? id = IdFor(family);
        if (id == null) return "inventory={family=" + family + " ready=false reason=unsupported-family}";
        try
        {
            return "inventory={family=" + family + " id=" + id + " owned="
                + Lower(IsOwned(inventory, family, id)) + " equipped="
                + Lower(IsEquipped(inventory, family, id)) + "}";
        }
        catch (Exception ex)
        {
            return "inventory={family=" + family + " ready=false error=" + SafeException(ex) + "}";
        }
    }

    private static bool TryInventory(out InventoryManager inventory, out string reason)
    {
        inventory = null!;
        try
        {
            inventory = Core.InventoryManager;
            if (inventory == null)
            {
                reason = "Core.InventoryManager-is-null";
                return false;
            }
            reason = string.Empty;
            return true;
        }
        catch (Exception ex)
        {
            reason = ex.GetType().Name;
            return false;
        }
    }

    private static string? IdFor(string family)
    {
        switch (family)
        {
            case "RB": return "RB01";
            case "PR": return "PR01";
            case "HE": return "HE01";
            case "RE": return "RE01";
            default: return null;
        }
    }

    private static bool IsOwned(InventoryManager inventory, string family, string id)
    {
        switch (family)
        {
            case "RB": return inventory.IsRosaryBeadOwned(id);
            case "PR": return inventory.IsPrayerOwned(id);
            case "HE": return inventory.IsSwordOwned(id);
            case "RE": return inventory.IsRelicOwned(id);
            default: return false;
        }
    }

    private static bool IsEquipped(InventoryManager inventory, string family, string id)
    {
        switch (family)
        {
            case "RB": return inventory.IsRosaryBeadEquipped(id);
            case "PR": return inventory.IsPrayerEquipped(id);
            case "HE": return inventory.IsSwordEquipped(id);
            case "RE": return inventory.IsRelicEquipped(id);
            default: return false;
        }
    }

    private static bool AddOwned(InventoryManager inventory, string family, string id)
    {
        switch (family)
        {
            case "RB": return inventory.AddRosaryBead(id);
            case "PR": return inventory.AddPrayer(id);
            case "HE": return inventory.AddSword(id);
            case "RE": return inventory.AddRelic(id);
            default: return false;
        }
    }

    private static bool RemoveOwned(InventoryManager inventory, string family, string id)
    {
        switch (family)
        {
            case "RB": return inventory.RemoveRosaryBead(id);
            case "PR": return inventory.RemovePrayer(id);
            case "HE": return inventory.RemoveSword(id);
            case "RE": return inventory.RemoveRelic(id);
            default: return false;
        }
    }

    private static bool SetSlot(InventoryManager inventory, string family, string id)
    {
        switch (family)
        {
            case "RB": return inventory.SetRosaryBeadInSlot(0, id);
            case "PR": return inventory.SetPrayerInSlot(0, id);
            case "HE": return inventory.SetSwordInSlot(0, id);
            case "RE": return inventory.SetRelicInSlot(0, id);
            default: return false;
        }
    }

    private static EquipableInventoryObject? GetEquipable(InventoryManager inventory, string family, string id)
    {
        switch (family)
        {
            case "RB": return inventory.GetRosaryBead(id);
            case "PR": return inventory.GetPrayer(id);
            case "HE": return inventory.GetSword(id);
            case "RE": return inventory.GetRelic(id);
            default: return null;
        }
    }

    private static bool Known(string scenario)
    {
        foreach (ScenarioInfo item in Scenarios)
        {
            if (item.Id == scenario) return true;
        }
        return false;
    }

    private static string Lower(bool value) { return value ? "true" : "false"; }
    private static string Number(float value) { return value.ToString("F3", CultureInfo.InvariantCulture); }
    private static string Number(double value) { return value.ToString("F3", CultureInfo.InvariantCulture); }
    private static string SafeException(Exception ex) { return ex.GetType().Name + ":" + (ex.Message ?? string.Empty).Replace("\"", "'"); }

    private sealed class ReadOnlyActivity
    {
        internal ReadOnlyActivity(int instances, int hosted, int initializes, int applies)
        {
            Instances = instances;
            Hosted = hosted;
            Initializes = initializes;
            Applies = applies;
        }
        internal int Instances { get; }
        internal int Hosted { get; }
        internal int Initializes { get; }
        internal int Applies { get; }
    }

    private sealed class TriggerTrail
    {
        internal bool Apply { get; set; }
        internal bool RemoveAfterApply { get; set; }
        internal bool OrderedReapply { get; set; }
    }

    private sealed class ScenarioInfo
    {
        internal ScenarioInfo(string id, string description) { Id = id; Description = description; }
        internal string Id { get; }
        internal string Description { get; }
    }

    private static readonly ScenarioInfo[] Scenarios =
    {
        new ScenarioInfo("registrations", "accepted factory markers and actionable Stats rejection diagnostics with silent factories"),
        new ScenarioInfo("acquire", "once-only versus persistent acquire, shared RB01_EFFECT flag and persistence evidence"),
        new ScenarioInfo("equip", "equip/unequip/re-equip RB01, PR01, HE01 and RE01"),
        new ScenarioInfo("ability", "Healing EffectTime 0 versus 4 and the real Healing availability/state"),
        new ScenarioInfo("prayer", "PR01 prayer-use apply/remove timing with duration modifier true and false"),
        new ScenarioInfo("premount", "already owned/equipped save mounted before natural messages (launch-order evidence)"),
        new ScenarioInfo("repeated", "repeated triggers reuse one host/instance ID"),
        new ScenarioInfo("rebuild", "Dispose of old ID then fresh factory instance/new ID"),
        new ScenarioInfo("scene", "ordinary scene transition preserves hosts across LevelLoaded"),
        new ScenarioInfo("reload", "save reload lifecycle, IDs and shared once flag"),
        new ScenarioInfo("newgame", "new game lifecycle, IDs and shared once flag"),
        new ScenarioInfo("jsonpatch", "apply/revert testmod_a_rb01_patch on RB01 with external hosts intact")
    };
}
