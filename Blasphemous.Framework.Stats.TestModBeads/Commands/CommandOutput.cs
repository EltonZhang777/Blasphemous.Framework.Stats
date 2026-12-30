using System;
using System.Text;
using Blasphemous.Framework.Stats.TestModBeads.Core;

namespace Blasphemous.Framework.Stats.TestModBeads.Commands;

/// <summary>Bounded console projection for one command; complete evidence goes to the mod log.</summary>
internal sealed class CommandOutput
{
    internal const int ConsoleCharacterLimit = 240;
    private const string ContinuationMarker = "...";
    private readonly Action<string> _log;
    private readonly StringBuilder _console = new StringBuilder();

    internal CommandOutput(Action<string> log)
    {
        _log = log ?? throw new ArgumentNullException("log");
    }

    internal void Begin()
    {
        _console.Length = 0;
    }

    internal void Detail(string line)
    {
        _log(line ?? string.Empty);
    }

    internal void Signal(string line)
    {
        _log(line ?? string.Empty);
        string flattened = EvidenceText.Flatten(line ?? string.Empty);
        if (flattened.Length == 0) return;
        int remaining = ConsoleCharacterLimit - _console.Length;
        if (remaining <= 0) return;
        if (flattened.Length <= remaining)
        {
            _console.Append(flattened);
            return;
        }
        int keep = remaining - ContinuationMarker.Length;
        if (keep <= 0)
        {
            _console.Append(EvidenceText.TruncatePrefix(ContinuationMarker, remaining));
            return;
        }
        _console.Append(EvidenceText.TruncatePrefix(flattened, keep)).Append(ContinuationMarker);
    }

    internal string Complete()
    {
        return _console.ToString();
    }

}
