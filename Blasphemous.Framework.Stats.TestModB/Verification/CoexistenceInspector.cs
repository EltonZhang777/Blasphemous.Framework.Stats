using Blasphemous.Framework.Stats.TestMod.Probing;
using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.TestModB.Verification;

/// <summary>
/// Pure, read-only ordered-marker evaluators over a caller-supplied shared probe ledger. They use
/// only TestMod A's public probing helpers and never mutate the ledger, game state, or Stats
/// registration state.
/// </summary>
public static class CoexistenceInspector
{
    private const string UnorderedApplyMarkersStatus = "APPLY_BEFORE_INITIALIZE_MARKERS_UNORDERED";

    /// <summary>
    /// Status returned when both matched probe streams each have an Initialize marker followed
    /// by an ApplyEffect marker on the same instance.
    /// </summary>
    public const string BothApplyMarkersStatus = "BOTH_MODS_APPLY_MARKERS_OBSERVED";
    /// <summary>Status returned when the competing factory was discarded and the A peer initialized without disposal.</summary>
    public const string ConflictDiscardedAcceptedOnceStatus =
        "B_FACTORY_ONLY_DISCARD_SIGNAL_AND_A_ONCE_INITIALIZED";

    /// <summary>
    /// Reads detached snapshots and the ledger-ordered event stream for one B probe and one A
    /// probe, matching exact owner, probe label, item, and trigger. An apply marker qualifies on
    /// one side only when at least one Initialize event is followed later in ledger order by an
    /// ApplyEffect event on the same instance identity. Counters alone never qualify, and pairing
    /// across different instances or ApplyEffect before Initialize does not qualify. A qualifying
    /// historical pair remains observed after Dispose. Apply markers are author callbacks only
    /// and do not prove visible gameplay effects.
    /// </summary>
    public static CoexistencePairObservation InspectAdditive(
        ProbeLedger ledger, string ownerB, string probeB, string ownerA, string probeA, string itemId, string trigger)
    {
        if (ledger == null) throw new ArgumentNullException(nameof(ledger));
        ownerB = Required(ownerB, nameof(ownerB));
        probeB = Required(probeB, nameof(probeB));
        ownerA = Required(ownerA, nameof(ownerA));
        probeA = Required(probeA, nameof(probeA));
        itemId = Required(itemId, nameof(itemId));
        trigger = Required(trigger, nameof(trigger));

        AdditiveSideEvidence b = ReadAdditiveSide(ledger, ownerB, probeB, itemId, trigger);
        AdditiveSideEvidence a = ReadAdditiveSide(ledger, ownerA, probeA, itemId, trigger);

        string status;
        if (b.OrderedApplyMarkersObserved && a.OrderedApplyMarkersObserved)
        {
            status = BothApplyMarkersStatus;
        }
        else if (b.OrderedApplyMarkersObserved)
        {
            status = "B_APPLY_MARKERS_ONLY_A_PENDING";
        }
        else if (a.OrderedApplyMarkersObserved)
        {
            status = "A_APPLY_MARKERS_ONLY_B_PENDING";
        }
        else if (b.ApplyWithoutPriorInitializeObserved || a.ApplyWithoutPriorInitializeObserved)
        {
            status = UnorderedApplyMarkersStatus;
        }
        else if (b.Initializes > 0 || a.Initializes > 0)
        {
            status = "INITIALIZED_NO_APPLY_MARKERS_PENDING";
        }
        else if (b.Instances > 0 || a.Instances > 0)
        {
            status = "FACTORY_ONLY_MARKERS_PENDING";
        }
        else
        {
            status = "NO_MATCHING_PROBE_INSTANCES";
        }

        return new CoexistencePairObservation(
            ownerB, probeB, ownerA, probeA, itemId, trigger,
            b.Instances, b.Initializes, b.Applies, b.Disposes,
            a.Instances, a.Initializes, a.Applies, a.Disposes,
            b.OrderedApplyMarkersObserved, a.OrderedApplyMarkersObserved, status);
    }

