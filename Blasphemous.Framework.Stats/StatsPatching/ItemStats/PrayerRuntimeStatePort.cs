using Blasphemous.Framework.Stats.Patches;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats;

/// <summary>
/// The single owner of Prayer runtime state that lives outside item components.
/// </summary>
/// <remarks>
/// The port publishes active overrides per native Prayer id and captures owned live state before
/// its first write. PR04 publishes only its equipped-sword Life-drain coefficient; the native
/// Harmony adapter enters a transient read scope that writes the override into the native field
/// for the synchronous native formula and restores the captured original before returning.
/// Revert removes the published override before restoring the field, so subsequent reads are
/// behavior-neutral. If a target or controller is destroyed, replaced, or unreachable the port
/// reports a runtime-pending diagnostic instead of claiming an exact restoration. PR201 and
/// PR202 publish only their native boolean gate operands; they capture or write no live game
/// state, so releasing them only removes the published override. PR07 multishot and PR09 storm
/// inputs follow the same boundary through transient read scopes: the controller holds the
/// projected values only while the owning Prayer's native shot or storm frame is reading them,
/// and the captured originals are restored before any other consumer runs.
/// PR203 trap-loop inputs use the generated-owner binding: each live
/// <c>PR203ElmFireLoopEffect</c> owned by the bound Prayer is captured immediately before its
/// first native <c>OnApplyEffect</c> reads the inputs, and is restored on release. The port never
/// runs or replays the native coroutine: the native loop keeps reading its own fields, multiplying
/// its serialized per-trap waits by the fixed trap count, applying
/// <c>PrayerStrengthMultiplier.Final</c> to the raw base damage, and adding duration-driven pulses
/// only under its own positive <c>PrayerDurationAddition.Final</c> condition.
/// </remarks>
internal sealed class PrayerRuntimeStatePort
{
    private readonly IPrayerRuntimeHost _host;
    private readonly Dictionary<string, Binding> _bindings =
        new Dictionary<string, Binding>(StringComparer.Ordinal);
    private readonly Stack<Binding> _readScopes = new Stack<Binding>();
    private readonly List<string> _pendingRestorations = new List<string>();
    private readonly Stack<PR07Binding> _pr07Scopes = new Stack<PR07Binding>();
    private readonly Stack<PR09Binding> _pr09Scopes = new Stack<PR09Binding>();
    private readonly List<PR07Binding> _pr07DeferredRestorations = new List<PR07Binding>();
    private readonly List<PR09Binding> _pr09DeferredRestorations = new List<PR09Binding>();
    private PR07Binding _pr07Binding;
    private PR09Binding _pr09Binding;
    private readonly GeneratedOwnerLedger<PR08ShieldSystemState> _pr08ShieldSystemOwners =
        new GeneratedOwnerLedger<PR08ShieldSystemState>();
    private readonly GeneratedOwnerLedger<PR203TrapLoopState> _pr203TrapLoopOwners =
        new GeneratedOwnerLedger<PR203TrapLoopState>();
    private readonly GeneratedOwnerLedger<PR101GuardianState> _pr101GuardianOwners =
        new GeneratedOwnerLedger<PR101GuardianState>();
    private readonly GeneratedOwnerLedger<PR05CherubSystemState> _pr05CherubSystemOwners =
        new GeneratedOwnerLedger<PR05CherubSystemState>();
    private readonly GeneratedOwnerLedger<PR201PortalState> _pr201PortalOwners =
        new GeneratedOwnerLedger<PR201PortalState>();
    private readonly Stack<Binding> _pr201PlacementScopes = new Stack<Binding>();
    private readonly GeneratedOwnerLedger<PR15ToxicCloudEffectState> _pr15ToxicCloudEffectOwners =
        new GeneratedOwnerLedger<PR15ToxicCloudEffectState>();
    private readonly GeneratedOwnerLedger<PR15GeneratedCloudState> _pr15GeneratedCloudOwners =
        new GeneratedOwnerLedger<PR15GeneratedCloudState>();
    private readonly GeneratedOwnerLedger<PR03BeamAreaState> _pr03BeamAreaOwners =
        new GeneratedOwnerLedger<PR03BeamAreaState>();
    private int _pr03BeamAreaSpawnDepth;
    private readonly GeneratedOwnerLedger<PR14ProjectileState> _pr14ProjectileOwners =
        new GeneratedOwnerLedger<PR14ProjectileState>();
    private int _pr14ProjectileSpawnDepth;
    private readonly GeneratedOwnerLedger<PR09GeneratedAreaState> _pr09GeneratedAreaOwners =
        new GeneratedOwnerLedger<PR09GeneratedAreaState>();
    private int _pr09GeneratedAreaSpawnDepth;
    private readonly Dictionary<object, EffectCleanupRecord> _effectCleanups =
        new Dictionary<object, EffectCleanupRecord>(ReferenceComparer.Instance);

    /// <summary>
    /// The port owned by the running mod.
    /// </summary>
    internal static PrayerRuntimeStatePort Instance { get; } =
        new PrayerRuntimeStatePort(UnityPrayerRuntimeHost.Instance);

    internal PrayerRuntimeStatePort(IPrayerRuntimeHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <summary>
    /// Number of lost-owner or unreachable-owner restorations left runtime-pending.
    /// </summary>
    internal int PendingRestorationCount => _pendingRestorations.Count;

    /// <summary>
    /// Whether any runtime restoration could not be verified and stays pending.
    /// </summary>
    internal bool HasPendingRestoration => _pendingRestorations.Count > 0;

    /// <summary>
    /// The Prayer identities and states whose restoration is still runtime-pending.
    /// </summary>
    internal IEnumerable<string> PendingRestorations => _pendingRestorations;

    /// <summary>
    /// Reconciles the runtime residue of one Prayer effect that the framework is removing. The
    /// first call captures and records this effect's exact contribution; later calls only clean
    /// what remains pending and never repeat a successful restoration. Native cleanup that
    /// already ran is observed as an empty contribution and causes no write. Tracked external
    /// hosts are refused before any capture or write.
    /// </summary>
    internal PrayerEffectReconcileResult ReconcileEffect(object effect)
    {
        if (effect == null)
            return PrayerEffectReconcileResult.NothingToDoResult;

        bool tracked;
        try
        {
            tracked = _host.IsTrackedPrayerEffect(effect);
        }
        catch (Exception exception)
        {
            string errorDiagnostic =
                $"Prayer effect residue for tracked-host check on `{effect.GetType().FullName}` could " +
                $"not be established: {exception.GetType().Name}: {exception.Message}; nothing was " +
                "captured or changed and runtime result is pending.";
            _host.ReportDiagnostic(errorDiagnostic);
            return PrayerEffectReconcileResult.Pending(
                PrayerEffectRestorationPart.None,
                errorDiagnostic);
        }
        if (tracked)
        {
            string trackedDiagnostic =
                $"Prayer effect residue for `{effect.GetType().FullName}`: the effect is a tracked " +
                "external host; it is never captured, cleared, or restored by the framework and is " +
                "left intact.";
            _host.ReportDiagnostic(trackedDiagnostic);
            return PrayerEffectReconcileResult.TrackedResult(trackedDiagnostic);
        }

        if (_effectCleanups.TryGetValue(effect, out EffectCleanupRecord existing))
        {
            if (existing.Cleaned)
            {
                return PrayerEffectReconcileResult.AlreadyCleanedResult(existing.RestoredParts);
            }
            if (existing.CaptureFailed)
            {
                return PrayerEffectReconcileResult.Pending(
                    existing.PendingParts,
                    existing.LastDiagnostic);
            }
            return RestorePendingParts(effect, existing);
        }

        string prayerId;
        try
        {
            prayerId = _host.GetEffectOwnerPrayerId(effect) ?? "<unknown>";
        }
        catch (Exception)
        {
            prayerId = "<unknown>";
        }
        PrayerEffectContribution contribution = null;
        string captureDiagnostic = null;
        bool captured;
        try
        {
            captured = _host.TryCapturePrayerEffectContribution(
                effect,
                out contribution,
                out captureDiagnostic);
        }
        catch (Exception exception)
        {
            captured = false;
            captureDiagnostic =
                $"Prayer effect residue for `{prayerId}` ({effect.GetType().FullName}) could not be " +
                $"captured: {exception.GetType().Name}: {exception.Message}; nothing was changed and " +
                "runtime result is pending.";
        }

        if (!captured || contribution == null)
        {
            string kind = contribution != null && !string.IsNullOrEmpty(contribution.Kind)
                ? contribution.Kind
                : effect.GetType().Name;
            string diagnostic = string.IsNullOrEmpty(captureDiagnostic)
                ? $"Prayer effect residue for `{prayerId}` ({kind}) could not be established; nothing " +
                  "was changed and runtime result is pending."
                : captureDiagnostic;
            var failedRecord = new EffectCleanupRecord(prayerId, kind)
            {
                CaptureFailed = true,
                PendingParts = contribution != null
                    ? contribution.Parts
                    : PrayerEffectRestorationPart.None,
                LastDiagnostic = diagnostic,
            };
            _effectCleanups[effect] = failedRecord;
            AddPendingEntry(failedRecord);
            _host.ReportDiagnostic(diagnostic);
            return PrayerEffectReconcileResult.Pending(failedRecord.PendingParts, diagnostic);
        }

        if (contribution.Parts == PrayerEffectRestorationPart.None)
            return PrayerEffectReconcileResult.NothingToDoResult;

        var record = new EffectCleanupRecord(
            prayerId,
            string.IsNullOrEmpty(contribution.Kind)
                ? effect.GetType().Name
                : contribution.Kind)
        {
            Contribution = contribution,
            PendingParts = contribution.Parts,
        };
        _effectCleanups[effect] = record;
        return RestorePendingParts(effect, record);
    }

    /// <summary>
    /// The currently published PR04 equipped-sword Life-drain override, or <c>null</c> when no
    /// active PR04 patch owns one.
    /// </summary>
    internal float? PR04EquippedSwordLifeDrainOverride
    {
        get
        {
            return _bindings.TryGetValue(PrayerRuntimeGates.PR04Id, out Binding binding)
                ? binding.PR04EquippedSwordLifeDrainOverride
                : null;
        }
    }

    /// <summary>
    /// Queries the active PR04 override through the pure gate.
    /// </summary>
    internal bool TryGetPR04EquippedSwordLifeDrain(out float coefficient)
    {
        coefficient = 0f;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR04Id, out Binding binding))
            return false;

