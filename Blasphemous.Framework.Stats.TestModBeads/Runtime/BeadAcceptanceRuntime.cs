using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.Beads;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.TestModBeads.Core;
using Blasphemous.ModdingAPI;
using Blasphemous.ModdingAPI.Helpers;
using Framework.Inventory;
using Framework.Managers;
using Gameplay.GameControllers.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Blasphemous.Framework.Stats.TestModBeads.Runtime;

/// <summary>
/// Opt-in runtime adapter for one unconditional bead rewrite observation. It uses only a public
/// author registration, public inventory facade confirmations, public read-only runtime observation,
/// public inventory inspection, and the public Penitent Strength attribute. It does not access
/// nonpublic members of Stats, mutate inventory, write saves, or use game flags. Its pure probe and
/// gate decisions live in Core and are linked into the standalone offline tests.
/// </summary>
internal sealed class BeadAcceptanceRuntime
{
    internal const string ScenarioId = "bead-unconditional-rb06-strength-rewrite";
    internal const string PatchName = "bead-acceptance-rb06-strength-rewrite-177";
    internal const string Rubric = "RB06 is already owned and equipped on an authorized disposable profile; the authored entry is an unconditional literal Strength Bonus Value=12.5 OnEquip stat rule; expected native evidence is one additional active ObjectEffect_Stat, Strength.Final increased by 12.5, then after cleanup exactly the prepared baseline is restored. Only this active unconditional scenario is covered; conditional, triggered, bespoke, projectile, gate, RB203, and HE101 paths are not exercised.";
    private const int MaximumTicks = 600;
    private const double MaximumSeconds = 30.0;
    private const int MaximumTraceEntries = 10;

    private readonly BlasMod _mod;
    private readonly InventoryItemStatsPatch _patch;
    private readonly InventoryItemData _data;
    private readonly IdentityCapture _framework;
    private readonly IdentityCapture _consumer;
    private readonly List<string> _trace = new List<string>();
    private AcceptanceEvidence _evidence;
    private IdentityCapture _archive;
    private readonly AcceptanceState _state = new AcceptanceState();
    private string _profile = string.Empty;
    private NativeProbe? _baseline;
    private DateTime _deadlineUtc;
    private int _ticks;
    private int _sceneEpoch;
    private int _saveEpoch;
    private string _lastScene = string.Empty;
    private string _lifecycleEvent = "not-observed";
    private bool _registered;

    // Runtime adapters are thin views over Core.AcceptanceState so the same transitions and
    // monotonic failure history are exercised by the pure offline state-machine tests.
    private AcceptancePhase _phase
    {
        get { return _state.Phase; }
        set { _state.SetPhase(value); }
    }

    private bool _writeObligationPending
    {
        get { return _state.WriteObligationPending; }
        set { _state.SetWriteObligationPending(value); }
    }

    private bool _applyIssued
    {
        get { return _state.ApplyIssued; }
        set { _state.SetApplyIssued(value); }
    }

    private bool _metadataFrozen
    {
        get { return _state.MetadataFrozen; }
        set { _state.SetMetadataFrozen(value); }
    }

    private string _preparedScene { get { return _state.PreparedScene; } }
    private int _preparedSceneEpoch { get { return _state.PreparedSceneEpoch; } }
    private int _preparedSaveEpoch { get { return _state.PreparedSaveEpoch; } }

    internal BeadAcceptanceRuntime(BlasMod mod)
    {
        _mod = mod;
        _framework = Identify(typeof(StatsPatchRegister).Assembly);
        _consumer = Identify(typeof(BeadAcceptanceRuntime).Assembly);
        _archive = IdentityCapture.Unavailable("unavailable reason=archive-not-recorded");
        _patch = new InventoryItemStatsPatch
        {
            name = PatchName,
            activeType = BaseStatsPatch.ActiveType.Unconditional,
            statsPatches = new List<InventoryItemData> { BuildFixture() }
        };
        _data = _patch.statsPatches[0];
        _evidence = NewEvidence(string.Empty);
    }

    internal string ScenarioIdentity { get { return ScenarioId; } }

    private static InventoryItemData BuildFixture()
    {
        InventoryItemData data = new InventoryItemData(ProbeRules.BeadId);
        data.effectAdditions.Add(new ObjectEffect_StatValues
        {
            effectType = ObjectEffect.EffectType.OnEquip,
            statType = EntityStats.StatsTypes.Strength,
            effectMode = ObjectEffect_Stat.EffectMode.Bonus,
            valueType = ObjectEffect_Stat.ValueType.Value,
            value = ProbeRules.StrengthDelta,
            multiplier = 1f,
            useHitAsBaseValue = false
        });
        return data;
    }

    internal void Register(ModServiceProvider provider)
    {
        if (provider == null)
        {
            _registered = false;
            Trace("register-not-requested provider=null; no acceptance evidence");
            return;
        }
        try
        {
            provider.RegisterStatsPatch(_patch);
            _registered = true;
            Trace("register-request source=" + PatchName + " mode=unconditional item=" + ProbeRules.BeadId + " reason=this-return-is-not-acceptance-evidence");
        }
        catch (Exception exception)
        {
            _registered = false;
            Trace("register-exception type=" + exception.GetType().Name + " reason=registration-receipt-is-not-acceptance-evidence");
        }
    }

    internal string Scenarios()
    {
        return "scenario=" + ScenarioId + "\nrubric=" + Rubric
            + "\nother scenarios=NOT_AVAILABLE_IN_THIS_REVISION; this consumer makes no claim about conditional/triggered/bespoke/projectile/gate/RB203/HE101 paths";
    }

    internal string Help()
    {
        return "Commands (test-only acceptance consumer; no command can assert PASS):\n"
            + "help\n"
            + "scenarios\n"
            + "archive <path-to-release-zip>  record the verifier's real acceptance archive identity; required before apply\n"
            + "profile <sanitized-label>       record verifier profile label; locked once preparation writes begin\n"
            + "select <scenario-id>            start fresh evidence only when no write/cleanup obligation exists\n"
            + "prepare <scenario-id>           bootstrap/revoke the public facade for a clean baseline; requires RB06 already owned and equipped\n"
            + "apply <scenario-id>             call the public apply facade once after identity/profile/prepare gates; locks identity metadata\n"
            + "report                          print expected vs observed facts and the bounded verdict\n"
            + "status                          show phase, write obligation, and verdict\n"
            + "cleanup                         call the public revert facade once; explicit cleanup required before any fresh select/reprepare\n\n"
            + "After any failed or incomplete preparation/apply/cleanup, run cleanup until the runtime confirms absence and the bounded report is terminal. If cleanup completes, select fresh evidence before preparing again. A failure is retained in that evidence even if later cleanup completes. Without an authorized disposable profile and real gameplay observation, the verdict remains NOT_OBSERVED or BLOCKED.";
    }

    internal string Select(string? scenario)
    {
        ProbeGate gate = ProbeRules.SelectGate(_state.Phase, _state.WriteObligationPending);
        if (!gate.Allowed) return GateText(gate);
        if (!string.Equals(scenario, ScenarioId, StringComparison.Ordinal))
            return "BLOCKED code=UNKNOWN_SCENARIO phase=" + PhaseToken() + " reason=Only " + ScenarioId + " is implemented in this revision.";
        _evidence = NewEvidence(scenario ?? string.Empty);
        _state.FreshSelect(_evidence);
        _trace.Clear();
        _baseline = null;
        Trace("select scenario=" + ScenarioId + " fresh-evidence=true archive-not-recorded=" + Lower(!_archive.Available));
        return FormatReport();
    }

