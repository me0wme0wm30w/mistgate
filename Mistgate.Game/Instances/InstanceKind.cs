namespace Mistgate.Game.Instances;

/// <summary>
/// INSTANCE_DUNGEON_INFO.DungeonKind: 1 solo dungeon, 2 party dungeon, 3 raid; plus the contests played in an instance
/// of their own (not DungeonKind values): an Arena match (BATTLE_FIELD_INFO) and a Competitive Raid
/// (COMPETE_DUNGEON_INFO).
/// </summary>
public enum InstanceKind
{
    Solo = 1,
    Party = 2,
    Raid = 3,
    Arena = 10,
    CompeteRaid = 11,
}
