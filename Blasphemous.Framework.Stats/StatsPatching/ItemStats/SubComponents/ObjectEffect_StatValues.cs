using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Gameplay.GameControllers.Entities;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;

/// <summary>
/// Values of a vanilla <see cref="ObjectEffect_Stat"/>. This is also the JSON <c>$type</c> target
/// for stat effects that have no more specific values class.
/// </summary>
public class ObjectEffect_StatValues : ObjectEffectValues<ObjectEffect_Stat>
{
    public bool? useHitAsBaseValue;
    public ObjectEffect_Stat.EffectMode? effectMode;
    public EntityStats.StatsTypes? statType;
    public ObjectEffect_Stat.ValueType? valueType;
    public EntityStats.StatsTypes? statValueType;
    public float? value;
    public float? multiplier;

    /// <inheritdoc/>
    protected override void Read(ObjectEffect_Stat obj)
    {
        base.Read((ObjectEffect)obj);

        useHitAsBaseValue = TraverseUtils.GetValue<bool>(obj, "UseHitAsBaseValue", TraverseUtils.TraverseAccessType.Field);
        effectMode = TraverseUtils.GetValue<ObjectEffect_Stat.EffectMode>(obj, "effectMode", TraverseUtils.TraverseAccessType.Field);
        statType = TraverseUtils.GetValue<EntityStats.StatsTypes>(obj, "statType", TraverseUtils.TraverseAccessType.Field);
        valueType = TraverseUtils.GetValue<ObjectEffect_Stat.ValueType>(obj, "valueType", TraverseUtils.TraverseAccessType.Field);
        statValueType = TraverseUtils.GetValue<EntityStats.StatsTypes>(obj, "statValueType", TraverseUtils.TraverseAccessType.Field);
        value = TraverseUtils.GetValue<float>(obj, "value", TraverseUtils.TraverseAccessType.Field);
        multiplier = TraverseUtils.GetValue<float>(obj, "multiplier", TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    protected override void Write(ObjectEffect_Stat obj)
    {
        base.Write((ObjectEffect)obj);

        TraverseUtils.SetValueIfNotNull(ref obj, "UseHitAsBaseValue", useHitAsBaseValue, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "effectMode", effectMode, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "statType", statType, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "valueType", valueType, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "statValueType", statValueType, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "value", value, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "multiplier", multiplier, TraverseUtils.TraverseAccessType.Field);
    }
}