    internal string SetProfile(string? label)
    {
        ProbeGate gate = ProbeRules.ProfileGate(_state.Phase, _state.WriteObligationPending, _state.ApplyIssued);
        if (!gate.Allowed) return GateText(gate);
        string sanitized = EvidenceText.Sanitize(label, 64);
        if (sanitized.Length == 0)
            return "BLOCKED code=PROFILE_IDENTITY_MISSING phase=" + PhaseToken() + " reason=Provide a nonempty sanitized verifier profile label (not read from saves).";
        _profile = sanitized;
        _evidence.ProfileIdentity = _profile;
        if (_evidence.BlockerCode == "PROFILE_IDENTITY_MISSING") ClearBlocker();
        UpdateMetadata(ReadNative());
        Trace("profile-label recorded value=" + _profile + " source=verifier-label-not-save-proof");
        return EvidenceReport.Format(_evidence, AcceptanceVerdictPolicy.Decide(_evidence));
    }

    internal string SetArchive(string? path)
    {
        if (_applyIssued)
            return "BLOCKED code=ARCHIVE_IDENTITY_LOCKED phase=" + PhaseToken() + " reason=Archive identity is frozen once preparation or apply has issued a public write facade; select fresh evidence after confirmed cleanup.";
        if (_metadataFrozen)
            return "BLOCKED code=FRESH_SELECT_REQUIRED phase=" + PhaseToken() + " reason=Select fresh evidence before recording a new archive identity.";
        IdentityCapture captured = FileIdentityProbe.ReadArchive(path);
        _archive = captured;
        _evidence.ArchiveIdentity = captured.Text;
        _evidence.ArchiveIdentityAvailable = captured.Available;
        if (captured.Available)
        {
            if (_evidence.BlockerCode == "ARCHIVE_IDENTITY_UNAVAILABLE" || _evidence.BlockerCode == "ARCHIVE_IDENTITY_MISSING")
                ClearBlocker();
            UpdateMetadata(null);
            Trace("archive-identity recorded " + captured.Text + " source=verifier-supplied-file-hash");
            return FormatReport();
        }
        return SetBlocker("ARCHIVE_IDENTITY_UNAVAILABLE", "Archive identity was not recorded because the supplied path is not a nonempty, structurally readable ZIP with exactly the expected three-entry consumer layout: " + captured.Text + ".");
    }

    internal string Prepare(string? scenario)
    {
        if (!string.Equals(scenario, ScenarioId, StringComparison.Ordinal))
            return "BLOCKED code=UNKNOWN_SCENARIO phase=" + PhaseToken() + " reason=Only " + ScenarioId + " is implemented in this revision.";
        ProbeGate gate = ProbeRules.PrepareGate(_phase, _writeObligationPending);
        if (!gate.Allowed) return GateText(gate);
        if (!_registered)
            return SetBlocker("PATCH_NOT_REGISTERED", "The public author registration did not complete, so this fixture is unavailable.");
        if (_profile.Length == 0)
            return SetBlocker("PROFILE_IDENTITY_MISSING", "Record a sanitized verifier profile label with profile before preparation.");
        NativeProbe before = ReadNative();
        if (!before.Available)
            return SetBlocker("PREPARE_NATIVE_OBSERVATION_UNAVAILABLE", "Cannot establish the safe RB06 prerequisite from public native reads: " + before.Reason);
        if (!before.Owned || !before.Equipped)
            return SetBlocker("RB06_PREREQUISITE_NOT_MET", "RB06 must already be naturally owned and equipped on an authorized disposable profile; this consumer does not add items, edit inventory, load saves, or change equipment.");

        _baseline = null;
        _evidence.ApplyRequested = false;
        _evidence.CleanupRequested = false;
        _evidence.FixtureRestoreRequired = false;
        _evidence.FixtureRestoreConfirmed = false;
        _evidence.CleanupCheck = new FactCheck { Status = CheckStatus.NotObserved, Code = "CLEANUP_BASELINE_NOT_CAPTURED", Expected = CleanupExpectation(null), Observed = "Cleanup baseline has not been captured." };
        ClearBlocker();
        _state.IssueWrite(AcceptancePhase.Preparing);
        ResetBound();
        _evidence.Actions = AppendAction(_evidence.Actions, "prepare bootstrap: public SetValueToAllTargets once (admit authored declaration), then public RevertValueToAllTargets once (revoke logical ownership); no inventory/save mutation");
        Trace("prepare-bootstrap-request item=" + ProbeRules.BeadId + " native.owned=true native.equipped=true profile-label=" + _profile + " write-obligation=pending");
        UpdateMetadata(ReadNative());
        Exception? actionError = null;
        try { _data.SetValueToAllTargets(); }
        catch (Exception exception) { actionError = exception; }
        try { _data.RevertValueToAllTargets(); }
        catch (Exception exception) { if (actionError == null) actionError = exception; }
        if (actionError != null)
        {
            _phase = AcceptancePhase.PrepareIncomplete;
            _evidence.ActiveCheck = new FactCheck
            {
                Status = CheckStatus.NotObserved,
                Code = "PREPARE_FACADE_EXCEPTION",
                Expected = ActiveExpectation(null),
                Observed = "A public prepare bootstrap facade threw " + actionError.GetType().Name + "; no safe baseline or cleanup confirmation is claimed. Write obligation remains pending; run explicit cleanup."
            };
            Trace("prepare-bootstrap-exception type=" + actionError.GetType().Name + " write-obligation=pending; no baseline");
            FreezeMetadata();
            return FormatReport();
        }
        Refresh(false);
        return FormatReport();
    }

