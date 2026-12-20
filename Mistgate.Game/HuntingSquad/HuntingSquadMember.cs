namespace Mistgate.Game.HuntingSquad;

/// <summary>A hunting squad slot holder.</summary>
public sealed class HuntingSquadMember
{
    public required long CharacterId { get; init; }

    public required string Name { get; init; }

    public int ClassId { get; init; }

    public int Level { get; init; }

    public int CombatPoint { get; init; }

    public uint SlotIndex { get; set; }

    public bool IsReady { get; set; }
}