        return PrayerRuntimeGates.TryResolvePR04EquippedSwordDrain(
            binding.PR04EquippedSwordLifeDrainOverride,
            out coefficient);
    }

    /// <summary>
    /// The currently published PR201 unequip-time portal-disposal override, or <c>null</c> when
    /// no active PR201 patch owns one.
    /// </summary>
    internal bool? PR201UnequipPortalDisposalOverride
    {
        get
        {
            return _bindings.TryGetValue(PrayerRuntimeGates.PR201Id, out Binding binding)
                ? binding.PR201UnequipPortalDisposalOverride
                : null;
        }
    }

    /// <summary>
    /// The currently published PR202 grab-suppression override, or <c>null</c> when no active
    /// PR202 patch owns one.
    /// </summary>
    internal bool? PR202GrabSuppressionOverride
    {
        get
        {
            return _bindings.TryGetValue(PrayerRuntimeGates.PR202Id, out Binding binding)
                ? binding.PR202GrabSuppressionOverride
                : null;
        }
    }

    /// <summary>
    /// Resolves the native PR201 equipped operand seen by the unequip-time check through the
    /// pure gate and the currently published override. No binding is behavior-neutral.
    /// </summary>
    internal bool ResolvePR201EquippedForUnequipCheck(bool nativeEquipped)
    {
        return PrayerRuntimeGates.ResolvePR201EquippedForUnequipCheck(
            nativeEquipped,
            PR201UnequipPortalDisposalOverride);
    }

    /// <summary>
    /// Resolves the native PR202 equipped operand seen by the grab branch through the pure gate
    /// and the currently published override. No binding is behavior-neutral.
    /// </summary>
    internal bool ResolvePR202EquippedForGrab(bool nativeEquipped)
    {
        return PrayerRuntimeGates.ResolvePR202EquippedForGrab(
            nativeEquipped,
            PR202GrabSuppressionOverride);
    }

    /// <summary>
    /// Whether an active PR07 override is published for the PR07 multishot route.
    /// </summary>
    internal bool HasPR07MultishotOverride => _pr07Binding != null;

    /// <summary>
    /// Whether an active PR09 override is published for the PR09 storm route.
    /// </summary>
    internal bool HasPR09StormOverride => _pr09Binding != null;

    /// <summary>
    /// The currently published PR07 multishot inputs, or <c>null</c> when inactive.
    /// </summary>
    internal PR07MultishotOverride PR07MultishotOverride => _pr07Binding?.Overrides;

    /// <summary>
    /// The currently published PR09 storm inputs, or <c>null</c> when inactive.
    /// </summary>
    internal PR09StormOverride PR09StormOverride => _pr09Binding?.Overrides;

    /// <summary>
    /// The currently published PR08 generated shield-system inputs, or <c>null</c> when inactive.
    /// </summary>
    internal PR08ShieldSystemOverride PR08ShieldSystemOverride
    {
        get
        {
            return _bindings.TryGetValue(PrayerRuntimeGates.PR08Id, out Binding binding)
                && binding.Gate == GateKind.PR08ShieldSystem
                    ? binding.PR08ShieldSystemOverride
                    : null;
        }
    }

    /// <summary>
    /// Number of live-or-captured PR08 generated shield-system instances currently bound to the
    /// published PR08 override.
    /// </summary>
    internal int PR08ShieldSystemOwnerCount => _pr08ShieldSystemOwners.Count;

    /// <summary>
    /// The currently published PR203 trap-loop inputs, or <c>null</c> when inactive.
    /// </summary>
    internal PR203TrapLoopOverride PR203TrapLoopOverride
    {
        get
        {
            return _bindings.TryGetValue(PrayerRuntimeGates.PR203Id, out Binding binding)
                && binding.Gate == GateKind.PR203TrapLoop
                    ? binding.PR203TrapLoopOverride
                    : null;
        }
    }

    /// <summary>
    /// Number of live-or-captured PR203 trap-loop owners currently bound to the published PR203
    /// override.
    /// </summary>
    internal int PR203TrapLoopOwnerCount => _pr203TrapLoopOwners.Count;

    /// <summary>
    /// The currently published PR101 generated guardian inputs, or <c>null</c> when inactive.
    /// </summary>
    internal PR101GuardianOverride PR101GuardianOverride
    {
        get
        {
            return _bindings.TryGetValue(PrayerRuntimeGates.PR101Id, out Binding binding)
                && binding.Gate == GateKind.PR101Guardian
                    ? binding.PR101GuardianOverride
                    : null;
        }
    }

    /// <summary>
    /// The currently published PR15 toxic-cloud inputs, or <c>null</c> when inactive.
    /// </summary>
    internal PR15ToxicCloudOverride PR15ToxicCloudOverride
    {
        get
        {
            return _bindings.TryGetValue(PrayerRuntimeGates.PR15Id, out Binding binding)
                && binding.Gate == GateKind.PR15ToxicCloud
                    ? binding.PR15ToxicCloudOverride
                    : null;
        }
    }

    /// <summary>
    /// The currently published PR201 numeric inputs, or <c>null</c> when no numeric publication
    /// (including a numeric publication subsequently narrowed to a gate only) owns PR201.
    /// </summary>
    internal PR201PortalOverride PR201PortalOverride
    {
        get
        {
            return _bindings.TryGetValue(PrayerRuntimeGates.PR201Id, out Binding binding)
                && binding.Gate == GateKind.PR201PortalRuntime
                    ? binding.PR201PortalOverride
                    : null;
        }
    }

    /// <summary>
    /// Number of live-or-captured PR101 generated guardian instances currently bound to the
    /// published PR101 override.
    /// </summary>
    internal int PR101GuardianOwnerCount => _pr101GuardianOwners.Count;

    /// <summary>
    /// The currently published PR05 generated cherub-system inputs, Prayer-strength efficiency and
    /// per-child base projectile damages, or <c>null</c> when no PR05 patch owns one.
    /// </summary>
    internal PR05CherubSystemOverride PR05CherubSystemOverride
    {
        get
        {
            return _bindings.TryGetValue(PrayerRuntimeGates.PR05Id, out Binding binding)
                && binding.Gate == GateKind.PR05CherubSystem
                    ? binding.PR05CherubSystemOverride
                    : null;
        }
    }

    /// <summary>
    /// Number of live-or-captured PR05 generated cherub-system instances currently bound to the
    /// published PR05 override.
    /// </summary>
    internal int PR05CherubSystemOwnerCount => _pr05CherubSystemOwners.Count;

    /// <summary>
    /// Number of generated PR201 portal instances currently captured for the published owner.
    /// </summary>
    internal int PR201PortalOwnerCount => _pr201PortalOwners.Count;

    /// <summary>
    /// Number of live-or-captured PR15 effect and generated-cloud instances currently bound to
    /// the published PR15 override.
    /// </summary>
    internal int PR15ToxicCloudOwnerCount =>
        _pr15ToxicCloudEffectOwners.Count + _pr15GeneratedCloudOwners.Count;

    /// <summary>
    /// The currently published PR03 generated beam-area inputs, or <c>null</c> when inactive.
    /// </summary>
    internal PR03BeamAreaOverride PR03BeamAreaOverride
    {
        get
        {
            return _bindings.TryGetValue(PrayerRuntimeGates.PR03Id, out Binding binding)
                && binding.Gate == GateKind.PR03BeamArea
                    ? binding.PR03BeamAreaOverride
                    : null;
        }
    }

    /// <summary>
    /// Number of live-or-captured PR03 generated beam-area instances currently bound to the
    /// published PR03 override.
    /// </summary>
    internal int PR03BeamAreaOwnerCount => _pr03BeamAreaOwners.Count;

    /// <summary>
    /// The currently published PR12 accepted-target delay-decay coefficient, or <c>null</c> when
    /// the native <c>0.8</c> progression is left untouched.
    /// </summary>
    internal float? PR12DelayDecayCoefficientOverride
    {
        get
        {
            return _bindings.TryGetValue(PrayerRuntimeGates.PR12Id, out Binding binding)
                && binding.Gate == GateKind.PR12DelayDecay
                    ? binding.PR12DelayDecayCoefficientOverride
                    : null;
        }
    }

    /// <summary>
    /// Resolves the PR12 accepted-target delay-decay coefficient. Returns <c>false</c> and leaves
    /// the native progression untouched when no override is published.
    /// </summary>
    internal bool TryResolvePR12DelayDecayOverride(out float coefficient)
    {
        if (_bindings.TryGetValue(PrayerRuntimeGates.PR12Id, out Binding binding)
            && binding.Gate == GateKind.PR12DelayDecay
            && binding.PR12DelayDecayCoefficientOverride.HasValue)
        {
            coefficient = binding.PR12DelayDecayCoefficientOverride.Value;
            return true;
        }
        coefficient = 0f;
        return false;
    }

    /// <summary>
    /// The effective PR12 delay-decay coefficient: the published override when present, otherwise
    /// the native <c>0.8</c>.
    /// </summary>
    internal float ResolvePR12DelayDecayCoefficient()
    {
        return TryResolvePR12DelayDecayOverride(out float coefficient)
            ? coefficient
            : PrayerRuntimeGates.PR12NativeDelayDecayCoefficient;
    }

    /// <summary>
    /// Whether a native PR03 beam spawn is currently in progress. Other consumers of
    /// <c>BossSpawnedAreaAttack</c> (for example PR09 storm areas or boss attacks) never see the
    /// PR03 generated-owner binding unless this PR03-owned scope is active.
    /// </summary>
    internal bool IsPR03BeamAreaSpawnActive => _pr03BeamAreaSpawnDepth > 0;

    /// <summary>
    /// Marks the start of one PR03 beam spawn. The PR03 beam route opens this scope around the
    /// native spawn (or the custom PR03 hit spawn), and the pooled area's native
    /// <c>OnObjectReuse</c> passes through <see cref="SynchronizePR03BeamAreaOnReuse"/> inside it.
    /// </summary>
    internal void BeginPR03BeamAreaSpawn()
    {
        _pr03BeamAreaSpawnDepth++;
    }

    /// <summary>
    /// Marks the end of one PR03 beam spawn. Repeated calls without a matching begin are a no-op.
    /// </summary>
    internal void EndPR03BeamAreaSpawn()
    {
        if (_pr03BeamAreaSpawnDepth > 0)
            _pr03BeamAreaSpawnDepth--;
    }

    /// <summary>
    /// The currently published PR14 generated projectiles, or <c>null</c> when inactive.
    /// </summary>
    internal PR14ProjectileOverride PR14ProjectileOverride
    {
        get
        {
            return _bindings.TryGetValue(PrayerRuntimeGates.PR14Id, out Binding binding)
                && binding.Gate == GateKind.PR14Projectile
                    ? binding.PR14ProjectileOverride
                    : null;
        }
    }

    /// <summary>
    /// Number of live-or-captured PR14 generated projectiles currently bound to the published
    /// PR14 override.
    /// </summary>
    internal int PR14ProjectileOwnerCount => _pr14ProjectileOwners.Count;

    /// <summary>
    /// Whether one native PR14 orb spawn is currently in progress. Other consumers of pooled
    /// <c>StraightProjectile</c>/<c>ProjectileWeapon</c> instances never enter the PR14 binding
    /// unless this PR14-owned scope is active.
    /// </summary>
    internal bool IsPR14ProjectileSpawnActive => _pr14ProjectileSpawnDepth > 0;

    /// <summary>
    /// Marks the start of one PR14 orb spawn. The PR14 hit route opens this scope around both
    /// the vanilla and the custom-hit paths, and each orb passes through
    /// <see cref="SynchronizePR14ProjectileOnReuse"/> and
    /// <see cref="SynchronizePR14ProjectileSpeedOnInit"/> inside it.
    /// </summary>
    internal void BeginPR14ProjectileSpawn()
    {
        _pr14ProjectileSpawnDepth++;
    }

    /// <summary>
    /// Marks the end of one PR14 orb spawn. Repeated calls without a matching begin are a no-op.
    /// </summary>
    internal void EndPR14ProjectileSpawn()
    {
        if (_pr14ProjectileSpawnDepth > 0)
            _pr14ProjectileSpawnDepth--;
    }

    /// <summary>
    /// The controller captured for the published PR07 multishot route, or <c>null</c> when no
    /// override is published. Harmony adapters use this handle only to invoke the owning native
    /// route inside a transient read scope.
    /// </summary>
    internal object PR07MultishotController => _pr07Binding?.Controller;

    /// <summary>
    /// The controller captured for the published PR09 storm route, or <c>null</c> when no
    /// override is published.
    /// </summary>
    internal object PR09StormController => _pr09Binding?.Controller;

    /// <summary>
    /// The currently published PR09 generated storm-area inputs, or <c>null</c> when inactive.
    /// </summary>
    internal PR09GeneratedAreaOverride PR09GeneratedAreaOverride
    {
        get
        {
            return _bindings.TryGetValue(PrayerRuntimeGates.PR09Id, out Binding binding)
                && binding.Gate == GateKind.PR09GeneratedArea
                    ? binding.PR09GeneratedAreaOverride
                    : null;
        }
    }

    /// <summary>
    /// Number of live-or-captured PR09 generated storm-area instances currently bound to the
    /// published PR09 override.
    /// </summary>
    internal int PR09GeneratedAreaOwnerCount => _pr09GeneratedAreaOwners.Count;

    /// <summary>
    /// Whether a PR09 storm spawn is currently in progress. Other consumers of
    /// <c>BossSpawnedAreaAttack</c> (for example PR03 beam areas or boss attacks) never see the
    /// PR09 generated-owner binding unless this PR09-owned scope is active.
    /// </summary>
    internal bool IsPR09GeneratedAreaSpawnActive => _pr09GeneratedAreaSpawnDepth > 0;

    /// <summary>
    /// Tries to mark the start of one PR09 generated storm-area spawn for <paramref name="controller"/>.
    /// Returns <c>true</c> only when a PR09 generated-area override is published and the controller
    /// is the current live PR09 storm controller; the caller must pair a successful call with
    /// <see cref="EndPR09GeneratedAreaSpawn"/>. Other controllers sharing the pooled area type are
    /// rejected without producing a host read, write or diagnostic.
    /// </summary>
    internal bool TryBeginPR09GeneratedAreaSpawn(object controller)
    {
        if (controller == null)
            return false;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR09Id, out Binding binding)
            || binding.Gate != GateKind.PR09GeneratedArea)
        {
            return false;
        }

        object liveController = _pr09Binding != null
            ? _pr09Binding.Controller
            : _host.ResolvePR09StormController();
        if (liveController == null
            || !ReferenceEquals(liveController, controller)
            || !_host.IsPR09StormControllerAlive(controller))
        {
            return false;
        }

        _pr09GeneratedAreaSpawnDepth++;
        return true;
    }

    /// <summary>
    /// Marks the end of one PR09 generated storm-area spawn. Repeated calls without a matching
    /// begin are a no-op.
    /// </summary>
    internal void EndPR09GeneratedAreaSpawn()
    {
        if (_pr09GeneratedAreaSpawnDepth > 0)
            _pr09GeneratedAreaSpawnDepth--;
    }

    /// <summary>
    /// Synchronizes the existing PR07/PR09 controller routes with the Prayer hit spec resolved for
    /// one item pass. An active route publishes its Values-derived inputs, composing any typed
    /// PR07 runtime tuning owned by the same patch. A tuning-only PR07 patch stays published
    /// without taking over its native damage or hit. An omitted route releases only its route
    /// contribution so future scoped reads fall back to tuning-only or native behavior; a paired
    /// tuning binding is not discarded when a null or inactive route is synchronized.
    /// tuning binding is not discarded when a null or inactive route is synchronized. PR09's
    /// generated-area <c>damage</c> input is the raw damage source for the shared raw-input
    /// precedence when no explicit Values <c>hitData</c> is supplied; all other generated
    /// storm-area fields stay in the separately published runtime tuning binding.
    /// </summary>
    internal void SyncHitRoutes(object owner, PrayerHitSpec spec)
    {
        if (owner == null)
            throw new ArgumentNullException(nameof(owner));

        if (spec == null)
            spec = PrayerHitSpec.Empty;

        Binding pr07Tuning = null;
        if (_bindings.TryGetValue(PrayerRuntimeGates.PR07Id, out Binding candidate)
            && candidate.Gate == GateKind.PR07MultishotTuning)
        {
            pr07Tuning = candidate;
        }

        PR07MultishotOverride pr07Route = null;
        if (spec.PR07.IsActive())
        {
            pr07Route = new PR07MultishotOverride
            {
                SlowTimeDuration = spec.PR07SlowTimeDuration,
                ShotSound = spec.PR07BeamShootSound,
                HitData = spec.PR07,
            };
        }

        if (pr07Route != null)
        {
            PR07MultishotOverride effective = ComposePR07Multishot(
                pr07Route,
                pr07Tuning?.PR07MultishotTuningOverride);
            PublishPR07MultishotCore(
                pr07Tuning?.Owner,
                owner,
                effective,
                pr07Route);
        }
        else if (pr07Tuning != null)
        {
            // The typed tuning owner and the session route owner are distinct. A pass without a
            // route may only remove the calling session's own contribution; a foreign session
            // cannot clear another session's paired route or republish the tuning owner's capture.
            DropPR07RouteContribution(owner, pr07Tuning);
        }
        else
        {
            ReleasePR07(owner);
        }

        if (spec.PR09.IsActive())
        {
            if (_bindings.TryGetValue(PrayerRuntimeGates.PR09Id, out Binding generatedAreaBinding)
                && generatedAreaBinding.Gate == GateKind.PR09GeneratedArea
                && generatedAreaBinding.PR09GeneratedAreaOverride != null
                && generatedAreaBinding.PR09GeneratedAreaOverride.Damage.HasValue)
            {
                PrayerRawInputPrecedence.ApplyRawPrayerDamage(
                    spec.PR09,
                    generatedAreaBinding.PR09GeneratedAreaOverride.Damage,
                    spec.PR09ExplicitHitData);
            }

            PublishPR09Storm(owner, new PR09StormOverride
            {
                Seconds = spec.PR09TotalPrayerDuration,
                Offset = spec.PR09InitialXOffsetScale,
                TotalAreas = spec.PR09TotalLightningBoltsCount,
                DistanceBetweenAreas = spec.PR09DistanceBetweenLightningBolts,
                HitData = spec.PR09,
                DerivedPoolSize = spec.PR09LightningBoltPoolSize ?? 20,
            });
        }
        else
        {
            ReleasePR09(owner);
        }
    }

    /// <summary>
    /// Publishes the PR07 multishot inputs owned by one active Prayer patch, capturing the live
    /// controller's original slow-time, shot sound and attack hit state before any transient
    /// write. Repeating the same owner updates the projection without recapturing the originals.
    /// </summary>
    internal void PublishPR07Multishot(object owner, PR07MultishotOverride overrides)
    {
        if (owner == null)
            throw new ArgumentNullException(nameof(owner));
        if (overrides == null)
            throw new ArgumentNullException(nameof(overrides));
        PR07MultishotOverride route = overrides != null && !overrides.PreserveNativeHit
            ? overrides
            : null;
        PublishPR07MultishotCore(
            overrides != null && overrides.PreserveNativeHit ? owner : null,
            route != null ? owner : null,
            overrides,
            route);
    }

    private void PublishPR07MultishotCore(
        object tuningOwner,
        object routeOwner,
        PR07MultishotOverride overrides,
        PR07MultishotOverride routeOverrides)
    {
        if (overrides == null)
            throw new ArgumentNullException(nameof(overrides));
        if (tuningOwner == null && routeOwner == null)
            throw new ArgumentNullException(nameof(tuningOwner));

        PR07Binding existing = _pr07Binding;
        object resolvedController = null;
        bool resolvedForDeferred = false;
        if (existing != null)
        {
            if (!PR07OwnersMatch(existing.TuningOwner, tuningOwner)
                || !PR07OwnersMatch(existing.RouteOwner, routeOwner))
            {
                Reject(
                    $"Rejecting Prayer runtime state on `{PrayerRuntimeGates.PR07Id}`: " +
                    $"{PrayerRuntimeGates.PR07MultishotState} is already owned by another active " +
                    "Prayer patch; the existing override stays published.");
                return;
            }

            if (_host.IsPR07MultishotControllerAlive(existing.Controller))
            {
                existing.Owner = tuningOwner ?? routeOwner;
                existing.TuningOwner = tuningOwner;
                existing.RouteOwner = routeOwner;
                existing.Overrides = overrides;
                existing.RouteOverrides = routeOverrides;
                return;
            }

            _pr07Binding = null;
            existing.Lost = true;
            existing.ScopeDepth = 0;
            RecordPending(
                PrayerRuntimeGates.PR07Id,
                PrayerRuntimeGates.PR07MultishotState,
                $"Prayer runtime state for `{PrayerRuntimeGates.PR07Id}` " +
                $"({PrayerRuntimeGates.PR07MultishotState}) could not be kept active: the live " +
                "multishot attack controller is destroyed, replaced, or unreachable; runtime " +
                "result is pending.");
        }
        else if (_pr07DeferredRestorations.Count > 0)
        {
            // A release during an open native shot cleared the published binding but deferred the
            // field restoration until that shot ends. Resolve before capturing so a new publication
            // cannot mistake the still-projected values for the controller's originals.
            resolvedForDeferred = true;
            resolvedController = _host.ResolvePR07MultishotController();
            if (resolvedController != null)
            {
                foreach (PR07Binding deferred in _pr07DeferredRestorations)
                {
                    if (!ReferenceEquals(deferred.Controller, resolvedController) ||
                        !_host.IsPR07MultishotControllerAlive(deferred.Controller))
                        continue;

                    if (!PR07OwnersMatch(deferred.TuningOwner, tuningOwner)
                        || !PR07OwnersMatch(deferred.RouteOwner, routeOwner))
                    {
                        Reject(
                            $"Rejecting Prayer runtime state on `{PrayerRuntimeGates.PR07Id}`: " +
                            $"{PrayerRuntimeGates.PR07MultishotState} is still being restored after " +
                            "a native shot owned by another Prayer patch; the existing deferred " +
                            "restoration is kept.");
                        return;
                    }

                    _pr07DeferredRestorations.Remove(deferred);
                    deferred.Owner = tuningOwner ?? routeOwner;
                    deferred.TuningOwner = tuningOwner;
                    deferred.RouteOwner = routeOwner;
                    deferred.Overrides = overrides;
                    deferred.RouteOverrides = routeOverrides;
                    _pr07Binding = deferred;
                    return;
                }
            }
        }

        object controller = resolvedForDeferred
            ? resolvedController
            : _host.ResolvePR07MultishotController();
        if (controller == null || !_host.IsPR07MultishotControllerAlive(controller))
        {
            RecordPending(
                PrayerRuntimeGates.PR07Id,
                PrayerRuntimeGates.PR07MultishotState,
                $"Prayer runtime state for `{PrayerRuntimeGates.PR07Id}` " +
                $"({PrayerRuntimeGates.PR07MultishotState}) is runtime-pending: the live multishot " +
                "attack controller is destroyed, replaced, or unreachable before its original " +
                "slow-time and attack inputs could be captured; runtime result is pending.");
            return;
        }

        PR07MultishotControllerState original = _host.ReadPR07MultishotController(controller);
        _pr07Binding = new PR07Binding(
            tuningOwner ?? routeOwner,
            controller,
            original,
            overrides,
            routeOverrides,
            tuningOwner,
            routeOwner);
    }

    private static bool PR07OwnersMatch(object existing, object incoming)
    {
        // A missing existing owner may be filled by a legitimate pairing. An owner that is
        // already present is never erased or replaced by a null or different incoming owner.
        return existing == null || (incoming != null && ReferenceEquals(existing, incoming));
    }

    /// <summary>
    /// Publishes the PR09 storm inputs owned by one active Prayer patch, capturing the live
    /// controller's original storm timing, placement and area inputs before any transient write.
    /// The derived pool size is diagnostic only and is never written to the shared controller.
    /// </summary>
    internal void PublishPR09Storm(object owner, PR09StormOverride overrides)
    {
        if (owner == null)
            throw new ArgumentNullException(nameof(owner));
        if (overrides == null)
            throw new ArgumentNullException(nameof(overrides));

        PR09Binding existing = _pr09Binding;
        object resolvedController = null;
        bool resolvedForDeferred = false;
        if (existing != null)
        {
            if (!ReferenceEquals(existing.Owner, owner))
            {
                Reject(
                    $"Rejecting Prayer runtime state on `{PrayerRuntimeGates.PR09Id}`: " +
                    $"{PrayerRuntimeGates.PR09StormState} is already owned by another active " +
                    "Prayer patch; the existing override stays published.");
                return;
            }

            if (_host.IsPR09StormControllerAlive(existing.Controller))
            {
                existing.Overrides = overrides;
                ReportPR09PoolReachIfNeeded(existing);
                return;
            }

            _pr09Binding = null;
            existing.Lost = true;
            existing.ScopeDepth = 0;
            RecordPending(
                PrayerRuntimeGates.PR09Id,
                PrayerRuntimeGates.PR09StormState,
                $"Prayer runtime state for `{PrayerRuntimeGates.PR09Id}` " +
                $"({PrayerRuntimeGates.PR09StormState}) could not be kept active: the live storm " +
                "attack controller is destroyed, replaced, or unreachable; runtime result is " +
                "pending.");
        }
        else if (_pr09DeferredRestorations.Count > 0)
        {
            // As with PR07, never recapture a controller whose previous native frame has not yet
            // restored its captured originals.
            resolvedForDeferred = true;
            resolvedController = _host.ResolvePR09StormController();
            if (resolvedController != null)
            {
                foreach (PR09Binding deferred in _pr09DeferredRestorations)
                {
                    if (!ReferenceEquals(deferred.Controller, resolvedController) ||
                        !_host.IsPR09StormControllerAlive(deferred.Controller))
                        continue;

                    if (!ReferenceEquals(deferred.Owner, owner))
                    {
                        Reject(
                            $"Rejecting Prayer runtime state on `{PrayerRuntimeGates.PR09Id}`: " +
                            $"{PrayerRuntimeGates.PR09StormState} is still being restored after " +
                            "a native storm frame owned by another Prayer patch; the existing " +
                            "deferred restoration is kept.");
                        return;
                    }

                    _pr09DeferredRestorations.Remove(deferred);
                    deferred.Overrides = overrides;
                    _pr09Binding = deferred;
                    ReportPR09PoolReachIfNeeded(deferred);
                    return;
                }
            }
        }

        object controller = resolvedForDeferred
            ? resolvedController
            : _host.ResolvePR09StormController();
        if (controller == null || !_host.IsPR09StormControllerAlive(controller))
        {
            RecordPending(
                PrayerRuntimeGates.PR09Id,
                PrayerRuntimeGates.PR09StormState,
                $"Prayer runtime state for `{PrayerRuntimeGates.PR09Id}` " +
                $"({PrayerRuntimeGates.PR09StormState}) is runtime-pending: the live storm attack " +
                "controller is destroyed, replaced, or unreachable before its original storm " +
                "timing, placement and attack inputs could be captured; runtime result is pending.");
            return;
        }

        PR09StormControllerState original = _host.ReadPR09StormController(controller);
        PR09Binding binding = new PR09Binding(owner, controller, original, overrides);
        _pr09Binding = binding;
        ReportPR09PoolReachIfNeeded(binding);
    }

    /// <summary>
    /// Releases a published hit-route override owned by <paramref name="owner"/>. The override is
    /// removed before any restoration so future native work falls back to the original values.
    /// </summary>
    internal PrayerRuntimeReleaseResult ReleaseHitRoute(object owner, string nativePrayerId)
    {
        if (owner == null)
            return PrayerRuntimeReleaseResult.NotHeldResult;
        if (string.Equals(nativePrayerId, PrayerRuntimeGates.PR07Id, StringComparison.Ordinal))
            return ReleasePR07(owner);
        if (string.Equals(nativePrayerId, PrayerRuntimeGates.PR09Id, StringComparison.Ordinal))
            return ReleasePR09(owner);
        return PrayerRuntimeReleaseResult.NotHeldResult;
    }

    /// <summary>
    /// Releases every hit-route override published by <paramref name="owner"/>.
    /// </summary>
    internal void ReleaseHitRoutes(object owner)
    {
        if (owner == null)
            return;
        ReleasePR07(owner);
        ReleasePR09(owner);
    }

    /// <summary>
    /// Begins a transient PR07 multishot native shot. Returns <c>true</c> when the effective
    /// inputs were projected into the controller for the synchronous native shot; the caller must
    /// pair a successful call with <see cref="EndPR07MultishotShot"/>.
    /// </summary>
    internal bool TryBeginPR07MultishotShot()
    {
        PR07Binding binding = _pr07Binding;
        if (binding == null)
            return false;

        if (!_host.IsPR07MultishotControllerAlive(binding.Controller))
        {
            _pr07Binding = null;
            binding.Lost = true;
            binding.ScopeDepth = 0;
            RecordPending(
                PrayerRuntimeGates.PR07Id,
                PrayerRuntimeGates.PR07MultishotState,
                $"Prayer runtime state for `{PrayerRuntimeGates.PR07Id}` " +
                $"({PrayerRuntimeGates.PR07MultishotState}) could not be applied: the live " +
                "multishot attack controller is destroyed, replaced, or unreachable; runtime " +
                "result is pending.");
            return false;
        }

        if (binding.ScopeDepth == 0)
            _host.WritePR07MultishotOverride(binding.Controller, binding.Overrides);
        binding.ScopeDepth++;
        _pr07Scopes.Push(binding);
        return true;
    }

    /// <summary>
    /// Ends the transient PR07 multishot native shot and restores the captured controller inputs
    /// before any other consumer can observe the projected values.
    /// </summary>
    internal void EndPR07MultishotShot()
    {
        if (_pr07Scopes.Count == 0)
            return;

        PR07Binding binding = _pr07Scopes.Pop();
        if (binding.ScopeDepth > 0)
            binding.ScopeDepth--;
        if (binding.ScopeDepth > 0 || binding.Lost)
        {
            if (binding.ScopeDepth == 0 && binding.Lost)
                RemoveDeferred(_pr07DeferredRestorations, binding);
            return;
        }

        RemoveDeferred(_pr07DeferredRestorations, binding);

        if (!_host.IsPR07MultishotControllerAlive(binding.Controller))
        {
            binding.Lost = true;
            if (ReferenceEquals(_pr07Binding, binding))
                _pr07Binding = null;
            RecordPending(
                PrayerRuntimeGates.PR07Id,
                PrayerRuntimeGates.PR07MultishotState,
                $"Prayer runtime state for `{PrayerRuntimeGates.PR07Id}` " +
                $"({PrayerRuntimeGates.PR07MultishotState}) could not be restored after the " +
                "native shot: the live multishot attack controller is destroyed, replaced, or " +
                "unreachable; runtime result is pending.");
            return;
        }

        _host.RestorePR07MultishotController(binding.Controller, binding.Original);
    }

    /// <summary>
    /// Begins a transient PR09 storm native frame. Returns <c>false</c> when no override is
    /// published, so the running storm stops reading through the override. On success the caller
    /// must pair the call with <see cref="EndPR09StormFrame"/>.
    /// </summary>
    internal bool TryBeginPR09StormFrame(out PR09StormOverride effective)
    {
        effective = null;
        PR09Binding binding = _pr09Binding;
        if (binding == null)
            return false;

        if (!_host.IsPR09StormControllerAlive(binding.Controller))
        {
            _pr09Binding = null;
            binding.Lost = true;
            binding.ScopeDepth = 0;
            RecordPending(
                PrayerRuntimeGates.PR09Id,
                PrayerRuntimeGates.PR09StormState,
                $"Prayer runtime state for `{PrayerRuntimeGates.PR09Id}` " +
                $"({PrayerRuntimeGates.PR09StormState}) could not be applied: the live storm " +
                "attack controller is destroyed, replaced, or unreachable; runtime result is " +
                "pending.");
            return false;
        }

        if (binding.ScopeDepth == 0)
            _host.WritePR09StormOverride(binding.Controller, binding.Overrides);
        binding.ScopeDepth++;
        _pr09Scopes.Push(binding);
        effective = binding.Overrides;
        return true;
    }

    /// <summary>
    /// Ends the transient PR09 storm native frame and restores the captured controller inputs
    /// before the coroutine yields to any other consumer.
    /// </summary>
    internal void EndPR09StormFrame()
    {
        if (_pr09Scopes.Count == 0)
            return;

        PR09Binding binding = _pr09Scopes.Pop();
        if (binding.ScopeDepth > 0)
            binding.ScopeDepth--;
        if (binding.ScopeDepth > 0 || binding.Lost)
        {
            if (binding.ScopeDepth == 0 && binding.Lost)
                RemoveDeferred(_pr09DeferredRestorations, binding);
            return;
        }

        RemoveDeferred(_pr09DeferredRestorations, binding);

        if (!_host.IsPR09StormControllerAlive(binding.Controller))
        {
            binding.Lost = true;
            if (ReferenceEquals(_pr09Binding, binding))
                _pr09Binding = null;
            RecordPending(
                PrayerRuntimeGates.PR09Id,
                PrayerRuntimeGates.PR09StormState,
                $"Prayer runtime state for `{PrayerRuntimeGates.PR09Id}` " +
                $"({PrayerRuntimeGates.PR09StormState}) could not be restored after the native " +
                "storm frame: the live storm attack controller is destroyed, replaced, or " +
                "unreachable; runtime result is pending.");
            return;
        }

        _host.RestorePR09StormController(binding.Controller, binding.Original);
    }

    /// <summary>
    /// Validates, captures and publishes the runtime tuning requested by an applied item patch.
    /// Repeating the same owner, live target and value is idempotent. A recreated target resets
    /// stale ownership and captures the new target rather than restoring the old one.
    /// </summary>
    internal PrayerRuntimeApplyResult Acquire(
        object owner,
        object target,
        string configuredItemId,
        PrayerRuntimeTuning tuning)
    {
        if (owner == null)
            throw new ArgumentNullException(nameof(owner));
        if (target == null)
            throw new ArgumentNullException(nameof(target));
        if (tuning == null)
            return PrayerRuntimeApplyResult.None;

        string nativeId = _host.GetNativePrayerId(target);
        if (string.IsNullOrEmpty(nativeId))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on inventory item `{configuredItemId}`: " +
                "runtime tuning is valid only on a native Prayer.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.HasUnrecognizedMembers)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: unsupported runtime tuning " +
                $"section(s) `{tuning.DescribeUnrecognizedMembers()}`; only typed " +
                "Prayer-owned sections are accepted and unknown sections are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr04 != null
            && !string.Equals(nativeId, PrayerRuntimeGates.PR04Id, StringComparison.Ordinal))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: it declares the PR04 " +
                $"{PrayerRuntimeGates.PR04DrainState} tuning owned only by native Prayer " +
                $"`{PrayerRuntimeGates.PR04Id}`; native Prayer ids are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr04 != null && tuning.pr04.HasUnrecognizedMembers)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: unsupported PR04 runtime " +
                $"tuning field(s) `{tuning.pr04.DescribeUnrecognizedMembers()}`; only typed " +
                "PR04-owned fields are accepted and unknown fields are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr201 != null
            && !string.Equals(nativeId, PrayerRuntimeGates.PR201Id, StringComparison.Ordinal))
        {
            string pr201State = tuning.pr201.HasAnyNumericValue
                ? PrayerRuntimeGates.PR201PortalRuntimeState
                : PrayerRuntimeGates.PR201UnequipDisposalState;
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: it declares the PR201 " +
                $"{pr201State} tuning owned only by native Prayer " +
                $"`{PrayerRuntimeGates.PR201Id}`; native Prayer ids are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr201 != null && tuning.pr201.HasUnrecognizedMembers)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: unsupported PR201 runtime " +
                $"tuning field(s) `{tuning.pr201.DescribeUnrecognizedMembers()}`; only typed " +
                "PR201-owned fields are accepted and unknown fields are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr202 != null
            && !string.Equals(nativeId, PrayerRuntimeGates.PR202Id, StringComparison.Ordinal))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: it declares the PR202 " +
                $"{PrayerRuntimeGates.PR202GrabSuppressionState} tuning owned only by native Prayer " +
                $"`{PrayerRuntimeGates.PR202Id}`; native Prayer ids are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr202 != null && tuning.pr202.HasUnrecognizedMembers)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: unsupported PR202 runtime " +
                $"tuning field(s) `{tuning.pr202.DescribeUnrecognizedMembers()}`; only typed " +
                "PR202-owned fields are accepted and unknown fields are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr203 != null
            && !string.Equals(nativeId, PrayerRuntimeGates.PR203Id, StringComparison.Ordinal))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: it declares the PR203 " +
                $"{PrayerRuntimeGates.PR203TrapLoopState} tuning owned only by native Prayer " +
                $"`{PrayerRuntimeGates.PR203Id}`; native Prayer ids are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr203 != null && tuning.pr203.HasUnrecognizedMembers)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: unsupported PR203 runtime " +
                $"tuning field(s) `{tuning.pr203.DescribeUnrecognizedMembers()}`; only typed " +
                "PR203-owned fields are accepted and unknown fields are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr12 != null
            && !string.Equals(nativeId, PrayerRuntimeGates.PR12Id, StringComparison.Ordinal))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: it declares the PR12 " +
                $"{PrayerRuntimeGates.PR12DelayDecayState} tuning owned only by native Prayer " +
                $"`{PrayerRuntimeGates.PR12Id}`; native Prayer ids are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr12 != null && tuning.pr12.HasUnrecognizedMembers)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: unsupported PR12 runtime " +
                $"tuning field(s) `{tuning.pr12.DescribeUnrecognizedMembers()}`; only typed " +
                "PR12-owned fields are accepted and unknown fields are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr08 != null
            && !string.Equals(nativeId, PrayerRuntimeGates.PR08Id, StringComparison.Ordinal))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: it declares the PR08 " +
                $"{PrayerRuntimeGates.PR08ShieldSystemState} tuning owned only by native Prayer " +
                $"`{PrayerRuntimeGates.PR08Id}`; native Prayer ids are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr08 != null && tuning.pr08.HasUnrecognizedMembers)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: unsupported PR08 runtime " +
                $"tuning field(s) `{tuning.pr08.DescribeUnrecognizedMembers()}`; only typed " +
                "PR08-owned fields are accepted and unknown fields are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr15 != null
            && !string.Equals(nativeId, PrayerRuntimeGates.PR15Id, StringComparison.Ordinal))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: it declares the PR15 " +
                $"{PrayerRuntimeGates.PR15ToxicCloudState} tuning owned only by native Prayer " +
                $"`{PrayerRuntimeGates.PR15Id}`; native Prayer ids are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr15 != null && tuning.pr15.HasUnrecognizedMembers)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: unsupported PR15 runtime " +
                $"tuning field(s) `{tuning.pr15.DescribeUnrecognizedMembers()}`; only typed " +
                "PR15-owned fields are accepted and unknown fields are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr15?.spawnOffset != null && tuning.pr15.spawnOffset.HasUnrecognizedMembers)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: unsupported PR15 spawn-offset " +
                $"field(s) `{tuning.pr15.spawnOffset.DescribeUnrecognizedMembers()}`; only typed " +
                "PR15-owned offset fields are accepted and unknown fields are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr09 != null
            && !string.Equals(nativeId, PrayerRuntimeGates.PR09Id, StringComparison.Ordinal))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: it declares the PR09 " +
                $"{PrayerRuntimeGates.PR09GeneratedAreaState} tuning owned only by native Prayer " +
                $"`{PrayerRuntimeGates.PR09Id}`; native Prayer ids are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr09 != null && tuning.pr09.HasUnrecognizedMembers)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: unsupported PR09 runtime " +
                $"tuning field(s) `{tuning.pr09.DescribeUnrecognizedMembers()}`; only typed " +
                "PR09-owned fields are accepted and unknown fields are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr09 != null && tuning.pr09.HasAnyValue)
        {
            return AcquirePR09GeneratedArea(owner, target, nativeId, tuning.pr09);
        }

        if (tuning.pr03 != null
            && !string.Equals(nativeId, PrayerRuntimeGates.PR03Id, StringComparison.Ordinal))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: it declares the PR03 " +
                $"{PrayerRuntimeGates.PR03BeamAreaState} tuning owned only by native Prayer " +
                $"`{PrayerRuntimeGates.PR03Id}`; native Prayer ids are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr03 != null && tuning.pr03.HasUnrecognizedMembers)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: unsupported PR03 runtime " +
                $"tuning field(s) `{tuning.pr03.DescribeUnrecognizedMembers()}`; only typed " +
                "PR03-owned fields are accepted and unknown fields are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr03 != null && tuning.pr03.HasAnyValue)
        {
            return AcquirePR03BeamArea(owner, target, nativeId, tuning.pr03);
        }

        if (tuning.pr12 != null && tuning.pr12.HasAnyValue)
        {
            return AcquirePR12DelayDecay(owner, target, nativeId, tuning.pr12);
        }

        if (tuning.pr07 != null
            && !string.Equals(nativeId, PrayerRuntimeGates.PR07Id, StringComparison.Ordinal))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: it declares the PR07 " +
                $"{PrayerRuntimeGates.PR07MultishotState} tuning owned only by native Prayer " +
                $"`{PrayerRuntimeGates.PR07Id}`; native Prayer ids are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr07 != null && tuning.pr07.HasUnrecognizedMembers)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: unsupported PR07 runtime " +
                $"tuning field(s) `{tuning.pr07.DescribeUnrecognizedMembers()}`; only typed " +
                "PR07-owned fields are accepted and unknown fields are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr07 != null && tuning.pr07.HasAnyValue)
        {
            return AcquirePR07MultishotTuning(owner, target, nativeId, tuning.pr07);
        }

        if (tuning.pr14 != null
            && !string.Equals(nativeId, PrayerRuntimeGates.PR14Id, StringComparison.Ordinal))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: it declares the PR14 " +
                $"{PrayerRuntimeGates.PR14ProjectileState} tuning owned only by native Prayer " +
                $"`{PrayerRuntimeGates.PR14Id}`; native Prayer ids are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr14 != null && tuning.pr14.HasUnrecognizedMembers)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: unsupported PR14 runtime " +
                $"tuning field(s) `{tuning.pr14.DescribeUnrecognizedMembers()}`; only typed " +
                "PR14-owned fields are accepted and unknown fields are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr14?.acceleration != null && tuning.pr14.acceleration.HasUnrecognizedMembers)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: unsupported PR14 acceleration " +
                $"field(s) `{tuning.pr14.acceleration.DescribeUnrecognizedMembers()}`; only typed " +
                "PR14-owned acceleration fields are accepted and unknown fields are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr14 != null && tuning.pr14.HasAnyValue)
        {
            return AcquirePR14Projectile(owner, target, nativeId, tuning.pr14);
        }

        if (tuning.pr08 != null && tuning.pr08.HasAnyValue)
        {
            return AcquirePR08ShieldSystem(owner, target, nativeId, tuning.pr08);
        }

        if (tuning.pr203 != null && tuning.pr203.HasAnyValue)
        {
            return AcquirePR203TrapLoop(owner, target, nativeId, tuning.pr203);
        }

        if (tuning.pr101 != null
            && !string.Equals(nativeId, PrayerRuntimeGates.PR101Id, StringComparison.Ordinal))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: it declares the PR101 " +
                $"{PrayerRuntimeGates.PR101GuardianState} tuning owned only by native Prayer " +
                $"`{PrayerRuntimeGates.PR101Id}`; native Prayer ids are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr101 != null && tuning.pr101.HasUnrecognizedMembers)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: unsupported PR101 runtime " +
                $"tuning field(s) `{tuning.pr101.DescribeUnrecognizedMembers()}`; only typed " +
                "PR101-owned fields are accepted and unknown fields are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr101 != null && tuning.pr101.HasAnyValue)
        {
            return AcquirePR101Guardian(owner, target, nativeId, tuning.pr101);
        }

        if (tuning.pr05 != null
            && !string.Equals(nativeId, PrayerRuntimeGates.PR05Id, StringComparison.Ordinal))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: it declares the PR05 " +
                $"{PrayerRuntimeGates.PR05CherubSystemState} tuning owned only by native Prayer " +
                $"`{PrayerRuntimeGates.PR05Id}`; native Prayer ids are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr05 != null && tuning.pr05.HasUnrecognizedMembers)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: unsupported PR05 runtime " +
                $"tuning field(s) `{tuning.pr05.DescribeUnrecognizedMembers()}`; only typed " +
                "PR05-owned fields are accepted and unknown fields are never remapped.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (tuning.pr05 != null && tuning.pr05.HasAnyValue)
        {
            return AcquirePR05CherubSystem(owner, target, nativeId, tuning.pr05);
        }

        if (tuning.pr201 != null && tuning.pr201.HasAnyNumericValue)
        {
            return AcquirePR201PortalRuntime(owner, target, nativeId, tuning.pr201);
        }

        if (tuning.pr15 != null && tuning.pr15.HasAnyValue)
        {
            return AcquirePR15ToxicCloud(owner, target, nativeId, tuning.pr15);
        }

        if (tuning.pr201 != null && tuning.pr201.unequipPortalDisposalEnabled.HasValue)
        {
            return AcquireBooleanGate(
                owner,
                target,
                nativeId,
                GateKind.PR201UnequipPortalDisposal,
                tuning.pr201.unequipPortalDisposalEnabled.Value);
        }

        if (tuning.pr202 != null && tuning.pr202.grabSuppressionEnabled.HasValue)
        {
            return AcquireBooleanGate(
                owner,
                target,
                nativeId,
                GateKind.PR202GrabSuppression,
                tuning.pr202.grabSuppressionEnabled.Value);
        }

        if (tuning.pr04 == null
            || !tuning.pr04.equippedSwordLifeDrainCoefficient.HasValue)
        {
            return PrayerRuntimeApplyResult.None;
        }

        float coefficient = tuning.pr04.equippedSwordLifeDrainCoefficient.Value;
        if (!PrayerRuntimeGates.IsValidPR04EquippedSwordDrain(coefficient))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                $"{PrayerRuntimeGates.PR04DrainState} " +
                $"`{PrayerRuntimeGates.FormatCoefficient(coefficient)}` " +
                "must be a finite, non-negative number.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (_bindings.TryGetValue(nativeId, out Binding existing))
        {
            if (!ReferenceEquals(existing.Owner, owner))
            {
                Reject(
                    $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                    $"{PrayerRuntimeGates.PR04DrainState} is already owned by another active patch; " +
                    "the existing override stays published.");
                return PrayerRuntimeApplyResult.RejectedResult;
            }

            if (ReferenceEquals(existing.ItemTarget, target))
            {
                if (!_host.IsTargetAlive(target))
                {
                    ForgetForRecreatedTarget(existing);
                    string lostDiagnostic =
                        $"Prayer runtime state for `{nativeId}` ({PrayerRuntimeGates.PR04DrainState}) " +
                        "could not be kept active: the patched Prayer target is destroyed or " +
                        "replaced; runtime result is pending.";
                    RecordPending(nativeId, lostDiagnostic);
                    return PrayerRuntimeApplyResult.RuntimePendingResult;
                }

                if (existing.PR04EquippedSwordLifeDrainOverride == coefficient)
                    return PrayerRuntimeApplyResult.AlreadyAppliedResult;

                existing.PR04EquippedSwordLifeDrainOverride = coefficient;
                return PrayerRuntimeApplyResult.PublishedResult;
            }

            ForgetForRecreatedTarget(existing);
        }

        if (!_host.IsTargetAlive(target))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: the Prayer target is " +
                "destroyed or unreachable.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        object controller = _host.ResolveEquippedSwordController();
        if (controller == null || !_host.IsControllerAlive(controller))
        {
            RecordPending(
                nativeId,
                $"Prayer runtime state for `{nativeId}` ({PrayerRuntimeGates.PR04DrainState}) " +
                "is runtime-pending: the live equipped-sword controller is destroyed, replaced, " +
                "or unreachable before its original value could be captured.");
            return PrayerRuntimeApplyResult.RuntimePendingResult;
        }

        float original = _host.ReadEquippedSwordLifeDrain(controller);
        _bindings[nativeId] = new Binding(
            owner,
            nativeId,
            target,
            GateKind.PR04EquippedSwordDrain,
            controller,
            original,
            coefficient,
            null,
            null);
        return PrayerRuntimeApplyResult.PublishedResult;
    }

    private PrayerRuntimeApplyResult AcquirePR03BeamArea(
        object owner,
        object target,
        string nativeId,
        PR03PrayerRuntimeTuning tuning)
    {
        if (!ValidatePR03BeamAreaInput(nativeId, "timeBetweenTicks", tuning.timeBetweenTicks)
            || !ValidatePR03BeamAreaInput(nativeId, "loopSeconds", tuning.loopSeconds)
            || !ValidatePR03BeamAreaInput(nativeId, "groundDetectionRange", tuning.groundDetectionRange))
        {
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        var overrides = new PR03BeamAreaOverride
        {
            TimeBetweenTicks = tuning.timeBetweenTicks,
            LoopSeconds = tuning.loopSeconds,
            Unavoidable = tuning.unavoidable,
            GroundDetectionRange = tuning.groundDetectionRange,
        };

        if (_bindings.TryGetValue(nativeId, out Binding existing))
        {
            if (!ReferenceEquals(existing.Owner, owner) || existing.Gate != GateKind.PR03BeamArea)
            {
                Reject(
                    $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                    $"{PrayerRuntimeGates.PR03BeamAreaState} is already owned by another active patch; " +
                    "the existing override stays published.");
                return PrayerRuntimeApplyResult.RejectedResult;
            }

            if (ReferenceEquals(existing.ItemTarget, target))
            {
                if (!_host.IsTargetAlive(target))
                {
                    ForgetForRecreatedTarget(existing);
                    string lostDiagnostic =
                        $"Prayer runtime state for `{nativeId}` ({PrayerRuntimeGates.PR03BeamAreaState}) " +
                        "could not be kept active: the patched Prayer target is destroyed or " +
                        "replaced; runtime result is pending.";
                    RecordPending(nativeId, PrayerRuntimeGates.PR03BeamAreaState, lostDiagnostic);
                    return PrayerRuntimeApplyResult.RuntimePendingResult;
                }

                if (existing.PR03BeamAreaOverride.SameAs(overrides))
                    return PrayerRuntimeApplyResult.AlreadyAppliedResult;

                // Bound beam areas keep their already written values until the next PR03 beam
                // spawn passes through the native OnObjectReuse point.
                existing.PR03BeamAreaOverride = overrides;
                return PrayerRuntimeApplyResult.PublishedResult;
            }

            ForgetForRecreatedTarget(existing);
        }

        if (!_host.IsTargetAlive(target))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: the Prayer target is " +
                "destroyed or unreachable.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        // No state is captured here: BossSpawnedAreaAttack instances are pooled outside item
        // components by PR03's native spawn path, so each instance is captured on its first
        // native reuse inside an active PR03 beam spawn scope.
        _bindings[nativeId] = new Binding(
            owner,
            nativeId,
            target,
            GateKind.PR03BeamArea,
            null,
            0f,
            null,
            null,
            null,
            null,
            pr03BeamAreaOverride: overrides);
        return PrayerRuntimeApplyResult.PublishedResult;
    }

    private PrayerRuntimeApplyResult AcquirePR12DelayDecay(
        object owner,
        object target,
        string nativeId,
        PR12PrayerRuntimeTuning tuning)
    {
        float coefficient = tuning.delayDecayCoefficient.Value;
        if (!PrayerRuntimeGates.IsValidPR12DelayDecayCoefficient(coefficient))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                $"{PrayerRuntimeGates.PR12DelayDecayState} " +
                $"`{PrayerRuntimeGates.FormatPR12DelayDecayCoefficient(coefficient)}` " +
                "must be a finite, non-negative number.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (_bindings.TryGetValue(nativeId, out Binding existing))
        {
            if (!ReferenceEquals(existing.Owner, owner) || existing.Gate != GateKind.PR12DelayDecay)
            {
                Reject(
                    $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                    $"{PrayerRuntimeGates.PR12DelayDecayState} is already owned by another active patch; " +
                    "the existing override stays published.");
                return PrayerRuntimeApplyResult.RejectedResult;
            }

            if (ReferenceEquals(existing.ItemTarget, target))
            {
                if (!_host.IsTargetAlive(target))
                {
                    ForgetForRecreatedTarget(existing);
                    string lostDiagnostic =
                        $"Prayer runtime state for `{nativeId}` ({PrayerRuntimeGates.PR12DelayDecayState}) " +
                        "could not be kept active: the patched Prayer target is destroyed or " +
                        "replaced; runtime result is pending.";
                    RecordPending(nativeId, PrayerRuntimeGates.PR12DelayDecayState, lostDiagnostic);
                    return PrayerRuntimeApplyResult.RuntimePendingResult;
                }

                if (existing.PR12DelayDecayCoefficientOverride == coefficient)
                    return PrayerRuntimeApplyResult.AlreadyAppliedResult;

                existing.PR12DelayDecayCoefficientOverride = coefficient;
                return PrayerRuntimeApplyResult.PublishedResult;
            }

            ForgetForRecreatedTarget(existing);
        }

        if (!_host.IsTargetAlive(target))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: the Prayer target is " +
                "destroyed or unreachable.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        _bindings[nativeId] = new Binding(
            owner,
            nativeId,
            target,
            GateKind.PR12DelayDecay,
            null,
            0f,
            null,
            null,
            null,
            pr12DelayDecayCoefficientOverride: coefficient);
        return PrayerRuntimeApplyResult.PublishedResult;
    }

    private bool ValidatePR03BeamAreaInput(string nativeId, string fieldName, float? value)
    {
        if (!value.HasValue || PrayerRuntimeGates.IsValidPR03BeamAreaInput(value.Value))
            return true;

        Reject(
            $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
            $"{PrayerRuntimeGates.PR03BeamAreaState} `{fieldName}` value " +
            $"`{PrayerRuntimeGates.FormatPR03BeamAreaInput(value.Value)}` " +
            "must be a finite, non-negative number.");
        return false;
    }

    /// <summary>
    /// Native <c>BossSpawnedAreaAttack.OnObjectReuse</c> hook for a pooled area. Only a reuse
    /// inside a PR03-owned beam spawn scope is eligible; other Prayers and boss attacks sharing
    /// the same pooled area type never enter this path, so no host read, write or diagnostic is
    /// produced for them. Returns whether the PR03 override is currently published for captured
    /// generated beam-area owners.
    /// </summary>
    internal bool SynchronizePR03BeamAreaOnReuse(object generatedOwner)
    {
        if (_pr03BeamAreaSpawnDepth == 0)
            return false;

        return SynchronizePR03BeamArea(generatedOwner, PR03BeamAreaFields.All);
    }

    /// <summary>
    /// Captures or updates one PR03 generated beam area at its native <c>OnObjectReuse</c> read
    /// point. The first observation of a live instance inside the published PR03 binding records
    /// its original inputs before any write; later uses apply changed published values. The beam
    /// route's custom spawn and the vanilla PR03 spawn both reach this point inside the transient
    /// PR03 beam spawn scope.
    /// </summary>
    internal bool SynchronizePR03BeamArea(
        object generatedOwner,
        PR03BeamAreaFields eligibleFields)
    {
        if (generatedOwner == null)
            return false;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR03Id, out Binding binding)
            || binding.Gate != GateKind.PR03BeamArea)
        {
            return false;
        }

        if (!_host.IsPR03BeamAreaAlive(generatedOwner))
        {
            if (_pr03BeamAreaOwners.Remove(generatedOwner, out GeneratedOwnerLedger<PR03BeamAreaState>.Entry lost)
                && ReferenceEquals(lost.Publication, binding))
            {
                RecordPending(
                    PrayerRuntimeGates.PR03Id,
                    PrayerRuntimeGates.PR03BeamAreaState,
                    $"Prayer runtime state for `{PrayerRuntimeGates.PR03Id}` " +
                    $"({PrayerRuntimeGates.PR03BeamAreaState}) could not be kept active: " +
                    "a generated beam-area owner is destroyed, replaced, or unreachable; " +
                    "runtime result is pending.");
            }
            return false;
        }

        if (!_pr03BeamAreaOwners.TryGet(generatedOwner, out GeneratedOwnerLedger<PR03BeamAreaState>.Entry entry))
        {
            PR03BeamAreaState original = _host.ReadPR03BeamAreaState(generatedOwner);
            entry = _pr03BeamAreaOwners.Bind(binding, generatedOwner, original);
        }
        else if (!ReferenceEquals(entry.Publication, binding))
        {
            // A publication always releases its generated-owner entries; keep this guard so a
            // stale capture can never be mistaken for the current publication's original.
            return false;
        }

        PR03BeamAreaOverride overrides = binding.PR03BeamAreaOverride;
        PR03BeamAreaState desired = ComposePR03BeamAreaState(entry.Original, overrides);
        PR03BeamAreaFields fields =
            DiffPR03BeamAreaState(entry.Applied, desired) & eligibleFields;
        if (fields != PR03BeamAreaFields.None)
        {
            _host.WritePR03BeamAreaState(generatedOwner, desired, fields);
            entry.Applied = MergePR03BeamAreaState(entry.Applied, desired, fields);
            entry.DirtyFields = UpdatePR03DirtyFields(
                entry.DirtyFields,
                entry.Original,
                desired,
                fields);
        }
        return true;
    }

    private PrayerRuntimeApplyResult AcquirePR07MultishotTuning(
        object owner,
        object target,
        string nativeId,
        PR07PrayerRuntimeTuning tuning)
    {
        if (!ValidatePR07MultishotInput(nativeId, "areaWidth", tuning.areaWidth)
            || !ValidatePR07MultishotInput(nativeId, "maxRange", tuning.maxRange)
            || !ValidatePR07MultishotInput(nativeId, "slowTimeDuration", tuning.slowTimeDuration)
            || !ValidatePR07MultishotInput(nativeId, "verticalSpread", tuning.verticalSpread))
        {
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        var tuningOverride = new PR07MultishotOverride
        {
            AreaWidth = tuning.areaWidth,
            MaxRange = tuning.maxRange,
            SlowTimeDuration = tuning.slowTimeDuration,
            CanBeParried = tuning.canBeParried,
            VerticalSpread = tuning.verticalSpread,
            PreserveNativeHit = true,
        };

        if (_bindings.TryGetValue(nativeId, out Binding existing))
        {
            if (!ReferenceEquals(existing.Owner, owner) || existing.Gate != GateKind.PR07MultishotTuning)
            {
                Reject(
                    $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                    $"{PrayerRuntimeGates.PR07MultishotState} is already owned by another active patch; " +
                    "the existing override stays published.");
                return PrayerRuntimeApplyResult.RejectedResult;
            }

            if (ReferenceEquals(existing.ItemTarget, target))
            {
                if (!_host.IsTargetAlive(target))
                {
                    ForgetForRecreatedTarget(existing);
                    string lostDiagnostic =
                        $"Prayer runtime state for `{nativeId}` ({PrayerRuntimeGates.PR07MultishotState}) " +
                        "could not be kept active: the patched Prayer target is destroyed or " +
                        "replaced; runtime result is pending.";
                    RecordPending(nativeId, PrayerRuntimeGates.PR07MultishotState, lostDiagnostic);
                    return PrayerRuntimeApplyResult.RuntimePendingResult;
                }

                if (_pr07Binding != null
                    && _pr07Binding.TuningOwner != null
                    && !ReferenceEquals(_pr07Binding.TuningOwner, owner))
                {
                    Reject(
                        $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                        $"{PrayerRuntimeGates.PR07MultishotState} is already owned by another active patch; " +
                        "the existing override stays published.");
                    return PrayerRuntimeApplyResult.RejectedResult;
                }

                if (existing.PR07MultishotTuningOverride.SameAs(tuningOverride)
                    && _pr07Binding != null
                    && ReferenceEquals(_pr07Binding.TuningOwner, owner)
                    && _host.IsPR07MultishotControllerAlive(_pr07Binding.Controller))
                {
                    return PrayerRuntimeApplyResult.AlreadyAppliedResult;
                }

                existing.PR07MultishotTuningOverride = tuningOverride;
                PR07Binding publication = FindPR07PublicationForTuningUpdate(owner);
                PR07MultishotOverride route = publication?.RouteOverrides;
                PublishPR07MultishotCore(
                    owner,
                    route != null ? publication.RouteOwner : null,
                    ComposePR07Multishot(route, tuningOverride),
                    route);
                return _pr07Binding != null
                    && ReferenceEquals(_pr07Binding.TuningOwner, owner)
                    ? PrayerRuntimeApplyResult.PublishedResult
                    : PrayerRuntimeApplyResult.RuntimePendingResult;
            }

            ForgetForRecreatedTarget(existing);
        }

        if (_pr07Binding != null
            && _pr07Binding.TuningOwner != null
            && !ReferenceEquals(_pr07Binding.TuningOwner, owner))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                $"{PrayerRuntimeGates.PR07MultishotState} is already owned by another active patch; " +
                "the existing override stays published.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (!_host.IsTargetAlive(target))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: the Prayer target is " +
                "destroyed or unreachable.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        _bindings[nativeId] = new Binding(
            owner,
            nativeId,
            target,
            GateKind.PR07MultishotTuning,
            null,
            0f,
            null,
            null,
            null,
            pr07MultishotTuningOverride: tuningOverride);

        PR07Binding retainedPublication = FindPR07PublicationForTuningUpdate(owner);
        PR07MultishotOverride retainedRoute = retainedPublication?.RouteOverrides;
        PublishPR07MultishotCore(
            owner,
            retainedRoute != null ? retainedPublication.RouteOwner : null,
            ComposePR07Multishot(retainedRoute, tuningOverride),
            retainedRoute);
        return _pr07Binding != null
            && ReferenceEquals(_pr07Binding.TuningOwner, owner)
            ? PrayerRuntimeApplyResult.PublishedResult
            : PrayerRuntimeApplyResult.RuntimePendingResult;
    }

    private bool ValidatePR07MultishotInput(string nativeId, string fieldName, float? value)
    {
        if (!value.HasValue || PrayerRuntimeGates.IsValidPR07MultishotInput(value.Value))
            return true;

        Reject(
            $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
            $"{PrayerRuntimeGates.PR07MultishotState} `{fieldName}` value " +
            $"`{PrayerRuntimeGates.FormatPR07MultishotInput(value.Value)}` " +
            "must be a finite, non-negative number.");
        return false;
    }

    private static PR07MultishotOverride ComposePR07Multishot(
        PR07MultishotOverride route,
        PR07MultishotOverride tuning)
    {
        return new PR07MultishotOverride
        {
            SlowTimeDuration = tuning != null && tuning.SlowTimeDuration.HasValue
                ? tuning.SlowTimeDuration
                : route?.SlowTimeDuration,
            ShotSound = route?.ShotSound,
            HitData = route?.HitData,
            AreaWidth = tuning?.AreaWidth,
            MaxRange = tuning?.MaxRange,
            CanBeParried = tuning?.CanBeParried,
            VerticalSpread = tuning?.VerticalSpread,
            PreserveNativeHit = route == null,
        };
    }

    private PR07Binding FindPR07PublicationForTuningUpdate(object owner)
    {
        if (_pr07Binding != null)
        {
            return _pr07Binding.TuningOwner == null
                || ReferenceEquals(_pr07Binding.TuningOwner, owner)
                ? _pr07Binding
                : null;
        }

        foreach (PR07Binding deferred in _pr07DeferredRestorations)
        {
            if (deferred.TuningOwner == null || ReferenceEquals(deferred.TuningOwner, owner))
                return deferred;
        }
        return null;
    }

    private static PR03BeamAreaState MergePR03BeamAreaState(
        PR03BeamAreaState applied,
        PR03BeamAreaState desired,
        PR03BeamAreaFields fields)
    {
        PR03BeamAreaState merged = applied.Copy();
        if ((fields & PR03BeamAreaFields.TimeBetweenTicks) != 0)
            merged.TimeBetweenTicks = desired.TimeBetweenTicks;
        if ((fields & PR03BeamAreaFields.LoopSeconds) != 0)
            merged.LoopSeconds = desired.LoopSeconds;
        if ((fields & PR03BeamAreaFields.Unavoidable) != 0)
            merged.Unavoidable = desired.Unavoidable;
        if ((fields & PR03BeamAreaFields.GroundDetectionRange) != 0)
            merged.GroundDetectionRange = desired.GroundDetectionRange;
        return merged;
    }

    private static PR03BeamAreaState ComposePR03BeamAreaState(
        PR03BeamAreaState original,
        PR03BeamAreaOverride overrides)
    {
        PR03BeamAreaState desired = original.Copy();
        if (overrides.TimeBetweenTicks.HasValue)
            desired.TimeBetweenTicks = overrides.TimeBetweenTicks.Value;
        if (overrides.LoopSeconds.HasValue)
            desired.LoopSeconds = overrides.LoopSeconds.Value;
        if (overrides.Unavoidable.HasValue)
            desired.Unavoidable = overrides.Unavoidable.Value;
        if (overrides.GroundDetectionRange.HasValue)
            desired.GroundDetectionRange = overrides.GroundDetectionRange.Value;
        return desired;
    }

    private static PR03BeamAreaFields DiffPR03BeamAreaState(
        PR03BeamAreaState applied,
        PR03BeamAreaState desired)
    {
        PR03BeamAreaFields fields = PR03BeamAreaFields.None;
        if (applied.TimeBetweenTicks != desired.TimeBetweenTicks)
            fields |= PR03BeamAreaFields.TimeBetweenTicks;
        if (applied.LoopSeconds != desired.LoopSeconds)
            fields |= PR03BeamAreaFields.LoopSeconds;
        if (applied.Unavoidable != desired.Unavoidable)
            fields |= PR03BeamAreaFields.Unavoidable;
        if (applied.GroundDetectionRange != desired.GroundDetectionRange)
            fields |= PR03BeamAreaFields.GroundDetectionRange;
        return fields;
    }

    private static int UpdatePR03DirtyFields(
        int dirtyFields,
        PR03BeamAreaState original,
        PR03BeamAreaState desired,
        PR03BeamAreaFields changed)
    {
        if ((changed & PR03BeamAreaFields.TimeBetweenTicks) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR03BeamAreaFields.TimeBetweenTicks, original.TimeBetweenTicks != desired.TimeBetweenTicks);
        if ((changed & PR03BeamAreaFields.LoopSeconds) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR03BeamAreaFields.LoopSeconds, original.LoopSeconds != desired.LoopSeconds);
        if ((changed & PR03BeamAreaFields.Unavoidable) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR03BeamAreaFields.Unavoidable, original.Unavoidable != desired.Unavoidable);
        if ((changed & PR03BeamAreaFields.GroundDetectionRange) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR03BeamAreaFields.GroundDetectionRange, original.GroundDetectionRange != desired.GroundDetectionRange);
        return dirtyFields;
    }

    private PrayerRuntimeApplyResult AcquirePR14Projectile(
        object owner,
        object target,
        string nativeId,
        PR14PrayerRuntimeTuning tuning)
    {
        if (!ValidatePR14ProjectileInput(nativeId, "projectileSpeed", tuning.projectileSpeed)
            || !ValidatePR14ProjectileInput(nativeId, "timeToLive", tuning.timeToLive)
            || !ValidatePR14ProjectileCount(nativeId, "numberOfHits", tuning.numberOfHits)
            || !ValidatePR14AccelerationAxis(nativeId, "acceleration.x", tuning.acceleration?.x)
            || !ValidatePR14AccelerationAxis(nativeId, "acceleration.y", tuning.acceleration?.y))
        {
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        var overrides = new PR14ProjectileOverride
        {
            ProjectileSpeed = tuning.projectileSpeed,
            MultiHit = tuning.multiHit,
            NumberOfHits = tuning.numberOfHits,
            TimeToLive = tuning.timeToLive,
            Unavoidable = tuning.unavoidable,
            AccelerationX = tuning.acceleration?.x,
            AccelerationY = tuning.acceleration?.y,
        };

        if (_bindings.TryGetValue(nativeId, out Binding existing))
        {
            if (!ReferenceEquals(existing.Owner, owner) || existing.Gate != GateKind.PR14Projectile)
            {
                Reject(
                    $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                    $"{PrayerRuntimeGates.PR14ProjectileState} is already owned by another active patch; " +
                    "the existing override stays published.");
                return PrayerRuntimeApplyResult.RejectedResult;
            }

            if (ReferenceEquals(existing.ItemTarget, target))
            {
                if (!_host.IsTargetAlive(target))
                {
                    ForgetForRecreatedTarget(existing);
                    string lostDiagnostic =
                        $"Prayer runtime state for `{nativeId}` ({PrayerRuntimeGates.PR14ProjectileState}) " +
                        "could not be kept active: the patched Prayer target is destroyed or " +
                        "replaced; runtime result is pending.";
                    RecordPending(nativeId, PrayerRuntimeGates.PR14ProjectileState, lostDiagnostic);
                    return PrayerRuntimeApplyResult.RuntimePendingResult;
                }

                if (existing.PR14ProjectileOverride.SameAs(overrides))
                    return PrayerRuntimeApplyResult.AlreadyAppliedResult;

                // Already-captured projectiles keep their values until their next spawn/use;
                // the next orb spawned inside PR14's scope reads the updated override.
                existing.PR14ProjectileOverride = overrides;
                return PrayerRuntimeApplyResult.PublishedResult;
            }

            ForgetForRecreatedTarget(existing);
        }

        if (!_host.IsTargetAlive(target))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: the Prayer target is " +
                "destroyed or unreachable.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        // No state is captured here: each orb is a pooled generated owner outside the item
        // component, so it is captured on first observation inside PR14's own spawn scope.
        _bindings[nativeId] = new Binding(
            owner,
            nativeId,
            target,
            GateKind.PR14Projectile,
            null,
            0f,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            pr14ProjectileOverride: overrides);
        return PrayerRuntimeApplyResult.PublishedResult;
    }

    private bool ValidatePR14ProjectileInput(string nativeId, string fieldName, float? value)
    {
        if (!value.HasValue || PrayerRuntimeGates.IsValidPR14ProjectileInput(value.Value))
            return true;

        Reject(
            $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
            $"{PrayerRuntimeGates.PR14ProjectileState} `{fieldName}` value " +
            $"`{PrayerRuntimeGates.FormatPR14ProjectileValue(value.Value)}` " +
            "must be a finite, non-negative number.");
        return false;
    }

    private bool ValidatePR14ProjectileCount(string nativeId, string fieldName, int? value)
    {
        if (!value.HasValue || PrayerRuntimeGates.IsValidPR14ProjectileCount(value.Value))
            return true;

        Reject(
            $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
            $"{PrayerRuntimeGates.PR14ProjectileState} `{fieldName}` value " +
            $"`{value.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)}` " +
            "must be a non-negative integer.");
        return false;
    }

    private bool ValidatePR14AccelerationAxis(string nativeId, string fieldName, float? value)
    {
        if (!value.HasValue || PrayerRuntimeGates.IsValidPR14Acceleration(value.Value))
            return true;

        Reject(
            $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
            $"{PrayerRuntimeGates.PR14ProjectileState} `{fieldName}` value " +
            $"`{PrayerRuntimeGates.FormatPR14ProjectileValue(value.Value)}` " +
            "must be a finite number.");
        return false;
    }

    /// <summary>
    /// Native <c>ProjectileWeapon.OnObjectReuse</c> hook for a pooled projectile. Only a reuse
    /// inside a PR14-owned orb spawn scope is eligible. The capture and writes happen before the
    /// native body resets the hit budget, lifetime and hit, so those read the effective inputs.
    /// Speed is excluded here because native <c>Init</c> assigns the velocity afterwards.
    /// </summary>
    internal bool SynchronizePR14ProjectileOnReuse(object generatedOwner)
    {
        if (_pr14ProjectileSpawnDepth == 0)
            return false;

        return SynchronizePR14Projectile(
            generatedOwner,
            PR14ProjectileFields.All & ~PR14ProjectileFields.ProjectileSpeed);
    }

    /// <summary>
    /// Native <c>StraightProjectile.Init(Vector3, float)</c> postfix hook. Captures the native
    /// speed once from the velocity native initialization just assigned, then applies only the
    /// speed input. Other inputs were already applied at <c>OnObjectReuse</c>.
    /// </summary>
    internal bool SynchronizePR14ProjectileSpeedOnInit(object generatedOwner)
    {
        if (_pr14ProjectileSpawnDepth == 0 || generatedOwner == null)
            return false;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR14Id, out Binding binding)
            || binding.Gate != GateKind.PR14Projectile)
        {
            return false;
        }

        if (!_host.IsPR14ProjectileAlive(generatedOwner))
        {
            ReportPR14ProjectileLost(generatedOwner, binding);
            return false;
        }

        if (!_pr14ProjectileOwners.TryGet(generatedOwner, out GeneratedOwnerLedger<PR14ProjectileState>.Entry entry)
            || !ReferenceEquals(entry.Publication, binding))
        {
            return false;
        }

        // Keep the launch direction beside the speed. Native Init can assign zero velocity, and a
        // later restore of the original non-zero speed must still use the direction of the most
        // recent native launch rather than defaulting a zero vector to the right.
        float nativeSpeed = _host.ReadPR14ProjectileSpeed(generatedOwner);
        _host.ReadPR14ProjectileDirection(
            generatedOwner,
            out float directionX,
            out float directionY);
        entry.Original.DirectionX = directionX;
        entry.Original.DirectionY = directionY;
        entry.Applied.DirectionX = directionX;
        entry.Applied.DirectionY = directionY;

        if (!entry.Original.SpeedCaptured)
        {
            entry.Original.ProjectileSpeed = nativeSpeed;
            entry.Original.SpeedCaptured = true;
            entry.Applied.ProjectileSpeed = nativeSpeed;
            entry.Applied.SpeedCaptured = true;
        }
        else
        {
            // Native Init rewrites the live velocity from the weapon's base speed on every use,
            // whether or not the pooled instance has been used before. Re-read that reset value
            // so a published speed override is reapplied on reuse instead of being mistaken for
            // the already-applied effective speed. The captured original stays from first use.
            entry.Applied.ProjectileSpeed = nativeSpeed;
            entry.Applied.SpeedCaptured = true;
            entry.DirtyFields = SetDirtyBit(
                entry.DirtyFields,
                (int)PR14ProjectileFields.ProjectileSpeed,
                entry.Original.ProjectileSpeed != entry.Applied.ProjectileSpeed);
        }

        ApplyPR14ProjectileState(binding, entry, generatedOwner, PR14ProjectileFields.ProjectileSpeed);
        return true;
    }

    /// <summary>
    /// Captures or updates one PR14 generated projectile. The first observation of a live instance
    /// inside the published PR14 binding records its original inputs before any write; later
    /// spawns/uses apply changed published values. Only fields selected by
    /// <paramref name="eligibleFields"/> are written.
    /// </summary>
    internal bool SynchronizePR14Projectile(
        object generatedOwner,
        PR14ProjectileFields eligibleFields)
    {
        if (generatedOwner == null || _pr14ProjectileSpawnDepth == 0)
            return false;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR14Id, out Binding binding)
            || binding.Gate != GateKind.PR14Projectile)
        {
            return false;
        }

        if (!_host.IsPR14ProjectileAlive(generatedOwner))
        {
            ReportPR14ProjectileLost(generatedOwner, binding);
            return false;
        }

        if (!_pr14ProjectileOwners.TryGet(generatedOwner, out GeneratedOwnerLedger<PR14ProjectileState>.Entry entry))
        {
            PR14ProjectileState original = _host.ReadPR14ProjectileState(generatedOwner);
            entry = _pr14ProjectileOwners.Bind(binding, generatedOwner, original);
        }
        else if (!ReferenceEquals(entry.Publication, binding))
        {
            // A publication always releases its generated-owner entries; keep this guard so a
            // stale capture can never be mistaken for the current publication's original.
            return false;
        }

        ApplyPR14ProjectileState(binding, entry, generatedOwner, eligibleFields);
        return true;
    }

    private void ReportPR14ProjectileLost(object generatedOwner, Binding binding)
    {
        if (_pr14ProjectileOwners.Remove(generatedOwner, out GeneratedOwnerLedger<PR14ProjectileState>.Entry lost)
            && ReferenceEquals(lost.Publication, binding))
        {
            RecordPending(
                PrayerRuntimeGates.PR14Id,
                PrayerRuntimeGates.PR14ProjectileState,
                $"Prayer runtime state for `{PrayerRuntimeGates.PR14Id}` " +
                $"({PrayerRuntimeGates.PR14ProjectileState}) could not be kept active: " +
                "a generated projectile owner is destroyed, replaced, or unreachable; " +
                "runtime result is pending.");
        }
    }

    private void ApplyPR14ProjectileState(
        Binding binding,
        GeneratedOwnerLedger<PR14ProjectileState>.Entry entry,
        object generatedOwner,
        PR14ProjectileFields eligibleFields)
    {
        PR14ProjectileOverride overrides = binding.PR14ProjectileOverride;
        PR14ProjectileState desired = ComposePR14ProjectileState(entry.Original, overrides);
        PR14ProjectileFields fields =
            DiffPR14ProjectileState(entry.Applied, desired) & eligibleFields;
        if (fields != PR14ProjectileFields.None)
        {
            _host.WritePR14ProjectileState(generatedOwner, desired, fields);
            entry.Applied = MergePR14ProjectileState(entry.Applied, desired, fields);
            entry.DirtyFields = UpdatePR14DirtyFields(
                entry.DirtyFields,
                entry.Original,
                desired,
                fields);
        }
    }

    /// <summary>
    /// Whether a PR14-owned projectile's repeated-contact hit must be suppressed because this
    /// binding changed its hit multiplicity from enabled to disabled. Unrelated projectiles and
    /// projectiles without that effective change are never affected.
    /// </summary>
    internal bool ShouldSuppressPR14Stay(object generatedOwner, bool currentMultiHit)
    {
        if (currentMultiHit || generatedOwner == null)
            return false;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR14Id, out Binding binding)
            || binding.Gate != GateKind.PR14Projectile)
        {
            return false;
        }
        if (!_pr14ProjectileOwners.TryGet(generatedOwner, out GeneratedOwnerLedger<PR14ProjectileState>.Entry entry)
            || !ReferenceEquals(entry.Publication, binding))
        {
            return false;
        }

        return (entry.DirtyFields & (int)PR14ProjectileFields.MultiHit) != 0
            && !entry.Applied.MultiHit;
    }

    private static PR14ProjectileState MergePR14ProjectileState(
        PR14ProjectileState applied,
        PR14ProjectileState desired,
        PR14ProjectileFields fields)
    {
        PR14ProjectileState merged = applied.Copy();
        if ((fields & PR14ProjectileFields.ProjectileSpeed) != 0)
            merged.ProjectileSpeed = desired.ProjectileSpeed;
        if ((fields & PR14ProjectileFields.MultiHit) != 0)
            merged.MultiHit = desired.MultiHit;
        if ((fields & PR14ProjectileFields.HitCount) != 0)
            merged.HitCount = desired.HitCount;
        if ((fields & PR14ProjectileFields.Lifetime) != 0)
            merged.Lifetime = desired.Lifetime;
        if ((fields & PR14ProjectileFields.Unavoidable) != 0)
            merged.Unavoidable = desired.Unavoidable;
        if ((fields & PR14ProjectileFields.AccelerationX) != 0)
            merged.AccelerationX = desired.AccelerationX;
        if ((fields & PR14ProjectileFields.AccelerationY) != 0)
            merged.AccelerationY = desired.AccelerationY;
        merged.SpeedCaptured = applied.SpeedCaptured || desired.SpeedCaptured;
        return merged;
    }

    private static PR14ProjectileState ComposePR14ProjectileState(
        PR14ProjectileState original,
        PR14ProjectileOverride overrides)
    {
        PR14ProjectileState desired = original.Copy();
        if (overrides.ProjectileSpeed.HasValue)
            desired.ProjectileSpeed = overrides.ProjectileSpeed.Value;
        if (overrides.MultiHit.HasValue)
            desired.MultiHit = overrides.MultiHit.Value;
        if (overrides.NumberOfHits.HasValue)
            desired.HitCount = overrides.NumberOfHits.Value;
        if (overrides.TimeToLive.HasValue)
            desired.Lifetime = overrides.TimeToLive.Value;
        if (overrides.Unavoidable.HasValue)
            desired.Unavoidable = overrides.Unavoidable.Value;
        if (overrides.AccelerationX.HasValue)
            desired.AccelerationX = overrides.AccelerationX.Value;
        if (overrides.AccelerationY.HasValue)
            desired.AccelerationY = overrides.AccelerationY.Value;
        return desired;
    }

    private static PR14ProjectileFields DiffPR14ProjectileState(
        PR14ProjectileState applied,
        PR14ProjectileState desired)
    {
        PR14ProjectileFields fields = PR14ProjectileFields.None;
        if (applied.ProjectileSpeed != desired.ProjectileSpeed)
            fields |= PR14ProjectileFields.ProjectileSpeed;
        if (applied.MultiHit != desired.MultiHit)
            fields |= PR14ProjectileFields.MultiHit;
        if (applied.HitCount != desired.HitCount)
            fields |= PR14ProjectileFields.HitCount;
        if (applied.Lifetime != desired.Lifetime)
            fields |= PR14ProjectileFields.Lifetime;
        if (applied.Unavoidable != desired.Unavoidable)
            fields |= PR14ProjectileFields.Unavoidable;
        if (applied.AccelerationX != desired.AccelerationX)
            fields |= PR14ProjectileFields.AccelerationX;
        if (applied.AccelerationY != desired.AccelerationY)
            fields |= PR14ProjectileFields.AccelerationY;
        return fields;
    }

    private static int UpdatePR14DirtyFields(
        int dirtyFields,
        PR14ProjectileState original,
        PR14ProjectileState desired,
        PR14ProjectileFields changed)
    {
        if ((changed & PR14ProjectileFields.ProjectileSpeed) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR14ProjectileFields.ProjectileSpeed, original.ProjectileSpeed != desired.ProjectileSpeed);
        if ((changed & PR14ProjectileFields.MultiHit) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR14ProjectileFields.MultiHit, original.MultiHit != desired.MultiHit);
        if ((changed & PR14ProjectileFields.HitCount) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR14ProjectileFields.HitCount, original.HitCount != desired.HitCount);
        if ((changed & PR14ProjectileFields.Lifetime) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR14ProjectileFields.Lifetime, original.Lifetime != desired.Lifetime);
        if ((changed & PR14ProjectileFields.Unavoidable) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR14ProjectileFields.Unavoidable, original.Unavoidable != desired.Unavoidable);
        if ((changed & PR14ProjectileFields.AccelerationX) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR14ProjectileFields.AccelerationX, original.AccelerationX != desired.AccelerationX);
        if ((changed & PR14ProjectileFields.AccelerationY) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR14ProjectileFields.AccelerationY, original.AccelerationY != desired.AccelerationY);
        return dirtyFields;
    }

    private PrayerRuntimeApplyResult AcquirePR09GeneratedArea(
        object owner,
        object target,
        string nativeId,
        PR09PrayerRuntimeTuning tuning)
    {
        if (!ValidatePR09GeneratedAreaInput(nativeId, "damage", tuning.damage)
            || !ValidatePR09GeneratedAreaInput(nativeId, "timeBetweenTicks", tuning.timeBetweenTicks)
            || !ValidatePR09GeneratedAreaInput(nativeId, "loopSeconds", tuning.loopSeconds))
        {
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        var overrides = new PR09GeneratedAreaOverride
        {
            Damage = tuning.damage,
            TimeBetweenTicks = tuning.timeBetweenTicks,
            LoopSeconds = tuning.loopSeconds,
            Unavoidable = tuning.unavoidable,
        };

        if (_bindings.TryGetValue(nativeId, out Binding existing))
        {
            if (!ReferenceEquals(existing.Owner, owner) || existing.Gate != GateKind.PR09GeneratedArea)
            {
                Reject(
                    $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                    $"{PrayerRuntimeGates.PR09GeneratedAreaState} is already owned by another active patch; " +
                    "the existing override stays published.");
                return PrayerRuntimeApplyResult.RejectedResult;
            }

            if (ReferenceEquals(existing.ItemTarget, target))
            {
                if (!_host.IsTargetAlive(target))
                {
                    ForgetForRecreatedTarget(existing);
                    string lostDiagnostic =
                        $"Prayer runtime state for `{nativeId}` ({PrayerRuntimeGates.PR09GeneratedAreaState}) " +
                        "could not be kept active: the patched Prayer target is destroyed or " +
                        "replaced; runtime result is pending.";
                    RecordPending(nativeId, PrayerRuntimeGates.PR09GeneratedAreaState, lostDiagnostic);
                    return PrayerRuntimeApplyResult.RuntimePendingResult;
                }

                if (existing.PR09GeneratedAreaOverride.SameAs(overrides))
                    return PrayerRuntimeApplyResult.AlreadyAppliedResult;

                // Bound generated storm areas keep their already written values until the next
                // PR09 storm spawn passes through the native generated-area reuse point.
                existing.PR09GeneratedAreaOverride = overrides;
                return PrayerRuntimeApplyResult.PublishedResult;
            }

            ForgetForRecreatedTarget(existing);
        }

        if (!_host.IsTargetAlive(target))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: the Prayer target is " +
                "destroyed or unreachable.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        // No state is captured here: generated storm areas live in the shared pool owned by the
        // storm controller, so each instance is captured on its first reuse inside a PR09-owned
        // generated-area spawn scope.
        _bindings[nativeId] = new Binding(
            owner,
            nativeId,
            target,
            GateKind.PR09GeneratedArea,
            null,
            0f,
            null,
            null,
            null,
            pr09GeneratedAreaOverride: overrides);
        return PrayerRuntimeApplyResult.PublishedResult;
    }

    private bool ValidatePR09GeneratedAreaInput(string nativeId, string fieldName, float? value)
    {
        if (!value.HasValue || PrayerRuntimeGates.IsValidPR09GeneratedAreaInput(value.Value))
            return true;

        Reject(
            $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
            $"{PrayerRuntimeGates.PR09GeneratedAreaState} `{fieldName}` value " +
            $"`{PrayerRuntimeGates.FormatPR09GeneratedAreaInput(value.Value)}` " +
            "must be a finite, non-negative number.");
        return false;
    }

    /// <summary>
    /// Native generated-area reuse hook for PR09 storms. Only a reuse inside a PR09-owned
    /// generated-area spawn scope is eligible; PR03 beam areas and boss attacks sharing the same
    /// pooled area type never enter this path, so no host read, write or diagnostic is produced
    /// for them. Returns whether the PR09 override is currently published for captured generated
    /// storm-area owners.
    /// </summary>
    internal bool SynchronizePR09GeneratedAreaOnReuse(object generatedOwner)
    {
        if (_pr09GeneratedAreaSpawnDepth == 0)
            return false;

        return SynchronizePR09GeneratedArea(generatedOwner, PR09GeneratedAreaFields.All);
    }

    /// <summary>
    /// Captures or updates one PR09 generated storm area at its native <c>OnObjectReuse</c> read
    /// point. The first observation of a live instance inside the published PR09 binding records
    /// its original inputs before any write; later uses apply changed published values without
    /// recapturing the original. Both the native PR09 storm spawn and the custom-hit storm spawn
    /// reach this point inside the transient PR09 generated-area spawn scope.
    /// </summary>
    internal bool SynchronizePR09GeneratedArea(
        object generatedOwner,
        PR09GeneratedAreaFields eligibleFields)
    {
        if (generatedOwner == null)
            return false;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR09Id, out Binding binding)
            || binding.Gate != GateKind.PR09GeneratedArea)
        {
            return false;
        }

        if (!_host.IsPR09GeneratedAreaAlive(generatedOwner))
        {
            if (_pr09GeneratedAreaOwners.Remove(generatedOwner, out GeneratedOwnerLedger<PR09GeneratedAreaState>.Entry lost)
                && ReferenceEquals(lost.Publication, binding))
            {
                RecordPending(
                    PrayerRuntimeGates.PR09Id,
                    PrayerRuntimeGates.PR09GeneratedAreaState,
                    $"Prayer runtime state for `{PrayerRuntimeGates.PR09Id}` " +
                    $"({PrayerRuntimeGates.PR09GeneratedAreaState}) could not be kept active: " +
                    "a generated storm-area owner is destroyed, replaced, or unreachable; " +
                    "runtime result is pending.");
            }
            return false;
        }

        if (!_pr09GeneratedAreaOwners.TryGet(generatedOwner, out GeneratedOwnerLedger<PR09GeneratedAreaState>.Entry entry))
        {
            PR09GeneratedAreaState original = _host.ReadPR09GeneratedAreaState(generatedOwner);
            entry = _pr09GeneratedAreaOwners.Bind(binding, generatedOwner, original);
        }
        else if (!ReferenceEquals(entry.Publication, binding))
        {
            return false;
        }

        PR09GeneratedAreaOverride overrides = binding.PR09GeneratedAreaOverride;
        PR09GeneratedAreaState desired = ComposePR09GeneratedAreaState(entry.Original, overrides);
        PR09GeneratedAreaFields fields =
            DiffPR09GeneratedAreaState(entry.Applied, desired) & eligibleFields;
        if (fields != PR09GeneratedAreaFields.None)
        {
            _host.WritePR09GeneratedAreaState(generatedOwner, desired, fields);
            entry.Applied = MergePR09GeneratedAreaState(entry.Applied, desired, fields);
            entry.DirtyFields = UpdatePR09DirtyFields(
                entry.DirtyFields,
                entry.Original,
                desired,
                fields);
        }
        return true;
    }

    /// <summary>
    /// Resolves the fresh-area damage baseline for an actual PR09 custom-hit construction. While
    /// a generated owner remains bound to the published PR09 generated-area override, its
    /// captured native damage is the fallback even when the live owner currently carries the raw
    /// tuning damage. That keeps raw damage masked by explicit <c>hitData</c> from leaking into
    /// the constructed hit when no final damage override applies. Without a live binding entry,
    /// the caller's native fallback is unchanged.
    /// </summary>
    internal float ResolvePR09GeneratedAreaHitFallbackDamage(
        object generatedOwner,
        float nativeFallbackDamage)
    {
        if (generatedOwner != null
            && _pr09GeneratedAreaOwners.TryGet(
                generatedOwner,
                out GeneratedOwnerLedger<PR09GeneratedAreaState>.Entry entry)
            && _bindings.TryGetValue(PrayerRuntimeGates.PR09Id, out Binding binding)
            && binding.Gate == GateKind.PR09GeneratedArea
            && ReferenceEquals(entry.Publication, binding))
        {
            return entry.Original.Damage;
        }
        return nativeFallbackDamage;
    }

    private static PR09GeneratedAreaState MergePR09GeneratedAreaState(
        PR09GeneratedAreaState applied,
        PR09GeneratedAreaState desired,
        PR09GeneratedAreaFields fields)
    {
        PR09GeneratedAreaState merged = applied.Copy();
        if ((fields & PR09GeneratedAreaFields.Damage) != 0)
            merged.Damage = desired.Damage;
        if ((fields & PR09GeneratedAreaFields.TimeBetweenTicks) != 0)
            merged.TimeBetweenTicks = desired.TimeBetweenTicks;
        if ((fields & PR09GeneratedAreaFields.LoopSeconds) != 0)
            merged.LoopSeconds = desired.LoopSeconds;
        if ((fields & PR09GeneratedAreaFields.Unavoidable) != 0)
            merged.Unavoidable = desired.Unavoidable;
        return merged;
    }

    private static PR09GeneratedAreaState ComposePR09GeneratedAreaState(
        PR09GeneratedAreaState original,
        PR09GeneratedAreaOverride overrides)
    {
        PR09GeneratedAreaState desired = original.Copy();
        if (overrides.Damage.HasValue)
            desired.Damage = overrides.Damage.Value;
        if (overrides.TimeBetweenTicks.HasValue)
            desired.TimeBetweenTicks = overrides.TimeBetweenTicks.Value;
        if (overrides.LoopSeconds.HasValue)
            desired.LoopSeconds = overrides.LoopSeconds.Value;
        if (overrides.Unavoidable.HasValue)
            desired.Unavoidable = overrides.Unavoidable.Value;
        return desired;
    }

    private static PR09GeneratedAreaFields DiffPR09GeneratedAreaState(
        PR09GeneratedAreaState applied,
        PR09GeneratedAreaState desired)
    {
        PR09GeneratedAreaFields fields = PR09GeneratedAreaFields.None;
        if (applied.Damage != desired.Damage)
            fields |= PR09GeneratedAreaFields.Damage;
        if (applied.TimeBetweenTicks != desired.TimeBetweenTicks)
            fields |= PR09GeneratedAreaFields.TimeBetweenTicks;
        if (applied.LoopSeconds != desired.LoopSeconds)
            fields |= PR09GeneratedAreaFields.LoopSeconds;
        if (applied.Unavoidable != desired.Unavoidable)
            fields |= PR09GeneratedAreaFields.Unavoidable;
        return fields;
    }

    private static int UpdatePR09DirtyFields(
        int dirtyFields,
        PR09GeneratedAreaState original,
        PR09GeneratedAreaState desired,
        PR09GeneratedAreaFields changed)
    {
        if ((changed & PR09GeneratedAreaFields.Damage) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR09GeneratedAreaFields.Damage, original.Damage != desired.Damage);
        if ((changed & PR09GeneratedAreaFields.TimeBetweenTicks) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR09GeneratedAreaFields.TimeBetweenTicks, original.TimeBetweenTicks != desired.TimeBetweenTicks);
        if ((changed & PR09GeneratedAreaFields.LoopSeconds) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR09GeneratedAreaFields.LoopSeconds, original.LoopSeconds != desired.LoopSeconds);
        if ((changed & PR09GeneratedAreaFields.Unavoidable) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR09GeneratedAreaFields.Unavoidable, original.Unavoidable != desired.Unavoidable);
        return dirtyFields;
    }

    private PrayerRuntimeApplyResult AcquirePR08ShieldSystem(
        object owner,
        object target,
        string nativeId,
        PR08PrayerRuntimeTuning tuning)
    {
        PR08ShieldStrengthTuning strength = tuning.shieldStrength;
        if (strength != null && !strength.IsShapeValid)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                $"{PrayerRuntimeGates.PR08ShieldSystemState} field `shieldStrength` " +
                $"{strength.InvalidShapeReason}.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (!ValidatePR08ShieldSystemInput(nativeId, "radius", tuning.radius)
            || !ValidatePR08ShieldSystemInput(nativeId, "frequency", tuning.frequency)
            || !ValidatePR08ShieldSystemInput(nativeId, "followSpeed", tuning.followSpeed)
            || !ValidatePR08ShieldSystemInput(nativeId, "deployTime", tuning.deployTime)
            || !ValidatePR08ShieldSystemInput(
                nativeId,
                "shieldStrength[0]",
                strength == null ? null : strength.first)
            || !ValidatePR08ShieldSystemInput(
                nativeId,
                "shieldStrength[1]",
                strength == null ? null : strength.second))
        {
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        var overrides = new PR08ShieldSystemOverride
        {
            Radius = tuning.radius,
            Frequency = tuning.frequency,
            FollowSpeed = tuning.followSpeed,
            DeployTime = tuning.deployTime,
            FirstShieldStrength = strength == null ? null : strength.first,
            SecondShieldStrength = strength == null ? null : strength.second,
        };

        if (_bindings.TryGetValue(nativeId, out Binding existing))
        {
            if (!ReferenceEquals(existing.Owner, owner) || existing.Gate != GateKind.PR08ShieldSystem)
            {
                Reject(
                    $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                    $"{PrayerRuntimeGates.PR08ShieldSystemState} is already owned by another active patch; " +
                    "the existing override stays published.");
                return PrayerRuntimeApplyResult.RejectedResult;
            }

            if (ReferenceEquals(existing.ItemTarget, target))
            {
                if (!_host.IsTargetAlive(target))
                {
                    ForgetForRecreatedTarget(existing);
                    string lostDiagnostic =
                        $"Prayer runtime state for `{nativeId}` ({PrayerRuntimeGates.PR08ShieldSystemState}) " +
                        "could not be kept active: the patched Prayer target is destroyed or " +
                        "replaced; runtime result is pending.";
                    RecordPending(nativeId, PrayerRuntimeGates.PR08ShieldSystemState, lostDiagnostic);
                    return PrayerRuntimeApplyResult.RuntimePendingResult;
                }

                if (existing.PR08ShieldSystemOverride.SameAs(overrides))
                    return PrayerRuntimeApplyResult.AlreadyAppliedResult;

                // Bound instances keep their previously applied values until the next native
                // read: OnObjectReuse/LateUpdate for system inputs and Attack for each child's
                // own Strength slot.
                existing.PR08ShieldSystemOverride = overrides;
                return PrayerRuntimeApplyResult.PublishedResult;
            }

            ForgetForRecreatedTarget(existing);
        }

        if (!_host.IsTargetAlive(target))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: the Prayer target is " +
                "destroyed or unreachable.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        // No state is captured here: PenitentShieldSystem instances are created outside item
        // components by the native PR08 path, so each instance is captured on its first native
        // spawn or read while this publication is active.
        _bindings[nativeId] = new Binding(
            owner,
            nativeId,
            target,
            GateKind.PR08ShieldSystem,
            null,
            0f,
            null,
            null,
            null,
            overrides);
        return PrayerRuntimeApplyResult.PublishedResult;
    }

    private bool ValidatePR08ShieldSystemInput(string nativeId, string fieldName, float? value)
    {
        if (!value.HasValue || PrayerRuntimeGates.IsValidPR08ShieldSystemInput(value.Value))
            return true;

        Reject(
            $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
            $"{PrayerRuntimeGates.PR08ShieldSystemState} `{fieldName}` value " +
            $"`{PrayerRuntimeGates.FormatPR08ShieldSystemInput(value.Value)}` " +
            "must be a finite, non-negative number.");
        return false;
    }

    private PrayerRuntimeApplyResult AcquirePR15ToxicCloud(
        object owner,
        object target,
        string nativeId,
        PR15PrayerRuntimeTuning tuning)
    {
        PR15SpawnOffset offset = tuning.spawnOffset;
        if (!ValidatePR15ToxicCloudInput(nativeId, "effectDamage", tuning.effectDamage)
            || !ValidatePR15ToxicCloudInput(nativeId, "instantiationInterval", tuning.instantiationInterval)
            || !ValidatePR15ToxicCloudInput(nativeId, "cloudTickLapse", tuning.cloudTickLapse)
            || !ValidatePR15SpawnOffsetInput(nativeId, "spawnOffset.x", offset?.x)
            || !ValidatePR15SpawnOffsetInput(nativeId, "spawnOffset.y", offset?.y))
        {
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        var overrides = new PR15ToxicCloudOverride
        {
            EffectDamage = tuning.effectDamage,
            InstantiationInterval = tuning.instantiationInterval,
            SpawnOffsetX = offset?.x,
            SpawnOffsetY = offset?.y,
            CloudTickLapse = tuning.cloudTickLapse,
        };

        if (_bindings.TryGetValue(nativeId, out Binding existing))
        {
            if (!ReferenceEquals(existing.Owner, owner) || existing.Gate != GateKind.PR15ToxicCloud)
            {
                Reject(
                    $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                    $"{PrayerRuntimeGates.PR15ToxicCloudState} is already owned by another active patch; " +
                    "the existing override stays published.");
                return PrayerRuntimeApplyResult.RejectedResult;
            }

            if (ReferenceEquals(existing.ItemTarget, target))
            {
                if (!_host.IsTargetAlive(target))
                {
                    ForgetForRecreatedTarget(existing);
                    string lostDiagnostic =
                        $"Prayer runtime state for `{nativeId}` ({PrayerRuntimeGates.PR15ToxicCloudState}) " +
                        "could not be kept active: the patched Prayer target is destroyed or " +
                        "replaced; runtime result is pending.";
                    RecordPending(nativeId, PrayerRuntimeGates.PR15ToxicCloudState, lostDiagnostic);
                    return PrayerRuntimeApplyResult.RuntimePendingResult;
                }

                if (existing.PR15ToxicCloudOverride.SameAs(overrides))
                    return PrayerRuntimeApplyResult.AlreadyAppliedResult;

                // Captured effects and clouds keep their applied values until the next native
                // PR15 read/spawn passes through the PR15 Harmony prefix/postfix.
                existing.PR15ToxicCloudOverride = overrides;
                return PrayerRuntimeApplyResult.PublishedResult;
            }

            ForgetForRecreatedTarget(existing);
        }

        if (!_host.IsTargetAlive(target))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: the Prayer target is " +
                "destroyed or unreachable.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        // No effect or cloud is captured here: PR15 effects are attached to the Prayer item, while
        // clouds are generated by native pool spawns. Each is captured on its first native hook
        // while this publication is active.
        _bindings[nativeId] = new Binding(
            owner,
            nativeId,
            target,
            GateKind.PR15ToxicCloud,
            null,
            0f,
            null,
            null,
            null,
            pr15ToxicCloudOverride: overrides);
        return PrayerRuntimeApplyResult.PublishedResult;
    }

    private bool ValidatePR15ToxicCloudInput(string nativeId, string fieldName, float? value)
    {
        if (!value.HasValue || PrayerRuntimeGates.IsValidPR15ToxicCloudInput(value.Value))
            return true;

        Reject(
            $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
            $"{PrayerRuntimeGates.PR15ToxicCloudState} `{fieldName}` value " +
            $"`{PrayerRuntimeGates.FormatPR15ToxicCloudInput(value.Value)}` " +
            "must be a finite, non-negative number.");
        return false;
    }

    private bool ValidatePR15SpawnOffsetInput(string nativeId, string fieldName, float? value)
    {
        if (!value.HasValue || PrayerRuntimeGates.IsValidPR15SpawnOffset(value.Value))
            return true;

        Reject(
            $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
            $"{PrayerRuntimeGates.PR15ToxicCloudState} `{fieldName}` value " +
            $"`{PrayerRuntimeGates.FormatPR15ToxicCloudInput(value.Value)}` " +
            "must be a finite number; negative offset components are allowed.");
        return false;
    }

    /// <summary>
    /// Native PR08 hook for either a shield-system spawn (<c>OnObjectReuse</c>, which reads all
    /// four system inputs) or a native per-frame read (<c>LateUpdate</c>, which reads only follow
    /// speed). <paramref name="eligibleFields"/> is restricted to system inputs here; child
    /// Strength is never written eagerly at spawn or per-frame. Returns whether the PR08 override
    /// is currently published for captured generated owners. The first observation of a live
    /// instance captures its native original fields and both native-order children before any
    /// write; later observations apply changed published values at the next eligible native read
    /// or spawn. Other Prayers and unpatched runs leave the call path untouched.
    /// </summary>
    internal bool SynchronizePR08ShieldSystem(
        object generatedOwner,
        PR08ShieldSystemFields eligibleFields)
    {
        if (generatedOwner == null)
            return false;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR08Id, out Binding binding)
            || binding.Gate != GateKind.PR08ShieldSystem)
        {
            return false;
        }

        if (!_host.IsPR08ShieldSystemAlive(generatedOwner))
        {
            if (_pr08ShieldSystemOwners.Remove(generatedOwner, out GeneratedOwnerLedger<PR08ShieldSystemState>.Entry lost)
                && ReferenceEquals(lost.Publication, binding))
            {
                RecordPending(
                    PrayerRuntimeGates.PR08Id,
                    PrayerRuntimeGates.PR08ShieldSystemState,
                    $"Prayer runtime state for `{PrayerRuntimeGates.PR08Id}` " +
                    $"({PrayerRuntimeGates.PR08ShieldSystemState}) could not be kept active: " +
                    "a generated shield-system owner is destroyed, replaced, or unreachable; " +
                    "runtime result is pending.");
            }
            return false;
        }

        if (!_pr08ShieldSystemOwners.TryGet(generatedOwner, out GeneratedOwnerLedger<PR08ShieldSystemState>.Entry entry))
        {
            PR08ShieldSystemState original = _host.ReadPR08ShieldSystemState(generatedOwner);
            entry = _pr08ShieldSystemOwners.Bind(binding, generatedOwner, original);
            entry.Applied = original.Copy();
        }
        else if (!ReferenceEquals(entry.Publication, binding))
        {
            // A publication always releases its generated-owner entries; keep this guard so a
            // stale capture can never be mistaken for the current publication's original.
            return false;
        }

        PR08ShieldSystemOverride overrides = binding.PR08ShieldSystemOverride;
        PR08ShieldSystemState desired = ComposePR08ShieldSystemState(entry.Original, overrides);
        PR08ShieldSystemFields fields = DiffPR08ShieldSystemState(entry.Applied, desired)
            & eligibleFields
            & PR08ShieldSystemFields.SystemFields;
        if (fields != PR08ShieldSystemFields.None)
        {
            _host.WritePR08ShieldSystemState(generatedOwner, desired, fields);
            entry.Applied = MergePR08ShieldSystemState(entry.Applied, desired, fields);
            entry.DirtyFields = UpdatePR08DirtyFields(
                entry.DirtyFields,
                entry.Original,
                desired,
                fields);
        }
        return true;
    }

    /// <summary>
    /// Native PR08 hook immediately before <c>PenitentShield.Attack</c> reads that child's
    /// <c>Strength</c>. The hit child is resolved to its unique native child slot by identity;
    /// only that captured live child's own effective Strength is synchronized. Missing or
    /// replaced children are diagnosed once per slot as runtime-pending, are never written, and
    /// are never recreated or rebound. The sibling remains independently injectable and
    /// restorable. With no published PR08 Strength override and no dirty Strength bit this is a
    /// behavior-neutral no-op, including for system-only tuning.
    /// </summary>
    internal bool SynchronizePR08ShieldAttack(object generatedOwner, object shieldChild)
    {
        if (generatedOwner == null || shieldChild == null)
            return false;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR08Id, out Binding binding)
            || binding.Gate != GateKind.PR08ShieldSystem)
        {
            return false;
        }

        if (!_host.IsPR08ShieldSystemAlive(generatedOwner))
        {
            RemoveLostPR08ShieldSystem(generatedOwner, binding);
            return false;
        }

        if (!_pr08ShieldSystemOwners.TryGet(
                generatedOwner,
                out GeneratedOwnerLedger<PR08ShieldSystemState>.Entry entry))
        {
            PR08ShieldSystemState original = _host.ReadPR08ShieldSystemState(generatedOwner);
            entry = _pr08ShieldSystemOwners.Bind(binding, generatedOwner, original);
            entry.Applied = original.Copy();
        }
        else if (!ReferenceEquals(entry.Publication, binding))
        {
            return false;
        }

        PR08ShieldSystemOverride overrides = binding.PR08ShieldSystemOverride;
        bool manageChildren = overrides.FirstShieldStrength.HasValue
            || overrides.SecondShieldStrength.HasValue
            || (entry.DirtyFields & (int)PR08ShieldSystemFields.ShieldStrengths) != 0;
        if (!manageChildren)
            return false;

        DiagnoseLostPR08ShieldChildren(generatedOwner, entry, true);

        if (!_host.TryResolvePR08ShieldChildIndex(
                generatedOwner,
                shieldChild,
                out int childIndex)
            || (childIndex != 0 && childIndex != 1))
        {
            return false;
        }

        PR08ShieldChildState capturedHitChild = childIndex == 0
            ? entry.Original.FirstShield
            : entry.Original.SecondShield;
        if (!_host.IsPR08ShieldChildAlive(
                generatedOwner,
                childIndex,
                capturedHitChild.Owner))
        {
            return false;
        }

        PR08ShieldSystemFields eligible = childIndex == 0
            ? PR08ShieldSystemFields.FirstShieldStrength
            : PR08ShieldSystemFields.SecondShieldStrength;
        PR08ShieldSystemState desired = ComposePR08ShieldSystemState(entry.Original, overrides);
        PR08ShieldSystemFields fields = DiffPR08ShieldSystemState(entry.Applied, desired)
            & eligible;
        if (fields == PR08ShieldSystemFields.None)
            return true;

        _host.WritePR08ShieldSystemState(generatedOwner, desired, fields);
        entry.Applied = MergePR08ShieldSystemState(entry.Applied, desired, fields);
        entry.DirtyFields = UpdatePR08DirtyFields(
            entry.DirtyFields,
            entry.Original,
            desired,
            fields);
        return true;
    }

    private void RemoveLostPR08ShieldSystem(object generatedOwner, object binding)
    {
        if (_pr08ShieldSystemOwners.Remove(
                generatedOwner,
                out GeneratedOwnerLedger<PR08ShieldSystemState>.Entry lost)
            && ReferenceEquals(lost.Publication, binding))
        {
            RecordPending(
                PrayerRuntimeGates.PR08Id,
                PrayerRuntimeGates.PR08ShieldSystemState,
                $"Prayer runtime state for `{PrayerRuntimeGates.PR08Id}` " +
                $"({PrayerRuntimeGates.PR08ShieldSystemState}) could not be kept active: " +
                "a generated shield-system owner is destroyed, replaced, or unreachable; " +
                "runtime result is pending.");
        }
    }

    private bool DiagnoseLostPR08ShieldChildren(
        object generatedOwner,
        GeneratedOwnerLedger<PR08ShieldSystemState>.Entry entry,
        bool report)
    {
        bool lost = false;
        if (!_host.IsPR08ShieldChildAlive(
                generatedOwner,
                0,
                entry.Original.FirstShield.Owner))
        {
            lost = true;
            ReportPR08LostShieldChild(entry.Applied.FirstShield, 0, "first native child", report);
        }
        if (!_host.IsPR08ShieldChildAlive(
                generatedOwner,
                1,
                entry.Original.SecondShield.Owner))
        {
            lost = true;
            ReportPR08LostShieldChild(entry.Applied.SecondShield, 1, "second native child", report);
        }
        return lost;
    }

    private void ReportPR08LostShieldChild(
        PR08ShieldChildState child,
        int childIndex,
        string nativePosition,
        bool report)
    {
        if (child.StrengthLost)
            return;

        child.StrengthLost = true;
        if (!report)
            return;

        RecordPending(
            PrayerRuntimeGates.PR08Id,
            PrayerRuntimeGates.PR08ShieldSystemState,
            PR08LostShieldChildDiagnostic(childIndex, nativePosition));
    }

    private static string PR08LostShieldChildDiagnostic(int childIndex, string nativePosition)
    {
        return
            $"Prayer runtime state for `{PrayerRuntimeGates.PR08Id}` " +
            $"({PrayerRuntimeGates.PR08ShieldSystemState}): generated shield child {childIndex} " +
            $"({nativePosition}) is missing, destroyed, or replaced; its original Strength " +
            "cannot be restored on that child, and no replacement is written or resurrected; " +
            "runtime result is pending.";
    }

    private static PR08ShieldSystemState MergePR08ShieldSystemState(
        PR08ShieldSystemState applied,
        PR08ShieldSystemState desired,
        PR08ShieldSystemFields fields)
    {
        PR08ShieldSystemState merged = applied.Copy();
        if ((fields & PR08ShieldSystemFields.Radius) != 0)
            merged.Radius = desired.Radius;
        if ((fields & PR08ShieldSystemFields.Frequency) != 0)
            merged.Frequency = desired.Frequency;
        if ((fields & PR08ShieldSystemFields.FollowSpeed) != 0)
            merged.FollowSpeed = desired.FollowSpeed;
        if ((fields & PR08ShieldSystemFields.DeployTime) != 0)
            merged.DeployTime = desired.DeployTime;
        if ((fields & PR08ShieldSystemFields.FirstShieldStrength) != 0)
            merged.FirstShield.Strength = desired.FirstShield.Strength;
        if ((fields & PR08ShieldSystemFields.SecondShieldStrength) != 0)
            merged.SecondShield.Strength = desired.SecondShield.Strength;
        return merged;
    }

    private static PR08ShieldSystemState ComposePR08ShieldSystemState(
        PR08ShieldSystemState original,
        PR08ShieldSystemOverride overrides)
    {
        PR08ShieldSystemState desired = original.Copy();
        if (overrides.Radius.HasValue)
            desired.Radius = overrides.Radius.Value;
        if (overrides.Frequency.HasValue)
            desired.Frequency = overrides.Frequency.Value;
        if (overrides.FollowSpeed.HasValue)
            desired.FollowSpeed = overrides.FollowSpeed.Value;
        if (overrides.DeployTime.HasValue)
            desired.DeployTime = overrides.DeployTime.Value;
        if (overrides.FirstShieldStrength.HasValue)
            desired.FirstShield.Strength = overrides.FirstShieldStrength.Value;
        if (overrides.SecondShieldStrength.HasValue)
            desired.SecondShield.Strength = overrides.SecondShieldStrength.Value;
        return desired;
    }

    private static PR08ShieldSystemFields DiffPR08ShieldSystemState(
        PR08ShieldSystemState applied,
        PR08ShieldSystemState desired)
    {
        PR08ShieldSystemFields fields = PR08ShieldSystemFields.None;
        if (applied.Radius != desired.Radius)
            fields |= PR08ShieldSystemFields.Radius;
        if (applied.Frequency != desired.Frequency)
            fields |= PR08ShieldSystemFields.Frequency;
        if (applied.FollowSpeed != desired.FollowSpeed)
            fields |= PR08ShieldSystemFields.FollowSpeed;
        if (applied.DeployTime != desired.DeployTime)
            fields |= PR08ShieldSystemFields.DeployTime;
        if (applied.FirstShield.Strength != desired.FirstShield.Strength)
            fields |= PR08ShieldSystemFields.FirstShieldStrength;
        if (applied.SecondShield.Strength != desired.SecondShield.Strength)
            fields |= PR08ShieldSystemFields.SecondShieldStrength;
        return fields;
    }

    private static int UpdatePR08DirtyFields(
        int dirtyFields,
        PR08ShieldSystemState original,
        PR08ShieldSystemState desired,
        PR08ShieldSystemFields changed)
    {
        if ((changed & PR08ShieldSystemFields.Radius) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR08ShieldSystemFields.Radius, original.Radius != desired.Radius);
        if ((changed & PR08ShieldSystemFields.Frequency) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR08ShieldSystemFields.Frequency, original.Frequency != desired.Frequency);
        if ((changed & PR08ShieldSystemFields.FollowSpeed) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR08ShieldSystemFields.FollowSpeed, original.FollowSpeed != desired.FollowSpeed);
        if ((changed & PR08ShieldSystemFields.DeployTime) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR08ShieldSystemFields.DeployTime, original.DeployTime != desired.DeployTime);
        if ((changed & PR08ShieldSystemFields.FirstShieldStrength) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR08ShieldSystemFields.FirstShieldStrength, original.FirstShield.Strength != desired.FirstShield.Strength);
        if ((changed & PR08ShieldSystemFields.SecondShieldStrength) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR08ShieldSystemFields.SecondShieldStrength, original.SecondShield.Strength != desired.SecondShield.Strength);
        return dirtyFields;
    }

    private static int SetDirtyBit(int dirtyFields, int bit, bool dirty)
    {
        return dirty ? dirtyFields | bit : dirtyFields & ~bit;
    }

    /// <summary>
    /// Native PR15 prefix for <c>ToxicCloudEffect.OnApplyEffect</c> and <c>OnUpdate</c>. It
    /// synchronizes only the effect attached to the exact live Prayer target that owns the
    /// active publication. The native methods continue to perform spawning, damage scaling and
    /// periodic toxic hits with no new rule or global timer control.
    /// </summary>
    internal bool SynchronizePR15ToxicCloudEffect(object effect)
    {
        if (effect == null)
            return false;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR15Id, out Binding binding)
            || binding.Gate != GateKind.PR15ToxicCloud)
        {
            return false;
        }

        if (!_host.IsPR15ToxicCloudEffectOwnedBy(effect, binding.ItemTarget))
            return false;

        if (!_pr15ToxicCloudEffectOwners.TryGet(
                effect,
                out GeneratedOwnerLedger<PR15ToxicCloudEffectState>.Entry entry))
        {
            if (!_host.TryReadPR15ToxicCloudEffectState(effect, out PR15ToxicCloudEffectState original, out string diagnostic))
            {
                ReportPR15StructuralFailure(binding, effectDiagnostic: diagnostic, cloudDiagnostic: null);
                return false;
            }

            entry = _pr15ToxicCloudEffectOwners.Bind(binding, effect, original);
        }
        else if (!ReferenceEquals(entry.Publication, binding))
        {
            return false;
        }

        PR15ToxicCloudOverride overrides = binding.PR15ToxicCloudOverride;
        PR15ToxicCloudEffectState desired = ComposePR15ToxicCloudEffectState(entry.Original, overrides);
        PR15ToxicCloudEffectFields fields =
            DiffPR15ToxicCloudEffectState(entry.Applied, desired) & PR15ToxicCloudEffectFields.All;
        if (fields != PR15ToxicCloudEffectFields.None)
        {
            _host.WritePR15ToxicCloudEffectState(effect, desired, fields);
            entry.Applied = MergePR15ToxicCloudEffectState(entry.Applied, desired, fields);
            entry.DirtyFields = UpdatePR15EffectDirtyFields(
                entry.DirtyFields,
                entry.Original,
                desired,
                fields);
        }
        return true;
    }

    /// <summary>
    /// Native PR15 postfix for the private <c>InstantiateToxicCloud</c> spawn helper. A null cloud
    /// means native spawning returned without creating one; a non-null invalid or destroyed handle
    /// is a structural/lost-owner diagnostic. New cloud identities capture their own original
    /// tick lapse before the first write; pooled reuse keeps the existing ledger entry.
    /// </summary>
    internal bool CapturePR15GeneratedCloud(object effect)
    {
        if (effect == null)
            return false;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR15Id, out Binding binding)
            || binding.Gate != GateKind.PR15ToxicCloud)
        {
            return false;
        }

        if (!_host.IsPR15ToxicCloudEffectOwnedBy(effect, binding.ItemTarget))
            return false;

        if (!_host.TryResolvePR15GeneratedCloud(effect, out object cloud, out string resolveDiagnostic))
        {
            ReportPR15StructuralFailure(binding, effectDiagnostic: resolveDiagnostic, cloudDiagnostic: null);
            return false;
        }

        if (cloud == null)
            return false;

        if (!_host.IsPR15GeneratedCloudAlive(cloud))
        {
            if (_pr15GeneratedCloudOwners.Remove(
                    cloud,
                    out GeneratedOwnerLedger<PR15GeneratedCloudState>.Entry lost)
                && ReferenceEquals(lost.Publication, binding))
            {
                RecordPR15GeneratedCloudLost(binding);
            }
            else
            {
                ReportPR15StructuralFailure(
                    binding,
                    effectDiagnostic: null,
                    cloudDiagnostic: "the native PR15 spawn returned a handle that is not a live PoisonAreaEffect cloud.");
            }
            return false;
        }

        if (!_pr15GeneratedCloudOwners.TryGet(
                cloud,
                out GeneratedOwnerLedger<PR15GeneratedCloudState>.Entry entry))
        {
            if (!_host.TryReadPR15GeneratedCloudState(cloud, out PR15GeneratedCloudState original, out string readDiagnostic))
            {
                ReportPR15StructuralFailure(binding, effectDiagnostic: null, cloudDiagnostic: readDiagnostic);
                return false;
            }

            entry = _pr15GeneratedCloudOwners.Bind(binding, cloud, original);
        }
        else if (!ReferenceEquals(entry.Publication, binding))
        {
            return false;
        }

        return ApplyPR15GeneratedCloudState(binding, cloud, entry);
    }

    /// <summary>
    /// Native PR15 prefix for <c>AreaEffect.Update</c>. It applies a changed generated-cloud tick
    /// lapse only to clouds already spawned and captured by the active PR15 effect. Unknown clouds
    /// and unrelated area effects remain untouched. A destroyed captured cloud is removed and
    /// reported as a lost owner rather than guessed or recreated.
    /// </summary>
    internal bool SynchronizePR15GeneratedCloudRead(object cloud)
    {
        if (cloud == null)
            return false;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR15Id, out Binding binding)
            || binding.Gate != GateKind.PR15ToxicCloud)
        {
            return false;
        }

        if (!_host.IsPR15GeneratedCloudAlive(cloud))
        {
            if (_pr15GeneratedCloudOwners.Remove(
                    cloud,
                    out GeneratedOwnerLedger<PR15GeneratedCloudState>.Entry lost)
                && ReferenceEquals(lost.Publication, binding))
            {
                RecordPR15GeneratedCloudLost(binding);
            }
            return false;
        }

        if (!_pr15GeneratedCloudOwners.TryGet(
                cloud,
                out GeneratedOwnerLedger<PR15GeneratedCloudState>.Entry entry)
            || !ReferenceEquals(entry.Publication, binding))
        {
            return false;
        }

        return ApplyPR15GeneratedCloudState(binding, cloud, entry);
    }

    private bool ApplyPR15GeneratedCloudState(
        Binding binding,
        object cloud,
        GeneratedOwnerLedger<PR15GeneratedCloudState>.Entry entry)
    {
        PR15GeneratedCloudState desired = ComposePR15GeneratedCloudState(entry.Original, binding.PR15ToxicCloudOverride);
        PR15GeneratedCloudFields fields =
            DiffPR15GeneratedCloudState(entry.Applied, desired) & PR15GeneratedCloudFields.All;
        if (fields == PR15GeneratedCloudFields.None)
            return true;

        _host.WritePR15GeneratedCloudState(cloud, desired, fields);
        entry.Applied = MergePR15GeneratedCloudState(entry.Applied, desired, fields);
        entry.DirtyFields = UpdatePR15CloudDirtyFields(
            entry.DirtyFields,
            entry.Original,
            desired,
            fields);
        return true;
    }

    private static PR15ToxicCloudEffectState ComposePR15ToxicCloudEffectState(
        PR15ToxicCloudEffectState original,
        PR15ToxicCloudOverride overrides)
    {
        PR15ToxicCloudEffectState desired = original.Copy();
        if (overrides.EffectDamage.HasValue)
            desired.DamageAmount = overrides.EffectDamage.Value;
        if (overrides.InstantiationInterval.HasValue)
            desired.InstantiationLapse = overrides.InstantiationInterval.Value;
        if (overrides.SpawnOffsetX.HasValue)
            desired.OffsetX = overrides.SpawnOffsetX.Value;
        if (overrides.SpawnOffsetY.HasValue)
            desired.OffsetY = overrides.SpawnOffsetY.Value;
        return desired;
    }

    private static PR15ToxicCloudEffectFields DiffPR15ToxicCloudEffectState(
        PR15ToxicCloudEffectState applied,
        PR15ToxicCloudEffectState desired)
    {
        PR15ToxicCloudEffectFields fields = PR15ToxicCloudEffectFields.None;
        if (applied.DamageAmount != desired.DamageAmount)
            fields |= PR15ToxicCloudEffectFields.EffectDamage;
        if (applied.InstantiationLapse != desired.InstantiationLapse)
            fields |= PR15ToxicCloudEffectFields.InstantiationInterval;
        if (applied.OffsetX != desired.OffsetX)
            fields |= PR15ToxicCloudEffectFields.SpawnOffsetX;
        if (applied.OffsetY != desired.OffsetY)
            fields |= PR15ToxicCloudEffectFields.SpawnOffsetY;
        return fields;
    }

    private static PR15ToxicCloudEffectState MergePR15ToxicCloudEffectState(
        PR15ToxicCloudEffectState applied,
        PR15ToxicCloudEffectState desired,
        PR15ToxicCloudEffectFields fields)
    {
        PR15ToxicCloudEffectState merged = applied.Copy();
        if ((fields & PR15ToxicCloudEffectFields.EffectDamage) != 0)
            merged.DamageAmount = desired.DamageAmount;
        if ((fields & PR15ToxicCloudEffectFields.InstantiationInterval) != 0)
            merged.InstantiationLapse = desired.InstantiationLapse;
        if ((fields & PR15ToxicCloudEffectFields.SpawnOffsetX) != 0)
            merged.OffsetX = desired.OffsetX;
        if ((fields & PR15ToxicCloudEffectFields.SpawnOffsetY) != 0)
            merged.OffsetY = desired.OffsetY;
        return merged;
    }

    private static int UpdatePR15EffectDirtyFields(
        int dirtyFields,
        PR15ToxicCloudEffectState original,
        PR15ToxicCloudEffectState desired,
        PR15ToxicCloudEffectFields changed)
    {
        if ((changed & PR15ToxicCloudEffectFields.EffectDamage) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR15ToxicCloudEffectFields.EffectDamage, original.DamageAmount != desired.DamageAmount);
        if ((changed & PR15ToxicCloudEffectFields.InstantiationInterval) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR15ToxicCloudEffectFields.InstantiationInterval, original.InstantiationLapse != desired.InstantiationLapse);
        if ((changed & PR15ToxicCloudEffectFields.SpawnOffsetX) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR15ToxicCloudEffectFields.SpawnOffsetX, original.OffsetX != desired.OffsetX);
        if ((changed & PR15ToxicCloudEffectFields.SpawnOffsetY) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR15ToxicCloudEffectFields.SpawnOffsetY, original.OffsetY != desired.OffsetY);
        return dirtyFields;
    }

    private static PR15GeneratedCloudState ComposePR15GeneratedCloudState(
        PR15GeneratedCloudState original,
        PR15ToxicCloudOverride overrides)
    {
        PR15GeneratedCloudState desired = original.Copy();
        if (overrides.CloudTickLapse.HasValue)
            desired.EffectLapse = overrides.CloudTickLapse.Value;
        return desired;
    }

    private static PR15GeneratedCloudFields DiffPR15GeneratedCloudState(
        PR15GeneratedCloudState applied,
        PR15GeneratedCloudState desired)
    {
        return applied.EffectLapse != desired.EffectLapse
            ? PR15GeneratedCloudFields.TickLapse
            : PR15GeneratedCloudFields.None;
    }

    private static PR15GeneratedCloudState MergePR15GeneratedCloudState(
        PR15GeneratedCloudState applied,
        PR15GeneratedCloudState desired,
        PR15GeneratedCloudFields fields)
    {
        PR15GeneratedCloudState merged = applied.Copy();
        if ((fields & PR15GeneratedCloudFields.TickLapse) != 0)
            merged.EffectLapse = desired.EffectLapse;
        return merged;
    }

    private static int UpdatePR15CloudDirtyFields(
        int dirtyFields,
        PR15GeneratedCloudState original,
        PR15GeneratedCloudState desired,
        PR15GeneratedCloudFields changed)
    {
        if ((changed & PR15GeneratedCloudFields.TickLapse) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR15GeneratedCloudFields.TickLapse, original.EffectLapse != desired.EffectLapse);
        return dirtyFields;
    }

    private void ReportPR15StructuralFailure(
        Binding binding,
        string effectDiagnostic,
        string cloudDiagnostic)
    {
        string detail = !string.IsNullOrEmpty(effectDiagnostic)
            ? effectDiagnostic
            : cloudDiagnostic;
        if (!binding.PR15ReportedStructuralFailures.Add(detail))
            return;

        string diagnostic =
            $"Prayer runtime state for `{PrayerRuntimeGates.PR15Id}` " +
            $"({PrayerRuntimeGates.PR15ToxicCloudState}) could not be applied: {detail} " +
            "No native owner was guessed or replaced, and runtime result is pending.";
        RecordPending(PrayerRuntimeGates.PR15Id, PrayerRuntimeGates.PR15ToxicCloudState, diagnostic);
    }

    private void RecordPR15GeneratedCloudLost(Binding binding)
    {
        string diagnostic =
            $"Prayer runtime state for `{PrayerRuntimeGates.PR15Id}` " +
            $"({PrayerRuntimeGates.PR15ToxicCloudState}) could not be kept active: a generated " +
            "toxic-cloud owner is destroyed, pooled away, replaced, or unreachable; runtime result is pending.";
        RecordPending(PrayerRuntimeGates.PR15Id, PrayerRuntimeGates.PR15ToxicCloudState, diagnostic);
    }

    private PrayerRuntimeApplyResult AcquirePR05CherubSystem(
        object owner,
        object target,
        string nativeId,
        PR05PrayerRuntimeTuning tuning)
    {
        PR05CherubBaseDamageTuning damages = tuning.cherubBaseDamage;
        if (damages != null && !damages.IsShapeValid)
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                $"{PrayerRuntimeGates.PR05CherubSystemState} field `cherubBaseDamage` " +
                $"{damages.InvalidShapeReason}.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (!ValidatePR05CherubInput(nativeId, "minDistanceAttack", tuning.minDistanceAttack)
            || !ValidatePR05CherubInput(nativeId, "checkEnemyLapse", tuning.checkEnemyLapse)
            || !ValidatePR05CherubInput(
                nativeId,
                "prayerStrengthEfficiency",
                tuning.prayerStrengthEfficiency))
        {
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
        {
            float? slot = damages == null ? null : damages.Slots[i];
            if (!ValidatePR05CherubInput(nativeId, $"cherubBaseDamage[{i}]", slot))
                return PrayerRuntimeApplyResult.RejectedResult;
        }

        var overrides = new PR05CherubSystemOverride
        {
            MinDistanceAttack = tuning.minDistanceAttack,
            CheckEnemyLapse = tuning.checkEnemyLapse,
            PrayerStrengthEfficiency = tuning.prayerStrengthEfficiency,
        };
        for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
            overrides.CherubBaseDamage[i] = damages == null ? null : damages.Slots[i];

        if (_bindings.TryGetValue(nativeId, out Binding existing))
        {
            if (!ReferenceEquals(existing.Owner, owner) || existing.Gate != GateKind.PR05CherubSystem)
            {
                Reject(
                    $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                    $"{PrayerRuntimeGates.PR05CherubSystemState} is already owned by another active patch; " +
                    "the existing override stays published.");
                return PrayerRuntimeApplyResult.RejectedResult;
            }

            if (ReferenceEquals(existing.ItemTarget, target))
            {
                if (!_host.IsTargetAlive(target))
                {
                    ForgetForRecreatedTarget(existing);
                    string lostDiagnostic =
                        $"Prayer runtime state for `{nativeId}` ({PrayerRuntimeGates.PR05CherubSystemState}) " +
                        "could not be kept active: the patched Prayer target is destroyed or " +
                        "replaced; runtime result is pending.";
                    RecordPending(nativeId, PrayerRuntimeGates.PR05CherubSystemState, lostDiagnostic);
                    return PrayerRuntimeApplyResult.RuntimePendingResult;
                }

                if (existing.PR05CherubSystemOverride.SameAs(overrides))
                    return PrayerRuntimeApplyResult.AlreadyAppliedResult;

                // Bound cherub systems keep their previously applied values until the next native
                // read: Update for shared system inputs and Attack for each cherub's own damage.
                existing.PR05CherubSystemOverride = overrides;
                return PrayerRuntimeApplyResult.PublishedResult;
            }

            ForgetForRecreatedTarget(existing);
        }

        if (!_host.IsTargetAlive(target))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: the Prayer target is " +
                "destroyed or unreachable.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        // No state is captured here: AlliedCherubSystem instances are created outside item
        // components by the native PR05 path, so each system and its spawned cherub children are
        // captured on their first native read while this publication is active.
        _bindings[nativeId] = new Binding(
            owner,
            nativeId,
            target,
            GateKind.PR05CherubSystem,
            null,
            0f,
            null,
            null,
            null,
            pr05CherubSystemOverride: overrides);
        return PrayerRuntimeApplyResult.PublishedResult;
    }

    private bool ValidatePR05CherubInput(string nativeId, string fieldName, float? value)
    {
        if (!value.HasValue || PrayerRuntimeGates.IsValidPR05CherubInput(value.Value))
            return true;

        Reject(
            $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
            $"{PrayerRuntimeGates.PR05CherubSystemState} `{fieldName}` value " +
            $"`{PrayerRuntimeGates.FormatPR05CherubInput(value.Value)}` " +
            "must be a finite, non-negative number.");
        return false;
    }

    /// <summary>
    /// Native PR05 hook for the per-frame cherub-system read (<c>AlliedCherubSystem.Update</c>),
    /// which reads the shared attack distance and enemy-check interval. Child base damages are never
    /// written eagerly here; each cherub's own damage is synchronized at its next native Attack.
    /// Returns whether the PR05 override is currently published for a captured generated system.
    /// </summary>
    internal bool SynchronizePR05CherubSystem(
        object generatedOwner,
        PR05CherubSystemFields eligibleFields)
    {
        if (generatedOwner == null)
            return false;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR05Id, out Binding binding)
            || binding.Gate != GateKind.PR05CherubSystem)
        {
            return false;
        }

        if (!_host.IsPR05CherubSystemAlive(generatedOwner))
        {
            RemoveLostPR05CherubSystem(generatedOwner, binding);
            return false;
        }

        PR05CherubSystemState readForCapture = null;
        if (!_pr05CherubSystemOwners.TryGet(
                generatedOwner,
                out GeneratedOwnerLedger<PR05CherubSystemState>.Entry entry))
        {
            readForCapture = _host.ReadPR05CherubSystemState(generatedOwner);
            entry = _pr05CherubSystemOwners.Bind(binding, generatedOwner, readForCapture);
            entry.Applied = readForCapture.Copy();
        }
        else if (!ReferenceEquals(entry.Publication, binding))
        {
            return false;
        }

        CaptureUncapturedPR05CherubChildren(generatedOwner, entry, readForCapture);

        PR05CherubSystemOverride overrides = binding.PR05CherubSystemOverride;
        PR05CherubSystemState desired = ComposePR05CherubSystemState(entry.Original, overrides);
        PR05CherubSystemFields fields = DiffPR05CherubSystemState(entry.Applied, desired)
            & eligibleFields
            & PR05CherubSystemFields.SystemFields;
        if (fields != PR05CherubSystemFields.None)
        {
            _host.WritePR05CherubSystemState(generatedOwner, desired, fields);
            entry.Applied = MergePR05CherubSystemState(entry.Applied, desired, fields);
            entry.DirtyFields = UpdatePR05DirtyFields(
                entry.DirtyFields,
                entry.Original,
                desired,
                fields);
        }
        return true;
    }

    /// <summary>
    /// Cherubs spawn progressively through the native deploy coroutine. A slot that has not
    /// spawned yet keeps a null captured handle and is neither written nor diagnosed; once a later
    /// native read reports it live, that child is captured before any override is composed. A
    /// captured child that is later destroyed or replaced is never recaptured or rebound.
    /// </summary>
    private void CaptureUncapturedPR05CherubChildren(
        object generatedOwner,
        GeneratedOwnerLedger<PR05CherubSystemState>.Entry entry,
        PR05CherubSystemState firstRead)
    {
        bool hasUncaptured = false;
        for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
        {
            if (entry.Original.Children[i].Owner == null)
            {
                hasUncaptured = true;
                break;
            }
        }
        if (!hasUncaptured)
            return;

        PR05CherubSystemState read = firstRead
            ?? _host.ReadPR05CherubSystemState(generatedOwner);
        for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
        {
            if (entry.Original.Children[i].Owner != null)
                continue;

            PR05CherubChildState captured = read.Children[i];
            if (captured == null || captured.Owner == null)
                continue;

            PR05CherubChildState originalChild = captured.Copy();
            entry.Original.Children[i] = originalChild;
            entry.Applied.Children[i] = originalChild.Copy();
        }
    }

    /// <summary>
    /// Native PR05 hook immediately before <c>AlliedCherubBehaviour.Attack</c> reads that cherub's
    /// base projectile damage. The attacking behaviour resolves its owning system and unique native
    /// slot by identity; only that captured live child's own damage is synchronized. Missing or
    /// replaced children are diagnosed once per slot as runtime-pending, are never written, and are
    /// never recreated or rebound. With no published child-damage override and no dirty child bit
    /// this is a behavior-neutral no-op, including for system-only or efficiency-only tuning.
    /// </summary>
    internal bool SynchronizePR05CherubAttack(object cherubChild)
    {
        if (cherubChild == null)
            return false;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR05Id, out Binding binding)
            || binding.Gate != GateKind.PR05CherubSystem)
        {
            return false;
        }

        if (!_host.TryResolvePR05CherubSystem(cherubChild, out object generatedOwner)
            || generatedOwner == null)
        {
            return false;
        }

        if (!_host.IsPR05CherubSystemAlive(generatedOwner))
        {
            RemoveLostPR05CherubSystem(generatedOwner, binding);
            return false;
        }

        if (!_pr05CherubSystemOwners.TryGet(
                generatedOwner,
                out GeneratedOwnerLedger<PR05CherubSystemState>.Entry entry))
        {
            PR05CherubSystemState original = _host.ReadPR05CherubSystemState(generatedOwner);
            entry = _pr05CherubSystemOwners.Bind(binding, generatedOwner, original);
            entry.Applied = original.Copy();
        }
        else if (!ReferenceEquals(entry.Publication, binding))
        {
            return false;
        }

        PR05CherubSystemOverride overrides = binding.PR05CherubSystemOverride;
        bool manageChildren = false;
        for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
        {
            if (overrides.CherubBaseDamage[i].HasValue
                || (entry.DirtyFields & (int)PR05CherubFields.ChildBit(i)) != 0)
            {
                manageChildren = true;
                break;
            }
        }
        if (!manageChildren)
            return false;

        DiagnoseLostPR05CherubChildren(generatedOwner, entry, true);

        if (!_host.TryResolvePR05CherubChildIndex(
                generatedOwner,
                cherubChild,
                out int childIndex)
            || childIndex < 0
            || childIndex >= PrayerRuntimeGates.PR05CherubSlotCount)
        {
            return false;
        }

        PR05CherubChildState capturedHitChild = entry.Original.Children[childIndex];
        if (capturedHitChild == null
            || !_host.IsPR05CherubChildAlive(
                generatedOwner,
                childIndex,
                capturedHitChild.Owner))
        {
            return false;
        }

        PR05CherubSystemFields eligible = PR05CherubFields.ChildBit(childIndex);
        PR05CherubSystemState desired = ComposePR05CherubSystemState(entry.Original, overrides);
        PR05CherubSystemFields fields = DiffPR05CherubSystemState(entry.Applied, desired)
            & eligible;
        if (fields == PR05CherubSystemFields.None)
            return true;

        _host.WritePR05CherubSystemState(generatedOwner, desired, fields);
        entry.Applied = MergePR05CherubSystemState(entry.Applied, desired, fields);
        entry.DirtyFields = UpdatePR05DirtyFields(
            entry.DirtyFields,
            entry.Original,
            desired,
            fields);
        return true;
    }

    /// <summary>
    /// Pure formula gate for the native private
    /// <c>AlliedCherubBehaviour.CalculateDamageStrength</c>. Returns the published
    /// efficiency-driven strength only while the attacking cherub belongs to a live captured system
    /// owned by the active PR05 publication; otherwise the caller runs the native
    /// <c>1 + 0.125 * (PSM - 1)</c> formula. The global PrayerStrengthMultiplier is only read by
    /// native code and is never written here.
    /// </summary>
    internal bool TryGetPR05CherubDamageStrength(
        object cherubBehaviour,
        float prayerStrengthMultiplier,
        out float strength)
    {
        strength = 0f;
        if (cherubBehaviour == null)
            return false;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR05Id, out Binding binding)
            || binding.Gate != GateKind.PR05CherubSystem)
        {
            return false;
        }

        PR05CherubSystemOverride overrides = binding.PR05CherubSystemOverride;
        if (overrides == null || !overrides.PrayerStrengthEfficiency.HasValue)
            return false;

        if (!_host.TryResolvePR05CherubSystem(cherubBehaviour, out object generatedOwner)
            || generatedOwner == null
            || !_host.IsPR05CherubSystemAlive(generatedOwner))
        {
            return false;
        }

        if (!_pr05CherubSystemOwners.TryGet(
                generatedOwner,
                out GeneratedOwnerLedger<PR05CherubSystemState>.Entry entry)
            || !ReferenceEquals(entry.Publication, binding))
        {
            return false;
        }

        strength = PrayerRuntimeGates.CalculatePR05CherubDamageStrength(
            prayerStrengthMultiplier,
            overrides.PrayerStrengthEfficiency.Value);
        return true;
    }

    private void RemoveLostPR05CherubSystem(object generatedOwner, object binding)
    {
        if (_pr05CherubSystemOwners.Remove(
                generatedOwner,
                out GeneratedOwnerLedger<PR05CherubSystemState>.Entry lost)
            && ReferenceEquals(lost.Publication, binding))
        {
            RecordPending(
                PrayerRuntimeGates.PR05Id,
                PrayerRuntimeGates.PR05CherubSystemState,
                $"Prayer runtime state for `{PrayerRuntimeGates.PR05Id}` " +
                $"({PrayerRuntimeGates.PR05CherubSystemState}) could not be kept active: " +
                "a generated cherub-system owner is destroyed, replaced, or unreachable; " +
                "runtime result is pending.");
        }
    }

    private bool DiagnoseLostPR05CherubChildren(
        object generatedOwner,
        GeneratedOwnerLedger<PR05CherubSystemState>.Entry entry,
        bool report)
    {
        bool lost = false;
        for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
        {
            PR05CherubChildState original = entry.Original.Children[i];
            if (original == null || original.Owner == null)
                continue; // never spawned or captured: not a loss

            if (_host.IsPR05CherubChildAlive(generatedOwner, i, original.Owner))
                continue;

            lost = true;
            ReportPR05LostCherubChild(entry.Applied.Children[i], i, report);
        }
        return lost;
    }

    private void ReportPR05LostCherubChild(
        PR05CherubChildState child,
        int childIndex,
        bool report)
    {
        if (child.DamageLost)
            return;

        child.DamageLost = true;
        if (!report)
            return;

        RecordPending(
            PrayerRuntimeGates.PR05Id,
            PrayerRuntimeGates.PR05CherubSystemState,
            PR05LostCherubChildDiagnostic(childIndex));
    }

    private static string PR05LostCherubChildDiagnostic(int childIndex)
    {
        return
            $"Prayer runtime state for `{PrayerRuntimeGates.PR05Id}` " +
            $"({PrayerRuntimeGates.PR05CherubSystemState}): generated cherub child {childIndex} " +
            $"(native slot {childIndex}) is missing, destroyed, or replaced; its original base " +
            "projectile damage cannot be restored on that child, and no replacement is written " +
            "or resurrected; runtime result is pending.";
    }

    private static PR05CherubSystemState ComposePR05CherubSystemState(
        PR05CherubSystemState original,
        PR05CherubSystemOverride overrides)
    {
        PR05CherubSystemState desired = original.Copy();
        if (overrides.MinDistanceAttack.HasValue)
            desired.MinDistanceAttack = overrides.MinDistanceAttack.Value;
        if (overrides.CheckEnemyLapse.HasValue)
            desired.CheckEnemyLapse = overrides.CheckEnemyLapse.Value;
        for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
        {
            if (overrides.CherubBaseDamage[i].HasValue)
                desired.Children[i].BaseDamage = overrides.CherubBaseDamage[i].Value;
        }
        return desired;
    }

    private static PR05CherubSystemState MergePR05CherubSystemState(
        PR05CherubSystemState applied,
        PR05CherubSystemState desired,
        PR05CherubSystemFields fields)
    {
        PR05CherubSystemState merged = applied.Copy();
        if ((fields & PR05CherubSystemFields.MinDistanceAttack) != 0)
            merged.MinDistanceAttack = desired.MinDistanceAttack;
        if ((fields & PR05CherubSystemFields.CheckEnemyLapse) != 0)
            merged.CheckEnemyLapse = desired.CheckEnemyLapse;
        for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
        {
            if ((fields & PR05CherubFields.ChildBit(i)) != 0)
                merged.Children[i].BaseDamage = desired.Children[i].BaseDamage;
        }
        return merged;
    }

    private static PR05CherubSystemFields DiffPR05CherubSystemState(
        PR05CherubSystemState applied,
        PR05CherubSystemState desired)
    {
        PR05CherubSystemFields fields = PR05CherubSystemFields.None;
        if (applied.MinDistanceAttack != desired.MinDistanceAttack)
            fields |= PR05CherubSystemFields.MinDistanceAttack;
        if (applied.CheckEnemyLapse != desired.CheckEnemyLapse)
            fields |= PR05CherubSystemFields.CheckEnemyLapse;
        for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
        {
            if (applied.Children[i].BaseDamage != desired.Children[i].BaseDamage)
                fields |= PR05CherubFields.ChildBit(i);
        }
        return fields;
    }

    private static int UpdatePR05DirtyFields(
        int dirtyFields,
        PR05CherubSystemState original,
        PR05CherubSystemState desired,
        PR05CherubSystemFields changed)
    {
        if ((changed & PR05CherubSystemFields.MinDistanceAttack) != 0)
        {
            dirtyFields = SetDirtyBit(
                dirtyFields,
                (int)PR05CherubSystemFields.MinDistanceAttack,
                original.MinDistanceAttack != desired.MinDistanceAttack);
        }
        if ((changed & PR05CherubSystemFields.CheckEnemyLapse) != 0)
        {
            dirtyFields = SetDirtyBit(
                dirtyFields,
                (int)PR05CherubSystemFields.CheckEnemyLapse,
                original.CheckEnemyLapse != desired.CheckEnemyLapse);
        }
        for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
        {
            PR05CherubSystemFields bit = PR05CherubFields.ChildBit(i);
            if ((changed & bit) != 0)
            {
                dirtyFields = SetDirtyBit(
                    dirtyFields,
                    (int)bit,
                    original.Children[i].BaseDamage != desired.Children[i].BaseDamage);
            }
        }
        return dirtyFields;
    }

    private PrayerRuntimeReleaseResult ReleasePR05CherubSystemOwners(
        Binding binding,
        bool recreatedTarget)
    {
        List<GeneratedOwnerLedger<PR05CherubSystemState>.Entry> entries =
            _pr05CherubSystemOwners.TakeEntriesFor(binding);

        int lostOwners = 0;
        var lostChildDiagnostics = new List<string>();
        foreach (GeneratedOwnerLedger<PR05CherubSystemState>.Entry entry in entries)
        {
            if (!_host.IsPR05CherubSystemAlive(entry.GeneratedOwner))
            {
                lostOwners++;
                continue;
            }

            PR05CherubSystemFields dirtyFields = (PR05CherubSystemFields)entry.DirtyFields;
            PR05CherubSystemFields fieldsToRestore =
                dirtyFields & PR05CherubSystemFields.SystemFields;
            PR05CherubSystemOverride overrides = binding.PR05CherubSystemOverride;
            bool manageChildren = false;
            for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
            {
                if (overrides.CherubBaseDamage[i].HasValue
                    || (dirtyFields & PR05CherubFields.ChildBit(i)) != 0)
                {
                    manageChildren = true;
                    break;
                }
            }

            if (manageChildren)
            {
                for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
                {
                    AddPR05RestorableChildField(
                        entry,
                        i,
                        PR05CherubFields.ChildBit(i),
                        dirtyFields,
                        ref fieldsToRestore,
                        lostChildDiagnostics);
                }
            }

            if (fieldsToRestore != PR05CherubSystemFields.None)
            {
                _host.RestorePR05CherubSystemState(
                    entry.GeneratedOwner,
                    entry.Original,
                    fieldsToRestore);
            }
        }

        if (lostOwners == 0 && lostChildDiagnostics.Count == 0)
            return PrayerRuntimeReleaseResult.RestoredResult;
        if (lostOwners == 0)
            return PrayerRuntimeReleaseResult.PendingResult(lostChildDiagnostics[0]);

        string carryPrefix = recreatedTarget
            ? "could not be carried to a recreated Prayer target"
            : "could not be fully restored";
        string lostReason = lostOwners == 1
            ? "one generated cherub-system owner is destroyed, replaced, or unreachable"
            : $"{lostOwners} generated cherub-system owners are destroyed, replaced, or unreachable";
        string diagnostic =
            $"Prayer runtime state for `{PrayerRuntimeGates.PR05Id}` " +
            $"({PrayerRuntimeGates.PR05CherubSystemState}) {carryPrefix}: {lostReason}; " +
            "runtime result is pending.";
        RecordPending(
            PrayerRuntimeGates.PR05Id,
            PrayerRuntimeGates.PR05CherubSystemState,
            diagnostic);
        return PrayerRuntimeReleaseResult.PendingResult(diagnostic);
    }

    private void AddPR05RestorableChildField(
        GeneratedOwnerLedger<PR05CherubSystemState>.Entry entry,
        int childIndex,
        PR05CherubSystemFields bit,
        PR05CherubSystemFields dirtyFields,
        ref PR05CherubSystemFields fieldsToRestore,
        List<string> lostChildDiagnostics)
    {
        PR05CherubChildState original = entry.Original.Children[childIndex];
        if (original == null || original.Owner == null)
            return; // never spawned or captured: nothing to restore and no loss diagnostic

        if (_host.IsPR05CherubChildAlive(entry.GeneratedOwner, childIndex, original.Owner))
        {
            if ((dirtyFields & bit) != 0)
                fieldsToRestore |= bit;
            return;
        }

        PR05CherubChildState applied = entry.Applied.Children[childIndex];
        bool alreadyReported = applied.DamageLost;
        ReportPR05LostCherubChild(applied, childIndex, false);
        string childDiagnostic = PR05LostCherubChildDiagnostic(childIndex);
        if (!alreadyReported)
        {
            RecordPending(
                PrayerRuntimeGates.PR05Id,
                PrayerRuntimeGates.PR05CherubSystemState,
                childDiagnostic);
        }
        lostChildDiagnostics.Add(childDiagnostic);
    }

    private PrayerRuntimeApplyResult AcquirePR101Guardian(
        object owner,
        object target,
        string nativeId,
        PR101PrayerRuntimeTuning tuning)
    {
        if (!ValidatePR101GuardianInput(nativeId, "baseStrength", tuning.baseStrength)
            || !ValidatePR101GuardianInput(nativeId, "actionCooldown", tuning.actionCooldown)
            || !ValidatePR101GuardianInput(nativeId, "attackDistance", tuning.attackDistance)
            || !ValidatePR101GuardianInput(nativeId, "followDistanceMin", tuning.followDistanceMin)
            || !ValidatePR101GuardianInput(nativeId, "followDistanceMax", tuning.followDistanceMax))
        {
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        if (!PrayerRuntimeGates.IsValidPR101FollowDistanceRange(
                tuning.followDistanceMin,
                tuning.followDistanceMax))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                $"{PrayerRuntimeGates.PR101GuardianState} `followDistanceMin` value " +
                $"`{PrayerRuntimeGates.FormatPR101GuardianInput(tuning.followDistanceMin.Value)}` " +
                "must be smaller than `followDistanceMax` value " +
                $"`{PrayerRuntimeGates.FormatPR101GuardianInput(tuning.followDistanceMax.Value)}` " +
                "because the native follow-speed factor divides by their difference.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        var overrides = new PR101GuardianOverride
        {
            BaseStrength = tuning.baseStrength,
            ActionCooldown = tuning.actionCooldown,
            AttackDistance = tuning.attackDistance,
            FollowDistanceMin = tuning.followDistanceMin,
            FollowDistanceMax = tuning.followDistanceMax,
        };

        if (_bindings.TryGetValue(nativeId, out Binding existing))
        {
            if (!ReferenceEquals(existing.Owner, owner) || existing.Gate != GateKind.PR101Guardian)
            {
                Reject(
                    $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                    $"{PrayerRuntimeGates.PR101GuardianState} is already owned by another active patch; " +
                    "the existing override stays published.");
                return PrayerRuntimeApplyResult.RejectedResult;
            }

            if (ReferenceEquals(existing.ItemTarget, target))
            {
                if (!_host.IsTargetAlive(target))
                {
                    ForgetForRecreatedTarget(existing);
                    string lostDiagnostic =
                        $"Prayer runtime state for `{nativeId}` ({PrayerRuntimeGates.PR101GuardianState}) " +
                        "could not be kept active: the patched Prayer target is destroyed or " +
                        "replaced; runtime result is pending.";
                    RecordPending(nativeId, PrayerRuntimeGates.PR101GuardianState, lostDiagnostic);
                    return PrayerRuntimeApplyResult.RuntimePendingResult;
                }

                if (existing.PR101GuardianOverride.SameAs(overrides))
                    return PrayerRuntimeApplyResult.AlreadyAppliedResult;

                // Bound guardians keep their previously applied values until the next native
                // guardian read passes through SynchronizePR101Guardian.
                existing.PR101GuardianOverride = overrides;
                return PrayerRuntimeApplyResult.PublishedResult;
            }

            ForgetForRecreatedTarget(existing);
        }

        if (!_host.IsTargetAlive(target))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: the Prayer target is " +
                "destroyed or unreachable.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        // No state is captured here: the guardian is created outside item components by the
        // native PR101 PrayerGhostGuardian path, so each instance is captured on its first native
        // spawn or read while this publication is active.
        _bindings[nativeId] = new Binding(
            owner,
            nativeId,
            target,
            GateKind.PR101Guardian,
            null,
            0f,
            null,
            null,
            null,
            null,
            pr101GuardianOverride: overrides);
        return PrayerRuntimeApplyResult.PublishedResult;
    }

    private bool ValidatePR101GuardianInput(string nativeId, string fieldName, float? value)
    {
        if (!value.HasValue || PrayerRuntimeGates.IsValidPR101GuardianInput(value.Value))
            return true;

        Reject(
            $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
            $"{PrayerRuntimeGates.PR101GuardianState} `{fieldName}` value " +
            $"`{PrayerRuntimeGates.FormatPR101GuardianInput(value.Value)}` " +
            "must be a finite, non-negative number.");
        return false;
    }

    /// <summary>
    /// Native PR101 hook for either a guardian spawn/activation
    /// (<c>PrayerGhostGuardian.InstantiateGuardian</c>, which makes all inputs eligible before the
    /// guardian starts) or a native read (behaviour update reads action cooldown, follow-state
    /// update reads follow distance, attack-state enter reads attack distance, and attack start
    /// reads base strength when it creates the native hit). <paramref name="eligibleFields"/>
    /// limits writes to inputs the native path is about to read. Returns whether the PR101
    /// override is currently published for captured generated owners. The first observation of a
    /// live guardian owned by the published PR101 target captures its native original fields
    /// before any write; later observations apply changed published values at the next eligible
    /// native read or spawn. Other Prayers, guardians owned by another Prayer, and unpatched runs
    /// leave the call path untouched.
    /// </summary>
    internal bool SynchronizePR101Guardian(
        object generatedOwner,
        PR101GuardianFields eligibleFields)
    {
        if (generatedOwner == null)
            return false;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR101Id, out Binding binding)
            || binding.Gate != GateKind.PR101Guardian)
        {
            return false;
        }

        bool alive = _host.IsPR101GuardianAlive(generatedOwner);
        bool owned = alive && _host.IsPR101GuardianOwnedBy(generatedOwner, binding.ItemTarget);
        if (!alive || !owned)
        {
            if (_pr101GuardianOwners.Remove(generatedOwner, out GeneratedOwnerLedger<PR101GuardianState>.Entry lost)
                && ReferenceEquals(lost.Publication, binding))
            {
                RecordPending(
                    PrayerRuntimeGates.PR101Id,
                    PrayerRuntimeGates.PR101GuardianState,
                    $"Prayer runtime state for `{PrayerRuntimeGates.PR101Id}` " +
                    $"({PrayerRuntimeGates.PR101GuardianState}) could not be kept active: " +
                    "a generated guardian owner is destroyed, replaced, or unreachable; " +
                    "runtime result is pending.");
            }
            return false;
        }

        if (!_pr101GuardianOwners.TryGet(generatedOwner, out GeneratedOwnerLedger<PR101GuardianState>.Entry entry))
        {
            PR101GuardianState original = _host.ReadPR101GuardianState(generatedOwner);
            entry = _pr101GuardianOwners.Bind(binding, generatedOwner, original);
        }
        else if (!ReferenceEquals(entry.Publication, binding))
        {
            // A publication always releases its generated-owner entries; keep this guard so a
            // stale capture can never be mistaken for the current publication's original.
            return false;
        }

        PR101GuardianOverride overrides = binding.PR101GuardianOverride;
        PR101GuardianState desired = ComposePR101GuardianState(entry.Original, overrides);

        // A single supplied bound is composed with the captured native counterpart. If the
        // composed interval loses the native positive width the follow-distance inputs are not
        // written and the captured originals stay in place; the diagnostic is reported once per
        // captured instance so per-frame hooks cannot flood the log.
        PR101GuardianFields allowedFields = eligibleFields;
        if ((allowedFields & PR101GuardianFields.FollowDistance) != 0
            && (overrides.FollowDistanceMin.HasValue || overrides.FollowDistanceMax.HasValue)
            && !(desired.FollowDistanceMin < desired.FollowDistanceMax))
        {
            if (!entry.Original.FollowRangeInvalidDiagnosed)
            {
                entry.Original.FollowRangeInvalidDiagnosed = true;
                Reject(
                    $"Prayer runtime state for `{PrayerRuntimeGates.PR101Id}` " +
                    $"({PrayerRuntimeGates.PR101GuardianState}): follow-distance inputs " +
                    $"`{PrayerRuntimeGates.FormatPR101GuardianInput(desired.FollowDistanceMin)}` and " +
                    $"`{PrayerRuntimeGates.FormatPR101GuardianInput(desired.FollowDistanceMax)}` " +
                    "must keep `followDistanceMin` smaller than `followDistanceMax`; the original " +
                    "follow-distance inputs are kept.");
            }
            allowedFields &= ~PR101GuardianFields.FollowDistance;
        }

        PR101GuardianFields fields =
            DiffPR101GuardianState(entry.Applied, desired) & allowedFields;
        if (fields != PR101GuardianFields.None)
        {
            _host.WritePR101GuardianState(generatedOwner, desired, fields);
            entry.Applied = MergePR101GuardianState(entry.Applied, desired, fields);
            entry.DirtyFields = UpdatePR101DirtyFields(
                entry.DirtyFields,
                entry.Original,
                desired,
                fields);
        }
        return true;
    }

    private static PR101GuardianState MergePR101GuardianState(
        PR101GuardianState applied,
        PR101GuardianState desired,
        PR101GuardianFields fields)
    {
        PR101GuardianState merged = applied.Copy();
        if ((fields & PR101GuardianFields.BaseStrength) != 0)
            merged.BaseStrength = desired.BaseStrength;
        if ((fields & PR101GuardianFields.ActionCooldown) != 0)
            merged.ActionCooldown = desired.ActionCooldown;
        if ((fields & PR101GuardianFields.AttackDistance) != 0)
            merged.AttackDistance = desired.AttackDistance;
        if ((fields & PR101GuardianFields.FollowDistanceMin) != 0)
            merged.FollowDistanceMin = desired.FollowDistanceMin;
        if ((fields & PR101GuardianFields.FollowDistanceMax) != 0)
            merged.FollowDistanceMax = desired.FollowDistanceMax;
        return merged;
    }

    private static PR101GuardianState ComposePR101GuardianState(
        PR101GuardianState original,
        PR101GuardianOverride overrides)
    {
        PR101GuardianState desired = original.Copy();
        if (overrides.BaseStrength.HasValue)
            desired.BaseStrength = overrides.BaseStrength.Value;
        if (overrides.ActionCooldown.HasValue)
            desired.ActionCooldown = overrides.ActionCooldown.Value;
        if (overrides.AttackDistance.HasValue)
            desired.AttackDistance = overrides.AttackDistance.Value;
        if (overrides.FollowDistanceMin.HasValue)
            desired.FollowDistanceMin = overrides.FollowDistanceMin.Value;
        if (overrides.FollowDistanceMax.HasValue)
            desired.FollowDistanceMax = overrides.FollowDistanceMax.Value;
        return desired;
    }

    private static PR101GuardianFields DiffPR101GuardianState(
        PR101GuardianState applied,
        PR101GuardianState desired)
    {
        PR101GuardianFields fields = PR101GuardianFields.None;
        if (applied.BaseStrength != desired.BaseStrength)
            fields |= PR101GuardianFields.BaseStrength;
        if (applied.ActionCooldown != desired.ActionCooldown)
            fields |= PR101GuardianFields.ActionCooldown;
        if (applied.AttackDistance != desired.AttackDistance)
            fields |= PR101GuardianFields.AttackDistance;
        if (applied.FollowDistanceMin != desired.FollowDistanceMin)
            fields |= PR101GuardianFields.FollowDistanceMin;
        if (applied.FollowDistanceMax != desired.FollowDistanceMax)
            fields |= PR101GuardianFields.FollowDistanceMax;
        return fields;
    }

    private static int UpdatePR101DirtyFields(
        int dirtyFields,
        PR101GuardianState original,
        PR101GuardianState desired,
        PR101GuardianFields changed)
    {
        if ((changed & PR101GuardianFields.BaseStrength) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR101GuardianFields.BaseStrength, original.BaseStrength != desired.BaseStrength);
        if ((changed & PR101GuardianFields.ActionCooldown) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR101GuardianFields.ActionCooldown, original.ActionCooldown != desired.ActionCooldown);
        if ((changed & PR101GuardianFields.AttackDistance) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR101GuardianFields.AttackDistance, original.AttackDistance != desired.AttackDistance);
        if ((changed & PR101GuardianFields.FollowDistanceMin) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR101GuardianFields.FollowDistanceMin, original.FollowDistanceMin != desired.FollowDistanceMin);
        if ((changed & PR101GuardianFields.FollowDistanceMax) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR101GuardianFields.FollowDistanceMax, original.FollowDistanceMax != desired.FollowDistanceMax);
        return dirtyFields;
    }

    private PrayerRuntimeApplyResult AcquirePR201PortalRuntime(
        object owner,
        object target,
        string nativeId,
        PR201PrayerRuntimeTuning tuning)
    {
        if (!ValidatePR201Offset(nativeId, "verticalOffset", tuning.verticalOffset)
            || !ValidatePR201Offset(nativeId, "horizontalOffset", tuning.horizontalOffset)
            || !ValidatePR201PortalInput(nativeId, "portalBaseStrength", tuning.portalBaseStrength)
            || !ValidatePR201PortalInput(nativeId, "portalDamageFactor", tuning.portalDamageFactor)
            || !ValidatePR201AreaCount(nativeId, tuning.areaSummonCount)
            || !ValidatePR201PortalInput(nativeId, "areaSummonDuration", tuning.areaSummonDuration)
            || !ValidatePR201PortalInput(nativeId, "areaSummonSpacing", tuning.areaSummonSpacing))
        {
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        var overrides = new PR201PortalOverride
        {
            VerticalOffset = tuning.verticalOffset,
            HorizontalOffset = tuning.horizontalOffset,
            BaseStrength = tuning.portalBaseStrength,
            DamageFactor = tuning.portalDamageFactor,
            AreaCount = tuning.areaSummonCount,
            AreaDuration = tuning.areaSummonDuration,
            AreaSpacing = tuning.areaSummonSpacing,
        };
        bool? requestedGate = tuning.unequipPortalDisposalEnabled;

        if (_bindings.TryGetValue(nativeId, out Binding existing))
        {
            if (!ReferenceEquals(existing.Owner, owner))
            {
                Reject(
                    $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                    $"{PrayerRuntimeGates.PR201PortalRuntimeState} is already owned by another " +
                    "active patch; the existing override stays published.");
                return PrayerRuntimeApplyResult.RejectedResult;
            }

            if (existing.Gate != GateKind.PR201PortalRuntime
                && existing.Gate != GateKind.PR201UnequipPortalDisposal)
            {
                return PrayerRuntimeApplyResult.RejectedResult;
            }

            if (ReferenceEquals(existing.ItemTarget, target))
            {
                if (!_host.IsTargetAlive(target))
                {
                    ForgetForRecreatedTarget(existing);
                    RecordPending(
                        nativeId,
                        PrayerRuntimeGates.PR201PortalRuntimeState,
                        $"Prayer runtime state for `{nativeId}` " +
                        $"({PrayerRuntimeGates.PR201PortalRuntimeState}) could not be kept active: " +
                        "the patched Prayer target is destroyed or replaced; runtime result is pending.");
                    return PrayerRuntimeApplyResult.RuntimePendingResult;
                }

                bool sameGate = existing.PR201UnequipPortalDisposalOverride == requestedGate;
                if (existing.Gate == GateKind.PR201PortalRuntime
                    && existing.PR201PortalOverride.SameAs(overrides)
                    && sameGate)
                {
                    return PrayerRuntimeApplyResult.AlreadyAppliedResult;
                }

                if (overrides.HasPlacementValue && existing.OriginalPR201Placement == null)
                    existing.OriginalPR201Placement = _host.ReadPR201PlacementState(target);

                existing.Gate = GateKind.PR201PortalRuntime;
                existing.PR201PortalOverride = overrides;
                existing.PR201UnequipPortalDisposalOverride = requestedGate;
                return PrayerRuntimeApplyResult.PublishedResult;
            }

            ForgetForRecreatedTarget(existing);
        }

        if (!_host.IsTargetAlive(target))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: the Prayer target is " +
                "destroyed or unreachable.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        PR201PlacementState originalPlacement = overrides.HasPlacementValue
            ? _host.ReadPR201PlacementState(target)
            : null;
        _bindings[nativeId] = new Binding(
            owner,
            nativeId,
            target,
            GateKind.PR201PortalRuntime,
            null,
            0f,
            null,
            requestedGate,
            null,
            null,
            null,
            pr201PortalOverride: overrides,
            originalPR201Placement: originalPlacement);
        return PrayerRuntimeApplyResult.PublishedResult;
    }

    private bool ValidatePR201Offset(string nativeId, string fieldName, float? value)
    {
        if (!value.HasValue || PrayerRuntimeGates.IsValidPR201Offset(value.Value))
            return true;

        Reject(
            $"Rejecting Prayer runtime tuning on `{nativeId}`: PR201 `{fieldName}` " +
            $"`{PrayerRuntimeGates.FormatPR201Value(value.Value)}` must be a finite number.");
        return false;
    }

    private bool ValidatePR201PortalInput(string nativeId, string fieldName, float? value)
    {
        if (!value.HasValue || PrayerRuntimeGates.IsValidPR201PortalInput(value.Value))
            return true;

        Reject(
            $"Rejecting Prayer runtime tuning on `{nativeId}`: PR201 `{fieldName}` " +
            $"`{PrayerRuntimeGates.FormatPR201Value(value.Value)}` must be a finite, " +
            "non-negative number.");
        return false;
    }

    private bool ValidatePR201AreaCount(string nativeId, int? value)
    {
        if (!value.HasValue || PrayerRuntimeGates.IsValidPR201AreaCount(value.Value))
            return true;

        Reject(
            $"Rejecting Prayer runtime tuning on `{nativeId}`: PR201 `areaSummonCount` " +
            $"`{value.Value}` must be a non-negative integer.");
        return false;
    }

    /// <summary>
    /// Synchronizes the generated portal owned by PR201 with the inputs the next native read or
    /// spawn is about to consume. The first observation captures the instance by reference; each
    /// write is limited by <paramref name="eligibleFields"/>, so the hit factor and area-summon
    /// inputs take effect only at their owning native reads.
    /// </summary>
    internal bool SynchronizePR201Portal(object generatedOwner, PR201PortalFields eligibleFields)
    {
        if (generatedOwner == null)
            return false;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR201Id, out Binding binding)
            || binding.Gate != GateKind.PR201PortalRuntime
            || binding.PR201PortalOverride == null)
        {
            return false;
        }

        if (!_host.IsPR201PortalAlive(generatedOwner))
        {
            if (_pr201PortalOwners.Remove(generatedOwner, out GeneratedOwnerLedger<PR201PortalState>.Entry lost)
                && ReferenceEquals(lost.Publication, binding))
            {
                RecordPending(
                    PrayerRuntimeGates.PR201Id,
                    PrayerRuntimeGates.PR201PortalRuntimeState,
                    $"Prayer runtime state for `{PrayerRuntimeGates.PR201Id}` " +
                    $"({PrayerRuntimeGates.PR201PortalRuntimeState}) could not be kept active: " +
                    "a generated portal owner is destroyed, replaced, or unreachable; " +
                    "runtime result is pending.");
            }
            return false;
        }

        if (!_pr201PortalOwners.TryGet(generatedOwner, out GeneratedOwnerLedger<PR201PortalState>.Entry entry))
        {
            PR201PortalState original = _host.ReadPR201PortalState(generatedOwner);
            entry = _pr201PortalOwners.Bind(binding, generatedOwner, original);
        }
        else if (!ReferenceEquals(entry.Publication, binding))
        {
            return false;
        }

        PR201PortalState desired = ComposePR201PortalState(entry.Original, binding.PR201PortalOverride);
        PR201PortalFields fields = DiffPR201PortalState(entry.Applied, desired) & eligibleFields;
        if (fields != PR201PortalFields.None)
        {
            _host.WritePR201PortalState(generatedOwner, desired, fields);
            entry.Applied = MergePR201PortalState(entry.Applied, desired, fields);
            entry.DirtyFields = UpdatePR201DirtyFields(
                entry.DirtyFields,
                entry.Original,
                desired,
                fields);
        }
        return true;
    }

    private static PR201PortalState ComposePR201PortalState(
        PR201PortalState original,
        PR201PortalOverride overrides)
    {
        PR201PortalState desired = original.Copy();
        if (overrides.BaseStrength.HasValue)
            desired.BaseStrength = overrides.BaseStrength.Value;
        if (overrides.DamageFactor.HasValue)
            desired.DamageFactor = overrides.DamageFactor.Value;
        if (overrides.AreaCount.HasValue)
            desired.AreaCount = overrides.AreaCount.Value;
        if (overrides.AreaDuration.HasValue)
            desired.AreaDuration = overrides.AreaDuration.Value;
        if (overrides.AreaSpacing.HasValue)
            desired.AreaSpacing = overrides.AreaSpacing.Value;
        return desired;
    }

    private static PR201PortalState MergePR201PortalState(
        PR201PortalState applied,
        PR201PortalState desired,
        PR201PortalFields fields)
    {
        PR201PortalState merged = applied.Copy();
        if ((fields & PR201PortalFields.BaseStrength) != 0)
            merged.BaseStrength = desired.BaseStrength;
        if ((fields & PR201PortalFields.DamageFactor) != 0)
            merged.DamageFactor = desired.DamageFactor;
        if ((fields & PR201PortalFields.AreaCount) != 0)
            merged.AreaCount = desired.AreaCount;
        if ((fields & PR201PortalFields.AreaDuration) != 0)
            merged.AreaDuration = desired.AreaDuration;
        if ((fields & PR201PortalFields.AreaSpacing) != 0)
            merged.AreaSpacing = desired.AreaSpacing;
        return merged;
    }

    private static PR201PortalFields DiffPR201PortalState(
        PR201PortalState applied,
        PR201PortalState desired)
    {
        PR201PortalFields fields = PR201PortalFields.None;
        if (applied.BaseStrength != desired.BaseStrength)
            fields |= PR201PortalFields.BaseStrength;
        if (applied.DamageFactor != desired.DamageFactor)
            fields |= PR201PortalFields.DamageFactor;
        if (applied.AreaCount != desired.AreaCount)
            fields |= PR201PortalFields.AreaCount;
        if (applied.AreaDuration != desired.AreaDuration)
            fields |= PR201PortalFields.AreaDuration;
        if (applied.AreaSpacing != desired.AreaSpacing)
            fields |= PR201PortalFields.AreaSpacing;
        return fields;
    }

    private static int UpdatePR201DirtyFields(
        int dirtyFields,
        PR201PortalState original,
        PR201PortalState desired,
        PR201PortalFields changed)
    {
        if ((changed & PR201PortalFields.BaseStrength) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR201PortalFields.BaseStrength, original.BaseStrength != desired.BaseStrength);
        if ((changed & PR201PortalFields.DamageFactor) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR201PortalFields.DamageFactor, original.DamageFactor != desired.DamageFactor);
        if ((changed & PR201PortalFields.AreaCount) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR201PortalFields.AreaCount, original.AreaCount != desired.AreaCount);
        if ((changed & PR201PortalFields.AreaDuration) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR201PortalFields.AreaDuration, original.AreaDuration != desired.AreaDuration);
        if ((changed & PR201PortalFields.AreaSpacing) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR201PortalFields.AreaSpacing, original.AreaSpacing != desired.AreaSpacing);
        return dirtyFields;
    }

    /// <summary>
    /// Resolves the factor consumed by native <c>MiriamPortalPrayerAttack.CreateHit</c>. A numeric
    /// PR201 publication supplies its optional override; everything else preserves the native
    /// literal. No game field is written.
    /// </summary>
    internal float ResolvePR201PortalDamageFactor()
    {
        float? published = null;
        if (_bindings.TryGetValue(PrayerRuntimeGates.PR201Id, out Binding binding)
            && binding.Gate == GateKind.PR201PortalRuntime
            && binding.PR201PortalOverride != null)
        {
            published = binding.PR201PortalOverride.DamageFactor;
        }
        return PrayerRuntimeGates.ResolvePR201PortalDamageFactor(published);
    }

    /// <summary>
    /// Projects PR201 placement offsets only around the native synchronous position calculation.
    /// Returns <c>true</c> when the caller must pair this call with
    /// <see cref="EndPR201PlacementRead"/>.
    /// </summary>
    internal bool TryBeginPR201PlacementRead(object prayerTarget)
    {
        if (prayerTarget == null)
            return false;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR201Id, out Binding binding)
            || binding.Gate != GateKind.PR201PortalRuntime
            || binding.PR201PortalOverride == null
            || !binding.PR201PortalOverride.HasPlacementValue)
        {
            return false;
        }
        if (!ReferenceEquals(binding.ItemTarget, prayerTarget) || binding.PR201PlacementDepth > 0)
            return false;

        if (!_host.IsTargetAlive(prayerTarget))
        {
            ForgetForRecreatedTarget(binding);
            RecordPending(
                PrayerRuntimeGates.PR201Id,
                PrayerRuntimeGates.PR201PortalRuntimeState,
                $"Prayer runtime state for `{PrayerRuntimeGates.PR201Id}` " +
                $"({PrayerRuntimeGates.PR201PortalRuntimeState}) could not project its placement " +
                "offsets: the patched Prayer target is destroyed or unreachable; runtime result is pending.");
            return false;
        }

        if (binding.OriginalPR201Placement == null)
            binding.OriginalPR201Placement = _host.ReadPR201PlacementState(prayerTarget);

        PR201PlacementFields fields = PR201PlacementFields.None;
        PR201PlacementState effective = binding.OriginalPR201Placement.Copy();
        if (binding.PR201PortalOverride.VerticalOffset.HasValue)
        {
            fields |= PR201PlacementFields.VerticalOffset;
            effective.VerticalOffset = binding.PR201PortalOverride.VerticalOffset.Value;
        }
        if (binding.PR201PortalOverride.HorizontalOffset.HasValue)
        {
            fields |= PR201PlacementFields.HorizontalOffset;
            effective.HorizontalOffset = binding.PR201PortalOverride.HorizontalOffset.Value;
        }
        if (fields == PR201PlacementFields.None)
            return false;

        _host.WritePR201PlacementState(prayerTarget, effective, fields);
        binding.PR201PlacementDepth = 1;
        binding.PR201PlacementMask = fields;
        _pr201PlacementScopes.Push(binding);
        return true;
    }

    /// <summary>
    /// Ends one placement projection and restores the captured offsets even when the native
    /// method is unwinding on an exception. A target lost before restoration is diagnosed.
    /// </summary>
    internal void EndPR201PlacementRead()
    {
        if (_pr201PlacementScopes.Count == 0)
            return;

        Binding binding = _pr201PlacementScopes.Pop();
        if (binding.PR201PlacementDepth == 0)
            return;

        PR201PlacementFields fields = binding.PR201PlacementMask;
        binding.PR201PlacementDepth = 0;
        binding.PR201PlacementMask = PR201PlacementFields.None;
        if (_host.IsTargetAlive(binding.ItemTarget))
        {
            _host.RestorePR201PlacementState(
                binding.ItemTarget,
                binding.OriginalPR201Placement,
                fields);
            return;
        }

        bool stillPublished = _bindings.TryGetValue(binding.NativePrayerId, out Binding current)
            && ReferenceEquals(current, binding);
        if (stillPublished)
            ForgetForRecreatedTarget(binding);
        RecordPending(
            PrayerRuntimeGates.PR201Id,
            PrayerRuntimeGates.PR201PortalRuntimeState,
            $"Prayer runtime state for `{PrayerRuntimeGates.PR201Id}` " +
            $"({PrayerRuntimeGates.PR201PortalRuntimeState}) could not restore its transient " +
            "placement offsets: the Prayer target is destroyed or unreachable; runtime result is pending.");
    }

    private PrayerRuntimeApplyResult AcquirePR203TrapLoop(
        object owner,
        object target,
        string nativeId,
        PR203PrayerRuntimeTuning tuning)
    {
        if (!ValidatePR203TrapLoopInput(nativeId, "numPulses", tuning.numPulses)
            || !ValidatePR203TrapLoopInput(nativeId, "waitTimeToShowEachTrap", tuning.waitTimeToShowEachTrap)
            || !ValidatePR203TrapLoopInput(nativeId, "lightningChargeLapse", tuning.lightningChargeLapse)
            || !ValidatePR203TrapLoopInput(nativeId, "waitTimeBetweenPulses", tuning.waitTimeBetweenPulses)
            || !ValidatePR203TrapLoopInput(nativeId, "waitTimeToHideEachTrap", tuning.waitTimeToHideEachTrap)
            || !ValidatePR203TrapLoopInput(nativeId, "baseLightningDamage", tuning.baseLightningDamage)
            || !ValidatePR203TrapLoopInput(nativeId, "effectTimeToPulsesRatio", tuning.effectTimeToPulsesRatio))
        {
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        var overrides = new PR203TrapLoopOverride
        {
            NumPulses = tuning.numPulses,
            WaitTimeToShowEachTrap = tuning.waitTimeToShowEachTrap,
            LightningChargeLapse = tuning.lightningChargeLapse,
            WaitTimeBetweenPulses = tuning.waitTimeBetweenPulses,
            WaitTimeToHideEachTrap = tuning.waitTimeToHideEachTrap,
            BaseLightningDamage = tuning.baseLightningDamage,
            EffectTimeToPulsesRatio = tuning.effectTimeToPulsesRatio,
        };

        if (_bindings.TryGetValue(nativeId, out Binding existing))
        {
            if (!ReferenceEquals(existing.Owner, owner) || existing.Gate != GateKind.PR203TrapLoop)
            {
                Reject(
                    $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                    $"{PrayerRuntimeGates.PR203TrapLoopState} is already owned by another active patch; " +
                    "the existing override stays published.");
                return PrayerRuntimeApplyResult.RejectedResult;
            }

            if (ReferenceEquals(existing.ItemTarget, target))
            {
                if (!_host.IsTargetAlive(target))
                {
                    ForgetForRecreatedTarget(existing);
                    string lostDiagnostic =
                        $"Prayer runtime state for `{nativeId}` ({PrayerRuntimeGates.PR203TrapLoopState}) " +
                        "could not be kept active: the patched Prayer target is destroyed or " +
                        "replaced; runtime result is pending.";
                    RecordPending(nativeId, PrayerRuntimeGates.PR203TrapLoopState, lostDiagnostic);
                    return PrayerRuntimeApplyResult.RuntimePendingResult;
                }

                if (existing.PR203TrapLoopOverride.SameAs(overrides))
                    return PrayerRuntimeApplyResult.AlreadyAppliedResult;

                // Captured loop owners keep their previously applied values until the next native
                // PR203 OnApplyEffect passes through SynchronizePR203TrapLoop.
                existing.PR203TrapLoopOverride = overrides;
                return PrayerRuntimeApplyResult.PublishedResult;
            }

            ForgetForRecreatedTarget(existing);
        }

        if (!_host.IsTargetAlive(target))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: the Prayer target is " +
                "destroyed or unreachable.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        // No state is captured here: PR203ElmFireLoopEffect components live on the Prayer item,
        // so each loop owner is captured on its first native OnApplyEffect while this publication
        // is active.
        _bindings[nativeId] = new Binding(
            owner,
            nativeId,
            target,
            GateKind.PR203TrapLoop,
            null,
            0f,
            null,
            null,
            null,
            pr203TrapLoopOverride: overrides);
        return PrayerRuntimeApplyResult.PublishedResult;
    }

    private bool ValidatePR203TrapLoopInput(string nativeId, string fieldName, float? value)
    {
        if (!value.HasValue || PrayerRuntimeGates.IsValidPR203TrapLoopInput(value.Value))
            return true;

        Reject(
            $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
            $"{PrayerRuntimeGates.PR203TrapLoopState} `{fieldName}` value " +
            $"`{PrayerRuntimeGates.FormatPR203TrapLoopInput(value.Value)}` " +
            "must be a finite, non-negative number.");
        return false;
    }

    private bool ValidatePR203TrapLoopInput(string nativeId, string fieldName, int? value)
    {
        if (!value.HasValue || PrayerRuntimeGates.IsValidPR203TrapLoopInteger(value.Value))
            return true;

        Reject(
            $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
            $"{PrayerRuntimeGates.PR203TrapLoopState} `{fieldName}` value " +
            $"`{value.Value.ToString(CultureInfo.InvariantCulture)}` " +
            "must be a non-negative integer.");
        return false;
    }

    /// <summary>
    /// Native PR203 hook invoked immediately before <c>PR203ElmFireLoopEffect.OnApplyEffect</c>
    /// reads its serialized inputs and starts the native trap-loop coroutine. The first
    /// observation of a live loop owner owned by the bound Prayer captures its native inputs before
    /// any write; changed published values are applied at the next native apply. Loop owners owned
    /// by another Prayer, unowned handles and unpatched runs are left untouched. Only the seven
    /// typed inputs are written: the readonly trap count, the native coroutine and the global
    /// Prayer duration and strength attributes are never modified or replayed.
    /// </summary>
    internal bool SynchronizePR203TrapLoop(object loopOwner)
    {
        if (loopOwner == null)
            return false;
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR203Id, out Binding binding)
            || binding.Gate != GateKind.PR203TrapLoop)
        {
            return false;
        }

        if (!_host.IsPR203TrapLoopAlive(loopOwner))
        {
            if (_pr203TrapLoopOwners.Remove(loopOwner, out GeneratedOwnerLedger<PR203TrapLoopState>.Entry lost)
                && ReferenceEquals(lost.Publication, binding))
            {
                RecordPending(
                    PrayerRuntimeGates.PR203Id,
                    PrayerRuntimeGates.PR203TrapLoopState,
                    $"Prayer runtime state for `{PrayerRuntimeGates.PR203Id}` " +
                    $"({PrayerRuntimeGates.PR203TrapLoopState}) could not be kept active: " +
                    "a PR203 trap-loop owner is destroyed, replaced, or unreachable; " +
                    "runtime result is pending.");
            }
            return false;
        }

        if (!_pr203TrapLoopOwners.TryGet(loopOwner, out GeneratedOwnerLedger<PR203TrapLoopState>.Entry entry))
        {
            if (!_host.IsPR203TrapLoopOwnedBy(loopOwner, binding.ItemTarget))
                return false;

            PR203TrapLoopState original = _host.ReadPR203TrapLoopState(loopOwner);
            entry = _pr203TrapLoopOwners.Bind(binding, loopOwner, original);
        }
        else if (!ReferenceEquals(entry.Publication, binding))
        {
            // A publication always releases its captured owners; keep this guard so a stale
            // capture can never be mistaken for the current publication's original.
            return false;
        }

        PR203TrapLoopOverride overrides = binding.PR203TrapLoopOverride;
        PR203TrapLoopState desired = ComposePR203TrapLoopState(entry.Original, overrides);
        PR203TrapLoopFields fields = DiffPR203TrapLoopState(entry.Applied, desired);
        if (fields != PR203TrapLoopFields.None)
        {
            _host.WritePR203TrapLoopState(loopOwner, desired, fields);
            entry.Applied = MergePR203TrapLoopState(entry.Applied, desired, fields);
            entry.DirtyFields = UpdatePR203DirtyFields(
                entry.DirtyFields,
                entry.Original,
                desired,
                fields);
        }
        return true;
    }

    private static PR203TrapLoopState MergePR203TrapLoopState(
        PR203TrapLoopState applied,
        PR203TrapLoopState desired,
        PR203TrapLoopFields fields)
    {
        PR203TrapLoopState merged = applied.Copy();
        if ((fields & PR203TrapLoopFields.NumPulses) != 0)
            merged.NumPulses = desired.NumPulses;
        if ((fields & PR203TrapLoopFields.WaitTimeToShowEachTrap) != 0)
            merged.WaitTimeToShowEachTrap = desired.WaitTimeToShowEachTrap;
        if ((fields & PR203TrapLoopFields.LightningChargeLapse) != 0)
            merged.LightningChargeLapse = desired.LightningChargeLapse;
        if ((fields & PR203TrapLoopFields.WaitTimeBetweenPulses) != 0)
            merged.WaitTimeBetweenPulses = desired.WaitTimeBetweenPulses;
        if ((fields & PR203TrapLoopFields.WaitTimeToHideEachTrap) != 0)
            merged.WaitTimeToHideEachTrap = desired.WaitTimeToHideEachTrap;
        if ((fields & PR203TrapLoopFields.BaseLightningDamage) != 0)
            merged.BaseLightningDamage = desired.BaseLightningDamage;
        if ((fields & PR203TrapLoopFields.EffectTimeToPulsesRatio) != 0)
            merged.EffectTimeToPulsesRatio = desired.EffectTimeToPulsesRatio;
        return merged;
    }

    private static PR203TrapLoopState ComposePR203TrapLoopState(
        PR203TrapLoopState original,
        PR203TrapLoopOverride overrides)
    {
        PR203TrapLoopState desired = original.Copy();
        if (overrides.NumPulses.HasValue)
            desired.NumPulses = overrides.NumPulses.Value;
        if (overrides.WaitTimeToShowEachTrap.HasValue)
            desired.WaitTimeToShowEachTrap = overrides.WaitTimeToShowEachTrap.Value;
        if (overrides.LightningChargeLapse.HasValue)
            desired.LightningChargeLapse = overrides.LightningChargeLapse.Value;
        if (overrides.WaitTimeBetweenPulses.HasValue)
            desired.WaitTimeBetweenPulses = overrides.WaitTimeBetweenPulses.Value;
        if (overrides.WaitTimeToHideEachTrap.HasValue)
            desired.WaitTimeToHideEachTrap = overrides.WaitTimeToHideEachTrap.Value;
        if (overrides.BaseLightningDamage.HasValue)
            desired.BaseLightningDamage = overrides.BaseLightningDamage.Value;
        if (overrides.EffectTimeToPulsesRatio.HasValue)
            desired.EffectTimeToPulsesRatio = overrides.EffectTimeToPulsesRatio.Value;
        return desired;
    }

    private static PR203TrapLoopFields DiffPR203TrapLoopState(
        PR203TrapLoopState applied,
        PR203TrapLoopState desired)
    {
        PR203TrapLoopFields fields = PR203TrapLoopFields.None;
        if (applied.NumPulses != desired.NumPulses)
            fields |= PR203TrapLoopFields.NumPulses;
        if (applied.WaitTimeToShowEachTrap != desired.WaitTimeToShowEachTrap)
            fields |= PR203TrapLoopFields.WaitTimeToShowEachTrap;
        if (applied.LightningChargeLapse != desired.LightningChargeLapse)
            fields |= PR203TrapLoopFields.LightningChargeLapse;
        if (applied.WaitTimeBetweenPulses != desired.WaitTimeBetweenPulses)
            fields |= PR203TrapLoopFields.WaitTimeBetweenPulses;
        if (applied.WaitTimeToHideEachTrap != desired.WaitTimeToHideEachTrap)
            fields |= PR203TrapLoopFields.WaitTimeToHideEachTrap;
        if (applied.BaseLightningDamage != desired.BaseLightningDamage)
            fields |= PR203TrapLoopFields.BaseLightningDamage;
        if (applied.EffectTimeToPulsesRatio != desired.EffectTimeToPulsesRatio)
            fields |= PR203TrapLoopFields.EffectTimeToPulsesRatio;
        return fields;
    }

    private static int UpdatePR203DirtyFields(
        int dirtyFields,
        PR203TrapLoopState original,
        PR203TrapLoopState desired,
        PR203TrapLoopFields changed)
    {
        if ((changed & PR203TrapLoopFields.NumPulses) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR203TrapLoopFields.NumPulses, original.NumPulses != desired.NumPulses);
        if ((changed & PR203TrapLoopFields.WaitTimeToShowEachTrap) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR203TrapLoopFields.WaitTimeToShowEachTrap, original.WaitTimeToShowEachTrap != desired.WaitTimeToShowEachTrap);
        if ((changed & PR203TrapLoopFields.LightningChargeLapse) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR203TrapLoopFields.LightningChargeLapse, original.LightningChargeLapse != desired.LightningChargeLapse);
        if ((changed & PR203TrapLoopFields.WaitTimeBetweenPulses) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR203TrapLoopFields.WaitTimeBetweenPulses, original.WaitTimeBetweenPulses != desired.WaitTimeBetweenPulses);
        if ((changed & PR203TrapLoopFields.WaitTimeToHideEachTrap) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR203TrapLoopFields.WaitTimeToHideEachTrap, original.WaitTimeToHideEachTrap != desired.WaitTimeToHideEachTrap);
        if ((changed & PR203TrapLoopFields.BaseLightningDamage) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR203TrapLoopFields.BaseLightningDamage, original.BaseLightningDamage != desired.BaseLightningDamage);
        if ((changed & PR203TrapLoopFields.EffectTimeToPulsesRatio) != 0)
            dirtyFields = SetDirtyBit(dirtyFields, (int)PR203TrapLoopFields.EffectTimeToPulsesRatio, original.EffectTimeToPulsesRatio != desired.EffectTimeToPulsesRatio);
        return dirtyFields;
    }

    private PrayerRuntimeApplyResult AcquireBooleanGate(
        object owner,
        object target,
        string nativeId,
        GateKind gate,
        bool value)
    {
        if (_bindings.TryGetValue(nativeId, out Binding existing))
        {
            if (!ReferenceEquals(existing.Owner, owner))
            {
                Reject(
                    $"Rejecting Prayer runtime tuning on `{nativeId}`: " +
                    $"{StateName(gate)} is already owned by another active patch; " +
                    "the existing override stays published.");
                return PrayerRuntimeApplyResult.RejectedResult;
            }

            if (ReferenceEquals(existing.ItemTarget, target))
            {
                if (gate == GateKind.PR201UnequipPortalDisposal
                    && existing.Gate == GateKind.PR201PortalRuntime)
                {
                    if (!_host.IsTargetAlive(target))
                    {
                        ForgetForRecreatedTarget(existing);
                        Reject(
                            $"Rejecting Prayer runtime tuning on `{nativeId}`: the Prayer target is " +
                            "destroyed or unreachable.");
                        return PrayerRuntimeApplyResult.RejectedResult;
                    }

                    PR201PortalOverride retained = existing.PR201PortalOverride;
                    if (existing.PR201UnequipPortalDisposalOverride == value
                        && retained != null
                        && !retained.HasAnyValue)
                        return PrayerRuntimeApplyResult.AlreadyAppliedResult;

                    // This acquisition carries the complete PR201 section and no numeric value:
                    // clear every numeric override while retaining the captured owners so dirty
                    // native fields are reconciled on their next native read or on release.
                    existing.PR201PortalOverride = new PR201PortalOverride();
                    existing.PR201UnequipPortalDisposalOverride = value;
                    return PrayerRuntimeApplyResult.PublishedResult;
                }

                if (existing.Gate != gate)
                    return PrayerRuntimeApplyResult.RejectedResult;

                if (!_host.IsTargetAlive(target))
                {
                    ForgetForRecreatedTarget(existing);
                    Reject(
                        $"Rejecting Prayer runtime tuning on `{nativeId}`: the Prayer target is " +
                        "destroyed or unreachable.");
                    return PrayerRuntimeApplyResult.RejectedResult;
                }

                bool? current = gate == GateKind.PR201UnequipPortalDisposal
                    ? existing.PR201UnequipPortalDisposalOverride
                    : existing.PR202GrabSuppressionOverride;
                if (current == value)
                    return PrayerRuntimeApplyResult.AlreadyAppliedResult;

                if (gate == GateKind.PR201UnequipPortalDisposal)
                    existing.PR201UnequipPortalDisposalOverride = value;
                else
                    existing.PR202GrabSuppressionOverride = value;
                return PrayerRuntimeApplyResult.PublishedResult;
            }

            ForgetForRecreatedTarget(existing);
        }

        if (!_host.IsTargetAlive(target))
        {
            Reject(
                $"Rejecting Prayer runtime tuning on `{nativeId}`: the Prayer target is " +
                "destroyed or unreachable.");
            return PrayerRuntimeApplyResult.RejectedResult;
        }

        // Boolean gates carry no captured live state: publishing is the whole effect.
        _bindings[nativeId] = new Binding(
            owner,
            nativeId,
            target,
            gate,
            null,
            0f,
            null,
            gate == GateKind.PR201UnequipPortalDisposal ? (bool?)value : null,
            gate == GateKind.PR202GrabSuppression ? (bool?)value : null);
        return PrayerRuntimeApplyResult.PublishedResult;
    }

    /// <summary>
    /// Removes this owner's stale ownership when its item target was recreated. The old target
    /// is not restored; the new apply captures the new target. A lost previous controller is
    /// diagnosed rather than treated as restored.
    /// </summary>
    internal void ForgetForRecreatedTarget(object owner)
    {
        Binding binding = FindByOwner(owner);
        if (binding == null)
            return;

        ForgetForRecreatedTarget(binding);
    }

    /// <summary>
    /// Stops publishing this owner's override, then restores the captured live field on the
    /// native main thread. A destroyed, replaced, or unreachable target or controller produces a
    /// concrete runtime-pending diagnostic instead of a fabricated restoration.
    /// </summary>
    internal PrayerRuntimeReleaseResult Release(object owner, bool targetReachable = true)
    {
        Binding binding = FindByOwner(owner);
        if (binding == null)
            return PrayerRuntimeReleaseResult.NotHeldResult;

        // Remove the published override before touching the field: future reads must stop
        // through the gate first, even if the native field still holds a transient value.
        _bindings.Remove(binding.NativePrayerId);
        binding.ScopeDepth = 0;

        if (binding.Gate == GateKind.PR08ShieldSystem)
            return ReleasePR08ShieldSystemOwners(binding, recreatedTarget: false);

        if (binding.Gate == GateKind.PR203TrapLoop)
            return ReleasePR203TrapLoopOwners(binding, recreatedTarget: false);

        if (binding.Gate == GateKind.PR101Guardian)
            return ReleasePR101GuardianOwners(binding, recreatedTarget: false);

        if (binding.Gate == GateKind.PR05CherubSystem)
            return ReleasePR05CherubSystemOwners(binding, recreatedTarget: false);

        if (binding.Gate == GateKind.PR201PortalRuntime)
            return ReleasePR201PortalRuntime(binding, targetReachable, recreatedTarget: false);

        if (binding.Gate == GateKind.PR15ToxicCloud)
            return ReleasePR15ToxicCloudOwners(
                binding,
                recreatedTarget: false,
                targetReachable: targetReachable);

        if (binding.Gate == GateKind.PR03BeamArea)
            return ReleasePR03BeamAreaOwners(binding, recreatedTarget: false);

        if (binding.Gate == GateKind.PR12DelayDecay)
            return PrayerRuntimeReleaseResult.RestoredResult;

        if (binding.Gate == GateKind.PR07MultishotTuning)
            return ReleasePR07MultishotTuning(binding);

        if (binding.Gate == GateKind.PR14Projectile)
            return ReleasePR14ProjectileOwners(binding, recreatedTarget: false);

        if (binding.Gate == GateKind.PR09GeneratedArea)
            return ReleasePR09GeneratedAreaOwners(binding, recreatedTarget: false);

        if (binding.Gate != GateKind.PR04EquippedSwordDrain)
            return PrayerRuntimeReleaseResult.RestoredResult;

        bool targetLive = targetReachable && _host.IsTargetAlive(binding.ItemTarget);
        bool controllerLive = _host.IsControllerAlive(binding.Controller);
        if (!controllerLive)
        {
            string diagnostic =
                $"Prayer runtime state for `{binding.NativePrayerId}` " +
                $"({PrayerRuntimeGates.PR04DrainState}) could not be restored: the live " +
                "equipped-sword controller is destroyed, replaced, or unreachable; " +
                "runtime result is pending.";
            RecordPending(binding.NativePrayerId, diagnostic);
            return PrayerRuntimeReleaseResult.PendingResult(diagnostic);
        }

        _host.WriteEquippedSwordLifeDrain(
            binding.Controller,
            binding.OriginalPR04EquippedSwordLifeDrain);

        if (!targetLive)
        {
            string diagnostic =
                $"Prayer runtime state for `{binding.NativePrayerId}` " +
                $"({PrayerRuntimeGates.PR04DrainState}) could not be fully restored: the " +
                "patched Prayer target is destroyed or replaced; the live field was restored " +
                "to " +
                PrayerRuntimeGates.FormatCoefficient(
                    binding.OriginalPR04EquippedSwordLifeDrain) +
                ", but runtime result is pending.";
            RecordPending(binding.NativePrayerId, diagnostic);
            return PrayerRuntimeReleaseResult.PendingResult(diagnostic);
        }

        return PrayerRuntimeReleaseResult.RestoredResult;
    }

    private PrayerRuntimeReleaseResult ReleasePR201PortalRuntime(
        Binding binding,
        bool targetReachable,
        bool recreatedTarget)
    {
        bool placementPending = false;
        if (binding.PR201PlacementDepth > 0)
        {
            PR201PlacementFields placementFields = binding.PR201PlacementMask;
            binding.PR201PlacementDepth = 0;
            binding.PR201PlacementMask = PR201PlacementFields.None;
            if (targetReachable
                && binding.OriginalPR201Placement != null
                && _host.IsTargetAlive(binding.ItemTarget))
            {
                _host.RestorePR201PlacementState(
                    binding.ItemTarget,
                    binding.OriginalPR201Placement,
                    placementFields);
            }
            else
            {
                placementPending = true;
            }
        }

        List<GeneratedOwnerLedger<PR201PortalState>.Entry> entries =
            _pr201PortalOwners.TakeEntriesFor(binding);
        int lostOwners = 0;
        foreach (GeneratedOwnerLedger<PR201PortalState>.Entry entry in entries)
        {
            if (!_host.IsPR201PortalAlive(entry.GeneratedOwner))
            {
                lostOwners++;
                continue;
            }

            PR201PortalFields dirtyFields = (PR201PortalFields)entry.DirtyFields;
            if (dirtyFields != PR201PortalFields.None)
            {
                _host.RestorePR201PortalState(
                    entry.GeneratedOwner,
                    entry.Original,
                    dirtyFields);
            }
        }

        if (!placementPending && lostOwners == 0)
            return PrayerRuntimeReleaseResult.RestoredResult;

        string carryPrefix = recreatedTarget
            ? "could not be carried to a recreated Prayer target"
            : "could not be fully restored";
        var reasons = new List<string>();
        if (placementPending)
            reasons.Add("the Prayer target is destroyed or unreachable before transient placement offsets could be restored");
        if (lostOwners == 1)
            reasons.Add("one generated portal owner is destroyed, replaced, or unreachable");
        else if (lostOwners > 1)
            reasons.Add($"{lostOwners} generated portal owners are destroyed, replaced, or unreachable");
        string diagnostic =
            $"Prayer runtime state for `{PrayerRuntimeGates.PR201Id}` " +
            $"({PrayerRuntimeGates.PR201PortalRuntimeState}) {carryPrefix}: " +
            string.Join("; ", reasons.ToArray()) + "; runtime result is pending.";
        RecordPending(
            PrayerRuntimeGates.PR201Id,
            PrayerRuntimeGates.PR201PortalRuntimeState,
            diagnostic);
        return PrayerRuntimeReleaseResult.PendingResult(diagnostic);
    }

    private PrayerRuntimeReleaseResult ReleasePR09GeneratedAreaOwners(
        Binding binding,
        bool recreatedTarget)
    {
        List<GeneratedOwnerLedger<PR09GeneratedAreaState>.Entry> entries =
            _pr09GeneratedAreaOwners.TakeEntriesFor(binding);

        int lostOwners = 0;
        foreach (GeneratedOwnerLedger<PR09GeneratedAreaState>.Entry entry in entries)
        {
            if (!_host.IsPR09GeneratedAreaAlive(entry.GeneratedOwner))
            {
                lostOwners++;
                continue;
            }

            PR09GeneratedAreaFields dirtyFields = (PR09GeneratedAreaFields)entry.DirtyFields;
            if (dirtyFields != PR09GeneratedAreaFields.None)
            {
                _host.RestorePR09GeneratedAreaState(
                    entry.GeneratedOwner,
                    entry.Original,
                    dirtyFields);
            }
        }

        if (lostOwners == 0)
            return PrayerRuntimeReleaseResult.RestoredResult;

        string carryPrefix = recreatedTarget
            ? "could not be carried to a recreated Prayer target"
            : "could not be fully restored";
        string lostReason = lostOwners == 1
            ? "one generated storm-area owner is destroyed, replaced, or unreachable"
            : $"{lostOwners} generated storm-area owners are destroyed, replaced, or unreachable";
        string diagnostic =
            $"Prayer runtime state for `{PrayerRuntimeGates.PR09Id}` " +
            $"({PrayerRuntimeGates.PR09GeneratedAreaState}) {carryPrefix}: {lostReason}; " +
            "runtime result is pending.";
        RecordPending(
            PrayerRuntimeGates.PR09Id,
            PrayerRuntimeGates.PR09GeneratedAreaState,
            diagnostic);
        return PrayerRuntimeReleaseResult.PendingResult(diagnostic);
    }

    private PrayerRuntimeReleaseResult ReleasePR08ShieldSystemOwners(
        Binding binding,
        bool recreatedTarget)
    {
        List<GeneratedOwnerLedger<PR08ShieldSystemState>.Entry> entries =
            _pr08ShieldSystemOwners.TakeEntriesFor(binding);

        int lostOwners = 0;
        var lostChildDiagnostics = new List<string>();
        foreach (GeneratedOwnerLedger<PR08ShieldSystemState>.Entry entry in entries)
        {
            if (!_host.IsPR08ShieldSystemAlive(entry.GeneratedOwner))
            {
                lostOwners++;
                continue;
            }

            PR08ShieldSystemFields dirtyFields = (PR08ShieldSystemFields)entry.DirtyFields;
            PR08ShieldSystemFields fieldsToRestore =
                dirtyFields & PR08ShieldSystemFields.SystemFields;
            PR08ShieldSystemOverride overrides = binding.PR08ShieldSystemOverride;
            bool manageChildren = overrides.FirstShieldStrength.HasValue
                || overrides.SecondShieldStrength.HasValue
                || (dirtyFields & PR08ShieldSystemFields.ShieldStrengths) != 0;
            if (manageChildren)
            {
                AddPR08RestorableChildField(
                    entry,
                    0,
                    "first native child",
                    PR08ShieldSystemFields.FirstShieldStrength,
                    dirtyFields,
                    ref fieldsToRestore,
                    lostChildDiagnostics);
                AddPR08RestorableChildField(
                    entry,
                    1,
                    "second native child",
                    PR08ShieldSystemFields.SecondShieldStrength,
                    dirtyFields,
                    ref fieldsToRestore,
                    lostChildDiagnostics);
            }

            if (fieldsToRestore != PR08ShieldSystemFields.None)
            {
                _host.RestorePR08ShieldSystemState(
                    entry.GeneratedOwner,
                    entry.Original,
                    fieldsToRestore);
            }
        }

        if (lostOwners == 0 && lostChildDiagnostics.Count == 0)
            return PrayerRuntimeReleaseResult.RestoredResult;
        if (lostOwners == 0)
            return PrayerRuntimeReleaseResult.PendingResult(lostChildDiagnostics[0]);

        string carryPrefix = recreatedTarget
            ? "could not be carried to a recreated Prayer target"
            : "could not be fully restored";
        string lostReason = lostOwners == 1
            ? "one generated shield-system owner is destroyed, replaced, or unreachable"
            : $"{lostOwners} generated shield-system owners are destroyed, replaced, or unreachable";
        string diagnostic =
            $"Prayer runtime state for `{PrayerRuntimeGates.PR08Id}` " +
            $"({PrayerRuntimeGates.PR08ShieldSystemState}) {carryPrefix}: {lostReason}; " +
            "runtime result is pending.";
        RecordPending(
            PrayerRuntimeGates.PR08Id,
            PrayerRuntimeGates.PR08ShieldSystemState,
            diagnostic);
        return PrayerRuntimeReleaseResult.PendingResult(diagnostic);
    }

    private PrayerRuntimeReleaseResult ReleasePR101GuardianOwners(
        Binding binding,
        bool recreatedTarget)
    {
        List<GeneratedOwnerLedger<PR101GuardianState>.Entry> entries =
            _pr101GuardianOwners.TakeEntriesFor(binding);

        int lostOwners = 0;
        foreach (GeneratedOwnerLedger<PR101GuardianState>.Entry entry in entries)
        {
            if (!_host.IsPR101GuardianAlive(entry.GeneratedOwner))
            {
                lostOwners++;
                continue;
            }

            PR101GuardianFields dirtyFields = (PR101GuardianFields)entry.DirtyFields;
            if (dirtyFields != PR101GuardianFields.None)
            {
                _host.RestorePR101GuardianState(
                    entry.GeneratedOwner,
                    entry.Original,
                    dirtyFields);
            }
        }

        if (lostOwners == 0)
            return PrayerRuntimeReleaseResult.RestoredResult;

        string carryPrefix = recreatedTarget
            ? "could not be carried to a recreated Prayer target"
            : "could not be fully restored";
        string lostReason = lostOwners == 1
            ? "one generated guardian owner is destroyed, replaced, or unreachable"
            : $"{lostOwners} generated guardian owners are destroyed, replaced, or unreachable";
        string diagnostic =
            $"Prayer runtime state for `{PrayerRuntimeGates.PR101Id}` " +
            $"({PrayerRuntimeGates.PR101GuardianState}) {carryPrefix}: {lostReason}; " +
            "runtime result is pending.";
        RecordPending(
            PrayerRuntimeGates.PR101Id,
            PrayerRuntimeGates.PR101GuardianState,
            diagnostic);
        return PrayerRuntimeReleaseResult.PendingResult(diagnostic);
    }

    private PrayerRuntimeReleaseResult ReleasePR15ToxicCloudOwners(
        Binding binding,
        bool recreatedTarget,
        bool targetReachable)
    {
        List<GeneratedOwnerLedger<PR15ToxicCloudEffectState>.Entry> effectEntries =
            _pr15ToxicCloudEffectOwners.TakeEntriesFor(binding);
        List<GeneratedOwnerLedger<PR15GeneratedCloudState>.Entry> cloudEntries =
            _pr15GeneratedCloudOwners.TakeEntriesFor(binding);

        bool targetLive = targetReachable && _host.IsTargetAlive(binding.ItemTarget);
        int lostEffects = 0;
        foreach (GeneratedOwnerLedger<PR15ToxicCloudEffectState>.Entry entry in effectEntries)
        {
            if (!targetLive || !_host.IsPR15ToxicCloudEffectAlive(entry.GeneratedOwner))
            {
                lostEffects++;
                continue;
            }

            PR15ToxicCloudEffectFields dirtyFields =
                (PR15ToxicCloudEffectFields)entry.DirtyFields;
            if (dirtyFields != PR15ToxicCloudEffectFields.None)
            {
                _host.RestorePR15ToxicCloudEffectState(
                    entry.GeneratedOwner,
                    entry.Original,
                    dirtyFields);
            }
        }

        int lostClouds = 0;
        foreach (GeneratedOwnerLedger<PR15GeneratedCloudState>.Entry entry in cloudEntries)
        {
            if (!_host.IsPR15GeneratedCloudAlive(entry.GeneratedOwner))
            {
                lostClouds++;
                continue;
            }

            PR15GeneratedCloudFields dirtyFields =
                (PR15GeneratedCloudFields)entry.DirtyFields;
            if (dirtyFields != PR15GeneratedCloudFields.None)
            {
                _host.RestorePR15GeneratedCloudState(
                    entry.GeneratedOwner,
                    entry.Original,
                    dirtyFields);
            }
        }

        int lostOwners = lostEffects + lostClouds;
        if (lostOwners == 0)
            return PrayerRuntimeReleaseResult.RestoredResult;

        List<string> reasons = new List<string>();
        if (lostEffects == 1)
            reasons.Add("one native PR15 ToxicCloudEffect owner is destroyed, replaced, or unreachable");
        else if (lostEffects > 1)
            reasons.Add($"{lostEffects} native PR15 ToxicCloudEffect owners are destroyed, replaced, or unreachable");

        if (lostClouds == 1)
            reasons.Add("one generated toxic-cloud owner is destroyed, pooled away, replaced, or unreachable");
        else if (lostClouds > 1)
            reasons.Add($"{lostClouds} generated toxic-cloud owners are destroyed, pooled away, replaced, or unreachable");

        string carryPrefix = recreatedTarget
            ? "could not be carried to a recreated Prayer target"
            : "could not be fully restored";
        string diagnostic =
            $"Prayer runtime state for `{PrayerRuntimeGates.PR15Id}` " +
            $"({PrayerRuntimeGates.PR15ToxicCloudState}) {carryPrefix}: " +
            $"{string.Join("; ", reasons.ToArray())}; runtime result is pending.";
        RecordPending(
            PrayerRuntimeGates.PR15Id,
            PrayerRuntimeGates.PR15ToxicCloudState,
            diagnostic);
        return PrayerRuntimeReleaseResult.PendingResult(diagnostic);
    }

    private void AddPR08RestorableChildField(
        GeneratedOwnerLedger<PR08ShieldSystemState>.Entry entry,
        int childIndex,
        string nativePosition,
        PR08ShieldSystemFields bit,
        PR08ShieldSystemFields dirtyFields,
        ref PR08ShieldSystemFields fieldsToRestore,
        List<string> lostChildDiagnostics)
    {
        PR08ShieldChildState original = childIndex == 0
            ? entry.Original.FirstShield
            : entry.Original.SecondShield;
        if (_host.IsPR08ShieldChildAlive(entry.GeneratedOwner, childIndex, original.Owner))
        {
            if ((dirtyFields & bit) != 0)
                fieldsToRestore |= bit;
            return;
        }

        PR08ShieldChildState applied = childIndex == 0
            ? entry.Applied.FirstShield
            : entry.Applied.SecondShield;
        bool alreadyReported = applied.StrengthLost;
        ReportPR08LostShieldChild(applied, childIndex, nativePosition, false);
        string childDiagnostic = PR08LostShieldChildDiagnostic(childIndex, nativePosition);
        if (!alreadyReported)
        {
            RecordPending(
                PrayerRuntimeGates.PR08Id,
                PrayerRuntimeGates.PR08ShieldSystemState,
                childDiagnostic);
        }
        lostChildDiagnostics.Add(childDiagnostic);
    }

    private PrayerRuntimeReleaseResult ReleasePR203TrapLoopOwners(
        Binding binding,
        bool recreatedTarget)
    {
        List<GeneratedOwnerLedger<PR203TrapLoopState>.Entry> entries =
            _pr203TrapLoopOwners.TakeEntriesFor(binding);

        int lostOwners = 0;
        foreach (GeneratedOwnerLedger<PR203TrapLoopState>.Entry entry in entries)
        {
            if (!_host.IsPR203TrapLoopAlive(entry.GeneratedOwner))
            {
                lostOwners++;
                continue;
            }

            PR203TrapLoopFields dirtyFields = (PR203TrapLoopFields)entry.DirtyFields;
            if (dirtyFields != PR203TrapLoopFields.None)
            {
                _host.RestorePR203TrapLoopState(
                    entry.GeneratedOwner,
                    entry.Original,
                    dirtyFields);
            }
        }

        if (lostOwners == 0)
            return PrayerRuntimeReleaseResult.RestoredResult;

        string carryPrefix = recreatedTarget
            ? "could not be carried to a recreated Prayer target"
            : "could not be fully restored";
        string lostReason = lostOwners == 1
            ? "one PR203 trap-loop owner is destroyed, replaced, or unreachable"
            : $"{lostOwners} PR203 trap-loop owners are destroyed, replaced, or unreachable";
        string diagnostic =
            $"Prayer runtime state for `{PrayerRuntimeGates.PR203Id}` " +
            $"({PrayerRuntimeGates.PR203TrapLoopState}) {carryPrefix}: {lostReason}; " +
            "runtime result is pending.";
        RecordPending(
            PrayerRuntimeGates.PR203Id,
            PrayerRuntimeGates.PR203TrapLoopState,
            diagnostic);
        return PrayerRuntimeReleaseResult.PendingResult(diagnostic);
    }

    private PrayerRuntimeReleaseResult ReleasePR03BeamAreaOwners(
        Binding binding,
        bool recreatedTarget)
    {
        List<GeneratedOwnerLedger<PR03BeamAreaState>.Entry> entries =
            _pr03BeamAreaOwners.TakeEntriesFor(binding);

        int lostOwners = 0;
        foreach (GeneratedOwnerLedger<PR03BeamAreaState>.Entry entry in entries)
        {
            if (!_host.IsPR03BeamAreaAlive(entry.GeneratedOwner))
            {
                lostOwners++;
                continue;
            }

            PR03BeamAreaFields dirtyFields = (PR03BeamAreaFields)entry.DirtyFields;
            if (dirtyFields != PR03BeamAreaFields.None)
            {
                _host.RestorePR03BeamAreaState(
                    entry.GeneratedOwner,
                    entry.Original,
                    dirtyFields);
            }
        }

        if (lostOwners == 0)
            return PrayerRuntimeReleaseResult.RestoredResult;

        string carryPrefix = recreatedTarget
            ? "could not be carried to a recreated Prayer target"
            : "could not be fully restored";
        string lostReason = lostOwners == 1
            ? "one generated beam-area owner is destroyed, replaced, or unreachable"
            : $"{lostOwners} generated beam-area owners are destroyed, replaced, or unreachable";
        string diagnostic =
            $"Prayer runtime state for `{PrayerRuntimeGates.PR03Id}` " +
            $"({PrayerRuntimeGates.PR03BeamAreaState}) {carryPrefix}: {lostReason}; " +
            "runtime result is pending.";
        RecordPending(
            PrayerRuntimeGates.PR03Id,
            PrayerRuntimeGates.PR03BeamAreaState,
            diagnostic);
        return PrayerRuntimeReleaseResult.PendingResult(diagnostic);
    }

    private PrayerRuntimeReleaseResult ReleasePR14ProjectileOwners(
        Binding binding,
        bool recreatedTarget)
    {
        List<GeneratedOwnerLedger<PR14ProjectileState>.Entry> entries =
            _pr14ProjectileOwners.TakeEntriesFor(binding);

        int lostOwners = 0;
        foreach (GeneratedOwnerLedger<PR14ProjectileState>.Entry entry in entries)
        {
            if (!_host.IsPR14ProjectileAlive(entry.GeneratedOwner))
            {
                lostOwners++;
                continue;
            }

            PR14ProjectileFields dirtyFields = (PR14ProjectileFields)entry.DirtyFields;
            if (dirtyFields != PR14ProjectileFields.None)
            {
                _host.RestorePR14ProjectileState(
                    entry.GeneratedOwner,
                    entry.Original,
                    dirtyFields);
            }
        }

        if (lostOwners == 0)
            return PrayerRuntimeReleaseResult.RestoredResult;

        string carryPrefix = recreatedTarget
            ? "could not be carried to a recreated Prayer target"
            : "could not be fully restored";
        string lostReason = lostOwners == 1
            ? "one generated projectile owner is destroyed, replaced, or unreachable"
            : $"{lostOwners} generated projectile owners are destroyed, replaced, or unreachable";
        string diagnostic =
            $"Prayer runtime state for `{PrayerRuntimeGates.PR14Id}` " +
            $"({PrayerRuntimeGates.PR14ProjectileState}) {carryPrefix}: {lostReason}; " +
            "runtime result is pending.";
        RecordPending(
            PrayerRuntimeGates.PR14Id,
            PrayerRuntimeGates.PR14ProjectileState,
            diagnostic);
        return PrayerRuntimeReleaseResult.PendingResult(diagnostic);
    }

    /// <summary>
    /// Begins a transient PR04 equipped-sword native read. Returns <c>true</c> when the original
    /// native field was temporarily overridden for this synchronous native branch; the caller
    /// must pair a successful call with <see cref="EndPR04EquippedSwordDrainRead"/>.
    /// </summary>
    internal bool TryBeginPR04EquippedSwordDrainRead()
    {
        if (!_bindings.TryGetValue(PrayerRuntimeGates.PR04Id, out Binding binding))
            return false;
        if (!PrayerRuntimeGates.TryResolvePR04EquippedSwordDrain(
                binding.PR04EquippedSwordLifeDrainOverride,
                out float coefficient))
        {
            return false;
        }

        bool targetLive = _host.IsTargetAlive(binding.ItemTarget);
        bool controllerLive = _host.IsControllerAlive(binding.Controller);
        if (!targetLive || !controllerLive)
        {
            _bindings.Remove(binding.NativePrayerId);
            binding.ScopeDepth = 0;
            string reason = !targetLive
                ? "the patched Prayer target is destroyed or replaced"
                : "the live equipped-sword controller is destroyed, replaced, or unreachable";
            RecordPending(
                binding.NativePrayerId,
                $"Prayer runtime state for `{binding.NativePrayerId}` " +
                $"({PrayerRuntimeGates.PR04DrainState}) could not be applied: {reason}; " +
                "runtime result is pending.");
            return false;
        }

        if (binding.ScopeDepth == 0)
        {
            _host.WriteEquippedSwordLifeDrain(binding.Controller, coefficient);
        }
        binding.ScopeDepth++;
        _readScopes.Push(binding);
        return true;
    }

    /// <summary>
    /// Ends the transient PR04 equipped-sword native read and restores the captured original
    /// field before any other consumer can observe the override.
    /// </summary>
    internal void EndPR04EquippedSwordDrainRead()
    {
        if (_readScopes.Count == 0)
            return;

        Binding binding = _readScopes.Pop();
        if (binding.ScopeDepth > 0)
            binding.ScopeDepth--;
        if (binding.ScopeDepth > 0)
            return;

        if (!_bindings.TryGetValue(binding.NativePrayerId, out Binding current)
            || !ReferenceEquals(current, binding))
        {
            // Release already removed the override and restored the field.
            return;
        }

        if (!_host.IsControllerAlive(binding.Controller))
        {
            _bindings.Remove(binding.NativePrayerId);
            RecordPending(
                binding.NativePrayerId,
                $"Prayer runtime state for `{binding.NativePrayerId}` " +
                $"({PrayerRuntimeGates.PR04DrainState}) could not be restored after the " +
                "native read: the live equipped-sword controller is destroyed, replaced, or " +
                "unreachable; runtime result is pending.");
            return;
        }

        _host.WriteEquippedSwordLifeDrain(
            binding.Controller,
            binding.OriginalPR04EquippedSwordLifeDrain);
    }

    private PrayerRuntimeReleaseResult ReleasePR07(object owner)
    {
        PR07Binding binding = _pr07Binding;
        if (binding == null)
            return PrayerRuntimeReleaseResult.NotHeldResult;
        bool ownedByTuning = binding.TuningOwner != null
            && ReferenceEquals(binding.TuningOwner, owner);
        bool ownedByRoute = binding.TuningOwner == null
            && binding.RouteOwner != null
            && ReferenceEquals(binding.RouteOwner, owner);
        if (!ownedByTuning && !ownedByRoute)
        {
            if (binding.TuningOwner == null
                || binding.RouteOwner == null
                || !ReferenceEquals(binding.RouteOwner, owner))
            {
                return PrayerRuntimeReleaseResult.NotHeldResult;
            }

            if (!_bindings.TryGetValue(PrayerRuntimeGates.PR07Id, out Binding tuningBinding))
                return PrayerRuntimeReleaseResult.NotHeldResult;

            return DropPR07RouteContribution(owner, tuningBinding)
                ? PrayerRuntimeReleaseResult.RestoredResult
                : PrayerRuntimeReleaseResult.NotHeldResult;
        }

        // Stop publishing before touching the field: no future native shot may observe the
        // override once the patch is deactivated or reverted.
        _pr07Binding = null;

        if (binding.ScopeDepth > 0)
        {
            // The controller still holds the projected values while the native shot reads them.
            // The open scope restores the capture when that native read ends; restoring here
            // would race the still-running native work.
            AddDeferred(_pr07DeferredRestorations, binding);
            return PrayerRuntimeReleaseResult.DeferredRestoreResult;
        }

        if (!_host.IsPR07MultishotControllerAlive(binding.Controller))
        {
            binding.Lost = true;
            string diagnostic =
                $"Prayer runtime state for `{PrayerRuntimeGates.PR07Id}` " +
                $"({PrayerRuntimeGates.PR07MultishotState}) could not be restored: the live " +
                "multishot attack controller is destroyed, replaced, or unreachable; runtime " +
                "result is pending.";
            RecordPending(
                PrayerRuntimeGates.PR07Id,
                PrayerRuntimeGates.PR07MultishotState,
                diagnostic);
            return PrayerRuntimeReleaseResult.PendingResult(diagnostic);
        }

        // Between scopes the controller already holds the captured originals, so there is no
        // transient write left to undo.
        return PrayerRuntimeReleaseResult.RestoredResult;
    }

    private bool DropPR07RouteContribution(object owner, Binding tuningBinding)
    {
        PR07Binding binding = _pr07Binding;
        if (binding == null
            || binding.TuningOwner == null
            || binding.RouteOwner == null
            || !ReferenceEquals(binding.RouteOwner, owner)
            || tuningBinding == null
            || tuningBinding.Gate != GateKind.PR07MultishotTuning
            || !ReferenceEquals(binding.TuningOwner, tuningBinding.Owner))
        {
            return false;
        }

        // The route and tuning were published by different owners. Removing the route only
        // drops its contribution and keeps the typed tuning active on the same canonical capture;
        // the tuning owner alone releases the paired binding.
        binding.RouteOwner = null;
        binding.RouteOverrides = null;
        binding.Overrides = ComposePR07Multishot(
            null,
            tuningBinding.PR07MultishotTuningOverride);
        return true;
    }

    private PrayerRuntimeReleaseResult ReleasePR07MultishotTuning(Binding binding)
    {
        PrayerRuntimeReleaseResult route = ReleasePR07(binding.Owner);
        return route.HadBinding ? route : PrayerRuntimeReleaseResult.RestoredResult;
    }

    private PrayerRuntimeReleaseResult ReleasePR09(object owner)
    {
        PR09Binding binding = _pr09Binding;
        if (binding == null || !ReferenceEquals(binding.Owner, owner))
            return PrayerRuntimeReleaseResult.NotHeldResult;

        _pr09Binding = null;

        if (binding.ScopeDepth > 0)
        {
            AddDeferred(_pr09DeferredRestorations, binding);
            return PrayerRuntimeReleaseResult.DeferredRestoreResult;
        }

        if (!_host.IsPR09StormControllerAlive(binding.Controller))
        {
            binding.Lost = true;
            string diagnostic =
                $"Prayer runtime state for `{PrayerRuntimeGates.PR09Id}` " +
                $"({PrayerRuntimeGates.PR09StormState}) could not be restored: the live storm " +
                "attack controller is destroyed, replaced, or unreachable; runtime result is " +
                "pending.";
            RecordPending(
                PrayerRuntimeGates.PR09Id,
                PrayerRuntimeGates.PR09StormState,
                diagnostic);
            return PrayerRuntimeReleaseResult.PendingResult(diagnostic);
        }

        return PrayerRuntimeReleaseResult.RestoredResult;
    }

    private void ReportPR09PoolReachIfNeeded(PR09Binding binding)
    {
        int derived = binding.Overrides.DerivedPoolSize;
        if (binding.ReportedDerivedPoolSize == derived)
            return;

        binding.ReportedDerivedPoolSize = derived;
        int native = _host.ReadPR09StormPoolSize(binding.Controller);
        if (derived == native)
            return;

        Reject(
            $"Prayer runtime state for `{PrayerRuntimeGates.PR09Id}` " +
            $"({PrayerRuntimeGates.PR09StormState}): derived lightning-bolt pool size `{derived}` " +
            $"is not applied at runtime; the live storm controller created its pool in OnStart " +
            $"with `{native}`. Pool sizing is structural and cannot be isolated without changing " +
            "the pool domain, so this field does not meet runtime-effective reach and is " +
            "escalated instead of being written globally.");
    }

    private static void AddDeferred<TBinding>(List<TBinding> deferred, TBinding binding)
        where TBinding : class
    {
        if (!deferred.Contains(binding))
            deferred.Add(binding);
    }

    private static void RemoveDeferred<TBinding>(List<TBinding> deferred, TBinding binding)
        where TBinding : class
    {
        deferred.Remove(binding);
    }

    private void ForgetForRecreatedTarget(Binding binding)
    {
        _bindings.Remove(binding.NativePrayerId);
        bool hadOpenReadScope = binding.ScopeDepth > 0;
        binding.ScopeDepth = 0;

        if (binding.Gate == GateKind.PR08ShieldSystem)
        {
            ReleasePR08ShieldSystemOwners(binding, recreatedTarget: true);
            return;
        }

        if (binding.Gate == GateKind.PR203TrapLoop)
        {
            ReleasePR203TrapLoopOwners(binding, recreatedTarget: true);
            return;
        }

        if (binding.Gate == GateKind.PR101Guardian)
        {
            ReleasePR101GuardianOwners(binding, recreatedTarget: true);
        }

        if (binding.Gate == GateKind.PR05CherubSystem)
        {
            ReleasePR05CherubSystemOwners(binding, recreatedTarget: true);
            return;
        }

        if (binding.Gate == GateKind.PR201PortalRuntime)
        {
            ReleasePR201PortalRuntime(binding, targetReachable: true, recreatedTarget: true);
            return;
        }

        if (binding.Gate == GateKind.PR15ToxicCloud)
        {
            ReleasePR15ToxicCloudOwners(
                binding,
                recreatedTarget: true,
                targetReachable: false);
            return;
        }

        if (binding.Gate == GateKind.PR03BeamArea)
        {
            ReleasePR03BeamAreaOwners(binding, recreatedTarget: true);
            return;
        }

        if (binding.Gate == GateKind.PR07MultishotTuning)
        {
            ReleasePR07MultishotTuning(binding);
            return;
        }

        if (binding.Gate == GateKind.PR14Projectile)
        {
            ReleasePR14ProjectileOwners(binding, recreatedTarget: true);
            return;
        }

        if (binding.Gate == GateKind.PR09GeneratedArea)
        {
            ReleasePR09GeneratedAreaOwners(binding, recreatedTarget: true);
            return;
        }

        if (binding.Gate != GateKind.PR04EquippedSwordDrain)
            return;

        if (hadOpenReadScope && _host.IsControllerAlive(binding.Controller))
        {
            _host.WriteEquippedSwordLifeDrain(
                binding.Controller,
                binding.OriginalPR04EquippedSwordLifeDrain);
        }

        if (!_host.IsControllerAlive(binding.Controller))
        {
            RecordPending(
                binding.NativePrayerId,
                $"Prayer runtime state for `{binding.NativePrayerId}` " +
                $"({PrayerRuntimeGates.PR04DrainState}) could not be carried to a recreated " +
                "Prayer target: the previous equipped-sword controller is destroyed, replaced, " +
                "or unreachable; runtime result is pending.");
        }
    }

    private Binding FindByOwner(object owner)
    {
        if (owner == null)
            return null;

        foreach (KeyValuePair<string, Binding> pair in _bindings)
        {
            if (ReferenceEquals(pair.Value.Owner, owner))
                return pair.Value;
        }
        return null;
    }

    private void Reject(string diagnostic)
    {
        _host.ReportDiagnostic(diagnostic);
    }

    private void RecordPending(string prayerId, string diagnostic)
    {
        RecordPending(prayerId, PrayerRuntimeGates.PR04DrainState, diagnostic);
    }

    private void RecordPending(string prayerId, string state, string diagnostic)
    {
        _pendingRestorations.Add($"{prayerId}: {state}");
        _host.ReportDiagnostic(diagnostic);
    }

    private static string StateName(GateKind gate)
    {
        switch (gate)
        {
            case GateKind.PR201UnequipPortalDisposal:
                return PrayerRuntimeGates.PR201UnequipDisposalState;
            case GateKind.PR202GrabSuppression:
                return PrayerRuntimeGates.PR202GrabSuppressionState;
            case GateKind.PR08ShieldSystem:
                return PrayerRuntimeGates.PR08ShieldSystemState;
            case GateKind.PR101Guardian:
                return PrayerRuntimeGates.PR101GuardianState;
            case GateKind.PR05CherubSystem:
                return PrayerRuntimeGates.PR05CherubSystemState;
            case GateKind.PR201PortalRuntime:
                return PrayerRuntimeGates.PR201PortalRuntimeState;
            case GateKind.PR15ToxicCloud:
                return PrayerRuntimeGates.PR15ToxicCloudState;
            case GateKind.PR203TrapLoop:
                return PrayerRuntimeGates.PR203TrapLoopState;
            case GateKind.PR03BeamArea:
                return PrayerRuntimeGates.PR03BeamAreaState;
            case GateKind.PR07MultishotTuning:
                return PrayerRuntimeGates.PR07MultishotState;

            case GateKind.PR14Projectile:
                return PrayerRuntimeGates.PR14ProjectileState;

            case GateKind.PR09GeneratedArea:
                return PrayerRuntimeGates.PR09GeneratedAreaState;
            default:
                return PrayerRuntimeGates.PR04DrainState;
        }
    }

    private enum GateKind
    {
        PR04EquippedSwordDrain,
        PR201UnequipPortalDisposal,
        PR202GrabSuppression,
        PR08ShieldSystem,
        PR03BeamArea,
        PR14Projectile,
        PR09GeneratedArea,
        PR101Guardian,
        PR201PortalRuntime,
        PR15ToxicCloud,
        PR05CherubSystem,
        PR203TrapLoop,
        PR12DelayDecay,
        PR07MultishotTuning
    }

    private PrayerEffectReconcileResult RestorePendingParts(
        object effect,
        EffectCleanupRecord record)
    {
        PrayerEffectRestorationPart pending = record.PendingParts;
        string firstFailureDiagnostic = null;
        while (pending != PrayerEffectRestorationPart.None)
        {
            PrayerEffectRestorationPart part = FirstPart(pending);
            pending &= ~part;
            string diagnostic = null;
            bool restored;
            try
            {
                restored = _host.TryRestorePrayerEffectContributionPart(
                    effect,
                    record.Contribution,
                    part,
                    out diagnostic);
            }
            catch (Exception exception)
            {
                restored = false;
                diagnostic =
                    $"Prayer effect residue for `{record.PrayerId}` ({record.Kind}) could not restore " +
                    $"`{part}`: {exception.GetType().Name}: {exception.Message}; runtime result is " +
                    "pending.";
            }
            if (restored)
            {
                record.PendingParts &= ~part;
                record.RestoredParts |= part;
                continue;
            }

            if (string.IsNullOrEmpty(diagnostic))
            {
                diagnostic =
                    $"Prayer effect residue for `{record.PrayerId}` ({record.Kind}) could not restore " +
                    $"`{part}`; nothing was guessed and runtime result is pending.";
            }
            if (firstFailureDiagnostic == null)
                firstFailureDiagnostic = diagnostic;
        }

        if (record.PendingParts == PrayerEffectRestorationPart.None)
        {
            record.Cleaned = true;
            record.LastDiagnostic = null;
            RemovePendingEntry(record);
            return PrayerEffectReconcileResult.ReconciledResult(record.RestoredParts);
        }

        record.LastDiagnostic = firstFailureDiagnostic
            ?? $"Prayer effect residue for `{record.PrayerId}` ({record.Kind}) remains runtime-pending " +
               $"for `{record.PendingParts}`; no additional value was guessed.";
        UpdatePendingEntry(record);
        if (!record.PendingReported)
        {
            record.PendingReported = true;
            _host.ReportDiagnostic(record.LastDiagnostic);
        }
        return PrayerEffectReconcileResult.Pending(record.PendingParts, record.LastDiagnostic);
    }

    private static PrayerEffectRestorationPart FirstPart(PrayerEffectRestorationPart pending)
    {
        int value = (int)pending;
        return (PrayerEffectRestorationPart)(value & -value);
    }

    private void AddPendingEntry(EffectCleanupRecord record)
    {
        UpdatePendingEntry(record);
    }

    private void UpdatePendingEntry(EffectCleanupRecord record)
    {
        string entry =
            $"{record.PrayerId}: prayer-effect residue ({record.Kind}: {record.PendingParts})";
        if (record.PendingEntry == null)
        {
            _pendingRestorations.Add(entry);
            record.PendingEntry = entry;
            return;
        }
        if (string.Equals(record.PendingEntry, entry, StringComparison.Ordinal))
            return;

        int index = _pendingRestorations.IndexOf(record.PendingEntry);
        if (index >= 0)
            _pendingRestorations[index] = entry;
        else
            _pendingRestorations.Add(entry);
        record.PendingEntry = entry;
    }

    private void RemovePendingEntry(EffectCleanupRecord record)
    {
        if (record.PendingEntry == null)
            return;
        _pendingRestorations.Remove(record.PendingEntry);
        record.PendingEntry = null;
    }

    private sealed class Binding
    {
        internal Binding(
            object owner,
            string nativePrayerId,
            object itemTarget,
            GateKind gate,
            object controller,
            float originalPR04EquippedSwordLifeDrain,
            float? pr04EquippedSwordLifeDrainOverride,
            bool? pr201UnequipPortalDisposalOverride,
            bool? pr202GrabSuppressionOverride,
            PR08ShieldSystemOverride pr08ShieldSystemOverride = null,
            PR03BeamAreaOverride pr03BeamAreaOverride = null,
            PR101GuardianOverride pr101GuardianOverride = null,
            PR201PortalOverride pr201PortalOverride = null,
            PR201PlacementState originalPR201Placement = null,
            PR15ToxicCloudOverride pr15ToxicCloudOverride = null,
            PR05CherubSystemOverride pr05CherubSystemOverride = null,
            PR203TrapLoopOverride pr203TrapLoopOverride = null,
            float? pr12DelayDecayCoefficientOverride = null,
            PR07MultishotOverride pr07MultishotTuningOverride = null,
            PR14ProjectileOverride pr14ProjectileOverride = null,
            PR09GeneratedAreaOverride pr09GeneratedAreaOverride = null)
        {
            Owner = owner;
            NativePrayerId = nativePrayerId;
            ItemTarget = itemTarget;
            Gate = gate;
            Controller = controller;
            OriginalPR04EquippedSwordLifeDrain = originalPR04EquippedSwordLifeDrain;
            PR04EquippedSwordLifeDrainOverride = pr04EquippedSwordLifeDrainOverride;
            PR201UnequipPortalDisposalOverride = pr201UnequipPortalDisposalOverride;
            PR202GrabSuppressionOverride = pr202GrabSuppressionOverride;
            PR08ShieldSystemOverride = pr08ShieldSystemOverride;
            PR101GuardianOverride = pr101GuardianOverride;
            PR201PortalOverride = pr201PortalOverride;
            OriginalPR201Placement = originalPR201Placement;
            PR15ToxicCloudOverride = pr15ToxicCloudOverride;
            PR05CherubSystemOverride = pr05CherubSystemOverride;
            PR203TrapLoopOverride = pr203TrapLoopOverride;
            PR03BeamAreaOverride = pr03BeamAreaOverride;
            PR12DelayDecayCoefficientOverride = pr12DelayDecayCoefficientOverride;
            PR07MultishotTuningOverride = pr07MultishotTuningOverride;
            PR14ProjectileOverride = pr14ProjectileOverride;
            PR09GeneratedAreaOverride = pr09GeneratedAreaOverride;
        }

        internal object Owner { get; }
        internal string NativePrayerId { get; }
        internal object ItemTarget { get; }
        internal GateKind Gate { get; set; }
        internal object Controller { get; }
        internal float OriginalPR04EquippedSwordLifeDrain { get; }
        internal float? PR04EquippedSwordLifeDrainOverride { get; set; }
        internal bool? PR201UnequipPortalDisposalOverride { get; set; }
        internal bool? PR202GrabSuppressionOverride { get; set; }
        internal PR08ShieldSystemOverride PR08ShieldSystemOverride { get; set; }
        internal PR101GuardianOverride PR101GuardianOverride { get; set; }
        internal PR201PortalOverride PR201PortalOverride { get; set; }
        internal PR201PlacementState OriginalPR201Placement { get; set; }
        internal int PR201PlacementDepth { get; set; }
        internal PR201PlacementFields PR201PlacementMask { get; set; }
        internal PR15ToxicCloudOverride PR15ToxicCloudOverride { get; set; }
        internal PR05CherubSystemOverride PR05CherubSystemOverride { get; set; }
        internal PR203TrapLoopOverride PR203TrapLoopOverride { get; set; }
        internal PR03BeamAreaOverride PR03BeamAreaOverride { get; set; }
        internal float? PR12DelayDecayCoefficientOverride { get; set; }
        internal PR07MultishotOverride PR07MultishotTuningOverride { get; set; }
        internal PR14ProjectileOverride PR14ProjectileOverride { get; set; }
        internal PR09GeneratedAreaOverride PR09GeneratedAreaOverride { get; set; }
        internal int ScopeDepth { get; set; }
        internal HashSet<string> PR15ReportedStructuralFailures { get; } =
            new HashSet<string>(StringComparer.Ordinal);
    }

    /// <summary>
    /// Identity-keyed captures of generated owners that live outside item components. Entries
    /// are keyed by the live object reference, never by item id or Unity instance id, so pooled
    /// reuse and multiple simultaneous instances keep separate originals and dirty masks. The
    /// same instance keeps one capture for the lifetime of one publication; release removes all
    /// entries owned by that publication and restores only fields it actually changed.
    /// </summary>
    private sealed class GeneratedOwnerLedger<TState> where TState : class
    {
        private readonly Dictionary<object, Entry> _entries =
            new Dictionary<object, Entry>(ReferenceComparer.Instance);

        internal int Count => _entries.Count;

        internal bool TryGet(object generatedOwner, out Entry entry)
        {
            return _entries.TryGetValue(generatedOwner, out entry);
        }

        internal Entry Bind(object publication, object generatedOwner, TState original)
        {
            var entry = new Entry(publication, generatedOwner, original);
            _entries[generatedOwner] = entry;
            return entry;
        }

        internal bool Remove(object generatedOwner, out Entry entry)
        {
            if (!_entries.TryGetValue(generatedOwner, out entry))
            {
                entry = null;
                return false;
            }

            _entries.Remove(generatedOwner);
            return true;
        }

        internal List<Entry> TakeEntriesFor(object publication)
        {
            var taken = new List<Entry>();
            foreach (KeyValuePair<object, Entry> pair in _entries)
            {
                if (ReferenceEquals(pair.Value.Publication, publication))
                    taken.Add(pair.Value);
            }

            foreach (Entry entry in taken)
                _entries.Remove(entry.GeneratedOwner);

            return taken;
        }

        internal sealed class Entry
        {
            internal Entry(object publication, object generatedOwner, TState original)
            {
                Publication = publication;
                GeneratedOwner = generatedOwner;
                Original = original;
                Applied = original;
                DirtyFields = 0;
            }

            internal object Publication { get; }
            internal object GeneratedOwner { get; }
            internal TState Original { get; }
            internal TState Applied { get; set; }
            internal int DirtyFields { get; set; }
        }
    }

    private sealed class PR07Binding
    {
        internal PR07Binding(
            object owner,
            object controller,
            PR07MultishotControllerState original,
            PR07MultishotOverride overrides,
            PR07MultishotOverride routeOverrides,
            object tuningOwner,
            object routeOwner)
        {
            Owner = owner;
            Controller = controller;
            Original = original;
            Overrides = overrides;
            RouteOverrides = routeOverrides;
            TuningOwner = tuningOwner;
            RouteOwner = routeOwner;
        }

        internal object Owner { get; set; }
        internal object Controller { get; }
        internal PR07MultishotControllerState Original { get; }
        internal PR07MultishotOverride Overrides { get; set; }
        internal PR07MultishotOverride RouteOverrides { get; set; }
        internal object TuningOwner { get; set; }
        internal object RouteOwner { get; set; }
        internal int ScopeDepth { get; set; }
        internal bool Lost { get; set; }
    }

    private sealed class PR09Binding
    {
        internal PR09Binding(
            object owner,
            object controller,
            PR09StormControllerState original,
            PR09StormOverride overrides)
        {
            Owner = owner;
            Controller = controller;
            Original = original;
            Overrides = overrides;
            ReportedDerivedPoolSize = int.MinValue;
        }

        internal object Owner { get; }
        internal object Controller { get; }
        internal PR09StormControllerState Original { get; }
        internal PR09StormOverride Overrides { get; set; }
        internal int ScopeDepth { get; set; }
        internal int ReportedDerivedPoolSize { get; set; }
        internal bool Lost { get; set; }
    }

    private sealed class EffectCleanupRecord
    {
        internal EffectCleanupRecord(string prayerId, string kind)
        {
            PrayerId = prayerId;
            Kind = kind;
        }

        internal string PrayerId { get; }
        internal string Kind { get; }
        internal PrayerEffectContribution Contribution { get; set; }
        internal PrayerEffectRestorationPart RestoredParts { get; set; }
        internal PrayerEffectRestorationPart PendingParts { get; set; }
        internal bool CaptureFailed { get; set; }
        internal bool Cleaned { get; set; }
        internal bool PendingReported { get; set; }
        internal string PendingEntry { get; set; }
        internal string LastDiagnostic { get; set; }
    }

    private sealed class ReferenceComparer : IEqualityComparer<object>
    {
        internal static readonly ReferenceComparer Instance = new ReferenceComparer();

        public new bool Equals(object x, object y)
        {
            return ReferenceEquals(x, y);
        }

        public int GetHashCode(object obj)
        {
            return RuntimeHelpers.GetHashCode(obj);
        }
    }
}

