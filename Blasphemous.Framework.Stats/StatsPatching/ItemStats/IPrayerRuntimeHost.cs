using Blasphemous.Framework.Stats.Patches;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats;

/// <summary>
/// The narrow game port driven only by <see cref="PrayerRuntimeStatePort"/>.
/// </summary>
/// <remarks>
/// Handles are opaque. The production adapter alone resolves live Prayer items, Penitent
/// controllers and game fields, while tests supply plain data, so the port never references a
/// Unity type. Later Prayer runtime tickets extend the typed state operations here instead of
/// adding a generic reflection or object-path API.
/// </remarks>
internal interface IPrayerRuntimeHost
{
    /// <summary>
    /// The native Prayer id of a live item target (for example <c>PR04</c>), or <c>null</c>
    /// when the target is not a native Prayer.
    /// </summary>
    string GetNativePrayerId(object target);

    /// <summary>
    /// Whether the live Prayer item target is the same reachable object.
    /// </summary>
    bool IsTargetAlive(object target);

    /// <summary>
    /// Resolves the live Penitent attack controller owning the equipped-sword Life-drain field,
    /// or <c>null</c> when the controller is unreachable.
    /// </summary>
    object ResolveEquippedSwordController();

    /// <summary>
    /// Whether a captured controller handle is still the current, live controller.
    /// </summary>
    bool IsControllerAlive(object controller);

    /// <summary>
    /// Reads <c>PenitentAttack.LifeDrainedByPrayerUse</c> from the captured controller.
    /// </summary>
    float ReadEquippedSwordLifeDrain(object controller);

    /// <summary>
    /// Writes <c>PenitentAttack.LifeDrainedByPrayerUse</c> on the captured controller.
    /// </summary>
    void WriteEquippedSwordLifeDrain(object controller, float value);

    /// <summary>
    /// Resolves the live <c>BossInstantProjectileAttack</c> controller owned by PR07's Prayer slot,
    /// or <c>null</c> when it is unreachable.
    /// </summary>
    object ResolvePR07MultishotController();

    /// <summary>
    /// Whether a captured PR07 multishot controller handle is still the current, live controller.
    /// </summary>
    bool IsPR07MultishotControllerAlive(object controller);

    /// <summary>
    /// Reads the original PR07 controller inputs and the current attack hit before any transient
    /// projection writes them.
    /// </summary>
    PR07MultishotControllerState ReadPR07MultishotController(object controller);

    /// <summary>
    /// Writes the effective PR07 inputs for one scoped native shot. Settled values are projected
    /// into the controller; omitted values leave the native field unchanged.
    /// </summary>
    void WritePR07MultishotOverride(object controller, PR07MultishotOverride overrides);

    /// <summary>
    /// Restores the captured PR07 controller inputs after the native shot, including the private
    /// damage strength and hit reference.
    /// </summary>
    void RestorePR07MultishotController(object controller, PR07MultishotControllerState original);

    /// <summary>
    /// Resolves the live <c>BossAreaSummonAttack</c> controller owned by PR09's Prayer slot, or
    /// <c>null</c> when it is unreachable.
    /// </summary>
    object ResolvePR09StormController();

    /// <summary>
    /// Whether a captured PR09 storm controller handle is still the current, live controller.
    /// </summary>
    bool IsPR09StormControllerAlive(object controller);

    /// <summary>
    /// Reads the PR09 controller's structural pool size. Pool sizing is created in the native
    /// <c>OnStart</c> and is read only to diagnose whether the derived size is runtime-effective.
    /// </summary>
    int ReadPR09StormPoolSize(object controller);

    /// <summary>
    /// Reads the original PR09 storm inputs before any transient projection writes them.
    /// </summary>
    PR09StormControllerState ReadPR09StormController(object controller);

    /// <summary>
    /// Writes the effective PR09 storm inputs for one scoped native storm frame. Omitted values
    /// leave the native field unchanged.
    /// </summary>
    void WritePR09StormOverride(object controller, PR09StormOverride overrides);

    /// <summary>
    /// Restores the captured PR09 storm inputs after the native storm frame.
    /// </summary>
    void RestorePR09StormController(object controller, PR09StormControllerState original);

    /// <summary>
    /// Whether a captured PR08 generated shield-system handle still reaches the same live
    /// <c>PenitentShieldSystem</c> instance created by PR08's native spawn path.
    /// </summary>
    bool IsPR08ShieldSystemAlive(object generatedOwner);

    /// <summary>
    /// Reads the original PR08 generated shield-system inputs before the binding's first write.
    /// </summary>
    PR08ShieldSystemState ReadPR08ShieldSystemState(object generatedOwner);

    /// <summary>
    /// Writes only the supplied PR08 generated shield-system inputs. Fields outside
    /// <paramref name="fields"/> keep their native values.
    /// </summary>
    void WritePR08ShieldSystemState(
        object generatedOwner,
        PR08ShieldSystemState state,
        PR08ShieldSystemFields fields);

