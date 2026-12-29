using Blasphemous.Framework.Items;
using Blasphemous.Framework.Stats.ItemExtensions;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.ModdingAPI;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Blasphemous.Framework.Stats.TestMod.Effects;

internal sealed class AcceptedRegistration
{
    internal AcceptedRegistration(string probe, string itemId, string trigger, string declaredType)
    {
        Probe = probe;
        ItemId = itemId;
        Trigger = trigger;
        DeclaredType = declaredType;
    }

    internal string Probe { get; }
    internal string ItemId { get; }
    internal string Trigger { get; }
    internal string DeclaredType { get; }
    internal int InstancesAfterAttempt { get; set; }
    internal string? ExceptionType { get; set; }
}

internal sealed class DiagnosticRegistration
{
    internal DiagnosticRegistration(
        string name, string itemId, string trigger, string declaredType,
        string expectedDiagnosticFragment)
    {
        Name = name;
        ItemId = itemId;
        Trigger = trigger;
        DeclaredType = declaredType;
        ExpectedDiagnosticFragment = expectedDiagnosticFragment;
    }

    internal string Name { get; }
    internal string ItemId { get; }
    internal string Trigger { get; }
    internal string DeclaredType { get; }
    internal string ExpectedDiagnosticFragment { get; }
    internal int FactoryInstancesDelta { get; set; }
    internal bool Returned { get; set; }
    internal string? ExceptionType { get; set; }
}

internal sealed class TestModRegistrationReport
{
    internal TestModRegistrationReport(
        AcceptedRegistration[] accepted, DiagnosticRegistration[] diagnostics)
    {
        Accepted = new ReadOnlyCollection<AcceptedRegistration>(accepted);
        Diagnostics = new ReadOnlyCollection<DiagnosticRegistration>(diagnostics);
    }

    internal ReadOnlyCollection<AcceptedRegistration> Accepted { get; }
    internal ReadOnlyCollection<DiagnosticRegistration> Diagnostics { get; }
}

internal static class TestModRegistrations
{
    internal static TestModRegistrationReport Register(
        ModServiceProvider provider, BlasMod mod, ProbeLedger ledger)
    {
        List<AcceptedRegistration> accepted = new List<AcceptedRegistration>();
        List<DiagnosticRegistration> diagnostics = new List<DiagnosticRegistration>();

        RegisterAccepted<EquipRB01Effect>(provider, mod, ledger, "RB01", "OnEquip", "A.Equip.RB01", accepted);
        RegisterAccepted<EquipPR01Effect>(provider, mod, ledger, "PR01", "OnEquip", "A.Equip.PR01", accepted);
        RegisterAccepted<EquipHE01Effect>(provider, mod, ledger, "HE01", "OnEquip", "A.Equip.HE01", accepted);
        RegisterAccepted<EquipRE01Effect>(provider, mod, ledger, "RE01", "OnEquip", "A.Equip.RE01", accepted);
        RegisterAccepted<AbilityHealingZeroRB01Effect>(provider, mod, ledger, "RB01", "OnAbility", "A.Ability.Healing.Zero.RB01", accepted);
        RegisterAccepted<AbilityHealingPositiveRB01Effect>(provider, mod, ledger, "RB01", "OnAbility", "A.Ability.Healing.Positive.RB01", accepted);
        RegisterAccepted<PrayerUsePR01ModifiedEffect>(provider, mod, ledger, "PR01", "OnPrayerUse", "A.PrayerUse.PR01.Modified", accepted);
        RegisterAccepted<PrayerUsePR01UnmodifiedEffect>(provider, mod, ledger, "PR01", "OnPrayerUse", "A.PrayerUse.PR01.Unmodified", accepted);
        RegisterAccepted<AcquireRB01OnceEffect>(provider, mod, ledger, "RB01", "OnAcquire", "A.Acquire.RB01.Once", accepted);
        RegisterAccepted<AcquireRB01PersistentEffect>(provider, mod, ledger, "RB01", "OnAcquire", "A.Acquire.RB01.Persistent", accepted);

        Diagnose(
            "A.Reject.LowercaseEquip", "rb01", "OnEquip", typeof(RejectLowercaseEquipEffect),
            "itemId must be an exact canonical vanilla item ID", provider, mod, ledger, diagnostics,
            () => provider.RegisterVanillaItemEffect<RejectLowercaseEquipEffect>(
                "rb01", () => new RejectLowercaseEquipEffect(mod)));
        Diagnose(
            "A.Reject.PrayerOnBead", "RB01", "OnPrayerUse", typeof(RejectPrayerOnBeadEffect),
            "OnPrayerUse effects can target only vanilla Prayers", provider, mod, ledger, diagnostics,
            () => provider.RegisterVanillaItemEffect<RejectPrayerOnBeadEffect>(
                "RB01", () => new RejectPrayerOnBeadEffect(mod)));
        Diagnose(
            "A.Reject.AbstractShape", "RB02", "OnEquip", typeof(ModItemEffectOnEquip),
            "declared type must be a concrete class; it is abstract.", provider, mod, ledger, diagnostics,
            () => provider.RegisterVanillaItemEffect<ModItemEffectOnEquip>(
                "RB02", () => new RejectAbstractShapeEffect(mod)));
        Diagnose(
            "A.Reject.Duplicate", "RB01", "OnEquip", typeof(EquipRB01Effect),
            "duplicate registration for the same owner, exact item ID and declared .NET type", provider, mod, ledger, diagnostics,
            () => provider.RegisterVanillaItemEffect<EquipRB01Effect>(
                "RB01", () => new EquipRB01Effect(mod)));

        return new TestModRegistrationReport(accepted.ToArray(), diagnostics.ToArray());
    }

