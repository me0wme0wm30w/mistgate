namespace Mistgate.Game.WorldServers;

/// <summary>
/// A character temporarily playing on another world: an expedition (Server Visit) to another world or a stay on the
/// Domination (conquer) server. Ends with a return to the home world at <see cref="ReturnStageId"/>/X/Y/Z.
/// </summary>
public sealed class WorldVisit
{
    public required long CharacterId { get; init; }
    public required long AccountId { get; init; }
    public required int HomeWorldId { get; init; }
    public required int TargetWorldId { get; init; }

    /// <summary><see cref="TransServerType.Expedition"/> or <see cref="TransServerType.Conquer"/>.</summary>
    public required TransServerType Kind { get; init; }

    /// <summary>Unix seconds: departure / forced return time (end of the expedition window / conquer round).</summary>
    public long StartedAt { get; init; }
    public long EndsAt { get; set; }

    /// <summary>Remaining lives (CLASS.ServerVisitLifeCount for expeditions); 0 lives left = sent home.</summary>
    public int LifeCount { get; set; }
    public bool AssassinMode { get; init; }

    /// <summary>Where the character stood on its home world when it left.</summary>
    public int ReturnStageId { get; init; }
    public float ReturnX { get; init; }
    public float ReturnY { get; init; }
    public float ReturnZ { get; init; }

    /// <summary>Gateway session the visit is bound to after arrival (0 = still in transit). Closing it ends the visit.</summary>
    public long SessionId { get; set; }
}
