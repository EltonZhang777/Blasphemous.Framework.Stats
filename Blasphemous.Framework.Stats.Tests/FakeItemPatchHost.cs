using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Framework.Inventory;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// A plain-data <see cref="IItemPatchHost"/> so the applier and the item pass can be exercised
    /// without the game runtime or any Unity type.
    /// </summary>
    internal sealed partial class FakeItemPatchHost : IItemPatchHost
    {
        private readonly Dictionary<string, FakeItemTarget> _targets = [];
        private readonly List<string> _calls = [];
        private readonly List<string> _diagnostics = [];

        internal IReadOnlyList<string> Calls => _calls;
        internal IReadOnlyList<string> Diagnostics => _diagnostics;
        internal int RecomputeEffectTimeCallCount { get; private set; }

        internal IEnumerable<FakeItemTarget> Targets => _targets.Values;

        /// <summary>Test hook for native component creation after the fake host adds it.</summary>
        internal Action<FakeItemComponent> ComponentCreated { get; set; } = _ => { };

        /// <summary>Test hook for native value application; exceptions emulate a failed native apply.</summary>
        internal Action<FakeItemComponent, ObjectEffectValues> EffectValuesApplied { get; set; } = (_, _) => { };

        /// <summary>Test hook for the native unequip/remove path run by <see cref="DisableComponent"/>.</summary>
        internal Action<FakeItemComponent> ComponentDisabled { get; set; } = _ => { };

        internal FakeItemTarget AddTarget(string itemId, bool isPrayer = false)
        {
            var target = new FakeItemTarget(itemId, isPrayer);
            _targets[itemId] = target;
            return target;
        }

        internal void RemoveTarget(string itemId)
        {
            if (_targets.TryGetValue(itemId, out FakeItemTarget target))
                target.Alive = false;
            _targets.Remove(itemId);
        }

        internal FakeItemTarget Target(string itemId) => _targets[itemId];

        public object ResolveTarget(string itemId)
        {
            return _targets.TryGetValue(itemId, out FakeItemTarget target) ? target : null!;
        }

        public bool IsPrayer(object target) => ((FakeItemTarget)target).IsPrayer;

        public IEnumerable<object> GetComponents(object target)
        {
            return ((FakeItemTarget)target).Components.Where(component => !component.Destroyed).Cast<object>().ToList();
        }

        /// <summary>
        /// Provisions a component as an external host tracked by the fake bridge. The host answers
        /// provenance by this instance only; no script type is recorded as tracked.
        /// </summary>
        internal FakeItemComponent ProvisionTrackedEffect(
            FakeItemTarget target,
            Type scriptType,
            ObjectEffectValues values,
            float effectTime = 0f,
            bool limitTime = true,
            ObjectEffect.EffectType effectType = ObjectEffect.EffectType.OnUse,
            bool pendingDestruction = false)
        {
            var component = new FakeItemComponent(scriptType)
            {
                Values = values,
                EffectTime = effectTime,
                LimitTime = limitTime,
                EffectType = effectType,
            };
            target.Components.Add(component);
            TrackedEffectHostRegistry<FakeItemComponent>.Track(component);
            if (pendingDestruction)
                TrackedEffectHostRegistry<FakeItemComponent>.NotifyPendingDestruction(component);
            return component;
        }

        public bool IsTrackedEffect(object component)
        {
            if (!(component is FakeItemComponent fake))
                return false;

            if (fake.Destroyed)
                TrackedEffectHostRegistry<FakeItemComponent>.Untrack(fake);

            return TrackedEffectHostRegistry<FakeItemComponent>.IsTracked(fake);
        }

        public Type GetComponentType(object component) => ((FakeItemComponent)component).ScriptType;

        public void ReportDiagnostic(string message)
        {
            if (!string.IsNullOrEmpty(message))
                _diagnostics.Add(message);
        }

        public object AddComponent(object target, Type scriptType)
        {
            var component = new FakeItemComponent(scriptType);
            ((FakeItemTarget)target).Components.Add(component);
            _calls.Add($"add:{scriptType.Name}");
            ComponentCreated?.Invoke(component);
            return component;
        }

        public void DestroyComponent(object component)
        {
            var fake = (FakeItemComponent)component;
            if (RefuseTracked(fake, "destroy"))
                return;

            fake.Destroyed = true;
            _calls.Add($"destroy:{fake.ScriptType.Name}");
        }

        public void DisableComponent(object component)
        {
            var fake = (FakeItemComponent)component;
            if (RefuseTracked(fake, "disable"))
                return;

            fake.Disabled = true;
            _calls.Add($"disable:{fake.ScriptType.Name}");
            ComponentDisabled?.Invoke(fake);
        }

        public ObjectEffectValues ReadEffectValues(object component)
        {
            var fake = (FakeItemComponent)component;
            if (RefuseTracked(fake, "read a snapshot of"))
                return null!;

            ObjectEffectValues values = EffectTypeRegistry.CreateReadValuesInstance(
                fake.ScriptType, out string diagnostic);
            if (values == null)
            {
                ReportDiagnostic(diagnostic);
                return null!;
            }

            fake.ReadCount++;
            return fake.Values;
        }

        public void ApplyEffectValues(object component, ObjectEffectValues values)
        {
            var fake = (FakeItemComponent)component;
            if (RefuseTracked(fake, "apply JSON values to"))
                return;

            fake.AppliedValues = values;
            // New or recreated components start with no snapshot; native ApplyEffectValues writes
            // state that a later ReadEffectValues observes. Pre-seeded vanilla snapshots stay intact.
            if (fake.Values == null)
                fake.Values = values;
            _calls.Add($"apply-values:{fake.ScriptType.Name}");
            EffectValuesApplied?.Invoke(fake, values);
        }

        private bool RefuseTracked(FakeItemComponent component, string action)
        {
            if (!IsTrackedEffect(component))
                return false;

            ReportDiagnostic(
                $"Refusing to {action} tracked external effect host `{component.ScriptType.FullName}` " +
                "from the JSON item-patch machinery; the external host is left intact.");
            return true;
        }

        public bool ReadCarryOnStart(object target) => ((FakeItemTarget)target).CarryOnStart;

        public bool ReadPreserveInNewGamePlus(object target) => ((FakeItemTarget)target).PreserveInNewGamePlus;

        public void WriteCarryOnStart(object target, bool value)
        {
            ((FakeItemTarget)target).CarryOnStart = value;
            _calls.Add("write-carryonstart");
        }

        public void WritePreserveInNewGamePlus(object target, bool value)
        {
            ((FakeItemTarget)target).PreserveInNewGamePlus = value;
            _calls.Add("write-preserve");
        }

        public int ReadFervourCost(object target) => ((FakeItemTarget)target).FervourCost;

        public void WriteFervourCost(object target, int value)
        {
            ((FakeItemTarget)target).FervourCost = value;
            _calls.Add("write-fervour");
        }

        public Prayer.PrayerType ReadPrayerType(object target) => ((FakeItemTarget)target).PrayerType;

        public void WritePrayerType(object target, Prayer.PrayerType value)
        {
            ((FakeItemTarget)target).PrayerType = value;
            _calls.Add("write-prayertype");
        }

        public int ReadDecipherMax(object target) => ((FakeItemTarget)target).DecipherMax;

        public void WriteDecipherMax(object target, int value)
        {
            ((FakeItemTarget)target).DecipherMax = value;
            _calls.Add("write-deciphermax");
        }

        public float ReadEffectTime(object target) => ((FakeItemTarget)target).EffectTime;

        public void WriteEffectTime(object target, float value)
        {
            ((FakeItemTarget)target).EffectTime = value;
            _calls.Add("write-effecttime");
        }

        public float RecomputeEffectTime(object target)
        {
            RecomputeEffectTimeCallCount++;
            FakeItemTarget fake = (FakeItemTarget)target;
            // RecomputedEffectTime is the fake's baseline; active eligible components can raise the maximum
            float effectTime = fake.RecomputedEffectTime;
            foreach (FakeItemComponent component in fake.Components)
            {
                if (component.Destroyed
                    || TrackedEffectHostRegistry<FakeItemComponent>.IsPendingDestruction(component))
                    continue;

                if (component.EffectType == ObjectEffect.EffectType.OnUse
                    && component.LimitTime
                    && component.EffectTime > effectTime)
                    effectTime = component.EffectTime;
            }
            return effectTime;
        }
    }

    internal sealed class FakeItemTarget
    {
        internal FakeItemTarget(string itemId, bool isPrayer)
        {
            ItemId = itemId;
            IsPrayer = isPrayer;
        }

        internal string ItemId { get; }
        internal bool IsPrayer { get; }
        internal bool Alive { get; set; } = true;

        internal bool CarryOnStart { get; set; }
        internal bool PreserveInNewGamePlus { get; set; }
        internal int FervourCost { get; set; }
        internal float EffectTime { get; set; }
        internal float RecomputedEffectTime { get; set; }
        internal float VerticalOffset { get; set; } = 3f;
        internal float HorizontalOffset { get; set; } = 2f;
        internal Prayer.PrayerType PrayerType { get; set; }
        internal int DecipherMax { get; set; }
        internal float PrayerDurationAddition { get; set; }
        internal int CurrentDecipher { get; set; }
        internal int AddDecipherCallCount { get; private set; }

        /// <summary>
        /// Mirrors the native decipher increment: progress is clamped to the current cap. The host
        /// boundary never calls this; tests call it as the game would.
        /// </summary>
        internal void AddDecipher(int amount)
        {
            CurrentDecipher = Math.Min(DecipherMax, CurrentDecipher + amount);
            AddDecipherCallCount++;
        }

        internal List<FakeItemComponent> Components { get; } = [];
    }

    internal partial class FakeItemComponent
    {
        internal FakeItemComponent(Type scriptType)
        {
            ScriptType = scriptType;
        }

        internal Type ScriptType { get; }
        internal bool Disabled { get; set; }
        private bool _destroyed;

        internal bool Destroyed
        {
            get => _destroyed;
            set
            {
                _destroyed = value;
                if (value)
                    TrackedEffectHostRegistry<FakeItemComponent>.Untrack(this);
            }
        }
        internal ObjectEffect.EffectType EffectType { get; set; } = ObjectEffect.EffectType.OnUse;
        internal bool LimitTime { get; set; } = true;
        internal float EffectTime { get; set; }

        /// <summary>
        /// How many times the JSON machinery has read a snapshot from this component.
        /// </summary>
        internal int ReadCount { get; set; }

        /// <summary>
        /// The snapshot the host serializes for this vanilla component.
        /// </summary>
        internal ObjectEffectValues Values { get; set; } = null!;

        /// <summary>
        /// The values last applied to this component.
        /// </summary>
        internal ObjectEffectValues AppliedValues { get; set; } = null!;
    }
}
