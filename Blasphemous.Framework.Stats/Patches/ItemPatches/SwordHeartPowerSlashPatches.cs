using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;
using Framework.Inventory;
using Gameplay.GameControllers.Penitent.Attack;
using Gameplay.GameControllers.Penitent.Animator;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Reasserts the active Stats power-slash override after the native Sword Heart equips.
/// </summary>
[HarmonyPatch(typeof(PowerSlashesSwordHeartEffect))]
internal static class PowerSlashesSwordHeartEffect_OnApplyEffect_PowerSlashRuntime_Patch
{
    /// <summary>
    /// Observes neutral state before the native original applies HE201. This prefix is read-only;
    /// it never writes the penitent state and keeps an already-cached baseline authoritative.
    /// </summary>
    [HarmonyPatch("OnApplyEffect")]
    [HarmonyPrefix]
    public static void Prefix(PowerSlashesSwordHeartEffect __instance)
    {
        SwordHeartPowerSlashAdapter.BeforeNativePowerSlashApply(
            PatchSession.Current.SwordHearts,
            __instance.InvObj?.id,
            PatchSession.Current.Host as ISwordHeartRuntimeHost);
    }

    /// <summary>
    /// Applies the active override for this item during the native equip evaluation.
    /// </summary>
    [HarmonyPatch("OnApplyEffect")]
    [HarmonyPostfix]
    public static void Postfix(PowerSlashesSwordHeartEffect __instance)
    {
        SwordHeartPowerSlashAdapter.ApplyEquipOverride(
            PatchSession.Current.SwordHearts,
            __instance.InvObj?.id,
            PatchSession.Current.Host as ISwordHeartRuntimeHost);
    }
}

/// <summary>
/// Restores the captured state after the native Sword Heart removes its power-slash effect.
/// </summary>
[HarmonyPatch(typeof(PowerSlashesSwordHeartEffect))]
internal static class PowerSlashesSwordHeartEffect_OnRemoveEffect_PowerSlashRuntime_Patch
{
    /// <summary>
    /// Restores the captured baseline when this item's native effect is removed.
    /// </summary>
    [HarmonyPatch("OnRemoveEffect")]
    [HarmonyPostfix]
    public static void Postfix(PowerSlashesSwordHeartEffect __instance)
    {
        SwordHeartPowerSlashAdapter.RestoreAfterNativeRemove(
            PatchSession.Current.SwordHearts,
            __instance.InvObj?.id,
            PatchSession.Current.Host as ISwordHeartRuntimeHost);
    }
}

/// <summary>
/// Supplies the active Stats power-slash override to the next native sword-slash evaluation.
/// </summary>
[HarmonyPatch(typeof(PenitentAttackAnimations))]
internal static class PenitentAttackAnimations_SetSwordSlash_PowerSlashRuntime_Patch
{
    /// <summary>
    /// Writes the active override immediately before native slash state and color are selected.
    /// </summary>
    [HarmonyPatch("SetSwordSlash")]
    [HarmonyPrefix]
    public static void Prefix()
    {
        SwordHeartPowerSlashAdapter.ApplyAttackOverride(
            PatchSession.Current.SwordHearts,
            PatchSession.Current.Host as ISwordHeartRuntimeHost);
    }
}

/// <summary>
/// Supplies the active Stats power-slash override to the common desired-time attack entry used by
/// basic and ground-upward attacks.
/// </summary>
[HarmonyPatch(typeof(SwordAnimatorInyector))]
internal static class SwordAnimatorInyector_PlayAttackDesiredTime_PowerSlashRuntime_Patch
{
    /// <summary>
    /// Rewrites only the native level and color arguments while the owning power-slash effect is
    /// applied. The desired time and registered attack label remain untouched.
    /// </summary>
    [HarmonyPatch("PlayAttackDesiredTime")]
    [HarmonyPrefix]
    public static void Prefix(
        ref int attackLevel,
        ref PenitentSword.AttackColor color)
    {
        SwordHeartPowerSlashAdapter.ApplyPlayAttackDesiredTimeOverride(
            PatchSession.Current.SwordHearts,
            PatchSession.Current.Host as ISwordHeartRuntimeHost,
            ref attackLevel,
            ref color);
    }
}
