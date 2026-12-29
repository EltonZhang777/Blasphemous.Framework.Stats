using Blasphemous.Framework.Stats.ItemExtensions;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.Framework.Stats.TestModB.Verification;
using Blasphemous.ModdingAPI;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Blasphemous.Framework.Stats.TestModB.Effects;

internal sealed class AdditiveRegistrationRecord
{
    internal AdditiveRegistrationRecord(
        string probe, string itemId, string trigger, string declaredType, string peerOwner, string peerProbe)
    {
        Probe = probe;
        ItemId = itemId;
        Trigger = trigger;
        DeclaredType = declaredType;
        PeerOwner = peerOwner;
        PeerProbe = peerProbe;
    }

    internal string Probe { get; }
    internal string ItemId { get; }
    internal string Trigger { get; }
    internal string DeclaredType { get; }
    internal string PeerOwner { get; }
    internal string PeerProbe { get; }
    internal int FactoryInstancesDelta { get; set; }
    internal bool PublicCallReturned { get; set; }
    internal string ExceptionType { get; set; } = "none";
}

internal sealed class ConflictRegistrationRecord
{
    internal ConflictRegistrationRecord(
        string probe, string itemId, string trigger, string declaredType, string peerOwner, string peerProbe,
        string expectedDiagnostic)
    {
        Probe = probe;
        ItemId = itemId;
        Trigger = trigger;
        DeclaredType = declaredType;
        PeerOwner = peerOwner;
        PeerProbe = peerProbe;
        ExpectedDiagnostic = expectedDiagnostic;
    }

    internal string Probe { get; }
    internal string ItemId { get; }
    internal string Trigger { get; }
    internal string DeclaredType { get; }
    internal string PeerOwner { get; }
    internal string PeerProbe { get; }
    internal string ExpectedDiagnostic { get; }
    internal int FactoryInstancesDelta { get; set; }
    internal bool PublicCallReturned { get; set; }
    internal string ExceptionType { get; set; } = "none";
}

internal sealed class TestModBRegistrationReport
{
    internal TestModBRegistrationReport(
        IEnumerable<AdditiveRegistrationRecord> additive, ConflictRegistrationRecord? conflict)
    {
        List<AdditiveRegistrationRecord> copied = new List<AdditiveRegistrationRecord>(additive);
        Additive = copied.AsReadOnly();
        Conflict = conflict;
    }

    internal ReadOnlyCollection<AdditiveRegistrationRecord> Additive { get; }
    internal ConflictRegistrationRecord? Conflict { get; }
}

internal static class TestModBRegistrations
{
    internal static TestModBRegistrationReport Register(ModServiceProvider provider, BlasMod mod, ProbeLedger ledger)
    {
        List<AdditiveRegistrationRecord> additive = new List<AdditiveRegistrationRecord>();

        additive.Add(RegisterAdditive<AdditiveEquipRB01Effect>(
            provider, mod, ledger, "RB01", "OnEquip", TestModBProbes.AdditiveEquipRB01,
            TestModBProbes.OwnerA, TestModBProbes.PeerEquipRB01));
        additive.Add(RegisterAdditive<AdditiveEquipPR01Effect>(
            provider, mod, ledger, "PR01", "OnEquip", TestModBProbes.AdditiveEquipPR01,
            TestModBProbes.OwnerA, TestModBProbes.PeerEquipPR01));
        additive.Add(RegisterAdditive<AdditiveAcquireRB01PersistentEffect>(
            provider, mod, ledger, "RB01", "OnAcquire", TestModBProbes.AdditiveAcquireRB01Persistent,
            TestModBProbes.OwnerA, TestModBProbes.PeerAcquireRB01Persistent));

        ConflictRegistrationRecord conflict = RegisterCompetingOnceClaim(
            provider, mod, ledger, "RB01", "OnAcquire", TestModBProbes.ConflictAcquireRB01Once,
            TestModBProbes.OwnerA, TestModBProbes.PeerAcquireRB01Once, TestModBExpectedDiagnostic.BuildOnceOnlyConflict());

        return new TestModBRegistrationReport(additive, conflict);
    }

