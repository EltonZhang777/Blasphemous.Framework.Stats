using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Framework.Inventory;
using Gameplay.GameControllers.Entities;
using Gameplay.GameControllers.Penitent.Attack;
using System;
using System.Collections.Generic;
using System.Linq;
using Tools.Items;

namespace Blasphemous.Framework.Stats.Tests
{
    internal enum FakePrayerEffectKind
    {
        None,
        Stat,
        Heavy,
        Temporal,
        Unsupported,
    }

    internal enum FakeApplyFailure
    {
        None,
        AfterSharedState,
        AfterRawBonus,
        AfterCurrentMutation,
    }

    internal sealed class FakeRawBonus
    {
        internal FakeRawBonus(float value, float multiplier)
        {
            Value = value;
            Multiplier = multiplier;
        }

        internal float Value { get; }
        internal float Multiplier { get; }
    }

    internal sealed class FakeAttributeState
    {
        private readonly List<FakeRawBonus> _rawBonuses = [];

        internal float Current { get; set; }
        internal IReadOnlyList<FakeRawBonus> RawBonuses => _rawBonuses;

        internal bool ContainsExact(FakeRawBonus bonus)
        {
            return _rawBonuses.Any(candidate => ReferenceEquals(candidate, bonus));
        }

        internal void AddRawBonus(FakeRawBonus bonus)
        {
            _rawBonuses.Add(bonus);
        }

        internal bool RemoveRawBonus(FakeRawBonus bonus)
        {
            for (int index = 0; index < _rawBonuses.Count; index++)
            {
                if (!ReferenceEquals(_rawBonuses[index], bonus))
                    continue;
                _rawBonuses.RemoveAt(index);
                return true;
            }
            return false;
        }
    }

    internal sealed class FakePenitentState
    {
        private readonly Dictionary<EntityStats.StatsTypes, FakeAttributeState> _attributes = [];
        private readonly List<string> _mutations = [];

        internal IReadOnlyList<string> Mutations => _mutations;
        internal bool ObtainsFervour { get; set; } = true;
        internal bool Invulnerable { get; set; }
        internal bool GuiltDrop { get; set; } = true;
        internal bool AllowEquipSwords { get; set; } = true;
        internal int AttackLevel { get; set; } = 1;
        internal PenitentSword.AttackColor AttackColor { get; set; } = PenitentSword.AttackColor.Default;
        internal bool HeavyAttackPrayerEquipped { get; set; }

        internal FakeAttributeState Attribute(EntityStats.StatsTypes type)
        {
            if (!_attributes.TryGetValue(type, out FakeAttributeState attribute))
            {
                attribute = new FakeAttributeState();
                _attributes[type] = attribute;
            }
            return attribute;
        }

        internal void Mutation(string description)
        {
            _mutations.Add(description);
        }

        internal void ClearMutations()
        {
            _mutations.Clear();
        }
    }

    internal sealed partial class FakePrayerRuntimeHost
    {
        private FakeItemPatchHost _items = null!;
        private readonly FakePenitentState _state = new FakePenitentState();

        internal FakePenitentState State => _state;

        /// <summary>
        /// Connects this runtime host to the fake item host and the Penitent state shared by all
        /// fake Prayer effects. Native add/apply/unequip paths execute the matching fake state.
        /// </summary>
        internal FakePrayerRuntimeHost AttachItems(FakeItemPatchHost items)
        {
            _items = items ?? throw new ArgumentNullException(nameof(items));
            items.ComponentCreated = Initialize;
            items.EffectValuesApplied = ApplyNativeValues;
            items.ComponentDisabled = NativeRemove;
            return this;
        }

        internal void Initialize(FakeItemComponent effect)
        {
            if (effect.RuntimeInitialized)
                return;

            effect.RuntimeInitialized = true;
            Type type = effect.ScriptType;
            if (type == typeof(HeavyAttackPrayerEffect))
            {
                effect.RuntimeKind = FakePrayerEffectKind.Heavy;
            }
            else if (type == typeof(ObjectEffect_Stat))
            {
                effect.RuntimeKind = FakePrayerEffectKind.Stat;
            }
            else if (type == typeof(ItemTemporalEffect))
            {
                effect.RuntimeKind = FakePrayerEffectKind.Temporal;
            }
            else if (typeof(ObjectEffect_Stat).IsAssignableFrom(type)
                || typeof(ItemTemporalEffect).IsAssignableFrom(type))
            {
                effect.RuntimeKind = FakePrayerEffectKind.Unsupported;
            }
            else
            {
                effect.RuntimeKind = FakePrayerEffectKind.None;
            }
        }

