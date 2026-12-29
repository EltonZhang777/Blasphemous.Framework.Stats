namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;

/// <summary>
/// Common JSON payload contract for components managed by the item-patch effect lifecycle.
/// <see cref="ObjectEffectValues"/> carries the serialized ObjectEffect fields; the RelicEffect
/// Values types carry only their exact component type and intentionally declare no fields.
/// </summary>
/// <remarks>
/// The methods are the host-facing dispatch boundary. They are separate from the public typed
/// GetValueFrom/SetValueTo accessors so callers cannot accidentally pass an arbitrary object to a
/// Values type. The typed accessors remain responsible for validation and mismatch diagnostics.
/// </remarks>
public interface IItemEffectValues
{
    /// <summary>
    /// Reads the component into this values instance through the typed adapter.
    /// </summary>
    void ReadEffectFrom(object component);

    /// <summary>
    /// Writes this values instance to the component through the typed adapter.
    /// </summary>
    void WriteEffectTo(object component);
}
