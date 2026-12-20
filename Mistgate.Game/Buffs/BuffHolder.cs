using Mistgate.Net;

namespace Mistgate.Game.Buffs;

/// <summary>
/// The buffs of one entity (player or monster). Lock the holder itself while touching <see cref="Buffs"/>.
/// </summary>
public sealed class BuffHolder
{
    public Dictionary<int, ActiveBuff> Buffs { get; } = new();

    /// <summary>Zone the entity was last in (monsters: their zone; players: refreshed on every zone enter).</summary>
    public long ZoneUid { get; set; }
    public int StageId { get; set; }

    /// <summary>
    /// Players: the session the buffs belong to (another session = a new login, buffs are reloaded from the database).
    /// </summary>
    public Session? Session { get; set; }

    /// <summary>Players: buffs were loaded from the database for this session.</summary>
    public bool Loaded { get; set; }

    /// <summary>
    /// Players: the session closed / the player left the world (the holder is dropped once both happened and it was saved).
    /// </summary>
    public bool SessionClosed { get; set; }
    public bool Left { get; set; }
}
