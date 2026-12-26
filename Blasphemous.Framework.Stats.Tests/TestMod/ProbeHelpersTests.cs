using Blasphemous.Framework.Stats.TestMod.Probing;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests.TestMod;

public class ProbeHelpersTests
{
    private const string OwnerA = "Mod.A.Tests";
    private const string OwnerB = "Mod.B.Tests";

    [Fact]
    public void Factory_AllocatesUniqueMonotonicInstanceIdsAndLogsWithoutMarkingHosted()
    {
        ProbeLedger ledger = new ProbeLedger();
        List<string> lines = new List<string>();
        EffectProbe first = NewProbe(ledger, lines, OwnerA, "A.Equip.RB01", "RB01", "OnEquip", "family=RB kind=OnEquip");
        EffectProbe second = NewProbe(ledger, lines, OwnerA, "A.Acquire.RB01.Persistent", "RB01", "OnAcquire", "activateOnce=false");

        Assert.Equal(1, first.InstanceId);
        Assert.Equal(2, second.InstanceId);
        Assert.Equal(2, lines.Count);
        Assert.Contains("[StatsProbe] event=Factory instance=000001", lines[0]);
        Assert.Contains("item=RB01 trigger=OnEquip probe=\"A.Equip.RB01\"", lines[0]);
        Assert.Contains("detail=\"family=RB kind=OnEquip\"", lines[0]);

        ReadOnlyCollection<ProbeInstanceSnapshot> snapshots = ledger.ReadInstances();
        Assert.Equal(2, snapshots.Count);
        Assert.False(snapshots[0].IsHosted);
        Assert.False(snapshots[0].IsApplied);
        Assert.Equal(0, snapshots[0].InitializeCount);
        Assert.Equal("family=RB kind=OnEquip", snapshots[0].Metadata);
        Assert.Equal(1, ledger.ReadEvents()[0].Sequence);
        Assert.Equal(2, ledger.ReadEvents()[1].Sequence);
    }

    [Fact]
    public void Lifecycle_RecordsStructuredStagesApplyDurationAndBoundedUpdates()
    {
        ProbeLedger ledger = new ProbeLedger();
        List<string> lines = new List<string>();
        double now = 10d;
        EffectProbe probe = new EffectProbe(
            OwnerA, "RB01", "OnEquip", "A.Equip.RB01", "EquipRB01Effect", "family=RB",
            lines.Add, ledger, () => now);

        now = 11d;
        probe.Initialize();
        now = 12d;
        probe.Update();
        for (int frame = 2; frame <= 59; frame++)
        {
            probe.Update();
        }
        now = 13d;
        probe.ApplyEffect();
        for (int frame = 60; frame <= 1000; frame++)
        {
            probe.Update();
        }
        now = 25d;
        probe.RemoveEffect();
        now = 30d;
        probe.Dispose();

        ProbeLifecycleSummary summary = ProbeInspector.SummarizeProbe(ledger, OwnerA, "A.Equip.RB01");
        Assert.Equal(1, summary.Instances);
        Assert.Equal(0, summary.HostedInstances);
        Assert.Equal(1, summary.DisposedInstances);
        Assert.Equal(1, summary.Initializes);
        Assert.Equal(1, summary.Applies);
        Assert.Equal(1, summary.Removes);
        Assert.Equal(1000, summary.Updates);
        Assert.Equal(1, summary.Disposes);
        Assert.Equal(12d, summary.LastApplyDurationSeconds, 3);
        Assert.True(summary.UpdateWhileHosted);
        Assert.False(summary.RepeatedApplySameInstance);
        Assert.False(summary.RepeatedRemoveSameInstance);
        Assert.False(summary.DisposeThenFresh);

        Assert.Equal(new[] { "Factory", "Initialize", "Update", "ApplyEffect", "Update", "Update", "Update", "RemoveEffect", "Dispose" },
            ledger.ReadEvents().Select(item => item.Stage).ToArray());
        ProbeEvent firstUpdate = ledger.ReadEvents().First(item => item.Stage == "Update");
        Assert.Equal(1, firstUpdate.UpdateCount);
        Assert.Equal("updateMilestone=1", firstUpdate.Detail);
        Assert.Equal(12d, firstUpdate.TimestampSeconds, 3);
        Assert.Equal(new[] { 1, 60, 240, 960 },
            ledger.ReadEvents().Where(item => item.Stage == "Update").Select(item => item.UpdateCount).ToArray());
        ProbeEvent removed = ledger.ReadEvents().Single(item => item.Stage == "RemoveEffect");
        Assert.Equal(12d, removed.SinceApplySeconds, 3);
        Assert.Contains("event=RemoveEffect instance=000001", removed.ToLogLine());
        Assert.Contains("timestamp=25.000 sinceApply=12.000", removed.ToLogLine());
        Assert.All(ledger.ReadEvents(), item => Assert.Equal(probe.InstanceId, item.InstanceId));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(2, false)]
    [InlineData(59, false)]
    [InlineData(60, true)]
    [InlineData(61, false)]
    [InlineData(239, false)]
    [InlineData(240, true)]
    [InlineData(241, false)]
    [InlineData(960, true)]
    [InlineData(961, false)]
    [InlineData(3840, true)]
    [InlineData(3839, false)]
    [InlineData(int.MaxValue, false)]
    public void UpdateLogging_IsSparseMilestonesNotPerFrame(int frame, bool expected)
    {
        Assert.Equal(expected, EffectProbe.ShouldLogUpdate(frame));
    }

