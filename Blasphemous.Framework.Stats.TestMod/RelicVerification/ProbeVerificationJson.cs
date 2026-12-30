using System;
using System.Globalization;
using System.Text;

namespace Blasphemous.Framework.Stats.TestMod.RelicVerification;

/// <summary>
/// Small game-independent JSON writer shared by the #130 verification probes. It deliberately
/// emits only values that were supplied by the model or read by the Unity adapter; it never
/// synthesizes a player-observation result.
/// </summary>
internal static class ProbeVerificationJson
{
    internal static string Quote(string? value)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('"');
        if (value != null)
        {
            for (int index = 0; index < value.Length; index++)
            {
                char current = value[index];
                switch (current)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (current < 0x20 || current == '\u2028' || current == '\u2029')
                        {
                            sb.Append("\\u").Append(((int)current).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(current);
                        }
                        break;
                }
            }
        }
        sb.Append('"');
        return sb.ToString();
    }

    internal static void AppendString(StringBuilder sb, ref bool first, string name, string? value)
    {
        if (!first) sb.Append(',');
        first = false;
        sb.Append(Quote(name)).Append(':').Append(Quote(value));
    }

    internal static void AppendBool(StringBuilder sb, ref bool first, string name, bool value)
    {
        if (!first) sb.Append(',');
        first = false;
        sb.Append(Quote(name)).Append(':').Append(value ? "true" : "false");
    }

    internal static void AppendInt(StringBuilder sb, ref bool first, string name, int value)
    {
        if (!first) sb.Append(',');
        first = false;
        sb.Append(Quote(name)).Append(':').Append(value.ToString(CultureInfo.InvariantCulture));
    }

    internal static void AppendFloat(StringBuilder sb, ref bool first, string name, float value)
    {
        if (!first) sb.Append(',');
        first = false;
        sb.Append(Quote(name)).Append(':').Append(FloatText(value));
    }

    internal static void AppendRaw(StringBuilder sb, ref bool first, string name, string rawJson)
    {
        if (!first) sb.Append(',');
        first = false;
        sb.Append(Quote(name)).Append(':').Append(rawJson);
    }

    internal static string FloatText(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value)) return "null";
        return value.ToString("R", CultureInfo.InvariantCulture);
    }

    internal static string? NullableFloat(float? value)
    {
        return value.HasValue ? FloatText(value.Value) : "null";
    }

    internal static bool FloatEquals(float a, float b)
    {
        if (float.IsNaN(a) || float.IsNaN(b)) return false;
        return Math.Abs(a - b) <= 0.0001f;
    }
}
