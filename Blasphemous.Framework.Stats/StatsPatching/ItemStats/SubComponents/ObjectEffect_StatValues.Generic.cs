using Blasphemous.Framework.Stats.Components;
using Framework.Inventory;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;

/// <summary>
/// Stat-level adapter tier for one concrete stat effect type. It dispatches a target to the
/// typed entry and falls back to the stat tier, then the effect tier, then the adapter root.
/// </summary>
/// <typeparam name="TTarget">The stat effect type whose values are accessed.</typeparam>
public abstract class ObjectEffect_StatValues<TTarget> : ObjectEffect_StatValues, IValueAccessor<TTarget>
    where TTarget : ObjectEffect_Stat
{
    /// <summary>
    /// Reads the values of <paramref name="obj"/> into this accessor's fields.
    /// </summary>
    /// <param name="obj">The instance to read from.</param>
    public void GetValueFrom(TTarget obj)
    {
        if (!ValuesAdapterValidation.Validate(obj, write: false))
            return;

        Read(obj);
    }

    /// <summary>
    /// Writes this accessor's fields to <paramref name="obj"/>.
    /// </summary>
    /// <param name="obj">The instance to write to.</param>
    public void SetValueTo(TTarget obj)
    {
        if (!ValuesAdapterValidation.Validate(obj, write: true))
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
    /// Dispatches an untyped read to the typed entry, falling back to the stat tier on a miss.
    /// </summary>
    /// <param name="obj">The instance to read from.</param>
    public override void GetValueFrom(object obj)
    {
        if (obj is TTarget target)
        {
            GetValueFrom(target);
        }
        else
        {
            base.GetValueFrom(obj);
        }
    }

    /// <summary>
    /// Dispatches an untyped write to the typed entry, falling back to the stat tier on a miss.
    /// </summary>
    /// <param name="obj">The instance to write to.</param>
    public override void SetValueTo(object obj)
    {
        if (obj is TTarget target)
        {
            SetValueTo(target);
        }
        else
        {
            base.SetValueTo(obj);
        }
    }
}
