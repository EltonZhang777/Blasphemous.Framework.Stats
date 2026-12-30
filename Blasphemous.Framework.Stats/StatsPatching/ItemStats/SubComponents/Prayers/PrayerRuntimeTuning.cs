using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;

/// <summary>
/// Optional Prayer-owned runtime tuning carried by an <see cref="InventoryItemData"/>.
/// </summary>
/// <remarks>
/// Runtime tuning is separate from the Values hierarchy: it is never exported, matched as an
/// effect value, or passed to an effect component writer. Each typed subsection belongs only to
/// the native Prayer that owns the behavior it tunes. A null section or null field omits the
/// override; a supplied value, including zero, is an active override.
/// </remarks>
public sealed class PrayerRuntimeTuning
{
    /// <summary>
    /// Runtime tuning owned by the native Prayer <c>PR04</c> (Distressing Saeta).
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public PR04PrayerRuntimeTuning pr04;

    /// <summary>
    /// Runtime tuning owned by the native Prayer <c>PR201</c> (Cantiña of the Blue Rose).
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public PR201PrayerRuntimeTuning pr201;

    /// <summary>
    /// Runtime tuning owned by the native Prayer <c>PR202</c> (PenitentTeleportToPriedieu).
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public PR202PrayerRuntimeTuning pr202;

    /// <summary>
    /// Runtime tuning owned by the native Prayer <c>PR03</c> (Debla of the Lights).
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public PR03PrayerRuntimeTuning pr03;

    /// <summary>
    /// Runtime tuning owned by the native Prayer <c>PR09</c> (Taranto to My Sister).
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public PR09PrayerRuntimeTuning pr09;

    /// <summary>
    /// Runtime tuning owned by the native Prayer <c>PR07</c> (Lorquiana).
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public PR07PrayerRuntimeTuning pr07;

    /// <summary>
    /// Runtime tuning owned by the native Prayer <c>PR08</c>.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public PR08PrayerRuntimeTuning pr08;

    /// <summary>
    /// Runtime tuning owned by the native Prayer <c>PR101</c> (Aubade of the Nameless Guardian).
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public PR101PrayerRuntimeTuning pr101;

    /// <summary>
    /// Runtime tuning owned by the native Prayer <c>PR15</c>.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public PR15PrayerRuntimeTuning pr15;
    /// <summary>
    /// Runtime tuning owned by the native Prayer <c>PR05</c> (Allied Cherub).
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public PR05PrayerRuntimeTuning pr05;

    /// <summary>
    /// Runtime tuning owned by the native Prayer <c>PR203</c>.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public PR203PrayerRuntimeTuning pr203;

    /// <summary>
    /// Runtime tuning owned by the native Prayer <c>PR12</c> (Cante Jondo of the Three Sisters).
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public PR12PrayerRuntimeTuning pr12;

    /// <summary>
    /// Runtime tuning owned by the native Prayer <c>PR14</c> (Verdiales of the Forsaken Hamlet).
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public PR14PrayerRuntimeTuning pr14;

    /// <summary>
    /// Unknown sections are retained so the runtime port can reject them with a concrete
    /// diagnostic instead of silently treating a typo as an omission.
    /// </summary>
    [JsonExtensionData]
    private IDictionary<string, JToken> UnrecognizedMembers { get; set; }

    internal bool HasUnrecognizedMembers
    {
        get { return UnrecognizedMembers != null && UnrecognizedMembers.Count > 0; }
    }

    internal string DescribeUnrecognizedMembers()
    {
        if (!HasUnrecognizedMembers)
            return string.Empty;

        var names = new List<string>(UnrecognizedMembers.Keys);
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names.ToArray());
    }
}

/// <summary>
/// Runtime tuning for the native Prayer <c>PR04</c> (Distressing Saeta).
/// </summary>
public sealed class PR04PrayerRuntimeTuning
{
    /// <summary>
    /// Optional override for the equipped-sword Life-drain coefficient.
    /// </summary>
    /// <remarks>
    /// The native PR04 equipped-sword branch multiplies the accepted sword hit damage by this
    /// coefficient and by <c>100</c>. A null value preserves the native field; <c>0</c> is a
    /// supplied override that drains no life. The value must be finite and non-negative.
    /// </remarks>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? equippedSwordLifeDrainCoefficient;

    /// <summary>
    /// Unknown fields are retained so the runtime port can reject them with a concrete
    /// diagnostic instead of silently treating a typo as an omission.
    /// </summary>
    [JsonExtensionData]
    private IDictionary<string, JToken> UnrecognizedMembers { get; set; }

    internal bool HasUnrecognizedMembers
    {
        get { return UnrecognizedMembers != null && UnrecognizedMembers.Count > 0; }
    }

    internal string DescribeUnrecognizedMembers()
    {
        if (!HasUnrecognizedMembers)
            return string.Empty;

        var names = new List<string>(UnrecognizedMembers.Keys);
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names.ToArray());
    }
}

/// <summary>
/// Runtime tuning for the native Prayer <c>PR201</c> (Cantiña of the Blue Rose).
/// </summary>
public sealed class PR201PrayerRuntimeTuning
{
    /// <summary>
    /// Optional override for PR201's contribution to unequip-time portal disposal.
    /// </summary>
    /// <remarks>
    /// Native <c>PrayerMiriam.OnUpdate</c> disposes the portal while PR201 is not equipped.
    /// A null value leaves that native check unchanged, and <c>true</c> keeps the vanilla
    /// contribution. <c>false</c> suppresses only this unequip-time disposal while PR201's
    /// effect is applied; normal effect-removal disposal and the portal's own lifetime rules are
    /// outside this gate.
    /// </remarks>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public bool? unequipPortalDisposalEnabled;

