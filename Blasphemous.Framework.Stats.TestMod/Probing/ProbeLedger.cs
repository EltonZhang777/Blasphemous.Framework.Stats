using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Blasphemous.Framework.Stats.TestMod.Probing;

/// <summary>
/// Append-only, thread-safe in-memory view of verification probe observations. It owns only
/// probe data and never reads or writes Stats or Items registries/state.
/// </summary>
public sealed class ProbeLedger
{
    private readonly object _sync = new object();
    private readonly List<ProbeEvent> _events = new List<ProbeEvent>();
    private readonly List<EffectProbe> _instances = new List<EffectProbe>();
    private long _nextInstanceId = 1;
    private long _nextSequence = 1;

    /// <summary>Creates an isolated in-memory ledger whose identities and sequence numbers start at one.</summary>
    public ProbeLedger()
    {
    }

    internal long AllocateInstanceId()
    {
        lock (_sync)
        {
            return _nextInstanceId++;
        }
    }

    internal void Publish(EffectProbe probe)
    {
        lock (_sync)
        {
            _instances.Add(probe);
        }
    }

    internal ProbeEvent Append(
        EffectProbe probe, string stage, int initializeCount, int applyCount, int removeCount,
        int updateCount, int disposeCount, double timestampSeconds, double sinceApplySeconds,
        string detail)
    {
        lock (_sync)
        {
            ProbeEvent observation = new ProbeEvent(
                _nextSequence++, probe.InstanceId, probe.Owner, probe.ItemId, probe.Trigger,
                probe.Name, probe.EffectName, stage, initializeCount, applyCount, removeCount,
                updateCount, disposeCount, timestampSeconds, sinceApplySeconds, detail);
            _events.Add(observation);
            return observation;
        }
    }

    /// <summary>Returns a detached snapshot of all observations.</summary>
    public ReadOnlyCollection<ProbeEvent> ReadEvents()
    {
        lock (_sync)
        {
            return new ReadOnlyCollection<ProbeEvent>(_events.ToArray());
        }
    }

    /// <summary>Returns snapshots of every factory-created instance, including disposed ones.</summary>
    public ReadOnlyCollection<ProbeInstanceSnapshot> ReadInstances()
    {
        EffectProbe[] instances;
        lock (_sync)
        {
            instances = _instances.ToArray();
        }
        ProbeInstanceSnapshot[] snapshots = new ProbeInstanceSnapshot[instances.Length];
        for (int index = 0; index < instances.Length; index++)
        {
            snapshots[index] = instances[index].ReadSnapshot();
        }
        return new ReadOnlyCollection<ProbeInstanceSnapshot>(snapshots);
    }
}
