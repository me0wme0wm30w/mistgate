namespace Mistgate.Game.Party;

/// <summary>
/// How many members a party holds, by its stage type (_party_attribute.party_stage_type): an Arena party (EStageType
/// BattleField) holds its two teams of five ("5 vs 5", BATTLE_FIELD_INFO.RecommendedPerson 10), a Competitive Raid
/// party (the COMPETE_DUNGEON_INFO stages' type) its two teams of fifteen ("15 VS 15", PositionLocationA1..A15 /
/// B1..B15), every other party five. Contest parties are split into two teams by slot: the first half of the slots is
/// team 1, the second half team 2.
/// </summary>
public static class PartyCapacity
{
    /// <summary>EStageType of the Arena stages (BATTLE_FIELD_INFO).</summary>
    public const uint BattleFieldStageType = 32;

    /// <summary>STAGE.StageType of the Competitive Raid stages (COMPETE_DUNGEON_INFO).</summary>
    public const uint CompeteDungeonStageType = 150;

    public const int ArenaMembers = 10;
    public const int CompeteRaidMembers = 30;

    public static int Of(uint partyStageType) => partyStageType switch
    {
        BattleFieldStageType => ArenaMembers,
        CompeteDungeonStageType => CompeteRaidMembers,
        _ => PartyGroup.DefaultMaxMembers,
    };

    /// <summary>The party is split into two battle teams (an Arena or Competitive Raid party).</summary>
    public static bool HasTeams(uint partyStageType) =>
        partyStageType is BattleFieldStageType or CompeteDungeonStageType;

    /// <summary>Team (1 or 2) of a slot in a party of <paramref name="capacity"/> members.</summary>
    public static int TeamOfSlot(int slot, int capacity) => slot < Math.Max(1, capacity / 2) ? 1 : 2;
}
