using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;
using Framework.Inventory;
using Gameplay.GameControllers.Penitent.Attack;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// A plain-data <see cref="IItemPatchHost"/> so the applier and the item pass can be exercised
    /// without the game runtime or any Unity type.
    /// </summary>
    internal sealed class FakeItemPatchHost : IItemPatchHost, ISwordHeartRuntimeHost
    {
        private readonly Dictionary<string, FakeItemTarget> _targets = [];
        private readonly List<string> _calls = [];
        private readonly List<string> _diagnostics = [];

        internal IReadOnlyList<string> Calls => _calls;
        internal IReadOnlyList<string> Diagnostics => _diagnostics;

        internal int LiveAttackLevel { get; set; } = 1;
        internal PowerSlashColor LiveAttackColor { get; set; } = PowerSlashColor.Blue;
        internal bool HasLivePowerSlashState { get; set; } = true;
        internal bool HasAnimator { get; set; } = true;
        internal int AnimatorType { get; set; }
        internal int AnimatorLevel { get; set; }
        internal int AnimatorColor { get; set; }
        internal bool PowerSlashEffectApplied { get; set; }
        internal int PowerSlashCaptureCount { get; private set; }
        internal int PowerSlashApplyCount { get; private set; }
        internal int PowerSlashRestoreCount { get; private set; }
        internal int PowerSlashReadCount { get; private set; }
        internal int LastEvaluatedAttackLevel { get; private set; } = -1;
        internal PowerSlashColor? LastEvaluatedAttackColor { get; private set; }
        internal string LastDesiredAttackState { get; private set; } = null!;

        /// <summary>
        /// Models the native attack evaluation after the runtime has written the live state.
        /// </summary>
        internal void EvaluateNativeSwordSlash()
        {
            LastEvaluatedAttackLevel = LiveAttackLevel;
            // Native PenitentAttackAnimations.SetSwordSlash selects Default at level 1.
            PowerSlashColor evaluatedColor = LiveAttackLevel <= 1 ? PowerSlashColor.Blue : LiveAttackColor;
            LastEvaluatedAttackColor = evaluatedColor;
            if (HasAnimator)
            {
                AnimatorLevel = LiveAttackLevel;
                AnimatorColor = (int)evaluatedColor;
            }
        }

        /// <summary>
        /// Models SwordAnimatorInyector.PlayAttackDesiredTime after a prefix has rewritten its
        /// arguments. The native method derives the registered state name and resets parameters.
        /// </summary>
        internal string EvaluateNativePlayAttackDesiredTime(
            string attackLabel,
            int attackLevel,
            PenitentSword.AttackColor color)
        {
            string redSuffix = attackLevel > 1 && color == PenitentSword.AttackColor.Red
                ? "_Red"
                : string.Empty;
            LastDesiredAttackState = attackLabel + attackLevel + redSuffix;
            if (HasAnimator)
            {
                AnimatorType = 0;
                AnimatorLevel = 0;
                AnimatorColor = 0;
            }
            return LastDesiredAttackState;
        }

        public bool IsPowerSlashEffectApplied(string itemId) => PowerSlashEffectApplied;

        public PowerSlashLiveState CapturePowerSlashState()
        {
            _calls.Add("capture-power-slash");
            if (!HasLivePowerSlashState)
                return null!;

            PowerSlashCaptureCount++;
            return new PowerSlashLiveState(
                LiveAttackLevel,
                LiveAttackColor,
                HasAnimator,
                AnimatorType,
                AnimatorLevel,
                AnimatorColor);
        }

        public void ApplyPowerSlash(PowerSlashSelection selection)
        {
            PowerSlashApplyCount++;
            LiveAttackLevel = selection.AttackLevel;
            LiveAttackColor = selection.AttackColor;
            _calls.Add($"apply-power-slash:{selection.AttackLevel}:{selection.AttackColor}");
        }

        public void RestorePowerSlash(PowerSlashLiveState state)
        {
            PowerSlashRestoreCount++;
            LiveAttackLevel = state.AttackLevel;
            LiveAttackColor = state.AttackColor;
            HasAnimator = state.HasAnimator;
            AnimatorType = state.AnimatorType;
            AnimatorLevel = state.AnimatorLevel;
            AnimatorColor = state.AnimatorColor;
            _calls.Add("restore-power-slash");
        }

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

            if (fake.ScriptType == typeof(PowerSlashesSwordHeartEffect))
                PowerSlashReadCount++;
            fake.ReadCount++;
            return fake.Values;
        }

        public void ApplyEffectValues(object component, ObjectEffectValues values)
        {
            var fake = (FakeItemComponent)component;
            if (RefuseTracked(fake, "apply JSON values to"))
                return;

            fake.AppliedValues = values;
            fake.Values = values;
            _calls.Add($"apply-values:{fake.ScriptType.Name}");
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

    internal class FakeItemComponent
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
