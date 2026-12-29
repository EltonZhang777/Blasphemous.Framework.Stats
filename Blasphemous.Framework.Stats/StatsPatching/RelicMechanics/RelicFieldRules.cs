namespace Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;

/// <summary>
/// One authored-field override rule in a <see cref="RelicMechanicsPatch"/>.
/// </summary>
/// <remarks>
/// A rule without <see cref="instance"/> is a family-wide default for every matching loaded
/// component. A rule with <see cref="instance"/> is an explicit loaded-instance exception for one
/// authored occurrence; it replaces the family default for that field only. Unconfigured fields keep
/// their vanilla value. Values are written to the loaded component's captured authored field and are
/// restored when the rule no longer applies; scene assets are never rewritten.
/// </remarks>
public sealed class RelicFieldRule
{
    /// <summary>
    /// Relic mechanics field family. See <see cref="RelicFieldIds"/> for the supported values.
    /// </summary>
    public string family;

    /// <summary>
    /// Authored field name inside the family. See <see cref="RelicFieldIds"/> for the supported
    /// values.
    /// </summary>
    public string field;

    /// <summary>
    /// Boolean value for a boolean field. The value is nullable so a missing or mistyped JSON value
    /// is diagnosed instead of defaulting silently to <c>false</c>.
    /// </summary>
    public bool? boolValue;

    /// <summary>
    /// Numeric value for a numeric field. The value must be finite and non-negative. It is nullable
    /// so a missing or mistyped JSON value is diagnosed instead of defaulting silently to zero.
    /// </summary>
    public float? floatValue;

    /// <summary>
    /// Optional loaded-instance selector. <c>null</c> makes the rule a family-wide default.
    /// </summary>
    public RelicInstanceSelector instance;
}

/// <summary>
/// Plain-data identity of one authored component occurrence in a loaded scene. It is not a Unity
/// object reference and survives a reload of the same authored occurrence.
/// </summary>
public sealed class RelicInstanceSelector
{
    /// <summary>
    /// Authored scene name. A trailing <c>_LOGIC</c> suffix is ignored when matching.
    /// </summary>
    public string scene;

    /// <summary>
    /// Exact hierarchy path from the scene root to the target GameObject, using <c>/</c> separators
    /// and exact GameObject names including any suffix.
    /// </summary>
    public string path;

    /// <summary>
    /// Exact full component type name, for example <see cref="RelicFieldIds.FaithPlatformComponentType"/>.
    /// It must match the component type of the rule's family.
    /// </summary>
    public string componentType;

    /// <summary>
    /// Zero-based occurrence among loaded components with the same scene, hierarchy path, and
    /// component type. The value is nullable so a missing JSON value is diagnosed instead of
    /// defaulting silently to the first occurrence.
    /// </summary>
    public int? occurrence;
}

/// <summary>
/// Stable identifiers for the Relic consumer field families, fields, and canonical component types.
/// </summary>
public static class RelicFieldIds
{
    /// <summary>
    /// Family key of the authored <c>FaithPlatform</c> inputs that shape RE01 reveal and collision
    /// behavior.
    /// </summary>
    public const string FaithPlatform = "FaithPlatform";

    /// <summary>
    /// Family key of the authored <c>MudAreaEffect</c> inputs consumed by the RE03 DirtyNail relic.
    /// </summary>
    public const string MudAreaEffect = "MudAreaEffect";

    /// <summary>
    /// Canonical full type name of the <c>FaithPlatform</c> component.
    /// </summary>
    public const string FaithPlatformComponentType = "Tools.Level.Actionables.FaithPlatform";

    /// <summary>
    /// Canonical full type name of the <c>MudAreaEffect</c> component.
    /// </summary>
    public const string MudAreaEffectComponentType = "Gameplay.GameControllers.Environment.AreaEffects.MudAreaEffect";

    /// <summary>
    /// Whether the RE01 FaithPlatform starts revealed and ignores delayed hide requests.
    /// </summary>
    public const string FirstPlatform = "firstPlatform";

    /// <summary>
    /// Delay, in seconds, before the RE01 FaithPlatform reveals after the Penitent enters its trigger.
    /// </summary>
    public const string ActivationDelay = "activationDelay";

    /// <summary>
    /// Delay, in seconds, before the RE01 FaithPlatform hides after the Penitent leaves its trigger.
    /// </summary>
    public const string DeactivationDelay = "deactivationDelay";

    /// <summary>
    /// Whether a <c>MudAreaEffect</c> is exempt from DirtyNail's disable toggle. The identifier keeps
    /// the vanilla field's misspelling.
    /// </summary>
    public const string UnafectedByRelic = "unafectedByRelic";
}
