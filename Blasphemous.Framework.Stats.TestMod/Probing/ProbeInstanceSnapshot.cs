namespace Blasphemous.Framework.Stats.TestMod.Probing;

/// <summary>Read-only lifecycle counters for one factory-created effect instance.</summary>
public sealed class ProbeInstanceSnapshot
{
    internal ProbeInstanceSnapshot(
        long instanceId, string owner, string itemId, string trigger, string probe, string effect,
        string metadata, int initializeCount, int applyCount, int removeCount, int updateCount,
        int disposeCount, double timestampSeconds, double sinceApplySeconds,
        double lastApplyDurationSeconds)
    {
        InstanceId = instanceId;
        Owner = owner;
        ItemId = itemId;
        Trigger = trigger;
        Probe = probe;
        Effect = effect;
        Metadata = metadata;
        InitializeCount = initializeCount;
        ApplyCount = applyCount;
        RemoveCount = removeCount;
        UpdateCount = updateCount;
        DisposeCount = disposeCount;
        TimestampSeconds = timestampSeconds;
        SinceApplySeconds = sinceApplySeconds;
        LastApplyDurationSeconds = lastApplyDurationSeconds;
    }

    /// <summary>Gets the identity allocated when this factory-created probe instance was constructed.</summary>
    public long InstanceId { get; }
    /// <summary>Gets the owning mod identifier supplied by the effect's author.</summary>
    public string Owner { get; }
    /// <summary>Gets the authored vanilla item identifier associated with the probe.</summary>
    public string ItemId { get; }
    /// <summary>Gets the descriptive trigger label supplied by the effect's author.</summary>
    public string Trigger { get; }
    /// <summary>Gets the probe label used to correlate this instance with events and summaries.</summary>
    public string Probe { get; }
    /// <summary>Gets the concrete effect class name that created the probe.</summary>
    public string Effect { get; }
    /// <summary>Gets the author metadata describing the expected effect configuration.</summary>
    public string Metadata { get; }
    /// <summary>Gets the number of Initialize callbacks observed for this instance.</summary>
    public int InitializeCount { get; }
    /// <summary>Gets the number of ApplyEffect callbacks observed for this instance.</summary>
    public int ApplyCount { get; }
    /// <summary>Gets the number of RemoveEffect callbacks observed for this instance.</summary>
    public int RemoveCount { get; }
    /// <summary>Gets the number of Update callbacks observed for this instance, including frames without a log marker.</summary>
    public int UpdateCount { get; }
    /// <summary>Gets the number of Dispose callbacks observed for this instance.</summary>
    public int DisposeCount { get; }
    /// <summary>Gets the clock reading in seconds at the time this snapshot was sampled.</summary>
    public double TimestampSeconds { get; }
    /// <summary>Gets seconds since the most recent ApplyEffect while active, or -1 when inactive or disposed.</summary>
    public double SinceApplySeconds { get; }
    /// <summary>Gets the duration between the most recent active application and its RemoveEffect or Dispose, or -1 if none completed.</summary>
    public double LastApplyDurationSeconds { get; }
    /// <summary>Gets whether the sampled counters show at least one Initialize and no Dispose; this does not identify the host that called it.</summary>
    public bool IsHosted { get { return InitializeCount > 0 && DisposeCount == 0; } }
    /// <summary>Gets whether final counters show more applications than removals and no Dispose; this is not an ordering proof.</summary>
    public bool IsApplied { get { return ApplyCount > RemoveCount && DisposeCount == 0; } }
}
