using Gameplay.GameControllers.Penitent.Attack;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;

/// <summary>
/// Pure coordination between the shared Sword Heart runtime state and the native equip, attack, and
/// removal evaluations. Harmony patches stay thin and delegate here.
/// </summary>
internal static class SwordHeartPowerSlashAdapter
{
    /// <summary>
    /// Observes neutral state immediately before native HE201 applies, without writing live state.
    /// </summary>
    internal static bool BeforeNativePowerSlashApply(
        SwordHeartRuntimeState runtime,
        string itemId,
        ISwordHeartRuntimeHost host)
    {
        if (runtime == null)
            return false;

        return runtime.BeforeNativePowerSlashApply(itemId, host);
    }

    /// <summary>
    /// Reasserts the active override when its owning inventory effect is equipped.
    /// </summary>
    internal static bool ApplyEquipOverride(
        SwordHeartRuntimeState runtime,
        string itemId,
        ISwordHeartRuntimeHost host)
    {
        if (runtime == null || host == null || string.IsNullOrEmpty(itemId))
            return false;
        if (!runtime.HasActivePowerSlashFor(itemId))
            return false;

        host.ApplyPowerSlash(runtime.ActivePowerSlash);
        runtime.MarkPowerSlashLiveApplied();
        return true;
    }

    /// <summary>
    /// Writes the active override immediately before a native sword-slash evaluation. This only
    /// happens while the owning native power-slash effect is applied.
    /// </summary>
    internal static bool ApplyAttackOverride(SwordHeartRuntimeState runtime, ISwordHeartRuntimeHost host)
    {
        if (!TryApplyAttackOverride(runtime, host, out PowerSlashSelection selection))
            return false;

        host.ApplyPowerSlash(selection);
        runtime.MarkPowerSlashLiveApplied();
        return true;
    }

    /// <summary>
    /// Rewrites the level and color arguments immediately before native
    /// <c>SwordAnimatorInyector.PlayAttackDesiredTime</c> selects its registered animation state.
    /// The desired time and label stay native. This only happens while the owning native
    /// power-slash effect is applied; inactive or neutral calls leave both arguments untouched.
    /// </summary>
    internal static bool ApplyPlayAttackDesiredTimeOverride(
        SwordHeartRuntimeState runtime,
        ISwordHeartRuntimeHost host,
        ref int attackLevel,
        ref PenitentSword.AttackColor color)
    {
        if (!TryApplyAttackOverride(runtime, host, out PowerSlashSelection selection))
            return false;

        host.ApplyPowerSlash(selection);
        runtime.MarkPowerSlashLiveApplied();
        attackLevel = selection.AttackLevel;
        color = selection.AttackColor.ToNativeAttackColor();
        return true;
    }

    /// <summary>
    /// Restores the captured baseline after the native power-slash effect removes itself. The
    /// override stays active for a later equip of the same item.
    /// </summary>
    internal static bool RestoreAfterNativeRemove(
        SwordHeartRuntimeState runtime,
        string itemId,
        ISwordHeartRuntimeHost host)
    {
        if (runtime == null || host == null || string.IsNullOrEmpty(itemId))
            return false;
        return runtime.RestoreAfterNativePowerSlashRemove(itemId, host);
    }

    private static bool TryApplyAttackOverride(
        SwordHeartRuntimeState runtime,
        ISwordHeartRuntimeHost host,
        out PowerSlashSelection selection)
    {
        selection = null;
        if (runtime == null || host == null || !runtime.HasActivePowerSlash)
            return false;

        PowerSlashSelection active = runtime.ActivePowerSlash;
        if (!host.IsPowerSlashEffectApplied(active.ItemId))
            return false;

        selection = active;
        return true;
    }

}