        private void ApplyNativeValues(FakeItemComponent effect, ObjectEffectValues values)
        {
            Initialize(effect);
            if (values is ObjectEffect_StatValues stat)
            {
                if (stat.effectMode.HasValue)
                    effect.EffectMode = stat.effectMode.Value;
                if (stat.statType.HasValue)
                    effect.StatType = stat.statType.Value;
                if (stat.value.HasValue)
                    effect.EffectValue = stat.value.Value;
                if (stat.multiplier.HasValue)
                    effect.EffectMultiplier = stat.multiplier.Value;
            }
            if (values is ItemTemporalEffectValues temporal && temporal.temporalEffects != null)
                effect.TemporalEffects = new List<ItemTemporalEffect.PenitentEffects>(temporal.temporalEffects);
            NativeApply(effect);
        }

        /// <summary>
        /// Executes the supported native apply writes. A configured failure throws at the same
        /// point as a partially completed native <c>OnApplyEffect</c>, leaving <c>IsApplied</c>
        /// false because the native apply never returned normally.
        /// </summary>
        internal void NativeApply(FakeItemComponent effect)
        {
            Initialize(effect);
            switch (effect.RuntimeKind)
            {
                case FakePrayerEffectKind.Stat:
                    if (effect.EffectMode == ObjectEffect_Stat.EffectMode.Current)
                    {
                        FakeAttributeState current = _state.Attribute(effect.StatType);
                        current.Current += effect.CurrentDelta;
                        effect.AppliedCurrentDelta = effect.CurrentDelta;
                        _state.Mutation($"current-add:{effect.StatType}:{effect.CurrentDelta}");
                        if (effect.Failure == FakeApplyFailure.AfterCurrentMutation)
                            throw new InvalidOperationException("simulated partial native current-mode apply failure");
                        effect.IsApplied = !effect.ConsumeCurrentImmediately;
                        return;
                    }

                    FakeRawBonus bonus = new FakeRawBonus(effect.EffectValue, effect.EffectMultiplier);
                    FakeAttributeState attribute = _state.Attribute(effect.StatType);
                    effect.Bonus = bonus;
                    attribute.AddRawBonus(bonus);
                    _state.Mutation($"add-rawbonus:{effect.StatType}");
                    if (effect.Failure == FakeApplyFailure.AfterRawBonus)
                        throw new InvalidOperationException("simulated partial native stat apply failure");
                    effect.IsApplied = true;
                    return;

                case FakePrayerEffectKind.Heavy:
                    _state.HeavyAttackPrayerEquipped = true;
                    effect.HeavyPreviousLevel = _state.AttackLevel;
                    _state.AttackLevel = 2;
                    _state.Mutation("set:heavy-flag=true");
                    _state.Mutation("set:attack-level=2");
                    if (effect.Failure == FakeApplyFailure.AfterSharedState)
                        throw new InvalidOperationException("simulated partial native heavy apply failure after shared state");

                    FakeRawBonus heavyBonus = new FakeRawBonus(effect.EffectValue, effect.EffectMultiplier);
                    FakeAttributeState heavyAttribute = _state.Attribute(effect.StatType);
                    effect.Bonus = heavyBonus;
                    heavyAttribute.AddRawBonus(heavyBonus);
                    _state.Mutation($"add-rawbonus:{effect.StatType}");
                    if (effect.Failure == FakeApplyFailure.AfterRawBonus)
                        throw new InvalidOperationException("simulated partial native heavy apply failure after raw bonus");
                    effect.IsApplied = true;
                    return;

                case FakePrayerEffectKind.Temporal:
                    effect.TemporalPreviousAttackLevel = _state.AttackLevel;
                    effect.TemporalPreviousAttackColor = _state.AttackColor;
                    int changes = 0;
                    foreach (ItemTemporalEffect.PenitentEffects temporalEffect in effect.TemporalEffects.ToArray())
                    {
                        switch (temporalEffect)
                        {
                            case ItemTemporalEffect.PenitentEffects.StopFervourRecolection:
                                _state.ObtainsFervour = false;
                                _state.Mutation("set:fervour-collection=false");
                                break;
                            case ItemTemporalEffect.PenitentEffects.Invulnerable:
                                _state.Invulnerable = true;
                                _state.Mutation("set:invulnerable=true");
                                break;
                            case ItemTemporalEffect.PenitentEffects.Level2Attack:
                                _state.AttackLevel = 2;
                                _state.Mutation("set:attack-level=2");
                                break;
                            case ItemTemporalEffect.PenitentEffects.RedAttack:
                                _state.AttackColor = PenitentSword.AttackColor.Red;
                                _state.Mutation("set:attack-color=Red");
                                break;
                            case ItemTemporalEffect.PenitentEffects.StopGuiltDrop:
                                _state.GuiltDrop = false;
                                _state.Mutation("set:guilt-drop=false");
                                break;
                            case ItemTemporalEffect.PenitentEffects.DisableUnEquipSword:
                                _state.AllowEquipSwords = false;
                                _state.Mutation("set:allow-equip-swords=false");
                                break;
                            default:
                                _state.Mutation($"set:unknown-temporal={temporalEffect}");
                                break;
                        }
                        changes++;
                        if (effect.ThrowAfterTemporalChanges == changes)
                            throw new InvalidOperationException("simulated partial native temporal apply failure");
                    }
                    effect.IsApplied = true;
                    return;

                default:
                    effect.IsApplied = true;
                    return;
            }
        }

