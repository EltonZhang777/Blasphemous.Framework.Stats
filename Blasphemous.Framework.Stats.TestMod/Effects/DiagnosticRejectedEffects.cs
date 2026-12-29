using Blasphemous.Framework.Items;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.ModdingAPI;

namespace Blasphemous.Framework.Stats.TestMod.Effects;

// These concrete classes exist only as factory-probe sentinels. Their registrations must be
// rejected before the respective lambda runs; a Factory marker is an actionable failure.

internal sealed class RejectLowercaseEquipEffect : ModItemEffectOnEquip
{
    internal RejectLowercaseEquipEffect(BlasMod mod)
    {
        new EffectProbe(mod, "rb01", "OnEquip", "A.Reject.LowercaseEquip",
            "RejectLowercaseEquipEffect", "family=RB kind=OnEquip expected=never-constructed");
    }

    protected override void ApplyEffect() { }
    protected override void RemoveEffect() { }
}

internal sealed class RejectPrayerOnBeadEffect : ModItemEffectOnPrayerUse
{
    internal RejectPrayerOnBeadEffect(BlasMod mod)
    {
        new EffectProbe(mod, "RB01", "OnPrayerUse", "A.Reject.PrayerOnBead",
            "RejectPrayerOnBeadEffect", "family=RB kind=OnPrayerUse expected=never-constructed");
    }

    protected override float EffectTime { get { return 1f; } }
    protected override bool UsePrayerDurationModifier { get { return false; } }
    protected override void ApplyEffect() { }
    protected override void RemoveEffect() { }
}

internal sealed class RejectAbstractShapeEffect : ModItemEffectOnEquip
{
    internal RejectAbstractShapeEffect(BlasMod mod)
    {
        new EffectProbe(mod, "RB02", "OnEquip", "A.Reject.AbstractShape",
            "RejectAbstractShapeEffect", "family=RB kind=OnEquip expected=never-constructed");
    }

    protected override void ApplyEffect() { }
    protected override void RemoveEffect() { }
}
