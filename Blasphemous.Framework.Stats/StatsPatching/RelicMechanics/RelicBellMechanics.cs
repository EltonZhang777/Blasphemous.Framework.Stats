using System;
using System.Collections.Generic;
using System.Globalization;

namespace Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;

/// <summary>
/// Vanilla bell timing and intensity values. They are the fallback for every omitted rule field and
/// the comparison baseline for the game's own UpdateIntensity calculation.
/// </summary>
internal static class RelicBellVanilla
{
    internal const float DetectionInterval = 3f;
    internal const float InitialWarningDelay = 3f;
    internal const int IntensityLevels = 5;
}

/// <summary>
/// A validated, private copy of one authored bell rule with defaults resolved.
/// </summary>
internal sealed class RelicBellValidatedRule
{
    internal float DetectionInterval;
    internal float InitialWarningDelay;
    internal int IntensityLevels;
    internal RelicBellBand[] DistanceToLevel = [];
}

/// <summary>
/// One validated normalized-distance band. The core never retains the mutable authored list.
/// </summary>
internal sealed class RelicBellBand
{
    internal RelicBellBand(float upperNormalizedDistance, int level)
    {
        UpperNormalizedDistance = upperNormalizedDistance;
        Level = level;
    }

    internal float UpperNormalizedDistance { get; }
    internal int Level { get; }
}

/// <summary>
/// One winning bell claim during a resolution. A claim is transient runtime data, never serialized.
/// </summary>
internal sealed class RelicBellClaim
{
    internal RelicBellClaim(RelicMechanicsPatch patch, RelicBellRule rule, int ruleIndex, RelicBellValidatedRule validated)
    {
        Patch = patch;
        Rule = rule;
        RuleIndex = ruleIndex;
        Validated = validated;
    }

    internal RelicMechanicsPatch Patch { get; }
    internal RelicBellRule Rule { get; }
    internal int RuleIndex { get; }
    internal RelicBellValidatedRule Validated { get; }
}

/// <summary>
/// Pure result of resolving all registered bell rules. It contains only supported bells with one
/// valid active owner each.
/// </summary>
internal sealed class RelicBellResolution
{
    internal RelicBellResolution(List<RelicBellClaim> claims)
    {
        Claims = claims;
    }

    internal List<RelicBellClaim> Claims { get; }
}

/// <summary>
/// Validates bell authoring domains and assigns each known bell to the first active rule in
/// registration order. Invalid and losing rules are diagnosed without changing the owner.
/// </summary>
internal static class RelicBellResolver
{
    internal static RelicBellResolution Resolve(
        IEnumerable<RelicMechanicsPatch> patches,
        Func<RelicMechanicsPatch, bool> isActive,
        Action<string> reportDiagnostic)
    {
        var claims = new List<RelicBellClaim>();
        var owners = new Dictionary<string, RelicBellClaim>(StringComparer.Ordinal);
        Action<string> report = reportDiagnostic ?? (_ => { });

        foreach (RelicMechanicsPatch patch in patches)
        {
            if (patch == null || patch.bellRules == null || patch.bellRules.Count == 0)
                continue;

            var bellsInThisPatch = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < patch.bellRules.Count; index++)
            {
                RelicBellRule rule = patch.bellRules[index];
                if (rule == null)
                {
                    report($"Relic mechanics patch `{patch.name}` has a null bell rule at index {index}; skipping it");
                    continue;
                }

                if (string.IsNullOrEmpty(rule.bell))
                {
                    report($"Relic mechanics patch `{patch.name}` has a bell rule at index {index} without a bell; skipping it");
                    continue;
                }

                if (!string.Equals(rule.bell, RelicBellIds.IncorruptHandBell, StringComparison.Ordinal))
                {
                    report($"Relic mechanics patch `{patch.name}` has a bell rule at index {index} naming unknown Relic bell `{rule.bell}`; skipping it");
                    continue;
                }

                if (!TryValidate(rule, out RelicBellValidatedRule validated, out string reason))
                {
                    report($"Relic mechanics patch `{patch.name}` bell rule `{rule.bell}` at index {index} has invalid {reason}; skipping the rule");
                    continue;
                }

                if (!bellsInThisPatch.Add(rule.bell))
                {
                    report($"Skipping duplicate Relic bell `{rule.bell}` in stats patch `{patch.name}` at index {index}: it is listed more than once");
                    continue;
                }

                if (!isActive(patch))
                    continue;

                if (owners.TryGetValue(rule.bell, out RelicBellClaim owner))
                {
                    report($"Skipping Relic bell `{rule.bell}` in stats patch `{patch.name}`: already controlled by `{owner.Patch.name}` in this pass");
                    continue;
                }

                var claim = new RelicBellClaim(patch, rule, index, validated);
                owners[rule.bell] = claim;
                claims.Add(claim);
            }
        }

