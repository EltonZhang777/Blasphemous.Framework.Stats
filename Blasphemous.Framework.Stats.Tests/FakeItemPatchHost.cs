using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// A plain-data <see cref="IItemPatchHost"/> so the applier and the item pass can be exercised
    /// without the game runtime or any Unity type.
    /// </summary>
    internal sealed class FakeItemPatchHost : IItemPatchHost
    {
        private readonly Dictionary<string, FakeItemTarget> _targets = [];
        private readonly List<string> _calls = [];

        internal IReadOnlyList<string> Calls => _calls;

        internal FakeItemTarget AddTarget(string itemId, bool isPrayer = false)
        {
            var target = new FakeItemTarget(itemId, isPrayer);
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

        public IEnumerable<object> GetComponents(object target)
        {
            return ((FakeItemTarget)target).Components.Where(component => !component.Destroyed).Cast<object>().ToList();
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
            ((FakeItemComponent)component).Destroyed = true;
            _calls.Add($"destroy:{((FakeItemComponent)component).ScriptType.Name}");
        }

        public void DisableComponent(object component)
        {
            ((FakeItemComponent)component).Disabled = true;
            _calls.Add($"disable:{((FakeItemComponent)component).ScriptType.Name}");
        }

        public ObjectEffectValues ReadEffectValues(object component) => ((FakeItemComponent)component).Values;

        public void ApplyEffectValues(object component, ObjectEffectValues values)
        {
            ((FakeItemComponent)component).AppliedValues = values;
            _calls.Add($"apply-values:{((FakeItemComponent)component).ScriptType.Name}");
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

        public float RecomputeEffectTime(object target) => ((FakeItemTarget)target).RecomputedEffectTime;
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

        internal bool CarryOnStart { get; set; }
        internal bool PreserveInNewGamePlus { get; set; }
        internal int FervourCost { get; set; }
        internal float EffectTime { get; set; }
        internal float RecomputedEffectTime { get; set; }

        internal List<FakeItemComponent> Components { get; } = [];
    }

    internal sealed class FakeItemComponent
    {
        internal FakeItemComponent(Type scriptType)
        {
            ScriptType = scriptType;
        }

        internal Type ScriptType { get; }
        internal bool Disabled { get; set; }
        internal bool Destroyed { get; set; }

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
