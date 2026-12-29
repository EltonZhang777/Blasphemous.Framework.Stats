using System;

namespace Blasphemous.Framework.Stats.StatsPatching.PenitentReach;

/// <summary>
/// Process-wide wiring for native reach adapters. The default coordinator belongs to the live
/// <see cref="PatchSession"/>; tests substitute their own coordinator through the internal provider.
/// </summary>
internal static class PenitentReachRuntime
{
    private static Func<PenitentReachCoordinator> _coordinatorProvider = DefaultCoordinator;
    private static Func<float> _criticalChanceRoll = DefaultCriticalChanceRoll;

    internal static Func<PenitentReachCoordinator> CoordinatorProvider
    {
        get => _coordinatorProvider;
        set => _coordinatorProvider = value ?? DefaultCoordinator;
    }

    internal static PenitentReachCoordinator Coordinator => _coordinatorProvider();

    /// <summary>
    /// The random roll source used only when an active owned override handles the native critical
    /// check. Production uses the same Unity random call as the original method; tests inject a
    /// deterministic roll without touching Unity.
    /// </summary>
    internal static Func<float> CriticalChanceRoll
    {
        get => _criticalChanceRoll;
        set => _criticalChanceRoll = value ?? DefaultCriticalChanceRoll;
    }

    private static PenitentReachCoordinator DefaultCoordinator()
    {
        return PatchSession.Current.Reach;
    }

    private static float DefaultCriticalChanceRoll()
    {
        return UnityEngine.Random.Range(0f, 1f);
    }
}
