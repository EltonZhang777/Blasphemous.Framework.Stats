using System;

namespace Blasphemous.Framework.Stats.ItemExtensions
{
    /// <summary>
    /// Items-free view of the production adapter once its typed contract has been bound.
    /// </summary>
    internal interface IItemExtensionAdapter
    {
        Type EffectBaseType { get; }

        Type[] TriggerBaseTypes { get; }
    }
}