    [Fact]
    public void RepeatedTriggers_ReuseSameInstanceAndLastAppliedDurationIsObservable()
    {
        ProbeLedger ledger = new ProbeLedger();
        List<string> lines = new List<string>();
        double now = 1d;
        EffectProbe probe = new EffectProbe(
            OwnerA, "PR01", "OnPrayerUse", "A.PrayerUse.PR01.Modified", "PrayerUsePR01ModifiedEffect",
            "usePrayerDurationModifier=true", lines.Add, ledger, () => now);
        now = 2d; probe.Initialize();
        probe.Update();
        now = 4d; probe.ApplyEffect();
        now = 6d; probe.Update();
        now = 20d; probe.RemoveEffect();
        now = 30d; probe.ApplyEffect();
        now = 40d; probe.RemoveEffect();
        now = 50d; probe.Dispose();

        ProbeLifecycleSummary summary = ProbeInspector.SummarizeProbe(ledger, OwnerA, "A.PrayerUse.PR01.Modified");
        Assert.Equal(1, summary.Instances);
        Assert.Equal(0, summary.HostedInstances);
        Assert.Equal(1, summary.DisposedInstances);
        Assert.Equal(2, summary.Updates);
        Assert.Equal(1, summary.Initializes);
        Assert.Equal(2, summary.Applies);
        Assert.Equal(2, summary.Removes);
        Assert.Equal(1, summary.Disposes);
        Assert.Equal(10d, summary.LastApplyDurationSeconds, 3);
        Assert.True(summary.RepeatedApplySameInstance);
        Assert.True(summary.RepeatedRemoveSameInstance);
        Assert.True(summary.UpdateWhileHosted);
        Assert.All(ledger.ReadEvents(), item => Assert.Equal(1L, item.InstanceId));
        Assert.Contains("repeatedApplySameInstance=true repeatedRemoveSameInstance=true", summary.ToSummaryLine());
        Assert.Contains("lastApplyDuration=10.000", summary.ToSummaryLine());
    }

