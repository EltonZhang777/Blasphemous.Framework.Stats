using Blasphemous.Framework.Stats.Components;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;

/// <summary>
/// A stats patch that authors named Relic gameplay gates, computed bell mechanics, and Relic
/// consumer fields while active.
/// </summary>
/// <remarks>
/// The patch participates in the normal stats-patch registration, activation, conflict, and pass
/// lifecycle. It never equips or grants a Relic: gate rules redirect only the evaluation result of a
/// listed named PlayMaker call site, bell rules feed the real bell's detection timing and intensity
/// computation without rewriting presentation, audio, or debug state, and field rules override only
/// the listed authored fields of loaded <c>FaithPlatform</c>, <c>MudAreaEffect</c>, and
/// <c>TileableGeo</c> components. A TileableGeo rule may also supply the runtime-only effective RE10
/// equip outcome consumed by its distance gate. Real Relic slots, the owned Relic list, save data, UI,
/// and other inventory callers are unaffected. The three rule lists are optional and additive: a
/// patch may carry any combination of gate, bell, and field rules.
/// </remarks>
public class RelicMechanicsPatch : BaseStatsPatch
{
    /// <summary>
    /// Named Relic gate rules checked during each Relic mechanics pass.
    /// </summary>
    /// <remarks>
    /// A missing, null, or empty list is diagnosed when the patch authors no bell or field rules. A
    /// bell-only or field-only patch may omit this list without a diagnostic. An invalid rule is
    /// diagnosed and skipped without preventing other valid rules in the same patch from taking effect.
    /// </remarks>
    public List<RelicGateRule> gateRules = [];

    /// <summary>
    /// Authored bell mechanics rules checked during each Relic mechanics pass.
    /// </summary>
    /// <remarks>
    /// This list is optional and independent of <see cref="gateRules"/>. A missing, null, or empty list
    /// contributes no bell claims. Each rule replaces only the bell fields it authors; omitted fields
    /// retain their vanilla values. Invalid rules are diagnosed and skipped as a whole.
    /// </remarks>
    public List<RelicBellRule> bellRules = [];

    /// <summary>
    /// Consumer field rules checked during each Relic mechanics pass.
    /// </summary>
    /// <remarks>
    /// A missing or null list is diagnosed by the pass. An empty list is allowed so gate-only and
    /// bell-only patches produced before field rules existed stay valid. Each rule targets an authored
    /// field in <c>FaithPlatform</c>, <c>MudAreaEffect</c>, or <c>TileableGeo</c>, except the
    /// runtime-only <see cref="RelicFieldIds.RelicEquipped"/> input for TileableGeo. An invalid rule is
    /// diagnosed and skipped without preventing other valid rules in the same patch from taking effect.
    /// </remarks>
    public List<RelicFieldRule> fieldRules = [];
}

/// <summary>
/// One rule that overrides a named Relic gameplay gate while its owning patch is active.
/// </summary>
public sealed class RelicGateRule
{
    /// <summary>
    /// Stable identifier of the named gate. See <see cref="RelicGateIds"/> for the supported values.
    /// </summary>
    public string gate;

    /// <summary>
    /// The result returned to the named gate. <c>true</c> forces success and <c>false</c> forces
    /// failure. The value is nullable so a missing JSON value is diagnosed instead of defaulting
    /// silently to <c>false</c>.
    /// </summary>
    public bool? forceResult;
}

/// <summary>
/// Stable identifiers for the Relic gameplay gates that can be overridden by a
/// <see cref="RelicMechanicsPatch"/>.
/// </summary>
/// <remarks>
/// The six Redento gates are distinguished by scene because their runtime GameObject, PlayMaker FSM,
/// and state names are the same in every scene.
/// </remarks>
public static class RelicGateIds
{
    /// <summary>
    /// The RE04 equip gate on <c>LeftPuzzleCheck</c> in <c>D01Z05S21</c>.
    /// </summary>
    public const string Re04LeftPuzzleCheck = "RE04.LeftPuzzleCheck";

    /// <summary>
    /// The RE04 equip gate on <c>RightPuzzleCheck</c> in <c>D01Z05S21</c>.
    /// </summary>
    public const string Re04RightPuzzleCheck = "RE04.RightPuzzleCheck";

    /// <summary>
    /// The RE03 ownership gate on Redento in <c>D01Z03S06</c>.
    /// </summary>
    public const string Re03RedentoD01Z03S06 = "RE03.Redento.D01Z03S06";

    /// <summary>
    /// The RE03 ownership gate on Redento in <c>D03Z01S03</c>.
    /// </summary>
    public const string Re03RedentoD03Z01S03 = "RE03.Redento.D03Z01S03";

    /// <summary>
    /// The RE03 ownership gate on Redento in <c>D04BZ02S01</c>.
    /// </summary>
    public const string Re03RedentoD04BZ02S01 = "RE03.Redento.D04BZ02S01";

    /// <summary>
    /// The RE03 ownership gate on Redento in <c>D04Z01S04</c>.
    /// </summary>
    public const string Re03RedentoD04Z01S04 = "RE03.Redento.D04Z01S04";

    /// <summary>
    /// The RE03 ownership gate on Redento in <c>D04Z02S20</c>.
    /// </summary>
    public const string Re03RedentoD04Z02S20 = "RE03.Redento.D04Z02S20";

    /// <summary>
    /// The RE03 ownership gate on Redento in <c>D17Z01S04</c>.
    /// </summary>
    public const string Re03RedentoD17Z01S04 = "RE03.Redento.D17Z01S04";
}
