using Blasphemous.Framework.Items;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.Framework.Stats.TestModB.Verification;
using Blasphemous.ModdingAPI;

namespace Blasphemous.Framework.Stats.TestModB.Effects;

internal sealed class AdditiveEquipRB01Effect : ModItemEffectOnEquip
{
    private readonly EffectProbe _probe;

    internal AdditiveEquipRB01Effect(BlasMod mod)
    {
        _probe = new EffectProbe(
            mod, "RB01", "OnEquip", TestModBProbes.AdditiveEquipRB01, nameof(AdditiveEquipRB01Effect),
            "modRole=external-B kind=Additive family=RB trigger=OnEquip peerProbe=A.Equip.RB01");
    }

    protected override void Initialize() => _probe.Initialize();
    protected override void ApplyEffect() => _probe.ApplyEffect();
    protected override void RemoveEffect() => _probe.RemoveEffect();
    protected override void Update() => _probe.Update();
    protected override void Dispose() => _probe.Dispose();
}
