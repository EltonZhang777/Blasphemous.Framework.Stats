namespace Blasphemous.Framework.Stats.TestMod.Probing;

/// <summary>Process-wide probe journal shared read-only by the external verification mods.</summary>
public static class ProbeJournal
{
    /// <summary>Gets the shared append-only ledger; callers can only read it, while instrumentation publishes observations.</summary>
    public static ProbeLedger Shared { get; } = new ProbeLedger();
}
