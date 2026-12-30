using System;
using System.Text;

namespace Blasphemous.Framework.Stats.TestModBeads.Core;

/// <summary>
/// Pure verdict mapping. It can never create PASS from a receipt, startup marker, callback, fake,
/// serialization round-trip, or log message: only a RealGame origin with matching active and cleanup
/// facts reaches PASS. Unknown cleanup and missing observations remain NOT_OBSERVED or BLOCKED.
/// </summary>
public static class AcceptanceVerdictPolicy
{
    /// <summary>Maps evidence to exactly one bounded acceptance verdict.</summary>
    /// <param name="evidence">Evidence assembled by the runtime adapter or a pure test.</param>
    /// <returns>The verdict, stable code, and bounded reason.</returns>
    public static VerdictDecision Decide(AcceptanceEvidence? evidence)
    {
        if (evidence == null)
            return Decision(AcceptanceVerdict.Blocked, "BLOCKED_NO_EVIDENCE", "No evidence object was supplied.");

        if (!string.IsNullOrEmpty(evidence.BlockerCode))
            return Decision(AcceptanceVerdict.Blocked, evidence.BlockerCode, evidence.BlockerReason);

        // No synthetic source can advance to PASS, regardless of how many non-game checks matched.
        if (evidence.ObservationOrigin != ObservationOrigin.RealGame)
        {
            return Decision(
                AcceptanceVerdict.NotObserved,
                "NO_REAL_GAME_OBSERVATION",
                "A live native game observation through the production path is required; receipts, markers, callbacks, fakes, round-trips, and logs are not gameplay evidence.");
        }

        if (!string.IsNullOrEmpty(evidence.FailureCode))
            return Decision(AcceptanceVerdict.Fail, evidence.FailureCode, evidence.FailureReason);

        if (!string.IsNullOrEmpty(evidence.FirstCleanupNonPassCode))
            return Decision(AcceptanceVerdict.NotObserved, evidence.FirstCleanupNonPassCode, evidence.FirstCleanupNonPassReason);

        if (string.IsNullOrEmpty(evidence.ScenarioId))
            return Decision(AcceptanceVerdict.Blocked, "SCENARIO_IDENTITY_MISSING", "No named scenario was selected.");
        if (string.IsNullOrEmpty(evidence.ProfileIdentity))
            return Decision(AcceptanceVerdict.Blocked, "PROFILE_IDENTITY_MISSING", "The verifier must supply an approved sanitized profile label with the profile command.");
        if (!evidence.FrameworkIdentityAvailable || !evidence.ConsumerIdentityAvailable)
            return Decision(AcceptanceVerdict.Blocked, "ASSEMBLY_IDENTITY_UNAVAILABLE", "Both loaded assembly files must exist, be readable, and have a successfully computed SHA-256; diagnostic error text is not a verified identity.");
        if (string.IsNullOrEmpty(evidence.FrameworkIdentity) || string.IsNullOrEmpty(evidence.ConsumerIdentity))
            return Decision(AcceptanceVerdict.Blocked, "ASSEMBLY_IDENTITY_MISSING", "Framework and consumer assembly identities were not captured.");
        if (!evidence.ArchiveIdentityAvailable || string.IsNullOrEmpty(evidence.ArchiveIdentity))
            return Decision(AcceptanceVerdict.Blocked, "ARCHIVE_IDENTITY_MISSING", "The verifier must record a nonempty, valid acceptance ZIP with the expected three-entry layout, filename, size, and SHA-256 with the archive command before apply; unavailable text is not an archive identity.");

        if (!evidence.ApplyRequested)
            return Decision(AcceptanceVerdict.NotObserved, "APPLY_NOT_REQUESTED", "The active rewrite has not been requested or observed.");
        FactCheck active = evidence.ActiveCheck ?? new FactCheck();
        if (active.Status == CheckStatus.Unavailable)
            return Decision(AcceptanceVerdict.Blocked, string.IsNullOrEmpty(active.Code) ? "ACTIVE_OBSERVATION_UNAVAILABLE" : active.Code, active.Observed);
        if (active.Status != CheckStatus.Matched)
        {
            if (active.Status == CheckStatus.Mismatch)
                return Decision(AcceptanceVerdict.Fail, string.IsNullOrEmpty(active.Code) ? "ACTIVE_OBSERVATION_MISMATCH" : active.Code, active.Observed);
            return Decision(AcceptanceVerdict.NotObserved, string.IsNullOrEmpty(active.Code) ? "ACTIVE_EFFECT_NOT_OBSERVED" : active.Code, string.IsNullOrEmpty(active.Observed) ? "The active rewrite has not been observed." : active.Observed);
        }

        if (!evidence.CleanupRequested)
            return Decision(AcceptanceVerdict.NotObserved, "CLEANUP_NOT_REQUESTED", "The active rewrite was observed, but deactivation and cleanup have not been requested.");
        FactCheck cleanup = evidence.CleanupCheck ?? new FactCheck();
        if (cleanup.Status == CheckStatus.Unavailable)
            return Decision(AcceptanceVerdict.Blocked, string.IsNullOrEmpty(cleanup.Code) ? "CLEANUP_OBSERVATION_UNAVAILABLE" : cleanup.Code, cleanup.Observed);
        if (cleanup.Status == CheckStatus.Mismatch)
            return Decision(AcceptanceVerdict.Fail, string.IsNullOrEmpty(cleanup.Code) ? "CLEANUP_OBSERVATION_MISMATCH" : cleanup.Code, cleanup.Observed);
        if (cleanup.Status != CheckStatus.Matched)
        {
            return Decision(
                AcceptanceVerdict.NotObserved,
                "CLEANUP_UNCONFIRMED",
                string.IsNullOrEmpty(cleanup.Observed) ? "Cleanup is pending or unknown; it is not success." : cleanup.Observed);
        }

        if (evidence.FixtureRestoreRequired && !evidence.FixtureRestoreConfirmed)
            return Decision(AcceptanceVerdict.Fail, "FIXTURE_RESTORE_UNCONFIRMED", "A temporary fixture change was not confirmed restored.");

        return Decision(
            AcceptanceVerdict.Pass,
            "REAL_GAME_ACTIVE_AND_CLEANUP_CONFIRMED",
            "The live native game object matched the expected unconditional rewrite, and the public runtime plus native object confirmed deactivation and cleanup.");
    }

