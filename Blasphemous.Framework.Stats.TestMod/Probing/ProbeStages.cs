namespace Blasphemous.Framework.Stats.TestMod.Probing;

/// <summary>Stable marker names emitted by an external-effect verification probe.</summary>
public static class ProbeStages
{
    /// <summary>Marker for construction of one probe-bearing effect instance.</summary>
    public const string Factory = "Factory";
    /// <summary>Marker for the effect's Initialize callback.</summary>
    public const string Initialize = "Initialize";
    /// <summary>Marker for the effect's ApplyEffect callback.</summary>
    public const string ApplyEffect = "ApplyEffect";
    /// <summary>Marker for the effect's RemoveEffect callback.</summary>
    public const string RemoveEffect = "RemoveEffect";
    /// <summary>Marker for the effect's Dispose callback.</summary>
    public const string Dispose = "Dispose";
    /// <summary>Marker for a bounded heartbeat from the effect's Update callback.</summary>
    public const string Update = "Update";
}
