namespace Mistgate.Domain.Dominions;

/// <summary>
/// Something a dominion owner grants: a title, an official grade, a prize, sabuk titles / orders / tax rates.
/// </summary>
public sealed class DominionAppointment
{
    public long Id { get; set; }
    public int DominionId { get; set; }
    public DominionAppointmentKind Kind { get; set; }

    /// <summary>Title / official / prize / buff tid, or money type for tax rates.</summary>
    public int Tid { get; set; }

    /// <summary>Character id (titles, prizes) or guild id (sabuk guild titles).</summary>
    public long TargetId { get; set; }

    public string TargetName { get; set; } = "";
    public int WorldId { get; set; }
    public int Value { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? EndAt { get; set; }
}