    private static VerdictDecision Decision(AcceptanceVerdict verdict, string code, string reason)
    {
        return new VerdictDecision
        {
            Verdict = verdict,
            Code = EvidenceText.Sanitize(code, 80),
            Reason = EvidenceText.Sanitize(reason, 420)
        };
    }
}

/// <summary>Bounded text helpers shared by the pure report and runtime diagnostics.</summary>
public static class EvidenceText
{
    /// <summary>Flattens control characters and bounds one evidence value for safe console/log output.</summary>
    /// <param name="value">Raw value; null is treated as empty.</param>
    /// <param name="maximumLength">Positive maximum number of characters to retain.</param>
    /// <returns>A single-line sanitized value.</returns>
    public static string Sanitize(string? value, int maximumLength)
    {
        return SanitizeCore(value, maximumLength < 1 ? 1 : maximumLength);
    }

    internal static string Flatten(string? value)
    {
        return SanitizeCore(value, int.MaxValue);
    }

    internal static string TruncatePrefix(string? value, int maximumLength)
    {
        if (value == null || value.Length == 0 || maximumLength <= 0) return string.Empty;
        if (value.Length <= maximumLength) return value;
        int take = maximumLength;
        if (take > 0 && take < value.Length && char.IsHighSurrogate(value[take - 1]) && char.IsLowSurrogate(value[take]))
            take--;
        return value.Substring(0, take);
    }

    private static string SanitizeCore(string? value, int maximumLength)
    {
        if (value == null || value.Length == 0) return string.Empty;
        StringBuilder builder = new StringBuilder(Math.Min(value.Length, maximumLength));
        bool pendingSpace = false;
        int index = 0;
        while (index < value.Length)
        {
            char current = value[index];
            if (char.IsHighSurrogate(current) && index + 1 < value.Length && char.IsLowSurrogate(value[index + 1]))
            {
                int pairLength = (pendingSpace ? 1 : 0) + 2;
                if (builder.Length + pairLength > maximumLength) break;
                if (pendingSpace) builder.Append(' ');
                pendingSpace = false;
                builder.Append(current).Append(value[index + 1]);
                index += 2;
                continue;
            }
            if (char.IsSurrogate(current) || IsFlattenedControl(current))
            {
                pendingSpace = builder.Length > 0;
                index++;
                continue;
            }
            int needed = (pendingSpace ? 1 : 0) + 1;
            if (builder.Length + needed > maximumLength) break;
            if (pendingSpace) builder.Append(' ');
            pendingSpace = false;
            builder.Append(current);
            index++;
        }
        return builder.ToString().Trim();
    }

