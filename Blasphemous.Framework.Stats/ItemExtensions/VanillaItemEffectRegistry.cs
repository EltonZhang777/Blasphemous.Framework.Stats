using Blasphemous.ModdingAPI;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Blasphemous.Framework.Stats.ItemExtensions
{
    /// <summary>
    /// Stats-owned startup registry and mount orchestrator for external vanilla item effects.
    /// It owns validation, duplicate/factory gating and retained instances. The runtime boundary
    /// owns only live item lookup and host provisioning; this type never invokes author lifecycle.
    /// </summary>
    internal sealed class VanillaItemEffectRegistry
    {
        private const string OnEquipName = "OnEquip";
        private const string UnresolvedTrigger = "<unresolved>";

        private static readonly object CurrentSync = new object();
        private static VanillaItemEffectRegistry _current = CreateProduction();

        private readonly object _sync = new object();
        private readonly Dictionary<RegistrationKey, VanillaItemEffectRegistration> _registrations = new();
        private readonly HashSet<RegistrationKey> _pendingKeys = new();
        private readonly Dictionary<string, VanillaItemEffectRegistration> _onceOnlyAcquireClaimants = new(StringComparer.Ordinal);
        private readonly Dictionary<object, VanillaItemEffectRegistration> _instanceOwners =
            new(ReferenceObjectComparer.Instance);
        private readonly Dictionary<object, VanillaItemEffectRegistration> _hostOwners =
            new(ReferenceObjectComparer.Instance);
        private readonly HashSet<object> _retiredHosts = new(ReferenceObjectComparer.Instance);
        private readonly Dictionary<VanillaItemEffectRegistration, List<HostBinding>> _hostProvenance =
            new();
        private readonly Func<RuntimeBinding> _bindRuntime;
        private readonly Action<string> _reportDiagnostic;
        private readonly Func<int> _readMainThreadId;
        private bool _closed;
        private bool _creationActive;

        private VanillaItemEffectRegistry(
            Func<RuntimeBinding> bindRuntime,
            Action<string> reportDiagnostic,
            Func<int> readMainThreadId)
        {
            _bindRuntime = bindRuntime;
            _reportDiagnostic = reportDiagnostic;
            _readMainThreadId = readMainThreadId;
        }

        internal static VanillaItemEffectRegistry Current
        {
            get
            {
                lock (CurrentSync)
                {
                    return _current;
                }
            }
        }

        private static VanillaItemEffectRegistry CreateProduction()
        {
            return new VanillaItemEffectRegistry(
                BindProductionRuntime,
                ReportToModLog,
                () => VanillaItemEffectMainThread.CurrentThreadId);
        }

        /// <summary>Replaces static state with a plain-data runtime for one isolated test class instance.</summary>
        internal static void InstallForTests(
            IVanillaItemEffectRuntimeHost runtime,
            Action<string> reportDiagnostic,
            string unavailableReason = null)
        {
            lock (CurrentSync)
            {
                int testMainThreadId = Thread.CurrentThread.ManagedThreadId;
                _current = new VanillaItemEffectRegistry(
                    () => runtime == null
                        ? RuntimeBinding.Unavailable(unavailableReason ?? "The Items runtime boundary is not available.")
                        : RuntimeBinding.Available(runtime),
                    reportDiagnostic,
                    () => testMainThreadId);
            }
        }

        internal static void ResetForTests()
        {
            lock (CurrentSync)
            {
                _current = CreateProduction();
            }
        }

        internal void Register<TEffect>(ModServiceProvider provider, string itemId, Func<TEffect> factory)
        {
            Type declaredType = typeof(TEffect);
            string owner = null;

            if (provider == null)
            {
                ReportRejection(owner, itemId, declaredType, DiagnosticTriggerFor(declaredType), "provider must not be null.");
                return;
            }

            BlasMod registeringMod;
            try
            {
                registeringMod = provider.RegisteringMod;
            }
            catch (Exception ex)
            {
                ReportRejection(owner, itemId, declaredType, DiagnosticTriggerFor(declaredType),
                    "provider.RegisteringMod could not be read (" + DescribeException(ex) + ").");
                return;
            }

            if (registeringMod == null)
            {
                ReportRejection(owner, itemId, declaredType, DiagnosticTriggerFor(declaredType),
                    "provider.RegisteringMod is null; the registering owner mod is required.");
                return;
            }

            try
            {
                owner = registeringMod.Id;
            }
            catch (Exception ex)
            {
                ReportRejection(owner, itemId, declaredType, DiagnosticTriggerFor(declaredType),
                    "provider.RegisteringMod.Id could not be read (" + DescribeException(ex) + ").");
                return;
            }

            RegisterForOwner(owner, itemId, factory);
        }

        /// <summary>
        /// Registers for an explicit owner identity. The public entry point supplies the real
        /// <see cref="ModServiceProvider.RegisteringMod"/> ID. This internal entry exists because
        /// ModdingAPI only constructs its provider inside the game's mod loader, so headless tests
        /// exercise this same registry without synthesizing provider or mod instances.
        /// </summary>
        internal void RegisterForOwner<TEffect>(string owner, string itemId, Func<TEffect> factory)
        {
            Type declaredType = typeof(TEffect);

            if (IsMissingIdentity(owner))
            {
                ReportRejection(owner, itemId, declaredType, DiagnosticTriggerFor(declaredType),
                    "owner provider.RegisteringMod.Id must be a non-empty, non-whitespace mod ID.");
                return;
            }

            if (!IsOnMainThread())
            {
                ReportRejection(owner, itemId, declaredType, DiagnosticTriggerFor(declaredType),
                    "registration must run on the captured Unity main thread; the factory was not called or queued on this thread.");
                return;
            }

            if (factory == null)
            {
                ReportRejection(owner, itemId, declaredType, DiagnosticTriggerFor(declaredType),
                    "factory must not be null.");
                return;
            }

            VanillaItemFamily family;
            if (!TryParseVanillaItemId(itemId, out family))
            {
                ReportRejection(owner, itemId, declaredType, DiagnosticTriggerFor(declaredType),
                    "itemId must be an exact canonical vanilla item ID, without trimming or case conversion; "
                    + "it must use an uppercase RB, PR, HE or RE family prefix followed by two or three ASCII digits.");
                return;
            }

            string shapeFailure;
            if (!TryValidateDeclaredShape(declaredType, out shapeFailure))
            {
                ReportRejection(owner, itemId, declaredType, DiagnosticTriggerFor(declaredType), shapeFailure);
                return;
            }

            var key = new RegistrationKey(owner, itemId, declaredType);
            bool registrationWindowClosed = false;
            lock (_sync)
            {
                if (_registrations.ContainsKey(key) || _pendingKeys.Contains(key))
                {
                    ReportRejection(owner, itemId, declaredType, DiagnosticTriggerFor(declaredType),
                        "duplicate registration for the same owner, exact item ID and declared .NET type (including assembly identity); the factory was not called.");
                    return;
                }

                if (_closed)
                {
                    registrationWindowClosed = true;
                }
                else
                {
                    _pendingKeys.Add(key);
                }
            }

            if (registrationWindowClosed)
            {
                ReportRejection(owner, itemId, declaredType, DiagnosticTriggerFor(declaredType),
                    "the registration window is closed; registration is startup-only and must complete before the first inventory creation pass.");
                return;
            }

            bool committed = false;
            try
            {
                IVanillaItemEffectRuntimeHost runtime;
                string unavailableReason;
                if (!TryGetRuntime(out runtime, out unavailableReason))
                {
                    ReportRejection(owner, itemId, declaredType, DiagnosticTriggerFor(declaredType),
                        "the optional Items runtime is unavailable: " + unavailableReason);
                    return;
                }

                int triggerIndex;
                string classificationFailure;
                if (!TryClassifyTrigger(runtime, declaredType, out triggerIndex, out classificationFailure))
                {
                    ReportRejection(owner, itemId, declaredType, DiagnosticTriggerFor(declaredType), classificationFailure);
                    return;
                }

                VanillaItemEffectTrigger trigger = (VanillaItemEffectTrigger)triggerIndex;
                string triggerName = TriggerName(trigger);
                if (trigger != VanillaItemEffectTrigger.OnEquip
                    && trigger != VanillaItemEffectTrigger.OnAbility
                    && trigger != VanillaItemEffectTrigger.OnPrayerUse
                    && trigger != VanillaItemEffectTrigger.OnAcquire)
                {
                    ReportRejection(owner, itemId, declaredType, triggerName,
                        "trigger '" + triggerName + "' is recognized from the Items authoring contract but is not enabled; enabled triggers are OnEquip, OnAbility, OnPrayerUse and OnAcquire, so the factory was not called.");
                    return;
                }

                if (trigger == VanillaItemEffectTrigger.OnPrayerUse
                    && family != VanillaItemFamily.Prayer)
                {
                    ReportRejection(owner, itemId, declaredType, triggerName,
                        "OnPrayerUse effects can target only vanilla Prayers (canonical PR item IDs); itemId '"
                        + itemId + "' identifies the " + family + " family, so the factory was not called.");
                    return;
                }

                object effect;
                try
                {
                    effect = factory();
                }
                catch (Exception ex)
                {
                    ReportRejection(owner, itemId, declaredType, triggerName,
                        "author factory threw " + DescribeException(ex) + ".");
                    return;
                }

                VanillaItemEffectMetadata baseline;
                VanillaItemEffectMetadataBaseline metadataBaseline;
                string invalidInstanceReason;
                if (!TryValidateEffectInstance(
                    runtime,
                    declaredType,
                    effect,
                    null,
                    out baseline,
                    out metadataBaseline,
                    out invalidInstanceReason))
                {
                    ReportRejection(owner, itemId, declaredType, triggerName,
                        "factory result was discarded: " + invalidInstanceReason);
                    return;
                }

                Func<object> createEffect = () => factory();
                var registration = new VanillaItemEffectRegistration(
                    owner, itemId, family, declaredType, trigger, baseline, metadataBaseline, createEffect, effect);
                bool closedBeforeCommit = false;
                VanillaItemEffectRegistration conflictingClaimant = null;
                VanillaItemEffectRegistration existingInstanceOwner = null;
                lock (_sync)
                {
                    // BeginInventoryCreation may have closed the window while the factory ran.
                    // Commit, the close decision and the process-lifetime once-only claim are
                    // serialized by the same lock. Nothing is reserved before every validation
                    // above has succeeded for this first instance.
                    if (_closed)
                    {
                        closedBeforeCommit = true;
                    }
                    else if (_instanceOwners.TryGetValue(effect, out existingInstanceOwner))
                    {
                        // Author instances are process-owned by one accepted registration. The
                        // rejected registration remains uncommitted and does not gain ownership.
                    }
                    else if (baseline.IsOnceOnlyAcquire
                        && _onceOnlyAcquireClaimants.TryGetValue(itemId, out conflictingClaimant))
                    {
                        // The accepted claimant is immutable and is never released by a later
                        // failed attempt, a rejected registration, or a failed host handoff.
                    }
                    else
                    {
                        _pendingKeys.Remove(key);
                        _registrations.Add(key, registration);
                        if (baseline.IsOnceOnlyAcquire)
                        {
                            _onceOnlyAcquireClaimants.Add(itemId, registration);
                        }

                        _instanceOwners.Add(effect, registration);
                        committed = true;
                    }
                }

                if (closedBeforeCommit)
                {
                    ReportRejection(owner, itemId, declaredType, triggerName,
                        "the registration window closed while the factory was running; the attempt was discarded and its instance was not registered or queued for mounting.");
                }
                else if (conflictingClaimant != null)
                {
                    ReportRejection(owner, itemId, declaredType, triggerName,
                        "once-only acquire conflict: itemId=" + Quoted(itemId)
                        + " is already reserved for the process lifetime by existing claimant owner=" + Quoted(conflictingClaimant.Owner)
                        + ", declaredType=" + Quoted(TypeText(conflictingClaimant.DeclaredType))
                        + " (trigger=" + Quoted(TriggerName(conflictingClaimant.Trigger))
                        + ", ActivateOnce=true); this later registration was rejected and its factory instance was discarded. Other triggers and ActivateOnce=false remain additive.");
                }
                else if (existingInstanceOwner != null)
                {
                    ReportRejection(owner, itemId, declaredType, triggerName,
                        "factory result is the same author instance already owned by accepted registration owner="
                        + Quoted(existingInstanceOwner.Owner) + ", itemId=" + Quoted(existingInstanceOwner.ItemId)
                        + ", declaredType=" + Quoted(TypeText(existingInstanceOwner.DeclaredType))
                        + "; one instance is never shared between registrations. This later registration was rejected and its factory result was discarded.");
                }
            }
            catch (Exception ex)
            {
                ReportRejection(owner, itemId, declaredType, DiagnosticTriggerFor(declaredType),
                    "registration failed safely (" + DescribeException(ex) + ").");
            }
            finally
            {
                if (!committed)
                {
                    lock (_sync)
                    {
                        _pendingKeys.Remove(key);
                    }
                }
            }
        }

        /// <summary>
        /// Names the declared trigger for a late-call diagnostic only. This neither constructs an
        /// author instance nor accepts a late registration; the caller still rejects it.
        /// </summary>
        private string DiagnosticTriggerFor(Type declaredType)
        {
            try
            {
                IVanillaItemEffectRuntimeHost runtime;
                string unavailableReason;
                if (!TryGetRuntime(out runtime, out unavailableReason))
                {
                    return UnresolvedTrigger;
                }

                int triggerIndex;
                string classificationFailure;
                if (!TryClassifyTrigger(runtime, declaredType, out triggerIndex, out classificationFailure))
                {
                    return UnresolvedTrigger;
                }

                return TriggerName((VanillaItemEffectTrigger)triggerIndex);
            }
            catch
            {
                return UnresolvedTrigger;
            }
        }

        /// <summary>Closes startup registration as the first inventory creation pass begins.</summary>
        internal void BeginInventoryCreation()
        {
            lock (_sync)
            {
                _closed = true;
                _creationActive = true;
            }
        }

        /// <summary>Mounts accepted registrations after live objects and vanilla components exist.</summary>
        internal void EndInventoryCreation()
        {
            try
            {
                MountDuringCreationPass(null);
            }
            finally
            {
                lock (_sync)
                {
                    _creationActive = false;
                }
            }
        }

        /// <summary>
        /// Clears the pass guard when the original creation pass exits exceptionally. Registrations
        /// stay process-lifetime, but a later natural Add outside a new creation pass is never used
        /// as a lazy attachment opportunity.
        /// </summary>
        internal void AbortInventoryCreation()
        {
            lock (_sync)
            {
                _creationActive = false;
            }
        }

        /// <summary>
        /// Creation-pass attachment opportunity before BaseInventoryObject.Add sends any natural
        /// inventory message. Outside that pass this is deliberately a no-op: never a lazy attach.
        /// </summary>
        internal void MountBeforeNaturalAdd(object vanillaItem)
        {
            if (vanillaItem == null)
            {
                return;
            }

            MountDuringCreationPass(vanillaItem);
        }

        private void MountDuringCreationPass(object exactTarget)
        {
            List<VanillaItemEffectRegistration> snapshot;
            lock (_sync)
            {
                if (!_creationActive)
                {
                    return;
                }

                snapshot = new List<VanillaItemEffectRegistration>(_registrations.Values);
            }

            IVanillaItemEffectRuntimeHost runtime;
            string unavailableReason;
            if (!TryGetRuntime(out runtime, out unavailableReason))
            {
                foreach (VanillaItemEffectRegistration registration in snapshot)
                {
                    ReportRegistrationFailure(registration, "runtime unavailable: " + unavailableReason);
                }

                return;
            }

            foreach (VanillaItemEffectRegistration registration in snapshot)
            {
                try
                {
                    MountRegistration(registration, runtime, exactTarget);
                }
                catch (Exception ex)
                {
                    ReportRegistrationFailure(registration, "mount orchestration failed safely (" + DescribeException(ex) + ").");
                }
            }
        }

        private void MountRegistration(
            VanillaItemEffectRegistration registration,
            IVanillaItemEffectRuntimeHost runtime,
            object exactTarget)
        {
            object target;
            string lookupDiagnostic;
            try
            {
                target = runtime.ResolveVanillaItem(registration.ItemId, registration.Family, out lookupDiagnostic);
            }
            catch (Exception ex)
            {
                ReportRegistrationFailure(registration, "inventory lookup threw " + DescribeException(ex) + ".");
                return;
            }

            if (target == null)
            {
                ReportRegistrationFailure(registration,
                    lookupDiagnostic ?? "the runtime returned no live vanilla item and no diagnostic.");
                return;
            }

            if (exactTarget != null && !ReferenceEquals(target, exactTarget))
            {
                return;
            }

            if (registration.WasAttemptedOn(target))
            {
                return;
            }

            bool hasActiveHostForTarget;
            if (!ReconcileMountedHosts(registration, runtime, target, out hasActiveHostForTarget))
            {
                return;
            }

            if (hasActiveHostForTarget)
            {
                // A persistent inventory object kept its host through a scene transition or save
                // replay. Stats neither initializes, reapplies nor calls the factory again.
                return;
            }

            // The retained first instance is consumed even if validation, factory, SetEffect or
            // author initialization fails. Any target with a failed mount stays blocked for that
            // registration; a later rebuilt target is a distinct object and calls the factory.
            object effect = registration.TakeFirstInstance();
            if (effect == null)
            {
                if (!IsOnMainThread())
                {
                    registration.RecordFailedAttempt(target);
                    ReportRegistrationFailure(registration,
                        "the author factory for a new inventory instance was not called because mounting is not on the captured Unity main thread.");
                    return;
                }

                try
                {
                    effect = registration.CreateAdditionalInstance();
                }
                catch (Exception ex)
                {
                    registration.RecordFailedAttempt(target);
                    ReportRegistrationFailure(registration,
                        "author factory threw for a new inventory instance (" + DescribeException(ex) + ").");
                    return;
                }

                // Claim the returned reference under the registration lock before reading any
                // metadata. Delivered objects, including the retained first instance and already
                // disposed hosts, are rejected here; so are objects whose earlier validation,
                // baseline comparison or getter failed. A later mount must never revisit them.
                VanillaItemEffectRegistration sharedInstanceOwner;
                bool alreadyDelivered;
                if (!TryClaimAdditionalAuthorInstance(
                    registration, effect, out alreadyDelivered, out sharedInstanceOwner))
                {
                    registration.RecordFailedAttempt(target);
                    if (sharedInstanceOwner != null)
                    {
                        ReportRegistrationFailure(registration,
                            "factory returned an author instance already owned by accepted registration owner="
                            + Quoted(sharedInstanceOwner.Owner) + ", itemId=" + Quoted(sharedInstanceOwner.ItemId)
                            + ", declaredType=" + Quoted(TypeText(sharedInstanceOwner.DeclaredType))
                            + "; one instance is never shared between registrations or live items. Only this mount was rejected with a fresh factory result required for a later rebuild.");
                    }
                    else
                    {
                        ReportRegistrationFailure(registration,
                            alreadyDelivered
                                ? "factory returned an effect instance that was already delivered for this registration; each later inventory instance requires a fresh instance, and disposed instances are never reused."
                                : "factory returned an effect instance that was already claimed for another mount attempt of this registration; an invalid, mismatched, throwing or in-progress instance is never reused, and each later inventory instance requires a fresh instance.");
                    }

                    return;
                }

                VanillaItemEffectMetadata freshMetadata;
                VanillaItemEffectMetadataBaseline remountBaseline;
                string invalidInstanceReason;
                if (!TryValidateEffectInstance(
                    runtime,
                    registration.DeclaredType,
                    effect,
                    registration.MetadataBaseline,
                    out freshMetadata,
                    out remountBaseline,
                    out invalidInstanceReason))
                {
                    registration.RecordFailedAttempt(target);
                    ReportRegistrationFailure(registration,
                        "factory result for a new inventory instance was discarded: " + invalidInstanceReason);
                    return;
                }

                if (!freshMetadata.Matches(registration.Baseline))
                {
                    registration.RecordFailedAttempt(target);
                    ReportRegistrationFailure(registration,
                        "factory result for a new inventory instance did not reproduce the accepted metadata baseline (accepted "
                        + registration.Baseline.Describe() + "; received " + freshMetadata.Describe()
                        + "); the instance was discarded and only this mount was rejected.");
                    return;
                }

                if (!registration.MetadataBaseline.Matches(remountBaseline))
                {
                    registration.RecordFailedAttempt(target);
                    ReportRegistrationFailure(registration,
                        "factory result for a new inventory instance did not reproduce the accepted metadata baseline ("
                        + DescribeBaselineMismatch(registration.MetadataBaseline, remountBaseline)
                        + "); this mount was skipped and the registration remains available for later fresh instances.");
                    return;
                }

                if (!registration.TryRecordDeliveredInstance(effect))
                {
                    registration.RecordFailedAttempt(target);
                    ReportRegistrationFailure(registration,
                        "factory returned an effect instance that was already delivered for this registration; each later inventory instance requires a fresh instance, and disposed instances are never reused.");
                    return;
                }
            }

            string mountDiagnostic;
            object host;
            try
            {
                host = runtime.MountVanillaItemEffect(target, registration, effect, out mountDiagnostic);
            }
            catch (Exception ex)
            {
                registration.RecordFailedAttempt(target);
                ReportRegistrationFailure(registration,
                    "host mount threw " + DescribeException(ex) + ".");
                return;
            }

            if (host == null)
            {
                registration.RecordFailedAttempt(target);
                ReportRegistrationFailure(registration,
                    mountDiagnostic ?? "the runtime returned no mounted host and no diagnostic.");
                return;
            }

            string provenanceFailure;
            if (!TryRecordMountedHost(registration, target, host, out provenanceFailure))
            {
                registration.RecordFailedAttempt(target);
                ReportRegistrationFailure(registration,
                    "runtime returned a host that cannot be owned by this registration: "
                    + provenanceFailure + " Only this mount was rejected; accepted registrations and their existing hosts remain untouched.");
            }
        }

        private bool TryClaimAdditionalAuthorInstance(
            VanillaItemEffectRegistration registration,
            object effect,
            out bool alreadyDelivered,
            out VanillaItemEffectRegistration sharedInstanceOwner)
        {
            alreadyDelivered = false;
            sharedInstanceOwner = null;
            lock (_sync)
            {
                if (effect != null
                    && _instanceOwners.TryGetValue(effect, out VanillaItemEffectRegistration owner)
                    && !ReferenceEquals(owner, registration))
                {
                    sharedInstanceOwner = owner;
                    return false;
                }

                if (!registration.TryClaimAdditionalInstance(effect, out alreadyDelivered))
                {
                    return false;
                }

                if (effect != null)
                {
                    // Claimed additional instances remain owned even when later metadata or host
                    // validation fails, just like the retained first instance after its handoff.
                    _instanceOwners[effect] = registration;
                }

                return true;
            }
        }

        private bool ReconcileMountedHosts(
            VanillaItemEffectRegistration registration,
            IVanillaItemEffectRuntimeHost runtime,
            object target,
            out bool hasActiveHostForTarget)
        {
            hasActiveHostForTarget = false;
            List<HostBinding> snapshot;
            lock (_sync)
            {
                if (!_hostProvenance.TryGetValue(registration, out List<HostBinding> bindings)
                    || bindings.Count == 0)
                {
                    return true;
                }

                snapshot = new List<HostBinding>(bindings);
            }

            var prune = new List<HostBinding>();
            foreach (HostBinding binding in snapshot)
            {
                VanillaItemEffectHostState state;
                string inspectionDiagnostic;
                try
                {
                    state = runtime.InspectVanillaItemEffectHost(binding.Host, out inspectionDiagnostic);
                }
                catch (Exception ex)
                {
                    ReportRegistrationFailure(registration,
                        "inspecting mounted host provenance threw " + DescribeException(ex)
                        + "; no replacement host was mounted and the accepted registration remains available for a later rebuild.");
                    return false;
                }

                if (state == VanillaItemEffectHostState.Active)
                {
                    if (ReferenceEquals(binding.Target, target))
                    {
                        hasActiveHostForTarget = true;
                    }

                    continue;
                }

                if (state == VanillaItemEffectHostState.PendingDestruction
                    || state == VanillaItemEffectHostState.Destroyed)
                {
                    prune.Add(binding);
                    continue;
                }

                ReportRegistrationFailure(registration,
                    "mounted host provenance could not be established ("
                    + (inspectionDiagnostic ?? "the runtime returned an unknown host state")
                    + "); no replacement host was mounted and the accepted registration remains available for a later rebuild.");
                return false;
            }

            if (prune.Count == 0)
            {
                return true;
            }

            lock (_sync)
            {
                List<HostBinding> bindings = _hostProvenance[registration];
                foreach (HostBinding binding in prune)
                {
                    if (bindings.Remove(binding))
                    {
                        if (_hostOwners.TryGetValue(binding.Host, out VanillaItemEffectRegistration owner)
                            && ReferenceEquals(owner, registration))
                        {
                            _hostOwners.Remove(binding.Host);
                        }

                        _retiredHosts.Add(binding.Host);
                    }
                }

                if (bindings.Count == 0)
                {
                    _hostProvenance.Remove(registration);
                }
            }

            return true;
        }

        private bool TryRecordMountedHost(
            VanillaItemEffectRegistration registration,
            object target,
            object host,
            out string reason)
        {
            lock (_sync)
            {
                if (_retiredHosts.Contains(host))
                {
                    reason = "the host was already pending destruction or destroyed and is never resurrected.";
                    return false;
                }

                if (_hostOwners.TryGetValue(host, out VanillaItemEffectRegistration owner))
                {
                    reason = ReferenceEquals(owner, registration)
                        ? "the runtime returned the same host object again for this registration; one host is never mounted twice or shared between live items."
                        : "the host already belongs to accepted registration owner=" + Quoted(owner.Owner)
                            + ", itemId=" + Quoted(owner.ItemId) + "; a host is never shared between registrations or live items.";
                    return false;
                }

                _hostOwners.Add(host, registration);
                if (!_hostProvenance.TryGetValue(registration, out List<HostBinding> bindings))
                {
                    bindings = new List<HostBinding>();
                    _hostProvenance.Add(registration, bindings);
                }

                bindings.Add(new HostBinding(target, host));
                reason = null;
                return true;
            }
        }

        private bool IsOnMainThread()
        {
            try
            {
                return Thread.CurrentThread.ManagedThreadId == _readMainThreadId();
            }
            catch
            {
                return false;
            }
        }

        private bool TryGetRuntime(out IVanillaItemEffectRuntimeHost runtime, out string unavailableReason)
        {
            RuntimeBinding binding = null;
            try
            {
                binding = _bindRuntime();
            }
            catch (Exception ex)
            {
                unavailableReason = "binding the runtime boundary failed (" + DescribeException(ex) + ").";
                runtime = null;
                return false;
            }

            if (binding == null)
            {
                runtime = null;
                unavailableReason = "binding the runtime boundary returned no result.";
                return false;
            }

            runtime = binding.Runtime;
            unavailableReason = binding.UnavailableReason;
            return runtime != null;
        }

        internal static bool TryValidateDeclaredShape(Type declaredType, out string reason)
        {
            if (declaredType == null)
            {
                reason = "declared type is null; a concrete class is required.";
                return false;
            }

            if (!declaredType.IsClass)
            {
                reason = "declared type must be a concrete class, not a value type, interface or other non-class type.";
                return false;
            }

            if (declaredType.IsAbstract)
            {
                reason = "declared type must be a concrete class; it is abstract.";
                return false;
            }

            if (declaredType.ContainsGenericParameters)
            {
                reason = "declared type must be a concrete closed class; it is an open generic type with unbound type parameters.";
                return false;
            }

            reason = null;
            return true;
        }

        internal static bool TryValidateEffectInstance(
            IVanillaItemEffectRuntimeHost runtime,
            Type declaredType,
            object effect,
            out string reason)
        {
            VanillaItemEffectMetadata ignoredMetadata;
            VanillaItemEffectMetadataBaseline ignoredBaseline;
            return TryValidateEffectInstance(
                runtime,
                declaredType,
                effect,
                null,
                out ignoredMetadata,
                out ignoredBaseline,
                out reason);
        }

        internal static bool TryValidateEffectInstance(
            IVanillaItemEffectRuntimeHost runtime,
            Type declaredType,
            object effect,
            VanillaItemEffectMetadataBaseline expectedBaseline,
            out VanillaItemEffectMetadata metadata,
            out VanillaItemEffectMetadataBaseline acceptedBaseline,
            out string reason)
        {
            metadata = null;
            acceptedBaseline = null;
            if (effect == null)
            {
                reason = "factory returned null; a non-null effect instance is required.";
                return false;
            }

            if (runtime == null || runtime.EffectBaseType == null || declaredType == null)
            {
                reason = "the runtime contract or declared type is unavailable, so the factory result cannot be assigned.";
                return false;
            }

            Type actualType = effect.GetType();
            if (!runtime.EffectBaseType.IsInstanceOfType(effect) || !declaredType.IsInstanceOfType(effect))
            {
                reason = "factory result runtime type '" + TypeText(actualType)
                    + "' is not assignable to declared type '" + TypeText(declaredType)
                    + "' and the verified Items ModItemEffect base; the instance was discarded.";
                return false;
            }

            string shapeReason;
            if (!TryValidateDeclaredShape(actualType, out shapeReason))
            {
                reason = "factory result runtime type is invalid (" + shapeReason + ").";
                return false;
            }

            int triggerIndex;
            string triggerReason;
            if (!TryClassifyTrigger(runtime, actualType, out triggerIndex, out triggerReason))
            {
                reason = "factory result runtime trigger is unsupported: " + triggerReason;
                return false;
            }

            VanillaItemEffectTrigger trigger = (VanillaItemEffectTrigger)triggerIndex;
            if (trigger != VanillaItemEffectTrigger.OnEquip
                && trigger != VanillaItemEffectTrigger.OnAbility
                && trigger != VanillaItemEffectTrigger.OnPrayerUse
                && trigger != VanillaItemEffectTrigger.OnAcquire)
            {
                reason = "factory result runtime trigger '" + TriggerName(trigger)
                    + "' is not enabled; enabled triggers are OnEquip, OnAbility, OnPrayerUse and OnAcquire, so the instance was discarded.";
                return false;
            }

            // The registration keeps both accepted baselines because their metadata is
            // trigger-specific. Each applicable author getter is read once for this validation;
            // Items independently reads its own configuration values when a host is mounted.
            bool? activateOnce = null;
            if (trigger == VanillaItemEffectTrigger.OnAcquire)
            {
                bool value;
                string metadataDiagnostic;
                bool read;
                try
                {
                    read = runtime.TryReadVanillaItemAcquireMetadata(effect, out value, out metadataDiagnostic);
                }
                catch (Exception ex)
                {
                    value = false;
                    read = false;
                    metadataDiagnostic = "the metadata reader threw " + DescribeException(ex) + ".";
                }

                if (!read)
                {
                    reason = "metadata validation failed: protected ModItemEffectOnAcquire.ActivateOnce could not be read ("
                        + (metadataDiagnostic ?? "the runtime supplied no diagnostic") + "); the instance was discarded.";
                    return false;
                }

                activateOnce = value;
            }

            metadata = new VanillaItemEffectMetadata(trigger, ValidityMaskFor(trigger), activateOnce);
            if (expectedBaseline != null)
            {
                if (!expectedBaseline.IsValid || expectedBaseline.Trigger != trigger)
                {
                    reason = "fresh instance runtime trigger '" + TriggerName(trigger)
                        + "' did not reproduce the accepted baseline trigger '"
                        + TriggerName(expectedBaseline.Trigger) + "'.";
                    return false;
                }
            }

            if (trigger == VanillaItemEffectTrigger.OnEquip)
            {
                // OnEquip has no author-supplied instance metadata getters in the pinned Items
                // contract. Its baseline validity is the verified public trigger base and the
                // runtime-type checks above; there is no extra authored metadata to read here.
                acceptedBaseline = expectedBaseline ?? VanillaItemEffectMetadataBaseline.ForEquip();
                reason = null;
                return true;
            }

            if (trigger == VanillaItemEffectTrigger.OnAcquire)
            {
                acceptedBaseline = expectedBaseline
                    ?? VanillaItemEffectMetadataBaseline.ForAcquire(activateOnce.GetValueOrDefault());
                reason = null;
                return true;
            }

            if (trigger == VanillaItemEffectTrigger.OnAbility)
            {
                return TryValidateAbilityMetadata(
                    runtime, effect, expectedBaseline, out acceptedBaseline, out reason);
            }

            float effectTime;
            bool usePrayerDurationModifier;
            string metadataFailure;
            try
            {
                if (!runtime.TryReadPrayerUseMetadata(
                    effect,
                    out effectTime,
                    out usePrayerDurationModifier,
                    out metadataFailure))
                {
                    reason = "author prayer-use metadata could not be read: "
                        + (metadataFailure ?? "the runtime returned no diagnostic") + ".";
                    return false;
                }
            }
            catch (Exception ex)
            {
                reason = "reading author prayer-use metadata threw " + DescribeException(ex) + ".";
                return false;
            }

            if (float.IsNaN(effectTime) || float.IsInfinity(effectTime) || effectTime <= 0f)
            {
                reason = "author prayer-use metadata EffectTime must be finite and strictly greater than zero; got '"
                    + FormatFloat(effectTime) + "'.";
                return false;
            }

            if (expectedBaseline != null)
            {
                if (!expectedBaseline.HasPrayerUseMetadata)
                {
                    reason = "the accepted registration has no prayer-use metadata baseline for remount validation.";
                    return false;
                }

                if (effectTime != expectedBaseline.EffectTime
                    || usePrayerDurationModifier != expectedBaseline.UsePrayerDurationModifier)
                {
                    reason = "fresh instance prayer-use metadata did not reproduce the accepted baseline: EffectTime expected '"
                        + FormatFloat(expectedBaseline.EffectTime) + "' but got '" + FormatFloat(effectTime)
                        + "', UsePrayerDurationModifier expected '" + expectedBaseline.UsePrayerDurationModifier
                        + "' but got '" + usePrayerDurationModifier + "'.";
                    return false;
                }

                acceptedBaseline = expectedBaseline;
                reason = null;
                return true;
            }

            acceptedBaseline = VanillaItemEffectMetadataBaseline.ForPrayerUse(effectTime, usePrayerDurationModifier);
            reason = null;
            return true;
        }

        private static bool TryValidateAbilityMetadata(
            IVanillaItemEffectRuntimeHost runtime,
            object effect,
            VanillaItemEffectMetadataBaseline expectedBaseline,
            out VanillaItemEffectMetadataBaseline acceptedBaseline,
            out string reason)
        {
            acceptedBaseline = null;
            string abilityName;
            float effectTime;
            string metadataDiagnostic;
            try
            {
                if (!runtime.TryReadAbilityMetadata(effect, out abilityName, out effectTime, out metadataDiagnostic))
                {
                    reason = "reading protected ability metadata failed: "
                        + (metadataDiagnostic ?? "the runtime returned no diagnostic.");
                    return false;
                }
            }
            catch (Exception ex)
            {
                reason = "reading protected ability metadata failed (" + DescribeException(ex) + ").";
                return false;
            }

            if (abilityName == null)
            {
                reason = "protected AbilityName metadata was null; a non-null, non-whitespace authored ability name is required.";
                return false;
            }

            if (abilityName.Trim().Length == 0)
            {
                reason = "protected AbilityName metadata was empty or whitespace; a non-null, non-whitespace authored ability name is required.";
                return false;
            }

            if (float.IsNaN(effectTime))
            {
                reason = "protected EffectTime metadata was NaN; a finite, non-negative duration is required (zero means the ability's own duration only).";
                return false;
            }

            if (float.IsInfinity(effectTime))
            {
                reason = "protected EffectTime metadata was " + (effectTime > 0f ? "PositiveInfinity" : "NegativeInfinity")
                    + "; a finite, non-negative duration is required (zero means the ability's own duration only).";
                return false;
            }

            if (effectTime < 0f)
            {
                reason = "protected EffectTime metadata was negative (" + FormatFloat(effectTime)
                    + "); a finite, non-negative duration is required (zero means the ability's own duration only).";
                return false;
            }

            VanillaItemEffectMetadataBaseline candidateBaseline =
                VanillaItemEffectMetadataBaseline.ForAbility(abilityName, effectTime);
            if (expectedBaseline != null && !expectedBaseline.Matches(candidateBaseline))
            {
                var differences = new List<string>();
                if (!string.Equals(expectedBaseline.AbilityName, abilityName, StringComparison.Ordinal))
                {
                    differences.Add("AbilityName expected '" + expectedBaseline.AbilityName
                        + "' but got '" + abilityName + "'");
                }

                if (!expectedBaseline.EffectTime.Equals(effectTime))
                {
                    differences.Add("EffectTime expected '" + FormatFloat(expectedBaseline.EffectTime)
                        + "' but got '" + FormatFloat(effectTime) + "'");
                }

                if (differences.Count == 0)
                {
                    differences.Add("the candidate validity mask or trigger did not match the accepted baseline");
                }

                reason = "fresh instance ability metadata did not reproduce the accepted baseline: "
                    + string.Join("; ", differences.ToArray()) + ".";
                return false;
            }

            // The authored name is preserved exactly (no trimming or availability lookup), and
            // zero is a valid duration. Unknown or currently unavailable abilities are accepted.
            acceptedBaseline = expectedBaseline ?? candidateBaseline;
            reason = null;
            return true;
        }

        private static VanillaItemValidityMask ValidityMaskFor(VanillaItemEffectTrigger trigger)
        {
            switch (trigger)
            {
                case VanillaItemEffectTrigger.OnEquip:
                case VanillaItemEffectTrigger.OnAbility:
                case VanillaItemEffectTrigger.OnAcquire:
                    return VanillaItemValidityMask.AllEquippable;
                case VanillaItemEffectTrigger.OnPrayerUse:
                    return VanillaItemValidityMask.Prayer;
                default:
                    return VanillaItemValidityMask.None;
            }
        }

        private static string FormatFloat(float value)
        {
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        private static bool TryClassifyTrigger(
            IVanillaItemEffectRuntimeHost runtime,
            Type candidate,
            out int triggerIndex,
            out string reason)
        {
            triggerIndex = -1;
            if (runtime == null || runtime.EffectBaseType == null)
            {
                reason = "the runtime does not expose the Items ModItemEffect authoring base.";
                return false;
            }

            Type effectBase = runtime.EffectBaseType;
            Type[] supportedTriggers = runtime.TriggerBaseTypes;
            if (supportedTriggers == null || supportedTriggers.Length != 4)
            {
                reason = "the runtime does not expose the four verified public trigger bases.";
                return false;
            }

            int matches = 0;
            Type current = candidate;
            while (current != null && current != effectBase)
            {
                for (int index = 0; index < supportedTriggers.Length; index++)
                {
                    if (supportedTriggers[index] != null && current == supportedTriggers[index])
                    {
                        triggerIndex = index;
                        matches++;
                    }
                }

                current = current.BaseType;
            }

            if (current != effectBase)
            {
                reason = "declared type '" + TypeText(candidate) + "' does not derive from the verified public Items ModItemEffect base.";
                triggerIndex = -1;
                return false;
            }

            if (matches != 1)
            {
                reason = "declared type '" + TypeText(candidate)
                    + "' must derive from exactly one supported public trigger base; found " + matches + ".";
                triggerIndex = -1;
                return false;
            }

            reason = null;
            return true;
        }

        private static bool TryParseVanillaItemId(string itemId, out VanillaItemFamily family)
        {
            family = default(VanillaItemFamily);
            if (string.IsNullOrEmpty(itemId) || (itemId.Length != 4 && itemId.Length != 5))
            {
                return false;
            }

            if (itemId[0] == 'R' && itemId[1] == 'B')
            {
                family = VanillaItemFamily.RosaryBead;
            }
            else if (itemId[0] == 'P' && itemId[1] == 'R')
            {
                family = VanillaItemFamily.Prayer;
            }
            else if (itemId[0] == 'H' && itemId[1] == 'E')
            {
                family = VanillaItemFamily.SwordHeart;
            }
            else if (itemId[0] == 'R' && itemId[1] == 'E')
            {
                family = VanillaItemFamily.Relic;
            }
            else
            {
                return false;
            }

            for (int index = 2; index < itemId.Length; index++)
            {
                char digit = itemId[index];
                if (digit < '0' || digit > '9')
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsMissingIdentity(string value)
        {
            return string.IsNullOrEmpty(value) || value.Trim().Length == 0;
        }

        private static string TriggerName(VanillaItemEffectTrigger trigger)
        {
            switch (trigger)
            {
                case VanillaItemEffectTrigger.OnEquip:
                    return OnEquipName;
                case VanillaItemEffectTrigger.OnAbility:
                    return "OnAbility";
                case VanillaItemEffectTrigger.OnPrayerUse:
                    return "OnPrayerUse";
                case VanillaItemEffectTrigger.OnAcquire:
                    return "OnAcquire";
                default:
                    return UnresolvedTrigger;
            }
        }

        private static string DescribeBaselineMismatch(
            VanillaItemEffectMetadataBaseline expected,
            VanillaItemEffectMetadataBaseline actual)
        {
            if (actual == null)
            {
                return "no candidate baseline was produced";
            }

            var differences = new List<string>();
            if (expected.Trigger != actual.Trigger)
            {
                differences.Add("trigger expected " + Quoted(TriggerName(expected.Trigger))
                    + " but was " + Quoted(TriggerName(actual.Trigger)));
            }

            if (expected.ValidityMask != actual.ValidityMask)
            {
                differences.Add("validity mask expected " + Quoted(expected.ValidityMask.ToString())
                    + " but was " + Quoted(actual.ValidityMask.ToString()));
            }

            bool comparesName = (expected.ValidityMask & VanillaItemEffectMetadataValidity.AbilityName) != 0;
            if (comparesName && !string.Equals(expected.AbilityName, actual.AbilityName, StringComparison.Ordinal))
            {
                differences.Add("AbilityName expected " + Quoted(expected.AbilityName)
                    + " but was " + Quoted(actual.AbilityName));
            }

            bool comparesTime = (expected.ValidityMask & VanillaItemEffectMetadataValidity.EffectTime) != 0;
            if (comparesTime && !expected.EffectTime.Equals(actual.EffectTime))
            {
                differences.Add("EffectTime expected "
                    + expected.EffectTime.ToString("R", CultureInfo.InvariantCulture)
                    + " but was " + actual.EffectTime.ToString("R", CultureInfo.InvariantCulture));
            }

            bool comparesDurationModifier =
                (expected.ValidityMask & VanillaItemEffectMetadataValidity.UsePrayerDurationModifier) != 0;
            if (comparesDurationModifier
                && expected.UsePrayerDurationModifier != actual.UsePrayerDurationModifier)
            {
                differences.Add("UsePrayerDurationModifier expected "
                    + expected.UsePrayerDurationModifier.ToString(CultureInfo.InvariantCulture)
                    + " but was " + actual.UsePrayerDurationModifier.ToString(CultureInfo.InvariantCulture));
            }

            bool comparesActivateOnce = (expected.ValidityMask & VanillaItemEffectMetadataValidity.ActivateOnce) != 0;
            if (comparesActivateOnce && expected.ActivateOnce != actual.ActivateOnce)
            {
                differences.Add("ActivateOnce expected "
                    + expected.ActivateOnce.ToString(CultureInfo.InvariantCulture)
                    + " but was " + actual.ActivateOnce.ToString(CultureInfo.InvariantCulture));
            }

            if (differences.Count == 0)
            {
                differences.Add("the candidate metadata did not equal the accepted baseline");
            }

            return string.Join("; ", differences.ToArray());
        }

        private static string TypeText(Type type)
        {
            if (type == null)
            {
                return "<null>";
            }

            return type.AssemblyQualifiedName ?? type.FullName ?? type.Name;
        }

        private static string DescribeException(Exception ex)
        {
            return ex.GetType().Name + ": " + ex.Message;
        }

        private void ReportRegistrationFailure(VanillaItemEffectRegistration registration, string reason)
        {
            ReportRejection(registration.Owner, registration.ItemId, registration.DeclaredType,
                TriggerName(registration.Trigger), reason);
        }

        private void ReportRejection(string owner, string itemId, Type declaredType, string trigger, string reason)
        {
            string message = "[Stats][VanillaItemEffect] Rejected: owner=" + Quoted(owner)
                + ", itemId=" + Quoted(itemId)
                + ", declaredType=" + Quoted(TypeText(declaredType))
                + ", trigger=" + Quoted(trigger)
                + ", reason=" + reason;
            ReportSafely(message);
        }

        private static string Quoted(string value)
        {
            return value == null ? "<null>" : "'" + value + "'";
        }

        private void ReportSafely(string diagnostic)
        {
            if (_reportDiagnostic == null)
            {
                return;
            }

            try
            {
                _reportDiagnostic(diagnostic);
            }
            catch
            {
                // Diagnostics must never turn a rejected optional extension into a core failure.
            }
        }

        private static RuntimeBinding BindProductionRuntime()
        {
            ItemExtensionBoundary boundary = ItemExtensionBoundary.Current;
            ItemExtensionAvailability availability = boundary.Availability;
            if (!availability.IsAvailable)
            {
                return RuntimeBinding.Unavailable(availability.Diagnostic ?? "the optional Items runtime is unavailable.");
            }

            IVanillaItemEffectRuntimeHost runtime = boundary.Adapter as IVanillaItemEffectRuntimeHost;
            if (runtime == null)
            {
                return RuntimeBinding.Unavailable("the bound Items adapter does not provide the vanilla effect runtime boundary.");
            }

            return RuntimeBinding.Available(runtime);
        }

        private static void ReportToModLog(string diagnostic)
        {
            ModLog.Warn(diagnostic);
        }

        private sealed class RuntimeBinding
        {
            private RuntimeBinding(IVanillaItemEffectRuntimeHost runtime, string unavailableReason)
            {
                Runtime = runtime;
                UnavailableReason = unavailableReason;
            }

            internal IVanillaItemEffectRuntimeHost Runtime { get; private set; }

            internal string UnavailableReason { get; private set; }

            internal static RuntimeBinding Available(IVanillaItemEffectRuntimeHost runtime)
            {
                return new RuntimeBinding(runtime, null);
            }

            internal static RuntimeBinding Unavailable(string reason)
            {
                return new RuntimeBinding(null, reason);
            }
        }

        private sealed class HostBinding
        {
            internal HostBinding(object target, object host)
            {
                Target = target;
                Host = host;
            }

            internal object Target { get; private set; }

            internal object Host { get; private set; }
        }

        private sealed class ReferenceObjectComparer : IEqualityComparer<object>
        {
            internal static readonly ReferenceObjectComparer Instance = new ReferenceObjectComparer();

            public new bool Equals(object x, object y)
            {
                return ReferenceEquals(x, y);
            }

            public int GetHashCode(object obj)
            {
                return RuntimeHelpers.GetHashCode(obj);
            }
        }

        private struct RegistrationKey : IEquatable<RegistrationKey>
        {
            private readonly string _owner;
            private readonly string _itemId;
            private readonly Type _declaredType;

            internal RegistrationKey(string owner, string itemId, Type declaredType)
            {
                _owner = owner;
                _itemId = itemId;
                _declaredType = declaredType;
            }

            public bool Equals(RegistrationKey other)
            {
                return string.Equals(_owner, other._owner, StringComparison.Ordinal)
                    && string.Equals(_itemId, other._itemId, StringComparison.Ordinal)
                    && _declaredType == other._declaredType;
            }

            public override bool Equals(object obj)
            {
                return obj is RegistrationKey && Equals((RegistrationKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = _owner == null ? 0 : _owner.GetHashCode();
                    hash = (hash * 397) ^ (_itemId == null ? 0 : _itemId.GetHashCode());
                    hash = (hash * 397) ^ (_declaredType == null ? 0 : _declaredType.GetHashCode());
                    return hash;
                }
            }
        }
    }
}
