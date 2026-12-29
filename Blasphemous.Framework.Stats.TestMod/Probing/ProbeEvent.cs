using System.Globalization;

namespace Blasphemous.Framework.Stats.TestMod.Probing;

/// <summary>An immutable structured observation from one effect probe.</summary>
public sealed class ProbeEvent
{
    internal ProbeEvent(
        long sequence, long instanceId, string owner, string itemId, string trigger,
        string probe, string effect, string stage, int initializeCount, int applyCount,
        int removeCount, int updateCount, int disposeCount, double timestampSeconds,
        double sinceApplySeconds, string detail)
    {
        Sequence = sequence;
        InstanceId = instanceId;
        Owner = owner;
        ItemId = itemId;
        Trigger = trigger;
        Probe = probe;
        Effect = effect;
        Stage = stage;
        InitializeCount = initializeCount;
        ApplyCount = applyCount;
        RemoveCount = removeCount;
        UpdateCount = updateCount;
        DisposeCount = disposeCount;
        TimestampSeconds = timestampSeconds;
        SinceApplySeconds = sinceApplySeconds;
        Detail = detail;
    }

    /// <summary>Gets the ledger-local append order, starting at one; compare observations only within the same ledger.</summary>
    public long Sequence { get; }
    /// <summary>Gets the factory allocation identity within the same ledger; a fresh factory allocation receives a greater identity.</summary>
    public long InstanceId { get; }
    /// <summary>Gets the owning mod identifier supplied by the effect's author.</summary>
    public string Owner { get; }
    /// <summary>Gets the authored vanilla item identifier associated with the probe.</summary>
    public string ItemId { get; }
    /// <summary>Gets the descriptive trigger label supplied by the effect's author.</summary>
    public string Trigger { get; }
    /// <summary>Gets the probe label used to correlate this observation with its instance and summary.</summary>
    public string Probe { get; }
    /// <summary>Gets the concrete effect class name that owns the probe.</summary>
    public string Effect { get; }
    /// <summary>Gets the observed callback marker, one of the constants in <see cref="ProbeStages"/>.</summary>
    public string Stage { get; }
    /// <summary>Gets the owning probe's Initialize callback count at the moment this marker was recorded.</summary>
    public int InitializeCount { get; }
    /// <summary>Gets the owning probe's ApplyEffect callback count at the moment this marker was recorded.</summary>
    public int ApplyCount { get; }
    /// <summary>Gets the owning probe's RemoveEffect callback count at the moment this marker was recorded.</summary>
    public int RemoveCount { get; }
    /// <summary>Gets the owning probe's Update callback count at the moment this marker was recorded.</summary>
    public int UpdateCount { get; }
    /// <summary>Gets the owning probe's Dispose callback count at the moment this marker was recorded.</summary>
    public int DisposeCount { get; }
    /// <summary>Gets the seconds reported by the injected clock, or Unity realtime seconds for a production probe.</summary>
    public double TimestampSeconds { get; }
    /// <summary>Gets seconds since the last ApplyEffect while applied, or -1 when this callback did not observe an active application.</summary>
    public double SinceApplySeconds { get; }
    /// <summary>Gets the author metadata for lifecycle markers, or the update milestone detail for an Update marker.</summary>
    public string Detail { get; }

    /// <summary>Formats one stable key=value ModLog/console line.</summary>
    public string ToLogLine()
    {
        return "[StatsProbe] event=" + Stage
            + " instance=" + InstanceId.ToString("D6", CultureInfo.InvariantCulture)
            + " owner=\"" + Escape(Owner) + "\""
            + " item=" + ItemId
            + " trigger=" + Trigger
            + " probe=\"" + Escape(Probe) + "\""
            + " effect=\"" + Escape(Effect) + "\""
            + " initializes=" + InitializeCount.ToString(CultureInfo.InvariantCulture)
            + " applies=" + ApplyCount.ToString(CultureInfo.InvariantCulture)
            + " removes=" + RemoveCount.ToString(CultureInfo.InvariantCulture)
            + " updates=" + UpdateCount.ToString(CultureInfo.InvariantCulture)
            + " disposes=" + DisposeCount.ToString(CultureInfo.InvariantCulture)
            + " timestamp=" + TimestampSeconds.ToString("F3", CultureInfo.InvariantCulture)
            + " sinceApply=" + SinceApplySeconds.ToString("F3", CultureInfo.InvariantCulture)
            + " detail=\"" + Escape(Detail) + "\"";
    }

    private static string Escape(string value)
    {
        return (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"")
            .Replace("\r", "\\r").Replace("\n", "\\n");
    }
}
