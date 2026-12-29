using System.Globalization;

namespace Blasphemous.Framework.Stats.StatsPatching.PenitentReach;

/// <summary>
/// Explicit reach outcomes. State-only and unverified are distinct from an applied gameplay value;
/// restoration ambiguity is not reported as an exact restoration.
/// </summary>
internal enum PenitentReachOutcome
{
    Applied,
    Skipped,
    RejectedConflict,
    StateOnly,
    Unverified,
    InvalidValue,
    Released,
    ReleasedWithAmbiguity,
    OwnershipTransferred,
    StaleTarget
}

/// <summary>
/// Structured diagnostic for one activation, conflict, ownership or release decision. The message
/// is also forwarded to the host log, while tests can assert the structured state directly.
/// </summary>
internal sealed class PenitentReachDiagnostic
{
    internal string Patch { get; set; }
    internal string OtherPatch { get; set; }
    internal string Field { get; set; }
    internal string NativeOwner { get; set; }
    internal string Capability { get; set; }
    internal PenitentReachOutcome Outcome { get; set; }
    internal bool PatchActive { get; set; }
    internal string CurrentOwner { get; set; }
    internal float? EffectiveValue { get; set; }
    internal bool PendingNativeBoundary { get; set; }
    internal string Decision { get; set; }
    internal string Detail { get; set; }
    internal bool Ambiguous { get; set; }
    internal bool RestorationPending { get; set; }

    internal string ToMessage()
    {
        string value = EffectiveValue.HasValue
            ? EffectiveValue.Value.ToString("R", CultureInfo.InvariantCulture)
            : "none";
        string otherPatch = string.IsNullOrEmpty(OtherPatch) ? string.Empty : $" otherPatch=`{OtherPatch}`";
        string detail = string.IsNullOrEmpty(Detail) ? string.Empty : $" detail={Detail}";
        return $"[PenitentReach] field={Field} patch=`{Patch}` outcome={Outcome}{otherPatch} " +
               $"patchActive={PatchActive} currentOwner=`{CurrentOwner ?? "none"}` effective={value} " +
               $"pendingNativeBoundary={PendingNativeBoundary} decision={Decision} capability={Capability} " +
               $"nativeOwner={NativeOwner} ambiguous={Ambiguous} restorationPending={RestorationPending}{detail}";
    }
}

/// <summary>
/// Queryable current state of a field. A missing status means no active owner/claim exists.
/// </summary>
internal sealed class PenitentReachFieldStatus
{
    internal PenitentReachField Field { get; set; }
    internal string CurrentOwner { get; set; }
    internal float? EffectiveValue { get; set; }
    internal bool PendingNativeBoundary { get; set; }
    internal string Decision { get; set; }
    internal string Capability { get; set; }
    internal string NativeOwner { get; set; }
    internal bool HasLiveRelationship { get; set; }
    internal float? CapturedNativeBaseline { get; set; }
    internal float? LastObservedNativeValue { get; set; }
    internal bool NativeDriftObserved { get; set; }
}
