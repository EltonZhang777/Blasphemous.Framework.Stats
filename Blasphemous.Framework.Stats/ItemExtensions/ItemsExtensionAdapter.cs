using Blasphemous.Framework.Items;
using System;

namespace Blasphemous.Framework.Stats.ItemExtensions
{
    /// <summary>
    /// The only production surface with compile-time knowledge of the public Items authoring types.
    /// The boundary activates this adapter only after its reflection-only contract checks succeed.
    /// Mounting, registration and author factories do not belong to this foundation.
    /// </summary>
    internal sealed class ItemsExtensionAdapter : IItemExtensionAdapter
    {
        private static readonly Type[] Triggers =
        [
            typeof(ModItemEffectOnEquip),
            typeof(ModItemEffectOnAbility),
            typeof(ModItemEffectOnPrayerUse),
            typeof(ModItemEffectOnAcquire),
        ];

        public Type EffectBaseType
        {
            get { return typeof(ModItemEffect); }
        }

        public Type[] TriggerBaseTypes
        {
            get { return (Type[])Triggers.Clone(); }
        }
    }
}
