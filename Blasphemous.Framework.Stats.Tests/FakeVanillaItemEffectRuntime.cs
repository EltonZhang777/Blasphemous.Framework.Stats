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

        internal readonly List<string> Events = new();
        internal readonly List<FakeVanillaItemEffectHost> Hosts = new();

        internal string? ResolveDiagnostic { get; set; }
        internal string? MountDiagnostic;
        internal bool MountThrows;

        public Type EffectBaseType => typeof(ModItemEffect);

        public Type[] TriggerBaseTypes =>
        [
            typeof(ModItemEffectOnEquip),
            typeof(ModItemEffectOnAbility),
            typeof(ModItemEffectOnPrayerUse),
            typeof(ModItemEffectOnAcquire),
        ];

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
        internal bool Applied { get; private set; }
        internal readonly List<string> Operations = new();

        internal void InitializeFromItemsHost()
        {
            if (Initialized || Destroyed)
            {
                throw new InvalidOperationException("The fake Items host initialized twice or after destruction.");
            }

            Initialized = true;
            Operations.Add("Initialize");
            _runtime.Events.Add("items-host:Initialize:" + Registration.ItemId);
            _author.InvokeInitialize();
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

    public class OtherAcquireEffect : ModItemEffectOnAcquire
    {
        protected override bool ActivateOnce => false;
        protected override void ApplyEffect() { }
        protected override void RemoveEffect() { }
    }
}