    /// <summary>
    /// Restores the captured original PR08 generated shield-system inputs on a live owner.
    /// </summary>
    void RestorePR08ShieldSystemState(
        object generatedOwner,
        PR08ShieldSystemState original,
        PR08ShieldSystemFields fields);

    /// <summary>
    /// Whether a captured PR101 generated guardian handle still reaches the same live
    /// <c>GuardianPrayer</c> instance created by PR101's native <c>PrayerGhostGuardian</c> path.
    /// </summary>
    bool IsPR101GuardianAlive(object generatedOwner);

    /// <summary>
    /// Whether a live PR101 generated guardian is owned by the published native PR101 Prayer
    /// target. The guardian must be the current <c>GhostGuardianInstantiation</c> of a
    /// <c>PrayerGhostGuardian</c> effect attached to that target; every other guardian is
    /// ignored and never written.
    /// </summary>
    bool IsPR101GuardianOwnedBy(object generatedOwner, object publishedTarget);

    /// <summary>
    /// Reads the original PR101 generated guardian inputs before the binding's first write.
    /// </summary>
    PR101GuardianState ReadPR101GuardianState(object generatedOwner);

    /// <summary>
    /// Writes only the supplied PR101 generated guardian inputs. Fields outside
    /// <paramref name="fields"/> keep their native values.
    /// </summary>
    void WritePR101GuardianState(
        object generatedOwner,
        PR101GuardianState state,
        PR101GuardianFields fields);

    /// <summary>
    /// Restores the captured original PR101 generated guardian inputs on a live owner.
    /// </summary>
    void RestorePR101GuardianState(
        object generatedOwner,
        PR101GuardianState original,
        PR101GuardianFields fields);

    /// <summary>
    /// Whether an effect handle belongs to a tracked external C# host. Tracked hosts are never
    /// captured, cleared, or restored by Prayer residue reconciliation.
    /// </summary>
    bool IsTrackedPrayerEffect(object effect);

    /// <summary>
    /// The native Prayer id that owns an effect component, or <c>null</c> when no owner can be
    /// named (for example because the component is not attached to a live Prayer).
    /// </summary>
    string GetEffectOwnerPrayerId(object effect);

    /// <summary>
    /// Captures the exact runtime contribution an effect still owns. Returns <c>true</c> with an
    /// empty <see cref="PrayerEffectContribution.Parts"/> when no contribution remains (native
    /// cleanup already ran or the effect never wrote one). Returns <c>false</c> with a concrete
    /// diagnostic when the contribution cannot be established safely; the host must not write
    /// anything in that case.
    /// </summary>
    bool TryCapturePrayerEffectContribution(
        object effect,
        out PrayerEffectContribution contribution,
        out string diagnostic);

    /// <summary>
    /// Restores one recorded contribution part. A part whose target value is already present is a
    /// successful no-op. Returns <c>false</c> with a concrete diagnostic when the part cannot be
    /// restored safely, without guessing or touching another owner.
    /// </summary>
    bool TryRestorePrayerEffectContributionPart(
        object effect,
        PrayerEffectContribution contribution,
        PrayerEffectRestorationPart part,
        out string diagnostic);

    /// <summary>
    /// Reports a rejected tuning value, lost runtime owner, or runtime-pending restoration.
    /// </summary>
    void ReportDiagnostic(string message);
}

/// <summary>
/// Original state of the PR07 multishot attack controller captured before its first transient
/// projection. <see cref="Hit"/> is an opaque handle owned by the production host.
/// </summary>
internal sealed class PR07MultishotControllerState
{
    internal float SlowTimeDuration;
    internal string ShotSound;
    internal float DamageStrength;
    internal object Hit;
}

/// <summary>
/// Effective PR07 multishot inputs projected into the owning Prayer's scoped native shot. A
/// <c>null</c> slow-time duration or shot sound omits that override and leaves the native field
/// untouched. <see cref="HitData"/> is the existing Prayer hit data rebuilt into the legacy
/// modded hit; it is not a new authored field.
/// </summary>
internal sealed class PR07MultishotOverride
{
    internal float? SlowTimeDuration;
    internal string ShotSound;
    internal HitPatchData HitData;
}

/// <summary>
/// Original state of the PR09 storm attack controller captured before its first transient
/// projection.
/// </summary>
internal sealed class PR09StormControllerState
{
    internal float Seconds;
    internal float Offset;
    internal int TotalAreas;
    internal float DistanceBetweenAreas;
}

/// <summary>
/// Effective PR09 storm inputs projected into the owning Prayer's scoped native storm frame. A
/// <c>null</c> value omits that override and leaves the native field untouched; an explicit zero
/// is a supplied value. <see cref="DerivedPoolSize"/> is the existing derived pool formula and is
/// never written at runtime.
/// </summary>
internal sealed class PR09StormOverride
{
    internal float? Seconds;
    internal float? Offset;
    internal int? TotalAreas;
    internal float? DistanceBetweenAreas;
    internal HitPatchData HitData;
    internal int DerivedPoolSize;
}

