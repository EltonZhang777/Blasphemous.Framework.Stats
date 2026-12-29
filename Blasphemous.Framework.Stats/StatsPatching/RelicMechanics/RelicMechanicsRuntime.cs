using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;

/// <summary>
/// One extensible rule family inside the Relic mechanics runtime. Later Relic rule kinds add another
/// pass without changing the session lifecycle or the two named gate adapters.
/// </summary>
internal interface IRelicMechanicsRulePass
{
    void Reconcile(
        RelicMechanicsPatch[] patches,
        Func<RelicMechanicsPatch, bool> isActive,
        Action<string> reportDiagnostic);

    bool IsApplied(RelicMechanicsPatch patch);
}

/// <summary>
/// Implemented by a Relic pass that can answer a named gate query for one live target handle.
/// </summary>
internal interface IRelicGateOverrideSource
{
    bool TryOverride(object target, RelicGateObservation observation, out bool forcedResult);
}

/// <summary>
/// The claim selected for one gate during a single resolution. A claim belongs to a patch and one
/// of its valid rules; it is session runtime data and is never serialized.
/// </summary>
internal sealed class RelicGateClaim
{
    internal RelicGateClaim(RelicMechanicsPatch patch, RelicGateRule rule, int ruleIndex)
    {
        Patch = patch;
        Rule = rule;
        RuleIndex = ruleIndex;
    }

    internal RelicMechanicsPatch Patch { get; }
    internal RelicGateRule Rule { get; }
    internal int RuleIndex { get; }
}

/// <summary>
/// Pure result of resolving every registered Relic mechanics patch. It contains only supported gates
/// with one valid owner each.
/// </summary>
internal sealed class RelicGateResolution
{
    internal RelicGateResolution(List<RelicGateClaim> claims)
    {
        Claims = claims;
    }

    /// <summary>
    /// Winning claims in first-owner order.
    /// </summary>
    internal List<RelicGateClaim> Claims { get; }
}

/// <summary>
/// Pure rule resolver: validates every registered rule, reports malformed or unknown rules, and
/// assigns each supported gate to the first active registration claiming it.
/// </summary>
internal static class RelicGateResolver
{
    internal static RelicGateResolution Resolve(
        IEnumerable<RelicMechanicsPatch> patches,
        Func<RelicMechanicsPatch, bool> isActive,
        Action<string> reportDiagnostic)
    {
        var claims = new List<RelicGateClaim>();
        var owners = new Dictionary<string, RelicGateClaim>(StringComparer.Ordinal);

        foreach (RelicMechanicsPatch patch in patches)
        {
            if (patch == null)
                continue;

            // A patch that authors only bell mechanics or consumer field rules is not a malformed
            // gate patch. Keep the original missing-gate diagnostics for every patch without either.
            bool authorsBellRules = patch.bellRules != null && patch.bellRules.Count > 0;
            bool authorsFieldRules = patch.fieldRules != null && patch.fieldRules.Count > 0;
            bool authorsOtherRules = authorsBellRules || authorsFieldRules;
            if (patch.gateRules == null)
            {
                if (!authorsOtherRules)
                    reportDiagnostic($"Relic mechanics patch `{patch.name}` has no gateRules list; no Relic gates applied");
                continue;
            }

            if (patch.gateRules.Count == 0)
            {
                if (!authorsOtherRules)
                    reportDiagnostic($"Relic mechanics patch `{patch.name}` has no gateRules; no Relic gates applied");
                continue;
            }

            var gatesInThisPatch = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < patch.gateRules.Count; index++)
            {
                RelicGateRule rule = patch.gateRules[index];
                if (rule == null)
                {
                    reportDiagnostic($"Relic mechanics patch `{patch.name}` has a null rule at index {index}; skipping it");
                    continue;
                }

                if (string.IsNullOrEmpty(rule.gate))
                {
                    reportDiagnostic($"Relic mechanics patch `{patch.name}` has a rule at index {index} without a gate; skipping it");
                    continue;
                }

                if (!RelicGateCatalog.TryFind(rule.gate, out RelicGateDefinition _))
                {
                    reportDiagnostic($"Relic mechanics patch `{patch.name}` has a rule at index {index} naming unknown Relic gate `{rule.gate}`; skipping it");
                    continue;
                }

                if (!rule.forceResult.HasValue)
                {
                    reportDiagnostic($"Relic mechanics patch `{patch.name}` rule `{rule.gate}` at index {index} is missing forceResult; skipping it");
                    continue;
                }

                if (!gatesInThisPatch.Add(rule.gate))
                {
                    reportDiagnostic($"Skipping duplicate Relic gate `{rule.gate}` in stats patch `{patch.name}` at index {index}: it is listed more than once");
                    continue;
                }

                if (!isActive(patch))
                    continue;

                if (owners.TryGetValue(rule.gate, out RelicGateClaim owner))
                {
                    reportDiagnostic($"Skipping Relic gate `{rule.gate}` in stats patch `{patch.name}`: already controlled by `{owner.Patch.name}` in this pass");
                    continue;
                }

                var claim = new RelicGateClaim(patch, rule, index);
                owners[rule.gate] = claim;
                claims.Add(claim);
            }
        }

