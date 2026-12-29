using System;

namespace Blasphemous.Framework.Stats.StatsPatching.PenitentReach;

/// <summary>
/// Thin native consumer adapter for <c>PenitentAttack.CheckCriticalHit</c>. It asks the coordinator
/// for the effective value only at the native evaluation boundary and applies the returned decision
/// with the same <c>roll &lt;= chance</c> comparison the game uses. With no active owner it declines
/// to handle the call and never invokes the roll.
/// </summary>
internal static class PenitentCriticalChanceConsumer
{
    internal static bool TryEvaluate(
        PenitentReachCoordinator coordinator,
        object consumerContext,
        Func<float> roll,
        out float effectiveChance,
        out bool criticalHit)
    {
        criticalHit = false;
        if (coordinator == null
            || !coordinator.TryResolveConsumerValue(PenitentReachField.CriticalChance, consumerContext, out effectiveChance))
        {
            effectiveChance = 0f;
            return false;
        }

        if (roll == null)
            throw new ArgumentNullException(nameof(roll));

        criticalHit = roll() <= effectiveChance;
        return true;
    }
}