/// <summary>
/// Outcome of reconciling one Prayer effect's runtime residue.
/// </summary>
internal enum PrayerEffectReconcileStatus
{
    /// <summary>The effect owns no remaining contribution; no write was needed.</summary>
    NothingToDo,

    /// <summary>The recorded contribution was restored without guessing.</summary>
    Reconciled,

    /// <summary>This effect was already cleaned; no second cleanup ran.</summary>
    AlreadyCleaned,

    /// <summary>The contribution was not fully established or restored; retryable pending state.</summary>
    RuntimePending,

    /// <summary>The effect is a tracked external host and was refused before capture.</summary>
    RefusedTracked,
}

/// <summary>
/// Result of reconciling one effect through <see cref="PrayerRuntimeStatePort.ReconcileEffect"/>.
/// </summary>
internal readonly struct PrayerEffectReconcileResult
{
    internal static readonly PrayerEffectReconcileResult NothingToDoResult =
        new PrayerEffectReconcileResult(
            PrayerEffectReconcileStatus.NothingToDo,
            PrayerEffectRestorationPart.None,
            PrayerEffectRestorationPart.None,
            null);

    private PrayerEffectReconcileResult(
        PrayerEffectReconcileStatus status,
        PrayerEffectRestorationPart restoredParts,
        PrayerEffectRestorationPart pendingParts,
        string diagnostic)
    {
        Status = status;
        RestoredParts = restoredParts;
        PendingParts = pendingParts;
        Diagnostic = diagnostic;
    }

    internal PrayerEffectReconcileStatus Status { get; }
    internal PrayerEffectRestorationPart RestoredParts { get; }
    internal PrayerEffectRestorationPart PendingParts { get; }
    internal string Diagnostic { get; }
    internal bool Reconciled => Status == PrayerEffectReconcileStatus.Reconciled;
    internal bool RuntimePending => Status == PrayerEffectReconcileStatus.RuntimePending;

    internal static PrayerEffectReconcileResult ReconciledResult(PrayerEffectRestorationPart restored)
    {
        return new PrayerEffectReconcileResult(
            PrayerEffectReconcileStatus.Reconciled,
            restored,
            PrayerEffectRestorationPart.None,
            null);
    }

    internal static PrayerEffectReconcileResult AlreadyCleanedResult(PrayerEffectRestorationPart restored)
    {
        return new PrayerEffectReconcileResult(
            PrayerEffectReconcileStatus.AlreadyCleaned,
            restored,
            PrayerEffectRestorationPart.None,
            null);
    }

    internal static PrayerEffectReconcileResult Pending(
        PrayerEffectRestorationPart pending,
        string diagnostic)
    {
        return new PrayerEffectReconcileResult(
            PrayerEffectReconcileStatus.RuntimePending,
            PrayerEffectRestorationPart.None,
            pending,
            diagnostic);
    }

    internal static PrayerEffectReconcileResult TrackedResult(string diagnostic)
    {
        return new PrayerEffectReconcileResult(
            PrayerEffectReconcileStatus.RefusedTracked,
            PrayerEffectRestorationPart.None,
            PrayerEffectRestorationPart.None,
            diagnostic);
    }
}

