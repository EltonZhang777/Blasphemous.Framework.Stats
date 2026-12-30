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
    /// Whether a captured PR09 generated storm-area handle still reaches the same live
    /// <c>BossSpawnedAreaAttack</c> instance spawned by a PR09 storm.
    /// </summary>
    bool IsPR09GeneratedAreaAlive(object generatedOwner);

    /// <summary>
    /// Reads the original PR09 generated storm-area inputs before the binding's first write.
    /// </summary>
    PR09GeneratedAreaState ReadPR09GeneratedAreaState(object generatedOwner);

    /// <summary>
    /// Writes only the supplied PR09 generated storm-area inputs. Fields outside
    /// <paramref name="fields"/> keep their native values.
    /// </summary>
    void WritePR09GeneratedAreaState(
        object generatedOwner,
        PR09GeneratedAreaState state,
        PR09GeneratedAreaFields fields);

    /// <summary>
    /// Restores the captured original PR09 generated storm-area inputs on a live owner.
    /// </summary>
    void RestorePR09GeneratedAreaState(
        object generatedOwner,
        PR09GeneratedAreaState original,
        PR09GeneratedAreaFields fields);

    /// <summary>
    /// Whether a captured PR08 generated shield-system handle still reaches the same live
    /// <c>PenitentShieldSystem</c> instance created by PR08's native spawn path.
    /// </summary>
    bool IsPR08ShieldSystemAlive(object generatedOwner);

    /// <summary>
    /// Whether the captured generated shield-child handle still occupies its captured native
    /// child slot in the same live shield system. A destroyed, replaced, or moved child is not
    /// alive; this query never creates or rebinds a child.
    /// </summary>
    bool IsPR08ShieldChildAlive(object generatedOwner, int childIndex, object capturedChild);

    /// <summary>
    /// Resolves which of the two native shield-child slots currently contains exactly
    /// <paramref name="shieldChild"/>. Returns <c>false</c> when the child is not a unique first
    /// or second child of the live generated system; callers must not guess an index.
    /// </summary>
    bool TryResolvePR08ShieldChildIndex(
        object generatedOwner,
        object shieldChild,
        out int childIndex);

    /// <summary>
    /// Reads the original PR08 generated shield-system inputs and both native-order shield-child
    /// handles and Strength values before the binding's first write. A missing child has a null
    /// captured handle and zero Strength; it is diagnosed only when Strength management needs it.
    /// </summary>
    PR08ShieldSystemState ReadPR08ShieldSystemState(object generatedOwner);

    /// <summary>
    /// Writes only the supplied PR08 generated shield-system inputs or per-child Strength values.
    /// Fields outside <paramref name="fields"/> keep their native values. A child Strength bit
    /// writes only to the captured live child at that slot, never to a replacement or destroyed
    /// handle; the host must reject a stale child write rather than recreate it.
    /// </summary>
    void WritePR08ShieldSystemState(
        object generatedOwner,
        PR08ShieldSystemState state,
        PR08ShieldSystemFields fields);

    /// <summary>
    /// Restores the captured original PR08 generated shield-system inputs and per-child Strength
    /// values on still-live owners. Each child is restored through its own captured identity and
    /// slot; a missing child is never resurrected.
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
    /// Whether a captured PR05 generated cherub-system handle still reaches the same live
    /// <c>AlliedCherubSystem</c> instance created by PR05's native cherub path.
    /// </summary>
    bool IsPR05CherubSystemAlive(object generatedOwner);

    /// <summary>
    /// Whether the captured cherub-child handle still occupies its captured native slot in the
    /// same live cherub system. A destroyed, replaced, or unreachable child is not alive; this
    /// query never creates or rebinds a child.
    /// </summary>
    bool IsPR05CherubChildAlive(object generatedOwner, int childIndex, object capturedChild);

    /// <summary>
    /// Resolves which of the seven native cherub slots currently contains exactly
    /// <paramref name="cherubChild"/>. Returns <c>false</c> when the child is not a unique child
    /// of the live generated system; callers must not guess an index.
    /// </summary>
    bool TryResolvePR05CherubChildIndex(
        object generatedOwner,
        object cherubChild,
        out int childIndex);

    /// <summary>
    /// Resolves the live generated cherub system that owns an attacking cherub behaviour, or
    /// <c>false</c> when the behaviour is not a reachable PR05 cherub. Used by the native
    /// damage-strength formula gate; it never creates or rebinds an owner.
    /// </summary>
    bool TryResolvePR05CherubSystem(object cherubChild, out object generatedOwner);

    /// <summary>
    /// Reads the original PR05 generated cherub-system inputs and the currently spawned
    /// native-order cherub-child handles and base projectile damages before the binding's first
    /// write. Not-yet-spawned slots have a null captured handle and zero damage; they are captured
    /// lazily and diagnosed only after they were captured and then lost.
    /// </summary>
    PR05CherubSystemState ReadPR05CherubSystemState(object generatedOwner);

    /// <summary>
    /// Writes only the supplied PR05 shared system inputs or per-slot cherub base damages. Fields
    /// outside <paramref name="fields"/> keep their native values. A child damage bit writes only
    /// to the captured live child at that slot, never to a replacement or destroyed handle; the
    /// host must reject a stale child write rather than recreate it.
    /// </summary>
    void WritePR05CherubSystemState(
        object generatedOwner,
        PR05CherubSystemState state,
        PR05CherubSystemFields fields);

    /// <summary>
    /// Restores the captured original PR05 cherub-system inputs and per-slot base damages on
    /// still-live owners. Each child is restored through its own captured identity and slot; a
    /// missing child is never resurrected.
    /// </summary>
    void RestorePR05CherubSystemState(
        object generatedOwner,
        PR05CherubSystemState original,
        PR05CherubSystemFields fields);

    /// <summary>
    /// Reads the native placement offsets from a live PR201 Prayer target.
    /// </summary>
    PR201PlacementState ReadPR201PlacementState(object prayerTarget);

    /// <summary>
    /// Writes only the supplied native PR201 placement offsets on a live Prayer target.
    /// </summary>
    void WritePR201PlacementState(
        object prayerTarget,
        PR201PlacementState state,
        PR201PlacementFields fields);

    /// <summary>
    /// Restores captured native placement offsets on a live PR201 Prayer target.
    /// </summary>
    void RestorePR201PlacementState(
        object prayerTarget,
        PR201PlacementState original,
        PR201PlacementFields fields);

    /// <summary>
    /// Whether a captured generated portal handle still reaches the same live
    /// <c>MiriamPortalPrayer</c> and its native behaviour and pillar.
    /// </summary>
    bool IsPR201PortalAlive(object generatedOwner);

    /// <summary>
    /// Reads the original numeric inputs of a generated PR201 portal. The native hit factor is
    /// reported as the literal <c>0.5</c> because it is not stored on the portal.
    /// </summary>
    PR201PortalState ReadPR201PortalState(object generatedOwner);

    /// <summary>
    /// Writes only the supplied generated PR201 portal inputs. The damage factor is consumed by
    /// the native hit creation and therefore has no persistent field to write.
    /// </summary>
    void WritePR201PortalState(
        object generatedOwner,
        PR201PortalState state,
        PR201PortalFields fields);

    /// <summary>
    /// Restores captured original numeric inputs on a live generated PR201 portal.
    /// </summary>
    void RestorePR201PortalState(
        object generatedOwner,
        PR201PortalState original,
        PR201PortalFields fields);

    /// <summary>
    /// Whether a captured PR15 <c>ToxicCloudEffect</c> reaches the same live native component.
    /// </summary>
    bool IsPR15ToxicCloudEffectAlive(object effect);

    /// <summary>
    /// Whether a captured effect is the native <c>ToxicCloudEffect</c> attached to the exact
    /// live Prayer that owns the publication. Unrelated Prayers' effects are never adopted.
    /// </summary>
    bool IsPR15ToxicCloudEffectOwnedBy(object effect, object itemTarget);

    /// <summary>
    /// Reads the PR15 effect's raw damage, instantiation interval and spawn offset before its
    /// first write, refusing missing, destroyed or non-finite native structure.
    /// </summary>
    bool TryReadPR15ToxicCloudEffectState(
        object effect,
        out PR15ToxicCloudEffectState state,
        out string diagnostic);

    /// <summary>
    /// Writes only the supplied PR15 effect inputs. Native cloud spawning and damage scaling
    /// continue to read these fields through their original code.
    /// </summary>
    void WritePR15ToxicCloudEffectState(
        object effect,
        PR15ToxicCloudEffectState state,
        PR15ToxicCloudEffectFields fields);

    /// <summary>
    /// Restores the captured original PR15 effect inputs on a live component.
    /// </summary>
    void RestorePR15ToxicCloudEffectState(
        object effect,
        PR15ToxicCloudEffectState original,
        PR15ToxicCloudEffectFields fields);

    /// <summary>
    /// Resolves the cloud most recently generated by a native PR15 effect. A <c>null</c>
    /// generated handle means the native spawn returned no cloud.
    /// </summary>
    bool TryResolvePR15GeneratedCloud(
        object effect,
        out object generatedCloud,
        out string diagnostic);

    /// <summary>
    /// Whether a captured generated cloud reaches the same live native <c>PoisonAreaEffect</c>.
    /// </summary>
    bool IsPR15GeneratedCloudAlive(object generatedCloud);

    /// <summary>
    /// Reads only the generated cloud's native <c>EffectLapse</c> before the binding's first
    /// write. Native periodic toxic-hit rules and cloud damage are never read or written here.
    /// </summary>
    bool TryReadPR15GeneratedCloudState(
        object generatedCloud,
        out PR15GeneratedCloudState state,
        out string diagnostic);

    /// <summary>
    /// Writes the supplied generated cloud <c>EffectLapse</c>; field masks are honored.
    /// </summary>
    void WritePR15GeneratedCloudState(
        object generatedCloud,
        PR15GeneratedCloudState state,
        PR15GeneratedCloudFields fields);

    /// <summary>
    /// Restores the captured original generated cloud <c>EffectLapse</c> on a live cloud.
    /// </summary>
    void RestorePR15GeneratedCloudState(
        object generatedCloud,
        PR15GeneratedCloudState original,
        PR15GeneratedCloudFields fields);

    /// <summary>
    /// Whether a captured PR203 trap-loop owner handle still reaches the same live
    /// <c>PR203ElmFireLoopEffect</c> component owned by the bound Prayer.
    /// </summary>
    bool IsPR203TrapLoopAlive(object loopOwner);

    /// <summary>
    /// Whether a live PR203 trap-loop owner is attached to the exact bound Prayer item target.
    /// An effect owned by another Prayer instance is never captured or written.
    /// </summary>
    bool IsPR203TrapLoopOwnedBy(object loopOwner, object itemTarget);

    /// <summary>
    /// Reads the original PR203 trap-loop inputs before the binding's first write.
    /// </summary>
    PR203TrapLoopState ReadPR203TrapLoopState(object loopOwner);

    /// <summary>
    /// Writes only the supplied PR203 trap-loop inputs. Fields outside
    /// <paramref name="fields"/> keep their native values, including the readonly trap count and
    /// the global Prayer duration and strength attributes.
    /// </summary>
    void WritePR203TrapLoopState(
        object loopOwner,
        PR203TrapLoopState state,
        PR203TrapLoopFields fields);

    /// <summary>
    /// Restores the captured original PR203 trap-loop inputs on a live owner.
    /// </summary>
    void RestorePR203TrapLoopState(
        object loopOwner,
        PR203TrapLoopState original,
        PR203TrapLoopFields fields);

    /// <summary>
    /// Whether a captured PR03 generated beam-area handle still reaches the same live
    /// <c>BossSpawnedAreaAttack</c> instance spawned by PR03's beam path.
    /// </summary>
    bool IsPR03BeamAreaAlive(object generatedOwner);

    /// <summary>
    /// Reads the original PR03 generated beam-area inputs before the binding's first write.
    /// </summary>
    PR03BeamAreaState ReadPR03BeamAreaState(object generatedOwner);

    /// <summary>
    /// Writes only the supplied PR03 generated beam-area inputs. Fields outside
    /// <paramref name="fields"/> keep their native values.
    /// </summary>
    void WritePR03BeamAreaState(
        object generatedOwner,
        PR03BeamAreaState state,
        PR03BeamAreaFields fields);

    /// <summary>
    /// Restores the captured original PR03 generated beam-area inputs on a live owner.
    /// </summary>
    void RestorePR03BeamAreaState(
        object generatedOwner,
        PR03BeamAreaState original,
        PR03BeamAreaFields fields);

    /// <summary>
    /// Whether a captured PR14 generated-projectile handle still reaches the same live
    /// <c>StraightProjectile</c> instance and its projectile weapon.
    /// </summary>
    bool IsPR14ProjectileAlive(object generatedOwner);

    /// <summary>
    /// Reads the original PR14 generated-projectile inputs before the binding's first write.
    /// The speed is not captured here because pooled reuse precedes native initialization.
    /// </summary>
    PR14ProjectileState ReadPR14ProjectileState(object generatedOwner);

    /// <summary>
    /// Reads the speed native initialization just assigned to a live PR14 generated projectile.
    /// </summary>
    float ReadPR14ProjectileSpeed(object generatedOwner);

    /// <summary>
    /// Reads the unit launch direction native initialization just assigned to a live PR14
    /// generated projectile's velocity. The direction is captured separately from the speed so
    /// restoring an original non-zero speed after an explicit zero-speed override cannot lose a
    /// leftward launch direction when the velocity is zero.
    /// </summary>
    void ReadPR14ProjectileDirection(
        object generatedOwner,
        out float directionX,
        out float directionY);

    /// <summary>
    /// Writes only the supplied PR14 generated-projectile inputs. Fields outside
    /// <paramref name="fields"/> keep their native values.
    /// </summary>
    void WritePR14ProjectileState(
        object generatedOwner,
        PR14ProjectileState state,
        PR14ProjectileFields fields);

    /// <summary>
    /// Restores the captured original PR14 generated-projectile inputs on a live owner.
    /// </summary>
    void RestorePR14ProjectileState(
        object generatedOwner,
        PR14ProjectileState original,
        PR14ProjectileFields fields);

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
    internal float AreaWidth;
    internal float MaxRange;
    internal bool CanBeParried;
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
    internal float? AreaWidth;
    internal float? MaxRange;
    internal bool? CanBeParried;
    internal float? VerticalSpread;
    /// <summary>
    /// True for a tuning-only publication, which leaves native damage strength and hit state
    /// untouched. A Values route (the default) pins the legacy damage strength and rebuilds its
    /// hit when <see cref="HitData"/> is present.
    /// </summary>
    internal bool PreserveNativeHit;

    /// <summary>
    /// Compares the typed PR07 tuning fields only, ignoring the Values-derived route fields.
    /// </summary>
    internal bool SameAs(PR07MultishotOverride other)
    {
        return other != null
            && AreaWidth == other.AreaWidth
            && MaxRange == other.MaxRange
            && SlowTimeDuration == other.SlowTimeDuration
            && CanBeParried == other.CanBeParried
            && VerticalSpread == other.VerticalSpread;
    }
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
/// One captured native-order child of a generated PR08 <c>PenitentShieldSystem</c>.
/// <see cref="Owner"/> is an opaque host handle, <see cref="Strength"/> is its pre-override
/// original, and <see cref="StrengthLost"/> records an already-diagnosed missing or replaced child.
/// </summary>
internal sealed class PR08ShieldChildState
{
    internal object Owner;
    internal float Strength;
    internal bool StrengthLost;

