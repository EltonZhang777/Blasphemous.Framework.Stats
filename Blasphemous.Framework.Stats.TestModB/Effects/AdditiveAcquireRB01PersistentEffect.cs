using Blasphemous.Framework.Items;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.Framework.Stats.TestModB.Verification;
using Blasphemous.ModdingAPI;

namespace Blasphemous.Framework.Stats.TestModB.Effects;

internal sealed class AdditiveAcquireRB01PersistentEffect : ModItemEffectOnAcquire
{
    private readonly EffectProbe _probe;

    internal AdditiveAcquireRB01PersistentEffect(BlasMod mod)
    {
        _probe = new EffectProbe(
            mod, "RB01", "OnAcquire", TestModBProbes.AdditiveAcquireRB01Persistent, nameof(AdditiveAcquireRB01PersistentEffect),
            "modRole=external-B kind=Additive family=RB trigger=OnAcquire activateOnce=false peerProbe=A.Acquire.RB01.Persistent");
    }

    protected override bool ActivateOnce => false;
    protected override void Initialize() => _probe.Initialize();
    protected override void ApplyEffect() => _probe.ApplyEffect();
    protected override void RemoveEffect() => _probe.RemoveEffect();
    protected override void Update() => _probe.Update();
    protected override void Dispose() => _probe.Dispose();
}
