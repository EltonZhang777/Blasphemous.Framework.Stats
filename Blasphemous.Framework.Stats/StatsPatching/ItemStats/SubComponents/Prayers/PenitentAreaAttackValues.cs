using Blasphemous.Framework.Stats.Patches;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Gameplay.GameControllers.Entities;
using HarmonyLib;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Globalization;
using Tools.Items;
using UnityEngine;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;

// WIP
/// <summary>
/// Effect for PR12: Cante Jondo of the Three Sisters
/// </summary>
public class PenitentAreaAttackValues : ObjectEffectValues<PenitentAreaAttack>
{
    /// <summary>
    /// The max enemy detection range of Cante Jondo
    /// </summary>
    public float? attackRangeRadius;

    /// <summary>
    /// Delay between each hit and the next
    /// </summary>
    public float? delayBetweenHitsSeconds;

    /// <summary>
    /// The duration in which time is slowed during the casting animation
    /// </summary>
    public float? slowTimeDuration;

    /// <summary>
    /// The raw <c>Amount</c> authored on the native radial attack, before Prayer-strength scaling.
    /// A supplied value, including zero, drives the hit only when no explicit <see cref="hitData"/>
    /// is present. Must be finite and non-negative.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? rawDamage;

    /// <summary>
    /// The raw <c>Force</c> applied by the native radial hit. A supplied value, including zero,
    /// is active; it must be finite and non-negative.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? force;

    /// <summary>
    /// The raw <c>Unnavoidable</c> hit flag. <c>false</c> is a supplied override.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public bool? unavoidable;

    /// <summary>
    /// The raw native <see cref="DamageArea.DamageType"/> used by the radial hit. The value must
    /// name a defined enum member; omission preserves the captured or native value.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public DamageArea.DamageType? damageType;

    public HitPatchData hitData;

    // Inspector values that the JSON model does not carry. They are captured when the vanilla
    // component is serialized so a recreated component keeps its damage layer mask, VFX
    // prefabs, offsets, and slow-motion curve.
    [JsonIgnore] private Dictionary<string, object> capturedVanillaValues;

    // Additions are separate JSON instances from the serialized vanilla effect, so a replacement
    // addition receives the snapshot captured from the vanilla component it replaces.
    internal override void InheritVanillaValues(ObjectEffectValues vanilla)
    {
        capturedVanillaValues = vanilla is PenitentAreaAttackValues source ? source.capturedVanillaValues : null;
    }

    // Structurally invalid raw amounts are diagnosed and never written, so they must not reach
    // the hit route either. Explicit hitData still takes precedence under the shared contract.
    internal float? ValidRawDamage => IsValidNumber(rawDamage) ? rawDamage : null;

    /// <inheritdoc/>
    protected override void Read(PenitentAreaAttack obj)
    {
        base.Read((ObjectEffect)obj);

        attackRangeRadius = TraverseUtils.GetValue<float>(obj, "Radius", TraverseUtils.TraverseAccessType.Field);
        delayBetweenHitsSeconds = TraverseUtils.GetValue<float>(obj, "damageDelay", TraverseUtils.TraverseAccessType.Field);
        slowTimeDuration = TraverseUtils.GetValue<float>(obj, "slowTimeDuration", TraverseUtils.TraverseAccessType.Field);
        rawDamage = TraverseUtils.GetValue<float>(obj, "Amount", TraverseUtils.TraverseAccessType.Field);
        force = TraverseUtils.GetValue<float>(obj, "Force", TraverseUtils.TraverseAccessType.Field);
        unavoidable = TraverseUtils.GetValue<bool>(obj, "Unnavoidable", TraverseUtils.TraverseAccessType.Field);
        damageType = TraverseUtils.GetValue<DamageArea.DamageType>(obj, "DamageType", TraverseUtils.TraverseAccessType.Field);

        capturedVanillaValues = CaptureSerializedValues(obj);

        hitData = new()
        {
            basePrayerDamage = TraverseUtils.GetValue<float>(obj, "Amount", TraverseUtils.TraverseAccessType.Field)
        };

        // A native prefab has no attack hit until it is created. The native CreateHit assigns the
        // Penitent as AttackingEntity, so a hit that already carries an attacker is already created.
        Hit attackHit = TraverseUtils.GetValue<Hit>(obj, "attackHit", TraverseUtils.TraverseAccessType.Field);
        GameObject attackingEntity = TraverseUtils.GetValue<GameObject>(
            attackHit, "AttackingEntity", TraverseUtils.TraverseAccessType.Field);
        if ((object)attackingEntity == null)
        {
            Traverse.Create(obj).Method("CreateHit").GetValue(null);
            attackHit = TraverseUtils.GetValue<Hit>(obj, "attackHit", TraverseUtils.TraverseAccessType.Field);
        }
        if (hitData == null)
            return;

        hitData.hitValues.GetValueFrom(attackHit);
    }

