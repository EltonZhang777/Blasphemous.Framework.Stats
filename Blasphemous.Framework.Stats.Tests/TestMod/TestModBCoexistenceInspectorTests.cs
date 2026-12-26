using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.Framework.Stats.TestModB.Verification;
using System;
using System.Collections.Generic;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests.TestMod;

public class TestModBCoexistenceInspectorTests
{
    private const string OwnerA = "Mod.A.ProbeTests";
    private const string OwnerB = "Mod.B.ProbeTests";
    private const string ProbeAEquip = "A.Equip.RB01";
    private const string ProbeBEquip = "B.Additive.Equip.RB01";
    private const string ProbeAOnce = "A.Acquire.RB01.Once";
    private const string ProbeBOnce = "B.Conflict.Acquire.RB01.Once";

    [Fact]
    public void InspectAdditive_BothInitializedAndApplied_ReportsBothAuthorApplyMarkers()
    {
        ProbeLedger ledger = new ProbeLedger();
        EffectProbe probeB = NewProbe(ledger, OwnerB, "RB01", "OnEquip", ProbeBEquip, "BEffect");
        EffectProbe probeA = NewProbe(ledger, OwnerA, "RB01", "OnEquip", ProbeAEquip, "AEffect");
        probeB.Initialize();
        probeA.Initialize();
        probeB.ApplyEffect();
        probeA.ApplyEffect();

        CoexistencePairObservation observation = CoexistenceInspector.InspectAdditive(
            ledger, OwnerB, ProbeBEquip, OwnerA, ProbeAEquip, "RB01", "OnEquip");

        Assert.Equal(CoexistenceInspector.BothApplyMarkersStatus, observation.Status);
        Assert.True(observation.BothApplyMarkersObserved);
        Assert.Equal(OwnerB, observation.OwnerB);
        Assert.Equal(ProbeBEquip, observation.ProbeB);
        Assert.Equal(OwnerA, observation.OwnerA);
        Assert.Equal(ProbeAEquip, observation.ProbeA);
        Assert.Equal("RB01", observation.ItemId);
        Assert.Equal("OnEquip", observation.Trigger);
        Assert.Equal(1, observation.BInstances);
        Assert.Equal(1, observation.BInitializes);
        Assert.Equal(1, observation.BApplies);
        Assert.Equal(0, observation.BDisposes);
        Assert.Equal(1, observation.AInstances);
        Assert.Equal(1, observation.AInitializes);
        Assert.Equal(1, observation.AApplies);
        Assert.Equal(0, observation.ADisposes);

        string line = observation.ToLogLine();
        Assert.StartsWith("[StatsBCoexistence] check=additive ", line);
        Assert.Contains("status=\"BOTH_MODS_APPLY_MARKERS_OBSERVED\"", line);
        Assert.Contains("bothApplyMarkersObserved=true", line);
        Assert.Contains("bInstances=1 bInitializes=1 bApplies=1 bDisposes=0", line);
        Assert.Contains("aInstances=1 aInitializes=1 aApplies=1 aDisposes=0", line);
        Assert.Contains("classification=\"author-callback-markers-only-not-gameplay-pass\"", line);
    }

    [Fact]
    public void InspectAdditive_ApplyMarkersRemainHistoricalSignalsAfterDispose()
    {
        ProbeLedger ledger = new ProbeLedger();
        EffectProbe probeB = NewProbe(ledger, OwnerB, "RB01", "OnEquip", ProbeBEquip, "BEffect");
        EffectProbe probeA = NewProbe(ledger, OwnerA, "RB01", "OnEquip", ProbeAEquip, "AEffect");
        probeB.Initialize();
        probeA.Initialize();
        probeB.ApplyEffect();
        probeA.ApplyEffect();
        probeB.Dispose();

        CoexistencePairObservation observation = CoexistenceInspector.InspectAdditive(
            ledger, OwnerB, ProbeBEquip, OwnerA, ProbeAEquip, "RB01", "OnEquip");

        Assert.Equal(CoexistenceInspector.BothApplyMarkersStatus, observation.Status);
        Assert.True(observation.BothApplyMarkersObserved);
        Assert.Equal(1, observation.BDisposes);
        Assert.Equal(0, observation.ADisposes);
        Assert.Contains("bDisposes=1", observation.ToLogLine());
    }

