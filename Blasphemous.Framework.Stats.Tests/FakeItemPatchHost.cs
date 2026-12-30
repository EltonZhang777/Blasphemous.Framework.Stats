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
        private readonly List<FakeTrapTarget> _trapTargets = [];
        private readonly List<FakeRelicAreaTarget> _relicAreas = [];
        private readonly List<string> _calls = [];
        private readonly List<string> _diagnostics = [];

        internal IReadOnlyList<string> Calls => _calls;
        internal IReadOnlyList<string> Diagnostics => _diagnostics;
        internal IReadOnlyList<string> SetFlagIds => _flags.Where(pair => pair.Value).Select(pair => pair.Key).ToList();
        internal IReadOnlyList<FakeTrapTarget> TrapTargets => _trapTargets;
        internal IReadOnlyList<FakeRelicAreaTarget> RelicAreas => _relicAreas;

        internal FakeTrapTarget AddTrapTarget(bool avoidTrapDamage = false)
        {
            var trap = new FakeTrapTarget(avoidTrapDamage);
            _trapTargets.Add(trap);
            return trap;
        }

        internal FakeRelicAreaTarget AddMudArea(
            string name,
            bool disabled = false,
            bool unafectedByRelic = false)
        {
            var area = new FakeRelicAreaTarget(RelicAreaEffectKind.Mud, name, disabled, unafectedByRelic);
            _relicAreas.Add(area);
            return area;
        }

        internal FakeRelicAreaTarget AddPoisonArea(string name, bool disabled = false)
        {
            var area = new FakeRelicAreaTarget(RelicAreaEffectKind.Poison, name, disabled, false);
            _relicAreas.Add(area);
            return area;
        }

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
            IItemEffectValues values,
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
            if (IsRelicEffect(fake))
                fake.IsApplied = false;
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
            else if (IsRelicEffect(fake))
            {
                fake.IsApplied = false;
                if (typeof(CherubRelicEffect).IsAssignableFrom(fake.ScriptType))
                    WriteCherubAvoidance(false);
                else if (typeof(DirtyNailRelicEffect).IsAssignableFrom(fake.ScriptType))
                    WriteVanillaDirtyNailAreas(disableAreas: false);
                else if (typeof(SilverLungRelicEffect).IsAssignableFrom(fake.ScriptType))
                    WriteVanillaSilverLungAreas(disableAreas: false);
            }
        }

        public void EnableComponent(object component)
        {
            var fake = (FakeItemComponent)component;
            if (RefuseTracked(fake, "enable"))
                return;

            fake.Disabled = false;
            _calls.Add($"enable:{fake.ScriptType.Name}");
            if (IsRelicEffect(fake))
            {
                fake.IsApplied = true;
                if (typeof(CherubRelicEffect).IsAssignableFrom(fake.ScriptType))
                    WriteCherubAvoidance(true);
                else if (typeof(DirtyNailRelicEffect).IsAssignableFrom(fake.ScriptType))
                    WriteVanillaDirtyNailAreas(disableAreas: true);
                else if (typeof(SilverLungRelicEffect).IsAssignableFrom(fake.ScriptType))
                    WriteVanillaSilverLungAreas(disableAreas: true);
                return;
            }
            if (!IsRelicItemFlag(fake))
                return;

            // The plain-data host models the unconditional OnEquip ItemFlag path used by the Relic
            // corpus. Conditions, percentages, and time-based schedulers are not simulated.
            ObjectEffectValues live = (ObjectEffectValues)fake.Values;
            ObjectEffect.EffectType effectType = live?.effectType ?? ObjectEffect.EffectType.OnEquip;
            if (effectType == ObjectEffect.EffectType.OnEquip)
            {
                fake.IsApplied = true;
                SetFlag(GetLiveFlagName(fake), true);
            }
        }

        /// <summary>
        /// Simulates the game's equip broadcast to the Relic's ItemFlag and RelicEffect components.
        /// </summary>
        internal void Equip(FakeItemTarget target)
        {
            target.IsEquipped = true;
            foreach (FakeItemComponent component in target.Components
                .Where(component => !component.Destroyed && IsRelicLifecycleComponent(component.ScriptType))
                .ToList())
            {
                EnableComponent(component);
            }
        }

        /// <summary>
        /// Simulates the game's unequip broadcast to the Relic's ItemFlag and RelicEffect components.
        /// </summary>
        internal void Unequip(FakeItemTarget target)
        {
            foreach (FakeItemComponent component in target.Components
                .Where(component => !component.Destroyed && IsRelicLifecycleComponent(component.ScriptType))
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

        public IItemEffectValues ReadEffectValues(object component)
        {
            var fake = (FakeItemComponent)component;
            if (RefuseTracked(fake, "read a snapshot of"))
                return null!;

            IItemEffectValues values = EffectTypeRegistry.CreateReadEffectValuesInstance(
                fake.ScriptType, out string diagnostic);
            if (values == null)
            {
                ReportDiagnostic(diagnostic);
                return null!;
            }

            fake.ReadCount++;
            return fake.Values;
        }

        public void ApplyEffectValues(object component, IItemEffectValues values)
        {
            var fake = (FakeItemComponent)component;
            if (RefuseTracked(fake, "apply JSON values to"))
                return;

            fake.AppliedValues = values;
            _calls.Add($"apply-values:{fake.ScriptType.Name}");
            if (IsRelicItemFlag(fake) || IsRelicBell(fake))
                fake.Values = MergeLiveRelicInPlaceValues((ObjectEffectValues)fake.Values, (ObjectEffectValues)values);
            else if (IsRelicEffect(fake))
                fake.Values = values;
        }

        public IEnumerable<object> GetCherubTrapTargets(object target)
        {
            return _trapTargets.Cast<object>().ToList();
        }

        public bool IsRelicStateTargetAlive(object stateTarget)
        {
            return stateTarget is FakeTrapTarget trap && !trap.Destroyed;
        }

        public bool TryReadAvoidTrapDamage(object stateTarget, out bool value)
        {
            value = false;
            if (!IsRelicStateTargetAlive(stateTarget))
                return false;

            value = ((FakeTrapTarget)stateTarget).AvoidTrapDamage;
            return true;
        }

        public bool TryWriteAvoidTrapDamage(object stateTarget, bool value)
        {
            if (!IsRelicStateTargetAlive(stateTarget))
                return false;

            var trap = (FakeTrapTarget)stateTarget;
            trap.AvoidTrapDamage = value;
            _calls.Add($"trap-avoid:{value}");
            return true;
        }

        public IEnumerable<object> GetRelicAreaTargets(RelicAreaEffectKind kind)
        {
            return _relicAreas
                .Where(area => area.Kind == kind && !area.Destroyed && area.InLoadedScope)
                .Cast<object>()
                .ToList();
        }

        public bool IsRelicAreaTargetAlive(object areaTarget, RelicAreaEffectKind kind)
        {
            return areaTarget is FakeRelicAreaTarget area
                && area.Kind == kind
                && !area.Destroyed;
        }

        public bool TryReadRelicAreaState(
            object areaTarget,
            RelicAreaEffectKind kind,
            out bool isDisabled,
            out bool isExempt)
        {
            isDisabled = false;
            isExempt = false;
            if (!IsRelicAreaTargetAlive(areaTarget, kind))
                return false;

            var area = (FakeRelicAreaTarget)areaTarget;
            isDisabled = area.IsDisabled;
            isExempt = kind == RelicAreaEffectKind.Mud && area.UnafectedByRelic;
            return true;
        }

        public bool TryWriteRelicAreaDisabled(object areaTarget, RelicAreaEffectKind kind, bool isDisabled)
        {
            if (!IsRelicAreaTargetAlive(areaTarget, kind))
                return false;

            var area = (FakeRelicAreaTarget)areaTarget;
            area.IsDisabled = isDisabled;
            _calls.Add($"area-state:{kind}:{area.Name}:{(isDisabled ? "disabled" : "enabled")}");
            return true;
        }

        private void WriteVanillaDirtyNailAreas(bool disableAreas)
        {
            foreach (FakeRelicAreaTarget area in _relicAreas
                .Where(area => area.Kind == RelicAreaEffectKind.Mud
                    && !area.Destroyed
                    && area.InLoadedScope
                    && !area.UnafectedByRelic)
                .ToList())
            {
                area.IsDisabled = disableAreas;
                _calls.Add($"area-vanilla-hook:Mud:{area.Name}:{(disableAreas ? "disabled" : "enabled")}");
            }
        }

        private void WriteVanillaSilverLungAreas(bool disableAreas)
        {
            foreach (FakeRelicAreaTarget area in _relicAreas
                .Where(area => area.Kind == RelicAreaEffectKind.Poison
                    && !area.Destroyed
                    && area.InLoadedScope)
                .ToList())
            {
                area.IsDisabled = disableAreas;
                _calls.Add($"area-vanilla-hook:Poison:{area.Name}:{(disableAreas ? "disabled" : "enabled")}");
            }
        }

        private void WriteCherubAvoidance(bool value)
        {
            foreach (FakeTrapTarget trap in _trapTargets)
            {
                if (trap.Destroyed)
                    continue;
                // The real Cherub picks GetComponentInChildren; the fake writes the first live
                // candidate so tests can prove the applier refuses ambiguous layouts beforehand.
                trap.AvoidTrapDamage = value;
                _calls.Add($"trap-avoid-hook:{value}");
                return;
            }
        }

        private static bool IsRelicLifecycleComponent(Type scriptType)
        {
            return typeof(ItemFlag).IsAssignableFrom(scriptType)
                || typeof(RelicEffect).IsAssignableFrom(scriptType);
        }

        private static bool IsRelicEffect(FakeItemComponent component)
        {
            return typeof(RelicEffect).IsAssignableFrom(component.ScriptType);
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
        internal IItemEffectValues Values { get; set; } = null!;

        /// <summary>
        /// The values last applied to this component.
        /// </summary>
        internal IItemEffectValues AppliedValues { get; set; } = null!;
    }

    internal sealed class FakeTrapTarget
    {
        internal FakeTrapTarget(bool avoidTrapDamage)
        {
            AvoidTrapDamage = avoidTrapDamage;
        }

        internal bool AvoidTrapDamage { get; set; }
        internal bool Destroyed { get; set; }
    }

    internal sealed class FakeRelicAreaTarget
    {
        internal FakeRelicAreaTarget(
            RelicAreaEffectKind kind,
            string name,
            bool isDisabled,
            bool unafectedByRelic)
        {
            Kind = kind;
            Name = name;
            IsDisabled = isDisabled;
            UnafectedByRelic = unafectedByRelic;
        }

        internal RelicAreaEffectKind Kind { get; }
        internal string Name { get; }
        internal bool IsDisabled { get; set; }
        internal bool UnafectedByRelic { get; set; }
        internal bool Destroyed { get; set; }
        internal bool InLoadedScope { get; set; } = true;

        public override string ToString() => Name;
    }
}
