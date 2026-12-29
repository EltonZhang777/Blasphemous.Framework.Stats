namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;

/// <summary>
/// A neutral snapshot of the live power-slash-related state captured before native HE201 applies
/// or while reserving with no native effect applied. It is session-owned runtime state and is never
/// written into patch data.
/// </summary>
internal sealed class PowerSlashLiveState
{
    internal PowerSlashLiveState(
        int attackLevel,
        PowerSlashColor attackColor,
        bool hasAnimator,
        int animatorType,
        int animatorLevel,
        int animatorColor)
    {
        AttackLevel = attackLevel;
        AttackColor = attackColor;
        HasAnimator = hasAnimator;
        AnimatorType = animatorType;
        AnimatorLevel = animatorLevel;
        AnimatorColor = animatorColor;
    }

    /// <summary>
    /// The captured <c>PenitentAttack.CurrentLevel</c>.
    /// </summary>
    internal int AttackLevel { get; }

    /// <summary>
    /// The captured <c>PenitentAttack.AttackColor</c>.
    /// </summary>
    internal PowerSlashColor AttackColor { get; }

    /// <summary>
    /// Whether a sword animator was available when the state was captured.
    /// </summary>
    internal bool HasAnimator { get; }

    /// <summary>
    /// The captured animator <c>TYPE</c> parameter.
    /// </summary>
    internal int AnimatorType { get; }

    /// <summary>
    /// The captured animator <c>LEVEL</c> parameter.
    /// </summary>
    internal int AnimatorLevel { get; }

    /// <summary>
    /// The captured animator <c>COLOR</c> parameter.
    /// </summary>
    internal int AnimatorColor { get; }
}