    /// <summary>
    /// Optional signed vertical offset used when the native portal placement calculates its
    /// position above the Penitent.
    /// </summary>
    /// <remarks>
    /// The override is transient: it is projected only around the native position calculation
    /// and restored before control returns to the caller. The value must be finite.
    /// </remarks>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? verticalOffset;

    /// <summary>
    /// Optional signed horizontal offset used when the native portal placement calculates its
    /// position beside the Penitent.
    /// </summary>
    /// <remarks>
    /// The sign still depends on the Penitent's facing exactly as in the native formula. The
    /// override is transient and the value must be finite.
    /// </remarks>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? horizontalOffset;

    /// <summary>
    /// Optional base Strength for each generated PR201 portal entity.
    /// </summary>
    /// <remarks>
    /// This replaces only the portal's own Strength base; the shared Penitent damage multiplier
    /// is never written. The value must be finite and non-negative.
    /// </remarks>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? portalBaseStrength;

    /// <summary>
    /// Optional replacement for the native <c>0.5</c> portal hit damage factor.
    /// </summary>
    /// <remarks>
    /// The hit still belongs to the portal and still applies the shared Penitent
    /// <c>DamageMultiplier.Final</c>. This value must be finite and non-negative.
    /// </remarks>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? portalDamageFactor;

    /// <summary>
    /// Optional replacement for the native portal area-summon count (<c>totalAreas</c>).
    /// </summary>
    /// <remarks>
    /// The value must be a non-negative whole number. It does not resize the native pool.
    /// </remarks>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public int? areaSummonCount;

    /// <summary>
    /// Optional replacement for the native portal area-summon duration in seconds
    /// (<c>seconds</c>).
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? areaSummonDuration;

    /// <summary>
    /// Optional replacement for the native distance between portal area-summon points
    /// (<c>distanceBetweenAreas</c>).
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? areaSummonSpacing;

    /// <summary>
    /// Unknown fields are retained so the runtime port can reject them with a concrete
    /// diagnostic instead of silently treating a typo as an omission.
    /// </summary>
    [JsonExtensionData]
    private IDictionary<string, JToken> UnrecognizedMembers { get; set; }

    internal bool HasUnrecognizedMembers
    {
        get { return UnrecognizedMembers != null && UnrecognizedMembers.Count > 0; }
    }

    internal bool HasAnyNumericValue
    {
        get
        {
            return verticalOffset.HasValue
                || horizontalOffset.HasValue
                || portalBaseStrength.HasValue
                || portalDamageFactor.HasValue
                || areaSummonCount.HasValue
                || areaSummonDuration.HasValue
                || areaSummonSpacing.HasValue;
        }
    }

    internal string DescribeUnrecognizedMembers()
    {
        if (!HasUnrecognizedMembers)
            return string.Empty;

        var names = new List<string>(UnrecognizedMembers.Keys);
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names.ToArray());
    }
}

/// <summary>
/// Runtime tuning for the native Prayer <c>PR202</c> (PenitentTeleportToPriedieu).
/// </summary>
public sealed class PR202PrayerRuntimeTuning
{
    /// <summary>
    /// Optional override for PR202's contribution to grab suppression.
    /// </summary>
    /// <remarks>
    /// Native <c>BlindBabyGrabManager.TryGrabPlayer</c> suppresses the grab while PR202 is
    /// equipped and its ability is being used. A null value leaves that native check unchanged,
    /// and <c>true</c> keeps the vanilla contribution. <c>false</c> disables only PR202's
    /// contribution in that branch, so the grab is not suppressed by it; the native
    /// invulnerability check and unrelated grabs are outside this gate.
    /// </remarks>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public bool? grabSuppressionEnabled;

    /// <summary>
    /// Unknown fields are retained so the runtime port can reject them with a concrete
    /// diagnostic instead of silently treating a typo as an omission.
    /// </summary>
    [JsonExtensionData]
    private IDictionary<string, JToken> UnrecognizedMembers { get; set; }

    internal bool HasUnrecognizedMembers
    {
        get { return UnrecognizedMembers != null && UnrecognizedMembers.Count > 0; }
    }

    internal string DescribeUnrecognizedMembers()
    {
        if (!HasUnrecognizedMembers)
            return string.Empty;

        var names = new List<string>(UnrecognizedMembers.Keys);
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names.ToArray());
    }
}

/// <summary>
/// Runtime tuning for the native Prayer <c>PR12</c> (Cante Jondo of the Three Sisters).
/// </summary>
public sealed class PR12PrayerRuntimeTuning
{
    /// <summary>
    /// Optional override for the native radial attack's per-target accepted-hit delay decay.
    /// Omission preserves the native <c>0.8</c> coefficient. Zero is a supplied override; the
    /// value must be finite and non-negative. This tuning changes only the delay progression
    /// between accepted targets in PR12's native damage coroutine, not the global slow-time system.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? delayDecayCoefficient;

    [JsonExtensionData]
    private IDictionary<string, JToken> UnrecognizedMembers { get; set; }

    internal bool HasUnrecognizedMembers
    {
        get { return UnrecognizedMembers != null && UnrecognizedMembers.Count > 0; }
    }

    internal bool HasAnyValue
    {
        get { return delayDecayCoefficient.HasValue; }
    }