    internal string Apply(string? scenario)
    {
        if (!string.Equals(scenario, ScenarioId, StringComparison.Ordinal))
            return "BLOCKED code=UNKNOWN_SCENARIO phase=" + PhaseToken() + " reason=Only " + ScenarioId + " is implemented in this revision.";
        ProbeGate gate = ProbeRules.ApplyGate(_phase, _writeObligationPending, _baseline != null);
        if (!gate.Allowed) return GateText(gate);
        if (_profile.Length == 0)
            return SetBlocker("PROFILE_IDENTITY_MISSING", "Record a sanitized verifier profile label before apply.");
        if (!_framework.Available || !_consumer.Available)
            return SetBlocker("ASSEMBLY_IDENTITY_UNAVAILABLE", "Loaded framework or consumer file SHA-256 identity was not verified; apply is blocked.");
        if (!_archive.Available || _evidence.ArchiveIdentity.Length == 0)
            return SetBlocker("ARCHIVE_IDENTITY_MISSING", "Record a readable acceptance ZIP with archive <path> before apply; its real file identity is required.");
        if (_baseline == null)
            return SetBlocker("PREPARE_REQUIRED", "No captured baseline is available; run prepare first.");

        NativeProbe current = ReadNative();
        if (!IsBaselineCurrent())
        {
            _evidence.ActiveCheck = new FactCheck
            {
                Status = CheckStatus.Unavailable,
                Code = "BASELINE_INVALIDATED",
                Expected = ActiveExpectation(_baseline),
                Observed = "Gameplay scene/save baseline is no longer current before apply; " + NativeSummary(current)
            };
            _phase = AcceptancePhase.ApplyIncomplete;
            return TerminalBlock("BASELINE_INVALIDATED", "Scene/save lifecycle changed since baseline capture; apply was not written and no success is claimed. Run explicit cleanup to clear any outstanding obligation.");
        }
        if (!current.Available)
        {
            _evidence.ActiveCheck = new FactCheck
            {
                Status = CheckStatus.Unavailable,
                Code = "BASELINE_NOT_CURRENT",
                Expected = ActiveExpectation(_baseline),
                Observed = NativeSummary(current)
            };
            _phase = AcceptancePhase.ApplyIncomplete;
            return TerminalBlock("BASELINE_NOT_CURRENT", "The current native baseline could not be verified before apply; no write was issued.");
        }
        if (!ProbeRules.MatchesBaseline(current, _baseline))
        {
            _evidence.ActiveCheck = new FactCheck
            {
                Status = CheckStatus.Unavailable,
                Code = "BASELINE_NOT_CURRENT",
                Expected = ActiveExpectation(_baseline),
                Observed = "Native facts drifted after prepare before apply; " + NativeSummary(current)
            };
            _phase = AcceptancePhase.ApplyIncomplete;
            return TerminalBlock("BASELINE_NOT_CURRENT", "The prepared native baseline no longer matches public native facts; no write was issued.");
        }

        BeadRuntimeObservation snapshot;
        try { snapshot = StatsPatchRegister.BeadObservation; }
        catch (Exception exception)
        {
            _evidence.ActiveCheck = new FactCheck
            {
                Status = CheckStatus.Unavailable,
                Code = "PUBLIC_OBSERVATION_UNAVAILABLE",
                Expected = ActiveExpectation(_baseline),
                Observed = "Public bead observation threw " + exception.GetType().Name + " before apply; no write was issued."
            };
            _phase = AcceptancePhase.ApplyIncomplete;
            return TerminalBlock("PUBLIC_OBSERVATION_UNAVAILABLE", "Public read-only observation failed before apply; apply is blocked and no success is claimed.");
        }
        BeadDeclarationObservation? declaration = FindDeclaration(snapshot);
        if (declaration == null || declaration.State != BeadLifecycleState.Cleaned)
        {
            _evidence.ActiveCheck = new FactCheck
            {
                Status = CheckStatus.Unavailable,
                Code = "BASELINE_NOT_CURRENT",
                Expected = ActiveExpectation(_baseline),
                Observed = "Public declaration is not clean after preparation; " + RuntimeSummary(declaration)
            };
            _phase = AcceptancePhase.ApplyIncomplete;
            return TerminalBlock("BASELINE_NOT_CURRENT", "The prepared public declaration is not Cleaned; apply is blocked and no success is claimed.");
        }
        string? baselineIssue = ProbeRules.BaselineRuntimeIssue(MapObservation(snapshot, declaration));
        if (baselineIssue != null)
        {
            _evidence.ActiveCheck = new FactCheck
            {
                Status = CheckStatus.Unavailable,
                Code = baselineIssue,
                Expected = ActiveExpectation(_baseline),
                Observed = "Public ownership/attachment baseline is not clean; " + RuntimeSummary(declaration)
            };
            _phase = AcceptancePhase.ApplyIncomplete;
            return TerminalBlock(baselineIssue, "Public runtime ownership or attachment residue makes the baseline ineligible; apply is blocked and no success is claimed.");
        }

        _evidence.ActiveCheck = new FactCheck { Status = CheckStatus.NotObserved, Code = "ACTIVE_NOT_OBSERVED", Expected = ActiveExpectation(_baseline), Observed = "Apply has not yet produced a closed observation." };
        _evidence.CleanupCheck = new FactCheck { Status = CheckStatus.NotObserved, Code = "CLEANUP_NOT_REQUESTED", Expected = CleanupExpectation(_baseline), Observed = "Cleanup has not yet been requested for this applied rewrite." };
        _evidence.ApplyRequested = true;
        _evidence.CleanupRequested = false;
        _evidence.Actions = AppendAction(_evidence.Actions, "apply: public SetValueToAllTargets once for the registered unconditional fixture; no inventory/save/flag mutation");
        _state.IssueWrite(AcceptancePhase.Applying);
        ResetBound();
        Trace("apply-facade-request item=" + ProbeRules.BeadId + " write-obligation=pending; expected active native active-count=baseline+1 strength=baseline+12.5");
        try { _data.SetValueToAllTargets(); }
        catch (Exception exception)
        {
            _phase = AcceptancePhase.ApplyIncomplete;
            _evidence.ActiveCheck = new FactCheck
            {
                Status = CheckStatus.NotObserved,
                Code = "APPLY_FACADE_EXCEPTION",
                Expected = ActiveExpectation(_baseline),
                Observed = "The public apply facade threw " + exception.GetType().Name + "; an attachment may remain and must be cleaned up. No active success is claimed."
            };
            Trace("apply-facade-exception type=" + exception.GetType().Name + " write-obligation=pending; no active success");
            FreezeMetadata();
            return FormatReport();
        }
        Refresh(false);
        return FormatReport();
    }

    internal string Cleanup()
    {
        if (_evidence.ScenarioId.Length == 0)
            return "BLOCKED code=SCENARIO_NOT_SELECTED before cleanup; select " + ScenarioId + ".";
        if (!_writeObligationPending)
        {
            if (_phase == AcceptancePhase.Cleaned)
                return "NOT_OBSERVED code=CLEANUP_NOT_REQUIRED phase=CLEANED reason=The bounded cleanup was already confirmed; no second facade write was issued.";
            return "BLOCKED code=CLEANUP_NOT_REQUIRED phase=" + PhaseToken() + " reason=No write obligation is pending.";
        }
        if (!IsGameSceneLoaded())
        {
            Trace("cleanup-request-blocked no-gameplay-scene; write-obligation=pending");
            return SetBlocker("CLEANUP_REQUIRES_LOADED_GAME_SCENE", "Load the authorized gameplay scene before explicit cleanup; no facade call was made and the write obligation remains pending.");
        }
        if (ProbeRules.CanRetryCleanupWithBlocker(_evidence.BlockerCode))
            ClearBlocker();
        _evidence.CleanupCheck = new FactCheck { Status = CheckStatus.NotObserved, Code = "CLEANUP_NOT_OBSERVED", Expected = CleanupExpectation(_baseline), Observed = "Cleanup was requested once and has not yet been confirmed." };
        _evidence.CleanupRequested = true;
        _evidence.Actions = AppendAction(_evidence.Actions, "cleanup: public RevertValueToAllTargets once; observe public Cleaned plus direct native baseline confirmation; failure history retained");
        _state.BeginCleanup();
        ResetBound();
        Trace("cleanup-facade-request item=" + ProbeRules.BeadId + " write-obligation=pending; no success before confirmed Cleaned/native restoration");
        try { _data.RevertValueToAllTargets(); }
        catch (Exception exception)
        {
            _phase = AcceptancePhase.CleanupIncomplete;
            _state.RecordCleanupFailure(_evidence, "CLEANUP_FACADE_EXCEPTION", "The public cleanup facade threw " + exception.GetType().Name + "; cleanup is unconfirmed, not success. Write obligation remains pending.");
            _evidence.CleanupCheck = new FactCheck
            {
                Status = CheckStatus.NotObserved,
                Code = "CLEANUP_FACADE_EXCEPTION",
                Expected = CleanupExpectation(_baseline),
                Observed = "The public cleanup facade threw " + exception.GetType().Name + "; cleanup is unconfirmed, not success. Write obligation remains pending."
            };
            Trace("cleanup-facade-exception type=" + exception.GetType().Name + " write-obligation=pending; no cleanup success");
            FreezeMetadata();
            return FormatReport();
        }
        Refresh(false);
        return FormatReport();
    }

    internal string Report()
    {
        if (IsPending(_phase)) Refresh(false);
        if (!_metadataFrozen) UpdateMetadata(ReadNative());
        return FormatReport();
    }

    internal string Status()
    {
        if (IsPending(_phase)) Refresh(false);
        VerdictDecision decision = AcceptanceVerdictPolicy.Decide(_evidence);
        return "phase=" + PhaseToken()
            + " write-obligation=" + Lower(_writeObligationPending)
            + " metadata-frozen=" + Lower(_metadataFrozen)
            + " verdict=" + decision.Verdict.ToString().ToUpperInvariant()
            + " code=" + decision.Code
            + " pass-rule=Only real gameplay observation with verified assembly+archive identity, profile label, scene/save currency, active native+runtime evidence, and confirmed native+runtime cleanup can PASS.";
    }

    internal void OnLateUpdate()
    {
        if (IsPending(_phase)) Refresh(true);
    }

    internal void OnLevelLoaded(string oldLevel, string newLevel)
    {
        _sceneEpoch++;
        _lastScene = CurrentScene();
        _lifecycleEvent = "level-loaded";
        Trace("lifecycle level-loaded scene=" + _lastScene + " scene-epoch=" + _sceneEpoch.ToString(CultureInfo.InvariantCulture) + " reason=lifecycle-marker-not-gameplay-evidence");
    }

    internal void OnNewGame()
    {
        StartSaveEpoch("new-game");
    }