        /// <summary>
        /// Simulates a native timed expiry or unequip removal. Native removal is a no-op when the
        /// effect is not applied; it owns the inverse writes for a normally applied effect.
        /// </summary>
        internal void NativeRemove(FakeItemComponent effect)
        {
            if (!effect.IsApplied)
                return;

            _calls.Add($"native-remove:{effect.ScriptType.Name}");
            switch (effect.RuntimeKind)
            {
                case FakePrayerEffectKind.Stat:
                    if (effect.EffectMode == ObjectEffect_Stat.EffectMode.Current)
                    {
                        FakeAttributeState current = _state.Attribute(effect.StatType);
                        current.Current -= effect.AppliedCurrentDelta;
                        _state.Mutation($"current-subtract:{effect.StatType}:{effect.AppliedCurrentDelta}");
                    }
                    else if (effect.Bonus != null)
                    {
                        if (_state.Attribute(effect.StatType).RemoveRawBonus(effect.Bonus))
                            _state.Mutation($"remove-rawbonus:{effect.StatType}");
                    }
                    break;
                case FakePrayerEffectKind.Heavy:
                    if (effect.Bonus != null
                        && _state.Attribute(effect.StatType).RemoveRawBonus(effect.Bonus))
                    {
                        _state.Mutation($"remove-rawbonus:{effect.StatType}");
                    }
                    _state.HeavyAttackPrayerEquipped = false;
                    _state.AttackLevel = effect.HeavyPreviousLevel;
                    _state.Mutation("set:heavy-flag=false");
                    _state.Mutation($"set:attack-level={effect.HeavyPreviousLevel}");
                    break;
                case FakePrayerEffectKind.Temporal:
                    _state.ObtainsFervour = true;
                    _state.Invulnerable = false;
                    _state.AttackLevel = effect.TemporalPreviousAttackLevel;
                    _state.AttackColor = effect.TemporalPreviousAttackColor;
                    _state.GuiltDrop = true;
                    _state.AllowEquipSwords = true;
                    _state.Mutation("set:fervour-collection=true");
                    _state.Mutation("set:invulnerable=false");
                    _state.Mutation($"set:attack-level={effect.TemporalPreviousAttackLevel}");
                    _state.Mutation($"set:attack-color={effect.TemporalPreviousAttackColor}");
                    _state.Mutation("set:guilt-drop=true");
                    _state.Mutation("set:allow-equip-swords=true");
                    break;
            }
            effect.IsApplied = false;
        }

        internal void NativeTimedExpiry(FakeItemComponent effect)
        {
            NativeRemove(effect);
        }

        /// <summary>
        /// Simulates another consumed on-hit resource mutation (for example PR04 healing). These
        /// completed gameplay writes are never part of residue reconciliation.
        /// </summary>
        internal void ApplyConsumedCurrent(FakeItemComponent effect, float amount)
        {
            FakeAttributeState attribute = _state.Attribute(effect.StatType);
            attribute.Current += amount;
            _state.Mutation($"consumed-current:{effect.StatType}:{amount}");
        }