        return new RelicBellResolution(claims);
    }

    private static bool TryValidate(RelicBellRule rule, out RelicBellValidatedRule validated, out string reason)
    {
        validated = null;
        reason = string.Empty;
        if (!rule.detectionInterval.HasValue
            && !rule.initialWarningDelay.HasValue
            && !rule.intensityLevels.HasValue
            && rule.distanceToLevel == null)
        {
            reason = "rule with no authored bell field";
            return false;
        }

        float detectionInterval = rule.detectionInterval ?? RelicBellVanilla.DetectionInterval;
        if (!IsFinite(detectionInterval)
            || detectionInterval < RelicBellDomains.MinDetectionInterval
            || detectionInterval > RelicBellDomains.MaxDetectionInterval)
        {
            reason = "detectionInterval (expected finite seconds from 0.05 through 60 inclusive)";
            return false;
        }

        float initialWarningDelay = rule.initialWarningDelay ?? RelicBellVanilla.InitialWarningDelay;
        if (!IsFinite(initialWarningDelay)
            || initialWarningDelay < RelicBellDomains.MinInitialWarningDelay
            || initialWarningDelay > RelicBellDomains.MaxInitialWarningDelay)
        {
            reason = "initialWarningDelay (expected finite seconds from 0 through 60 inclusive)";
            return false;
        }

        int intensityLevels = rule.intensityLevels ?? RelicBellVanilla.IntensityLevels;
        if (intensityLevels < RelicBellDomains.MinIntensityLevels
            || intensityLevels > RelicBellDomains.MaxIntensityLevels)
        {
            reason = "intensityLevels (expected an integer from 1 through 5 inclusive)";
            return false;
        }

        RelicBellBand[] bands = [];
        if (rule.distanceToLevel != null)
        {
            List<RelicBellIntensityBand> authored = rule.distanceToLevel;
            if (authored.Count < RelicBellDomains.MinMappingBands
                || authored.Count > RelicBellDomains.MaxMappingBands)
            {
                reason = "distanceToLevel (expected 1 through 5 bands)";
                return false;
            }

            bands = new RelicBellBand[authored.Count];
            float previousUpper = 0f;
            for (int index = 0; index < authored.Count; index++)
            {
                RelicBellIntensityBand band = authored[index];
                if (band == null)
                {
                    reason = $"distanceToLevel[{index}] (expected a band object, not null)";
                    return false;
                }

                float upper = band.upperNormalizedDistance;
                if (!IsFinite(upper) || upper <= 0f || upper > 1f || upper <= previousUpper)
                {
                    reason = $"distanceToLevel[{index}].upperNormalizedDistance (expected finite values strictly increasing above 0 and at most 1)";
                    return false;
                }

                if (band.level < 1 || band.level > intensityLevels)
                {
                    reason = $"distanceToLevel[{index}].level (expected an integer from 1 through the effective {intensityLevels} levels)";
                    return false;
                }

                bands[index] = new RelicBellBand(upper, band.level);
                previousUpper = upper;
            }

            if (bands[bands.Length - 1].UpperNormalizedDistance != 1f)
            {
                reason = "distanceToLevel (the final upperNormalizedDistance must be exactly 1)";
                return false;
            }
        }

        validated = new RelicBellValidatedRule
        {
            DetectionInterval = detectionInterval,
            InitialWarningDelay = initialWarningDelay,
            IntensityLevels = intensityLevels,
            DistanceToLevel = bands,
        };
        return true;
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }
}

