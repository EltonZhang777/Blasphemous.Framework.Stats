using Blasphemous.ModdingAPI;
using Blasphemous.Framework.Stats.Extensions;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Framework.Inventory;
using Framework.FrameworkCore.Attributes.Logic;
using Framework.Managers;
using Gameplay.GameControllers.AlliedCherub;
using Gameplay.GameControllers.AlliedCherub.AI;
using Gameplay.GameControllers.Bosses.Quirce.Attack;
using Gameplay.GameControllers.Enemies.BellGhost;
using Gameplay.GameControllers.Enemies.Projectiles;
using Gameplay.GameControllers.Entities;
using Gameplay.GameControllers.Entities.Guardian;
using Gameplay.GameControllers.Entities.Guardian.AI;
using Gameplay.GameControllers.Environment.AreaEffects;
using Gameplay.GameControllers.Effects.Player.Protection;
using Gameplay.GameControllers.Entities.MiriamPortal;
using Gameplay.GameControllers.Entities.MiriamPortal.AI;
using Gameplay.GameControllers.Penitent;
using Gameplay.GameControllers.Penitent.Abilities;
using Gameplay.GameControllers.Penitent.Attack;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Tools.Items;
using UnityEngine;
using GameAttribute = Framework.FrameworkCore.Attributes.Logic.Attribute;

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
            AreaWidth = attack.areaWidth,
            MaxRange = attack.maxRange,
            CanBeParried = attack.canBeParried,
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
        if (overrides.AreaWidth.HasValue)
            attack.areaWidth = overrides.AreaWidth.Value;
        if (overrides.MaxRange.HasValue)
            attack.maxRange = overrides.MaxRange.Value;
        if (overrides.CanBeParried.HasValue)
            attack.canBeParried = overrides.CanBeParried.Value;

        // Legacy PR07 route pinned the attack strength to 1 and rebuilt the modded hit from the
        // existing hit data. Both writes are transient and restored after the shot.
        if (!overrides.PreserveNativeHit)
        {
            attack.SetDamageStrength(1f);
            if (overrides.HitData != null)
                attack.CreateLorquianaModdedHit(overrides.HitData);
        }
    }

    /// <inheritdoc/>
    public void RestorePR07MultishotController(object controller, PR07MultishotControllerState original)
    {
        BossInstantProjectileAttack attack = (BossInstantProjectileAttack)controller;
        attack.slowTimeDuration = original.SlowTimeDuration;
        attack.shotSound = original.ShotSound;
        attack.areaWidth = original.AreaWidth;
        attack.maxRange = original.MaxRange;
        attack.canBeParried = original.CanBeParried;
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
    public bool IsPR09GeneratedAreaAlive(object generatedOwner)
    {
        return generatedOwner is BossSpawnedAreaAttack area
            && IsUnityAlive(area);
    }

    /// <inheritdoc/>
    public PR09GeneratedAreaState ReadPR09GeneratedAreaState(object generatedOwner)
    {
        BossSpawnedAreaAttack area = (BossSpawnedAreaAttack)generatedOwner;
        return new PR09GeneratedAreaState
        {
            Damage = area.DamageAmount,
            TimeBetweenTicks = area.timeBetweenTicks,
            LoopSeconds = area.loopSeconds,
            Unavoidable = area.unavoidable,
        };
    }

    /// <inheritdoc/>
    public void WritePR09GeneratedAreaState(
        object generatedOwner,
        PR09GeneratedAreaState state,
        PR09GeneratedAreaFields fields)
    {
        BossSpawnedAreaAttack area = (BossSpawnedAreaAttack)generatedOwner;
        if ((fields & PR09GeneratedAreaFields.Damage) != 0)
            area.DamageAmount = state.Damage;
        if ((fields & PR09GeneratedAreaFields.TimeBetweenTicks) != 0)
            area.timeBetweenTicks = state.TimeBetweenTicks;
        if ((fields & PR09GeneratedAreaFields.LoopSeconds) != 0)
            area.loopSeconds = state.LoopSeconds;
        if ((fields & PR09GeneratedAreaFields.Unavoidable) != 0)
            area.unavoidable = state.Unavoidable;
    }

    /// <inheritdoc/>
    public void RestorePR09GeneratedAreaState(
        object generatedOwner,
        PR09GeneratedAreaState original,
        PR09GeneratedAreaFields fields)
    {
        WritePR09GeneratedAreaState(generatedOwner, original, fields);
    }

    /// <inheritdoc/>
    public bool IsPR08ShieldSystemAlive(object generatedOwner)
    {
        return generatedOwner is PenitentShieldSystem shieldSystem
            && IsUnityAlive(shieldSystem);
    }

    /// <inheritdoc/>
    public bool IsPR08ShieldChildAlive(object generatedOwner, int childIndex, object capturedChild)
    {
        if (childIndex < 0 || childIndex > 1 || !(capturedChild is PenitentShield child)
            || !ReferenceEquals(ResolvePR08ShieldChild(generatedOwner, childIndex), child))
        {
            return false;
        }

        return IsUnityAlive(child)
            && ResolvePR08ShieldChildIndex(generatedOwner, child) == childIndex;
    }

    /// <inheritdoc/>
    public bool TryResolvePR08ShieldChildIndex(
        object generatedOwner,
        object shieldChild,
        out int childIndex)
    {
        childIndex = -1;
        if (!(shieldChild is PenitentShield child) || !IsPr08ShieldSystemAlive(generatedOwner))
            return false;

        childIndex = ResolvePR08ShieldChildIndex(generatedOwner, child);
        return childIndex >= 0;
    }

    /// <inheritdoc/>
    public PR08ShieldSystemState ReadPR08ShieldSystemState(object generatedOwner)
    {
        PenitentShieldSystem shieldSystem = (PenitentShieldSystem)generatedOwner;
        PenitentShield first = ResolvePR08ShieldChild(generatedOwner, 0);
        PenitentShield second = ResolvePR08ShieldChild(generatedOwner, 1);
        return new PR08ShieldSystemState
        {
            Radius = shieldSystem.Radious,
            Frequency = shieldSystem.Frequency,
            FollowSpeed = shieldSystem.FollowSpeed,
            DeployTime = shieldSystem.deployTime,
            FirstShield = CapturePR08ShieldChild(first),
            SecondShield = CapturePR08ShieldChild(second),
        };
    }

    /// <inheritdoc/>
    public void WritePR08ShieldSystemState(
        object generatedOwner,
        PR08ShieldSystemState state,
        PR08ShieldSystemFields fields)
    {
        PenitentShieldSystem shieldSystem = (PenitentShieldSystem)generatedOwner;
        if ((fields & PR08ShieldSystemFields.Radius) != 0)
            shieldSystem.Radious = state.Radius;
        if ((fields & PR08ShieldSystemFields.Frequency) != 0)
            shieldSystem.Frequency = state.Frequency;
        if ((fields & PR08ShieldSystemFields.FollowSpeed) != 0)
            shieldSystem.FollowSpeed = state.FollowSpeed;
        if ((fields & PR08ShieldSystemFields.DeployTime) != 0)
            shieldSystem.deployTime = state.DeployTime;
        if ((fields & PR08ShieldSystemFields.FirstShieldStrength) != 0)
        {
            RequireLivePR08ShieldChild(generatedOwner, 0, state.FirstShield);
            ((PenitentShield)state.FirstShield.Owner).Strength = state.FirstShield.Strength;
        }
        if ((fields & PR08ShieldSystemFields.SecondShieldStrength) != 0)
        {
            RequireLivePR08ShieldChild(generatedOwner, 1, state.SecondShield);
            ((PenitentShield)state.SecondShield.Owner).Strength = state.SecondShield.Strength;
        }
    }

    /// <inheritdoc/>
    public void RestorePR08ShieldSystemState(
        object generatedOwner,
        PR08ShieldSystemState original,
        PR08ShieldSystemFields fields)
    {
        WritePR08ShieldSystemState(generatedOwner, original, fields);
    }

    private static PR08ShieldChildState CapturePR08ShieldChild(PenitentShield child)
    {
        return new PR08ShieldChildState
        {
            Owner = child,
            Strength = ReferenceEquals(child, null) ? 0f : child.Strength,
        };
    }

    private void RequireLivePR08ShieldChild(
        object generatedOwner,
        int childIndex,
        PR08ShieldChildState captured)
    {
        if (captured == null
            || !IsPR08ShieldChildAlive(generatedOwner, childIndex, captured.Owner))
        {
            throw new InvalidOperationException(
                $"PR08 shield child {childIndex} is no longer the captured live child; " +
                "the host will not write or resurrect a missing or replaced child.");
        }
    }

    private static bool IsPr08ShieldSystemAlive(object generatedOwner)
    {
        return generatedOwner is PenitentShieldSystem shieldSystem
            && IsUnityAlive(shieldSystem);
    }

    private static PenitentShield ResolvePR08ShieldChild(object generatedOwner, int childIndex)
    {
        if (childIndex < 0 || childIndex > 1 || !IsPr08ShieldSystemAlive(generatedOwner))
            return null;

        PenitentShieldSystem shieldSystem = (PenitentShieldSystem)generatedOwner;
        CircularMovingObjects moving = shieldSystem.CircularMovingObjects;
        if (!IsUnityAlive(moving) || moving.ObjectList == null
            || childIndex >= moving.ObjectList.Count)
        {
            return null;
        }

        Transform childTransform = moving.ObjectList[childIndex];
        if (!IsUnityAlive(childTransform))
            return null;

        PenitentShield child = childTransform.GetComponent<PenitentShield>();
        return IsUnityAlive(child) ? child : null;
    }

    private static int ResolvePR08ShieldChildIndex(object generatedOwner, PenitentShield child)
    {
        if (ReferenceEquals(child, null) || !IsUnityAlive(child))
            return -1;

        int match = -1;
        for (int index = 0; index < 2; index++)
        {
            if (!ReferenceEquals(ResolvePR08ShieldChild(generatedOwner, index), child))
                continue;
            if (match >= 0)
                return -1;
            match = index;
        }
        return match;
    }

    /// <inheritdoc/>
    public bool IsPR101GuardianAlive(object generatedOwner)
    {
        return generatedOwner is GuardianPrayer guardian
            && IsUnityAlive(guardian)
            && guardian.Stats != null
            && guardian.Stats.Strength != null
            && guardian.Behaviour != null;
    }

    /// <inheritdoc/>
    public bool IsPR101GuardianOwnedBy(object generatedOwner, object publishedTarget)
    {
        if (!IsPR101GuardianAlive(generatedOwner))
            return false;
        if (!(publishedTarget is Prayer prayer) || !IsUnityAlive(prayer))
            return false;
        if (!string.Equals(prayer.id, PrayerRuntimeGates.PR101Id, StringComparison.Ordinal))
            return false;

        GuardianPrayer guardian = (GuardianPrayer)generatedOwner;
        foreach (PrayerGhostGuardian effect in prayer.GetComponentsInChildren<PrayerGhostGuardian>(true))
        {
            if (!IsUnityAlive(effect))
                continue;

            GameObject instantiation = TraverseUtils.GetValue<GameObject>(
                effect,
                "GhostGuardianInstantiation",
                TraverseUtils.TraverseAccessType.Field);
            if (IsUnityAlive(instantiation)
                && guardian.transform.IsChildOf(instantiation.transform))
                return true;
        }
        return false;
    }

    /// <inheritdoc/>
    public PR101GuardianState ReadPR101GuardianState(object generatedOwner)
    {
        GuardianPrayer guardian = (GuardianPrayer)generatedOwner;
        GuardianPrayerBehaviour behaviour = guardian.Behaviour;
        return new PR101GuardianState
        {
            BaseStrength = guardian.Stats.Strength.Base,
            ActionCooldown = behaviour.ActionCooldown,
            AttackDistance = behaviour.AttackDistance,
            FollowDistanceMin = behaviour.FollowDistance.x,
            FollowDistanceMax = behaviour.FollowDistance.y,
        };
    }

    /// <inheritdoc/>
    public void WritePR101GuardianState(
        object generatedOwner,
        PR101GuardianState state,
        PR101GuardianFields fields)
    {
        GuardianPrayer guardian = (GuardianPrayer)generatedOwner;
        if ((fields & PR101GuardianFields.BaseStrength) != 0)
        {
            // Only this guardian's own base strength is written; the shared Penitent
            // DamageMultiplier used by the native hit formula stays native-owned.
            guardian.Stats.Strength.ConsoleSet(state.BaseStrength);
        }

        GuardianPrayerBehaviour behaviour = guardian.Behaviour;
        if ((fields & PR101GuardianFields.ActionCooldown) != 0)
            behaviour.ActionCooldown = state.ActionCooldown;
        if ((fields & PR101GuardianFields.AttackDistance) != 0)
            behaviour.AttackDistance = state.AttackDistance;
        if ((fields & (PR101GuardianFields.FollowDistanceMin | PR101GuardianFields.FollowDistanceMax)) != 0)
        {
            Vector2 followDistance = behaviour.FollowDistance;
            if ((fields & PR101GuardianFields.FollowDistanceMin) != 0)
                followDistance.x = state.FollowDistanceMin;
            if ((fields & PR101GuardianFields.FollowDistanceMax) != 0)
                followDistance.y = state.FollowDistanceMax;
            behaviour.FollowDistance = followDistance;
        }
    }

    /// <inheritdoc/>
    public void RestorePR101GuardianState(
        object generatedOwner,
        PR101GuardianState original,
        PR101GuardianFields fields)
    {
        WritePR101GuardianState(generatedOwner, original, fields);
    }

    /// <inheritdoc/>
    public PR201PlacementState ReadPR201PlacementState(object prayerTarget)
    {
        PrayerMiriam prayer = (PrayerMiriam)prayerTarget;
        return new PR201PlacementState
        {
            VerticalOffset = prayer.vOffset,
            HorizontalOffset = prayer.hOffest,
        };
    }

    /// <inheritdoc/>
    public void WritePR201PlacementState(
        object prayerTarget,
        PR201PlacementState state,
        PR201PlacementFields fields)
    {
        PrayerMiriam prayer = (PrayerMiriam)prayerTarget;
        if ((fields & PR201PlacementFields.VerticalOffset) != 0)
            prayer.vOffset = state.VerticalOffset;
        if ((fields & PR201PlacementFields.HorizontalOffset) != 0)
            prayer.hOffest = state.HorizontalOffset;
    }

    /// <inheritdoc/>
    public void RestorePR201PlacementState(
        object prayerTarget,
        PR201PlacementState original,
        PR201PlacementFields fields)
    {
        WritePR201PlacementState(prayerTarget, original, fields);
    }

    /// <inheritdoc/>
    public bool IsPR201PortalAlive(object generatedOwner)
    {
        if (!(generatedOwner is MiriamPortalPrayer portal)
            || !IsUnityAlive(portal)
            || !IsUnityAlive(portal.Behaviour))
        {
            return false;
        }
        MiriamPortalPrayerBehaviour behaviour = portal.Behaviour;
        return IsUnityAlive(behaviour.Pillar);
    }

    /// <inheritdoc/>
    public PR201PortalState ReadPR201PortalState(object generatedOwner)
    {
        MiriamPortalPrayer portal = (MiriamPortalPrayer)generatedOwner;
        BossAreaSummonAttack pillar = portal.Behaviour.Pillar;
        return new PR201PortalState
        {
            BaseStrength = portal.Stats.Strength.Base,
            DamageFactor = PrayerRuntimeGates.PR201NativeDamageFactor,
            AreaCount = pillar.totalAreas,
            AreaDuration = pillar.seconds,
            AreaSpacing = pillar.distanceBetweenAreas,
        };
    }

    /// <inheritdoc/>
    public void WritePR201PortalState(
        object generatedOwner,
        PR201PortalState state,
        PR201PortalFields fields)
    {
        MiriamPortalPrayer portal = (MiriamPortalPrayer)generatedOwner;
        BossAreaSummonAttack pillar = portal.Behaviour.Pillar;
        if ((fields & PR201PortalFields.BaseStrength) != 0)
            portal.Stats.Strength.ConsoleSet(state.BaseStrength);
        if ((fields & PR201PortalFields.AreaCount) != 0)
            pillar.totalAreas = state.AreaCount;
        if ((fields & PR201PortalFields.AreaDuration) != 0)
            pillar.seconds = state.AreaDuration;
        if ((fields & PR201PortalFields.AreaSpacing) != 0)
            pillar.distanceBetweenAreas = state.AreaSpacing;
        // The native hit factor is a literal consumed by CreateHit, not a field on the portal.
        // Its attributed mask is recorded by the ledger; the Harmony helper reads the override.
    }

    /// <inheritdoc/>
    public void RestorePR201PortalState(
        object generatedOwner,
        PR201PortalState original,
        PR201PortalFields fields)
    {
        WritePR201PortalState(generatedOwner, original, fields);
    }

    /// <inheritdoc/>
    public bool IsPR15ToxicCloudEffectAlive(object effect)
    {
        return effect is ToxicCloudEffect toxicCloudEffect
            && IsUnityAlive(toxicCloudEffect);
    }

    /// <inheritdoc/>
    public bool IsPR15ToxicCloudEffectOwnedBy(object effect, object itemTarget)
    {
        if (!(effect is ToxicCloudEffect toxicCloudEffect)
            || !IsUnityAlive(toxicCloudEffect)
            || !(itemTarget is Prayer prayer)
            || !IsUnityAlive(prayer))
        {
            return false;
        }

        // Native ObjectEffect.Awake resolves the Prayer on this same GameObject. Parent lookup
        // would incorrectly adopt an effect from another item or a nested unrelated component.
        Prayer owner = toxicCloudEffect.GetComponent<Prayer>();
        return ReferenceEquals(owner, prayer);
    }

    /// <inheritdoc/>
    public bool TryReadPR15ToxicCloudEffectState(
        object effect,
        out PR15ToxicCloudEffectState state,
        out string diagnostic)
    {
        state = null;
        diagnostic = null;

        if (!(effect is ToxicCloudEffect native) || !IsUnityAlive(native))
        {
            diagnostic = "the effect handle is not a live native ToxicCloudEffect component.";
            return false;
        }

        float damageAmount = native.DamageAmount;
        float instantiationLapse = native.InstantiateLapse;
        Vector2 offset = native.OffsetInstantiationPosition;
        if (!IsFiniteNativeValue(damageAmount)
            || !IsFiniteNativeValue(instantiationLapse)
            || !IsFiniteNativeValue(offset.x)
            || !IsFiniteNativeValue(offset.y))
        {
            diagnostic =
                "the native ToxicCloudEffect contains a non-finite damage, interval, or offset value; " +
                "the structurally invalid state was not captured or written.";
            return false;
        }

        state = new PR15ToxicCloudEffectState
        {
            DamageAmount = damageAmount,
            InstantiationLapse = instantiationLapse,
            OffsetX = offset.x,
            OffsetY = offset.y,
        };
        return true;
    }

    /// <inheritdoc/>
    public void WritePR15ToxicCloudEffectState(
        object effect,
        PR15ToxicCloudEffectState state,
        PR15ToxicCloudEffectFields fields)
    {
        ToxicCloudEffect native = (ToxicCloudEffect)effect;
        if ((fields & PR15ToxicCloudEffectFields.EffectDamage) != 0)
            native.DamageAmount = state.DamageAmount;
        if ((fields & PR15ToxicCloudEffectFields.InstantiationInterval) != 0)
            native.InstantiateLapse = state.InstantiationLapse;
        if ((fields & (PR15ToxicCloudEffectFields.SpawnOffsetX | PR15ToxicCloudEffectFields.SpawnOffsetY)) != 0)
            native.OffsetInstantiationPosition = new Vector2(state.OffsetX, state.OffsetY);
    }

    /// <inheritdoc/>
    public void RestorePR15ToxicCloudEffectState(
        object effect,
        PR15ToxicCloudEffectState original,
        PR15ToxicCloudEffectFields fields)
    {
        WritePR15ToxicCloudEffectState(effect, original, fields);
    }

    /// <inheritdoc/>
    public bool TryResolvePR15GeneratedCloud(
        object effect,
        out object generatedCloud,
        out string diagnostic)
    {
        generatedCloud = null;
        diagnostic = null;

        if (!(effect is ToxicCloudEffect native) || !IsUnityAlive(native))
        {
            diagnostic = "the effect handle is not a live native ToxicCloudEffect component.";
            return false;
        }

        try
        {
            generatedCloud = TraverseUtils.GetValue<PoisonAreaEffect>(
                native,
                "PoisonAreaEffect",
                TraverseUtils.TraverseAccessType.Property);
            return true;
        }
        catch (Exception exception)
        {
            // Reflection is a structural boundary: a missing, ambiguous, or dynamic native
            // property must be diagnosed rather than allowed to escape an update hook.
            diagnostic =
                "the native generated-cloud property could not be resolved: " +
                $"{exception.GetType().Name}: {exception.Message}";
            return false;
        }
    }

    /// <inheritdoc/>
    public bool IsPR15GeneratedCloudAlive(object generatedCloud)
    {
        return generatedCloud is PoisonAreaEffect cloud && IsUnityAlive(cloud);
    }

    /// <inheritdoc/>
    public bool TryReadPR15GeneratedCloudState(
        object generatedCloud,
        out PR15GeneratedCloudState state,
        out string diagnostic)
    {
        state = null;
        diagnostic = null;

        if (!(generatedCloud is PoisonAreaEffect cloud) || !IsUnityAlive(cloud))
        {
            diagnostic = "the generated handle is not a live native PoisonAreaEffect cloud.";
            return false;
        }

        float effectLapse = cloud.EffectLapse;
        if (!IsFiniteNativeValue(effectLapse))
        {
            diagnostic =
                "the generated PoisonAreaEffect contains a non-finite EffectLapse; the structurally " +
                "invalid cloud state was not captured or written.";
            return false;
        }

        state = new PR15GeneratedCloudState { EffectLapse = effectLapse };
        return true;
    }

    /// <inheritdoc/>
    public void WritePR15GeneratedCloudState(
        object generatedCloud,
        PR15GeneratedCloudState state,
        PR15GeneratedCloudFields fields)
    {
        PoisonAreaEffect cloud = (PoisonAreaEffect)generatedCloud;
        if ((fields & PR15GeneratedCloudFields.TickLapse) != 0)
            cloud.EffectLapse = state.EffectLapse;
    }

    /// <inheritdoc/>
    public void RestorePR15GeneratedCloudState(
        object generatedCloud,
        PR15GeneratedCloudState original,
        PR15GeneratedCloudFields fields)
    {
        WritePR15GeneratedCloudState(generatedCloud, original, fields);
    }

    /// <inheritdoc/>
    public bool IsPR05CherubSystemAlive(object generatedOwner)
    {
        return generatedOwner is AlliedCherubSystem cherubSystem
            && IsUnityAlive(cherubSystem);
    }

    /// <inheritdoc/>
    public bool IsPR05CherubChildAlive(
        object generatedOwner,
        int childIndex,
        object capturedChild)
    {
        if (childIndex < 0 || childIndex >= PrayerRuntimeGates.PR05CherubSlotCount
            || !(generatedOwner is AlliedCherubSystem cherubSystem)
            || !IsUnityAlive(cherubSystem)
            || !(capturedChild is AlliedCherubBehaviour child)
            || !IsUnityAlive(child))
        {
            return false;
        }

        AlliedCherub cherub = ResolvePR05Cherub(child);
        if (!IsUnityAlive(cherub)
            || !ReferenceEquals(cherub.CherubSystem, cherubSystem)
            || !ReferenceEquals(cherub.Behaviour, child))
        {
            return false;
        }

        return ResolvePR05CherubSlotIndex(cherubSystem, cherub) == childIndex;
    }

    /// <inheritdoc/>
    public bool TryResolvePR05CherubChildIndex(
        object generatedOwner,
        object cherubChild,
        out int childIndex)
    {
        childIndex = -1;
        if (!(generatedOwner is AlliedCherubSystem cherubSystem)
            || !IsUnityAlive(cherubSystem)
            || !(cherubChild is AlliedCherubBehaviour child)
            || !IsUnityAlive(child))
        {
            return false;
        }

        AlliedCherub cherub = ResolvePR05Cherub(child);
        if (!IsUnityAlive(cherub) || !ReferenceEquals(cherub.CherubSystem, cherubSystem))
            return false;

        childIndex = ResolvePR05CherubSlotIndex(cherubSystem, cherub);
        return childIndex >= 0;
    }

    /// <inheritdoc/>
    public bool TryResolvePR05CherubSystem(object cherubChild, out object generatedOwner)
    {
        generatedOwner = null;
        if (!(cherubChild is AlliedCherubBehaviour child) || !IsUnityAlive(child))
            return false;

        AlliedCherub cherub = ResolvePR05Cherub(child);
        if (!IsUnityAlive(cherub))
            return false;

        AlliedCherubSystem cherubSystem = cherub.CherubSystem;
        if (!IsUnityAlive(cherubSystem))
            return false;

        generatedOwner = cherubSystem;
        return true;
    }

    /// <inheritdoc/>
    public PR05CherubSystemState ReadPR05CherubSystemState(object generatedOwner)
    {
        AlliedCherubSystem cherubSystem = (AlliedCherubSystem)generatedOwner;
        var state = new PR05CherubSystemState
        {
            MinDistanceAttack = cherubSystem.MinDistanceAttack,
            CheckEnemyLapse = cherubSystem.CheckEnemyLapse,
        };

        if (cherubSystem.AvailableCherubs == null)
            return state;

        foreach (AlliedCherub cherub in cherubSystem.AvailableCherubs)
        {
            if (!IsUnityAlive(cherub) || cherub.Behaviour == null)
                continue;

            int slotIndex = ResolvePR05CherubSlotIndex(cherubSystem, cherub);
            if (slotIndex < 0)
                continue;

            state.Children[slotIndex] = new PR05CherubChildState
            {
                Owner = cherub.Behaviour,
                BaseDamage = cherub.Behaviour.cherubBaseDamage,
            };
        }

        return state;
    }

    /// <inheritdoc/>
    public void WritePR05CherubSystemState(
        object generatedOwner,
        PR05CherubSystemState state,
        PR05CherubSystemFields fields)
    {
        AlliedCherubSystem cherubSystem = (AlliedCherubSystem)generatedOwner;
        if ((fields & PR05CherubSystemFields.MinDistanceAttack) != 0)
            cherubSystem.MinDistanceAttack = state.MinDistanceAttack;
        if ((fields & PR05CherubSystemFields.CheckEnemyLapse) != 0)
            cherubSystem.CheckEnemyLapse = state.CheckEnemyLapse;

        for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
        {
            if ((fields & PR05CherubFields.ChildBit(i)) == 0)
                continue;

            RequireLivePR05CherubChild(cherubSystem, i, state.Children[i]);
            ((AlliedCherubBehaviour)state.Children[i].Owner).cherubBaseDamage =
                state.Children[i].BaseDamage;
        }
    }

    /// <inheritdoc/>
    public void RestorePR05CherubSystemState(
        object generatedOwner,
        PR05CherubSystemState original,
        PR05CherubSystemFields fields)
    {
        WritePR05CherubSystemState(generatedOwner, original, fields);
    }

    private static AlliedCherub ResolvePR05Cherub(AlliedCherubBehaviour child)
    {
        // AlliedCherub and AlliedCherubBehaviour live on the same prefab root. GetComponent
        // still resolves a cherub whose GameObject is inactive because it was stored after a shot.
        AlliedCherub cherub = child.GetComponent<AlliedCherub>();
        return IsUnityAlive(cherub) ? cherub : null;
    }

    private static int ResolvePR05CherubSlotIndex(
        AlliedCherubSystem cherubSystem,
        AlliedCherub cherub)
    {
        if (cherubSystem.AlliedCherubs == null || cherub == null)
            return -1;

        int match = -1;
        int count = Math.Min(
            PrayerRuntimeGates.PR05CherubSlotCount,
            cherubSystem.AlliedCherubs.Length);
        for (int i = 0; i < count; i++)
        {
            if (cherubSystem.AlliedCherubs[i].Offset != cherub.FlyingOffset)
                continue;
            if (match >= 0)
                return -1;
            match = i;
        }
        return match;
    }

    private void RequireLivePR05CherubChild(
        AlliedCherubSystem cherubSystem,
        int childIndex,
        PR05CherubChildState captured)
    {
        if (captured == null
            || !IsPR05CherubChildAlive(cherubSystem, childIndex, captured.Owner))
        {
            throw new InvalidOperationException(
                $"PR05 cherub child {childIndex} is no longer the captured live child; " +
                "the host will not write or resurrect a missing or replaced child.");
        }
    }

    /// <inheritdoc/>
    public bool IsPR203TrapLoopAlive(object loopOwner)
    {
        return loopOwner is PR203ElmFireLoopEffect effect
            && IsUnityAlive(effect);
    }

    /// <inheritdoc/>
    public bool IsPR203TrapLoopOwnedBy(object loopOwner, object itemTarget)
    {
        if (!(loopOwner is PR203ElmFireLoopEffect effect) || !(itemTarget is Prayer prayer))
            return false;
        if (!IsUnityAlive(effect) || !IsUnityAlive(prayer))
            return false;

        return ReferenceEquals(effect.GetComponentInParent<Prayer>(), prayer);
    }

    /// <inheritdoc/>
    public PR203TrapLoopState ReadPR203TrapLoopState(object loopOwner)
    {
        PR203ElmFireLoopEffect effect = (PR203ElmFireLoopEffect)loopOwner;
        return new PR203TrapLoopState
        {
            NumPulses = effect.NumPulses,
            WaitTimeToShowEachTrap = effect.WaitTimeToShowEachTrap,
            LightningChargeLapse = effect.LightningChargeLapse,
            WaitTimeBetweenPulses = effect.WaitTimeBetweenPulses,
            WaitTimeToHideEachTrap = effect.WaitTimeToHideEachTrap,
            BaseLightningDamage = effect.BaseLightningDamage,
            EffectTimeToPulsesRatio = TraverseUtils.GetValue<float>(
                effect,
                "effectTimeToPulsesRatio",
                TraverseUtils.TraverseAccessType.Field),
        };
    }

    /// <inheritdoc/>
    public void WritePR203TrapLoopState(
        object loopOwner,
        PR203TrapLoopState state,
        PR203TrapLoopFields fields)
    {
        PR203ElmFireLoopEffect effect = (PR203ElmFireLoopEffect)loopOwner;
        if ((fields & PR203TrapLoopFields.NumPulses) != 0)
            effect.NumPulses = state.NumPulses;
        if ((fields & PR203TrapLoopFields.WaitTimeToShowEachTrap) != 0)
            effect.WaitTimeToShowEachTrap = state.WaitTimeToShowEachTrap;
        if ((fields & PR203TrapLoopFields.LightningChargeLapse) != 0)
            effect.LightningChargeLapse = state.LightningChargeLapse;
        if ((fields & PR203TrapLoopFields.WaitTimeBetweenPulses) != 0)
            effect.WaitTimeBetweenPulses = state.WaitTimeBetweenPulses;
        if ((fields & PR203TrapLoopFields.WaitTimeToHideEachTrap) != 0)
            effect.WaitTimeToHideEachTrap = state.WaitTimeToHideEachTrap;
        if ((fields & PR203TrapLoopFields.BaseLightningDamage) != 0)
            effect.BaseLightningDamage = state.BaseLightningDamage;
        if ((fields & PR203TrapLoopFields.EffectTimeToPulsesRatio) != 0)
        {
            // The native coefficient is a readonly instance field; only its value is replaced
            // for this component instance. The field declaration and the fixed trap count are
            // never changed.
            TraverseUtils.SetValue(
                ref effect,
                "effectTimeToPulsesRatio",
                state.EffectTimeToPulsesRatio,
                TraverseUtils.TraverseAccessType.Field);
        }
    }

    /// <inheritdoc/>
    public void RestorePR203TrapLoopState(
        object loopOwner,
        PR203TrapLoopState original,
        PR203TrapLoopFields fields)
    {
        WritePR203TrapLoopState(loopOwner, original, fields);
    }

    /// <inheritdoc/>
    public bool IsPR03BeamAreaAlive(object generatedOwner)
    {
        return generatedOwner is BossSpawnedAreaAttack area
            && IsUnityAlive(area);
    }

    /// <inheritdoc/>
    public PR03BeamAreaState ReadPR03BeamAreaState(object generatedOwner)
    {
        BossSpawnedAreaAttack area = (BossSpawnedAreaAttack)generatedOwner;
        return new PR03BeamAreaState
        {
            TimeBetweenTicks = area.timeBetweenTicks,
            LoopSeconds = area.loopSeconds,
            Unavoidable = area.unavoidable,
            GroundDetectionRange = area.RangeGroundDetection,
        };
    }

    /// <inheritdoc/>
    public void WritePR03BeamAreaState(
        object generatedOwner,
        PR03BeamAreaState state,
        PR03BeamAreaFields fields)
    {
        BossSpawnedAreaAttack area = (BossSpawnedAreaAttack)generatedOwner;
        if ((fields & PR03BeamAreaFields.TimeBetweenTicks) != 0)
            area.timeBetweenTicks = state.TimeBetweenTicks;
        if ((fields & PR03BeamAreaFields.LoopSeconds) != 0)
            area.loopSeconds = state.LoopSeconds;
        if ((fields & PR03BeamAreaFields.Unavoidable) != 0)
            area.unavoidable = state.Unavoidable;
        if ((fields & PR03BeamAreaFields.GroundDetectionRange) != 0)
            area.RangeGroundDetection = state.GroundDetectionRange;
    }

    /// <inheritdoc/>
    public void RestorePR03BeamAreaState(
        object generatedOwner,
        PR03BeamAreaState original,
        PR03BeamAreaFields fields)
    {
        WritePR03BeamAreaState(generatedOwner, original, fields);
    }

    /// <inheritdoc/>
    public bool IsPR14ProjectileAlive(object generatedOwner)
    {
        return generatedOwner is CrawlerProjectile projectile
            && IsUnityAlive(projectile)
            && IsUnityAlive(projectile.GetComponent<ProjectileWeapon>());
    }

    /// <inheritdoc/>
    public PR14ProjectileState ReadPR14ProjectileState(object generatedOwner)
    {
        CrawlerProjectile projectile = (CrawlerProjectile)generatedOwner;
        // The weapon lives on the projectile root (the hit route uses the same lookup). A direct
        // GetComponent also reaches a pooled object's components while its GameObject is inactive;
        // child-only searches skip inactive objects and would misdiagnose a pooled orb as lost.
        ProjectileWeapon weapon = projectile.GetComponent<ProjectileWeapon>();
        return new PR14ProjectileState
        {
            MultiHit = weapon.multiHit,
            HitCount = weapon.numberOfHits,
            Lifetime = projectile.timeToLive,
            Unavoidable = weapon.unavoidable,
            AccelerationX = projectile.acceleration.x,
            AccelerationY = projectile.acceleration.y,
        };
    }

    /// <inheritdoc/>
    public float ReadPR14ProjectileSpeed(object generatedOwner)
    {
        CrawlerProjectile projectile = (CrawlerProjectile)generatedOwner;
        return projectile.velocity.magnitude;
    }

    /// <inheritdoc/>
    public void ReadPR14ProjectileDirection(
        object generatedOwner,
        out float directionX,
        out float directionY)
    {
        CrawlerProjectile projectile = (CrawlerProjectile)generatedOwner;
        Vector2 velocity = projectile.velocity;
        if (velocity.sqrMagnitude > 0f)
        {
            Vector2 direction = velocity.normalized;
            directionX = direction.x;
            directionY = direction.y;
            return;
        }

        // Native Init assigns a zero velocity for zero speed. Shipped PR14 launches are horizontal
        // and non-zero, so this fallback only covers an uninitialized or otherwise unattributable
        // velocity without erasing an already captured direction.
        directionX = 1f;
        directionY = 0f;
    }

    /// <inheritdoc/>
    public void WritePR14ProjectileState(
        object generatedOwner,
        PR14ProjectileState state,
        PR14ProjectileFields fields)
    {
        CrawlerProjectile projectile = (CrawlerProjectile)generatedOwner;
        ProjectileWeapon weapon = projectile.GetComponent<ProjectileWeapon>();
        if ((fields & PR14ProjectileFields.ProjectileSpeed) != 0)
        {
            Vector2 direction = new Vector2(state.DirectionX, state.DirectionY);
            direction = direction.sqrMagnitude > 0f ? direction.normalized : Vector2.right;
            projectile.velocity = direction * state.ProjectileSpeed;
        }
        if ((fields & PR14ProjectileFields.MultiHit) != 0)
            weapon.multiHit = state.MultiHit;
        if ((fields & PR14ProjectileFields.HitCount) != 0)
            weapon.numberOfHits = state.HitCount;
        if ((fields & PR14ProjectileFields.Lifetime) != 0)
            projectile.timeToLive = state.Lifetime;
        if ((fields & PR14ProjectileFields.Unavoidable) != 0)
            weapon.unavoidable = state.Unavoidable;
        if ((fields & PR14ProjectileFields.AccelerationX) != 0)
            projectile.acceleration.x = state.AccelerationX;
        if ((fields & PR14ProjectileFields.AccelerationY) != 0)
            projectile.acceleration.y = state.AccelerationY;
    }

    /// <inheritdoc/>
    public void RestorePR14ProjectileState(
        object generatedOwner,
        PR14ProjectileState original,
        PR14ProjectileFields fields)
    {
        WritePR14ProjectileState(generatedOwner, original, fields);
    }

    /// <inheritdoc/>
    public bool IsTrackedPrayerEffect(object effect)
    {
        return effect is ObjectEffect nativeEffect
            && TrackedEffectHostRegistry<ObjectEffect>.IsTracked(nativeEffect);
    }

    /// <inheritdoc/>
    public string GetEffectOwnerPrayerId(object effect)
    {
        if (!(effect is Component component))
            return null;

        Prayer prayer = component.GetComponentInParent<Prayer>();
        return prayer != null ? prayer.id : null;
    }

    /// <inheritdoc/>
    public bool TryCapturePrayerEffectContribution(
        object effect,
        out PrayerEffectContribution contribution,
        out string diagnostic)
    {
        contribution = null;
        diagnostic = null;
        try
        {
            if (IsTrackedPrayerEffect(effect))
            {
                diagnostic =
                    $"Prayer effect residue for `{DescribeEffect(effect)}`: the effect is a tracked " +
                    "external host and is never captured by the framework; runtime result is pending.";
                return false;
            }
            if (!(effect is ObjectEffect nativeEffect))
            {
                diagnostic =
                    $"Prayer effect residue for `{DescribeEffect(effect)}`: the handle is not a native " +
                    "ObjectEffect; no contribution can be established and runtime result is pending.";
                return false;
            }

            Type effectType = nativeEffect.GetType();
            if (effectType == typeof(ObjectEffect_Stat))
                return TryCaptureStat(nativeEffect, out contribution, out diagnostic);
            if (effectType == typeof(HeavyAttackPrayerEffect))
                return TryCaptureHeavy((HeavyAttackPrayerEffect)nativeEffect, out contribution, out diagnostic);
            if (effectType == typeof(ItemTemporalEffect))
                return TryCaptureTemporal((ItemTemporalEffect)nativeEffect, out contribution, out diagnostic);

            if (nativeEffect is ObjectEffect_Stat || nativeEffect is ItemTemporalEffect)
            {
                diagnostic =
                    $"Prayer effect residue for `{DescribeEffect(nativeEffect)}`: effect subtype " +
                    $"`{effectType.FullName}` is not a supported recorded-stat, temporal, or PR10 heavy " +
                    "contribution; nothing is guessed and runtime result is pending.";
                return false;
            }

            // Other native effect families do not own the shared raw-attribute, temporal, or PR10
            // heavy state reconciled here. Their native apply/remove lifecycle stays untouched.
            contribution = EmptyContribution(effectType.Name);
            return true;
        }
        catch (Exception exception)
        {
            contribution = null;
            diagnostic =
                $"Prayer effect residue for `{DescribeEffect(effect)}` could not be captured: " +
                $"{exception.GetType().Name}: {exception.Message}; nothing was changed and runtime " +
                "result is pending.";
            return false;
        }
    }

    /// <inheritdoc/>
    public bool TryRestorePrayerEffectContributionPart(
        object effect,
        PrayerEffectContribution contribution,
        PrayerEffectRestorationPart part,
        out string diagnostic)
    {
        diagnostic = null;
        try
        {
            if (contribution == null)
            {
                diagnostic = "Prayer effect residue restoration has no recorded contribution.";
                return false;
            }
            if ((contribution.Parts & part) == 0)
            {
                diagnostic =
                    $"Prayer effect `{DescribeEffect(effect)}` has no recorded `{part}` contribution " +
                    "to restore; nothing was changed and runtime result is pending.";
                return false;
            }
            if (IsTrackedPrayerEffect(effect))
            {
                diagnostic =
                    $"Prayer effect residue for `{DescribeEffect(effect)}`: the effect became a tracked " +
                    "external host and is never restored by the framework; runtime result is pending.";
                return false;
            }

            switch (part)
            {
                case PrayerEffectRestorationPart.RawBonus:
                    return TryRestoreRawBonus(contribution, out diagnostic);
                case PrayerEffectRestorationPart.FervourCollection:
                case PrayerEffectRestorationPart.Invulnerability:
                case PrayerEffectRestorationPart.AttackLevel:
                case PrayerEffectRestorationPart.AttackColor:
                case PrayerEffectRestorationPart.GuiltDrop:
                case PrayerEffectRestorationPart.SwordEquip:
                    return TryRestoreTemporalPart(effect, contribution, part, out diagnostic);
                case PrayerEffectRestorationPart.HeavyAttackFlag:
                case PrayerEffectRestorationPart.HeavyAttackLevel:
                    return TryRestoreHeavyPart(effect, contribution, part, out diagnostic);
                default:
                    diagnostic =
                        $"Prayer effect `{DescribeEffect(effect)}` has unsupported recorded restoration " +
                        $"part `{part}`; nothing was changed and runtime result is pending.";
                    return false;
            }
        }
        catch (Exception exception)
        {
            diagnostic =
                $"Prayer effect residue for `{DescribeEffect(effect)}` could not restore `{part}`: " +
                $"{exception.GetType().Name}: {exception.Message}; runtime result is pending.";
            return false;
        }
    }

    private bool TryCaptureStat(
        ObjectEffect effect,
        out PrayerEffectContribution contribution,
        out string diagnostic)
    {
        contribution = null;
        diagnostic = null;
        ObjectEffect_Stat stat = (ObjectEffect_Stat)effect;
        if (stat.effectMode == ObjectEffect_Stat.EffectMode.Current)
        {
            if (stat.IsApplied)
            {
                diagnostic =
                    $"Prayer effect residue for `{DescribeEffect(effect)}`: Current-mode resource " +
                    "mutations are not reversible recorded raw bonuses (consumed heals and rewards stay " +
                    "consumed); nothing is subtracted and runtime result is pending.";
                return false;
            }
            contribution = EmptyContribution(nameof(ObjectEffect_Stat));
            return true;
        }
        if (stat.effectMode != ObjectEffect_Stat.EffectMode.Bonus)
        {
            diagnostic =
                $"Prayer effect residue for `{DescribeEffect(effect)}`: unsupported stat effect mode " +
                $"`{stat.effectMode}`; nothing was changed and runtime result is pending.";
            return false;
        }

        bool applied = stat.IsApplied;
        RawBonus bonus = TraverseUtils.GetValue<RawBonus>(
            effect, "bonus", TraverseUtils.TraverseAccessType.Field);
        if (!applied && bonus == null)
        {
            contribution = EmptyContribution(nameof(ObjectEffect_Stat));
            return true;
        }
        if (!TryGetLivePenitentStats(out Penitent penitent, out diagnostic))
            return false;

        GameAttribute attribute = penitent.Stats.GetByType(stat.statType);
        if (attribute == null)
        {
            diagnostic =
                $"Prayer effect residue for `{DescribeEffect(effect)}`: the native attribute " +
                $"`{stat.statType}` is unreachable, so the exact raw-bonus contribution cannot be " +
                "established; nothing was changed and runtime result is pending.";
            return false;
        }

        bool present = bonus != null && ContainsExact(attribute, bonus);
        if (!applied && !present)
        {
            contribution = EmptyContribution(nameof(ObjectEffect_Stat));
            return true;
        }
        if (applied && !present)
        {
            diagnostic =
                $"Prayer effect residue for `{DescribeEffect(effect)}`: the effect is applied but its " +
                "exact native RawBonus reference is not present on the attribute; the contribution " +
                "cannot be established and runtime result is pending.";
            return false;
        }

        contribution = new PrayerEffectContribution
        {
            Kind = nameof(ObjectEffect_Stat),
            Parts = PrayerEffectRestorationPart.RawBonus,
            Attribute = attribute,
            RawBonus = bonus,
        };
        return true;
    }

    private bool TryCaptureHeavy(
        HeavyAttackPrayerEffect effect,
        out PrayerEffectContribution contribution,
        out string diagnostic)
    {
        contribution = null;
        diagnostic = null;
        if (effect.effectMode != ObjectEffect_Stat.EffectMode.Bonus)
        {
            diagnostic =
                $"Prayer effect residue for `{DescribeEffect(effect)}`: heavy Prayer effect mode " +
                $"`{effect.effectMode}` is not a supported recorded raw-bonus contribution; nothing " +
                "was changed and runtime result is pending.";
            return false;
        }
        if (!TryGetLivePenitent(out Penitent penitent, out PenitentAttack controller, out diagnostic))
            return false;

        int previousLevel = TraverseUtils.GetValue<int>(
            effect, "prevLevel", TraverseUtils.TraverseAccessType.Field);
        RawBonus bonus = TraverseUtils.GetValue<RawBonus>(
            effect, "bonus", TraverseUtils.TraverseAccessType.Field);
        GameAttribute attribute = penitent.Stats != null
            ? penitent.Stats.GetByType(effect.statType)
            : null;
        bool bonusPresent = bonus != null && attribute != null && ContainsExact(attribute, bonus);
        bool applied = effect.IsApplied;
        bool flagResidue = controller.IsHeavyAttackPrayerEquipped;
        bool levelResidue = IsValidAttackLevel(previousLevel)
            && previousLevel != 2
            && controller.CurrentLevel == 2;

        if (applied)
        {
            if (!IsValidAttackLevel(previousLevel))
            {
                diagnostic =
                    $"Prayer effect residue for `{DescribeEffect(effect)}`: the recorded previous attack " +
                    $"level `{previousLevel}` is invalid, so the heavy contribution cannot be established; " +
                    "nothing was changed and runtime result is pending.";
                return false;
            }
            if (!bonusPresent)
            {
                diagnostic =
                    $"Prayer effect residue for `{DescribeEffect(effect)}`: the applied heavy effect's " +
                    "exact native RawBonus reference is missing or unreachable; the contribution cannot " +
                    "be established and runtime result is pending.";
                return false;
            }

            contribution = new PrayerEffectContribution
            {
                Kind = nameof(HeavyAttackPrayerEffect),
                Parts = PrayerEffectRestorationPart.RawBonus
                    | PrayerEffectRestorationPart.HeavyAttackFlag
                    | PrayerEffectRestorationPart.HeavyAttackLevel,
                Attribute = attribute,
                RawBonus = bonus,
                Controller = controller,
                PreviousAttackLevel = previousLevel,
            };
        }
        else
        {
            if (bonus != null && attribute == null)
            {
                diagnostic =
                    $"Prayer effect residue for `{DescribeEffect(effect)}`: the heavy effect holds a " +
                    $"native RawBonus reference but attribute `{effect.statType}` is unreachable; the " +
                    "contribution cannot be established and runtime result is pending.";
                return false;
            }
            if (!flagResidue && !levelResidue && !bonusPresent)
            {
                contribution = EmptyContribution(nameof(HeavyAttackPrayerEffect));
                return true;
            }
            if (!IsValidAttackLevel(previousLevel))
            {
                diagnostic =
                    $"Prayer effect residue for `{DescribeEffect(effect)}`: heavy flag, attack level, or " +
                    $"RawBonus residue is present but the recorded previous level `{previousLevel}` is " +
                    "invalid; nothing is guessed and runtime result is pending.";
                return false;
            }

            PrayerEffectRestorationPart parts = PrayerEffectRestorationPart.None;
            if (bonusPresent)
                parts |= PrayerEffectRestorationPart.RawBonus;
            if (flagResidue)
                parts |= PrayerEffectRestorationPart.HeavyAttackFlag;
            if (levelResidue)
                parts |= PrayerEffectRestorationPart.HeavyAttackLevel;
            contribution = new PrayerEffectContribution
            {
                Kind = nameof(HeavyAttackPrayerEffect),
                Parts = parts,
                Attribute = attribute,
                RawBonus = bonus,
                Controller = controller,
                PreviousAttackLevel = previousLevel,
            };
        }

        return true;
    }

    private bool TryCaptureTemporal(
        ItemTemporalEffect effect,
        out PrayerEffectContribution contribution,
        out string diagnostic)
    {
        contribution = null;
        diagnostic = null;
        List<ItemTemporalEffect.PenitentEffects> effects = TraverseUtils.GetValue<
            List<ItemTemporalEffect.PenitentEffects>>(
            effect, "effects", TraverseUtils.TraverseAccessType.Field);
        if (effects == null)
        {
            diagnostic =
                $"Prayer effect residue for `{DescribeEffect(effect)}`: the temporal effect list is " +
                "unreachable; nothing is guessed and runtime result is pending.";
            return false;
        }

        if (effects.Count == 0)
        {
            contribution = EmptyContribution(nameof(ItemTemporalEffect));
            return true;
        }

        bool applied = effect.IsApplied;
        if (!TryGetLivePenitent(out Penitent penitent, out PenitentAttack controller, out diagnostic))
            return false;

        int previousLevel = TraverseUtils.GetValue<int>(
            effect, "previousAttackLevel", TraverseUtils.TraverseAccessType.Field);
        PenitentSword.AttackColor previousColor = TraverseUtils.GetValue<PenitentSword.AttackColor>(
            effect, "previousColor", TraverseUtils.TraverseAccessType.Field);
        bool hasUnknownEffect = false;
        PrayerEffectRestorationPart parts = PrayerEffectRestorationPart.None;
        for (int i = 0; i < effects.Count; i++)
        {
            ItemTemporalEffect.PenitentEffects item = effects[i];
            switch (item)
            {
                case ItemTemporalEffect.PenitentEffects.StopFervourRecolection:
                    if (applied || !penitent.obtainsFervour)
                        parts |= PrayerEffectRestorationPart.FervourCollection;
                    break;
                case ItemTemporalEffect.PenitentEffects.Invulnerable:
                    if (applied || (penitent.Status != null && penitent.Status.Invulnerable))
                        parts |= PrayerEffectRestorationPart.Invulnerability;
                    break;
                case ItemTemporalEffect.PenitentEffects.Level2Attack:
                    if (applied || (IsValidAttackLevel(previousLevel)
                        && previousLevel != 2
                        && controller.CurrentLevel == 2))
                    {
                        if (!IsValidAttackLevel(previousLevel))
                        {
                            diagnostic =
                                $"Prayer effect residue for `{DescribeEffect(effect)}`: the recorded " +
                                $"previous attack level `{previousLevel}` is invalid; the temporal " +
                                "contribution cannot be established and runtime result is pending.";
                            return false;
                        }
                        parts |= PrayerEffectRestorationPart.AttackLevel;
                    }
                    break;
                case ItemTemporalEffect.PenitentEffects.RedAttack:
                    if (applied || controller.AttackColor == PenitentSword.AttackColor.Red)
                        parts |= PrayerEffectRestorationPart.AttackColor;
                    break;
                case ItemTemporalEffect.PenitentEffects.StopGuiltDrop:
                    if (applied || !penitent.GuiltDrop)
                        parts |= PrayerEffectRestorationPart.GuiltDrop;
                    break;
                case ItemTemporalEffect.PenitentEffects.DisableUnEquipSword:
                    if (applied || !penitent.AllowEquipSwords)
                        parts |= PrayerEffectRestorationPart.SwordEquip;
                    break;
                default:
                    hasUnknownEffect = true;
                    break;
            }
        }

        if (hasUnknownEffect)
        {
            diagnostic =
                $"Prayer effect residue for `{DescribeEffect(effect)}`: the temporal effect list contains " +
                "an unknown PenitentEffects value; its contribution cannot be established and runtime " +
                "result is pending.";
            return false;
        }
        if (parts == PrayerEffectRestorationPart.None)
        {
            contribution = EmptyContribution(nameof(ItemTemporalEffect));
            return true;
        }
        if ((parts & PrayerEffectRestorationPart.AttackLevel) != 0
            && !IsValidAttackLevel(previousLevel))
        {
            diagnostic =
                $"Prayer effect residue for `{DescribeEffect(effect)}`: the recorded previous attack " +
                $"level `{previousLevel}` is invalid; nothing was changed and runtime result is pending.";
            return false;
        }
        if ((parts & PrayerEffectRestorationPart.AttackColor) != 0
            && !Enum.IsDefined(typeof(PenitentSword.AttackColor), previousColor))
        {
            diagnostic =
                $"Prayer effect residue for `{DescribeEffect(effect)}`: recorded previous attack color " +
                $"`{previousColor}` is invalid; nothing was changed and runtime result is pending.";
            return false;
        }

        contribution = new PrayerEffectContribution
        {
            Kind = nameof(ItemTemporalEffect),
            Parts = parts,
            Controller = controller,
            PreviousAttackLevel = previousLevel,
            PreviousAttackColor = previousColor,
        };
        return true;
    }

    private bool TryCheckHeavyIsolation(
        HeavyAttackPrayerEffect effect,
        GameAttribute attribute,
        out string diagnostic)
    {
        diagnostic = null;
        if (!TryEnumeratePrayerEffects(
            out List<KeyValuePair<string, ObjectEffect>> siblings,
            out diagnostic))
            return false;

        for (int i = 0; i < siblings.Count; i++)
        {
            ObjectEffect sibling = siblings[i].Value;
            if (ReferenceEquals(sibling, effect) || sibling == null)
                continue;

            if (sibling is HeavyAttackPrayerEffect otherHeavy)
            {
                bool otherResidue = otherHeavy.IsApplied;
                if (!otherResidue)
                {
                    RawBonus otherBonus = TraverseUtils.GetValue<RawBonus>(
                        otherHeavy, "bonus", TraverseUtils.TraverseAccessType.Field);
                    GameAttribute otherAttribute = attribute != null
                        ? GetPenitentAttribute(otherHeavy.statType)
                        : null;
                    otherResidue = otherBonus != null
                        && otherAttribute != null
                        && ContainsExact(otherAttribute, otherBonus);
                }
                if (otherResidue)
                {
                    diagnostic =
                        $"Prayer effect residue for `{DescribeEffect(effect)}`: heavy Prayer state is " +
                        $"also claimed by `{siblings[i].Key}` ({sibling.GetType().Name}); the shared " +
                        "heavy flag/attack level cannot be isolated, so nothing is restored and runtime " +
                        "result is pending.";
                    return false;
                }
            }

            if (sibling is ItemTemporalEffect temporal
                && temporal.IsApplied
                && HasEffect(temporal, ItemTemporalEffect.PenitentEffects.Level2Attack))
            {
                diagnostic =
                    $"Prayer effect residue for `{DescribeEffect(effect)}`: the attack level is also " +
                    $"claimed by active temporal effect on `{siblings[i].Key}`; the shared field cannot " +
                    "be isolated, so nothing is restored and runtime result is pending.";
                return false;
            }
        }
        return true;
    }

    private bool TryCheckTemporalIsolation(
        ItemTemporalEffect effect,
        PrayerEffectRestorationPart parts,
        out string diagnostic)
    {
        diagnostic = null;
        if (!TryEnumeratePrayerEffects(
            out List<KeyValuePair<string, ObjectEffect>> siblings,
            out diagnostic))
            return false;

        for (int i = 0; i < siblings.Count; i++)
        {
            ObjectEffect sibling = siblings[i].Value;
            if (ReferenceEquals(sibling, effect) || sibling == null)
                continue;

            if (sibling is PenitentGuardianEffect guardian
                && guardian.IsApplied
                && (parts & PrayerEffectRestorationPart.Invulnerability) != 0)
            {
                diagnostic =
                    $"Prayer effect residue for `{DescribeEffect(effect)}`: Invulnerable is also managed " +
                    $"by an active guardian effect on `{siblings[i].Key}`; the shared field cannot be " +
                    "isolated, so nothing is restored and runtime result is pending.";
                return false;
            }

            if (sibling is HeavyAttackPrayerEffect heavy
                && heavy.IsApplied
                && (parts & PrayerEffectRestorationPart.AttackLevel) != 0)
            {
                diagnostic =
                    $"Prayer effect residue for `{DescribeEffect(effect)}`: the attack level is also " +
                    $"claimed by an active PR10 heavy effect on `{siblings[i].Key}`; the shared field " +
                    "cannot be isolated, so nothing is restored and runtime result is pending.";
                return false;
            }

            if (!(sibling is ItemTemporalEffect temporal) || !temporal.IsApplied)
                continue;

            PrayerEffectRestorationPart overlap = PartsForTemporal(temporal) & parts;
            if (overlap != PrayerEffectRestorationPart.None)
            {
                diagnostic =
                    $"Prayer effect residue for `{DescribeEffect(effect)}`: temporal state `{overlap}` is " +
                    $"also claimed by active temporal effect on `{siblings[i].Key}`; the shared field(s) " +
                    "cannot be isolated, so nothing is restored and runtime result is pending.";
                return false;
            }
        }
        return true;
    }

    private bool TryRestoreRawBonus(
        PrayerEffectContribution contribution,
        out string diagnostic)
    {
        diagnostic = null;
        if (!(contribution.Attribute is GameAttribute attribute)
            || !(contribution.RawBonus is RawBonus bonus))
        {
            diagnostic =
                "Prayer effect residue restoration has no exact recorded attribute/RawBonus reference; " +
                "nothing was changed and runtime result is pending.";
            return false;
        }
        if (!ContainsExact(attribute, bonus))
        {
            diagnostic = null;
            return true;
        }

        attribute.RemoveRawBonus(bonus);
        if (ContainsExact(attribute, bonus))
        {
            diagnostic =
                "Prayer effect residue restoration removed the exact RawBonus but it is still present " +
                "on the native attribute; runtime result is pending.";
            return false;
        }
        return true;
    }

    private bool TryRestoreTemporalPart(
        object effectHandle,
        PrayerEffectContribution contribution,
        PrayerEffectRestorationPart part,
        out string diagnostic)
    {
        diagnostic = null;
        if (!TryGetLivePenitent(out Penitent penitent, out PenitentAttack controller, out diagnostic))
            return false;
        if (!ReferenceEquals(contribution.Controller, controller))
        {
            diagnostic =
                "Prayer temporal effect residue could not be restored: the recorded equipped-sword " +
                "controller is replaced or unreachable; runtime result is pending.";
            return false;
        }
        if (!(effectHandle is ItemTemporalEffect effect))
        {
            diagnostic =
                "Prayer temporal effect residue could not be restored: the recorded effect handle is " +
                "unreachable; nothing was changed and runtime result is pending.";
            return false;
        }
        if (part == PrayerEffectRestorationPart.Invulnerability && !effect.IsApplied)
        {
            diagnostic =
                $"Prayer effect residue for `{DescribeEffect(effect)}`: a failed or partial temporal " +
                "effect left shared Invulnerable state, but ownership cannot be established from an " +
                "unapplied effect; nothing was cleared and runtime result is pending.";
            return false;
        }
        if (!TryCheckTemporalIsolation(effect, part, out diagnostic))
            return false;

        switch (part)
        {
            case PrayerEffectRestorationPart.FervourCollection:
                if (penitent.obtainsFervour)
                    return true;
                penitent.obtainsFervour = true;
                if (!penitent.obtainsFervour)
                {
                    diagnostic =
                        "Prayer temporal effect residue could not restore Fervour collection; runtime " +
                        "result is pending.";
                    return false;
                }
                return true;
            case PrayerEffectRestorationPart.Invulnerability:
                if (penitent.Status == null)
                {
                    diagnostic =
                        "Prayer temporal effect residue could not restore invulnerability: the Penitent " +
                        "status is unreachable; runtime result is pending.";
                    return false;
                }
                if (!penitent.Status.Invulnerable)
                    return true;
                penitent.Status.Invulnerable = false;
                if (penitent.Status.Invulnerable)
                {
                    diagnostic =
                        "Prayer temporal effect residue could not restore invulnerability; runtime " +
                        "result is pending.";
                    return false;
                }
                return true;
            case PrayerEffectRestorationPart.AttackLevel:
                return TryRestoreAttackLevel(controller, contribution.PreviousAttackLevel, out diagnostic);
            case PrayerEffectRestorationPart.AttackColor:
                if (controller.AttackColor == contribution.PreviousAttackColor)
                    return true;
                controller.AttackColor = contribution.PreviousAttackColor;
                if (controller.AttackColor != contribution.PreviousAttackColor)
                {
                    diagnostic =
                        "Prayer temporal effect residue could not restore the previous attack color; " +
                        "runtime result is pending.";
                    return false;
                }
                return true;
            case PrayerEffectRestorationPart.GuiltDrop:
                if (penitent.GuiltDrop)
                    return true;
                penitent.GuiltDrop = true;
                if (!penitent.GuiltDrop)
                {
                    diagnostic =
                        "Prayer temporal effect residue could not restore guilt drop; runtime result is " +
                        "pending.";
                    return false;
                }
                return true;
            case PrayerEffectRestorationPart.SwordEquip:
                if (penitent.AllowEquipSwords)
                    return true;
                penitent.AllowEquipSwords = true;
                if (!penitent.AllowEquipSwords)
                {
                    diagnostic =
                        "Prayer temporal effect residue could not restore sword equipping; runtime result " +
                        "is pending.";
                    return false;
                }
                return true;
            default:
                diagnostic =
                    $"Prayer temporal effect residue has unsupported restoration part `{part}`; nothing " +
                    "was changed and runtime result is pending.";
                return false;
        }
    }

    private bool TryRestoreHeavyPart(
        object effectHandle,
        PrayerEffectContribution contribution,
        PrayerEffectRestorationPart part,
        out string diagnostic)
    {
        diagnostic = null;
        if (!TryGetLivePenitent(out Penitent penitent, out PenitentAttack controller, out diagnostic))
            return false;
        if (!ReferenceEquals(contribution.Controller, controller))
        {
            diagnostic =
                "Prayer heavy effect residue could not be restored: the recorded equipped-sword " +
                "controller is replaced or unreachable; runtime result is pending.";
            return false;
        }
        if (!(effectHandle is HeavyAttackPrayerEffect effect))
        {
            diagnostic =
                "Prayer heavy effect residue could not be restored: the recorded effect handle is " +
                "unreachable; nothing was changed and runtime result is pending.";
            return false;
        }
        if (!TryCheckHeavyIsolation(
                effect,
                GetPenitentAttribute(effect.statType),
                out diagnostic))
            return false;

        switch (part)
        {
            case PrayerEffectRestorationPart.HeavyAttackFlag:
                if (!controller.IsHeavyAttackPrayerEquipped)
                    return true;
                controller.IsHeavyAttackPrayerEquipped = false;
                if (controller.IsHeavyAttackPrayerEquipped)
                {
                    diagnostic =
                        "Prayer heavy effect residue could not clear IsHeavyAttackPrayerEquipped; runtime " +
                        "result is pending.";
                    return false;
                }
                return true;
            case PrayerEffectRestorationPart.HeavyAttackLevel:
                return TryRestoreAttackLevel(controller, contribution.PreviousAttackLevel, out diagnostic);
            default:
                diagnostic =
                    $"Prayer heavy effect residue has unsupported restoration part `{part}`; nothing was " +
                    "changed and runtime result is pending.";
                return false;
        }
    }

    private static bool TryRestoreAttackLevel(
        PenitentAttack controller,
        int previousLevel,
        out string diagnostic)
    {
        diagnostic = null;
        if (!IsValidAttackLevel(previousLevel))
        {
            diagnostic =
                $"Prayer effect residue could not restore the previous attack level `{previousLevel}`: " +
                "the recorded value is invalid; nothing was changed and runtime result is pending.";
            return false;
        }
        if (controller.CurrentLevel == previousLevel)
            return true;
        controller.CurrentLevel = previousLevel;
        if (controller.CurrentLevel != previousLevel)
        {
            diagnostic =
                $"Prayer effect residue could not restore the previous attack level `{previousLevel}`; " +
                "runtime result is pending.";
            return false;
        }
        return true;
    }

    private bool TryEnumeratePrayerEffects(
        out List<KeyValuePair<string, ObjectEffect>> effects,
        out string diagnostic)
    {
        effects = new List<KeyValuePair<string, ObjectEffect>>();
        diagnostic = null;
        if (Core.InventoryManager == null)
        {
            diagnostic =
                "Prayer effect residue could not check sibling Prayer ownership: the inventory manager " +
                "is unreachable; nothing was restored and runtime result is pending.";
            return false;
        }
        try
        {
            ReadOnlyCollection<Prayer> prayers = Core.InventoryManager.GetAllPrayers();
            if (prayers != null)
            {
                for (int i = 0; i < prayers.Count; i++)
                {
                    Prayer prayer = prayers[i];
                    if (prayer == null)
                        continue;
                    ObjectEffect[] components = prayer.GetComponents<ObjectEffect>();
                    string prayerId = string.IsNullOrEmpty(prayer.id) ? "<unknown>" : prayer.id;
                    for (int j = 0; j < components.Length; j++)
                    {
                        if (components[j] != null)
                            effects.Add(new KeyValuePair<string, ObjectEffect>(prayerId, components[j]));
                    }
                }
            }
            return true;
        }
        catch (Exception exception)
        {
            diagnostic =
                "Prayer effect residue could not enumerate sibling Prayers: " +
                $"{exception.GetType().Name}: {exception.Message}; nothing was restored and runtime " +
                "result is pending.";
            return false;
        }
    }

    private static bool TryGetLivePenitentStats(out Penitent penitent, out string diagnostic)
    {
        penitent = Core.Logic != null ? Core.Logic.Penitent : null;
        diagnostic = null;
        if (penitent == null || penitent.Stats == null)
        {
            penitent = null;
            diagnostic =
                "Prayer effect residue could not resolve the live Penitent or stats; nothing was " +
                "changed and runtime result is pending.";
            return false;
        }
        return true;
    }

    private static bool TryGetLivePenitent(
        out Penitent penitent,
        out PenitentAttack controller,
        out string diagnostic)
    {
        penitent = Core.Logic != null ? Core.Logic.Penitent : null;
        controller = penitent != null ? penitent.PenitentAttack : null;
        diagnostic = null;
        if (penitent == null || penitent.Stats == null || controller == null)
        {
            penitent = null;
            controller = null;
            diagnostic =
                "Prayer effect residue could not resolve the live Penitent, stats, or equipped-sword " +
                "controller; nothing was changed and runtime result is pending.";
            return false;
        }
        return true;
    }

    private static GameAttribute GetPenitentAttribute(EntityStats.StatsTypes statType)
    {
        Penitent penitent = Core.Logic != null ? Core.Logic.Penitent : null;
        return penitent != null && penitent.Stats != null
            ? penitent.Stats.GetByType(statType)
            : null;
    }

    private static bool ContainsExact(GameAttribute attribute, RawBonus bonus)
    {
        ReadOnlyCollection<RawBonus> bonuses = attribute.GetRawBonus();
        if (bonuses == null)
            return false;
        for (int i = 0; i < bonuses.Count; i++)
        {
            if (ReferenceEquals(bonuses[i], bonus))
                return true;
        }
        return false;
    }

    private static bool TryGetTemporalPart(
        ItemTemporalEffect.PenitentEffects item,
        out PrayerEffectRestorationPart part)
    {
        switch (item)
        {
            case ItemTemporalEffect.PenitentEffects.StopFervourRecolection:
                part = PrayerEffectRestorationPart.FervourCollection;
                return true;
            case ItemTemporalEffect.PenitentEffects.Invulnerable:
                part = PrayerEffectRestorationPart.Invulnerability;
                return true;
            case ItemTemporalEffect.PenitentEffects.Level2Attack:
                part = PrayerEffectRestorationPart.AttackLevel;
                return true;
            case ItemTemporalEffect.PenitentEffects.RedAttack:
                part = PrayerEffectRestorationPart.AttackColor;
                return true;
            case ItemTemporalEffect.PenitentEffects.StopGuiltDrop:
                part = PrayerEffectRestorationPart.GuiltDrop;
                return true;
            case ItemTemporalEffect.PenitentEffects.DisableUnEquipSword:
                part = PrayerEffectRestorationPart.SwordEquip;
                return true;
            default:
                part = PrayerEffectRestorationPart.None;
                return false;
        }
    }

    private static PrayerEffectRestorationPart PartsForTemporal(ItemTemporalEffect temporal)
    {
        PrayerEffectRestorationPart parts = PrayerEffectRestorationPart.None;
        List<ItemTemporalEffect.PenitentEffects> effects = TraverseUtils.GetValue<
            List<ItemTemporalEffect.PenitentEffects>>(
            temporal, "effects", TraverseUtils.TraverseAccessType.Field);
        if (effects == null)
            return parts;
        for (int i = 0; i < effects.Count; i++)
        {
            if (TryGetTemporalPart(effects[i], out PrayerEffectRestorationPart part))
                parts |= part;
        }
        return parts;
    }

    private static bool HasEffect(
        ItemTemporalEffect temporal,
        ItemTemporalEffect.PenitentEffects effect)
    {
        List<ItemTemporalEffect.PenitentEffects> effects = TraverseUtils.GetValue<
            List<ItemTemporalEffect.PenitentEffects>>(
            temporal, "effects", TraverseUtils.TraverseAccessType.Field);
        return effects != null && effects.Contains(effect);
    }

    private static bool IsValidAttackLevel(int level)
    {
        return level >= 1 && level <= 2;
    }

    private static PrayerEffectContribution EmptyContribution(string kind)
    {
        return new PrayerEffectContribution
        {
            Kind = kind,
            Parts = PrayerEffectRestorationPart.None,
        };
    }

    private static string DescribeEffect(object effect)
    {
        if (effect == null)
            return "<null>";
        Type type = effect.GetType();
        if (effect is Component component)
        {
            Prayer prayer = component.GetComponentInParent<Prayer>();
            if (prayer != null)
                return $"{prayer.id}/{type.Name}";
        }
        return type.FullName ?? type.Name;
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

    private static bool IsFiniteNativeValue(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
