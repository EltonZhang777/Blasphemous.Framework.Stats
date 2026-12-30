using System.Globalization;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats;

/// <summary>
/// Pure gates queried by native Prayer adapters. A gate has no Unity or game dependency; it only
/// decides whether a published override applies and what effective value it supplies.
/// </summary>
internal static class PrayerRuntimeGates
{
    internal const string PR04Id = "PR04";
    internal const string PR04DrainState = "equipped-sword Life-drain coefficient";
    internal const string PR201Id = "PR201";
    internal const string PR201UnequipDisposalState = "unequip-time portal-disposal gate";
    internal const string PR201PortalRuntimeState =
        "portal placement offsets, base strength, damage factor and area-summon inputs";
    internal const float PR201NativeDamageFactor = 0.5f;
    internal const string PR202Id = "PR202";
    internal const string PR202GrabSuppressionState = "grab-suppression gate";
    internal const string PR07Id = "PR07";
    internal const string PR07MultishotState = "multishot slow-time and attack inputs";
    internal const string PR09Id = "PR09";
    internal const string PR09StormState = "storm timing, placement and attack inputs";
    internal const string PR09GeneratedAreaState =
        "generated storm-area damage, tick interval, loop duration and unavoidability";
    internal const string PR03Id = "PR03";
    internal const string PR03BeamAreaState =
        "beam-area tick interval, loop duration, unavoidability and ground-detection range";
    internal const string PR14Id = "PR14";
    internal const string PR14ProjectileState =
        "projectile speed, hit multiplicity, hit count, lifetime, unavoidability and acceleration";
    internal const string PR08Id = "PR08";
    internal const string PR08ShieldSystemState =
        "shield-system radius, frequency, follow speed and deploy time, and generated shield-child Strength values in native child order";
    internal const string PR101Id = "PR101";
    internal const string PR101GuardianState =
        "guardian base strength, action cooldown, attack distance and follow-distance inputs";
    internal const string PR15Id = "PR15";
    internal const string PR15ToxicCloudState =
        "toxic-cloud effect damage, instantiation interval, spawn offset and generated cloud tick lapse";
    internal const string PR05Id = "PR05";
    internal const string PR05CherubSystemState =
        "cherub-system attack distance and enemy-check interval, Prayer-strength efficiency, and " +
        "generated cherub-child base projectile damage in native slot order";
    internal const int PR05CherubSlotCount = 7;
    internal const string PR203Id = "PR203";
    internal const string PR203TrapLoopState =
        "trap-loop pulse count, show wait, charge lapse, between-pulse wait, hide wait, " +
        "base lightning damage and pulse-growth coefficient";
    internal const string PR12Id = "PR12";
    internal const string PR12DelayDecayState = "accepted-target delay-decay coefficient";
    internal const float PR12NativeDelayDecayCoefficient = 0.8f;

    /// <summary>
    /// Whether a PR12 accepted-target delay-decay coefficient satisfies the finite,
    /// non-negative invariant. Zero is supplied explicitly and no balance upper bound is imposed.
    /// </summary>
    internal static bool IsValidPR12DelayDecayCoefficient(float coefficient)
    {
        return IsFinite(coefficient) && coefficient >= 0f;
    }

