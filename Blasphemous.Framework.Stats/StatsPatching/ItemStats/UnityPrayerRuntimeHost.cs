using Blasphemous.ModdingAPI;
using Blasphemous.Framework.Stats.Extensions;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Framework.Inventory;
using Framework.Managers;
using Gameplay.GameControllers.Bosses.Quirce.Attack;
using Gameplay.GameControllers.Entities;
using Gameplay.GameControllers.Penitent;
using Gameplay.GameControllers.Penitent.Abilities;
using Gameplay.GameControllers.Penitent.Attack;
using System;
using UnityEngine;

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
        return target is Prayer prayer && IsUnityAlive(prayer);
    }

    /// <inheritdoc/>
    public object ResolveEquippedSwordController()
    {
        Penitent penitent = ResolvePenitent();
        if (!IsUnityAlive(penitent))
            return null;

        PenitentAttack attack = penitent.PenitentAttack;
        return IsUnityAlive(attack) ? (object)attack : null;
    }

    /// <inheritdoc/>
    public bool IsControllerAlive(object controller)
    {
        if (!(controller is PenitentAttack attack) || !IsUnityAlive(attack))
            return false;

        Penitent penitent = ResolvePenitent();
        return IsUnityAlive(penitent) && ReferenceEquals(penitent.PenitentAttack, attack);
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
    public object ResolvePR07MultishotController()
    {
        PrayerUse prayerUse = ResolvePrayerUse();
        if (!IsUnityAlive(prayerUse))
            return null;

        BossInstantProjectileAttack attack = prayerUse.multishotPrayer;
        return IsUnityAlive(attack) ? (object)attack : null;
    }

    /// <inheritdoc/>
    public bool IsPR07MultishotControllerAlive(object controller)
    {
        if (!(controller is BossInstantProjectileAttack attack) || !IsUnityAlive(attack))
            return false;

        PrayerUse prayerUse = ResolvePrayerUse();
        return IsUnityAlive(prayerUse) && ReferenceEquals(prayerUse.multishotPrayer, attack);
    }

    /// <inheritdoc/>
    public PR07MultishotControllerState ReadPR07MultishotController(object controller)
    {
        BossInstantProjectileAttack attack = (BossInstantProjectileAttack)controller;
        return new PR07MultishotControllerState
        {
            SlowTimeDuration = attack.slowTimeDuration,
            ShotSound = attack.shotSound,
            DamageStrength = TraverseUtils.GetValue<float>(
                attack,
                "_hitStrength",
                TraverseUtils.TraverseAccessType.Field),
            Hit = TraverseUtils.GetValue<Hit>(
                attack,
                "_hit",
                TraverseUtils.TraverseAccessType.Field),
        };
    }

    /// <inheritdoc/>
    public void WritePR07MultishotOverride(object controller, PR07MultishotOverride overrides)
    {
        BossInstantProjectileAttack attack = (BossInstantProjectileAttack)controller;
        if (overrides.SlowTimeDuration.HasValue)
            attack.slowTimeDuration = overrides.SlowTimeDuration.Value;
        if (overrides.ShotSound != null)
            attack.shotSound = overrides.ShotSound;

        // Legacy PR07 route pinned the attack strength to 1 and rebuilt the modded hit from the
        // existing hit data. Both writes are transient and restored after the shot.
        attack.SetDamageStrength(1f);
        if (overrides.HitData != null)
            attack.CreateLorquianaModdedHit(overrides.HitData);
    }

    /// <inheritdoc/>
    public void RestorePR07MultishotController(object controller, PR07MultishotControllerState original)
    {
        BossInstantProjectileAttack attack = (BossInstantProjectileAttack)controller;
        attack.slowTimeDuration = original.SlowTimeDuration;
        attack.shotSound = original.ShotSound;
        TraverseUtils.SetValue(
            ref attack,
            "_hitStrength",
            original.DamageStrength,
            TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValue(
            ref attack,
            "_hit",
            (Hit)original.Hit,
            TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    public object ResolvePR09StormController()
    {
        PrayerUse prayerUse = ResolvePrayerUse();
        if (!IsUnityAlive(prayerUse))
            return null;

        BossAreaSummonAttack attack = prayerUse.divineLightPrayer;
        return IsUnityAlive(attack) ? (object)attack : null;
    }

    /// <inheritdoc/>
    public bool IsPR09StormControllerAlive(object controller)
    {
        if (!(controller is BossAreaSummonAttack attack) || !IsUnityAlive(attack))
            return false;

        PrayerUse prayerUse = ResolvePrayerUse();
        return IsUnityAlive(prayerUse) && ReferenceEquals(prayerUse.divineLightPrayer, attack);
    }

    /// <inheritdoc/>
    public int ReadPR09StormPoolSize(object controller)
    {
        return ((BossAreaSummonAttack)controller).poolSize;
    }

    /// <inheritdoc/>
    public PR09StormControllerState ReadPR09StormController(object controller)
    {
        BossAreaSummonAttack attack = (BossAreaSummonAttack)controller;
        return new PR09StormControllerState
        {
            Seconds = attack.seconds,
            Offset = attack.offset,
            TotalAreas = attack.totalAreas,
            DistanceBetweenAreas = attack.distanceBetweenAreas,
        };
    }

    /// <inheritdoc/>
    public void WritePR09StormOverride(object controller, PR09StormOverride overrides)
    {
        BossAreaSummonAttack attack = (BossAreaSummonAttack)controller;
        if (overrides.Seconds.HasValue)
            attack.seconds = overrides.Seconds.Value;
        if (overrides.Offset.HasValue)
            attack.offset = overrides.Offset.Value;
        if (overrides.TotalAreas.HasValue)
            attack.totalAreas = overrides.TotalAreas.Value;
        if (overrides.DistanceBetweenAreas.HasValue)
            attack.distanceBetweenAreas = overrides.DistanceBetweenAreas.Value;
    }

    /// <inheritdoc/>
    public void RestorePR09StormController(object controller, PR09StormControllerState original)
    {
        BossAreaSummonAttack attack = (BossAreaSummonAttack)controller;
        attack.seconds = original.Seconds;
        attack.offset = original.Offset;
        attack.totalAreas = original.TotalAreas;
        attack.distanceBetweenAreas = original.DistanceBetweenAreas;
    }

    /// <inheritdoc/>
    public void ReportDiagnostic(string message)
    {
        if (!string.IsNullOrEmpty(message))
            ModLog.Error(message);
    }

    private static PrayerUse ResolvePrayerUse()
    {
        try
        {
            Penitent penitent = ResolvePenitent();
            return !IsUnityAlive(penitent)
                ? null
                : penitent.GetComponentInChildren<PrayerUse>();
        }
        catch (Exception exception) when (
            exception is NullReferenceException || exception is MissingReferenceException)
        {
            return null;
        }
    }

    private static Penitent ResolvePenitent()
    {
        try
        {
            return ReferenceEquals(Core.Logic, null) ? null : Core.Logic.Penitent;
        }
        catch (Exception exception) when (
            exception is NullReferenceException || exception is MissingReferenceException)
        {
            // Gameplay singletons are uninitialized outside a running game scene (for example, in tests).
            return null;
        }
    }

    private static bool IsUnityAlive(UnityEngine.Object value)
    {
        if (ReferenceEquals(value, null))
            return false;

        try
        {
            // Unity's overloaded null check also recognises a destroyed native object. Outside
            // Unity (unit-test host) it can throw instead, where a non-null managed reference is
            // the only liveness answer available.
            return value != null;
        }
        catch (NullReferenceException)
        {
            return true;
        }
    }
}