    internal void OnLoadGame()
    {
        StartSaveEpoch("load-game");
    }

    internal void OnExitGame()
    {
        StartSaveEpoch("exit-game");
    }

    internal void OnDispose()
    {
        if (IsPending(_phase))
        {
            ModLog.Warn("[BeadAcceptance177] disposal while observation is pending; write-obligation=" + Lower(_writeObligationPending) + " verdict-summary=" + AcceptanceVerdictPolicy.Decide(_evidence).Token + "; no PASS inferred.", _mod);
            return;
        }
        ModLog.Info("[BeadAcceptance177] disposal verdict-summary=" + AcceptanceVerdictPolicy.Decide(_evidence).Token + "; disposal is not proof; full bounded report remains available through report before exit.", _mod);
    }

    private void StartSaveEpoch(string lifecycle)
    {
        _saveEpoch++;
        _lifecycleEvent = lifecycle;
        Trace("lifecycle save=" + lifecycle + " save-epoch=" + _saveEpoch.ToString(CultureInfo.InvariantCulture) + " scene=" + CurrentScene() + " reason=lifecycle-marker-not-gameplay-evidence");
    }

    private void Refresh(bool advanceBound)
    {
        if (!IsPending(_phase)) return;
        if (advanceBound) _ticks++;
        bool timedOut = advanceBound && IsBoundExhausted();
        BeadRuntimeObservation snapshot;
        try { snapshot = StatsPatchRegister.BeadObservation; }
        catch (Exception exception)
        {
            HandleObservationException(exception);
            return;
        }
        BeadDeclarationObservation? declaration = FindDeclaration(snapshot);
        NativeProbe native = ReadNative();
        if (!_metadataFrozen) UpdateMetadata(native);
        if (declaration != null) _evidence.ObservationOrigin = ObservationOrigin.RealGame;
        switch (_phase)
        {
            case AcceptancePhase.Preparing:
                RefreshPreparing(snapshot, declaration, native, timedOut);
                break;
            case AcceptancePhase.Applying:
                RefreshApplying(snapshot, declaration, native, timedOut);
                break;
            case AcceptancePhase.CleanupPending:
                RefreshCleanup(snapshot, declaration, native, timedOut);
                break;
        }
    }

    private void RefreshPreparing(BeadRuntimeObservation snapshot, BeadDeclarationObservation? declaration, NativeProbe native, bool timedOut)
    {
        if (declaration == null)
        {
            if (timedOut) TimeoutCurrent();
            return;
        }
        if (declaration.State == BeadLifecycleState.Cleaned)
        {
            ProbeObservation probe = MapObservation(snapshot, declaration);
            string? baselineIssue = ProbeRules.BaselineRuntimeIssue(probe);
            if (baselineIssue != null)
            {
                _phase = AcceptancePhase.PrepareIncomplete;
                _evidence.ActiveCheck = new FactCheck { Status = CheckStatus.Unavailable, Code = baselineIssue, Expected = ActiveExpectation(null), Observed = RuntimeSummary(declaration) };
                TerminalBlock(baselineIssue, "The public runtime reported Cleaned but does not present a clean baseline; write obligation remains pending and no baseline is accepted.");
                return;
            }
            if (!native.Available || !native.Owned || !native.Equipped)
            {
                _phase = AcceptancePhase.PrepareIncomplete;
                _evidence.ActiveCheck = new FactCheck { Status = CheckStatus.Unavailable, Code = "PREPARE_NATIVE_OBSERVATION_UNAVAILABLE", Expected = ActiveExpectation(null), Observed = RuntimeSummary(declaration) + "; " + NativeSummary(native) };
                TerminalBlock("PREPARE_NATIVE_OBSERVATION_UNAVAILABLE", "Runtime confirmation alone is insufficient for a baseline; public native facts are unavailable or RB06 is no longer naturally owned and equipped. Write obligation remains pending.");
                return;
            }
            if (ProbeRules.CanReleaseWriteObligation(true, baselineIssue, false, false))
                _state.DischargeWriteObligation();
            _baseline = native;
            _state.CapturePreparedContext(CurrentScene(), _sceneEpoch, _saveEpoch);
            _evidence.ActiveCheck = new FactCheck { Status = CheckStatus.NotObserved, Code = "ACTIVE_NOT_OBSERVED", Expected = ActiveExpectation(_baseline), Observed = RuntimeSummary(declaration) + "; " + NativeSummary(native) };
            _evidence.CleanupCheck = new FactCheck { Status = CheckStatus.NotObserved, Code = "CLEANUP_NOT_REQUESTED", Expected = CleanupExpectation(_baseline), Observed = "No apply has been observed; cleanup obligation is discharged for this preparation." };
            _phase = AcceptancePhase.Prepared;
            Trace("prepare-baseline-captured public.cleaned=true native.available=true active=" + _baseline.ActiveComponents.ToString(CultureInfo.InvariantCulture) + " total=" + _baseline.TotalComponents.ToString(CultureInfo.InvariantCulture) + " strength=" + Number(_baseline.StrengthFinal) + " write-obligation=discharged; identity-archive=" + Lower(_archive.Available));
            return;
        }
        if (declaration.State == BeadLifecycleState.Unavailable || declaration.State == BeadLifecycleState.Deferred)
        {
            string blocker = declaration.State == BeadLifecycleState.Deferred ? BeadIssueCodes.OwnershipConflict : BeadIssueCodes.TargetUnavailable;
            _phase = AcceptancePhase.PrepareIncomplete;
            _evidence.ActiveCheck = new FactCheck { Status = CheckStatus.Unavailable, Code = blocker, Expected = ActiveExpectation(null), Observed = RuntimeSummary(declaration) };
            TerminalBlock(blocker, "The public runtime unavailable/deferred target prevents a safe baseline; write obligation remains pending until cleanup is confirmed.");
            return;
        }
        string? failure = ProbeRules.PrepareFailureCode(declaration.State.ToString());
        if (failure != null)
        {
            RecordFailure(failure, "Preparation produced a terminal runtime state before a safe baseline: " + RuntimeSummary(declaration));
            _evidence.ActiveCheck = new FactCheck { Status = CheckStatus.Mismatch, Code = failure, Expected = ActiveExpectation(null), Observed = RuntimeSummary(declaration) };
            _phase = AcceptancePhase.PrepareFailed;
            Trace("prepare-terminal-runtime-failure code=" + failure + " write-obligation=pending; evidence-frozen");
            FreezeMetadata();
            return;
        }
        if (timedOut) TimeoutCurrent();
    }

