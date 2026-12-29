using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;

/// <summary>
/// Whether a Relic field rule applies to a whole component family or to one authored instance.
/// </summary>
internal sealed class RelicFieldRuleScope
{
    private RelicFieldRuleScope(bool isInstance, RelicInstanceIdentity instance)
    {
        IsInstance = isInstance;
        Instance = instance;
    }

    internal bool IsInstance { get; }
    internal RelicInstanceIdentity Instance { get; }

    internal static RelicFieldRuleScope Family()
    {
        return new RelicFieldRuleScope(false, null);
    }

    internal static RelicFieldRuleScope ForInstance(RelicInstanceIdentity instance)
    {
        return new RelicFieldRuleScope(true, instance);
    }
}

/// <summary>
/// One valid active field rule selected by resolution. It is session runtime data and is never
/// serialized.
/// </summary>
internal sealed class RelicFieldClaim
{
    internal RelicFieldClaim(
        RelicMechanicsPatch patch,
        RelicFieldRule rule,
        int ruleIndex,
        RelicFieldDefinition field,
        RelicFieldRuleScope scope,
        RelicFieldValue value)
    {
        Patch = patch;
        Rule = rule;
        RuleIndex = ruleIndex;
        Field = field;
        Scope = scope;
        Value = value;
        ScopeKey = new RelicFieldScopeKey(field, scope.Instance);
    }

    internal RelicMechanicsPatch Patch { get; }
    internal RelicFieldRule Rule { get; }
    internal int RuleIndex { get; }
    internal RelicFieldDefinition Field { get; }
    internal RelicFieldRuleScope Scope { get; }
    internal RelicFieldValue Value { get; }
    internal RelicFieldScopeKey ScopeKey { get; }
    internal bool IsInstance => Scope.IsInstance;
    internal RelicInstanceIdentity Instance => Scope.Instance;
}

/// <summary>
/// Pure result of resolving every registered Relic mechanics patch's field rules. It contains the
/// winning claims for family defaults and explicit instance exceptions in registration order.
/// </summary>
internal sealed class RelicFieldResolution
{
    internal RelicFieldResolution(List<RelicFieldClaim> claims)
    {
        Claims = claims;
    }

    /// <summary>
    /// Winning claims in first-owner order. Family defaults and instance exceptions for the same field
    /// coexist because they occupy different scopes.
    /// </summary>
    internal List<RelicFieldClaim> Claims { get; }
}

/// <summary>
/// Pure layered rule resolver shared by every supported Relic consumer field family. It validates all
/// registered rules (including rules of inactive patches), reports malformed, unknown, or duplicate
/// rules, and assigns each field scope (family default or explicit instance) to the first active
/// registration claiming that scope. Explicit instance rules are deliberately kept in a separate
/// scope from family defaults so they can shadow a default for one field without conflicting with it.
/// New consumer families plug in by adding a family to <see cref="RelicFieldCatalog"/> and host
/// read/write support; the layering, precedence, and diagnostics stay unchanged.
/// </summary>
internal static class RelicFieldResolver
{
    internal static RelicFieldResolution Resolve(
        IEnumerable<RelicMechanicsPatch> patches,
        Func<RelicMechanicsPatch, bool> isActive,
        Action<string> reportDiagnostic)
    {
        var claims = new List<RelicFieldClaim>();
        var owners = new Dictionary<RelicFieldScopeKey, RelicFieldClaim>();

        foreach (RelicMechanicsPatch patch in patches)
        {
            if (patch == null)
                continue;

            if (patch.fieldRules == null)
            {
                reportDiagnostic($"Relic mechanics patch `{patch.name}` has a null fieldRules list; no Relic field rules applied");
                continue;
            }

            if (patch.fieldRules.Count == 0)
                continue;

            var scopesInThisPatch = new HashSet<RelicFieldScopeKey>();
            for (int index = 0; index < patch.fieldRules.Count; index++)
            {
                RelicFieldRule rule = patch.fieldRules[index];
                if (rule == null)
                {
                    reportDiagnostic($"Relic mechanics patch `{patch.name}` has a null field rule at index {index}; skipping it");
                    continue;
                }

                if (string.IsNullOrEmpty(rule.family))
                {
                    reportDiagnostic($"Relic mechanics patch `{patch.name}` field rule at index {index} has no family; skipping it");
                    continue;
                }

                if (!RelicFieldCatalog.TryFindFamily(rule.family, out RelicFieldFamily family))
                {
                    reportDiagnostic($"Relic mechanics patch `{patch.name}` field rule at index {index} names unknown Relic field family `{rule.family}`; skipping it");
                    continue;
                }

                if (string.IsNullOrEmpty(rule.field))
                {
                    reportDiagnostic($"Relic mechanics patch `{patch.name}` field rule at index {index} has no field; skipping it");
                    continue;
                }

                if (!family.TryFindField(rule.field, out RelicFieldDefinition field))
                {
                    reportDiagnostic($"Relic mechanics patch `{patch.name}` field rule at index {index} names unknown Relic field `{rule.family}.{rule.field}`; skipping it");
                    continue;
                }

                if (!TryReadValue(patch, rule, field, index, reportDiagnostic, out RelicFieldValue value))
                    continue;

                RelicFieldRuleScope scope;
                if (rule.instance == null)
                {
                    scope = RelicFieldRuleScope.Family();
                }
                else
                {
                    string selectorProblem = ValidateSelector(rule.instance, family);
                    if (selectorProblem != null)
                    {
                        reportDiagnostic($"Relic mechanics patch `{patch.name}` field rule `{field.QualifiedName}` at index {index} {selectorProblem}; skipping it");
                        continue;
                    }

                    scope = RelicFieldRuleScope.ForInstance(new RelicInstanceIdentity(
                        rule.instance.scene,
                        rule.instance.path,
                        rule.instance.componentType,
                        rule.instance.occurrence.Value));
                }

                var scopeKey = new RelicFieldScopeKey(field, scope.Instance);
                if (!scopesInThisPatch.Add(scopeKey))
                {
                    reportDiagnostic($"Skipping duplicate Relic field rule for `{field.QualifiedName}` ({DescribeScope(scope)}) in stats patch `{patch.name}` at index {index}: it is listed more than once");
                    continue;
                }

                if (!isActive(patch))
                    continue;

                if (owners.TryGetValue(scopeKey, out RelicFieldClaim owner))
                {
                    reportDiagnostic($"Skipping Relic field rule for `{field.QualifiedName}` ({DescribeScope(scope)}) in stats patch `{patch.name}`: already controlled by `{owner.Patch.name}` in this pass");
                    continue;
                }

                var claim = new RelicFieldClaim(patch, rule, index, field, scope, value);
                owners[scopeKey] = claim;
                claims.Add(claim);
            }
        }

        return new RelicFieldResolution(claims);
    }

