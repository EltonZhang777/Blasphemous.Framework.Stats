namespace Blasphemous.Framework.Stats.TestModB.Verification;

internal static class TestModBExpectedDiagnostic
{
    internal static string BuildOnceOnlyConflict()
    {
        string declaredB = typeof(Effects.CompetingAcquireRB01OnceEffect).AssemblyQualifiedName
            ?? typeof(Effects.CompetingAcquireRB01OnceEffect).FullName
            ?? typeof(Effects.CompetingAcquireRB01OnceEffect).Name;
        const string acceptedA = "Blasphemous.Framework.Stats.TestMod.Effects.AcquireRB01OnceEffect, "
            + "Blasphemous.Framework.Stats.TestMod, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null";
        return "[Stats][VanillaItemEffect] Rejected: owner='" + ModInfo.ModId
            + "', itemId='RB01', declaredType='" + declaredB
            + "', trigger='OnAcquire', reason=once-only acquire conflict: itemId='RB01' is already reserved for the process lifetime by existing claimant owner='"
            + TestModBProbes.OwnerA
            + "', declaredType='" + acceptedA
            + "' (trigger='OnAcquire', ActivateOnce=true); this later registration was rejected and its factory instance was discarded. Other triggers and ActivateOnce=false remain additive.";
    }
}
