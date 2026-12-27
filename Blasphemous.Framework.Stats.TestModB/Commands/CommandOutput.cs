using System;
using System.Text;

namespace Blasphemous.Framework.Stats.TestModB.Commands;

/// <summary>
/// Bounded CheatConsole projection for one command invocation. Complete diagnostic lines go to
/// the mod log; only the explicitly selected projection is eligible for the console.
/// </summary>
internal sealed class CommandOutput
{
    internal const int ConsoleCharacterLimit = 240;
    private const string ContinuationMarker = "...";
    private readonly Action<string> _log;
    private readonly StringBuilder _console = new StringBuilder();

    internal CommandOutput(Action<string> log)
    {
        _log = log ?? throw new ArgumentNullException(nameof(log));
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
        Signal(line, line);
    }

    internal void Signal(string fullLine, string consoleLine)
    {
        _log(fullLine ?? string.Empty);
        AppendToConsole(consoleLine);
    }

    internal string Complete()
    {
        return _console.ToString();
    }

    private void AppendToConsole(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        string flattened = Flatten(text);
        if (flattened.Length == 0) return;
        int separatorLength = _console.Length == 0 ? 0 : Environment.NewLine.Length;
        int remaining = ConsoleCharacterLimit - _console.Length - separatorLength;
        if (remaining <= 0) return;
        if (separatorLength != 0) _console.Append(Environment.NewLine);
        if (flattened.Length <= remaining)
        {
            _console.Append(flattened);
            return;
        }
        if (remaining <= ContinuationMarker.Length)
        {
            _console.Append(ContinuationMarker, 0, remaining);
            return;
        }

        int contentLength = remaining - ContinuationMarker.Length;
        if (char.IsHighSurrogate(flattened[contentLength - 1])) contentLength--;
        _console.Append(flattened, 0, contentLength);
        _console.Append(ContinuationMarker);
    }

    private static string Flatten(string text)
    {
        StringBuilder result = new StringBuilder(text.Length);
        bool pendingSpace = false;
        for (int index = 0; index < text.Length; index++)
        {
            char current = text[index];
            if (current == '\r' || current == '\n' || current == '\t' || char.IsControl(current))
            {
                pendingSpace = result.Length != 0;
                continue;
            }
            if (pendingSpace)
            {
                result.Append(' ');
                pendingSpace = false;
            }
            result.Append(current);
        }
        return result.ToString().Trim();
    }
}