    internal static string DescribeScope(RelicFieldRuleScope scope)
    {
        if (!scope.IsInstance)
            return "family default";

        RelicInstanceIdentity instance = scope.Instance;
        return $"instance {instance.SceneId}:{instance.HierarchyPath} ({instance.ComponentType}#{instance.Occurrence})";
    }

    private static bool TryReadValue(
        RelicMechanicsPatch patch,
        RelicFieldRule rule,
        RelicFieldDefinition field,
        int index,
        Action<string> reportDiagnostic,
        out RelicFieldValue value)
    {
        if (field.Kind == RelicFieldValueKind.Boolean)
        {
            if (rule.floatValue.HasValue)
            {
                reportDiagnostic($"Relic mechanics patch `{patch.name}` field rule `{field.QualifiedName}` at index {index} must use boolValue; skipping it");
                value = default(RelicFieldValue);
                return false;
            }

            if (!rule.boolValue.HasValue)
            {
                reportDiagnostic($"Relic mechanics patch `{patch.name}` field rule `{field.QualifiedName}` at index {index} is missing boolValue; skipping it");
                value = default(RelicFieldValue);
                return false;
            }

            value = RelicFieldValue.FromBool(rule.boolValue.Value);
            return true;
        }

        if (rule.boolValue.HasValue)
        {
            reportDiagnostic($"Relic mechanics patch `{patch.name}` field rule `{field.QualifiedName}` at index {index} must use floatValue; skipping it");
            value = default(RelicFieldValue);
            return false;
        }

        if (!rule.floatValue.HasValue)
        {
            reportDiagnostic($"Relic mechanics patch `{patch.name}` field rule `{field.QualifiedName}` at index {index} is missing floatValue; skipping it");
            value = default(RelicFieldValue);
            return false;
        }

        float numericValue = rule.floatValue.Value;
        if (float.IsNaN(numericValue) || float.IsInfinity(numericValue) || numericValue < 0f)
        {
            reportDiagnostic($"Relic mechanics patch `{patch.name}` field rule `{field.QualifiedName}` at index {index} has an invalid floatValue for `{field.QualifiedName}` (must be finite and non-negative); skipping it");
            value = default(RelicFieldValue);
            return false;
        }

        value = RelicFieldValue.FromFloat(numericValue);
        return true;
    }

    private static string ValidateSelector(RelicInstanceSelector selector, RelicFieldFamily family)
    {
        if (string.IsNullOrEmpty(selector.scene))
            return "has an instance selector without a scene";
        if (string.IsNullOrEmpty(selector.path))
            return "has an instance selector without a hierarchy path";
        if (string.IsNullOrEmpty(selector.componentType))
            return "has an instance selector without a componentType";
        if (!selector.occurrence.HasValue)
            return "has an instance selector without an occurrence";
        if (selector.occurrence.Value < 0)
            return "has an instance selector with a negative occurrence";
        if (!string.Equals(selector.componentType, family.ComponentType, StringComparison.Ordinal))
            return $"has an instance selector componentType `{selector.componentType}` that does not match family `{family.Key}` component type `{family.ComponentType}`";

        return null;
    }
}