    /// <summary>
    /// Formats a PR12 delay-decay coefficient invariantly for diagnostics.
    /// </summary>
    internal static string FormatPR12DelayDecayCoefficient(float coefficient)
    {
        return coefficient.ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Resolves the coefficient used by PR04's native equipped-sword Life-drain branch.
    /// Returns <c>false</c> when no override is published, preserving the native field.
    /// </summary>
    internal static bool TryResolvePR04EquippedSwordDrain(
        float? publishedOverride,
        out float coefficient)
    {
        if (!publishedOverride.HasValue)
        {
            coefficient = 0f;
            return false;
        }

        coefficient = publishedOverride.Value;
        return true;
    }

    /// <summary>
    /// Whether a PR04 equipped-sword Life-drain coefficient satisfies the native
    /// finite, non-negative invariant. No balance upper bound is imposed.
    /// </summary>
    internal static bool IsValidPR04EquippedSwordDrain(float coefficient)
    {
        return !float.IsNaN(coefficient)
            && !float.IsInfinity(coefficient)
            && coefficient >= 0f;
    }

    /// <summary>
    /// Formats a coefficient invariantly for diagnostics.
    /// </summary>
    internal static string FormatCoefficient(float coefficient)
    {
        return coefficient.ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Whether one PR03 generated beam-area numeric input satisfies the finite, non-negative
    /// invariant shared by tick interval, loop duration and ground-detection range. Zero is a
    /// supplied value and no balance upper bound is imposed.
    /// </summary>
    internal static bool IsValidPR03BeamAreaInput(float value)
    {
        return !float.IsNaN(value)
            && !float.IsInfinity(value)
            && value >= 0f;
    }

    /// <summary>
    /// Formats a PR03 beam-area input invariantly for diagnostics.
    /// </summary>
    internal static string FormatPR03BeamAreaInput(float value)
    {
        return value.ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Whether one PR07 attack input satisfies the finite, non-negative invariant shared by
    /// attack width, maximum range, slow-time duration and later-shot vertical spread. Zero is a
    /// supplied value and no balance upper bound is imposed.
    /// </summary>
    internal static bool IsValidPR07MultishotInput(float value)
    {
        return !float.IsNaN(value)
            && !float.IsInfinity(value)
            && value >= 0f;
    }

    /// <summary>
    /// Whether one PR14 generated-projectile speed or lifetime input satisfies the native
    /// finite, non-negative invariant. Zero is supplied and no balance upper bound is imposed.
    /// </summary>
    internal static bool IsValidPR14ProjectileInput(float value)
    {
        return !float.IsNaN(value)
            && !float.IsInfinity(value)
            && value >= 0f;
    }

    /// <summary>
    /// Formats a PR07 multishot input invariantly for diagnostics.
    /// </summary>
    internal static string FormatPR07MultishotInput(float value)
    {
        return value.ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Whether a PR14 generated projectile's hit count is non-negative.
    /// </summary>
    internal static bool IsValidPR14ProjectileCount(int value)
    {
        return value >= 0;
    }

    /// <summary>
    /// Whether one PR14 acceleration axis is finite. Acceleration may be negative or zero.
    /// </summary>
    internal static bool IsValidPR14Acceleration(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    /// <summary>
    /// Formats a PR14 generated-projectile number invariantly for diagnostics.
    /// </summary>
    internal static string FormatPR14ProjectileValue(float value)
    {
        return value.ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Whether one PR09 generated storm-area numeric input satisfies the finite, non-negative
    /// invariant shared by damage, tick interval and loop duration. Zero is a supplied value and
    /// no balance upper bound is imposed.
    /// </summary>
    internal static bool IsValidPR09GeneratedAreaInput(float value)
    {
        return !float.IsNaN(value)
            && !float.IsInfinity(value)
            && value >= 0f;
    }

    /// <summary>
    /// Formats a PR09 generated storm-area input invariantly for diagnostics.
    /// </summary>
    internal static string FormatPR09GeneratedAreaInput(float value)
    {
        return value.ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Whether one PR08 generated shield-system input satisfies the native finite, non-negative
    /// invariant shared by system radius, frequency, follow speed and deploy time and each
    /// generated shield child's Strength. Zero is a supplied value and no balance upper bound is
    /// imposed.
    /// </summary>
    internal static bool IsValidPR08ShieldSystemInput(float value)
    {
        return !float.IsNaN(value)
            && !float.IsInfinity(value)
            && value >= 0f;
    }

    /// <summary>
    /// Formats a PR08 shield-system input invariantly for diagnostics.
    /// </summary>
    internal static string FormatPR08ShieldSystemInput(float value)
    {
        return value.ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Whether one PR101 generated guardian input satisfies the native finite, non-negative
    /// invariant shared by base strength, action cooldown, attack distance and both follow-distance
    /// bounds. Zero is a supplied value and no balance upper bound is imposed.
    /// </summary>
    internal static bool IsValidPR101GuardianInput(float value)
    {
        return !float.IsNaN(value)
            && !float.IsInfinity(value)
            && value >= 0f;
    }

    /// <summary>
    /// Whether the two supplied PR101 follow-distance bounds keep the native positive-width
    /// interval: the native follow-speed factor divides by <c>max - min</c>, so a supplied pair
    /// must keep the minimum strictly below the maximum. When either bound is omitted the
    /// captured native bound applies and the pair is checked against it at the next native read.
    /// </summary>
    internal static bool IsValidPR101FollowDistanceRange(
        float? followDistanceMin,
        float? followDistanceMax)
    {
        return !followDistanceMin.HasValue
            || !followDistanceMax.HasValue
            || followDistanceMin.Value < followDistanceMax.Value;
    }

    /// <summary>
    /// Formats a PR101 generated guardian input invariantly for diagnostics.
    /// </summary>
    internal static string FormatPR101GuardianInput(float value)
    {
        return value.ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Whether a PR15 damage, instantiation interval or generated-cloud tick lapse satisfies the
    /// native finite, non-negative input invariant. Zero is a supplied value, not an omission, and
    /// no balance upper bound is imposed.
    /// </summary>
    internal static bool IsValidPR15ToxicCloudInput(float value)
    {
        return IsFinite(value) && value >= 0f;
    }

    /// <summary>
    /// Whether one PR15 spawn-offset axis is finite. Both signs are valid.
    /// </summary>
    internal static bool IsValidPR15SpawnOffset(float value)
    {
        return IsFinite(value);
    }

    /// <summary>
    /// Formats a PR15 input or captured native value invariantly for diagnostics.
    /// </summary>
    internal static string FormatPR15ToxicCloudInput(float value)
    {
        return value.ToString("R", CultureInfo.InvariantCulture);
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    /// <summary>
    /// Whether one PR05 generated cherub-system or cherub-child input satisfies the native
    /// finite, non-negative invariant shared by attack distance, enemy-check interval,
    /// Prayer-strength efficiency and each child base projectile damage. Zero is a supplied
    /// value and no balance upper bound is imposed.
    /// </summary>
    internal static bool IsValidPR05CherubInput(float value)
    {
        return !float.IsNaN(value)
            && !float.IsInfinity(value)
            && value >= 0f;
    }

    /// <summary>
    /// Formats a PR05 cherub input invariantly for diagnostics.
    /// </summary>
    internal static string FormatPR05CherubInput(float value)
    {
        return value.ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Pure native-equivalent PR05 cherub projectile damage strength. The native
    /// <c>AlliedCherubBehaviour.CalculateDamageStrength</c> is
    /// <c>1 + efficiency * (PrayerStrengthMultiplier.Final - 1)</c> with a hardcoded
    /// <c>0.125f</c> efficiency. A published PR05 efficiency replaces only that coefficient; the
    /// global PrayerStrengthMultiplier attribute is read by native code and is never written.
    /// </summary>
    internal static float CalculatePR05CherubDamageStrength(
        float prayerStrengthMultiplier,
        float efficiency)
    {
        return 1f + efficiency * (prayerStrengthMultiplier - 1f);
    }

    /// <summary>
    /// Resolves the <c>IsPrayerEquipped("PR202")</c> operand used by the native grab branch.
    /// An omitted override or <c>true</c> keeps the native equipped state; <c>false</c> removes
    /// only PR202's contribution, so a not-equipped Prayer is never forced to suppress a grab.
    /// </summary>
    internal static bool ResolvePR202EquippedForGrab(
        bool nativeEquipped,
        bool? publishedOverride)
    {
        return nativeEquipped && publishedOverride != false;
    }

    /// <summary>
    /// Pure form of the native grab-suppression clause without the separate invulnerability
    /// check: PR202 suppresses only while natively equipped, casting and not disabled.
    /// </summary>
    internal static bool ShouldSuppressPR202Grab(
        bool nativeEquipped,
        bool nativeUsingAbility,
        bool? publishedOverride)
    {
        return ResolvePR202EquippedForGrab(nativeEquipped, publishedOverride)
            && nativeUsingAbility;
    }

    /// <summary>
    /// Resolves the <c>IsPrayerEquipped("PR201")</c> operand used by the native unequip check in
    /// <c>PrayerMiriam.OnUpdate</c>. An omitted override or <c>true</c> keeps the native equipped
    /// state; <c>false</c> suppresses only that unequip-time disposal by treating PR201 as still
    /// contributing, whether or not it is natively equipped.
    /// </summary>
    internal static bool ResolvePR201EquippedForUnequipCheck(
        bool nativeEquipped,
        bool? publishedOverride)
    {
        return nativeEquipped || publishedOverride == false;
    }

    /// <summary>
    /// Pure form of <c>PrayerMiriam.OnUpdate</c>'s unequip-time portal disposal: disposal runs
    /// when the resolved equipped operand is false. Omission and <c>true</c> match vanilla;
    /// <c>false</c> never disposes through this check. Effect-removal disposal is separate.
    /// </summary>
    internal static bool ShouldDisposePR201PortalOnUnequipCheck(
        bool nativeEquipped,
        bool? publishedOverride)
    {
        return !ResolvePR201EquippedForUnequipCheck(nativeEquipped, publishedOverride);
    }

    /// <summary>
    /// Whether a signed PR201 placement offset is finite. Negative offsets are meaningful because
    /// native <c>PrayerMiriam</c> adds the vertical value and applies a facing-dependent sign to
    /// the horizontal value.
    /// </summary>
    internal static bool IsValidPR201Offset(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    /// <summary>
    /// Whether a PR201 strength, damage-factor, duration or spacing input is finite and
    /// non-negative. Zero is supplied and no balance upper bound is imposed.
    /// </summary>
    internal static bool IsValidPR201PortalInput(float value)
    {
        return !float.IsNaN(value)
            && !float.IsInfinity(value)
            && value >= 0f;
    }

    /// <summary>
    /// Whether a PR201 portal area count is non-negative. The native field is an integer and the
    /// pool is sized once at native start, so this validates the count only.
    /// </summary>
    internal static bool IsValidPR201AreaCount(int value)
    {
        return value >= 0;
    }

    /// <summary>
    /// Formats a PR201 numeric input invariantly for diagnostics.
    /// </summary>
    internal static string FormatPR201Value(float value)
    {
        return value.ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Resolves the factor substituted for the literal <c>0.5f</c> in native
    /// <c>MiriamPortalPrayerAttack.CreateHit</c>. Omission deliberately returns that literal.
    /// </summary>
    internal static float ResolvePR201PortalDamageFactor(float? publishedOverride)
    {
        return publishedOverride ?? PR201NativeDamageFactor;
    }

    /// <summary>
    /// Pure numerical form of the native optional-stunt portal hit. It uses the portal's final
    /// Strength and the shared Penitent final damage multiplier as read-only inputs; neither
    /// global multiplier is written, and no damage type or target selection enters this formula.
    /// </summary>
    internal static float ComputePR201PortalHitDamage(
        float portalStrengthFinal,
        float sharedPenitentDamageMultiplierFinal,
        float effectiveDamageFactor)
    {
        return portalStrengthFinal * sharedPenitentDamageMultiplierFinal * effectiveDamageFactor;
    }

    /// <summary>
    /// Whether one PR203 trap-loop floating input (a phase wait or the pulse-growth coefficient)
    /// satisfies the native <c>WaitForSeconds</c> and pulse-count invariants. A negative wait would
    /// make the native coroutine fail when it creates the wait; a negative coefficient could
    /// subtract pulses under the native positive-addition branch. Zero is a supplied value and no
    /// balance upper bound is imposed.
    /// </summary>
    internal static bool IsValidPR203TrapLoopInput(float value)
    {
        return !float.IsNaN(value)
            && !float.IsInfinity(value)
            && value >= 0f;
    }

    /// <summary>
    /// Formats a PR203 trap-loop floating input invariantly for diagnostics.
    /// </summary>
    internal static string FormatPR203TrapLoopInput(float value)
    {
        return value.ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Whether a PR203 trap-loop integer input (<c>NumPulses</c> or
    /// <c>BaseLightningDamage</c>) satisfies its structural invariant. A pulse count or damage
    /// cannot be negative; zero is a supplied value and no balance upper bound is imposed.
    /// </summary>
    internal static bool IsValidPR203TrapLoopInteger(int value)
    {
        return value >= 0;
    }

}
