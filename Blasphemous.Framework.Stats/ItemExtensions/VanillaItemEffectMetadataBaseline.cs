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
        EffectTime = 2,
        UsePrayerDurationModifier = 4,
    }

    /// <summary>
    /// Immutable accepted metadata baseline retained by one registration, captured from Stats'
    /// single validation read of each applicable getter. Later inventory instances must reproduce
    /// the trigger and those values in Stats' validation read. OnEquip has no authored metadata
    /// beyond its verified trigger base. This baseline is not Items' separate configuration read:
    /// when mounting a prayer-use host, the pinned Items base rereads both getters for its mapping.
    /// </summary>
    internal sealed class VanillaItemEffectMetadataBaseline
    {
        private VanillaItemEffectMetadataBaseline(
            VanillaItemEffectTrigger trigger,
            VanillaItemEffectMetadataValidity validityMask,
            float effectTime,
            bool usePrayerDurationModifier)
        {
            Trigger = trigger;
            ValidityMask = validityMask;
            EffectTime = effectTime;
            UsePrayerDurationModifier = usePrayerDurationModifier;
        }

        internal VanillaItemEffectTrigger Trigger { get; private set; }

        internal VanillaItemEffectMetadataValidity ValidityMask { get; private set; }

        internal bool IsValid
        {
            get
            {
                return (ValidityMask & VanillaItemEffectMetadataValidity.TriggerBase) != 0;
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

        internal float EffectTime { get; private set; }

        internal bool UsePrayerDurationModifier { get; private set; }

        internal static VanillaItemEffectMetadataBaseline ForEquip()
        {
            return new VanillaItemEffectMetadataBaseline(
                VanillaItemEffectTrigger.OnEquip,
                VanillaItemEffectMetadataValidity.TriggerBase,
                0f,
                false);
        }

        internal static VanillaItemEffectMetadataBaseline ForAcquire()
        {
            return new VanillaItemEffectMetadataBaseline(
                VanillaItemEffectTrigger.OnAcquire,
                VanillaItemEffectMetadataValidity.TriggerBase,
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
                effectTime,
                usePrayerDurationModifier);
        }
    }
}
