using Blasphemous.Framework.Items;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.ModdingAPI;

namespace Blasphemous.Framework.Stats.TestMod.Effects;

internal sealed class PrayerUsePR01ModifiedEffect : ModItemEffectOnPrayerUse
{
    private readonly EffectProbe _probe;

    internal PrayerUsePR01ModifiedEffect(BlasMod mod)
    {
        _probe = new EffectProbe(mod, "PR01", "OnPrayerUse", "A.PrayerUse.PR01.Modified",
            "PrayerUsePR01ModifiedEffect",
            "effectTime=3 usePrayerDurationModifier=true family=PR");
    }

    protected override float EffectTime { get { return 3f; } }
    protected override bool UsePrayerDurationModifier { get { return true; } }
    protected override void Initialize() { _probe.Initialize(); }
    protected override void ApplyEffect() { _probe.ApplyEffect(); }
    protected override void RemoveEffect() { _probe.RemoveEffect(); }
    protected override void Update() { _probe.Update(); }
    protected override void Dispose() { _probe.Dispose(); }
}

internal sealed class PrayerUsePR01UnmodifiedEffect : ModItemEffectOnPrayerUse
{
    private readonly EffectProbe _probe;

    internal PrayerUsePR01UnmodifiedEffect(BlasMod mod)
    {
        _probe = new EffectProbe(mod, "PR01", "OnPrayerUse", "A.PrayerUse.PR01.Unmodified",
            "PrayerUsePR01UnmodifiedEffect",
            "effectTime=2 usePrayerDurationModifier=false family=PR");
    }

    protected override float EffectTime { get { return 2f; } }
    protected override bool UsePrayerDurationModifier { get { return false; } }
    protected override void Initialize() { _probe.Initialize(); }
    protected override void ApplyEffect() { _probe.ApplyEffect(); }
    protected override void RemoveEffect() { _probe.RemoveEffect(); }
    protected override void Update() { _probe.Update(); }
    protected override void Dispose() { _probe.Dispose(); }
}