    internal PR08ShieldChildState Copy()
    {
        return new PR08ShieldChildState
        {
            Owner = Owner,
            Strength = Strength,
            StrengthLost = StrengthLost,
        };
    }
}

/// <summary>
/// The four numeric inputs and two captured native-order children of one generated PR08
/// <c>PenitentShieldSystem</c> instance. Instances are identified by reference, never by pooled
/// prefab identity; each child is identified by reference and slot, never by ordinal alone.
/// </summary>
internal sealed class PR08ShieldSystemState
{
    internal float Radius;
    internal float Frequency;
    internal float FollowSpeed;
    internal float DeployTime;
    internal PR08ShieldChildState FirstShield = new PR08ShieldChildState();
    internal PR08ShieldChildState SecondShield = new PR08ShieldChildState();

    internal PR08ShieldSystemState Copy()
    {
        return new PR08ShieldSystemState
        {
            Radius = Radius,
            Frequency = Frequency,
            FollowSpeed = FollowSpeed,
            DeployTime = DeployTime,
            FirstShield = FirstShield.Copy(),
            SecondShield = SecondShield.Copy(),
        };
    }
}

/// <summary>
/// Effective PR08 runtime tuning of generated shield-system inputs and the two independent
/// generated shield-child Strength inputs. A <c>null</c> field omits that override and leaves the
/// native input untouched; an explicit zero is a supplied value.
/// </summary>
internal sealed class PR08ShieldSystemOverride
{
    internal float? Radius;
    internal float? Frequency;
    internal float? FollowSpeed;
    internal float? DeployTime;
    internal float? FirstShieldStrength;
    internal float? SecondShieldStrength;