    internal string DescribeUnrecognizedMembers()
    {
        if (!HasUnrecognizedMembers)
            return string.Empty;

        var names = new List<string>(UnrecognizedMembers.Keys);
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names.ToArray());
    }
}

/// <summary>
/// Runtime tuning for the native Prayer <c>PR03</c> (Debla of the Lights).
/// </summary>
/// <remarks>
/// Each field is a nullable override for one input of the pooled <c>BossSpawnedAreaAttack</c>
/// instance spawned by PR03's beam. Omission leaves the native input untouched, while an explicit
/// value (including zero or <c>false</c>) is an active override. The shadowed damage on the area
/// prefab is not a tuning input: PR03's effective raw beam damage is the effect's own
/// <c>DamageAmount</c> input on <c>PenitentLightBeamEffectValues</c>.
/// </remarks>
public sealed class PR03PrayerRuntimeTuning
{
    /// <summary>
    /// Optional override for the generated beam area's <c>timeBetweenTicks</c> tick interval, in
    /// seconds. Zero is a supplied override; the value must be finite and non-negative.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? timeBetweenTicks;

    /// <summary>
    /// Optional override for the generated beam area's <c>loopSeconds</c> loop duration, in
    /// seconds. Zero is a supplied override; the value must be finite and non-negative.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? loopSeconds;

    /// <summary>
    /// Optional override for the generated beam area's <c>unavoidable</c> hit flag.
    /// <c>false</c> is a supplied override.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public bool? unavoidable;

    /// <summary>
    /// Optional override for the generated beam area's <c>RangeGroundDetection</c>
    /// ground-detection range. Zero is a supplied override; the value must be finite and
    /// non-negative.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? groundDetectionRange;

    /// <summary>
    /// Unknown fields are retained so the runtime port can reject them with a concrete
    /// diagnostic instead of silently treating a typo as an omission.
    /// </summary>
    [JsonExtensionData]
    private IDictionary<string, JToken> UnrecognizedMembers { get; set; }

    internal bool HasUnrecognizedMembers
    {
        get { return UnrecognizedMembers != null && UnrecognizedMembers.Count > 0; }
    }

    internal bool HasAnyValue
    {
        get
        {
            return timeBetweenTicks.HasValue
                || loopSeconds.HasValue
                || unavoidable.HasValue
                || groundDetectionRange.HasValue;
        }
    }

    internal string DescribeUnrecognizedMembers()
    {
        if (!HasUnrecognizedMembers)
            return string.Empty;

        var names = new List<string>(UnrecognizedMembers.Keys);
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names.ToArray());
    }
}

/// <summary>
/// Runtime tuning for the native Prayer <c>PR07</c> (Lorquiana).
/// </summary>
/// <remarks>
/// Each field is a nullable override for one input of PR07's native multishot attack controller.
/// Omission leaves the native input untouched, while an explicit value (including zero or
/// <c>false</c>) is an active override. The attack prefab's shadowed default damage is not a
/// tuning input: PR07's effective raw beam damage is the effect's own <c>DamageAmount</c> input
/// on <see cref="PenitentMultishotEffectValues"/>. Shot count, inter-shot delay and explicit hit
/// data remain on that Values type.
/// </remarks>
public sealed class PR07PrayerRuntimeTuning
{
    /// <summary>
    /// Optional override for the native attack's <c>areaWidth</c>. Zero is a supplied override;
    /// the value must be finite and non-negative.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? areaWidth;

    /// <summary>
    /// Optional override for the native attack's <c>maxRange</c>. Zero is a supplied override;
    /// the value must be finite and non-negative.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? maxRange;

    /// <summary>
    /// Optional override for the native attack's <c>slowTimeDuration</c>, in seconds. Zero is a
    /// supplied override; the value must be finite and non-negative. When supplied this runtime
    /// input takes precedence over the Values-derived slow-time value for the same shot.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? slowTimeDuration;

    /// <summary>
    /// Optional override for the native attack's <c>canBeParried</c> flag. <c>false</c> is a
    /// supplied override.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public bool? canBeParried;

    /// <summary>
    /// Optional symmetric vertical-spread magnitude for the later shots of the existing native
    /// multishot flow. A value of <c>s</c> keeps the native random distribution over
    /// <c>[-s, s]</c>; zero removes the offset without removing any shot or changing its timing.
    /// The first shot is never offset. The value must be finite and non-negative.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? verticalSpread;

    /// <summary>
    /// Unknown fields are retained so the runtime port can reject them with a concrete
    /// diagnostic instead of silently treating a typo as an omission.
    /// </summary>
    [JsonExtensionData]
    private IDictionary<string, JToken> UnrecognizedMembers { get; set; }

    internal bool HasUnrecognizedMembers
    {
        get { return UnrecognizedMembers != null && UnrecognizedMembers.Count > 0; }
    }

    internal bool HasAnyValue
    {
        get
        {
            return areaWidth.HasValue
                || maxRange.HasValue
                || slowTimeDuration.HasValue
                || canBeParried.HasValue
                || verticalSpread.HasValue;
        }
    }

    internal string DescribeUnrecognizedMembers()
    {
        if (!HasUnrecognizedMembers)
            return string.Empty;

        var names = new List<string>(UnrecognizedMembers.Keys);
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names.ToArray());
    }
}

