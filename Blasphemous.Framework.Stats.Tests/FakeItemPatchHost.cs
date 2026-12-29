using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Framework.Inventory;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Tools.Items;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// A plain-data <see cref="IItemPatchHost"/> so the applier and the item pass can be exercised
    /// without the game runtime or any Unity type.
    /// </summary>
    internal sealed class FakeItemPatchHost : IItemPatchHost
    {
        private readonly Dictionary<string, FakeItemTarget> _targets = [];
        private readonly Dictionary<string, bool> _flags = new(StringComparer.Ordinal);
        private readonly List<string> _calls = [];
        private readonly List<string> _diagnostics = [];

        internal IReadOnlyList<string> Calls => _calls;
        internal IReadOnlyList<string> Diagnostics => _diagnostics;
        internal IReadOnlyList<string> SetFlagIds => _flags.Where(pair => pair.Value).Select(pair => pair.Key).ToList();

        internal FakeItemTarget AddTarget(string itemId, bool isPrayer = false, bool isRelic = false)
        {
            var target = new FakeItemTarget(itemId, isPrayer, isRelic);
            _targets[itemId] = target;
            return target;
        }

        internal void RemoveTarget(string itemId) => _targets.Remove(itemId);

        internal FakeItemTarget Target(string itemId) => _targets[itemId];

        public object ResolveTarget(string itemId)
        {
            return _targets.TryGetValue(itemId, out FakeItemTarget target) ? target : null!;
        }

        public bool IsPrayer(object target) => ((FakeItemTarget)target).IsPrayer;

        public bool IsRelic(object target) => ((FakeItemTarget)target).IsRelic;

        public bool IsRelicEquipped(object target) => ((FakeItemTarget)target).IsEquipped;

        public IEnumerable<object> GetComponents(object target)
        {
            return ((FakeItemTarget)target).Components
                .Where(component => !component.Destroyed || component.PendingDestructionVisible)
                .Cast<object>()
                .ToList();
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

        public bool IsPendingDestruction(object component) => ((FakeItemComponent)component).Destroyed;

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
            if (IsRelicItemFlag(fake) && fake.IsApplied)
            {
                SetFlag(GetLiveFlagName(fake), false);
                fake.IsApplied = false;
            }
        }

        public void EnableComponent(object component)
        {
            var fake = (FakeItemComponent)component;
            if (RefuseTracked(fake, "enable"))
                return;

            fake.Disabled = false;
            _calls.Add($"enable:{fake.ScriptType.Name}");
            if (!IsRelicItemFlag(fake))
                return;

            // The plain-data host models the unconditional OnEquip ItemFlag path used by the Relic
            // corpus. Conditions, percentages, and time-based schedulers are not simulated.
            ObjectEffectValues live = fake.Values;
            ObjectEffect.EffectType effectType = live?.effectType ?? ObjectEffect.EffectType.OnEquip;
            if (effectType == ObjectEffect.EffectType.OnEquip)
            {
                fake.IsApplied = true;
                SetFlag(GetLiveFlagName(fake), true);
            }
        }

        /// <summary>
        /// Simulates the game's equip broadcast to the Relic's ItemFlag components.
        /// </summary>
        internal void Equip(FakeItemTarget target)
        {
            target.IsEquipped = true;
            foreach (FakeItemComponent component in target.Components
                .Where(component => !component.Destroyed && typeof(ItemFlag).IsAssignableFrom(component.ScriptType))
                .ToList())
            {
                EnableComponent(component);
            }
        }

        /// <summary>
        /// Simulates the game's unequip broadcast to the Relic's ItemFlag components.
        /// </summary>
        internal void Unequip(FakeItemTarget target)
        {
            foreach (FakeItemComponent component in target.Components
                .Where(component => !component.Destroyed && typeof(ItemFlag).IsAssignableFrom(component.ScriptType))
                .ToList())
            {
                DisableComponent(component);
            }
            target.IsEquipped = false;
        }

        /// <summary>
        /// Sets a game flag in the same normalized key space as the vanilla EventManager.
        /// </summary>
        internal void SetFlag(string? flagName, bool value)
        {
            if (string.IsNullOrEmpty(flagName))
                return;

            _flags[flagName!.Replace(' ', '_').ToUpperInvariant()] = value;
        }

        internal bool IsFlagSet(string? flagName)
        {
            if (string.IsNullOrEmpty(flagName))
                return false;

            return _flags.TryGetValue(flagName!.Replace(' ', '_').ToUpperInvariant(), out bool value) && value;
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
            _calls.Add($"apply-values:{fake.ScriptType.Name}");
            if (IsRelicItemFlag(fake) || IsRelicBell(fake))
                fake.Values = MergeLiveRelicInPlaceValues(fake.Values, values);
        }

        private bool IsRelicItemFlag(FakeItemComponent component)
        {
            if (!typeof(ItemFlag).IsAssignableFrom(component.ScriptType))
                return false;

            return _targets.Values.Any(target => target.IsRelic && target.Components.Contains(component));
        }

        private bool IsRelicBell(FakeItemComponent component)
        {
            if (component.ScriptType != typeof(Tools.Items.IncorruptHandBell))
                return false;

            return _targets.Values.Any(target => target.IsRelic && target.Components.Contains(component));
        }

        private static string? GetLiveFlagName(FakeItemComponent component)
        {
            return (component.Values as ItemFlagValues)?.flagName;
        }

        /// <summary>
        /// Merges the non-null nullable fields of an applied snapshot into a fresh copy of the live
        /// Relic in-place state (ItemFlag or the RE02 IncorruptHandBell). The fresh copy keeps earlier
        /// snapshots immutable for the applier's captured originals; fields explicitly marked by the
        /// applier as null restores are written as null. Nulls without a restore marker mean "leave the
        /// live field alone".
        /// </summary>
        private static ObjectEffectValues MergeLiveRelicInPlaceValues(
            ObjectEffectValues current,
            ObjectEffectValues applied)
        {
            if (applied == null)
                return current;

            Type liveType = current?.GetType() ?? applied.GetType();
            if (!(Activator.CreateInstance(liveType) is ObjectEffectValues merged))
                return current!;

            FieldInfo[] fields = liveType.GetFields(BindingFlags.Public | BindingFlags.Instance);
            if (current != null)
            {
                foreach (FieldInfo field in fields)
                    field.SetValue(merged, field.GetValue(current));
            }

            foreach (FieldInfo field in applied.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                FieldInfo targetField = liveType.GetField(field.Name);
                if (targetField == null)
                    continue;

                object value = field.GetValue(applied);
                if (value != null || applied.IsNullRestoreRequested(field.Name))
                    targetField.SetValue(merged, value);
            }
            return merged;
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

        public float ReadEffectTime(object target) => ((FakeItemTarget)target).EffectTime;

        public void WriteEffectTime(object target, float value)
        {
            ((FakeItemTarget)target).EffectTime = value;
            _calls.Add("write-effecttime");
        }

        public float RecomputeEffectTime(object target)
        {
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
        internal FakeItemTarget(string itemId, bool isPrayer, bool isRelic = false)
        {
            ItemId = itemId;
            IsPrayer = isPrayer;
            IsRelic = isRelic;
        }

        internal string ItemId { get; }
        internal bool IsPrayer { get; }
        internal bool IsRelic { get; }
        internal bool IsEquipped { get; set; }

        internal bool CarryOnStart { get; set; }
        internal bool PreserveInNewGamePlus { get; set; }
        internal int FervourCost { get; set; }
        internal float EffectTime { get; set; }
        internal float RecomputedEffectTime { get; set; }

        internal List<FakeItemComponent> Components { get; } = [];
    }

    internal class FakeItemComponent
    {
        internal FakeItemComponent(Type scriptType)
        {
            ScriptType = scriptType;
        }

        internal Type ScriptType { get; }
        internal bool Disabled { get; set; }
        /// <summary>
        /// Opt-in Unity end-of-frame emulation: a destroyed component stays visible to GetComponents
        /// while IsPendingDestruction reports true.
        /// </summary>
        internal bool PendingDestructionVisible { get; set; }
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
        internal bool IsApplied { get; set; }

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