/// <summary>
/// Immutable effective values and stable ownership for one live bell handle. The values are queried
/// by the game's own computation paths; no second intensity formula is evaluated for authored levels.
/// </summary>
internal sealed class RelicBellPlan
{
    internal RelicBellPlan(RelicBellClaim claim)
    {
        Patch = claim.Patch;
        Rule = claim.Rule;
        Bell = claim.Rule.bell;
        DetectionInterval = claim.Validated.DetectionInterval;
        InitialWarningDelay = claim.Validated.InitialWarningDelay;
        IntensityLevels = claim.Validated.IntensityLevels;
        DistanceToLevel = claim.Validated.DistanceToLevel;
    }

    internal RelicMechanicsPatch Patch { get; }
    internal RelicBellRule Rule { get; }
    internal string Bell { get; }
    internal float DetectionInterval { get; }
    internal float InitialWarningDelay { get; }
    internal int IntensityLevels { get; }
    internal RelicBellBand[] DistanceToLevel { get; }
}

/// <summary>
/// Query surface implemented by a pass that can describe the active bell plan for a live handle.
/// </summary>
internal interface IRelicBellPlanSource
{
    bool TryGetPlan(object target, out RelicBellPlan plan);
}

/// <summary>
/// Query surface implemented by a pass that completes the game's computed bell intensity.
/// </summary>
internal interface IRelicBellIntensitySource
{
    bool TryCompleteIntensity(object target, int computedLevel, float normalizedProgress, out int effectiveLevel);
}

/// <summary>
/// Completes the candidate produced by the real game arithmetic. Mapping only selects an authored
/// level for a normalized distance; when no supported level can be produced it reports once and
/// returns the vanilla formula's result for that single query without touching the binding.
/// </summary>
internal static class RelicBellIntensity
{
    internal static int Complete(
        int computedLevel,
        float normalizedProgress,
        RelicBellPlan plan,
        Action<string> reportDiagnostic)
    {
        int effective = computedLevel;
        string invalid = null;

        if (plan.DistanceToLevel.Length == 0)
        {
            if (effective < 1 || effective > plan.IntensityLevels)
                invalid = "the game's computed level is outside the supported domain";
        }
        else
        {
            bool found = false;
            if (!float.IsNaN(normalizedProgress) && !float.IsInfinity(normalizedProgress) && normalizedProgress >= 0f)
            {
                foreach (RelicBellBand band in plan.DistanceToLevel)
                {
                    if (normalizedProgress < band.UpperNormalizedDistance)
                    {
                        effective = band.Level;
                        found = true;
                        break;
                    }
                }
            }

            if (!found)
                invalid = "normalized distance has no authored band";
            else if (effective < 1 || effective > plan.IntensityLevels)
                invalid = "the mapped level is outside the supported domain";
        }

        if (invalid == null)
            return effective;

        int vanilla = VanillaIntensity(normalizedProgress);
        reportDiagnostic?.Invoke(
            $"Relic bell `{plan.Bell}` claimed by stats patch `{plan.Patch.name}` computed effective intensity {effective.ToString(CultureInfo.InvariantCulture)} "
            + $"outside the supported domain 1..{plan.IntensityLevels} at normalized progress {normalizedProgress.ToString("R", CultureInfo.InvariantCulture)} "
            + $"({invalid}); using vanilla result {vanilla.ToString(CultureInfo.InvariantCulture)} for this query");
        return vanilla;
    }

    internal static int VanillaIntensity(float normalizedProgress)
    {
        return (int)Math.Ceiling(RelicBellVanilla.IntensityLevels - normalizedProgress * RelicBellVanilla.IntensityLevels);
    }
}