/// <summary>
/// Runtime tuning for the native Prayer <c>PR09</c> (Taranto to My Sister).
/// </summary>
/// <remarks>
/// Each field is a nullable override for one input of the pooled <c>BossSpawnedAreaAttack</c>
/// instance spawned by a PR09 storm. Omission leaves the native input untouched, while an
/// explicit value (including zero or <c>false</c>) is an active override. <c>damage</c> is the
/// raw generated-area damage input: when no explicit Values <c>hitData</c> is supplied it follows
/// the shared raw-input precedence and drives <c>damage × PrayerStrengthMultiplier</c> through
/// the native-equivalent hit path, and it is also the area's own native <c>DamageAmount</c>
/// field. The dead effect members (<c>beansCount</c>, <c>randMaxX</c>, <c>randMaxY</c> and the
/// effect's own <c>DamageAmount</c>) and the controller's structural <c>poolSize</c> are not
/// tuning inputs.
/// </remarks>
public sealed class PR09PrayerRuntimeTuning
{
    /// <summary>
    /// Optional override for the generated storm area's native <c>DamageAmount</c> raw damage.
    /// Zero is a supplied override; the value must be finite and non-negative.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? damage;

    /// <summary>
    /// Optional override for the generated storm area's <c>timeBetweenTicks</c> tick interval, in
    /// seconds. Zero is a supplied override; the value must be finite and non-negative.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? timeBetweenTicks;

    /// <summary>
    /// Optional override for the generated storm area's <c>loopSeconds</c> loop duration, in
    /// seconds. Zero is a supplied override; the value must be finite and non-negative.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? loopSeconds;

    /// <summary>
    /// Optional override for the generated storm area's <c>unavoidable</c> hit flag.
    /// <c>false</c> is a supplied override.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public bool? unavoidable;

    /// <summary>
    /// Unknown fields are retained so the runtime port can reject them with a concrete
    /// diagnostic instead of silently treating a typo as an omission.
    /// </summary>
    [JsonExtensionData]
    private IDictionary<string, JToken> UnrecognizedMembers { get; set; }

    internal bool HasUnrecognizedMembers
    {
        get { return UnrecognizedMembers != null && UnrecognizedMembers.Count > 0; }
    }

    internal bool HasAnyValue
    {
        get
        {
            return damage.HasValue
                || timeBetweenTicks.HasValue
                || loopSeconds.HasValue
                || unavoidable.HasValue;
        }
    }

    internal string DescribeUnrecognizedMembers()
    {
        if (!HasUnrecognizedMembers)
            return string.Empty;

        var names = new List<string>(UnrecognizedMembers.Keys);
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names.ToArray());
    }
}

/// <summary>
/// Runtime tuning for the native Prayer <c>PR08</c>.
/// </summary>
/// <remarks>
/// Each field is a nullable override for one input of the generated
/// <c>PenitentShieldSystem</c> created by PR08's native shield path. Omission leaves the native
/// input untouched, while an explicit value (including zero) is an active override.
/// <see cref="shieldStrength"/> is an ordered two-slot array for the two generated
/// <c>PenitentShield</c> children, matching their native child order.
/// </remarks>
public sealed class PR08PrayerRuntimeTuning
{
    /// <summary>
    /// Optional override for the generated shield system's <c>Radious</c> deployment radius.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? radius;

    /// <summary>
    /// Optional override for the generated shield system's orbit <c>Frequency</c>.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? frequency;

    /// <summary>
    /// Optional override for the generated shield system's <c>FollowSpeed</c>.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? followSpeed;

    /// <summary>
    /// Optional override for the generated shield system's <c>deployTime</c>.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? deployTime;

    /// <summary>
    /// Optional per-child Strength overrides in native child order: slot 0 is the first child and
    /// slot 1 is the second. A null slot or a null/absent array leaves that child's captured
    /// native Strength untouched; explicit zero is a supplied value. The JSON value must be an
    /// array of exactly two numbers or nulls.
    /// </summary>
    [JsonProperty("shieldStrength", NullValueHandling = NullValueHandling.Ignore)]
    public PR08ShieldStrengthTuning shieldStrength;

    /// <summary>
    /// Unknown fields are retained so the runtime port can reject them with a concrete
    /// diagnostic instead of silently treating a typo as an omission.
    /// </summary>
    [JsonExtensionData]
    private IDictionary<string, JToken> UnrecognizedMembers { get; set; }

    internal bool HasUnrecognizedMembers
    {
        get { return UnrecognizedMembers != null && UnrecognizedMembers.Count > 0; }
    }

    internal bool HasAnyValue
    {
        get
        {
            return radius.HasValue
                || frequency.HasValue
                || followSpeed.HasValue
                || deployTime.HasValue
                || (shieldStrength != null
                    && (shieldStrength.first.HasValue
                        || shieldStrength.second.HasValue
                        || !shieldStrength.IsShapeValid));
        }
    }

    internal string DescribeUnrecognizedMembers()
    {
        if (!HasUnrecognizedMembers)
            return string.Empty;

        var names = new List<string>(UnrecognizedMembers.Keys);
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names.ToArray());
    }
}

/// <summary>
/// Runtime tuning for the native Prayer <c>PR101</c> (Aubade of the Nameless Guardian).
/// </summary>
/// <remarks>
/// Each field is a nullable override for one input of the generated <c>GuardianPrayer</c>
/// created by PR101's native <c>PrayerGhostGuardian</c> effect. Omission leaves the native input
/// untouched, while an explicit value (including zero) is an active override. The guardian still
/// builds its own hit from its base strength and the shared Penitent
/// <c>DamageMultiplier.Final</c>; that shared multiplier is not tunable here.
/// </remarks>
public sealed class PR101PrayerRuntimeTuning
{
    /// <summary>
    /// Optional override for the generated guardian's base <c>Stats.Strength</c> input.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? baseStrength;

