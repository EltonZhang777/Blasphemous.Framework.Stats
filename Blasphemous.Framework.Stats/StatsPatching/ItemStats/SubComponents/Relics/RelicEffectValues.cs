using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Tools.Items;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Relics;

/// <summary>
/// Values of a plain <see cref="RelicEffect"/>. The real component has no serialized fields, so
/// this type is intentionally empty: its exact runtime type is the complete JSON payload.
/// </summary>
public class RelicEffectValues : ValuesAdapter<RelicEffect>, IItemEffectValues
{
    void IItemEffectValues.ReadEffectFrom(object component) => GetValueFrom((RelicEffect)component);

    void IItemEffectValues.WriteEffectTo(object component) => SetValueTo((RelicEffect)component);

    /// <inheritdoc/>
    protected override void Read(RelicEffect obj) { }

    /// <inheritdoc/>
    protected override void Write(RelicEffect obj) { }
}

/// <summary>
/// Values of a <see cref="CherubRelicEffect"/>. The component has no serialized fields; selecting
/// this exact type is what identifies the real Cherub behavior to add, delete, or recreate.
/// </summary>
public class CherubRelicEffectValues : ValuesAdapter<CherubRelicEffect>, IItemEffectValues
{
    void IItemEffectValues.ReadEffectFrom(object component) => GetValueFrom((CherubRelicEffect)component);

    void IItemEffectValues.WriteEffectTo(object component) => SetValueTo((CherubRelicEffect)component);

    /// <inheritdoc/>
    protected override void Read(CherubRelicEffect obj) { }

    /// <inheritdoc/>
    protected override void Write(CherubRelicEffect obj) { }
}

/// <summary>
/// Values of a <see cref="DirtyNailRelicEffect"/>. The component has no serialized fields; its
/// area-effect state is not modeled or owned by this ticket.
/// </summary>
public class DirtyNailRelicEffectValues : ValuesAdapter<DirtyNailRelicEffect>, IItemEffectValues
{
    void IItemEffectValues.ReadEffectFrom(object component) => GetValueFrom((DirtyNailRelicEffect)component);

    void IItemEffectValues.WriteEffectTo(object component) => SetValueTo((DirtyNailRelicEffect)component);

    /// <inheritdoc/>
    protected override void Read(DirtyNailRelicEffect obj) { }

    /// <inheritdoc/>
    protected override void Write(DirtyNailRelicEffect obj) { }
}

/// <summary>
/// Values of a <see cref="SilverLungRelicEffect"/>. The component has no serialized fields; its
/// area-effect state is not modeled or owned by this ticket.
/// </summary>
public class SilverLungRelicEffectValues : ValuesAdapter<SilverLungRelicEffect>, IItemEffectValues
{
    void IItemEffectValues.ReadEffectFrom(object component) => GetValueFrom((SilverLungRelicEffect)component);

    void IItemEffectValues.WriteEffectTo(object component) => SetValueTo((SilverLungRelicEffect)component);

    /// <inheritdoc/>
    protected override void Read(SilverLungRelicEffect obj) { }

    /// <inheritdoc/>
    protected override void Write(SilverLungRelicEffect obj) { }
}
