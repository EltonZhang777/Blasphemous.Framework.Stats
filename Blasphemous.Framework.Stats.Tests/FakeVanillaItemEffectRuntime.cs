using Blasphemous.Framework.Items;
using Blasphemous.Framework.Stats.ItemExtensions;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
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
        private readonly HashSet<string> _resolveFailures = new();
        private readonly Dictionary<string, bool> _gameFlags = new(StringComparer.Ordinal);
        private readonly Dictionary<string, bool> _gameFlagNewGamePlus = new(StringComparer.Ordinal);

        internal readonly List<string> Events = new();
        internal readonly List<FakeVanillaItemEffectHost> Hosts = new();

        internal string? ResolveDiagnostic { get; set; }
        internal string? MountDiagnostic;
        internal bool MountThrows;
        internal int GameFlagWrites { get; private set; }

        public Type EffectBaseType => typeof(ModItemEffect);

        public Type[] TriggerBaseTypes =>
        [
            typeof(ModItemEffectOnEquip),
            typeof(ModItemEffectOnAbility),
            typeof(ModItemEffectOnPrayerUse),
            typeof(ModItemEffectOnAcquire),
        ];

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

        internal FakeVanillaItem InstallItem(string id, VanillaItemFamily family)
        {
            var item = new FakeVanillaItem(id, family);
            _liveItems[Key(family, id)] = item;
            Events.Add("live-created:" + id);
            return item;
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

            var target = (FakeVanillaItem)vanillaItem;
            foreach (FakeVanillaItemEffectHost existing in Hosts)
            {
                if (!ReferenceEquals(existing.Target, target))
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
            // provenance, and only then handed to Items' SetEffect (which initializes the author).
            var host = new FakeVanillaItemEffectHost(this, target, registration, effect);
            Hosts.Add(host);
            TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.Track(host);
            try
            {
                host.InitializeFromItemsHost();
            }
            catch (Exception ex)
            {
                Events.Add("items-host:InitializeThrew:" + registration.ItemId);
                TrackedEffectHostRegistry<FakeVanillaItemEffectHost>.NotifyPendingDestruction(host);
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
    }

    /// <summary>
    /// Plain-data model of the lifecycle that Items' ModItemEffectSystem forwards from Unity
    /// messages. The fake runtime calls author probes directly as a stand-in for Items; Stats
    /// production code only receives this opaque host object from the boundary.
    /// </summary>
    internal sealed class FakeVanillaItemEffectHost
    {
        private readonly FakeVanillaItemEffectRuntime _runtime;
        private readonly IAuthorHostProbe _author;

        internal FakeVanillaItemEffectHost(
            FakeVanillaItemEffectRuntime runtime,
            FakeVanillaItem target,
            VanillaItemEffectRegistration registration,
            object effect)
        {
            _runtime = runtime;
            Target = target;
            Registration = registration;
            Effect = effect;
            _author = (IAuthorHostProbe)effect;
        }

        internal FakeVanillaItem Target { get; }
        internal VanillaItemEffectRegistration Registration { get; }
        internal object Effect { get; }
        internal bool Initialized { get; private set; }
        internal bool Destroyed { get; private set; }

        // ObjectEffect.IsApplied is set from OnApplyEffect()'s return value. Items returns true
        // even when its shared flag suppresses the author's ApplyEffect call, so host state and
        // whether the author was actually applied must be tracked separately.
        internal bool Applied { get; private set; }
        internal bool AuthorApplied { get; private set; }
        internal readonly List<string> Operations = new();
        internal int ItemsEffectType { get; private set; }
        internal bool OnceOnlyAcquire => ItemsEffectType == 9;
        internal bool PersistentAcquire => ItemsEffectType == 3;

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

            Applied = false;
            AuthorApplied = false;
            _author.InvokeRemove();
        }

        internal void UpdateByItemsHost()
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

            _author.InvokeUpdate();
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

    public class OtherAbilityEffect : ModItemEffectOnAbility
    {
        protected override string AbilityName => "TestAbility";
        protected override float EffectTime => 0f;
        protected override void ApplyEffect() { }
        protected override void RemoveEffect() { }
    }

    public class OtherPrayerEffect : ModItemEffectOnPrayerUse
    {
        protected override float EffectTime => 1f;
        protected override bool UsePrayerDurationModifier => false;
        protected override void ApplyEffect() { }
        protected override void RemoveEffect() { }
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
}
