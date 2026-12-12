using Framework.Managers;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.Patches;

/// <summary>
/// Shared hit value calculations used by the prayer hit data.
/// </summary>
internal static class HitPatchController
{
    /// <summary>
    /// Calculate the final damage of a hit.
    /// </summary>
    /// <param name="baseDamage">base damage before bonuses and multipliers</param>
    /// <param name="finalMultiplier">final damage multiplier after individual multipliers are calculated</param>
    /// <param name="damageBonuses">individual stat bonus and their multiplier (e.g. 20 attack power with 50% of physical damage bonus will be input as {20, 0.5})</param>
    /// <returns>Final calculated damage</returns>
    internal static float CalculateFinalDamageWithBonuses(float baseDamage, float finalMultiplier, params KeyValuePair<float, float>[] damageBonuses)
    {
        float result = baseDamage;
        foreach (KeyValuePair<float, float> kvp in damageBonuses)
        {
            result += kvp.Key * kvp.Value;
        }
        result *= finalMultiplier;
        return result;
    }

    /// <summary>
    /// Calculate the final damage of a hit.
    /// </summary>
    /// <param name="baseDamage">base damage before bonuses and multipliers</param>
    /// <param name="finalMultiplier">final damage multiplier after individual multipliers are calculated</param>
    /// <param name="damageBonuses">individual stat bonus and their multiplier (e.g. 20 attack power with 50% of physical damage bonus will be input as {20, 0.5})</param>
    /// <returns>Final calculated damage</returns>
    internal static float? CalculateFinalDamageWithBonuses(float? baseDamage, float? finalMultiplier, params KeyValuePair<float?, float?>[] damageBonuses)
    {
        float? result = baseDamage;
        foreach (KeyValuePair<float?, float?> kvp in damageBonuses)
        {
            result += kvp.Key * kvp.Value;
        }
        result *= finalMultiplier;
        return result;
    }

    internal static float CalculatePrayerDamageMultiplier(float prayerBonusEfficiency)
    {
        return 1f + ((Core.Logic.Penitent.Stats.PrayerStrengthMultiplier.Final - 1f) * prayerBonusEfficiency);
    }

    internal static float? CalculatePrayerDamageMultiplier(float? prayerBonusEfficiency)
    {
        return 1f + ((Core.Logic.Penitent.Stats.PrayerStrengthMultiplier.Final - 1f) * prayerBonusEfficiency);
    }
}
