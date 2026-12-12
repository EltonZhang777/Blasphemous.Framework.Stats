namespace Blasphemous.Framework.Stats.Components;

/// <summary>
/// Reads values from and writes values to an instance of <typeparamref name="T"/>.
/// </summary>
/// <typeparam name="T">The class type whose values are accessed.</typeparam>
/// <remarks>
/// The interface is contravariant, so an accessor for a base type can be used where an
/// accessor for a derived type is expected.
/// </remarks>
public interface IValueAccessor<in T>
{
    /// <summary>
    /// Reads the values of <paramref name="obj"/> into this accessor's fields.
    /// </summary>
    /// <param name="obj">The instance to read from.</param>
    void GetValueFrom(T obj);

    /// <summary>
    /// Writes this accessor's fields to <paramref name="obj"/>.
    /// </summary>
    /// <param name="obj">The instance to write to.</param>
    void SetValueTo(T obj);
}