    /// <summary>
    /// Optional override for the generated guardian behaviour's <c>ActionCooldown</c>.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? actionCooldown;

    /// <summary>
    /// Optional override for the generated guardian behaviour's <c>AttackDistance</c>.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? attackDistance;

    /// <summary>
    /// Optional override for the generated guardian behaviour's <c>FollowDistance.x</c>.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? followDistanceMin;

    /// <summary>
    /// Optional override for the generated guardian behaviour's <c>FollowDistance.y</c>.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? followDistanceMax;

    /// <summary>
    /// Unknown fields are retained so the runtime port can reject them with a concrete
    /// diagnostic instead of silently treating a typo as an omission.
    /// </summary>
    [JsonExtensionData]
    private IDictionary<string, JToken> UnrecognizedMembers { get; set; }

    internal bool HasUnrecognizedMembers
    {
        get { return UnrecognizedMembers != null && UnrecognizedMembers.Count > 0; }
    }

    internal bool HasAnyValue
    {
        get
        {
            return baseStrength.HasValue
                || actionCooldown.HasValue
                || attackDistance.HasValue
                || followDistanceMin.HasValue
                || followDistanceMax.HasValue;
        }
    }

    internal string DescribeUnrecognizedMembers()
    {
        if (!HasUnrecognizedMembers)
            return string.Empty;

        var names = new List<string>(UnrecognizedMembers.Keys);
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names.ToArray());
    }
}

/// <summary>
/// Runtime tuning for the native Prayer <c>PR05</c> (Allied Cherub).
/// </summary>
/// <remarks>
/// Each scalar field is a nullable override for one input of the generated
/// <c>AlliedCherubSystem</c>; <see cref="cherubBaseDamage"/> is an ordered seven-slot array for the
/// seven structural native cherub slots. Omission leaves the native input untouched, while an
/// explicit value (including zero) is an active override. The seven slots are structural content;
/// there is no authored slot-count field, and the global PrayerStrengthMultiplier is not rewritten.
/// </remarks>
public sealed class PR05PrayerRuntimeTuning
{
    /// <summary>
    /// Optional override for the generated cherub system's <c>MinDistanceAttack</c>.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? minDistanceAttack;

    /// <summary>
    /// Optional override for the generated cherub system's enemy-check <c>CheckEnemyLapse</c>.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? checkEnemyLapse;

    /// <summary>
    /// Optional override for the native Prayer-strength efficiency coefficient (the hardcoded
    /// <c>0.125</c> in <c>AlliedCherubBehaviour.CalculateDamageStrength</c>). The native-equivalent
    /// projectile strength is <c>1 + efficiency * (PrayerStrengthMultiplier.Final - 1)</c>; omission
    /// keeps the native coefficient and the global PrayerStrengthMultiplier path unchanged.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? prayerStrengthEfficiency;

    /// <summary>
    /// Optional per-slot base projectile damage overrides in native slot order. The JSON value
    /// must be an array of exactly seven numbers or nulls, matching the seven structural
    /// <c>AlliedCherubSlot</c> entries; a null slot leaves that cherub's captured native damage
    /// untouched.
    /// </summary>
    [JsonProperty("cherubBaseDamage", NullValueHandling = NullValueHandling.Ignore)]
    public PR05CherubBaseDamageTuning cherubBaseDamage;

    /// <summary>
    /// Unknown fields are retained so the runtime port can reject them with a concrete
    /// diagnostic instead of silently treating a typo as an omission.
    /// </summary>
    [JsonExtensionData]
    private IDictionary<string, JToken> UnrecognizedMembers { get; set; }

    internal bool HasUnrecognizedMembers
    {
        get { return UnrecognizedMembers != null && UnrecognizedMembers.Count > 0; }
    }

    internal bool HasAnyValue
    {
        get
        {
            return minDistanceAttack.HasValue
                || checkEnemyLapse.HasValue
                || prayerStrengthEfficiency.HasValue
                || (cherubBaseDamage != null && cherubBaseDamage.HasAnyValue);
        }
    }

    internal string DescribeUnrecognizedMembers()
    {
        if (!HasUnrecognizedMembers)
            return string.Empty;

        var names = new List<string>(UnrecognizedMembers.Keys);
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names.ToArray());
    }
}

/// <summary>
/// Ordered Strength overrides for the two generated PR08 shield children. <see cref="first"/>
/// belongs to native child index 0 and <see cref="second"/> to index 1. Values are deliberately
/// separate slots, never one shared scalar or an order-independent collection.
/// </summary>
[JsonConverter(typeof(PR08ShieldStrengthTuningConverter))]
public sealed class PR08ShieldStrengthTuning
{
    /// <summary>
    /// Optional Strength override for the first generated shield child (native index 0).
    /// </summary>
    public float? first;

    /// <summary>
    /// Optional Strength override for the second generated shield child (native index 1).
    /// </summary>
    public float? second;

    internal string InvalidShapeReason { get; set; }

    internal bool IsShapeValid
    {
        get { return string.IsNullOrEmpty(InvalidShapeReason); }
    }
}

/// <summary>
/// JSON contract for <see cref="PR08ShieldStrengthTuning"/>. Deserialization retains a concrete
/// shape diagnostic on the typed wrapper so the runtime port can reject it during Acquire
/// instead of silently dropping malformed input during item deserialization.
/// </summary>
public sealed class PR08ShieldStrengthTuningConverter : JsonConverter
{
    private const string Shape =
        "must be a JSON array of exactly two slots `[first,second]` in native shield-child order; " +
        "each slot must be a number or null";