    [Fact]
    public void DisposeThenDifferentInitialize_ReportsOrderedFreshAndAllocatesNewIds()
    {
        ProbeLedger ledger = new ProbeLedger();
        List<string> lines = new List<string>();
        double now = 1d;
        EffectProbe oldProbe = new EffectProbe(
            OwnerA, "RB01", "OnEquip", "A.Equip.RB01", "EquipRB01Effect", "family=RB",
            lines.Add, ledger, () => now);
        now = 2d; oldProbe.Initialize();
        now = 3d; oldProbe.ApplyEffect();
        now = 4d; oldProbe.Update();
        now = 10d; oldProbe.Dispose();

        now = 20d;
        EffectProbe freshProbe = new EffectProbe(
            OwnerA, "RB01", "OnEquip", "A.Equip.RB01", "EquipRB01Effect", "family=RB",
            lines.Add, ledger, () => now);
        now = 21d; freshProbe.Initialize();
        now = 22d; freshProbe.ApplyEffect();
        now = 23d; freshProbe.Update();

        Assert.NotEqual(oldProbe.InstanceId, freshProbe.InstanceId);
        Assert.True(freshProbe.InstanceId > oldProbe.InstanceId);
        ProbeLifecycleSummary summary = ProbeInspector.SummarizeProbe(ledger, OwnerA, "A.Equip.RB01");
        Assert.Equal(2, summary.Instances);
        Assert.Equal(1, summary.HostedInstances);
        Assert.Equal(1, summary.DisposedInstances);
        Assert.Equal(2, summary.Initializes);
        Assert.Equal(2, summary.Applies);
        Assert.Equal(0, summary.Removes);
        Assert.Equal(1, summary.Disposes);
        Assert.Equal(2, summary.Updates);
        Assert.True(summary.DisposeThenFresh);
        Assert.True(summary.UpdateWhileHosted);

        ReadOnlyCollection<ProbeInstanceSnapshot> instances = ProbeInspector.InstancesFor(ledger, OwnerA, "A.Equip.RB01");
        Assert.False(instances[0].IsHosted);
        Assert.False(instances[0].IsApplied);
        Assert.Equal(1, instances[0].DisposeCount);
        Assert.True(instances[1].IsHosted);
        Assert.True(instances[1].IsApplied);
        Assert.Equal(0, instances[1].DisposeCount);
        Assert.Equal(oldProbe.InstanceId, instances[0].InstanceId);
        Assert.Equal(freshProbe.InstanceId, instances[1].InstanceId);
        Assert.Single(ledger.ReadEvents().Where(item => item.InstanceId == oldProbe.InstanceId && item.Stage == "Initialize"));
        Assert.Single(ledger.ReadEvents().Where(item => item.InstanceId == freshProbe.InstanceId && item.Stage == "Factory"));
        Assert.DoesNotContain(ledger.ReadEvents(), item => item.InstanceId == freshProbe.InstanceId && item.Stage == "Dispose");
    }

    [Fact]
    public void DisposeThenFresh_RequiresDifferentInstanceInitializeAfterDispose()
    {
        ProbeLedger ledger = new ProbeLedger();
        List<string> lines = new List<string>();
        EffectProbe oldProbe = NewProbe(ledger, lines, OwnerA, "A.Equip.RB01", "RB01", "OnEquip", "family=RB");
        EffectProbe freshProbe = NewProbe(ledger, lines, OwnerA, "A.Equip.RB01", "RB01", "OnEquip", "family=RB");
        freshProbe.Initialize();
        oldProbe.Dispose();
        Assert.False(ProbeInspector.SummarizeProbe(ledger, OwnerA, "A.Equip.RB01").DisposeThenFresh);

        // A later factory construction without Initialize is observed, but is not a rebuilt hosted instance.
        NewProbe(ledger, lines, OwnerA, "A.Equip.RB01", "RB01", "OnEquip", "family=RB");
        Assert.False(ProbeInspector.SummarizeProbe(ledger, OwnerA, "A.Equip.RB01").DisposeThenFresh);
    }

    [Fact]
    public void DisposeThenFresh_DoesNotCountSameInstanceInitializeAfterDispose()
    {
        ProbeLedger ledger = new ProbeLedger();
        List<string> lines = new List<string>();
        EffectProbe probe = NewProbe(ledger, lines, OwnerA, "A.Equip.RB01", "RB01", "OnEquip", "family=RB");
        probe.Initialize();
        probe.Dispose();
        probe.Initialize();

        Assert.False(ProbeInspector.SummarizeProbe(ledger, OwnerA, "A.Equip.RB01").DisposeThenFresh);
        Assert.Equal(1, probe.InstanceId);
        Assert.All(ledger.ReadEvents(), item => Assert.Equal(probe.InstanceId, item.InstanceId));
    }

