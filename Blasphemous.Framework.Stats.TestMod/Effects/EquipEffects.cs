using Blasphemous.Framework.Items;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.ModdingAPI;

namespace Blasphemous.Framework.Stats.TestMod.Effects;

internal sealed class EquipRB01Effect : ModItemEffectOnEquip
{
    private readonly EffectProbe _probe;

    internal EquipRB01Effect(BlasMod mod)
    {
        _probe = new EffectProbe(mod, "RB01", "OnEquip", "A.Equip.RB01", "EquipRB01Effect",
            "family=RB kind=OnEquip");
    }

    protected override void Initialize() { _probe.Initialize(); }
    protected override void ApplyEffect() { _probe.ApplyEffect(); }
    protected override void RemoveEffect() { _probe.RemoveEffect(); }
    protected override void Update() { _probe.Update(); }
    protected override void Dispose() { _probe.Dispose(); }
}

internal sealed class EquipPR01Effect : ModItemEffectOnEquip
{
    private readonly EffectProbe _probe;

    internal EquipPR01Effect(BlasMod mod)
    {
        _probe = new EffectProbe(mod, "PR01", "OnEquip", "A.Equip.PR01", "EquipPR01Effect",
            "family=PR kind=OnEquip");
    }

    protected override void Initialize() { _probe.Initialize(); }
    protected override void ApplyEffect() { _probe.ApplyEffect(); }
    protected override void RemoveEffect() { _probe.RemoveEffect(); }
    protected override void Update() { _probe.Update(); }
    protected override void Dispose() { _probe.Dispose(); }
}

internal sealed class EquipHE01Effect : ModItemEffectOnEquip
{
    private readonly EffectProbe _probe;

    internal EquipHE01Effect(BlasMod mod)
    {
        _probe = new EffectProbe(mod, "HE01", "OnEquip", "A.Equip.HE01", "EquipHE01Effect",
            "family=HE kind=OnEquip");
    }

    protected override void Initialize() { _probe.Initialize(); }
    protected override void ApplyEffect() { _probe.ApplyEffect(); }
    protected override void RemoveEffect() { _probe.RemoveEffect(); }
    protected override void Update() { _probe.Update(); }
    protected override void Dispose() { _probe.Dispose(); }
}

internal sealed class EquipRE01Effect : ModItemEffectOnEquip
{
    private readonly EffectProbe _probe;

    internal EquipRE01Effect(BlasMod mod)
    {
        _probe = new EffectProbe(mod, "RE01", "OnEquip", "A.Equip.RE01", "EquipRE01Effect",
            "family=RE kind=OnEquip");
    }

    protected override void Initialize() { _probe.Initialize(); }
    protected override void ApplyEffect() { _probe.ApplyEffect(); }
    protected override void RemoveEffect() { _probe.RemoveEffect(); }
    protected override void Update() { _probe.Update(); }
    protected override void Dispose() { _probe.Dispose(); }
}