        public bool IsTrackedPrayerEffect(object effect)
        {
            return effect is FakeItemComponent fake
                && TrackedEffectHostRegistry<FakeItemComponent>.IsTracked(fake);
        }

        public string GetEffectOwnerPrayerId(object effect)
        {
            if (!(effect is FakeItemComponent fake) || _items == null)
                return null!;
            foreach (FakeItemTarget target in _items.Targets)
            {
                if (target.IsPrayer
                    && target.Components.Any(component => ReferenceEquals(component, fake)))
                {
                    return target.ItemId;
                }
            }
            return null!;
        }

        public bool TryCapturePrayerEffectContribution(
            object effect,
            out PrayerEffectContribution contribution,
            out string diagnostic)
        {
            contribution = null!;
            diagnostic = null!;
            if (!(effect is FakeItemComponent fake))
            {
                diagnostic = "Fake Prayer effect residue could not be captured: the handle is not a fake effect.";
                return false;
            }

            Initialize(fake);
            _calls.Add($"capture:{KindName(fake)}");
            var result = new PrayerEffectContribution
            {
                Kind = KindName(fake),
                Controller = _state,
            };

            switch (fake.RuntimeKind)
            {
                case FakePrayerEffectKind.Unsupported:
                    diagnostic =
                        $"Prayer effect residue for `{FindOwner(fake) ?? "<unknown>"}` " +
                        $"({fake.ScriptType.FullName}): this effect subtype is not supported by exact " +
                        "residue reconciliation; nothing was changed and runtime result is pending.";
                    return false;

                case FakePrayerEffectKind.None:
                    contribution = result;
                    return true;

                case FakePrayerEffectKind.Stat:
                    return TryCaptureStat(fake, result, out contribution, out diagnostic);

                case FakePrayerEffectKind.Heavy:
                    return TryCaptureHeavy(fake, result, out contribution, out diagnostic);

                case FakePrayerEffectKind.Temporal:
                    return TryCaptureTemporal(fake, result, out contribution, out diagnostic);

                default:
                    diagnostic = "Prayer effect residue could not be established for an unknown fake effect kind.";
                    return false;
            }
        }

        private bool TryCaptureStat(
            FakeItemComponent fake,
            PrayerEffectContribution result,
            out PrayerEffectContribution contribution,
            out string diagnostic)
        {
            contribution = null!;
            diagnostic = null!;
            if (fake.EffectMode == ObjectEffect_Stat.EffectMode.Current)
            {
                if (fake.IsApplied)
                {
                    diagnostic =
                        $"Prayer effect residue for `{FindOwner(fake) ?? "<unknown>"}` " +
                        "(ObjectEffect_Stat Current): the active effect writes consumable resource state " +
                        "directly; subtracting it could reverse consumed gameplay, so nothing was " +
                        "changed and runtime result is pending.";
                    return false;
                }
                contribution = result;
                return true;
            }

            FakeAttributeState attribute = _state.Attribute(fake.StatType);
            bool bonusPresent = fake.Bonus != null && attribute.ContainsExact(fake.Bonus);
            if (fake.IsApplied && !bonusPresent)
            {
                diagnostic =
                    $"Prayer effect residue for `{FindOwner(fake) ?? "<unknown>"}` " +
                    "(ObjectEffect_Stat Bonus): the effect is marked applied but its exact RawBonus " +
                    "reference is not on the recorded attribute; runtime result is pending.";
                return false;
            }
            if (bonusPresent)
            {
                result.Parts = PrayerEffectRestorationPart.RawBonus;
                result.Attribute = attribute;
                result.RawBonus = fake.Bonus;
            }
            contribution = result;
            return true;
        }

