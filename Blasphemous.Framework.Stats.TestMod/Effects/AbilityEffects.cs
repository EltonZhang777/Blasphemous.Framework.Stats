using Blasphemous.Framework.Items;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.ModdingAPI;

namespace Blasphemous.Framework.Stats.TestMod.Effects;

internal sealed class AbilityHealingZeroRB01Effect : ModItemEffectOnAbility
{
    private readonly EffectProbe _probe;

    internal AbilityHealingZeroRB01Effect(BlasMod mod)
    {
        _probe = new EffectProbe(mod, "RB01", "OnAbility", "A.Ability.Healing.Zero.RB01",
            "AbilityHealingZeroRB01Effect",
            "abilityName=Healing effectTime=0 timer=false family=RB");
    }

    protected override string AbilityName { get { return "Healing"; } }
    protected override float EffectTime { get { return 0f; } }
    protected override void Initialize() { _probe.Initialize(); }
    protected override void ApplyEffect() { _probe.ApplyEffect(); }
    protected override void RemoveEffect() { _probe.RemoveEffect(); }
    protected override void Update() { _probe.Update(); }
    protected override void Dispose() { _probe.Dispose(); }
}

internal sealed class AbilityHealingPositiveRB01Effect : ModItemEffectOnAbility
{
    private readonly EffectProbe _probe;

    internal AbilityHealingPositiveRB01Effect(BlasMod mod)
    {
        _probe = new EffectProbe(mod, "RB01", "OnAbility", "A.Ability.Healing.Positive.RB01",
            "AbilityHealingPositiveRB01Effect",
            "abilityName=Healing effectTime=4 timer=true family=RB");
    }

    protected override string AbilityName { get { return "Healing"; } }
    protected override float EffectTime { get { return 4f; } }
    protected override void Initialize() { _probe.Initialize(); }
    protected override void ApplyEffect() { _probe.ApplyEffect(); }
    protected override void RemoveEffect() { _probe.RemoveEffect(); }
    protected override void Update() { _probe.Update(); }
    protected override void Dispose() { _probe.Dispose(); }
}