/// <summary>
/// The four numeric inputs carried by one generated PR08 <c>PenitentShieldSystem</c> instance.
/// Instances are identified by reference, never by pooled prefab identity.
/// </summary>
internal sealed class PR08ShieldSystemState
{
    internal float Radius;
    internal float Frequency;
    internal float FollowSpeed;
    internal float DeployTime;

    internal PR08ShieldSystemState Copy()
    {
        return new PR08ShieldSystemState
        {
            Radius = Radius,
            Frequency = Frequency,
            FollowSpeed = FollowSpeed,
            DeployTime = DeployTime,
        };
    }
}

/// <summary>
/// Effective PR08 runtime tuning of generated shield-system inputs. A <c>null</c> field omits
/// that override and leaves the native input untouched; an explicit zero is a supplied value.
/// Per-shield Strength values are not part of this slice.
/// </summary>
internal sealed class PR08ShieldSystemOverride
{
    internal float? Radius;
    internal float? Frequency;
    internal float? FollowSpeed;
    internal float? DeployTime;

    internal bool HasAnyValue
    {
        get
        {
            return Radius.HasValue
                || Frequency.HasValue
                || FollowSpeed.HasValue
                || DeployTime.HasValue;
        }
    }

    internal bool SameAs(PR08ShieldSystemOverride other)
    {
        if (other == null)
            return false;

        return Radius == other.Radius
            && Frequency == other.Frequency
            && FollowSpeed == other.FollowSpeed
            && DeployTime == other.DeployTime;
    }
}

/// <summary>
/// Bit mask of generated PR08 shield-system inputs written or restored by one binding step.
/// </summary>
[System.Flags]
internal enum PR08ShieldSystemFields
{
    None = 0,
    Radius = 1,
    Frequency = 2,
    FollowSpeed = 4,
    DeployTime = 8,
    All = Radius | Frequency | FollowSpeed | DeployTime,
}

/// <summary>
/// The five numeric inputs carried by one generated PR101 <c>GuardianPrayer</c> instance.
/// Instances are identified by reference, never by prefab or item identity.
/// </summary>
internal sealed class PR101GuardianState
{
    internal float BaseStrength;
    internal float ActionCooldown;
    internal float AttackDistance;
    internal float FollowDistanceMin;
    internal float FollowDistanceMax;

    /// <summary>
    /// Port bookkeeping on the captured original state: whether a composed follow-distance
    /// interval lost the native positive width and was already diagnosed for this instance.
    /// Not a guardian input and never copied into a write composition.
    /// </summary>
    internal bool FollowRangeInvalidDiagnosed;

    internal PR101GuardianState Copy()
    {
        return new PR101GuardianState
        {
            BaseStrength = BaseStrength,
            ActionCooldown = ActionCooldown,
            AttackDistance = AttackDistance,
            FollowDistanceMin = FollowDistanceMin,
            FollowDistanceMax = FollowDistanceMax,
        };
    }
}

/// <summary>
/// Effective PR101 runtime tuning of generated guardian inputs. A <c>null</c> field omits that
/// override and leaves the native input untouched; an explicit zero is a supplied value. The
/// shared Penitent <c>DamageMultiplier</c> is not part of this override.
/// </summary>
internal sealed class PR101GuardianOverride
{
    internal float? BaseStrength;
    internal float? ActionCooldown;
    internal float? AttackDistance;
    internal float? FollowDistanceMin;
    internal float? FollowDistanceMax;

    internal bool HasAnyValue
    {
        get
        {
            return BaseStrength.HasValue
                || ActionCooldown.HasValue
                || AttackDistance.HasValue
                || FollowDistanceMin.HasValue
                || FollowDistanceMax.HasValue;
        }
    }

    internal bool SameAs(PR101GuardianOverride other)
    {
        if (other == null)
            return false;

        return BaseStrength == other.BaseStrength
            && ActionCooldown == other.ActionCooldown
            && AttackDistance == other.AttackDistance
            && FollowDistanceMin == other.FollowDistanceMin
            && FollowDistanceMax == other.FollowDistanceMax;
    }
}

/// <summary>
/// Bit mask of generated PR101 guardian inputs written or restored by one binding step.
/// </summary>
[System.Flags]
internal enum PR101GuardianFields
{
    None = 0,
    BaseStrength = 1,
    ActionCooldown = 2,
    AttackDistance = 4,
    FollowDistanceMin = 8,
    FollowDistanceMax = 16,
    FollowDistance = FollowDistanceMin | FollowDistanceMax,
    All = BaseStrength | ActionCooldown | AttackDistance | FollowDistance,
}
