using Blasphemous.ModdingAPI;
using System;
using System.Globalization;
using UnityEngine;

namespace Blasphemous.Framework.Stats.TestMod.Probing;

/// <summary>
/// Shared, composable lifecycle instrumentation that an externally authored Items effect
/// calls from its own overrides. It records only callbacks made to this object and logs
/// through an injected sink; it does not inspect the Items host, Stats registries or game state.
/// </summary>
public sealed class EffectProbe
{
    private readonly object _sync = new object();
    private readonly ProbeLedger _ledger;
    private readonly Action<string> _sink;
    private readonly Func<double> _clock;
    private readonly string _metadata;
    private int _initializeCount;
    private int _applyCount;
    private int _removeCount;
    private int _updateCount;
    private int _disposeCount;
    private bool _applied;
    private double _applyStartedAt;
    private double _lastApplyDurationSeconds = -1d;

    /// <summary>Creates the production verification probe for a mod-owned effect.</summary>
    public EffectProbe(BlasMod mod, string itemId, string trigger, string probe, string effect, string metadata)
        : this(
            mod == null ? throw new ArgumentNullException(nameof(mod)) : mod.Id,
            itemId, trigger, probe, effect, metadata,
            message => ModLog.Info(message, mod), ProbeJournal.Shared, null)
    {
    }

    /// <summary>
    /// Creates an isolated probe for deterministic helper tests. The injected clock is in
    /// seconds; the sink receives the same structured line that ModLog would receive.
    /// </summary>
    public EffectProbe(
        string owner, string itemId, string trigger, string probe, string effect, string metadata,
        Action<string> sink, ProbeLedger ledger, Func<double>? clock)
    {
        Owner = owner ?? throw new ArgumentNullException(nameof(owner));
        ItemId = itemId ?? throw new ArgumentNullException(nameof(itemId));
        Trigger = trigger ?? throw new ArgumentNullException(nameof(trigger));
        Name = probe ?? throw new ArgumentNullException(nameof(probe));
        EffectName = effect ?? throw new ArgumentNullException(nameof(effect));
        _metadata = metadata ?? string.Empty;
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        _clock = clock ?? DefaultClock;
        InstanceId = _ledger.AllocateInstanceId();
        _ledger.Publish(this);
        Emit(ProbeStages.Factory, _clock(), -1d, _metadata);
    }

    /// <summary>Gets the monotonic factory-allocation identity assigned within this probe's ledger.</summary>
    public long InstanceId { get; }
    /// <summary>Gets the owning mod identifier used to isolate summaries for different authors.</summary>
    public string Owner { get; }
    /// <summary>Gets the authored vanilla item identifier associated with this probe.</summary>
    public string ItemId { get; }
    /// <summary>Gets the descriptive trigger label supplied by the effect author.</summary>
    public string Trigger { get; }
    /// <summary>Gets the unique probe label supplied by the effect author for correlation and summaries.</summary>
    public string Name { get; }
    /// <summary>Gets the concrete effect class name that owns this probe.</summary>
    public string EffectName { get; }

    /// <summary>Records and emits an Initialize callback observation made by the owning effect.</summary>
    public void Initialize()
    {
        lock (_sync)
        {
            _initializeCount++;
            Emit(ProbeStages.Initialize, _clock(), -1d, _metadata);
        }
    }

    /// <summary>Records and emits an ApplyEffect callback observation and starts the timing interval.</summary>
    public void ApplyEffect()
    {
        lock (_sync)
        {
            _applyCount++;
            _applied = true;
            _applyStartedAt = _clock();
            Emit(ProbeStages.ApplyEffect, _applyStartedAt, 0d, _metadata);
        }
    }

    /// <summary>Records and emits a RemoveEffect callback observation and completes timing when an application was active.</summary>
    public void RemoveEffect()
    {
        lock (_sync)
        {
            _removeCount++;
            double now = _clock();
            double sinceApply = _applied ? Math.Max(0d, now - _applyStartedAt) : -1d;
            if (_applied)
            {
                _lastApplyDurationSeconds = sinceApply;
                _applied = false;
            }
            Emit(ProbeStages.RemoveEffect, now, sinceApply, _metadata);
        }
    }

    /// <summary>Counts every Update callback; emits only bounded milestone markers through the sink and ledger.</summary>
    public void Update()
    {
        lock (_sync)
        {
            _updateCount++;
            if (!ShouldLogUpdate(_updateCount))
            {
                return;
            }
            double now = _clock();
            double sinceApply = _applied ? Math.Max(0d, now - _applyStartedAt) : -1d;
            Emit(ProbeStages.Update, now, sinceApply, "updateMilestone=" + _updateCount.ToString(CultureInfo.InvariantCulture));
        }
    }

    /// <summary>Records and emits a Dispose callback observation; a later factory allocation receives a new identity.</summary>
    public void Dispose()
    {
        lock (_sync)
        {
            _disposeCount++;
            double now = _clock();
            double sinceApply = _applied ? Math.Max(0d, now - _applyStartedAt) : -1d;
            if (_applied)
            {
                _lastApplyDurationSeconds = sinceApply;
                _applied = false;
            }
            Emit(ProbeStages.Dispose, now, sinceApply, _metadata);
        }
    }

    /// <summary>
    /// Bounded heartbeat milestones: the first hosted frame, then approximately 1s, 4s, 16s
    /// and exponentially rarer samples at 60 fps. Counters remain exact between markers.
    /// </summary>
    public static bool ShouldLogUpdate(int count)
    {
        if (count == 1)
        {
            return true;
        }
        if (count < 60)
        {
            return false;
        }
        long milestone = 60;
        while (milestone < count && milestone <= int.MaxValue / 4L)
        {
            milestone *= 4L;
        }
        return milestone == count;
    }

    internal ProbeInstanceSnapshot ReadSnapshot()
    {
        lock (_sync)
        {
            double now = _clock();
            return new ProbeInstanceSnapshot(
                InstanceId, Owner, ItemId, Trigger, Name, EffectName, _metadata,
                _initializeCount, _applyCount, _removeCount, _updateCount, _disposeCount,
                now, _applied ? Math.Max(0d, now - _applyStartedAt) : -1d,
                _lastApplyDurationSeconds);
        }
    }

    private void Emit(string stage, double timestamp, double sinceApply, string detail)
    {
        ProbeEvent observation = _ledger.Append(
            this, stage, _initializeCount, _applyCount, _removeCount, _updateCount,
            _disposeCount, timestamp, sinceApply, detail);
        _sink(observation.ToLogLine());
    }

    private static double DefaultClock()
    {
        return Time.realtimeSinceStartup;
    }
}
