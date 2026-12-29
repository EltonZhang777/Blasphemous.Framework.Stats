using Blasphemous.Framework.Items;
using Blasphemous.Framework.Stats.ItemExtensions;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Framework.Inventory;
using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// A plain-data stand-in for the Items/Unity side of the runtime host boundary. It has no
    /// UnityEngine objects and does not run game code. Production never uses this type.
    /// </summary>
    internal sealed class FakeVanillaItemEffectRuntime : IVanillaItemEffectRuntimeHost
    {
        private readonly Dictionary<string, FakeVanillaItem> _liveItems = new();
        private readonly Dictionary<string, FakeAbility> _availableAbilities = new(StringComparer.Ordinal);
        private readonly HashSet<string> _resolveFailures = new();
        private readonly Dictionary<string, bool> _gameFlags = new(StringComparer.Ordinal);
        private readonly Dictionary<string, bool> _gameFlagNewGamePlus = new(StringComparer.Ordinal);

        internal readonly List<string> Events = new();
        internal readonly List<FakeVanillaItemEffectHost> Hosts = new();

        internal string? ResolveDiagnostic { get; set; }
        internal string? MountDiagnostic;
        internal bool MountThrows;
        internal FakeVanillaItemEffectHost? ReturnExistingHostOnNextMount { get; set; }
        internal int GameFlagWrites { get; private set; }

        public Type EffectBaseType => typeof(ModItemEffect);

        public Type[] TriggerBaseTypes =>
        [
            typeof(ModItemEffectOnEquip),
            typeof(ModItemEffectOnAbility),
            typeof(ModItemEffectOnPrayerUse),
            typeof(ModItemEffectOnAcquire),
        ];

        public VanillaItemEffectHostState InspectVanillaItemEffectHost(object host, out string diagnostic)
        {
            if (host == null)
            {
                diagnostic = "the fake runtime returned no host reference to inspect.";
                return VanillaItemEffectHostState.Unknown;
            }

            var fakeHost = host as FakeVanillaItemEffectHost;
            if (fakeHost == null || !Hosts.Exists(candidate => ReferenceEquals(candidate, fakeHost)))
            {
                diagnostic = "the host reference was not provisioned by this fake runtime.";
                return VanillaItemEffectHostState.Unknown;
            }

            if (fakeHost.Destroyed)
            {
                diagnostic = null!;
                return VanillaItemEffectHostState.Destroyed;
            }

            if (TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsPendingDestruction(fakeHost))
            {
                diagnostic = null!;
                return VanillaItemEffectHostState.PendingDestruction;
            }

            if (TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(fakeHost))
            {
                diagnostic = null!;
                return VanillaItemEffectHostState.Active;
            }

            diagnostic = "the host is no longer tracked by the fake runtime.";
            return VanillaItemEffectHostState.Unknown;
        }

        public bool TryReadVanillaItemAcquireMetadata(
            object effect,
            out bool activateOnce,
            out string diagnostic)
        {
            activateOnce = false;
            var probe = effect as IAuthorAcquireMetadataProbe;
            if (probe == null)
            {
                diagnostic = "The fake Items metadata reader requires an IAuthorAcquireMetadataProbe author fixture.";
                return false;
            }

            try
            {
                activateOnce = probe.InvokeReadActivateOnce();
                diagnostic = null!;
                return true;
            }
            catch (Exception ex)
            {
                diagnostic = "reading protected ModItemEffectOnAcquire.ActivateOnce failed ("
                    + ex.GetType().Name + ": " + ex.Message + ").";
                return false;
            }
        }

        internal bool GetGameFlag(string flagName)
        {
            return _gameFlags.TryGetValue(flagName, out bool value) && value;
        }

        internal void SetGameFlag(string flagName, bool value, bool preserveInNewGamePlus)
        {
            _gameFlags[flagName] = value;
            _gameFlagNewGamePlus[flagName] = preserveInNewGamePlus;
            GameFlagWrites++;
        }

        internal bool IsGameFlagPreservedInNewGamePlus(string flagName)
        {
            return _gameFlagNewGamePlus.TryGetValue(flagName, out bool preserve) && preserve;
        }

        /// <summary>Plain-data model of Items passing each flag's persist bit to Core.Events.</summary>
        internal void BeginNewGamePlus()
        {
            var names = new List<string>(_gameFlags.Keys);
            foreach (string name in names)
            {
                if (!IsGameFlagPreservedInNewGamePlus(name))
                {
                    _gameFlags.Remove(name);
                    _gameFlagNewGamePlus.Remove(name);
                }
            }
        }

        public bool TryReadPrayerUseMetadata(
            object effect,
            out float effectTime,
            out bool usePrayerDurationModifier,
            out string diagnostic)
        {
            effectTime = 0f;
            usePrayerDurationModifier = false;
            if (!(effect is ModItemEffectOnPrayerUse))
            {
                diagnostic = "the fake runtime can read prayer-use metadata only from ModItemEffectOnPrayerUse.";
                return false;
            }

            var probe = effect as IPrayerUseMetadataProbe;
            if (probe == null)
            {
                diagnostic = "the fake prayer-use fixture does not expose its protected metadata probe.";
                return false;
            }

            try
            {
                effectTime = probe.ReadEffectTime();
            }
            catch (Exception ex)
            {
                diagnostic = "reading protected Items metadata getter 'EffectTime' threw "
                    + ex.GetType().Name + ": " + ex.Message;
                return false;
            }

            try
            {
                usePrayerDurationModifier = probe.ReadUsePrayerDurationModifier();
            }
            catch (Exception ex)
            {
                diagnostic = "reading protected Items metadata getter 'UsePrayerDurationModifier' threw "
                    + ex.GetType().Name + ": " + ex.Message;
                return false;
            }

            diagnostic = null!;
            return true;
        }

        public bool TryReadAbilityMetadata(
            object effect,
            out string abilityName,
            out float effectTime,
            out string diagnostic)
        {
            return ItemsExtensionAdapter.TryReadAbilityMetadataCore(
                effect, out abilityName, out effectTime, out diagnostic);
        }

        internal FakeAbility InstallAbility(string abilityName)
        {
            var ability = new FakeAbility(abilityName);
            _availableAbilities.Add(abilityName, ability);
            return ability;
        }

        internal bool RemoveAbility(string abilityName)
        {
            return _availableAbilities.Remove(abilityName);
        }

        internal FakeAbility? ResolveAbility(string? abilityName)
        {
            return abilityName != null && _availableAbilities.TryGetValue(abilityName, out FakeAbility ability)
                ? ability
                : null;
        }

        internal FakeVanillaItem InstallItem(string id, VanillaItemFamily family)
        {
            var item = new FakeVanillaItem(id, family);
            _liveItems[Key(family, id)] = item;
            Events.Add("live-created:" + id);
            return item;
        }

        /// <summary>
        /// Plain-data scene transition that keeps the persistent inventory objects and their
        /// Items hosts. It deliberately produces no host lifecycle message or factory callback.
        /// </summary>
        internal void TransitionSceneKeepingInventory()
        {
            Events.Add("unity:SceneLoaded:preserved-inventory");
        }

        /// <summary>
        /// Plain-data save replay that keeps the same live objects and Items hosts. Stats has no
        /// part in replay: this emits no host lifecycle, and only later natural Items messages
        /// may reach the authors through their existing hosts.
        /// </summary>
        internal void ReplaySaveKeepingInventory()
        {
            Events.Add("save:ReplayKeepingInventory");
        }

        /// <summary>
        /// Plain-data reset/new-game/save-reload recreation. Unity destroys the old object's
        /// effect hosts exactly once, then the game creates a distinct inventory object.
        /// </summary>
        internal FakeVanillaItem RecreateItem(string id, VanillaItemFamily family)
        {
            string key = Key(family, id);
            if (_liveItems.TryGetValue(key, out FakeVanillaItem oldItem))
            {
                foreach (FakeVanillaItemEffectHost host in Hosts)
                {
                    if (!host.Destroyed && ReferenceEquals(host.Target, oldItem))
                    {
                        host.DestroyByUnity();
                    }
                }

                _liveItems.Remove(key);
                Events.Add("live-released:" + id);
            }

            return InstallItem(id, family);
        }

        /// <summary>
        /// Models the external owner's notice that Unity destruction is pending. The author is
        /// not disposed yet; a later DestroyByUnity disposes it exactly once.
        /// </summary>
        internal void NotifyHostPendingDestruction(FakeVanillaItemEffectHost host)
        {
            if (host.Destroyed)
            {
                return;
            }

            Events.Add("unity:BeginDestroy:" + host.Registration.ItemId);
            TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.NotifyPendingDestruction(host);
            TrackedEffectHostRegistry<FakeItemComponent>.NotifyPendingDestruction(host);
        }

        internal FakeVanillaItemEffectHost InstallUntrackedExistingItemsHost(FakeVanillaItem target)
        {
            var existing = new FakeVanillaItemEffectHost(
                this,
                target,
                null!,
                new RecordingEquipEffect());
            Hosts.Add(existing);
            return existing;
        }

        internal void FailResolutionFor(string id)
        {
            _resolveFailures.Add(id);
        }

        internal void StopFailingResolutionFor(string id)
        {
            _resolveFailures.Remove(id);
        }

        public object ResolveVanillaItem(string itemId, VanillaItemFamily family, out string diagnostic)
        {
            Events.Add("runtime:Resolve:" + itemId);
            if (_resolveFailures.Contains(itemId))
            {
                throw new InvalidOperationException("Simulated inventory lookup failure for " + itemId);
            }

            if (ResolveDiagnostic != null)
            {
                diagnostic = ResolveDiagnostic;
                return null!;
            }

            if (_liveItems.TryGetValue(Key(family, itemId), out FakeVanillaItem item))
            {
                diagnostic = null!;
                return item;
            }

            diagnostic = "No live item " + itemId + " exists in the requested family.";
            return null!;
        }

        public object MountVanillaItemEffect(
            object vanillaItem,
            VanillaItemEffectRegistration registration,
            object effect,
            out string diagnostic)
        {
            Events.Add("runtime:MountAttempt:" + registration.ItemId);
            if (MountThrows)
            {
                throw new InvalidOperationException("Simulated Items AddComponent/SetEffect exception.");
            }

            if (MountDiagnostic != null)
            {
                diagnostic = MountDiagnostic;
                return null!;
            }

            if (ReturnExistingHostOnNextMount != null)
            {
                // Fault injection for a misbehaving boundary: report an existing host instead of
                // provisioning a fresh component. No author callback or tracking change occurs.
                FakeVanillaItemEffectHost existingHost = ReturnExistingHostOnNextMount;
                ReturnExistingHostOnNextMount = null;
                Events.Add("runtime:MountReturnedExistingHost:" + existingHost.Registration.ItemId);
                diagnostic = null!;
                return existingHost;
            }

            var target = (FakeVanillaItem)vanillaItem;
            foreach (FakeVanillaItemEffectHost existing in Hosts)
            {
                if (existing.Destroyed || !ReferenceEquals(existing.Target, target))
                {
                    continue;
                }

                bool isTracked = TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.IsTracked(existing);
                if (ItemsExtensionAdapter.ConflictsWithExistingItemsHost(isTracked))
                {
                    diagnostic = "Simulated untracked existing Items host on the target; refusing to adopt or share it.";
                    return null!;
                }
            }

            // Model the production order: the new host is its own component, tracked for
            // provenance, and only then handed to Items' SetEffect (which maps metadata, then
            // invokes the author's Initialize).
            var host = new FakeVanillaItemEffectHost(this, target, registration, effect);
            Hosts.Add(host);
            TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.Track(host);
            TrackedEffectHostRegistry<FakeItemComponent>.Track(host);
            if (target.TimingTarget != null)
            {
                target.TimingTarget.Components.Add(host);
            }
            try
            {
                host.InitializeFromItemsHost();
            }
            catch (Exception ex)
            {
                Events.Add("items-host:SetEffectThrew:" + registration.ItemId);
                TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.NotifyPendingDestruction(host);
                TrackedEffectHostRegistry<FakeItemComponent>.NotifyPendingDestruction(host);
                diagnostic = "Simulated internal Items host rejected SetEffect/author initialization ("
                    + ex.GetType().Name + ": " + ex.Message + "); the host was retired.";
                return null!;
            }

            diagnostic = null!;
            return host;
        }

        private static string Key(VanillaItemFamily family, string id) => family + ":" + id;
    }

    internal sealed class FakeVanillaItem
    {
        internal FakeVanillaItem(string id, VanillaItemFamily family)
        {
            Id = id;
            Family = family;
        }

        internal string Id { get; }
        internal VanillaItemFamily Family { get; }
        internal bool PreserveInNewGamePlus { get; set; }
        internal FakeItemTarget? TimingTarget { get; set; }
    }

    /// <summary>Plain data for the Unity ability component that Items resolves by name.</summary>
    internal sealed class FakeAbility
    {
        internal FakeAbility(string name)
        {
            Name = name;
        }

        internal string Name { get; }
        internal bool IsUsingAbility { get; set; }
    }

    /// <summary>
    /// Plain-data model of the lifecycle that Items' ModItemEffectSystem forwards from Unity
    /// messages. The fake runtime calls author probes directly as a stand-in for Items; for
    /// prayer-use it also models Items' separate getter reread during SetSystemProperties.
    /// Stats production code only receives this opaque host object from the boundary.
    /// </summary>
    internal sealed class FakeVanillaItemEffectHost : FakeItemComponent
    {
        private readonly FakeVanillaItemEffectRuntime _runtime;
        private readonly IAuthorHostProbe _author;
        private FakeAbility? _resolvedAbility;
        private bool _abilityBeingCasted;
        private bool _abilityWasCasted;

        internal FakeVanillaItemEffectHost(
            FakeVanillaItemEffectRuntime runtime,
            FakeVanillaItem target,
            VanillaItemEffectRegistration registration,
            object effect)
            : base(typeof(ObjectEffect))
        {
            _runtime = runtime;
            Target = target;
            Registration = registration;
            Effect = effect;
            _author = (IAuthorHostProbe)effect;
            VanillaItemEffectMetadataBaseline? baseline = registration == null ? null : registration.MetadataBaseline;
            IsAbilityHost = registration != null
                && registration.Trigger == VanillaItemEffectTrigger.OnAbility
                && baseline != null;
            if (IsAbilityHost)
            {
                HostEffectType = "OnAbilityCast";
                MappedTriggerOnlyOnce = true;
                MappedUseWhenCastingPrayer = true;
                MappedUsePrayerDurationAddition = false;
            }
            else
            {
                HostEffectType = "OnEquip";
            }
        }

        internal FakeVanillaItem Target { get; }
        internal VanillaItemEffectRegistration Registration { get; }
        internal object Effect { get; }
        internal bool Initialized { get; private set; }

        // ObjectEffect.IsApplied is set from OnApplyEffect()'s return value. Items returns true
        // even when its shared flag suppresses the author's ApplyEffect call, so host state and
        // whether the author was actually applied must be tracked separately.
        internal bool Applied { get; private set; }
        internal bool AuthorApplied { get; private set; }
        internal readonly List<string> Operations = new();
        internal int ItemsEffectType { get; private set; }
        internal bool OnceOnlyAcquire => ItemsEffectType == 9;
        internal bool PersistentAcquire => ItemsEffectType == 3;

        /// <summary>The OnUse configuration the pinned Items prayer-use base applies in SetSystemProperties.</summary>
        internal ObjectEffectValues? PrayerUseConfiguration => (ObjectEffectValues?)Values;

        /// <summary>Typed view of the mapped values used by the prayer-use timing seam.</summary>
        internal ObjectEffectValues MappedValues => (ObjectEffectValues)Values;

        // Plain-data mapping of the Items host settings. For ability hosts, Items SetEffect ->
        // SetSystemProperties reads the author's current protected getters while mounting, not
        // the registration's accepted baseline. InitializeFromItemsHost models that read order.
        internal bool IsAbilityHost { get; }
        internal string HostEffectType { get; }
        internal string? MappedAbilityName { get; private set; }
        internal float MappedEffectTime { get; private set; }
        internal bool MappedTriggerOnlyOnce { get; }
        internal bool MappedUseWhenCastingPrayer { get; }
        internal bool MappedUsePrayerDurationAddition { get; }
        internal bool MappedLimitTime { get; private set; }

        internal float RemainingEffectTime { get; private set; }
        internal bool AbilityBeingCasted => _abilityBeingCasted;
        internal bool AbilityWasCasted => _abilityWasCasted;
        internal FakeAbility? ResolvedAbility => _resolvedAbility;

        internal void InitializeFromItemsHost()
        {
            if (Initialized || Destroyed)
            {
                throw new InvalidOperationException("The fake Items host initialized twice or after destruction.");
            }

            if (Effect is ModItemEffectOnAcquire)
            {
                // Items' SetSystemProperties reads the protected getter itself. The fake reads
                // the same author fixture through its test probe and retains only plain data.
                var metadata = Effect as IAuthorAcquireMetadataProbe;
                if (metadata == null)
                {
                    throw new InvalidOperationException(
                        "The fake Items host requires an IAuthorAcquireMetadataProbe author fixture.");
                }

                ItemsEffectType = metadata.InvokeReadActivateOnce() ? 9 : 3;
            }

            if (Registration.Trigger == VanillaItemEffectTrigger.OnPrayerUse)
            {
                // The pinned Items 0.2.0 ModItemEffectSystem.SetEffect first calls the author's
                // SetSystemProperties. ModItemEffectOnPrayerUse reads both protected getters again
                // for its own mapping; these are separate from Stats' registration validation read.
                var metadata = (IPrayerUseMetadataProbe)_author;
                var configuration = new ObjectEffectValues();
                Values = configuration;

                // Model SetSystemProperties assignment order so a throwing reread leaves exactly
                // the fields already assigned by Items and never reaches author Initialize.
                EffectType = ObjectEffect.EffectType.OnUse;
                configuration.effectType = ObjectEffect.EffectType.OnUse;
                LimitTime = true;
                configuration.limitTime = true;

                float mappedEffectTime = metadata.ReadEffectTime();
                EffectTime = mappedEffectTime;
                configuration.effectTime = mappedEffectTime;
                configuration.onlyWhenUsingPrayer = true;

                bool mappedModifier = metadata.ReadUsePrayerDurationModifier();
                configuration.usePrayerDurationAddition = mappedModifier;
                configuration.useWhenCastingPrayer = true;
            }
            if (IsAbilityHost)
            {
                // Items' ModItemEffectOnAbility.SetSystemProperties reads AbilityName once and
                // EffectTime twice (LimitTime comparison, then assignment) before Initialize.
                if (!(_author is IAbilityAuthoringProbe getterProbe))
                {
                    throw new InvalidOperationException("The ability author fixture does not expose its protected getters to the Items host model.");
                }

                string abilityName = getterProbe.InvokeAbilityName();
                bool limitTime = getterProbe.InvokeEffectTime() > 0f;
                float effectTime = getterProbe.InvokeEffectTime();
                MappedAbilityName = abilityName;
                MappedLimitTime = limitTime;
                MappedEffectTime = effectTime;
            }
            Initialized = true;
            Operations.Add("Initialize");
            _runtime.Events.Add("items-host:Initialize:" + Registration.ItemId);
            _author.InvokeInitialize();
        }

        /// <summary>
        /// Models the natural OnAdquisition message reaching an Items OnAdquisition host
        /// (effectType 9). The shared item-ID flag and persistence bit are owned by the fake
        /// runtime, not by the author fixture or the Stats registry.
        /// </summary>
        internal void AcquireByItemsHost()
        {
            if (Destroyed)
            {
                Operations.Add("AcquireAfterDestroy");
                return;
            }

            Operations.Add("Acquire");
            _runtime.Events.Add("natural:OnAdquisition:" + Registration.ItemId);
            if (!OnceOnlyAcquire || Applied)
            {
                return;
            }

            string flagName = Target.Id.ToUpper() + "_EFFECT";
            // ObjectEffect.ApplyEffect assigns IsApplied = OnApplyEffect(). Items'
            // OnApplyEffect returns true both when the recorded flag skips the author and when
            // the author was actually invoked, so the host is applied in either case.
            Applied = true;
            if (_runtime.GetGameFlag(flagName))
            {
                return;
            }

            _runtime.SetGameFlag(flagName, true, Target.PreserveInNewGamePlus);
            AuthorApplied = true;
            _author.InvokeApply();
        }

        /// <summary>
        /// Models an add/owned message reaching an OnInitialization host (effectType 3).
        /// Persistent acquire effects apply per ownership cycle without touching acquisition flags.
        /// </summary>
        internal void AddOwnershipByItemsHost()
        {
            if (Destroyed)
            {
                Operations.Add("AddOwnershipAfterDestroy");
                return;
            }

            Operations.Add("AddOwnership");
            _runtime.Events.Add("natural:OnAddInventoryObject:" + Registration.ItemId);
            if (!PersistentAcquire)
            {
                return;
            }

            // ObjectEffect.OnAddInventoryObject calls ApplyEffect for OnInitialization on every
            // add, even when the host is already applied. Its duplicate guard also excludes
            // OnInitialization, so Items reaches the author's ApplyEffect again each time.
            Applied = true;
            AuthorApplied = true;
            _author.InvokeApply();
        }

        internal void RemoveOwnershipByItemsHost()
        {
            if (Destroyed)
            {
                Operations.Add("RemoveOwnershipAfterDestroy");
                return;
            }

            Operations.Add("RemoveOwnership");
            _runtime.Events.Add("natural:OnRemoveInventoryObject:" + Registration.ItemId);
            if (!PersistentAcquire || !Applied)
            {
                return;
            }

            Applied = false;
            AuthorApplied = false;
            _author.InvokeRemove();
        }

        internal void EquipByItemsHost()
        {
            if (Destroyed)
            {
                Operations.Add("EquipAfterDestroy");
                return;
            }

            Operations.Add("Equip");
            _runtime.Events.Add("natural:OnEquipInventoryObject:" + Registration.ItemId);
            if (Applied)
            {
                return;
            }

            if (IsAbilityHost)
            {
                // Items OnEquip for OnAbilityCast arms the host and resolves the named ability
                // component; it does not call the author's ApplyEffect on equip.
                Applied = true;
                _resolvedAbility = _runtime.ResolveAbility(MappedAbilityName);
                return;
            }

            Applied = true;
            AuthorApplied = true;
            _author.InvokeApply();
        }

        internal void UnequipByItemsHost()
        {
            if (Destroyed)
            {
                Operations.Add("UnequipAfterDestroy");
                return;
            }

            Operations.Add("Unequip");
            _runtime.Events.Add("natural:OnUnEquipInventoryObject:" + Registration.ItemId);
            if (!Applied)
            {
                return;
            }

            if (IsAbilityHost)
            {
                // Items' OnUnEquipInventoryObject for OnAbilityCast clears IsApplied,
                // abilityWasCasted and timeLeft, then invokes OnRemoveEffect. It deliberately
                // leaves the private abilityIsBeingCasted latch alone.
                _abilityWasCasted = false;
                RemainingEffectTime = 0f;
                Applied = false;
                _author.InvokeRemove();
                return;
            }

            Applied = false;
            AuthorApplied = false;
            _author.InvokeRemove();
        }

        internal void UpdateByItemsHost(float deltaTime = 0f)
        {
            if (Destroyed)
            {
                Operations.Add("UpdateAfterDestroy");
                return;
            }

            Operations.Add("Update");
            // ObjectEffect.Update checks only the host's IsApplied, which Items sets to true
            // even when a recorded once-only flag prevented the author's ApplyEffect.
            if (!Applied)
            {
                return;
            }

            if (IsAbilityHost)
            {
                UpdateAbilityByItemsHost(deltaTime);
                return;
            }

            _author.InvokeUpdate();
        }

        private void UpdateAbilityByItemsHost(float deltaTime)
        {
            FakeAbility? ability = _resolvedAbility;
            if (ability == null)
            {
                return;
            }

            if (ability.IsUsingAbility && !_abilityBeingCasted)
            {
                _abilityBeingCasted = true;
                _abilityWasCasted = true;
                if (MappedTriggerOnlyOnce)
                {
                    _author.InvokeApply();
                    RemainingEffectTime = MappedLimitTime ? MappedEffectTime : 0f;
                }
            }
            else if (!ability.IsUsingAbility && _abilityBeingCasted)
            {
                _abilityBeingCasted = false;
                if (MappedTriggerOnlyOnce && !MappedLimitTime)
                {
                    _author.InvokeRemove();
                }
            }

            _author.InvokeUpdate();

            // The positive-duration branch follows the Items ability host timer: it starts on
            // apply, keeps counting after the cast ends, and removal happens at expiry. Zero
            // duration never starts this timer; its RemoveEffect is driven by cast end above.
            if (RemainingEffectTime <= 0f
                || (!MappedUseWhenCastingPrayer && ability.IsUsingAbility)
                || (MappedTriggerOnlyOnce && !MappedLimitTime)
                || !_abilityWasCasted)
            {
                return;
            }

            RemainingEffectTime -= deltaTime;
            if (RemainingEffectTime <= 0f)
            {
                RemainingEffectTime = 0f;
                _author.InvokeRemove();
            }
        }

        internal void DestroyByUnity()
        {
            if (Destroyed)
            {
                return;
            }

            Operations.Add("Destroy");
            _runtime.Events.Add("unity:OnDestroy:" + Registration.ItemId);
            TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.NotifyPendingDestruction(this);
            TrackedEffectHostRegistry<FakeItemComponent>.NotifyPendingDestruction(this);
            _author.InvokeDispose();
            Destroyed = true;
        }
    }

    public interface IAuthorHostProbe
    {
        void InvokeInitialize();
        void InvokeApply();
        void InvokeRemove();
        void InvokeUpdate();
        void InvokeDispose();
    }

    public interface IAuthorAcquireMetadataProbe
    {
        bool InvokeReadActivateOnce();
    }

    /// <summary>Lets the fake Items runtime read fixture getters as author metadata would be read.</summary>
    public interface IPrayerUseMetadataProbe
    {
        float ReadEffectTime();
        bool ReadUsePrayerDurationModifier();
    }

    /// <summary>
    /// Lets the plain-data Items host model invoke an ability author's protected metadata
    /// getters through their real overrides while modeling SetEffect/SetSystemProperties.
    /// Production reads the getters through ItemsExtensionAdapter and never uses this probe.
    /// </summary>
    public interface IAbilityAuthoringProbe
    {
        string InvokeAbilityName();
        float InvokeEffectTime();
    }

    /// <summary>Concrete external-author-shaped fixture; not an Items host.</summary>
    public class RecordingEquipEffect : ModItemEffectOnEquip, IAuthorHostProbe
    {
        public readonly List<string> Lifecycle = new();
        public bool ThrowOnInitialize { get; set; }

        protected override void Initialize()
        {
            Lifecycle.Add("Initialize");
            if (ThrowOnInitialize)
            {
                throw new InvalidOperationException("Simulated author Initialize exception propagated by Items SetEffect.");
            }
        }

        protected override void ApplyEffect() => Lifecycle.Add("ApplyEffect");
        protected override void RemoveEffect() => Lifecycle.Add("RemoveEffect");
        protected override void Update() => Lifecycle.Add("Update");
        protected override void Dispose() => Lifecycle.Add("Dispose");

        void IAuthorHostProbe.InvokeInitialize() => Initialize();
        void IAuthorHostProbe.InvokeApply() => ApplyEffect();
        void IAuthorHostProbe.InvokeRemove() => RemoveEffect();
        void IAuthorHostProbe.InvokeUpdate() => Update();
        void IAuthorHostProbe.InvokeDispose() => Dispose();
    }

    public class DerivedRecordingEquipEffect : RecordingEquipEffect
    {
    }

    public class SecondRecordingEquipEffect : RecordingEquipEffect
    {
    }

    public class GenericEquipEffect<T> : ModItemEffectOnEquip, IAuthorHostProbe
    {
        public readonly List<string> Lifecycle = new();

        protected override void Initialize() => Lifecycle.Add("Initialize");
        protected override void ApplyEffect() => Lifecycle.Add("ApplyEffect");
        protected override void RemoveEffect() => Lifecycle.Add("RemoveEffect");

        void IAuthorHostProbe.InvokeInitialize() => Initialize();
        void IAuthorHostProbe.InvokeApply() => ApplyEffect();
        void IAuthorHostProbe.InvokeRemove() => RemoveEffect();
        void IAuthorHostProbe.InvokeUpdate() { }
        void IAuthorHostProbe.InvokeDispose() { }
    }

    /// <summary>
    /// Concrete external-author-shaped ability fixture with observable getter reads and a
    /// plain-data author lifecycle. The fake runtime stands in for Items when it calls these
    /// probe methods; the production adapter never sees this interface.
    /// </summary>
    public class RecordingAbilityEffect : ModItemEffectOnAbility, IAuthorHostProbe, IAbilityAuthoringProbe
    {
        public readonly List<string> Lifecycle = new();
        public int AbilityNameReads { get; private set; }
        public int EffectTimeReads { get; private set; }
        public string? ConfiguredAbilityName { get; set; } = "TestAbility";
        public float ConfiguredEffectTime { get; set; }
        public Exception? AbilityNameException { get; set; }
        public Exception? EffectTimeException { get; set; }

        protected override string AbilityName
        {
            get
            {
                AbilityNameReads++;
                if (AbilityNameException != null)
                {
                    throw AbilityNameException;
                }

                return ConfiguredAbilityName!;
            }
        }

        protected override float EffectTime
        {
            get
            {
                EffectTimeReads++;
                if (EffectTimeException != null)
                {
                    throw EffectTimeException;
                }

                return ConfiguredEffectTime;
            }
        }

        protected override void Initialize() => Lifecycle.Add("Initialize");
        protected override void ApplyEffect() => Lifecycle.Add("ApplyEffect");
        protected override void RemoveEffect() => Lifecycle.Add("RemoveEffect");
        protected override void Update() => Lifecycle.Add("Update");
        protected override void Dispose() => Lifecycle.Add("Dispose");

        void IAuthorHostProbe.InvokeInitialize() => Initialize();
        void IAuthorHostProbe.InvokeApply() => ApplyEffect();
        void IAuthorHostProbe.InvokeRemove() => RemoveEffect();
        void IAuthorHostProbe.InvokeUpdate() => Update();
        void IAuthorHostProbe.InvokeDispose() => Dispose();
        string IAbilityAuthoringProbe.InvokeAbilityName() => AbilityName;
        float IAbilityAuthoringProbe.InvokeEffectTime() => EffectTime;
    }

    public class DerivedRecordingAbilityEffect : RecordingAbilityEffect
    {
    }

    public class OtherAbilityEffect : ModItemEffectOnAbility, IAuthorHostProbe, IAbilityAuthoringProbe
    {
        protected override string AbilityName => "TestAbility";
        protected override float EffectTime => 0f;
        protected override void ApplyEffect() { }
        protected override void RemoveEffect() { }

        void IAuthorHostProbe.InvokeInitialize() { }
        void IAuthorHostProbe.InvokeApply() { }
        void IAuthorHostProbe.InvokeRemove() { }
        void IAuthorHostProbe.InvokeUpdate() { }
        void IAuthorHostProbe.InvokeDispose() { }
        string IAbilityAuthoringProbe.InvokeAbilityName() => AbilityName;
        float IAbilityAuthoringProbe.InvokeEffectTime() => EffectTime;
    }

    public class OtherPrayerEffect : RecordingPrayerUseEffect
    {
    }

    /// <summary>Concrete external-author-shaped acquire fixture, not an Items host.</summary>
    public class RecordingAcquireEffect : ModItemEffectOnAcquire, IAuthorHostProbe, IAuthorAcquireMetadataProbe
    {
        private bool _activateOnce;

        public RecordingAcquireEffect() : this(false)
        {
        }

        public RecordingAcquireEffect(bool activateOnce)
        {
            _activateOnce = activateOnce;
        }

        public readonly List<string> Lifecycle = new();
        public bool ActivateOnceValue
        {
            get => _activateOnce;
            set => _activateOnce = value;
        }

        public int ActivateOnceReads { get; private set; }
        public Exception? ActivateOnceFailure { get; set; }
        public bool ThrowOnInitialize { get; set; }

        protected override bool ActivateOnce
        {
            get
            {
                ActivateOnceReads++;
                if (ActivateOnceFailure != null)
                {
                    throw ActivateOnceFailure;
                }

                return _activateOnce;
            }
        }

        protected override void Initialize()
        {
            Lifecycle.Add("Initialize");
            if (ThrowOnInitialize)
            {
                throw new InvalidOperationException("Simulated acquire author Initialize exception.");
            }
        }

        protected override void ApplyEffect() => Lifecycle.Add("ApplyEffect");
        protected override void RemoveEffect() => Lifecycle.Add("RemoveEffect");
        protected override void Update() => Lifecycle.Add("Update");
        protected override void Dispose() => Lifecycle.Add("Dispose");

        bool IAuthorAcquireMetadataProbe.InvokeReadActivateOnce() => ActivateOnce;
        void IAuthorHostProbe.InvokeInitialize() => Initialize();
        void IAuthorHostProbe.InvokeApply() => ApplyEffect();
        void IAuthorHostProbe.InvokeRemove() => RemoveEffect();
        void IAuthorHostProbe.InvokeUpdate() => Update();
        void IAuthorHostProbe.InvokeDispose() => Dispose();
    }

    public class SecondRecordingAcquireEffect : RecordingAcquireEffect
    {
        public SecondRecordingAcquireEffect(bool activateOnce) : base(activateOnce)
        {
        }
    }

    public class OtherAcquireEffect : RecordingAcquireEffect
    {
        public OtherAcquireEffect() : base(false)
        {
        }
    }

    /// <summary>External-author-shaped prayer-use fixture with observable metadata reads and lifecycle.</summary>
    public class RecordingPrayerUseEffect : ModItemEffectOnPrayerUse, IAuthorHostProbe, IPrayerUseMetadataProbe
    {
        public readonly List<string> Lifecycle = new();
        public int EffectTimeReads { get; private set; }
        public int UsePrayerDurationModifierReads { get; private set; }
        public float EffectTimeValue { get; set; } = 2.5f;
        public bool UsePrayerDurationModifierValue { get; set; }
        public Exception? EffectTimeFailure { get; set; }
        public Exception? UsePrayerDurationModifierFailure { get; set; }
        public float? SecondEffectTimeValue { get; set; }
        public bool? SecondUsePrayerDurationModifierValue { get; set; }
        public Exception? SecondEffectTimeFailure { get; set; }
        public Exception? SecondUsePrayerDurationModifierFailure { get; set; }
        public Exception? InitializeFailure { get; set; }

        protected override float EffectTime
        {
            get
            {
                EffectTimeReads++;
                if (EffectTimeReads > 1)
                {
                    if (SecondEffectTimeFailure != null)
                    {
                        throw SecondEffectTimeFailure;
                    }

                    if (SecondEffectTimeValue.HasValue)
                    {
                        return SecondEffectTimeValue.Value;
                    }
                }

                if (EffectTimeFailure != null)
                {
                    throw EffectTimeFailure;
                }

                return EffectTimeValue;
            }
        }

        protected override bool UsePrayerDurationModifier
        {
            get
            {
                UsePrayerDurationModifierReads++;
                if (UsePrayerDurationModifierReads > 1)
                {
                    if (SecondUsePrayerDurationModifierFailure != null)
                    {
                        throw SecondUsePrayerDurationModifierFailure;
                    }

                    if (SecondUsePrayerDurationModifierValue.HasValue)
                    {
                        return SecondUsePrayerDurationModifierValue.Value;
                    }
                }

                if (UsePrayerDurationModifierFailure != null)
                {
                    throw UsePrayerDurationModifierFailure;
                }

                return UsePrayerDurationModifierValue;
            }
        }

        protected override void Initialize()
        {
            Lifecycle.Add("Initialize");
            if (InitializeFailure != null)
            {
                throw InitializeFailure;
            }
        }
        protected override void ApplyEffect() => Lifecycle.Add("ApplyEffect");
        protected override void RemoveEffect() => Lifecycle.Add("RemoveEffect");
        protected override void Update() => Lifecycle.Add("Update");
        protected override void Dispose() => Lifecycle.Add("Dispose");

        void IAuthorHostProbe.InvokeInitialize() => Initialize();
        void IAuthorHostProbe.InvokeApply() => ApplyEffect();
        void IAuthorHostProbe.InvokeRemove() => RemoveEffect();
        void IAuthorHostProbe.InvokeUpdate() => Update();
        void IAuthorHostProbe.InvokeDispose() => Dispose();
        float IPrayerUseMetadataProbe.ReadEffectTime() => EffectTime;
        bool IPrayerUseMetadataProbe.ReadUsePrayerDurationModifier() => UsePrayerDurationModifier;
    }

    public class DerivedRecordingPrayerUseEffect : RecordingPrayerUseEffect
    {
    }

    public class SecondRecordingPrayerUseEffect : RecordingPrayerUseEffect
    {
    }
}