    /// <inheritdoc/>
    protected override void Write(PenitentAreaAttack obj)
    {
        // AddComponent starts from class defaults, so the damage layer mask and VFX prefabs of
        // the vanilla component would be lost. Restore the captured values before JSON overrides.
        if (capturedVanillaValues == null)
        {
            ModLogExtensions.WarnIfDebugBuild($"No captured vanilla values for `{obj.GetType().Name}`; recreated effect may miss its layer mask and VFX prefabs");
        }
        else
        {
            ApplySerializedValues(obj, capturedVanillaValues);
            ModLogExtensions.InfoIfDebugBuild($"Restored {capturedVanillaValues.Count} vanilla inspector values on recreated `{obj.GetType().Name}`");
        }

        base.Write((ObjectEffect)obj);
        if (IsValidNumber(attackRangeRadius))
            TraverseUtils.SetValueIfNotNull(ref obj, "Radius", attackRangeRadius, TraverseUtils.TraverseAccessType.Field);
        if (IsValidNumber(rawDamage))
            TraverseUtils.SetValueIfNotNull(ref obj, "Amount", rawDamage, TraverseUtils.TraverseAccessType.Field);
        if (IsValidNumber(delayBetweenHitsSeconds))
            TraverseUtils.SetValueIfNotNull(ref obj, "damageDelay", delayBetweenHitsSeconds, TraverseUtils.TraverseAccessType.Field);
        if (IsValidNumber(slowTimeDuration))
            TraverseUtils.SetValueIfNotNull(ref obj, "slowTimeDuration", slowTimeDuration, TraverseUtils.TraverseAccessType.Field);
        if (IsValidNumber(force))
            TraverseUtils.SetValueIfNotNull(ref obj, "Force", force, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "Unnavoidable", unavoidable, TraverseUtils.TraverseAccessType.Field);
        if (damageType.HasValue && Enum.IsDefined(typeof(DamageArea.DamageType), damageType.Value))
            TraverseUtils.SetValueIfNotNull(ref obj, "DamageType", damageType, TraverseUtils.TraverseAccessType.Field);
    }

    /// <summary>
    /// Describes authored raw inputs that are structurally unsafe for the native PR12 fields.
    /// Returns <c>null</c> when every supplied input is valid. Invalid inputs are never written.
    /// </summary>
    internal string DescribeInvalidRawInputs()
    {
        var invalid = new List<string>();
        AddInvalidNumber(invalid, "attackRangeRadius", attackRangeRadius);
        AddInvalidNumber(invalid, "rawDamage", rawDamage);
        AddInvalidNumber(invalid, "delayBetweenHitsSeconds", delayBetweenHitsSeconds);
        AddInvalidNumber(invalid, "slowTimeDuration", slowTimeDuration);
        AddInvalidNumber(invalid, "force", force);
        if (damageType.HasValue
            && !Enum.IsDefined(typeof(DamageArea.DamageType), damageType.Value))
        {
            invalid.Add(
                $"`damageType` value `{((int)damageType.Value).ToString(CultureInfo.InvariantCulture)}` " +
                "is not a defined DamageArea.DamageType");
        }
        return invalid.Count == 0 ? null : string.Join("; ", invalid.ToArray());
    }

    private static void AddInvalidNumber(List<string> invalid, string name, float? value)
    {
        if (IsValidNumber(value))
            return;
        invalid.Add(
            $"`{name}` value `{value.Value.ToString("R", CultureInfo.InvariantCulture)}` " +
            "must be a finite, non-negative number");
    }

    private static bool IsValidNumber(float? value)
    {
        return !value.HasValue
            || (!float.IsNaN(value.Value)
                && !float.IsInfinity(value.Value)
                && value.Value >= 0f);
    }

    private static Dictionary<string, object> CaptureSerializedValues(PenitentAreaAttack obj)
    {
        return new Dictionary<string, object>
        {
            { "Radius", TraverseUtils.GetValue<float>(obj, "Radius", TraverseUtils.TraverseAccessType.Field) },
            { "damageMask", TraverseUtils.GetValue<LayerMask>(obj, "damageMask", TraverseUtils.TraverseAccessType.Field) },
            { "prefabIntoPlayer", TraverseUtils.GetValue<GameObject>(obj, "prefabIntoPlayer", TraverseUtils.TraverseAccessType.Field) },
            { "prefabIntoEnemies", TraverseUtils.GetValue<GameObject>(obj, "prefabIntoEnemies", TraverseUtils.TraverseAccessType.Field) },
            { "intoPlayerOffset", TraverseUtils.GetValue<Vector2>(obj, "intoPlayerOffset", TraverseUtils.TraverseAccessType.Field) },
            { "intoEnemiesOffset", TraverseUtils.GetValue<Vector2>(obj, "intoEnemiesOffset", TraverseUtils.TraverseAccessType.Field) },
            { "damageDelay", TraverseUtils.GetValue<float>(obj, "damageDelay", TraverseUtils.TraverseAccessType.Field) },
            { "DamageType", TraverseUtils.GetValue<DamageArea.DamageType>(obj, "DamageType", TraverseUtils.TraverseAccessType.Field) },
            { "DamageElement", TraverseUtils.GetValue<DamageArea.DamageElement>(obj, "DamageElement", TraverseUtils.TraverseAccessType.Field) },
            { "Amount", TraverseUtils.GetValue<float>(obj, "Amount", TraverseUtils.TraverseAccessType.Field) },
            { "Force", TraverseUtils.GetValue<float>(obj, "Force", TraverseUtils.TraverseAccessType.Field) },
            { "Unnavoidable", TraverseUtils.GetValue<bool>(obj, "Unnavoidable", TraverseUtils.TraverseAccessType.Field) },
            { "slowTimeCurve", TraverseUtils.GetValue<AnimationCurve>(obj, "slowTimeCurve", TraverseUtils.TraverseAccessType.Field) },
            { "slowTimeDuration", TraverseUtils.GetValue<float>(obj, "slowTimeDuration", TraverseUtils.TraverseAccessType.Field) },
            { "HitSound", TraverseUtils.GetValue<string>(obj, "HitSound", TraverseUtils.TraverseAccessType.Field) }
        };
    }

    private static void ApplySerializedValues(PenitentAreaAttack obj, Dictionary<string, object> values)
    {
        foreach (KeyValuePair<string, object> value in values)
        {
            TraverseUtils.SetValue(ref obj, value.Key, value.Value, TraverseUtils.TraverseAccessType.Field);
        }
    }
}