        private bool TryCaptureHeavy(
            FakeItemComponent fake,
            PrayerEffectContribution result,
            out PrayerEffectContribution contribution,
            out string diagnostic)
        {
            contribution = null!;
            diagnostic = null!;
            FakeAttributeState attribute = _state.Attribute(fake.StatType);
            bool bonusPresent = fake.Bonus != null && attribute.ContainsExact(fake.Bonus);
            bool flagResidue = _state.HeavyAttackPrayerEquipped;
            bool levelResidue = _state.AttackLevel == 2;
            PrayerEffectRestorationPart parts = PrayerEffectRestorationPart.None;
            if (bonusPresent)
                parts |= PrayerEffectRestorationPart.RawBonus;
            if (flagResidue)
                parts |= PrayerEffectRestorationPart.HeavyAttackFlag;
            if (levelResidue)
                parts |= PrayerEffectRestorationPart.HeavyAttackLevel;

            if ((parts & (PrayerEffectRestorationPart.HeavyAttackFlag
                    | PrayerEffectRestorationPart.HeavyAttackLevel)) != 0
                && !IsValidAttackLevel(fake.HeavyPreviousLevel))
            {
                diagnostic =
                    $"Prayer effect residue for `{FindOwner(fake) ?? "<unknown>"}` " +
                    "(HeavyAttackPrayerEffect): the previous attack level recorded by the native " +
                    "effect is not established; nothing was changed and runtime result is pending.";
                return false;
            }
            if (fake.IsApplied && parts == PrayerEffectRestorationPart.None)
            {
                diagnostic =
                    $"Prayer effect residue for `{FindOwner(fake) ?? "<unknown>"}` " +
                    "(HeavyAttackPrayerEffect): the applied effect has no observable recorded raw " +
                    "bonus, heavy flag, or level contribution; runtime result is pending.";
                return false;
            }

            result.Parts = parts;
            result.Attribute = attribute;
            result.RawBonus = fake.Bonus;
            result.PreviousAttackLevel = fake.HeavyPreviousLevel;
            contribution = result;
            return true;
        }

        private bool TryCaptureTemporal(
            FakeItemComponent fake,
            PrayerEffectContribution result,
            out PrayerEffectContribution contribution,
            out string diagnostic)
        {
            contribution = null!;
            diagnostic = null!;
            foreach (ItemTemporalEffect.PenitentEffects item in fake.TemporalEffects)
            {
                if (!Enum.IsDefined(typeof(ItemTemporalEffect.PenitentEffects), item))
                {
                    diagnostic =
                        $"Prayer effect residue for `{FindOwner(fake) ?? "<unknown>"}` " +
                        "(ItemTemporalEffect): an unknown temporal effect value cannot be reconciled; " +
                        "nothing was changed and runtime result is pending.";
                    return false;
                }
            }

            PrayerEffectRestorationPart parts = PartsForTemporal(fake);
            bool hasLevel = (parts & PrayerEffectRestorationPart.AttackLevel) != 0;
            bool hasColor = (parts & PrayerEffectRestorationPart.AttackColor) != 0;
            if (hasLevel && !IsValidAttackLevel(fake.TemporalPreviousAttackLevel))
            {
                diagnostic =
                    $"Prayer effect residue for `{FindOwner(fake) ?? "<unknown>"}` " +
                    "(ItemTemporalEffect): the recorded previous attack level is not established; " +
                    "nothing was changed and runtime result is pending.";
                return false;
            }
            if (hasColor && !Enum.IsDefined(typeof(PenitentSword.AttackColor), fake.TemporalPreviousAttackColor))
            {
                diagnostic =
                    $"Prayer effect residue for `{FindOwner(fake) ?? "<unknown>"}` " +
                    "(ItemTemporalEffect): the recorded previous attack color is not established; " +
                    "nothing was changed and runtime result is pending.";
                return false;
            }

            result.Parts = parts;
            result.PreviousAttackLevel = fake.TemporalPreviousAttackLevel;
            result.PreviousAttackColor = fake.TemporalPreviousAttackColor;
            contribution = result;
            return true;
        }