    private void RefreshApplying(BeadRuntimeObservation snapshot, BeadDeclarationObservation? declaration, NativeProbe native, bool timedOut)
    {
        if (!IsBaselineCurrent())
        {
            _evidence.ActiveCheck = new FactCheck
            {
                Status = CheckStatus.Unavailable,
                Code = "BASELINE_INVALIDATED",
                Expected = ActiveExpectation(_baseline),
                Observed = "Scene/save lifecycle changed after apply; " + RuntimeSummary(declaration) + "; " + NativeSummary(native)
            };
            _phase = AcceptancePhase.ApplyIncomplete;
            Trace("active-baseline-invalidated no-match-no-pass write-obligation=pending; explicit cleanup required");
            FreezeMetadata();
            return;
        }
        if (declaration == null)
        {
            if (timedOut) TimeoutCurrent();
            return;
        }
        if (!IsBaselineCurrent())
        {
            _evidence.ActiveCheck = new FactCheck { Status = CheckStatus.Unavailable, Code = "BASELINE_INVALIDATED", Expected = ActiveExpectation(_baseline), Observed = "Scene/save lifecycle changed while reading active observation; " + RuntimeSummary(declaration) + "; " + NativeSummary(native) };
            _phase = AcceptancePhase.ApplyIncomplete;
            Trace("active-baseline-invalidated no-match-no-pass write-obligation=pending; explicit cleanup required");
            FreezeMetadata();
            return;
        }
        string stateToken = declaration.State.ToString();
        if (declaration.State == BeadLifecycleState.Effective)
        {
            if (!native.Available)
            {
                _evidence.ActiveCheck = new FactCheck { Status = CheckStatus.Unavailable, Code = "ACTIVE_NATIVE_OBSERVATION_UNAVAILABLE", Expected = ActiveExpectation(_baseline), Observed = RuntimeSummary(declaration) + "; " + NativeSummary(native) };
                _phase = AcceptancePhase.ApplyIncomplete;
                Trace("active-native-unavailable no-match write-obligation=pending");
                FreezeMetadata();
                return;
            }
            ProbeObservation probe = MapObservation(snapshot, declaration);
            string? issue = ProbeRules.ActiveRuntimeIssue(probe);
            if (issue != null)
            {
                SetActiveMismatch(declaration, native, issue, "Public runtime/ownership/attachment/rule observation does not match the authored unconditional fixture.");
                return;
            }
            if (!ProbeRules.CanMatchActive(CurrentContext(), probe, native, _baseline))
            {
                if (!IsBaselineCurrent())
                {
                    _evidence.ActiveCheck = new FactCheck { Status = CheckStatus.Unavailable, Code = "BASELINE_INVALIDATED", Expected = ActiveExpectation(_baseline), Observed = RuntimeSummary(declaration) + "; " + NativeSummary(native) };
                    _phase = AcceptancePhase.ApplyIncomplete;
                    Trace("active-baseline-invalidated no-match-no-pass write-obligation=pending; explicit cleanup required");
                    FreezeMetadata();
                    return;
                }
                SetActiveMismatch(declaration, native, "ACTIVE_NATIVE_MISMATCH", "Public native facts do not show exactly one additional active component and the expected Strength rewrite.");
                return;
            }
            _evidence.ActiveCheck = new FactCheck { Status = CheckStatus.Matched, Code = "ACTIVE_REWRITE_OBSERVED", Expected = ActiveExpectation(_baseline), Observed = RuntimeSummary(declaration) + "; " + NativeSummary(native) };
            _phase = AcceptancePhase.ActiveObserved;
            Trace("active-rewrite-observed public=matched native=matched write-obligation=pending; cleanup-confirmed=false");
            return;
        }
        if (declaration.State == BeadLifecycleState.Unavailable || declaration.State == BeadLifecycleState.Deferred)
        {
            string blocker = declaration.State == BeadLifecycleState.Deferred ? BeadIssueCodes.OwnershipConflict : BeadIssueCodes.TargetUnavailable;
            _evidence.ActiveCheck = new FactCheck { Status = CheckStatus.Unavailable, Code = blocker, Expected = ActiveExpectation(_baseline), Observed = RuntimeSummary(declaration) + "; " + NativeSummary(native) };
            _phase = AcceptancePhase.ApplyIncomplete;
            Trace("active-runtime-unavailable blocker=" + blocker + " no-match write-obligation=pending");
            FreezeMetadata();
            return;
        }
        string? mismatch = null;
        if (declaration.State == BeadLifecycleState.PartiallyEffective) mismatch = BeadIssueCodes.PartiallyAttached;
        else if (declaration.State == BeadLifecycleState.Rejected) mismatch = BeadIssueCodes.InvalidDeclaration;
        else if (declaration.State == BeadLifecycleState.AttachmentLost) mismatch = BeadIssueCodes.AttachmentLost;
        else if (declaration.State == BeadLifecycleState.CleanupFailed) mismatch = BeadIssueCodes.CleanupFailed;
        if (mismatch != null)
        {
            SetActiveMismatch(declaration, native, mismatch, "Public runtime reached a terminal non-Effective state: " + stateToken + ".");
            return;
        }
        if (timedOut) TimeoutCurrent();
    }

    private void RefreshCleanup(BeadRuntimeObservation snapshot, BeadDeclarationObservation? declaration, NativeProbe native, bool timedOut)
    {
        bool baselineCurrent = _baseline != null && IsBaselineCurrent();
        bool invalidated = _baseline != null && !baselineCurrent;
        if (invalidated)
        {
            _state.RecordCleanupNonPass(_evidence, "CLEANUP_BASELINE_INVALIDATED", "Scene/save baseline is no longer current for cleanup confirmation.");
            _evidence.CleanupCheck = new FactCheck
            {
                Status = CheckStatus.Unavailable,
                Code = "CLEANUP_BASELINE_INVALIDATED",
                Expected = CleanupExpectation(_baseline),
                Observed = "Scene/save baseline is no longer current for cleanup confirmation; " + RuntimeSummary(declaration) + "; " + NativeSummary(native)
            };
        }
        if (declaration == null)
        {
            if (timedOut) TimeoutCurrent();
            return;
        }
        if (!IsBaselineCurrent() && _baseline != null && !invalidated)
        {
            invalidated = true;
            _state.RecordCleanupNonPass(_evidence, "CLEANUP_BASELINE_INVALIDATED", "Scene/save lifecycle changed while reading cleanup.");
            _evidence.CleanupCheck = new FactCheck { Status = CheckStatus.Unavailable, Code = "CLEANUP_BASELINE_INVALIDATED", Expected = CleanupExpectation(_baseline), Observed = "Scene/save lifecycle changed while reading cleanup; " + RuntimeSummary(declaration) + "; " + NativeSummary(native) };
        }
        if (declaration.State == BeadLifecycleState.Cleaned)
        {
            string? residual = ProbeRules.CleanupRuntimeIssue(MapObservation(snapshot, declaration));
            if (residual != null)
            {
                _state.RecordCleanupFailure(_evidence, residual, "Public runtime reports Cleaned but ownership/attachment residue remains: " + RuntimeSummary(declaration));
                _evidence.CleanupCheck = new FactCheck { Status = CheckStatus.Mismatch, Code = residual, Expected = CleanupExpectation(_baseline), Observed = RuntimeSummary(declaration) + "; " + NativeSummary(native) + "; write obligation is not discharged" };
                _phase = AcceptancePhase.CleanupFailedEvidence;
                Trace("cleanup-residue-failure code=" + residual + " write-obligation=pending; evidence-frozen");
                FreezeMetadata();
                return;
            }
            if (_baseline == null)
            {
                _state.RecordCleanupNonPass(_evidence, "CLEANUP_BASELINE_NOT_CAPTURED", "Public runtime reports Cleaned but no eligible baseline exists to confirm restoration.");
                bool releaseNoBaseline = ProbeRules.CanReleaseWriteObligation(true, residual, false, false);
                if (releaseNoBaseline) _state.DischargeWriteObligation();
                _evidence.CleanupCheck = new FactCheck { Status = CheckStatus.NotObserved, Code = "CLEANUP_BASELINE_NOT_CAPTURED", Expected = CleanupExpectation(null), Observed = RuntimeSummary(declaration) + "; " + NativeSummary(native) + "; public Cleaned and no residual ownership/attachment, but no eligible baseline exists to confirm restoration" };
                _phase = AcceptancePhase.CleanupIncomplete;
                Trace("cleanup-runtime-cleaned-no-baseline write-obligation=" + (releaseNoBaseline ? "discharged" : "pending") + "; cleanup-confirmed=false; no-pass; fresh-select-required");
                FreezeMetadata();
                return;
            }
            if (!IsBaselineCurrent())
            {
                _state.RecordCleanupNonPass(_evidence, "CLEANUP_BASELINE_INVALIDATED", "Old baseline cannot confirm restoration after the lifecycle changed.");
                bool releaseInvalidated = ProbeRules.CanReleaseWriteObligation(true, residual, false, false);
                if (releaseInvalidated) _state.DischargeWriteObligation();
                _evidence.CleanupCheck = new FactCheck { Status = CheckStatus.Unavailable, Code = "CLEANUP_BASELINE_INVALIDATED", Expected = CleanupExpectation(_baseline), Observed = RuntimeSummary(declaration) + "; " + NativeSummary(native) + "; old baseline cannot confirm restoration" };
                _phase = AcceptancePhase.CleanupIncomplete;
                Trace("cleanup-runtime-cleaned-baseline-invalidated write-obligation=" + (releaseInvalidated ? "discharged" : "pending") + "; cleanup-confirmed=false; no-pass; fresh-select-required");
                FreezeMetadata();
                return;
            }
            if (!native.Available)
            {
                _state.RecordCleanupNonPass(_evidence, "CLEANUP_NATIVE_OBSERVATION_UNAVAILABLE", "Public runtime is Cleaned but direct native facts are unavailable; restoration is unconfirmed.");
                _evidence.CleanupCheck = new FactCheck { Status = CheckStatus.Unavailable, Code = "CLEANUP_NATIVE_OBSERVATION_UNAVAILABLE", Expected = CleanupExpectation(_baseline), Observed = RuntimeSummary(declaration) + "; " + NativeSummary(native) };
                _phase = AcceptancePhase.CleanupIncomplete;
                Trace("cleanup-native-unavailable no-confirmation write-obligation=pending");
                FreezeMetadata();
                return;
            }
            if (!ProbeRules.CanMatchCleanup(CurrentContext(), MapObservation(snapshot, declaration), native, _baseline))
            {
                _state.RecordCleanupFailure(_evidence, "CLEANUP_NATIVE_MISMATCH", "Public runtime is Cleaned but direct native facts do not exactly restore the prepared baseline: " + NativeSummary(native));
                _evidence.CleanupCheck = new FactCheck { Status = CheckStatus.Mismatch, Code = "CLEANUP_NATIVE_MISMATCH", Expected = CleanupExpectation(_baseline), Observed = RuntimeSummary(declaration) + "; " + NativeSummary(native) };
                _phase = AcceptancePhase.CleanupFailedEvidence;
                Trace("cleanup-native-mismatch write-obligation=pending; evidence-frozen");
                FreezeMetadata();
                return;
            }
            _evidence.CleanupCheck = new FactCheck { Status = CheckStatus.Matched, Code = "CLEANUP_RESTORED_BASELINE", Expected = CleanupExpectation(_baseline), Observed = RuntimeSummary(declaration) + "; " + NativeSummary(native) };
            if (ProbeRules.CanReleaseWriteObligation(true, residual, true, true))
                _state.ConfirmCleanup();
            else
                _phase = AcceptancePhase.Cleaned;
            Trace("cleanup-confirmed public.cleaned=true native.baseline=restored write-obligation=discharged; no-prior-failure=" + Lower(_evidence.FailureCode.Length == 0) + "; no-prior-cleanup-nonpass=" + Lower(_evidence.FirstCleanupNonPassCode.Length == 0) + "; fresh-select-required-before-reprepare=true");
            FreezeMetadata();
            return;
        }
        string? failure = null;
        if (declaration.State == BeadLifecycleState.Rejected) failure = "CLEANUP_RUNTIME_REJECTED";
        else if (declaration.State == BeadLifecycleState.PartiallyEffective) failure = "CLEANUP_RUNTIME_PARTIALLY_EFFECTIVE";
        else if (declaration.State == BeadLifecycleState.AttachmentLost) failure = "CLEANUP_RUNTIME_ATTACHMENT_LOST";
        else if (declaration.State == BeadLifecycleState.CleanupFailed) failure = "CLEANUP_RUNTIME_CLEANUP_FAILED";
        if (failure != null)
        {
            _state.RecordCleanupFailure(_evidence, failure, "Public cleanup ended in a failure state: " + RuntimeSummary(declaration));
            _evidence.CleanupCheck = new FactCheck { Status = CheckStatus.Mismatch, Code = failure, Expected = CleanupExpectation(_baseline), Observed = RuntimeSummary(declaration) + "; " + NativeSummary(native) + "; write obligation remains pending" };
            _phase = AcceptancePhase.CleanupFailedEvidence;
            Trace("cleanup-terminal-failure code=" + failure + " write-obligation=pending; evidence-frozen");
            FreezeMetadata();
            return;
        }
        if (invalidated)
            Trace("cleanup-baseline-invalidated still-pending state=" + declaration.State.ToString() + " old-baseline-never-matched write-obligation=pending");
        if (timedOut) TimeoutCurrent();
    }