    internal bool HasAnyValue
    {
        get
        {
            return Radius.HasValue
                || Frequency.HasValue
                || FollowSpeed.HasValue
                || DeployTime.HasValue
                || FirstShieldStrength.HasValue
                || SecondShieldStrength.HasValue;
        }
    }

    internal bool SameAs(PR08ShieldSystemOverride other)
    {
        if (other == null)
            return false;

        return Radius == other.Radius
            && Frequency == other.Frequency
            && FollowSpeed == other.FollowSpeed
            && DeployTime == other.DeployTime
            && FirstShieldStrength == other.FirstShieldStrength
            && SecondShieldStrength == other.SecondShieldStrength;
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
    FirstShieldStrength = 16,
    SecondShieldStrength = 32,
    SystemFields = Radius | Frequency | FollowSpeed | DeployTime,
    ShieldStrengths = FirstShieldStrength | SecondShieldStrength,
    All = SystemFields | ShieldStrengths,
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

/// <summary>
/// Captured native placement offsets of the Prayer that creates PR201's portal.
/// </summary>
internal sealed class PR201PlacementState
{
    internal float VerticalOffset;
    internal float HorizontalOffset;

    internal PR201PlacementState Copy()
    {
        return new PR201PlacementState
        {
            VerticalOffset = VerticalOffset,
            HorizontalOffset = HorizontalOffset,
        };
    }
}

/// <summary>
/// The numeric inputs of one generated PR201 portal. The portal is identified by reference,
/// never by prefab name or a pooled id. The damage factor has no native storage field.
/// </summary>
internal sealed class PR201PortalState
{
    internal float BaseStrength;
    internal float DamageFactor;
    internal int AreaCount;
    internal float AreaDuration;
    internal float AreaSpacing;

    internal PR201PortalState Copy()
    {
        return new PR201PortalState
        {
            BaseStrength = BaseStrength,
            DamageFactor = DamageFactor,
            AreaCount = AreaCount,
            AreaDuration = AreaDuration,
            AreaSpacing = AreaSpacing,
        };
    }
}

/// <summary>
/// Effective PR201 numeric tuning. A null field omits that override; zero is supplied.
/// </summary>
internal sealed class PR201PortalOverride
{
    internal float? VerticalOffset;
    internal float? HorizontalOffset;
    internal float? BaseStrength;
    internal float? DamageFactor;
    internal int? AreaCount;
    internal float? AreaDuration;
    internal float? AreaSpacing;

    internal bool HasAnyValue
    {
        get
        {
            return VerticalOffset.HasValue
                || HorizontalOffset.HasValue
                || BaseStrength.HasValue
                || DamageFactor.HasValue
                || AreaCount.HasValue
                || AreaDuration.HasValue
                || AreaSpacing.HasValue;
        }
    }

    internal bool HasPlacementValue
    {
        get { return VerticalOffset.HasValue || HorizontalOffset.HasValue; }
    }

    internal bool SameAs(PR201PortalOverride other)
    {
        if (other == null)
            return false;

        return VerticalOffset == other.VerticalOffset
            && HorizontalOffset == other.HorizontalOffset
            && BaseStrength == other.BaseStrength
            && DamageFactor == other.DamageFactor
            && AreaCount == other.AreaCount
            && AreaDuration == other.AreaDuration
            && AreaSpacing == other.AreaSpacing;
    }
}

/// <summary>
/// Bit mask of captured PR201 placement offsets written or restored in one scope.
/// </summary>
[System.Flags]
internal enum PR201PlacementFields
{
    None = 0,
    VerticalOffset = 1,
    HorizontalOffset = 2,
    All = VerticalOffset | HorizontalOffset,
}

/// <summary>
/// Bit mask of generated PR201 portal inputs written or restored on one generated owner.
/// </summary>
[System.Flags]
internal enum PR201PortalFields
{
    None = 0,
    BaseStrength = 1,
    DamageFactor = 2,
    AreaCount = 4,
    AreaDuration = 8,
    AreaSpacing = 16,
    All = BaseStrength | DamageFactor | AreaCount | AreaDuration | AreaSpacing,
}

/// <summary>
/// Original PR15 effect inputs captured before the first write of one publication. These are
/// inputs to the native effect, never generated-cloud damage or a toxic-hit formula.
/// </summary>
internal sealed class PR15ToxicCloudEffectState
{
    internal float DamageAmount;
    internal float InstantiationLapse;
    internal float OffsetX;
    internal float OffsetY;

    internal PR15ToxicCloudEffectState Copy()
    {
        return new PR15ToxicCloudEffectState
        {
            DamageAmount = DamageAmount,
            InstantiationLapse = InstantiationLapse,
            OffsetX = OffsetX,
            OffsetY = OffsetY,
        };
    }
}

/// <summary>
/// Effective PR15 effect inputs. A <c>null</c> field omits that override; zero is supplied.
/// </summary>
internal sealed class PR15ToxicCloudOverride
{
    internal float? EffectDamage;
    internal float? InstantiationInterval;
    internal float? SpawnOffsetX;
    internal float? SpawnOffsetY;
    internal float? CloudTickLapse;

    internal bool HasAnyValue
    {
        get
        {
            return EffectDamage.HasValue
                || InstantiationInterval.HasValue
                || SpawnOffsetX.HasValue
                || SpawnOffsetY.HasValue
                || CloudTickLapse.HasValue;
        }
    }

    internal bool SameAs(PR15ToxicCloudOverride other)
    {
        if (other == null)
            return false;

        return EffectDamage == other.EffectDamage
            && InstantiationInterval == other.InstantiationInterval
            && SpawnOffsetX == other.SpawnOffsetX
            && SpawnOffsetY == other.SpawnOffsetY
            && CloudTickLapse == other.CloudTickLapse;
    }
}

/// <summary>
/// The one input of a generated PR15 <c>PoisonAreaEffect</c> owned by this slice.
/// </summary>
internal sealed class PR15GeneratedCloudState
{
    internal float EffectLapse;

    internal PR15GeneratedCloudState Copy()
    {
        return new PR15GeneratedCloudState { EffectLapse = EffectLapse };
    }
}

/// <summary>
/// Bit mask of PR15 effect inputs written or restored by one binding step.
/// </summary>
[System.Flags]
internal enum PR15ToxicCloudEffectFields
{
    None = 0,
    EffectDamage = 1,
    InstantiationInterval = 2,
    SpawnOffsetX = 4,
    SpawnOffsetY = 8,
    All = EffectDamage | InstantiationInterval | SpawnOffsetX | SpawnOffsetY,
}

/// <summary>
/// Bit mask of generated-cloud inputs written or restored by one binding step.
/// </summary>
[System.Flags]
internal enum PR15GeneratedCloudFields
{
    None = 0,
    TickLapse = 1,
    All = TickLapse,
}

/// <summary>
/// One captured native-order cherub child of a generated PR05 <c>AlliedCherubSystem</c>.
/// <see cref="Owner"/> is an opaque host handle (the live <c>AlliedCherubBehaviour</c>),
/// <see cref="BaseDamage"/> is its pre-override original projectile damage, and
/// <see cref="DamageLost"/> records an already-diagnosed missing or replaced child.
/// </summary>
internal sealed class PR05CherubChildState
{
    internal object Owner;
    internal float BaseDamage;
    internal bool DamageLost;

    internal PR05CherubChildState Copy()
    {
        return new PR05CherubChildState
        {
            Owner = Owner,
            BaseDamage = BaseDamage,
            DamageLost = DamageLost,
        };
    }
}

/// <summary>
/// The two shared system inputs and seven captured native-order cherub children of one generated
/// PR05 <c>AlliedCherubSystem</c> instance. The seven slots are the structural
/// <c>AlliedCherubSlot</c> entries of the native prefab; they are never an authored count.
/// Instances are identified by reference, never by pooled prefab identity.
/// </summary>
internal sealed class PR05CherubSystemState
{
    internal float MinDistanceAttack;
    internal float CheckEnemyLapse;
    internal PR05CherubChildState[] Children;

    internal PR05CherubSystemState()
    {
        Children = new PR05CherubChildState[PrayerRuntimeGates.PR05CherubSlotCount];
        for (int i = 0; i < Children.Length; i++)
            Children[i] = new PR05CherubChildState();
    }

    internal PR05CherubSystemState Copy()
    {
        var copy = new PR05CherubSystemState
        {
            MinDistanceAttack = MinDistanceAttack,
            CheckEnemyLapse = CheckEnemyLapse,
        };
        for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
            copy.Children[i] = Children[i].Copy();
        return copy;
    }
}

/// <summary>
/// Effective PR05 runtime tuning of the shared cherub-system inputs, the independent
/// Prayer-strength efficiency coefficient, and the seven per-slot cherub base damages. A
/// <c>null</c> field or slot omits that override; an explicit zero is a supplied value. The global
/// PrayerStrengthMultiplier is not part of this override.
/// </summary>
internal sealed class PR05CherubSystemOverride
{
    internal float? MinDistanceAttack;
    internal float? CheckEnemyLapse;
    internal float? PrayerStrengthEfficiency;
    internal float?[] CherubBaseDamage =
        new float?[PrayerRuntimeGates.PR05CherubSlotCount];

    internal bool HasAnyValue
    {
        get
        {
            if (MinDistanceAttack.HasValue || CheckEnemyLapse.HasValue
                || PrayerStrengthEfficiency.HasValue)
            {
                return true;
            }

            for (int i = 0; i < CherubBaseDamage.Length; i++)
            {
                if (CherubBaseDamage[i].HasValue)
                    return true;
            }
            return false;
        }
    }

    internal bool SameAs(PR05CherubSystemOverride other)
    {
        if (other == null)
            return false;

        if (MinDistanceAttack != other.MinDistanceAttack
            || CheckEnemyLapse != other.CheckEnemyLapse
            || PrayerStrengthEfficiency != other.PrayerStrengthEfficiency)
        {
            return false;
        }

        for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
        {
            if (CherubBaseDamage[i] != other.CherubBaseDamage[i])
                return false;
        }
        return true;
    }
}

/// <summary>
/// Bit mask of generated PR05 cherub-system inputs written or restored by one binding step. Child
/// base-damage bits follow native slot order starting at <see cref="CherubBaseDamage0"/>.
/// </summary>
[System.Flags]
internal enum PR05CherubSystemFields
{
    None = 0,
    MinDistanceAttack = 1,
    CheckEnemyLapse = 2,
    CherubBaseDamage0 = 4,
    CherubBaseDamage1 = 8,
    CherubBaseDamage2 = 16,
    CherubBaseDamage3 = 32,
    CherubBaseDamage4 = 64,
    CherubBaseDamage5 = 128,
    CherubBaseDamage6 = 256,
    SystemFields = MinDistanceAttack | CheckEnemyLapse,
    CherubBaseDamages = CherubBaseDamage0 | CherubBaseDamage1 | CherubBaseDamage2
        | CherubBaseDamage3 | CherubBaseDamage4 | CherubBaseDamage5 | CherubBaseDamage6,
    All = SystemFields | CherubBaseDamages,
}

/// <summary>
/// Typed slot-to-bit mapping for the seven structural PR05 cherub slots.
/// </summary>
internal static class PR05CherubFields
{
    internal static readonly PR05CherubSystemFields[] ChildBits =
    {
        PR05CherubSystemFields.CherubBaseDamage0,
        PR05CherubSystemFields.CherubBaseDamage1,
        PR05CherubSystemFields.CherubBaseDamage2,
        PR05CherubSystemFields.CherubBaseDamage3,
        PR05CherubSystemFields.CherubBaseDamage4,
        PR05CherubSystemFields.CherubBaseDamage5,
        PR05CherubSystemFields.CherubBaseDamage6,
    };

    internal static PR05CherubSystemFields ChildBit(int childIndex)
    {
        return ChildBits[childIndex];
    }
}

/// <summary>
/// The seven serialized inputs carried by one PR203 <c>PR203ElmFireLoopEffect</c> component.
/// Instances are identified by reference, never by pooled prefab identity. The fixed trap count is
/// a readonly structural invariant and is deliberately not part of this state.
/// </summary>
internal sealed class PR203TrapLoopState
{
    internal int NumPulses;
    internal float WaitTimeToShowEachTrap;
    internal float LightningChargeLapse;
    internal float WaitTimeBetweenPulses;
    internal float WaitTimeToHideEachTrap;
    internal int BaseLightningDamage;
    internal float EffectTimeToPulsesRatio;

    internal PR203TrapLoopState Copy()
    {
        return new PR203TrapLoopState
        {
            NumPulses = NumPulses,
            WaitTimeToShowEachTrap = WaitTimeToShowEachTrap,
            LightningChargeLapse = LightningChargeLapse,
            WaitTimeBetweenPulses = WaitTimeBetweenPulses,
            WaitTimeToHideEachTrap = WaitTimeToHideEachTrap,
            BaseLightningDamage = BaseLightningDamage,
            EffectTimeToPulsesRatio = EffectTimeToPulsesRatio,
        };
    }
}

/// <summary>
/// Effective PR203 runtime tuning of trap-loop inputs. A <c>null</c> field omits that override and
/// leaves the native input untouched; an explicit zero is a supplied value. The fixed trap count is
/// not part of this override.
/// </summary>
internal sealed class PR203TrapLoopOverride
{
    internal int? NumPulses;
    internal float? WaitTimeToShowEachTrap;
    internal float? LightningChargeLapse;
    internal float? WaitTimeBetweenPulses;
    internal float? WaitTimeToHideEachTrap;
    internal int? BaseLightningDamage;
    internal float? EffectTimeToPulsesRatio;

    internal bool HasAnyValue
    {
        get
        {
            return NumPulses.HasValue
                || WaitTimeToShowEachTrap.HasValue
                || LightningChargeLapse.HasValue
                || WaitTimeBetweenPulses.HasValue
                || WaitTimeToHideEachTrap.HasValue
                || BaseLightningDamage.HasValue
                || EffectTimeToPulsesRatio.HasValue;
        }
    }

    internal bool SameAs(PR203TrapLoopOverride other)
    {
        if (other == null)
            return false;

        return NumPulses == other.NumPulses
            && WaitTimeToShowEachTrap == other.WaitTimeToShowEachTrap
            && LightningChargeLapse == other.LightningChargeLapse
            && WaitTimeBetweenPulses == other.WaitTimeBetweenPulses
            && WaitTimeToHideEachTrap == other.WaitTimeToHideEachTrap
            && BaseLightningDamage == other.BaseLightningDamage
            && EffectTimeToPulsesRatio == other.EffectTimeToPulsesRatio;
    }
}

/// <summary>
/// Bit mask of PR203 trap-loop inputs written or restored by one binding step.
/// </summary>
[System.Flags]
internal enum PR203TrapLoopFields
{
    None = 0,
    NumPulses = 1,
    WaitTimeToShowEachTrap = 2,
    LightningChargeLapse = 4,
    WaitTimeBetweenPulses = 8,
    WaitTimeToHideEachTrap = 16,
    BaseLightningDamage = 32,
    EffectTimeToPulsesRatio = 64,
    All = NumPulses
        | WaitTimeToShowEachTrap
        | LightningChargeLapse
        | WaitTimeBetweenPulses
        | WaitTimeToHideEachTrap
        | BaseLightningDamage
        | EffectTimeToPulsesRatio,
}

/// <summary>
/// The four inputs carried by one generated PR03 <c>BossSpawnedAreaAttack</c> beam instance.
/// Instances are identified by reference, never by pooled prefab identity.
/// </summary>
internal sealed class PR03BeamAreaState
{
    internal float TimeBetweenTicks;
    internal float LoopSeconds;
    internal bool Unavoidable;
    internal float GroundDetectionRange;

    internal PR03BeamAreaState Copy()
    {
        return new PR03BeamAreaState
        {
            TimeBetweenTicks = TimeBetweenTicks,
            LoopSeconds = LoopSeconds,
            Unavoidable = Unavoidable,
            GroundDetectionRange = GroundDetectionRange,
        };
    }
}

/// <summary>
/// Effective PR03 runtime tuning of the spawned beam area's inputs. A <c>null</c> field omits
/// that override and leaves the native input untouched; an explicit zero or <c>false</c> is a
/// supplied value. The shadowed area-prefab damage is not part of this binding.
/// </summary>
internal sealed class PR03BeamAreaOverride
{
    internal float? TimeBetweenTicks;
    internal float? LoopSeconds;
    internal bool? Unavoidable;
    internal float? GroundDetectionRange;

    internal bool HasAnyValue
    {
        get
        {
            return TimeBetweenTicks.HasValue
                || LoopSeconds.HasValue
                || Unavoidable.HasValue
                || GroundDetectionRange.HasValue;
        }
    }

    internal bool SameAs(PR03BeamAreaOverride other)
    {
        if (other == null)
            return false;

        return TimeBetweenTicks == other.TimeBetweenTicks
            && LoopSeconds == other.LoopSeconds
            && Unavoidable == other.Unavoidable
            && GroundDetectionRange == other.GroundDetectionRange;
    }
}

/// <summary>
/// Bit mask of generated PR03 beam-area inputs written or restored by one binding step.
/// </summary>
[System.Flags]
internal enum PR03BeamAreaFields
{
    None = 0,
    TimeBetweenTicks = 1,
    LoopSeconds = 2,
    Unavoidable = 4,
    GroundDetectionRange = 8,
    All = TimeBetweenTicks | LoopSeconds | Unavoidable | GroundDetectionRange,
}

/// <summary>
/// Inputs carried by one generated PR14 orb (<c>StraightProjectile</c> with its
/// <c>ProjectileWeapon</c> and crawler movement). Instances are identified by reference, never
/// by pooled prefab identity. <see cref="SpeedCaptured"/> and the normalized direction are
/// bookkeeping, not authored inputs.
/// </summary>
internal sealed class PR14ProjectileState
{
    internal float ProjectileSpeed;
    internal bool MultiHit;
    internal int HitCount;
    internal float Lifetime;
    internal bool Unavoidable;
    internal float AccelerationX;
    internal float AccelerationY;
    internal bool SpeedCaptured;
    internal float DirectionX = 1f;
    internal float DirectionY;

    internal PR14ProjectileState Copy()
    {
        return new PR14ProjectileState
        {
            ProjectileSpeed = ProjectileSpeed,
            MultiHit = MultiHit,
            HitCount = HitCount,
            Lifetime = Lifetime,
            Unavoidable = Unavoidable,
            AccelerationX = AccelerationX,
            AccelerationY = AccelerationY,
            SpeedCaptured = SpeedCaptured,
            DirectionX = DirectionX,
            DirectionY = DirectionY,
        };
    }
}

/// <summary>
/// Effective PR14 runtime tuning of generated orb inputs. A <c>null</c> field omits that
/// override and keeps the live native input; an explicit zero or <c>false</c> is supplied.
/// Pool capacity and the shadowed prefab damage are not part of this binding.
/// </summary>
internal sealed class PR14ProjectileOverride
{
    internal float? ProjectileSpeed;
    internal bool? MultiHit;
    internal int? NumberOfHits;
    internal float? TimeToLive;
    internal bool? Unavoidable;
    internal float? AccelerationX;
    internal float? AccelerationY;

    internal bool HasAnyValue
    {
        get
        {
            return ProjectileSpeed.HasValue
                || MultiHit.HasValue
                || NumberOfHits.HasValue
                || TimeToLive.HasValue
                || Unavoidable.HasValue
                || AccelerationX.HasValue
                || AccelerationY.HasValue;
        }
    }

    internal bool SameAs(PR14ProjectileOverride other)
    {
        if (other == null)
            return false;

        return ProjectileSpeed == other.ProjectileSpeed
            && MultiHit == other.MultiHit
            && NumberOfHits == other.NumberOfHits
            && TimeToLive == other.TimeToLive
            && Unavoidable == other.Unavoidable
            && AccelerationX == other.AccelerationX
            && AccelerationY == other.AccelerationY;
    }
}

/// <summary>
/// Bit mask of generated PR14 projectile inputs written or restored by one binding step.
/// </summary>
[System.Flags]
internal enum PR14ProjectileFields
{
    None = 0,
    ProjectileSpeed = 1,
    MultiHit = 2,
    HitCount = 4,
    Lifetime = 8,
    Unavoidable = 16,
    AccelerationX = 32,
    AccelerationY = 64,
    All = ProjectileSpeed | MultiHit | HitCount | Lifetime | Unavoidable | AccelerationX | AccelerationY,
}

/// <summary>
/// The four inputs carried by one generated PR09 <c>BossSpawnedAreaAttack</c> storm instance.
/// Instances are identified by reference, never by pooled prefab identity.
/// </summary>
internal sealed class PR09GeneratedAreaState
{
    internal float Damage;
    internal float TimeBetweenTicks;
    internal float LoopSeconds;
    internal bool Unavoidable;

    internal PR09GeneratedAreaState Copy()
    {
        return new PR09GeneratedAreaState
        {
            Damage = Damage,
            TimeBetweenTicks = TimeBetweenTicks,
            LoopSeconds = LoopSeconds,
            Unavoidable = Unavoidable,
        };
    }
}

/// <summary>
/// Effective PR09 runtime tuning of the spawned storm area's inputs. A <c>null</c> field omits
/// that override and leaves the native input untouched; an explicit zero or <c>false</c> is a
/// supplied value.
/// </summary>
internal sealed class PR09GeneratedAreaOverride
{
    internal float? Damage;
    internal float? TimeBetweenTicks;
    internal float? LoopSeconds;
    internal bool? Unavoidable;

    internal bool HasAnyValue
    {
        get
        {
            return Damage.HasValue
                || TimeBetweenTicks.HasValue
                || LoopSeconds.HasValue
                || Unavoidable.HasValue;
        }
    }

    internal bool SameAs(PR09GeneratedAreaOverride other)
    {
        if (other == null)
            return false;

        return Damage == other.Damage
            && TimeBetweenTicks == other.TimeBetweenTicks
            && LoopSeconds == other.LoopSeconds
            && Unavoidable == other.Unavoidable;
    }
}

/// <summary>
/// Bit mask of generated PR09 storm-area inputs written or restored by one binding step.
/// </summary>
[System.Flags]
internal enum PR09GeneratedAreaFields
{
    None = 0,
    Damage = 1,
    TimeBetweenTicks = 2,
    LoopSeconds = 4,
    Unavoidable = 8,
    All = Damage | TimeBetweenTicks | LoopSeconds | Unavoidable,
}
