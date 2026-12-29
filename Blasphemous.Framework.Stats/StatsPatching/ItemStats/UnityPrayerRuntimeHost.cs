using Blasphemous.ModdingAPI;
using Framework.Inventory;
using Framework.Managers;
using Gameplay.GameControllers.Penitent;
using Gameplay.GameControllers.Penitent.Attack;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats;

/// <summary>
/// The production <see cref="IPrayerRuntimeHost"/>: the only place that resolves the live
/// Prayer item and Penitent controller for Prayer runtime state.
/// </summary>
internal sealed class UnityPrayerRuntimeHost : IPrayerRuntimeHost
{
    /// <summary>
    /// The host used by the running mod.
    /// </summary>
    internal static UnityPrayerRuntimeHost Instance { get; } = new UnityPrayerRuntimeHost();

    private UnityPrayerRuntimeHost()
    {
    }

    /// <inheritdoc/>
    public string GetNativePrayerId(object target)
    {
        // Identity stays available for a destroyed Unity object so a lost owner can be named in
        // a diagnostic; liveness is reported separately by IsTargetAlive.
        return target is Prayer prayer ? prayer.id : null;
    }

    /// <inheritdoc/>
    public bool IsTargetAlive(object target)
    {
        return target is Prayer prayer && prayer != null;
    }

    /// <inheritdoc/>
    public object ResolveEquippedSwordController()
    {
        Penitent penitent = Core.Logic != null ? Core.Logic.Penitent : null;
        if (penitent == null)
            return null;

        PenitentAttack attack = penitent.PenitentAttack;
        return attack != null ? (object)attack : null;
    }

    /// <inheritdoc/>
    public bool IsControllerAlive(object controller)
    {
        if (!(controller is PenitentAttack attack) || attack == null)
            return false;

        Penitent penitent = Core.Logic != null ? Core.Logic.Penitent : null;
        return penitent != null && ReferenceEquals(penitent.PenitentAttack, attack);
    }

    /// <inheritdoc/>
    public float ReadEquippedSwordLifeDrain(object controller)
    {
        return ((PenitentAttack)controller).LifeDrainedByPrayerUse;
    }

    /// <inheritdoc/>
    public void WriteEquippedSwordLifeDrain(object controller, float value)
    {
        ((PenitentAttack)controller).LifeDrainedByPrayerUse = value;
    }

    /// <inheritdoc/>
    public void ReportDiagnostic(string message)
    {
        if (!string.IsNullOrEmpty(message))
            ModLog.Error(message);
    }
}
