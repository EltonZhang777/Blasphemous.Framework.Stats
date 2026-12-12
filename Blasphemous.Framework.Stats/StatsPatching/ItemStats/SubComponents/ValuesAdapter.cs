using Blasphemous.Framework.Stats.Components;
using Blasphemous.ModdingAPI;
using System;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;

/// <summary>
/// Typed dispatch base for values accessors. This is the only place that performs object
/// dispatch, the type check, the null check, and the mismatch warning.
/// </summary>
/// <typeparam name="TTarget">The class type whose values are accessed.</typeparam>
public abstract class ValuesAdapter<TTarget> : IValueAccessor<TTarget>
{
    /// <summary>
    /// Reads the values of <paramref name="obj"/> into this accessor's fields.
    /// </summary>
    /// <param name="obj">The instance to read from.</param>
    public void GetValueFrom(TTarget obj)
    {
        if (!Validate(obj, write: false))
            return;

        Read(obj);
    }

    /// <summary>
    /// Writes this accessor's fields to <paramref name="obj"/>.
    /// </summary>
    /// <param name="obj">The instance to write to.</param>
    public void SetValueTo(TTarget obj)
    {
        if (!Validate(obj, write: true))
            return;

        Write(obj);
    }

    /// <summary>
    /// Reads the target-specific values of <paramref name="obj"/> into this accessor's fields.
    /// </summary>
    /// <param name="obj">The instance to read from; never null.</param>
    protected abstract void Read(TTarget obj);

    /// <summary>
    /// Writes this accessor's target-specific fields to <paramref name="obj"/>.
    /// </summary>
    /// <param name="obj">The instance to write to; never null.</param>
    protected abstract void Write(TTarget obj);

    /// <summary>
    /// Dispatches an untyped read to the typed entry when the runtime type matches.
    /// </summary>
    /// <param name="obj">The instance to read from.</param>
    public virtual void GetValueFrom(object obj)
    {
        if (obj is TTarget target)
        {
            GetValueFrom(target);
        }
        else
        {
            ValuesAdapterValidation.WarnMismatch(typeof(TTarget), obj, write: false);
        }
    }

    /// <summary>
    /// Dispatches an untyped write to the typed entry when the runtime type matches.
    /// </summary>
    /// <param name="obj">The instance to write to.</param>
    public virtual void SetValueTo(object obj)
    {
        if (obj is TTarget target)
        {
            SetValueTo(target);
        }
        else
        {
            ValuesAdapterValidation.WarnMismatch(typeof(TTarget), obj, write: true);
        }
    }

    /// <summary>
    /// Validates a typed target once, before the read or write hook runs.
    /// </summary>
    /// <param name="obj">The target to validate.</param>
    /// <param name="write">Whether the calling entry point is a write.</param>
    /// <returns><c>true</c> when the target is usable.</returns>
    protected bool Validate(TTarget obj, bool write)
    {
        return ValuesAdapterValidation.Validate(obj, write);
    }
}

/// <summary>
/// Shared validation and warning text for every values adapter.
/// </summary>
internal static class ValuesAdapterValidation
{
    /// <summary>
    /// Validates a target once and warns when it is null.
    /// </summary>
    /// <typeparam name="TTarget">The expected target type.</typeparam>
    /// <param name="obj">The target to validate.</param>
    /// <param name="write">Whether the calling entry point is a write.</param>
    /// <returns><c>true</c> when the target is usable.</returns>
    internal static bool Validate<TTarget>(TTarget obj, bool write)
    {
        if (obj != null)
            return true;

        WarnMismatch(typeof(TTarget), obj, write);
        return false;
    }

    /// <summary>
    /// Emits the single mismatch warning used by every adapter entry point.
    /// </summary>
    /// <param name="expected">The type the adapter accepts.</param>
    /// <param name="obj">The rejected target; may be null.</param>
    /// <param name="write">Whether the rejected operation was a write.</param>
    internal static void WarnMismatch(Type expected, object obj, bool write)
    {
        string action = write ? "setting value to" : "getting value from";
        string actual = obj == null
            ? "null"
            : $"`{obj}` of type `{obj.GetType()}`";

        ModLog.Warn($"Error {action} {actual}! Expected type: {expected} or its derived types.");
    }
}