/// <summary>
/// Result of acquiring Prayer runtime tuning for one item patch.
/// </summary>
internal readonly struct PrayerRuntimeApplyResult
{
    internal static readonly PrayerRuntimeApplyResult None =
        new PrayerRuntimeApplyResult(published: false, rejected: false, runtimePending: false, alreadyApplied: false);
    internal static readonly PrayerRuntimeApplyResult PublishedResult =
        new PrayerRuntimeApplyResult(published: true, rejected: false, runtimePending: false, alreadyApplied: false);
    internal static readonly PrayerRuntimeApplyResult AlreadyAppliedResult =
        new PrayerRuntimeApplyResult(published: true, rejected: false, runtimePending: false, alreadyApplied: true);
    internal static readonly PrayerRuntimeApplyResult RejectedResult =
        new PrayerRuntimeApplyResult(published: false, rejected: true, runtimePending: false, alreadyApplied: false);
    internal static readonly PrayerRuntimeApplyResult RuntimePendingResult =
        new PrayerRuntimeApplyResult(published: false, rejected: false, runtimePending: true, alreadyApplied: false);

    private PrayerRuntimeApplyResult(
        bool published,
        bool rejected,
        bool runtimePending,
        bool alreadyApplied)
    {
        Published = published;
        Rejected = rejected;
        RuntimePending = runtimePending;
        AlreadyApplied = alreadyApplied;
    }

    internal bool Published { get; }
    internal bool Rejected { get; }
    internal bool RuntimePending { get; }
    internal bool AlreadyApplied { get; }
}