        public bool TryRestorePrayerEffectContributionPart(
            object effect,
            PrayerEffectContribution contribution,
            PrayerEffectRestorationPart part,
            out string diagnostic)
        {
            diagnostic = null!;
            _calls.Add($"restore:{part}");
            if (!(effect is FakeItemComponent fake)
                || contribution == null
                || !(contribution.Controller is FakePenitentState controller)
                || !ReferenceEquals(controller, _state))
            {
                diagnostic =
                    "Prayer effect residue could not be restored: the recorded Penitent runtime " +
                    "controller is unreachable; runtime result is pending.";
                return false;
            }
            switch (part)
            {
                case PrayerEffectRestorationPart.RawBonus:
                    if (!(contribution.Attribute is FakeAttributeState attribute)
                        || !(contribution.RawBonus is FakeRawBonus bonus))
                    {
                        diagnostic =
                            $"Prayer effect residue for `{FindOwner(fake) ?? "<unknown>"}`: the exact " +
                            "recorded RawBonus reference is unavailable; nothing was changed and " +
                            "runtime result is pending.";
                        return false;
                    }
                    if (attribute.RemoveRawBonus(bonus))
                        _state.Mutation($"remove-rawbonus:{bonus.Value}");
                    return true;

                case PrayerEffectRestorationPart.FervourCollection:
                    if (!TryCheckTemporalIsolation(fake, part, out diagnostic))
                        return false;
                    if (!_state.ObtainsFervour)
                    {
                        _state.ObtainsFervour = true;
                        _state.Mutation("set:fervour-collection=true");
                    }
                    return true;

                case PrayerEffectRestorationPart.Invulnerability:
                    if (!fake.IsApplied)
                    {
                        diagnostic =
                            $"Prayer effect residue for `{FindOwner(fake) ?? "<unknown>"}`: a failed or " +
                            "partial apply left shared Invulnerable state; ownership cannot be " +
                            "established from an unapplied effect, nothing was changed and runtime " +
                            "result is pending.";
                        return false;
                    }
                    if (!TryCheckTemporalIsolation(fake, part, out diagnostic))
                        return false;
                    if (_state.Invulnerable)
                    {
                        _state.Invulnerable = false;
                        _state.Mutation("set:invulnerable=false");
                    }
                    return true;

                case PrayerEffectRestorationPart.AttackLevel:
                    if (!TryCheckTemporalIsolation(fake, part, out diagnostic))
                        return false;
                    if (!IsValidAttackLevel(contribution.PreviousAttackLevel))
                    {
                        diagnostic =
                            $"Prayer effect residue for `{FindOwner(fake) ?? "<unknown>"}`: the " +
                            "recorded previous attack level is invalid; nothing was changed and " +
                            "runtime result is pending.";
                        return false;
                    }
                    if (_state.AttackLevel != contribution.PreviousAttackLevel)
                    {
                        _state.AttackLevel = contribution.PreviousAttackLevel;
                        _state.Mutation($"set:attack-level={contribution.PreviousAttackLevel}");
                    }
                    return true;

                case PrayerEffectRestorationPart.AttackColor:
                    if (!TryCheckTemporalIsolation(fake, part, out diagnostic))
                        return false;
                    if (!Enum.IsDefined(typeof(PenitentSword.AttackColor), contribution.PreviousAttackColor))
                    {
                        diagnostic =
                            $"Prayer effect residue for `{FindOwner(fake) ?? "<unknown>"}`: the " +
                            "recorded previous attack color is invalid; nothing was changed and " +
                            "runtime result is pending.";
                        return false;
                    }
                    if (_state.AttackColor != contribution.PreviousAttackColor)
                    {
                        _state.AttackColor = contribution.PreviousAttackColor;
                        _state.Mutation($"set:attack-color={contribution.PreviousAttackColor}");
                    }
                    return true;

                case PrayerEffectRestorationPart.GuiltDrop:
                    if (!TryCheckTemporalIsolation(fake, part, out diagnostic))
                        return false;
                    if (!_state.GuiltDrop)
                    {
                        _state.GuiltDrop = true;
                        _state.Mutation("set:guilt-drop=true");
                    }
                    return true;

                case PrayerEffectRestorationPart.SwordEquip:
                    if (!TryCheckTemporalIsolation(fake, part, out diagnostic))
                        return false;
                    if (!_state.AllowEquipSwords)
                    {
                        _state.AllowEquipSwords = true;
                        _state.Mutation("set:allow-equip-swords=true");
                    }
                    return true;

                case PrayerEffectRestorationPart.HeavyAttackFlag:
                    if (!TryCheckHeavyIsolation(fake, part, out diagnostic))
                        return false;
                    if (_state.HeavyAttackPrayerEquipped)
                    {
                        _state.HeavyAttackPrayerEquipped = false;
                        _state.Mutation("set:heavy-flag=false");
                    }
                    return true;

                case PrayerEffectRestorationPart.HeavyAttackLevel:
                    if (!TryCheckHeavyIsolation(fake, part, out diagnostic))
                        return false;
                    if (!IsValidAttackLevel(contribution.PreviousAttackLevel))
                    {
                        diagnostic =
                            $"Prayer effect residue for `{FindOwner(fake) ?? "<unknown>"}`: the " +
                            "recorded previous heavy attack level is invalid; nothing was changed " +
                            "and runtime result is pending.";
                        return false;
                    }
                    if (_state.AttackLevel != contribution.PreviousAttackLevel)
                    {
                        _state.AttackLevel = contribution.PreviousAttackLevel;
                        _state.Mutation($"set:attack-level={contribution.PreviousAttackLevel}");
                    }
                    return true;

                default:
                    diagnostic =
                        $"Prayer effect residue for `{FindOwner(fake) ?? "<unknown>"}`: restoration " +
                        $"part `{part}` is not a supported single runtime contribution; nothing was " +
                        "changed and runtime result is pending.";
                    return false;
            }
        }