    private static bool IsFlattenedControl(char current)
    {
        if (char.IsControl(current)) return true;
        System.Globalization.UnicodeCategory category = char.GetUnicodeCategory(current);
        return category == System.Globalization.UnicodeCategory.Format
            || category == System.Globalization.UnicodeCategory.LineSeparator
            || category == System.Globalization.UnicodeCategory.ParagraphSeparator;
    }
}

/// <summary>Formats the expected-versus-observed evidence and verdict as bounded English text.</summary>
public static class EvidenceReport
{
    /// <summary>Builds a complete report without reading game state or changing any runtime state.</summary>
    /// <param name="evidence">Evidence to print.</param>
    /// <param name="decision">Decision produced by <see cref="AcceptanceVerdictPolicy.Decide"/>.</param>
    /// <returns>Multi-line, sanitized report suitable for the mod log and console projection.</returns>
    public static string Format(AcceptanceEvidence evidence, VerdictDecision decision)
    {
        if (evidence == null) throw new ArgumentNullException("evidence");
        if (decision == null) throw new ArgumentNullException("decision");
        StringBuilder builder = new StringBuilder();
        Line(builder, "verdict=" + decision.Token + " code=" + decision.Code);
        Line(builder, "reason=" + decision.Reason);
        Line(builder, "pass-rule=PASS requires verified readable assembly and valid expected-layout archive identities, direct native game observation, a matching public runtime observation, confirmed cleanup with no prior failure or non-success cleanup attempt, and no unconfirmed fixture change; receipts/markers/callbacks/fakes/round-trips/log-only are not PASS");
        Line(builder, "origin=" + OriginToken(evidence.ObservationOrigin));
        Line(builder, "scenario=" + evidence.ScenarioId);
        Line(builder, "profile=" + evidence.ProfileIdentity);
        Line(builder, "framework=" + evidence.FrameworkIdentity);
        Line(builder, "consumer=" + evidence.ConsumerIdentity);
        Line(builder, "archive=" + evidence.ArchiveIdentity);
        Line(builder, "identity-available=framework=" + (evidence.FrameworkIdentityAvailable ? "true" : "false")
            + " consumer=" + (evidence.ConsumerIdentityAvailable ? "true" : "false")
            + " archive=" + (evidence.ArchiveIdentityAvailable ? "true" : "false"));
        Line(builder, "scene=" + evidence.Scene);
        Line(builder, "save-state=" + evidence.SaveState);
        Line(builder, "actions=" + evidence.Actions);
        FormatCheck(builder, "active", evidence.ActiveCheck);
        FormatCheck(builder, "cleanup", evidence.CleanupCheck);
        Line(builder, "fixture-restore-required=" + (evidence.FixtureRestoreRequired ? "true" : "false") + " confirmed=" + (evidence.FixtureRestoreConfirmed ? "true" : "false"));
        if (!string.IsNullOrEmpty(evidence.BlockerCode))
            Line(builder, "blocker=" + evidence.BlockerCode + " " + evidence.BlockerReason);
        if (!string.IsNullOrEmpty(evidence.FailureCode))
            Line(builder, "failure=" + evidence.FailureCode + " " + evidence.FailureReason);
        if (!string.IsNullOrEmpty(evidence.FirstCleanupNonPassCode))
            Line(builder, "cleanup-history=" + evidence.FirstCleanupNonPassCode + " " + evidence.FirstCleanupNonPassReason);
        Line(builder, "sanitized-log=" + evidence.SanitizedLog);
        return builder.ToString();
    }

    private static void FormatCheck(StringBuilder builder, string label, FactCheck check)
    {
        FactCheck value = check ?? new FactCheck();
        Line(builder, label + ".status=" + StatusToken(value.Status) + " code=" + value.Code);
        Line(builder, label + ".expected=" + value.Expected);
        Line(builder, label + ".observed=" + value.Observed);
    }

    private static void Line(StringBuilder builder, string line)
    {
        builder.Append(EvidenceText.Sanitize(line, 1200)).Append('\n');
    }

    private static string OriginToken(ObservationOrigin origin)
    {
        switch (origin)
        {
            case ObservationOrigin.RealGame: return "real-game-native-observation";
            case ObservationOrigin.SyntheticOrSelfTest: return "synthetic-or-self-test-not-gameplay-evidence";
            default: return "none";
        }
    }

    private static string StatusToken(CheckStatus status)
    {
        switch (status)
        {
            case CheckStatus.Matched: return "MATCHED";
            case CheckStatus.Mismatch: return "MISMATCH";
            case CheckStatus.Unavailable: return "UNAVAILABLE";
            default: return "NOT_OBSERVED";
        }
    }
}
