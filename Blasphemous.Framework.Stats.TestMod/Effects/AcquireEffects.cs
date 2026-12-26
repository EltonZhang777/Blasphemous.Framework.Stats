using Blasphemous.Framework.Items;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.ModdingAPI;

namespace Blasphemous.Framework.Stats.TestMod.Effects;

internal sealed class AcquireRB01OnceEffect : ModItemEffectOnAcquire
{
    private readonly EffectProbe _probe;

    internal AcquireRB01OnceEffect(BlasMod mod)
    {
        _probe = new EffectProbe(mod, "RB01", "OnAcquire", "A.Acquire.RB01.Once",
            "AcquireRB01OnceEffect",
            "activateOnce=true sharedFlag=RB01_EFFECT flagOwner=Items family=RB");
    }

    protected override bool ActivateOnce { get { return true; } }
    protected override void Initialize() { _probe.Initialize(); }
    protected override void ApplyEffect() { _probe.ApplyEffect(); }
    protected override void RemoveEffect() { _probe.RemoveEffect(); }
    protected override void Update() { _probe.Update(); }
    protected override void Dispose() { _probe.Dispose(); }
}

internal sealed class AcquireRB01PersistentEffect : ModItemEffectOnAcquire
{
    private readonly EffectProbe _probe;

    internal AcquireRB01PersistentEffect(BlasMod mod)
    {
        _probe = new EffectProbe(mod, "RB01", "OnAcquire", "A.Acquire.RB01.Persistent",
            "AcquireRB01PersistentEffect",
            "activateOnce=false sharedFlag=RB01_EFFECT sharedFlagOwnedBy=ItemsOnly family=RB");
    }

    protected override bool ActivateOnce { get { return false; } }
    protected override void Initialize() { _probe.Initialize(); }
    protected override void ApplyEffect() { _probe.ApplyEffect(); }
    protected override void RemoveEffect() { _probe.RemoveEffect(); }
    protected override void Update() { _probe.Update(); }
    protected override void Dispose() { _probe.Dispose(); }
}
