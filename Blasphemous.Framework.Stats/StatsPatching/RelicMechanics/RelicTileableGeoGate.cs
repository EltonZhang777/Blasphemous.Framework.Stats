namespace Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;

/// <summary>
/// Visibility state of a <c>TileableGeo</c> component as consumed by its vanilla
/// <c>CheckDistanceToPenitent</c> gate. Numeric values match the game's nested
/// <c>TILEABLE_GEO_STATES</c> enum.
/// </summary>
internal enum RelicTileableGeoGateState
{
    Hidden = 0,
    Showing = 1,
    Shown = 2,
    Hiding = 3,
}

/// <summary>
/// Pure gate action selected by the vanilla RE10 visibility rules for one evaluation.
/// </summary>
internal enum RelicTileableGeoGateAction
{
    None,
    Show,
    Hide,
}

/// <summary>
/// Reconciled effective inputs for one live <c>TileableGeo</c> handle. Authored field values are the
/// effective values written by the field pass; <see cref="RelicEquippedOverride"/> is a runtime-only
/// equip outcome that is never written to the component.
/// </summary>
internal sealed class RelicTileableGeoPlan
{
    internal RelicTileableGeoPlan(
        bool affectedByRelic,
        float relicEffectiveRadius,
        bool? relicEquippedOverride)
    {
        AffectedByRelic = affectedByRelic;
        RelicEffectiveRadius = relicEffectiveRadius;
        RelicEquippedOverride = relicEquippedOverride;
    }

    internal bool AffectedByRelic { get; }
    internal float RelicEffectiveRadius { get; }
    internal bool? RelicEquippedOverride { get; }
}

/// <summary>
/// Implemented by a Relic pass that can expose the reconciled effective <c>TileableGeo</c> gate inputs
/// for one live handle.
/// </summary>
internal interface IRelicTileableGeoPlanSource
{
    bool TryGetPlan(object target, out RelicTileableGeoPlan plan);
}

/// <summary>
/// Pure model of the vanilla <c>TileableGeo</c> distance gate. It intentionally mirrors the strict
/// comparisons: a hidden block shows only inside the radius while equipped; a shown block hides when
/// unequipped or strictly outside the radius. An effective <c>affectedByRelic == false</c> always
/// selects no action, preserving vanilla's no-distance-check path. Transitional states also select no
/// action because the game only applies the distance gate to fully hidden or shown blocks.
/// Production Harmony adapters let the game execute this same logic using the effective component
/// fields and the scoped effective equip outcome, so real geometry remains authoritative.
/// </summary>
internal static class RelicTileableGeoGate
{
    internal static RelicTileableGeoGateAction Evaluate(
        bool affectedByRelic,
        float relicEffectiveRadius,
        bool vanillaEquipped,
        bool? relicEquippedOverride,
        RelicTileableGeoGateState state,
        float distance)
    {
        if (!affectedByRelic)
            return RelicTileableGeoGateAction.None;

        bool equipped = relicEquippedOverride ?? vanillaEquipped;
        if (state == RelicTileableGeoGateState.Hidden)
            return distance < relicEffectiveRadius && equipped
                ? RelicTileableGeoGateAction.Show
                : RelicTileableGeoGateAction.None;

        if (state == RelicTileableGeoGateState.Shown)
            return !equipped || distance > relicEffectiveRadius
                ? RelicTileableGeoGateAction.Hide
                : RelicTileableGeoGateAction.None;

        return RelicTileableGeoGateAction.None;
    }
}
