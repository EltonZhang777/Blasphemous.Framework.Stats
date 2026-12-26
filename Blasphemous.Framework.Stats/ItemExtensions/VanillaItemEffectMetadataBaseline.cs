using System;

namespace Blasphemous.Framework.Stats.ItemExtensions
{
    /// <summary>
    /// Identifies which metadata facts were validated for an accepted registration. The flags
    /// describe validated fields, never unvalidated author input.
    /// </summary>
    [Flags]
    internal enum VanillaItemEffectMetadataValidity
    {
        None = 0,
        TriggerBase = 1,
        AbilityName = 2,
        EffectTime = 4,
        UsePrayerDurationModifier = 8,
        ActivateOnce = 16,
    }

    /// <summary>
    /// Immutable accepted metadata baseline retained by one registration, captured from Stats'
    /// single validation read of each applicable getter. Later inventory instances must reproduce
    /// the trigger and those values in Stats' validation read. Each trigger records exactly the
    /// fields compared on remount: OnEquip validates only TriggerBase and has no additional
    /// authored metadata; OnAbility validates TriggerBase, AbilityName and EffectTime; OnPrayerUse
    /// validates TriggerBase, EffectTime and UsePrayerDurationModifier; OnAcquire validates
    /// TriggerBase plus the once-only ActivateOnce flag. This baseline is not Items' separate
    /// configuration read: when mounting an accepted host, the pinned Items base rereads the
    /// applicable getters for its own mapping.
    /// </summary>
    internal sealed class VanillaItemEffectMetadataBaseline
    {
        private VanillaItemEffectMetadataBaseline(
            VanillaItemEffectTrigger trigger,
            VanillaItemEffectMetadataValidity validityMask,
            string abilityName,
            float effectTime,
            bool usePrayerDurationModifier,
            bool activateOnce)
        {
            Trigger = trigger;
            ValidityMask = validityMask;
            AbilityName = abilityName;
            EffectTime = effectTime;
            UsePrayerDurationModifier = usePrayerDurationModifier;
            ActivateOnce = activateOnce;
        }

        internal VanillaItemEffectTrigger Trigger { get; private set; }

        internal VanillaItemEffectMetadataValidity ValidityMask { get; private set; }

        internal string AbilityName { get; private set; }

        internal float EffectTime { get; private set; }

        internal bool UsePrayerDurationModifier { get; private set; }

        internal bool ActivateOnce { get; private set; }

        internal bool IsValid
        {
            get
            {
                switch (Trigger)
                {
                    case VanillaItemEffectTrigger.OnEquip:
                        return ValidityMask == VanillaItemEffectMetadataValidity.TriggerBase;
                    case VanillaItemEffectTrigger.OnAbility:
                        return ValidityMask == (VanillaItemEffectMetadataValidity.TriggerBase
                            | VanillaItemEffectMetadataValidity.AbilityName
                            | VanillaItemEffectMetadataValidity.EffectTime);
                    case VanillaItemEffectTrigger.OnPrayerUse:
                        return ValidityMask == (VanillaItemEffectMetadataValidity.TriggerBase
                            | VanillaItemEffectMetadataValidity.EffectTime
                            | VanillaItemEffectMetadataValidity.UsePrayerDurationModifier);
                    case VanillaItemEffectTrigger.OnAcquire:
                        return ValidityMask == (VanillaItemEffectMetadataValidity.TriggerBase
                            | VanillaItemEffectMetadataValidity.ActivateOnce);
                    default:
                        return false;
                }
            }
        }

        internal bool HasPrayerUseMetadata
        {
            get
            {
                return Trigger == VanillaItemEffectTrigger.OnPrayerUse
                    && ValidityMask == (VanillaItemEffectMetadataValidity.TriggerBase
                        | VanillaItemEffectMetadataValidity.EffectTime
                        | VanillaItemEffectMetadataValidity.UsePrayerDurationModifier);
            }
        }

        internal static VanillaItemEffectMetadataBaseline ForEquip()
        {
            return new VanillaItemEffectMetadataBaseline(
                VanillaItemEffectTrigger.OnEquip,
                VanillaItemEffectMetadataValidity.TriggerBase,
                null,
                0f,
                false,
                false);
        }

        internal static VanillaItemEffectMetadataBaseline ForAcquire(bool activateOnce)
        {
            return new VanillaItemEffectMetadataBaseline(
                VanillaItemEffectTrigger.OnAcquire,
                VanillaItemEffectMetadataValidity.TriggerBase
                    | VanillaItemEffectMetadataValidity.ActivateOnce,
                null,
                0f,
                false,
                activateOnce);
        }

        internal static VanillaItemEffectMetadataBaseline ForPrayerUse(float effectTime, bool usePrayerDurationModifier)
        {
            return new VanillaItemEffectMetadataBaseline(
                VanillaItemEffectTrigger.OnPrayerUse,
                VanillaItemEffectMetadataValidity.TriggerBase
                    | VanillaItemEffectMetadataValidity.EffectTime
                    | VanillaItemEffectMetadataValidity.UsePrayerDurationModifier,
                null,
                effectTime,
                usePrayerDurationModifier,
                false);
        }

        /// <summary>
        /// Records the already validated ability metadata. Callers must reject invalid values
        /// before creating this snapshot; it performs no coercion or trimming of the name.
        /// </summary>
        internal static VanillaItemEffectMetadataBaseline ForAbility(string abilityName, float effectTime)
        {
            return new VanillaItemEffectMetadataBaseline(
                VanillaItemEffectTrigger.OnAbility,
                VanillaItemEffectMetadataValidity.TriggerBase
                    | VanillaItemEffectMetadataValidity.AbilityName
                    | VanillaItemEffectMetadataValidity.EffectTime,
                abilityName,
                effectTime,
                false,
                false);
        }

        /// <summary>
        /// Value equality of the trigger, validity mask and every validated metadata field. A null
        /// candidate or a different validity mask never matches.
        /// </summary>
        internal bool Matches(VanillaItemEffectMetadataBaseline candidate)
        {
            if (candidate == null
                || Trigger != candidate.Trigger
                || ValidityMask != candidate.ValidityMask)
            {
                return false;
            }

            bool hasAbilityName = (ValidityMask & VanillaItemEffectMetadataValidity.AbilityName) != 0;
            if (hasAbilityName && !string.Equals(AbilityName, candidate.AbilityName, StringComparison.Ordinal))
            {
                return false;
            }

            bool hasEffectTime = (ValidityMask & VanillaItemEffectMetadataValidity.EffectTime) != 0;
            if (hasEffectTime && !EffectTime.Equals(candidate.EffectTime))
            {
                return false;
            }

            bool hasDurationModifier = (ValidityMask & VanillaItemEffectMetadataValidity.UsePrayerDurationModifier) != 0;
            if (hasDurationModifier && UsePrayerDurationModifier != candidate.UsePrayerDurationModifier)
            {
                return false;
            }

            bool hasActivateOnce = (ValidityMask & VanillaItemEffectMetadataValidity.ActivateOnce) != 0;
            if (hasActivateOnce && ActivateOnce != candidate.ActivateOnce)
            {
                return false;
            }

            return true;
        }
    }
}
