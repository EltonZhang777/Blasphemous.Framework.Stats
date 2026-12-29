using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;

namespace Blasphemous.Framework.Stats.TestMod.Probing;

/// <summary>
/// Read-only aggregate of one probe label's instances and counters. Ordered-marker predicates
/// describe only what the recorded callbacks show; they do not establish the host's cause.
/// </summary>
public sealed class ProbeLifecycleSummary
{
    internal ProbeLifecycleSummary(
        string owner, string probe, int instances, int hostedInstances, int disposedInstances,
        int initializes, int applies, int removes, int updates, int disposes,
        bool repeatedApplySameInstance, bool repeatedRemoveSameInstance,
        bool updateWhileHosted, bool disposeThenFresh, double lastApplyDurationSeconds)
    {
        Owner = owner;
        Probe = probe;
        Instances = instances;
        HostedInstances = hostedInstances;
        DisposedInstances = disposedInstances;
        Initializes = initializes;
        Applies = applies;
        Removes = removes;
        Updates = updates;
        Disposes = disposes;
        RepeatedApplySameInstance = repeatedApplySameInstance;
        RepeatedRemoveSameInstance = repeatedRemoveSameInstance;
        UpdateWhileHosted = updateWhileHosted;
        DisposeThenFresh = disposeThenFresh;
        LastApplyDurationSeconds = lastApplyDurationSeconds;
    }

    /// <summary>Gets the owning mod identifier used to filter the observations.</summary>
    public string Owner { get; }
    /// <summary>Gets the exact probe label represented by this aggregate.</summary>
    public string Probe { get; }
    /// <summary>Gets the number of probe-bearing factory instances, including disposed instances.</summary>
    public int Instances { get; }
    /// <summary>Gets the number of instances whose sampled counters show Initialize but no Dispose.</summary>
    public int HostedInstances { get; }
    /// <summary>Gets the number of instances with at least one observed Dispose callback.</summary>
    public int DisposedInstances { get; }
    /// <summary>Gets the sum of Initialize callbacks across instances.</summary>
    public int Initializes { get; }
    /// <summary>Gets the sum of ApplyEffect callbacks across instances.</summary>
    public int Applies { get; }
    /// <summary>Gets the sum of RemoveEffect callbacks across instances.</summary>
    public int Removes { get; }
    /// <summary>Gets the sum of Update callbacks, including frames not individually logged.</summary>
    public int Updates { get; }
    /// <summary>Gets the sum of Dispose callbacks across instances.</summary>
    public int Disposes { get; }
    /// <summary>Gets whether any single instance recorded more than one ApplyEffect callback.</summary>
    public bool RepeatedApplySameInstance { get; }
    /// <summary>Gets whether any single instance recorded more than one RemoveEffect callback.</summary>
    public bool RepeatedRemoveSameInstance { get; }
    /// <summary>Gets whether an Update marker was recorded after that instance's Initialize and before its Dispose.</summary>
    public bool UpdateWhileHosted { get; }
    /// <summary>Gets whether an ordered Dispose marker preceded a later Initialize marker on a different instance identity of this probe.</summary>
    public bool DisposeThenFresh { get; }
    /// <summary>Gets the greatest completed Apply-to-Remove/Dispose duration across instances, or -1 if none completed.</summary>
    public double LastApplyDurationSeconds { get; }

    /// <summary>Formats the aggregate as one stable key=value line.</summary>
    public string ToSummaryLine()
    {
        return "[StatsProbeSummary] owner=\"" + Owner + "\" probe=\"" + Probe + "\""
            + " instances=" + Instances.ToString(CultureInfo.InvariantCulture)
            + " hosted=" + HostedInstances.ToString(CultureInfo.InvariantCulture)
            + " disposed=" + DisposedInstances.ToString(CultureInfo.InvariantCulture)
            + " initializes=" + Initializes.ToString(CultureInfo.InvariantCulture)
            + " applies=" + Applies.ToString(CultureInfo.InvariantCulture)
            + " removes=" + Removes.ToString(CultureInfo.InvariantCulture)
            + " updates=" + Updates.ToString(CultureInfo.InvariantCulture)
            + " disposes=" + Disposes.ToString(CultureInfo.InvariantCulture)
            + " repeatedApplySameInstance=" + (RepeatedApplySameInstance ? "true" : "false")
            + " repeatedRemoveSameInstance=" + (RepeatedRemoveSameInstance ? "true" : "false")
            + " updateWhileHosted=" + (UpdateWhileHosted ? "true" : "false")
            + " disposeThenFresh=" + (DisposeThenFresh ? "true" : "false")
            + " lastApplyDuration=" + LastApplyDurationSeconds.ToString("F3", CultureInfo.InvariantCulture);
    }
}