    private static void RegisterAccepted<TEffect>(
        ModServiceProvider provider, BlasMod mod, ProbeLedger ledger, string itemId,
        string trigger, string probe, List<AcceptedRegistration> accepted)
        where TEffect : ModItemEffect
    {
        string declaredType = typeof(TEffect).FullName ?? typeof(TEffect).Name;
        ModLog.Info(
            "[StatsRegistration] event=Attempt owner=\"" + mod.Id + "\" item=" + itemId
            + " trigger=" + trigger + " declaredType=\"" + declaredType + "\" probe=\"" + probe
            + "\" expectedFactoryInstances=1",
            mod);

        int before = CountProbeInstances(ledger, probe);
        string? exceptionType = null;
        try
        {
            provider.RegisterVanillaItemEffect<TEffect>(
                itemId, () => CreateAccepted<TEffect>(mod, probe));
        }
        catch (Exception ex)
        {
            exceptionType = ex.GetType().Name;
        }
        int after = CountProbeInstances(ledger, probe);
        AcceptedRegistration registration = new AcceptedRegistration(
            probe, itemId, trigger, declaredType);
        registration.InstancesAfterAttempt = after;
        registration.ExceptionType = exceptionType;
        accepted.Add(registration);

        ModLog.Info(
            "[StatsRegistration] event=Returned owner=\"" + mod.Id + "\" item=" + itemId
            + " trigger=" + trigger + " declaredType=\"" + declaredType + "\" probe=\"" + probe
            + "\" factoryInvoked=" + (after > before ? "true" : "false")
            + " threw=\"" + (exceptionType ?? "none") + "\" result=\"returned-by-public-api-only\"",
            mod);
    }

    private static TEffect CreateAccepted<TEffect>(BlasMod mod, string probe)
        where TEffect : ModItemEffect
    {
        if (typeof(TEffect) == typeof(EquipRB01Effect)) return (TEffect)(object)new EquipRB01Effect(mod);
        if (typeof(TEffect) == typeof(EquipPR01Effect)) return (TEffect)(object)new EquipPR01Effect(mod);
        if (typeof(TEffect) == typeof(EquipHE01Effect)) return (TEffect)(object)new EquipHE01Effect(mod);
        if (typeof(TEffect) == typeof(EquipRE01Effect)) return (TEffect)(object)new EquipRE01Effect(mod);
        if (typeof(TEffect) == typeof(AbilityHealingZeroRB01Effect)) return (TEffect)(object)new AbilityHealingZeroRB01Effect(mod);
        if (typeof(TEffect) == typeof(AbilityHealingPositiveRB01Effect)) return (TEffect)(object)new AbilityHealingPositiveRB01Effect(mod);
        if (typeof(TEffect) == typeof(PrayerUsePR01ModifiedEffect)) return (TEffect)(object)new PrayerUsePR01ModifiedEffect(mod);
        if (typeof(TEffect) == typeof(PrayerUsePR01UnmodifiedEffect)) return (TEffect)(object)new PrayerUsePR01UnmodifiedEffect(mod);
        if (typeof(TEffect) == typeof(AcquireRB01OnceEffect)) return (TEffect)(object)new AcquireRB01OnceEffect(mod);
        if (typeof(TEffect) == typeof(AcquireRB01PersistentEffect)) return (TEffect)(object)new AcquireRB01PersistentEffect(mod);
        throw new InvalidOperationException("Unexpected verification effect type '" + probe + "'.");
    }

    private static void Diagnose(
        string name, string itemId, string trigger, Type declaredType, string expectedFragment,
        ModServiceProvider provider, BlasMod mod, ProbeLedger ledger,
        List<DiagnosticRegistration> diagnostics, Action attempt)
    {
        string declaredTypeName = declaredType.FullName ?? declaredType.Name;
        ModLog.Info(
            "[StatsRegistration] event=Attempt owner=\"" + mod.Id + "\" item=" + itemId
            + " trigger=" + trigger + " declaredType=\"" + declaredTypeName + "\" probe=\"" + name
            + "\" expected=Rejected diagnosticHint=\"" + expectedFragment
            + "\" expectedFactoryInstances=0",
            mod);
        int before = ledger.ReadInstances().Count;
        DiagnosticRegistration registration = new DiagnosticRegistration(
            name, itemId, trigger, declaredTypeName, expectedFragment);
        try
        {
            attempt();
            registration.Returned = true;
        }
        catch (Exception ex)
        {
            registration.ExceptionType = ex.GetType().Name;
        }
        int after = ledger.ReadInstances().Count;
        registration.FactoryInstancesDelta = after - before;
        diagnostics.Add(registration);
        ModLog.Info(
            "[StatsRegistration] event=Returned owner=\"" + mod.Id + "\" item=" + itemId
            + " trigger=" + trigger + " declaredType=\"" + declaredTypeName + "\" probe=\"" + name
            + "\" expected=Rejected factoryInstancesDelta="
            + registration.FactoryInstancesDelta.ToString(CultureInfo.InvariantCulture)
            + " returned=" + (registration.Returned ? "true" : "false")
            + " threw=\"" + (registration.ExceptionType ?? "none")
            + "\" result=\"returned-by-public-api-only\"",
            mod);
    }

    private static int CountProbeInstances(ProbeLedger ledger, string probe)
    {
        int count = 0;
        foreach (ProbeInstanceSnapshot snapshot in ledger.ReadInstances())
        {
            if (snapshot.Probe == probe)
            {
                count++;
            }
        }
        return count;
    }
}
