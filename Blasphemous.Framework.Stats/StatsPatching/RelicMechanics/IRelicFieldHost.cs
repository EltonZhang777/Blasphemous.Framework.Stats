using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;

/// <summary>
/// A live component handle and its plain-data authored identity. The handle is opaque to the core;
/// the production adapter passes the Unity component and tests pass a private token holding fake
/// field values.
/// </summary>
internal sealed class RelicFieldLiveTarget
{
    internal RelicFieldLiveTarget(object target, RelicFieldTargetObservation observation)
    {
        Target = target;
        Observation = observation;
    }

    internal object Target { get; }
    internal RelicFieldTargetObservation Observation { get; }
}

/// <summary>
/// Loaded-scene port for authored Relic consumer fields. The host enumerates loaded components with
/// their authored identities, reads current authored field values, and writes only the field named by
/// the core. It never exposes scene assets, presentation fields, or component methods.
/// </summary>
internal interface IRelicFieldHost
{
    /// <summary>
    /// Normalized name of the currently active loaded scene, or an empty string when no game scene is
    /// loaded. Used to distinguish an unloaded scene from a missing instance inside the loaded scene.
    /// </summary>
    string LoadedSceneId { get; }

    /// <summary>
    /// Returns loaded candidate components with their plain-data authored identity and eligibility
    /// status. Missing targets are simply absent, which lets the pass diagnose them without guessing.
    /// </summary>
    IEnumerable<RelicFieldLiveTarget> FindLiveFieldTargets();

    /// <summary>
    /// Reads the current authored value of <paramref name="field"/> from the component behind
    /// <paramref name="target"/>.
    /// </summary>
    RelicFieldValue ReadField(object target, RelicFieldDefinition field);

    /// <summary>
    /// Writes the authored field named by <paramref name="field"/> on the component behind
    /// <paramref name="target"/>. Only captured authored fields are ever written by the core.
    /// </summary>
    void WriteField(object target, RelicFieldDefinition field, RelicFieldValue value);
}