/// <summary>
/// Shared read-only queries over <see cref="ProbeLedger"/>. These helpers never call a game,
/// Items, or Stats API and cannot alter observed state.
/// </summary>
public static class ProbeInspector
{
    /// <summary>Returns detached events matching one exact owner and probe label, preserving ledger sequence.</summary>
    public static ReadOnlyCollection<ProbeEvent> EventsFor(ProbeLedger ledger, string owner, string probe)
    {
        List<ProbeEvent> matches = new List<ProbeEvent>();
        foreach (ProbeEvent observation in ledger.ReadEvents())
        {
            if (observation.Owner == owner && observation.Probe == probe)
            {
                matches.Add(observation);
            }
        }
        return new ReadOnlyCollection<ProbeEvent>(matches.ToArray());
    }

    /// <summary>Returns detached instance snapshots matching one exact owner and probe label.</summary>
    public static ReadOnlyCollection<ProbeInstanceSnapshot> InstancesFor(
        ProbeLedger ledger, string owner, string probe)
    {
        List<ProbeInstanceSnapshot> matches = new List<ProbeInstanceSnapshot>();
        foreach (ProbeInstanceSnapshot snapshot in ledger.ReadInstances())
        {
            if (snapshot.Owner == owner && snapshot.Probe == probe)
            {
                matches.Add(snapshot);
            }
        }
        return new ReadOnlyCollection<ProbeInstanceSnapshot>(matches.ToArray());
    }

    /// <summary>Returns one summary for each probe label first seen in factory-allocation order for the exact owner.</summary>
    public static ReadOnlyCollection<ProbeLifecycleSummary> Summarize(ProbeLedger ledger, string owner)
    {
        List<string> names = new List<string>();
        foreach (ProbeInstanceSnapshot snapshot in ledger.ReadInstances())
        {
            if (snapshot.Owner == owner && !names.Contains(snapshot.Probe))
            {
                names.Add(snapshot.Probe);
            }
        }
        List<ProbeLifecycleSummary> summaries = new List<ProbeLifecycleSummary>();
        foreach (string name in names)
        {
            summaries.Add(SummarizeProbe(ledger, owner, name));
        }
        return new ReadOnlyCollection<ProbeLifecycleSummary>(summaries.ToArray());
    }

    /// <summary>Aggregates counters and ordered-marker predicates for one exact owner and probe label.</summary>
    public static ProbeLifecycleSummary SummarizeProbe(ProbeLedger ledger, string owner, string probe)
    {
        ReadOnlyCollection<ProbeInstanceSnapshot> instances = InstancesFor(ledger, owner, probe);
        ReadOnlyCollection<ProbeEvent> events = EventsFor(ledger, owner, probe);
        int hosted = 0;
        int disposed = 0;
        int initializes = 0;
        int applies = 0;
        int removes = 0;
        int updates = 0;
        int disposes = 0;
        bool repeatedApply = false;
        bool repeatedRemove = false;
        double duration = -1d;
        foreach (ProbeInstanceSnapshot instance in instances)
        {
            if (instance.IsHosted) hosted++;
            if (instance.DisposeCount > 0) disposed++;
            initializes += instance.InitializeCount;
            applies += instance.ApplyCount;
            removes += instance.RemoveCount;
            updates += instance.UpdateCount;
            disposes += instance.DisposeCount;
            if (instance.ApplyCount > 1) repeatedApply = true;
            if (instance.RemoveCount > 1) repeatedRemove = true;
            if (instance.LastApplyDurationSeconds > duration) duration = instance.LastApplyDurationSeconds;
        }

        bool updateWhileHosted = false;
        bool disposeThenFresh = false;
        HashSet<long> disposedInstances = new HashSet<long>();
        Dictionary<long, bool> hostedByInstance = new Dictionary<long, bool>();
        foreach (ProbeEvent observation in events)
        {
            if (observation.Stage == ProbeStages.Initialize)
            {
                foreach (long disposedId in disposedInstances)
                {
                    if (disposedId != observation.InstanceId)
                    {
                        disposeThenFresh = true;
                        break;
                    }
                }
                hostedByInstance[observation.InstanceId] = true;
            }
            else if (observation.Stage == ProbeStages.Dispose)
            {
                disposedInstances.Add(observation.InstanceId);
                hostedByInstance[observation.InstanceId] = false;
            }
            else if (observation.Stage == ProbeStages.Update)
            {
                bool value;
                if (hostedByInstance.TryGetValue(observation.InstanceId, out value) && value)
                {
                    updateWhileHosted = true;
                }
            }
        }
        return new ProbeLifecycleSummary(
            owner, probe, instances.Count, hosted, disposed, initializes, applies, removes,
            updates, disposes, repeatedApply, repeatedRemove, updateWhileHosted,
            disposeThenFresh, duration);
    }

    /// <summary>Formats all known summaries for an owner, including members from a second mod.</summary>
    public static string FormatAll(ProbeLedger ledger, string owner)
    {
        StringBuilder builder = new StringBuilder();
        foreach (ProbeLifecycleSummary summary in Summarize(ledger, owner))
        {
            if (builder.Length > 0) builder.AppendLine();
            builder.Append(summary.ToSummaryLine());
        }
        return builder.ToString();
    }
}
