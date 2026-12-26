using Blasphemous.Framework.Items;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.Framework.Stats.TestModB.Verification;
using Blasphemous.ModdingAPI;

namespace Blasphemous.Framework.Stats.TestModB.Effects;

internal sealed class AdditiveEquipPR01Effect : ModItemEffectOnEquip
{
    private readonly EffectProbe _probe;

    internal AdditiveEquipPR01Effect(BlasMod mod)
    {
        _probe = new EffectProbe(
            mod, "PR01", "OnEquip", TestModBProbes.AdditiveEquipPR01, nameof(AdditiveEquipPR01Effect),
            "modRole=external-B kind=Additive family=PR trigger=OnEquip peerProbe=A.Equip.PR01");
    }

    protected override void Initialize() => _probe.Initialize();
    protected override void ApplyEffect() => _probe.ApplyEffect();
    protected override void RemoveEffect() => _probe.RemoveEffect();
    protected override void Update() => _probe.Update();
    protected override void Dispose() => _probe.Dispose();
}