/// <summary>
/// Result of releasing Prayer runtime state owned by one item patch.
/// </summary>
internal readonly struct PrayerRuntimeReleaseResult
{
    internal static readonly PrayerRuntimeReleaseResult NotHeldResult =
        new PrayerRuntimeReleaseResult(hadBinding: false, restored: true, runtimePending: false, diagnostic: null);
    internal static readonly PrayerRuntimeReleaseResult RestoredResult =
        new PrayerRuntimeReleaseResult(hadBinding: true, restored: true, runtimePending: false, diagnostic: null);
    internal static readonly PrayerRuntimeReleaseResult DeferredRestoreResult =
        new PrayerRuntimeReleaseResult(hadBinding: true, restored: false, runtimePending: false, diagnostic: null);

    private PrayerRuntimeReleaseResult(
        bool hadBinding,
        bool restored,
        bool runtimePending,
        string diagnostic)
    {
        HadBinding = hadBinding;
        Restored = restored;
        RuntimePending = runtimePending;
        Diagnostic = diagnostic;
    }

    internal static PrayerRuntimeReleaseResult PendingResult(string diagnostic)
    {
        return new PrayerRuntimeReleaseResult(
            hadBinding: true,
            restored: false,
            runtimePending: true,
            diagnostic: diagnostic);
    }

    internal bool HadBinding { get; }
    internal bool Restored { get; }
    internal bool RuntimePending { get; }
    internal string Diagnostic { get; }
}