        return new RelicGateResolution(claims);
    }
}

/// <summary>
/// Pure runtime for the named gate rule family. It turns the resolved owners and live handles into
/// in-memory bindings and answers the Harmony adapters. Reverting simply forgets a binding; no game
/// object, inventory value, or serialized patch is ever written.
/// </summary>
internal sealed class RelicGateOverridePass : IRelicMechanicsRulePass, IRelicGateOverrideSource
{
    private readonly Func<IRelicMechanicsHost> _hostProvider;
    private readonly Dictionary<string, GateBinding> _bindings = new Dictionary<string, GateBinding>(StringComparer.Ordinal);

    internal RelicGateOverridePass(Func<IRelicMechanicsHost> hostProvider)
    {
        _hostProvider = hostProvider;
    }

    public void Reconcile(
        RelicMechanicsPatch[] patches,
        Func<RelicMechanicsPatch, bool> isActive,
        Action<string> reportDiagnostic)
    {
        RelicGateResolution resolution = RelicGateResolver.Resolve(patches, isActive, reportDiagnostic);
        var desired = new HashSet<string>(StringComparer.Ordinal);
        foreach (RelicGateClaim claim in resolution.Claims)
            desired.Add(claim.Rule.gate);

        foreach (string gate in new List<string>(_bindings.Keys))
        {
            if (!desired.Contains(gate))
                _bindings.Remove(gate);
        }

        var liveByGate = new Dictionary<string, List<object>>(StringComparer.Ordinal);
        IRelicMechanicsHost host = _hostProvider();
        if (host != null)
        {
            IEnumerable<RelicGateLiveTarget> liveTargets = host.FindLiveGateTargets();
            if (liveTargets != null)
            {
                foreach (RelicGateLiveTarget liveTarget in liveTargets)
                {
                    if (liveTarget == null || liveTarget.Target == null || liveTarget.Observation == null)
                        continue;

                    if (!RelicGateCatalog.TryMatch(liveTarget.Observation, out RelicGateDefinition definition))
                        continue;

                    if (!liveByGate.TryGetValue(definition.Id, out List<object> handles))
                    {
                        handles = new List<object>();
                        liveByGate[definition.Id] = handles;
                    }

                    if (!ContainsReference(handles, liveTarget.Target))
                        handles.Add(liveTarget.Target);
                }
            }
        }

        foreach (RelicGateClaim claim in resolution.Claims)
        {
            string gate = claim.Rule.gate;
            if (!liveByGate.TryGetValue(gate, out List<object> handles) || handles.Count == 0)
            {
                _bindings.Remove(gate);
                reportDiagnostic($"No live target found for Relic gate `{gate}` claimed by stats patch `{claim.Patch.name}`; no override applied");
                continue;
            }

            bool forceResult = claim.Rule.forceResult.Value;
            if (_bindings.TryGetValue(gate, out GateBinding existing)
                && ReferenceEquals(existing.Patch, claim.Patch)
                && ReferenceEquals(existing.Rule, claim.Rule)
                && existing.ForceResult == forceResult
                && SameTargets(existing.Targets, handles))
            {
                continue;
            }

            _bindings[gate] = new GateBinding(claim.Patch, claim.Rule, forceResult, handles);
        }
    }