        private bool TryCheckTemporalIsolation(
            FakeItemComponent effect,
            PrayerEffectRestorationPart part,
            out string diagnostic)
        {
            diagnostic = null!;
            foreach (FakeItemComponent sibling in OtherPrayerEffects(effect))
            {
                if (part == PrayerEffectRestorationPart.Invulnerability
                    && sibling.ClaimsExternalInvulnerability)
                {
                    return Conflict(sibling, part, "another active effect owns shared Invulnerable state", out diagnostic);
                }
                if (!sibling.IsApplied)
                    continue;
                if (sibling.RuntimeKind == FakePrayerEffectKind.Heavy
                    && part == PrayerEffectRestorationPart.AttackLevel)
                {
                    return Conflict(sibling, part, "an active sibling heavy Prayer owns the shared attack level", out diagnostic);
                }
                if (sibling.RuntimeKind != FakePrayerEffectKind.Temporal)
                    continue;
                if (sibling.TemporalEffects.Any(candidate => MatchesTemporalPart(candidate, part)))
                    return Conflict(sibling, part, "an active sibling temporal Prayer owns the same shared state", out diagnostic);
            }
            return true;
        }

        private bool TryCheckHeavyIsolation(
            FakeItemComponent effect,
            PrayerEffectRestorationPart part,
            out string diagnostic)
        {
            diagnostic = null!;
            foreach (FakeItemComponent sibling in OtherPrayerEffects(effect))
            {
                if (!sibling.IsApplied)
                    continue;
                if (sibling.RuntimeKind == FakePrayerEffectKind.Heavy)
                    return Conflict(sibling, part, "an active sibling heavy Prayer owns the shared heavy flag and attack level", out diagnostic);
                if (sibling.RuntimeKind == FakePrayerEffectKind.Temporal
                    && sibling.TemporalEffects.Contains(ItemTemporalEffect.PenitentEffects.Level2Attack))
                {
                    return Conflict(sibling, part, "an active sibling temporal Prayer owns the shared attack level", out diagnostic);
                }
            }
            return true;
        }

        private bool Conflict(
            FakeItemComponent sibling,
            PrayerEffectRestorationPart part,
            string reason,
            out string diagnostic)
        {
            diagnostic =
                $"Prayer effect residue for `{FindOwner(sibling) ?? "<unknown>"}` ({part}) cannot be " +
                $"restored safely: {reason} on `{FindOwner(sibling) ?? "<unknown>"}` " +
                $"({sibling.ScriptType.Name}); nothing was guessed for the shared field and runtime " +
                "result is pending.";
            return false;
        }

        private IEnumerable<FakeItemComponent> OtherPrayerEffects(FakeItemComponent effect)
        {
            if (_items == null)
                return Enumerable.Empty<FakeItemComponent>();
            return _items.Targets
                .Where(target => target.IsPrayer)
                .SelectMany(target => target.Components)
                .Where(component => !component.Destroyed && !ReferenceEquals(component, effect))
                .ToList();
        }

        private string FindOwner(FakeItemComponent effect)
        {
            return GetEffectOwnerPrayerId(effect);
        }

