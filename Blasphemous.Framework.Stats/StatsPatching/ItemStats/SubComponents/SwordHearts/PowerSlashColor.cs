using Gameplay.GameControllers.Penitent.Attack;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;

/// <summary>
/// The power-slash colors registered by HE201. The numeric values mirror the native
/// <c>PowerSlashesSwordHeartEffect.SlashColors</c> values so they can be written to the native
/// component without introducing a serializer dependency on that game-side nested enum.
/// </summary>
public enum PowerSlashColor
{
    /// <summary>
    /// The default sword slash color (native value <c>Blue</c>, mapped to
    /// <c>PenitentSword.AttackColor.Default</c>).
    /// </summary>
    Blue = 0,

    /// <summary>
    /// The red sword slash color (native value <c>Red</c>, mapped to
    /// <c>PenitentSword.AttackColor.Red</c>).
    /// </summary>
    Red = 1,
}

/// <summary>
/// Shared mapping between the registered power-slash colors and the native penitent attack color
/// enum used when reading live state or passing desired-time attack arguments.
/// </summary>
internal static class PowerSlashColorMapping
{
    /// <summary>
    /// Maps a registered power-slash color to the native penitent attack color.
    /// </summary>
    internal static PenitentSword.AttackColor ToNativeAttackColor(this PowerSlashColor color)
    {
        return color == PowerSlashColor.Red
            ? PenitentSword.AttackColor.Red
            : PenitentSword.AttackColor.Default;
    }

    /// <summary>
    /// Maps a native penitent attack color to the registered power-slash color. Native colors other
    /// than Red use the registered Blue/default selection.
    /// </summary>
    internal static PowerSlashColor ToPowerSlashColor(this PenitentSword.AttackColor color)
    {
        return color == PenitentSword.AttackColor.Red
            ? PowerSlashColor.Red
            : PowerSlashColor.Blue;
    }
}