    /// <inheritdoc/>
    public override bool CanConvert(Type objectType)
    {
        return objectType == typeof(PR08ShieldStrengthTuning);
    }

    /// <inheritdoc/>
    public override object ReadJson(
        JsonReader reader,
        Type objectType,
        object existingValue,
        JsonSerializer serializer)
    {
        JToken token = JToken.Load(reader);
        var value = new PR08ShieldStrengthTuning();
        if (token.Type == JTokenType.Null)
            return null;

        JArray array = token as JArray;
        if (array == null || array.Count != 2)
        {
            value.InvalidShapeReason = Shape;
            return value;
        }

        if (!TryReadSlot(array[0], out float? first))
        {
            value.InvalidShapeReason = Shape;
            return value;
        }
        if (!TryReadSlot(array[1], out float? second))
        {
            value.InvalidShapeReason = Shape;
            return value;
        }

        value.first = first;
        value.second = second;
        return value;
    }

    /// <inheritdoc/>
    public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
    {
        var tuning = (PR08ShieldStrengthTuning)value;
        if (!tuning.IsShapeValid)
            throw new JsonSerializationException(
                "PR08 `shieldStrength` " + Shape + ".");

        writer.WriteStartArray();
        WriteSlot(writer, tuning.first);
        WriteSlot(writer, tuning.second);
        writer.WriteEndArray();
    }

    private static bool TryReadSlot(JToken token, out float? value)
    {
        if (token.Type == JTokenType.Null)
        {
            value = null;
            return true;
        }
        if (token.Type == JTokenType.Integer || token.Type == JTokenType.Float)
        {
            value = token.Value<float>();
            return true;
        }

        value = null;
        return false;
    }

    private static void WriteSlot(JsonWriter writer, float? value)
    {
        if (value.HasValue)
            writer.WriteValue(value.Value);
        else
            writer.WriteNull();
    }
}

/// <summary>
/// Runtime tuning for the native Prayer <c>PR15</c>, owned only by its active native
/// <c>ToxicCloudEffect</c> patch. Native cloud spawning, placement, damage scaling and periodic
/// toxic hits keep their original rules; these fields replace only the inputs those rules read.
/// </summary>
/// <remarks>
/// A null field omits that input and keeps the live native value. An explicit value, including
/// zero, is an active override. <c>effectDamage</c>, <c>instantiationInterval</c> and
/// <c>cloudTickLapse</c> require finite, non-negative values. Offset components require finite
/// values and may be negative. Only clouds generated by the active PR15 effect that owns this
/// publication are tuned; unrelated world clouds, toxic hits and damage-over-time formulas are
/// outside this section.
/// </remarks>
public sealed class PR15PrayerRuntimeTuning
{
    /// <summary>
    /// Optional override for the effect's raw <c>DamageAmount</c> before the native
    /// <c>PrayerStrengthMultiplier.Final</c> multiplication.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? effectDamage;

    /// <summary>
    /// Optional override for the native <c>InstantiateLapse</c> interval that schedules a
    /// generated toxic cloud.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? instantiationInterval;

    /// <summary>
    /// Optional override for the generated cloud's native <c>EffectLapse</c>, the interval
    /// between that cloud's existing periodic toxic-hit checks.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? cloudTickLapse;

    /// <summary>
    /// Optional replacement for the native spawn offset added to the Penitent's position.
    /// Individual components may be omitted and may be negative.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public PR15SpawnOffset spawnOffset;

    /// <summary>
    /// Unknown fields are retained so the runtime port can reject them with a concrete
    /// diagnostic instead of silently treating a typo as an omission.
    /// </summary>
    [JsonExtensionData]
    private IDictionary<string, JToken> UnrecognizedMembers { get; set; }

    internal bool HasUnrecognizedMembers
    {
        get { return UnrecognizedMembers != null && UnrecognizedMembers.Count > 0; }
    }

    internal bool HasAnyValue
    {
        get
        {
            return effectDamage.HasValue
                || instantiationInterval.HasValue
                || cloudTickLapse.HasValue
                || (spawnOffset != null && spawnOffset.HasAnyValue);
        }
    }

    internal string DescribeUnrecognizedMembers()
    {
        if (!HasUnrecognizedMembers)
            return string.Empty;

        var names = new List<string>(UnrecognizedMembers.Keys);
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names.ToArray());
    }
}

/// <summary>
/// Optional two-axis replacement for PR15's native <c>OffsetInstantiationPosition</c>. Each
/// component is independently nullable; an omitted component keeps the native axis.
/// </summary>
public sealed class PR15SpawnOffset
{
    /// <summary>
    /// Optional finite horizontal offset. Negative values are valid.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? x;

    /// <summary>
    /// Optional finite vertical offset. Negative values are valid.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? y;

    /// <summary>
    /// Unknown offset fields are retained for a concrete rejection diagnostic.
    /// </summary>
    [JsonExtensionData]
    private IDictionary<string, JToken> UnrecognizedMembers { get; set; }

    internal bool HasUnrecognizedMembers
    {
        get { return UnrecognizedMembers != null && UnrecognizedMembers.Count > 0; }
    }

    internal bool HasAnyValue
    {
        get { return x.HasValue || y.HasValue; }
    }

