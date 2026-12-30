using System;
using System.Globalization;

namespace Blasphemous.Framework.Stats.TestMod.RelicVerification;

/// <summary>Pure argument parsing kept separate from game types so tests can exercise every refusal.</summary>
internal sealed class RelicFieldCommandRequest
{
    internal string Action = string.Empty;
    internal string Field = string.Empty;
    internal int TargetIndex = -1;
    internal string Error = string.Empty;
    internal bool IsValid { get { return Error.Length == 0; } }
}

internal static class RelicFieldCommandLine
{
    internal static RelicFieldCommandRequest Parse(string[]? parameters)
    {
        RelicFieldCommandRequest request = new RelicFieldCommandRequest();
        if (parameters == null || parameters.Length < 2)
        {
            request.Action = "help";
            return request;
        }
        request.Action = (parameters[1] ?? string.Empty).Trim().ToLowerInvariant();
        switch (request.Action)
        {
            case "help":
            case "status":
            case "catalog":
            case "observe":
            case "revert":
            case "reset":
                if (parameters.Length != 2) request.Error = "Unexpected arguments for '" + request.Action + "'. Use: statstest relicfield " + request.Action;
                return request;
            case "apply":
                if (parameters.Length != 4)
                {
                    request.Error = "Usage: statstest relicfield apply <firstPlatform|activationDelay|deactivationDelay> <visibleEligibleTargetIndex>";
                    return request;
                }
                request.Field = parameters[2] ?? string.Empty;
                int index;
                if (!int.TryParse(parameters[3], NumberStyles.None, CultureInfo.InvariantCulture, out index) || index < 0)
                {
                    request.Error = "Target index must be a non-negative base-10 integer. It indexes the currently eligible visible target list, not all loaded components.";
                    return request;
                }
                request.TargetIndex = index;
                return request;
            default:
                request.Error = "Unknown relicfield action '" + request.Action + "'. Use: status | catalog | observe | apply <field> <index> | revert | reset";
                return request;
        }
    }
}

internal sealed class RelicEffectCommandRequest
{
    internal string Action = string.Empty;
    internal string ScenarioId = string.Empty;
    internal string Error = string.Empty;
    internal bool IsValid { get { return Error.Length == 0; } }
}

internal static class RelicEffectCommandLine
{
    internal static RelicEffectCommandRequest Parse(string[]? parameters)
    {
        RelicEffectCommandRequest request = new RelicEffectCommandRequest();
        if (parameters == null || parameters.Length < 2)
        {
            request.Action = "help";
            return request;
        }
        request.Action = (parameters[1] ?? string.Empty).Trim().ToLowerInvariant();
        switch (request.Action)
        {
            case "help":
            case "status":
            case "catalog":
            case "observe":
            case "revert":
            case "reset":
                if (parameters.Length != 2) request.Error = "Unexpected arguments for '" + request.Action + "'. Use: statstest relicobjecteffect " + request.Action;
                return request;
            case "apply":
                if (parameters.Length != 3 || string.IsNullOrEmpty(parameters[2]))
                {
                    request.Error = "Usage: statstest relicobjecteffect apply <scenarioId from catalog>";
                    return request;
                }
                request.ScenarioId = (parameters[2] ?? string.Empty).Trim().ToLowerInvariant();
                return request;
            default:
                request.Error = "Unknown relicobjecteffect action '" + request.Action + "'. Use: status | catalog | observe | apply <scenarioId> | revert | reset";
                return request;
        }
    }
}
