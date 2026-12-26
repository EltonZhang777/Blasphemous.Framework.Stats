namespace Blasphemous.Framework.Stats.TestModB.Verification;

/// <summary>
/// Detached, read-only observation of B's competing once-only factory marker and A's peer once-only probe.
/// It does not read or prove the Stats rejection diagnostic; that diagnostic is only observable in the external log.
/// </summary>
public sealed class ConflictCoexistenceObservation
{
    internal ConflictCoexistenceObservation(
        string ownerB, string competitorProbe, string ownerA, string acceptedProbe, string itemId, string trigger,
        int competitorInstances, int competitorInitializes, int competitorApplies, int competitorRemoves,
        int competitorUpdates, int competitorDisposes,
        int acceptedInstances, int acceptedInitializes, int acceptedApplies, int acceptedDisposes,
        string status)
    {
        OwnerB = ownerB;
        CompetitorProbe = competitorProbe;
        OwnerA = ownerA;
        AcceptedProbe = acceptedProbe;
        ItemId = itemId;
        Trigger = trigger;
        CompetitorInstances = competitorInstances;
        CompetitorInitializes = competitorInitializes;
        CompetitorApplies = competitorApplies;
        CompetitorRemoves = competitorRemoves;
        CompetitorUpdates = competitorUpdates;
        CompetitorDisposes = competitorDisposes;
        AcceptedInstances = acceptedInstances;
        AcceptedInitializes = acceptedInitializes;
        AcceptedApplies = acceptedApplies;
        AcceptedDisposes = acceptedDisposes;
        Status = status;
    }

    /// <summary>Gets the external owner ID whose competing factory markers were inspected.</summary>
    public string OwnerB { get; }
    /// <summary>Gets the TestMod B probe label of the competing ActivateOnce=true acquire effect.</summary>
    public string CompetitorProbe { get; }
    /// <summary>Gets the external owner ID of the accepted peer probe supplied by the caller.</summary>
    public string OwnerA { get; }
    /// <summary>Gets the TestMod A peer probe label supplied by the caller.</summary>
    public string AcceptedProbe { get; }
    /// <summary>Gets the exact item ID both probe streams had to target.</summary>
    public string ItemId { get; }
    /// <summary>Gets the exact trigger both probe streams had to target.</summary>
    public string Trigger { get; }
    /// <summary>Gets the number of B competing probe instances matching the exact owner, probe, item, and trigger.</summary>
    public int CompetitorInstances { get; }
    /// <summary>Gets the summed Initialize callbacks on the competing B instances.</summary>
    public int CompetitorInitializes { get; }
    /// <summary>Gets the summed ApplyEffect callbacks on the competing B instances.</summary>
    public int CompetitorApplies { get; }
    /// <summary>Gets the summed RemoveEffect callbacks on the competing B instances.</summary>
    public int CompetitorRemoves { get; }
    /// <summary>Gets the log-milestone Update callbacks recorded on the competing B instances.</summary>
    public int CompetitorUpdates { get; }
    /// <summary>Gets the summed Dispose callbacks on the competing B instances.</summary>
    public int CompetitorDisposes { get; }
    /// <summary>Gets the number of A peer probe instances matching the exact owner, probe, item, and trigger.</summary>
    public int AcceptedInstances { get; }
    /// <summary>Gets the summed Initialize callbacks on the A peer instances.</summary>
    public int AcceptedInitializes { get; }
    /// <summary>Gets the summed ApplyEffect callbacks on the A peer instances.</summary>
    public int AcceptedApplies { get; }
    /// <summary>Gets the summed Dispose callbacks on the A peer instances.</summary>
    public int AcceptedDisposes { get; }
    /// <summary>Gets the stable classification of the observed marker combination.</summary>
    public string Status { get; }
    /// <summary>
    /// Gets whether exactly one B competing factory snapshot exists and every lifecycle counter on all
    /// competing snapshots is zero. This is a discarded-factory signal, not proof of host rejection.
    /// </summary>
    public bool CompetitorOnlyFactoryDiscarded =>
        CompetitorInstances == 1
        && CompetitorInitializes == 0
        && CompetitorApplies == 0
        && CompetitorRemoves == 0
        && CompetitorUpdates == 0
        && CompetitorDisposes == 0;
    /// <summary>
    /// Gets whether at least one A peer instance reported Initialize and no A peer reported Dispose.
    /// This is a probe lifecycle signal, not proof that the host accepted or preserved the effect.
    /// </summary>
    public bool AcceptedOnceIntactObserved => AcceptedInitializes > 0 && AcceptedDisposes == 0;

    /// <summary>Formats the complete structured observation as one stable log line.</summary>
    public string ToLogLine()
    {
        return "[StatsBCoexistence] check=once-only-conflict ownerB=\"" + OwnerB
            + "\" competitorProbe=\"" + CompetitorProbe + "\" ownerA=\"" + OwnerA
            + "\" acceptedProbe=\"" + AcceptedProbe + "\" item=" + ItemId + " trigger=" + Trigger
            + " status=\"" + Status + "\" competitorOnlyFactoryDiscarded="
            + (CompetitorOnlyFactoryDiscarded ? "true" : "false")
            + " acceptedOnceIntactObserved=" + (AcceptedOnceIntactObserved ? "true" : "false")
            + " competitorInstances=" + CompetitorInstances + " competitorInitializes=" + CompetitorInitializes
            + " competitorApplies=" + CompetitorApplies + " competitorRemoves=" + CompetitorRemoves
            + " competitorUpdates=" + CompetitorUpdates + " competitorDisposes=" + CompetitorDisposes
            + " acceptedInstances=" + AcceptedInstances + " acceptedInitializes=" + AcceptedInitializes
            + " acceptedApplies=" + AcceptedApplies + " acceptedDisposes=" + AcceptedDisposes
            + " diagnosticVisibility=\"external-log-only-not-proven-by-probe\""
            + " classification=\"author-callback-markers-only-not-gameplay-pass\"";
    }
}
