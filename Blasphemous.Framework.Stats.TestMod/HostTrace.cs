using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Blasphemous.Framework.Stats.TestMod;

internal sealed class HostMarker
{
    internal HostMarker(string name, string oldValue, string newValue, double timestampSeconds)
    {
        Name = name;
        OldValue = oldValue ?? string.Empty;
        NewValue = newValue ?? string.Empty;
        TimestampSeconds = timestampSeconds;
        Line = "[StatsHost] event=" + Name + " old=\"" + OldValue.Replace("\"", "'")
            + "\" new=\"" + NewValue.Replace("\"", "'") + "\" timestamp="
            + TimestampSeconds.ToString("F3", CultureInfo.InvariantCulture);
    }

    internal string Name { get; }
    internal string OldValue { get; }
    internal string NewValue { get; }
    internal double TimestampSeconds { get; }
    internal string Line { get; }
}

internal sealed class HostTrace
{
    private readonly object _sync = new object();
    private readonly List<HostMarker> _markers = new List<HostMarker>();

    internal void Record(string name, string oldValue, string newValue)
    {
        HostMarker marker = new HostMarker(name, oldValue, newValue, UnityEngine.Time.realtimeSinceStartup);
        lock (_sync)
        {
            _markers.Add(marker);
        }
        ModdingAPI.ModLog.Info(marker.Line);
    }

    internal ReadOnlyCollection<HostMarker> ReadMarkers()
    {
        lock (_sync)
        {
            return new ReadOnlyCollection<HostMarker>(_markers.ToArray());
        }
    }
}
