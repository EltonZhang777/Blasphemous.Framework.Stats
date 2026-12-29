using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.SubComponents;
using Gameplay.GameControllers.Entities;
using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.StatsPatching.PenitentReach;

/// <summary>
/// Stable identity of one Penitent reach input. New attribute, cap/factor, event rule, movement,
/// or branch-override fields get their own identity instead of reusing a legacy attribute field.
/// </summary>
internal enum PenitentReachField
{
    CriticalChance
}

/// <summary>
/// The four reach operation kinds reserved by the root specification. Only maintained settings are
/// implemented in this slice; the other names keep later registrations from overloading this one.
/// </summary>
internal enum PenitentReachOperationKind
{
    MaintainedSetting,
    OneShotStateAssignment,
    NativeEventRule,
    BranchOverride
}

/// <summary>
/// Whether a registered reach field drives a real native consumer or only owns state with an
/// explicit state-only capability label.
/// </summary>
internal enum PenitentReachCapability
{
    GameplayConsumer,
    StateOnly
}

/// <summary>
/// Describes one owned JSON leaf and how it maps to registered native identity. The descriptor is
/// intentionally data-only so later slices can add attributes/caps/factors/events without giving
/// adapters their own field tables.
/// </summary>
internal sealed class PenitentReachFieldDefinition
{
    private readonly Func<PenitentOwnedValues, float?> _readValue;

    internal PenitentReachFieldDefinition(
        PenitentReachField field,
        string jsonPath,
        EntityStats.StatsTypes statsType,
        PenitentReachOperationKind operationKind,
        PenitentReachCapability capability,
        string nativeOwner,
        Func<PenitentOwnedValues, float?> readValue)
    {
        Field = field;
        Id = field.ToString();
        JsonPath = jsonPath;
        StatsType = statsType;
        OperationKind = operationKind;
        Capability = capability;
        NativeOwner = nativeOwner;
        CapabilityLabel = capability == PenitentReachCapability.StateOnly ? "state-only" : "gameplay-consumer";
        _readValue = readValue;
    }

    internal PenitentReachField Field { get; }
    internal string Id { get; }
    internal string JsonPath { get; }
    internal EntityStats.StatsTypes StatsType { get; }
    internal PenitentReachOperationKind OperationKind { get; }
    internal PenitentReachCapability Capability { get; }
    internal string CapabilityLabel { get; }
    internal string NativeOwner { get; }

    internal float? ReadValue(PenitentOwnedValues owned)
    {
        return owned == null ? null : _readValue(owned);
    }
}

/// <summary>
/// The single field manifest for Penitent-owned reach inputs. Claims, diagnostics and tests are
/// keyed by this registry; native adapters only ask the coordinator about the field they guard.
/// </summary>
internal static class PenitentReachFieldRegistry
{
    private static readonly PenitentReachFieldDefinition[] Definitions =
    {
        new PenitentReachFieldDefinition(
            PenitentReachField.CriticalChance,
            "owned.attributes.criticalChance",
            EntityStats.StatsTypes.CriticalChance,
            PenitentReachOperationKind.MaintainedSetting,
            PenitentReachCapability.GameplayConsumer,
            "Penitent.Stats.CriticalChance.Final consumed by PenitentAttack.CheckCriticalHit",
            owned => owned.attributes?.criticalChance)
    };

    private static readonly Dictionary<PenitentReachField, PenitentReachFieldDefinition> ByField = BuildIndex();

    internal static IEnumerable<PenitentReachFieldDefinition> All => Definitions;

    internal static PenitentReachFieldDefinition Get(PenitentReachField field)
    {
        if (!ByField.TryGetValue(field, out PenitentReachFieldDefinition definition))
            throw new ArgumentOutOfRangeException(nameof(field), field, "No Penitent reach field is registered for this identity.");

        return definition;
    }

    internal static bool TryGetByJsonPath(string jsonPath, out PenitentReachFieldDefinition definition)
    {
        foreach (PenitentReachFieldDefinition candidate in Definitions)
        {
            if (string.Equals(candidate.JsonPath, jsonPath, StringComparison.Ordinal))
            {
                definition = candidate;
                return true;
            }
        }

        definition = null;
        return false;
    }

    private static Dictionary<PenitentReachField, PenitentReachFieldDefinition> BuildIndex()
    {
        Dictionary<PenitentReachField, PenitentReachFieldDefinition> index = new();
        foreach (PenitentReachFieldDefinition definition in Definitions)
        {
            if (index.ContainsKey(definition.Field))
                throw new InvalidOperationException($"Duplicate Penitent reach field registration: {definition.Field}");

            index.Add(definition.Field, definition);
        }
        return index;
    }
}
