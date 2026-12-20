namespace Mistgate.Admin.Audit;

/// <summary>
/// A page of the audit log: actions starting with <see cref="Action"/> ("settings." = every settings action), exact
/// <see cref="Target"/> / <see cref="Actor"/>, entries older than <see cref="BeforeId"/> (paging), at most
/// <see cref="Limit"/>.
/// </summary>
public sealed record AuditQuery(
    string? Action = null,
    string? Target = null,
    string? Actor = null,
    long? BeforeId = null,
    int Limit = 100);