    [Fact]
    public void LedgerSnapshots_AreDetachedReadOnlyAndInspectorScopesOwners()
    {
        ProbeLedger sharedLedger = new ProbeLedger();
        List<string> lines = new List<string>();
        EffectProbe a = NewProbe(sharedLedger, lines, OwnerA, "Shared.Probe", "RB01", "OnEquip", "owner=A");
        ReadOnlyCollection<ProbeEvent> earlierEvents = sharedLedger.ReadEvents();
        ReadOnlyCollection<ProbeInstanceSnapshot> earlierInstances = sharedLedger.ReadInstances();
        a.Initialize();
        a.ApplyEffect();
        EffectProbe b = NewProbe(sharedLedger, lines, OwnerB, "Shared.Probe", "PR01", "OnPrayerUse", "owner=B");
        b.Initialize();
        b.ApplyEffect();

        Assert.Single(earlierEvents);
        Assert.Single(earlierInstances);
        Assert.True(((ICollection<ProbeEvent>)earlierEvents).IsReadOnly);
        Assert.True(((ICollection<ProbeInstanceSnapshot>)earlierInstances).IsReadOnly);
        Assert.Throws<NotSupportedException>(() => ((IList<ProbeEvent>)earlierEvents).Add(sharedLedger.ReadEvents()[0]));
        Assert.Equal(6, sharedLedger.ReadEvents().Count);
        Assert.Equal(2, sharedLedger.ReadInstances().Count);

        ReadOnlyCollection<ProbeEvent> onlyA = ProbeInspector.EventsFor(sharedLedger, OwnerA, "Shared.Probe");
        Assert.Equal(3, onlyA.Count);
        Assert.All(onlyA, item => Assert.Equal(OwnerA, item.Owner));
        Assert.All(ProbeInspector.InstancesFor(sharedLedger, OwnerA, "Shared.Probe"), item => Assert.Equal("RB01", item.ItemId));
        ProbeLifecycleSummary summaryA = ProbeInspector.SummarizeProbe(sharedLedger, OwnerA, "Shared.Probe");
        ProbeLifecycleSummary summaryB = ProbeInspector.SummarizeProbe(sharedLedger, OwnerB, "Shared.Probe");
        Assert.Equal(1, summaryA.Instances);
        Assert.Equal(1, summaryA.Initializes);
        Assert.Equal(1, summaryA.Applies);
        Assert.Equal(1, summaryB.Instances);
        Assert.Equal(1, summaryB.Initializes);
        Assert.Equal(1, summaryB.Applies);
        Assert.Single(ProbeInspector.Summarize(sharedLedger, OwnerA));
        Assert.Single(ProbeInspector.Summarize(sharedLedger, OwnerB));
        Assert.Contains("owner=\"Mod.B.Tests\" probe=\"Shared.Probe\"", ProbeInspector.FormatAll(sharedLedger, OwnerB));
        Assert.DoesNotContain("Mod.A.Tests", ProbeInspector.FormatAll(sharedLedger, OwnerB));
        Assert.Equal(2, sharedLedger.ReadInstances().Count);
        Assert.Equal(6, sharedLedger.ReadEvents().Count);
    }

    [Fact]
    public void ProbeLedger_ExposesOnlyReadOperationsAndNoGameStateMutators()
    {
        MethodInfo[] methods = typeof(ProbeLedger).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        Assert.Equal(new[] { "ReadEvents", "ReadInstances" }, methods.Select(method => method.Name).OrderBy(name => name).ToArray());
        Assert.Empty(typeof(ProbeLedger).GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance));
        Assert.All(methods, method => Assert.Empty(method.GetParameters()));
        PropertyInfo shared = typeof(ProbeJournal).GetProperty("Shared", BindingFlags.Public | BindingFlags.Static);
        Assert.NotNull(shared);
        Assert.Null(shared.SetMethod);
        Assert.Same(ProbeJournal.Shared, ProbeJournal.Shared);
        Assert.IsType<ProbeLedger>(ProbeJournal.Shared);
    }

    [Fact]
    public void ProbeStages_HaveStableMarkerNames()
    {
        Assert.Equal("Factory", ProbeStages.Factory);
        Assert.Equal("Initialize", ProbeStages.Initialize);
        Assert.Equal("ApplyEffect", ProbeStages.ApplyEffect);
        Assert.Equal("RemoveEffect", ProbeStages.RemoveEffect);
        Assert.Equal("Dispose", ProbeStages.Dispose);
        Assert.Equal("Update", ProbeStages.Update);
    }

    private static EffectProbe NewProbe(
        ProbeLedger ledger, List<string> lines, string owner, string label, string item,
        string trigger, string metadata)
    {
        return new EffectProbe(
            owner, item, trigger, label, label + ".Effect", metadata,
            lines.Add, ledger, () => 0d);
    }
}
