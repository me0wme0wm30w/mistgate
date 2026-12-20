namespace Mistgate.Domain.Admin;

/// <summary>
/// One operator action from the admin panel: who, when, what (<see cref="Action"/>, e.g. "settings.update",
/// "player.ban"), on what (<see cref="Target"/>, e.g. a setting key or "character:42"), the value before and after when
/// something was replaced, and free details.
/// </summary>
public sealed class AdminAuditEntry
{
    public const int MaxActorLength = 64;

    public const int MaxActionLength = 64;

    public const int MaxTargetLength = 200;

    public long Id { get; set; }

    public DateTime At { get; set; } = DateTime.UtcNow;

    public string Actor { get; set; } = "";

    public string Action { get; set; } = "";

    public string Target { get; set; } = "";

    public string? OldValue { get; set; }

    public string? NewValue { get; set; }

    public string? Details { get; set; }
}
