using Mistgate.Net;

namespace Mistgate.Game.Party;

/// <summary>A member of a live party: snapshot of the character at join time + per-party state.</summary>
public sealed class PartyMember
{
    public required long CharacterId { get; init; }
    public required Session Session { get; init; }
    public required string Name { get; init; }
    public int ClassId { get; init; }
    public int Level { get; set; }
    public int CombatPoint { get; set; }
    public int WorldId { get; init; }

    public int SlotIndex { get; set; }
    public uint SlotClass { get; set; }
    public bool IsReady { get; set; }
    public uint VoiceChatState { get; set; }
    public bool? LastVote { get; set; }

    /// <summary>Session.Closed subscription, removed when the member leaves.</summary>
    internal Action<Session>? OnClosed { get; set; }
}
