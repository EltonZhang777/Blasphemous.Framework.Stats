using Blasphemous.Framework.Stats.Components;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using CreativeSpore.SmartColliders;
using Gameplay.GameControllers.Entities;

namespace Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.SubComponents;

/// <summary>
/// Documenting useful values of a <see cref="PlatformCharacterController"/> for <see cref="Gameplay.GameControllers.Penitent.Penitent"/>
/// </summary>
public class PlatformCharacterControllerValues_Penitent : PlatformCharacterControllerValues_Enemy, IAccessible_Class<PlatformCharacterController>
{
    public float? platformDropTime;
    public float? ghostJumpDelay;
    public float? ladderJumpTimeThreshold;
    public float? climbingSpeed;

    /// <inheritdoc/>
    public override void GetValueFrom(PlatformCharacterController pcc)
    {
        base.GetValueFrom(pcc);

        if (!ValidationUtils.Validate(pcc, x => x != null))
            return;

        platformDropTime = TraverseUtils.GetValue<float>(pcc, "PlatformDropTime", TraverseUtils.TraverseAccessType.Property);
        ghostJumpDelay = TraverseUtils.GetValue<float>(pcc, "GhostJumpDelay", TraverseUtils.TraverseAccessType.Property);
        ladderJumpTimeThreshold = TraverseUtils.GetValue<float>(pcc, "m_ladderJumpTimeThreshold", TraverseUtils.TraverseAccessType.Field);
        climbingSpeed = TraverseUtils.GetValue<float>(pcc, "ClimbingSpeed", TraverseUtils.TraverseAccessType.Property);
    }

    /// <inheritdoc/>
    public override void SetValueTo(PlatformCharacterController pcc)
    {
        base.SetValueTo(pcc);

        if (!ValidationUtils.Validate(pcc, x => x != null))
            return;

        TraverseUtils.SetValueIfNotNull(ref pcc, "PlatformDropTime", platformDropTime, TraverseUtils.TraverseAccessType.Property);
        TraverseUtils.SetValueIfNotNull(ref pcc, "GhostJumpDelay", ghostJumpDelay, TraverseUtils.TraverseAccessType.Property);
        TraverseUtils.SetValueIfNotNull(ref pcc, "m_ladderJumpTimeThreshold", ladderJumpTimeThreshold, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref pcc, "ClimbingSpeed", climbingSpeed, TraverseUtils.TraverseAccessType.Property);
    }
}
