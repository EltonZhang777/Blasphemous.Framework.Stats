namespace Blasphemous.Framework.Stats.TestModB.Verification;

internal static class TestModBProbes
{
    internal const string OwnerB = ModInfo.ModId;
    internal const string OwnerA = ModInfo.DependencyAModId;

    internal const string AdditiveEquipRB01 = "B.Additive.Equip.RB01";
    internal const string AdditiveEquipPR01 = "B.Additive.Equip.PR01";
    internal const string AdditiveAcquireRB01Persistent = "B.Additive.Acquire.RB01.Persistent";
    internal const string ConflictAcquireRB01Once = "B.Conflict.Acquire.RB01.Once";

    internal const string PeerEquipRB01 = "A.Equip.RB01";
    internal const string PeerEquipPR01 = "A.Equip.PR01";
    internal const string PeerAcquireRB01Persistent = "A.Acquire.RB01.Persistent";
    internal const string PeerAcquireRB01Once = "A.Acquire.RB01.Once";
}
