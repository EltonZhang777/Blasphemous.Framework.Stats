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
    }

    /// <summary>
    /// Immutable accepted metadata baseline retained by one registration, captured from Stats'
    /// single validation read of each applicable getter. Later inventory instances must reproduce
    /// the trigger and those values in Stats' validation read. OnEquip and OnAcquire have no
    /// authored metadata beyond their verified trigger base. Ability and prayer-use baselines record
    /// the metadata their reviewed trigger contracts expose. This baseline is not Items' separate
    /// configuration read: when mounting an accepted host, the pinned Items base rereads the
    /// applicable getters for its mapping.
    /// </summary>
    internal sealed class VanillaItemEffectMetadataBaseline
    {
        private VanillaItemEffectMetadataBaseline(
            VanillaItemEffectTrigger trigger,
            VanillaItemEffectMetadataValidity validityMask,
            string abilityName,
            float effectTime,
            bool usePrayerDurationModifier)
        {
            Trigger = trigger;
            ValidityMask = validityMask;
            AbilityName = abilityName;
            EffectTime = effectTime;
            UsePrayerDurationModifier = usePrayerDurationModifier;
        }

        internal VanillaItemEffectTrigger Trigger { get; private set; }

        internal VanillaItemEffectMetadataValidity ValidityMask { get; private set; }

        internal string AbilityName { get; private set; }

        internal float EffectTime { get; private set; }

        internal bool UsePrayerDurationModifier { get; private set; }

        internal bool IsValid
        {
            get
            {
                bool hasTriggerBase = (ValidityMask & VanillaItemEffectMetadataValidity.TriggerBase) != 0;
                bool hasAbilityMetadata = Trigger == VanillaItemEffectTrigger.OnAbility
                    && (ValidityMask & (VanillaItemEffectMetadataValidity.AbilityName
                        | VanillaItemEffectMetadataValidity.EffectTime))
                        == (VanillaItemEffectMetadataValidity.AbilityName
                        | VanillaItemEffectMetadataValidity.EffectTime);
                return hasTriggerBase || hasAbilityMetadata;
            }
        }

        internal bool HasPrayerUseMetadata
        {
            get
            {
                return (ValidityMask & (VanillaItemEffectMetadataValidity.EffectTime
                    | VanillaItemEffectMetadataValidity.UsePrayerDurationModifier))
                    == (VanillaItemEffectMetadataValidity.EffectTime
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
                false);
        }

        internal static VanillaItemEffectMetadataBaseline ForAcquire()
        {
            return new VanillaItemEffectMetadataBaseline(
                VanillaItemEffectTrigger.OnAcquire,
                VanillaItemEffectMetadataValidity.TriggerBase,
                null,
                0f,
                false);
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
                usePrayerDurationModifier);
        }

        /// <summary>
        /// Records the already validated ability metadata. Callers must reject invalid values
        /// before creating this snapshot; it performs no coercion or trimming of the name.
        /// </summary>
        internal static VanillaItemEffectMetadataBaseline ForAbility(string abilityName, float effectTime)
        {
            return new VanillaItemEffectMetadataBaseline(
                VanillaItemEffectTrigger.OnAbility,
                VanillaItemEffectMetadataValidity.AbilityName
                    | VanillaItemEffectMetadataValidity.EffectTime,
                abilityName,
                effectTime,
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

            return true;
        }
    }
}
