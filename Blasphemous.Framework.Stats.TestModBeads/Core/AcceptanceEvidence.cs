using System;

namespace Blasphemous.Framework.Stats.TestModBeads.Core;

/// <summary>Acceptance verdicts for the bounded, opt-in bead observation scenario.</summary>
public enum AcceptanceVerdict
{
    /// <summary>The required real-game evidence has not been observed yet.</summary>
    NotObserved,
    /// <summary>A safe prerequisite is missing, so no acceptance conclusion is possible.</summary>
    Blocked,
    /// <summary>Real-game evidence contradicted the expected result.</summary>
    Fail,
    /// <summary>All required real-game observations matched and cleanup was confirmed.</summary>
    Pass
}

/// <summary>Source of an observation supplied to the pure verdict policy.</summary>
public enum ObservationOrigin
{
    /// <summary>No observation was supplied.</summary>
    None,
    /// <summary>A fake, registration receipt, startup marker, self-test callback, serialization round-trip, or log line.</summary>
    SyntheticOrSelfTest,
    /// <summary>A live native game object observed in the running game through the production path.</summary>
    RealGame
}

/// <summary>Result of comparing one expected fact with its observed game state.</summary>
public enum CheckStatus
{
    /// <summary>The fact has not been observed yet.</summary>
    NotObserved,
    /// <summary>The live observation satisfied the expectation.</summary>
    Matched,
    /// <summary>The live observation contradicted the expectation.</summary>
    Mismatch,
    /// <summary>A public prerequisite or observation surface was unavailable.</summary>
    Unavailable
}

/// <summary>A bounded expected-versus-observed fact with a stable reason code.</summary>
public sealed class FactCheck
{
    /// <summary>Comparison status used by the verdict policy.</summary>
    public CheckStatus Status { get; set; }

    /// <summary>Stable machine-readable fact or mismatch code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Human-readable expected fact.</summary>
    public string Expected { get; set; } = string.Empty;

    /// <summary>Human-readable live observation, or an explicit not-observed explanation.</summary>
    public string Observed { get; set; } = string.Empty;
}

/// <summary>
/// Evidence supplied to the pure policy. This type has no Unity, BepInEx, game, or Stats dependency;
/// the runtime adapter fills it from public read-only runtime observation and direct native inspection.
/// </summary>
public sealed class AcceptanceEvidence
{
    /// <summary>Selected scenario identity.</summary>
    public string ScenarioId { get; set; } = string.Empty;

    /// <summary>Verifier-supplied sanitized profile label; this is metadata, not proof of approval.</summary>
    public string ProfileIdentity { get; set; } = string.Empty;

    /// <summary>Running framework assembly revision and content identity.</summary>
    public string FrameworkIdentity { get; set; } = string.Empty;

    /// <summary>Running consumer plugin/assembly revision and content identity.</summary>
    public string ConsumerIdentity { get; set; } = string.Empty;

    /// <summary>Whether the running framework assembly file existed, was readable, and was successfully SHA-256 hashed.</summary>
    public bool FrameworkIdentityAvailable { get; set; }

    /// <summary>Whether the running consumer assembly file existed, was readable, and was successfully SHA-256 hashed.</summary>
    public bool ConsumerIdentityAvailable { get; set; }

    /// <summary>
    /// Whether the verifier explicitly recorded a nonempty, structurally valid acceptance ZIP with
    /// exactly the expected three-entry consumer layout and successfully hashed it before any apply.
    /// An error message is never an available archive identity.
    /// </summary>
    public bool ArchiveIdentityAvailable { get; set; }

    /// <summary>
    /// Sanitized archive filename, byte size, and SHA-256 recorded by the archive command after ZIP
    /// validation, or bounded unavailable text. Only <see cref="ArchiveIdentityAvailable"/> establishes availability.
    /// </summary>
    public string ArchiveIdentity { get; set; } = string.Empty;

    /// <summary>Observed scene name at the time of evidence capture.</summary>
    public string Scene { get; set; } = string.Empty;

    /// <summary>Observed save/lifecycle marker text at the time of evidence capture.</summary>
    public string SaveState { get; set; } = string.Empty;

    /// <summary>Actions explicitly requested by the verifier during this selected session.</summary>
    public string Actions { get; set; } = string.Empty;

    /// <summary>Sanitized, bounded console/log evidence retained for the report.</summary>
    public string SanitizedLog { get; set; } = string.Empty;

    /// <summary>Origin of the native observation used for this report.</summary>
    public ObservationOrigin ObservationOrigin { get; set; }

    /// <summary>Whether the public facade was asked to apply the authored entry.</summary>
    public bool ApplyRequested { get; set; }

    /// <summary>Whether the public facade was asked to revoke and clean up the authored entry.</summary>
    public bool CleanupRequested { get; set; }

    /// <summary>Whether cleanup also had to restore a temporary fixture change.</summary>
    public bool FixtureRestoreRequired { get; set; }

    /// <summary>Whether the temporary fixture restoration was directly confirmed.</summary>
    public bool FixtureRestoreConfirmed { get; set; }

    /// <summary>Non-empty when a safe prerequisite is unavailable.</summary>
    public string BlockerCode { get; set; } = string.Empty;

    /// <summary>Bounded explanation of why the scenario is blocked.</summary>
    public string BlockerReason { get; set; } = string.Empty;

    /// <summary>
    /// Non-empty when a real observation established a failure outside a fact comparison. This is
    /// the first recorded failure and is retained across cleanup retries until fresh selection.
    /// </summary>
    public string FailureCode { get; set; } = string.Empty;

    /// <summary>Bounded explanation of the first observed failure.</summary>
    public string FailureReason { get; set; } = string.Empty;

    /// <summary>
    /// Non-empty when any earlier cleanup attempt did not confirm success, including a timeout or
    /// unavailable observation. The first non-success cleanup code is never overwritten by a retry;
    /// only fresh selection starts a new evidence cycle.
    /// </summary>
    public string FirstCleanupNonPassCode { get; set; } = string.Empty;

    /// <summary>Bounded explanation of the first non-success cleanup attempt.</summary>
    public string FirstCleanupNonPassReason { get; set; } = string.Empty;

    /// <summary>Expected-versus-observed active rewrite fact.</summary>
    public FactCheck ActiveCheck { get; set; } = new FactCheck();

    /// <summary>Expected-versus-observed deactivation and cleanup fact.</summary>
    public FactCheck CleanupCheck { get; set; } = new FactCheck();
}

/// <summary>Stable verdict, code, and reason returned by <see cref="AcceptanceVerdictPolicy"/>.</summary>
public sealed class VerdictDecision
{
    /// <summary>Verdict mapped from the supplied evidence.</summary>
    public AcceptanceVerdict Verdict { get; set; }

    /// <summary>Stable machine-readable verdict code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Bounded human-readable explanation.</summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>Token spelling used by logs and the verifier guide.</summary>
    public string Token
    {
        get
        {
            switch (Verdict)
            {
                case AcceptanceVerdict.Blocked: return "BLOCKED";
                case AcceptanceVerdict.Fail: return "FAIL";
                case AcceptanceVerdict.Pass: return "PASS";
                default: return "NOT_OBSERVED";
            }
        }
    }
}