    [Fact]
    public void InspectAdditive_NoInstances_ReportsNoMatchingProbes()
    {
        CoexistencePairObservation observation = InspectAdditive(new ProbeLedger());

        Assert.Equal("NO_MATCHING_PROBE_INSTANCES", observation.Status);
        Assert.False(observation.BothApplyMarkersObserved);
        Assert.Equal(0, observation.BInstances);
        Assert.Equal(0, observation.AInstances);
        Assert.Contains("status=\"NO_MATCHING_PROBE_INSTANCES\"", observation.ToLogLine());
    }

    [Fact]
    public void InspectAdditive_FactoryOnlyProbes_ReportFactoryMarkersPending()
    {
        ProbeLedger ledger = new ProbeLedger();
        NewProbe(ledger, OwnerB, "RB01", "OnEquip", ProbeBEquip, "BEffect");
        NewProbe(ledger, OwnerA, "RB01", "OnEquip", ProbeAEquip, "AEffect");

        CoexistencePairObservation observation = InspectAdditive(ledger);

        Assert.Equal("FACTORY_ONLY_MARKERS_PENDING", observation.Status);
        Assert.False(observation.BothApplyMarkersObserved);
        Assert.Equal(1, observation.BInstances);
        Assert.Equal(1, observation.AInstances);
        Assert.Equal(0, observation.BApplies);
        Assert.Equal(0, observation.AApplies);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void InspectAdditive_InitializeOnlyOnBothSides_IsNotAnApplyMarker(bool initializeB, bool initializeA)
    {
        ProbeLedger ledger = new ProbeLedger();
        EffectProbe probeB = NewProbe(ledger, OwnerB, "RB01", "OnEquip", ProbeBEquip, "BEffect");
        EffectProbe probeA = NewProbe(ledger, OwnerA, "RB01", "OnEquip", ProbeAEquip, "AEffect");
        if (initializeB) probeB.Initialize();
        if (initializeA) probeA.Initialize();

        CoexistencePairObservation observation = InspectAdditive(ledger);

        Assert.Equal("INITIALIZED_NO_APPLY_MARKERS_PENDING", observation.Status);
        Assert.False(observation.BothApplyMarkersObserved);
        Assert.Equal(initializeB ? 1 : 0, observation.BInitializes);
        Assert.Equal(initializeA ? 1 : 0, observation.AInitializes);
        Assert.Equal(0, observation.BApplies);
        Assert.Equal(0, observation.AApplies);
    }

    [Theory]
    [InlineData(true, false, "B_APPLY_MARKERS_ONLY_A_PENDING")]
    [InlineData(false, true, "A_APPLY_MARKERS_ONLY_B_PENDING")]
    public void InspectAdditive_OneSidedApply_NamesWhichModStillNeedsItsMarker(
        bool applyB, bool applyA, string expected)
    {
        ProbeLedger ledger = new ProbeLedger();
        EffectProbe probeB = NewProbe(ledger, OwnerB, "RB01", "OnEquip", ProbeBEquip, "BEffect");
        EffectProbe probeA = NewProbe(ledger, OwnerA, "RB01", "OnEquip", ProbeAEquip, "AEffect");
        probeB.Initialize();
        probeA.Initialize();
        if (applyB) probeB.ApplyEffect();
        if (applyA) probeA.ApplyEffect();

        CoexistencePairObservation observation = InspectAdditive(ledger);

        Assert.Equal(expected, observation.Status);
        Assert.False(observation.BothApplyMarkersObserved);
        Assert.Equal(applyB ? 1 : 0, observation.BApplies);
        Assert.Equal(applyA ? 1 : 0, observation.AApplies);
    }

    [Fact]
    public void InspectAdditive_ApplyWithoutInitialize_DoesNotCountAsApplyMarker()
    {
        ProbeLedger ledger = new ProbeLedger();
        EffectProbe probeB = NewProbe(ledger, OwnerB, "RB01", "OnEquip", ProbeBEquip, "BEffect");
        EffectProbe probeA = NewProbe(ledger, OwnerA, "RB01", "OnEquip", ProbeAEquip, "AEffect");
        probeB.ApplyEffect();
        probeA.Initialize();
        probeA.ApplyEffect();

        CoexistencePairObservation observation = InspectAdditive(ledger);

        Assert.Equal("A_APPLY_MARKERS_ONLY_B_PENDING", observation.Status);
        Assert.False(observation.BothApplyMarkersObserved);
        Assert.Equal(1, observation.BInstances);
        Assert.Equal(0, observation.BInitializes);
        Assert.Equal(1, observation.BApplies);
        Assert.Equal(1, observation.AInitializes);
        Assert.Equal(1, observation.AApplies);
    }

    [Fact]
    public void InspectAdditive_ApplyBeforeInitializeOnBothSides_DoesNotCountAsCoexistence()
    {
        // Both snapshots have InitializeCount=1 and ApplyCount=1, but each ApplyEffect precedes
        // its only Initialize. Aggregate counters alone must not produce a false positive.
        ProbeLedger ledger = new ProbeLedger();
        EffectProbe probeB = NewProbe(ledger, OwnerB, "RB01", "OnEquip", ProbeBEquip, "BEffect");
        EffectProbe probeA = NewProbe(ledger, OwnerA, "RB01", "OnEquip", ProbeAEquip, "AEffect");
        probeB.ApplyEffect();
        probeB.Initialize();
        probeA.ApplyEffect();
        probeA.Initialize();

        CoexistencePairObservation observation = InspectAdditive(ledger);

        Assert.Equal("APPLY_BEFORE_INITIALIZE_MARKERS_UNORDERED", observation.Status);
        Assert.False(observation.BothApplyMarkersObserved);
        Assert.Equal(1, observation.BInstances);
        Assert.Equal(1, observation.BInitializes);
        Assert.Equal(1, observation.BApplies);
        Assert.Equal(1, observation.AInstances);
        Assert.Equal(1, observation.AInitializes);
        Assert.Equal(1, observation.AApplies);
        string line = observation.ToLogLine();
        Assert.Contains("status=\"APPLY_BEFORE_INITIALIZE_MARKERS_UNORDERED\"", line);
        Assert.Contains("bothApplyMarkersObserved=false", line);
        Assert.Contains("ordering=\"initialize-before-applyeffect-same-instance\"", line);
        Assert.Contains("classification=\"author-callback-markers-only-not-gameplay-pass\"", line);
    }

    [Theory]
    [InlineData(true, "A_APPLY_MARKERS_ONLY_B_PENDING")]
    [InlineData(false, "B_APPLY_MARKERS_ONLY_A_PENDING")]
    public void InspectAdditive_ApplyBeforeInitializeOnOneSide_LeavesOnlyValidSideObserved(
        bool reverseB, string expected)
    {
        ProbeLedger ledger = new ProbeLedger();
        EffectProbe probeB = NewProbe(ledger, OwnerB, "RB01", "OnEquip", ProbeBEquip, "BEffect");
        EffectProbe probeA = NewProbe(ledger, OwnerA, "RB01", "OnEquip", ProbeAEquip, "AEffect");
        if (reverseB)
        {
            probeB.ApplyEffect();
            probeB.Initialize();
            Apply(probeA);
        }
        else
        {
            Apply(probeB);
            probeA.ApplyEffect();
            probeA.Initialize();
        }

        CoexistencePairObservation observation = InspectAdditive(ledger);

        Assert.Equal(expected, observation.Status);
        Assert.False(observation.BothApplyMarkersObserved);
        Assert.Equal(1, observation.BInitializes);
        Assert.Equal(1, observation.BApplies);
        Assert.Equal(1, observation.AInitializes);
        Assert.Equal(1, observation.AApplies);
    }

    [Fact]
    public void InspectAdditive_EarlierUnorderedApplyFollowedBySameInstanceOrderedPair_IsObserved()
    {
        ProbeLedger ledger = new ProbeLedger();
        EffectProbe probeB = NewProbe(ledger, OwnerB, "RB01", "OnEquip", ProbeBEquip, "BEffect");
        EffectProbe probeA = NewProbe(ledger, OwnerA, "RB01", "OnEquip", ProbeAEquip, "AEffect");
        probeB.ApplyEffect();
        probeB.Initialize();
        probeB.ApplyEffect();
        Apply(probeA);

        CoexistencePairObservation observation = InspectAdditive(ledger);

        Assert.Equal(CoexistenceInspector.BothApplyMarkersStatus, observation.Status);
        Assert.True(observation.BothApplyMarkersObserved);
        Assert.Equal(1, observation.BInitializes);
        Assert.Equal(2, observation.BApplies);
        Assert.Equal(1, observation.AInitializes);
        Assert.Equal(1, observation.AApplies);
    }

    [Fact]
    public void InspectAdditive_SplitInitializeAndApplyOnBothSides_ReportsUnorderedMarkers()
    {
        ProbeLedger ledger = new ProbeLedger();
        EffectProbe initializeB = NewProbe(ledger, OwnerB, "RB01", "OnEquip", ProbeBEquip, "BInitialize");
        EffectProbe applyB = NewProbe(ledger, OwnerB, "RB01", "OnEquip", ProbeBEquip, "BApply");
        EffectProbe initializeA = NewProbe(ledger, OwnerA, "RB01", "OnEquip", ProbeAEquip, "AInitialize");
        EffectProbe applyA = NewProbe(ledger, OwnerA, "RB01", "OnEquip", ProbeAEquip, "AApply");
        initializeB.Initialize();
        applyB.ApplyEffect();
        initializeA.Initialize();
        applyA.ApplyEffect();

        CoexistencePairObservation observation = InspectAdditive(ledger);

        Assert.Equal("APPLY_BEFORE_INITIALIZE_MARKERS_UNORDERED", observation.Status);
        Assert.False(observation.BothApplyMarkersObserved);
        Assert.Equal(2, observation.BInstances);
        Assert.Equal(1, observation.BInitializes);
        Assert.Equal(1, observation.BApplies);
        Assert.Equal(2, observation.AInstances);
        Assert.Equal(1, observation.AInitializes);
        Assert.Equal(1, observation.AApplies);
    }

    [Theory]
    [InlineData(true, "A_APPLY_MARKERS_ONLY_B_PENDING")]
    [InlineData(false, "B_APPLY_MARKERS_ONLY_A_PENDING")]
    public void InspectAdditive_InitializeAndApplyOnSeparateInstances_DoNotPairAcrossInstances(
        bool splitB, string expected)
    {
        ProbeLedger ledger = new ProbeLedger();
        EffectProbe splitInitialize = NewProbe(
            ledger, splitB ? OwnerB : OwnerA, "RB01", "OnEquip", splitB ? ProbeBEquip : ProbeAEquip, "Split");
        EffectProbe splitApply = NewProbe(
            ledger, splitB ? OwnerB : OwnerA, "RB01", "OnEquip", splitB ? ProbeBEquip : ProbeAEquip, "Split");
        splitInitialize.Initialize();
        splitApply.ApplyEffect();
        EffectProbe validPeer = splitB
            ? NewProbe(ledger, OwnerA, "RB01", "OnEquip", ProbeAEquip, "AEffect")
            : NewProbe(ledger, OwnerB, "RB01", "OnEquip", ProbeBEquip, "BEffect");
        validPeer.Initialize();
        validPeer.ApplyEffect();

        CoexistencePairObservation observation = InspectAdditive(ledger);

        Assert.Equal(expected, observation.Status);
        Assert.False(observation.BothApplyMarkersObserved);
        Assert.Equal(splitB ? 2 : 1, observation.BInstances);
        Assert.Equal(1, observation.BInitializes);
        Assert.Equal(1, observation.BApplies);
        Assert.Equal(splitB ? 1 : 2, observation.AInstances);
        Assert.Equal(1, observation.AInitializes);
        Assert.Equal(1, observation.AApplies);
        Assert.Contains("bothApplyMarkersObserved=false", observation.ToLogLine());
    }

    [Fact]
    public void InspectAdditive_MismatchedOwnerProbeItemOrTrigger_IsNeverMatched()
    {
        ProbeLedger ledger = new ProbeLedger();
        EffectProbe wrongOwner = NewProbe(ledger, "Other.Owner", "RB01", "OnEquip", ProbeBEquip, "Other");
        EffectProbe wrongProbe = NewProbe(ledger, OwnerB, "RB01", "OnEquip", "B.Other.Probe", "Other");
        EffectProbe wrongItem = NewProbe(ledger, OwnerB, "PR01", "OnEquip", ProbeBEquip, "Other");
        EffectProbe wrongTrigger = NewProbe(ledger, OwnerA, "RB01", "OnAcquire", ProbeAEquip, "Other");
        Apply(wrongOwner, wrongProbe, wrongItem, wrongTrigger);

        CoexistencePairObservation observation = InspectAdditive(ledger);

        Assert.Equal("NO_MATCHING_PROBE_INSTANCES", observation.Status);
        Assert.Equal(0, observation.BInstances);
        Assert.Equal(0, observation.AInstances);

        EffectProbe matchingB = NewProbe(ledger, OwnerB, "RB01", "OnEquip", ProbeBEquip, "BEffect");
        EffectProbe matchingA = NewProbe(ledger, OwnerA, "RB01", "OnEquip", ProbeAEquip, "AEffect");
        Apply(matchingB, matchingA);
        CoexistencePairObservation matched = InspectAdditive(ledger);
        Assert.Equal(CoexistenceInspector.BothApplyMarkersStatus, matched.Status);
        Assert.Equal(1, matched.BInstances);
        Assert.Equal(1, matched.BApplies);
        Assert.Equal(1, matched.AInstances);
        Assert.Equal(1, matched.AApplies);
    }

    [Fact]
    public void InspectConflict_FactoryOnlyCompetitorAndInitializedPeer_ReportsDiscardAndIntactSignals()
    {
        ProbeLedger ledger = new ProbeLedger();
        NewProbe(ledger, OwnerB, "RB01", "OnAcquire", ProbeBOnce, "Competing");
        EffectProbe acceptedA = NewProbe(ledger, OwnerA, "RB01", "OnAcquire", ProbeAOnce, "Accepted");
        acceptedA.Initialize();
        acceptedA.ApplyEffect();

        ConflictCoexistenceObservation observation = CoexistenceInspector.InspectConflict(
            ledger, OwnerB, ProbeBOnce, OwnerA, ProbeAOnce, "RB01", "OnAcquire");

        Assert.Equal(CoexistenceInspector.ConflictDiscardedAcceptedOnceStatus, observation.Status);
        Assert.True(observation.CompetitorOnlyFactoryDiscarded);
        Assert.True(observation.AcceptedOnceIntactObserved);
        Assert.Equal(1, observation.CompetitorInstances);
        Assert.Equal(0, observation.CompetitorInitializes);
        Assert.Equal(0, observation.CompetitorApplies);
        Assert.Equal(0, observation.CompetitorRemoves);
        Assert.Equal(0, observation.CompetitorUpdates);
        Assert.Equal(0, observation.CompetitorDisposes);
        Assert.Equal(1, observation.AcceptedInstances);
        Assert.Equal(1, observation.AcceptedInitializes);
        Assert.Equal(1, observation.AcceptedApplies);
        Assert.Equal(0, observation.AcceptedDisposes);

        string line = observation.ToLogLine();
        Assert.StartsWith("[StatsBCoexistence] check=once-only-conflict ", line);
        Assert.Contains("status=\"B_FACTORY_ONLY_DISCARD_SIGNAL_AND_A_ONCE_INITIALIZED\"", line);
        Assert.Contains("competitorOnlyFactoryDiscarded=true", line);
        Assert.Contains("acceptedOnceIntactObserved=true", line);
        Assert.Contains("diagnosticVisibility=\"external-log-only-not-proven-by-probe\"", line);
        Assert.Contains("classification=\"author-callback-markers-only-not-gameplay-pass\"", line);
    }

    [Fact]
    public void InspectConflict_PeerInitializeWithoutApply_IsStillAnIntactInitializedSignal()
    {
        ProbeLedger ledger = new ProbeLedger();
        NewProbe(ledger, OwnerB, "RB01", "OnAcquire", ProbeBOnce, "Competing");
        EffectProbe acceptedA = NewProbe(ledger, OwnerA, "RB01", "OnAcquire", ProbeAOnce, "Accepted");
        acceptedA.Initialize();

        ConflictCoexistenceObservation observation = CoexistenceInspector.InspectConflict(
            ledger, OwnerB, ProbeBOnce, OwnerA, ProbeAOnce, "RB01", "OnAcquire");

        Assert.Equal(CoexistenceInspector.ConflictDiscardedAcceptedOnceStatus, observation.Status);
        Assert.True(observation.CompetitorOnlyFactoryDiscarded);
        Assert.True(observation.AcceptedOnceIntactObserved);
        Assert.Equal(0, observation.AcceptedApplies);
        Assert.Contains("acceptedApplies=0 acceptedDisposes=0", observation.ToLogLine());
    }

    [Fact]
    public void InspectConflict_AcceptedPeerFactoryOnly_ReportsInitializePending()
    {
        ProbeLedger ledger = new ProbeLedger();
        NewProbe(ledger, OwnerB, "RB01", "OnAcquire", ProbeBOnce, "Competing");
        NewProbe(ledger, OwnerA, "RB01", "OnAcquire", ProbeAOnce, "Accepted");

        ConflictCoexistenceObservation observation = CoexistenceInspector.InspectConflict(
            ledger, OwnerB, ProbeBOnce, OwnerA, ProbeAOnce, "RB01", "OnAcquire");

        Assert.Equal("B_FACTORY_ONLY_DISCARD_ACCEPTED_INITIALIZE_PENDING", observation.Status);
        Assert.True(observation.CompetitorOnlyFactoryDiscarded);
        Assert.False(observation.AcceptedOnceIntactObserved);
        Assert.Equal(1, observation.AcceptedInstances);
        Assert.Equal(0, observation.AcceptedInitializes);
        Assert.Contains("acceptedOnceIntactObserved=false", observation.ToLogLine());
    }

    [Fact]
    public void InspectConflict_AcceptedPeerDisposed_IsNotReportedAsIntact()
    {
        ProbeLedger ledger = new ProbeLedger();
        NewProbe(ledger, OwnerB, "RB01", "OnAcquire", ProbeBOnce, "Competing");
        EffectProbe acceptedA = NewProbe(ledger, OwnerA, "RB01", "OnAcquire", ProbeAOnce, "Accepted");
        acceptedA.Initialize();
        acceptedA.Dispose();

        ConflictCoexistenceObservation observation = CoexistenceInspector.InspectConflict(
            ledger, OwnerB, ProbeBOnce, OwnerA, ProbeAOnce, "RB01", "OnAcquire");

        Assert.Equal("B_FACTORY_ONLY_DISCARD_ACCEPTED_ONCE_DISPOSED", observation.Status);
        Assert.True(observation.CompetitorOnlyFactoryDiscarded);
        Assert.False(observation.AcceptedOnceIntactObserved);
        Assert.Equal(1, observation.AcceptedInitializes);
        Assert.Equal(1, observation.AcceptedDisposes);
        Assert.Contains("acceptedOnceIntactObserved=false", observation.ToLogLine());
    }

    [Fact]
    public void InspectConflict_NoAcceptedPeerObserved_ReportsPeerNotObserved()
    {
        ProbeLedger ledger = new ProbeLedger();
        NewProbe(ledger, OwnerB, "RB01", "OnAcquire", ProbeBOnce, "Competing");

        ConflictCoexistenceObservation observation = CoexistenceInspector.InspectConflict(
            ledger, OwnerB, ProbeBOnce, OwnerA, ProbeAOnce, "RB01", "OnAcquire");

        Assert.Equal("B_FACTORY_ONLY_DISCARD_ACCEPTED_FACTORY_NOT_OBSERVED", observation.Status);
        Assert.True(observation.CompetitorOnlyFactoryDiscarded);
        Assert.False(observation.AcceptedOnceIntactObserved);
        Assert.Equal(0, observation.AcceptedInstances);
    }

    [Fact]
    public void InspectConflict_NoCompetitorFactory_IsPendingEvenWhenPeerIsIntact()
    {
        ProbeLedger ledger = new ProbeLedger();
        EffectProbe acceptedA = NewProbe(ledger, OwnerA, "RB01", "OnAcquire", ProbeAOnce, "Accepted");
        acceptedA.Initialize();

        ConflictCoexistenceObservation observation = CoexistenceInspector.InspectConflict(
            ledger, OwnerB, ProbeBOnce, OwnerA, ProbeAOnce, "RB01", "OnAcquire");

        Assert.Equal("NO_B_COMPETITOR_FACTORY_OBSERVED", observation.Status);
        Assert.False(observation.CompetitorOnlyFactoryDiscarded);
        Assert.True(observation.AcceptedOnceIntactObserved);
        Assert.Equal(0, observation.CompetitorInstances);
    }

    [Fact]
    public void InspectConflict_MultipleFactoryOnlyCompetitors_AreNotASingleDiscardedAttempt()
    {
        ProbeLedger ledger = new ProbeLedger();
        NewProbe(ledger, OwnerB, "RB01", "OnAcquire", ProbeBOnce, "CompetingOne");
        NewProbe(ledger, OwnerB, "RB01", "OnAcquire", ProbeBOnce, "CompetingTwo");
        EffectProbe acceptedA = NewProbe(ledger, OwnerA, "RB01", "OnAcquire", ProbeAOnce, "Accepted");
        acceptedA.Initialize();

        ConflictCoexistenceObservation observation = CoexistenceInspector.InspectConflict(
            ledger, OwnerB, ProbeBOnce, OwnerA, ProbeAOnce, "RB01", "OnAcquire");

        Assert.Equal("B_COMPETITOR_FACTORY_INSTANCE_COUNT_UNEXPECTED", observation.Status);
        Assert.False(observation.CompetitorOnlyFactoryDiscarded);
        Assert.True(observation.AcceptedOnceIntactObserved);
        Assert.Equal(2, observation.CompetitorInstances);
    }

    [Theory]
    [InlineData("Initialize", 1, 0, 0, 0, 0)]
    [InlineData("ApplyEffect", 0, 1, 0, 0, 0)]
    [InlineData("RemoveEffect", 0, 0, 1, 0, 0)]
    [InlineData("Update", 0, 0, 0, 1, 0)]
    [InlineData("Dispose", 0, 0, 0, 0, 1)]
    public void InspectConflict_AnyCompetitorLifecycleCallback_IsUnexpected(
        string callback, int initializes, int applies, int removes, int updates, int disposes)
    {
        ProbeLedger ledger = new ProbeLedger();
        EffectProbe competitor = NewProbe(ledger, OwnerB, "RB01", "OnAcquire", ProbeBOnce, "Competing");
        EffectProbe acceptedA = NewProbe(ledger, OwnerA, "RB01", "OnAcquire", ProbeAOnce, "Accepted");
        acceptedA.Initialize();
        switch (callback)
        {
            case "Initialize": competitor.Initialize(); break;
            case "ApplyEffect": competitor.ApplyEffect(); break;
            case "RemoveEffect": competitor.RemoveEffect(); break;
            case "Update": competitor.Update(); break;
            case "Dispose": competitor.Dispose(); break;
            default: throw new InvalidOperationException("Unexpected callback " + callback);
        }

        ConflictCoexistenceObservation observation = CoexistenceInspector.InspectConflict(
            ledger, OwnerB, ProbeBOnce, OwnerA, ProbeAOnce, "RB01", "OnAcquire");

        Assert.Equal("B_COMPETITOR_LIFECYCLE_MARKERS_OBSERVED_UNEXPECTED", observation.Status);
        Assert.False(observation.CompetitorOnlyFactoryDiscarded);
        Assert.True(observation.AcceptedOnceIntactObserved);
        Assert.Equal(initializes, observation.CompetitorInitializes);
        Assert.Equal(applies, observation.CompetitorApplies);
        Assert.Equal(removes, observation.CompetitorRemoves);
        Assert.Equal(updates, observation.CompetitorUpdates);
        Assert.Equal(disposes, observation.CompetitorDisposes);
        Assert.Contains("competitorOnlyFactoryDiscarded=false", observation.ToLogLine());
    }

    [Fact]
    public void InspectConflict_MismatchedOwnerProbeItemOrTrigger_IsNeverMatched()
    {
        ProbeLedger ledger = new ProbeLedger();
        EffectProbe wrongOwner = NewProbe(ledger, "Other.Owner", "RB01", "OnAcquire", ProbeBOnce, "Other");
        EffectProbe wrongProbe = NewProbe(ledger, OwnerB, "RB01", "OnAcquire", "B.Other.Probe", "Other");
        EffectProbe wrongItem = NewProbe(ledger, OwnerB, "RB01", "OnEquip", ProbeBOnce, "Other");
        EffectProbe wrongTrigger = NewProbe(ledger, OwnerA, "PR01", "OnAcquire", ProbeAOnce, "Other");
        Apply(wrongOwner, wrongProbe, wrongItem, wrongTrigger);

        ConflictCoexistenceObservation observation = CoexistenceInspector.InspectConflict(
            ledger, OwnerB, ProbeBOnce, OwnerA, ProbeAOnce, "RB01", "OnAcquire");

        Assert.Equal("NO_B_COMPETITOR_FACTORY_OBSERVED", observation.Status);
        Assert.False(observation.CompetitorOnlyFactoryDiscarded);
        Assert.False(observation.AcceptedOnceIntactObserved);
        Assert.Equal(0, observation.CompetitorInstances);
        Assert.Equal(0, observation.AcceptedInstances);

        EffectProbe matchingB = NewProbe(ledger, OwnerB, "RB01", "OnAcquire", ProbeBOnce, "Competing");
        EffectProbe matchingA = NewProbe(ledger, OwnerA, "RB01", "OnAcquire", ProbeAOnce, "Accepted");
        matchingA.Initialize();
        ConflictCoexistenceObservation matched = CoexistenceInspector.InspectConflict(
            ledger, OwnerB, ProbeBOnce, OwnerA, ProbeAOnce, "RB01", "OnAcquire");
        Assert.Equal(CoexistenceInspector.ConflictDiscardedAcceptedOnceStatus, matched.Status);
        Assert.Equal(1, matched.CompetitorInstances);
        Assert.Equal(1, matched.AcceptedInstances);
    }

    [Fact]
    public void InspectConflict_MultipleAcceptedInstancesWithAnyDispose_IsNotReportedAsIntact()
    {
        ProbeLedger ledger = new ProbeLedger();
        NewProbe(ledger, OwnerB, "RB01", "OnAcquire", ProbeBOnce, "Competing");
        EffectProbe oldA = NewProbe(ledger, OwnerA, "RB01", "OnAcquire", ProbeAOnce, "AcceptedOld");
        oldA.Initialize();
        oldA.Dispose();
        EffectProbe freshA = NewProbe(ledger, OwnerA, "RB01", "OnAcquire", ProbeAOnce, "AcceptedFresh");
        freshA.Initialize();

        ConflictCoexistenceObservation observation = CoexistenceInspector.InspectConflict(
            ledger, OwnerB, ProbeBOnce, OwnerA, ProbeAOnce, "RB01", "OnAcquire");

        Assert.Equal("B_FACTORY_ONLY_DISCARD_ACCEPTED_ONCE_DISPOSED", observation.Status);
        Assert.False(observation.AcceptedOnceIntactObserved);
        Assert.Equal(2, observation.AcceptedInstances);
        Assert.Equal(2, observation.AcceptedInitializes);
        Assert.Equal(1, observation.AcceptedDisposes);
    }

    [Fact]
    public void Inspectors_RejectNullLedgerAndEmptyIdentityOrTargetArguments()
    {
        ProbeLedger ledger = new ProbeLedger();
        Assert.Throws<ArgumentNullException>(() =>
            CoexistenceInspector.InspectAdditive(null!, OwnerB, ProbeBEquip, OwnerA, ProbeAEquip, "RB01", "OnEquip"));
        Assert.Throws<ArgumentNullException>(() =>
            CoexistenceInspector.InspectConflict(null!, OwnerB, ProbeBOnce, OwnerA, ProbeAOnce, "RB01", "OnAcquire"));

        Assert.Throws<ArgumentException>(() =>
            CoexistenceInspector.InspectAdditive(ledger, "", ProbeBEquip, OwnerA, ProbeAEquip, "RB01", "OnEquip"));
        Assert.Throws<ArgumentException>(() =>
            CoexistenceInspector.InspectAdditive(ledger, OwnerB, ProbeBEquip, OwnerA, ProbeAEquip, "RB01", null!));
        Assert.Throws<ArgumentException>(() =>
            CoexistenceInspector.InspectConflict(ledger, OwnerB, ProbeBOnce, OwnerA, "", "RB01", "OnAcquire"));
        Assert.Throws<ArgumentException>(() =>
            CoexistenceInspector.InspectConflict(ledger, OwnerB, ProbeBOnce, OwnerA, ProbeAOnce, null!, "OnAcquire"));
    }

    private static CoexistencePairObservation InspectAdditive(ProbeLedger ledger)
    {
        return CoexistenceInspector.InspectAdditive(
            ledger, OwnerB, ProbeBEquip, OwnerA, ProbeAEquip, "RB01", "OnEquip");
    }

    private static EffectProbe NewProbe(
        ProbeLedger ledger, string owner, string itemId, string trigger, string probe, string effect)
    {
        List<string> lines = new List<string>();
        double now = 1d;
        return new EffectProbe(
            owner, itemId, trigger, probe, effect, "test-only-pure-helper",
            lines.Add, ledger, () => now);
    }

    private static void Apply(params EffectProbe[] probes)
    {
        foreach (EffectProbe probe in probes)
        {
            probe.Initialize();
            probe.ApplyEffect();
        }
    }
}