    private void HandleObservationException(Exception exception)
    {
        string type = exception.GetType().Name;
        string expected = _phase == AcceptancePhase.Preparing ? ActiveExpectation(null) : _phase == AcceptancePhase.Applying ? ActiveExpectation(_baseline) : CleanupExpectation(_baseline);
        string reason = "Public read-only bead observation threw " + type + "; verdict is BLOCKED, write obligation remains pending, and no success is claimed.";
        if (_phase == AcceptancePhase.CleanupPending)
            _state.RecordCleanupFailure(_evidence, "PUBLIC_OBSERVATION_UNAVAILABLE", reason);
        else
            _state.RecordFailure(_evidence, "PUBLIC_OBSERVATION_UNAVAILABLE", reason);
        FactCheck check = new FactCheck
        {
            Status = CheckStatus.Unavailable,
            Code = "PUBLIC_OBSERVATION_UNAVAILABLE",
            Expected = expected,
            Observed = "Public read-only bead observation threw " + type + "; no confirmation is inferred."
        };
        if (_phase == AcceptancePhase.Preparing)
        {
            _evidence.ActiveCheck = check;
            _phase = AcceptancePhase.PrepareIncomplete;
        }
        else if (_phase == AcceptancePhase.Applying)
        {
            _evidence.ActiveCheck = check;
            _phase = AcceptancePhase.ApplyIncomplete;
        }
        else if (_phase == AcceptancePhase.CleanupPending)
        {
            _evidence.CleanupCheck = check;
            _phase = AcceptancePhase.CleanupIncomplete;
        }
        SetBlocker("PUBLIC_OBSERVATION_UNAVAILABLE", reason);
        FreezeMetadata();
    }

    private void TimeoutCurrent()
    {
        if (_phase == AcceptancePhase.Preparing)
        {
            _evidence.ActiveCheck = new FactCheck { Status = CheckStatus.NotObserved, Code = "PREPARE_OBSERVATION_TIMED_OUT", Expected = ActiveExpectation(null), Observed = "Bounded preparation observation expired without a public Cleaned confirmation; write obligation remains pending." };
            _phase = AcceptancePhase.PrepareIncomplete;
            Trace("prepare-bounded-timeout write-obligation=pending; evidence-frozen");
            FreezeMetadata();
        }
        else if (_phase == AcceptancePhase.Applying)
        {
            _evidence.ActiveCheck = new FactCheck { Status = CheckStatus.NotObserved, Code = "ACTIVE_OBSERVATION_TIMED_OUT", Expected = ActiveExpectation(_baseline), Observed = "Bounded active observation expired without confirmation; write obligation remains pending." };
            _phase = AcceptancePhase.ApplyIncomplete;
            Trace("active-bounded-timeout write-obligation=pending; evidence-frozen");
            FreezeMetadata();
        }
        else if (_phase == AcceptancePhase.CleanupPending)
        {
            _state.RecordCleanupNonPass(_evidence, "CLEANUP_OBSERVATION_TIMED_OUT", "Bounded cleanup observation expired without public Cleaned and native confirmation; restoration was not confirmed.");
            if (_evidence.CleanupCheck.Code == "CLEANUP_BASELINE_INVALIDATED")
            {
                _phase = AcceptancePhase.CleanupIncomplete;
                Trace("cleanup-bounded-timeout baseline-invalidated old-baseline-not-matched; write-obligation=" + Lower(_writeObligationPending) + "; evidence-frozen");
            }
            else
            {
                _evidence.CleanupCheck = new FactCheck { Status = CheckStatus.NotObserved, Code = "CLEANUP_OBSERVATION_TIMED_OUT", Expected = CleanupExpectation(_baseline), Observed = "Bounded cleanup observation expired without public Cleaned and native confirmation; write obligation remains pending, not success." };
                _phase = AcceptancePhase.CleanupIncomplete;
                Trace("cleanup-bounded-timeout write-obligation=pending; evidence-frozen");
            }
            FreezeMetadata();
        }
    }

