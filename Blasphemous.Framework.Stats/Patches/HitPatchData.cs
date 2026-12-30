using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Framework.Managers;
using Gameplay.GameControllers.Entities;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.Patches;

/// <summary>
/// Containing hit data of a specific patch towards a specific hit.
/// </summary>
public class HitPatchData
{
    public float? baseDamage;
    public float? attackDamageMultiplier;
    public float? basePrayerDamage;
    public float? prayerBonusEfficiency;
    public float? finalMultiplier = 1f;
    public HitValues hitValues = new();

    [JsonIgnore]
    public Func<bool> IsActive { get; set; }

    [JsonIgnore]
    public float? BaseAttackDamage => Core.Logic.Penitent.Stats.Strength.Final;

    [JsonIgnore]
    public float? FinalDamage => ResolveFinalDamage(BaseAttackDamage, Core.Logic.Penitent.Stats.PrayerStrengthMultiplier.Final);

    /// <summary>
    /// Evaluates the same final-damage arithmetic as <see cref="FinalDamage"/> with the live
    /// attack damage and Prayer strength multiplier supplied explicitly. The existing hit routes
    /// keep reading the live game values through <see cref="FinalDamage"/>; this overload lets the
    /// shared raw-input contract be verified without Unity or the game stat singletons.
    /// </summary>
    internal float? ResolveFinalDamage(float? baseAttackDamage, float prayerStrengthMultiplier)
    {
        return HitPatchController.CalculateFinalDamageWithBonuses(
            baseDamage,
            finalMultiplier,
            new KeyValuePair<float?, float?>(baseAttackDamage, attackDamageMultiplier),
            new KeyValuePair<float?, float?>(basePrayerDamage, HitPatchController.CalculatePrayerDamageMultiplier(prayerBonusEfficiency, prayerStrengthMultiplier)));
    }

    /// <summary>
    /// Create a <see cref="Hit"/> with the values of this instance.
    /// Null values in this instance are set to default values in the resulting Hit.
    /// </summary>
    public Hit CreateHit()
    {
        Hit result = hitValues.CreateHitFromValues();
        result.DamageAmount = FinalDamage.HasValue
            ? FinalDamage.Value
            : result.DamageAmount;
        return result;
    }

    /// <summary>
    /// Create a <see cref="Hit"/> with the values of this instance, using another Hit as reference.
    /// Null values in this instance are set to the corresponding values of the reference Hit.
    /// </summary>
    public Hit CreateHit(Hit originalHit)
    {
        return ApplyHit(originalHit, null, BaseAttackDamage, Core.Logic.Penitent.Stats.PrayerStrengthMultiplier.Final);
    }

    internal Hit CreateHit(Hit originalHit, float? resolvedFinalDamage)
    {
        Hit result = originalHit;
        hitValues.SetValueTo(ref result);
        result.DamageAmount = resolvedFinalDamage.HasValue
            ? resolvedFinalDamage.Value
            : result.DamageAmount;
        return result;
    }

    /// <summary>
    /// Creates a hit while replacing <paramref name="originalHit"/>'s damage baseline with the
    /// captured native fallback when no final damage override applies. Explicit <c>hitValues</c>
    /// damage still wins; the fallback only keeps a raw runtime input masked by explicit hitData
    /// from leaking through a transiently modified generated owner.
    /// </summary>
    internal Hit CreateHitWithFallback(Hit originalHit, float fallbackDamage)
    {
        return ApplyHit(
            originalHit,
            fallbackDamage,
            BaseAttackDamage,
            Core.Logic.Penitent.Stats.PrayerStrengthMultiplier.Final);
    }

    /// <summary>
    /// Evaluates the production hit assignment with the live attack damage and Prayer multiplier
    /// supplied by the caller, allowing the actual <see cref="Hit"/> construction path to be
    /// verified without the game stat singletons.
    /// </summary>
    internal Hit CreateHitWithFallback(
        Hit originalHit,
        float fallbackDamage,
        float? baseAttackDamage,
        float prayerStrengthMultiplier)
    {
        return ApplyHit(originalHit, fallbackDamage, baseAttackDamage, prayerStrengthMultiplier);
    }

    private Hit ApplyHit(
        Hit originalHit,
        float? fallbackDamage,
        float? baseAttackDamage,
        float prayerStrengthMultiplier)
    {
        Hit result = originalHit;
        if (hitValues != null && hitValues.HasAnyValue)
            hitValues.SetValueTo(ref result);
        if (fallbackDamage.HasValue && (hitValues == null || !hitValues.damageAmount.HasValue))
            result.DamageAmount = fallbackDamage.Value;
        float? finalDamage = ResolveFinalDamage(baseAttackDamage, prayerStrengthMultiplier);
        if (finalDamage.HasValue)
            result.DamageAmount = finalDamage.Value;
        return result;
    }

    public void CopyNonNullValuesTo(HitPatchData other)
    {
        if (baseDamage.HasValue)
            other.baseDamage = baseDamage.Value;
        if (attackDamageMultiplier.HasValue)
            other.attackDamageMultiplier = attackDamageMultiplier.Value;
        if (basePrayerDamage.HasValue)
            other.basePrayerDamage = basePrayerDamage.Value;
        if (prayerBonusEfficiency.HasValue)
            other.prayerBonusEfficiency = prayerBonusEfficiency.Value;
        if (finalMultiplier.HasValue)
            other.finalMultiplier = finalMultiplier.Value;
        if (hitValues != null)
            other.hitValues = hitValues;
    }
}
