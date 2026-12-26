using Blasphemous.Framework.Items;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.Framework.Stats.TestModB.Verification;
using Blasphemous.ModdingAPI;

namespace Blasphemous.Framework.Stats.TestModB.Effects;

internal sealed class CompetingAcquireRB01OnceEffect : ModItemEffectOnAcquire
{
    private readonly EffectProbe _probe;

    internal CompetingAcquireRB01OnceEffect(BlasMod mod)
    {
        _probe = new EffectProbe(
            mod, "RB01", "OnAcquire", TestModBProbes.ConflictAcquireRB01Once, nameof(CompetingAcquireRB01OnceEffect),
            "modRole=external-B kind=CompetingOnceClaim family=RB trigger=OnAcquire activateOnce=true peerProbe=A.Acquire.RB01.Once expectedHostOutcome=factory-only-discard");
    }

    protected override bool ActivateOnce => true;
    protected override void Initialize() => _probe.Initialize();
    protected override void ApplyEffect() => _probe.ApplyEffect();
    protected override void RemoveEffect() => _probe.RemoveEffect();
    protected override void Update() => _probe.Update();
    protected override void Dispose() => _probe.Dispose();
}
