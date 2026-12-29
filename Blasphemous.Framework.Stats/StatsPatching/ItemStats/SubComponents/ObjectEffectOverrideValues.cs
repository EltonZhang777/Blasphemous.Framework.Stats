namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;

/// <summary>
/// One Relic-only in-place effect override: an exact-typed match condition selects a single live
/// component, and the nullable fields of an exact-typed values instance are written to it in place.
/// This is configuration, not runtime state; applying it never writes the matched or written values
/// back into this object.
/// </summary>
public class ObjectEffectOverrideValues
{
    /// <summary>
    /// The condition that selects exactly one live effect component on the Relic. It must use the same
    /// exact registered <see cref="ObjectEffectValues"/> type as <see cref="values"/> and carry at
    /// least one non-null field.
    /// </summary>
    public ObjectEffectValues match;

    /// <summary>
    /// The nullable fields to write in place. Only non-null fields that differ from the live snapshot
    /// are captured and written; null fields mean "leave this field alone". At least one field must be
    /// non-null.
    /// </summary>
    public ObjectEffectValues values;
}