        private static bool MatchesTemporalPart(
            ItemTemporalEffect.PenitentEffects temporal,
            PrayerEffectRestorationPart part)
        {
            switch (temporal)
            {
                case ItemTemporalEffect.PenitentEffects.StopFervourRecolection:
                    return part == PrayerEffectRestorationPart.FervourCollection;
                case ItemTemporalEffect.PenitentEffects.Invulnerable:
                    return part == PrayerEffectRestorationPart.Invulnerability;
                case ItemTemporalEffect.PenitentEffects.Level2Attack:
                    return part == PrayerEffectRestorationPart.AttackLevel;
                case ItemTemporalEffect.PenitentEffects.RedAttack:
                    return part == PrayerEffectRestorationPart.AttackColor;
                case ItemTemporalEffect.PenitentEffects.StopGuiltDrop:
                    return part == PrayerEffectRestorationPart.GuiltDrop;
                case ItemTemporalEffect.PenitentEffects.DisableUnEquipSword:
                    return part == PrayerEffectRestorationPart.SwordEquip;
                default:
                    return false;
            }
        }

        private PrayerEffectRestorationPart PartsForTemporal(FakeItemComponent fake)
        {
            PrayerEffectRestorationPart parts = PrayerEffectRestorationPart.None;
            if (fake.TemporalEffects.Contains(ItemTemporalEffect.PenitentEffects.StopFervourRecolection)
                && !_state.ObtainsFervour)
                parts |= PrayerEffectRestorationPart.FervourCollection;
            if (fake.TemporalEffects.Contains(ItemTemporalEffect.PenitentEffects.Invulnerable)
                && _state.Invulnerable)
                parts |= PrayerEffectRestorationPart.Invulnerability;
            if (fake.TemporalEffects.Contains(ItemTemporalEffect.PenitentEffects.Level2Attack)
                && _state.AttackLevel == 2)
                parts |= PrayerEffectRestorationPart.AttackLevel;
            if (fake.TemporalEffects.Contains(ItemTemporalEffect.PenitentEffects.RedAttack)
                && _state.AttackColor == PenitentSword.AttackColor.Red)
                parts |= PrayerEffectRestorationPart.AttackColor;
            if (fake.TemporalEffects.Contains(ItemTemporalEffect.PenitentEffects.StopGuiltDrop)
                && !_state.GuiltDrop)
                parts |= PrayerEffectRestorationPart.GuiltDrop;
            if (fake.TemporalEffects.Contains(ItemTemporalEffect.PenitentEffects.DisableUnEquipSword)
                && !_state.AllowEquipSwords)
                parts |= PrayerEffectRestorationPart.SwordEquip;
            return parts;
        }

        private static bool IsValidAttackLevel(int level)
        {
            return level >= 1 && level <= 2;
        }

        private static string KindName(FakeItemComponent effect)
        {
            switch (effect.RuntimeKind)
            {
                case FakePrayerEffectKind.Stat:
                    return "ObjectEffect_Stat";
                case FakePrayerEffectKind.Heavy:
                    return "HeavyAttackPrayerEffect";
                case FakePrayerEffectKind.Temporal:
                    return "ItemTemporalEffect";
                default:
                    return effect.ScriptType.Name;
            }
        }
    }

    internal partial class FakeItemComponent
    {
        internal bool RuntimeInitialized { get; set; }
        internal FakePrayerEffectKind RuntimeKind { get; set; }
        internal bool IsApplied { get; set; }
        internal bool ConsumeCurrentImmediately { get; set; }
        internal EntityStats.StatsTypes StatType { get; set; } = EntityStats.StatsTypes.Strength;
        internal ObjectEffect_Stat.EffectMode EffectMode { get; set; } = ObjectEffect_Stat.EffectMode.Bonus;
        internal float EffectValue { get; set; }
        internal float EffectMultiplier { get; set; } = 1f;
        internal float CurrentDelta { get; set; }
        internal float AppliedCurrentDelta { get; set; }
        internal FakeRawBonus Bonus { get; set; } = null!;
        internal FakeApplyFailure Failure { get; set; }
        internal int ThrowAfterTemporalChanges { get; set; }
        internal int HeavyPreviousLevel { get; set; } = 1;
        internal int TemporalPreviousAttackLevel { get; set; } = 1;
        internal PenitentSword.AttackColor TemporalPreviousAttackColor { get; set; } =
            PenitentSword.AttackColor.Default;
        internal List<ItemTemporalEffect.PenitentEffects> TemporalEffects { get; set; } = [];

        /// <summary>Marks a non-temporal fake effect (for example a guardian) owning shared Invulnerable.</summary>
        internal bool ClaimsExternalInvulnerability { get; set; }
    }
}
