using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats;

/// <summary>
/// The port the <see cref="ItemPatchApplier"/> drives the game through. Everything the applier needs
/// from the runtime — target lookup, component enumeration, component creation and destruction,
/// inheritance fields, prayer fervour and cast duration — is expressed here.
/// </summary>
/// <remarks>
/// Handles are opaque objects. The production adapter maps them to the real
/// <c>BaseInventoryObject</c> and <c>MonoBehaviour</c> instances, while tests supply plain data, so the
/// tested core never references a Unity type.
/// </remarks>
internal interface IItemPatchHost
{
    /// <summary>
    /// Resolves the live inventory object with this id, or <c>null</c> when it does not exist.
    /// </summary>
    object ResolveTarget(string itemId);

    /// <summary>
    /// Whether the target is a prayer, which is the only item kind with a fervour cost and a cast duration.
    /// </summary>
    bool IsPrayer(object target);

    /// <summary>
    /// Whether the target is a Relic. Relic-only operations, such as in-place effect overrides and
    /// ItemFlag ownership transitions, must not be applied to other item kinds.
    /// </summary>
    bool IsRelic(object target);

    /// <summary>
    /// Whether a Relic target is currently equipped. Lifecycle hooks are only driven immediately for
    /// an equipped Relic; an unequipped Relic receives them from the game's later equip broadcast.
    /// </summary>
    bool IsRelicEquipped(object target);

    /// <summary>
    /// The components attached to the target, in the game's own order.
    /// </summary>
    IEnumerable<object> GetComponents(object target);

    /// <summary>
    /// Whether the component is an external effect host tracked by Stats. Membership is keyed by
    /// instance identity; the component's script type is never used to classify it.
    /// </summary>
    bool IsTrackedEffect(object component);

    /// <summary>
    /// Whether the component was destroyed earlier in the current item pass and is only waiting for
    /// Unity's end-of-frame removal. Such a handle is no longer a live override or restore target.
    /// </summary>
    bool IsPendingDestruction(object component);

    /// <summary>
    /// The runtime script type of a component handle, used to resolve its JSON representation.
    /// </summary>
    Type GetComponentType(object component);

    /// <summary>
    /// Reports a fail-safe diagnostic when the JSON machinery encounters a tracked host.
    /// </summary>
    void ReportDiagnostic(string message);

    /// <summary>
    /// Adds a component of the given script type to the target, or returns <c>null</c> when the game
    /// refuses it.
    /// </summary>
    object AddComponent(object target, Type scriptType);

    /// <summary>
    /// Destroys a component the applier added.
    /// </summary>
    void DestroyComponent(object component);

    /// <summary>
    /// Runs the component's un-equip hook so a deleted effect stops acting before it is destroyed.
    /// </summary>
    void DisableComponent(object component);

    /// <summary>
    /// Runs the component's equip hook so an in-place write, addition, or restoration can establish
    /// the component's effect immediately while the Relic is already equipped.
    /// </summary>
    void EnableComponent(object component);

    /// <summary>
    /// Serializes a vanilla component into a fresh <see cref="ObjectEffectValues"/> snapshot, or returns
    /// <c>null</c> when the component has no JSON type or is a tracked external host.
    /// </summary>
    ObjectEffectValues ReadEffectValues(object component);

    /// <summary>
    /// Writes the JSON values onto the component.
    /// </summary>
    void ApplyEffectValues(object component, ObjectEffectValues values);

    /// <summary>
    /// Reads the target's <c>carryonstart</c> field.
    /// </summary>
    bool ReadCarryOnStart(object target);

    /// <summary>
    /// Reads the target's <c>preserveInNewGamePlus</c> field.
    /// </summary>
    bool ReadPreserveInNewGamePlus(object target);

    /// <summary>
    /// Writes the target's <c>carryonstart</c> field.
    /// </summary>
    void WriteCarryOnStart(object target, bool value);

    /// <summary>
    /// Writes the target's <c>preserveInNewGamePlus</c> field.
    /// </summary>
    void WritePreserveInNewGamePlus(object target, bool value);

    /// <summary>
    /// Reads the target prayer's fervour cost.
    /// </summary>
    int ReadFervourCost(object target);

    /// <summary>
    /// Writes the target prayer's fervour cost.
    /// </summary>
    void WriteFervourCost(object target, int value);

    /// <summary>
    /// Reads the target prayer's cast duration (<c>Prayer.EffectTime</c>).
    /// </summary>
    float ReadEffectTime(object target);

    /// <summary>
    /// Writes the target prayer's cast duration (<c>Prayer.EffectTime</c>).
    /// </summary>
    void WriteEffectTime(object target, float value);

    /// <summary>
    /// Recomputes the cast duration the game would derive from the target's OnUse + LimitTime effects,
    /// ignoring effects destroyed earlier in the current pass.
    /// </summary>
    float RecomputeEffectTime(object target);
}