    internal string DescribeUnrecognizedMembers()
    {
        if (!HasUnrecognizedMembers)
            return string.Empty;

        var names = new List<string>(UnrecognizedMembers.Keys);
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names.ToArray());
    }
}
/// <summary>
/// Runtime tuning for projectiles generated by the native Prayer <c>PR14</c>.
/// </summary>
/// <remarks>
/// A null field omits that input and keeps the live native value. An explicit value, including
/// zero or <c>false</c>, is an active override. <c>projectileSpeed</c> and <c>timeToLive</c>
/// require finite, non-negative values; <c>numberOfHits</c> requires a non-negative integer.
/// Acceleration components require finite values and may be negative. These inputs reach only
/// projectiles reused and initialized inside PR14's own spawn scope. The attack's pool size and
/// the projectile prefab's shadowed default damage are structural or non-target values and are
/// not authored here.
/// </remarks>
public sealed class PR14PrayerRuntimeTuning
{
    /// <summary>
    /// Optional override for <c>BossStraightProjectileAttack.projectileSpeed</c>, the speed passed
    /// to each generated projectile's native initialization.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? projectileSpeed;

    /// <summary>
    /// Optional override for <c>ProjectileWeapon.multiHit</c>, whether the projectile keeps
    /// attacking after its first hit until its hit count is exhausted.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public bool? multiHit;

    /// <summary>
    /// Optional override for <c>ProjectileWeapon.numberOfHits</c>, the hit budget assigned to
    /// each generated projectile when it is reused.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public int? numberOfHits;

    /// <summary>
    /// Optional override for <c>Projectile.timeToLive</c>, the lifetime in seconds assigned to
    /// each generated projectile.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? timeToLive;

    /// <summary>
    /// Optional override for <c>ProjectileWeapon.unavoidable</c>, the unavoidability flag of the
    /// generated projectile's hit.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public bool? unavoidable;

    /// <summary>
    /// Optional replacement for <c>CrawlerProjectile.acceleration</c>, the two-axis per-second
    /// acceleration applied by the native crawler movement. Individual components may be omitted
    /// and may be negative.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public PR14ProjectileAcceleration acceleration;

    /// <summary>
    /// Unknown fields are retained so the runtime port can reject them with a concrete
    /// diagnostic instead of silently treating a typo as an omission.
    /// </summary>
    [JsonExtensionData]
    private IDictionary<string, JToken> UnrecognizedMembers { get; set; }

    internal bool HasUnrecognizedMembers
    {
        get { return UnrecognizedMembers != null && UnrecognizedMembers.Count > 0; }
    }

    internal bool HasAnyValue
    {
        get
        {
            return projectileSpeed.HasValue
                || multiHit.HasValue
                || numberOfHits.HasValue
                || timeToLive.HasValue
                || unavoidable.HasValue
                || (acceleration != null && acceleration.HasAnyValue);
        }
    }

    internal string DescribeUnrecognizedMembers()
    {
        if (!HasUnrecognizedMembers)
            return string.Empty;

        var names = new List<string>(UnrecognizedMembers.Keys);
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names.ToArray());
    }
}

/// <summary>
/// Optional two-axis replacement for PR14's native <c>CrawlerProjectile.acceleration</c>. Each
/// component is independently nullable; an omitted axis keeps the live native value.
/// </summary>
public sealed class PR14ProjectileAcceleration
{
    /// <summary>
    /// Optional finite horizontal acceleration. Negative values are valid.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? x;

    /// <summary>
    /// Optional finite vertical acceleration. Negative values are valid.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? y;

    /// <summary>
    /// Unknown acceleration fields are retained for a concrete rejection diagnostic.
    /// </summary>
    [JsonExtensionData]
    private IDictionary<string, JToken> UnrecognizedMembers { get; set; }

    internal bool HasUnrecognizedMembers
    {
        get { return UnrecognizedMembers != null && UnrecognizedMembers.Count > 0; }
    }

    internal bool HasAnyValue
    {
        get { return x.HasValue || y.HasValue; }
    }

    internal string DescribeUnrecognizedMembers()
    {
        if (!HasUnrecognizedMembers)
            return string.Empty;

        var names = new List<string>(UnrecognizedMembers.Keys);
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names.ToArray());
    }
}

/// <summary>
/// Ordered base projectile damage overrides for the seven generated PR05 cherub slots. Slots 0..6
/// follow the structural native <c>AlliedCherubSlot</c> order. Values are deliberately separate
/// slots, never one shared scalar or an order-independent collection; the slot count is structural
/// and is not an authored field.
/// </summary>
[JsonConverter(typeof(PR05CherubBaseDamageTuningConverter))]
public sealed class PR05CherubBaseDamageTuning
{
    internal readonly float?[] Slots =
        new float?[PrayerRuntimeGates.PR05CherubSlotCount];

    internal string InvalidShapeReason { get; set; }

    internal bool IsShapeValid
    {
        get { return string.IsNullOrEmpty(InvalidShapeReason); }
    }

    internal bool HasAnyValue
    {
        get
        {
            if (!IsShapeValid)
                return true;

            for (int i = 0; i < Slots.Length; i++)
            {
                if (Slots[i].HasValue)
                    return true;
            }
            return false;
        }
    }
}

/// <summary>
/// JSON contract for <see cref="PR05CherubBaseDamageTuning"/>. Deserialization retains a concrete
/// shape diagnostic on the typed wrapper so the runtime port can reject it during Acquire instead
/// of silently dropping malformed input during item deserialization.
/// </summary>
public sealed class PR05CherubBaseDamageTuningConverter : JsonConverter
{
    private const string Shape =
        "must be a JSON array of exactly seven slots `[d0,d1,d2,d3,d4,d5,d6]` in native " +
        "cherub-slot order; each slot must be a number or null";

