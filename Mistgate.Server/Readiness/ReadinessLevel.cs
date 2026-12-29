namespace Mistgate.Server.Readiness;

/// <summary>How much a <see cref="ReadinessProblem"/> stands in the way.</summary>
public enum ReadinessLevel
{
    /// <summary>The server cannot start.</summary>
    Fatal,

    /// <summary>The server starts, but clients cannot connect or play.</summary>
    Error,

    /// <summary>The server works; something is degraded or a first-run step is left.</summary>
    Notice,
}
