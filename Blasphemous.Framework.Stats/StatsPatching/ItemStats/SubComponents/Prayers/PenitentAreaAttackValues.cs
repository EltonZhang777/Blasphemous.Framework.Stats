using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.Patches;
using Gameplay.GameControllers.Entities;
using HarmonyLib;
using Newtonsoft.Json;
using System.Collections.Generic;
using Tools.Items;
using UnityEngine;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Extensions.System;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;

// WIP
/// <summary>
/// Effect for PR12: Cante Jondo of the Three Sisters
/// </summary>
public class PenitentAreaAttackValues : ObjectEffectValues, IAccessible_Class<PenitentAreaAttack>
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

    public void GetValueFrom(PenitentAreaAttack obj)
    {
        if (!ValidationUtils.Validate(obj, x => x != null))
            return;

        base.GetValueFrom(obj);

        attackRangeRadius = TraverseUtils.GetValue<float>(obj, "Radius", TraverseUtils.TraverseAccessType.Field);
        delayBetweenHitsSeconds = TraverseUtils.GetValue<float>(obj, "damageDelay", TraverseUtils.TraverseAccessType.Field);
        slowTimeDuration = TraverseUtils.GetValue<float>(obj, "slowTimeDuration", TraverseUtils.TraverseAccessType.Field);

        capturedVanillaValues = CaptureSerializedValues(obj);

        hitData = new()
        {
            basePrayerDamage = TraverseUtils.GetValue<float>(obj, "Amount", TraverseUtils.TraverseAccessType.Field)
        };

        // make the target create hit before getting the hit
        Traverse.Create(obj).Method("CreateHit").GetValue(null);
        hitData.hitValues.GetValueFrom(TraverseUtils.GetValue<Hit>(obj, "attackHit", TraverseUtils.TraverseAccessType.Field));
    }

    public void SetValueTo(PenitentAreaAttack obj)
    {
        if (!ValidationUtils.Validate(obj, x => x != null))
            return;

        // AddComponent starts from class defaults, so the damage layer mask and VFX prefabs of
        // the vanilla component would be lost. Restore the captured values before JSON overrides.
        if (capturedVanillaValues == null)
        {
            ModLogExtensions.WarnIfDebugBuild($"No captured vanilla values for `{obj}`; recreated effect may miss its layer mask and VFX prefabs");
        }
        else
        {
            ApplySerializedValues(obj, capturedVanillaValues);
            ModLogExtensions.InfoIfDebugBuild($"Restored {capturedVanillaValues.Count} vanilla inspector values on recreated `{obj.GetType().Name}`");
        }

        base.SetValueTo(obj);
        TraverseUtils.SetValueIfNotNull(ref obj, "Radius", attackRangeRadius, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "damageDelay", delayBetweenHitsSeconds, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "slowTimeDuration", slowTimeDuration, TraverseUtils.TraverseAccessType.Field);

        // Register hit changes to patch controller
        hitData.CopyNonNullValuesTo(PatchController.Hits.PR12);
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

    public override void GetValueFrom(object obj)
    {
        if (obj is PenitentAreaAttack t)
        {
            GetValueFrom(t);
        }
        else
        {
            base.GetValueFrom(obj);
        }
    }

    public override void SetValueTo(object obj)
    {
        if (obj is PenitentAreaAttack t)
        {
            SetValueTo(t);
        }
        else
        {
            base.SetValueTo(obj);
        }
    }
}