    /// <inheritdoc/>
    public override bool CanConvert(Type objectType)
    {
        return objectType == typeof(PR05CherubBaseDamageTuning);
    }

    /// <inheritdoc/>
    public override object ReadJson(
        JsonReader reader,
        Type objectType,
        object existingValue,
        JsonSerializer serializer)
    {
        JToken token = JToken.Load(reader);
        var value = new PR05CherubBaseDamageTuning();
        if (token.Type == JTokenType.Null)
            return null;

        JArray array = token as JArray;
        if (array == null || array.Count != PrayerRuntimeGates.PR05CherubSlotCount)
        {
            value.InvalidShapeReason = Shape;
            return value;
        }

        for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
        {
            if (!TryReadSlot(array[i], out float? slot))
            {
                value.InvalidShapeReason = Shape;
                return value;
            }

            value.Slots[i] = slot;
        }

        return value;
    }

    /// <inheritdoc/>
    public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
    {
        var tuning = (PR05CherubBaseDamageTuning)value;
        if (!tuning.IsShapeValid)
            throw new JsonSerializationException("PR05 `cherubBaseDamage` " + Shape + ".");

        writer.WriteStartArray();
        for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
            WriteSlot(writer, tuning.Slots[i]);
        writer.WriteEndArray();
    }

    private static bool TryReadSlot(JToken token, out float? value)
    {
        if (token.Type == JTokenType.Null)
        {
            value = null;
            return true;
        }
        if (token.Type == JTokenType.Integer || token.Type == JTokenType.Float)
        {
            value = token.Value<float>();
            return true;
        }

        value = null;
        return false;
    }

    private static void WriteSlot(JsonWriter writer, float? value)
    {
        if (value.HasValue)
            writer.WriteValue(value.Value);
        else
            writer.WriteNull();
    }
}

/// <summary>
/// Runtime tuning for the native Prayer <c>PR203</c> trap loop.
/// </summary>
/// <remarks>
/// Each field is a nullable override for one serialized input of the Prayer's
/// <c>PR203ElmFireLoopEffect</c> component. Omission leaves the native input untouched, while an
/// explicit value (including zero) is an active override. The effect's fixed trap count is a
/// readonly structural invariant and is not an authorable input. Phase waits are per-trap waits:
/// the native coroutine keeps multiplying them by the fixed trap count.
/// </remarks>
public sealed class PR203PrayerRuntimeTuning
{
    /// <summary>
    /// Optional override for <c>PR203ElmFireLoopEffect.NumPulses</c>, the base number of lightning
    /// pulses before the native duration-driven addition.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public int? numPulses;

    /// <summary>
    /// Optional override for <c>PR203ElmFireLoopEffect.WaitTimeToShowEachTrap</c>, the serialized
    /// per-trap wait used during the show phase.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? waitTimeToShowEachTrap;

    /// <summary>
    /// Optional override for <c>PR203ElmFireLoopEffect.LightningChargeLapse</c>, the serialized
    /// per-trap charge lapse passed to the show phase and awaited for each pulse.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? lightningChargeLapse;

    /// <summary>
    /// Optional override for <c>PR203ElmFireLoopEffect.WaitTimeBetweenPulses</c>, the wait between
    /// consecutive pulses. The native coroutine never awaits it after the last pulse.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? waitTimeBetweenPulses;

    /// <summary>
    /// Optional override for <c>PR203ElmFireLoopEffect.WaitTimeToHideEachTrap</c>, the serialized
    /// per-trap wait used during the hide phase.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? waitTimeToHideEachTrap;

    /// <summary>
    /// Optional override for <c>PR203ElmFireLoopEffect.BaseLightningDamage</c>. This is the raw
    /// base damage; native <c>OnApplyEffect</c> multiplies it by
    /// <c>PrayerStrengthMultiplier.Final</c> and writes the result to every trap.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public int? baseLightningDamage;

    /// <summary>
    /// Optional override for the native <c>effectTimeToPulsesRatio</c> (<c>0.6</c>) coefficient.
    /// The native coroutine adds <c>(int)(coefficient * PrayerDurationAddition.Final)</c> pulses
    /// only while <c>PrayerDurationAddition.Final &gt; 0</c>; the global duration attribute is
    /// never read or written by the framework.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? effectTimeToPulsesRatio;

    /// <summary>
    /// Unknown fields are retained so the runtime port can reject them with a concrete
    /// diagnostic instead of silently treating a typo as an omission.
    /// </summary>
    [JsonExtensionData]
    private IDictionary<string, JToken> UnrecognizedMembers { get; set; }

    internal bool HasUnrecognizedMembers
    {
        get { return UnrecognizedMembers != null && UnrecognizedMembers.Count > 0; }
    }

    internal bool HasAnyValue
    {
        get
        {
            return numPulses.HasValue
                || waitTimeToShowEachTrap.HasValue
                || lightningChargeLapse.HasValue
                || waitTimeBetweenPulses.HasValue
                || waitTimeToHideEachTrap.HasValue
                || baseLightningDamage.HasValue
                || effectTimeToPulsesRatio.HasValue;
        }
    }

    internal string DescribeUnrecognizedMembers()
    {
        if (!HasUnrecognizedMembers)
            return string.Empty;

        var names = new List<string>(UnrecognizedMembers.Keys);
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names.ToArray());
    }
}
