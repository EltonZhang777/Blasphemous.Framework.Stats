using System;

namespace Blasphemous.Framework.Stats.ItemExtensions
{
    /// <summary>
    /// The vanilla inventory families to which an accepted effect's trigger may attach.
    /// These bits describe the accepted Stats contract, not a mutable Items runtime field.
    /// </summary>
    [Flags]
    internal enum VanillaItemValidityMask
    {
        None = 0,
        RosaryBead = 1,
        Prayer = 2,
        SwordHeart = 4,
        Relic = 8,
        AllEquippable = RosaryBead | Prayer | SwordHeart | Relic,
    }

    /// <summary>
    /// Immutable accepted metadata baseline. The trigger and validity are derived from the
    /// verified authoring lineage; ActivateOnce is the instance-dependent value read once from
    /// the first factory result and is null for triggers without that getter.
    /// </summary>
    internal sealed class VanillaItemEffectMetadata
    {
        internal VanillaItemEffectMetadata(
            VanillaItemEffectTrigger trigger,
            VanillaItemValidityMask validityMask,
            bool? activateOnce)
        {
            Trigger = trigger;
            ValidityMask = validityMask;
            ActivateOnce = activateOnce;
        }

        internal VanillaItemEffectTrigger Trigger { get; private set; }

        internal VanillaItemValidityMask ValidityMask { get; private set; }

        internal bool? ActivateOnce { get; private set; }

        internal bool IsOnceOnlyAcquire
        {
            get { return Trigger == VanillaItemEffectTrigger.OnAcquire && ActivateOnce == true; }
        }

        internal bool Matches(VanillaItemEffectMetadata acceptedBaseline)
        {
            return acceptedBaseline != null
                && Trigger == acceptedBaseline.Trigger
                && ValidityMask == acceptedBaseline.ValidityMask
                && ActivateOnce == acceptedBaseline.ActivateOnce;
        }

        internal string Describe()
        {
            return "trigger='" + Trigger
                + "', validity='" + ValidityMask
                + "', ActivateOnce=" + (ActivateOnce.HasValue ? ActivateOnce.Value.ToString() : "<not applicable>");
        }
    }
}