    private void SetActiveMismatch(BeadDeclarationObservation declaration, NativeProbe native, string code, string reason)
    {
        RecordFailure(code, reason + " " + RuntimeSummary(declaration) + "; " + NativeSummary(native));
        _evidence.ActiveCheck = new FactCheck { Status = CheckStatus.Mismatch, Code = code, Expected = ActiveExpectation(_baseline), Observed = RuntimeSummary(declaration) + "; " + NativeSummary(native) };
        _phase = AcceptancePhase.ApplyFailed;
        Trace("active-observation-failure code=" + code + " write-obligation=pending; evidence-frozen");
        FreezeMetadata();
    }

    private string TerminalBlock(string code, string reason)
    {
        SetBlocker(code, reason);
        FreezeMetadata();
        return FormatReport();
    }

    private void FreezeMetadata()
    {
        if (_metadataFrozen) return;
        UpdateMetadata(ReadNative());
        _metadataFrozen = true;
    }

    private static ProbeObservation MapObservation(BeadRuntimeObservation snapshot, BeadDeclarationObservation? declaration)
    {
        ProbeObservation mapped = new ProbeObservation();
        List<ProbeOwnership> ownership = new List<ProbeOwnership>();
        if (snapshot != null && snapshot.Ownership != null)
        {
            for (int index = 0; index < snapshot.Ownership.Count; index++)
            {
                BeadOwnershipObservation item = snapshot.Ownership[index];
                if (item != null)
                    ownership.Add(new ProbeOwnership { Scope = item.Scope ?? string.Empty, OwnerDeclarationId = item.OwnerDeclarationId ?? string.Empty, CanonicalItemId = item.CanonicalItemId ?? string.Empty });
            }
        }
        mapped.Ownership = ownership;
        if (declaration == null) return mapped;
        ProbeDeclaration projected = new ProbeDeclaration
        {
            DeclarationId = declaration.DeclarationId ?? string.Empty,
            DeclaredActive = declaration.DeclaredActive,
            CanonicalItemId = declaration.CanonicalItemId ?? string.Empty,
            State = declaration.State.ToString()
        };
        if (declaration.OwnedScopes != null)
        {
            for (int index = 0; index < declaration.OwnedScopes.Count; index++)
                projected.OwnedScopes.Add(declaration.OwnedScopes[index] ?? string.Empty);
        }
        if (declaration.Rules != null)
        {
            for (int index = 0; index < declaration.Rules.Count; index++)
            {
                BeadStatRuleObservation rule = declaration.Rules[index];
                if (rule == null) continue;
                projected.Rules.Add(new ProbeRule
                {
                    RuleKind = rule.RuleKind ?? string.Empty,
                    EffectTypeSpecified = rule.EffectTypeSpecified,
                    EffectType = rule.EffectType ?? string.Empty,
                    UseHitAsBaseValueSpecified = rule.UseHitAsBaseValueSpecified,
                    UseHitAsBaseValue = rule.UseHitAsBaseValue,
                    EffectModeSpecified = rule.EffectModeSpecified,
                    EffectMode = rule.EffectMode ?? string.Empty,
                    EffectModeValue = rule.EffectModeValue,
                    StatTypeSpecified = rule.StatTypeSpecified,
                    StatType = rule.StatType ?? string.Empty,
                    ValueTypeSpecified = rule.ValueTypeSpecified,
                    ValueType = rule.ValueType ?? string.Empty,
                    ValueSpecified = rule.ValueSpecified,
                    Value = rule.Value,
                    MultiplierSpecified = rule.MultiplierSpecified,
                    Multiplier = rule.Multiplier
                });
            }
        }
        if (declaration.Attachments != null)
        {
            for (int index = 0; index < declaration.Attachments.Count; index++)
            {
                BeadAttachmentObservation attachment = declaration.Attachments[index];
                if (attachment == null) continue;
                projected.Attachments.Add(new ProbeAttachment { Scope = attachment.Scope ?? string.Empty, State = attachment.State.ToString(), Present = attachment.Present, ContributionActive = attachment.ContributionActive });
            }
        }
        mapped.Declaration = projected;
        return mapped;
    }

    private static BeadDeclarationObservation? FindDeclaration(BeadRuntimeObservation observation)
    {
        if (observation == null || observation.Declarations == null) return null;
        for (int index = 0; index < observation.Declarations.Count; index++)
        {
            BeadDeclarationObservation item = observation.Declarations[index];
            if (item != null && string.Equals(item.SourcePatchName, PatchName, StringComparison.Ordinal)) return item;
        }
        return null;
    }

    private static string RuntimeSummary(BeadDeclarationObservation? declaration)
    {
        if (declaration == null) return "runtime.declaration=NOT_OBSERVED";
        string rules = declaration.Rules == null ? "none" : declaration.Rules.Count.ToString(CultureInfo.InvariantCulture);
        string attachments = declaration.Attachments == null ? "none" : declaration.Attachments.Count.ToString(CultureInfo.InvariantCulture);
        return "runtime.declaration=" + declaration.State.ToString()
            + " runtime.declared-active=" + Lower(declaration.DeclaredActive)
            + " runtime.canonical-item=" + EvidenceText.Sanitize(declaration.CanonicalItemId, 24)
            + " runtime.rules=" + rules
            + " runtime.attachments=" + attachments;
    }

    private static string ActiveExpectation(NativeProbe? baseline)
    {
        string native = baseline == null ? "native baseline unavailable" : "native owned/equipped equal baseline; one additional active ObjectEffect_Stat and Strength.Final increased by 12.5 (+/-0.01)";
        return "runtime declaration DeclaredActive=true State=Effective CanonicalItemId=RB06 with exactly bead:RB06 owned, public ownership matching our declaration, exactly one Effective attachment Present=true ContributionActive=true with Cleaned history absent, and one explicit OnEquip Strength Bonus Value literal 12.5 multiplier 1 useHitAsBaseValue=false rule; " + native + "; RB06 remains owned and equipped equal to baseline";
    }

    private static string CleanupExpectation(NativeProbe? baseline)
    {
        string native = baseline == null ? "no eligible baseline: restoration cannot be confirmed" : "native owned/equipped equal baseline; total and active ObjectEffect_Stat counts equal baseline; Strength.Final equal baseline (+/-0.01)";
        return "public declaration State=Cleaned with no owned scopes, no ownership entry for bead:RB06, no attachment Present or ContributionActive, and all attachment history Cleaned; " + native;
    }

    private string FormatReport()
    {
        return EvidenceReport.Format(_evidence, AcceptanceVerdictPolicy.Decide(_evidence));
    }

    private string GateText(ProbeGate gate)
    {
        return "BLOCKED code=" + gate.Code + " phase=" + PhaseToken() + " reason=" + gate.Reason;
    }

    private string SetBlocker(string code, string reason)
    {
        string sanitizedCode = EvidenceText.Sanitize(code, 80);
        string sanitizedReason = EvidenceText.Sanitize(reason, 420);
        _evidence.BlockerCode = sanitizedCode;
        _evidence.BlockerReason = sanitizedReason;
        Trace("blocked code=" + sanitizedCode + " reason=" + sanitizedReason);
        UpdateMetadata(ReadNative());
        return FormatReport();
    }

    private void ClearBlocker()
    {
        _evidence.BlockerCode = string.Empty;
        _evidence.BlockerReason = string.Empty;
    }

    private void RecordFailure(string code, string reason)
    {
        _state.RecordFailure(_evidence, code, reason);
    }