    private static AdditiveRegistrationRecord RegisterAdditive<TEffect>(
        ModServiceProvider provider, BlasMod mod, ProbeLedger ledger, string itemId, string trigger,
        string probe, string peerOwner, string peerProbe) where TEffect : class
    {
        string declaredType = typeof(TEffect).FullName ?? typeof(TEffect).Name;
        AdditiveRegistrationRecord record = new AdditiveRegistrationRecord(
            probe, itemId, trigger, declaredType, peerOwner, peerProbe);
        int before = CountInstances(ledger, mod.Id, probe);
        ModLog.Info("[StatsBRegistration] event=Attempt owner=\"" + mod.Id + "\" role=AdditiveCandidate"
            + " item=" + itemId + " trigger=" + trigger + " declaredType=\"" + declaredType
            + "\" probe=\"" + probe + "\" peerOwner=\"" + peerOwner + "\" peerProbe=\"" + peerProbe
            + "\" expectedFactoryInstances=1 expectedAcceptanceEvidence=\"both-owner-apply-markers-not-this-call\"", mod);
        try
        {
            provider.RegisterVanillaItemEffect<TEffect>(itemId, () => CreateAdditive<TEffect>(mod));
            record.PublicCallReturned = true;
        }
        catch (Exception exception)
        {
            record.ExceptionType = exception.GetType().Name;
        }

        record.FactoryInstancesDelta = CountInstances(ledger, mod.Id, probe) - before;
        ModLog.Info("[StatsBRegistration] event=Returned owner=\"" + mod.Id + "\" role=AdditiveCandidate"
            + " item=" + itemId + " trigger=" + trigger + " probe=\"" + probe
            + "\" factoryInstancesDelta=" + record.FactoryInstancesDelta
            + " returnedByPublicCall=" + Lower(record.PublicCallReturned)
            + " threw=\"" + record.ExceptionType + "\" callEvidence=\"void-return-is-not-acceptance-proof\"", mod);
        return record;
    }

    private static ConflictRegistrationRecord RegisterCompetingOnceClaim(
        ModServiceProvider provider, BlasMod mod, ProbeLedger ledger, string itemId, string trigger,
        string probe, string peerOwner, string peerProbe, string expectedDiagnostic)
    {
        const string declaredType = "Blasphemous.Framework.Stats.TestModB.Effects.CompetingAcquireRB01OnceEffect";
        ConflictRegistrationRecord record = new ConflictRegistrationRecord(
            probe, itemId, trigger, declaredType, peerOwner, peerProbe, expectedDiagnostic);
        int before = CountInstances(ledger, mod.Id, probe);
        ModLog.Info("[StatsBRegistration] event=Attempt owner=\"" + mod.Id + "\" role=CompetingOnceClaim"
            + " item=" + itemId + " trigger=" + trigger + " declaredType=\"" + declaredType
            + "\" probe=\"" + probe + "\" peerOwner=\"" + peerOwner + "\" peerProbe=\"" + peerProbe
            + "\" expectedFactoryInstances=1 expectedHostOutcome=\"factory-only-discard-if-A-holds-claim\""
            + " expectedExternalDiagnostic=\"" + expectedDiagnostic + "\"", mod);
        try
        {
            provider.RegisterVanillaItemEffect<CompetingAcquireRB01OnceEffect>(
                itemId, () => new CompetingAcquireRB01OnceEffect(mod));
            record.PublicCallReturned = true;
        }
        catch (Exception exception)
        {
            record.ExceptionType = exception.GetType().Name;
        }

        record.FactoryInstancesDelta = CountInstances(ledger, mod.Id, probe) - before;
        ModLog.Info("[StatsBRegistration] event=Returned owner=\"" + mod.Id + "\" role=CompetingOnceClaim"
            + " item=" + itemId + " trigger=" + trigger + " probe=\"" + probe
            + " factoryInstancesDelta=" + record.FactoryInstancesDelta
            + " returnedByPublicCall=" + Lower(record.PublicCallReturned)
            + " threw=\"" + record.ExceptionType + "\" callEvidence=\"void-return-is-not-acceptance-or-rejection-proof\""
            + " nextEvidence=\"inspect-external-BepInEx-log-for-expected-Stats-Rejected-diagnostic-and-use-statstestb-conflict\"", mod);
        return record;
    }

    private static TEffect CreateAdditive<TEffect>(BlasMod mod) where TEffect : class
    {
        if (typeof(TEffect) == typeof(AdditiveEquipRB01Effect))
        {
            return (TEffect)(object)new AdditiveEquipRB01Effect(mod);
        }

        if (typeof(TEffect) == typeof(AdditiveEquipPR01Effect))
        {
            return (TEffect)(object)new AdditiveEquipPR01Effect(mod);
        }

        if (typeof(TEffect) == typeof(AdditiveAcquireRB01PersistentEffect))
        {
            return (TEffect)(object)new AdditiveAcquireRB01PersistentEffect(mod);
        }

        throw new InvalidOperationException("No concrete TestMod B additive effect factory exists for " + typeof(TEffect).FullName + ".");
    }

    private static int CountInstances(ProbeLedger ledger, string owner, string probe)
    {
        int count = 0;
        foreach (ProbeInstanceSnapshot snapshot in ledger.ReadInstances())
        {
            if (snapshot.Owner == owner && snapshot.Probe == probe)
            {
                count++;
            }
        }

        return count;
    }

    private static string Lower(bool value)
    {
        return value ? "true" : "false";
    }
}
