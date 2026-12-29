using Blasphemous.ModdingAPI;
using Framework.Managers;
using Gameplay.GameControllers.Entities;
using Gameplay.GameControllers.Penitent;
using Gameplay.GameControllers.Penitent.Attack;
using System;

namespace Blasphemous.Framework.Stats.StatsPatching.PenitentReach;

/// <summary>
/// Production adapter for <see cref="IPenitentReachHost"/>. It only maps opaque handles to game
/// objects and reads native values through the game's own <see cref="EntityStats"/> calculation;
/// ownership, precedence, capture and restoration decisions stay in the coordinator.
/// </summary>
internal sealed class UnityPenitentReachHost : IPenitentReachHost
{
    internal static UnityPenitentReachHost Instance { get; } = new();

    public object ResolveCurrentTarget()
    {
        return Core.Logic == null ? null : Core.Logic.Penitent;
    }

    public object ResolveConsumerTarget(object consumerContext)
    {
        PenitentAttack attack = consumerContext as PenitentAttack;
        return attack == null ? null : attack.EntityOwner as Penitent;
    }

    public bool IsTargetAlive(object target)
    {
        Penitent penitent = target as Penitent;
        return penitent != null && penitent.Stats != null;
    }

    public float ReadNativeAttributeValue(object target, EntityStats.StatsTypes attribute)
    {
        Penitent penitent = target as Penitent;
        if (penitent == null || penitent.Stats == null)
            return 0f;

        var nativeAttribute = penitent.Stats.GetByType(attribute);
        return nativeAttribute == null ? 0f : nativeAttribute.Final;
    }

    public void ReportDiagnostic(string message)
    {
        if (!string.IsNullOrEmpty(message))
            ModLog.Warn(message);
    }
}
