namespace Blasphemous.Framework.Stats.TestModB.Verification;

/// <summary>
/// Detached, read-only observation of the structured probe markers for one B/A additive pair on an item and trigger.
/// It reports author callbacks only; it is not a gameplay result or proof that the host accepted a registration.
/// </summary>
public sealed class CoexistencePairObservation
{
    private readonly bool _bOrderedApplyMarkersObserved;
    private readonly bool _aOrderedApplyMarkersObserved;

    internal CoexistencePairObservation(
        string ownerB, string probeB, string ownerA, string probeA, string itemId, string trigger,
        int bInstances, int bInitializes, int bApplies, int bDisposes,
        int aInstances, int aInitializes, int aApplies, int aDisposes,
        bool bOrderedApplyMarkersObserved, bool aOrderedApplyMarkersObserved, string status)
    {
        OwnerB = ownerB;
        ProbeB = probeB;
        OwnerA = ownerA;
        ProbeA = probeA;
        ItemId = itemId;
        Trigger = trigger;
        BInstances = bInstances;
        BInitializes = bInitializes;
        BApplies = bApplies;
        BDisposes = bDisposes;
        AInstances = aInstances;
        AInitializes = aInitializes;
        AApplies = aApplies;
        ADisposes = aDisposes;
        _bOrderedApplyMarkersObserved = bOrderedApplyMarkersObserved;
        _aOrderedApplyMarkersObserved = aOrderedApplyMarkersObserved;
        Status = status;
    }

    /// <summary>Gets the external owner ID whose markers were matched for TestMod B.</summary>
    public string OwnerB { get; }
    /// <summary>Gets the TestMod B probe label required by this observation.</summary>
    public string ProbeB { get; }
    /// <summary>Gets the external owner ID whose markers were matched for TestMod A.</summary>
    public string OwnerA { get; }
    /// <summary>Gets the TestMod A peer probe label required by this observation.</summary>
    public string ProbeA { get; }
    /// <summary>Gets the exact item ID both probe streams had to target.</summary>
    public string ItemId { get; }
    /// <summary>Gets the exact trigger both probe streams had to target.</summary>
    public string Trigger { get; }
    /// <summary>Gets the number of B probe instances matching owner, probe, item, and trigger.</summary>
    public int BInstances { get; }
    /// <summary>Gets the summed Initialize callbacks across the matched B instances.</summary>
    public int BInitializes { get; }
    /// <summary>Gets the summed ApplyEffect callbacks across the matched B instances.</summary>
    public int BApplies { get; }
    /// <summary>Gets the summed Dispose callbacks across the matched B instances.</summary>
    public int BDisposes { get; }
    /// <summary>Gets the number of A probe instances matching owner, probe, item, and trigger.</summary>
    public int AInstances { get; }
    /// <summary>Gets the summed Initialize callbacks across the matched A instances.</summary>
    public int AInitializes { get; }
    /// <summary>Gets the summed ApplyEffect callbacks across the matched A instances.</summary>
    public int AApplies { get; }
    /// <summary>Gets the summed Dispose callbacks across the matched A instances.</summary>
    public int ADisposes { get; }
    /// <summary>Gets the stable classification of the observed marker combination.</summary>
    public string Status { get; }
    /// <summary>
    /// Gets whether both mods each have at least one matched instance with an Initialize event
    /// followed later in ledger order by an ApplyEffect event on that same instance. Per-instance
    /// counts alone do not qualify. These are author callback markers, not proof of host acceptance
    /// or player-visible effect evidence.
    /// </summary>
    public bool BothApplyMarkersObserved =>
        _bOrderedApplyMarkersObserved && _aOrderedApplyMarkersObserved;

    /// <summary>Formats the complete structured observation as one stable log line.</summary>
    public string ToLogLine()
    {
        return "[StatsBCoexistence] check=additive ownerB=\"" + OwnerB + "\" probeB=\"" + ProbeB
            + "\" ownerA=\"" + OwnerA + "\" probeA=\"" + ProbeA
            + "\" item=" + ItemId + " trigger=" + Trigger
            + " status=\"" + Status + "\" bothApplyMarkersObserved=" + (BothApplyMarkersObserved ? "true" : "false")
            + " bInstances=" + BInstances + " bInitializes=" + BInitializes
            + " bApplies=" + BApplies + " bDisposes=" + BDisposes
            + " aInstances=" + AInstances + " aInitializes=" + AInitializes
            + " aApplies=" + AApplies + " aDisposes=" + ADisposes
            + " ordering=\"initialize-before-applyeffect-same-instance\""
            + " classification=\"author-callback-markers-only-not-gameplay-pass\"";
    }
}