    private void UpdateMetadata(NativeProbe? native)
    {
        if (_metadataFrozen) return;
        _evidence.ProfileIdentity = _profile;
        _evidence.FrameworkIdentity = _framework.Text;
        _evidence.FrameworkIdentityAvailable = _framework.Available;
        _evidence.ConsumerIdentity = _consumer.Text;
        _evidence.ConsumerIdentityAvailable = _consumer.Available;
        _evidence.ArchiveIdentity = _archive.Text;
        _evidence.ArchiveIdentityAvailable = _archive.Available;
        _evidence.Scene = "loaded=" + Lower(IsGameSceneLoaded()) + " current=" + CurrentScene()
            + " prepared=" + (_preparedScene.Length == 0 ? "none" : _preparedScene)
            + " scene-epoch=" + _sceneEpoch.ToString(CultureInfo.InvariantCulture)
            + " prepared-scene-epoch=" + (_baseline == null ? "none" : _preparedSceneEpoch.ToString(CultureInfo.InvariantCulture));
        _evidence.SaveState = "lifecycle=" + _lifecycleEvent
            + " save-epoch=" + _saveEpoch.ToString(CultureInfo.InvariantCulture)
            + " prepared-save-epoch=" + (_baseline == null ? "none" : _preparedSaveEpoch.ToString(CultureInfo.InvariantCulture))
            + " public-inventory=" + NativeSummary(native) + " (verifier-supplied profile label, not save proof)";
        _evidence.SanitizedLog = string.Join(" | ", _trace.ToArray());
    }

    private string AppendAction(string current, string action)
    {
        if (_metadataFrozen) return current;
        string bounded = EvidenceText.Sanitize(action, 220);
        string combined = current.Length == 0 ? bounded : current + " ; " + bounded;
        return combined.Length <= 900 ? combined : combined.Substring(combined.Length - 900);
    }

    private void Trace(string message)
    {
        string entry = EvidenceText.Sanitize(message, 200);
        if (_metadataFrozen && _evidence.FailureCode.Length == 0 && _phase != AcceptancePhase.CleanupPending)
        {
            ModLog.Info("[BeadAcceptance177] " + entry + " (frozen evidence unchanged)", _mod);
            return;
        }
        _trace.Add(entry);
        if (_trace.Count > MaximumTraceEntries) _trace.RemoveAt(0);
        if (!_metadataFrozen) _evidence.SanitizedLog = string.Join(" | ", _trace.ToArray());
        ModLog.Info("[BeadAcceptance177] " + entry, _mod);
    }

    private void ResetBound()
    {
        _ticks = 0;
        _deadlineUtc = DateTime.UtcNow.AddSeconds(MaximumSeconds);
    }

    private bool IsBoundExhausted()
    {
        return _ticks >= MaximumTicks || DateTime.UtcNow >= _deadlineUtc;
    }

    private string PhaseToken()
    {
        return _phase.ToString().ToUpperInvariant();
    }

    private static bool IsPending(AcceptancePhase phase)
    {
        return phase == AcceptancePhase.Preparing || phase == AcceptancePhase.Applying || phase == AcceptancePhase.CleanupPending;
    }

    private bool IsBaselineCurrent()
    {
        return ProbeRules.IsBaselineCurrent(CurrentContext());
    }

    private ProbeContext CurrentContext()
    {
        return new ProbeContext
        {
            SceneLoaded = IsGameSceneLoaded(),
            Scene = CurrentScene(),
            SceneEpoch = _sceneEpoch,
            SaveEpoch = _saveEpoch,
            PreparedScene = _preparedScene,
            PreparedSceneEpoch = _preparedSceneEpoch,
            PreparedSaveEpoch = _preparedSaveEpoch
        };
    }

    private NativeProbe ReadNative()
    {
        try
        {
            if (!IsGameSceneLoaded())
                return NativeUnavailable("no gameplay scene is loaded");
            InventoryManager inventory = global::Framework.Managers.Core.InventoryManager;
            if (inventory == null)
                return NativeUnavailable("Core.InventoryManager is unavailable");
            RosaryBead bead = inventory.GetRosaryBead(ProbeRules.BeadId);
            if (bead == null)
                return NativeUnavailable("GetRosaryBead(RB06) returned null");
            if (global::Framework.Managers.Core.Logic == null || global::Framework.Managers.Core.Logic.Penitent == null)
                return NativeUnavailable("Core.Logic.Penitent is unavailable");
            ObjectEffect_Stat[] components = bead.gameObject.GetComponents<ObjectEffect_Stat>();
            NativeProbe facts = new NativeProbe
            {
                Owned = inventory.IsRosaryBeadOwned(ProbeRules.BeadId),
                Equipped = inventory.IsRosaryBeadEquipped(ProbeRules.BeadId),
                TotalComponents = components.Length,
                StrengthFinal = global::Framework.Managers.Core.Logic.Penitent.Stats.Strength.Final,
                Available = true
            };
            for (int index = 0; index < components.Length; index++)
                if (components[index] != null && components[index].IsApplied) facts.ActiveComponents++;
            return facts;
        }
        catch (Exception exception)
        {
            return NativeUnavailable("public native inventory/attribute read threw " + exception.GetType().Name);
        }
    }

    private static NativeProbe NativeUnavailable(string reason)
    {
        return new NativeProbe { Available = false, Reason = EvidenceText.Sanitize(reason, 160) };
    }

    private static string NativeSummary(NativeProbe? native)
    {
        if (native == null || !native.Available) return "native=UNAVAILABLE(" + (native == null ? "not-read" : native.Reason) + ")";
        return "native.rb06-owned=" + Lower(native.Owned)
            + " native.rb06-equipped=" + Lower(native.Equipped)
            + " native.total-stat-components=" + native.TotalComponents.ToString(CultureInfo.InvariantCulture)
            + " native.active-stat-components=" + native.ActiveComponents.ToString(CultureInfo.InvariantCulture)
            + " native.strength-final=" + Number(native.StrengthFinal);
    }

    private static bool IsGameSceneLoaded()
    {
        try { return SceneHelper.GameSceneLoaded; }
        catch (Exception) { return false; }
    }

    private static string CurrentScene()
    {
        try { return EvidenceText.Sanitize(SceneHelper.CurrentScene, 80); }
        catch (Exception) { return "unavailable"; }
    }

    private AcceptanceEvidence NewEvidence(string scenario)
    {
        return new AcceptanceEvidence
        {
            ScenarioId = scenario,
            ProfileIdentity = _profile,
            FrameworkIdentity = _framework.Text,
            ConsumerIdentity = _consumer.Text,
            FrameworkIdentityAvailable = _framework.Available,
            ConsumerIdentityAvailable = _consumer.Available,
            ArchiveIdentity = _archive.Text,
            ArchiveIdentityAvailable = _archive.Available
        };
    }

    private static IdentityCapture Identify(Assembly assembly)
    {
        string name = "unknown";
        try
        {
            AssemblyName assemblyName = assembly.GetName();
            name = EvidenceText.Sanitize(assemblyName.Name ?? "unknown", 96);
            string informational = string.Empty;
            object[] attributes = assembly.GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute), false);
            if (attributes.Length > 0)
                informational = ((AssemblyInformationalVersionAttribute)attributes[0]).InformationalVersion ?? string.Empty;
            string hash;
            string hashReason;
            bool verifiedFile = FileIdentityProbe.TryHashFile(assembly.Location, out hash, out hashReason);
            string text = "assembly=" + name
                + " version=" + EvidenceText.Sanitize(assemblyName.Version == null ? "unknown" : assemblyName.Version.ToString(), 40)
                + " informational=" + EvidenceText.Sanitize(informational, 96)
                + " runtime=" + EvidenceText.Sanitize(assembly.ImageRuntimeVersion, 32)
                + " mvid=" + assembly.ManifestModule.ModuleVersionId.ToString("D")
                + " sha256=" + (verifiedFile ? hash : "unavailable")
                + " file-hash-status=" + (verifiedFile ? "verified" : "unavailable reason=" + EvidenceText.Sanitize(hashReason, 80));
            return IdentityCapture.Create(verifiedFile, text);
        }
        catch (Exception exception)
        {
            return IdentityCapture.Unavailable("assembly=" + name + " sha256=unavailable identity-error=" + exception.GetType().Name);
        }
    }

    private static string Number(float value)
    {
        return value.ToString("R", CultureInfo.InvariantCulture);
    }

    private static string Lower(bool value)
    {
        return value ? "true" : "false";
    }
}