    public bool IsApplied(RelicMechanicsPatch patch)
    {
        foreach (GateBinding binding in _bindings.Values)
        {
            if (ReferenceEquals(binding.Patch, patch))
                return true;
        }

        return false;
    }

    public bool TryOverride(object target, RelicGateObservation observation, out bool forcedResult)
    {
        forcedResult = false;
        if (target == null || !RelicGateCatalog.TryMatch(observation, out RelicGateDefinition definition))
            return false;

        if (!_bindings.TryGetValue(definition.Id, out GateBinding binding)
            || !ContainsReference(binding.Targets, target))
            return false;

        forcedResult = binding.ForceResult;
        return true;
    }

    private static bool ContainsReference(List<object> targets, object target)
    {
        foreach (object candidate in targets)
        {
            if (ReferenceEquals(candidate, target))
                return true;
        }

        return false;
    }

    private static bool SameTargets(List<object> left, List<object> right)
    {
        if (left.Count != right.Count)
            return false;

        for (int index = 0; index < left.Count; index++)
        {
            if (!ReferenceEquals(left[index], right[index]))
                return false;
        }

        return true;
    }

    private sealed class GateBinding
    {
        internal GateBinding(RelicMechanicsPatch patch, RelicGateRule rule, bool forceResult, List<object> targets)
        {
            Patch = patch;
            Rule = rule;
            ForceResult = forceResult;
            Targets = targets;
        }

        internal RelicMechanicsPatch Patch { get; }
        internal RelicGateRule Rule { get; }
        internal bool ForceResult { get; }
        internal List<object> Targets { get; }
    }
}

/// <summary>
/// Facade over the Relic mechanics rule passes. New Relic rule kinds plug in as additional
/// <see cref="IRelicMechanicsRulePass"/> instances while gate result queries remain available here.
/// </summary>
internal sealed class RelicMechanicsRuntime
{
    private readonly IRelicMechanicsRulePass[] _passes;

    internal RelicMechanicsRuntime(params IRelicMechanicsRulePass[] passes)
    {
        _passes = passes ?? [];
    }

    internal void Reconcile(
        RelicMechanicsPatch[] patches,
        Func<RelicMechanicsPatch, bool> isActive,
        Action<string> reportDiagnostic)
    {
        foreach (IRelicMechanicsRulePass pass in _passes)
            pass.Reconcile(patches, isActive, reportDiagnostic);
    }

    internal bool IsApplied(RelicMechanicsPatch patch)
    {
        foreach (IRelicMechanicsRulePass pass in _passes)
        {
            if (pass.IsApplied(patch))
                return true;
        }

        return false;
    }

    internal bool TryOverrideRelicGate(object target, RelicGateObservation observation, out bool forcedResult)
    {
        foreach (IRelicMechanicsRulePass pass in _passes)
        {
            if (pass is IRelicGateOverrideSource source
                && source.TryOverride(target, observation, out forcedResult))
            {
                return true;
            }
        }

        forcedResult = false;
        return false;
    }

    internal bool TryGetRelicBellPlan(object target, out RelicBellPlan plan)
    {
        foreach (IRelicMechanicsRulePass pass in _passes)
        {
            if (pass is IRelicBellPlanSource source && source.TryGetPlan(target, out plan))
                return true;
        }

        plan = null;
        return false;
    }

    internal bool TryCompleteRelicBellIntensity(
        object target,
        int computedLevel,
        float normalizedProgress,
        out int effectiveLevel)
    {
        foreach (IRelicMechanicsRulePass pass in _passes)
        {
            if (pass is IRelicBellIntensitySource source
                && source.TryCompleteIntensity(target, computedLevel, normalizedProgress, out effectiveLevel))
            {
                return true;
            }
        }

        effectiveLevel = computedLevel;
        return false;
    }

    internal bool TryGetRelicTileableGeoPlan(object target, out RelicTileableGeoPlan plan)
    {
        foreach (IRelicMechanicsRulePass pass in _passes)
        {
            if (pass is IRelicTileableGeoPlanSource source && source.TryGetPlan(target, out plan))
                return true;
        }

        plan = null;
        return false;
    }
}
