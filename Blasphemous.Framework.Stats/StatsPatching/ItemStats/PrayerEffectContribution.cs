using Gameplay.GameControllers.Penitent.Attack;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats;

/// <summary>
/// The runtime contributions a supported Prayer effect can have written and that the Prayer
/// runtime-state port may restore after framework-owned destruction.
/// </summary>
[System.Flags]
internal enum PrayerEffectRestorationPart
{
    /// <summary>No runtime contribution is owned by the effect.</summary>
    None = 0,

    /// <summary>One exact native <c>RawBonus</c> reference on a Penitent attribute.</summary>
    RawBonus = 1,

    /// <summary><c>Penitent.obtainsFervour</c> was set to <c>false</c>.</summary>
    FervourCollection = 2,

    /// <summary><c>Penitent.Status.Invulnerable</c> was set to <c>true</c>.</summary>
    Invulnerability = 4,

    /// <summary>The Penitent attack level was raised and the previous level recorded.</summary>
    AttackLevel = 8,

    /// <summary>The equipped sword attack color was changed and the previous color recorded.</summary>
    AttackColor = 16,

    /// <summary><c>Penitent.GuiltDrop</c> was set to <c>false</c>.</summary>
    GuiltDrop = 32,

    /// <summary><c>Penitent.AllowEquipSwords</c> was set to <c>false</c>.</summary>
    SwordEquip = 64,

    /// <summary><c>PenitentAttack.IsHeavyAttackPrayerEquipped</c> was set to <c>true</c>.</summary>
    HeavyAttackFlag = 128,

    /// <summary>The heavy Prayer attack level was raised from the recorded previous level.</summary>
    HeavyAttackLevel = 256,
}

/// <summary>
/// A recorded, exact contribution read by the host from one Prayer effect. The host returns an
/// empty <see cref="Parts"/> contribution when the native cleanup already removed or never
/// created runtime state. Unknown or ambiguous contributions are not represented here: the host
/// returns <c>false</c> from capture with a concrete diagnostic instead.
/// </summary>
internal sealed class PrayerEffectContribution
{
    /// <summary>The native effect kind name used in diagnostics.</summary>
    internal string Kind { get; set; }

    /// <summary>The exact contribution parts established from this effect.</summary>
    internal PrayerEffectRestorationPart Parts { get; set; }

    /// <summary>The Penitent stats attribute that received the exact raw bonus.</summary>
    internal object Attribute { get; set; }

    /// <summary>The exact native <c>RawBonus</c> reference owned by the effect.</summary>
    internal object RawBonus { get; set; }

    /// <summary>The live equipped-sword controller that owns the recorded fields.</summary>
    internal object Controller { get; set; }

    /// <summary>The native previous attack level recorded before raising to level two.</summary>
    internal int PreviousAttackLevel { get; set; }

    /// <summary>The native previous attack color recorded before changing to red.</summary>
    internal PenitentSword.AttackColor PreviousAttackColor { get; set; }
}