/// <summary>
/// Independent Relic bell rule pass. It owns only in-memory handle bindings. Reverting, deactivation,
/// and scene changes remove bindings so the next game query evaluates its vanilla computation.
/// </summary>
internal sealed class RelicBellOverridePass : IRelicMechanicsRulePass, IRelicBellPlanSource, IRelicBellIntensitySource
{
    private readonly Func<IRelicBellMechanicsHost> _hostProvider;
    private readonly List<BellBinding> _bindings = [];
    private readonly HashSet<string> _reportedFallbacks = new HashSet<string>(StringComparer.Ordinal);
    private Action<string> _reportDiagnostic = _ => { };

    internal RelicBellOverridePass(Func<IRelicBellMechanicsHost> hostProvider)
    {
        _hostProvider = hostProvider;
    }

    public void Reconcile(
        RelicMechanicsPatch[] patches,
        Func<RelicMechanicsPatch, bool> isActive,
        Action<string> reportDiagnostic)
    {
        _reportDiagnostic = reportDiagnostic ?? (_ => { });
        _bindings.Clear();
        _reportedFallbacks.Clear();

        RelicBellResolution resolution = RelicBellResolver.Resolve(patches, isActive, _reportDiagnostic);
        if (resolution.Claims.Count == 0)
            return;

        IRelicBellMechanicsHost host = _hostProvider();
        IEnumerable<RelicBellLiveTarget> liveTargets = host != null ? host.FindLiveBellTargets() : null;
        if (liveTargets == null)
            liveTargets = [];

        var uniqueTargets = new List<RelicBellLiveTarget>();
        foreach (RelicBellLiveTarget liveTarget in liveTargets)
        {
            if (liveTarget == null || liveTarget.Target == null)
                continue;

            bool duplicate = false;
            foreach (RelicBellLiveTarget existing in uniqueTargets)
            {
                if (ReferenceEquals(existing.Target, liveTarget.Target))
                {
                    duplicate = true;
                    break;
                }
            }

            if (!duplicate)
                uniqueTargets.Add(liveTarget);
        }

        foreach (RelicBellClaim claim in resolution.Claims)
        {
            var plan = new RelicBellPlan(claim);
            int matches = 0;
            foreach (RelicBellLiveTarget liveTarget in uniqueTargets)
            {
                if (!string.Equals(liveTarget.Bell, claim.Rule.bell, StringComparison.Ordinal))
                    continue;

                _bindings.Add(new BellBinding(liveTarget.Target, plan));
                matches++;
            }

            if (matches == 0)
                _reportDiagnostic($"No live target found for Relic bell `{claim.Rule.bell}` claimed by stats patch `{claim.Patch.name}`; no override applied");
        }
    }

    public bool IsApplied(RelicMechanicsPatch patch)
    {
        foreach (BellBinding binding in _bindings)
        {
            if (ReferenceEquals(binding.Plan.Patch, patch))
                return true;
        }

        return false;
    }

    public bool TryGetPlan(object target, out RelicBellPlan plan)
    {
        if (target != null)
        {
            foreach (BellBinding binding in _bindings)
            {
                if (ReferenceEquals(binding.Target, target))
                {
                    plan = binding.Plan;
                    return true;
                }
            }
        }

        plan = null;
        return false;
    }

    public bool TryCompleteIntensity(object target, int computedLevel, float normalizedProgress, out int effectiveLevel)
    {
        if (!TryGetPlan(target, out RelicBellPlan plan))
        {
            effectiveLevel = computedLevel;
            return false;
        }

        effectiveLevel = RelicBellIntensity.Complete(computedLevel, normalizedProgress, plan, message =>
        {
            if (_reportedFallbacks.Add(message))
                _reportDiagnostic(message);
        });
        return true;
    }

    private sealed class BellBinding
    {
        internal BellBinding(object target, RelicBellPlan plan)
        {
            Target = target;
            Plan = plan;
        }

        internal object Target { get; }
        internal RelicBellPlan Plan { get; }
    }
}