    /// <summary>
    /// Reads the competing B once-only probe and the caller-supplied A peer probe. The desired status
    /// requires exactly one B factory marker with no B lifecycle callbacks and an initialized, undisposed
    /// A peer. The expected Stats diagnostic is external-log evidence and is never inferred here.
    /// </summary>
    public static ConflictCoexistenceObservation InspectConflict(
        ProbeLedger ledger, string ownerB, string competitorProbe, string ownerA, string acceptedProbe,
        string itemId, string trigger)
    {
        if (ledger == null) throw new ArgumentNullException(nameof(ledger));
        ownerB = Required(ownerB, nameof(ownerB));
        competitorProbe = Required(competitorProbe, nameof(competitorProbe));
        ownerA = Required(ownerA, nameof(ownerA));
        acceptedProbe = Required(acceptedProbe, nameof(acceptedProbe));
        itemId = Required(itemId, nameof(itemId));
        trigger = Required(trigger, nameof(trigger));

        int cInstances = 0;
        int cInitializes = 0;
        int cApplies = 0;
        int cRemoves = 0;
        int cUpdates = 0;
        int cDisposes = 0;
        foreach (ProbeInstanceSnapshot snapshot in ProbeInspector.InstancesFor(ledger, ownerB, competitorProbe))
        {
            if (snapshot.ItemId != itemId || snapshot.Trigger != trigger) continue;
            cInstances++;
            cInitializes += snapshot.InitializeCount;
            cApplies += snapshot.ApplyCount;
            cRemoves += snapshot.RemoveCount;
            cUpdates += snapshot.UpdateCount;
            cDisposes += snapshot.DisposeCount;
        }

        int aInstances = 0;
        int aInitializes = 0;
        int aApplies = 0;
        int aDisposes = 0;
        foreach (ProbeInstanceSnapshot snapshot in ProbeInspector.InstancesFor(ledger, ownerA, acceptedProbe))
        {
            if (snapshot.ItemId != itemId || snapshot.Trigger != trigger) continue;
            aInstances++;
            aInitializes += snapshot.InitializeCount;
            aApplies += snapshot.ApplyCount;
            aDisposes += snapshot.DisposeCount;
        }

        bool competitorFactoryOnly = cInstances == 1
            && cInitializes == 0 && cApplies == 0 && cRemoves == 0 && cUpdates == 0 && cDisposes == 0;
        bool acceptedIntact = aInitializes > 0 && aDisposes == 0;
        string status;
        if (cInitializes > 0 || cApplies > 0 || cRemoves > 0 || cUpdates > 0 || cDisposes > 0)
        {
            status = "B_COMPETITOR_LIFECYCLE_MARKERS_OBSERVED_UNEXPECTED";
        }
        else if (cInstances == 0)
        {
            status = "NO_B_COMPETITOR_FACTORY_OBSERVED";
        }
        else if (cInstances != 1)
        {
            status = "B_COMPETITOR_FACTORY_INSTANCE_COUNT_UNEXPECTED";
        }
        else if (competitorFactoryOnly && acceptedIntact)
        {
            status = ConflictDiscardedAcceptedOnceStatus;
        }
        else if (aInitializes > 0 && aDisposes > 0)
        {
            status = "B_FACTORY_ONLY_DISCARD_ACCEPTED_ONCE_DISPOSED";
        }
        else if (aInstances > 0)
        {
            status = "B_FACTORY_ONLY_DISCARD_ACCEPTED_INITIALIZE_PENDING";
        }
        else
        {
            status = "B_FACTORY_ONLY_DISCARD_ACCEPTED_FACTORY_NOT_OBSERVED";
        }

        return new ConflictCoexistenceObservation(
            ownerB, competitorProbe, ownerA, acceptedProbe, itemId, trigger,
            cInstances, cInitializes, cApplies, cRemoves, cUpdates, cDisposes,
            aInstances, aInitializes, aApplies, aDisposes, status);
    }

    private static AdditiveSideEvidence ReadAdditiveSide(
        ProbeLedger ledger, string owner, string probe, string itemId, string trigger)
    {
        int instances = 0;
        int initializes = 0;
        int applies = 0;
        int disposes = 0;
        foreach (ProbeInstanceSnapshot snapshot in ProbeInspector.InstancesFor(ledger, owner, probe))
        {
            if (snapshot.ItemId != itemId || snapshot.Trigger != trigger) continue;
            instances++;
            initializes += snapshot.InitializeCount;
            applies += snapshot.ApplyCount;
            disposes += snapshot.DisposeCount;
        }

        HashSet<long> initializedInstanceIds = new HashSet<long>();
        bool orderedApplyMarkersObserved = false;
        bool applyWithoutPriorInitializeObserved = false;
        foreach (ProbeEvent observation in ProbeInspector.EventsFor(ledger, owner, probe))
        {
            if (observation.ItemId != itemId || observation.Trigger != trigger) continue;
            if (observation.Stage == ProbeStages.Initialize)
            {
                initializedInstanceIds.Add(observation.InstanceId);
            }
            else if (observation.Stage == ProbeStages.ApplyEffect)
            {
                if (initializedInstanceIds.Contains(observation.InstanceId))
                {
                    orderedApplyMarkersObserved = true;
                }
                else
                {
                    applyWithoutPriorInitializeObserved = true;
                }
            }
        }

        return new AdditiveSideEvidence(
            instances, initializes, applies, disposes,
            orderedApplyMarkersObserved, applyWithoutPriorInitializeObserved);
    }

    private static string Required(string value, string parameterName)
    {
        if (string.IsNullOrEmpty(value))
        {
            throw new ArgumentException("A non-empty value is required.", parameterName);
        }

        return value;
    }

    private sealed class AdditiveSideEvidence
    {
        internal AdditiveSideEvidence(
            int instances, int initializes, int applies, int disposes,
            bool orderedApplyMarkersObserved, bool applyWithoutPriorInitializeObserved)
        {
            Instances = instances;
            Initializes = initializes;
            Applies = applies;
            Disposes = disposes;
            OrderedApplyMarkersObserved = orderedApplyMarkersObserved;
            ApplyWithoutPriorInitializeObserved = applyWithoutPriorInitializeObserved;
        }

        internal int Instances { get; }
        internal int Initializes { get; }
        internal int Applies { get; }
        internal int Disposes { get; }
        internal bool OrderedApplyMarkersObserved { get; }
        internal bool ApplyWithoutPriorInitializeObserved { get; }
    }
}
