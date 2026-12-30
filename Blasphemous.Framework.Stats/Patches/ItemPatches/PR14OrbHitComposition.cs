using Blasphemous.Framework.Stats.Patches;
using Gameplay.GameControllers.Enemies.BellGhost;
using Gameplay.GameControllers.Entities;
using HarmonyLib;
using System;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Builds the effective PR14 orb hit from the native projectile's just-created <c>weaponHit</c>.
/// </summary>
internal static class PR14OrbHitComposition
{
    internal static Hit CreateEffectiveHit(ProjectileWeapon projectileWeapon, HitPatchData hitData)
    {
        if (ReferenceEquals(projectileWeapon, null))
            throw new ArgumentNullException(nameof(projectileWeapon));
        if (hitData == null)
            throw new ArgumentNullException(nameof(hitData));

        return CreateEffectiveHit(projectileWeapon, hitData, hitData.FinalDamage);
    }

    /// <summary>
    /// Uses the native <c>weaponHit</c> as the baseline for nullable hit-value overrides and the
    /// already-resolved final damage. The resolved-damage overload keeps that composition
    /// verifiable without the live Penitent stat singletons.
    /// </summary>
    internal static Hit CreateEffectiveHit(
        ProjectileWeapon projectileWeapon,
        HitPatchData hitData,
        float? resolvedFinalDamage)
    {
        if (ReferenceEquals(projectileWeapon, null))
            throw new ArgumentNullException(nameof(projectileWeapon));
        if (hitData == null)
            throw new ArgumentNullException(nameof(hitData));

        Hit nativeWeaponHit = Traverse.Create(projectileWeapon).Field("weaponHit").GetValue<Hit>();
        return hitData.CreateHit(nativeWeaponHit, resolvedFinalDamage);
    }
}
